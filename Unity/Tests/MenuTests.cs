using System;
using System.Linq;
using Reorder;

internal static class MenuTests
{
    public static void Run()
    {
        NavigateStartAndSelector();
        LaunchEachOperation();
        ReturnAndRetryThirdOperation();
        ReturnDuringOpeningPreview();
        RejectReturnDuringActivePlay();
        ReturnAfterNormalWin();
        ReturnAfterSecondOperationLoss();
        KeepTrainingProgressOnlyDuringGameplay();
        RememberActualGameplayMode();
        Console.WriteLine("PASS menu: screen guards, selection, launches, return window, revisions, training resets");
    }

    private static void NavigateStartAndSelector()
    {
        var menu = new OperationMenu();
        Check(menu.AtStart && !menu.AtSelector && !menu.CanReturn && menu.SelectedIndex == 0,
            "menu starts on the Start screen with OP01 selected");
        Check(!menu.Back() && !menu.Launch() && !menu.ReturnToMenu() && !menu.Select(1),
            "Start screen rejects selector and gameplay commands");
        menu.Step(1);
        Check(menu.SelectedIndex == 0 && menu.Game.Revision == 0, "Start screen ignores cursor steps");

        Check(menu.Start() && !menu.AtStart && menu.AtSelector, "Start opens the selector");
        Check(!menu.Start() && !menu.ReturnToMenu() && !menu.CanReturn, "selector guards Start and Return");
        Check(!menu.Select(-1) && !menu.Select(4) && menu.SelectedIndex == 0, "invalid choices are inert");
        menu.Step(-1);
        Check(menu.SelectedIndex == 3, "previous wraps from OP01 to OP03");
        menu.Step(1);
        Check(menu.SelectedIndex == 0, "next wraps from OP03 to OP01");
        Check(menu.Select(1) && menu.Back() && menu.AtStart && !menu.AtSelector,
            "Back returns from the selector to Start");
        Check(menu.Start() && menu.SelectedIndex == 1 && menu.Game.Revision == 0,
            "opening the selector again preserves the cursor and does not reset the mission");
    }

    private static void LaunchEachOperation()
    {
        var normal = Launch(0);
        Check(!normal.Game.SecondOperation && !normal.Game.Training && normal.Game.Revision == 0,
            "OP01 launch leaves the initial normal mission at revision zero");
        Check(!normal.Start() && !normal.Back() && !normal.Launch() && !normal.Select(2),
            "gameplay rejects Start and selector commands");
        normal.Step(1);
        Check(normal.SelectedIndex == 0 && normal.Game.Revision == 0 && normal.CanReturn,
            "denied gameplay commands do not change cursor or mission");

        var second = Launch(1).Game;
        Check(second.SecondOperation && second.ShieldUp && !second.Training && second.Revision == 1,
            "OP02 launch switches operation once");

        var training = Launch(2).Game;
        Check(training.Training && !training.SecondOperation && training.DelayResisted && training.Revision == 1,
            "training launch switches mode once");
        CheckSeedSamples(training);

        var third = Launch(3).Game;
        Check(third.ThirdOperation && !third.ThirdFinalRound && !third.SecondOperation
            && !third.Training && third.Revision == 1, "OP03 launches at round one");
    }

    private static void ReturnAndRetryThirdOperation()
    {
        var menu = Launch(3);
        Mission game = menu.Game;
        Check(!game.SwitchOperation() && !game.SwitchMode(), "OP03 uses the menu to switch operations");
        Check(game.Pick(Move.Bypass), "preview the opening move");
        CheckReturn(menu, 3);
        Check(menu.Back() && menu.Start() && menu.SelectedIndex == 3 && menu.Launch(),
            "opening the selector again remembers OP03");
        Play(game, Move.Pass, Move.Attack);
        Check(game.Result == Outcome.Loss, "a passed opening followed by an attack closes the gate");
        game.Restart();
        Check(game.ThirdOperation && !game.ThirdFinalRound && game.History.Count == 0,
            "retry stays in OP03 and resets the round");
        Play(game, Move.Pass, Move.Attack);
        CheckReturn(menu, 3);
        Check(menu.Select(2) && menu.Launch() && game.Training && !game.ThirdOperation,
            "training remains row three and starts independently of OP03");
        CheckSeedSamples(game);
    }

    private static void ReturnDuringOpeningPreview()
    {
        var menu = Launch(0);
        Mission game = menu.Game;
        Check(game.Pick(Move.Delay) && game.Target == Actor.Warden && menu.CanReturn,
            "opening preview does not block Return");
        CheckReturn(menu, 0);
        int resetRevision = game.Revision;
        Check(menu.Launch() && game.Revision == resetRevision, "relaunching OP01 does not restart again");
        Check(game.Commit(Move.Pass, resetRevision), "new revision accepts a valid gameplay command");
    }

    private static void RejectReturnDuringActivePlay()
    {
        var normal = Launch(0);
        Play(normal.Game, Move.Delay);
        Check(normal.Game.Pick(Move.Observe), "preview Aria's move after OP01 starts");
        CheckDeniedReturn(normal, 0, Move.Observe, Move.Delay);

        var training = Launch(2);
        Play(training.Game, Move.Bypass);
        Check(training.Game.Pick(Move.Observe), "preview Aria's move after training starts");
        CheckDeniedReturn(training, 2, Move.Observe, Move.Bypass);
        CheckSeedSamples(training.Game);

        var second = Launch(1);
        Play(second.Game, Move.Delay, Move.Attack, Move.Attack);
        Check(second.Game.Current == Actor.Lucid && second.Game.BlockedOpener == Move.Delay
            && second.Game.Pick(Move.Bypass), "phase II begins at Lucid with the alternate opener available");
        CheckDeniedReturn(second, 1, Move.Bypass, Move.Delay, Move.Attack, Move.Attack);
        Check(second.Game.SecondOperation && second.Game.BlockedOpener == Move.Delay,
            "denied return preserves OP02 phase II's opener lock");
    }

