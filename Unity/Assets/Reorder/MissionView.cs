using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Reorder.Ink;

namespace Reorder
{
    [DisallowMultipleComponent]
    public sealed class MissionView : MonoBehaviour
    {
        static readonly string[] Titles = { "", "지연 명령", "우회 실행", "차례 넘김", "약점 관측", "일반 공격", "제압", "격리문 폐쇄" };
        static readonly string[] Details = { "", "워든 한 칸 뒤로", "레이븐 한 칸 앞으로", "순서 유지", "워든의 방패에 표식 부여", "폐쇄 명령은 유지됩니다", "워든의 폐쇄 명령 취소" };
        static readonly string[] Costs = { "", "조작권 1", "조작권 1", "소모 없음", "연계 준비", "공격", "연계" };
        static readonly string[] Roles = { "해커", "예언자", "", "전직 집행관" };
        static readonly Rect CancelBox = new Rect(1358, 882, 188, 156);
        static readonly Rect ConfirmBox = new Rect(1562, 882, 295, 156);
        static readonly Rect RetryBox = new Rect(1400, 897, 420, 108);
        static readonly Rect ModeBox = new Rect(1170, 15, 354, 65);
        const TextAnchor Center = TextAnchor.MiddleCenter, Right = TextAnchor.MiddleRight;
        static readonly Color Highlight = Hex("193a38"), Alarm = Hex("32241f");
        readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
        public Mission Game { get; } = new Mission();
        readonly CombatMotion motion = new CombatMotion();
        public CombatFrame MotionFrame => motion.Sample(Game.Revision, Time.unscaledTime);
        Station station;
        CombatAudio sounds;
        float endTime;
        string record;
        bool delayRejected;

        void Awake()
        {
            Init();
            station = new Station();
            sounds = new CombatAudio(gameObject);
            useGUILayout = false;
        }

        void OnEnable() => sounds.Enable();
        void Update() => sounds.Update(Game.Revision, Time.unscaledTime);
        void OnDisable() => sounds.Disable();
        void OnDestroy() => Release();
        void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            held.Clear();
            sounds.Clear();
        }
        public Vector2 ScreenPoint(float x, float y) => Point(x, y);

        void Pick(Move move)
        {
            delayRejected = !Game.Pick(move) && move == Move.Delay && Game.DelayResisted;
        }

        void SwitchMode()
        {
            if (!Game.SwitchMode()) return;
            sounds.Clear();
            delayRejected = false;
        }

        void Retry()
        {
            sounds.Clear();
            Game.Restart();
        }

        void Confirm()
        {
            Move move = Game.Selected;
            float now = Time.unscaledTime;
            if (!motion.Confirm(Game, now)) return;
            sounds.Confirm(move, Game, now);
            if (Game.Result == Outcome.Active) return;
            endTime = now;
            record = string.Join("   >   ", Game.History.Select(m => Titles[(int)m]));
        }

        void Keyboard(Event e)
        {
            if (e.type == EventType.KeyUp) { held.Remove(e.keyCode); return; }
            if (e.type != EventType.KeyDown || e.alt || e.control || e.command || e.shift) return;
            KeyCode key = e.keyCode;
            int index = (int)key - (int)KeyCode.Alpha1;
            bool number = index >= 0 && index < 3;
            if (!number && key != KeyCode.Return && key != KeyCode.KeypadEnter &&
                key != KeyCode.Escape && key != KeyCode.R && key != KeyCode.T) return;
            e.Use();
            if (!held.Add(key)) return;
            if (key == KeyCode.T) SwitchMode();
            else if (Game.Result != Outcome.Active)
            {
                if (key == KeyCode.R) Retry();
            }
            else if (number && index < Game.Choices.Count) Pick(Game.Choices[index]);
            else if (key == KeyCode.Escape) { Game.Cancel(); delayRejected = false; }
            else if (key == KeyCode.Return || key == KeyCode.KeypadEnter) Confirm();
        }

