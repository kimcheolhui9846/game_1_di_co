using UnityEngine;
using static Reorder.Ink;

namespace Reorder
{
    internal static class ChallengePanel
    {
        internal static readonly Rect Start = new Rect(565, 163, 278, 73);
        internal static readonly Rect ExtendedStart = new Rect(1160, 163, 278, 73);
        internal static readonly Rect Exit = new Rect(542, 596, 394, 94);
        internal static readonly Rect Continue = new Rect(956, 596, 422, 94);
        const TextAnchor Center = TextAnchor.MiddleCenter;

        static bool Hover(Rect area) => Pixel(area).Contains(Event.current.mousePosition);

        internal static string Count(int losses) =>
            losses >= ChallengeRun.MaxLosses ? "9,999+" : losses.ToString();

        internal static string Best(int? losses) => losses.HasValue
            ? $"최고 {ChallengeRun.GradeFor(losses.Value)}  ·  {Count(losses.Value)}회"
            : "최고 기록 없음";

        internal static void Summary(ChallengeRun run, int? best)
        {
            bool extended = run.Course == ChallengeCourse.Extended;
            Label(extended ? "여섯 작전 구조 완료" : "다섯 작전 구조 완료", new Rect(453, 824, 515, 48), 30, Paper);
            Label(Best(best), new Rect(978, 824, 400, 48), 26, Mint, TextAnchor.MiddleRight);

            Label(extended ? "재도전(회)" : "작전별 재도전", new Rect(453, 879, extended ? 128 : 170, 48), 22, Paper);
            for (int slot = 0; slot < run.Length; slot++)
            {
                float x = extended ? 584 + slot * 132 : 623 + slot * 151;
                int numberWidth = extended ? 30 : 40;
                Label((slot + 1).ToString("00"), new Rect(x, 879, numberWidth, 48), 21, Muted, Center);
                string count = Count(run.LossesAt(slot));
                var countArea = new Rect(x + (extended ? 39 : 42), 879, extended ? 90 : 108, 48);
                Label(extended ? count : count + "회", countArea, 21, Mint);
            }
        }

        internal static void Selector(int? classic, int? extended)
        {
            Course(Start, "연속 도전 01~05 [C]", classic);
            Course(ExtendedStart, "연속 도전 01~06 [X]", extended);
        }

        static void Course(Rect button, string label, int? losses)
        {
            int size = losses == ChallengeRun.MaxLosses ? 21 : 24;
            Label(Best(losses), new Rect(button.x - 243, 166, 224, 69), size,
                losses.HasValue ? Mint : Muted, TextAnchor.MiddleRight);
            bool hover = Hover(button);
            Slab(button, hover ? Mint : Panel, Mint);
            Label(label, button, 23, hover ? Night : Mint, Center);
        }

        internal static void ConfirmExit(string status)
        {
            Box(0, 0, 1920, 1080, new Color(0, 0, 0, .74f));
            Slab(new Rect(478, 338, 964, 412), Night, Rule);
            Label(status, new Rect(532, 378, 856, 50), 27, Mint, Center);
            Label("연속 도전을 종료할까요?", new Rect(532, 435, 856, 76), 45, Paper, Center);
            Label("목록으로 돌아가면 이번 도전의 진행 상황이 사라집니다.",
                new Rect(532, 510, 856, 54), 26, Muted, Center);
            Slab(Exit, Hover(Exit) ? Danger : Panel, Danger);
            Label("도전 종료   [ Enter ]", Exit, 28, Hover(Exit) ? Night : Danger, Center);
            Slab(Continue, Hover(Continue) ? Paper : Mint, Mint);
            Label("계속하기   [ Esc ]", Continue, 28, Night, Center);
        }
    }
}
