using System;
using Reorder;

internal static class ChallengeRunTests
{
    public static void Run()
    {
        BeginAndLeaveBeforeFirstCommand();
        ProgressAndComplete();
        KeepCompletedMixedCountsUntilMenuReturn();
        ExtendedCourseAdvancesThroughSixAndRestarts();
        CapLossesAndResetOnAbandon();
        RejectInvalidResultsAndSlots(ChallengeCourse.Classic, 5);
        RejectInvalidResultsAndSlots(ChallengeCourse.Extended, 6);
        CapExtendedFinalSlot();
        IgnoreOrdinaryOperationAndTraining();
        GradeThresholds();
        Console.WriteLine("PASS challenge run: classic and extended routes, loss counts and caps, terminal controls, revision deduplication, grades, exit");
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
        CheckLosses(menu.Challenge, 1, 0, 0, 0, 0);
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
        game.Cancel();
        Check(!menu.RecordChallengeResult(), "preview cancellation records no result");
        CheckLosses(menu.Challenge, 1, 0, 0, 0, 0);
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
        CheckLosses(menu.Challenge, 1, 0, 0, 0, 1);
        Check(menu.Retry() && game.FifthOperation && !game.FifthFinalRound && !game.MarkActive
            && menu.Challenge.Losses == 2, "OP05 retries at round one");
        Play(game, Move.Delay, Move.Observe, Move.Attack, Move.Bypass, Move.Suppress);
        Check(game.Result == Outcome.Win && menu.RecordChallengeResult() && !menu.RecordChallengeResult()
            && menu.Challenge.Active && menu.Challenge.Finished && menu.Challenge.Losses == 2
            && ChallengeRun.GradeFor(menu.Challenge.Losses) == Grade.A && !menu.Advance(),
            "only the new OP05 win completes the run");
        CheckLosses(menu.Challenge, 1, 0, 0, 0, 1);
        int saves = 0;
        var best = new ChallengeBest(_ => 2, (key, value) =>
        {
            saves++;
            return true;
        });
        best.Record(menu.Challenge.Losses);
        Check(best.Losses == 1 && saves == 0, "a two-loss run with one loss in each of two slots does not replace a one-loss best");
        Check(menu.CanReturn && !menu.NeedsAbandonConfirmation && menu.CanRetry, "completion permits M and R");
        Check(menu.Retry() && !menu.Retry() && ReferenceEquals(game, menu.Game)
            && OperationMenu.RecordSlot(game) == 0 && menu.Challenge.Active && !menu.Challenge.Finished
            && menu.Challenge.Course == ChallengeCourse.Classic && menu.Challenge.Length == 5
            && menu.Challenge.Losses == 0 && game.History.Count == 0,
            "R after completion restarts a fresh run using the same mission");
        CheckLosses(menu.Challenge, 0, 0, 0, 0, 0);
        Check(menu.ReturnToMenu() && menu.SelectedIndex == 1 && menu.Launch() && game.SecondOperation,
            "ordinary operation selection survives an entire run");
    }

