using System;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Reorder
{
    internal enum Grade { None = 0, B = 1, A = 2, S = 3 }

    internal sealed class OperationRatings
    {
        private const int MaxRetries = 999;
        private readonly Grade[] best = new Grade[OperationCatalog.RecordCount];
        private readonly Grade[] persisted = new Grade[OperationCatalog.RecordCount];
        private readonly int[] retries = new int[OperationCatalog.RecordCount];
        private readonly Func<string, int, bool> save;
        private readonly ConditionalWeakTable<Mission, RecordedRevision> recorded =
            new ConditionalWeakTable<Mission, RecordedRevision>();

        private sealed class RecordedRevision
        {
            internal int? Value;
        }

        internal OperationRatings(Func<string, int> read, Func<string, int, bool> save)
        {
            this.save = save;
            for (int i = 0; i < OperationCatalog.RowCount; i++)
            {
                var operation = OperationCatalog.At(i);
                int slot = operation.RecordSlot;
                if (slot >= 0)
                    best[slot] = persisted[slot] = ReadGrade(read, operation.BestKey);
            }
        }

        internal Grade LastGrade { get; private set; }
        internal int LastRetries { get; private set; }
        internal int LastCommands { get; private set; }

        internal Grade Best(int menuIndex)
        {
            int slot = OperationCatalog.RecordSlot(menuIndex);
            return slot >= 0 ? best[slot] : Grade.None;
        }

        internal void Record(Mission game)
        {
            if (game.Result == Outcome.Active)
                return;

            RecordedRevision last = recorded.GetValue(game, _ => new RecordedRevision());
            if (last.Value == game.Revision)
                return;
            last.Value = game.Revision;

            var operation = OperationCatalog.ForMission(game);
            int index = operation.RecordSlot;
            if (index < 0)
            {
                LastGrade = Grade.None;
                LastRetries = LastCommands = 0;
                return;
            }

            LastRetries = retries[index];
            LastCommands = game.History.Count(move => move != Move.Close);
            if (game.Result == Outcome.Loss)
            {
                LastGrade = Grade.None;
                retries[index] = Math.Min(LastRetries + 1, MaxRetries);
                return;
            }

            LastGrade = LastRetries switch
            {
                0 => Grade.S,
                1 => Grade.A,
                _ => Grade.B
            };
            retries[index] = 0;
            if (LastGrade > best[index])
                best[index] = LastGrade;
            SaveBest(index, operation.BestKey);
        }

        private static Grade ReadGrade(Func<string, int> read, string key)
        {
            try
            {
                int value = read(key);
                return value >= (int)Grade.B && value <= (int)Grade.S ? (Grade)value : Grade.None;
            }
            catch (Exception)
            {
                return Grade.None;
            }
        }

        private void SaveBest(int index, string key)
        {
            if (best[index] <= persisted[index])
                return;

            try
            {
                if (save(key, (int)best[index]))
                    persisted[index] = best[index];
            }
            catch (Exception)
            {
                // Keep the session best available for the next win to save.
            }
        }
    }
}
