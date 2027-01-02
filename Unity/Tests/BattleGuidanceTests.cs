using System;
using Reorder;

internal static class BattleGuidanceTests
{
    internal static void Run()
    {
        OpeningPreviewAndResult();
        ShieldBreakAndCounter();
        InfiltrationRoundTransition();
        SilentTransmissionPreview();
        DecoyMarkExpiry();
        OverloadRiskAndLoss();
        TrainingResistance();
        Console.WriteLine("PASS battle guidance: six operations, training, previews, hidden advice, rejection, risks and results");
    }

    private static void OpeningPreviewAndResult()
    {
        var game = new Mission();
        var guidance = new BattleGuidance(game, false, false);
        Equal("약점 관측 후 제압", guidance.PhaseText());
        Equal("대피 완료 안내와 달리 격리문 너머에서 구조 신호가 감지됩니다.", guidance.Hint());
        var hidden = new BattleGuidance(game, true, false);
        Equal("방어막 해제", hidden.PhaseText());
        Equal("명령을 선택하세요.", hidden.Hint());

        Check(game.Pick(Move.Delay), "preview opening Delay");
        Equal("예상 순서   /   워든  3번에서 4번으로 이동   ·   확정 시 조작권 1회 사용", guidance.Hint());
        Equal("지연 명령     ·     Enter 확정     Esc 취소", hidden.Hint());
        Equal("워든 한 칸 뒤로", guidance.CardDetail(Move.Delay));
        game.Cancel();
        Equal("명령을 선택하세요.", hidden.Hint());

        Play(game, Move.Delay, Move.Attack);
        Check(guidance.Locked, "Suppress stays locked without Observe");
        Equal("약점 관측 필요", guidance.CardDetail(Move.Suppress));
        Equal("사용 불가", hidden.CardDetail(Move.Suppress));
        Play(game, Move.Attack);
        Equal("격리문 폐쇄", guidance.PhaseText());
        Equal("약점 관측이 없어 제압을 사용할 수 없었습니다.", guidance.ResultText());

        game.Restart();
        Equal("워든의 폐쇄 예정 위치를 확인하고 명령을 선택하세요.", guidance.Hint());
        Play(game, Move.Delay, Move.Observe);
        Check(!guidance.Locked, "Observe unlocks Suppress");
        Play(game, Move.Suppress);
        Equal("구조 완료", guidance.PhaseText());
        Equal("레이븐이 워든을 제압해 격리문이 열렸습니다.", guidance.ResultText());
    }

    private static void ShieldBreakAndCounter()
    {
        var game = new Mission();
        Check(game.SwitchOperation(), "open operation two");
        var guidance = new BattleGuidance(game, false, false);
        Equal("연속 공격으로 돌파", guidance.PhaseText());
        Equal("방어막이 약점을 가립니다", guidance.CardDetail(Move.Observe));
        Equal("대상 관측", new BattleGuidance(game, true, false).CardDetail(Move.Observe));
        Check(guidance.FirstRoundLength == 0, "the shield opener has no completed round");

        Play(game, Move.Delay, Move.Attack, Move.Attack);
        Check(guidance.FirstRoundLength == 3, "shield break splits after three moves");
        Equal("약점 관측 후 제압", guidance.PhaseText());
        Equal("워든의 지연 차단", guidance.CardDetail(Move.Delay));
        Check(!game.Pick(Move.Delay), "Delay is blocked after the shield break");
        Equal("지연 차단   ·   워든이 1라운드에 사용한 명령을 막았습니다. 다른 명령을 선택하세요.",
            new BattleGuidance(game, false, true).Hint());
        Equal("지연 차단", new BattleGuidance(game, true, true).Hint());
    }

    private static void InfiltrationRoundTransition()
    {
        var game = new Mission();
        Check(game.SwitchThirdOperation(), "open operation three");
        var guidance = new BattleGuidance(game, false, false);
        Equal("선제 공격 후 관측", guidance.PhaseText());
        Equal("레이븐 두 칸 앞으로", guidance.CardDetail(Move.Bypass));
        Play(game, Move.Bypass, Move.Attack, Move.Observe);
        Check(guidance.FirstRoundLength == 3, "infiltration opener has three moves");
        Equal("약점 공격 후 제압", guidance.PhaseText());
        Equal("워든의 우회 차단", guidance.CardDetail(Move.Bypass));
        Play(game, Move.Delay, Move.Observe, Move.Attack);
        Equal("다시 관측하는 대신 약점을 공격해야 합니다.", guidance.ResultText());
    }

