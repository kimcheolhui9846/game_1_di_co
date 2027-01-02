using System;

namespace Reorder
{
    internal enum ChallengeCourse { Classic, Extended }

    internal sealed class ChallengeRun
    {
        internal const int MaxLosses = 9999;
        private int[] lossesBySlot = new int[5];
        private int? recordedRevision;

        internal bool Active { get; private set; }
        internal bool Finished { get; private set; }
        internal ChallengeCourse Course { get; private set; }
        internal int Length => lossesBySlot.Length;
        internal int Losses { get; private set; }

        internal static Grade GradeFor(int losses) => losses switch
        {
            0 => Grade.S,
            1 => Grade.A,
            2 => Grade.A,
            _ => Grade.B
        };

        internal void Reset(bool active, ChallengeCourse course = ChallengeCourse.Classic)
        {
            Active = active;
            Finished = false;
            Course = course;
            Losses = 0;
            int length = course == ChallengeCourse.Extended ? 6 : 5;
            if (Length == length)
                Array.Clear(lossesBySlot, 0, Length);
            else
                lossesBySlot = new int[length];
            recordedRevision = null;
        }

        internal int LossesAt(int slot) => lossesBySlot[slot];

        internal bool HasRecorded(int revision) => recordedRevision == revision;

        internal bool Record(int revision, Outcome result, int slot)
        {
            if (!Active || Finished || slot < 0 || slot >= Length || HasRecorded(revision)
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

            Finished = slot == Length - 1;
            return Finished;
        }
    }
}
