using System;
using System.Collections.Generic;
using System.Linq;

namespace Reorder
{
    public enum Actor { Lucid, Aria, Warden, Raven, None }
    public enum Move { None, Delay, Bypass, Pass, Observe, Attack, Suppress, Close }
    public enum Outcome { Active, Win, Loss }
    public enum OverloadPhase { None, Exposed, Offline, Rebooted, Vulnerable }

    internal readonly struct ReviewState
    {
        internal ReviewState(IReadOnlyList<Actor> order, Actor current, int charge,
            int round, Move blockedOpener, Outcome result, bool markActive,
            OverloadPhase overload = OverloadPhase.None)
        {
            Order = order;
            Current = current;
            Charge = charge;
            Round = round;
            BlockedOpener = blockedOpener;
            Result = result;
            MarkActive = markActive;
            Overload = overload;
        }

        internal IReadOnlyList<Actor> Order { get; }
        internal Actor Current { get; }
        internal int Charge { get; }
        internal int Round { get; }
        internal Move BlockedOpener { get; }
        internal Outcome Result { get; }
        internal bool MarkActive { get; }
        internal OverloadPhase Overload { get; }
    }

    internal readonly struct ReviewStep
    {
        internal ReviewStep(ReviewState before, Move move, ReviewState after)
        {
            Before = before;
            Move = move;
            After = after;
        }

        internal ReviewState Before { get; }
        internal Move Move { get; }
        internal ReviewState After { get; }
    }

