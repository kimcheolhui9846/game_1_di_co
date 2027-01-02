using UnityEngine;

namespace Reorder
{
    using static Reorder.Ink;

    internal sealed class Station
    {
        static readonly string[] Numbers = { "01", "02", "03", "04" };
        internal const float RavenScale = 390f / 446;
        const float LucidScale = 350f / 434, AriaScale = 370f / 439, WardenScale = 433f / 446;
        readonly Texture2D lucid, aria, raven, warden, platform, layers;
        readonly Color navy = Hex("0B1324"), frame = Hex("1B2942"), bevel = Hex("40516D"), door = Hex("253451");
        readonly Color amber = Hex("FFD58A"), pale = Hex("FFF0C4"), orange = Hex("E8842F"), violet = Hex("C9B4FF");

        internal Station()
        {
            lucid = Resources.Load<Texture2D>("Reorder/lucid");
            aria = Resources.Load<Texture2D>("Reorder/aria");
            raven = Resources.Load<Texture2D>("Reorder/raven");
            warden = Resources.Load<Texture2D>("Reorder/warden");
            platform = Resources.Load<Texture2D>("Reorder/platform");
            layers = Resources.Load<Texture2D>("Reorder/motion");
        }

        internal void Paint(Mission m, float aperture, CombatFrame cue)
        {
            var matrix = GUI.matrix;
            var color = GUI.color;
            BeginStage(cue.Zoom);
            try
            {
                Backdrop();
                bool bladeClear = !cue.Active || cue.Action != Move.Suppress || cue.Phase >= .78f;
                Gate(m, Mathf.Clamp(aperture, -1f, 1f), bladeClear);
                Character(m, cue, Actor.Lucid, lucid, 330, LucidScale);
                Character(m, cue, Actor.Aria, aria, 665, AriaScale);
                Character(m, cue, Actor.Raven, raven, 987, RavenScale);
                Character(m, cue, Actor.Warden, warden, 1652, WardenScale);
                SkillSignals.Draw(cue, m.Result);
                StrikeEffects.Draw(cue, CombatPose.Usable(layers));
            }
            finally
            {
                GUI.matrix = matrix;
                GUI.color = color;
                EndStage();
            }
            Nameplate(m, Actor.Lucid, 330, LucidScale);
            Nameplate(m, Actor.Aria, 665, AriaScale);
            Nameplate(m, Actor.Raven, 987, RavenScale);
            Nameplate(m, Actor.Warden, 1652, WardenScale);
            if (m.Current == Actor.Raven && m.CanSuppress) WeakPoint();
        }

        void Backdrop()
        {
            Rect area = new Rect(0, 212, 1920, 598);
            if (platform == null) { Box(area.x, area.y, area.width, area.height, Night); return; }
            float top = 347f / 1920 * platform.width, height = 598f / 1920 * platform.width;
            Rect uv = new Rect(0, 1f - (top + height) / platform.height, 1, height / platform.height);
            Color old = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(Pixel(area), platform, uv);
            GUI.color = old;
        }

        void Gate(Mission m, float aperture, bool bladeClear)
        {
            bool win = m.Result == Outcome.Win, loss = m.Result == Outcome.Loss;
            float half = aperture >= 0 ? Mathf.Lerp(12, 101, aperture) : Mathf.Lerp(12, 0, -aperture);
            Disc(1346, 718, 172, 16, new Color(0, 0, 0, .55f));
            Slab(new Rect(1213, 291, 266, 420), frame, bevel, 30);
            Slab(new Rect(1226, 304, 240, 407), navy, door, 22);
            Box(1239, 340, 214, 360, navy);
            if (half > 0)
            {
                Box(1346 - half, 340, half * 2, 360, amber);
                Box(1346 - half * .55f, 348, half * 1.1f, 344, pale);
            }
            if (aperture > .5f && bladeClear)
            {
                Person(1315, 510, 1f);
                Person(1378, 540, .86f);
            }
            float width = 107 - half;
            Door(1239, width);
            Door(1346 + half, width);
            Box(1232, 700, 228, 11, bevel);
            bool breached = m.SecondOperation && !m.ShieldUp && !loss;
            bool marked = (m.ThirdFinalRound || m.MarkActive) && !loss;
            Color signal = win || breached || marked || (!loss && (m.Overload == OverloadPhase.Offline || m.Overload == OverloadPhase.Vulnerable)) || (m.FourthFinalRound && !loss) ? Mint : Danger;
            for (int i = 0; i < 3; i++)
            {
                Disc(1316 + i * 30, 321, 9, 9, navy);
                Disc(1316 + i * 30, 321, 5, 5, signal);
            }
            Slab(new Rect(1213, 244, 266, 60), Night, signal, 12);
            string sign = win ? "구조 통로" : loss ? "진입 금지" : breached ? "방어막 해제"
                : m.SixthOperation ? m.Overload == OverloadPhase.Rebooted ? "워든 재가동"
                    : m.Overload == OverloadPhase.Vulnerable ? "복구 지연" : OverloadText.Status(m.Overload)
                : m.FifthOperation ? !m.FifthFinalRound ? "가짜 표적" : marked ? "표식 유지" : "표식 소멸"
                : m.FourthOperation ? m.FourthFinalRound ? "통신 포착" : "감시 중"
                : m.ThirdOperation ? marked ? "약점 포착" : "약점 은폐"
                : m.ShieldUp ? "이중 봉쇄" : "대피 완료";
            Label(sign, new Rect(1213, 244, 266, 60), 28, signal, TextAnchor.MiddleCenter);
            if (m.ShieldUp && !loss)
            {
                bool hit = m.Current == Actor.Raven && m.History[1] == Move.Attack;
                Slab(new Rect(1229, 471, 234, 97), Night, Danger, 12);
                Label(hit ? "방어막   1 / 2" : "방어막   2 / 2", new Rect(1230, 476, 232, 55),
                    25, Paper, TextAnchor.MiddleCenter);
                Box(1250, 536, 91, 11, Danger);
                Box(1351, 536, 91, 11, hit ? Rule : Danger);
            }
            if (aperture < -.5f)
            {
                Slab(new Rect(1276, 484, 140, 62), Danger, Paper, 10);
                Label("폐 쇄", new Rect(1276, 484, 140, 62), 34, Night, TextAnchor.MiddleCenter);
            }
        }