        Rect Card(int index)
        {
            float width = 978f / Game.Choices.Count;
            return new Rect(356 + width * index, 882, width - 14, 156);
        }

        // Native controls own capture/release. Paint the faces in the Repaint pass only.
        static bool Button(Rect rect, string name)
        {
            GUI.SetNextControlName(name);
            return GUI.Button(Pixel(rect), GUIContent.none, GUIStyle.none);
        }

        void Controls(Event e)
        {
            Keyboard(e);
            if (Game.CanSwitchMode)
            {
                if (e.type == EventType.MouseDown && e.clickCount > 1 && Pixel(ModeBox).Contains(e.mousePosition))
                    e.Use();
                if (Button(ModeBox, Game.Training ? "일반 작전 복귀" : "적응 훈련 시작"))
                {
                    SwitchMode();
                    return;
                }
            }
            if (Game.Result != Outcome.Active)
            {
                if (e.type == EventType.MouseDown && e.clickCount > 1) e.Use();
                if (Button(RetryBox, "재도전")) Retry();
                return;
            }
            for (int i = 0; i < Game.Choices.Count; ++i)
            {
                Move move = Game.Choices[i];
                if (Button(Card(i), Titles[(int)move])) Pick(move);
            }
            if (Game.Selected == Move.None) return;
            if (Button(CancelBox, "취소")) Game.Cancel();
            if (Button(ConfirmBox, "명령 확정")) Confirm();
        }

