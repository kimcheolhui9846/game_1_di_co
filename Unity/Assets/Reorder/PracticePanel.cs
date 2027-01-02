using UnityEngine;
using static Reorder.Ink;

namespace Reorder
{
    internal static class PracticePanel
    {
        internal static readonly Rect Back = new Rect(1176, 824, 440, 86);
        internal static readonly Rect Confirm = new Rect(594, 824, 360, 86);
        internal static readonly Rect Cancel = new Rect(304, 824, 270, 86);
        internal static readonly Rect Again = new Rect(304, 824, 560, 86);

        internal static Rect Card(int slot, int count)
        {
            float stride = 1332f / count;
            return new Rect(304 + stride * slot, 579, stride - 20, 112);
        }

        internal static void Paint(PracticeBranch branch, Mission original, string[] titles, string feedback)
        {
            var state = branch.State;
            bool terminal = state.Result != Outcome.Active;
            bool selected = branch.Selected != Move.None;

            Color shade = Night;
            shade.a = .88f;
            Box(0, 0, 1920, 1080, shade);
            Slab(new Rect(240, 116, 1440, 848), Panel, Rule, 20);

            Label("연습 · 기록 미반영", new Rect(304, 150, 600, 50), 37, Mint, TextAnchor.MiddleLeft);
            Label(OperationCatalog.ForMission(original).Name, new Rect(304, 201, 600, 34), 26, Paper, TextAnchor.MiddleLeft);
            int originalIndex = (int)branch.OriginalMove;
            string originalTitle = originalIndex > 0 && originalIndex < titles.Length ? titles[originalIndex] : "확인 불가";
            Label((branch.Index + 1) + "번째 명령부터   ·   원래 선택  " + originalTitle,
                new Rect(904, 166, 712, 40), 24, Muted, TextAnchor.MiddleRight);
            Box(304, 242, 1312, 2, Rule);

            string current = state.Current == Actor.None ? "없음" : Name(state.Current);
            string phase = terminal ? (state.Result == Outcome.Win ? "연습 성공" : "연습 실패") : "현재 차례  " + current;
            Color resultColor = !terminal ? Paper : state.Result == Outcome.Win ? Mint : Danger;
            Label(state.Round + "라운드   ·   " + phase, new Rect(304, 260, 800, 40), 30, resultColor);
            Label("조작권  " + state.Charge, new Rect(1116, 260, 500, 40), 30, Mint, TextAnchor.MiddleRight);

            string status = "";
            if (!terminal && original.SixthOperation) status = OverloadText.Status(state.Overload);
            if (original.SecondOperation) status = branch.ShieldUp ? "방패 전개 중" : "방패 해제";
            if (original.FifthOperation) status = state.MarkActive ? "표식 활성" : "표식 없음";
            if (state.BlockedOpener != Move.None)
                status += (status.Length > 0 ? "   ·   " : "") + titles[(int)state.BlockedOpener] + " 잠금";
            Label(status, new Rect(304, 310, 1312, 34), 24, Muted, TextAnchor.MiddleLeft);

            PaintOrder(branch, selected);

            Slab(new Rect(304, 483, 1312, 68), Night, Rule, 10);
            Label(feedback, new Rect(328, 483, 1264, 68), 26,
                OverloadText.Risk(state.Overload, branch.Selected) ? Danger : Paper, TextAnchor.MiddleCenter);

            if (terminal)
            {
                PaintComparison(branch.Comparison, titles);
            }
            else
            {
                for (int i = 0; i < branch.Choices.Count && i < 3; i++)
                    PaintCard(branch, i, titles[(int)branch.Choices[i]]);
            }

            Box(304, 810, 1312, 1, Rule);
            if (terminal)
            {
                PaintButton(Again, "같은 지점에서 다시  [P]", true, true);
            }
            else
            {
                PaintButton(Cancel, selected ? "취소  [Esc]" : "취소", selected, false);
                PaintButton(Confirm, selected ? "명령 확정  [Enter]" : "명령 확정", selected, true);
            }
            PaintButton(Back, selected && !terminal ? "복기로 돌아가기" : "복기로 돌아가기  [Esc]", true, false);
        }

