using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Reorder.Ink;

namespace Reorder
{
    [DisallowMultipleComponent]
    public sealed class MissionView : MonoBehaviour
    {
        static readonly string[] Titles = BattleGuidance.CopyTitles();
        static readonly string[] Costs = { "", "조작권 1", "조작권 1", "소모 없음", "연계 준비", "공격", "연계" };
        static readonly string[] Roles = { "해커", "예언자", "", "전직 집행관" };
        static readonly Rect CancelBox = new Rect(1358, 882, 188, 156);
        static readonly Rect ConfirmBox = new Rect(1562, 882, 295, 156);
        static readonly Rect RetryBox = new Rect(1400, 897, 420, 108);
        static readonly Rect NextBox = new Rect(1400, 841, 420, 84);
        static readonly Rect WinRetryBox = new Rect(1400, 941, 420, 84);
        Rect NextButton => Challenging ? RetryBox : NextBox;
        Rect RetryButton => !Challenging && Game.Result == Outcome.Win && !Game.Training ? WinRetryBox : RetryBox;
        static readonly Rect MenuBox = new Rect(62, 15, 266, 65);
        static readonly Rect OperationBox = new Rect(948, 15, 235, 65);
        static readonly Rect ModeBox = new Rect(1206, 15, 318, 65);
        static readonly string FirstOperationToggle = OperationCatalog.At(OperationCatalog.NormalIndex).Name + "   [ N ]";
        static readonly string SecondOperationToggle = OperationCatalog.At(OperationCatalog.SecondOperationIndex).Tag + "   [ N ]";
        static readonly string TrainingToggle = OperationCatalog.At(OperationCatalog.TrainingIndex).Name + "   [ T ]";
        static readonly Rect GuideBox = new Rect(1620, 818, 236, 56);
        static readonly string[] GuideSteps = { "", "1 / 3   순서", "2 / 3   관측", "3 / 3   제압" };
        const TextAnchor Center = TextAnchor.MiddleCenter, Right = TextAnchor.MiddleRight;
        static readonly Color Highlight = Hex("193a38"), Alarm = Hex("32241f");
        readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
        readonly OperationMenu menu = new OperationMenu();
        OperationProgress progress;
        OperationRatings ratings;
        ChallengeBest challengeBest;
        ChallengeBest extendedBest;
        ChallengeBest CurrentBest => menu.Challenge.Course == ChallengeCourse.Extended ? extendedBest : challengeBest;
        bool confirmingExit;
        bool Challenging => menu.Challenge.Active;
        string ChallengeStatus => $"연속 {OperationCatalog.ForMission(Game).Number}/{menu.Challenge.Length}  ·  실패 {ChallengePanel.Count(menu.Challenge.Losses)}회";
        public Mission Game => menu.Game;
        public bool AtStart => menu.AtStart;
        public bool AtSelector => menu.AtSelector;
        public int TitleSelection => menu.SelectedIndex;
        FirstPlayGuide guide;
        int lastHintFrame = -1;
        bool ShowGuideButton => guide.Available || guide.TacticalAvailable;
        bool HideAdvice => guide.TacticalAvailable && !guide.TacticalEnabled;
        string GuideAction => guide.TacticalAvailable
            ? guide.TacticalEnabled ? "힌트 끄기" : "힌트 켜기"
            : guide.Enabled ? "안내 끄기" : "안내 켜기";
        public int GuideStep => guide.Step;
        public bool GuideWarning => guide.Warning;
        public Rect GuideBounds => Pixel(GuideBox);
        readonly CombatMotion motion = new CombatMotion();
        public CombatFrame MotionFrame => motion.Sample(Game.Revision, CombatTime);
        GameSettings settings;
        int reviewIndex = -1;
        PracticeBranch practice;
        bool practiceError;
        bool CanPractice => Reviewing && PracticeBranch.Eligible(menu, reviewIndex);
        bool Reviewing => reviewIndex >= 0;
        bool Paused => settings.IsOpen || Reviewing || confirmingExit;
        bool CanReview => Game.Result != Outcome.Active && Game.ReviewSteps.Count > 0;
        ReviewStep SelectedStep => Game.ReviewSteps[reviewIndex];
        float pausedAt, pausedDuration;
        bool lostFocus, releasePointer, ignoreClosingClicks;
        float CombatTime => (Paused ? pausedAt : Time.unscaledTime) - pausedDuration;
        Rect SettingsButton => AtStart || AtSelector ? SettingsPanel.TitleButton : SettingsPanel.BattleButton;
        Station station;
        TitleScreen title;
        CombatAudio sounds;
        float endTime;
        string record, firstRound;
        bool counterRejected;

        void Awake()
        {
            Init();
            guide = new FirstPlayGuide(menu);
            var artwork = new Artwork();
            station = new Station(artwork);
            title = new TitleScreen(artwork);
            sounds = new CombatAudio(gameObject);
            settings = new GameSettings(SettingsPanel.Read, SettingsPanel.Save);
            sounds.Configure(settings.Volume, settings.Muted);
            if (settings.HasSaved) SettingsPanel.ApplyDisplay(settings);
            useGUILayout = false;
        }