    // These tables are immutable and contain no per-play state.
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed class Mission
    {
        private static readonly IReadOnlyList<Actor> InitialOrder =
            Array.AsReadOnly(new[] { Actor.Lucid, Actor.Aria, Actor.Warden, Actor.Raven });
        // Delay moves Warden back one slot. Bypass moves Raven forward one slot.
        private static readonly IReadOnlyList<Actor> Reordered =
            Array.AsReadOnly(new[] { Actor.Lucid, Actor.Aria, Actor.Raven, Actor.Warden });
        private static readonly IReadOnlyList<Actor> RavenFirst =
            Array.AsReadOnly(new[] { Actor.Lucid, Actor.Raven, Actor.Aria, Actor.Warden });
        private static readonly IReadOnlyList<Move> LucidChoices =
            Array.AsReadOnly(new[] { Move.Delay, Move.Bypass, Move.Pass });
        private static readonly IReadOnlyList<Move> AriaChoices =
            Array.AsReadOnly(new[] { Move.Observe, Move.Attack });
        private static readonly IReadOnlyList<Move> RavenChoices =
            Array.AsReadOnly(new[] { Move.Suppress, Move.Attack });
        private static readonly IReadOnlyList<Move> NoMoves = Array.AsReadOnly(Array.Empty<Move>());
        private static readonly IReadOnlyList<Move> SampleOpeners =
            Array.AsReadOnly(new[] { Move.Delay, Move.Bypass, Move.Delay });

        private int turnIndex;
        private int selectedRevision;
        private Move counteredOpener;
        private readonly List<ReviewStep> reviewSteps = new List<ReviewStep>();

        public Mission()
        {
            ReviewSteps = reviewSteps.AsReadOnly();
        }

        internal IReadOnlyList<ReviewStep> ReviewSteps { get; }
        public Actor Current => Result == Outcome.Active ? Order[turnIndex] : Actor.None;
        public Outcome Result { get; private set; } = Outcome.Active;
        public int Revision { get; private set; }
        public int Charge { get; private set; } = 1;
        public Move Selected { get; private set; }
        public IReadOnlyList<Actor> Order { get; private set; } = InitialOrder;
        public IReadOnlyList<Actor> DisplayOrder => DelaysRecovery(Selected) ? Reordered
            : Target == Actor.None ? Order : OrderFor(Selected);
        public Actor Target => Selected switch
        {
            Move.Delay => Actor.Warden,
            Move.Bypass => Actor.Raven,
            _ => Actor.None
        };

        public IReadOnlyList<Move> Choices => Current switch
        {
            Actor.Lucid => LucidChoices,
            Actor.Aria => AriaChoices,
            Actor.Raven => RavenChoices,
            _ => NoMoves
        };

        public IReadOnlyList<Move> History { get; private set; } = NoMoves;
        public bool CanSuppress
        {
            get
            {
                if (ShieldUp || Current != Actor.Raven)
                    return false;
                if (SixthOperation)
                    return Overload == OverloadPhase.Vulnerable;
                if (FifthOperation)
                    return MarkActive;

                Move lastMove = History[History.Count - 1];
                return ThirdOperation || FourthOperation
                    ? (ThirdFinalRound || FourthFinalRound) && lastMove == Move.Attack
                    : lastMove == Move.Observe;
            }
        }

        public bool SecondOperation { get; private set; }
        public bool ShieldUp => SecondOperation && counteredOpener == Move.None;
        public Move BlockedOpener => DelayResisted || FourthFinalRound || FifthFinalRound ? Move.Delay
            : ThirdFinalRound ? Move.Bypass : counteredOpener;
        public bool CanSwitchOperation => !Training && !ThirdOperation && !FourthOperation && !FifthOperation
            && !SixthOperation && CanChangeOperation;
        private bool CanChangeOperation => History.Count == 0 || Result != Outcome.Active;

        public bool SwitchOperation()
        {
            if (!CanSwitchOperation)
                return false;

            SecondOperation = !SecondOperation;
            Restart();
            return true;
        }

        public bool ThirdOperation { get; private set; }
        public bool ThirdFinalRound { get; private set; }

        public bool SwitchThirdOperation()
        {
            if (Training || SecondOperation || FourthOperation || FifthOperation || SixthOperation || !CanChangeOperation)
                return false;

            ThirdOperation = !ThirdOperation;
            Restart();
            return true;
        }

        public bool FourthOperation { get; private set; }
        public bool FourthFinalRound { get; private set; }

        public bool SwitchFourthOperation()
        {
            if (Training || SecondOperation || ThirdOperation || FifthOperation || SixthOperation || !CanChangeOperation)
                return false;

            FourthOperation = !FourthOperation;
            Restart();
            return true;
        }

        public bool FifthOperation { get; private set; }
        public bool FifthFinalRound { get; private set; }
        public bool MarkActive { get; private set; }

        public bool SwitchFifthOperation()
        {
            if (Training || SecondOperation || ThirdOperation || FourthOperation || SixthOperation || !CanChangeOperation)
                return false;

            FifthOperation = !FifthOperation;
            Restart();
            return true;
        }

        public bool SixthOperation { get; private set; }
        public bool SixthFinalRound { get; private set; }
        public OverloadPhase Overload { get; private set; }

        public bool SwitchSixthOperation()
        {
            if (Training || SecondOperation || ThirdOperation || FourthOperation || FifthOperation || !CanChangeOperation)
                return false;

            SixthOperation = !SixthOperation;
            Restart();
            return true;
        }

        internal bool CanAdvanceOperation => !Training && !SixthOperation && Result == Outcome.Win;

        internal bool AdvanceOperation()
        {
            if (!CanAdvanceOperation)
                return false;

            SixthOperation = FifthOperation;
            FifthOperation = FourthOperation;
            FourthOperation = ThirdOperation;
            ThirdOperation = SecondOperation;
            SecondOperation = !ThirdOperation && !FourthOperation && !FifthOperation && !SixthOperation;
            Restart();
            return true;
        }

        public bool Training { get; private set; }
        public IReadOnlyList<Move> RecentOpeners { get; private set; } = NoMoves;
        public int SampleCount { get; private set; }
        public bool DelayResisted => Training && RecentOpeners.Count(move => move == Move.Delay) >= 2;
        public bool CanSwitchMode => !SecondOperation && !ThirdOperation && !FourthOperation && !FifthOperation && !SixthOperation &&
            (Current == Actor.Lucid || Result != Outcome.Active);

        public bool SwitchMode()
        {
            if (!CanSwitchMode)
                return false;

            Training = !Training;
            RecentOpeners = Training ? SampleOpeners : NoMoves;
            SampleCount = Training ? SampleOpeners.Count : 0;
            Restart();
            return true;
        }

        public bool Pick(Move move)
        {
            Cancel();
            if (!CanPlay(move))
                return false;

            Selected = move;
            selectedRevision = Revision;
            return true;
        }

        public bool Confirm() => Selected != Move.None && Commit(Selected, selectedRevision);

        public void Cancel() => Selected = Move.None;

        public bool Commit(Move move, int expectedRevision)
        {
            if (expectedRevision != Revision || !CanPlay(move))
                return false;

            ReviewState before = CaptureReviewState();
            bool breaksShield = ShieldUp && Current == Actor.Raven && move == Move.Attack
                && History[History.Count - 1] == Move.Attack;
            bool marksWeakness = ThirdOperation && !ThirdFinalRound && Current == Actor.Aria
                && move == Move.Observe && History.Count == 2
                && History[0] == Move.Bypass && History[1] == Move.Attack;
            bool startsTransmission = FourthOperation && !FourthFinalRound && Current == Actor.Aria
                && move == Move.Observe && History[0] == Move.Pass;
            bool removesDecoy = FifthOperation && !FifthFinalRound && Current == Actor.Raven
                && move == Move.Attack && History.Count == 2 && History[0] == Move.Delay && History[1] == Move.Observe;
            bool startsOverload = Overload == OverloadPhase.Exposed && Current == Actor.Aria && move == Move.Attack;
            bool exposesWarden = SixthOperation && !SixthFinalRound && Current == Actor.Raven
                && move == Move.Attack && History.Count == 1 && History[0] == Move.Bypass;
            bool delaysRecovery = DelaysRecovery(move);
            if (MarkActive && (Current == Actor.Aria || (Current == Actor.Raven && move == Move.Attack)))
                MarkActive = false;
            Cancel();
            var history = new List<Move>(History) { move };
            if (IsReorder(move))
            {
                Order = OrderFor(move);
                Charge--;
                if (SixthFinalRound)
                    Overload = OverloadPhase.Rebooted;
            }
            else if (exposesWarden)
                Overload = OverloadPhase.Exposed;
            else if (delaysRecovery)
            {
                Order = Reordered;
                Overload = OverloadPhase.Vulnerable;
            }

            if (breaksShield || marksWeakness || startsTransmission || removesDecoy || startsOverload)
            {
                if (marksWeakness)
                    ThirdFinalRound = true;
                else if (startsTransmission)
                    FourthFinalRound = true;
                else if (removesDecoy)
                {
                    FifthFinalRound = true;
                    MarkActive = true;
                }
                else if (startsOverload)
                {
                    SixthFinalRound = true;
                    Overload = OverloadPhase.Offline;
                }
                else
                    counteredOpener = History[0];
                turnIndex = 0;
                Order = InitialOrder;
                Charge = 1;
            }
            else if (move == Move.Suppress)
            {
                Result = Outcome.Win;
            }
            else
            {
                turnIndex++;
                if (Current == Actor.Warden)
                {
                    history.Add(Move.Close);
                    Result = Outcome.Loss;
                }
            }

            History = history.AsReadOnly();
            // Capture this attempt's lock before training selects a lock for the next attempt.
            reviewSteps.Add(new ReviewStep(before, move, CaptureReviewState()));
            if (Training && Result != Outcome.Active)
            {
                // Both outcomes count. Replace the oldest opener only after an attempt ends.
                RecentOpeners = Array.AsReadOnly(new[] { RecentOpeners[1], RecentOpeners[2], History[0] });
                if (SampleCount > 0)
                    SampleCount--;
            }
            Revision++;
            return true;
        }

        public void Restart()
        {
            Cancel();
            turnIndex = 0;
            Order = InitialOrder;
            Charge = 1;
            Result = Outcome.Active;
            History = NoMoves;
            reviewSteps.Clear();
            counteredOpener = Move.None;
            ThirdFinalRound = false;
            FourthFinalRound = false;
            FifthFinalRound = false;
            SixthFinalRound = false;
            MarkActive = false;
            Overload = OverloadPhase.None;
            Revision++;
        }

        internal ReviewState CaptureReviewState()
        {
            bool finalRound = ThirdFinalRound || FourthFinalRound || FifthFinalRound || SixthFinalRound
                || (SecondOperation && !ShieldUp);
            return new ReviewState(Order, Current, Charge, finalRound ? 2 : 1, BlockedOpener, Result, MarkActive, Overload);
        }

        internal bool CanPlay(Move move) => Choices.Contains(move)
            && (!IsReorder(move) || Charge > 0)
            && move != BlockedOpener
            && (move != Move.Suppress || CanSuppress);

        private static bool IsReorder(Move move) => move == Move.Delay || move == Move.Bypass;

        private bool DelaysRecovery(Move move) => move == Move.Observe && Overload == OverloadPhase.Offline
            && Current == Actor.Aria;

        private IReadOnlyList<Actor> OrderFor(Move move) =>
            (ThirdOperation || FifthOperation || SixthOperation) && move == Move.Bypass ? RavenFirst : Reordered;
    }
}
