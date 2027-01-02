using Reorder;
using System;
using System.Collections.Generic;

internal static class ChallengeBestTests
{
    private const string Key = "REORDER.v1.challenge.best";
    private const string ExtendedKey = "REORDER.v1.challenge.extended.best";

    private sealed class Store
    {
        public int Value;
        public int Attempts;
        public int Writes;
        public bool Fail;
        public bool Throw;

        public ChallengeBest Open()
        {
            return new ChallengeBest(key =>
            {
                Check(key == Key, "read key");
                return Value;
            }, (key, value) =>
            {
                Check(key == Key, "save key");
                Attempts++;
                if (Throw) throw new InvalidOperationException("save");
                if (Fail) return false;
                Value = value;
                Writes++;
                return true;
            });
        }
    }

    public static void Run()
    {
        var store = new Store { Fail = true };
        var best = store.Open();
        Check(!best.Losses.HasValue && store.Attempts == 0, "missing is unrecorded without writes");
        best.Record(-1);
        Check(!best.Losses.HasValue && store.Attempts == 0, "negative ignored");
        best.Record(0);
        Check(best.Losses == 0 && store.Attempts == 1 && store.Writes == 0, "failed save keeps session best");
        store.Fail = false;
        best.Record(3);
        Check(best.Losses == 0 && store.Value == 1 && store.Writes == 1, "worse run retries best");
        best.Record(0);
        best.Record(4);
        best.Record(-1);
        Check(store.Attempts == 2, "saved best avoids writes");
        Check(store.Open().Losses == 0 && store.Attempts == 2, "zero roundtrip");

        store = new Store { Throw = true };
        best = store.Open();
        best.Record(2);
        Check(best.Losses == 2 && store.Attempts == 1, "throwing save keeps session best");
        store.Throw = false;
        best.Record(2);
        Check(store.Value == 3 && store.Writes == 1, "tie retries");
        best.Record(1);
        Check(best.Losses == 1 && store.Value == 2 && store.Writes == 2, "improvement saved");

        store = new Store();
        best = store.Open();
        best.Record(int.MaxValue);
        Check(best.Losses == 9999 && store.Value == 10000 && store.Writes == 1, "cap before encoding");
        best.Record(9999);
        best.Record(10000);
        Check(store.Attempts == 1, "capped values are equal");
        Check(store.Open().Losses == 9999, "cap roundtrip");

        store = new Store { Value = 8 };
        best = store.Open();
        best.Record(8);
        Check(best.Losses == 7 && store.Attempts == 0, "existing value is kept");

        foreach (var raw in new[] { 0, -1, 10001, int.MinValue, int.MaxValue })
        {
            store = new Store { Value = raw };
            Check(!store.Open().Losses.HasValue && store.Attempts == 0, "invalid value is unrecorded");
        }

        var unreadable = new ChallengeBest(key => throw new InvalidOperationException("read"), (key, value) => true);
        Check(!unreadable.Losses.HasValue, "read failure is unrecorded");

        KeepCourseRecordsAndRetriesIndependent();
        Console.WriteLine("PASS challenge best: independent course records, load, save, retry, cap");
    }

    private static void KeepCourseRecordsAndRetriesIndependent()
    {
        var values = new Dictionary<string, int> { [Key] = 4, [ExtendedKey] = 10001 };
        var attempts = new List<string>();
        bool fail = true;
        int Read(string key) => values[key];
        bool Save(string key, int value)
        {
            attempts.Add(key);
            if (fail) return false;
            values[key] = value;
            return true;
        }

        ChallengeBest OpenExtended() => new ChallengeBest(Read, Save, ChallengeCourse.Extended);

        var classic = new ChallengeBest(Read, Save);
        var extended = OpenExtended();
        Check(classic.Losses == 3 && !extended.Losses.HasValue && attempts.Count == 0,
            "a valid legacy C record is preserved while malformed X loads as unrecorded");

        classic.Record(1);
        extended.Record(4);
        Check(classic.Losses == 1 && extended.Losses == 4 && values[Key] == 4 && values[ExtendedKey] == 10001
            && attempts.Count == 2 && attempts[0] == Key && attempts[1] == ExtendedKey,
            "failed writes retain each course's session best independently");
        fail = false;
        extended.Record(2);
        Check(values[ExtendedKey] == 3 && extended.Losses == 2 && values[Key] == 4 && classic.Losses == 1
            && attempts.Count == 3 && attempts[2] == ExtendedKey,
            "a better X run saves only its new best while C is pending");
        classic.Record(5);
        Check(values[Key] == 2 && values[ExtendedKey] == 3 && classic.Losses == 1
            && attempts.Count == 4 && attempts[3] == Key,
            "a worse C run retries only its session best");
        Check(new ChallengeBest(Read, Save).Losses == 1 && OpenExtended().Losses == 2,
            "both saved bests reload independently");

        values[Key] = -1;
        classic = new ChallengeBest(Read, Save);
        Check(!classic.Losses.HasValue && OpenExtended().Losses == 2,
            "malformed C does not affect valid X");
        classic.Record(0);
        Check(values[Key] == 1 && values[ExtendedKey] == 3, "the next valid C run replaces malformed C only");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
