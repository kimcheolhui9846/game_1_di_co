using System;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Reorder
{
    internal enum Grade { None = 0, B = 1, A = 2, S = 3 }

    internal sealed class OperationRatings
    {
        private const int ThirdOperationSlot = 2;
        private const int MaxRetries = 999;
        private static readonly string[] Keys =
            { "REORDER.v1.op01.best", "REORDER.v1.op02.best", "REORDER.v1.op03.best" };

        private readonly Grade[] best = new Grade[Keys.Length];
        private readonly Grade[] persisted = new Grade[Keys.Length];
        private readonly int[] retries = new int[Keys.Length];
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
            for (int index = 0; index < Keys.Length; index++)
                best[index] = persisted[index] = ReadGrade(read, Keys[index]);
        }

        internal Grade LastGrade { get; private set; }
        internal int LastRetries { get; private set; }
        internal int LastCommands { get; private set; }

        internal Grade Best(int menuIndex) => menuIndex switch
        {
            0 => best[0],
            1 => best[1],
            OperationMenu.ThirdOperationIndex => best[ThirdOperationSlot],
            _ => Grade.None
        };

        internal void Record(Mission game)
        {
            if (game.Result == Outcome.Active)
                return;

            RecordedRevision last = recorded.GetValue(game, _ => new RecordedRevision());
            if (last.Value == game.Revision)
                return;
            last.Value = game.Revision;

            if (game.Training)
            {
                LastGrade = Grade.None;
                LastRetries = LastCommands = 0;
                return;
            }

            int index = game.ThirdOperation ? ThirdOperationSlot : game.SecondOperation ? 1 : 0;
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
            SaveBest(index);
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

        private void SaveBest(int index)
        {
            if (best[index] <= persisted[index])
                return;

            try
            {
                if (save(Keys[index], (int)best[index]))
                    persisted[index] = best[index];
            }
            catch (Exception)
            {
                // Keep the session best available for the next win to save.
            }
        }
    }
}
