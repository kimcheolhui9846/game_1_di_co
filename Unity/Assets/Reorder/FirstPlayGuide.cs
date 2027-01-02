namespace Reorder
{
    internal sealed class FirstPlayGuide
    {
        private readonly OperationMenu menu;

        public FirstPlayGuide(OperationMenu menu) => this.menu = menu;

        private Mission Game => menu.Game;
        private bool InStandardPlay =>
            !menu.AtStart && !menu.AtSelector && !Game.Training && !Game.SecondOperation && !Game.ThirdOperation && !Game.FourthOperation && !Game.FifthOperation && !Game.SixthOperation;
        private bool PassedOpening => Game.History[0] == Move.Pass;

        public bool Available => InStandardPlay && Game.Result == Outcome.Active;
        public bool Enabled { get; private set; } = true;

        public bool TacticalAvailable => !menu.AtStart && !menu.AtSelector && !Game.Training && Game.Result == Outcome.Active
            && (Game.SecondOperation || Game.ThirdOperation || Game.FourthOperation || Game.FifthOperation || Game.SixthOperation);
        public bool TacticalEnabled { get; private set; } = true;

        public int Step => Available && Enabled ? Game.Current switch
        {
            Actor.Lucid => 1,
            Actor.Aria => 2,
            Actor.Raven => 3,
            _ => 0
        } : 0;

        public bool Warning => Step switch
        {
            1 => Game.Selected == Move.Pass,
            2 => PassedOpening || Game.Selected == Move.Attack,
            3 => !Game.CanSuppress || Game.Selected == Move.Attack,
            _ => false
        };

        public string Text => Step switch
        {
            1 => Game.Selected switch
            {
                Move.Delay => "워든 3→4번. 확정하면 조작권 1회를 씁니다.",
                Move.Bypass => "레이븐 4→3번. 확정하면 조작권 1회를 씁니다.",
                Move.Pass => "넘기면 워든이 레이븐보다 먼저 문을 닫습니다.",
                _ => "1~3번으로 레이븐이 워든보다 먼저 올지 미리 보세요."
            },
            2 when PassedOpening => "워든이 먼저 옵니다. 명령 확정 후 결과에서 재도전하세요.",
            2 => Game.Selected switch
            {
                Move.Observe => "관측을 확정하면 레이븐이 제압할 수 있습니다.",
                Move.Attack => "공격하면 레이븐이 제압할 수 없습니다.",
                _ => "약점을 관측하면 다음 차례에 제압할 수 있습니다."
            },
            3 when !Game.CanSuppress => "관측을 놓쳤습니다. 공격 후 결과에서 재도전하세요.",
            3 => Game.Selected switch
            {
                Move.Suppress => "제압을 확정해 격리문 폐쇄를 막으세요.",
                Move.Attack => "공격만으로는 격리문 폐쇄를 막을 수 없습니다.",
                _ => "제압으로 워든의 격리문 폐쇄를 막을 수 있습니다."
            },
            _ => ""
        };

        public void Toggle()
        {
            if (Available)
                Enabled = !Enabled;
        }

        public void ToggleTactical()
        {
            if (TacticalAvailable)
                TacticalEnabled = !TacticalEnabled;
        }

        public void AfterConfirm()
        {
            if (InStandardPlay && Game.Result == Outcome.Win)
                Enabled = false;
        }
    }
}
