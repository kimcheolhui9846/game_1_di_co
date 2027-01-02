using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Reorder.Editor
{
    // Build-Windows.ps1 copies this into the temporary project's Editor folder only.
    public static class WindowsPlayer
    {
        public static void Build()
        {
            const string scene = "Assets/Reorder/Scenes/FirstOperation.unity";
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length != 1 || !scenes[0].enabled || scenes[0].path != scene || !File.Exists(scene))
                throw new InvalidOperationException("Expected FirstOperation as the only enabled scene.");

            PlayerSettings.companyName = "REORDER";
            PlayerSettings.productName = "REORDER";
            PlayerSettings.bundleVersion = "0.12.0";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { scene },
                locationPathName = Path.GetFullPath("Player/REORDER.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report == null || report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0)
                throw new InvalidOperationException("Windows x64 player build failed. See build.log for details.");

            Debug.Log($"PASS REORDER Windows x64 build, warnings={report.summary.totalWarnings}");
        }
    }
}
