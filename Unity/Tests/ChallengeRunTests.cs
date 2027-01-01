using System;
using Reorder;

internal static class ChallengeRunTests
{
    public static void Run()
    {
        BeginAndLeaveBeforeFirstCommand();
        ProgressAndComplete();
        CapLossesAndResetOnAbandon();
        GradeThresholds();
        Console.WriteLine("PASS challenge run: operation order, terminal controls, revision deduplication, loss cap, grades, exit");
    }

    private static void BeginAndLeaveBeforeFirstCommand()
    {
        var menu = new OperationMenu();
        Mission game = menu.Game;
        Check(!menu.Challenge.Active && !menu.StartChallenge() && !menu.RecordChallengeResult(),
            "only the selector starts challenge gameplay");
        Check(menu.Start() && menu.Select(2) && menu.StartChallenge() && !menu.AtSelector,
            "the selector starts challenge gameplay even from the training row");
        Check(ReferenceEquals(game, menu.Game) && OperationMenu.RecordSlot(game) == 0 && menu.Challenge.Active
            && !menu.Challenge.Finished && menu.Challenge.Losses == 0,
            "a challenge uses the same mission and starts on OP01");
        Check(!menu.StartChallenge() && !menu.CanSwitchOperation && !menu.CanSwitchMode
            && !menu.CanRetry && !menu.Retry() && !menu.CanAdvance && !menu.Advance()
            && !menu.RecordChallengeResult(), "opening gameplay rejects challenge transitions and N/T");
        Check(game.Pick(Move.Delay) && menu.CanReturn && !menu.NeedsAbandonConfirmation
            && !menu.ConfirmAbandon() && menu.ReturnToMenu(), "an opening preview permits direct return");
        Check(menu.AtSelector && menu.SelectedIndex == 2 && !menu.Challenge.Active && game.Selected == Move.None
            && menu.Launch() && game.Training && menu.CanSwitchMode,
            "leaving challenge restores normal selection and launch");
    }

    private static void ProgressAndComplete()
    {
        var menu = new OperationMenu();
        Check(menu.Start() && menu.Select(1) && menu.StartChallenge(), "start a five-operation challenge");
        Mission game = menu.Game;
        Play(game, Move.Pass);
        Check(!menu.CanReturn && !menu.NeedsAbandonConfirmation && !menu.ReturnToMenu()
            && !menu.ConfirmAbandon(), "a confirmed command blocks menu even with an abandon request");
        Play(game, Move.Observe);
        Check(game.Result == Outcome.Loss && !menu.RecordChallengeResult() && !menu.RecordChallengeResult()
            && menu.Challenge.Losses == 1 && !menu.CanAdvance && !menu.Advance(),
            "one terminal loss counts once and rejects F");
        Check(menu.CanRetry && menu.Retry() && !menu.Retry() && game.History.Count == 0
            && menu.Challenge.Losses == 1 && menu.NeedsAbandonConfirmation,
            "R retries only once and losses survive retry");

        Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        CheckAdvance(menu, 1);
        Check(game.ShieldUp && menu.NeedsAbandonConfirmation && game.Pick(Move.Bypass),
            "OP02 requires abandonment confirmation before the first command");
        int previewRevision = game.Revision;
        Check(!menu.ReturnToMenu() && game.Selected == Move.Bypass && game.Revision == previewRevision,
            "requesting the menu preserves the opening preview");
        Play(game, Move.Delay, Move.Attack, Move.Attack);
        Check(!game.ShieldUp && game.Result == Outcome.Active && !menu.CanReturn && !menu.ConfirmAbandon(),
            "the second round remains ineligible for M");
        Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        CheckAdvance(menu, 2);
        Play(game, Move.Bypass, Move.Attack, Move.Observe, Move.Delay, Move.Attack, Move.Suppress);
        CheckAdvance(menu, 3);
        Play(game, Move.Pass, Move.Observe, Move.Bypass, Move.Attack, Move.Suppress);
        CheckAdvance(menu, 4);

        Play(game, Move.Delay, Move.Observe, Move.Attack, Move.Pass, Move.Observe);
        Check(game.FifthFinalRound && game.Result == Outcome.Loss && !menu.RecordChallengeResult()
            && menu.Challenge.Losses == 2 && menu.NeedsAbandonConfirmation, "OP05 loss counts and requests confirmation");
        Check(menu.Retry() && game.FifthOperation && !game.FifthFinalRound && !game.MarkActive
            && menu.Challenge.Losses == 2, "OP05 retries at round one");
        Play(game, Move.Delay, Move.Observe, Move.Attack, Move.Bypass, Move.Suppress);
        Check(game.Result == Outcome.Win && menu.RecordChallengeResult() && !menu.RecordChallengeResult()
            && menu.Challenge.Active && menu.Challenge.Finished && menu.Challenge.Losses == 2
            && ChallengeRun.GradeFor(menu.Challenge.Losses) == Grade.A && !menu.Advance(),
            "only the new OP05 win completes the run");
        Check(menu.CanReturn && !menu.NeedsAbandonConfirmation && menu.CanRetry, "completion permits M and R");
        Check(menu.Retry() && !menu.Retry() && ReferenceEquals(game, menu.Game)
            && OperationMenu.RecordSlot(game) == 0 && menu.Challenge.Active && !menu.Challenge.Finished
            && menu.Challenge.Losses == 0 && game.History.Count == 0,
            "R after completion restarts a fresh run using the same mission");
        Check(menu.ReturnToMenu() && menu.SelectedIndex == 1 && menu.Launch() && game.SecondOperation,
            "ordinary operation selection survives an entire run");
    }