        void OnGUI()
        {
            Layout(Screen.width, Screen.height);
            Controls(Event.current);
            if (Event.current.type != EventType.Repaint) return;
            var previous = GUI.color;
            GUI.color = Night;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
            Header();
            float aperture = 0;
            if (Game.Result != Outcome.Active)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - endTime) / .48f);
                aperture = (1 - Mathf.Pow(1 - t, 3)) * (Game.Result == Outcome.Win ? 1 : -1);
            }
            station.Paint(Game, aperture, MotionFrame);
            Box(0, 810, 1920, 3, Rule);
            if (Game.Result == Outcome.Active) Commands();
            else Result();
        }

        void Header()
        {
            for (int i = 0; i < 3; i++) Line(63 + 15*i, 65, 77 + 15*i, 30, 9, Mint);
            Label("RE:ORDER", new Rect(126, 15, 222, 66), 41, Paper);
            Box(357, 28, 2, 41, Rule);
            Label(Game.Training ? "적응 훈련" : "OP. 01", new Rect(386, 20, 128, 56), 26, Mint);
            Label("격리문이 닫히기 전에 생존자를 구조하세요", new Rect(530, 16, 625, 64), 29, Paper);
            if (Game.CanSwitchMode)
            {
                Slab(ModeBox, Hover(ModeBox) ? Highlight : Panel, Hover(ModeBox) ? Mint : Rule);
                Label(Game.Training ? "일반 복귀   [ T ]" : "적응 훈련   [ T ]", ModeBox, 26, Mint, Center);
            }
            else if (Game.Training)
                Label("작전 종료 후 모드 전환", ModeBox, 22, Muted, Center);
            Label("조작권", new Rect(1586, 20, 96, 56), 24, Muted);
            Color tint = Game.Charge == 1 ? Mint : Muted;
            Slab(new Rect(1686, 31, 30, 34), tint, tint, 8);
            Label(Game.Charge == 1 ? "1 / 1" : "0 / 1", new Rect(1736, 18, 118, 60), 32, tint, Right);

            for (int i = 0; i < 4; i++)
            {
                var actor = Game.DisplayOrder[i];
                bool turn = actor == Game.Current;
                bool hazard = actor == Actor.Warden && Game.Result != Outcome.Win;
                bool moved = actor == Game.Target;
                Color accent = Accent(actor);
                int x = 62 + 459 * i;
                Slab(new Rect(x, 97, 416, 87), turn ? Highlight : hazard ? Alarm : Panel,
                    turn || moved || hazard ? accent : Rule);
                Box(x, 98, 6, 64, accent);
                Label("0" + (i + 1), new Rect(x + 26, 97, 65, 87), 31, accent);
                Box(x + 91, 118, 2, 45, Rule);
                Label(Name(actor), new Rect(x + 111, 97, 133, 87), 31, Paper);
                string hint = "";
                if (moved) hint = hazard ? "폐쇄   3 → 4" : "3 ← 4";
                else if (turn) hint = "현재 차례";
                else if (hazard) hint = Game.Result == Outcome.Loss ? "▲  폐쇄" : "▲  폐쇄 예정";
                else if (actor == Actor.Warden) hint = "폐쇄 취소";
                bool resisting = hazard && Game.Result == Outcome.Active && Game.DelayResisted;
                if (resisting) Label("지연 저항", new Rect(x + 228, 138, 165, 39), 22, Danger, Right);
                Label(hint, new Rect(x + 228, 97, 165, resisting ? 48 : 87), moved ? 25 : 22,
                    Game.Result == Outcome.Win ? Mint : accent, Right);
                if (i == 3) continue;
                Line(x + 431, 131, x + 441, 141, 4, Muted);
                Line(x + 441, 141, x + 431, 151, 4, Muted);
            }
        }

        bool Locked => Game.Current == Actor.Raven && !Game.CanSuppress;
        string Hint()
        {
            if (delayRejected) return "워든이 지연에 저항했습니다. 다른 명령을 선택하세요.";
            if (Locked && Game.Selected == Move.None) return "제압 불가   ·   바로 앞 차례에 아리아의 약점 관측이 필요합니다.";
            if (Game.Target != Actor.None)
            {
                string move = Game.Target == Actor.Warden ? "워든  3번에서 4번으로" : "레이븐  4번에서 3번으로";
                return "예상 순서   /   " + move + " 이동   ·   확정 시 조작권 1회 사용";
            }
            int choice = (int)Game.Selected;
            if (choice != 0) return "선택한 명령   /   " + Titles[choice] + "     ·     " + Details[choice];
            if (Game.Training && Game.Current == Actor.Lucid)
                return Game.DelayResisted ? "최근 3판 중 2회 지연 사용   ·   이번 판은 지연이 잠깁니다."
                    : "최근 3판 중 지연을 2회 이상 쓰면 다음 판에 잠깁니다.";
            if (Game.Current == Actor.Lucid) return Game.Revision == 0
                ? "대피 완료 안내와 달리 격리문 너머에서 구조 신호가 감지됩니다."
                : "워든의 폐쇄 예정 위치를 확인하고 명령을 선택하세요.";
            if (Game.Current == Actor.Aria) return Game.Order[2] == Actor.Warden
                ? "다음 차례는 워든입니다. 레이븐이 행동하기 전에 격리문이 닫힙니다."
                : "약점을 관측하면 바로 다음 차례의 레이븐이 제압할 수 있습니다.";
            return "약점이 드러났습니다. 지금 워든의 폐쇄 명령을 막을 수 있습니다.";
        }

        static bool Hover(Rect rect) => Pixel(rect).Contains(Event.current.mousePosition);

        void TrainingHistory()
        {
            string samples = Game.SampleCount == 0 ? "최근 3판" : $"예시 {Game.SampleCount}판 포함";
            Label(samples, new Rect(356, 822, 160, 49), 22, Muted);
            for (int i = 0; i < Game.RecentOpeners.Count; ++i)
            {
                Move move = Game.RecentOpeners[i];
                int x = 519 + 112 * i;
                var chip = new Rect(x, 826, 89, 41);
                Color ink = move == Move.Delay ? Danger : Paper;
                Slab(chip, move == Move.Delay ? Alarm : Panel, Rule, 6);
                Label(move == Move.Delay ? "지연" : move == Move.Bypass ? "우회" : "넘김", chip, 22, ink, Center);
                if (i < 2) Label("›", new Rect(x + 89, 821, 23, 49), 26, Muted, Center);
            }
        }

        void Commands()
        {
            Color accent = Accent(Game.Current);
            Box(63, 852, 6, 157, accent);
            Label("YOUR TURN", new Rect(95, 848, 235, 40), 22, accent);
            Label(Name(Game.Current), new Rect(91, 885, 249, 79), 52, Paper);
            Label(Roles[(int)Game.Current], new Rect(95, 967, 248, 48), 24, Muted);
            bool trainingStart = Game.Training && Game.Current == Actor.Lucid;
            if (trainingStart) TrainingHistory();
            int left = trainingStart ? 870 : 356;
            Label(Hint(), new Rect(left, 822, 1856 - left, 49), 24,
                Game.Selected != Move.None ? Mint : Locked || delayRejected ? Danger : Paper);

            for (int i = 0; i < Game.Choices.Count; i++)
            {
                var move = Game.Choices[i];
                int id = (int)move;
                var r = Card(i);
                bool resisted = move == Move.Delay && Game.DelayResisted;
                bool selected = Game.Selected == move, locked = resisted || (move == Move.Suppress && Locked);
                Color tint = locked ? Muted : selected ? Mint : Paper;
                Slab(r, selected ? Highlight : Panel, selected ? Mint : Hover(r) && !locked ? Muted : Rule);
                var badge = new Rect(r.x + 22, r.y + 19, 38, 36);
                Slab(badge, tint, tint, 4);
                Label(resisted ? "×" : (i + 1).ToString(), badge, 24, Night, Center);
                Label(locked ? "잠김" : Costs[id], new Rect(r.x + 78, r.y + 15, r.width - 101, 42),
                    21, locked ? Danger : selected ? Mint : Muted, Right);
                Label(Titles[id], new Rect(r.x + 19, r.y + 53, r.width - 35, 52), 32, tint);
                string detail = resisted ? "워든의 지연 저항" : locked ? "약점 관측 필요" : Details[id];
                Label(detail, new Rect(r.x + 22, r.y + 103, r.width - 32, 41), 22, Muted);
            }
            CommandFace(CancelBox, "취소", "ESC", false);
            CommandFace(ConfirmBox, "명령 확정", "ENTER", true);
        }

        void CommandFace(Rect r, string title, string key, bool primary)
        {
            bool on = Game.Selected != Move.None;
            Color fill = !on ? Panel : primary ? Mint : Highlight;
            Color ink = !on ? Muted : primary ? Night : Paper;
            Slab(r, on && Hover(r) ? Color.Lerp(fill, Paper, .18f) : fill, on ? Mint : Rule);
            Label(title, new Rect(r.x, r.y + 32, r.width, 57), 31, ink, Center);
            Label(key, new Rect(r.x, r.y + 91, r.width, 36), 22, ink, Center);
        }

        void Result()
        {
            bool win = Game.Result == Outcome.Win;
            Color tint = win ? Mint : Danger;
            string why = win ? "레이븐이 워든을 제압해 격리문이 열렸습니다."
                : Game.History[0] == Move.Pass ? "워든이 레이븐보다 먼저 격리문을 닫았습니다."
                : Game.History[1] != Move.Observe ? "약점 관측이 없어 제압을 사용할 수 없었습니다."
                : "일반 공격으로는 워든의 폐쇄 명령을 막을 수 없습니다.";
            Box(63, 853, 6, 174, tint);
            Label(win ? "구조 성공" : "구조 실패", new Rect(95, 844, 350, 93), 56, tint);
            string next = Game.DelayResisted ? "다음 판   ·   지연 잠김" : "다음 판   ·   지연 가능";
            Label(Game.Training ? next : "OP. 01   /   END", new Rect(102, 951, 335, 52), 23,
                Game.Training && Game.DelayResisted ? Danger : Muted);
            Label(why, new Rect(453, 859, 925, 84), 31, Paper);
            Label(record, new Rect(453, 951, 925, 54), 24, Muted);
            Slab(RetryBox, Hover(RetryBox) ? Paper : Mint, Mint);
            Label("재도전     [ R ]", RetryBox, 32, Night, Center);
        }
    }
}
