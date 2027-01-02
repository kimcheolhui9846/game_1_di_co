using System;
using System.Collections.Generic;
using System.Linq;
using Reorder;

internal static class SixthOperationTests
{
    private static readonly Actor[] NormalOrder = { Actor.Lucid, Actor.Aria, Actor.Warden, Actor.Raven };
    private static readonly Actor[] RavenFirst = { Actor.Lucid, Actor.Raven, Actor.Aria, Actor.Warden };
    private static readonly Actor[] WardenLast = { Actor.Lucid, Actor.Aria, Actor.Raven, Actor.Warden };
    private static readonly Move[] OverloadOpener = { Move.Bypass, Move.Attack, Move.Attack };

    public static void Run()
    {
        AdvanceFromFifthWin();
        PreviewAndCommitOverload();
        ReorderRebootsWarden();
        RestartAndSwitchGuards();
        var losses = EnumerateRoutes();
        int anchors = PracticeRestoresLossAnchors(losses);
        Console.WriteLine($"PASS OP06: 12 routes (1 win, 11 losses), {anchors} losing anchors, previews, reboot and stale input");
    }

    private static void AdvanceFromFifthWin()
    {
        var mission = new Mission();
        Check(mission.SwitchFifthOperation(), "enter operation 05");
        Play(mission, Move.Delay, Move.Observe, Move.Attack, Move.Bypass, Move.Suppress);
        Check(mission.Result == Outcome.Win, "operation 05 victory");
        Check(mission.CanAdvanceOperation && mission.AdvanceOperation(), "operation 05 victory advances to operation 06");
        Check(mission.SixthOperation && !mission.FifthOperation && mission.Result == Outcome.Active
            && mission.History.Count == 0 && mission.ReviewSteps.Count == 0 && mission.Selected == Move.None,
            "advance starts a fresh operation 06");
        Play(mission, OverloadOpener);
        Play(mission, Move.Pass, Move.Observe, Move.Suppress);
        Check(mission.Result == Outcome.Win && !mission.CanAdvanceOperation && !mission.AdvanceOperation(),
            "operation 06 victory ends the campaign");
    }

    private static void PreviewAndCommitOverload()
    {
        var mission = Start();
        Check(mission.Pick(Move.Bypass) && mission.DisplayOrder.SequenceEqual(RavenFirst)
            && mission.Order.SequenceEqual(NormalOrder) && mission.Overload == OverloadPhase.None,
            "Bypass forecasts Raven ahead of Aria without changing the mission");
        Check(mission.Confirm() && mission.Charge == 0 && mission.Current == Actor.Raven
            && !mission.CanSuppress && !mission.CanPlay(Move.Suppress), "first-round Suppress is locked");
        Play(mission, Move.Attack);
        Check(mission.Current == Actor.Aria && mission.Overload == OverloadPhase.Exposed && !mission.SixthFinalRound,
            "Raven's attack exposes the Warden");
        int revision = mission.Revision;
        Check(mission.Pick(Move.Attack) && mission.Revision == revision && !mission.SixthFinalRound
            && mission.Overload == OverloadPhase.Exposed, "the overload attack preview preserves round one");
        mission.Cancel();
        Check(!mission.Confirm() && mission.Pick(Move.Attack) && mission.Confirm(), "only a confirmed second hit starts overload");
        Check(mission.SixthFinalRound && mission.Current == Actor.Lucid && mission.Charge == 1
            && mission.BlockedOpener == Move.None && mission.Order.SequenceEqual(NormalOrder)
            && mission.Overload == OverloadPhase.Offline && mission.Selected == Move.None,
            "round two begins offline with fresh order, charge and selection");
        ReviewStep transition = mission.ReviewSteps.Last();
        Check(transition.Before.Overload == OverloadPhase.Exposed && transition.Before.Round == 1
            && transition.After.Overload == OverloadPhase.Offline && transition.After.Round == 2,
            "review captures both sides of the overload transition");
        Check(!mission.Confirm() && !mission.Commit(Move.Bypass, revision) && mission.Revision == revision + 1,
            "stale round-one input cannot consume the second round's opener");

        Play(mission, Move.Pass);
        revision = mission.Revision;
        Check(mission.Current == Actor.Aria && mission.Overload == OverloadPhase.Offline && mission.Charge == 1,
            "Pass preserves offline status and charge");
        Check(mission.Pick(Move.Observe) && mission.DisplayOrder.SequenceEqual(WardenLast)
            && mission.Order.SequenceEqual(NormalOrder) && mission.Overload == OverloadPhase.Offline
            && !mission.CanSuppress && mission.Charge == 1 && mission.Revision == revision,
            "Observe forecasts Warden last while keeping live order, charge and phase");
        mission.Cancel();
        Check(mission.DisplayOrder.SequenceEqual(NormalOrder) && !mission.Confirm(), "cancel restores the current order");
        Check(mission.Pick(Move.Observe) && mission.Confirm() && mission.Order.SequenceEqual(WardenLast)
            && mission.Overload == OverloadPhase.Vulnerable && mission.Current == Actor.Raven && mission.CanSuppress
            && mission.Charge == 1 && !mission.Confirm() && !mission.Commit(Move.Suppress, revision),
            "confirmed Observe delays recovery and unlocks Suppress without consuming charge or allowing duplicate input");
        Play(mission, Move.Suppress);
        Check(mission.Result == Outcome.Win && mission.ReviewSteps.Count == 6,
            "the six confirmed moves rescue the survivor");
    }

