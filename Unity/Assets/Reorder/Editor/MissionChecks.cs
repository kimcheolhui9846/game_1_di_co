using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Reorder.Editor
{
    // Play-mode smoke test. Send real IMGUI events to the Game view without OS-level input.
    public static class MissionChecks
    {
        [MenuItem("REORDER/Check first operation")]
        public static void Run() => Start(Exercise);

        [MenuItem("REORDER/Check second operation")]
        public static void RunSecond() => Start(ExerciseSecond);

        [MenuItem("REORDER/Check title menu")]
        public static void RunMenu() => Start(ExerciseMenu);

        [MenuItem("REORDER/Check first play guide")]
        public static void RunGuide() => Start(ExerciseGuide);

        [MenuItem("REORDER/Check third operation")]
        public static void RunThird() => Start(ExerciseThird);

        [MenuItem("REORDER/Check review practice")]
        public static void RunPractice() => Start(ExercisePractice);

        [MenuItem("REORDER/Check challenge run")]
        public static void RunChallenge() => Start(ExerciseChallenge);

        [MenuItem("REORDER/Check sixth operation")]
        public static void RunSixth() => Start(ExerciseSixth);

        [MenuItem("REORDER/Check fifth operation")]
        public static void RunFifth() => Start(ExerciseFifth);

        [MenuItem("REORDER/Check fourth operation")]
        public static void RunFourth() => Start(ExerciseFourth);

        [MenuItem("REORDER/Check game settings")]
        public static void RunSettings() => Start(ExerciseSettings);

        [MenuItem("REORDER/Check operation ratings")]
        public static void RunRatings() => Start(ExerciseRatings);

        [MenuItem("REORDER/Check operation flow")]
        public static void RunContinuation() => Start(ExerciseContinuation);

        [MenuItem("REORDER/Check tactical hints")]
        public static void RunHints() => Start(ExerciseHints);

        [MenuItem("REORDER/Check battle review")]
        public static void RunReview() => Start(ExerciseReview);

        static void Start(Func<MissionView, IEnumerator> exercise)
        {
            var view = UnityEngine.Object.FindAnyObjectByType<MissionView>();
            if (!EditorApplication.isPlaying || view == null || !view.AtStart || view.Game.Revision != 0)
                throw new InvalidOperationException("Start a fresh FirstOperation Play session first.");

            // Never read or mark the player's real operations during automated wins.
            view.UseTemporaryProgress();
            var steps = exercise(view);
            double next = EditorApplication.timeSinceStartup;
            void Tick()
            {
                if (EditorApplication.timeSinceStartup < next) return;
                EditorApplication.update -= Tick;
                if (!EditorApplication.isPlaying || view == null || !steps.MoveNext()) return;
                next = EditorApplication.timeSinceStartup + .1;
                EditorApplication.update += Tick;
                EditorApplication.QueuePlayerLoopUpdate();
            }
            EditorApplication.update += Tick;
        }

        static void Check(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException("REORDER check failed: " + step);
        }

        static void Send(KeyCode key, EventType type) =>
            EditorGUIUtility.QueueGameViewInputEvent(new Event { type = type, keyCode = key });

        static void Key(KeyCode key)
        {
            Send(key, EventType.KeyDown);
            Send(key, EventType.KeyUp);
        }

        static void Pointer(MissionView view, EventType type, float x, float y, int count = 1) =>
            EditorGUIUtility.QueueGameViewInputEvent(new Event {
                type = type, button = 0, clickCount = count, mousePosition = view.ScreenPoint(x, y)
            });

        static void Click(MissionView view, float x, float y, int count = 1)
        {
            Pointer(view, EventType.MouseDown, x, y, count);
            Pointer(view, EventType.MouseUp, x, y, count);
        }

        static IEnumerator ExercisePractice(MissionView view)
        {
            const KeyCode one = KeyCode.Alpha1, two = KeyCode.Alpha2, pass = KeyCode.Alpha3;
            const KeyCode back = KeyCode.Escape, enter = KeyCode.Return, trial = KeyCode.P;
            var game = view.Game;
            void Play(params KeyCode[] moves)
            {
                foreach (var key in moves) { Key(key); Key(enter); }
            }
            void Last()
            {
                Key(KeyCode.V);
                for (int i = 0; i < 5; ++i) Key(KeyCode.RightArrow);
            }
            yield return null;
            Key(enter); Key(enter); Play(one, one, two); Last();
            yield return null;
            int revision = game.Revision;
            var frozen = view.MotionFrame;
            string message = view.ReviewMessage;
            Check(game.Result == Outcome.Loss && view.ReviewPosition == 3, "first loss at final command");
            Key(trial); Key(enter); Key(one); Key(trial);
            foreach (KeyCode key in new[] { KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.S, KeyCode.M,
                KeyCode.T, KeyCode.N, KeyCode.H, KeyCode.V, KeyCode.R, KeyCode.F, KeyCode.C, KeyCode.Space })
                Key(key);
            yield return null;
            Check(view.Practicing && view.PracticeSelection == Move.Suppress && view.ReviewPosition == 3 &&
                !view.SettingsOpen && !view.AtSelector, "practice owns keys and selection");
            Pointer(view, EventType.MouseDown, 730, 864);
            yield return null;
            view.SendMessage("OnApplicationFocus", false);
            Key(enter); Key(back);
            yield return null;
            view.SendMessage("OnApplicationFocus", true);
            Pointer(view, EventType.MouseUp, 730, 864);
            yield return null;
            Check(view.PracticeSelection == Move.Suppress && view.PracticeResult == Outcome.Active,
                "focus clears held pointer and preserves preview");
            Send(back, EventType.KeyDown); Send(back, EventType.KeyDown); Send(back, EventType.KeyUp);
            yield return null;
            Check(view.Practicing && view.PracticeSelection == Move.None, "held escape only cancels once");
            Click(view, 500, 635); Click(view, 735, 860); Click(view, 735, 860, 2);
            yield return null;
            Check(view.PracticeResult == Outcome.Win && view.PracticeMessage.Contains("제압") &&
                view.BestGrade(0) == "None" && game.Revision == revision, "scratch win only, double click ignored");
            Check(view.PracticeDifferenceAt == 3 && !view.PracticeIdentical, "changed the third command by click");
            Click(view, 520, 855); Play(two);
            yield return null;
            Check(view.PracticeResult == Outcome.Loss && game.Revision == revision, "repeat from same anchor");
            Check(view.PracticeIdentical && view.PracticeDifferenceAt == 0, "same commands clear previous difference");
            Key(trial);
            yield return null;
            Check(!view.PracticeIdentical && view.PracticeDifferenceAt == 0, "retry clears comparison");
            Key(one); Key(KeyCode.KeypadEnter);
            yield return null;
            Check(view.PracticeResult == Outcome.Win && view.MotionFrame.Phase == frozen.Phase &&
                !view.GetComponent<AudioSource>().isPlaying, "silent repeat with frozen original");
            Click(view, 1400, 859); Click(view, 1400, 859, 2);
            yield return null;
            Check(!view.Practicing && view.ReviewPosition == 3 && view.ReviewMessage == message &&
                game.Result == Outcome.Loss && game.Revision == revision, "same review restored");
            Key(KeyCode.LeftArrow); Key(KeyCode.LeftArrow); Click(view, 1005, 860); Key(two);
            yield return null;
            Check(view.PracticeSelection == Move.Bypass && view.ReviewPosition == 1, "practice from first step");
            Key(back); Play(one, one, one);
            yield return null;
            Check(view.PracticeResult == Outcome.Win && view.PracticeDifferenceAt == 3 &&
                view.ReviewPosition == 1 && game.Revision == revision, "cancelled preview is not the first change");
            Key(trial); Play(pass, one);
            yield return null;
            Check(view.PracticeResult == Outcome.Loss && view.PracticeDifferenceAt == 1 &&
                game.Result == Outcome.Loss && game.Revision == revision, "earlier closure after a changed opening");
            Key(back);
            yield return null;
            Check(!view.Practicing && view.ReviewPosition == 1 && view.PracticeDifferenceAt == 0,
                "escape restores the selected review without comparison");
            Key(back); Key(KeyCode.R); Play(one, one, one); Last(); Key(trial);
            yield return null;
            Check(!view.Practicing && view.LastGrade == "A" && view.LastRetries == 1 &&
                view.BestGrade(0) == "A", "one actual failure and no practice on wins");
            Key(back); Key(KeyCode.M); Key(pass); Key(enter); Play(pass, one); Last(); Key(trial);
            yield return null;
            Check(game.Training && !view.Practicing && view.ReviewPosition == 2, "no practice in training");
            Key(back); Key(KeyCode.M); Key(KeyCode.C); Play(pass, one); Last(); Key(trial); Click(view, 1005, 860);
            yield return null;
            Check(view.InChallenge && view.ChallengeLosses == 1 && !view.Practicing, "challenge denied");
            Key(back); Key(KeyCode.M); Key(enter); Key(KeyCode.Alpha6); Key(enter);
            Play(one, one, two, two, two, one); Last(); Key(KeyCode.LeftArrow); Key(KeyCode.LeftArrow); Key(trial);
            yield return null;
            Check(view.Practicing && view.PracticeRound == 2 && view.ReviewPosition == 4, "OP05 rollover");
            Key(one);
            yield return null;
            Check(view.PracticeSelection == Move.None, "locked opener remains blocked");
            Play(two, one);
            yield return null;
            Check(view.PracticeResult == Outcome.Win && view.BestGrade(5) == "None" &&
                view.PracticeDifferenceAt == 5, "first change after the round two opener");
            Key(back); Key(KeyCode.LeftArrow); Key(trial);
            yield return null;
            Check(view.PracticeMessage.Contains("하나") && view.PracticeRound == 1, "forced action guidance");
            Key(back); Key(back);
            yield return null;
            Check(!view.Practicing && view.ReviewPosition == 0 && game.Result == Outcome.Loss, "original result");
            Debug.Log("PASS REORDER practice: prefix, focus, locks, input guards, outcomes, unscored retry and exit.");
        }

        static IEnumerator ExerciseReview(MissionView view)
        {
            const KeyCode one = KeyCode.Alpha1, two = KeyCode.Alpha2, pass = KeyCode.Alpha3;
            const KeyCode right = KeyCode.RightArrow, left = KeyCode.LeftArrow;
            var game = view.Game;
            void Play(params KeyCode[] moves)
            {
                foreach (var key in moves) { Key(key); Key(KeyCode.Return); }
            }
            void At(int step, string text)
            {
                Check(view.ReviewPosition == step && view.ReviewMessage.Contains(text), "review " + step + " " + text);
            }
            yield return null;
            Key(KeyCode.V); Key(KeyCode.Return); Key(KeyCode.V); Key(KeyCode.Return); Key(KeyCode.V);
            yield return null;
            Check(view.ReviewPosition == 0 && game.Revision == 0, "empty review unavailable");
            Play(pass, one); Key(KeyCode.S); Key(KeyCode.V);
            yield return null;
            Check(view.SettingsOpen && view.ReviewPosition == 0, "settings own input");
            Key(KeyCode.Escape);
            Pointer(view, EventType.MouseDown, 1620, 48); Pointer(view, EventType.MouseUp, 10, 10);
            yield return null;
            Check(view.ReviewPosition == 0 && view.LastCommands == 2, "drag out");
            Click(view, 1620, 48); Key(left);
            yield return null;
            At(1, "차례");
            int revision = game.Revision;
            Send(right, EventType.KeyDown); Send(right, EventType.KeyDown);
            Key(KeyCode.R); Key(KeyCode.F); Key(KeyCode.S); Key(KeyCode.M); Key(KeyCode.N); Key(KeyCode.T);
            Key(KeyCode.H); Key(KeyCode.Return); Click(view, 1740, 950);
            yield return null;
            At(2, "폐쇄");
            Check(game.Revision == revision && !view.SettingsOpen && !view.AtSelector, "review consumes input");
            Send(right, EventType.KeyUp); Click(view, 750, 865);
            yield return null;
            At(2, "폐쇄");
            Click(view, 440, 865); Click(view, 440, 865, 2);
            yield return null;
            At(1, "차례");
            Click(view, 1400, 865); Click(view, 1400, 865, 2);
            yield return null;
            Check(view.ReviewPosition == 0 && game.Result == Outcome.Loss && game.Revision == revision, "safe close");
            Key(KeyCode.R); Play(one, one, one); Key(KeyCode.V);
            yield return null;
            At(1, "워든");
            var frozen = view.MotionFrame;
            var audio = view.GetComponent<AudioSource>();
            Check(frozen.Active && !audio.isPlaying && view.LastGrade == "A" && view.LastRetries == 1, "paused win");
            Key(right); Key(right); Key(right);
            yield return null;
            At(3, "제압");
            view.SendMessage("OnApplicationFocus", false);
            Key(left); Key(KeyCode.Escape); Click(view, 1400, 865);
            yield return null;
            view.SendMessage("OnApplicationFocus", true);
            At(3, "제압");
            Check(view.MotionFrame.Phase == frozen.Phase && !audio.isPlaying, "same step and clock after focus");
            Key(KeyCode.Escape);
            yield return null;
            Check(view.ReviewPosition == 0 && view.MotionFrame.Phase > frozen.Phase &&
                view.LastGrade == "A" && view.BestGrade(0) == "A", "restore result and clock");
            Key(KeyCode.V); Key(KeyCode.F);
            yield return null;
            At(1, "워든");
            Key(KeyCode.Escape); Key(KeyCode.F); Play(one, two, two, two, one, one);
            Key(KeyCode.V); Key(right); Key(right);
            yield return null;
            At(3, "방어막 해제");
            Key(KeyCode.Escape); Key(KeyCode.F); Play(two, two, one, one, two, one);
            Key(KeyCode.V); Send(right, EventType.KeyDown); Send(right, EventType.KeyDown);
            yield return null;
            Check(view.ReviewPosition == 2, "held arrow moves only once");
            Send(right, EventType.KeyUp); Click(view, 750, 865);
            yield return null;
            At(3, "약점 포착");
            Key(KeyCode.Escape); Key(KeyCode.F); Key(KeyCode.H); Play(pass, one, two, two, one);
            Key(KeyCode.V); Key(right);
            yield return null;
            At(2, "통신 시작");
            Check(view.LastCommands == 5 && view.BestGrade(4) == "S", "no extra transmission step");
            Key(KeyCode.Escape); Key(KeyCode.R);
            yield return null;
            Check(view.HintsHidden && view.ReviewPosition == 0, "retry keeps hint choice");
            Key(KeyCode.M); Key(pass); Key(KeyCode.Return); Play(pass, one); Key(KeyCode.V);
            yield return null;
            At(1, "차례");
            var samples = game.RecentOpeners;
            Check(game.Training && !game.DelayResisted && view.ReviewLock == Move.Delay, "previous training lock");
            Key(right); Key(left); Key(KeyCode.Escape); Key(KeyCode.V); Key(KeyCode.Escape);
            yield return null;
            Check(game.RecentOpeners == samples && view.ReviewPosition == 0 && view.BestGrade(4) == "S",
                "no training or progress mutation");
            Debug.Log("PASS REORDER review: orders, outcomes, pause, input, all operations and training.");
        }

        static IEnumerator ExerciseHints(MissionView view)
        {
            const KeyCode one = KeyCode.Alpha1, two = KeyCode.Alpha2, pass = KeyCode.Alpha3;
            var game = view.Game;
            void Play(params KeyCode[] moves)
            {
                foreach (var move in moves) { Key(move); Key(KeyCode.Return); }
            }
            void Phase(string expected)
            {
                Check(view.HintsHidden && view.HintPhase == expected && view.HintText == "명령을 선택하세요.",
                    "neutral phase " + expected);
            }
            yield return null;
            Key(KeyCode.Return); Key(KeyCode.Return); Play(one, one, one); Key(KeyCode.F); Key(one);
            yield return null;
            Check(game.SecondOperation && !view.HintsHidden && game.Target == Actor.Warden, "independent after tutorial");
            string original = view.HintText;
            int revision = game.Revision;
            Send(KeyCode.H, EventType.KeyDown); Send(KeyCode.H, EventType.KeyDown);
            Click(view, 1740, 846);
            yield return null;
            Check(view.HintsHidden && view.HintText.Contains("지연 명령") && view.HintText != original &&
                game.Revision == revision && game.Charge == 1 && game.DisplayOrder[3] == Actor.Warden &&
                view.HintDetail(Move.Delay) == "워든 한 칸 뒤로", "one toggle preserves delay");
            Send(KeyCode.H, EventType.KeyUp);
            Click(view, 1740, 846); Click(view, 1740, 846, 2);
            yield return null;
            Check(!view.HintsHidden && view.HintText == original, "click restores live preview once");
            Pointer(view, EventType.MouseDown, 1740, 846); Pointer(view, EventType.MouseUp, 10, 10);
            Key(KeyCode.S); Key(KeyCode.H); Click(view, 1740, 846); Key(KeyCode.Escape);
            yield return null;
            Check(!view.HintsHidden && game.Selected == Move.Delay, "drag and pause preserve hints");
            view.SendMessage("OnApplicationFocus", false);
            Key(KeyCode.H); Click(view, 1740, 846);
            yield return null;
            Check(!view.HintsHidden, "unfocused input ignored");
            view.SendMessage("OnApplicationFocus", true);
            Key(KeyCode.Escape); Send(KeyCode.H, EventType.KeyDown);
            yield return null;
            Phase("방어막 작동");
            Play(one, two, two);
            yield return null;
            Phase("방어막 해제");
            Key(one);
            yield return null;
            Check(view.HintText == "지연 차단" && game.Charge == 1, "blocked delay stays visible");
            Play(two, one, one); Key(KeyCode.F); Send(KeyCode.H, EventType.KeyDown);
            yield return null;
            Phase("약점 은폐");
            Key(two);
            yield return null;
            Check(game.DisplayOrder[1] == Actor.Raven && view.HintDetail(Move.Bypass) == "레이븐 두 칸 앞으로",
                "OP03 two-slot movement");
            Key(KeyCode.Return); Play(two, one);
            yield return null;
            Phase("약점 포착");
            Check(view.HintDetail(Move.Bypass) == "워든의 우회 차단", "blocked bypass");
            Play(one, two, one); Key(KeyCode.F);
            yield return null;
            Phase("감시 중");
            Check(view.HintDetail(Move.Pass) == "순서 유지", "no silent opener advice");
            Play(pass); Key(one);
            yield return null;
            Check(view.PreviewTransmission && view.HintDetail(Move.Observe) == "대상 관측", "factual forecast");
            Key(KeyCode.Return);
            yield return null;
            Phase("통신 포착");
            Key(two);
            yield return null;
            Check(game.DisplayOrder[2] == Actor.Raven && view.HintDetail(Move.Bypass) == "레이븐 한 칸 앞으로",
                "OP04 one-slot movement");
            Key(KeyCode.Return); Play(two, one);
            yield return null;
            Check(!view.HintsHidden && view.LastGrade == "S" && view.LastCommands == 5 && view.BestGrade(4) == "S",
                "unassisted result");
            Key(KeyCode.R); Send(KeyCode.H, EventType.KeyDown); Key(KeyCode.M); Key(KeyCode.Return);
            Send(KeyCode.H, EventType.KeyDown); Send(KeyCode.H, EventType.KeyUp);
            yield return null;
            Phase("감시 중");
            Key(KeyCode.H);
            yield return null;
            Check(!view.HintsHidden && view.HintDetail(Move.Pass) == "감시를 피합니다", "restore OP04 hints");
            Play(pass, one, two, two, one);
            yield return null;
            Check(game.Result == Outcome.Win && view.LastGrade == "S" && view.LastCommands == 5 &&
                view.BestGrade(4) == "S", "matching assisted result");
            Debug.Log("PASS REORDER hints: six phases, preview, held keys, pointer, focus, settings and grades.");
        }

        static IEnumerator ExerciseContinuation(MissionView view)
        {
            const KeyCode one = KeyCode.Alpha1, two = KeyCode.Alpha2;
            void Play(params KeyCode[] choices)
            {
                foreach (var key in choices) { Key(key); Key(KeyCode.Return); }
            }
            var game = view.Game;
            yield return null;
            Key(KeyCode.Return); Key(KeyCode.Return); Key(KeyCode.F);
            Play(KeyCode.Alpha3, one); Key(KeyCode.F);
            yield return null;
            Check(game.Result == Outcome.Loss && !game.SecondOperation, "no advance during play or on failure");
            Key(KeyCode.R); Play(one, one, one);
            yield return null;
            Check(game.Result == Outcome.Win && view.LastGrade == "A", "wait for explicit continuation");
            int won = game.Revision;
            Key(KeyCode.S); Key(KeyCode.F); Key(KeyCode.Escape);
            Click(view, 1620, 875, 2);
            yield return null;
            Check(game.Revision == won && !view.SettingsOpen, "settings and double click do not advance");
            view.SendMessage("OnApplicationFocus", false);
            Key(KeyCode.F); Click(view, 1620, 875);
            yield return null;
            Check(game.Revision == won, "unfocused continuation blocked");
            view.SendMessage("OnApplicationFocus", true);
            Send(KeyCode.F, EventType.KeyDown);
            yield return null;
            Check(game.Revision == won + 1 && game.ShieldUp && game.History.Count == 0, "F starts operation 02");
            Play(one, two, two, two, one, one);
            Send(KeyCode.F, EventType.KeyDown);
            Send(KeyCode.F, EventType.KeyUp);
            yield return null;
            Check(game.Result == Outcome.Win && game.SecondOperation, "held F cannot skip the next result");
            Click(view, 1620, 875); Click(view, 1620, 875, 2);
            yield return null;
            Check(game.ThirdOperation && game.Selected == Move.None && game.History.Count == 0,
                "pointer starts operation 03 exactly once");
            Play(two, two, one, one, two, one); Key(KeyCode.N);
            yield return null;
            Check(game.ThirdOperation && game.Result == Outcome.Win && view.BestGrade(0) == "A" &&
                view.BestGrade(1) == "S" && view.BestGrade(3) == "S", "final win includes latest grades");
            Key(KeyCode.F); Key(KeyCode.F);
            yield return null;
            Check(game.FourthOperation && game.History.Count == 0 && view.BestGrade(3) == "S", "OP03 advances to OP04");
            Play(KeyCode.Alpha3, one, two, two, one); Key(KeyCode.F);
            yield return null;
            Check(game.FifthOperation && game.History.Count == 0 && view.BestGrade(4) == "S", "OP04 advances to OP05");
            Play(one, one, two, two, one); Key(KeyCode.F);
            yield return null;
            Check(game.SixthOperation && game.Result == Outcome.Active && view.BestGrade(5) == "S", "OP05 advances to OP06");
            Play(two, two, two, KeyCode.Alpha3, one, one); Key(KeyCode.F);
            yield return null;
            Check(game.SixthOperation && game.Result == Outcome.Win && view.BestGrade(6) == "S", "OP06 ends campaign");
            Key(KeyCode.R); Key(KeyCode.M);
            yield return null;
            Check(view.AtSelector && view.TitleSelection == 6, "retry and return target the destination");
            Key(KeyCode.Alpha3); Key(KeyCode.Return); Play(two, one, one); Key(KeyCode.F);
            yield return null;
            Check(game.Training && game.Result == Outcome.Win, "training has no continuation");
            Debug.Log("PASS REORDER flow: keyboard, pointer, held input, guards, bests and retry.");
        }

        static IEnumerator ExerciseRatings(MissionView view)
        {
            void Play(params KeyCode[] moves)
            {
                foreach (var move in moves) { Key(move); Key(KeyCode.Return); }
            }
            const KeyCode one = KeyCode.Alpha1, two = KeyCode.Alpha2, pass = KeyCode.Alpha3;
            var game = view.Game;
            yield return null;
            Key(KeyCode.Return); Key(KeyCode.Return);
            Key(two); Key(KeyCode.Escape); Play(pass);
            Key(KeyCode.N); Key(KeyCode.T); Key(KeyCode.M);
            yield return null;
            Check(!view.AtSelector && !game.Training && !game.SecondOperation && game.History.Count == 1,
                "no mid-attempt switches");
            Play(one);
            yield return null;
            Check(game.Result == Outcome.Loss && view.LastGrade == "None" && view.LastRetries == 0 &&
                view.LastCommands == 2 && game.History.Last() == Move.Close, "automatic closure is not a command");
            Key(KeyCode.S); Key(KeyCode.R); Key(KeyCode.Escape);
            Key(KeyCode.N); Play(one, two, two, two, one, one);
            yield return null;
            Check(game.Result == Outcome.Win && view.LastGrade == "S" && view.LastCommands == 6 &&
                view.LastRetries == 0 && view.BestGrade(1) == "S", "independent six-command rescue");
            Key(KeyCode.N); Play(two, one, one);
            yield return null;
            Check(view.LastGrade == "A" && view.LastRetries == 1 && view.LastCommands == 3 &&
                view.BestGrade(0) == "A", "one prior loss across switches");
            Key(KeyCode.M); Key(KeyCode.Alpha4); Key(KeyCode.Return);
            Play(pass, one); Key(KeyCode.R); Play(pass, two);
            yield return null;
            Check(view.LastRetries == 1 && view.LastGrade == "None" && view.BestGrade(3) == "None",
                "two failures, no best");
            Key(KeyCode.M); Key(KeyCode.Return);
            Play(two); Play(one); // Suppress is locked. Confirming it cannot spend a command.
            Play(two, one, one, two, one);
            yield return null;
            Check(game.ThirdOperation && game.Result == Outcome.Win && view.LastRetries == 2 &&
                view.LastCommands == 6 && view.LastGrade == "B" && view.BestGrade(3) == "B", "menu preserves retries");
            Click(view, 1620, 950); Play(two, two, one, one, two, one);
            yield return null;
            Check(view.LastGrade == "S" && view.LastRetries == 0 && view.BestGrade(3) == "S",
                "win resets retries and a better grade replaces B");
            Key(KeyCode.M); Key(pass); Key(KeyCode.Return); Play(two, one, one);
            yield return null;
            Check(game.Training && game.Result == Outcome.Win && view.LastGrade == "None" &&
                view.BestGrade(2) == "None" && view.BestGrade(0) == "A", "training never awards a grade");
            Debug.Log("PASS REORDER ratings: S/A/B, switches, locked command, pause, retries, replay and training.");
        }

        static IEnumerator ExerciseSettings(MissionView view)
        {
            yield return null;
            var audio = view.GetComponent<AudioSource>();
            var game = view.Game;
            void Focus(bool focused) => view.SendMessage("OnApplicationFocus", focused);
            void Hold(KeyCode key) => Send(key, EventType.KeyDown);
            void Release(KeyCode key) => Send(key, EventType.KeyUp);

            Click(view, 1730, 92);
            yield return null;
            Check(view.SettingsOpen && view.AtStart, "title opens settings");
            Hold(KeyCode.LeftArrow); Hold(KeyCode.LeftArrow); Release(KeyCode.LeftArrow);
            Key(KeyCode.DownArrow); Key(KeyCode.RightArrow); Key(KeyCode.S);
            Key(KeyCode.Alpha3); Key(KeyCode.Escape);
            yield return null;
            Check(!view.SettingsOpen && view.AtStart && !audio.mute && audio.volume == 1, "cancel without starting");
            Key(KeyCode.Return); Key(KeyCode.Alpha4); Key(KeyCode.S);
            Hold(KeyCode.LeftArrow); Hold(KeyCode.LeftArrow); Release(KeyCode.LeftArrow);
            Key(KeyCode.DownArrow); Key(KeyCode.RightArrow);
            Key(KeyCode.DownArrow); Key(KeyCode.RightArrow);
            Key(KeyCode.DownArrow); Key(KeyCode.RightArrow);
            Hold(KeyCode.Return); Hold(KeyCode.Return); Release(KeyCode.Return);
            yield return null;
            Check(!view.SettingsOpen && view.AtSelector && view.TitleSelection == 3 && audio.mute &&
                Mathf.Approximately(audio.volume, .9f), "apply four settings once, preserve selector");
            Key(KeyCode.S); Click(view, 1320, 445); Click(view, 1190, 875);
            yield return null;
            Check(!view.SettingsOpen && !audio.mute && Mathf.Approximately(audio.volume, .9f), "unmute by pointer");
            Key(KeyCode.Return); Key(KeyCode.Alpha2); Key(KeyCode.S);
            yield return null;
            int revision = game.Revision;
            Key(KeyCode.Alpha1); Key(KeyCode.M); Key(KeyCode.N); Key(KeyCode.T); Key(KeyCode.R);
            Click(view, 1740, 946);
            yield return null;
            Check(view.SettingsOpen && game.Selected == Move.Bypass && game.Revision == revision &&
                game.Charge == 1 && game.History.Count == 0, "block underlying controls and preserve preview");
            Focus(false);
            Key(KeyCode.Return); Key(KeyCode.Escape);
            yield return null;
            Focus(true);
            yield return null;
            Check(view.SettingsOpen && game.Selected == Move.Bypass, "focus cannot apply, cancel or resume");
            Click(view, 1190, 902); Click(view, 1190, 902, 2);
            yield return null;
            Check(!view.SettingsOpen && game.Selected == Move.Bypass, "apply double click cannot select pass");
            Key(KeyCode.S); Click(view, 605, 902); Click(view, 605, 902, 2);
            yield return null;
            Check(!view.SettingsOpen && game.Selected == Move.Bypass, "cancel double click cannot select delay");
            Key(KeyCode.Return);
            Key(KeyCode.Alpha2); Key(KeyCode.Return); Key(KeyCode.S);
            yield return null;
            var frozen = view.MotionFrame;
            Check(view.SettingsOpen && frozen.Active && frozen.Action == Move.Attack && !audio.isPlaying,
                "pause opening strike");
            Focus(false); Focus(true);
            for (int i = 0; i < 10; ++i) yield return null;
            Check(view.SettingsOpen && view.MotionFrame.Phase == frozen.Phase && !audio.isPlaying &&
                audio.clip && audio.clip.name == "confirm", "motion and pending cue frozen beyond expiry");
            Key(KeyCode.Escape);
            yield return null;
            Check(!view.SettingsOpen && game.History.Count == 2 && game.Charge == 0, "resume same turn");
            for (int i = 0; i < 8 && (!audio.clip || audio.clip.name != "block"); ++i) yield return null;
            Check(audio.clip && audio.clip.name == "block", "resume scheduled impact");
            Focus(false); Focus(true);
            Check(!audio.clip && !audio.isPlaying, "normal focus loss still clears audio");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            Key(KeyCode.Alpha3); Key(KeyCode.Return); Key(KeyCode.Alpha1); Key(KeyCode.Return);
            Click(view, 1790, 48);
            yield return null;
            Check(game.Result == Outcome.Loss && view.SettingsOpen, "settings from result");
            Key(KeyCode.R); Key(KeyCode.M); Key(KeyCode.Escape);
            yield return null;
            Check(!view.SettingsOpen && game.Result == Outcome.Loss && !view.AtSelector, "return to same result");
            Debug.Log("PASS REORDER settings: controls, audio, preview, focus, frozen strike, resumed impact and result.");
        }

        static IEnumerator ExerciseGuide(MissionView view)
        {
            yield return null;
            var game = view.Game;
            Key(KeyCode.H); Key(KeyCode.Return); Key(KeyCode.H);
            yield return null;
            Check(view.AtSelector && view.GuideStep == 0, "no guide on selector");
            Key(KeyCode.Return);
            yield return null;
            Check(view.GuideStep == 1 && game.Revision == 0, "fresh first operation has a guide");
            Rect box = view.GuideBounds;
            Check(box.xMin > view.ScreenPoint(1596, 0).x && box.yMax < view.ScreenPoint(0, 882).y &&
                box.yMin > view.ScreenPoint(0, 813).y && box.xMax <= Screen.width, "guide control separation");
            Click(view, 1740, 878);
            Key(KeyCode.Alpha1);
            yield return null;
            Check(view.GuideStep == 1 && game.Target == Actor.Warden, "gap before confirm is inert");
            Send(KeyCode.H, EventType.KeyDown); Send(KeyCode.H, EventType.KeyDown);
            yield return null;
            Check(view.GuideStep == 0 && game.Selected == Move.Delay && game.Charge == 1, "held H hides once");
            Send(KeyCode.H, EventType.KeyUp);
            Click(view, 1740, 846); Click(view, 1740, 846, 2);
            yield return null;
            Check(view.GuideStep == 1 && !view.GuideWarning && game.Revision == 0 &&
                game.Target == Actor.Warden && view.GetComponent<AudioSource>().clip == null, "toggle preserves preview");
            Key(KeyCode.Escape); Key(KeyCode.Alpha3);
            yield return null;
            Check(view.GuideWarning && view.GuideStep == 1, "pass warning");
            Key(KeyCode.Escape);
            yield return null;
            Check(!view.GuideWarning && game.Selected == Move.None, "cancel restores guidance");
            Key(KeyCode.Alpha3); Key(KeyCode.Return);
            yield return null;
            Check(view.GuideStep == 2 && view.GuideWarning, "warden before Raven");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(game.Result == Outcome.Loss && view.GuideStep == 0, "loss hides guide");
            Key(KeyCode.H); Key(KeyCode.R);
            yield return null;
            Check(view.GuideStep == 1, "loss retry and result H");
            Key(KeyCode.N); Key(KeyCode.H);
            yield return null;
            Check(game.SecondOperation && view.GuideStep == 0, "OP02 unaffected");
            Key(KeyCode.N); Key(KeyCode.T); Key(KeyCode.H);
            yield return null;
            Check(game.Training && view.GuideStep == 0, "training unaffected");
            Key(KeyCode.T); Key(KeyCode.Alpha2); Key(KeyCode.Return);
            yield return null;
            Check(view.GuideStep == 2 && !view.GuideWarning, "reordered Aria turn");
            Key(KeyCode.Alpha2); Key(KeyCode.Return); Key(KeyCode.Alpha1);
            yield return null;
            Check(view.GuideStep == 3 && view.GuideWarning && game.Selected == Move.None, "locked suppression");
            Key(KeyCode.Alpha2); Key(KeyCode.Return); Key(KeyCode.R);
            yield return null;
            Check(view.GuideStep == 1, "second loss keeps guide");
            Key(KeyCode.Alpha1); Click(view, 1740, 846); Key(KeyCode.Return);
            yield return null;
            Check(view.GuideStep == 0 && game.Current == Actor.Aria && game.History.Count == 1,
                "click then Enter confirms once");
            Key(KeyCode.H); Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(view.GuideStep == 3 && !view.GuideWarning && game.CanSuppress, "observed weakness");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(game.Result == Outcome.Win && view.GuideStep == 0, "guide completed");
            Check(view.OperationLabel(0) == "첫 작전 · 완료" && view.OperationLabel(1) == "이중 봉쇄",
                "only the first operation is complete");
            Key(KeyCode.M); Key(KeyCode.Return);
            yield return null;
            Check(!view.AtSelector && view.GuideStep == 0 && game.History.Count == 0, "re-entry after win");
            Key(KeyCode.H);
            yield return null;
            Check(view.GuideStep == 1, "manual restore");
            Debug.Log("PASS REORDER guide: boundaries, toggles, previews, three steps, retries and completion.");
        }

        static IEnumerator ExerciseMenu(MissionView view)
        {
            yield return null;
            var m = view.Game;
            var audio = view.GetComponent<AudioSource>();
            void BlockedKeys() { Key(KeyCode.N); Key(KeyCode.T); Key(KeyCode.R); Key(KeyCode.M); }
            void Hold(KeyCode key) => Send(key, EventType.KeyDown);
            void Release(KeyCode key) => Send(key, EventType.KeyUp);
            BlockedKeys(); Key(KeyCode.Alpha3); Key(KeyCode.Escape);
            Click(view, 500, 935);
            yield return null;
            Check(view.AtStart && m.Revision == 0 && view.TitleSelection == 0 && m.Selected == Move.None,
                "start isolates battle and selector");
            Click(view, 300, 660);
            Click(view, 300, 660, 2);
            yield return null;
            Check(view.AtSelector && m.Revision == 0, "double click stops at selector");
            BlockedKeys(); Click(view, 500, 935); Click(view, 250, -25);
            Pointer(view, EventType.MouseDown, 300, 315);
            yield return null;
            Pointer(view, EventType.MouseUp, 300, 384);
            yield return null;
            Check(view.AtSelector && view.TitleSelection == 0 && m.Revision == 0 && m.Selected == Move.None,
                "selector ignores battle, margin and drag across rows");
            Key(KeyCode.UpArrow); Key(KeyCode.Escape);
            yield return null;
            Check(view.AtStart && view.TitleSelection == 6, "wrap and back");
            Hold(KeyCode.Return); Hold(KeyCode.Return);
            yield return null;
            Check(view.AtSelector && view.TitleSelection == 6, "held Enter opens list only");
            Release(KeyCode.Return); Click(view, 185, 940);
            yield return null;
            Check(view.AtStart, "mouse back");
            Key(KeyCode.KeypadEnter); Key(KeyCode.DownArrow);
            yield return null;
            Check(view.AtSelector && view.TitleSelection == 0, "cursor retained and wraps");
            Hold(KeyCode.Return); Key(KeyCode.Alpha1); Hold(KeyCode.Return);
            yield return null;
            Check(!view.AtSelector && !view.AtStart && m.Selected == Move.Delay && m.History.Count == 0,
                "held launch cannot confirm a preview");
            Release(KeyCode.Return); Hold(KeyCode.M);
            yield return null;
            Check(view.AtSelector && m.Selected == Move.None && m.Revision == 1, "preview cleared on menu");
            Click(view, 300, 384); Hold(KeyCode.M); Key(KeyCode.T);
            yield return null;
            Check(!view.AtSelector && m.SecondOperation && m.ShieldUp && !m.Training, "row beats cursor, held M ignored");
            Release(KeyCode.M); Key(KeyCode.M);
            yield return null;
            Check(view.AtSelector && view.TitleSelection == 1 && !m.SecondOperation, "OP02 to normal state");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(!view.AtSelector && !m.SecondOperation && !m.Training && m.Selected == Move.None, "clean OP01 launch");
            Key(KeyCode.N); Click(view, 200, 45);
            yield return null;
            Check(view.AtSelector && view.TitleSelection == 1, "remember actual operation after N");
            Key(KeyCode.Alpha3); Key(KeyCode.Return);
            yield return null;
            Check(m.Training && m.SampleCount == 3 && m.Selected == Move.None, "direct training");
            Key(KeyCode.Alpha3); Key(KeyCode.Return); Key(KeyCode.M);
            yield return null;
            Check(!view.AtSelector && m.Current == Actor.Aria, "no mid-game exit");
            Key(KeyCode.Alpha2); Key(KeyCode.Return);
            yield return null;
            Check(m.Result == Outcome.Loss && m.SampleCount == 2, "training result recorded");
            Key(KeyCode.R);
            yield return null;
            Check(m.Training && m.SampleCount == 2 && m.History.Count == 0, "retry keeps training");
            Key(KeyCode.Alpha3); Key(KeyCode.Return); Key(KeyCode.Alpha2); Key(KeyCode.Return);
            yield return null;
            Check(m.Result == Outcome.Loss, "result before exit");
            Click(view, 200, 45);
            yield return null;
            Check(view.AtSelector && view.TitleSelection == 2 && m.RecentOpeners.Count == 0 &&
                !m.Training && audio.clip == null && !view.MotionFrame.Active, "training exit clears history and effects");
            Check(view.OperationLabel(2) == "적응 훈련" && view.OperationLabel(0) == "첫 작전",
                "training never receives a completion label");
            Click(view, 300, 570);
            yield return null;
            Check(m.ThirdOperation && !m.Training && !m.SecondOperation, "fourth row launches OP03");
            Key(KeyCode.M);
            yield return null;
            Check(view.AtSelector && view.TitleSelection == 3 && !m.ThirdOperation, "return from OP03");
            Debug.Log("PASS REORDER menu: start, selector, all modes, held keys, pointer and result return.");
        }

        static IEnumerator ExerciseChallenge(MissionView view)
        {
            const KeyCode one = KeyCode.Alpha1, two = KeyCode.Alpha2, pass = KeyCode.Alpha3;
            var game = view.Game;
            void Play(params KeyCode[] moves)
            {
                foreach (var key in moves) { Key(key); Key(KeyCode.Return); }
            }
            void CheckBreakdown(params int[] counts)
            {
                for (int i = 0; i < counts.Length; i++)
                    Check(view.ChallengeLossesAt(i) == counts[i], $"challenge retry count for OP{i + 1:00}");
            }
            yield return null;
            Key(KeyCode.Return); Key(KeyCode.Return); Play(pass, one); Key(KeyCode.M);
            Key(KeyCode.C); Key(KeyCode.M);
            yield return null;
            Check(view.AtSelector && !view.InChallenge, "untouched exit");
            Click(view, 712, 199); Key(KeyCode.T); Key(KeyCode.N); Play(pass, one);
            Key(KeyCode.F); Key(KeyCode.V); Key(KeyCode.R); Key(KeyCode.C); Key(KeyCode.M);
            yield return null;
            Check(view.InChallenge && view.ReviewPosition == 1 && view.ChallengeLosses == 1 &&
                !view.ChallengeRecord.HasValue, "review blocks retry, no record on loss");
            Key(KeyCode.Escape); Key(KeyCode.M); Key(KeyCode.S); Key(KeyCode.V); Key(KeyCode.H);
            Key(KeyCode.C); Key(KeyCode.R); Key(KeyCode.F); Click(view, 1540, 950);
            yield return null;
            view.SendMessage("OnApplicationFocus", false);
            Key(KeyCode.Return);
            yield return null;
            view.SendMessage("OnApplicationFocus", true);
            yield return null;
            Check(view.ConfirmingExit && !view.SettingsOpen && view.ReviewPosition == 0 &&
                game.Result == Outcome.Loss && view.ChallengeLosses == 1, "exclusive exit dialog");
            Click(view, 1120, 628); Click(view, 1540, 950, 2);
            yield return null;
            Check(!view.ConfirmingExit && game.Result == Outcome.Loss, "no second click through dialog");
            Key(KeyCode.R); Key(two); Key(KeyCode.M); Key(KeyCode.Escape);
            yield return null;
            Check(game.Selected == Move.Bypass && view.ChallengeLosses == 1, "retry preview restored");
            CheckBreakdown(1, 0, 0, 0, 0);
            Key(KeyCode.M); Send(KeyCode.Return, EventType.KeyDown); Send(KeyCode.Return, EventType.KeyDown);
            Send(KeyCode.Return, EventType.KeyUp);
            yield return null;
            Check(view.AtSelector && !view.InChallenge, "held enter cannot launch a mission");
            CheckBreakdown(0, 0, 0, 0, 0);
            Key(KeyCode.C); Key(KeyCode.N); Key(KeyCode.T); Play(one); Key(KeyCode.M); Play(one, one);
            Key(KeyCode.R); Key(KeyCode.M);
            yield return null;
            Check(view.ConfirmingExit && game.Result == Outcome.Win && view.ChallengeLosses == 0 &&
                !view.ChallengeRecord.HasValue, "intermediate win and new run reset");
            Key(KeyCode.Escape); Click(view, 1530, 950); Click(view, 1530, 950, 2);
            Key(KeyCode.M); Key(KeyCode.Escape); Key(KeyCode.H); Key(KeyCode.S);
            Key(KeyCode.C); Key(KeyCode.M); Key(KeyCode.F); Key(KeyCode.Escape);
            yield return null;
            Check(game.SecondOperation && view.HintsHidden && game.History.Count == 0 &&
                game.Selected == Move.None && !view.ConfirmingExit, "advance, hints and settings");
            Play(one, two, two); Key(KeyCode.M);
            yield return null;
            Check(!view.ConfirmingExit && !view.AtSelector, "no exit between rounds");
            Play(two, one, one); Key(KeyCode.F); Play(two, two, one, one, two, one);
            Key(KeyCode.F); Play(pass, one, two, two, one); Key(KeyCode.F); Play(pass, one);
            Key(KeyCode.F); Key(KeyCode.N); Key(KeyCode.T);
            yield return null;
            Check(game.FifthOperation && game.Result == Outcome.Loss && view.ChallengeLosses == 1 &&
                !view.ChallengeRecord.HasValue, "fifth loss stays on fifth");
            Click(view, 1520, 937); Play(one, one, two, two, one); Key(KeyCode.F); Key(KeyCode.Alpha7);
            yield return null;
            Check(game.FifthOperation && game.Result == Outcome.Win && view.ChallengeRecord == 1,
                "first complete run saved");
            CheckBreakdown(0, 0, 0, 0, 1);
            Key(KeyCode.V);
            yield return null;
            Check(view.ReviewPosition == 1, "review final operation");
            Key(KeyCode.Escape); Key(KeyCode.S);
            yield return null;
            Check(view.SettingsOpen, "settings after completion");
            Key(KeyCode.Escape);
            yield return null;
            CheckBreakdown(0, 0, 0, 0, 1);
            for (int i = 0; i < 7; i++) Check(view.BestGrade(i) == "None", "separate grades");
            Key(KeyCode.R);
            yield return null;
            Check(view.InChallenge && !game.FifthOperation && view.ChallengeLosses == 0, "restart run");
            CheckBreakdown(0, 0, 0, 0, 0);
            Play(pass, one); Click(view, 150, 46); Click(view, 724, 635);
            yield return null;
            Check(view.AtSelector && view.ChallengeRecord == 1, "abandon keeps best");
            Key(KeyCode.X); Key(KeyCode.C); Key(KeyCode.M);
            yield return null;
            Check(view.AtSelector && view.ChallengeRecord == 1, "leave untouched extended run");
            Send(KeyCode.X, EventType.KeyDown); Send(KeyCode.X, EventType.KeyDown);
            Send(KeyCode.X, EventType.KeyUp); Key(KeyCode.C); Play(one); Key(KeyCode.M);
            yield return null;
            Check(view.InChallenge && view.ChallengeLength == 6 && !view.ConfirmingExit &&
                game.History.Count == 1, "X starts once, C and menu blocked during play");
            Play(one, one); Key(KeyCode.F); Play(one, two, two, two, one, one);
            Key(KeyCode.F); Play(two, two, one, one, two, one); Key(KeyCode.F);
            Play(pass, one, two, two, one); Key(KeyCode.F); Play(one, one, two, two, one);
            Key(KeyCode.R); Key(KeyCode.M); Key(KeyCode.F); Key(KeyCode.X);
            yield return null;
            Check(view.ConfirmingExit && game.FifthOperation && game.Result == Outcome.Win &&
                !view.ExtendedRecord.HasValue && view.ChallengeRecord == 1, "no record or advance in exit dialog at 5/6");
            Key(KeyCode.Escape); Click(view, 1530, 950); Click(view, 1530, 950, 2);
            yield return null;
            Check(game.SixthOperation && game.Result == Outcome.Active && game.History.Count == 0,
                "advance to sixth once");
            Play(two, two, two, pass, one, two); Key(KeyCode.V); Key(KeyCode.P); Key(KeyCode.X);
            yield return null;
            Check(view.ReviewPosition == 1 && !view.Practicing && view.ChallengeLosses == 1 &&
                !view.ExtendedRecord.HasValue, "sixth loss supports review only");
            Key(KeyCode.Escape); Key(KeyCode.R); Play(two, two, two, pass, one, two);
            Key(KeyCode.R); Play(two, two, two, pass, one, one); Key(KeyCode.F);
            yield return null;
            Check(game.SixthOperation && game.Result == Outcome.Win && view.ExtendedRecord == 2 &&
                view.ChallengeRecord == 1 && view.BestGrade(6) == "None", "extended best isolated");
            CheckBreakdown(0, 0, 0, 0, 0, 2);
            Key(KeyCode.R);
            yield return null;
            Check(view.InChallenge && view.ChallengeLength == 6 && !game.SixthOperation &&
                game.History.Count == 0 && view.ChallengeLosses == 0, "restart extended at 1/6");
            CheckBreakdown(0, 0, 0, 0, 0, 0);
            Key(KeyCode.M); Click(view, 1299, 199);
            yield return null;
            Check(view.InChallenge && view.ChallengeLength == 6, "extended button");
            Key(KeyCode.M); Key(KeyCode.C);
            yield return null;
            Check(view.ChallengeLength == 5 && view.ExtendedRecord == 2 && view.ChallengeRecord == 1,
                "classic still uses five operations and its own best");
            Key(KeyCode.M);
            Key(one); Key(KeyCode.Return); Play(one, one, one);
            yield return null;
            Check(view.LastGrade == "A" && view.LastRetries == 1, "ordinary pending loss retained");
            Debug.Log("PASS REORDER challenge: classic and extended courses, separate records, retries, overlays and input.");
        }

        static IEnumerator ExerciseSixth(MissionView view)
        {
            var game = view.Game;
            const KeyCode one = KeyCode.Alpha1, two = KeyCode.Alpha2, pass = KeyCode.Alpha3;
            void Play(params KeyCode[] moves)
            {
                foreach (var move in moves) { Key(move); Key(KeyCode.Return); }
            }

            Key(KeyCode.Return); Key(KeyCode.Alpha7); Key(KeyCode.Return);
            Key(KeyCode.N); Key(KeyCode.T); Key(KeyCode.H); Key(KeyCode.Alpha7);
            yield return null;
            Check(game.SixthOperation && view.OperationLabel(6) == "과부하" && view.HintsHidden &&
                view.GuideStep == 0 && game.Selected == Move.None, "OP06 independent entry and hints");
            Play(two, two); Key(two);
            yield return null;
            Check(game.Overload == OverloadPhase.Exposed && view.HintText.Contains("2라운드"), "overload preview");
            Key(KeyCode.Return); Key(one);
            yield return null;
            Check(game.SixthFinalRound && game.Charge == 1 && view.HintText.Contains("재가동"),
                "reset charge and warn even with hints hidden");
            Key(KeyCode.S); Key(two); Key(KeyCode.Escape);
            yield return null;
            Check(!view.SettingsOpen && game.Selected == Move.Delay && game.History.Count == 3,
                "settings preserves reorder preview");
            Key(KeyCode.Escape); Play(pass); Key(one);
            yield return null;
            Check(game.Order[2] == Actor.Warden && game.DisplayOrder[3] == Actor.Warden &&
                view.HintText.Contains("3 → 4"), "observation preview without spending charge");
            Key(KeyCode.Return); Key(two);
            yield return null;
            Check(game.CanSuppress && game.Charge == 1 && view.HintText.Contains("폐쇄"), "last attack warning");
            Key(KeyCode.Return); Key(KeyCode.V);
            for (int i = 0; i < 4; i++) Key(KeyCode.RightArrow);
            Key(KeyCode.P); Key(one);
            yield return null;
            Check(view.Practicing && view.PracticeRound == 2 && view.PracticeMessage.Contains("3 → 4"),
                "practice previews observation from the passed turn");
            Key(KeyCode.Return); Play(one); Key(KeyCode.F);
            yield return null;
            Check(view.PracticeResult == Outcome.Win && game.Result == Outcome.Loss &&
                view.BestGrade(6) == "None", "no practice score or continuation");
            Key(KeyCode.Escape); Key(KeyCode.Escape); Key(KeyCode.R);
            Play(two, two, two, pass, one, one); Key(KeyCode.F);
            yield return null;
            Check(game.SixthOperation && game.Result == Outcome.Win && view.LastGrade == "A" &&
                view.LastCommands == 6 && view.OperationLabel(6) == "과부하 · 완료", "official retry and final win");
            Key(KeyCode.M);
            yield return null;
            Check(view.AtSelector && view.TitleSelection == 6, "OP06 retains cursor");
            Click(view, 300, 850); Play(two, two, two, two, two, two);
            yield return null;
            Check(game.SixthOperation && game.Result == Outcome.Loss && game.Overload == OverloadPhase.Rebooted &&
                view.BestGrade(6) == "A", "reboot prevents third round and retains best");
            Key(KeyCode.M); Key(KeyCode.Alpha6); Key(KeyCode.Return);
            Play(one, one, two, two, one);
            yield return null;
            Click(view, 1620, 875); Click(view, 1620, 875, 2);
            yield return null;
            Check(game.SixthOperation && game.History.Count == 0 && game.Selected == Move.None &&
                view.BestGrade(6) == "A", "OP05 button opens OP06 once with prior best intact");
            Debug.Log("PASS REORDER OP06: overload, reboot, settings, previews, practice, score and retry.");
        }

        static IEnumerator ExerciseFifth(MissionView view)
        {
            const KeyCode one = KeyCode.Alpha1, two = KeyCode.Alpha2, pass = KeyCode.Alpha3;
            var game = view.Game;
            void Play(params KeyCode[] moves)
            {
                foreach (var key in moves) { Key(key); Key(KeyCode.Return); }
            }
            yield return null;
            Key(KeyCode.Return); Key(KeyCode.Alpha6); Key(KeyCode.Return);
            Key(KeyCode.T); Key(KeyCode.N); Key(KeyCode.F); Key(KeyCode.H); Key(two);
            yield return null;
            Check(game.FifthOperation && !game.Training && view.HintsHidden && view.GuideStep == 0 &&
                game.DisplayOrder[1] == Actor.Raven && view.HintDetail(Move.Bypass).Contains("두 칸") &&
                view.OperationLabel(5) == "잔상 추적", "OP05 direct selection, guards and bypass preview");
            Key(KeyCode.Escape); Play(one, one); Key(one);
            yield return null;
            Check(!game.CanSuppress && game.Selected == Move.None && view.HintDetail(Move.Suppress).Contains("가짜"),
                "decoy blocks suppression even after observation");
            Key(two);
            yield return null;
            Check(!game.MarkActive && view.HintText.Contains("표식"), "preview does not remove the decoy");
            Key(KeyCode.Return); Key(one); Key(KeyCode.M); Key(KeyCode.F);
            yield return null;
            Check(game.FifthFinalRound && game.MarkActive && game.Selected == Move.None &&
                view.HintText.Contains("지연 차단") && game.History.Count == 3, "OP05 locked opener");
            Key(pass);
            yield return null;
            Check(view.HintText.Contains("소멸") && game.MarkActive, "passing previews expiry");
            Key(KeyCode.Escape); Play(two); Key(two); Key(KeyCode.S); Key(KeyCode.Return);
            yield return null;
            Check(game.MarkActive && game.CanSuppress && game.Selected == Move.Attack &&
                view.HintText.Contains("소멸"), "settings preserve attack preview");
            Key(KeyCode.Return);
            yield return null;
            Check(!game.MarkActive && view.HintPhase.Contains("소멸"), "normal attack expends the mark");
            Play(one); Key(KeyCode.F); Key(KeyCode.V);
            for (int i = 0; i < 4; ++i) Key(KeyCode.RightArrow);
            yield return null;
            Check(game.Result == Outcome.Loss && view.LastCommands == 6 && view.ReviewMessage.Contains("소멸") &&
                view.BestGrade(5) == "None", "expiry review and no grade");
            Key(KeyCode.Escape); Key(KeyCode.R); Play(one, one, two, two, one);
            yield return null;
            Check(game.FifthOperation && game.Result == Outcome.Win && view.LastGrade == "A" &&
                view.LastCommands == 5 && view.OperationLabel(5) == "잔상 추적 · 완료", "OP05 retry rating");
            Key(KeyCode.V); Key(KeyCode.RightArrow); Key(KeyCode.RightArrow); Key(KeyCode.M);
            yield return null;
            Check(view.ReviewPosition == 3 && view.ReviewMessage.Contains("가짜") && !view.AtSelector,
                "decoy removal and round transition share a review step");
            Key(KeyCode.Escape); Key(KeyCode.M);
            yield return null;
            Check(view.AtSelector && view.TitleSelection == 5, "return to OP05");
            Click(view, 300, 755); Play(one, one, two, pass, two);
            yield return null;
            Check(game.FifthOperation && game.Result == Outcome.Loss && view.LastCommands == 5 &&
                view.BestGrade(5) == "A", "pointer entry, expired mark and prior best");
            Debug.Log("PASS REORDER OP05: preview, decoy, mark, pause, expiry, review, recovery and records.");
        }

        static IEnumerator ExerciseFourth(MissionView view)
        {
            var game = view.Game;
            const KeyCode one = KeyCode.Alpha1, two = KeyCode.Alpha2, pass = KeyCode.Alpha3;
            void Play(KeyCode key) { Key(key); Key(KeyCode.Return); }
            yield return null;
            Key(KeyCode.Return); Key(KeyCode.Alpha5); Key(KeyCode.Return);
            Key(KeyCode.N); Key(KeyCode.T); Key(KeyCode.H); Key(KeyCode.Alpha5);
            yield return null;
            Check(game.FourthOperation && !game.FourthFinalRound && view.GuideStep == 0 &&
                game.Selected == Move.None && view.OperationLabel(4) == "무음 잠입", "direct OP04");
            Play(pass); Key(one);
            yield return null;
            Check(view.PreviewTransmission && game.History.Count == 1 && !game.FourthFinalRound, "preview only");
            Key(KeyCode.Escape); Key(two);
            yield return null;
            Check(!view.PreviewTransmission && game.History.Count == 1, "attack alerts the Warden");
            Key(KeyCode.Escape); Play(one); Key(KeyCode.M); Key(one);
            yield return null;
            Check(game.FourthFinalRound && game.BlockedOpener == Move.Delay && game.Selected == Move.None &&
                !view.AtSelector && view.OperationLabel(4) == "무음 잠입", "signal is not yet a win");
            Key(two); Key(KeyCode.S); Key(KeyCode.R); Key(KeyCode.Escape);
            yield return null;
            Check(game.Selected == Move.Bypass && game.FourthFinalRound, "settings preserve the bypass preview");
            Key(KeyCode.Return); Play(two); Play(one);
            yield return null;
            Check(game.Result == Outcome.Win && view.LastCommands == 5 && view.BestGrade(4) == "S" &&
                view.OperationLabel(4) == "무음 잠입 · 완료" && view.OperationLabel(3) == "역순 침투", "OP04 rescue");
            Key(KeyCode.R); Play(pass); Play(one); Play(pass); Play(one);
            yield return null;
            Check(game.Result == Outcome.Loss && view.LastCommands == 4 && view.BestGrade(4) == "S",
                "pass and observe cannot repeat the transmission");
            Key(KeyCode.M);
            yield return null;
            Check(view.AtSelector && view.TitleSelection == 4, "return to fifth row");
            Click(view, 300, 665);
            yield return null;
            Check(game.FourthOperation && !game.FourthFinalRound && game.History.Count == 0, "pointer re-entry");
            Debug.Log("PASS REORDER OP04: transmission, lock, preview, retry, menu and personal best.");
        }

        static IEnumerator ExerciseThird(MissionView view)
        {
            var m = view.Game;
            yield return null;
            Key(KeyCode.Return); Key(KeyCode.Alpha4); Key(KeyCode.Return);
            yield return null;
            Check(m.ThirdOperation && !m.ThirdFinalRound && !view.AtSelector, "launch OP03 by number");
            Key(KeyCode.N); Key(KeyCode.T); Key(KeyCode.H); Key(KeyCode.Alpha4);
            yield return null;
            Check(m.ThirdOperation && view.GuideStep == 0 && m.Selected == Move.None, "OP03 shortcuts");
            void Execute(KeyCode key) { Key(key); Key(KeyCode.Return); }
            Key(KeyCode.Alpha2);
            yield return null;
            Check(m.DisplayOrder[1] == Actor.Raven && m.Order[1] == Actor.Aria && m.Charge == 1, "reverse preview");
            Key(KeyCode.Escape);
            yield return null;
            Check(m.DisplayOrder[1] == Actor.Aria && m.Charge == 1, "cancel reverse preview");
            Execute(KeyCode.Alpha2);
            yield return null;
            Check(m.Current == Actor.Raven && !m.CanSuppress, "Raven acts before Aria");
            Execute(KeyCode.Alpha2);
            yield return null;
            Check(m.Current == Actor.Aria && view.MotionFrame.Source == Actor.Raven, "opening strike");
            Execute(KeyCode.Alpha1);
            yield return null;
            Check(m.ThirdFinalRound && m.History.Count == 3 && m.Charge == 1 &&
                view.OperationLabel(3) == "역순 침투", "observing marks the target without completing OP03");
            Key(KeyCode.M); Key(KeyCode.N); Key(KeyCode.T); Execute(KeyCode.Alpha2);
            yield return null;
            Check(!view.AtSelector && m.Current == Actor.Lucid && m.History.Count == 3, "blocked second bypass");
            Execute(KeyCode.Alpha1); Execute(KeyCode.Alpha2);
            yield return null;
            Check(m.CanSuppress && m.Current == Actor.Raven, "marked attack enables suppression");
            Execute(KeyCode.Alpha1);
            yield return null;
            Check(m.Result == Outcome.Win && view.OperationLabel(3) == "역순 침투 · 완료" &&
                view.OperationLabel(2) == "적응 훈련", "independent third operation win");
            Key(KeyCode.R); Key(KeyCode.T); Key(KeyCode.N); Key(KeyCode.H);
            yield return null;
            Check(m.ThirdOperation && !m.ThirdFinalRound && m.History.Count == 0 && view.GuideStep == 0, "OP03 retry");
            Execute(KeyCode.Alpha3); Execute(KeyCode.Alpha1);
            yield return null;
            Check(m.Result == Outcome.Loss, "pass loses");
            Key(KeyCode.M);
            yield return null;
            Check(view.AtSelector && view.TitleSelection == 3 && view.OperationLabel(3) == "역순 침투 · 완료",
                "remember completion and selector after loss");
            Debug.Log("PASS REORDER OP03: preview, reversed roles, mark, locks, rescue, retry, loss and return.");
        }

        // Unity queues input for the following player loop. Assert only after OnGUI has processed it.
        static IEnumerator ExerciseSecond(MissionView view)
        {
            yield return null;
            Key(KeyCode.Return); Key(KeyCode.Return);
            yield return null;
            Check(!view.AtStart && !view.AtSelector, "enter first operation before N");
            var m = view.Game;
            var source = view.GetComponent<AudioSource>();
            void Execute(KeyCode key) { Key(key); Key(KeyCode.Return); }
            Key(KeyCode.Alpha1);
            yield return null;
            Click(view, 1060, 48);
            yield return null;
            Check(m.SecondOperation && m.ShieldUp && m.Selected == Move.None && m.History.Count == 0,
                "operation button cancels preview");
            Click(view, 1060, 48, 2);
            Key(KeyCode.T);
            yield return null;
            Check(m.SecondOperation && !m.Training, "ignore double click and training");
            for (int i = 0; i < 2; ++i)
                EditorGUIUtility.QueueGameViewInputEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.N });
            yield return null;
            Check(!m.SecondOperation && m.History.Count == 0, "held N switches only once");
            EditorGUIUtility.QueueGameViewInputEvent(new Event { type = EventType.KeyUp, keyCode = KeyCode.N });
            Key(KeyCode.N);
            yield return null;
            Check(m.SecondOperation && m.ShieldUp, "keyup allows switching again");
            Execute(KeyCode.Alpha1);
            yield return null;
            Key(KeyCode.N);
            Execute(KeyCode.Alpha2);
            yield return null;
            Check(m.SecondOperation && m.Current == Actor.Raven && !m.CanSuppress, "first hit");
            Execute(KeyCode.Alpha2);
            yield return null;
            Check(!m.ShieldUp && m.BlockedOpener == Move.Delay && m.Charge == 1 &&
                m.Current == Actor.Lucid && m.History.Count == 3 && view.MotionFrame.Source == Actor.Raven,
                "break retains strike and restores one charge");
            Check(view.OperationLabel(1) == "이중 봉쇄", "breaking the shield is not a rescue");
            int revision = m.Revision;
            Key(KeyCode.Return); Key(KeyCode.N); Key(KeyCode.T); Key(KeyCode.M);
            yield return null;
            Check(m.Revision == revision && !m.CanSwitchOperation && !view.AtSelector && m.History.Count == 3,
                "no accidental second opener or menu");
            Key(KeyCode.Alpha2);
            yield return null;
            Check(m.Selected == Move.Bypass && m.DisplayOrder[2] == Actor.Raven, "other route preview");
            Click(view, 500, 930);
            yield return null;
            Check(m.Selected == Move.None && m.Charge == 1 && m.Revision == revision &&
                m.DisplayOrder[2] == Actor.Warden, "counter cancels preview");
            Execute(KeyCode.Alpha2);
            yield return null;
            Execute(KeyCode.Alpha1);
            yield return null;
            Check(m.CanSuppress, "round two observation");
            Execute(KeyCode.Alpha1);
            yield return null;
            Check(m.Result == Outcome.Win && m.History.Count == 6, "double lock rescue");
            Check(view.OperationLabel(0) == "첫 작전" && view.OperationLabel(1) == "이중 봉쇄 · 완료",
                "switched operation receives credit before retry");
            Key(KeyCode.R);
            yield return null;
            Check(m.ShieldUp && m.BlockedOpener == Move.None && source.clip == null &&
                !view.MotionFrame.Active && m.History.Count == 0, "retry resets both rounds");
            Execute(KeyCode.Alpha2);
            yield return null;
            Execute(KeyCode.Alpha2);
            yield return null;
            Execute(KeyCode.Alpha2);
            yield return null;
            Execute(KeyCode.Alpha2);
            yield return null;
            Check(m.Current == Actor.Lucid && m.BlockedOpener == Move.Bypass && m.Charge == 1,
                "opposite counter rejects key");
            Execute(KeyCode.Alpha1);
            yield return null;
            Execute(KeyCode.Alpha2);
            yield return null;
            Execute(KeyCode.Alpha2);
            yield return null;
            Check(m.Result == Outcome.Loss && m.History.Last() == Move.Close, "no repeated break");
            Check(view.OperationLabel(1) == "이중 봉쇄 · 완료", "later loss keeps credit");
            Click(view, 1620, 960);
            yield return null;
            Check(m.ShieldUp && m.History.Count == 0, "mouse retry stays in operation two");
            Execute(KeyCode.Alpha1);
            yield return null;
            Execute(KeyCode.Alpha1);
            yield return null;
            Execute(KeyCode.Alpha1);
            yield return null;
            Check(m.Current == Actor.Raven && !m.CanSuppress && m.Selected == Move.None,
                "shield blocks observed suppression");
            Execute(KeyCode.Alpha2);
            yield return null;
            Check(m.Result == Outcome.Loss && m.ShieldUp, "intact barrier loss");
            Key(KeyCode.N);
            yield return null;
            Check(!m.SecondOperation && !m.Training && m.History.Count == 0 &&
                source.clip == null && !view.MotionFrame.Active, "return to fresh normal");
            Key(KeyCode.T); Key(KeyCode.N);
            yield return null;
            Check(m.Training && m.DelayResisted && !m.SecondOperation, "isolated training");
            Key(KeyCode.T);
            yield return null;
            Debug.Log("PASS REORDER OP02: shield, counters, rescue, closure, retry and operation switching.");
        }

        static IEnumerator Exercise(MissionView view)
        {
            yield return null;
            Click(view, 300, 660);
            yield return null;
            Click(view, 300, 314);
            yield return null;
            Check(!view.AtStart && !view.AtSelector && !view.Game.Training && !view.Game.SecondOperation,
                "mouse launch first operation");
            var m = view.Game;
            var source = view.GetComponent<AudioSource>();
            bool HasSound(string name) => source.clip != null && source.clip.name == name;
            void Pointer(EventType type, float x, float y) => MissionChecks.Pointer(view, type, x, y);
            Check(source != null && source.clip == null && !source.loop && !source.playOnAwake &&
                source.spatialBlend == 0, "silent 2D audio source");
            Check(UnityEngine.Object.FindObjectsByType<AudioListener>()
                .Count(listener => listener.isActiveAndEnabled) == 1, "one active listener");
            Check(m.Current == Actor.Lucid && m.Charge == 1, "initial state");
            Key(KeyCode.Return);
            yield return null;
            Check(m.Revision == 0 && !view.MotionFrame.Active, "empty confirm");
            Pointer(EventType.MouseDown, 500, 935);
            yield return null;
            Pointer(EventType.MouseUp, 10, 500);
            yield return null;
            Check(m.Selected == Move.None, "drag away");
            Pointer(EventType.MouseDown, 500, 935);
            yield return null;
            Pointer(EventType.MouseUp, 500, 935);
            yield return null;
            Check(m.Selected == Move.Delay && m.Charge == 1 && m.DisplayOrder[2] == Actor.Raven, "preview");
            Key(KeyCode.Escape);
            yield return null;
            Check(m.Selected == Move.None && m.DisplayOrder[2] == Actor.Warden && !view.MotionFrame.Active, "cancel");
            Check(source.clip == null, "preview and cancel are silent");
            Key(KeyCode.Alpha2);
            yield return null;
            Check(m.Target == Actor.Raven, "bypass");
            Pointer(EventType.MouseDown, 1690, 945);
            yield return null;
            Pointer(EventType.MouseUp, 1690, 945);
            yield return null;
            Check(m.Current == Actor.Aria && m.Charge == 0, "mouse confirm");
            Check(HasSound("confirm"), "command acknowledgement");
            Check(view.MotionFrame.Active && view.MotionFrame.Action == Move.Bypass, "confirmed bypass cue");
            Key(KeyCode.Return);
            yield return null;
            Check(m.Current == Actor.Aria, "no double submit");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(m.Current == Actor.Raven && m.CanSuppress, "mark");
            Check(view.MotionFrame.Action == Move.Observe, "observation replaces bypass");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(m.Result == Outcome.Win, "rescue");
            Check(view.MotionFrame.Action == Move.Suppress && view.MotionFrame.Source == Actor.Raven,
                "Raven strikes while the result is already interactive");
            for (int i = 0; i < 6 && !HasSound("cut"); ++i) yield return null;
            Check(HasSound("cut"), "suppression impact");
            for (int i = 0; i < 6 && !HasSound("rescue"); ++i) yield return null;
            Check(HasSound("rescue"), "rescue release");
            Key(KeyCode.R);
            yield return null;
            Check(source.clip == null && !source.isPlaying, "keyboard retry cuts the tail");
            Check(m.Current == Actor.Lucid && m.History.Count == 0 && m.Charge == 1 && !view.MotionFrame.Active, "restart");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Key(KeyCode.Alpha2); Key(KeyCode.Return);
            yield return null;
            Key(KeyCode.Alpha2); Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(!m.CanSuppress && m.Current == Actor.Raven && m.Selected == Move.None, "blocked combo");
            Key(KeyCode.Alpha2); Key(KeyCode.Return);
            yield return null;
            Check(m.Result == Outcome.Loss && m.History.Last() == Move.Close, "auto close");
            Check(view.MotionFrame.Action == Move.Attack && view.MotionFrame.Source == Actor.Raven, "blocked sword");
            for (int i = 0; i < 6 && !HasSound("block"); ++i) yield return null;
            Check(HasSound("block"), "shield impact");
            for (int i = 0; i < 6 && !HasSound("lock"); ++i) yield return null;
            Check(HasSound("lock"), "closure after impact");
            Pointer(EventType.MouseDown, 1610, 960);
            yield return null;
            Pointer(EventType.MouseUp, 1610, 960);
            yield return null;
            Check(m.Current == Actor.Lucid && m.Charge == 1, "mouse retry");
            Check(source.clip == null && !source.isPlaying, "mouse retry silences result");

            Pointer(EventType.MouseDown, 1330, 48);
            yield return null;
            Pointer(EventType.MouseUp, 1330, 48);
            yield return null;
            Check(m.Training && m.DelayResisted && m.SampleCount == 3 && m.Current == Actor.Lucid,
                "Mouse switch starts locked training");
            Key(KeyCode.Alpha2);
            yield return null;
            Check(m.Selected == Move.Bypass, "Bypass preview");

            int trainingRevision = m.Revision;
            Pointer(EventType.MouseDown, 500, 935);
            yield return null;
            Pointer(EventType.MouseUp, 500, 935);
            yield return null;
            Check(m.Selected == Move.None, "Locked Delay click cancels preview");
            Key(KeyCode.Return);
            yield return null;
            Check(m.Current == Actor.Lucid && m.History.Count == 0 && m.Revision == trainingRevision,
                "Enter after locked click is no-op");
            Key(KeyCode.Alpha1);
            yield return null;
            Check(m.Selected == Move.None && m.History.Count == 0 && m.Charge == 1,
                "Locked Delay keyboard rejected");
            Check(source.clip == null, "resisted command is silent");

            Key(KeyCode.Alpha2); Key(KeyCode.Return);
            yield return null;
            Check(m.Current == Actor.Aria && !m.CanSwitchMode, "Bypass advances to Aria");
            Key(KeyCode.T);
            yield return null;
            Check(m.Training && m.Current == Actor.Aria, "T refused on Aria");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(m.Current == Actor.Raven && !m.CanSwitchMode, "Observe advances to Raven");
            Key(KeyCode.T);
            yield return null;
            Check(m.Training && m.Current == Actor.Raven, "T refused on Raven");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(m.Result == Outcome.Win && m.CanSwitchMode, "Bypass Observe Suppress wins");

            Key(KeyCode.R);
            yield return null;
            Check(m.Training && !m.DelayResisted && m.SampleCount == 2 && m.Current == Actor.Lucid,
                "Retry keeps training and unlocks");
            Check(m.RecentOpeners.SequenceEqual(new[] { Move.Bypass, Move.Delay, Move.Bypass }),
                "Completed Bypass replaces oldest opener");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(m.Result == Outcome.Win && m.CanSwitchMode && m.RecentOpeners[2] == Move.Delay,
                "Delay attempt completes and is recorded");
            Key(KeyCode.R);
            yield return null;
            Check(m.Training && m.DelayResisted && m.Current == Actor.Lucid, "Delay history locks again");
            Key(KeyCode.Alpha2); Key(KeyCode.Return);
            yield return null;
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(m.Result == Outcome.Win && m.Training && m.CanSwitchMode, "Training result allows switching");

            EditorGUIUtility.QueueGameViewInputEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.T });
            yield return null;
            EditorGUIUtility.QueueGameViewInputEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.T });
            yield return null;
            Check(!m.Training && !m.DelayResisted && m.Current == Actor.Lucid && m.Selected == Move.None,
                "Held T switches result to normal only once");
            EditorGUIUtility.QueueGameViewInputEvent(new Event { type = EventType.KeyUp, keyCode = KeyCode.T });
            yield return null;
            Check(!view.MotionFrame.Active, "mode switch clears motion");
            Check(source.clip == null, "mode switch clears audio");
            Key(KeyCode.Alpha3); Key(KeyCode.Return);
            yield return null;
            Check(!view.MotionFrame.Active && m.Current == Actor.Aria, "pass has no skill");
            Key(KeyCode.Alpha2); Key(KeyCode.Return);
            yield return null;
            Check(m.Result == Outcome.Loss && view.MotionFrame.Source == Actor.Aria &&
                view.MotionFrame.Action == Move.Attack, "Aria's projectile survives automatic closure");
            Key(KeyCode.R);
            yield return null;
            Check(!view.MotionFrame.Active && m.Current == Actor.Lucid, "reset after impact");
            for (int i = 0; i < 7; ++i) yield return null;
            Check(source.clip == null, "no delayed audio after rapid retry");
            Key(KeyCode.Alpha3); Key(KeyCode.Return);
            yield return null;
            Check(HasSound("confirm"), "pass acknowledgement");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(m.Result == Outcome.Loss && HasSound("confirm"), "observe before automatic closure");
            for (int i = 0; i < 9 && HasSound("confirm"); ++i) yield return null;
            Check(HasSound("lock"), "closure without a strike");
            Key(KeyCode.R);
            yield return null;
            Debug.Log("PASS REORDER Play checks: normal, training, strikes, five sounds, rapid retry and reset.");
        }
    }
}
