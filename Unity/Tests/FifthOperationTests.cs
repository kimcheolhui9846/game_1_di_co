using System;
using System.Collections.Generic;
using System.Linq;
using Reorder;

internal static class FifthOperationTests
{
    private static readonly Actor[] NormalOrder = { Actor.Lucid, Actor.Aria, Actor.Warden, Actor.Raven };
    private static readonly Actor[] RavenFirst = { Actor.Lucid, Actor.Raven, Actor.Aria, Actor.Warden };

    public static void Run()
    {
        AdvanceFromFourthWin();
        PreviewAndCommitRoundTransition();
        RavenAttackExpiresMark();
        AriaActionExpiresMark();
        RestartAndSwitchGuards();
        EnumerateRoutes();
        Console.WriteLine("PASS OP05: 10 routes (1 win, 9 losses), preview, mark expiry, immutable review and mode guards");
    }

    private static void AdvanceFromFourthWin()
    {
        var mission = new Mission();
        Check(mission.SwitchFourthOperation(), "enter operation 04");
        Play(mission, Move.Delay, Move.Observe, Move.Attack);
        Check(mission.Result == Outcome.Loss && !mission.CanAdvanceOperation && !mission.AdvanceOperation(),
            "operation 04 loss cannot advance");
        mission.Restart();
        Play(mission, Move.Pass, Move.Observe, Move.Bypass, Move.Attack, Move.Suppress);
        Check(mission.Result == Outcome.Win, "operation 04 victory");
        Check(mission.CanAdvanceOperation && mission.AdvanceOperation(), "operation 04 victory advances to operation 05");
        Check(mission.FifthOperation && !mission.FourthOperation && !mission.FifthFinalRound && !mission.MarkActive
            && mission.Result == Outcome.Active && mission.History.Count == 0 && mission.ReviewSteps.Count == 0,
            "campaign advance starts a fresh operation 05 attempt");
        Play(mission, Move.Delay, Move.Observe, Move.Attack, Move.Bypass, Move.Suppress);
        Check(mission.Result == Outcome.Win && mission.CanAdvanceOperation && mission.AdvanceOperation()
            && mission.SixthOperation && !mission.FifthOperation, "normal operation 05 advances to 06");
    }

    private static void PreviewAndCommitRoundTransition()
    {
        var mission = Start();
        Check(mission.Pick(Move.Bypass) && mission.Target == Actor.Raven && mission.DisplayOrder.SequenceEqual(RavenFirst)
            && mission.Order.SequenceEqual(NormalOrder), "round one Bypass previews Raven ahead of Aria");
        mission.Cancel();
        Play(mission, Move.Delay, Move.Observe);
        int revision = mission.Revision;
        Check(mission.Current == Actor.Raven && !mission.CanSuppress && !mission.Pick(Move.Suppress)
            && !mission.Commit(Move.Suppress, revision), "Raven cannot suppress the decoy after Observe");
        Check(mission.Pick(Move.Attack) && !mission.FifthFinalRound && !mission.MarkActive && mission.Revision == revision,
            "previewing the decoy strike does not start round two");
        mission.Cancel();
        Check(!mission.Confirm() && mission.Pick(Move.Attack) && mission.Confirm(), "only confirming the strike starts round two");
        Check(mission.FifthFinalRound && mission.MarkActive && mission.Current == Actor.Lucid && mission.Charge == 1
            && mission.Order.SequenceEqual(NormalOrder) && mission.BlockedOpener == Move.Delay && mission.Revision == revision + 1
            && mission.History.SequenceEqual(new[] { Move.Delay, Move.Observe, Move.Attack }),
            "round two restores order and charge, adds the mark, and locks Delay");
        ReviewStep transition = mission.ReviewSteps[2];
        Check(transition.Move == Move.Attack && transition.Before.Round == 1 && transition.Before.Current == Actor.Raven
            && transition.Before.Charge == 0 && !transition.Before.MarkActive && transition.Before.BlockedOpener == Move.None
            && transition.After.Round == 2 && transition.After.Current == Actor.Lucid && transition.After.Charge == 1
            && transition.After.MarkActive && transition.After.BlockedOpener == Move.Delay && transition.After.Result == Outcome.Active,
            "the third command's review captures both sides of the phase transition");
        Check(!mission.Confirm() && !mission.Commit(Move.Bypass, revision) && !mission.Pick(Move.Delay)
            && !mission.Commit(Move.Delay, mission.Revision) && mission.ReviewSteps.Count == 3 && mission.MarkActive
            && mission.Revision == revision + 1 && mission.Charge == 1, "stale and blocked input preserve the second-round state");
        Check(mission.Pick(Move.Bypass) && mission.DisplayOrder.SequenceEqual(RavenFirst) && mission.MarkActive
            && mission.Order.SequenceEqual(NormalOrder) && mission.Charge == 1, "Bypass previews the new order with the mark intact");
        mission.Cancel();
        Check(mission.MarkActive && mission.DisplayOrder.SequenceEqual(NormalOrder), "cancel preserves the marked target");
        Play(mission, Move.Bypass);
        Check(mission.Order.SequenceEqual(RavenFirst) && mission.Current == Actor.Raven && mission.MarkActive && mission.CanSuppress,
            "Raven can suppress the marked target before Aria acts");
        Check(mission.Pick(Move.Suppress) && mission.Result == Outcome.Active && mission.MarkActive && mission.ReviewSteps.Count == 4,
            "previewing Suppress leaves the outcome and mark untouched");
        Check(mission.Confirm() && mission.Result == Outcome.Win && mission.History.Count == 5 && mission.ReviewSteps.Count == 5,
            "Suppress wins immediately before Aria acts");
        var savedOrder = (IList<Actor>)transition.After.Order;
        Check(savedOrder.IsReadOnly, "recorded order is exposed read-only");
        mission.Restart();
        Check(transition.After.MarkActive && transition.After.Order.SequenceEqual(NormalOrder)
            && transition.Before.Order.SequenceEqual(new[] { Actor.Lucid, Actor.Aria, Actor.Raven, Actor.Warden }),
            "later commits and restart preserve captured review values");
    }

