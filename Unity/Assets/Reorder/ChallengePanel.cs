using UnityEngine;
using static Reorder.Ink;

namespace Reorder
{
    internal static class ChallengePanel
    {
        internal static readonly Rect Start = new Rect(565, 163, 278, 73);
        internal static readonly Rect Exit = new Rect(542, 596, 394, 94);
        internal static readonly Rect Continue = new Rect(956, 596, 422, 94);
        const TextAnchor Center = TextAnchor.MiddleCenter;

        static bool Hover(Rect area) => Pixel(area).Contains(Event.current.mousePosition);

        internal static string Count(int losses) =>
            losses >= ChallengeRun.MaxLosses ? "9,999+" : losses.ToString();

        internal static string Best(int? losses) => losses.HasValue
            ? $"최고 {ChallengeRun.GradeFor(losses.Value)}  ·  {Count(losses.Value)}회"
            : "최고 기록 없음";

        internal static void Selector(int? losses)
        {
            int size = losses == ChallengeRun.MaxLosses ? 21 : 24;
            Label(Best(losses), new Rect(322, 166, 224, 69), size, losses.HasValue ? Mint : Muted, TextAnchor.MiddleRight);
            Slab(Start, Hover(Start) ? Mint : Panel, Mint);
            Label("연속 도전 01~05 [C]", Start, 23, Hover(Start) ? Night : Mint, Center);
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
