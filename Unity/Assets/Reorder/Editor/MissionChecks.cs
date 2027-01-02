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
        public static void Run()
        {
            var view = UnityEngine.Object.FindAnyObjectByType<MissionView>();
            if (!EditorApplication.isPlaying || view == null || view.Game.Revision != 0)
                throw new InvalidOperationException("Start a fresh FirstOperation Play session first.");

            var steps = Exercise(view);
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

        // Unity queues input for the following player loop. Assert only after OnGUI has processed it.
        static IEnumerator Exercise(MissionView view)
        {
            yield return null;
            var m = view.Game;
            var source = view.GetComponent<AudioSource>();
            bool HasSound(string name) => source.clip != null && source.clip.name == name;
            void Check(bool ok, string step)
            {
                if (!ok) throw new InvalidOperationException("REORDER check failed: " + step);
            }
            void Key(KeyCode key)
            {
                EditorGUIUtility.QueueGameViewInputEvent(new Event { type = EventType.KeyDown, keyCode = key });
                EditorGUIUtility.QueueGameViewInputEvent(new Event { type = EventType.KeyUp, keyCode = key });
            }
            void Pointer(EventType type, float x, float y)
            {
                EditorGUIUtility.QueueGameViewInputEvent(new Event {
                    type = type, button = 0, clickCount = 1,
                    mousePosition = view.ScreenPoint(x, y)
                });
            }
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
