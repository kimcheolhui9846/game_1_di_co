using System;

namespace Reorder
{
    internal sealed class ChallengeRun
    {
        internal const int MaxLosses = 9999;
        private readonly int[] lossesBySlot = new int[5];
        private int? recordedRevision;

        internal bool Active { get; private set; }
        internal bool Finished { get; private set; }
        internal int Losses { get; private set; }

        internal static Grade GradeFor(int losses) => losses switch
        {
            0 => Grade.S,
            1 => Grade.A,
            2 => Grade.A,
            _ => Grade.B
        };

        internal void Reset(bool active)
        {
            Active = active;
            Finished = false;
            Losses = 0;
            Array.Clear(lossesBySlot, 0, lossesBySlot.Length);
            recordedRevision = null;
        }

        internal int LossesAt(int slot) => lossesBySlot[slot];

        internal bool HasRecorded(int revision) => recordedRevision == revision;

        internal bool Record(int revision, Outcome result, int slot)
        {
            if (!Active || Finished || slot < 0 || slot >= lossesBySlot.Length || HasRecorded(revision)
                || (result != Outcome.Win && result != Outcome.Loss))
                return false;

            recordedRevision = revision;
            if (result == Outcome.Loss)
            {
                if (Losses < MaxLosses)
                    Losses++;
                if (lossesBySlot[slot] < MaxLosses)
                    lossesBySlot[slot]++;
                return false;
            }

            Finished = slot == lossesBySlot.Length - 1;
            return Finished;
        }
    }
}