    private static void ReorderRebootsWarden()
    {
        foreach (Move opener in new[] { Move.Delay, Move.Bypass })
        {
            var mission = Start();
            Play(mission, OverloadOpener);
            Check(mission.Pick(opener) && mission.Overload == OverloadPhase.Offline && mission.Charge == 1,
                "round-two reorder preview keeps the Warden offline");
            Check(mission.Confirm() && mission.Overload == OverloadPhase.Rebooted && mission.Charge == 0
                && mission.Result == Outcome.Active, "only committing a direct reorder reboots Warden");
            if (opener == Move.Bypass)
                Play(mission, Move.Attack);
            Check(mission.Current == Actor.Aria && mission.Pick(Move.Observe)
                && mission.DisplayOrder.SequenceEqual(mission.Order), "Observe has no forecast after a reboot");
            mission.Cancel();
            Play(mission, Move.Attack);
            if (opener == Move.Delay)
            {
                Check(mission.Current == Actor.Raven && !mission.CanSuppress, "reboot locks Suppress");
                Play(mission, Move.Attack);
            }
            Check(mission.Result == Outcome.Loss && mission.SixthFinalRound && mission.Overload == OverloadPhase.Rebooted
                && mission.History.Last() == Move.Close, "two attacks after a reboot cannot cause another overload");
        }
    }

    private static void RestartAndSwitchGuards()
    {
        var mission = Start();
        Check(!mission.SwitchMode() && !mission.SwitchOperation() && !mission.SwitchThirdOperation()
            && !mission.SwitchFourthOperation() && !mission.SwitchFifthOperation(), "operation 06 excludes the other modes");
        Play(mission, OverloadOpener);
        int revision = mission.Revision;
        Check(!mission.SwitchSixthOperation() && !mission.AdvanceOperation() && mission.Pick(Move.Delay),
            "cannot leave an active second round");
        mission.Restart();
        Check(mission.SixthOperation && !mission.SixthFinalRound && mission.Overload == OverloadPhase.None
            && mission.Charge == 1 && mission.Order.SequenceEqual(NormalOrder) && mission.History.Count == 0
            && mission.ReviewSteps.Count == 0 && !mission.Confirm() && !mission.Commit(Move.Delay, revision),
            "retry clears the previous battle and invalidates its inputs");
        Play(mission, Move.Pass, Move.Attack);
        Check(mission.Result == Outcome.Loss && mission.SwitchSixthOperation() && !mission.SixthOperation
            && mission.Overload == OverloadPhase.None, "completed operation 06 can be left");
        Check(mission.SwitchMode() && !mission.SwitchSixthOperation(), "training excludes operation 06");
    }

