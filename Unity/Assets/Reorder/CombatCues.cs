namespace Reorder
{
    internal enum Cue { None, Confirm, Block, Cut, Rescue, Lock }

    internal sealed class CombatCues
    {
        private const float OutcomeSeconds = 0.56f;
        private const float ExpirySeconds = 0.90f;

        private Cue impact;
        private Cue outcome;
        private int startedRevision;
        private float contactAt;
        private float outcomeAt;
        private float expiresAt;
        private float lastObservedAt;

        public Cue Start(Move move, Outcome result, int revision, float now)
        {
            Clear();
            if (!(now >= 0f && now < float.PositiveInfinity))
                return Cue.None;

            switch (move)
            {
                case Move.Attack:
                    impact = Cue.Block;
                    break;
                case Move.Suppress:
                    impact = Cue.Cut;
                    break;
                case Move.Delay:
                case Move.Bypass:
                case Move.Pass:
                case Move.Observe:
                    break;
                default:
                    return Cue.None;
            }

            outcome = result switch
            {
                Outcome.Win => Cue.Rescue,
                Outcome.Loss => Cue.Lock,
                _ => Cue.None
            };
            startedRevision = revision;
            lastObservedAt = now;
            // Store deadlines at the same float precision as the sample clock.
            contactAt = now + CombatMotion.ContactSeconds;
            outcomeAt = now + OutcomeSeconds;
            expiresAt = now + ExpirySeconds;
            return Cue.Confirm;
        }

        public Cue Poll(int revision, float now)
        {
            if (impact == Cue.None && outcome == Cue.None)
                return Cue.None;

            if (revision != startedRevision || !(now >= lastObservedAt && now < expiresAt))
            {
                Clear();
                return Cue.None;
            }

            lastObservedAt = now;
            if (now >= outcomeAt)
            {
                // A late frame can play the outcome and discards any missed impact.
                Cue cue = outcome;
                Clear();
                return cue;
            }

            if (now < contactAt)
                return Cue.None;

            Cue contact = impact;
            impact = Cue.None;
            return contact;
        }

        public void Clear()
        {
            impact = Cue.None;
            outcome = Cue.None;
        }
    }
}
