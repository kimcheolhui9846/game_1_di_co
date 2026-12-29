using UnityEngine;
using static Reorder.Ink;

namespace Reorder
{
    internal static class SkillSignals
    {
        internal static void Draw(CombatFrame f, Outcome result)
        {
            if (!f.Active || (f.Action != Move.Delay && f.Action != Move.Bypass && f.Action != Move.Observe)) return;
            bool observe = f.Action == Move.Observe;
            bool bypass = f.Action == Move.Bypass;
            float p = Mathf.Clamp01(f.Phase);
            float alpha = Ease(0f, .08f, p) * (1f - Ease(.84f, 1f, p));
            float head = Ease(.02f, .64f, p);
            float finish = Ease(.56f, .8f, p);
            Color color = observe ? Accent(Actor.Aria) : Mint;
            Vector2 start = observe ? new Vector2(762f, 394f) : new Vector2(405f, 466f);
            Vector2 bend = observe ? new Vector2(1190f, 310f) : bypass ? new Vector2(650f, 700f) : new Vector2(990f, 330f);
            Vector2 end = bypass ? new Vector2(990f, 620f) : new Vector2(1576f, 545f);

            Trail(start, bend, end, head, color, alpha);
            Ring(start, 18f + 8f * head, 0f, 1f, 2f, Fade(color, alpha * .7f));

            if (f.Action == Move.Delay)
            {
                for (int i = 0; i < 5; i++)
                {
                    float u = Ease(.08f + i * .065f, .5f + i * .065f, p);
                    if (u <= 0f || u >= 1f) continue;
                    Vector2 a = Point(start, bend, end, Mathf.Max(0f, u - .022f));
                    Vector2 b = Point(start, bend, end, u);
                    Stroke(a, b, 9f, Fade(color, alpha * .65f));
                    Stroke(a, b, 3f, Fade(Paper, alpha));
                }
            }

            // Observe may resolve straight into a loss: the trail fades with no success mark.
            if (finish <= 0f || result == Outcome.Loss) return;
            float shown = alpha * finish;

            if (bypass) Chevrons(end, (end - bend).normalized, p, shown);
            else if (observe) Scan(end, color, finish, shown);
            else Pause(end, color, finish, shown);
        }

        static void Trail(Vector2 a, Vector2 b, Vector2 c, float head, Color color, float alpha)
        {
            const int steps = 30;
            Vector2 previous = a;
            for (int i = 1; i <= steps && (i - 1f) / steps < head; i++)
            {
                float u = Mathf.Min((float)i / steps, head);
                Vector2 next = Point(a, b, c, u);
                float strength = alpha * Mathf.Lerp(.35f, 1f, head > 0f ? u / head : 0f);
                Stroke(previous, next, 14f, Fade(color, strength * .06f));
                Stroke(previous, next, 6f, Fade(color, strength * .14f));
                Stroke(previous, next, 2f, Fade(color, strength * .8f));
                previous = next;
            }
            Disc(previous.x, previous.y, 9f, 9f, Fade(color, alpha * .2f));
            Disc(previous.x, previous.y, 3.5f, 3.5f, Fade(Paper, alpha));
        }

        static void Pause(Vector2 center, Color color, float progress, float alpha)
        {
            for (int i = 0; i < 4; i++)
                Ring(center, Mathf.Lerp(94f, 74f, progress), i * .25f + .035f, i * .25f + .035f + .17f * progress, 4f, Fade(color, alpha));
            float half = 27f * progress;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 offset = new Vector2(side * 13f, 0f);
                Vector2 rise = new Vector2(0f, half);
                Stroke(center + offset - rise, center + offset + rise, 16f, Fade(color, alpha * .18f));
                Stroke(center + offset - rise, center + offset + rise, 8f, Fade(color, alpha));
            }
        }

        static void Chevrons(Vector2 end, Vector2 forward, float phase, float alpha)
        {
            Vector2 normal = new Vector2(-forward.y, forward.x);
            float advance = 24f * Ease(.58f, .96f, phase);
            for (int i = 0; i < 3; i++)
            {
                Vector2 tip = end + forward * (i * 28f - 24f + advance);
                Vector2 back = tip - forward * 18f;
                Color tint = Fade(Mint, alpha * (.45f + i * .25f));
                Stroke(back + normal * 17f, tip, 5f, tint);
                Stroke(back - normal * 17f, tip, 5f, tint);
            }
        }

        static void Scan(Vector2 target, Color color, float progress, float alpha)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector2 center = target + new Vector2(0f, Mathf.Lerp(-82f - i * 20f, (i - 1) * 24f, progress));
                Diamond(center, 68f - i * 7f, 18f, 2.5f, Fade(color, alpha * (1f - i * .2f)));
            }
            Diamond(target, 12f, 12f, 3f, Fade(Paper, alpha));
        }

        static void Diamond(Vector2 c, float x, float y, float width, Color color)
        {
            Vector2 top = c + new Vector2(0f, -y), right = c + new Vector2(x, 0f);
            Vector2 bottom = c + new Vector2(0f, y), left = c + new Vector2(-x, 0f);
            Stroke(top, right, width, color);
            Stroke(right, bottom, width, color);
            Stroke(bottom, left, width, color);
            Stroke(left, top, width, color);
        }

        static void Ring(Vector2 center, float radius, float from, float to, float width, Color color)
        {
            Vector2 previous = center + new Vector2(Mathf.Cos(from * Mathf.PI * 2f), Mathf.Sin(from * Mathf.PI * 2f)) * radius;
            for (int i = 1; i <= 12; i++)
            {
                float angle = Mathf.Lerp(from, to, i / 12f) * Mathf.PI * 2f;
                Vector2 next = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                Stroke(previous, next, width, color);
                previous = next;
            }
        }

        static Vector2 Point(Vector2 a, Vector2 b, Vector2 c, float t) =>
            Vector2.Lerp(Vector2.Lerp(a, b, t), Vector2.Lerp(b, c, t), t);
        internal static void Stroke(Vector2 a, Vector2 b, float width, Color color) => Line(a.x, a.y, b.x, b.y, width, color);
        internal static Color Fade(Color color, float alpha) { color.a *= alpha; return color; }
        internal static float Ease(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
