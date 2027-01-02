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
        ReturnAndRetryFourthOperation();
        ReturnDuringOpeningPreview();
        RejectReturnDuringActivePlay();
        ReturnAfterNormalWin();
        ReturnAfterSecondOperationLoss();
        KeepTrainingProgressOnlyDuringGameplay();
        RememberActualGameplayMode();
        AdvanceFromDirectFirstOperation();
        AdvanceFromActualOperation();
        AdvanceFromDirectSecondOperation();
        AdvancePreservesDestinationRatings();
        RejectAdvanceOutsideEligibleWins();
        Console.WriteLine("PASS menu: screen guards, selection, launches, returns, continuation, revisions, training resets");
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
        Check(!menu.Select(-1) && !menu.Select(7) && menu.SelectedIndex == 0, "invalid choices are inert");
        Check(menu.Select(6) && menu.SelectedIndex == 6 && menu.Select(0), "key 7 selects OP06");
        Check(menu.Select(5) && menu.SelectedIndex == 5 && menu.Select(0), "key 6 selects OP05");
        Check(Enumerable.Range(0, 7).Select(OperationMenu.RecordSlot).SequenceEqual(new[] { 0, 1, -1, 2, 3, 4, 5 }),
            "key 3 remains training and keys 6 and 7 have the fifth and sixth save slots");
        menu.Step(-1);
        Check(menu.SelectedIndex == 6, "previous wraps from OP01 to OP06");
        menu.Step(1);
        Check(menu.SelectedIndex == 0, "next wraps from OP06 to OP01");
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

        var fourth = Launch(OperationMenu.FourthOperationIndex).Game;
        Check(fourth.FourthOperation && !fourth.FourthFinalRound && !fourth.ThirdOperation
            && !fourth.SecondOperation && !fourth.Training && fourth.Revision == 1, "OP04 launches at round one");
    }

    private static void ReturnAndRetryFourthOperation()
    {
        const int index = OperationMenu.FourthOperationIndex;
        var menu = Launch(index);
        Mission game = menu.Game;
        Check(game.Pick(Move.Delay), "preview an OP04 opener before returning");
        CheckReturn(menu, index);
        Check(menu.Back() && menu.Start() && menu.SelectedIndex == index && menu.Launch(),
            "opening the selector again remembers OP04");
        Play(game, Move.Pass, Move.Observe);
        Check(game.FourthFinalRound && game.Current == Actor.Lucid, "OP04 starts round two at Lucid");
        CheckDeniedReturn(menu, index, Move.None, Move.Pass, Move.Observe);
        Check(game.Pick(Move.Bypass), "preview Bypass at the start of round two");
        CheckDeniedReturn(menu, index, Move.Bypass, Move.Pass, Move.Observe);
        Play(game, Move.Pass, Move.Observe);
        Check(game.Result == Outcome.Loss, "passing again closes the gate");
        game.Restart();
        Check(game.FourthOperation && !game.FourthFinalRound && game.History.Count == 0
            && game.BlockedOpener == Move.None && menu.SelectedIndex == index,
            "retry stays in OP04 and resets the round");
        Play(game, Move.Pass, Move.Attack);
        Check(game.Result == Outcome.Loss, "attacking after Pass in round one closes the gate");
        CheckReturn(menu, index);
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

    private static void AdvanceFromDirectFirstOperation()
    {
        var menu = Launch(0);
        Mission game = menu.Game;
        Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        CheckAdvance(menu, 1);
        Check(game.SecondOperation && game.ShieldUp && !game.ThirdOperation, "OP02 starts with its shield up");
        WinSecondOperation(game);
        game.Restart();
        Check(game.SecondOperation && game.ShieldUp && game.BlockedOpener == Move.None && menu.SelectedIndex == 1,
            "R retries OP02 with its shield restored and keeps the OP02 menu row");
        WinSecondOperation(game);
        CheckAdvance(menu, OperationMenu.ThirdOperationIndex);
    }

    private static void AdvanceFromActualOperation()
    {
        var menu = Launch(1);
        Mission game = menu.Game;
        Check(game.SwitchOperation() && menu.SelectedIndex == 1, "N enters OP01 while the cursor still points to OP02");
        Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        CheckAdvance(menu, 1);
        CheckReturn(menu, 1);

        menu = Launch(0);
        game = menu.Game;
        Check(game.SwitchOperation() && menu.SelectedIndex == 0, "N enters OP02 while the cursor still points to OP01");
        WinSecondOperation(game);
        CheckAdvance(menu, OperationMenu.ThirdOperationIndex);
        CheckReturn(menu, OperationMenu.ThirdOperationIndex);
    }

    private static void AdvanceFromDirectSecondOperation()
    {
        var menu = Launch(1);
        Mission game = menu.Game;
        WinSecondOperation(game);
        Check(game.BlockedOpener == Move.Delay, "OP02 finishes with its original opener locked");
        CheckAdvance(menu, OperationMenu.ThirdOperationIndex);
        Check(game.ThirdOperation && !game.ThirdFinalRound && !game.SecondOperation && !game.ShieldUp
            && !game.SwitchOperation() && !game.SwitchMode(), "OP03 starts in round one and rejects N and T");
        Play(game, Move.Bypass, Move.Attack, Move.Observe, Move.Delay, Move.Attack, Move.Suppress);
        Check(game.Result == Outcome.Win && game.ThirdFinalRound && game.BlockedOpener == Move.Bypass,
            "the OP03 route reaches a win with its own opener lock");
        game.Restart();
        Check(game.ThirdOperation && !game.ThirdFinalRound && game.BlockedOpener == Move.None
            && game.Result == Outcome.Active && menu.SelectedIndex == OperationMenu.ThirdOperationIndex,
            "R retries OP03 from round one and keeps its menu row");
        Play(game, Move.Bypass, Move.Attack, Move.Observe, Move.Delay, Move.Attack, Move.Suppress);
        CheckAdvance(menu, OperationMenu.FourthOperationIndex);
        Check(game.FourthOperation && !game.FourthFinalRound && !game.ThirdOperation
            && !game.ThirdFinalRound && !game.SecondOperation, "OP03 win advances to OP04 round one");
        Play(game, Move.Pass, Move.Observe, Move.Bypass, Move.Attack, Move.Suppress);
        CheckAdvance(menu, OperationMenu.FifthOperationIndex);
        Check(game.FifthOperation && !game.FifthFinalRound && !game.FourthOperation && !game.MarkActive,
            "OP04 win advances to OP05 without a mark");
        Play(game, Move.Delay, Move.Observe, Move.Attack);
        CheckDeniedReturn(menu, 5, Move.None, Move.Delay, Move.Observe, Move.Attack);
        CheckDeniedAdvance(menu);
        Play(game, Move.Bypass, Move.Suppress);
        Check(game.Result == Outcome.Win, "OP05 victory");
        CheckAdvance(menu, 6);
        Check(game.SixthOperation && !game.FifthOperation, "normal OP05 advances to OP06");
        Play(game, Move.Bypass, Move.Attack, Move.Attack, Move.Pass, Move.Observe, Move.Suppress);
        Check(game.Result == Outcome.Win, "OP06 rescue");
        CheckDeniedAdvance(menu);
        CheckReturn(menu, 6);
        Check(menu.Launch() && game.SixthOperation && game.Pick(Move.Delay), "direct OP06 preview");
        CheckReturn(menu, 6);
        Check(menu.Select(5), "return to OP05");
        Check(menu.Launch() && game.FifthOperation && game.Pick(Move.Bypass), "direct OP05 preview");
        CheckReturn(menu, 5);
        Check(menu.Launch(), "re-enter OP05");
        Play(game, Move.Pass, Move.Observe);
        Check(game.Result == Outcome.Loss, "OP05 loss");
        CheckDeniedAdvance(menu);
        game.Restart();
        Check(game.FifthOperation && game.History.Count == 0 && !game.MarkActive, "retry stays on OP05");
        CheckReturn(menu, 5);
    }

    private static void AdvancePreservesDestinationRatings()
    {
        int writes = 0;
        var ratings = new OperationRatings(key => key == "REORDER.v1.op02.best" ? (int)Grade.S : 0,
            (_, __) => { writes++; return true; });
        var menu = Launch(1);
        Mission game = menu.Game;
        Play(game, Move.Pass, Move.Observe);
        Check(game.Result == Outcome.Loss, "OP02 loses before playing OP01");
        ratings.Record(game);
        Check(game.SwitchOperation(), "switch to OP01 after the OP02 loss");
        Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        ratings.Record(game);
        int writesBeforeAdvance = writes;
        CheckAdvance(menu, 1);
        Check(writes == writesBeforeAdvance && ratings.Best(0) == Grade.S && ratings.Best(1) == Grade.S,
            "advancing preserves both bests without writing ratings");
        WinSecondOperation(game);
        ratings.Record(game);
        Check(ratings.LastRetries == 1 && ratings.LastGrade == Grade.A && ratings.Best(1) == Grade.S,
            "the destination keeps its pending retry count and higher best");
    }

    private static void RejectAdvanceOutsideEligibleWins()
    {
        var menu = new OperationMenu();
        Play(menu.Game, Move.Bypass, Move.Observe, Move.Suppress);
        CheckDeniedAdvance(menu);
        Check(menu.Start(), "open the selector with the same mission");
        CheckDeniedAdvance(menu);

        menu = Launch(0);
        Check(menu.Game.Pick(Move.Delay), "preview a valid opening before any commit");
        CheckDeniedAdvance(menu);
        Play(menu.Game, Move.Pass);
        Check(menu.Game.Pick(Move.Observe), "preview a valid move during active gameplay");
        CheckDeniedAdvance(menu);
        Play(menu.Game, Move.Observe);
        Check(menu.Game.Result == Outcome.Loss, "the OP01 route reaches a loss");
        CheckDeniedAdvance(menu);

        menu = Launch(2);
        Play(menu.Game, Move.Bypass, Move.Observe, Move.Suppress);
        Check(menu.Game.Result == Outcome.Win, "the training route reaches a win");
        CheckDeniedAdvance(menu);
    }

    private static void WinSecondOperation(Mission game)
    {
        Play(game, Move.Delay, Move.Attack, Move.Attack, Move.Bypass, Move.Observe, Move.Suppress);
        Check(game.Result == Outcome.Win, "the OP02 route reaches a win");
    }

    private static void CheckAdvance(OperationMenu menu, int expectedIndex)
    {
        Mission game = menu.Game;
        int revision = game.Revision;
        Check(menu.CanAdvance && menu.Advance(), "an eligible gameplay win advances to the next operation");
        Check(!menu.AtStart && !menu.AtSelector && menu.SelectedIndex == expectedIndex
            && ReferenceEquals(menu.Game, game) && game.Revision == revision + 1,
            "advance stays in gameplay and updates the cursor and original revision once");
        Check(game.Result == Outcome.Active && game.Current == Actor.Lucid && game.Charge == 1
            && game.Selected == Move.None && game.Target == Actor.None && game.BlockedOpener == Move.None
            && game.History.Count == 0 && game.SampleCount == 0 && game.RecentOpeners.Count == 0 && !game.Training
            && game.DisplayOrder.SequenceEqual(new[] { Actor.Lucid, Actor.Aria, Actor.Warden, Actor.Raven }),
            "advance opens the destination with its initial order and no prior history, lock, or training samples");
        Check(!game.Confirm() && !game.Commit(Move.Pass, revision) && game.Revision == revision + 1,
            "advance rejects old previews and stale commit revisions");
        CheckDeniedAdvance(menu);
    }

    private static void CheckDeniedAdvance(OperationMenu menu)
    {
        Mission game = menu.Game;
        var before = (menu.AtStart, menu.AtSelector, menu.SelectedIndex, game.Revision, game.Result, game.Selected,
            game.History, game.Training, game.SecondOperation, game.ThirdOperation, game.ThirdFinalRound,
            game.FourthOperation, game.FourthFinalRound, game.FifthOperation, game.FifthFinalRound, game.MarkActive,
            game.BlockedOpener, game.RecentOpeners, game.SampleCount);
        Check(!menu.CanAdvance && !menu.Advance(), "an ineligible screen or mission cannot advance");
        Check(before == (menu.AtStart, menu.AtSelector, menu.SelectedIndex, game.Revision, game.Result, game.Selected,
            game.History, game.Training, game.SecondOperation, game.ThirdOperation, game.ThirdFinalRound,
            game.FourthOperation, game.FourthFinalRound, game.FifthOperation, game.FifthFinalRound, game.MarkActive,
            game.BlockedOpener, game.RecentOpeners, game.SampleCount),
            "refusing advance preserves the screen, cursor, and mission state");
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
            && !game.FourthOperation && !game.FourthFinalRound && !game.FifthOperation && !game.FifthFinalRound && !game.SixthOperation && !game.SixthFinalRound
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
