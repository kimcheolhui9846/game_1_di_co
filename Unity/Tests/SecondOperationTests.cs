using System;
using System.Collections.Generic;
using System.Linq;
using Reorder;

internal static class SecondOperationTests
{
    private static readonly Actor[] InitialOrder = { Actor.Lucid, Actor.Aria, Actor.Warden, Actor.Raven };
    private static readonly Actor[] Reordered = { Actor.Lucid, Actor.Aria, Actor.Raven, Actor.Warden };

    public static void Run()
    {
        EarlyLoss(Move.Pass, Move.Attack);
        EarlyLoss(Move.Pass, Move.Observe);
        EarlyLoss(Move.Delay, Move.Observe, Move.Attack);
        EarlyLoss(Move.Bypass, Move.Observe, Move.Attack);
        foreach (Move opener in new[] { Move.Delay, Move.Bypass })
        {
            Move other = OtherOpener(opener);
            SecondPhaseRoute(opener, Outcome.Loss, Move.Pass, Move.Attack);
            SecondPhaseRoute(opener, Outcome.Loss, Move.Pass, Move.Observe);
            SecondPhaseRoute(opener, Outcome.Loss, other, Move.Attack, Move.Attack);
            SecondPhaseRoute(opener, Outcome.Loss, other, Move.Observe, Move.Attack);
            SecondPhaseRoute(opener, Outcome.Win, other, Move.Observe, Move.Suppress);
            RejectCounteredOpenerAndRestart(opener);
        }

        SwitchOperationsAndTraining();
        BarrierBreakKeepsRavenMotionAndSound();
        Console.WriteLine("PASS OP02: 14 routes (2 wins, 12 losses), phase transition, opener locks, control isolation, motion and cues");
    }

    private static void EarlyLoss(params Move[] moves)
    {
        var mission = StartOperation();
        Play(mission, moves[0]);
        bool passed = moves[0] == Move.Pass;
        Check(mission.Current == Actor.Aria && mission.ShieldUp && mission.Charge == (passed ? 1 : 0)
            && mission.Order.SequenceEqual(passed ? InitialOrder : Reordered), "phase I opener sets the committed order");
        Play(mission, moves[1]);
        if (moves.Length == 3)
        {
            Check(mission.Current == Actor.Raven && !mission.CanSuppress, "Observe cannot expose the shield");
            Check(mission.Pick(Move.Attack), "arm Raven Attack in phase I");
            Check(!mission.Commit(Move.Suppress, mission.Revision) && mission.Selected == Move.Attack,
                "a direct shielded Suppress leaves the selection intact");
            Check(!mission.Pick(Move.Suppress) && !mission.Confirm(), "a shielded Suppress pick disarms Attack");
            Play(mission, Move.Attack);
        }

        Check(mission.ShieldUp && mission.BlockedOpener == Move.None, "early loss leaves the shield and has no lock");
        CheckResult(mission, Outcome.Loss, moves);
        int revision = mission.Revision;
        mission.Restart();
        CheckFresh(mission, true, revision + 1);
    }

    private static void SecondPhaseRoute(Move opener, Outcome outcome, params Move[] moves)
    {
        var mission = StartOperation();
        Play(mission, opener, Move.Attack, Move.Attack);
        Check(mission.Current == Actor.Lucid && mission.Charge == 1 && mission.Order.SequenceEqual(InitialOrder)
            && mission.Selected == Move.None && mission.Result == Outcome.Active && !mission.ShieldUp,
            opener + " starts phase II fresh at Lucid");
        var firstPhase = new[] { opener, Move.Attack, Move.Attack };
        Check(mission.History.SequenceEqual(firstPhase), "barrier break preserves all three confirmed actions");
        Check(mission.History is IList<Move> history && history.IsReadOnly, "phase I history is read-only");
        Play(mission, moves);
        Check(!mission.ShieldUp && mission.BlockedOpener == opener, "phase II lock survives its result");
        CheckResult(mission, outcome, firstPhase.Concat(moves).ToArray());
        int revision = mission.Revision;
        Check(mission.CanSwitchOperation && mission.SwitchOperation(), "phase II result can leave OP02");
        CheckFresh(mission, false, revision + 1);
    }

