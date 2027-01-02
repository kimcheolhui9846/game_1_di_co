namespace Reorder
{
    public readonly struct CombatFrame
    {
        public bool Active { get; }
        public Actor Source { get; }
        public Move Action { get; }
        public float Phase { get; }
        public float Impact { get; }
        public float Zoom { get; }

        internal CombatFrame(Actor source, Move action, float phase, float impact, float zoom)
        {
            Active = true;
            Source = source;
            Action = action;
            Phase = phase;
            Impact = impact;
            Zoom = zoom;
        }
    }

    public sealed class CombatMotion
    {
        private const float Duration = 0.72f;
        private const float Contact = 0.46f;
        internal const float ContactSeconds = Duration * Contact;

        private Actor source;
        private Move action;
        private int cueRevision;
        private float startedAt;

        public bool Confirm(Mission mission, float now)
        {
            Actor confirmedSource = mission.Current;
            Move confirmedAction = mission.Selected;
            if (!mission.Confirm())
                return false;

            source = confirmedSource;
            action = confirmedAction == Move.Pass ? Move.None : confirmedAction;
            cueRevision = mission.Revision;
            startedAt = now;
            return true;
        }

        public CombatFrame Sample(int revision, float now)
        {
            float elapsed = now - startedAt;
            // The range checks also exclude non-finite clock values.
            if (action == Move.None || revision != cueRevision ||
                !(startedAt >= 0f && elapsed >= 0f && elapsed < Duration))
                return default;

            float phase = elapsed / Duration;
            float impact = 0f;
            float zoom = 0f;
            if (action == Move.Attack || action == Move.Suppress)
            {
                impact = Pulse(phase, 0.40f, 0.78f);
                float maxZoom = action == Move.Suppress ? 0.035f : 0.024f;
                zoom = Pulse(phase, 0f, 1f) * maxZoom;
            }

            return new CombatFrame(source, action, phase, impact, zoom);
        }

        private static float Pulse(float phase, float onset, float end)
        {
            if (phase <= onset || phase >= end)
                return 0f;

            float amount = phase < Contact
                ? (phase - onset) / (Contact - onset)
                : (end - phase) / (end - Contact);
            return amount * amount * (3f - 2f * amount);
        }
    }
}
