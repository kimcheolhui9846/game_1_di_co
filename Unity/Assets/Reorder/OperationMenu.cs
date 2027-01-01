namespace Reorder
{
    internal sealed class OperationMenu
    {
        private enum Screen { Start, Selector, Gameplay }

        private const int NormalIndex = 0;
        private const int SecondOperationIndex = 1;
        private const int TrainingIndex = 2;
        internal const int ThirdOperationIndex = 3;
        internal const int FourthOperationIndex = 4;
        internal const int FifthOperationIndex = 5;
        private const int ChoiceCount = FifthOperationIndex + 1;

        // Saved operations are contiguous. The training row has no saved slot.
        internal static int RecordSlot(int menuIndex) => menuIndex switch
        {
            NormalIndex => 0,
            SecondOperationIndex => 1,
            ThirdOperationIndex => 2,
            FourthOperationIndex => 3,
            FifthOperationIndex => 4,
            _ => -1
        };

        internal static int RecordSlot(Mission game) => RecordSlot(game.Training ? TrainingIndex
            : game.FifthOperation ? FifthOperationIndex : game.FourthOperation ? FourthOperationIndex : game.ThirdOperation ? ThirdOperationIndex
            : game.SecondOperation ? SecondOperationIndex : NormalIndex);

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

            SelectedIndex = Game.FifthOperation ? FifthOperationIndex : Game.FourthOperation ? FourthOperationIndex
                : Game.ThirdOperation ? ThirdOperationIndex : SecondOperationIndex;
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
                FourthOperationIndex => Game.SwitchFourthOperation(),
                FifthOperationIndex => Game.SwitchFifthOperation(),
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
            else if (Game.FifthOperation)
            {
                if (!Game.SwitchFifthOperation())
                    return false;
                SelectedIndex = FifthOperationIndex;
            }
            else if (Game.FourthOperation)
            {
                if (!Game.SwitchFourthOperation())
                    return false;
                SelectedIndex = FourthOperationIndex;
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
