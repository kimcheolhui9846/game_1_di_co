namespace Reorder
{
    internal readonly struct BattleGuidance
    {
        readonly Mission Game;
        readonly bool HideAdvice;
        readonly bool counterRejected;

        internal BattleGuidance(Mission game, bool hideAdvice, bool counterRejected)
        {
            Game = game;
            HideAdvice = hideAdvice;
            this.counterRejected = counterRejected;
        }

        static readonly string[] Titles = { "", "지연 명령", "우회 실행", "차례 넘김", "약점 관측", "일반 공격", "제압", "격리문 폐쇄" };
        static readonly string[] Details = { "", "워든 한 칸 뒤로", "레이븐 한 칸 앞으로", "순서 유지", "워든의 방패에 표식 부여", "폐쇄 명령은 유지됩니다", "워든의 폐쇄 명령 취소" };

        internal static string[] CopyTitles() => (string[])Titles.Clone();

        internal int FirstRoundLength => Game.FourthFinalRound ? 2
            : Game.SixthFinalRound || Game.FifthFinalRound || Game.ThirdFinalRound || (Game.SecondOperation && !Game.ShieldUp) ? 3 : 0;
        bool SilentOpening => Game.FourthOperation && !Game.FourthFinalRound && Game.Result == Outcome.Active;
        bool Alerted => Game.Target != Actor.None || Game.Selected == Move.Attack ||
            (Game.History.Count > 0 && Game.History[0] != Move.Pass);
        internal bool Monitoring => SilentOpening && !Alerted;
        internal bool WillTransmit => SilentOpening && Game.Current == Actor.Aria && !Alerted && Game.Selected == Move.Observe;
        internal bool Locked => Game.Current == Actor.Raven && !Game.CanSuppress;
        internal string CounterLabel => Game.Training ? "지연 저항" :
            Game.BlockedOpener == Move.Delay ? "지연 차단" : "우회 차단";

        internal string PhaseText()
        {
            if (Game.Result == Outcome.Win) return "구조 완료";
            if (Game.Result == Outcome.Loss) return "격리문 폐쇄";
            if (Game.SixthOperation) return OverloadText.Status(Game.Overload);
            if (Game.FifthOperation) return !Game.FifthFinalRound ? DecoyIdentified ? "가짜 표적 식별" : "가짜 표적"
                : Game.MarkActive ? "표식 유지" : "표식 소멸";
            if (Game.FourthOperation)
                return Game.FourthFinalRound ? HideAdvice ? "통신 포착" : "통신 차단 후 제압"
                    : HideAdvice ? "감시 중" : "감시를 피해 관측";
            if (Game.ThirdOperation)
                return Game.ThirdFinalRound ? HideAdvice ? "약점 포착" : "약점 공격 후 제압"
                    : HideAdvice ? "약점 은폐" : "선제 공격 후 관측";
            return Game.ShieldUp ? HideAdvice ? "방어막 작동" : "연속 공격으로 돌파"
                : HideAdvice ? "방어막 해제" : "약점 관측 후 제압";
        }

        internal string CardDetail(Move move)
        {
            if (move == Game.BlockedOpener) return "워든의 " + CounterLabel;
            if (Game.SixthOperation) return move switch
            {
                Move.Bypass => "레이븐 두 칸 앞으로",
                Move.Suppress when Locked => "제압 잠김",
                Move.Attack => "직접 공격",
                Move.Observe => "대상 관측",
                _ => Details[(int)move]
            };
            if (Game.FifthOperation) return DecoyDetail(move);
            if (move == Move.Suppress && Locked)
            {
                if (HideAdvice) return "사용 불가";
                if (Game.FourthOperation) return Game.FourthFinalRound ? "통신 장치 타격 필요" : "2라운드에 사용";
                if (Game.ThirdOperation) return Game.ThirdFinalRound ? "약점 타격 필요" : "2라운드에 사용";
                return Game.ShieldUp ? "방어막 해제 필요" : "약점 관측 필요";
            }
            if (!HideAdvice) return Detail(move);
            return move switch
            {
                Move.Bypass when Game.ThirdOperation => "레이븐 두 칸 앞으로",
                Move.Observe => "대상 관측",
                Move.Attack => "직접 공격",
                Move.Suppress => "폐쇄 취소",
                _ => Details[(int)move]
            };
        }

        string Detail(Move move)
        {
            if (SilentOpening)
            {
                if (move == Move.Pass) return "감시를 피합니다";
                if (move == Move.Observe) return Game.History[0] == Move.Pass ? "워든의 통신 포착" : "이미 발각되었습니다";
                return "워든이 움직임을 감지";
            }
            if (Game.FourthFinalRound && move == Move.Observe) return "이미 포착한 통신입니다";
            if (Game.FourthFinalRound && Game.Current == Actor.Aria && move == Move.Attack)
                return "통신 장치를 타격합니다";
            if (Game.ThirdOperation)
            {
                if (move == Move.Bypass) return "레이븐 두 칸 앞으로";
                if (move == Move.Observe) return Game.ThirdFinalRound ? "이미 관측한 약점입니다" : "선제 공격 직후 약점 포착";
                if (move == Move.Attack && Game.Current == Actor.Aria && Game.ThirdFinalRound)
                    return "포착한 약점을 타격합니다";
                if (move == Move.Attack && Game.Current == Actor.Raven && Game.Order[1] == Actor.Raven)
                    return "관측할 약점을 드러냅니다";
            }
            if (Game.ShieldUp && move == Move.Observe) return "방어막이 약점을 가립니다";
            if (Game.ShieldUp && move == Move.Attack) return "방어막에 충격을 줍니다";
            return Details[(int)move];
        }

        bool DecoyIdentified => Game.FifthOperation && !Game.FifthFinalRound && Game.Current == Actor.Raven &&
            Game.History.Count == 2 && Game.History[1] == Move.Observe;

        string DecoyDetail(Move move)
        {
            if (move == Move.Bypass) return "레이븐 두 칸 앞으로";
            if (move == Move.Suppress) return Game.CanSuppress ? "폐쇄 명령 취소" : "가짜 표적 · 제압 불가";
            if (move == Move.Delay || move == Move.Pass) return Details[(int)move];
            if (Game.MarkActive) return "행동 시 표식 소멸";
            if (Game.FifthFinalRound) return "표식 소멸";
            if (move == Move.Observe) return "가짜 표적 식별";
            return DecoyIdentified ? "가짜 표적 제거" : "표적 미식별";
        }

        string DecoyHint()
        {
            if (counterRejected) return "워든의 지연 차단";
            if (Game.FifthFinalRound)
            {
                if (!Game.MarkActive) return "표식이 소멸했습니다. 다시 관측해도 복구되지 않습니다.";
                if (Game.Selected == Move.Pass) return "아리아가 다음 차례입니다. 행동을 확정하면 표식이 소멸합니다.";
                if (Game.Selected == Move.Bypass) return "레이븐이 먼저 행동합니다. 워든의 표식이 유지됩니다.";
                if (Game.Selected == Move.Suppress) return "제압 시 워든의 폐쇄 명령이 취소됩니다.";
                if (Game.Current == Actor.Aria) return "아리아가 행동하면 표식이 소멸하고 워든이 문을 닫습니다.";
                if (Game.Selected == Move.Attack) return "일반 공격을 확정하면 표식이 소멸합니다.";
                if (HideAdvice) return "아리아가 행동하거나 레이븐이 일반 공격을 하면 표식이 사라집니다.";
                return Game.Current == Actor.Lucid ? "우회로 레이븐을 아리아보다 먼저 보내세요."
                    : "표식이 남아 있습니다. 지금 워든을 제압하세요.";
            }
            if (DecoyIdentified)
                return Game.Selected == Move.Attack || HideAdvice ? "가짜 표적을 제거하면 2라운드까지 워든의 표식이 유지됩니다."
                    : "가짜 표적은 제압할 수 없습니다. 일반 공격으로 걷어 내세요.";
            if (Game.Current == Actor.Raven) return "가짜 표적을 식별하지 못해 제압할 수 없습니다.";
            if (Game.Current == Actor.Aria && Game.Order[2] == Actor.Warden)
                return "아리아가 행동한 뒤 워든이 격리문을 닫습니다.";
            if (Game.Selected == Move.Bypass) return "레이븐이 아리아의 관측보다 먼저 행동합니다.";
            if (Game.Selected == Move.Pass) return "워든이 레이븐보다 먼저 행동합니다.";
            if (Game.Selected == Move.Attack) return "관측하지 않고 공격하면 가짜 표적이 남습니다.";
            if (Game.Selected == Move.Observe) return "가짜 표적의 위치가 드러납니다.";
            if (HideAdvice) return "가짜 표적이 워든을 가리고 있습니다.";
            return Game.Current == Actor.Lucid ? "워든을 지연해 아리아 다음에 레이븐이 행동하도록 하세요."
                : "아리아의 약점 관측으로 가짜 표적을 찾으세요.";
        }

        string DecoyFailure()
        {
            if (Game.FifthFinalRound)
                return Game.History[3] == Move.Pass ? "아리아가 먼저 행동해 워든의 표식이 사라졌습니다."
                    : "레이븐의 일반 공격으로 워든의 표식이 사라졌습니다.";
            if (Game.History[0] == Move.Pass) return "레이븐의 차례가 오기 전에 워든이 문을 닫았습니다.";
            return Game.History[0] == Move.Bypass ? "레이븐이 가짜 표적을 식별하기 전에 공격했습니다."
                : "아리아가 관측하지 않아 가짜 표적이 남았습니다.";
        }

        internal string Hint()
        {
            if (Game.SixthOperation) return OverloadText.Hint(Game, HideAdvice);
            if (Game.FifthOperation) return DecoyHint();
            if (HideAdvice)
            {
                if (counterRejected) return CounterLabel;
                return Game.Selected == Move.None ? "명령을 선택하세요."
                    : $"{Titles[(int)Game.Selected]}     ·     Enter 확정     Esc 취소";
            }
            if (Game.FourthOperation) return SilentHint();
            if (Game.ThirdOperation) return InfiltrationHint();
            if (counterRejected) return Game.Training ? "워든이 지연에 저항했습니다. 다른 명령을 선택하세요."
                : $"{CounterLabel}   ·   워든이 1라운드에 사용한 명령을 막았습니다. 다른 명령을 선택하세요.";
            if (Game.ShieldUp && Game.Selected == Move.None)
            {
                if (Game.Current == Actor.Lucid) return "워든의 차례가 오기 전에 두 대원이 연달아 방어막을 공격해야 합니다.";
                if (Game.Current == Actor.Aria) return Game.Order[2] == Actor.Warden
                    ? "다음은 워든의 차례입니다. 방어막을 깰 두 번째 공격이 늦습니다."
                    : "방어막이 약점을 가립니다. 두 대원의 일반 공격을 연달아 맞히세요.";
                return Game.History[1] == Move.Attack ? "방어막에 균열이 생겼습니다. 한 번 더 타격하면 다음 라운드로 넘어갑니다."
                    : "방어막이 관측을 막았습니다. 첫 타격이 없어 이번에는 돌파할 수 없습니다.";
            }
            if (Locked && Game.Selected == Move.None) return "제압 불가   ·   바로 앞 차례에 아리아의 약점 관측이 필요합니다.";
            if (Game.Target != Actor.None)
            {
                string move = Game.Target == Actor.Warden ? "워든  3번에서 4번으로" : "레이븐  4번에서 3번으로";
                return "예상 순서   /   " + move + " 이동   ·   확정 시 조작권 1회 사용";
            }
            int choice = (int)Game.Selected;
            if (choice != 0) return "선택한 명령   /   " + Titles[choice] + "     ·     " + Detail(Game.Selected);
            if (Game.SecondOperation && Game.Current == Actor.Lucid)
                return $"방어막 해제   ·   조작권 1회 회복   ·   워든이 1라운드 명령에 대응합니다   /   {CounterLabel}";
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

        string SilentHint()
        {
            if (SilentOpening)
            {
                if (Game.Target != Actor.None) return "순서를 바꾸면 워든이 눈치채고 문을 닫습니다.";
                if (Game.Current == Actor.Lucid) return Game.Selected == Move.Pass
                    ? "순서를 유지하면 아리아가 들키지 않고 관측할 수 있습니다."
                    : "워든이 순서 조작을 감시합니다. 움직이지 않고 기회를 기다리세요.";
                if (Game.History[0] != Move.Pass) return "순서 조작이 발각됐습니다. 워든이 통신 대신 문을 닫습니다.";
                if (Game.Selected == Move.Attack) return "공격하면 들킵니다. 워든이 문을 닫습니다.";
                return WillTransmit ? "관측을 확정하면 워든이 통신을 시작합니다." : "들키지 않았습니다. 워든의 통신을 관측하세요.";
            }
            if (counterRejected) return "통신 중에는 지연을 쓸 수 없습니다. 레이븐을 앞당기세요.";
            if (Game.Current == Actor.Lucid) return Game.Selected == Move.Pass
                ? "이번에는 워든이 통신을 끝내고 문을 닫습니다."
                : "통신 포착   ·   레이븐을 워든보다 먼저 움직이게 하세요.";
            if (Game.Current == Actor.Aria) return Game.Order[2] == Actor.Warden
                ? "다음은 워든입니다. 레이븐이 도착하기 전에 문이 닫힙니다."
                : "아리아의 일반 공격으로 통신 장치를 끊으세요.";
            return Game.CanSuppress ? "통신 차단 성공   ·   지금 워든을 제압하세요." : "제압 잠김   ·   통신 장치를 공격하지 못했습니다.";
        }

        string InfiltrationHint()
        {
            if (counterRejected) return "우회 차단   ·   다른 명령을 고르세요.";
            if (Game.Selected == Move.Pass) return "순서 유지   ·   레이븐 차례 전에 문이 닫힙니다.";
            if (Game.Selected == Move.Bypass) return "레이븐 4번 → 2번   ·   아리아보다 먼저 공격합니다.";
            if (Game.Selected == Move.Delay) return Game.ThirdFinalRound
                ? "워든 3번 → 4번   ·   공격과 제압을 이을 수 있습니다."
                : "워든 3번 → 4번   ·   아리아가 먼저 움직이면 약점을 놓칩니다.";
            if (Game.Current == Actor.Lucid) return Game.ThirdFinalRound
                ? "우회 차단   ·   아리아의 공격을 먼저 배치하세요."
                : "레이븐을 아리아보다 먼저 보내세요.";
            if (Game.Current == Actor.Aria)
            {
                if (Game.Order[2] == Actor.Warden) return "다음은 워든입니다. 곧 문이 닫힙니다.";
                if (Game.ThirdFinalRound) return Game.Selected == Move.Observe
                    ? "다시 관측하면 제압할 수 없습니다."
                    : "포착한 약점을 공격하세요.";
                if (Game.Order[1] != Actor.Raven) return "레이븐의 선제공격이 필요합니다.";
                return "틈이 생겼습니다. 약점을 관측하세요.";
            }
            if (Game.CanSuppress) return "약점 타격 성공   ·   워든을 제압하세요.";
            if (Game.ThirdFinalRound) return "제압 잠김   ·   약점을 공격하지 못했습니다.";
            return Game.Order[1] == Actor.Raven ? "일반 공격으로 약점을 드러내세요."
                : "아리아의 관측 기회를 놓쳤습니다.";
        }

        internal bool Risk
        {
            get
            {
                bool expires = Game.MarkActive && (Game.Current == Actor.Aria || Game.Selected == Move.Pass ||
                    Game.Selected == Move.Attack);
                return expires || OverloadText.Risk(Game.Overload, Game.Selected);
            }
        }

        internal string ResultText()
        {
            int start = FirstRoundLength;
            return Game.Result == Outcome.Win ? "레이븐이 워든을 제압해 격리문이 열렸습니다."
                : Game.SixthOperation ? OverloadText.Explain(Game.ReviewSteps[Game.ReviewSteps.Count - 1])
                : Game.FifthOperation ? DecoyFailure()
                : Game.FourthOperation && !Game.FourthFinalRound ? Game.History[0] == Move.Pass
                    ? "아리아의 공격이 발각돼 워든이 문을 닫았습니다." : "순서 조작이 발각돼 워든이 문을 닫았습니다."
                : Game.History[start] == Move.Pass ? "워든이 레이븐보다 먼저 격리문을 닫았습니다."
                : Game.FourthOperation ? Game.History[start + 1] == Move.Attack
                    ? "통신을 끊은 직후 레이븐의 제압이 필요합니다." : "관측 대신 통신 장치를 공격해야 합니다."
                : Game.ThirdOperation && !Game.ThirdFinalRound ? Game.History[0] == Move.Bypass
                    ? "선제 공격 뒤에 약점을 관측하지 못했습니다." : "레이븐이 아리아보다 먼저 공격해야 합니다."
                : Game.ThirdFinalRound && Game.History[start + 1] != Move.Attack ? "다시 관측하는 대신 약점을 공격해야 합니다."
                : Game.ThirdFinalRound ? "약점 타격 뒤 레이븐의 제압이 필요합니다."
                : Game.ShieldUp ? "두 대원의 공격이 이어지지 않아 방어막이 남았습니다."
                : Game.History[start + 1] != Move.Observe ? "약점 관측이 없어 제압을 사용할 수 없었습니다."
                : "일반 공격으로는 워든의 폐쇄 명령을 막을 수 없습니다.";
        }
    }
}
