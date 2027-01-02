using System.Collections.Generic;
using System.Linq;

namespace Reorder
{
    internal enum ComparisonKind { Unavailable, Identical, Difference }

    internal readonly struct PracticeComparison
    {
        internal PracticeComparison(ComparisonKind kind, int ordinal = 0,
            ReviewStep original = default, ReviewStep trial = default)
        {
            Kind = kind;
            Ordinal = ordinal;
            Original = original;
            Trial = trial;
        }

        internal ComparisonKind Kind { get; }
        internal int Ordinal { get; }
        internal ReviewStep Original { get; }
        internal ReviewStep Trial { get; }
    }

    internal sealed class PracticeBranch
    {
        private readonly Mission scratch;
        private readonly ReviewStep[] originalSteps;

        internal int Index { get; }
        internal Move OriginalMove { get; }
        internal PracticeComparison Comparison { get; private set; }
        internal ReviewState State => scratch.CaptureReviewState();
        internal IReadOnlyList<Actor> DisplayOrder => scratch.DisplayOrder;
        internal IReadOnlyList<Move> Choices => scratch.Choices;
        internal Move Selected => scratch.Selected;
        internal bool ShieldUp => scratch.ShieldUp;
        internal ReviewStep? LastStep => scratch.ReviewSteps.Count > Index
            ? scratch.ReviewSteps[scratch.ReviewSteps.Count - 1]
            : (ReviewStep?)null;

        private PracticeBranch(Mission scratch, int index, ReviewStep[] originalSteps)
        {
            this.scratch = scratch;
            this.originalSteps = originalSteps;
            Index = index;
            OriginalMove = originalSteps[index].Move;
        }

        internal static bool Eligible(OperationMenu menu, int index)
        {
            if (menu == null || !menu.CanReturn || menu.Challenge.Active)
                return false;

            Mission source = menu.Game;
            return !source.Training && source.Result == Outcome.Loss
                && index >= 0 && index < source.ReviewSteps.Count;
        }

        internal static PracticeBranch Create(OperationMenu menu, int index)
        {
            if (!Eligible(menu, index))
                return null;

            var scratch = new Mission();
            bool configured = OperationMenu.RecordSlot(menu.Game) switch
            {
                0 => true,
                1 => scratch.SwitchOperation(),
                2 => scratch.SwitchThirdOperation(),
                3 => scratch.SwitchFourthOperation(),
                4 => scratch.SwitchFifthOperation(),
                5 => scratch.SwitchSixthOperation(),
                _ => false
            };
            if (!configured)
                return null;

            var source = menu.Game.ReviewSteps.ToArray();
            for (int i = 0; i < index; i++)
            {
                var step = source[i];
                if (!SameState(scratch.CaptureReviewState(), step.Before)
                    || !scratch.Commit(step.Move, scratch.Revision)
                    || !SameState(scratch.CaptureReviewState(), step.After))
                    return null;
            }

            var anchor = source[index];
            if (scratch.Result != Outcome.Active || !SameState(scratch.CaptureReviewState(), anchor.Before))
                return null;

            return new PracticeBranch(scratch, index, source);
        }

        internal bool CanPick(int slot) => slot >= 0 && slot < Choices.Count && scratch.CanPlay(Choices[slot]);

        internal bool Pick(int slot) => CanPick(slot) && scratch.Pick(Choices[slot]);

        internal void Cancel() => scratch.Cancel();

        internal bool Confirm()
        {
            if (!scratch.Confirm())
                return false;

            if (scratch.Result != Outcome.Active)
                Comparison = Compare();
            return true;
        }

        private PracticeComparison Compare()
        {
            var trialSteps = scratch.ReviewSteps;
            for (int i = Index; i < originalSteps.Length && i < trialSteps.Count; i++)
            {
                var original = originalSteps[i];
                var trial = trialSteps[i];
                if (!SameState(original.Before, trial.Before) || !IsRecordedCommand(original))
                    return default;
                if (original.Move != trial.Move)
                    return new PracticeComparison(ComparisonKind.Difference, i + 1, original, trial);
                if (!SameState(original.After, trial.After))
                    return default;
            }

            return originalSteps.Length == trialSteps.Count && scratch.Result == Outcome.Loss
                ? new PracticeComparison(ComparisonKind.Identical)
                : default;
        }

        private static bool IsRecordedCommand(ReviewStep step)
        {
            var before = step.Before;
            bool validMove = before.Current switch
            {
                Actor.Lucid => step.Move == Move.Pass || ((step.Move == Move.Delay || step.Move == Move.Bypass)
                    && before.Charge > 0 && step.Move != before.BlockedOpener),
                Actor.Aria => step.Move == Move.Observe || step.Move == Move.Attack,
                // Suppress ends the operation in victory, so it cannot appear in the original loss.
                Actor.Raven => step.Move == Move.Attack,
                _ => false
            };
            var after = step.After;
            var order = after.Order;
            if (!validMove || after.Round < before.Round || after.Round > 2
                || order == null || order.Count != 4 || order.Distinct().Count() != 4
                || !order.All(actor => actor >= Actor.Lucid && actor <= Actor.Raven))
                return false;

            return after.Result switch
            {
                Outcome.Active => after.Current == Actor.Lucid || after.Current == Actor.Aria || after.Current == Actor.Raven,
                Outcome.Loss => after.Current == Actor.None,
                _ => false
            };
        }

        private static bool SameState(ReviewState a, ReviewState b) =>
            a.Current == b.Current && a.Charge == b.Charge && a.Round == b.Round
            && a.BlockedOpener == b.BlockedOpener && a.Result == b.Result
            && a.MarkActive == b.MarkActive && a.Overload == b.Overload
            && a.Order != null && b.Order != null && a.Order.SequenceEqual(b.Order);
    }
}