        void OnEnable() => sounds.Enable();
        void Update()
        {
            if (!Paused) sounds.Update(Game.Revision, CombatTime);
        }
        void OnDisable() => sounds.Disable();
        void OnDestroy()
        {
            title?.Release();
            Release();
        }
        void OnApplicationFocus(bool focused)
        {
            lostFocus = !focused;
            if (focused) return;
            held.Clear();
            releasePointer = true;
            if (!Paused) sounds.Clear();
        }
        public Vector2 ScreenPoint(float x, float y) => Point(x, y);

#if UNITY_EDITOR
        public bool InChallenge => Challenging;
        public bool ConfirmingExit => confirmingExit;
        public int ChallengeLosses => menu.Challenge.Losses;
        public int ChallengeLossesAt(int slot) => menu.Challenge.LossesAt(slot);
        public int? ChallengeRecord => challengeBest.Losses;
        public int? ExtendedRecord => extendedBest.Losses;
        public int ChallengeLength => menu.Challenge.Length;
        public bool SettingsOpen => settings.IsOpen;
        public bool Practicing => practice != null;
        public Outcome PracticeResult => practice?.State.Result ?? Outcome.Active;
        public Move PracticeSelection => practice?.Selected ?? Move.None;
        public int PracticeRound => practice?.State.Round ?? 0;
        public string PracticeMessage => Practicing ? PracticeFeedback() : "";
        public int PracticeDifferenceAt => practice?.Comparison.Ordinal ?? 0;
        public bool PracticeIdentical => practice?.Comparison.Kind == ComparisonKind.Identical;
        public int ReviewPosition => reviewIndex + 1;
        public string ReviewMessage => Reviewing ? ReviewPanel.Explain(Game, SelectedStep) : "";
        public Move ReviewLock => Reviewing ? SelectedStep.Before.BlockedOpener : Move.None;
        public void UseTemporaryProgress()
        {
            progress = new OperationProgress(_ => 0, _ => true);
            ratings = new OperationRatings(_ => 0, (key, grade) => true);
            challengeBest = new ChallengeBest(_ => 0, (key, value) => true);
            extendedBest = new ChallengeBest(_ => 0, (key, value) => true, ChallengeCourse.Extended);
            settings = new GameSettings(() => null, _ => true);
            sounds.Configure(settings.Volume, settings.Muted);
            lostFocus = false;
        }
        public string OperationLabel(int index) => TitleScreen.DisplayName(index, progress, ratings.Best(index));
        public string BestGrade(int index) => ratings.Best(index).ToString();
        public string LastGrade => ratings.LastGrade.ToString();
        public int LastRetries => ratings.LastRetries;
        public int LastCommands => ratings.LastCommands;
        public bool PreviewTransmission => Guidance.WillTransmit;
        public bool HintsHidden => HideAdvice;
        public string HintPhase => Guidance.PhaseText();
        public string HintText => Guidance.Hint();
        public string HintDetail(Move move) => Guidance.CardDetail(move);
#endif

        static int ReadProgress(string key)
        {
            try { return PlayerPrefs.GetInt(key, 0); }
            catch (System.Exception error)
            {
                Debug.LogWarning($"REORDER could not read {key} ({error.GetType().Name}).");
                return 0;
            }
        }

        static bool SaveProgress(string key, int value)
        {
            try
            {
                PlayerPrefs.SetInt(key, value);
                PlayerPrefs.Save();
                return true;
            }
            catch (System.Exception error)
            {
                Debug.LogWarning($"REORDER could not save {key} ({error.GetType().Name}).");
                return false;
            }
        }

        void Pick(Move move)
        {
            counterRejected = !Game.Pick(move) && move == Game.BlockedOpener;
        }

        void AfterSwitch(bool changed)
        {
            if (!changed) return;
            sounds.Clear();
            counterRejected = false;
        }

        void RequestMenu()
        {
            if (lostFocus || !menu.CanReturn) return;
            if (!menu.NeedsAbandonConfirmation) ChangeScreen(menu.ReturnToMenu());
            else
            {
                confirmingExit = true;
                PauseBattle();
            }
        }

        void CloseExit(bool abandon)
        {
            confirmingExit = false;
            ResumeBattle();
            if (abandon) ChangeScreen(menu.ConfirmAbandon());
        }

        void Confirm()
        {
            Move move = Game.Selected;
            float now = CombatTime;
            if (!motion.Confirm(Game, now)) return;
            guide.AfterConfirm();
            sounds.Confirm(move, Game, now);
            if (Game.Result == Outcome.Active) return;
            if (Challenging)
            {
                if (menu.RecordChallengeResult()) CurrentBest.Record(menu.Challenge.Losses);
            }
            else
            {
                progress.Record(Game);
                ratings.Record(Game);
            }
            endTime = now;
            int split = Guidance.FirstRoundLength;
            firstRound = split == 0 ? null : FormatMoves(Game.History.Take(split));
            record = FormatMoves(Game.History.Skip(split));
        }

