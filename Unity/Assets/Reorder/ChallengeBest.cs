using System;

namespace Reorder
{
    internal sealed class ChallengeBest
    {
        private const string ClassicKey = "REORDER.v1.challenge.best";
        private const string ExtendedKey = "REORDER.v1.challenge.extended.best";
        private readonly string key;
        private readonly Func<string, int, bool> save;
        private bool pending;

        internal int? Losses { get; private set; }

        internal ChallengeBest(Func<string, int> read, Func<string, int, bool> save,
            ChallengeCourse course = ChallengeCourse.Classic)
        {
            key = course == ChallengeCourse.Extended ? ExtendedKey : ClassicKey;
            this.save = save;
            try
            {
                int encoded = read(key);
                if (encoded >= 1 && encoded <= ChallengeRun.MaxLosses + 1) Losses = encoded - 1;
            }
            catch (Exception)
            {
                Losses = null;
            }
        }

        internal void Record(int losses)
        {
            if (losses < 0) return;
            int capped = Math.Min(losses, ChallengeRun.MaxLosses);
            if (!Losses.HasValue || capped < Losses.Value)
            {
                Losses = capped;
                pending = true;
            }
            if (!pending) return;
            try
            {
                pending = !save(key, Losses.Value + 1);
            }
            catch (Exception)
            {
                // Keep the session best; the next Record retries.
            }
        }
    }
}