    private static void RejectCounteredOpenerAndRestart(Move countered)
    {
        var mission = StartOperation();
        Play(mission, countered, Move.Attack);
        int beforeBreak = mission.Revision;
        Play(mission, Move.Attack);
        int revision = mission.Revision;
        Move other = OtherOpener(countered);
        Check(mission.BlockedOpener == countered && mission.Choices.Contains(countered),
            "phase II shows the countered opener");
        Check(mission.Pick(other) && mission.DisplayOrder.SequenceEqual(Reordered)
            && mission.Order.SequenceEqual(InitialOrder), "the available opener previews the reorder");
        Check(!mission.Commit(other, beforeBreak) && mission.Selected == other, "the break invalidates an earlier revision");
        Check(!mission.Commit(countered, revision) && mission.Selected == other, "direct countered opener leaves preview intact");
        Check(!mission.CanSwitchOperation && !mission.SwitchOperation() && !mission.CanSwitchMode && !mission.SwitchMode()
            && mission.Selected == other, "phase II Lucid cannot switch operation or training");
        Check(!mission.Pick(countered) && !mission.Confirm() && mission.DisplayOrder.SequenceEqual(InitialOrder),
            "the countered pick clears the available opener's preview");
        Check(mission.Revision == revision && mission.History.SequenceEqual(new[] { countered, Move.Attack, Move.Attack })
            && mission.Charge == 1 && mission.Current == Actor.Lucid && !mission.ShieldUp,
            "rejected actions leave phase II state intact");
        Check(mission.Pick(other), "the available opener remains legal");
        mission.Restart();
        CheckFresh(mission, true, revision + 1);
        Check(mission.Pick(countered), "retry clears the lock on the old opener");
    }

    private static void SwitchOperationsAndTraining()
    {
        var mission = new Mission();
        CheckFresh(mission, false, 0);
        Play(mission, Move.Delay);
        Check(mission.Pick(Move.Observe) && !mission.CanSwitchOperation && !mission.SwitchOperation()
            && mission.Selected == Move.Observe && mission.Revision == 1 && mission.Current == Actor.Aria,
            "normal OP01 after first confirmation rejects operation switch");
        Play(mission, Move.Observe, Move.Suppress);
        Check(mission.CanSwitchOperation && mission.SwitchOperation(), "OP01 result can enter OP02");
        CheckFresh(mission, true, 4);
        Check(!mission.CanSwitchMode && !mission.SwitchMode() && mission.Revision == 4, "OP02 rejects training");
        Check(mission.Pick(Move.Delay) && mission.CanSwitchOperation && mission.SwitchOperation(),
            "OP02 before confirm accepts operation switch during a preview");
        CheckFresh(mission, false, 5);
        Check(!mission.Commit(Move.Delay, 4), "operation switch invalidates the previous revision");
        Check(mission.CanSwitchMode && mission.SwitchMode() && mission.Training && mission.DelayResisted
            && mission.BlockedOpener == Move.Delay && mission.SampleCount == 3 && mission.Revision == 6
            && mission.RecentOpeners.SequenceEqual(new[] { Move.Delay, Move.Bypass, Move.Delay }),
            "OP01 starts training with only its seed openers after OP02");
        Check(mission.Pick(Move.Bypass) && !mission.CanSwitchOperation && !mission.SwitchOperation()
            && mission.Selected == Move.Bypass && mission.Training && mission.Revision == 6,
            "training cannot switch operation during preview");
        Play(mission, Move.Bypass, Move.Observe, Move.Suppress);
        Check(!mission.CanSwitchOperation && !mission.SwitchOperation() && mission.Result == Outcome.Win
            && mission.Training && mission.BlockedOpener == Move.None && mission.Revision == 9,
            "training result cannot switch operation and no longer resists Delay");
        Check(mission.SwitchMode(), "leave training in OP01");
        CheckFresh(mission, false, 10);

        Check(mission.Pick(Move.Bypass) && mission.CanSwitchOperation && mission.SwitchOperation(),
            "normal OP01 preview can switch to OP02");
        CheckFresh(mission, true, 11);
        Play(mission, Move.Pass);
        Check(mission.Pick(Move.Attack) && !mission.CanSwitchOperation && !mission.SwitchOperation()
            && mission.Selected == Move.Attack && mission.Revision == 12 && mission.Current == Actor.Aria
            && mission.ShieldUp, "OP02 after the first confirmation rejects operation switch");
        Play(mission, Move.Attack);
        Check(!mission.CanSwitchMode && !mission.SwitchMode(), "OP02 early loss also rejects training");
        Check(mission.CanSwitchOperation && mission.SwitchOperation(), "OP02 early loss can return to OP01");
        CheckFresh(mission, false, 14);
    }