        static string FormatMoves(IEnumerable<Move> moves) =>
            string.Join("   >   ", moves.Select(m => Titles[(int)m]));

        void ChangeScreen(bool changed)
        {
            if (!changed) return;
            if (AtSelector && progress == null)
            {
                progress = new OperationProgress(ReadProgress, key => SaveProgress(key, 1));
                ratings = new OperationRatings(ReadProgress, SaveProgress);
                challengeBest = new ChallengeBest(ReadProgress, SaveProgress);
                extendedBest = new ChallengeBest(ReadProgress, SaveProgress, ChallengeCourse.Extended);
            }
            ignoreClosingClicks = true;
            // Release any mouse press on the previous screen. Keep keyboard holds until key-up.
            GUIUtility.hotControl = GUIUtility.keyboardControl = 0;
            sounds.Clear();
            counterRejected = false;
            record = firstRound = null;
        }

        void PauseBattle()
        {
            GUIUtility.hotControl = GUIUtility.keyboardControl = 0;
            pausedAt = Time.unscaledTime;
            sounds.Pause();
        }

        void ResumeBattle()
        {
            // Do not deliver a second click to a control underneath a closed panel.
            ignoreClosingClicks = true;
            GUIUtility.hotControl = GUIUtility.keyboardControl = 0;
            pausedDuration += Time.unscaledTime - pausedAt;
            sounds.Resume();
        }

        void OpenReview()
        {
            if (lostFocus || Paused || !CanReview) return;
            reviewIndex = 0;
            practiceError = false;
            PauseBattle();
        }

        void CloseReview()
        {
            reviewIndex = -1;
            ResumeBattle();
        }

        void StepReview(int delta)
        {
            practiceError = false;
            reviewIndex = Mathf.Clamp(reviewIndex + delta, 0, Game.ReviewSteps.Count - 1);
        }

        void StartPractice()
        {
            if (!Reviewing || lostFocus || practice?.State.Result == Outcome.Active || !CanPractice) return;
            practice = PracticeBranch.Create(menu, reviewIndex);
            practiceError = practice == null;
            releasePointer = true;
        }

        void LeavePractice()
        {
            practice = null;
            releasePointer = true;
        }

        void PracticeKey(KeyCode key, int slot, bool enter)
        {
            if (key == KeyCode.Escape)
            {
                if (practice.Selected != Move.None) practice.Cancel();
                else LeavePractice();
            }
            else if (key == KeyCode.P) StartPractice();
            else if (enter) practice.Confirm();
            else if (slot >= 0 && slot < practice.Choices.Count) practice.Pick(slot);
        }

        void PracticeButtons()
        {
            if (Button(PracticePanel.Back, "복기로 돌아가기")) { LeavePractice(); return; }
            if (practice.State.Result != Outcome.Active)
            {
                if (Button(PracticePanel.Again, "같은 지점에서 다시")) StartPractice();
                return;
            }
            for (int i = 0; i < practice.Choices.Count; ++i)
            {
                if (practice.CanPick(i) && Button(PracticePanel.Card(i, practice.Choices.Count), Titles[(int)practice.Choices[i]]))
                {
                    practice.Pick(i);
                    return;
                }
            }
            if (practice.Selected == Move.None) return;
            if (Button(PracticePanel.Cancel, "선택 취소")) practice.Cancel();
            else if (Button(PracticePanel.Confirm, "연습 명령 확정")) practice.Confirm();
        }

        string PracticeFeedback()
        {
            if (practice.State.Result != Outcome.Active)
                return ReviewPanel.Explain(Game, practice.LastStep.Value);
            if (Game.SixthOperation)
            {
                string forecast = OverloadText.Forecast(practice.State.Overload, practice.Selected);
                if (forecast.Length != 0) return forecast;
            }
            int available = 0;
            for (int i = 0; i < practice.Choices.Count; i++)
                if (practice.CanPick(i)) available++;
            if (available == 1)
                return practice.Index == 0 && !practice.LastStep.HasValue
                    ? "가능한 명령이 하나입니다." : "가능한 명령이 하나입니다. 앞선 수를 바꿔 보세요.";
            if (practice.Selected != Move.None)
                return Titles[(int)practice.Selected] + " 선택   ·   확정하면 연습에서만 실행됩니다.";
            return practice.LastStep.HasValue ? ReviewPanel.Explain(Game, practice.LastStep.Value)
                : "명령을 선택하면 실행할 순서를 미리 볼 수 있습니다.";
        }

        void OpenSettings()
        {
            settings.Open();
            PauseBattle();
        }

        void CloseSettings(bool apply)
        {
            if (lostFocus) return;
            if (apply)
            {
                if (!settings.Apply()) return;
                sounds.Configure(settings.Volume, settings.Muted);
                SettingsPanel.ApplyDisplay(settings);
            }
            else settings.Cancel();
            ResumeBattle();
        }