    private static void KeepCompletedMixedCountsUntilMenuReturn()
    {
        var menu = new OperationMenu();
        Mission game = menu.Game;
        ChallengeRun run = menu.Challenge;
        Check(menu.Start() && menu.Select(OperationMenu.SixthOperationIndex) && menu.StartChallenge()
            && OperationMenu.RecordSlot(game) == 0, "challenging from the OP06 row still starts at OP01");

        Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        CheckAdvance(menu, 1);
        LoseAndRetry();
        LoseAndRetry();
        Play(game, Move.Delay, Move.Attack, Move.Attack, Move.Bypass, Move.Observe, Move.Suppress);
        CheckAdvance(menu, 2);
        LoseAndRetry();
        Play(game, Move.Bypass, Move.Attack, Move.Observe, Move.Delay, Move.Attack, Move.Suppress);
        CheckAdvance(menu, 3);
        LoseAndRetry();
        Play(game, Move.Pass, Move.Observe, Move.Bypass, Move.Attack, Move.Suppress);
        CheckAdvance(menu, 4);
        Play(game, Move.Delay, Move.Observe, Move.Attack, Move.Bypass, Move.Suppress);
        Check(game.Result == Outcome.Win && menu.RecordChallengeResult() && run.Finished, "winning OP05 freezes the run");
        CheckLosses(run, 0, 2, 1, 1, 0);

        int completedRevision = game.Revision;
        game.Restart();
        Play(game, Move.Delay, Move.Observe, Move.Attack, Move.Pass, Move.Observe);
        Check(game.Revision > completedRevision && game.Result == Outcome.Loss && !menu.RecordChallengeResult()
            && !run.HasRecorded(game.Revision) && run.Finished, "a later loss cannot alter a finished run");
        CheckLosses(run, 0, 2, 1, 1, 0);
        Check(menu.ReturnToMenu() && menu.SelectedIndex == OperationMenu.SixthOperationIndex
            && !run.Active && !run.Finished, "leaving a finished run restores the OP06 selection");
        CheckLosses(run, 0, 0, 0, 0, 0);

        void LoseAndRetry()
        {
            Play(game, Move.Pass, Move.Attack);
            Check(game.Result == Outcome.Loss && !menu.RecordChallengeResult() && menu.Retry(),
                "an intermediate loss counts and permits a retry");
        }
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

    private static void ExtendedCourseAdvancesThroughSixAndRestarts()
    {
        var menu = new OperationMenu();
        Mission game = menu.Game;
        ChallengeRun run = menu.Challenge;
        Check(menu.Start() && menu.Select(OperationMenu.SixthOperationIndex)
            && menu.StartChallenge(ChallengeCourse.Extended), "launch X from the selector");
        Check(OperationMenu.RecordSlot(game) == 0 && !game.Training
            && run.Course == ChallengeCourse.Extended && run.Length == 6, "X starts at OP01");
        Check(!menu.StartChallenge() && !menu.StartChallenge(ChallengeCourse.Extended), "courses cannot change during X");

        Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        CheckAdvance(menu, 1);
        Play(game, Move.Delay, Move.Attack, Move.Attack, Move.Bypass, Move.Observe, Move.Suppress);
        CheckAdvance(menu, 2);
        Play(game, Move.Bypass, Move.Attack, Move.Observe, Move.Delay, Move.Attack, Move.Suppress);
        CheckAdvance(menu, 3);
        Play(game, Move.Pass, Move.Observe, Move.Bypass, Move.Attack, Move.Suppress);
        CheckAdvance(menu, 4);

        Play(game, Move.Delay, Move.Observe, Move.Attack, Move.Bypass, Move.Suppress);
        Check(!menu.CanAdvance && !menu.Advance() && !menu.CanRetry && !menu.Retry(),
            "X blocks F and R before the OP05 result is recorded");
        CheckAdvance(menu, 5);
        Check(game.SixthOperation && menu.NeedsAbandonConfirmation,
            "X enters OP06 and requires confirmation to abandon");
        Play(game, Move.Pass);
        Check(!menu.CanReturn && !menu.ReturnToMenu() && !menu.ConfirmAbandon(),
            "OP06 blocks M during combat");
        Play(game, Move.Attack);
        Check(game.Result == Outcome.Loss && !menu.CanRetry && !menu.RecordChallengeResult()
            && !menu.RecordChallengeResult() && !menu.ReturnToMenu() && menu.NeedsAbandonConfirmation,
            "a recorded OP06 loss requires confirmation to abandon");
        CheckLosses(run, 0, 0, 0, 0, 0, 1);
        Check(menu.Retry() && game.SixthOperation && !game.SixthFinalRound && run.LossesAt(5) == 1,
            "R retries OP06 and retains the loss");

        Play(game, Move.Bypass, Move.Attack, Move.Attack, Move.Pass, Move.Observe, Move.Suppress);
        Check(game.Result == Outcome.Win && !menu.CanRetry && menu.RecordChallengeResult()
            && !menu.RecordChallengeResult() && run.Finished && run.LossesAt(5) == 1
            && !menu.NeedsAbandonConfirmation && !menu.CanAdvance && !menu.Advance(),
            "only the recorded OP06 win finishes X");
        CheckLosses(run, 0, 0, 0, 0, 0, 1);
        Check(menu.Retry() && !menu.Retry() && run.Active && !run.Finished
            && OperationMenu.RecordSlot(game) == 0 && game.History.Count == 0 && run.Losses == 0
            && run.Course == ChallengeCourse.Extended && run.Length == 6,
            "terminal R starts a fresh X run at OP01 and resets all counters");
        CheckLosses(run, 0, 0, 0, 0, 0, 0);
        Play(game, Move.Pass, Move.Observe);
        Check(game.Result == Outcome.Loss && !menu.RecordChallengeResult() && !menu.ReturnToMenu()
            && menu.ConfirmAbandon() && !menu.ConfirmAbandon() && !run.Active && !run.Finished
            && menu.SelectedIndex == OperationMenu.SixthOperationIndex, "confirming abandonment discards X and restores selection");
        Check(menu.StartChallenge() && run.Course == ChallengeCourse.Classic,
            "the selector can launch C after abandoning X");
        CheckLosses(run, 0, 0, 0, 0, 0);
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
        Check(menu.Challenge.Losses == 9999, "total losses saturate at 9999");
        CheckLosses(menu.Challenge, 9999, 0, 0, 0, 0);
        Play(menu.Game, Move.Bypass, Move.Observe, Move.Suppress);
        CheckAdvance(menu, 1);
        Play(menu.Game, Move.Pass, Move.Attack);
        Check(menu.Game.Result == Outcome.Loss && !menu.RecordChallengeResult() && menu.Challenge.Losses == 9999,
            "an OP02 loss preserves the capped total");
        CheckLosses(menu.Challenge, 9999, 1, 0, 0, 0);
        Check(menu.NeedsAbandonConfirmation && !menu.ReturnToMenu() && menu.CanRetry,
            "requesting abandonment keeps the terminal result available");
        CheckLosses(menu.Challenge, 9999, 1, 0, 0, 0);
        Check(menu.ConfirmAbandon() && !menu.ConfirmAbandon(), "only confirmation abandons");
        Check(menu.AtSelector && !menu.Challenge.Active && !menu.Challenge.Finished && menu.Challenge.Losses == 0,
            "an abandoned run is discarded");
        CheckLosses(menu.Challenge, 0, 0, 0, 0, 0);
        Check(menu.StartChallenge() && menu.Challenge.Losses == 0 && OperationMenu.RecordSlot(menu.Game) == 0,
            "starting after abandonment creates a fresh run");
        CheckLosses(menu.Challenge, 0, 0, 0, 0, 0);
    }

    private static void RejectInvalidResultsAndSlots(ChallengeCourse course, int length)
    {
        var run = new ChallengeRun();
        run.Reset(true, course);
        const int revision = 8;
        Check(!run.Record(revision, Outcome.Loss, -1) && !run.Record(revision, Outcome.Win, length)
            && !run.Record(revision, Outcome.Active, 0) && !run.Record(revision, (Outcome)99, length - 1)
            && !run.HasRecorded(revision) && !run.Finished,
            "invalid slots and non-terminal results do not consume the revision");
        Check(!run.Record(revision, Outcome.Loss, 0) && run.HasRecorded(revision) && run.Losses == 1,
            "the same revision still accepts a valid loss");
        Check(!run.Record(revision, Outcome.Loss, 1) && !run.Record(revision, Outcome.Win, length - 1) && !run.Finished,
            "a recorded revision rejects duplicate losses and wins even at a different slot");
        var expected = new int[length];
        expected[0] = 1;
        CheckLosses(run, expected);
    }

    private static void CapExtendedFinalSlot()
    {
        var run = new ChallengeRun();
        run.Reset(true, ChallengeCourse.Extended);
        for (int revision = 0; revision <= ChallengeRun.MaxLosses; revision++)
            Check(!run.Record(revision, Outcome.Loss, 5), "losing OP06 never completes X");
        CheckLosses(run, 0, 0, 0, 0, 0, 9999);
        Check(run.Record(10000, Outcome.Win, 5), "the OP06 win still completes a capped X run");
        CheckLosses(run, 0, 0, 0, 0, 0, 9999);
    }

    private static void IgnoreOrdinaryOperationAndTraining()
    {
        foreach (int menuIndex in new[] { OperationMenu.SixthOperationIndex, 2 })
        {
            var menu = new OperationMenu();
            Check(menu.Start() && menu.Select(menuIndex) && menu.Launch(), "launch ordinary OP06 or training");
            Mission game = menu.Game;
            Check(menuIndex == OperationMenu.SixthOperationIndex ? game.SixthOperation : game.Training,
                "the selected mode launches outside the challenge");
            Play(game, Move.Pass, Move.Attack);
            Check(game.Result == Outcome.Loss && !menu.RecordChallengeResult() && !menu.Challenge.HasRecorded(game.Revision)
                && !menu.Challenge.Active && menu.Challenge.Losses == 0 && menu.Retry(),
                "ordinary OP06 and training losses retain their retry behavior without challenge counts");
            CheckLosses(menu.Challenge, 0, 0, 0, 0, 0);
        }
    }

    private static void CheckLosses(ChallengeRun run, params int[] expected)
    {
        int sum = 0;
        Check(run.Length == expected.Length, "per-operation loss count matches the course length");
        for (int slot = 0; slot < expected.Length; slot++)
        {
            int losses = run.LossesAt(slot);
            Check(losses == expected[slot], $"OP{slot + 1:00} expected {expected[slot]} losses");
            sum += losses;
        }
        Check(run.Losses == Math.Min(9999, sum), "the total matches the sum of all slots up to the cap");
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
