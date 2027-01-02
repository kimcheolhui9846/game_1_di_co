using System;
using System.Collections.Generic;
using Reorder;

internal static class ProgressTests
{
    private const string FirstKey = "REORDER.v1.op01.complete";
    private const string SecondKey = "REORDER.v1.op02.complete";
    private const string ThirdKey = "REORDER.v1.op03.complete";

    private static void TestSixthProgress()
    {
        var store = new Store();
        store.Values["REORDER.v1.op05.complete"] = 1;
        var progress = store.Load();
        Check(progress.IsComplete(5) && !progress.IsComplete(6), "OP05 saves do not imply OP06");
        var game = new Mission();
        Check(game.SwitchSixthOperation(), "enter OP06");
        Play(game, Move.Pass, Move.Attack);
        progress.Record(game);
        Check(store.Writes.Count == 0, "OP06 failure is not a completion");
        game.Restart();
        Play(game, Move.Bypass, Move.Attack, Move.Attack, Move.Pass, Move.Observe, Move.Suppress);
        progress.Record(game);
        progress.Record(game);
        var loaded = store.Load();
        Check(store.Writes.Count == 1 && store.Writes[0] == "REORDER.v1.op06.complete"
            && loaded.IsComplete(5) && loaded.IsComplete(6), "OP06 saved separately once");
    }

    private static void TestFifthProgress()
    {
        var store = new Store();
        store.Values["REORDER.v1.op04.complete"] = 1;
        store.Values["REORDER.v1.op04.best"] = 3;
        var progress = store.Load();
        Check(progress.IsComplete(4), "Old OP04 completion loads");
        Check(!progress.IsComplete(5), "Missing OP05 completion is incomplete");
        Check(!progress.IsComplete(2), "Training is unaffected");
        var game = new Mission();
        Check(game.SwitchFifthOperation(), "Switch to OP05");
        progress.Record(game);
        Check(store.Writes.Count == 0, "No write before actions");
        Play(game, Move.Pass, Move.Observe);
        progress.Record(game);
        Check(store.Writes.Count == 0 && !progress.IsComplete(5), "OP05 loss is not saved");
        game.Restart();
        Play(game, Move.Delay, Move.Observe, Move.Attack, Move.Bypass);
        progress.Record(game);
        Check(store.Writes.Count == 0 && !progress.IsComplete(5), "Unfinished OP05 is not saved");
        Play(game, Move.Suppress);
        progress.Record(game);
        progress.Record(game);
        Check(store.Writes.Count == 1 && store.Writes[0] == "REORDER.v1.op05.complete", "OP05 win is saved once");
        var loaded = store.Load();
        Check(loaded.IsComplete(5), "OP05 completion reloads");
        Check(loaded.IsComplete(4) && !loaded.IsComplete(2), "Other completion states are preserved");
        Check(store.Values["REORDER.v1.op04.complete"] == 1 && store.Values["REORDER.v1.op04.best"] == 3, "Old OP04 values are preserved");
    }

    public static void Run()
    {
        TestFifthProgress();
        TestSixthProgress();
        SavesFourthRescueOnly();
        LoadsOnlyValidMarks();
        PersistsWinsIndependently(false);
        PersistsWinsIndependently(true);
        RecordsActualOperationAfterSwitch();
        PersistsThirdWinInTheFourthRow();
        IgnoresNonWinningAndTrainingAttempts();
        RetriesFailedSaveAfterNextWin();
        Console.WriteLine("PASS operation progress: independent wins, reloads, invalid values, switches, no-op attempts and save retry");
    }

    private static void SavesFourthRescueOnly()
    {
        const string fourth = "REORDER.v1.op04.complete";
        var store = new Store();
        store.Values[ThirdKey] = 1;
        store.Values[fourth] = 2;
        var progress = store.Load();
        var game = new Mission();
        Check(game.SwitchFourthOperation(), "enter silent infiltration");
        Play(game, Move.Pass, Move.Observe);
        progress.Record(game);
        Check(progress.IsComplete(3) && !progress.IsComplete(4) && store.Writes.Count == 0, "signal alone gives no credit");
        Play(game, Move.Bypass, Move.Attack, Move.Suppress);
        progress.Record(game);
        progress.Record(game);
        Check(store.Writes.Count == 1 && store.Writes[0] == fourth && store.Load().IsComplete(4),
            "OP04 writes and reloads just its own completion");
    }

    private static void LoadsOnlyValidMarks()
    {
        var store = new Store();
        var fresh = store.Load();
        Check(!fresh.IsComplete(0) && !fresh.IsComplete(1) && !fresh.IsComplete(3)
            && store.Writes.Count == 0, "a new game has no saved completion");
        store.Values[FirstKey] = 2;
        store.Values[SecondKey] = 1;
        store.Values[ThirdKey] = 1;
        var progress = store.Load();
        store.Values[SecondKey] = 0;
        Check(!progress.IsComplete(0) && progress.IsComplete(1), "load accepts only 1 and keeps the loaded state");
        Check(!progress.IsComplete(-1) && !progress.IsComplete(2) && progress.IsComplete(3)
            && !progress.IsComplete(4), "the new key marks OP03 on row four and leaves training unmarked");
        Check(store.Reads == 12 && store.Writes.Count == 0, "each instance reads six keys once without writing");
    }