        void ToggleGuide()
        {
            if (guide.Available) guide.Toggle();
            else if (guide.TacticalAvailable && !lostFocus && lastHintFrame != Time.frameCount)
            {
                // H and a button release can arrive during the same frame.
                lastHintFrame = Time.frameCount;
                guide.ToggleTactical();
            }
        }

        void Keyboard(Event e)
        {
            if (e.type == EventType.KeyUp) { held.Remove(e.keyCode); return; }
            if (e.type != EventType.KeyDown || e.alt || e.control || e.command || e.shift) return;
            KeyCode key = e.keyCode;
            int index = (int)key - (int)KeyCode.Alpha1;
            bool number = index >= 0 && index < (AtSelector ? OperationCatalog.RowCount : 3);
            bool enter = key == KeyCode.Return || key == KeyCode.KeypadEnter;
            if (!Paused && key != KeyCode.C && key != KeyCode.X && key != KeyCode.V && key != KeyCode.S && !number && !enter && key != KeyCode.UpArrow && key != KeyCode.DownArrow && key != KeyCode.M && key != KeyCode.H &&
                key != KeyCode.Escape && key != KeyCode.R && key != KeyCode.T && key != KeyCode.N && key != KeyCode.F) return;
            e.Use();
            if (lostFocus || !held.Add(key)) return;
            if (confirmingExit)
            {
                if (enter || key == KeyCode.Escape) CloseExit(enter);
            }
            else if (Reviewing)
            {
                if (practice != null) PracticeKey(key, index, enter);
                else if (key == KeyCode.P) StartPractice();
                else if (key == KeyCode.Escape) CloseReview();
                else if (key == KeyCode.LeftArrow) StepReview(-1);
                else if (key == KeyCode.RightArrow) StepReview(1);
            }
            else if (settings.IsOpen)
            {
                if (lostFocus) return;
                if (enter || key == KeyCode.Escape) CloseSettings(enter);
                else if (key == KeyCode.UpArrow) settings.Step(-1);
                else if (key == KeyCode.DownArrow) settings.Step(1);
                else if (key == KeyCode.LeftArrow) settings.Adjust(-1);
                else if (key == KeyCode.RightArrow) settings.Adjust(1);
            }
            else if (key == KeyCode.S) OpenSettings();
            else if (AtStart)
            {
                if (enter) ChangeScreen(menu.Start());
            }
            else if (AtSelector)
            {
                if (key == KeyCode.C) ChangeScreen(menu.StartChallenge());
                else if (key == KeyCode.X) ChangeScreen(menu.StartChallenge(ChallengeCourse.Extended));
                else if (number) menu.Select(index);
                else if (key == KeyCode.UpArrow) menu.Step(-1);
                else if (key == KeyCode.DownArrow) menu.Step(1);
                else if (key == KeyCode.Escape) ChangeScreen(menu.Back());
                else if (enter) ChangeScreen(menu.Launch());
            }
            else if (key == KeyCode.M) RequestMenu();
            else if (key == KeyCode.H) ToggleGuide();
            else if (key == KeyCode.T && menu.CanSwitchMode) AfterSwitch(Game.SwitchMode());
            else if (key == KeyCode.N && menu.CanSwitchOperation) AfterSwitch(Game.SwitchOperation());
            else if (Game.Result != Outcome.Active)
            {
                if (key == KeyCode.R) ChangeScreen(menu.Retry());
                else if (key == KeyCode.V) OpenReview();
                else if (key == KeyCode.F && !lostFocus) ChangeScreen(menu.Advance());
            }
            else if (number && index < Game.Choices.Count) Pick(Game.Choices[index]);
            else if (key == KeyCode.Escape) { Game.Cancel(); counterRejected = false; }
            else if (enter) Confirm();
        }

        Rect Card(int index)
        {
            float width = 978f / Game.Choices.Count;
            return new Rect(356 + width * index, 882, width - 14, 156);
        }

        // Native controls own capture/release. Paint the faces in the Repaint pass only.
        static bool Button(Rect rect, string name)
        {
            GUI.SetNextControlName(name);
            return GUI.Button(Pixel(rect), GUIContent.none, GUIStyle.none);
        }

