using System;
using System.Collections.Generic;
using Reorder;

internal static class RatingTests
{
    private const string FirstKey = "REORDER.v1.op01.best";
    private const string SecondKey = "REORDER.v1.op02.best";
    private const string ThirdKey = "REORDER.v1.op03.best";

    private static void TestSixthRating()
    {
        var store = new Store();
        store.Values["REORDER.v1.op05.best"] = (int)Grade.S;
        var ratings = store.Load();
        Check(ratings.Best(6) == Grade.None && ratings.Best(5) == Grade.S, "old save lacks OP06");
        var game = new Mission();
        Check(game.SwitchSixthOperation(), "OP06 entry");
        Lose(game, ratings);
        ratings.Record(game);
        game.Restart();
        Play(game, Move.Bypass, Move.Attack, Move.Attack, Move.Pass, Move.Observe, Move.Suppress);
        ratings.Record(game);
        CheckResult(ratings, Grade.A, 1, 6);
        Check(store.Values["REORDER.v1.op06.best"] == (int)Grade.A && store.Writes == 1,
            "OP06 uses its own rating key");
        var loaded = store.Load();
        Check(loaded.Best(5) == Grade.S && loaded.Best(6) == Grade.A, "OP05 and OP06 ratings reload");
    }

    private static void TestFifthRating()
    {
        var store = new Store();
        store.Values["REORDER.v1.op04.complete"] = 1;
        store.Values["REORDER.v1.op04.best"] = 3;
        var ratings = store.Load();
        Check(ratings.Best(4) == Grade.S, "Old OP04 rating loads");
        Check(ratings.Best(5) == Grade.None, "Missing OP05 rating is ungraded");
        Check(ratings.Best(2) == Grade.None, "Training is unaffected");
        var game = new Mission();
        Check(game.SwitchFifthOperation(), "Switch to OP05");
        ratings.Record(game);
        for (var loss = 0; loss < 2; loss++)
        {
            Play(game, Move.Pass, Move.Observe);
            ratings.Record(game);
            Check(store.Writes == 0 && ratings.Best(5) == Grade.None, "OP05 loss is not rated");
            game.Restart();
        }
        Play(game, Move.Delay, Move.Observe, Move.Attack, Move.Bypass);
        ratings.Record(game);
        Check(store.Writes == 0, "Unfinished OP05 is not rated");
        Play(game, Move.Suppress);
        ratings.Record(game);
        ratings.Record(game);
        CheckResult(ratings, Grade.B, 2, 5);
        Check(store.Writes == 1 && ratings.Best(5) == Grade.B, "Two losses earn B once");

        ratings = store.Load();
        Check(ratings.Best(5) == Grade.B, "B reloads");
        game = new Mission();
        Check(game.SwitchFifthOperation(), "Switch for A run");
        Play(game, Move.Pass, Move.Observe);
        ratings.Record(game);
        Check(store.Writes == 1, "Loss preserves B");
        game.Restart();
        Play(game, Move.Delay, Move.Observe, Move.Attack, Move.Bypass, Move.Suppress);
        ratings.Record(game);
        ratings.Record(game);
        CheckResult(ratings, Grade.A, 1, 5);
        Check(store.Writes == 2 && ratings.Best(5) == Grade.A, "One loss upgrades to A once");

        ratings = store.Load();
        Check(ratings.Best(5) == Grade.A, "A reloads");
        game = new Mission();
        Check(game.SwitchFifthOperation(), "Switch for S run");
        Play(game, Move.Delay, Move.Observe, Move.Attack, Move.Bypass, Move.Suppress);
        ratings.Record(game);
        ratings.Record(game);
        CheckResult(ratings, Grade.S, 0, 5);
        Check(store.Writes == 3 && ratings.Best(5) == Grade.S, "First try upgrades to S once");

        ratings = store.Load();
        game = new Mission();
        Check(game.SwitchFifthOperation(), "Switch for lower run");
        Play(game, Move.Pass, Move.Observe);
        ratings.Record(game);
        game.Restart();
        Play(game, Move.Delay, Move.Observe, Move.Attack, Move.Bypass, Move.Suppress);
        ratings.Record(game);
        Check(store.Writes == 3 && ratings.Best(5) == Grade.S, "Lower result does not downgrade S");
        Check(store.Load().Best(5) == Grade.S, "S reloads");
        Check(ratings.Best(4) == Grade.S && ratings.Best(2) == Grade.None, "Other ratings are preserved");
        Check(store.Values["REORDER.v1.op04.complete"] == 1 && store.Values["REORDER.v1.op04.best"] == 3, "Old OP04 values are preserved");
    }

    public static void Run()
    {
        TestFifthRating();
        TestSixthRating();
        GradesSilentInfiltration();
        CountsAcceptedCommandsAndPriorLosses();
        GradesWinsAndResetsRetries();
        KeepsRetriesAcrossOperationAndTrainingSwitches();
        CapsRetries();
        IgnoresDuplicateTerminalRecords();
        LoadsValidBestGradesIndependently();
        PersistsFailedHighGradeOnLaterLowerWin();
        Console.WriteLine("PASS operation ratings: command totals, prior losses, grade boundaries, operation isolation, reloads and save retry");
    }