        void Door(float x, float width)
        {
            Box(x, 340, width, 360, door);
            Box(x, 340, Mathf.Min(4, width), 360, bevel);
            float inset = Mathf.Min(8, width * .2f), inner = width - inset * 2;
            for (int i = 0; i < 3; i++) Box(x + inset, 390 + i * 26, inner, 8, orange);
            for (int i = 0; i < 6; i++) Box(x + inset, 594 + i * 15, inner, 5, navy);
        }

        void Person(float x, float y, float s)
        {
            Disc(x, y, 17 * s, 20 * s, frame);
            Slab(new Rect(x - 23 * s, y + 23 * s, 46 * s, 90 * s), frame, frame, 14 * s);
            Box(x - 18 * s, y + 108 * s, 13 * s, 62 * s, frame);
            Box(x + 5 * s, y + 108 * s, 13 * s, 62 * s, frame);
        }

        void Character(Mission m, CombatFrame cue, Actor actor, Texture2D texture, float x, float factor)
        {
            bool active = m.Current == actor, target = m.Target == actor;
            Color accent = Accent(actor);
            float defeated = actor == Actor.Warden && m.Result == Outcome.Win
                ? (cue.Active ? SkillSignals.Ease(.46f, .82f, cue.Phase) : 1f) : 0f;
            Color tint = Color.Lerp(Color.white, new Color(.35f, .38f, .45f, .8f), defeated);
            float top = 735 - 470 * factor;
            if (cue.Active && actor == Actor.Raven && cue.Source == actor && CombatPose.Usable(layers))
                x += CombatPose.Dash(cue.Phase);
            Disc(x, 735, 112 * factor, 19 * factor, new Color(0, 0, 0, .55f));
            if (active || target) Disc(x, 735, 101 * factor, 14 * factor, new Color(accent.r, accent.g, accent.b, active ? .72f : .42f));
            Rect bounds = new Rect(x - 160 * factor, top, 320 * factor, 480 * factor);
            if (texture == null)
            {
                Color body = accent * tint;
                Disc(x, 735 - 350 * factor, 34 * factor, 40 * factor, body);
                Slab(new Rect(x - 58 * factor, 735 - 304 * factor, 116 * factor, 304 * factor), body, Night, 24);
            }
            else if (!CombatPose.Draw(layers, bounds, actor, cue, tint)) Sprite(texture, bounds, tint);
        }

        void Nameplate(Mission m, Actor actor, float x, float factor)
        {
            bool active = m.Current == actor, target = m.Target == actor;
            Color accent = Accent(actor);
            if (active || target)
            {
                float tip = 725 - 470 * factor;
                Line(x - 18, tip - 16, x, tip, active ? 7 : 4, accent);
                Line(x, tip, x + 18, tip - 16, active ? 7 : 4, accent);
            }
            Slab(new Rect(x - 103, 750, 206, 46), active ? accent : Panel, active || target ? accent : Rule, 10);
            Color ink = active ? Night : Paper;
            for (int i = 0; i < m.DisplayOrder.Count && i < Numbers.Length; i++)
                if (m.DisplayOrder[i] == actor)
                    Label(Numbers[i], new Rect(x - 95, 750, 46, 46), 22, ink, TextAnchor.MiddleCenter);
            Box(x - 45, 760, 2, 26, active ? Night : Rule);
            Label(Name(actor), new Rect(x - 36, 750, 132, 46), 22, ink, TextAnchor.MiddleCenter);
        }

        void WeakPoint()
        {
            Line(1542, 547, 1565, 547, 4, violet);
            Line(1587, 547, 1610, 547, 4, violet);
            Line(1576, 513, 1576, 536, 4, violet);
            Line(1576, 558, 1576, 581, 4, violet);
            Line(1576, 525, 1598, 547, 3, violet);
            Line(1598, 547, 1576, 569, 3, violet);
            Line(1576, 569, 1554, 547, 3, violet);
            Line(1554, 547, 1576, 525, 3, violet);
            Slab(new Rect(1504, 236, 300, 49), Panel, violet, 10);
            Label("약점 노출  /  제압 가능", new Rect(1504, 236, 300, 49), 22, violet, TextAnchor.MiddleCenter);
        }
    }
}
