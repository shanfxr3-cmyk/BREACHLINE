using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GTA.Editor
{
    /// <summary>
    /// Enforces Samsung Galaxy A71 4G (Snapdragon 730 / Adreno 618) Android PlayerSettings,
    /// URP 2-cascade soft shadow / MSAA 2x / HDR configuration, ASTC 6x6 textures,
    /// GPU Instancing, and performs a full material & shader audit.
    /// </summary>
    public static class GTAProjectSetup
    {
        [MenuItem("Tools/GTA/Configure Galaxy A71 & Audit All")]
        public static void ConfigureAndAuditAll()
        {
            ConfigureAndroidPlayerSettings();
            ConfigureURPPipeline();
            ConfigureTexturesASTC6x6();
            ConfigureMaterialsInstancingAndAudit();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GTAProjectSetup] Galaxy A71 configuration and asset audit completed cleanly.");
        }

        public static void ConfigureAndroidPlayerSettings()
        {
            PlayerSettings.companyName = "GTAVerticalSlice";
            PlayerSettings.productName = "GTA_StreetSlice";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.gtaverticalslice.streetslice");

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.MTRendering = true;
        }

        public static void ConfigureURPPipeline()
        {
            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/GTA_URP_Asset.asset");
            if (urpAsset == null)
            {
                Debug.LogWarning("[GTAProjectSetup] GTA_URP_Asset.asset not found at Assets/Settings/GTA_URP_Asset.asset.");
                return;
            }

            urpAsset.supportsHDR = true;
            urpAsset.msaaSampleCount = 2;
            urpAsset.shadowCascadeCount = 2;
            urpAsset.mainLightShadowmapResolution = 2048;
            urpAsset.shadowDistance = 85f;
            urpAsset.useSRPBatcher = true;

            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/GTA_URP_Renderer.asset");
            if (rendererData != null)
            {
                if (rendererData.postProcessData == null)
                {
                    var ppData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                    if (ppData == null)
                    {
                        string[] ppGuids = AssetDatabase.FindAssets("t:PostProcessData");
                        if (ppGuids.Length > 0)
                            ppData = AssetDatabase.LoadAssetAtPath<PostProcessData>(AssetDatabase.GUIDToAssetPath(ppGuids[0]));
                    }
                    if (ppData != null)
                    {
                        rendererData.postProcessData = ppData;
                        EditorUtility.SetDirty(rendererData);
                    }
                }
            }

            GraphicsSettings.defaultRenderPipeline = urpAsset;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urpAsset;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            }
            QualitySettings.SetQualityLevel(Mathf.Min(2, QualitySettings.names.Length - 1), true);
            EditorUtility.SetDirty(urpAsset);
        }

        public static void ConfigureTexturesASTC6x6()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Textures" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool changed = false;
                if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
                if (importer.anisoLevel != 8) { importer.anisoLevel = 8; changed = true; }
                if (importer.maxTextureSize > 2048) { importer.maxTextureSize = 2048; changed = true; }

                var androidSettings = importer.GetPlatformTextureSettings("Android");
                if (!androidSettings.overridden ||
                    androidSettings.format != TextureImporterFormat.ASTC_6x6 ||
                    androidSettings.maxTextureSize > 2048)
                {
                    androidSettings.overridden = true;
                    androidSettings.maxTextureSize = 2048;
                    androidSettings.format = TextureImporterFormat.ASTC_6x6;
                    importer.SetPlatformTextureSettings(androidSettings);
                    changed = true;
                }

                if (changed) importer.SaveAndReimport();
            }
        }

        public static void ConfigureMaterialsInstancingAndAudit()
        {
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Materials" });
            var brokenMaterials = new List<string>();

            foreach (string guid in matGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                if (mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader" || mat.shader.name.Contains("HDRP"))
                {
                    brokenMaterials.Add($"{path} (shader: {(mat.shader != null ? mat.shader.name : "null")})");
                    continue;
                }

                if (!mat.enableInstancing && !path.EndsWith("GTA_GoldenHourSky.mat"))
                {
                    mat.enableInstancing = true;
                    EditorUtility.SetDirty(mat);
                }
            }

            if (brokenMaterials.Count > 0)
            {
                string msg = "[GTAProjectSetup] Broken/pink materials detected:\n - " + string.Join("\n - ", brokenMaterials);
                Debug.LogError(msg);
                if (Application.isBatchMode)
                    throw new System.InvalidOperationException(msg);
            }
            else
            {
                Debug.Log($"[GTAProjectSetup] Audited {matGuids.Length} materials: 0 broken/pink materials, GPU Instancing enabled.");
            }
        }
    }
}
