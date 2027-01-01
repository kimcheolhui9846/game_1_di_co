namespace Reorder
{
    internal sealed class ChallengeRun
    {
        internal const int MaxLosses = 9999;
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
            recordedRevision = null;
        }

        internal bool HasRecorded(int revision) => recordedRevision == revision;

        internal bool Record(int revision, Outcome result, bool finalOperation)
        {
            if (!Active || Finished || result == Outcome.Active || HasRecorded(revision))
                return false;

            recordedRevision = revision;
            if (result == Outcome.Loss)
            {
                if (Losses < MaxLosses)
                    Losses++;
                return false;
            }

            Finished = finalOperation;
            return Finished;
        }
    }
}