    private static void BarrierBreakKeepsRavenMotionAndSound()
    {
        var mission = StartOperation();
        var motion = new CombatMotion();
        var cues = new CombatCues();
        Play(mission, Move.Delay, Move.Attack);
        int beforeBreak = mission.Revision;
        Check(mission.Pick(Move.Attack) && motion.Confirm(mission, 0f), "motion confirms Raven's barrier break");
        int revision = mission.Revision;
        Check(revision == beforeBreak + 1 && mission.Result == Outcome.Active && !mission.ShieldUp,
            "the barrier break is one action and leaves the operation active");
        Check(cues.Start(Move.Attack, mission.Result, revision, 0f) == Cue.Confirm, "barrier break acknowledges immediately");
        const float contact = 0.72f * 0.46f;
        var frame = motion.Sample(revision, contact);
        Check(frame.Active && frame.Source == Actor.Raven && frame.Action == Move.Attack && frame.Impact > 0.99f,
            "Raven's attack still reaches contact after the new Lucid turn starts");
        Check(cues.Poll(revision, 0f) == Cue.None && cues.Poll(revision, contact) == Cue.Block
            && cues.Poll(revision, 0.56f) == Cue.None && cues.Poll(revision, 0.89f) == Cue.None,
            "the barrier break plays Block without a terminal cue");
    }

    private static Mission StartOperation()
    {
        var mission = new Mission();
        Check(mission.CanSwitchOperation && mission.SwitchOperation(), "a fresh mission can switch to OP02");
        CheckFresh(mission, true, 1);
        return mission;
    }

    private static void CheckFresh(Mission mission, bool second, int revision) =>
        Check(mission.SecondOperation == second && mission.ShieldUp == second && mission.BlockedOpener == Move.None
            && mission.CanSwitchOperation && mission.Current == Actor.Lucid && mission.Result == Outcome.Active
            && mission.Order.SequenceEqual(InitialOrder) && mission.DisplayOrder.SequenceEqual(InitialOrder)
            && mission.Selected == Move.None && mission.Target == Actor.None && mission.Charge == 1 && !mission.Confirm()
            && mission.History.Count == 0 && mission.Revision == revision && !mission.Training
            && mission.RecentOpeners.Count == 0 && mission.SampleCount == 0, "fresh operation state");

    private static void CheckResult(Mission mission, Outcome outcome, Move[] moves)
    {
        IEnumerable<Move> history = outcome == Outcome.Loss ? moves.Concat(new[] { Move.Close }) : moves;
        Check(mission.Result == outcome && mission.Current == Actor.None && mission.Choices.Count == 0
            && mission.History.SequenceEqual(history) && mission.Revision == moves.Length + 1,
            string.Join(" / ", moves) + " reaches " + outcome + " with the expected history");
        Check(mission.SecondOperation && !mission.Training && mission.RecentOpeners.Count == 0 && mission.SampleCount == 0,
            "OP02 results leave training history empty");
    }

    private static Move OtherOpener(Move opener) => opener == Move.Delay ? Move.Bypass : Move.Delay;

    private static void Play(Mission mission, params Move[] moves)
    {
        foreach (Move move in moves)
        {
            int revision = mission.Revision;
            Check(mission.Pick(move) && mission.Confirm() && mission.Revision == revision + 1
                && !mission.Confirm(), mission.Current + " confirms " + move + " once");
        }
    }

    private static void Check(bool condition, string explanation)
    {
        if (!condition)
            throw new InvalidOperationException(explanation);
    }
}