        void Controls(Event e)
        {
            if (releasePointer)
            {
                GUIUtility.hotControl = GUIUtility.keyboardControl = 0;
                releasePointer = false;
            }
            if (e.isKey) { Keyboard(e); return; }
            if (lostFocus) return;
            if (confirmingExit)
            {
                if (e.type == EventType.MouseDown && e.clickCount > 1) { e.Use(); return; }
                if (Button(ChallengePanel.Continue, "계속하기")) CloseExit(false);
                else if (Button(ChallengePanel.Exit, "도전 종료")) CloseExit(true);
                return;
            }
            if (ignoreClosingClicks && e.type == EventType.MouseDown)
            {
                if (e.clickCount > 1) { e.Use(); return; }
                ignoreClosingClicks = false;
            }
            if (Reviewing)
            {
                if (lostFocus) return;
                if (e.type == EventType.MouseDown && e.clickCount > 1) { e.Use(); return; }
                if (practice != null) PracticeButtons();
                else if (CanPractice && Button(ReviewPanel.Practice, "여기서 연습")) StartPractice();
                else if (Button(ReviewPanel.Close, "결과로 돌아가기")) CloseReview();
                else if (Button(ReviewPanel.Previous, "이전 명령")) StepReview(-1);
                else if (Button(ReviewPanel.Next, "다음 명령")) StepReview(1);
                return;
            }
            if (settings.IsOpen)
            {
                if (!lostFocus)
                {
                    bool? apply = SettingsPanel.Controls(settings);
                    if (apply.HasValue) CloseSettings(apply.Value);
                }
                return;
            }
            if (Button(SettingsButton, "설정")) { OpenSettings(); return; }
            if (AtStart || AtSelector)
            {
                if (e.type == EventType.MouseDown && e.clickCount > 1) { e.Use(); return; }
                if (AtStart)
                {
                    if (Button(TitleScreen.StartBox, "시작")) ChangeScreen(menu.Start());
                    return;
                }
                if (Button(ChallengePanel.Start, "연속 도전")) { ChangeScreen(menu.StartChallenge()); return; }
                if (Button(ChallengePanel.ExtendedStart, "연속 도전 01~06")) { ChangeScreen(menu.StartChallenge(ChallengeCourse.Extended)); return; }
                if (Button(TitleScreen.BackBox, "뒤로")) { ChangeScreen(menu.Back()); return; }
                for (int i = 0; i < OperationCatalog.RowCount; ++i)
                {
                    if (!Button(TitleScreen.Row(i), OperationCatalog.At(i).Name)) continue;
                    menu.Select(i);
                    ChangeScreen(menu.Launch());
                    return;
                }
                return;
            }
            if (menu.CanReturn && Button(MenuBox, Game.Training ? "훈련 종료" : "메뉴"))
            {
                RequestMenu();
                return;
            }
            if (menu.CanSwitchOperation)
            {
                if (e.type == EventType.MouseDown && e.clickCount > 1 && Pixel(OperationBox).Contains(e.mousePosition))
                    e.Use();
                if (Button(OperationBox, Game.SecondOperation ? "첫 작전 복귀" : "두 번째 작전 시작"))
                {
                    AfterSwitch(Game.SwitchOperation());
                    return;
                }
            }
            if (menu.CanSwitchMode)
            {
                if (e.type == EventType.MouseDown && e.clickCount > 1 && Pixel(ModeBox).Contains(e.mousePosition))
                    e.Use();
                if (Button(ModeBox, Game.Training ? "일반 작전 복귀" : "적응 훈련 시작"))
                {
                    AfterSwitch(Game.SwitchMode());
                    return;
                }
            }
            if (Game.Result != Outcome.Active)
            {
                if (e.type == EventType.MouseDown && e.clickCount > 1) e.Use();
                if (CanReview && Button(ReviewPanel.Open, "복기"))
                {
                    OpenReview();
                    return;
                }
                if (menu.CanAdvance && Button(NextButton, "다음 작전") && !lostFocus)
                {
                    ChangeScreen(menu.Advance());
                    return;
                }
                if (menu.CanRetry && Button(RetryButton, "재도전")) ChangeScreen(menu.Retry());
                return;
            }
            if (ShowGuideButton)
            {
                if (e.type == EventType.MouseDown && e.clickCount > 1 && GuideBounds.Contains(e.mousePosition))
                {
                    e.Use();
                    return;
                }
                if (Button(GuideBox, GuideAction))
                {
                    ToggleGuide();
                    return;
                }
            }
            for (int i = 0; i < Game.Choices.Count; ++i)
            {
                Move move = Game.Choices[i];
                if (Button(Card(i), Titles[(int)move])) Pick(move);
            }
            if (Game.Selected == Move.None) return;
            if (Button(CancelBox, "취소")) Game.Cancel();
            if (Button(ConfirmBox, "명령 확정")) Confirm();
        }

        void OnGUI()
        {
            Layout(Screen.width, Screen.height);
            Controls(Event.current);
            if (Event.current.type != EventType.Repaint) return;
            var previous = GUI.color;
            GUI.color = Night;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
            if (AtStart || AtSelector) title.Paint(AtStart, TitleSelection, progress, ratings);
            else PaintBattle();
            if (AtSelector) ChallengePanel.Selector(challengeBest.Losses, extendedBest.Losses);
            SettingsPanel.PaintButton(SettingsButton);
            if (practice != null) PracticePanel.Paint(practice, Game, Titles, PracticeFeedback());
            else if (Reviewing) ReviewPanel.Paint(Game, reviewIndex, Titles, CanPractice, practiceError);
            if (confirmingExit) ChallengePanel.ConfirmExit(ChallengeStatus);
            if (settings.IsOpen) SettingsPanel.Paint(settings, !AtStart && !AtSelector);
        }

