using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Reorder;

internal static class PracticeBranchTests
{
    public static void Run()
    {
        CheckGuards();
        CheckInconsistentReplay();

        int routes = 0;
        int anchors = 0;
        int continuations = 0;
        foreach (int row in new[] { 0, 1, 3, 4, 5, 6 })
        {
            var endings = new List<Move[]>();
            FindEndings(row, Array.Empty<Move>(), endings);
            routes += endings.Count;
            foreach (Move[] ending in endings)
            {
                var menu = Launch(row);
                Mission source = menu.Game;
                Play(source, ending);
                if (source.Result == Outcome.Win)
                {
                    CheckUnavailable(menu, 0, "ordinary victory");
                    continue;
                }

                var history = source.History.ToArray();
                var steps = source.ReviewSteps.ToArray();
                int revision = source.Revision;
                int selection = menu.SelectedIndex;
                Check(steps.Length == ending.Length && history.Last() == Move.Close,
                    "automatic closure does not create a practice anchor");
                CheckUnavailable(menu, -1, "negative index");
                CheckUnavailable(menu, steps.Length, "index after the last player command");

                for (int index = 0; index < steps.Length; index++)
                {
                    Check(PracticeBranch.Eligible(menu, index), "ordinary loss anchor eligibility");
                    CheckContinuations(menu, row, ending.Take(index).ToArray(), index,
                        Array.Empty<Move>(), ref continuations);
                    anchors++;
                }

                Check(source.Result == Outcome.Loss && source.Revision == revision
                    && source.Selected == Move.None && source.History.SequenceEqual(history)
                    && source.ReviewSteps.SequenceEqual(steps) && menu.SelectedIndex == selection,
                    "practice preserves the actual battle including its review");
            }
        }

        Check(routes == 64 && anchors > routes && continuations > anchors, "exhaustive route coverage");
        Console.WriteLine($"PASS practice: {routes} normal routes, {anchors} losing anchors, {continuations} terminal continuations, guards and isolation");
    }

    private static void CheckGuards()
    {
        CheckUnavailable(null, 0, "missing menu");
        CheckUnavailable(new OperationMenu(), 0, "title");
        var selector = new OperationMenu();
        Check(selector.Start(), "open selector");
        CheckUnavailable(selector, 0, "selector");
        CheckUnavailable(Launch(0), 0, "active game");

        var training = Launch(2);
        Play(training.Game, new[] { Move.Pass, Move.Observe });
        Check(training.Game.Result == Outcome.Loss, "training loss setup");
        CheckUnavailable(training, 0, "training loss");

        var challenge = new OperationMenu();
        Check(challenge.Start() && challenge.StartChallenge(), "launch challenge");
        Play(challenge.Game, new[] { Move.Pass, Move.Observe });
        Check(challenge.Game.Result == Outcome.Loss, "challenge loss setup");
        challenge.RecordChallengeResult();
        CheckUnavailable(challenge, 0, "challenge loss");
        Check(challenge.Challenge.Losses == 1, "challenge attempts preserved");
    }

    private static void CheckInconsistentReplay()
    {
        var menu = Launch(0);
        Play(menu.Game, new[] { Move.Pass, Move.Observe });
        var field = typeof(Mission).GetField("reviewSteps", BindingFlags.Instance | BindingFlags.NonPublic);
        var steps = (List<ReviewStep>)field.GetValue(menu.Game);
        var original = steps[0];
        steps[0] = new ReviewStep(original.Before, Move.Delay, original.After);
        Check(PracticeBranch.Eligible(menu, 1) && PracticeBranch.Create(menu, 1) == null,
            "valid command leading to a different snapshot rejects reconstruction");
        Check(menu.Game.Result == Outcome.Loss && steps[0].Move == Move.Delay,
            "failed reconstruction leaves source untouched");
    }

