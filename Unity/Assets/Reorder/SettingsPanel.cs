using System;
using UnityEngine;
using static Reorder.Ink;

namespace Reorder
{
    internal static class SettingsPanel
    {
        const string Key = "REORDER.v1.settings";
        const TextAnchor Center = TextAnchor.MiddleCenter;
        internal static readonly Rect TitleButton = new Rect(1642, 55, 200, 74);
        internal static readonly Rect BattleButton = new Rect(1720, 15, 138, 65);
        static readonly Rect Cancel = new Rect(555, 825, 365, 98);
        static readonly Rect Apply = new Rect(941, 825, 424, 98);
        static readonly string[] Labels = { "효과음 볼륨", "음소거", "화면 모드", "해상도" };
        static readonly Color Active = Hex("163634");

        internal static string Read() => PlayerPrefs.GetString(Key, "");

        internal static bool Save(string value)
        {
            string previous = Read();
            try
            {
                PlayerPrefs.SetString(Key, value);
                PlayerPrefs.Save();
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"REORDER could not save settings ({error.GetType().Name}).");
                // Avoid flushing a failed edit with a later operation-completion save.
                if (previous.Length == 0) PlayerPrefs.DeleteKey(Key);
                else PlayerPrefs.SetString(Key, previous);
                return false;
            }
        }

        internal static void ApplyDisplay(GameSettings settings)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR && !REORDER_SMOKE
            if (Application.isBatchMode) return;
            var desktop = Display.main;
            settings.DisplaySize(desktop.systemWidth, desktop.systemHeight, out int width, out int height);
            var mode = settings.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (Screen.width != width || Screen.height != height || Screen.fullScreenMode != mode)
                Screen.SetResolution(width, height, mode);
#endif
        }

        static Rect Row(int index) => new Rect(555, 280 + 119 * index, 810, 94);
        static Rect AdjustButton(int index, int direction) =>
            new Rect(direction < 0 ? 886 : 1278, Row(index).y + 10, 74, 74);

        static bool Click(Rect area) => GUI.Button(Pixel(area), GUIContent.none, GUIStyle.none);
        static bool Hover(Rect area) => Pixel(area).Contains(Event.current.mousePosition);

        internal static bool? Controls(GameSettings settings)
        {
            for (int i = 0; i < Labels.Length; i++)
            {
                if (Click(new Rect(555, Row(i).y, 330, 94))) settings.Select(i);
                for (int direction = -1; direction <= 1; direction += 2)
                {
                    if (!Click(AdjustButton(i, direction))) continue;
                    settings.Select(i);
                    settings.Adjust(direction);
                }
            }
            if (Click(Cancel)) return false;
            if (Click(Apply)) return true;
            return null;
        }

        internal static void PaintButton(Rect area)
        {
            Slab(area, Hover(area) ? Active : Panel, Hover(area) ? Mint : Rule, 10);
            Label("설정  [ S ]", area, 23, Paper, Center);
        }

        static void Arrow(Rect rect, int direction, bool volume)
        {
            bool hover = Hover(rect);
            Slab(rect, hover ? Mint : Night, hover ? Mint : Rule, 10);
            Color ink = hover ? Night : Mint;
            float x = rect.center.x, y = rect.center.y;
            if (volume)
            {
                Box(x - 13, y - 2, 26, 4, ink);
                if (direction > 0) Box(x - 2, y - 13, 4, 26, ink);
                return;
            }
            Line(x - 6 * direction, y - 12, x + 6 * direction, y, 4, ink);
            Line(x + 6 * direction, y, x - 6 * direction, y + 12, 4, ink);
        }

        internal static void Paint(GameSettings settings, bool inBattle)
        {
            Box(0, 0, 1920, 1080, new Color(.01f, .04f, .07f, .82f));
            Slab(new Rect(496, 110, 928, 862), Night, Rule, 28);
            Box(556, 170, 7, 55, Mint);
            Label("설정", new Rect(587, 146, 320, 94), 50, Paper);
            Label(inBattle ? "전투 일시정지" : "RE:ORDER", new Rect(930, 150, 435, 88), 25, Mint, TextAnchor.MiddleRight);
            Box(555, 248, 810, 2, Rule);
            for (int i = 0; i < Labels.Length; ++i)
            {
                var row = Row(i);
                bool active = settings.Row == i;
                Slab(row, active ? Active : Panel, active ? Mint : Rule, 12);
                Label(Labels[i], new Rect(row.x + 31, row.y, 284, row.height), 30, active ? Mint : Paper);
                Arrow(AdjustButton(i, -1), -1, i == 0);
                Arrow(AdjustButton(i, 1), 1, i == 0);
                string value = i switch
                {
                    0 => settings.Volume + "%",
                    1 => settings.Muted ? "켜짐" : "꺼짐",
                    2 => settings.Fullscreen ? "전체화면" : "창 모드",
                    _ => settings.Width + " × " + settings.Height
                };
                Label(value, new Rect(960, row.y, 318, i == 0 ? 68 : row.height), 30,
                    settings.Muted && i == 1 ? Danger : Paper, Center);
                if (i == 0)
                    for (int j = 0; j < 10; j++)
                        Box(1001 + j * 24, row.y + 69, 20, 7, j * 10 < settings.Volume ? Mint : Rule);
            }
            string hint = settings.SaveFailed ? "저장하지 못했습니다. 다시 적용하거나 취소하세요."
                : settings.Row < 2 ? "↑ ↓   항목 선택       ← →   값 변경"
                : Application.isEditor ? "화면 모드와 해상도는 Windows 실행판에서 적용됩니다."
                : settings.Fullscreen ? "선택한 해상도를 화면에 맞춰 확대하거나 축소합니다."
                : "창이 화면보다 크면 화면에 맞게 조절합니다.";
            Label(hint, new Rect(555, 742, 810, 64), 23, settings.SaveFailed ? Danger : Muted, Center);
            Slab(Cancel, Hover(Cancel) ? Active : Panel, Hover(Cancel) ? Mint : Rule);
            Label("취소    ESC", Cancel, 29, Paper, Center);
            var fill = Hover(Apply) ? Paper : Mint;
            Slab(Apply, fill, fill);
            Label("적용    ENTER", Apply, 29, Night, Center);
        }
    }
}