        void PaintBattle()
        {
            Header();
            float aperture = 0;
            if (Game.Result != Outcome.Active)
            {
                float t = Mathf.Clamp01((CombatTime - endTime) / .48f);
                aperture = (1 - Mathf.Pow(1 - t, 3)) * (Game.Result == Outcome.Win ? 1 : -1);
            }
            station.Paint(Game, aperture, MotionFrame);
            Box(0, 810, 1920, 3, Rule);
            if (Game.Result == Outcome.Active) Commands();
            else Result();
        }

        void Header()
        {
            if (menu.CanReturn)
            {
                Slab(MenuBox, Hover(MenuBox) ? Highlight : Panel, Hover(MenuBox) ? Mint : Rule);
                Label(Game.Training ? "훈련 종료   [ M ]" : "메뉴   [ M ]", MenuBox, 26, Mint, Center);
            }
            else
            {
                for (int i = 0; i < 3; i++) Line(63 + 15*i, 65, 77 + 15*i, 30, 9, Mint);
                Label("RE:ORDER", new Rect(126, 15, 222, 66), 41, Paper);
            }
            Box(357, 28, 2, 41, Rule);
            var operation = OperationCatalog.ForMission(Game);
            Label(Game.Training ? operation.Name : "OP. " + operation.NumberText,
                new Rect(386, 20, 136, 56), 26, Mint);
            if (Game.SecondOperation || Game.ThirdOperation || Game.FourthOperation || Game.FifthOperation || Game.SixthOperation)
            {
                bool first = Guidance.FirstRoundLength == 0;
                Label(operation.Name,
                    new Rect(530, 15, 186, 65), 31, Paper);
                Color phase = first ? Danger : Mint;
                var round = new Rect(709, 23, 156, 49);
                Slab(round, first ? Alarm : Highlight, phase, 8);
                Label(first ? "1라운드" : "2라운드", round, 24, phase, Center);
                Label(Guidance.PhaseText(), ModeBox, 25, Paper, Center);
            }
            else if (Challenging)
                Label(operation.Name, new Rect(530, 15, 315, 65), 31, Paper);
            else if (menu.CanSwitchOperation)
                Label("폐쇄 전에 생존자를 구조하세요", new Rect(530, 15, 392, 65), 25, Paper);
            else
                Label("격리문이 닫히기 전에 생존자를 구조하세요", new Rect(530, 16, 650, 64), 29, Paper);
            if (Challenging)
                Label(ChallengeStatus, new Rect(872, 15, 330, 65), 24, Mint, Center);
            else if (menu.CanSwitchOperation)
            {
                Slab(OperationBox, Hover(OperationBox) ? Highlight : Panel, Mint);
                Label(Game.SecondOperation ? FirstOperationToggle : SecondOperationToggle, OperationBox, 25, Mint, Center);
            }
            else if (Game.SecondOperation)
                Label("종료 후 전환", OperationBox, 22, Muted, Center);
            if (menu.CanSwitchMode)
            {
                Slab(ModeBox, Hover(ModeBox) ? Highlight : Panel, Hover(ModeBox) ? Mint : Rule);
                Label(Game.Training ? "일반 복귀   [ T ]" : TrainingToggle, ModeBox, 26, Mint, Center);
            }
            else if (Game.Training)
                Label("작전 종료 후 모드 전환", ModeBox, 22, Muted, Center);
            if (CanReview)
            {
                var box = ReviewPanel.Open;
                Slab(box, Hover(box) ? Highlight : Panel, Mint);
                Label("복기  [ V ]", box, 25, Mint, Center);
            }
            else
            {
                Label("조작권", new Rect(1546, 20, 86, 56), 23, Muted);
                Color tint = Game.Charge == 1 ? Mint : Muted;
                Label(Game.Charge == 1 ? "1 / 1" : "0 / 1", new Rect(1628, 18, 74, 60), 26, tint, Right);
            }

            for (int i = 0; i < 4; i++)
            {
                var actor = Game.DisplayOrder[i];
                bool turn = actor == Game.Current;
                bool monitoring = actor == Actor.Warden && Guidance.Monitoring;
                bool hazard = actor == Actor.Warden && !monitoring && Game.Result != Outcome.Win;
                bool observing = actor == Actor.Warden && Game.Overload == OverloadPhase.Offline && Game.Selected == Move.Observe;
                bool moved = actor == Game.Target || observing;
                Color accent = Accent(actor);
                int x = 62 + 459 * i;
                Slab(new Rect(x, 97, 416, 87), turn ? Highlight : hazard ? Alarm : Panel,
                    turn || moved || hazard ? accent : Rule);
                Box(x, 98, 6, 64, accent);
                Label("0" + (i + 1), new Rect(x + 26, 97, 65, 87), 31, accent);
                Box(x + 91, 118, 2, 45, Rule);
                Label(Name(actor), new Rect(x + 111, 97, 133, 87), 31, Paper);
                string hint = "";
                if (monitoring) hint = Guidance.WillTransmit ? "통신 예정" : "감시 중";
                else if (observing) hint = "복구   3 → 4";
                else if (moved) hint = hazard ? "폐쇄   3 → 4" : Game.ThirdOperation || Game.FifthOperation || Game.SixthOperation ? "2 ← 4" : "3 ← 4";
                else if (turn) hint = "현재 차례";
                else if (hazard) hint = Game.Result == Outcome.Loss ? "▲  폐쇄" : "▲  폐쇄 예정";
                else if (actor == Actor.Warden) hint = "폐쇄 취소";
                bool resisting = hazard && Game.Result == Outcome.Active && Game.BlockedOpener != Move.None;
                if (resisting) Label(Guidance.CounterLabel, new Rect(x + 228, 138, 165, 39), 22, Danger, Right);
                Label(hint, new Rect(x + 228, 97, 165, resisting ? 48 : 87), moved ? 25 : 22,
                    Game.Result == Outcome.Win || monitoring ? Mint : accent, Right);
                if (i == 3) continue;
                Line(x + 431, 131, x + 441, 141, 4, Muted);
                Line(x + 441, 141, x + 431, 151, 4, Muted);
            }
        }

