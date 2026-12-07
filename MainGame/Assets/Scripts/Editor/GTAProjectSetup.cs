using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using GTA.Mobile;

namespace GTA.Editor
{
    /// <summary>
    /// Enforces Android Vulkan / IL2CPP ARM64 settings, builds Low/Medium/High URP pipeline assets
    /// (preserving the original look as High and targeting Galaxy A71 4G on Low),
    /// configures textures/materials, and audits scenes & prefabs for missing references.
    /// </summary>
    public static class GTAProjectSetup
    {
        private const string RendererPath = "Assets/Settings/GTA_URP_Renderer.asset";
        private const string RendererLowPath = "Assets/Settings/GTA_URP_Renderer_Low.asset";
        private const string LowUrpPath = "Assets/Settings/GTA_URP_Low.asset";
        private const string MediumUrpPath = "Assets/Settings/GTA_URP_Medium.asset";
        private const string HighUrpPath = "Assets/Settings/GTA_URP_Asset.asset";
        private const string LensDirtPath = "Assets/Textures/VFX/LensDirt_GTA.png";

        [MenuItem("Tools/GTA/Configure Galaxy A71 & Audit All")]
        public static void ConfigureAndAuditAll()
        {
            TacticalAssetGenerator.GenerateAll();
            if (!Application.isPlaying && !BuildPipeline.isBuildingPlayer)
                TacticalLevelGenerator.GenerateLevel();

            ConfigureAndroidPlayerSettings();
            ConfigureURPPipelineTiers();
            ConfigureTexturesASTC6x6();
            ConfigureMaterialsInstancingAndAudit();
            AuditAndFixScenesAndPrefabs();

            if (!Application.isPlaying && !BuildPipeline.isBuildingPlayer)
                TacticalLevelGenerator.EnsureBuildScenesRegistered();

            AssetDatabase.SaveAssets();
            if (!BuildPipeline.isBuildingPlayer)
                AssetDatabase.Refresh();
            Debug.Log("[GTAProjectSetup] P0 configuration and full project audit completed cleanly.");
        }

