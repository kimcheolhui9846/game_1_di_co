using System;
using System.Collections.Generic;
using System.Linq;
using Reorder;

public static class ReviewTests
{
    public static void Run()
    {
        CheckRoutes(() => new Mission(), 8, "OP01");
        CheckRoutes(() => Enter(mission => mission.SwitchOperation()), 14, "OP02");
        CheckRoutes(() => Enter(mission => mission.SwitchThirdOperation()), 10, "OP03");
        CheckRoutes(() => Enter(mission => mission.SwitchFourthOperation()), 10, "OP04");
        CheckRoutes(() => Enter(mission => mission.SwitchFifthOperation()), 10, "OP05");
        CheckRoutes(() => Enter(mission => mission.SwitchSixthOperation()), 12, "OP06");
        CheckRoutes(() => Training(Move.Delay), 5, "resisted training");
        CheckRoutes(() => Training(Move.None), 8, "unresisted training");
        TrainingRolloverKeepsPlayedLock();
        RejectedCommandsDoNotRecord();
        ResetAndOperationAdvanceClearReview();
        Console.WriteLine("PASS review: 64 standard routes, 13 training routes, rollover locks, immutable snapshots, rejected inputs and resets");
    }

    private static void CheckRoutes(Func<Mission> start, int expectedRoutes, string label)
    {
        int routes = Explore(Array.Empty<Move>());
        Check(routes == expectedRoutes, $"{label}: expected {expectedRoutes} terminal routes, got {routes}");

        int Explore(Move[] path)
        {
            Mission mission = start();
            string route = label + " " + string.Join(" ", path);
            Check(mission.ReviewSteps.Count == 0, route + " fresh review");
            var expected = new List<(Move Move, Action<ReviewState, string> Before, Action<ReviewState, string> After)>();

            foreach (Move move in path)
            {
                Move beforeLock = mission.BlockedOpener;
                var checkBefore = ExpectState(mission, beforeLock);
                Check(mission.Commit(move, mission.Revision), route + " accepts " + move);
                Move afterLock = mission.Training ? beforeLock : mission.BlockedOpener;
                expected.Add((move, checkBefore, ExpectState(mission, afterLock)));
                Check(mission.ReviewSteps.Count == expected.Count, route + " appends a step for " + move);
            }

            for (int index = 0; index < expected.Count; index++)
            {
                ReviewStep actual = mission.ReviewSteps[index];
                Check(actual.Move == expected[index].Move, $"{route}: move {index + 1}");
                expected[index].Before(actual.Before, $"{route}: before {index + 1}");
                expected[index].After(actual.After, $"{route}: after {index + 1}");
            }

            if (mission.Result != Outcome.Active)
            {
                Check(mission.History.Count == path.Length + (mission.Result == Outcome.Loss ? 1 : 0),
                    route + " closure is part of the final step");
                return 1;
            }

            Check(path.Length < 6, route + " remains active after six commands");
            Move[] choices = mission.Choices.ToArray();
            int terminalRoutes = 0;
            foreach (Move move in choices)
            {
                if (mission.Pick(move))
                    terminalRoutes += Explore(path.Append(move).ToArray());
            }
            Check(terminalRoutes > 0, route + " has a legal continuation");
            return terminalRoutes;
        }
    }

    private static void TrainingRolloverKeepsPlayedLock()
    {
        CheckRollover(Move.Delay, Move.Bypass, Move.Observe, Move.Suppress, Move.None);
        CheckRollover(Move.None, Move.Delay, Move.Attack, Move.Attack, Move.Delay);
    }

    private static void CheckRollover(Move playedLock, Move opener, Move aria, Move raven, Move nextLock)
    {
        Mission mission = Training(playedLock);
        Play(mission, opener, aria, raven);
        var samples = mission.RecentOpeners.ToArray();
        int sampleCount = mission.SampleCount;
        int revision = mission.Revision;
        Check(mission.BlockedOpener == nextLock, "live training advances to the next lock");
        for (int visit = 0; visit < 2; visit++)
        {
            foreach (ReviewStep step in mission.ReviewSteps)
                Check(step.Before.BlockedOpener == playedLock && step.After.BlockedOpener == playedLock,
                    "training review retains the played lock at every step");
        }
        Check(mission.RecentOpeners.SequenceEqual(samples) && mission.SampleCount == sampleCount &&
            mission.Revision == revision, "reading training review leaves samples and revision unchanged");
    }