    private static void RavenAttackExpiresMark()
    {
        var mission = Start();
        Play(mission, Move.Delay, Move.Observe, Move.Attack, Move.Bypass);
        int revision = mission.Revision;
        Check(mission.Pick(Move.Attack) && mission.MarkActive && mission.CanSuppress && mission.Revision == revision,
            "Raven's attack preview keeps the mark");
        mission.Cancel();
        Check(mission.MarkActive && mission.CanSuppress, "canceling the attack keeps Suppress available");
        Play(mission, Move.Attack);
        ReviewStep attack = mission.ReviewSteps[4];
        Check(mission.Current == Actor.Aria && mission.Result == Outcome.Active && !mission.MarkActive && !mission.CanSuppress
            && attack.Before.MarkActive && !attack.After.MarkActive, "confirming Raven's attack expires the mark before Aria's turn");
        Play(mission, Move.Observe);
        Check(mission.Result == Outcome.Loss && !mission.MarkActive && mission.History.Last() == Move.Close,
            "observing again cannot restore an expired mark");
    }

    private static void AriaActionExpiresMark()
    {
        foreach (Move action in new[] { Move.Observe, Move.Attack })
        {
            var mission = Start();
            Play(mission, Move.Delay, Move.Observe, Move.Attack, Move.Pass);
            Check(mission.Pick(action) && mission.Current == Actor.Aria && mission.MarkActive && !mission.CanSuppress,
                "Aria's preview after Pass maintains the mark");
            Check(mission.Confirm() && mission.Result == Outcome.Loss && !mission.MarkActive && mission.History.Last() == Move.Close,
                "Aria's action after Pass expires the mark and closes before Raven acts");
            Check(mission.ReviewSteps[4].Before.MarkActive && !mission.ReviewSteps[4].After.MarkActive,
                "Aria's expiry is captured in review");
        }
    }