    private static void GradesSilentInfiltration()
    {
        const string fourth = "REORDER.v1.op04.best";
        var store = new Store();
        store.Values[ThirdKey] = 3;
        store.Values[fourth] = 9;
        store.Values["REORDER.v1.op04.complete"] = 1;
        var ratings = store.Load();
        var game = new Mission();
        Check(game.SwitchFourthOperation() && ratings.Best(4) == Grade.None, "legacy completion is not a grade");
        Play(game, Move.Delay, Move.Observe, Move.Attack);
        ratings.Record(game);
        CheckResult(ratings, Grade.None, 0, 3);
        game.Restart();
        Play(game, Move.Pass, Move.Observe);
        ratings.Record(game);
        Check(store.Writes == 0, "no writes on failure or transmission");
        Play(game, Move.Bypass, Move.Attack, Move.Suppress);
        ratings.Record(game);
        CheckResult(ratings, Grade.A, 1, 5);
        var restored = store.Load();
        Check(store.Writes == 1 && restored.Best(4) == Grade.A && restored.Best(3) == Grade.S &&
            restored.Best(0) == Grade.None && restored.Best(2) == Grade.None, "OP04 has a separate best");
    }

    private static void CountsAcceptedCommandsAndPriorLosses()
    {
        var store = new Store();
        var ratings = store.Load();
        var game = new Mission();
        Check(game.Pick(Move.Delay), "preview before starting");
        game.Cancel();
        Check(!game.Confirm() && !game.Pick(Move.Observe), "cancelled or illegal commands cannot confirm");
        ratings.Record(game);
        Play(game, Move.Pass, Move.Observe);
        Check(game.Result == Outcome.Loss && game.History.Count == 3 && game.History[2] == Move.Close,
            "Pass then Observe triggers automatic closure");
        ratings.Record(game);
        Check(ratings.LastGrade == Grade.None && ratings.LastRetries == 0 && ratings.LastCommands == 2,
            "first loss displays zero prior losses and two commands including Pass but excluding Close");
        game.Restart();
        Lose(game, ratings);
        Check(ratings.LastGrade == Grade.None && ratings.LastRetries == 1 && ratings.LastCommands == 2,
            "second loss displays one prior loss");
        Check(ratings.Best(0) == Grade.None && store.Writes == 0, "losses leave persisted grades untouched");
    }

    private static void GradesWinsAndResetsRetries()
    {
        var store = new Store();
        var ratings = store.Load();
        var game = new Mission();
        WinFirst(game, ratings);
        CheckResult(ratings, Grade.S, 0, 3);
        game.Restart();
        Lose(game, ratings);
        game.Restart();
        WinFirst(game, ratings);
        CheckResult(ratings, Grade.A, 1, 3);
        game.Restart();
        Lose(game, ratings);
        Check(ratings.LastRetries == 0, "a new attempt after a win starts with no prior losses");
        game.Restart();
        Lose(game, ratings);
        game.Restart();
        WinFirst(game, ratings);
        CheckResult(ratings, Grade.B, 2, 3);
        Check(ratings.Best(0) == Grade.S && store.Load().Best(0) == Grade.S && store.Writes == 1,
            "a lower win never overwrites or rewrites the persisted high grade");
    }

    private static void KeepsRetriesAcrossOperationAndTrainingSwitches()
    {
        var store = new Store();
        var ratings = store.Load();
        var menu = new OperationMenu();
        var game = menu.Game;
        Check(menu.Start() && menu.Launch(), "start the first operation through the menu");
        Lose(game, ratings);
        Check(menu.ReturnToMenu() && menu.Select(1) && menu.Launch(), "select the second operation");
        Lose(game, ratings);
        Check(ratings.LastRetries == 0, "the second operation starts with its own retry count");
        Check(menu.ReturnToMenu() && menu.Select(3) && menu.Launch(), "select the third operation");
        Play(game, Move.Bypass, Move.Attack, Move.Observe, Move.Delay, Move.Attack, Move.Suppress);
        ratings.Record(game);
        CheckResult(ratings, Grade.S, 0, 6);
        Check(menu.ReturnToMenu() && menu.Select(2) && menu.Launch(), "select training");
        Lose(game, ratings);
        CheckResult(ratings, Grade.None, 0, 0);
        game.Restart();
        WinFirst(game, ratings);
        CheckResult(ratings, Grade.None, 0, 0);
        Check(ratings.Best(2) == Grade.None && store.Writes == 1, "training loss and win do not save a grade");
        Check(menu.ReturnToMenu() && menu.Select(0) && menu.Launch(), "return to the first operation");
        WinFirst(game, ratings);
        CheckResult(ratings, Grade.A, 1, 3);
        Check(game.SwitchOperation(), "toggle to the second operation from gameplay");
        Play(game, Move.Delay, Move.Attack, Move.Attack);
        ratings.Record(game);
        CheckResult(ratings, Grade.A, 1, 3);
        Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        ratings.Record(game);
        CheckResult(ratings, Grade.A, 1, 6);
        var reloaded = store.Load();
        Check(reloaded.Best(0) == Grade.A && reloaded.Best(1) == Grade.A && reloaded.Best(3) == Grade.S,
            "all three best grades reload into their matching rows");
        Check(store.Values[FirstKey] == 2 && store.Values[SecondKey] == 2 && store.Values[ThirdKey] == 3,
            "wins write the matching versioned keys with integer grades");
        var freshGame = new Mission();
        Lose(freshGame, reloaded);
        Check(reloaded.LastRetries == 0, "retry counts do not persist across ratings sessions");
    }

