using System.Globalization;
using System.Linq;

namespace Reorder
{
    internal static class OperationCatalog
    {
        internal const int NormalIndex = 0;
        internal const int SecondOperationIndex = 1;
        internal const int TrainingIndex = 2;
        internal const int ThirdOperationIndex = 3;
        internal const int FourthOperationIndex = 4;
        internal const int FifthOperationIndex = 5;
        internal const int SixthOperationIndex = 6;

        private static readonly Entry[] Rows =
        {
            new Entry(1, "첫 작전", "차례를 바꿔 생존자를 구하세요."),
            new Entry(2, "이중 봉쇄", "방어막을 깨고 워든을 제압하세요."),
            new Entry(0, "적응 훈련", "반복한 명령을 막는 워든을 상대하세요."),
            new Entry(3, "역순 침투", "레이븐의 선제공격으로 약점을 찾으세요."),
            new Entry(4, "무음 잠입", "들키지 않고 워든의 통신을 포착하세요."),
            new Entry(5, "잔상 추적", "가짜 표적을 걷어 내고 워든을 제압하세요."),
            new Entry(6, "과부하", "워든을 과부하시켜 구조하세요.")
        };

        internal static readonly int RecordCount = Rows.Count(row => row.RecordSlot >= 0);
        internal static int RowCount => Rows.Length;
        internal static Entry At(int menuIndex) => menuIndex >= 0 && menuIndex < RowCount ? Rows[menuIndex] : null;
        internal static int RecordSlot(int menuIndex) => At(menuIndex)?.RecordSlot ?? -1;

        internal static int MenuIndex(Mission game) => game.Training ? TrainingIndex
            : game.SixthOperation ? SixthOperationIndex : game.FifthOperation ? FifthOperationIndex : game.FourthOperation ? FourthOperationIndex
            : game.ThirdOperation ? ThirdOperationIndex : game.SecondOperation ? SecondOperationIndex : NormalIndex;

        internal static Entry ForMission(Mission game) => Rows[MenuIndex(game)];

        internal sealed class Entry
        {
            internal int Number { get; }
            internal int RecordSlot => Number - 1;
            internal string NumberText { get; }
            internal string Name { get; }
            internal string CompletedName { get; }
            internal string Goal { get; }
            internal string Tag { get; }
            internal string CompleteKey { get; }
            internal string BestKey { get; }

            internal Entry(int number, string name, string goal)
            {
                Number = number;
                Name = name;
                Goal = goal;
                if (number == 0)
                {
                    CompletedName = name;
                    Tag = "훈련";
                    return;
                }

                NumberText = number.ToString("00", CultureInfo.InvariantCulture);
                CompletedName = name + " · 완료";
                Tag = "작전 " + NumberText;
                string keyPrefix = "REORDER.v1.op" + NumberText;
                CompleteKey = keyPrefix + ".complete";
                BestKey = keyPrefix + ".best";
            }
        }
    }
}
