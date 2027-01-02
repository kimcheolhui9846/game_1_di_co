using UnityEngine;
using static Reorder.Ink;
using static Reorder.SkillSignals;

namespace Reorder
{
    internal static class StrikeEffects
    {
        static readonly Vector2 Shield = new Vector2(1576, 535);

        internal static void Draw(CombatFrame f, bool layered)
        {
            if (!f.Active || (f.Action != Move.Attack && f.Action != Move.Suppress)) return;
            bool suppress = f.Action == Move.Suppress;
            Color color = Accent(f.Source);
            if (f.Source == Actor.Aria) Bolt(f.Phase, color);
            else Sweep(f.Phase, color, suppress, layered);
            if (f.Phase >= .40f && f.Phase < .94f) Contact(f.Phase, color, suppress);
        }

        static void Bolt(float p, Color color)
        {
            Vector2 origin = new Vector2(762, 394);
            float charge = Ease(0, .16f, p) * (1 - Ease(.16f, .40f, p));
            Disc(origin.x, origin.y, 46 * charge, 46 * charge, Fade(color, .40f));
            Disc(origin.x, origin.y, 15 * charge, 15 * charge, Paper);
            float head = Ease(.12f, .43f, p), tail = Ease(.18f, .59f, p);
            if (tail >= head) return;
            Vector2 a = Vector2.Lerp(origin, Shield, tail);
            Vector2 b = Vector2.Lerp(origin, Shield, head);
            Stroke(a, b, 32, Fade(color, .14f));
            Stroke(a, b, 12, color);
            Stroke(a, b, 4, Paper);
            Vector2 wing = new Vector2(-43, -8);
            Stroke(b, b + wing + Vector2.up * 13, 4, color);
            Stroke(b, b + wing + Vector2.down * 13, 4, color);
        }

        // A swept cutting edge. Fan samples are positions along the arc, independent of frame rate.
        static void Sweep(float p, Color color, bool suppress, bool layered)
        {
            float intensity = Ease(.18f, .33f, p) * (1 - Ease(.57f, .78f, p));
            if (intensity <= 0) return;
            float head = Ease(.22f, .61f, p);
            float tail = Ease(.35f, .77f, p);
            var grip = layered ? CombatPose.Grip(p) : new Vector2(1020, 501);
            float reach = layered ? 320 : 566;
            Vector2 tip = grip;
            for (int i = 0; i <= 24; ++i)
            {
                float u = i / 24f;
                float t = Mathf.Lerp(tail, head, u);
                float angle = layered ? Mathf.Lerp(-.27f, .61f, t) : Mathf.Lerp(-.23f, .22f, t);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 edge = grip + direction * (reach - 34 * (1 - u));
                if (i > 0)
                {
                    Stroke(tip, edge, 38 * u, Fade(color, .22f * intensity));
                    Stroke(tip, edge, 15 * u, Fade(color, intensity));
                    Stroke(tip, edge, 5 * u, Fade(Paper, intensity));
                }
                tip = edge;
            }
            Stroke(grip, tip, 17, Fade(color, intensity * .46f));
            Stroke(grip, tip, 5, Fade(Paper, intensity));
            if (suppress)
            {
                Vector2 offset = new Vector2(-8, 24);
                Stroke(grip + offset, tip + offset, 4, Fade(Mint, intensity));
            }
        }

        static void Contact(float p, Color color, bool suppress)
        {
            float fade = Ease(.40f, .46f, p) * (1 - Ease(.52f, .94f, p));
            float distance = 1 - Mathf.Pow(1 - Mathf.InverseLerp(.4f, .94f, p), 3);
            float radius = (suppress ? 140 : 98) * distance;
            Vector2 center = Shield + Vector2.right * (suppress ? 22 : 11);
            Disc(center.x, center.y, 85 * fade, 85 * fade, Fade(color, .23f * fade));
            for (int i = 0; i < 14; ++i)
            {
                float angle = i * 2.4f;
                Vector2 ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float reach = radius * (1 + .20f * (i % 3));
                Stroke(center + ray * reach * (1 - .68f * fade), center + ray * reach,
                    i % 2 == 0 ? 5 : 3, Fade(i % 3 == 0 ? Paper : color, fade));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                if (suppress)
                {
                    Vector2 cut = new Vector2(1, side * .84f) * (radius + 17);
                    Stroke(center - cut, center + cut, 17, Fade(color, .55f * fade));
                    Stroke(center - cut, center + cut, 5, Fade(Paper, fade));
                }
                else
                {
                    Vector2 corner = center + new Vector2(radius * .62f * side, 0);
                    Stroke(center - Vector2.up * radius, corner, 5, Fade(Danger, fade));
                    Stroke(center + Vector2.up * radius, corner, 5, Fade(Danger, fade));
                }
            }
        }
    }
}
