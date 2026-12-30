using System;
using System.Linq;
using Reorder;

internal static class ThirdOperationTests
{
    private static readonly Actor[] Initial = { Actor.Lucid, Actor.Aria, Actor.Warden, Actor.Raven };
    private static readonly Actor[] Reversed = { Actor.Lucid, Actor.Raven, Actor.Aria, Actor.Warden };
    private static readonly Move[] Mark = { Move.Bypass, Move.Attack, Move.Observe };
    private static readonly Move[] Finish = { Move.Delay, Move.Attack, Move.Suppress };

    public static void Run()
    {
        var game = Start();
        int wins = 0;
        int losses = 0;
        Enumerate(game, Array.Empty<Move>(), ref wins, ref losses);
        Check(wins == 1 && losses == 9, $"expected one win and nine losses, got {wins} and {losses}");
        PreviewAndRoundTransition();
        RetryAndModeGuards();
        Console.WriteLine("PASS OP03: 10 routes (1 win, 9 losses), preview, mark, locks, reset and mode guards");
    }

    // Replay each prefix on a fresh mission to enumerate confirmed legal moves.
    private static void Enumerate(Mission game, Move[] path, ref int wins, ref int losses)
    {
        if (game.Result == Outcome.Win)
        {
            Check(path.SequenceEqual(Mark.Concat(Finish)) && game.History.SequenceEqual(path), "only the marked attack route wins");
            wins++;
            return;
        }
        if (game.Result == Outcome.Loss)
        {
            Check(game.History.Last() == Move.Close, "every failure ends in closure");
            losses++;
            return;
        }
        Check(path.Length < 6, "every route terminates within six confirmed moves");
        int branches = 0;
        foreach (var move in game.Choices)
        {
            if (!game.Pick(move))
                continue;
            branches++;
            var next = path.Append(move).ToArray();
            var fresh = Start();
            Play(fresh, next);
            Enumerate(fresh, next, ref wins, ref losses);
        }
        Check(branches > 0, "active state offers a legal continuation");
    }

    private static void PreviewAndRoundTransition()
    {
        var game = Start();
        var motion = new CombatMotion();
        int openingRevision = game.Revision;
        Check(game.Pick(Move.Bypass) && game.DisplayOrder.SequenceEqual(Reversed)
            && game.Order.SequenceEqual(Initial) && game.Charge == 1
            && game.Revision == openingRevision, "bypass preview shows Raven ahead of Aria");
        game.Cancel();
        Check(!game.Confirm() && game.DisplayOrder.SequenceEqual(Initial), "cancel restores preview order");
        Play(game, Move.Bypass);
        Check(game.Current == Actor.Raven && game.Order.SequenceEqual(Reversed) && game.Charge == 0
            && !game.Commit(Move.Attack, openingRevision) && !game.Pick(Move.Suppress),
            "reverse order commits with one charge and rejects stale or locked commands");
        Check(game.Pick(Move.Attack) && motion.Confirm(game, 1f)
            && motion.Sample(game.Revision, 1.1f).Source == Actor.Raven && game.Current == Actor.Aria,
            "Raven is the attack source before Aria");
        Check(game.Pick(Move.Observe) && motion.Confirm(game, 2f)
            && motion.Sample(game.Revision, 2.1f).Source == Actor.Aria,
            "Aria stays the observation source through round transition");
        Check(game.ThirdFinalRound && game.Result == Outcome.Active && game.Current == Actor.Lucid
            && game.Charge == 1 && game.History.SequenceEqual(Mark) && game.Order.SequenceEqual(Initial)
            && game.BlockedOpener == Move.Bypass && !game.Pick(Move.Bypass),
            "mark restores default order and charge, locking bypass before the next command");
        Play(game, Move.Delay, Move.Observe);
        Check(game.Current == Actor.Raven && !game.CanSuppress && !game.Pick(Move.Suppress)
            && !game.Confirm(), "another observation leaves suppression locked");
        Play(game, Move.Attack);
        Check(game.Result == Outcome.Loss, "extra observation fails when Warden acts");
    }

    private static void RetryAndModeGuards()
    {
        var game = new Mission();
        Check(game.SwitchOperation() && !game.SwitchThirdOperation() && game.SwitchOperation()
            && game.SwitchMode() && !game.SwitchThirdOperation() && game.SwitchMode(),
            "OP02 and training cannot enter OP03");
        Play(game, Move.Bypass);
        Check(!game.SwitchThirdOperation(), "cannot leave an active OP01");
        game.Restart();
        Check(game.Pick(Move.Delay) && game.SwitchThirdOperation() && game.Selected == Move.None,
            "entering OP03 cancels the opening preview");
        Check(!game.CanSwitchOperation && !game.SwitchOperation() && !game.CanSwitchMode && !game.SwitchMode(),
            "OP03 rejects the N and T modes");
        Play(game, Mark);
        Check(!game.SwitchThirdOperation(), "second round is not a fresh attempt");
        Play(game, Finish);
        Check(game.Result == Outcome.Win, "the marked weakness is hit before suppression");
        game.Restart();
        Check(game.ThirdOperation && !game.ThirdFinalRound && game.BlockedOpener == Move.None
            && game.Current == Actor.Lucid && game.Charge == 1 && game.History.Count == 0
            && game.Order.SequenceEqual(Initial), "retry resets marks, order and charge while retaining OP03");
        Play(game, Move.Pass, Move.Attack);
        Check(game.Result == Outcome.Loss && game.SwitchThirdOperation() && !game.ThirdOperation
            && !game.ThirdFinalRound && game.History.Count == 0 && game.BlockedOpener == Move.None,
            "terminal OP03 returns to fresh OP01");
    }

    private static Mission Start()
    {
        var game = new Mission();
        Check(game.SwitchThirdOperation() && game.ThirdOperation && !game.ThirdFinalRound, "fresh OP03");
        return game;
    }

    private static void Play(Mission game, params Move[] path)
    {
        foreach (var move in path)
            Check(game.Pick(move) && game.Confirm(), "confirm " + move);
    }

    private static void Check(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException(message);
    }
}
