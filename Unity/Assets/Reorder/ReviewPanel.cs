using UnityEngine;
using static Reorder.Ink;

namespace Reorder
{
    internal static class ReviewPanel
    {
        internal static readonly Rect Open = new Rect(1540, 15, 164, 65);
        internal static readonly Rect Previous = new Rect(304, 824, 270, 86);
        internal static readonly Rect Next = new Rect(594, 824, 270, 86);
        internal static readonly Rect Practice = new Rect(884, 824, 272, 86);
        internal static readonly Rect Close = new Rect(1176, 824, 440, 86);
        const TextAnchor Center = TextAnchor.MiddleCenter;
        const TextAnchor Right = TextAnchor.MiddleRight;

        internal static string Explain(Mission game, ReviewStep step)
        {
            var before = step.Before;
            var after = step.After;
            if (after.Result == Outcome.Win) return "레이븐이 워든을 제압해 격리문이 열렸습니다.";
            if (game.SixthOperation) return OverloadText.Explain(step);
            if (game.FifthOperation) return ExplainDecoy(step);
            if (after.Result == Outcome.Loss)
            {
                if (game.FourthOperation && before.Round == 1)
                    return "워든이 대원들의 움직임을 감지해 격리문을 폐쇄했습니다.";
                return before.Order[2] == Actor.Warden
                    ? "워든이 레이븐보다 먼저 차례를 받아 격리문을 폐쇄했습니다."
                    : "워든의 폐쇄 명령이 취소되지 않아 격리문이 닫혔습니다.";
            }
            if (after.Round != before.Round)
            {
                string change = game.SecondOperation ? "방어막 해제" : game.ThirdOperation ? "약점 포착" : "워든 통신 시작";
                return change + "   ·   2라운드 진입   ·   " + LockName(after.BlockedOpener);
            }
            if (step.Move == Move.Delay) return "워든의 차례가 3번째에서 4번째로 밀렸습니다.";
            if (step.Move == Move.Bypass) return after.Order[1] == Actor.Raven
                ? "레이븐이 아리아와 워든보다 먼저 행동합니다."
                : "레이븐이 워든보다 먼저 행동합니다.";
            if (step.Move == Move.Pass) return "루시드가 차례를 넘겨 행동 순서가 유지됐습니다.";
            if (game.SecondOperation && before.Round == 1)
                return step.Move == Move.Attack ? "첫 타격으로 방어막에 균열이 생겼습니다." : "방어막이 약점 관측을 막았습니다.";
            if (game.ThirdOperation && before.Round == 1)
                return before.Current == Actor.Raven ? "레이븐이 선제공격으로 약점을 드러냈습니다."
                    : "아리아가 먼저 행동해 약점이 드러나지 않았습니다.";
            if (game.FourthOperation && before.Round == 1) return "워든이 움직임을 감지했습니다.";
            if (game.ThirdOperation || game.FourthOperation)
            {
                if (step.Move == Move.Observe) return "아리아가 대상을 다시 관측했습니다.";
                return game.ThirdOperation ? "아리아가 드러난 약점을 공격했습니다." : "아리아가 워든의 통신을 끊었습니다.";
            }
            return step.Move == Move.Observe ? "약점 관측으로 레이븐의 제압이 가능해졌습니다."
                : "워든이 공격을 막았습니다.";
        }

        static string ExplainDecoy(ReviewStep step)
        {
            var before = step.Before;
            var after = step.After;
            if (after.Round != before.Round) return "가짜 표적 제거   ·   2라운드 진입   ·   워든 표식 유지   ·   지연 차단";
            if (before.MarkActive && !after.MarkActive)
                return before.Current == Actor.Raven ? "레이븐의 일반 공격으로 표식이 소멸했습니다."
                    : "아리아가 행동해 표식이 소멸하고 워든이 격리문을 닫았습니다.";
            if (after.Result == Outcome.Loss)
            {
                if (before.Round == 2) return "표식이 사라진 뒤 워든이 격리문을 닫았습니다.";
                if (before.Order[2] == Actor.Warden) return "레이븐의 차례가 오기 전에 워든이 격리문을 닫았습니다.";
                return before.Current == Actor.Aria ? "레이븐이 관측보다 먼저 공격해 가짜 표적이 남았습니다. 격리문이 닫혔습니다."
                    : "관측 없이 공격해 가짜 표적이 남았습니다. 격리문이 닫혔습니다.";
            }
            if (before.Round == 2) return step.Move == Move.Bypass
                ? "레이븐이 아리아를 앞질렀습니다. 워든의 표식이 남아 있습니다."
                : "아리아가 다음 차례입니다. 행동을 확정하면 표식이 사라집니다.";
            if (step.Move == Move.Delay) return "워든의 차례가 밀려 아리아 다음에 레이븐이 행동합니다.";
            if (step.Move == Move.Bypass) return "레이븐이 가짜 표적을 식별하기 전에 행동합니다.";
            if (step.Move == Move.Pass) return "순서가 유지돼 워든이 레이븐보다 먼저 행동합니다.";
            return step.Move == Move.Observe ? "아리아가 가짜 표적을 식별했습니다." : "가짜 표적을 식별하지 못한 채 공격했습니다.";
        }

