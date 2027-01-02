namespace Reorder
{
    // The battle and the unscored practice must forecast the same consequences.
    internal static class OverloadText
    {
        internal static string Status(OverloadPhase phase) => phase switch
        {
            OverloadPhase.Exposed => "절연막 파괴",
            OverloadPhase.Offline => "과부하 유지",
            OverloadPhase.Rebooted => "재가동 · 제압 불가",
            OverloadPhase.Vulnerable => "복구 지연 · 제압 가능",
            _ => "절연막 작동"
        };

        internal static bool Risk(OverloadPhase phase, Move move) =>
            phase == OverloadPhase.Rebooted ||
            (phase == OverloadPhase.Offline && (move == Move.Bypass || move == Move.Delay)) ||
            ((phase == OverloadPhase.Offline || phase == OverloadPhase.Vulnerable) && move == Move.Attack);

        internal static string Forecast(OverloadPhase phase, Move move)
        {
            if (phase == OverloadPhase.Rebooted) return Status(phase);
            if (Risk(phase, move)) return move == Move.Attack ? "공격 후 격리문 폐쇄" : "확정하면 워든 재가동";
            if (phase == OverloadPhase.Exposed && move == Move.Attack) return "과부하 발생 예정 · 2라운드 진입";
            if (phase == OverloadPhase.Offline && move == Move.Observe) return "복구 지연 · 워든 3 → 4";
            return "";
        }

        internal static string Hint(Mission game, bool hidden)
        {
            string forecast = Forecast(game.Overload, game.Selected);
            if (forecast.Length != 0) return forecast;
            if (hidden) return Status(game.Overload);
            if (game.Overload == OverloadPhase.Vulnerable) return "워든이 복구되기 전에 레이븐으로 제압하세요.";
            if (game.Overload == OverloadPhase.Offline)
                return game.Current == Actor.Lucid ? "차례를 넘겨 과부하를 유지하세요." : "약점을 관측해 워든의 복구를 늦추세요.";
            if (game.Overload == OverloadPhase.Exposed) return "아리아의 일반 공격으로 과부하를 일으키세요.";
            if (game.Current == Actor.Lucid) return "우회로 레이븐을 아리아보다 먼저 보내세요.";
            if (game.Current == Actor.Raven && game.Order[1] == Actor.Raven) return "레이븐의 일반 공격으로 절연막을 깨세요.";
            return "레이븐이 먼저 공격하지 못해 절연막이 남았습니다.";
        }

        internal static string Explain(ReviewStep step)
        {
            if (step.After.Result == Outcome.Loss)
                return step.After.Overload switch
                {
                    OverloadPhase.Rebooted => "순서를 조작해 워든이 재가동되고 격리문이 닫혔습니다.",
                    OverloadPhase.Vulnerable => "레이븐이 일반 공격을 하는 동안 워든이 복구됐습니다.",
                    OverloadPhase.Offline => "아리아가 공격하는 동안 워든이 복구됐습니다.",
                    OverloadPhase.Exposed => "절연막을 깬 뒤 공격이 이어지지 않았습니다.",
                    _ => "레이븐이 먼저 공격하지 못해 절연막이 남았습니다."
                };
            if (step.After.Overload != step.Before.Overload)
                return step.After.Overload switch
                {
                    OverloadPhase.Exposed => "레이븐의 선제공격으로 절연막이 깨졌습니다.",
                    OverloadPhase.Offline => "아리아의 공격으로 워든 과부하 · 2라운드 진입",
                    OverloadPhase.Vulnerable => "약점 관측으로 워든의 복구가 늦어졌습니다. 워든 3 → 4",
                    _ => "순서 조작으로 워든이 재가동되어 제압이 잠겼습니다."
                };
            return step.Move switch
            {
                Move.Delay => "워든이 4번째로 밀렸습니다. 아리아가 먼저 행동합니다.",
                Move.Bypass => "레이븐이 아리아보다 먼저 행동합니다.",
                Move.Pass => "루시드가 차례를 넘겨 순서를 유지했습니다.",
                _ => Status(step.After.Overload)
            };
        }
    }
}
