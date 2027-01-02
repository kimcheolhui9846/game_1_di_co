using System;

namespace Reorder
{
    internal sealed class OperationProgress
    {
        private static readonly string[] Keys =
            { "REORDER.v1.op01.complete", "REORDER.v1.op02.complete", "REORDER.v1.op03.complete", "REORDER.v1.op04.complete", "REORDER.v1.op05.complete", "REORDER.v1.op06.complete" };
        private readonly bool[] completed = new bool[Keys.Length];
        private readonly bool[] persisted = new bool[Keys.Length];
        private readonly Func<string, bool> save;

        internal OperationProgress(Func<string, int> read, Func<string, bool> save)
        {
            this.save = save;
            for (int i = 0; i < Keys.Length; i++)
                completed[i] = persisted[i] = read(Keys[i]) == 1;
        }

        internal bool IsComplete(int index)
        {
            int slot = OperationMenu.RecordSlot(index);
            return slot >= 0 && completed[slot];
        }

        internal void Record(Mission game)
        {
            if (game.Result != Outcome.Win || game.Training)
                return;

            int index = OperationMenu.RecordSlot(game);
            if (persisted[index])
                return;

            // The current session can show completion even if this save fails.
            completed[index] = true;
            persisted[index] = save(Keys[index]);
        }
    }
}
