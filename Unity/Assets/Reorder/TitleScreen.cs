using UnityEngine;
using static Reorder.Ink;

namespace Reorder
{
    // Shared artwork for the start screen and selector, using the same design space as combat.
    internal sealed class TitleScreen
    {
        internal static readonly Rect StartBox = new Rect(128, 606, 435, 112);
        internal static readonly Rect BackBox = new Rect(128, 906, 192, 76);
        internal static Rect Row(int i) => new Rect(128, 249 + 93 * i, 715, 85);
        internal static readonly string[] Names = { "첫 작전", "이중 봉쇄", "적응 훈련", "역순 침투", "무음 잠입", "잔상 추적", "과부하" };
        static readonly string[] CompletedNames = { Names[0] + " · 완료", Names[1] + " · 완료", Names[2], Names[3] + " · 완료", Names[4] + " · 완료", Names[5] + " · 완료", Names[6] + " · 완료" };
        internal static string DisplayName(int index, OperationProgress progress, Grade best) =>
            progress.IsComplete(index) || best != Grade.None ? CompletedNames[index] : Names[index];
        static readonly string[] RowTags = { "작전 01", "작전 02", "훈련", "작전 03", "작전 04", "작전 05", "작전 06" };
        static readonly string[] Goals = {
            "차례를 바꿔 생존자를 구하세요.",
            "방어막을 깨고 워든을 제압하세요.",
            "반복한 명령을 막는 워든을 상대하세요.",
            "레이븐의 선제공격으로 약점을 찾으세요.",
            "들키지 않고 워든의 통신을 포착하세요.",
            "가짜 표적을 걷어 내고 워든을 제압하세요.",
            "워든을 과부하시켜 구조하세요."
        };
        readonly Texture2D platform = Resources.Load<Texture2D>("Reorder/platform");
        readonly Texture2D aria = Resources.Load<Texture2D>("Reorder/aria");
        readonly Texture2D lucid = Resources.Load<Texture2D>("Reorder/lucid");
        readonly Texture2D raven = Resources.Load<Texture2D>("Reorder/raven");
        readonly Texture2D shade = new Texture2D(256, 1, TextureFormat.RGBA32, false) {
            wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
        };
        static readonly Color SelectedText = Hex("12433e"), HoverFill = Hex("203842");

        internal TitleScreen()
        {
            for (int x = 0; x < shade.width; x++)
            {
                float t = Mathf.InverseLerp(83, 173, x);
                shade.SetPixel(x, 0, new Color(1, 1, 1, Mathf.SmoothStep(.98f, .06f, t)));
            }
            shade.Apply(false, true);
        }

        internal void Release() => Object.Destroy(shade);

        internal void Paint(bool start, int selected, OperationProgress progress, OperationRatings ratings)
        {
            var full = new Rect(0, 0, 1920, 1080);
            if (platform) Sprite(platform, full, Color.white);
            Sprite(shade, full, Night);
            Agent(aria, 1040, 878, 556);
            Agent(raven, 1680, 910, 612);
            Agent(lucid, 1344, 989, 724);
            if (start)
            {
                Wordmark(128, 392, .90f);
                Color fill = Hover(StartBox) ? Paper : Mint;
                Slab(StartBox, fill, fill, 19);
                Label("시작", new Rect(169, 606, 149, 112), 42, Night);
                Label("ENTER", new Rect(328, 606, 150, 112), 24, SelectedText, TextAnchor.MiddleRight);
                Chevron(506, 662, Night);
                return;
            }

            Wordmark(128, 71, .50f);
            Label("작전 선택", new Rect(128, 166, 206, 69), 39, Paper);
            for (int i = 0; i < Names.Length; ++i)
            {
                Grade best = ratings.Best(i);
                Choice(i, i == selected, DisplayName(i, progress, best), best);
            }
            Slab(BackBox, Hover(BackBox) ? HoverFill : Night, Hover(BackBox) ? Mint : Rule);
            Label("뒤로   ESC", BackBox, 24, Paper, TextAnchor.MiddleCenter);
            Label("↑ ↓  /  1~7   선택      ENTER   시작",
                new Rect(328, 906, 515, 76), 23, Muted, TextAnchor.MiddleRight);
        }

        static bool Hover(Rect r) => Pixel(r).Contains(Event.current.mousePosition);

