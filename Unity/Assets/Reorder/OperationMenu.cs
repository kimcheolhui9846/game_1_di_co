namespace Reorder
{
    internal sealed class OperationMenu
    {
        private enum Screen { Start, Selector, Gameplay }

        private const int NormalIndex = 0;
        private const int SecondOperationIndex = 1;
        private const int TrainingIndex = 2;
        internal const int ThirdOperationIndex = 3;
        private const int ChoiceCount = ThirdOperationIndex + 1;

        private Screen screen;

        public Mission Game { get; } = new Mission();
        public bool AtStart => screen == Screen.Start;
        public bool AtSelector => screen == Screen.Selector;
        public int SelectedIndex { get; private set; } = NormalIndex;
        public bool CanReturn => screen == Screen.Gameplay && (Game.History.Count == 0 || Game.Result != Outcome.Active);
        internal bool CanAdvance => screen == Screen.Gameplay && Game.CanAdvanceOperation;

        internal bool Advance()
        {
            if (screen != Screen.Gameplay || !Game.AdvanceOperation())
                return false;

            SelectedIndex = Game.ThirdOperation ? ThirdOperationIndex : SecondOperationIndex;
            return true;
        }

        public bool Start()
        {
            if (!AtStart)
                return false;

            screen = Screen.Selector;
            return true;
        }

        public bool Back()
        {
            if (!AtSelector)
                return false;

            screen = Screen.Start;
            return true;
        }

        public bool Select(int index)
        {
            if (!AtSelector || index < NormalIndex || index >= ChoiceCount)
                return false;

            SelectedIndex = index;
            return true;
        }

        public void Step(int direction)
        {
            if (AtSelector && (direction == -1 || direction == 1))
                SelectedIndex = (SelectedIndex + direction + ChoiceCount) % ChoiceCount;
        }

        public bool Launch()
        {
            if (!AtSelector)
                return false;

            bool ready = SelectedIndex switch
            {
                SecondOperationIndex => Game.SwitchOperation(),
                TrainingIndex => Game.SwitchMode(),
                ThirdOperationIndex => Game.SwitchThirdOperation(),
                _ => true
            };
            if (!ready)
                return false;

            screen = Screen.Gameplay;
            return true;
        }

        public bool ReturnToMenu()
        {
            if (!CanReturn)
                return false;

            if (Game.Training)
            {
                if (!Game.SwitchMode())
                    return false;
                SelectedIndex = TrainingIndex;
            }
            else if (Game.SecondOperation)
            {
                if (!Game.SwitchOperation())
                    return false;
                SelectedIndex = SecondOperationIndex;
            }
            else if (Game.ThirdOperation)
            {
                if (!Game.SwitchThirdOperation())
                    return false;
                SelectedIndex = ThirdOperationIndex;
            }
            else
            {
                Game.Restart();
                SelectedIndex = NormalIndex;
            }

            screen = Screen.Selector;
            return true;
        }
    }
}
