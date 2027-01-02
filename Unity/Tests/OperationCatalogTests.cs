using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Reorder;

internal static class OperationCatalogTests
{
    private static readonly string[] CompleteKeys =
    {
        "REORDER.v1.op01.complete", "REORDER.v1.op02.complete", "REORDER.v1.op03.complete",
        "REORDER.v1.op04.complete", "REORDER.v1.op05.complete", "REORDER.v1.op06.complete"
    };
    private static readonly string[] BestKeys =
    {
        "REORDER.v1.op01.best", "REORDER.v1.op02.best", "REORDER.v1.op03.best",
        "REORDER.v1.op04.best", "REORDER.v1.op05.best", "REORDER.v1.op06.best"
    };

    public static void Run()
    {
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
            PreservesRowsAndKeys();
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
        MapsLaunchedMissionsToRows();
        LoadsIndependentLegacyKeys();
        Console.WriteLine("PASS operation catalog: seven rows and modes, invariant legacy keys, and isolated partial saves");
    }

    private static void PreservesRowsAndKeys()
    {
        var rows = new[]
        {
            (Name: "첫 작전", Goal: "차례를 바꿔 생존자를 구하세요.", Tag: "작전 01", Slot: 0),
            (Name: "이중 봉쇄", Goal: "방어막을 깨고 워든을 제압하세요.", Tag: "작전 02", Slot: 1),
            (Name: "적응 훈련", Goal: "반복한 명령을 막는 워든을 상대하세요.", Tag: "훈련", Slot: -1),
            (Name: "역순 침투", Goal: "레이븐의 선제공격으로 약점을 찾으세요.", Tag: "작전 03", Slot: 2),
            (Name: "무음 잠입", Goal: "들키지 않고 워든의 통신을 포착하세요.", Tag: "작전 04", Slot: 3),
            (Name: "잔상 추적", Goal: "가짜 표적을 걷어 내고 워든을 제압하세요.", Tag: "작전 05", Slot: 4),
            (Name: "과부하", Goal: "워든을 과부하시켜 구조하세요.", Tag: "작전 06", Slot: 5)
        };
        Check(OperationCatalog.RowCount == rows.Length && OperationCatalog.RecordCount == 6,
            "seven selector rows and six contiguous saved slots");
        for (int index = 0; index < rows.Length; index++)
        {
            var expected = rows[index];
            var entry = OperationCatalog.At(index);
            Check(entry.Name == expected.Name && entry.Goal == expected.Goal && entry.Tag == expected.Tag,
                "unchanged selector copy and order at row " + index);
            Check(OperationCatalog.RecordSlot(index) == expected.Slot && entry.Number == expected.Slot + 1,
                "stable operation number and record slot at row " + index);
            if (expected.Slot < 0)
            {
                Check(entry.CompleteKey == null && entry.BestKey == null && entry.CompletedName == "적응 훈련",
                    "training has no record keys or completion mark");
                continue;
            }
            Check(entry.CompleteKey == CompleteKeys[expected.Slot] && entry.BestKey == BestKeys[expected.Slot],
                "exact legacy ASCII keys at row " + index);
            Check(entry.CompletedName == expected.Name + " · 완료", "completed row label at row " + index);
        }
        Check(OperationCatalog.At(-1) == null && OperationCatalog.RecordSlot(-1) == -1,
            "a negative row has no catalog entry or record slot");
        Check(OperationCatalog.At(7) == null && OperationCatalog.RecordSlot(7) == -1,
            "a row past the selector end has no catalog entry or record slot");
    }

    private static void MapsLaunchedMissionsToRows()
    {
        for (int index = 0; index < 7; index++)
        {
            var menu = new OperationMenu();
            Check(menu.Start() && menu.Select(index) && menu.Launch(), "launch the mode at row " + index);
            Check(OperationCatalog.MenuIndex(menu.Game) == index &&
                ReferenceEquals(OperationCatalog.ForMission(menu.Game), OperationCatalog.At(index)),
                "the active mission resolves to its selected catalog entry at row " + index);
            Check(menu.ReturnToMenu() && menu.SelectedIndex == index, "return to the same row " + index);
        }
    }

    private static void LoadsIndependentLegacyKeys()
    {
        var store = new Dictionary<string, int>
        {
            ["REORDER.v1.op02.complete"] = 1,
            ["REORDER.v1.op03.best"] = 2
        };
        var reads = new List<string>();
        int Read(string key)
        {
            reads.Add(key);
            return store.TryGetValue(key, out int value) ? value : 0;
        }

        var progress = new OperationProgress(Read, _ => throw new InvalidOperationException("unexpected completion write"));
        Check(reads.SequenceEqual(CompleteKeys), "completion reads exactly the six legacy completion keys");
        reads.Clear();
        var ratings = new OperationRatings(Read, (key, value) => throw new InvalidOperationException("unexpected grade write"));
        Check(reads.SequenceEqual(BestKeys), "grades read exactly the six legacy grade keys");
        reads.Clear();

        for (int row = -1; row <= 7; row++)
        {
            Check(progress.IsComplete(row) == (row == 1), "completion-only legacy value belongs to row 1");
            Check(ratings.Best(row) == (row == 3 ? Grade.A : Grade.None), "grade-only legacy value belongs to row 3");
        }
        Check(reads.Count == 0, "rendering completion and grade state does not read the store again");
    }

    private static void Check(bool condition, string explanation)
    {
        if (!condition)
            throw new InvalidOperationException(explanation);
    }
}