    private static List<Move[]> EnumerateRoutes()
    {
        var wins = new List<Move[]>();
        var firstRoundLosses = new List<Move[]>();
        var finalRoundLosses = new List<Move[]>();
        Visit(Array.Empty<Move>());
        Check(wins.Count == 1 && wins[0].SequenceEqual(OverloadOpener.Concat(new[] { Move.Pass, Move.Observe, Move.Suppress })),
            "only the specified six moves rescue the survivor");
        Check(firstRoundLosses.Count == 5 && finalRoundLosses.Count == 6, "five first-round and six second-round losses");
        return firstRoundLosses.Concat(finalRoundLosses).ToList();

        void Visit(Move[] commands)
        {
            var mission = Start();
            Play(mission, commands);
            if (mission.Result == Outcome.Active)
            {
                Check(commands.Length < 6, "every route ends within six commands");
                foreach (Move move in mission.Choices.Where(mission.CanPlay))
                    Visit(commands.Append(move).ToArray());
                return;
            }

            if (mission.Result == Outcome.Win)
                wins.Add(commands);
            else if (mission.SixthFinalRound)
                finalRoundLosses.Add(commands);
            else
                firstRoundLosses.Add(commands);

            var expectedHistory = mission.Result == Outcome.Win ? commands : commands.Append(Move.Close);
            Check(mission.ReviewSteps.Count == commands.Length && mission.History.SequenceEqual(expectedHistory)
                && mission.Current == Actor.None && !mission.CanSuppress && !mission.Confirm(),
                "automatic closure is recorded without adding a review step: " + string.Join(" ", commands));
        }
    }

    private static int PracticeRestoresLossAnchors(IEnumerable<Move[]> losses)
    {
        int anchors = 0;
        foreach (Move[] commands in losses)
        {
            var menu = new OperationMenu();
            Check(menu.Start() && menu.Select(6) && menu.Launch() && menu.Game.SixthOperation, "launch operation 06 for practice");
            Play(menu.Game, commands);
            var history = menu.Game.History.ToArray();
            var steps = menu.Game.ReviewSteps.ToArray();
            int revision = menu.Game.Revision;
            for (int index = 0; index < steps.Length; index++)
            {
                var practice = PracticeBranch.Create(menu, index);
                Check(practice != null && practice.Selected == Move.None && !practice.Confirm() && !practice.LastStep.HasValue
                    && practice.Index == index && practice.OriginalMove == commands[index], "start practice at the selected command");
                CheckState(practice.State, steps[index].Before);
                foreach (ReviewStep step in steps.Skip(index))
                {
                    int suppressSlot = Array.IndexOf(practice.Choices.ToArray(), Move.Suppress);
                    Check(practice.CanPick(suppressSlot) == (step.Before.Overload == OverloadPhase.Vulnerable),
                        "practice restores the Suppress lock");
                    int slot = Array.IndexOf(practice.Choices.ToArray(), step.Move);
                    Check(practice.Pick(slot) && practice.Confirm(), "replay the original command from the restored anchor");
                    CheckState(practice.State, step.After);
                }
                anchors++;
            }
            Check(menu.Game.Result == Outcome.Loss && menu.Game.Revision == revision && menu.Game.History.SequenceEqual(history)
                && menu.Game.ReviewSteps.SequenceEqual(steps), "practice preserves the original mission and review");
        }
        Check(anchors == 48, "every losing command can be practiced");
        return anchors;
    }

    private static void CheckState(ReviewState actual, ReviewState expected)
    {
        Check(actual.Overload == expected.Overload && actual.Round == expected.Round && actual.Current == expected.Current
            && actual.Charge == expected.Charge && actual.BlockedOpener == expected.BlockedOpener && actual.Result == expected.Result
            && actual.Order.SequenceEqual(expected.Order), "practice preserves the exact review snapshot");
    }

    private static Mission Start()
    {
        var mission = new Mission();
        Check(mission.SwitchSixthOperation() && mission.Selected == Move.None && mission.Overload == OverloadPhase.None,
            "enter operation 06 with no selected command or overload");
        return mission;
    }

    private static void Play(Mission mission, params Move[] commands)
    {
        foreach (Move move in commands)
            Check(mission.Commit(move, mission.Revision), "confirm " + move);
    }

    private static void Check(bool condition, string explanation)
    {
        if (!condition)
            throw new InvalidOperationException("OP06: " + explanation);
    }
}