    private static void PersistsWinsIndependently(bool secondFirst)
    {
        var store = new Store();
        var progress = store.Load();
        var game = new Mission();
        if (secondFirst)
            Check(game.SwitchOperation(), "open Double Lock first");
        Win(game);
        progress.Record(game);
        progress.Record(game);
        var reloaded = store.Load();
        Check(reloaded.IsComplete(0) == !secondFirst && reloaded.IsComplete(1) == secondFirst,
            "reload shows only the operation won first");
        Check(store.Writes.Count == 1 && store.Writes[0] == (secondFirst ? SecondKey : FirstKey),
            "duplicate completion writes only the winning operation's key once");
        Check(game.SwitchOperation(), "switch to the other operation after a win");
        Win(game);
        reloaded.Record(game);
        var both = store.Load();
        Check(both.IsComplete(0) && both.IsComplete(1) && store.Writes.Count == 2,
            "a later win persists independently without clearing the first completion");
    }

    private static void RecordsActualOperationAfterSwitch()
    {
        var menu = new OperationMenu();
        Check(menu.Start() && menu.Launch() && menu.Game.SwitchOperation() && menu.SelectedIndex == 0,
            "switch to Double Lock while the original selector entry is still remembered");
        Win(menu.Game);
        var progress = new Store().Load();
        progress.Record(menu.Game);
        Check(!progress.IsComplete(0) && progress.IsComplete(1), "credit the current operation after a gameplay switch");
    }

    private static void PersistsThirdWinInTheFourthRow()
    {
        var store = new Store();
        store.Values[FirstKey] = 1;
        var progress = store.Load();
        var game = new Mission();
        Check(game.SwitchThirdOperation(), "open Reverse Infiltration");
        Play(game, Move.Bypass, Move.Attack, Move.Observe);
        Check(game.Result == Outcome.Active && game.ThirdFinalRound, "round one marks the weakness");
        progress.Record(game);
        Check(!progress.IsComplete(3) && store.Writes.Count == 0, "round one does not save completion");
        Play(game, Move.Delay, Move.Attack, Move.Suppress);
        Check(game.Result == Outcome.Win, "Reverse Infiltration rescue succeeds");
        progress.Record(game);
        progress.Record(game);
        var reloaded = store.Load();
        Check(reloaded.IsComplete(0) && !reloaded.IsComplete(1) && !reloaded.IsComplete(2)
            && reloaded.IsComplete(3), "reload preserves the old OP01 mark and keeps training unmarked");
        Check(store.Writes.Count == 1 && store.Writes[0] == ThirdKey,
            "only the new operation key was saved");
    }

    private static void IgnoresNonWinningAndTrainingAttempts()
    {
        var store = new Store();
        store.Values[FirstKey] = 1;
        var progress = store.Load();
        var game = new Mission();
        Check(game.SwitchOperation(), "open Double Lock");
        Check(game.Pick(Move.Delay), "preview the first move");
        game.Cancel();
        progress.Record(game);
        Play(game, Move.Delay, Move.Attack, Move.Attack);
        Check(game.Result == Outcome.Active && !game.ShieldUp, "breaking the shield leaves the operation active");
        progress.Record(game);
        Play(game, Move.Pass, Move.Observe);
        Check(game.Result == Outcome.Loss, "Double Lock closes the gate");
        progress.Record(game);
        Check(progress.IsComplete(0) && !progress.IsComplete(1) && store.Writes.Count == 0,
            "cancel, shield break and loss leave existing marks intact");

        var trainingStore = new Store();
        var trainingProgress = trainingStore.Load();
        Check(game.SwitchOperation() && game.SwitchMode(), "enter training after loss");
        Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        Check(game.Result == Outcome.Win && game.Training, "win in adaptive training");
        trainingProgress.Record(game);
        Check(!trainingProgress.IsComplete(0) && !trainingProgress.IsComplete(1) && trainingStore.Writes.Count == 0,
            "a training win has no completion mark");
    }

    private static void RetriesFailedSaveAfterNextWin()
    {
        var store = new Store { CanSave = false };
        var progress = store.Load();
        var game = new Mission();
        Win(game);
        progress.Record(game);
        Check(progress.IsComplete(0) && !store.Load().IsComplete(0) && store.Writes.Count == 1,
            "a failed save preserves the session mark but does not survive reload");
        game.Restart();
        progress.Record(game);
        Check(store.Writes.Count == 1, "retrying the mission does not itself retry saving");
        store.CanSave = true;
        Win(game);
        progress.Record(game);
        progress.Record(game);
        Check(store.Load().IsComplete(0) && store.Writes.Count == 2 && store.Writes[1] == FirstKey,
            "the next win retries the failed save and stops writing after success");
    }

    private static void Win(Mission game)
    {
        if (game.SecondOperation)
        {
            Play(game, Move.Delay, Move.Attack, Move.Attack);
            Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        }
        else
        {
            Play(game, Move.Delay, Move.Observe, Move.Suppress);
        }
        Check(game.Result == Outcome.Win, "operation rescue succeeds");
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

    private sealed class Store
    {
        internal readonly Dictionary<string, int> Values = new Dictionary<string, int>();
        internal readonly List<string> Writes = new List<string>();
        internal bool CanSave = true;
        internal int Reads;

        internal OperationProgress Load() => new OperationProgress(Read, Save);

        private int Read(string key)
        {
            Reads++;
            return Values.TryGetValue(key, out int value) ? value : 0;
        }

        private bool Save(string key)
        {
            Writes.Add(key);
            if (!CanSave)
                return false;
            Values[key] = 1;
            return true;
        }
    }
}