    private static void CapsRetries()
    {
        var ratings = new Store().Load();
        var game = new Mission();
        for (int attempt = 0; attempt < 1002; attempt++)
        {
            Lose(game, ratings);
            Check(ratings.LastRetries == Math.Min(attempt, 999), "displayed retries cap at 999");
            game.Restart();
        }
        WinFirst(game, ratings);
        CheckResult(ratings, Grade.B, 999, 3);
    }

    private static void IgnoresDuplicateTerminalRecords()
    {
        var ratings = new Store().Load();
        var first = new Mission();
        var second = new Mission();
        Lose(first, ratings);
        ratings.Record(first);
        Lose(second, ratings);
        Check(ratings.LastRetries == 1, "distinct missions count even at the same revision");
        ratings.Record(first);
        second.Restart();
        Lose(second, ratings);
        Check(ratings.LastRetries == 2, "only one record per terminal revision of each mission");
    }

    private static void LoadsValidBestGradesIndependently()
    {
        const string legacyKey = "REORDER.v1.op01.complete";
        var store = new Store { UnreadableKey = SecondKey };
        store.Values[FirstKey] = 4;
        store.Values[ThirdKey] = 1;
        store.Values[legacyKey] = 1;
        var ratings = store.Load();
        Check(ratings.Best(0) == Grade.None && ratings.Best(1) == Grade.None && ratings.Best(3) == Grade.B,
            "one invalid value and one failed read do not hide a different operation's saved grade");
        Check(ratings.Best(-1) == Grade.None && ratings.Best(2) == Grade.None && ratings.Best(7) == Grade.None,
            "training and invalid indices have no grade");
        Check(store.Writes == 0 && store.Values[legacyKey] == 1, "loading never modifies legacy completion");
        WinFirst(new Mission(), ratings);
        Check(store.Values[legacyKey] == 1 && store.Values[FirstKey] == 3, "a new grade uses its own key");
    }

    private static void PersistsFailedHighGradeOnLaterLowerWin()
    {
        var store = new Store { CanSave = false };
        var ratings = store.Load();
        var game = new Mission();
        WinFirst(game, ratings);
        Check(ratings.Best(0) == Grade.S && store.Load().Best(0) == Grade.None && store.Writes == 1,
            "a failed S write preserves the session high grade");
        ratings.Record(game);
        game.Restart();
        Lose(game, ratings);
        Check(store.Writes == 1, "duplicate result and loss do not retry the pending write");
        store.CanSave = true;
        game.Restart();
        WinFirst(game, ratings);
        CheckResult(ratings, Grade.A, 1, 3);
        Check(store.Load().Best(0) == Grade.S && ratings.Best(0) == Grade.S && store.Writes == 2,
            "the lower win saves the outstanding S grade instead of its own A grade");
    }

    private static void CheckResult(OperationRatings ratings, Grade grade, int retries, int commands)
    {
        Check(ratings.LastGrade == grade && ratings.LastRetries == retries && ratings.LastCommands == commands,
            $"expected {grade}, {retries} prior losses, {commands} commands, got {ratings.LastGrade}, {ratings.LastRetries}, {ratings.LastCommands}");
    }

    private static void Lose(Mission game, OperationRatings ratings)
    {
        Play(game, Move.Pass, Move.Observe);
        Check(game.Result == Outcome.Loss, "Pass and Observe lose");
        ratings.Record(game);
    }

    private static void WinFirst(Mission game, OperationRatings ratings)
    {
        Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        Check(game.Result == Outcome.Win, "Bypass, Observe and Suppress win the first operation");
        ratings.Record(game);
    }

    private static void Play(Mission game, params Move[] moves)
    {
        foreach (Move move in moves)
            Check(game.Pick(move) && game.Confirm(), "confirm " + move);
    }

    private static void Check(bool condition, string explanation)
    {
        if (!condition)
            throw new InvalidOperationException(explanation);
    }

    private sealed class Store
    {
        internal readonly Dictionary<string, int> Values = new Dictionary<string, int>();
        internal string UnreadableKey;
        internal bool CanSave = true;
        internal int Writes;

        internal OperationRatings Load() => new OperationRatings(Read, Save);

        private int Read(string key)
        {
            if (key == UnreadableKey)
                throw new InvalidOperationException("Cannot read the grade");
            return Values.TryGetValue(key, out int value) ? value : 0;
        }

        private bool Save(string key, int value)
        {
            Writes++;
            if (!CanSave)
                return false;
            Values[key] = value;
            return true;
        }
    }
}
