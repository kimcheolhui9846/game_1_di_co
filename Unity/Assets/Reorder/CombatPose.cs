using UnityEngine;
using static Reorder.Ink;
using static Reorder.SkillSignals;

namespace Reorder
{
    // The atlas keeps the SVGs' common 320 x 480 coordinate space, including empty pixels.
    internal readonly struct CombatPose
    {
        readonly Texture2D atlas;
        readonly Rect body;
        readonly Color tint;

        CombatPose(Texture2D atlas, Rect body, Color tint)
        {
            this.atlas = atlas;
            this.body = body;
            this.tint = tint;
        }

        internal static bool Usable(Texture2D atlas) =>
            atlas != null && atlas.width == 2560 && atlas.height == 3840;

        static float Pulse(float p, float a, float b, float c) =>
            Ease(a, b, p) * (1 - Ease(b, c, p));

        internal static float Dash(float p) =>
            207 * Pulse(p, .20f, .45f, .97f) - 18 * Pulse(p, 0, .16f, .32f);

        internal static bool Draw(Texture2D atlas, Rect body, Actor actor, CombatFrame f, Color tint)
        {
            if (!f.Active || !Usable(atlas)) return false;
            var pose = new CombatPose(atlas, body, tint);
            if (actor == Actor.Warden && f.Impact > 0)
            {
                pose.Guard(f.Impact * (f.Action == Move.Suppress ? 1f : .58f));
                return true;
            }
            if (actor != f.Source) return false;
            float p = f.Phase;
            float cast = Pulse(p, 0, .32f, .93f);
            switch (actor)
            {
                case Actor.Lucid:
                    pose.Layer(0);
                    pose.Layer(1, 182, 117, -10 * cast);
                    break;
                case Actor.Aria:
                    pose.Layer(4, 263, 78, 180 * Ease(0, 1, p), 14 * cast, -13 * cast);
                    pose.Layer(2);
                    pose.Layer(3, 186, 120, -18 * cast + 23 * Pulse(p, .24f, .49f, .83f));
                    break;
                case Actor.Raven:
                    pose.Slash(p);
                    break;
            }
            return true;
        }

        // The blade and the grip layer share a shoulder joint in the original SVG.
        static void SwordArm(float p, out float x, out float y, out float angle)
        {
            float windup = Pulse(p, 0, .2f, .38f);
            float drive = Pulse(p, .19f, .46f, .96f);
            x = 29 * drive - 10 * windup;
            y = -16 * Pulse(p, .21f, .34f, .52f) - 9 * Pulse(p, .56f, .76f, .94f);
            angle = -72 * Pulse(p, .12f, .33f, .62f);
        }

        internal static Vector2 Grip(float p)
        {
            SwordArm(p, out float x, out float y, out float angle);
            float r = angle * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(987 + Dash(p), 735) + new Vector2(
                x - 25 + 63 * c - 78 * s, y - 346 + 63 * s + 78 * c) * Station.RavenScale;
        }

        void Slash(float p)
        {
            SwordArm(p, out float shoulder, out float lift, out float angle);
            float drive = Pulse(p, .19f, .46f, .96f);
            float windup = Pulse(p, 0, .2f, .38f);
            Layer(5, 148, 185, 23 * drive, 0, lift);
            Layer(6, 166, 247, 7 * drive, 0, lift);
            Layer(7, 166, 237, 16 * drive - 6 * windup, 0, lift);
            Layer(8, 185, 225, 16 * drive, 0, lift);
            Layer(9, 135, 124, angle, shoulder, lift);
            Layer(10, 197, 122, 39 * drive - 8 * windup, shoulder, lift + 8 * drive);
            Layer(11, 163, 104, 24 * drive, shoulder + 6 * drive, lift);
        }

        void Guard(float hit)
        {
            Layer(12);
            Layer(13, 182, 257, 8 * hit);
            Layer(14, 175, 98, 13 * hit, 22 * hit, hit);
            Layer(15, 143, 157, -6 * hit, 23 * hit, -6 * hit);
        }

        void Layer(int cell, float px = 0, float py = 0, float angle = 0, float dx = 0, float dy = 0)
        {
            var before = GUI.matrix;
            var old = GUI.color;
            float scale = body.width / 320;
            Rect r = body;
            r.position += new Vector2(dx, dy) * scale;
            if (angle != 0) GUIUtility.RotateAroundPivot(angle, Point(r.x + px * scale, r.y + py * scale));
            GUI.color = tint;
            var uv = new Rect((cell % 4) * .25f, (3 - cell / 4) * .25f, .25f, .25f);
            GUI.DrawTextureWithTexCoords(Pixel(r), atlas, uv);
            GUI.color = old;
            GUI.matrix = before;
        }
    }
}
