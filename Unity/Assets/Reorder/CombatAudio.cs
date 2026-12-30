using UnityEngine;

namespace Reorder
{
    // One voice belongs to this operation. New commands interrupt its entire previous cue.
    internal sealed class CombatAudio
    {
        readonly CombatCues cues = new CombatCues();
        readonly AudioClip[] clips =
        {
            null,
            Resources.Load<AudioClip>("Reorder/Audio/confirm"),
            Resources.Load<AudioClip>("Reorder/Audio/block"),
            Resources.Load<AudioClip>("Reorder/Audio/cut"),
            Resources.Load<AudioClip>("Reorder/Audio/rescue"),
            Resources.Load<AudioClip>("Reorder/Audio/lock")
        };
        readonly AudioSource source;
        AudioListener listener;

        public CombatAudio(GameObject owner)
        {
            source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0;
        }

        public void Enable()
        {
            foreach (var active in Object.FindObjectsByType<AudioListener>())
                if (active.isActiveAndEnabled) return;

            if (!listener) listener = source.gameObject.AddComponent<AudioListener>();
            listener.enabled = true;
        }

        public void Disable()
        {
            Clear();
            if (listener) listener.enabled = false;
        }

        public void Configure(int volume, bool muted)
        {
            source.volume = volume / 100f;
            source.mute = muted;
        }

        public void Pause() => source.Pause();
        public void Resume() => source.UnPause();

        public void Clear()
        {
            cues.Clear();
            source.Stop();
            source.clip = null;
        }

        public void Confirm(Move move, Mission game, float now) =>
            Play(cues.Start(move, game.Result, game.Revision, now));

        public void Update(int revision, float now) => Play(cues.Poll(revision, now));

        void Play(Cue cue)
        {
            if (cue == Cue.None) return;
            source.Stop();
            source.clip = clips[(int)cue];
            if (source.clip) source.Play();
        }
    }
}
