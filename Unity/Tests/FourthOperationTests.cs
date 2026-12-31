using System;
using System.Collections.Generic;
using System.Linq;
using Reorder;

internal static class FourthOperationTests
{
    public static void Run()
    {
        TransmissionStartsRoundTwo();
        SwitchesRespectTheActiveOperation();
        EnumerateRoutes();
        Console.WriteLine("PASS fourth operation: one win, nine losses, transmission, preview, stale input, mode guards");
    }

    private static void TransmissionStartsRoundTwo()
    {
        var game = Start();
        Play(game, Move.Pass);
        int observeRevision = game.Revision;
        Check(game.Pick(Move.Observe) && !game.FourthFinalRound && game.Current == Actor.Aria
            && game.Revision == observeRevision && game.History.SequenceEqual(new[] { Move.Pass }),
            "previewing Observe does not start the transmission");
        game.Cancel();
        Check(!game.Confirm() && game.Current == Actor.Aria && game.Revision == observeRevision,
            "cancel leaves Observe uncommitted");
        Check(game.Pick(Move.Observe) && game.Confirm(), "confirm Observe after Pass");
        Check(game.Result == Outcome.Active && game.FourthFinalRound && game.Current == Actor.Lucid
            && game.Order.SequenceEqual(new[] { Actor.Lucid, Actor.Aria, Actor.Warden, Actor.Raven })
            && game.Charge == 1 && game.Revision == observeRevision + 1 && game.BlockedOpener == Move.Delay
            && game.History.SequenceEqual(new[] { Move.Pass, Move.Observe }),
            "Observe starts round two with one revision and no transmission command");
        Check(!game.Confirm() && !game.Commit(Move.Pass, observeRevision)
            && !game.Pick(Move.Delay) && !game.Commit(Move.Delay, game.Revision)
            && game.Revision == observeRevision + 1 && game.Charge == 1,
            "a stale revision and blocked Delay cannot consume the second-round charge");
        Check(game.Pick(Move.Bypass) && game.Target == Actor.Raven && game.Current == Actor.Lucid
            && game.DisplayOrder.SequenceEqual(new[] { Actor.Lucid, Actor.Aria, Actor.Raven, Actor.Warden })
            && game.Charge == 1 && game.Revision == observeRevision + 1,
            "Bypass previews the normal reorder without spending charge");
        game.Cancel();
        Check(game.DisplayOrder.SequenceEqual(game.Order) && game.Target == Actor.None && !game.Confirm(),
            "cancel restores the actual round two order");
    }

    private static void SwitchesRespectTheActiveOperation()
    {
        var game = new Mission();
        Check(game.SwitchMode() && !game.SwitchFourthOperation() && game.SwitchMode()
            && game.SwitchOperation() && !game.SwitchFourthOperation() && game.SwitchOperation()
            && game.SwitchThirdOperation() && !game.SwitchFourthOperation() && game.SwitchThirdOperation(),
            "other operation modes must be exited before switching to OP04");
        Play(game, Move.Pass);
        Check(!game.SwitchFourthOperation(), "cannot switch into OP04 during an active OP01 attempt");

        game = Start();
        Check(!game.CanSwitchOperation && !game.CanSwitchMode && !game.SwitchOperation()
            && !game.SwitchMode() && !game.SwitchThirdOperation(), "OP04 disables the other mode switches");
        Play(game, Move.Pass, Move.Observe);
        int revision = game.Revision;
        Check(!game.SwitchFourthOperation() && !game.SwitchOperation() && !game.SwitchMode()
            && !game.SwitchThirdOperation() && game.Revision == revision && game.FourthFinalRound,
            "switches cannot abandon the active final round");
        Play(game, Move.Pass, Move.Observe);
        Check(game.Result == Outcome.Loss && !game.SwitchOperation() && !game.SwitchMode()
            && !game.SwitchThirdOperation() && game.SwitchFourthOperation(),
            "only the OP04 switch can leave a completed OP04 attempt");
        Check(!game.FourthOperation && !game.FourthFinalRound && game.BlockedOpener == Move.None
            && game.Result == Outcome.Active && game.History.Count == 0,
            "leaving OP04 resets to the initial normal operation");
    }

    private static void EnumerateRoutes()
    {
        var wins = new List<string>();
        var firstRoundLosses = new List<string>();
        var finalRoundLosses = new List<string>();
        Visit(Array.Empty<Move>());
        Check(wins.SequenceEqual(new[] { "Pass Observe Bypass Attack Suppress" }),
            "only the silent opening followed by Bypass, Attack, Suppress wins");
        Check(firstRoundLosses.Count == 5 && finalRoundLosses.Count == 4,
            "the route tree contains five opening closures and four final-round closures");

        void Visit(Move[] commands)
        {
            var game = Start();
            Play(game, commands);
            if (game.Result != Outcome.Active)
            {
                string route = string.Join(" ", commands);
                bool won = game.Result == Outcome.Win;
                var expectedHistory = won ? commands : commands.Append(Move.Close);
                Check(game.History.SequenceEqual(expectedHistory) && game.Revision == commands.Length + 1,
                    "terminal history and revision match the committed commands: " + route);
                if (won)
                    wins.Add(route);
                else if (game.FourthFinalRound)
                    finalRoundLosses.Add(route);
                else
                    firstRoundLosses.Add(route);
                return;
            }

            Check(commands.Length < 5, "OP04 cannot start another round");
            var legal = game.Choices.Where(game.Pick).ToArray();
            Check(legal.Length > 0, "every active OP04 turn has a legal move");
            foreach (Move move in legal)
                Visit(commands.Append(move).ToArray());
        }
    }

    private static Mission Start()
    {
        var game = new Mission();
        Check(game.SwitchFourthOperation() && game.FourthOperation && !game.FourthFinalRound,
            "start OP04 in round one");
        return game;
    }

    private static void Play(Mission game, params Move[] moves)
    {
        foreach (Move move in moves)
            Check(game.Commit(move, game.Revision), "commit " + move);
    }

    private static void Check(bool condition, string explanation)
    {
        if (!condition)
            throw new InvalidOperationException(explanation);
    }
}