        private static void PaintComparison(PracticeComparison comparison, string[] titles)
        {
            if (comparison.Kind != ComparisonKind.Difference)
            {
                string message = comparison.Kind == ComparisonKind.Identical
                    ? "원래 전투와 같은 명령을 선택했습니다."
                    : "명령을 비교할 수 없습니다.";
                Slab(new Rect(304, 579, 1312, 180), Night, Rule, 16);
                Label(message, new Rect(304, 579, 1312, 180), 28, Paper, TextAnchor.MiddleCenter);
                return;
            }

            string heading = $"처음 바꾼 명령 직후   ·   {comparison.Ordinal}번째   {Name(comparison.Original.Before.Current)}";
            Label(heading, new Rect(304, 562, 1312, 46), 26, Paper, TextAnchor.MiddleCenter);
            PaintComparisonColumn(304, "원래 전투", comparison.Original, titles, Muted);
            PaintComparisonColumn(972, "연습", comparison.Trial, titles, Mint);
        }

        private static void PaintComparisonColumn(float x, string caption, ReviewStep step, string[] titles, Color accent)
        {
            var after = step.After;
            var order = after.Order;
            string first = Name(order[0]) + "  >  " + Name(order[1]);
            string second = Name(order[2]) + "  >  " + Name(order[3]);
            string separator = first.Length + second.Length > 24 ? "  >\n" : "  >  ";
            string status = after.Result == Outcome.Win ? "구조 성공"
                : after.Result == Outcome.Loss ? "격리문 폐쇄"
                : "다음 " + Name(after.Current);

            Slab(new Rect(x, 615, 644, 172), Night, accent, 12);
            Label(caption + "   ·   " + titles[(int)step.Move], new Rect(x, 628, 644, 38), 26, accent, TextAnchor.MiddleCenter);
            Label(first + separator + second, new Rect(x, 669, 644, 62), 23, Paper, TextAnchor.MiddleCenter);
            Label(after.Round + "라운드   ·   " + status, new Rect(x, 735, 644, 36), 23,
                after.Result == Outcome.Loss ? Danger : accent, TextAnchor.MiddleCenter);
        }

        private static void PaintOrder(PracticeBranch branch, bool previewing)
        {
            var order = branch.DisplayOrder;
            string heading = branch.State.Result != Outcome.Active ? "연습 최종 순서" : previewing ? "예상 순서" : "현재 순서";
            Label(heading, new Rect(304, 365, 400, 30), 22, Muted, TextAnchor.MiddleLeft);
            for (int i = 0; i < order.Count && i < 4; i++)
            {
                Actor actor = order[i];
                bool active = actor != Actor.None && actor == branch.State.Current;
                Rect r = new Rect(304 + 332 * i, 399, 316, 66);
                Color accent = actor == Actor.None ? Rule : Accent(actor);
                Slab(r, active ? accent : Night, accent, 10);
                Label((i + 1) + "   " + (actor == Actor.None ? "없음" : Name(actor)), r, 28,
                    active ? Night : Paper, TextAnchor.MiddleCenter);
            }
        }

        private static void PaintCard(PracticeBranch branch, int slot, string title)
        {
            Rect r = Card(slot, branch.Choices.Count);
            bool enabled = branch.CanPick(slot);
            bool chosen = enabled && branch.Selected == branch.Choices[slot];
            bool hover = enabled && Pixel(r).Contains(Event.current.mousePosition);
            Color text = chosen ? Night : enabled ? Paper : Muted;

            Slab(r, chosen ? Mint : enabled ? Panel : Night, chosen || hover ? Mint : enabled ? Paper : Rule, 14);
            Label((slot + 1).ToString(), new Rect(r.x + 18, r.y + 10, 48, 32), 22, text, TextAnchor.MiddleLeft);
            Label(title, new Rect(r.x + 16, r.y + (enabled ? 28 : 16), r.width - 32, 52), 32, text, TextAnchor.MiddleCenter);
            if (!enabled)
                Label("잠금", new Rect(r.x + 16, r.y + 70, r.width - 32, 30), 22, Muted, TextAnchor.MiddleCenter);
        }

        private static void PaintButton(Rect r, string text, bool enabled, bool primary)
        {
            bool hover = enabled && Pixel(r).Contains(Event.current.mousePosition);
            bool filled = enabled && primary;
            Slab(r, filled ? Mint : hover ? Panel : Night, hover ? Paper : enabled ? Mint : Rule, 12);
            Label(text, r, 26, filled ? Night : enabled ? Paper : Muted, TextAnchor.MiddleCenter);
        }
    }
}