    private static void SilentTransmissionPreview()
    {
        var game = new Mission();
        Check(game.SwitchFourthOperation(), "open operation four");
        var guidance = new BattleGuidance(game, false, false);
        var hidden = new BattleGuidance(game, true, false);
        Equal("감시를 피해 관측", guidance.PhaseText());
        Equal("감시 중", hidden.PhaseText());
        Play(game, Move.Pass);
        Equal("워든의 통신 포착", guidance.CardDetail(Move.Observe));
        Check(game.Pick(Move.Observe) && guidance.WillTransmit, "preview an unalerted transmission");
        Equal("관측을 확정하면 워든이 통신을 시작합니다.", guidance.Hint());
        game.Cancel();
        Check(!guidance.WillTransmit, "cancel clears transmission preview");
        Play(game, Move.Observe);
        Check(!guidance.WillTransmit && guidance.FirstRoundLength == 2, "transmission enters round two");
        Equal("통신 차단 후 제압", guidance.PhaseText());
        Equal("통신 포착", hidden.PhaseText());
    }

    private static void DecoyMarkExpiry()
    {
        var game = new Mission();
        Check(game.SwitchFifthOperation(), "open operation five");
        var guidance = new BattleGuidance(game, false, false);
        Equal("가짜 표적", guidance.PhaseText());
        Play(game, Move.Delay, Move.Observe);
        Equal("가짜 표적 식별", guidance.PhaseText());
        Equal("가짜 표적 제거", guidance.CardDetail(Move.Attack));
        Play(game, Move.Attack);
        Check(guidance.FirstRoundLength == 3 && !guidance.Risk, "the mark survives until a risky action");
        Check(game.Pick(Move.Pass) && guidance.Risk, "Pass preview warns of mark expiry");
        Equal("아리아가 다음 차례입니다. 행동을 확정하면 표식이 소멸합니다.",
            new BattleGuidance(game, true, false).Hint());
        game.Cancel();
        Check(!guidance.Risk, "cancel clears the mark expiry preview");
        Play(game, Move.Pass);
        Check(guidance.Risk, "Aria's turn warns of mark expiry");
        Play(game, Move.Attack);
        Equal("아리아가 먼저 행동해 워든의 표식이 사라졌습니다.", guidance.ResultText());
    }

    private static void OverloadRiskAndLoss()
    {
        var game = new Mission();
        Check(game.SwitchSixthOperation(), "open operation six");
        var hidden = new BattleGuidance(game, true, false);
        Equal("절연막 작동", hidden.PhaseText());
        Equal("레이븐 두 칸 앞으로", hidden.CardDetail(Move.Bypass));
        Play(game, Move.Bypass, Move.Attack, Move.Attack);
        Equal("과부하 유지", hidden.PhaseText());
        Equal("과부하 유지", hidden.Hint());
        Check(hidden.FirstRoundLength == 3 && !hidden.Risk, "overload begins with no risky preview");
        Check(game.Pick(Move.Delay) && hidden.Risk, "reorder preview warns of reboot");
        Equal("확정하면 워든 재가동", hidden.Hint());
        Check(game.Confirm() && hidden.Risk, "reboot warning persists after confirmation");
        Equal("재가동 · 제압 불가", hidden.PhaseText());
        Play(game, Move.Observe, Move.Attack);
        Equal("순서를 조작해 워든이 재가동되고 격리문이 닫혔습니다.", hidden.ResultText());
    }

    private static void TrainingResistance()
    {
        var game = new Mission();
        Check(game.SwitchMode(), "enter training with seeded Delay resistance");
        var guidance = new BattleGuidance(game, false, false);
        Equal("최근 3판 중 2회 지연 사용   ·   이번 판은 지연이 잠깁니다.", guidance.Hint());
        Equal("워든의 지연 저항", guidance.CardDetail(Move.Delay));
        Check(!game.Pick(Move.Delay), "training rejects resisted Delay");
        Equal("워든이 지연에 저항했습니다. 다른 명령을 선택하세요.", new BattleGuidance(game, false, true).Hint());
        Equal("지연 저항", new BattleGuidance(game, true, true).Hint());
        Play(game, Move.Bypass, Move.Observe, Move.Suppress);
        game.Restart();
        Equal("최근 3판 중 지연을 2회 이상 쓰면 다음 판에 잠깁니다.", guidance.Hint());
    }

    private static void Play(Mission game, params Move[] moves)
    {
        foreach (var move in moves)
            Check(game.Pick(move) && game.Confirm(), "play " + move);
    }

    private static void Equal(string expected, string actual) =>
        Check(string.Equals(expected, actual, StringComparison.Ordinal), $"expected \"{expected}\", got \"{actual}\"");

    private static void Check(bool condition, string failure)
    {
        if (!condition) throw new InvalidOperationException(failure);
    }
}