        BattleGuidance Guidance => new BattleGuidance(Game, HideAdvice, counterRejected);

        static bool Hover(Rect rect) => Pixel(rect).Contains(Event.current.mousePosition);

        void TrainingHistory()
        {
            string samples = Game.SampleCount == 0 ? "최근 3판" : $"예시 {Game.SampleCount}판 포함";
            Label(samples, new Rect(356, 822, 160, 49), 22, Muted);
            for (int i = 0; i < Game.RecentOpeners.Count; ++i)
            {
                Move move = Game.RecentOpeners[i];
                int x = 519 + 112 * i;
                var chip = new Rect(x, 826, 89, 41);
                Color ink = move == Move.Delay ? Danger : Paper;
                Slab(chip, move == Move.Delay ? Alarm : Panel, Rule, 6);
                Label(move == Move.Delay ? "지연" : move == Move.Bypass ? "우회" : "넘김", chip, 22, ink, Center);
                if (i < 2) Label("›", new Rect(x + 89, 821, 23, 49), 26, Muted, Center);
            }
        }

        void CommandHint()
        {
            if (ShowGuideButton)
            {
                bool hover = Hover(GuideBox);
                Slab(GuideBox, hover ? Highlight : Panel, hover ? Mint : Rule, 9);
                Label(GuideAction + "   [ H ]", GuideBox, 22, Mint, Center);
                if (guide.Available && guide.Enabled)
                {
                    Color tint = guide.Warning ? Danger : Mint;
                    var badge = new Rect(356, 822, 170, 48);
                    Slab(badge, guide.Warning ? Alarm : Highlight, tint, 8);
                    Label(GuideSteps[guide.Step], badge, 22, tint, Center);
                    Label(guide.Text, new Rect(546, 822, 1050, 49), 24, guide.Warning ? Danger : Paper);
                    return;
                }
            }

            bool trainingStart = Game.Training && Game.Current == Actor.Lucid;
            if (trainingStart) TrainingHistory();
            int left = trainingStart ? 870 : 356;
            int right = ShowGuideButton ? 1596 : 1856;
            Label(Guidance.Hint(), new Rect(left, 822, right - left, 49), 24,
                Guidance.Risk ? Danger : Game.Selected != Move.None ? Mint : (Guidance.Locked && !Game.ShieldUp) || counterRejected ? Danger : Paper);
        }

        void Commands()
        {
            Color accent = Accent(Game.Current);
            Box(63, 852, 6, 157, accent);
            Label("YOUR TURN", new Rect(95, 848, 235, 40), 22, accent);
            Label(Name(Game.Current), new Rect(91, 885, 249, 79), 52, Paper);
            Label(Roles[(int)Game.Current], new Rect(95, 967, 248, 48), 24, Muted);
            CommandHint();

            for (int i = 0; i < Game.Choices.Count; i++)
            {
                var move = Game.Choices[i];
                int id = (int)move;
                var r = Card(i);
                bool resisted = move == Game.BlockedOpener;
                bool selected = Game.Selected == move, locked = resisted || (move == Move.Suppress && Guidance.Locked);
                Color tint = locked ? Muted : selected ? Mint : Paper;
                Slab(r, selected ? Highlight : Panel, selected ? Mint : Hover(r) && !locked ? Muted : Rule);
                var badge = new Rect(r.x + 22, r.y + 19, 38, 36);
                Slab(badge, tint, tint, 4);
                Label(resisted ? "×" : (i + 1).ToString(), badge, 24, Night, Center);
                Label(locked ? "잠김" : Costs[id], new Rect(r.x + 78, r.y + 15, r.width - 101, 42),
                    21, locked ? Danger : selected ? Mint : Muted, Right);
                Label(Titles[id], new Rect(r.x + 19, r.y + 53, r.width - 35, 52), 32, tint);
                Label(Guidance.CardDetail(move), new Rect(r.x + 22, r.y + 103, r.width - 32, 41), 22, Muted);
            }
            CommandFace(CancelBox, "취소", "ESC", false);
            CommandFace(ConfirmBox, "명령 확정", "ENTER", true);
        }

