using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using TacticalFPS;

namespace GTA.Editor
{
    /// <summary>
    /// Dedicated Editor baker for the Sketchfab Arm3 FPS hands + modular Adaptive Combat Rifle (ACR):
    /// - Caps & configures all 4K textures for mobile Adreno 618 (1024/512) with proper URP Normal/Linear flags
    /// - Packs Metallic + Roughness into URP _MetallicGlossMap PNGs and binds Albedo, Normal, AO, ScopeOpacity & Scope_emissive
    /// - Splits ACR_Suppressor and transparent/emissive ACR_ScopeLens as animated child SkinnedMeshRenderers on the Arm3 armature
    /// - Mounts Bullet, Bullet001, Bullet002 onto the animated Pmag bone so rounds appear in reload/inspect
    /// - Builds Arm3_ACR_Controller.controller from all 8 native Arm3 FBX animations and saves Arm3_ACR_Viewmodel.prefab
    /// </summary>
    public static class Arm3ViewmodelBaker
    {
        public const string Arm3FbxPath = "Assets/Models/External/FPSAnims/source/Arm3.fbx";
        public const string ModelFbxPath = "Assets/Models/External/FPSRifle/source/model/model.FBX";
        public const string MatFolder = "Assets/Resources/Materials/FPSViewmodel";
        public const string MeshFolder = "Assets/Resources/Weapons/Meshes_Arm3";
        public const string PrefabOutPath = "Assets/Resources/Weapons/Arm3_ACR_Viewmodel.prefab";
        public const string ControllerOutPath = "Assets/Resources/Weapons/Arm3_ACR_Controller.controller";
        public const string ShowcaseOutPath = "Assets/Resources/Models/External/ACR_FullShowcase.prefab";

        private static readonly string[] TexSearchRoots =
        {
            "Assets/Models/External/FPSAnims/textures",
            "Assets/Models/External/FPSRifle/textures",
            "Assets/Models/External/FPSRifle/source/model/textures"
        };

        public static void BakeAll()
        {
            if (!File.Exists(Arm3FbxPath))
            {
                Debug.Log("[Arm3ViewmodelBaker] Arm3.fbx not present; skipping dedicated FPS ACR bake.");
                return;
            }

            EnsureFolder("Assets/Resources", "Weapons");
            EnsureFolder("Assets/Resources/Weapons", "Meshes_Arm3");
            EnsureFolder("Assets/Resources", "Materials");
            EnsureFolder("Assets/Resources/Materials", "FPSViewmodel");
            EnsureFolder("Assets/Resources", "Models");
            EnsureFolder("Assets/Resources/Models", "External");

            ConfigureSourceTextures();
            var mats = BuildPbrMaterials(out Texture2D scopeOpacityTex);

            ConfigureArm3Fbx(mats);
            ConfigureShowcaseFbx(mats);

            BuildAnimatorController(out AnimatorController controller, out float reloadDuration);
            BakeShowcasePrefab(mats);
            BakeArm3ViewmodelPrefab(mats, scopeOpacityTex, controller, reloadDuration);

            Debug.Log("[Arm3ViewmodelBaker] Baked Arm3_ACR_Viewmodel, AnimatorController (8 clips), PBR materials, Scope lens, Suppressor, and Pmag bullets.");
        }

        private static void ConfigureSourceTextures()
        {
            var roots = new List<string>();
            foreach (string r in TexSearchRoots)
            {
                if (Directory.Exists(r)) roots.Add(r);
            }
            if (roots.Count == 0) return;

            string[] guids = AssetDatabase.FindAssets("t:Texture2D", roots.ToArray());
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;

                string low = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                bool isNormal = low.Contains("normal");
                bool isLinear = isNormal || low.Contains("roughness") || low.Contains("metallic") ||
                                low.Contains("ao") || low.Contains("opacity");

                int targetSize = (low.Contains("armcolor") || low.Contains("armnormal") ||
                                  low.Contains("rifle_") || low.Contains("scopeopacity") ||
                                  low.Contains("scope_albedo") || low.Contains("scope_emissive"))
                    ? 1024 : 512;

                TextureImporterType wantType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool wantSrgb = !isLinear;

                bool dirty = ti.textureType != wantType ||
                             ti.sRGBTexture != wantSrgb ||
                             ti.maxTextureSize != targetSize ||
                             !ti.mipmapEnabled ||
                             ti.textureCompression != TextureImporterCompression.Compressed;

                if (dirty)
                {
                    ti.textureType = wantType;
                    ti.sRGBTexture = wantSrgb;
                    ti.maxTextureSize = targetSize;
                    ti.mipmapEnabled = true;
                    ti.textureCompression = TextureImporterCompression.Compressed;
                    ti.SaveAndReimport();
                }
            }
        }

        private struct FpsMaterials
        {
            public Material Arms;
            public Material Rifle;
            public Material Pmag;
            public Material Foregrip;
            public Material Silencer;
            public Material ScopeBody;
            public Material ScopeLens;
        }

        private static FpsMaterials BuildPbrMaterials(out Texture2D scopeOpacityTex)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            scopeOpacityTex = FindTex("ScopeOpacity");

            var mats = new FpsMaterials
            {
                Arms = CreateOrUpdateLitMat("Mat_Arm3_Hands", urpLit,
                    FindTex("armColor"), FindTex("armNormal"), null, FindTex("armRoughness"), FindTex("armAO"),
                    metallicFallback: 0.04f, bumpScale: 0.9f, emission: null, emissionColor: Color.black, alphaTex: null, transparent: false),
                Rifle = CreateOrUpdateLitMat("Mat_ACR_Rifle", urpLit,
                    FindTex("Rifle_albedo"), FindTex("Rifle_normal"), FindTex("Rifle_metallic"), FindTex("Rifle_roughness"), FindTex("Rifle_AO"),
                    metallicFallback: 0.72f, bumpScale: 0.85f, emission: null, emissionColor: Color.black, alphaTex: null, transparent: false),
                Pmag = CreateOrUpdateLitMat("Mat_ACR_Pmag", urpLit,
                    FindTex("Pmag_albedo"), FindTex("Pmag_normal"), FindTex("Pmag_metallic"), FindTex("Pmag_roughness"), FindTex("Pmag_AO"),
                    metallicFallback: 0.18f, bumpScale: 0.8f, emission: null, emissionColor: Color.black, alphaTex: null, transparent: false),
                Foregrip = CreateOrUpdateLitMat("Mat_ACR_Foregrip", urpLit,
                    FindTex("Foregrip_albedo"), FindTex("Foregrip_normal"), FindTex("Foregrip_metallic"), FindTex("Foregrip_roughness"), FindTex("Foregrip_AO"),
                    metallicFallback: 0.12f, bumpScale: 0.8f, emission: null, emissionColor: Color.black, alphaTex: null, transparent: false),
                Silencer = CreateOrUpdateLitMat("Mat_ACR_Silencer", urpLit,
                    FindTex("Silencer_albedo"), FindTex("Silencer_normal"), FindTex("Silencer_metallic"), FindTex("Silencer_roughness"), FindTex("Silencer_AO"),
                    metallicFallback: 0.75f, bumpScale: 0.85f, emission: null, emissionColor: Color.black, alphaTex: null, transparent: false),
                ScopeBody = CreateOrUpdateLitMat("Mat_ACR_ScopeBody", urpLit,
                    FindTex("Scope_albedo"), FindTex("ACRSketchfab_Scope_Normal", "Scope_normal"), FindTex("Scope_metallic"), FindTex("Scope_roughness"), FindTex("Scope_AO"),
                    metallicFallback: 0.75f, bumpScale: 0.85f, emission: null, emissionColor: Color.black, alphaTex: null, transparent: false),
                ScopeLens = CreateOrUpdateLitMat("Mat_ACR_ScopeLens", urpLit,
                    FindTex("Scope_albedo"), null, null, null, null,
                    metallicFallback: 0.05f, bumpScale: 0f,
                    emission: FindTex("Scope_emissive"), emissionColor: new Color(5.5f, 5.5f, 5.5f, 1f),
                    alphaTex: scopeOpacityTex, transparent: true)
            };