    private static void RejectedCommandsDoNotRecord()
    {
        var mission = new Mission();
        Check(mission.Pick(Move.Delay) && mission.ReviewSteps.Count == 0, "preview does not record");
        mission.Cancel();
        Check(!mission.Confirm() && !mission.Commit(Move.Attack, mission.Revision) && mission.ReviewSteps.Count == 0,
            "cancel and invalid command do not record");

        int earlierRevision = mission.Revision;
        Play(mission, Move.Pass);
        Check(!mission.Commit(Move.Attack, earlierRevision) && mission.ReviewSteps.Count == 1,
            "a stale revision does not record a legal move");
        Play(mission, Move.Observe);
        Check(!mission.Commit(Move.Attack, mission.Revision) && mission.ReviewSteps.Count == 2,
            "terminal input does not record");
        Check(mission.ReviewSteps[1].Move == Move.Observe && mission.ReviewSteps[1].After.Result == Outcome.Loss,
            "automatic closure records a loss on the Observe step");
    }

    private static void ResetAndOperationAdvanceClearReview()
    {
        var mission = new Mission();
        Play(mission, Move.Delay, Move.Observe, Move.Suppress);
        ReviewStep first = mission.ReviewSteps[0];
        Check(first.Before.Order.SequenceEqual(new[] { Actor.Lucid, Actor.Aria, Actor.Warden, Actor.Raven }) &&
            first.After.Order.SequenceEqual(new[] { Actor.Lucid, Actor.Aria, Actor.Raven, Actor.Warden }),
            "confirmed preview records the committed order before and after Delay");
        CheckReadOnly(mission.ReviewSteps, default);
        CheckReadOnly(first.Before.Order, Actor.None);
        CheckReadOnly(first.After.Order, Actor.None);
        mission.Restart();
        Check(mission.ReviewSteps.Count == 0, "restart clears review");
        Play(mission, Move.Bypass, Move.Observe, Move.Suppress);
        Check(first.Move == Move.Delay && first.Before.Current == Actor.Lucid && first.After.Current == Actor.Aria,
            "a captured step remains unchanged across restart and replay");
        Check(mission.AdvanceOperation() && mission.ReviewSteps.Count == 0, "next operation clears review");

        mission = Training(Move.Delay);
        Play(mission, Move.Pass, Move.Attack);
        Check(mission.SwitchMode() && mission.ReviewSteps.Count == 0, "leaving training clears review");
    }

    private static Action<ReviewState, string> ExpectState(Mission mission, Move blockedOpener)
    {
        Actor[] order = mission.Order.ToArray();
        Actor current = mission.Current;
        int charge = mission.Charge;
        bool marked = mission.MarkActive;
        var overload = mission.Overload;
        bool finalRound = mission.SixthFinalRound || mission.FifthFinalRound || mission.ThirdFinalRound || mission.FourthFinalRound ||
            (mission.SecondOperation && !mission.ShieldUp);
        Outcome result = mission.Result;

        return (actual, label) =>
        {
            Check(actual.Order.SequenceEqual(order), label + " order");
            Check(actual.Current == current, label + " current");
            Check(actual.Charge == charge, label + " charge");
            Check(actual.Round == (finalRound ? 2 : 1), label + " round");
            Check(actual.Overload == overload, label + " overload");
            Check(actual.MarkActive == marked, label + " mark");
            Check(actual.BlockedOpener == blockedOpener, label + " lock");
            Check(actual.Result == result, label + " outcome");
        };
    }

    private static Mission Enter(Func<Mission, bool> select)
    {
        var mission = new Mission();
        Check(select(mission), "enter operation or training");
        return mission;
    }

    private static Mission Training(Move expectedLock)
    {
        Mission mission = Enter(game => game.SwitchMode());
        if (expectedLock == Move.None)
        {
            Play(mission, Move.Pass, Move.Attack);
            mission.Restart();
        }
        Check(mission.BlockedOpener == expectedLock, "training setup lock");
        return mission;
    }

    private static void Play(Mission mission, params Move[] moves)
    {
        foreach (Move move in moves)
            Check(mission.Pick(move) && mission.Confirm(), "confirms " + move);
    }

    private static void CheckReadOnly<T>(IReadOnlyList<T> items, T invalid)
    {
        if (items is IList<T> writable)
        {
            try
            {
                writable[0] = invalid;
                throw new InvalidOperationException("Review exposes a writable collection");
            }
            catch (NotSupportedException)
            {
            }
        }
    }

    private static void Check(bool condition, string explanation)
    {
        if (!condition)
            throw new InvalidOperationException(explanation);
    }
}