        static void Agent(Texture2D image, float x, float feet, float height)
        {
            if (!image) return;
            Disc(x, feet, height * .24f, height * .031f, new Color(0, .03f, .06f, .36f));
            Disc(x, feet, height * .18f, height * .016f, new Color(0, .03f, .06f, .49f));
            Sprite(image, new Rect(x - height / 3, feet - height * .98f, height * 2 / 3, height), Color.white);
        }

        static void Chevron(float x, float y, Color tint)
        {
            Line(x, y - 13, x + 14, y + 1, 6, tint);
            Line(x, y + 13, x + 14, y - 1, 6, tint);
        }

        static void Choice(int index, bool selected, string name, Grade best)
        {
            Rect r = Row(index);
            bool hover = Hover(r);
            Color fill = selected ? (hover ? Paper : Mint) : hover ? HoverFill : Panel;
            Color accent = selected ? Night : hover ? Mint : Muted;
            Slab(r, fill, selected ? fill : hover ? Mint : Rule, 18);
            Label("단축키", new Rect(r.x, r.y + 3, 112, 28), 21, accent, TextAnchor.MiddleCenter);
            var key = new Rect(r.x + 32, r.y + 33, 46, 46);
            Slab(key, fill, accent, 7);
            Label((index + 1).ToString(), key, 30, accent, TextAnchor.MiddleCenter);
            Box(r.x + 111, r.y + 10, 2, 65, selected ? SelectedText : Rule);
            Label(name, new Rect(r.x + 144, r.y + 2, 300, 44), 33, selected ? Night : Paper);
            if (best != Grade.None)
            {
                var badge = new Rect(r.x + 445, r.y + 5, 94, 38);
                Slab(badge, Night, selected ? Night : Mint, 8);
                Label("최고 " + best, badge, 22, Mint, TextAnchor.MiddleCenter);
            }
            Label(RowTags[index], new Rect(r.x + 546, r.y + 2, 97, 44), 22, accent, TextAnchor.MiddleRight);
            Label(Goals[index], new Rect(r.x + 145, r.y + 46, 494, 36), 23, selected ? SelectedText : Muted);
            Chevron(r.xMax - 53, r.center.y, accent);
        }

        // The same slanted, cut-corner lettering scales down for the operation list.
        static void Wordmark(float x, float y, float scale)
        {
            var before = GUI.matrix;
            var slope = Matrix4x4.identity;
            slope.m01 = -.14f;
            Vector2 pivot = Point(x, y);
            GUI.matrix = before * Matrix4x4.Translate(pivot) * slope * Matrix4x4.Translate(-pivot);
            void Bar(float a, float b, float w, float h, Color tint) =>
                Box(x + (a + 17) * scale, y + b * scale, w * scale, h * scale, tint);
            void Block(float a, float b, float w, float h, float cut, Color tint) =>
                Slab(new Rect(x + (a + 17) * scale, y + b * scale, w * scale, h * scale), tint, tint, cut * scale);
            void R(float a)
            {
                Block(a, 0, 88, 73, 15, Paper);
                Bar(a, 0, 24, 118, Paper);
                Bar(a + 24, 22, 40, 29, Night);
                var lettering = GUI.matrix;
                var leg = Matrix4x4.identity;
                leg.m01 = .64f;
                Vector2 joint = Point(x, y + 71 * scale);
                GUI.matrix = lettering * Matrix4x4.Translate(joint) * leg * Matrix4x4.Translate(-joint);
                Bar(a + 33, 71, 27, 47, Paper);
                GUI.matrix = lettering;
            }
            void E(float a)
            {
                Bar(a, 0, 24, 118, Paper);
                Bar(a, 0, 78, 23, Paper);
                Bar(a, 48, 65, 22, Paper);
                Bar(a, 95, 78, 23, Paper);
            }
            R(0);
            E(108);
            Bar(203, 24, 24, 24, Mint);
            Bar(203, 71, 24, 24, Mint);
            Block(246, 0, 94, 118, 17, Paper);
            Block(270, 23, 46, 72, 5, Night);
            R(359);
            Block(467, 0, 94, 118, 18, Paper);
            Bar(467, 0, 24, 118, Paper);
            Bar(491, 23, 46, 72, Night);
            E(581);
            R(677);
            GUI.matrix = before;
        }
    }
}