            return mats;
        }

        private static Material CreateOrUpdateLitMat(
            string matName,
            Shader shader,
            Texture2D albedo,
            Texture2D normal,
            Texture2D metallic,
            Texture2D roughness,
            Texture2D ao,
            float metallicFallback,
            float bumpScale,
            Texture2D emission,
            Color emissionColor,
            Texture2D alphaTex,
            bool transparent)
        {
            string matPath = $"{MatFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            Texture2D baseMapOut = albedo;
            if (transparent && alphaTex != null)
                baseMapOut = BuildTransparentBaseMap($"{MatFolder}/Tex_{matName}_LensAlpha.png", albedo, alphaTex);

            mat.SetTexture("_BaseMap", baseMapOut);
            mat.SetColor("_BaseColor", transparent ? new Color(0.85f, 0.94f, 1.0f, 0.26f) : Color.white);

            if (normal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", bumpScale);
            }
            else
            {
                mat.DisableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", null);
            }

            if (metallic != null || roughness != null)
            {
                Texture2D packed = PackMetallicSmoothness($"{MatFolder}/Tex_{matName}_MetSmooth.png", metallic, roughness, metallicFallback);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", packed);
                mat.SetFloat("_Metallic", 1f);
                mat.SetFloat("_Smoothness", 1f);
            }
            else
            {
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", null);
                mat.SetFloat("_Metallic", metallicFallback);
                mat.SetFloat("_Smoothness", transparent ? 0.92f : 0.45f);
            }

            if (ao != null)
            {
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetFloat("_OcclusionStrength", 0.72f);
            }
            else
            {
                mat.SetTexture("_OcclusionMap", null);
            }

            if (emission != null)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", emission);
                mat.SetColor("_EmissionColor", emissionColor);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", null);
                mat.SetColor("_EmissionColor", Color.black);
            }

            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_Cull", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                mat.SetFloat("_ZWrite", 1f);
                mat.SetFloat("_Cull", 2f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }

            mat.enableInstancing = !transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D PackMetallicSmoothness(string outPath, Texture2D metallicTex, Texture2D roughnessTex, float metallicFallback)
        {
            Color32[] metPx = ReadPixelsReadable(metallicTex, out int mw, out int mh);
            Color32[] rghPx = ReadPixelsReadable(roughnessTex, out int rw, out int rh);

            int outSize = 512;
            var outPx = new Color32[outSize * outSize];
            for (int y = 0; y < outSize; y++)
            {
                float v = (y + 0.5f) / outSize;
                for (int x = 0; x < outSize; x++)
                {
                    float u = (x + 0.5f) / outSize;
                    byte met = metPx != null ? SampleChannel(metPx, mw, mh, u, v, 0) : (byte)Mathf.RoundToInt(Mathf.Clamp01(metallicFallback) * 255f);
                    byte rgh = rghPx != null ? SampleChannel(rghPx, rw, rh, u, v, 1) : (byte)128;
                    byte smooth = (byte)(255 - rgh);
                    outPx[y * outSize + x] = new Color32(met, met, met, smooth);
                }
            }

            var tex = new Texture2D(outSize, outSize, TextureFormat.RGBA32, false);
            tex.SetPixels32(outPx);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceSynchronousImport);
            var ti = AssetImporter.GetAtPath(outPath) as TextureImporter;
            if (ti != null)
            {
                ti.sRGBTexture = false;
                ti.maxTextureSize = 512;
                ti.mipmapEnabled = true;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        private static Texture2D BuildTransparentBaseMap(string outPath, Texture2D albedo, Texture2D opacity)
        {
            Color32[] albPx = ReadPixelsReadable(albedo, out int aw, out int ah);
            Color32[] opPx = ReadPixelsReadable(opacity, out int ow, out int oh);
            int outSize = 512;
            var outPx = new Color32[outSize * outSize];

            for (int y = 0; y < outSize; y++)
            {
                float v = (y + 0.5f) / outSize;
                for (int x = 0; x < outSize; x++)
                {
                    float u = (x + 0.5f) / outSize;
                    Color32 c = albPx != null ? SampleColor(albPx, aw, ah, u, v) : new Color32(180, 210, 225, 255);
                    byte op = opPx != null ? SampleChannel(opPx, ow, oh, u, v, 0) : (byte)150;
                    // Remap ScopeOpacity (glass around 147, frame 255) into crisp see-through glass alpha
                    float normA = Mathf.InverseLerp(120f, 255f, op);
                    byte finalA = (byte)Mathf.RoundToInt(Mathf.Lerp(26f, 180f, normA));
                    outPx[y * outSize + x] = new Color32(c.r, c.g, c.b, finalA);
                }
            }

            var tex = new Texture2D(outSize, outSize, TextureFormat.RGBA32, false);
            tex.SetPixels32(outPx);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceSynchronousImport);
            var ti = AssetImporter.GetAtPath(outPath) as TextureImporter;
            if (ti != null)
            {
                ti.sRGBTexture = true;
                ti.alphaIsTransparency = true;
                ti.maxTextureSize = 512;
                ti.mipmapEnabled = true;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        private static Color32[] ReadPixelsReadable(Texture2D tex, out int w, out int h)
        {
            w = 0;
            h = 0;
            if (tex == null) return null;
            string path = AssetDatabase.GetAssetPath(tex);
            var ti = !string.IsNullOrEmpty(path) ? AssetImporter.GetAtPath(path) as TextureImporter : null;
            bool wasReadable = ti != null && ti.isReadable;
            if (ti != null && !wasReadable)
            {
                ti.isReadable = true;
                ti.SaveAndReimport();
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            w = tex.width;
            h = tex.height;
            Color32[] px = tex.GetPixels32();

            if (ti != null && !wasReadable)
            {
                ti.isReadable = false;
                ti.SaveAndReimport();
            }
            return px;
        }

        private static byte SampleChannel(Color32[] px, int w, int h, float u, float v, int channel)
        {
            Color32 c = SampleColor(px, w, h, u, v);
            if (channel == 0) return c.r;
            if (channel == 1) return c.g;
            return c.b;
        }

        private static Color32 SampleColor(Color32[] px, int w, int h, float u, float v)
        {
            u = Mathf.Repeat(u, 1f);
            v = Mathf.Repeat(v, 1f);
            int ix = Mathf.Clamp(Mathf.FloorToInt(u * (w - 1)), 0, w - 1);
            int iy = Mathf.Clamp(Mathf.FloorToInt(v * (h - 1)), 0, h - 1);
            return px[iy * w + ix];
        }

        private static Texture2D FindTex(params string[] exactNames)
        {
            foreach (string root in TexSearchRoots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (string name in exactNames)
                {
                    string[] guids = AssetDatabase.FindAssets(name, new[] { root });
                    for (int i = 0; i < guids.Length; i++)
                    {
                        string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                        if (string.Equals(Path.GetFileNameWithoutExtension(p), name, StringComparison.OrdinalIgnoreCase))
                        {
                            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                            if (t != null) return t;
                        }
                    }
                }
            }
            return null;
        }

        private static void ConfigureArm3Fbx(FpsMaterials mats)
        {
            var mi = AssetImporter.GetAtPath(Arm3FbxPath) as ModelImporter;
            if (mi == null) return;

            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "arms"), mats.Arms);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Rifle"), mats.Rifle);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Pmag"), mats.Pmag);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Foregrip"), mats.Foregrip);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Silencer"), mats.Silencer);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Scope"), mats.ScopeBody);

            ModelImporterClipAnimation[] clips = mi.clipAnimations;
            if (clips == null || clips.Length == 0)
                clips = mi.defaultClipAnimations;

            for (int i = 0; i < clips.Length; i++)
            {
                string low = clips[i].name.ToLowerInvariant();
                clips[i].loopTime = low.Contains("idle") ||
                                    low.Contains("walk") ||
                                    low.Contains("run") ||
                                    (low.Contains("shoot") && !low.Contains("one"));
            }
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
        }

        private static void ConfigureShowcaseFbx(FpsMaterials mats)
        {
            if (!File.Exists(ModelFbxPath)) return;
            var mi = AssetImporter.GetAtPath(ModelFbxPath) as ModelImporter;
            if (mi == null) return;

            mi.animationType = ModelImporterAnimationType.None;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Rifle"), mats.Rifle);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Pmag"), mats.Pmag);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Foregrip"), mats.Foregrip);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Silencer"), mats.Silencer);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Scope"), mats.ScopeBody);
            mi.SaveAndReimport();
        }

        private static void BuildAnimatorController(out AnimatorController controller, out float reloadDuration)
        {
            reloadDuration = 1.8f;
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerOutPath) != null)
                AssetDatabase.DeleteAsset(ControllerOutPath);

            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerOutPath);
            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsADS", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsFiringAuto", AnimatorControllerParameterType.Bool);
            controller.AddParameter(new AnimatorControllerParameter { name = "ReloadSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter("TriggerDraw", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TriggerFire", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TriggerReload", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TriggerInspect", AnimatorControllerParameterType.Trigger);

            AnimationClip idle = null, walk = null, run = null, draw = null, shoot = null, oneShot = null, reloadFast = null, inspect = null;
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(Arm3FbxPath))
            {
                if (!(asset is AnimationClip clip) || clip.name.StartsWith("__preview__")) continue;
                string low = clip.name.ToLowerInvariant();
                if (low.Contains("idle")) idle = clip;
                else if (low.Contains("walk")) walk = clip;
                else if (low.Contains("run")) run = clip;
                else if (low.Contains("draw")) draw = clip;
                else if (low.Contains("oneshot")) oneShot = clip;
                else if (low.Contains("shoot")) shoot = clip;
                else if (low.Contains("reload")) reloadFast = clip;
                else if (low.Contains("inspect")) inspect = clip;
            }

            if (reloadFast != null)
                reloadDuration = Mathf.Max(0.5f, reloadFast.length);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            // Locomotion BlendTree (Idle 0.0 -> Walk 0.5 -> Run 1.0)
            var locoState = controller.CreateBlendTreeInController("Locomotion", out BlendTree locoTree, 0);
            locoTree.blendType = BlendTreeType.Simple1D;
            locoTree.blendParameter = "MoveSpeed";
            locoTree.useAutomaticThresholds = false;
            if (idle != null) locoTree.AddChild(idle, 0.0f);
            if (walk != null) locoTree.AddChild(walk, 0.5f);
            if (run != null) locoTree.AddChild(run, 1.0f);
            sm.defaultState = locoState;

            if (draw != null)
            {
                var stDraw = sm.AddState("Draw");
                stDraw.motion = draw;
                var anyDraw = sm.AddAnyStateTransition(stDraw);
                anyDraw.hasExitTime = false;
                anyDraw.duration = 0.05f;
                anyDraw.AddCondition(AnimatorConditionMode.If, 0f, "TriggerDraw");
                var exitDraw = stDraw.AddTransition(locoState);
                exitDraw.hasExitTime = true;
                exitDraw.exitTime = 0.90f;
                exitDraw.duration = 0.12f;
            }

            if (shoot != null)
            {
                var stShoot = sm.AddState("Shoot_Auto");
                stShoot.motion = shoot;
                var anyShoot = sm.AddAnyStateTransition(stShoot);
                anyShoot.hasExitTime = false;
                anyShoot.duration = 0.03f;
                anyShoot.canTransitionToSelf = false;
                anyShoot.AddCondition(AnimatorConditionMode.If, 0f, "IsFiringAuto");
                var exitShoot = stShoot.AddTransition(locoState);
                exitShoot.hasExitTime = false;
                exitShoot.duration = 0.08f;
                exitShoot.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsFiringAuto");
            }

            if (oneShot != null)
            {
                var stOne = sm.AddState("Fire_OneShot");
                stOne.motion = oneShot;
                var anyOne = sm.AddAnyStateTransition(stOne);
                anyOne.hasExitTime = false;
                anyOne.duration = 0.02f;
                anyOne.AddCondition(AnimatorConditionMode.If, 0f, "TriggerFire");
                var exitOne = stOne.AddTransition(locoState);
                exitOne.hasExitTime = true;
                exitOne.exitTime = 0.84f;
                exitOne.duration = 0.08f;
            }

            if (reloadFast != null)
            {
                var stReload = sm.AddState("Reload_Fast");
                stReload.motion = reloadFast;
                stReload.speedParameterActive = true;
                stReload.speedParameter = "ReloadSpeed";
                var anyReload = sm.AddAnyStateTransition(stReload);
                anyReload.hasExitTime = false;
                anyReload.duration = 0.06f;
                anyReload.canTransitionToSelf = false;
                anyReload.AddCondition(AnimatorConditionMode.If, 0f, "TriggerReload");
                var exitReload = stReload.AddTransition(locoState);
                exitReload.hasExitTime = true;
                exitReload.exitTime = 0.95f;
                exitReload.duration = 0.12f;
            }

            if (inspect != null)
            {
                var stInspect = sm.AddState("Inspect");
                stInspect.motion = inspect;
                var anyInsp = sm.AddAnyStateTransition(stInspect);
                anyInsp.hasExitTime = false;
                anyInsp.duration = 0.08f;
                anyInsp.AddCondition(AnimatorConditionMode.If, 0f, "TriggerInspect");
                var exitInsp = stInspect.AddTransition(locoState);
                exitInsp.hasExitTime = true;
                exitInsp.exitTime = 0.96f;
                exitInsp.duration = 0.14f;

                var cancelAds = stInspect.AddTransition(locoState);
                cancelAds.hasExitTime = false;
                cancelAds.duration = 0.08f;
                cancelAds.AddCondition(AnimatorConditionMode.If, 0f, "IsADS");

                var cancelSprint = stInspect.AddTransition(locoState);
                cancelSprint.hasExitTime = false;
                cancelSprint.duration = 0.10f;
                cancelSprint.AddCondition(AnimatorConditionMode.Greater, 0.72f, "MoveSpeed");
            }

            EditorUtility.SetDirty(controller);
        }

        private static void BakeShowcasePrefab(FpsMaterials mats)
        {
            if (!File.Exists(ModelFbxPath)) return;
            var modelObj = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbxPath);
            if (modelObj == null) return;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelObj);
            if (inst == null) return;
            if (PrefabUtility.IsPartOfPrefabInstance(inst))
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == inst.transform) continue;
                if (t.name.ToLowerInvariant().Contains("groundplane"))
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
            }

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string low = r.name.ToLowerInvariant();
                Material target = mats.Rifle;
                if (low.Contains("pmag") || low.Contains("bullet")) target = mats.Pmag;
                else if (low.Contains("foregrip")) target = mats.Foregrip;
                else if (low.Contains("scope")) target = mats.ScopeBody;
                else if (low.Contains("suppresor") || low.Contains("silencer")) target = mats.Silencer;
                r.sharedMaterial = target;
            }

            PrefabUtility.SaveAsPrefabAsset(inst, ShowcaseOutPath);
            UnityEngine.Object.DestroyImmediate(inst);
        }

        private static void BakeArm3ViewmodelPrefab(FpsMaterials mats, Texture2D scopeOpacityTex, AnimatorController controller, float reloadDuration)
        {
            var arm3Src = AssetDatabase.LoadAssetAtPath<GameObject>(Arm3FbxPath);
            if (arm3Src == null) return;

            var root = new GameObject("Arm3_ACR_Viewmodel");
            var visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(root.transform, false);

            var armInst = (GameObject)PrefabUtility.InstantiatePrefab(arm3Src);
            if (PrefabUtility.IsPartOfPrefabInstance(armInst))
                PrefabUtility.UnpackPrefabInstance(armInst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            armInst.name = "Arm3_Rig";
            armInst.transform.SetParent(visualRoot.transform, false);

            var anim = armInst.GetComponent<Animator>();
            if (anim == null) anim = armInst.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Sample Idle pose at t=0 so skinned bounds & bone landmarks match live gameplay framing
            AnimationClip idleClip = null;
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(Arm3FbxPath))
            {
                if (asset is AnimationClip clip && clip.name.ToLowerInvariant().Contains("idle") && !clip.name.StartsWith("__preview__"))
                {
                    idleClip = clip;
                    break;
                }
            }
            if (idleClip != null)
                idleClip.SampleAnimation(armInst, 0f);

            // Split ACRRifle submeshes so Suppressor toggles independently & Scope lens renders transparent glass + emissive reticle
            SkinnedMeshRenderer rifleSmr = null;
            SkinnedMeshRenderer armsSmr = null;
            foreach (var smr in armInst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string low = smr.name.ToLowerInvariant();
                if (low.Contains("arms")) armsSmr = smr;
                else if (low.Contains("acr") || low.Contains("rifle")) rifleSmr = smr;
            }

            if (armsSmr != null)
            {
                armsSmr.sharedMaterial = mats.Arms;
                armsSmr.shadowCastingMode = ShadowCastingMode.Off;
            }

            GameObject suppressorGo = null;
            Transform scopeLensTransform = null;
            Bounds silencerBoundsW = default, rifleBoundsW = default, scopeBoundsW = default, pmagBoundsW = default, lensBoundsW = default;
            bool hasSilencer = false, hasScope = false, hasPmag = false, hasLens = false;

            if (rifleSmr != null && rifleSmr.sharedMesh != null)
            {
                rifleSmr.shadowCastingMode = ShadowCastingMode.Off;
                SplitRifleSubmeshes(
                    rifleSmr,
                    mats,
                    scopeOpacityTex,
                    out suppressorGo,
                    out scopeLensTransform,
                    out rifleBoundsW,
                    out silencerBoundsW, out hasSilencer,
                    out scopeBoundsW, out hasScope,
                    out pmagBoundsW, out hasPmag,
                    out lensBoundsW, out hasLens);
            }

            // Compute exact +Z (barrel bore via suppressor cylinder axis) and +Y (plumb EOTech vertical, zero Pmag pitch/roll bias)
            Vector3 fallbackFwd = hasSilencer
                ? (silencerBoundsW.center - rifleBoundsW.center)
                : rifleBoundsW.extents;
            if (fallbackFwd.sqrMagnitude < 1e-6f) fallbackFwd = Vector3.forward;
            fallbackFwd.Normalize();

            Vector3 fwd = (hasSilencer && suppressorGo != null)
                ? ComputePrincipalAxisWorld(suppressorGo.GetComponent<SkinnedMeshRenderer>(), fallbackFwd)
                : fallbackFwd;

            Vector3 upHint = (hasScope && hasSilencer)
                ? (scopeBoundsW.center - silencerBoundsW.center)
                : ((hasScope && hasPmag) ? (scopeBoundsW.center - pmagBoundsW.center) : Vector3.up);
            if (upHint.sqrMagnitude < 1e-6f) upHint = Vector3.up;
            upHint.Normalize();
            Vector3.OrthoNormalize(ref fwd, ref upHint);

            Quaternion alignRot = Quaternion.Inverse(Quaternion.LookRotation(fwd, upHint));
            armInst.transform.localRotation = alignRot * armInst.transform.localRotation;

            // Re-sample Idle after orientation so world bounds reflect aligned rifle
            if (idleClip != null) idleClip.SampleAnimation(armInst, 0f);

            Bounds alignedRifleB = ComputeSkinnedWorldBounds(rifleSmr);
            if (hasSilencer && suppressorGo != null)
                alignedRifleB.Encapsulate(ComputeSkinnedWorldBounds(suppressorGo.GetComponent<SkinnedMeshRenderer>()));

            float lenZ = alignedRifleB.size.z;
            if (lenZ > 0.01f && (lenZ < 0.45f || lenZ > 1.35f))
            {
                float targetTotalLen = hasSilencer ? 0.88f : 0.74f;
                float s = Mathf.Clamp(targetTotalLen / lenZ, 0.005f, 120f);
                armInst.transform.localScale *= s;
            }

            if (idleClip != null) idleClip.SampleAnimation(armInst, 0f);
            if (armsSmr != null) CapOpenArmCuffs(armsSmr);

            // Measure true EOTech lens & housing bounds (never encapsulated with full-rifle vertices)
            Bounds preScopeB = hasScope
                ? ComputeSubmeshWorldBounds(rifleSmr, FindSubmeshByMaterial(rifleSmr, "Scope"))
                : ComputeSkinnedWorldBounds(rifleSmr);
            Bounds preLensB = (hasLens && scopeLensTransform != null)
                ? ComputeSkinnedWorldBounds(scopeLensTransform.GetComponent<SkinnedMeshRenderer>())
                : default;
            float preFallbackY = Mathf.Lerp(preScopeB.min.y, preScopeB.max.y, 0.72f);
            Vector3 preWindowCenter = hasScope
                ? new Vector3(
                    hasLens ? preLensB.center.x : preScopeB.center.x,
                    hasLens ? Mathf.Clamp(preLensB.center.y, Mathf.Lerp(preScopeB.min.y, preScopeB.max.y, 0.45f), Mathf.Lerp(preScopeB.min.y, preScopeB.max.y, 0.88f)) : preFallbackY,
                    hasLens ? preLensB.center.z : preScopeB.center.z)
                : preScopeB.center + new Vector3(0f, 0.08f, -0.02f);

            Vector3 scopeLocalPre = root.transform.InverseTransformPoint(preWindowCenter);
            Vector3 hipOffset = new Vector3(
                0.120f - scopeLocalPre.x,
                -0.045f - scopeLocalPre.y,
                0.415f - scopeLocalPre.z);
            visualRoot.transform.localPosition = hipOffset;

            if (idleClip != null) idleClip.SampleAnimation(armInst, 0f);

            // Final post-shift world bounds for exact sockets & Pmag bullets
            alignedRifleB = ComputeSkinnedWorldBounds(rifleSmr);
            Bounds alignedSuppB = (hasSilencer && suppressorGo != null)
                ? ComputeSkinnedWorldBounds(suppressorGo.GetComponent<SkinnedMeshRenderer>())
                : alignedRifleB;
            Bounds alignedScopeFullB = hasScope
                ? ComputeSubmeshWorldBounds(rifleSmr, FindSubmeshByMaterial(rifleSmr, "Scope"))
                : new Bounds(alignedRifleB.center + new Vector3(0f, alignedRifleB.extents.y * 0.72f, -0.02f), Vector3.one * 0.05f);
            Bounds alignedLensRawB = (hasLens && scopeLensTransform != null)
                ? ComputeSkinnedWorldBounds(scopeLensTransform.GetComponent<SkinnedMeshRenderer>())
                : default;
            float postFallbackY = Mathf.Lerp(alignedScopeFullB.min.y, alignedScopeFullB.max.y, 0.72f);
            Vector3 windowCenterW = hasScope
                ? new Vector3(
                    hasLens ? alignedLensRawB.center.x : alignedScopeFullB.center.x,
                    hasLens ? Mathf.Clamp(alignedLensRawB.center.y, Mathf.Lerp(alignedScopeFullB.min.y, alignedScopeFullB.max.y, 0.45f), Mathf.Lerp(alignedScopeFullB.min.y, alignedScopeFullB.max.y, 0.88f)) : postFallbackY,
                    hasLens ? alignedLensRawB.center.z : alignedScopeFullB.center.z)
                : alignedScopeFullB.center;
            if (windowCenterW.y < alignedRifleB.center.y + 0.02f)
                windowCenterW = alignedRifleB.center + new Vector3(0f, alignedRifleB.extents.y * 0.72f, -0.01f);
            Vector3 calibratedSightFromVisual = visualRoot.transform.InverseTransformPoint(windowCenterW);
            float stockBackLen = Mathf.Clamp(windowCenterW.z - alignedRifleB.min.z, 0.18f, 0.42f);
            float safeAdsEyeDist = Mathf.Clamp(stockBackLen + 0.055f, 0.28f, 0.38f);
            Debug.Log($"[Arm3ViewmodelBaker] rifleSize={alignedRifleB.size}, scopeSize={alignedScopeFullB.size}, lensCenter={alignedLensRawB.center}, sightInVisual={calibratedSightFromVisual}, adsEyeDist={safeAdsEyeDist:F3}");
            Bounds alignedLensB = new Bounds(windowCenterW, alignedScopeFullB.size * 0.5f);
            Bounds alignedPmagB = hasPmag
                ? ComputeSubmeshWorldBounds(rifleSmr, FindSubmeshByMaterial(rifleSmr, "Pmag"))
                : new Bounds(alignedRifleB.center - new Vector3(0f, 0.06f, 0f), new Vector3(0.03f, 0.14f, 0.07f));

            // Parent SightPoint, MuzzlePoint, LaserPoint, EjectPoint onto Rif bone (so sockets follow all FBX animations!)
            Transform rifBone = FindBoneRecursive(armInst.transform, "Rif")
                             ?? FindBoneRecursive(armInst.transform, "ACRRifle")
                             ?? armInst.transform;
            Transform pmagBone = FindBoneRecursive(armInst.transform, "Pmag");

            // Attach Bullet, Bullet001, Bullet002 from model.FBX neatly inside top of Armature/Pmag
            GameObject[] attachedBullets = AttachBulletsToPmag(pmagBone, alignedPmagB, mats.Pmag);

            int weaponLayer = LayerMask.NameToLayer("Weapon");

            var sightGo = new GameObject("SightPoint");
            sightGo.transform.SetParent(rifBone, false);
            sightGo.transform.position = windowCenterW;
            sightGo.transform.rotation = root.transform.rotation;

            var muzzleGo = new GameObject("MuzzlePoint");
            muzzleGo.transform.SetParent(rifBone, false);
            float muzzleZ = hasSilencer ? alignedSuppB.max.z : alignedRifleB.max.z;
            float muzzleY = hasSilencer ? alignedSuppB.center.y : alignedLensB.center.y - 0.055f;
            float muzzleX = hasSilencer ? alignedSuppB.center.x : alignedRifleB.center.x;
            muzzleGo.transform.position = root.transform.TransformPoint(new Vector3(muzzleX, muzzleY, muzzleZ + 0.01f));
            muzzleGo.transform.rotation = root.transform.rotation;

            var laserGo = new GameObject("LaserPoint");
            laserGo.transform.SetParent(rifBone, false);
            laserGo.transform.position = root.transform.TransformPoint(new Vector3(
                muzzleX + 0.026f,
                muzzleY + 0.012f,
                alignedRifleB.max.z - 0.08f));
            laserGo.transform.rotation = root.transform.rotation;

            var ejectGo = new GameObject("EjectPoint");
            ejectGo.transform.SetParent(rifBone, false);
            ejectGo.transform.position = root.transform.TransformPoint(new Vector3(
                alignedRifleB.center.x + 0.028f,
                muzzleY + 0.018f,
                alignedLensB.center.z + 0.035f));
            ejectGo.transform.rotation = root.transform.rotation;

            // Muzzle flash quad (compensated for Armature bone lossyScale so it stays a compact 5.8cm flash, never blown up)
            Material flashMat = CreateOrUpdateMuzzleFlashMat();
            var flashQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flashQuad.name = "MuzzleFlash";
            UnityEngine.Object.DestroyImmediate(flashQuad.GetComponent<Collider>());
            flashQuad.transform.SetParent(muzzleGo.transform, false);
            Vector3 mLossy = muzzleGo.transform.lossyScale;
            float invX = 1f / Mathf.Max(0.0005f, Mathf.Abs(mLossy.x));
            float invY = 1f / Mathf.Max(0.0005f, Mathf.Abs(mLossy.y));
            float invZ = 1f / Mathf.Max(0.0005f, Mathf.Abs(mLossy.z));
            float barrelTipLocalZ = hasSilencer ? (alignedRifleB.max.z - alignedSuppB.max.z) : 0.018f;
            flashQuad.transform.localPosition = new Vector3(0f, 0f, barrelTipLocalZ * invZ);
            flashQuad.transform.localScale = new Vector3(0.058f * invX, 0.058f * invY, invZ);
            var flashRend = flashQuad.GetComponent<Renderer>();
            if (flashRend != null)
            {
                if (flashMat != null) flashRend.sharedMaterial = flashMat;
                flashRend.shadowCastingMode = ShadowCastingMode.Off;
                flashRend.enabled = false;
            }

            var lightGo = new GameObject("MuzzleLight");
            lightGo.transform.SetParent(muzzleGo.transform, false);
            var mLight = lightGo.AddComponent<Light>();
            mLight.type = LightType.Point;
            mLight.color = new Color(1f, 0.68f, 0.28f, 1f);
            mLight.intensity = 0.85f;
            mLight.range = 1.8f;
            mLight.shadows = LightShadows.None;
            mLight.enabled = false;

            var ctrl = root.AddComponent<Arm3ViewmodelController>();
            ctrl.animator = anim;
            ctrl.visualRoot = visualRoot.transform;
            ctrl.sightPoint = sightGo.transform;
            ctrl.muzzlePoint = muzzleGo.transform;
            ctrl.laserPoint = laserGo.transform;
            ctrl.ejectPoint = ejectGo.transform;
            ctrl.suppressorObject = suppressorGo;
            ctrl.magBullets = attachedBullets;
            ctrl.muzzleFlashRenderer = flashRend;
            ctrl.muzzleLight = mLight;
            ctrl.hipLocalPos = hipOffset;
            ctrl.hipLocalRot = Quaternion.identity;
            ctrl.bakedSightOffsetFromVisual = calibratedSightFromVisual;
            ctrl.adsEyeDistance = safeAdsEyeDist;
            ctrl.reloadClipDuration = reloadDuration;

            if (weaponLayer >= 0)
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = weaponLayer;
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabOutPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static GameObject[] AttachBulletsToPmag(Transform pmagBone, Bounds alignedPmagB, Material pmagMat)
        {
            if (pmagBone == null || !File.Exists(ModelFbxPath)) return Array.Empty<GameObject>();
            var modelObj = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbxPath);
            if (modelObj == null) return Array.Empty<GameObject>();

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelObj);
            if (inst == null) return Array.Empty<GameObject>();
            if (PrefabUtility.IsPartOfPrefabInstance(inst))
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            var srcBullets = new List<MeshFilter>();
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.name.ToLowerInvariant().StartsWith("bullet") && mf.sharedMesh != null)
                    srcBullets.Add(mf);
            }

            var spawned = new List<GameObject>();
            for (int i = 0; i < srcBullets.Count; i++)
            {
                var bMf = srcBullets[i];
                var go = new GameObject(bMf.name);
                go.transform.SetParent(pmagBone, false);
                go.transform.localScale = Vector3.one;

                var newMf = go.AddComponent<MeshFilter>();
                newMf.sharedMesh = bMf.sharedMesh;
                var newMr = go.AddComponent<MeshRenderer>();
                newMr.sharedMaterial = pmagMat;
                newMr.shadowCastingMode = ShadowCastingMode.Off;

                // Orient cartridge nose along barrel (+Z) using longest mesh axis
                Bounds rawB = bMf.sharedMesh.bounds;
                Vector3 rawSz = rawB.size;
                Vector3 longAxis = rawSz.x >= rawSz.y && rawSz.x >= rawSz.z ? Vector3.right
                                 : (rawSz.y >= rawSz.z ? Vector3.up : Vector3.forward);
                go.transform.rotation = Quaternion.FromToRotation(longAxis, Vector3.forward);

                // Normalize directly to exact 5.56mm NATO cartridge length (~5.2 cm) regardless of FBX scale
                Bounds nowB = ComputeStaticMeshWorldBounds(newMf);
                float maxDim = Mathf.Max(nowB.size.x, Mathf.Max(nowB.size.y, nowB.size.z));
                if (maxDim > 1e-5f)
                    go.transform.localScale *= (0.052f / maxDim);

                // Tuck cleanly into the top feed lips of Pmag (staggered stack inside magazine)
                Bounds finalB = ComputeStaticMeshWorldBounds(newMf);
                float sideOffset = (i == 0) ? 0f : ((i % 2 == 1) ? -0.0042f : 0.0042f);
                Vector3 targetCenter = new Vector3(
                    alignedPmagB.center.x + sideOffset,
                    alignedPmagB.max.y - 0.015f - i * 0.0065f,
                    alignedPmagB.center.z + 0.004f);
                go.transform.position += (targetCenter - finalB.center);
                spawned.Add(go);
            }

            UnityEngine.Object.DestroyImmediate(inst);
            return spawned.ToArray();
        }

        private static void SplitRifleSubmeshes(
            SkinnedMeshRenderer rifleSmr,
            FpsMaterials mats,
            Texture2D scopeOpacityTex,
            out GameObject suppressorGo,
            out Transform scopeLensTransform,
            out Bounds rifleBoundsW,
            out Bounds silencerBoundsW, out bool hasSilencer,
            out Bounds scopeBoundsW, out bool hasScope,
            out Bounds pmagBoundsW, out bool hasPmag,
            out Bounds lensBoundsW, out bool hasLens)
        {
            suppressorGo = null;
            scopeLensTransform = null;
            rifleBoundsW = ComputeSkinnedWorldBounds(rifleSmr);
            silencerBoundsW = default; hasSilencer = false;
            scopeBoundsW = default; hasScope = false;
            pmagBoundsW = default; hasPmag = false;
            lensBoundsW = default; hasLens = false;

            Mesh src = rifleSmr.sharedMesh;
            Material[] srcMats = rifleSmr.sharedMaterials;
            int subCount = Mathf.Min(src.subMeshCount, srcMats.Length);

            Color32[] opPx = ReadPixelsReadable(scopeOpacityTex, out int ow, out int oh);
            Vector2[] uvs = src.uv;

            Vector3[] bakedVerts = BakeSkinnedLocalVertices(rifleSmr, out Matrix4x4 l2w);

            var keepSubTris = new List<int[]>();
            var keepMats = new List<Material>();
            int[] silencerTris = null;
            int[] lensTris = null;

            for (int s = 0; s < subCount; s++)
            {
                string mn = srcMats[s] != null ? srcMats[s].name.ToLowerInvariant() : string.Empty;
                int[] tris = src.GetTriangles(s);
                if (tris.Length == 0) continue;

                if (mn.Contains("silencer") || mn.Contains("suppresor"))
                {
                    silencerTris = tris;
                    hasSilencer = true;
                    silencerBoundsW = ComputeTriBoundsWorld(tris, bakedVerts, l2w);
                    continue;
                }

                if (mn.Contains("pmag"))
                {
                    hasPmag = true;
                    pmagBoundsW = ComputeTriBoundsWorld(tris, bakedVerts, l2w);
                    keepSubTris.Add(tris);
                    keepMats.Add(mats.Pmag);
                    continue;
                }

                if (mn.Contains("foregrip"))
                {
                    keepSubTris.Add(tris);
                    keepMats.Add(mats.Foregrip);
                    continue;
                }

                if (mn.Contains("scope"))
                {
                    hasScope = true;
                    scopeBoundsW = ComputeTriBoundsWorld(tris, bakedVerts, l2w);

                    if (opPx != null && uvs != null && uvs.Length == src.vertexCount)
                    {
                        var bodyT = new List<int>(tris.Length);
                        var lensT = new List<int>();
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                        {
                            int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                            Vector2 uvMid = (uvs[i0] + uvs[i1] + uvs[i2]) / 3f;
                            float a0 = SampleChannel(opPx, ow, oh, uvs[i0].x, uvs[i0].y, 0) / 255f;
                            float am = SampleChannel(opPx, ow, oh, uvMid.x, uvMid.y, 0) / 255f;
                            if (Mathf.Min(a0, am) < 0.90f)
                            {
                                lensT.Add(i0); lensT.Add(i1); lensT.Add(i2);
                            }
                            else
                            {
                                bodyT.Add(i0); bodyT.Add(i1); bodyT.Add(i2);
                            }
                        }

                        if (bodyT.Count > 0)
                        {
                            keepSubTris.Add(bodyT.ToArray());
                            keepMats.Add(mats.ScopeBody);
                        }
                        if (lensT.Count > 0)
                        {
                            lensTris = lensT.ToArray();
                            hasLens = true;
                            lensBoundsW = ComputeTriBoundsWorld(lensTris, bakedVerts, l2w);
                        }
                    }
                    else
                    {
                        keepSubTris.Add(tris);
                        keepMats.Add(mats.ScopeBody);
                    }
                    continue;
                }

                rifleBoundsW = ComputeTriBoundsWorld(tris, bakedVerts, l2w);
                keepSubTris.Add(tris);
                keepMats.Add(mats.Rifle);
            }

            // Body mesh preserves remaining rifle, stock, foregrip, pmag, and opaque scope housing
            Mesh bodyMesh = CloneSkinnedMeshWithTris(src, "Arm3_ACR_BodyMesh", keepSubTris);
            SaveMeshAsset(bodyMesh, $"{MeshFolder}/Arm3_ACR_BodyMesh.asset");
            rifleSmr.sharedMesh = bodyMesh;
            rifleSmr.sharedMaterials = keepMats.ToArray();
            rifleSmr.localBounds = bodyMesh.bounds;

            if (silencerTris != null && silencerTris.Length > 0)
            {
                Mesh suppMesh = CloneSkinnedMeshWithTris(src, "Arm3_ACR_SuppressorMesh", new List<int[]> { silencerTris });
                SaveMeshAsset(suppMesh, $"{MeshFolder}/Arm3_ACR_SuppressorMesh.asset");
                suppressorGo = new GameObject("ACR_Suppressor");
                suppressorGo.transform.SetParent(rifleSmr.transform.parent, false);
                var sSmr = suppressorGo.AddComponent<SkinnedMeshRenderer>();
                sSmr.bones = rifleSmr.bones;
                sSmr.rootBone = rifleSmr.rootBone;
                sSmr.sharedMesh = suppMesh;
                sSmr.sharedMaterial = mats.Silencer;
                sSmr.localBounds = suppMesh.bounds;
                sSmr.shadowCastingMode = ShadowCastingMode.Off;
            }

            if (lensTris != null && lensTris.Length > 0)
            {
                Mesh lMesh = CloneSkinnedMeshWithTris(src, "Arm3_ACR_ScopeLensMesh", new List<int[]> { lensTris });
                SaveMeshAsset(lMesh, $"{MeshFolder}/Arm3_ACR_ScopeLensMesh.asset");
                var lensGo = new GameObject("ACR_ScopeLens");
                lensGo.transform.SetParent(rifleSmr.transform.parent, false);
                var lSmr = lensGo.AddComponent<SkinnedMeshRenderer>();
                lSmr.bones = rifleSmr.bones;
                lSmr.rootBone = rifleSmr.rootBone;
                lSmr.sharedMesh = lMesh;
                lSmr.sharedMaterial = mats.ScopeLens;
                lSmr.localBounds = lMesh.bounds;
                lSmr.shadowCastingMode = ShadowCastingMode.Off;
                scopeLensTransform = lensGo.transform;
            }
        }

        private static Material CreateOrUpdateMuzzleFlashMat()
        {
            Material srcMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Weapon/GTA_MuzzleFlash.mat")
                           ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Tac_MuzzleFlash.mat");
            if (srcMat == null) return null;

            string dstPath = $"{MatFolder}/Mat_ACR_MuzzleFlash.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
            if (mat == null)
            {
                mat = new Material(srcMat);
                AssetDatabase.CreateAsset(mat, dstPath);
            }
            else
            {
                mat.CopyPropertiesFromMaterial(srcMat);
            }

            Color softWarm = new Color(1.0f, 0.72f, 0.36f, 0.58f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", softWarm);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", softWarm);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", softWarm);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Vector3 ComputePrincipalAxisWorld(SkinnedMeshRenderer smr, Vector3 fallbackDir)
        {
            if (smr == null || smr.sharedMesh == null) return fallbackDir;
            Mesh m = smr.sharedMesh;
            Vector3[] verts = BakeSkinnedLocalVertices(smr, out Matrix4x4 l2w);
            if (verts.Length == 0 || m.subMeshCount == 0) return fallbackDir;

            var uniq = new HashSet<int>();
            var pts = new List<Vector3>();
            Vector3 mean = Vector3.zero;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                int[] tris = m.GetTriangles(s);
                for (int i = 0; i < tris.Length; i++)
                {
                    int vi = tris[i];
                    if ((uint)vi < (uint)verts.Length && uniq.Add(vi))
                    {
                        Vector3 wp = l2w.MultiplyPoint3x4(verts[vi]);
                        pts.Add(wp);
                        mean += wp;
                    }
                }
            }
            if (pts.Count < 4) return fallbackDir;
            mean /= pts.Count;

            float xx = 0f, xy = 0f, xz = 0f, yy = 0f, yz = 0f, zz = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 d = pts[i] - mean;
                xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z;
                yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z;
            }

            Vector3 axis = fallbackDir.normalized;
            for (int iter = 0; iter < 16; iter++)
            {
                Vector3 next = new Vector3(
                    xx * axis.x + xy * axis.y + xz * axis.z,
                    xy * axis.x + yy * axis.y + yz * axis.z,
                    xz * axis.x + yz * axis.y + zz * axis.z);
                if (next.sqrMagnitude < 1e-12f) break;
                axis = next.normalized;
            }
            if (Vector3.Dot(axis, fallbackDir) < 0f) axis = -axis;
            return axis;
        }

        private static void CapOpenArmCuffs(SkinnedMeshRenderer armsSmr)
        {
            if (armsSmr == null || armsSmr.sharedMesh == null) return;
            Mesh src = armsSmr.sharedMesh;
            Transform[] bones = armsSmr.bones;
            BoneWeight[] bw = src.boneWeights;
            Matrix4x4[] bindPoses = src.bindposes;
            if (bones == null || bones.Length == 0 || bw == null || bw.Length != src.vertexCount ||
                bindPoses == null || bindPoses.Length != bones.Length)
                return;

            int upArmL = -1, forearmL = -1, upArmR = -1, forearmR = -1;
            var upperLeftFlags = new bool[bones.Length];
            var upperRightFlags = new bool[bones.Length];
            for (int b = 0; b < bones.Length; b++)
            {
                if (bones[b] == null) continue;
                string bn = bones[b].name.ToLowerInvariant();
                if (bn == "arm_l" || bn == "uparm_l") { upperLeftFlags[b] = true; if (bn == "uparm_l" || upArmL < 0) upArmL = b; }
                else if (bn == "arm_r" || bn == "uparm_r") { upperRightFlags[b] = true; if (bn == "uparm_r" || upArmR < 0) upArmR = b; }
                else if (bn == "forearm_l") forearmL = b;
                else if (bn == "forearm_r") forearmR = b;
            }

            ComputeSleeveExtAxis(bones, bindPoses, armsSmr.transform, upArmL, forearmL, out Vector3 dirLMesh, out float stepScaleL);
            ComputeSleeveExtAxis(bones, bindPoses, armsSmr.transform, upArmR, forearmR, out Vector3 dirRMesh, out float stepScaleR);
            if (dirLMesh.sqrMagnitude < 1e-6f && dirRMesh.sqrMagnitude < 1e-6f) return;

            Vector3[] srcVerts = src.vertices;
            Vector3[] srcNorms = src.normals;
            Vector4[] srcTans = src.tangents;
            Vector2[] srcUvs = src.uv;
            bool hasNorms = srcNorms != null && srcNorms.Length == srcVerts.Length;
            bool hasTans = srcTans != null && srcTans.Length == srcVerts.Length;
            bool hasUvs = srcUvs != null && srcUvs.Length == srcVerts.Length;

            var sideMask = new int[srcVerts.Length];
            for (int v = 0; v < bw.Length; v++)
            {
                float wl = SumFlagWeight(bw[v], upperLeftFlags);
                float wr = SumFlagWeight(bw[v], upperRightFlags);
                if (wl > 0.35f && wl >= wr) sideMask[v] = 1;
                else if (wr > 0.35f) sideMask[v] = 2;
            }

            float weldScale = Mathf.Clamp(1000f / Mathf.Max(0.1f, stepScaleL), 100f, 100000f);
            var posKeyMap = new Dictionary<Vector3Int, int>(srcVerts.Length);
            var vertPosId = new int[srcVerts.Length];
            for (int v = 0; v < srcVerts.Length; v++)
            {
                Vector3 p = srcVerts[v];
                var key = new Vector3Int(
                    Mathf.RoundToInt(p.x * weldScale),
                    Mathf.RoundToInt(p.y * weldScale),
                    Mathf.RoundToInt(p.z * weldScale));
                if (!posKeyMap.TryGetValue(key, out int id))
                {
                    id = posKeyMap.Count;
                    posKeyMap[key] = id;
                }
                vertPosId[v] = id;
            }

            var edgeCounts = new Dictionary<ulong, int>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] tris = src.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    CountSpatialEdge(edgeCounts, vertPosId[tris[t]], vertPosId[tris[t + 1]]);
                    CountSpatialEdge(edgeCounts, vertPosId[tris[t + 1]], vertPosId[tris[t + 2]]);
                    CountSpatialEdge(edgeCounts, vertPosId[tris[t + 2]], vertPosId[tris[t]]);
                }
            }

            var leftLoopEdges = new List<(int a, int b)>();
            var rightLoopEdges = new List<(int a, int b)>();
            Vector3 leftCenter = Vector3.zero, rightCenter = Vector3.zero;
            int leftCnt = 0, rightCnt = 0;

            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] tris = src.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    CheckAndRecordBoundaryEdge(i0, i1, vertPosId, edgeCounts, sideMask, leftLoopEdges, rightLoopEdges, srcVerts, ref leftCenter, ref leftCnt, ref rightCenter, ref rightCnt);
                    CheckAndRecordBoundaryEdge(i1, i2, vertPosId, edgeCounts, sideMask, leftLoopEdges, rightLoopEdges, srcVerts, ref leftCenter, ref leftCnt, ref rightCenter, ref rightCnt);
                    CheckAndRecordBoundaryEdge(i2, i0, vertPosId, edgeCounts, sideMask, leftLoopEdges, rightLoopEdges, srcVerts, ref leftCenter, ref leftCnt, ref rightCenter, ref rightCnt);
                }
            }

            if (leftLoopEdges.Count == 0 && rightLoopEdges.Count == 0) return;
            if (leftCnt > 0) leftCenter /= leftCnt;
            if (rightCnt > 0) rightCenter /= rightCnt;

            var verts = new List<Vector3>(srcVerts);
            var norms = hasNorms ? new List<Vector3>(srcNorms) : null;
            var tans = hasTans ? new List<Vector4>(srcTans) : null;
            var uvs = hasUvs ? new List<Vector2>(srcUvs) : null;
            var weights = new List<BoneWeight>(bw);
            var extraTris = new List<int>();

            EmitSleeveCap(leftLoopEdges, leftCenter, verts, norms, tans, uvs, weights, extraTris);
            EmitSleeveCap(rightLoopEdges, rightCenter, verts, norms, tans, uvs, weights, extraTris);

            if (extraTris.Count == 0) return;

            Mesh ext = UnityEngine.Object.Instantiate(src);
            ext.name = "Arm3_CleanArmsMesh";
            ext.colors = null;
            ext.uv2 = null;
            ext.uv3 = null;
            ext.uv4 = null;
            ext.SetVertices(verts);
            if (norms != null) ext.SetNormals(norms);
            if (tans != null) ext.SetTangents(tans);
            if (uvs != null) ext.SetUVs(0, uvs);
            ext.boneWeights = weights.ToArray();

            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] origT = src.GetTriangles(s);
                if (s == 0)
                {
                    var combined = new List<int>(origT.Length + extraTris.Count);
                    combined.AddRange(origT);
                    combined.AddRange(extraTris);
                    ext.SetTriangles(combined, 0, calculateBounds: src.subMeshCount == 1);
                }
                else
                {
                    ext.SetTriangles(origT, s, calculateBounds: s == src.subMeshCount - 1);
                }
            }
            ext.RecalculateBounds();
            SaveMeshAsset(ext, $"{MeshFolder}/Arm3_CleanArmsMesh.asset");
            armsSmr.sharedMesh = ext;
            armsSmr.localBounds = ext.bounds;
        }

        private static void EmitSleeveCap(
            List<(int a, int b)> edges, Vector3 cuffCenter,
            List<Vector3> verts, List<Vector3> norms, List<Vector4> tans, List<Vector2> uvs,
            List<BoneWeight> weights, List<int> outTris)
        {
            if (edges.Count == 0) return;
            int refIdx = edges[0].a;
            int capCenterIdx = verts.Count;
            verts.Add(cuffCenter);
            if (norms != null) norms.Add(norms[refIdx]);
            if (tans != null) tans.Add(tans[refIdx]);
            if (uvs != null) uvs.Add(uvs[refIdx]);
            weights.Add(weights[refIdx]);

            for (int i = 0; i < edges.Count; i++)
            {
                var (a, b) = edges[i];
                outTris.Add(b); outTris.Add(a); outTris.Add(capCenterIdx);
            }
        }

        private static float SumFlagWeight(BoneWeight w, bool[] flags)
        {
            float sw = 0f;
            if (w.boneIndex0 >= 0 && w.boneIndex0 < flags.Length && flags[w.boneIndex0]) sw += w.weight0;
            if (w.boneIndex1 >= 0 && w.boneIndex1 < flags.Length && flags[w.boneIndex1]) sw += w.weight1;
            if (w.boneIndex2 >= 0 && w.boneIndex2 < flags.Length && flags[w.boneIndex2]) sw += w.weight2;
            if (w.boneIndex3 >= 0 && w.boneIndex3 < flags.Length && flags[w.boneIndex3]) sw += w.weight3;
            return sw;
        }

        private static void ComputeSleeveExtAxis(
            Transform[] bones, Matrix4x4[] bindPoses, Transform smrTf,
            int upperIdx, int forearmIdx, out Vector3 dirMesh, out float unitsPerMeter)
        {
            dirMesh = Vector3.zero;
            unitsPerMeter = 1f;
            if (upperIdx < 0 || forearmIdx < 0 || bones[upperIdx] == null || bones[forearmIdx] == null) return;
            Vector3 upMesh = bindPoses[upperIdx].inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 foreMesh = bindPoses[forearmIdx].inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 delta = upMesh - foreMesh;
            if (delta.sqrMagnitude < 1e-8f) return;
            dirMesh = delta.normalized;
            float worldDist = Vector3.Distance(bones[upperIdx].position, bones[forearmIdx].position);
            unitsPerMeter = delta.magnitude / Mathf.Max(0.05f, worldDist);
        }

        private static ulong SpatialEdgeKey(int p0, int p1)
            => p0 < p1 ? ((ulong)(uint)p0 << 32) | (uint)p1 : ((ulong)(uint)p1 << 32) | (uint)p0;

        private static void CountSpatialEdge(Dictionary<ulong, int> map, int p0, int p1)
        {
            if (p0 == p1) return;
            ulong k = SpatialEdgeKey(p0, p1);
            map.TryGetValue(k, out int c);
            map[k] = c + 1;
        }

        private static void CheckAndRecordBoundaryEdge(
            int a, int b, int[] vertPosId, Dictionary<ulong, int> edgeCounts, int[] sideMask,
            List<(int a, int b)> leftEdges, List<(int a, int b)> rightEdges,
            Vector3[] verts, ref Vector3 lSum, ref int lCnt, ref Vector3 rSum, ref int rCnt)
        {
            int pa = vertPosId[a], pb = vertPosId[b];
            if (pa == pb) return;
            if (!edgeCounts.TryGetValue(SpatialEdgeKey(pa, pb), out int c) || c != 1) return;
            if (sideMask[a] == 1 && sideMask[b] == 1)
            {
                leftEdges.Add((a, b));
                lSum += verts[a] + verts[b]; lCnt += 2;
            }
            else if (sideMask[a] == 2 && sideMask[b] == 2)
            {
                rightEdges.Add((a, b));
                rSum += verts[a] + verts[b]; rCnt += 2;
            }
        }

        private static Mesh CloneSkinnedMeshWithTris(Mesh src, string meshName, List<int[]> subTris)
        {
            Mesh copy = UnityEngine.Object.Instantiate(src);
            copy.name = meshName;
            copy.subMeshCount = subTris.Count;
            for (int s = 0; s < subTris.Count; s++)
                copy.SetTriangles(subTris[s], s, calculateBounds: s == subTris.Count - 1);
            copy.RecalculateBounds();
            return copy;
        }

        private static void SaveMeshAsset(Mesh mesh, string assetPath)
        {
            if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(mesh, assetPath);
        }

        private static int FindSubmeshByMaterial(SkinnedMeshRenderer smr, string token)
        {
            if (smr == null) return -1;
            var mats = smr.sharedMaterials;
            string lowTok = token.ToLowerInvariant();
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name.ToLowerInvariant().Contains(lowTok))
                    return i;
            }
            return -1;
        }

        private static Vector3[] BakeSkinnedLocalVertices(SkinnedMeshRenderer smr, out Matrix4x4 l2w)
        {
            l2w = Matrix4x4.identity;
            if (smr == null || smr.sharedMesh == null) return Array.Empty<Vector3>();
            bool prev = smr.updateWhenOffscreen;
            smr.updateWhenOffscreen = true;
            var baked = new Mesh();
            // useScale: true bakes transform.lossyScale accurately without relying on stale smr.bounds
            smr.BakeMesh(baked, true);
            smr.updateWhenOffscreen = prev;

            Vector3[] lv = baked.vertices;
            l2w = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            UnityEngine.Object.DestroyImmediate(baked);
            return lv;
        }

        private static Bounds ComputeSubmeshWorldBounds(SkinnedMeshRenderer smr, int subIdx)
        {
            if (smr == null || smr.sharedMesh == null || subIdx < 0 || subIdx >= smr.sharedMesh.subMeshCount)
                return ComputeSkinnedWorldBounds(smr);
            Vector3[] verts = BakeSkinnedLocalVertices(smr, out Matrix4x4 l2w);
            return ComputeTriBoundsWorld(smr.sharedMesh.GetTriangles(subIdx), verts, l2w);
        }

        private static Bounds ComputeTriBoundsWorld(int[] tris, Vector3[] localVerts, Matrix4x4 l2w)
        {
            if (tris == null || tris.Length == 0 || localVerts == null || localVerts.Length == 0)
                return new Bounds();
            Vector3 first = l2w.MultiplyPoint3x4(localVerts[Mathf.Clamp(tris[0], 0, localVerts.Length - 1)]);
            var b = new Bounds(first, Vector3.zero);
            for (int i = 1; i < tris.Length; i++)
            {
                int vi = tris[i];
                if ((uint)vi < (uint)localVerts.Length)
                    b.Encapsulate(l2w.MultiplyPoint3x4(localVerts[vi]));
            }
            return b;
        }

        private static Bounds ComputeSkinnedWorldBounds(SkinnedMeshRenderer smr)
        {
            if (smr == null || smr.sharedMesh == null) return new Bounds();
            Mesh m = smr.sharedMesh;
            Vector3[] verts = BakeSkinnedLocalVertices(smr, out Matrix4x4 l2w);
            if (verts.Length == 0) return new Bounds();

            if (m.subMeshCount > 0)
            {
                bool hasAny = false;
                Bounds combined = default;
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    int[] tris = m.GetTriangles(s);
                    if (tris == null || tris.Length == 0) continue;
                    Bounds sb = ComputeTriBoundsWorld(tris, verts, l2w);
                    if (!hasAny) { combined = sb; hasAny = true; }
                    else combined.Encapsulate(sb);
                }
                if (hasAny) return combined;
            }

            var b = new Bounds(l2w.MultiplyPoint3x4(verts[0]), Vector3.zero);
            for (int i = 1; i < verts.Length; i++)
                b.Encapsulate(l2w.MultiplyPoint3x4(verts[i]));
            return b;
        }

        private static Bounds ComputeStaticMeshWorldBounds(MeshFilter mf)
        {
            if (mf == null || mf.sharedMesh == null) return new Bounds();
            Vector3[] verts = mf.sharedMesh.vertices;
            Matrix4x4 l2w = mf.transform.localToWorldMatrix;
            var b = verts.Length > 0 ? new Bounds(l2w.MultiplyPoint3x4(verts[0]), Vector3.zero) : new Bounds();
            for (int i = 1; i < verts.Length; i++)
                b.Encapsulate(l2w.MultiplyPoint3x4(verts[i]));
            return b;
        }

        private static Transform FindBoneRecursive(Transform root, string exactName)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, exactName, StringComparison.OrdinalIgnoreCase))
                    return t;
            }
            return null;
        }

        private static void EnsureFolder(string parent, string folder)
        {
            string full = $"{parent}/{folder}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                if (!Directory.Exists(full))
                    AssetDatabase.CreateFolder(parent, folder);
                else
                    AssetDatabase.ImportAsset(full, ImportAssetOptions.ImportRecursive);
            }
        }
    }
}
