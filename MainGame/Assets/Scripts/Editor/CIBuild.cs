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
    /// Headless CI / Unity DevOps Android APK & signed AAB build entry points.
    /// Generates P1-P7 assets/level, runs P0 stabilization & reference audit, and exports Android builds.
    /// </summary>
    public static class CIBuild
    {
        private const string DefaultApkPath = "Builds/Android/Breachline.apk";
        private const string DefaultAabPath = "Builds/Android/Breachline.aab";
        private const string FallbackScenePath = TacticalLevelGenerator.ScenePath;

        [MenuItem("Tools/CI/Build Android APK")]
        public static void BuildAndroid()
        {
            RunAndroidBuild(buildAppBundle: HasArg("-buildAppBundle"));
        }

        [MenuItem("Tools/CI/Build Signed Android AAB")]
        public static void BuildAndroidAAB()
        {
            ConfigureAndroidKeystore();
            RunAndroidBuild(buildAppBundle: true);
        }

        private static void RunAndroidBuild(bool buildAppBundle)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                {
                    throw new InvalidOperationException("[CIBuild] Failed to switch active build target to Android. Ensure Android Build Support is installed.");
                }
            }

            EditorUserBuildSettings.buildAppBundle = buildAppBundle;
            CleanStaleExternalPipelineAssets();
            GTAProjectSetup.ConfigureAndAuditAll();
            if (!File.Exists(MainMenuGenerator.ScenePath))
                MainMenuGenerator.GenerateMenuScene();
            if (!File.Exists(TacticalLevelGenerator.ScenePath))
                TacticalLevelGenerator.GenerateLevel();
            MainMenuGenerator.RegisterAllBuildScenes();

            string defaultOut = buildAppBundle ? DefaultAabPath : DefaultApkPath;
            string outputPath = GetArgValue("-buildOutput", GetArgValue("-customBuildPath", defaultOut));
            bool isAab = buildAppBundle || HasArg("-buildAppBundle") ||
                         string.Equals(GetArgValue("-androidExportType", ""), "androidAppBundle", StringComparison.OrdinalIgnoreCase) ||
                         outputPath.EndsWith(".aab", StringComparison.OrdinalIgnoreCase);
            EditorUserBuildSettings.buildAppBundle = isAab;
            if (!outputPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) &&
                !outputPath.EndsWith(".aab", StringComparison.OrdinalIgnoreCase))
            {
                outputPath += isAab ? ".aab" : ".apk";
            }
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

        private static void CleanStaleExternalPipelineAssets()
        {
            if (!AssetDatabase.IsValidFolder("Assets/ExternalPacks"))
                return;

            string[] types = { "UniversalRenderPipelineGlobalSettings", "UniversalRenderPipelineAsset", "HDRenderPipelineAsset" };
            int removed = 0;
            foreach (string typeName in types)
            {
                string[] guids = AssetDatabase.FindAssets($"t:{typeName}", new[] { "Assets/ExternalPacks" });
                foreach (string guid in guids)
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                    if (!string.IsNullOrEmpty(assetPath) && AssetDatabase.DeleteAsset(assetPath))
                    {
                        removed++;
                        Debug.Log($"[CIBuild] Removed outdated external pipeline settings asset: {assetPath}");
                    }
                }
            }
            if (removed > 0)
                AssetDatabase.Refresh();
        }

        private static void ConfigureAndroidKeystore()
        {
            string ksPath = GetArgValue("-keystorePath", Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PATH") ?? string.Empty);
            string ksPass = GetArgValue("-keystorePass", Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASS") ?? string.Empty);
            string alias = GetArgValue("-keyaliasName", Environment.GetEnvironmentVariable("ANDROID_KEYALIAS_NAME") ?? string.Empty);
            string aliasPass = GetArgValue("-keyaliasPass", Environment.GetEnvironmentVariable("ANDROID_KEYALIAS_PASS") ?? string.Empty);

            if (!string.IsNullOrEmpty(ksPath) && File.Exists(ksPath))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ksPath;
                PlayerSettings.Android.keystorePass = ksPass;
                PlayerSettings.Android.keyaliasName = alias;
                PlayerSettings.Android.keyaliasPass = aliasPass;
                Debug.Log($"[CIBuild] Configured release keystore signing: {ksPath} (alias: {alias})");
            }
            else
            {
                PlayerSettings.Android.useCustomKeystore = false;
                Debug.LogWarning("[CIBuild] No custom keystore provided; building debug-signed AAB.");
            }
        }

        /// <summary>
        /// Pre-export hook compatible with Unity DevOps Build Automation.
        /// </summary>
        public static void PreExport()
        {
            Debug.Log("[CIBuild] Running PreExport setup, generators, and audit...");
            TacticalAssetGenerator.GenerateAll();
            MainMenuGenerator.GenerateMenuScene();
            TacticalLevelGenerator.GenerateLevel();
            GTAProjectSetup.ConfigureAndAuditAll();
            MainMenuGenerator.RegisterAllBuildScenes();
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
            if (report.summary.platform == BuildTarget.Android && !File.Exists("Assets/Settings/GTA_URP_Low.asset"))
            {
                GTAProjectSetup.ConfigureAndAuditAll();
            }
        }
    }
}
