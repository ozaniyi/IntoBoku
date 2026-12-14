using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// One-click Standalone Windows 64-bit prototype builder (Tools/Build Windows Prototype).
    /// Ensures MainGame.unity is index 0 and applies portrait 9:16 (540x960) windowed PlayerSettings.
    /// </summary>
    public static class PrototypeBuildTool
    {
        public const string MainGameScenePath = "Assets/_Project/Scenes/MainGame.unity";
        public const string OutputDirectory = "Builds/Win64";
        public const string OutputExecutableName = "Min-Ho.exe";

        [MenuItem("Tools/Build Windows Prototype")]
        public static void BuildWindowsPrototypeMenu()
        {
            BuildWindowsPrototype();
        }

        public static BuildReport BuildWindowsPrototype()
        {
            ApplyPrototypePlayerSettings();
            EnsureMainGameInBuildSettings();

            string outputPath = Path.Combine(OutputDirectory, OutputExecutableName);
            Directory.CreateDirectory(OutputDirectory);

            BuildPlayerOptions buildOptions = new BuildPlayerOptions
            {
                scenes = new[] { MainGameScenePath },
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[PrototypeBuildTool] Build SUCCEEDED: {Path.GetFullPath(outputPath)} " +
                          $"({summary.totalSize / (1024f * 1024f):0.0} MB, {summary.totalTime.TotalSeconds:0.0}s, " +
                          $"Errors: {summary.totalErrors}, Warnings: {summary.totalWarnings})");
            }
            else
            {
                Debug.LogError($"[PrototypeBuildTool] Build FAILED ({summary.result}) — Errors: {summary.totalErrors}");
            }

            return report;
        }

        public static void ApplyPrototypePlayerSettings()
        {
            PlayerSettings.productName = "Min-Ho";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.resizableWindow = false;
            PlayerSettings.defaultIsNativeResolution = false;
        }

        public static void EnsureMainGameInBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(MainGameScenePath, true)
            };

            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (!string.IsNullOrEmpty(existing.path) && existing.path != MainGameScenePath)
                {
                    scenes.Add(existing);
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