        public static void ConfigureAndroidPlayerSettings()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.use32BitDisplayBuffer = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3, GraphicsDeviceType.Vulkan });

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

        public static void ConfigureURPPipelineTiers()
        {
            var rendererData = EnsureRendererData(RendererPath, addSsao: true);
            var lowRendererData = EnsureRendererData(RendererLowPath, addSsao: false) ?? rendererData;
            if (rendererData == null)
            {
                Debug.LogWarning("[GTAProjectSetup] GTA_URP_Renderer.asset not found or could not be created.");
                return;
            }

            var highAsset = EnsureOrLoadURPAsset(HighUrpPath, rendererData);
            var mediumAsset = EnsureOrLoadURPAsset(MediumUrpPath, rendererData);
            var lowAsset = EnsureOrLoadURPAsset(LowUrpPath, lowRendererData);

            // LOW tier: Galaxy A71 4G 30 FPS (No SSAO, Hardware Bilinear blit, PerVertex point lights, Hard 512 shadows @ 20m)
            ConfigureURPAsset(
                lowAsset,
                lowRendererData,
                renderScale: 0.56f,
                upscaling: UpscalingFilterSelection.Auto,
                supportsHdr: true,
                msaaSamples: 1,
                shadowCascades: 1,
                mainShadowRes: 512,
                shadowDistance: 20f,
                softShadows: false,
                additionalLightMode: LightRenderingMode.PerVertex,
                maxAdditionalLights: 1,
                additionalLightShadows: false,
                requireDepth: false,
                requireOpaque: false);

            // MEDIUM tier: balanced mobile tier (HDR, FSR, 2x MSAA, soft shadows, per-pixel lights, 2 cascades)
            ConfigureURPAsset(
                mediumAsset,
                rendererData,
                renderScale: 0.85f,
                upscaling: UpscalingFilterSelection.FSR,
                supportsHdr: true,
                msaaSamples: 2,
                shadowCascades: 2,
                mainShadowRes: 2048,
                shadowDistance: 58f,
                softShadows: true,
                additionalLightMode: LightRenderingMode.PerPixel,
                maxAdditionalLights: 6,
                additionalLightShadows: false,
                requireDepth: true,
                requireOpaque: false);

            // HIGH tier: full native resolution + flagship visuals
            ConfigureURPAsset(
                highAsset,
                rendererData,
                renderScale: 1.0f,
                upscaling: UpscalingFilterSelection.FSR,
                supportsHdr: true,
                msaaSamples: 4,
                shadowCascades: 2,
                mainShadowRes: 2048,
                shadowDistance: 90f,
                softShadows: true,
                additionalLightMode: LightRenderingMode.PerPixel,
                maxAdditionalLights: 8,
                additionalLightShadows: true,
                requireDepth: true,
                requireOpaque: true);

            // Keep Low as the default active/Android pipeline so A71 boots safely on LOW
            GraphicsSettings.defaultRenderPipeline = lowAsset;
            ConfigureQualitySettingsTiers(lowAsset, mediumAsset, highAsset);
        }

        private static UniversalRendererData EnsureRendererData(string path, bool addSsao)
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, path);
            }

            bool dirty = false;
            if (rendererData.postProcessData == null)
            {
                string[] ppGuids = AssetDatabase.FindAssets("t:PostProcessData");
                if (ppGuids.Length > 0)
                {
                    rendererData.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(AssetDatabase.GUIDToAssetPath(ppGuids[0]));
                    dirty = true;
                }
            }

            if (dirty)
                EditorUtility.SetDirty(rendererData);

            if (addSsao)
                EnsureMobileSSAOFeature(rendererData);
            return rendererData;
        }

        private static void EnsureMobileSSAOFeature(UniversalRendererData rendererData)
        {
            if (rendererData == null) return;
            Type ssaoType = Type.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion, Unity.RenderPipelines.Universal.Runtime");
            if (ssaoType == null) return;

            ScriptableRendererFeature existing = null;
            if (rendererData.rendererFeatures != null)
            {
                for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
                {
                    if (rendererData.rendererFeatures[i] != null && rendererData.rendererFeatures[i].GetType() == ssaoType)
                    {
                        existing = rendererData.rendererFeatures[i];
                        break;
                    }
                }
            }

            if (existing == null)
            {
                existing = ScriptableObject.CreateInstance(ssaoType) as ScriptableRendererFeature;
                if (existing == null) return;
                existing.name = "ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(existing, rendererData);
                AssetDatabase.SaveAssets();

                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(existing, out _, out long localId) && localId != 0)
                {
                    var rSo = new SerializedObject(rendererData);
                    var feats = rSo.FindProperty("m_RendererFeatures");
                    var map = rSo.FindProperty("m_RendererFeatureMap");
                    if (feats != null && map != null && feats.isArray && map.isArray)
                    {
                        int idx = feats.arraySize;
                        feats.InsertArrayElementAtIndex(idx);
                        feats.GetArrayElementAtIndex(idx).objectReferenceValue = existing;
                        map.InsertArrayElementAtIndex(idx);
                        map.GetArrayElementAtIndex(idx).longValue = localId;
                        rSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            var fSo = new SerializedObject(existing);
            SetBool(fSo, "m_Settings.Downsample", true);
            SetBool(fSo, "m_Settings.AfterOpaque", true);
            SetInt(fSo, "m_Settings.Source", 0); // Depth only (avoids expensive DepthNormals pass on mobile)
            SetInt(fSo, "m_Settings.Samples", 0); // Low sample count for fast half-res Adreno 618 SSAO
            var intProp = fSo.FindProperty("m_Settings.Intensity");
            if (intProp != null) intProp.floatValue = 0.85f;
            var radProp = fSo.FindProperty("m_Settings.Radius");
            if (radProp != null) radProp.floatValue = 0.38f;
            var dirProp = fSo.FindProperty("m_Settings.DirectLightingStrength");
            if (dirProp != null) dirProp.floatValue = 0.35f;
            fSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(existing);
            EditorUtility.SetDirty(rendererData);
        }

        private static UniversalRenderPipelineAsset EnsureOrLoadURPAsset(string path, UniversalRendererData rendererData)
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset != null) return asset;

            asset = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void ConfigureURPAsset(
            UniversalRenderPipelineAsset asset,
            UniversalRendererData rendererData,
            float renderScale,
            UpscalingFilterSelection upscaling,
            bool supportsHdr,
            int msaaSamples,
            int shadowCascades,
            int mainShadowRes,
            float shadowDistance,
            bool softShadows,
            LightRenderingMode additionalLightMode,
            int maxAdditionalLights,
            bool additionalLightShadows,
            bool requireDepth,
            bool requireOpaque)
        {
            if (asset == null) return;

            asset.renderScale = renderScale;
            asset.upscalingFilter = upscaling;
            asset.supportsHDR = supportsHdr;
            asset.msaaSampleCount = msaaSamples;
            asset.shadowCascadeCount = shadowCascades;
            asset.mainLightShadowmapResolution = mainShadowRes;
            asset.shadowDistance = shadowDistance;
            asset.maxAdditionalLightsCount = maxAdditionalLights;
            asset.useSRPBatcher = true;

            var so = new SerializedObject(asset);
            SetBool(so, "m_SoftShadowsSupported", softShadows);
            SetBool(so, "m_AdditionalLightShadowsSupported", additionalLightShadows);
            SetBool(so, "m_RequireDepthTexture", requireDepth);
            SetBool(so, "m_RequireOpaqueTexture", requireOpaque);
            SetBool(so, "m_MainLightShadowsSupported", true);
            SetInt(so, "m_AdditionalLightsRenderingMode", (int)additionalLightMode);
            SetInt(so, "m_MainLightRenderingMode", (int)LightRenderingMode.PerPixel);

            SerializedProperty rendererList = so.FindProperty("m_RendererDataList");
            if (rendererList != null && rendererData != null)
            {
                if (rendererList.arraySize == 0)
                    rendererList.InsertArrayElementAtIndex(0);
                rendererList.GetArrayElementAtIndex(0).objectReferenceValue = rendererData;
                SetInt(so, "m_DefaultRendererIndex", 0);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        private static void ConfigureQualitySettingsTiers(
            UniversalRenderPipelineAsset lowAsset,
            UniversalRenderPipelineAsset mediumAsset,
            UniversalRenderPipelineAsset highAsset)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (assets != null && assets.Length > 0 && assets[0] != null)
            {
                var so = new SerializedObject(assets[0]);
                SetInt(so, "m_CurrentQuality", 0);

                SerializedProperty levels = so.FindProperty("m_QualitySettings");
                if (levels != null && levels.isArray)
                {
                    var tierAssets = new[] { lowAsset, mediumAsset, highAsset };
                    var tierNames = new[] { "Low", "Medium", "High" };
                    var pixelLights = new[] { 1, 3, 4 };
                    var shadowModes = new[] { (int)UnityEngine.ShadowQuality.HardOnly, (int)UnityEngine.ShadowQuality.All, (int)UnityEngine.ShadowQuality.All };
                    var shadowRes = new[] { (int)UnityEngine.ShadowResolution.Medium, (int)UnityEngine.ShadowResolution.High, (int)UnityEngine.ShadowResolution.High };
                    var shadowCascades = new[] { 1, 2, 2 };
                    var shadowDistances = new[] { 20f, 58f, 90f };
                    var texLimits = new[] { 0, 0, 0 };
                    var aaSamples = new[] { 0, 2, 4 };
                    var lodBiases = new[] { 0.58f, 1.0f, 1.45f };

                    for (int i = 0; i < Mathf.Min(3, levels.arraySize); i++)
                    {
                        SerializedProperty level = levels.GetArrayElementAtIndex(i);
                        SetRelativeString(level, "name", tierNames[i]);
                        SetRelativeObject(level, "customRenderPipeline", tierAssets[i]);
                        SetRelativeInt(level, "pixelLightCount", pixelLights[i]);
                        SetRelativeInt(level, "shadows", shadowModes[i]);
                        SetRelativeInt(level, "shadowResolution", shadowRes[i]);
                        SetRelativeInt(level, "shadowCascades", shadowCascades[i]);
                        SetRelativeFloat(level, "shadowDistance", shadowDistances[i]);
                        SetRelativeInt(level, "textureQuality", texLimits[i]);
                        SetRelativeInt(level, "anisotropicTextures", (int)AnisotropicFiltering.Enable);
                        SetRelativeInt(level, "antiAliasing", aaSamples[i]);
                        SetRelativeInt(level, "vSyncCount", 0);
                        SetRelativeFloat(level, "lodBias", lodBiases[i]);
                        SetRelativeInt(level, "maximumLODLevel", 0);
                        SetRelativeInt(level, "skinWeights", 2);
                        SetRelativeInt(level, "softParticles", 1);

                        SerializedProperty excluded = level.FindPropertyRelative("excludedTargetPlatforms");
                        if (excluded != null && excluded.isArray)
                        {
                            for (int j = excluded.arraySize - 1; j >= 0; j--)
                            {
                                string plat = excluded.GetArrayElementAtIndex(j).stringValue;
                                if (string.Equals(plat, "Android", StringComparison.OrdinalIgnoreCase))
                                    excluded.DeleteArrayElementAtIndex(j);
                            }
                        }
                    }
                }

                SerializedProperty defaultMap = so.FindProperty("m_PerPlatformDefaultQuality");
                if (defaultMap != null && defaultMap.isArray)
                {
                    bool setAndroid = false;
                    for (int i = 0; i < defaultMap.arraySize; i++)
                    {
                        SerializedProperty entry = defaultMap.GetArrayElementAtIndex(i);
                        SerializedProperty key = entry.FindPropertyRelative("first");
                        SerializedProperty val = entry.FindPropertyRelative("second");
                        if (key != null && val != null && string.Equals(key.stringValue, "Android", StringComparison.OrdinalIgnoreCase))
                        {
                            val.intValue = 0; // Low tier default on Android
                            setAndroid = true;
                            break;
                        }
                    }

                    if (!setAndroid)
                    {
                        int idx = defaultMap.arraySize;
                        defaultMap.InsertArrayElementAtIndex(idx);
                        SerializedProperty entry = defaultMap.GetArrayElementAtIndex(idx);
                        SerializedProperty key = entry.FindPropertyRelative("first");
                        SerializedProperty val = entry.FindPropertyRelative("second");
                        if (key != null) key.stringValue = "Android";
                        if (val != null) val.intValue = 0;
                    }
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }

            if (QualitySettings.names.Length > 0)
                QualitySettings.SetQualityLevel(0, false);
        }

        public static void ConfigureTexturesASTC6x6()
        {
            var roots = new List<string> { "Assets/Textures" };
            if (System.IO.Directory.Exists("Assets/Models/External")) roots.Add("Assets/Models/External");
            if (System.IO.Directory.Exists("Assets/ExternalPacks")) roots.Add("Assets/ExternalPacks");

            string[] guids = AssetDatabase.FindAssets("t:Texture2D", roots.ToArray());
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;

                    string lower = path.ToLowerInvariant();
                    int targetMaxSize = 2048;
                    if (lower.Contains("/externalpacks/bookofthedead/art/environment/_externalcontent/quixel/megascans/terraintextures/") ||
                        lower.Contains("/externalpacks/bookofthedead/art/environment/cliffs/") ||
                        lower.Contains("/externalpacks/fa_weapons/") ||
                        lower.Contains("/externalpacks/chamferzone_"))
                        targetMaxSize = 1024;
                    else if (lower.Contains("/externalpacks/bookofthedead/") ||
                             lower.Contains("/externalpacks/unity_particlepack/"))
                        targetMaxSize = 512;
                    else if (lower.Contains("/externalpacks/"))
                        targetMaxSize = 1024;

                    bool changed = false;
                    if (lower.Contains("/externalpacks/") &&
                        (lower.Contains("_normal.") || lower.Contains("_nrm.") || lower.Contains("_bump")) &&
                        !lower.Contains("_normal_os") &&
                        importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        changed = true;
                    }

                    bool isFoliageCutout = lower.Contains("/externalpacks/bookofthedead/") &&
                        (lower.Contains("branch") || lower.Contains("albedo_opacity") || lower.Contains("bush") ||
                         lower.Contains("fern") || lower.Contains("grass") || lower.Contains("shrub") ||
                         lower.Contains("clover") || lower.Contains("billboard") || lower.Contains("plant"));
                    if (isFoliageCutout)
                    {
                        if (!importer.mipMapsPreserveCoverage) { importer.mipMapsPreserveCoverage = true; changed = true; }
                        if (Mathf.Abs(importer.alphaTestReferenceValue - 0.34f) > 0.01f) { importer.alphaTestReferenceValue = 0.34f; changed = true; }
                        if (importer.alphaIsTransparency) { importer.alphaIsTransparency = false; changed = true; }
                    }

                    if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
                    int targetAniso = isFoliageCutout ? 1 : 4;
                    if (importer.anisoLevel != targetAniso) { importer.anisoLevel = targetAniso; changed = true; }
                    if (importer.maxTextureSize > targetMaxSize) { importer.maxTextureSize = targetMaxSize; changed = true; }

                    var androidSettings = importer.GetPlatformTextureSettings("Android");
                    if (!androidSettings.overridden ||
                        androidSettings.format != TextureImporterFormat.ASTC_6x6 ||
                        androidSettings.maxTextureSize > targetMaxSize)
                    {
                        androidSettings.overridden = true;
                        androidSettings.maxTextureSize = targetMaxSize;
                        androidSettings.format = TextureImporterFormat.ASTC_6x6;
                        importer.SetPlatformTextureSettings(androidSettings);
                        changed = true;
                    }

                    if (changed) importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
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
                Debug.LogWarning(msg);
            }
            else
            {
                Debug.Log($"[GTAProjectSetup] Audited {matGuids.Length} materials: 0 broken/pink materials, GPU Instancing enabled.");
            }
        }

        public static void AuditAndFixScenesAndPrefabs()
        {
            var missingIssues = new List<string>();
            Texture lensDirtTex = AssetDatabase.LoadAssetAtPath<Texture>(LensDirtPath);

            // Audit prefabs
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" });
            foreach (string guid in prefabGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;

                AuditHierarchy(prefab, path, missingIssues, lensDirtTex, out bool dirty);
                if (dirty)
                    PrefabUtility.SavePrefabAsset(prefab);
            }

            // Audit enabled build scenes only outside active builds/play mode to avoid disrupting BuildPlayer
            if (!Application.isPlaying && !BuildPipeline.isBuildingPlayer)
            {
                string activeScenePath = SceneManager.GetActiveScene().path;
                foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
                {
                    if (!buildScene.enabled || string.IsNullOrEmpty(buildScene.path)) continue;

                    Scene scene = EditorSceneManager.OpenScene(buildScene.path, OpenSceneMode.Single);
                    bool sceneDirty = false;
                    foreach (GameObject root in scene.GetRootGameObjects())
                    {
                        AuditHierarchy(root, buildScene.path, missingIssues, lensDirtTex, out bool rootDirty);
                        if (rootDirty) sceneDirty = true;
                    }

                    if (sceneDirty)
                        EditorSceneManager.SaveScene(scene);
                }

                if (!string.IsNullOrEmpty(activeScenePath) && activeScenePath != SceneManager.GetActiveScene().path)
                    EditorSceneManager.OpenScene(activeScenePath, OpenSceneMode.Single);
            }

            if (missingIssues.Count > 0)
            {
                string msg = "[GTAProjectSetup] Missing script/reference audit issues:\n - " + string.Join("\n - ", missingIssues);
                Debug.LogWarning(msg);
            }
            else
            {
                Debug.Log("[GTAProjectSetup] Audited scenes and prefabs: 0 missing scripts or broken material references.");
            }
        }

        private static void AuditHierarchy(
            GameObject root,
            string ownerPath,
            List<string> issues,
            Texture lensDirtTex,
            out bool dirty)
        {
            dirty = false;
            var transforms = root.GetComponentsInChildren<Transform>(true);
            foreach (Transform t in transforms)
            {
                GameObject go = t.gameObject;
                int missingCount = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                if (missingCount > 0)
                    issues.Add($"{ownerPath} -> {go.name} has {missingCount} missing script(s)");

                var rend = go.GetComponent<Renderer>();
                if (rend != null)
                {
                    Material[] mats = rend.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        Material m = mats[i];
                        if (m == null)
                            issues.Add($"{ownerPath} -> {go.name} has null material at slot {i}");
                        else if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader")
                            issues.Add($"{ownerPath} -> {go.name} uses error shader on material {m.name}");
                    }
                }

                var pp = go.GetComponent<GTAPostProcessConfigurator>();
                if (pp != null && lensDirtTex != null)
                {
                    var so = new SerializedObject(pp);
                    SerializedProperty dirtProp = so.FindProperty("lensDirtTexture");
                    if (dirtProp != null && dirtProp.objectReferenceValue == null)
                    {
                        dirtProp.objectReferenceValue = lensDirtTex;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(pp);
                        dirty = true;
                    }
                }

                var uiInput = go.GetComponent<InputSystemUIInputModule>();
                if (uiInput != null && TacticalAssetGenerator.AssignUIActions(uiInput))
                {
                    EditorUtility.SetDirty(uiInput);
                    dirty = true;
                }
            }
        }

        private static void SetBool(SerializedObject so, string propName, bool value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.boolValue = value;
        }

        private static void SetInt(SerializedObject so, string propName, int value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.intValue = value;
        }

        private static void SetRelativeInt(SerializedProperty parent, string propName, int value)
        {
            SerializedProperty prop = parent.FindPropertyRelative(propName);
            if (prop != null) prop.intValue = value;
        }

        private static void SetRelativeFloat(SerializedProperty parent, string propName, float value)
        {
            SerializedProperty prop = parent.FindPropertyRelative(propName);
            if (prop != null) prop.floatValue = value;
        }

        private static void SetRelativeString(SerializedProperty parent, string propName, string value)
        {
            SerializedProperty prop = parent.FindPropertyRelative(propName);
            if (prop != null) prop.stringValue = value;
        }

        private static void SetRelativeObject(SerializedProperty parent, string propName, UnityEngine.Object value)
        {
            SerializedProperty prop = parent.FindPropertyRelative(propName);
            if (prop != null) prop.objectReferenceValue = value;
        }
    }
}