    private static void CheckAdvance(OperationMenu menu, int destination)
    {
        Check(menu.Game.Result == Outcome.Win && !menu.RecordChallengeResult() && !menu.RecordChallengeResult()
            && !menu.Challenge.Finished, "an intermediate win does not finish the challenge");
        Check(menu.CanReturn && menu.NeedsAbandonConfirmation && !menu.ReturnToMenu(),
            "an intermediate result requires abandon confirmation");
        Check(!menu.CanRetry && !menu.Retry() && menu.CanAdvance && menu.Advance() && !menu.Advance()
            && OperationMenu.RecordSlot(menu.Game) == destination && menu.Game.History.Count == 0,
            "F advances once to the expected operation and R is blocked");
    }

    private static void CapLossesAndResetOnAbandon()
    {
        var menu = new OperationMenu();
        Check(menu.Start() && menu.StartChallenge(), "start a challenge for repeated losses");
        for (int attempt = 0; attempt < ChallengeRun.MaxLosses + 1; attempt++)
        {
            Play(menu.Game, Move.Pass, Move.Observe);
            Check(menu.Game.Result == Outcome.Loss && !menu.RecordChallengeResult() && menu.Retry(),
                "repeated losses each permit a retry");
        }
        Check(menu.Challenge.Losses == 9999 && menu.NeedsAbandonConfirmation && !menu.ReturnToMenu()
            && menu.ConfirmAbandon() && !menu.ConfirmAbandon(), "losses saturate and only confirmation abandons");
        Check(menu.AtSelector && !menu.Challenge.Active && !menu.Challenge.Finished && menu.Challenge.Losses == 0
            && menu.StartChallenge() && menu.Challenge.Losses == 0 && OperationMenu.RecordSlot(menu.Game) == 0,
            "an abandoned run is discarded");
    }

    private static void GradeThresholds()
    {
        Check(ChallengeRun.GradeFor(0) == Grade.S && ChallengeRun.GradeFor(1) == Grade.A
            && ChallengeRun.GradeFor(2) == Grade.A && ChallengeRun.GradeFor(3) == Grade.B
            && ChallengeRun.GradeFor(9999) == Grade.B, "challenge grades cover every boundary");
    }

    private static void Play(Mission game, params Move[] moves)
    {
        foreach (Move move in moves)
            Check(game.Pick(move) && game.Confirm(), "route commits " + move);
    }

    private static void Check(bool condition, string description)
    {
        if (!condition)
            throw new InvalidOperationException("Challenge run: " + description);
    }
}
