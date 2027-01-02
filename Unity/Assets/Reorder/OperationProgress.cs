using System;

namespace Reorder
{
    internal sealed class OperationProgress
    {
        private readonly bool[] completed = new bool[OperationCatalog.RecordCount];
        private readonly bool[] persisted = new bool[OperationCatalog.RecordCount];
        private readonly Func<string, bool> save;

        internal OperationProgress(Func<string, int> read, Func<string, bool> save)
        {
            this.save = save;
            for (int i = 0; i < OperationCatalog.RowCount; i++)
            {
                var operation = OperationCatalog.At(i);
                int slot = operation.RecordSlot;
                if (slot >= 0)
                    completed[slot] = persisted[slot] = read(operation.CompleteKey) == 1;
            }
        }

        internal bool IsComplete(int index)
        {
            int slot = OperationCatalog.RecordSlot(index);
            return slot >= 0 && completed[slot];
        }

        internal void Record(Mission game)
        {
            if (game.Result != Outcome.Win)
                return;

            var operation = OperationCatalog.ForMission(game);
            int slot = operation.RecordSlot;
            if (slot < 0 || persisted[slot])
                return;

            // The current session can show completion even if this save fails.
            completed[slot] = true;
            persisted[slot] = save(operation.CompleteKey);
        }
    }
}
