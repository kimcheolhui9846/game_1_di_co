using Reorder;
using System;

internal static class ChallengeBestTests
{
    private const string Key = "REORDER.v1.challenge.best";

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

        Console.WriteLine("PASS challenge best: load, save, retry, cap");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
