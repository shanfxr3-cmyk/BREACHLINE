using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GTA.Editor
{
    /// <summary>
    /// Headless CI / Unity DevOps Android build entry points and pre-build validation hook.
    /// </summary>
    public static class CIBuild
    {
        private const string DefaultOutputPath = "Builds/Android/StreetSlice.apk";
        private const string FallbackScenePath = "Assets/Scenes/GTA_StreetSlice.unity";

        [MenuItem("Tools/CI/Build Android APK")]
        public static void BuildAndroid()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                {
                    throw new InvalidOperationException("[CIBuild] Failed to switch active build target to Android. Ensure Android Build Support is installed.");
                }
            }

            EditorUserBuildSettings.buildAppBundle = HasArg("-buildAppBundle");
            GTAProjectSetup.ConfigureAndAuditAll();

            string outputPath = GetArgValue("-buildOutput", DefaultOutputPath);
            string outputDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
                Directory.CreateDirectory(outputDir);

            string[] scenes = CollectBuildScenes();
            if (scenes.Length == 0)
                throw new InvalidOperationException("[CIBuild] No scenes found to build.");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };

            Debug.Log($"[CIBuild] Starting Android build -> {outputPath} ({scenes.Length} scene(s), AAB={EditorUserBuildSettings.buildAppBundle})");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                string err = $"[CIBuild] Android build failed: {summary.result} (errors: {summary.totalErrors}, warnings: {summary.totalWarnings})";
                Debug.LogError(err);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw new InvalidOperationException(err);
            }

            double sizeMb = summary.totalSize / (1024.0 * 1024.0);
            Debug.Log($"[CIBuild] Android build succeeded: {outputPath} ({sizeMb:F2} MB) in {summary.totalTime.TotalSeconds:F1}s");
        }

        /// <summary>
        /// Pre-export hook compatible with Unity DevOps Build Automation.
        /// </summary>
        public static void PreExport()
        {
            Debug.Log("[CIBuild] Running PreExport setup and audit...");
            GTAProjectSetup.ConfigureAndAuditAll();
        }

        private static string[] CollectBuildScenes()
        {
            var list = new List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && !string.IsNullOrEmpty(scene.path) && File.Exists(scene.path))
                    list.Add(scene.path);
            }

            if (list.Count == 0 && File.Exists(FallbackScenePath))
                list.Add(FallbackScenePath);

            return list.ToArray();
        }

        private static string GetArgValue(string flag, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }
            return fallback;
        }

        private static bool HasArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }

    internal sealed class CIBuildPreprocessor : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.Android)
            {
                GTAProjectSetup.ConfigureAndAuditAll();
            }
        }
    }
}
