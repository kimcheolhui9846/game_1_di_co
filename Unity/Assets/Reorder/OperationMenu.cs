namespace Reorder
{
    internal sealed class OperationMenu
    {
        private enum Screen { Start, Selector, Gameplay }

        internal const int ThirdOperationIndex = OperationCatalog.ThirdOperationIndex;
        internal const int FourthOperationIndex = OperationCatalog.FourthOperationIndex;
        internal const int FifthOperationIndex = OperationCatalog.FifthOperationIndex;
        internal const int SixthOperationIndex = OperationCatalog.SixthOperationIndex;

        internal static int RecordSlot(int menuIndex) => OperationCatalog.RecordSlot(menuIndex);
        internal static int RecordSlot(Mission game) => OperationCatalog.ForMission(game).RecordSlot;

        private Screen screen;

        public Mission Game { get; } = new Mission();
        internal ChallengeRun Challenge { get; } = new ChallengeRun();
        public bool AtStart => screen == Screen.Start;
        public bool AtSelector => screen == Screen.Selector;
        public int SelectedIndex { get; private set; } = OperationCatalog.NormalIndex;
        public bool CanReturn => screen == Screen.Gameplay && (Game.History.Count == 0 || Game.Result != Outcome.Active);
        internal bool NeedsAbandonConfirmation => CanReturn && Challenge.Active && !Challenge.Finished
            && (RecordSlot(Game) != 0 || Challenge.Losses != 0 || Game.History.Count != 0);
        internal bool CanAdvance => screen == Screen.Gameplay && Game.CanAdvanceOperation
            && (!Challenge.Active || (!Challenge.Finished && Challenge.HasRecorded(Game.Revision)));
        internal bool CanRetry => screen == Screen.Gameplay && Game.Result != Outcome.Active
            && (!Challenge.Active || (Challenge.HasRecorded(Game.Revision)
                && (Game.Result == Outcome.Loss || Challenge.Finished)));
        internal bool CanSwitchOperation => screen == Screen.Gameplay && !Challenge.Active && Game.CanSwitchOperation;
        internal bool CanSwitchMode => screen == Screen.Gameplay && !Challenge.Active && Game.CanSwitchMode;

        internal bool Advance()
        {
            if (!CanAdvance || !Game.AdvanceOperation())
                return false;

            if (!Challenge.Active)
                SelectedIndex = OperationCatalog.MenuIndex(Game);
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
            if (!AtSelector || index < 0 || index >= OperationCatalog.RowCount)
                return false;

            SelectedIndex = index;
            return true;
        }

        public void Step(int direction)
        {
            if (AtSelector && (direction == -1 || direction == 1))
                SelectedIndex = (SelectedIndex + direction + OperationCatalog.RowCount) % OperationCatalog.RowCount;
        }

        public bool Launch()
        {
            if (!AtSelector)
                return false;

            if (!ToggleOperation(SelectedIndex))
                return false;

            screen = Screen.Gameplay;
            return true;
        }

        internal bool StartChallenge(ChallengeCourse course = ChallengeCourse.Classic)
        {
            if (!AtSelector)
                return false;

            Game.Restart();
            Challenge.Reset(true, course);
            screen = Screen.Gameplay;
            return true;
        }

        internal bool RecordChallengeResult() => screen == Screen.Gameplay
            && Challenge.Record(Game.Revision, Game.Result, RecordSlot(Game));

        internal bool Retry()
        {
            if (!CanRetry)
                return false;

            if (Challenge.Finished)
            {
                if (!ToggleOperation(OperationCatalog.MenuIndex(Game)))
                    return false;
                Challenge.Reset(true, Challenge.Course);
            }
            else
            {
                Game.Restart();
            }

            return true;
        }

        private bool ToggleOperation(int index) => index switch
        {
            OperationCatalog.SecondOperationIndex => Game.SwitchOperation(),
            OperationCatalog.TrainingIndex => Game.SwitchMode(),
            ThirdOperationIndex => Game.SwitchThirdOperation(),
            FourthOperationIndex => Game.SwitchFourthOperation(),
            FifthOperationIndex => Game.SwitchFifthOperation(),
            SixthOperationIndex => Game.SwitchSixthOperation(),
            _ => true
        };

        public bool ReturnToMenu() => CanReturn && !NeedsAbandonConfirmation && ExitGameplay();

        internal bool ConfirmAbandon() => NeedsAbandonConfirmation && ExitGameplay();

        private bool ExitGameplay()
        {
            int index = OperationCatalog.MenuIndex(Game);
            if (index == OperationCatalog.NormalIndex)
                Game.Restart();
            else if (!ToggleOperation(index))
                return false;

            if (Challenge.Active)
                Challenge.Reset(false);
            else
                SelectedIndex = index;

            screen = Screen.Selector;
            return true;
        }
    }
}