        void CommandFace(Rect r, string title, string key, bool primary)
        {
            bool on = Game.Selected != Move.None;
            Color fill = !on ? Panel : primary ? Mint : Highlight;
            Color ink = !on ? Muted : primary ? Night : Paper;
            Slab(r, on && Hover(r) ? Color.Lerp(fill, Paper, .18f) : fill, on ? Mint : Rule);
            Label(title, new Rect(r.x, r.y + 32, r.width, 57), 31, ink, Center);
            Label(key, new Rect(r.x, r.y + 91, r.width, 36), 22, ink, Center);
        }

        void Result()
        {
            bool win = Game.Result == Outcome.Win;
            Color tint = win ? Mint : Danger;
            string why = Guidance.ResultText();
            Box(63, 853, 6, 174, tint);
            bool finished = menu.Challenge.Finished;
            Label(finished ? "연속 완주" : win ? "구조 성공" : "구조 실패", new Rect(95, 844, 350, 93), 56, tint);
            if (Game.Training)
            {
                string next = Game.DelayResisted ? "다음 판   ·   지연 잠김" : "다음 판   ·   지연 가능";
                Label(next, new Rect(102, 951, 335, 52), 23, Game.DelayResisted ? Danger : Muted);
            }
            else
            {
                if (win && (!Challenging || finished))
                {
                    var badge = new Rect(369, 856, 68, 68);
                    Slab(badge, Mint, Mint);
                    Grade grade = finished ? ChallengeRun.GradeFor(menu.Challenge.Losses) : ratings.LastGrade;
                    Label(grade.ToString(), badge, 46, Night, Center);
                }
                string stats = Challenging
                    ? $"누적 실패 {ChallengePanel.Count(menu.Challenge.Losses)}회"
                    : $"재도전 {ratings.LastRetries}회   ·   명령 {ratings.LastCommands}개";
                if (finished) stats = $"총 재도전 {ChallengePanel.Count(menu.Challenge.Losses)}회";
                Label(stats,
                    new Rect(100, 951, 340, 52), 24, Muted);
            }
            if (finished)
            {
                ChallengePanel.Summary(menu.Challenge, CurrentBest.Losses);
            }
            else if (!Challenging && win && (Game.ThirdOperation || Game.FourthOperation || Game.FifthOperation || Game.SixthOperation))
            {
                Label(why, new Rect(453, 822, 925, 62), 31, Paper);
                Label("작전별 최고", new Rect(453, 883, 165, 48), 24, Mint);
                int last = menu.SelectedIndex;
                int spacing = Game.SixthOperation ? 120 : 142;
                for (int i = 0; i <= last; i++)
                {
                    var operation = OperationCatalog.At(i);
                    int slot = operation.RecordSlot;
                    if (slot < 0) continue;
                    Label($"{operation.NumberText}  {BestMark(i)}", new Rect(640 + slot * spacing, 883, spacing - 4, 48), 24, Mint);
                }
            }
            else Label(why, new Rect(453, 859, 925, 84), 31, Paper);
            if (firstRound == null) Label(record, new Rect(453, 951, 925, 54), 24, Muted);
            else
            {
                Label((finished ? "1라운드     " : "01     ") + firstRound, new Rect(453, 943, 925, 41), 23, Muted);
                Label((finished ? "2라운드     " : "02     ") + record, new Rect(453, 987, 925, 41), 23, Paper);
            }
            if (menu.CanAdvance)
            {
                Slab(NextButton, Hover(NextButton) ? Paper : Mint, Mint);
                Label($"다음 작전 {OperationCatalog.ForMission(Game).Number + 1:00}    [ F ]",
                    NextButton, 30, Night, Center);
            }
            if (!menu.CanRetry) return;
            Rect retry = RetryButton;
            if (menu.CanAdvance)
            {
                Slab(retry, Hover(retry) ? Highlight : Panel, Mint);
                Label("재도전     [ R ]", retry, 29, Mint, Center);
            }
            else
            {
                Slab(retry, Hover(retry) ? Paper : Mint, Mint);
                Label(finished ? "다시 도전   [ R ]" : "재도전     [ R ]", retry, 32, Night, Center);
            }
        }

        string BestMark(int index)
        {
            Grade best = ratings.Best(index);
            if (best != Grade.None) return best.ToString();
            return progress.IsComplete(index) ? "완료" : "—";
        }
    }
}
