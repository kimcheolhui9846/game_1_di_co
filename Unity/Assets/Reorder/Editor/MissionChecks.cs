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
            Check(m.Current == Actor.Lucid && m.Charge == 1, "initial state");
            Key(KeyCode.Return);
            yield return null;
            Check(m.Revision == 0, "empty confirm");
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
            Check(m.Selected == Move.None && m.DisplayOrder[2] == Actor.Warden, "cancel");
            Key(KeyCode.Alpha2);
            yield return null;
            Check(m.Target == Actor.Raven, "bypass");
            Pointer(EventType.MouseDown, 1690, 945);
            yield return null;
            Pointer(EventType.MouseUp, 1690, 945);
            yield return null;
            Check(m.Current == Actor.Aria && m.Charge == 0, "mouse confirm");
            Key(KeyCode.Return);
            yield return null;
            Check(m.Current == Actor.Aria, "no double submit");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(m.Current == Actor.Raven && m.CanSuppress, "mark");
            Key(KeyCode.Alpha1); Key(KeyCode.Return);
            yield return null;
            Check(m.Result == Outcome.Win, "rescue");
            Key(KeyCode.R);
            yield return null;
            Check(m.Current == Actor.Lucid && m.History.Count == 0 && m.Charge == 1, "restart");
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
            Pointer(EventType.MouseDown, 1610, 960);
            yield return null;
            Pointer(EventType.MouseUp, 1610, 960);
            yield return null;
            Check(m.Current == Actor.Lucid && m.Charge == 1, "mouse retry");
            Debug.Log("PASS REORDER Play checks: mouse, keys, preview, cancel, lock, rescue, closure, retry.");
        }
    }
}