    private static void RestartAndSwitchGuards()
    {
        var mission = new Mission();
        Check(mission.SwitchMode() && !mission.SwitchFifthOperation() && mission.SwitchMode()
            && mission.SwitchOperation() && !mission.SwitchFifthOperation() && mission.SwitchOperation()
            && mission.SwitchThirdOperation() && !mission.SwitchFifthOperation() && mission.SwitchThirdOperation()
            && mission.SwitchFourthOperation() && !mission.SwitchFifthOperation() && mission.SwitchFourthOperation(),
            "OP05 entry requires leaving the current mode first");
        Play(mission, Move.Pass);
        Check(!mission.SwitchFifthOperation(), "OP05 cannot interrupt an active OP01 attempt");

        mission = Start();
        Check(!mission.CanSwitchMode && !mission.CanSwitchOperation && !mission.SwitchMode() && !mission.SwitchOperation()
            && !mission.SwitchThirdOperation() && !mission.SwitchFourthOperation(), "OP05 excludes the other modes");
        Play(mission, Move.Delay, Move.Observe, Move.Attack);
        int revision = mission.Revision;
        Check(!mission.SwitchFifthOperation() && mission.MarkActive && mission.Revision == revision,
            "OP05 cannot be left while the second round is active");
        Check(mission.Pick(Move.Bypass), "prepare a preview before restart");
        mission.Restart();
        Check(mission.FifthOperation && !mission.FifthFinalRound && !mission.MarkActive && !mission.Confirm()
            && !mission.Commit(Move.Bypass, revision) && mission.History.Count == 0 && mission.ReviewSteps.Count == 0
            && mission.Order.SequenceEqual(NormalOrder) && mission.Charge == 1 && mission.BlockedOpener == Move.None,
            "restart resets the round, mark, locks, history, review, selection, and revision");
        Play(mission, Move.Bypass, Move.Attack, Move.Observe);
        Check(mission.Result == Outcome.Loss && !mission.FifthFinalRound && !mission.MarkActive
            && mission.SwitchFifthOperation(), "round one Observe after Bypass never marks, and a completed attempt can be left");
        Check(!mission.FifthOperation && !mission.FifthFinalRound && !mission.MarkActive && mission.History.Count == 0,
            "leaving OP05 returns to a fresh OP01 state");
    }

    private static void EnumerateRoutes()
    {
        var wins = new List<string>();
        var firstRoundLosses = new List<int>();
        var finalRoundLosses = new List<int>();
        Visit(Array.Empty<Move>());
        Check(wins.SequenceEqual(new[] { "Delay Observe Attack Bypass Suppress" }), "only Bypass into Suppress wins after the decoy strike");
        Check(firstRoundLosses.Count == 5 && finalRoundLosses.Count == 4 && finalRoundLosses.Max() == 6,
            "OP05 has five first-round losses and four final-round losses, up to six commands");

        void Visit(Move[] commands)
        {
            var mission = Start();
            Play(mission, commands);
            if (mission.Result != Outcome.Active)
            {
                string route = string.Join(" ", commands);
                bool won = mission.Result == Outcome.Win;
                var expectedHistory = won ? commands : commands.Append(Move.Close);
                Check(mission.History.SequenceEqual(expectedHistory) && mission.Revision == commands.Length + 1
                    && mission.ReviewSteps.Count == commands.Length, "history and review match confirmed commands: " + route);
                Check(mission.Current == Actor.None && !mission.CanSuppress && !mission.Commit(Move.Suppress, mission.Revision),
                    "terminal input remains blocked: " + route);
                if (won)
                    wins.Add(route);
                else if (mission.FifthFinalRound)
                    finalRoundLosses.Add(commands.Length);
                else
                    firstRoundLosses.Add(commands.Length);
                return;
            }

            Check(commands.Length < 6, "OP05 has at most six commands");
            var legal = mission.Choices.Where(mission.Pick).ToArray();
            Check(legal.Length > 0, "every active OP05 turn has a legal move");
            foreach (Move move in legal)
                Visit(commands.Append(move).ToArray());
        }
    }

    private static Mission Start()
    {
        var mission = new Mission();
        Check(mission.SwitchFifthOperation() && mission.FifthOperation && !mission.FifthFinalRound && !mission.MarkActive,
            "start OP05 in round one with no mark");
        return mission;
    }

    private static void Play(Mission mission, params Move[] moves)
    {
        foreach (Move move in moves)
            Check(mission.Pick(move) && mission.Confirm(), "confirm " + move);
    }

    private static void Check(bool condition, string explanation)
    {
        if (!condition)
            throw new InvalidOperationException(explanation);
    }
}