    private static void CheckContinuations(OperationMenu menu, int row, Move[] prefix, int index,
        Move[] continuation, ref int terminals)
    {
        var practice = PracticeBranch.Create(menu, index);
        Mission expected = Launch(row).Game;
        Play(expected, prefix);
        Check(practice != null && practice.Index == index && !practice.LastStep.HasValue
            && practice.OriginalMove == menu.Game.ReviewSteps[index].Move,
            "start at exact anchor and exclude prefix from practice feedback");
        CheckState(practice.State, menu.Game.ReviewSteps[index].Before, "anchor snapshot");
        foreach (Move move in continuation)
        {
            int slot = Array.IndexOf(practice.Choices.ToArray(), move);
            Check(practice.Pick(slot) && practice.Confirm(), "commit practice command " + move);
        }

        Play(expected, continuation);
        var expectedState = expected.ReviewSteps.Count == 0
            ? menu.Game.ReviewSteps[index].Before
            : expected.ReviewSteps.Last().After;
        CheckState(practice.State, expectedState, "continuation snapshot");
        Check(practice.ShieldUp == expected.ShieldUp && practice.Choices.SequenceEqual(expected.Choices)
            && practice.DisplayOrder.SequenceEqual(expected.DisplayOrder), "continuation presentation");
        if (continuation.Length > 0)
        {
            var last = practice.LastStep;
            var expectedLast = expected.ReviewSteps.Last();
            Check(last.HasValue && last.Value.Move == expectedLast.Move, "practice feedback move");
            CheckState(last.Value.Before, expectedLast.Before, "practice feedback before");
            CheckState(last.Value.After, expectedLast.After, "practice feedback after");
        }

        Check(!practice.Confirm() && !practice.CanPick(-1) && !practice.Pick(-1)
            && !practice.CanPick(practice.Choices.Count) && !practice.Pick(practice.Choices.Count),
            "unselected confirm and invalid slots are no-ops");
        if (expected.Result != Outcome.Active)
        {
            Check(practice.Choices.Count == 0, "terminal practice prohibits commands");
            terminals++;
            return;
        }

        int legalCount = 0;
        for (int slot = 0; slot < expected.Choices.Count; slot++)
        {
            Move move = expected.Choices[slot];
            bool legal = expected.Pick(move);
            Check(practice.CanPick(slot) == legal && practice.Pick(slot) == legal,
                "slot availability matches the normal operation");
            if (!legal)
                continue;

            Check(practice.DisplayOrder.SequenceEqual(expected.DisplayOrder)
                && practice.Selected == expected.Selected, "preview parity");
            Check(!practice.Pick(-1) && practice.Selected == move, "invalid pick preserves active preview");
            for (int other = 0; other < expected.Choices.Count; other++)
            {
                if (!expected.Pick(expected.Choices[other]))
                    Check(!practice.CanPick(other) && !practice.Pick(other) && practice.Selected == move,
                        "locked pick preserves active preview");
            }

            practice.Cancel();
            expected.Cancel();
            Check(practice.Selected == Move.None && practice.DisplayOrder.SequenceEqual(expected.Order)
                && !practice.Confirm(), "cancel restores live order without committing");
            CheckContinuations(menu, row, prefix, index, continuation.Append(move).ToArray(), ref terminals);
            legalCount++;
        }
        Check(legalCount > 0, "active practice always has a continuation");
    }

    private static void FindEndings(int row, Move[] path, List<Move[]> endings)
    {
        Mission game = Launch(row).Game;
        Play(game, path);
        if (game.Result != Outcome.Active)
        {
            endings.Add(path);
            return;
        }
        Check(path.Length < 6, "normal route is bounded");
        foreach (Move move in game.Choices)
        {
            if (game.Pick(move))
                FindEndings(row, path.Append(move).ToArray(), endings);
        }
    }

    private static OperationMenu Launch(int row)
    {
        var menu = new OperationMenu();
        Check(menu.Start() && menu.Select(row) && menu.Launch(), "launch row " + row);
        return menu;
    }

    private static void Play(Mission game, IEnumerable<Move> moves)
    {
        foreach (Move move in moves)
            Check(game.Commit(move, game.Revision), "normal command " + move);
    }

    private static void CheckUnavailable(OperationMenu menu, int index, string reason) =>
        Check(!PracticeBranch.Eligible(menu, index) && PracticeBranch.Create(menu, index) == null, reason);

    private static void CheckState(ReviewState actual, ReviewState expected, string description) =>
        Check(actual.Current == expected.Current && actual.Charge == expected.Charge
            && actual.Round == expected.Round && actual.BlockedOpener == expected.BlockedOpener
            && actual.Result == expected.Result && actual.MarkActive == expected.MarkActive && actual.Overload == expected.Overload
            && actual.Order.SequenceEqual(expected.Order), description);

    private static void Check(bool condition, string description)
    {
        if (!condition)
            throw new InvalidOperationException("Practice: " + description);
    }
}