        static string LockName(Move move) => move == Move.Delay ? "지연 차단" : "우회 차단";

        internal static string Operation(Mission game) =>
            game.SixthOperation ? "과부하" : game.FifthOperation ? "잔상 추적" : game.Training ? "적응 훈련" : game.SecondOperation ? "이중 봉쇄"
                : game.ThirdOperation ? "역순 침투" : game.FourthOperation ? "무음 잠입" : "첫 작전";

        private static bool HasOrder(ReviewState state)
        {
            if (state.Order == null || state.Order.Count != 4) return false;
            for (int i = 0; i < state.Order.Count; i++)
                if (state.Order[i] < Actor.Lucid || state.Order[i] > Actor.Raven) return false;
            return true;
        }

        internal static void Paint(Mission game, int index, string[] titles, bool canPractice, bool practiceError)
        {
            ReviewStep step = game.ReviewSteps[index];
            int count = game.ReviewSteps.Count;
            Box(0, 0, 1920, 1080, new Color(.01f, .04f, .07f, .76f));
            Slab(new Rect(240, 116, 1440, 848), Night, Rule, 26);
            Box(304, 116, 132, 6, Mint);
            Label("전투 복기", new Rect(304, 158, 270, 66), 44, Paper);
            Label(Operation(game), new Rect(546, 165, 440, 56), 28, Muted);
            for (int i = 0; i < count; i++)
                Box(1440 - (count - i) * 59, 188, 48, 8, i == index ? Mint : Rule);
            Label($"{index + 1}  /  {count}", new Rect(1460, 155, 156, 72), 36, Mint, Right);
            Box(304, 249, 1312, 2, Rule);
            if (step.Move >= Move.Delay && step.Move <= Move.Suppress &&
                step.Before.Current >= Actor.Lucid && step.Before.Current <= Actor.Raven &&
                HasOrder(step.Before) && HasOrder(step.After))
                PaintStep(game, step, titles[(int)step.Move], practiceError);
            else
                Label("이 명령의 기록을 표시할 수 없습니다.", new Rect(304, 350, 1312, 300), 31, Danger, Center);

            Box(304, 791, 1312, 2, Rule);
            Action(Previous, "←   이전", index > 0);
            Action(Next, "다음   →", index + 1 < count);
            if (canPractice) Action(Practice, "여기서 연습  [ P ]", true);
            Action(Close, "결과로 돌아가기    [ Esc ]", true);
        }

        private static void PaintStep(Mission game, ReviewStep step, string move, bool practiceError)
        {
            Label(Name(step.Before.Current), new Rect(304, 270, 187, 72), 36, Accent(step.Before.Current));
            Label(move, new Rect(510, 270, 590, 72), 36, Paper);
            Label("명령 전후 행동 순서", new Rect(1116, 270, 500, 72), 24, Muted, Right);
            OrderRow(step.Before, 364, true);
            OrderRow(step.After, 518, false);
            Color status = step.After.Result == Outcome.Loss ? Danger : Mint;
            Box(304, 693, 6, 54, status);
            Label(practiceError ? "이 지점에서 연습을 시작할 수 없습니다." : Explain(game, step),
                new Rect(334, 678, 1282, 84), 31, practiceError ? Danger : status);
        }

        static void OrderRow(ReviewState state, int y, bool before)
        {
            Label(before ? "명령 전" : "명령 후", new Rect(304, y, 195, 49), 30, Paper);
            Label($"{state.Round}라운드", new Rect(304, y + 50, 195, 40), 24, Muted);
            Label($"조작권  {state.Charge} / 1", new Rect(304, y + 90, 195, 40), 22, Muted);
            for (int i = 0; i < state.Order.Count; i++)
            {
                Actor actor = state.Order[i];
                bool terminal = state.Result != Outcome.Active;
                bool active = terminal ? actor == Actor.Warden : state.Current == actor;
                Color tint = active ? Accent(actor) : Rule;
                if (terminal && active && state.Result == Outcome.Win) tint = Mint;
                int x = 512 + i * 280;
                Slab(new Rect(x, y, 264, 126), active ? Panel : Night, tint);
                Label($"0{i + 1}", new Rect(x + 20, y + 17, 48, 48), 24, Accent(actor));
                Label(Name(actor), new Rect(x + 80, y + 14, 176, 54), 29, Paper);
                string tag = "";
                if (active) tag = terminal ? state.Result == Outcome.Win ? "폐쇄 취소" : "격리문 폐쇄"
                    : before ? "행동" : "다음 차례";
                else if (actor == Actor.Warden && state.BlockedOpener != Move.None)
                    tag = state.MarkActive ? "표식 유지 · 지연 차단" : LockName(state.BlockedOpener);
                Label(tag, new Rect(x + 15, y + 68, 234, 44), 23, active ? tint : Danger, Center);
            }
        }

        static void Action(Rect rect, string title, bool enabled)
        {
            bool hover = enabled && Pixel(rect).Contains(Event.current.mousePosition);
            Slab(rect, hover ? Mint : Panel, enabled ? Mint : Rule);
            Label(title, rect, 27, hover ? Night : enabled ? Mint : Muted, Center);
        }
    }
}
