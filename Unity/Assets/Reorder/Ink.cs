using UnityEngine;

namespace Reorder
{
    // All geometry is authored at 1920x1080. Snap to real pixels before rasterizing text.
    // The view owns these native resources, creating and releasing them on each Play.
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class Ink
    {
        internal static readonly Color Paper = Hex("eef6f6"), Muted = Hex("bed0d6"),
            Mint = Hex("76f2d0"), Danger = Hex("ff9858"), Night = Hex("091219"),
            Panel = Hex("12212b"), Rule = Hex("344953");
        static readonly Color[] Accents = { Mint, Hex("ceb8ff"), Danger, Hex("ffd284") };
        static readonly string[] Names = { "루시드", "아리아", "워든", "레이븐" };
        static Texture2D disk, corner;
        static GUIStyle style;
        static Font font;
        static float scale;
        static Vector2 origin;

        internal static Color Hex(string rgb)
        {
            ColorUtility.TryParseHtmlString("#" + rgb, out Color color);
            return color;
        }

        internal static Color Accent(Actor actor) => Accents[(int)actor];
        internal static string Name(Actor actor) => Names[(int)actor];

        internal static void Layout(float width, float height)
        {
            scale = Mathf.Min(width / 1920f, height / 1080f);
            origin = new Vector2((width - 1920 * scale) * .5f, (height - 1080 * scale) * .5f);
        }

        internal static Vector2 Point(float x, float y) => origin + new Vector2(x, y) * scale;

        // Clip the camera to the platform. HUD, names and hit testing use the original layout.
        internal static void BeginStage(float zoom)
        {
            GUI.BeginGroup(Pixel(new Rect(0, 212, 1920, 598)));
            origin = -new Vector2(1320 * zoom, 212 + 525 * zoom) * scale;
            scale *= 1 + zoom;
        }

        internal static void EndStage()
        {
            GUI.EndGroup();
            Layout(Screen.width, Screen.height);
        }

        internal static Rect Pixel(Rect r)
        {
            var a = Point(r.xMin, r.yMin);
            var b = Point(r.xMax, r.yMax);
            return Rect.MinMaxRect(Mathf.Round(a.x), Mathf.Round(a.y), Mathf.Round(b.x), Mathf.Round(b.y));
        }

        internal static void Init()
        {
            if (disk != null) return;
            font = Font.CreateDynamicFontFromOSFont(new[] {
                "Malgun Gothic", "맑은 고딕", "Noto Sans CJK KR", "Apple SD Gothic Neo", "Arial"
            }, 32);
            style = new GUIStyle { font = font, clipping = TextClipping.Clip, wordWrap = false };
            disk = Mask(true);
            corner = Mask(false);
        }

        internal static void Release()
        {
            if (style != null) style.font = null;
            Object.Destroy(font);
            Object.Destroy(disk);
            Object.Destroy(corner);
            disk = corner = null;
            font = null;
            style = null;
        }

        static Texture2D Mask(bool circle)
        {
            const int side = 128;
            var tex = new Texture2D(side, side, TextureFormat.RGBA32, false) {
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[side * side];
            for (int y = 0; y < side; ++y)
                for (int x = 0; x < side; ++x)
                {
                    float coverage = circle ? 64 - new Vector2(x - 63.5f, y - 63.5f).magnitude : side - x - y;
                    pixels[y * side + x] = new Color(1, 1, 1, Mathf.Clamp01(coverage));
                }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        internal static void Sprite(Texture2D t, Rect r, Color tint)
        {
            var old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(Pixel(r), t, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        internal static void Box(float x, float y, float w, float h, Color c)
        {
            if (w > 0 && h > 0) Sprite(Texture2D.whiteTexture, new Rect(x, y, w, h), c);
        }

        internal static void Disc(float x, float y, float rx, float ry, Color c) =>
            Sprite(disk, new Rect(x - rx, y - ry, rx * 2, ry * 2), c);

        internal static void Line(float x, float y, float endX, float endY, float width, Color color)
        {
            var delta = new Vector2(endX - x, endY - y);
            Matrix4x4 before = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, Point(x, y));
            Box(x, y - width / 2, delta.magnitude, width, color);
            GUI.matrix = before;
        }

        static void CutPanel(Rect r, Color fill, float cut)
        {
            cut = Mathf.Clamp(cut, 0, Mathf.Min(r.width, r.height) / 2);
            Box(r.x, r.y, r.width - cut, cut, fill);
            Box(r.x, r.y + cut, r.width, r.height - cut * 2, fill);
            Box(r.x + cut, r.yMax - cut, r.width - cut, cut, fill);
            Sprite(corner, new Rect(r.xMax - cut, r.y, cut, cut), fill);
            var old = GUI.color;
            GUI.color = fill;
            GUI.DrawTextureWithTexCoords(Pixel(new Rect(r.x, r.yMax - cut, cut, cut)), corner, new Rect(1, 1, -1, -1));
            GUI.color = old;
        }

        internal static void Slab(Rect r, Color fill, Color edge, float cut = 12)
        {
            CutPanel(r, edge, cut);
            if (fill != edge) CutPanel(new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6), fill, cut - 2);
        }

        internal static void Label(string text, Rect r, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, bool bold = true)
        {
            style.fontSize = Mathf.Max(1, Mathf.RoundToInt(size * scale));
            style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            style.normal.textColor = color;
            style.alignment = align;
            GUI.Label(Pixel(r), text, style);
        }
    }
}