    private static void ReturnAfterNormalWin()
    {
        var menu = Launch(0);
        Play(menu.Game, Move.Bypass, Move.Observe, Move.Suppress);
        Check(menu.Game.Result == Outcome.Win, "normal route wins before returning");
        CheckReturn(menu, 0);
    }

    private static void ReturnAfterSecondOperationLoss()
    {
        var menu = Launch(1);
        Play(menu.Game, Move.Delay, Move.Attack, Move.Attack, Move.Pass, Move.Observe);
        Check(menu.Game.Result == Outcome.Loss && menu.Game.BlockedOpener == Move.Delay,
            "OP02 loses in phase II before returning");
        CheckReturn(menu, 1);
        int resetRevision = menu.Game.Revision;
        Check(menu.Launch() && menu.Game.Revision == resetRevision + 1 && menu.Game.ShieldUp,
            "relaunching OP02 restores the phase I shield with one revision change");
    }

    private static void KeepTrainingProgressOnlyDuringGameplay()
    {
        var menu = Launch(2);
        Mission game = menu.Game;
        Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        Check(game.Result == Outcome.Win && game.SampleCount == 2 && !game.DelayResisted,
            "winning training replaces an opening sample");
        game.Restart();
        Check(game.Training && game.SampleCount == 2 && !game.DelayResisted
            && game.RecentOpeners.SequenceEqual(new[] { Move.Bypass, Move.Delay, Move.Bypass }),
            "gameplay retry preserves adaptive progress");
        Check(game.Pick(Move.Delay), "adaptive progress lets training preview Delay before returning");
        CheckReturn(menu, 2);
        int resetRevision = game.Revision;
        Check(menu.Launch() && game.Training && game.DelayResisted && game.Revision == resetRevision + 1,
            "relaunching training restores the initial resistance with one revision change");
        CheckSeedSamples(game);

        Play(game, Move.Pass, Move.Observe);
        Check(game.Result == Outcome.Loss && game.SampleCount == 2,
            "training defeat updates the adaptive history before returning");
        CheckReturn(menu, 2);
    }

    private static void RememberActualGameplayMode()
    {
        var second = Launch(0);
        Check(second.Game.SwitchOperation() && second.Game.Pick(Move.Bypass),
            "gameplay can switch from OP01 to OP02 during its opening");
        CheckReturn(second, 1);

        var training = Launch(0);
        Check(training.Game.SwitchMode(), "gameplay can switch from OP01 to training during its opening");
        CheckReturn(training, 2);

        var normal = Launch(2);
        Check(normal.Game.SwitchMode(), "gameplay can leave training during its opening");
        CheckReturn(normal, 0);
    }

    private static OperationMenu Launch(int index)
    {
        var menu = new OperationMenu();
        Mission game = menu.Game;
        Check(menu.Start() && menu.Select(index) && menu.Launch(), "launch selector entry " + index);
        Check(!menu.AtStart && !menu.AtSelector && ReferenceEquals(menu.Game, game),
            "launch enters gameplay with the original mission");
        return menu;
    }

    private static void CheckReturn(OperationMenu menu, int expectedIndex)
    {
        Mission game = menu.Game;
        int revision = game.Revision;
        Check(menu.CanReturn && menu.ReturnToMenu(), "return from an eligible gameplay state");
        Check(menu.AtSelector && !menu.AtStart && !menu.CanReturn && menu.SelectedIndex == expectedIndex,
            "return opens the selector at the last gameplay mode");
        Check(ReferenceEquals(menu.Game, game) && game.Revision == revision + 1 && !game.Training
            && !game.SecondOperation && !game.ShieldUp && !game.ThirdOperation && !game.ThirdFinalRound
            && game.BlockedOpener == Move.None,
            "return normalizes the same mission with exactly one revision change");
        Check(game.Result == Outcome.Active && game.Current == Actor.Lucid && game.Charge == 1
            && game.History.Count == 0 && game.Selected == Move.None && game.Target == Actor.None
            && game.SampleCount == 0 && game.RecentOpeners.Count == 0
            && game.DisplayOrder.SequenceEqual(new[] { Actor.Lucid, Actor.Aria, Actor.Warden, Actor.Raven }),
            "return clears the old attempt's preview, history, and training samples");
        Check(!game.Confirm() && !game.Commit(Move.Pass, revision) && game.Revision == revision + 1,
            "return invalidates pending previews and old commit tokens");
    }

    private static void CheckDeniedReturn(OperationMenu menu, int index, Move preview, params Move[] history)
    {
        Mission game = menu.Game;
        int revision = game.Revision;
        Check(!menu.CanReturn && !menu.ReturnToMenu(), "active gameplay with committed moves rejects Return");
        Check(!menu.AtStart && !menu.AtSelector && menu.SelectedIndex == index && game.Revision == revision
            && game.Result == Outcome.Active && game.Selected == preview && game.History.SequenceEqual(history),
            "denied Return preserves the screen, cursor, revision, preview, and history");
    }

    private static void CheckSeedSamples(Mission game) =>
        Check(game.SampleCount == 3 && game.RecentOpeners.SequenceEqual(new[] { Move.Delay, Move.Bypass, Move.Delay }),
            "training has the three original opening samples");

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
