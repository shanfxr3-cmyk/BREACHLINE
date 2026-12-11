using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using TacticalFPS;

namespace GTA.Editor
{
    /// <summary>
    /// Builds the AAA 3D Main Menu diorama scene (Assets/Scenes/MainMenu.unity):
    /// moody safehouse tactical stage with Nathan Kane (AEGIS-1), Intel Briefing Console,
    /// Armory 3D Weapon Showcase Pedestal, rim/key lighting, Audio, EventSystem, and AAA3DMainMenu UI.
    /// </summary>
    public static class MainMenuGenerator
    {
        public const string ScenePath = "Assets/Scenes/MainMenu.unity";
        private const string SlateFloorMatPath = "Assets/Resources/Materials/Menu_SlateFloor.mat";
        private const string AlertGlowMatPath = "Assets/Resources/Materials/Menu_ArchitectAlert.mat";

        [MenuItem("Tools/TacticalFPS/Build AAA 3D Main Menu")]
        public static void GenerateMenuScene()
        {
            TacticalAssetGenerator.GenerateAll();
            if (!AssetDatabase.IsValidFolder("Assets/Scenes") && !Directory.Exists("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            Scene prevScene = SceneManager.GetActiveScene();
            string prevPath = prevScene.path;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureMenuLighting();
            BuildMenuDioramaStage(out Transform heroRoot, out Animator heroAnim, out Transform weaponPivot);
            BuildMenuControllers(heroRoot, heroAnim, weaponPivot);
            BuildEventSystem();

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterAllBuildScenes();
            AssetDatabase.SaveAssets();

            if (!string.IsNullOrEmpty(prevPath) && File.Exists(prevPath) && prevPath != ScenePath)
                EditorSceneManager.OpenScene(prevPath, OpenSceneMode.Single);

            Debug.Log($"[MainMenuGenerator] Generated AAA 3D MainMenu scene at {ScenePath}");
        }

        private static void ConfigureMenuLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.22f, 0.30f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.10f, 0.13f, 0.18f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.06f, 0.08f, 1f);
            RenderSettings.ambientIntensity = 0.85f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.03f, 0.04f, 0.06f, 1f);
            RenderSettings.fogStartDistance = 9f;
            RenderSettings.fogEndDistance = 26f;

            // Hero Key Directional Light
            var keyGo = new GameObject("Menu_KeySunLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(0.95f, 0.90f, 0.84f, 1f);
            key.intensity = 1.15f;
            key.shadows = LightShadows.Hard;
            key.shadowStrength = 0.65f;
            key.shadowBias = 0.02f;
            keyGo.transform.rotation = Quaternion.Euler(34f, -38f, 0f);
            RenderSettings.sun = key;

            // Cool 5800K Overhead Fluorescent Rim + Warm 3200K Desk Lamps (AAA warm-vs-cool contrast)
            CreatePointLight("Menu_OverheadFluorescentL", new Vector3(-1.4f, 3.3f, 0.8f), new Color(0.76f, 0.88f, 1.00f, 1f), 2.4f, 10f);
            CreatePointLight("Menu_OverheadFluorescentR", new Vector3(3.8f, 3.3f, 1.2f), new Color(0.76f, 0.88f, 1.00f, 1f), 2.2f, 10f);
            CreatePointLight("Menu_IntelWarmDeskLamp", new Vector3(1.85f, 1.55f, 0.95f), new Color(1.00f, 0.68f, 0.34f, 1f), 2.6f, 5.5f);
            CreatePointLight("Menu_ArmoryWarmDeskLamp", new Vector3(5.05f, 1.65f, 0.95f), new Color(1.00f, 0.72f, 0.40f, 1f), 2.8f, 6.0f);
        }

        private static void CreatePointLight(string name, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static void BuildMenuDioramaStage(out Transform heroRoot, out Animator heroAnim, out Transform weaponPivot)
        {
            var stage = new GameObject("MainMenu_Stage3D");

            Material slateFloorMat = GetOrCreateSavedMat(SlateFloorMatPath, new Color(0.09f, 0.10f, 0.12f, 1f), metallic: 0.15f, smoothness: 0.34f, emission: Color.black);
            Material alertGlowMat = GetOrCreateSavedMat(AlertGlowMatPath, new Color(0.85f, 0.18f, 0.16f, 1f), metallic: 0f, smoothness: 0.2f, emission: new Color(0.95f, 0.20f, 0.18f, 1f) * 1.6f);
            Material matWall = LoadMat("Tac_WallExterior");
            Material matSteel = LoadMat("Tac_SteelDark");
            Material matCrate = LoadMat("Tac_MetalCrate");
            Material matContainer = LoadMat("Tac_ContainerRust");
            Material matObjective = LoadMat("Tac_ObjectiveGlow");

            // Dark matte stage floor
            var floor = CreateStageBlock("Stage_Floor", stage.transform, new Vector3(1.5f, -0.05f, 1.5f), new Vector3(32f, 0.1f, 28f), 0f, slateFloorMat, castShadow: false);
            floor.GetComponent<Renderer>().receiveShadows = true;

            // Atmospheric safehouse backdrop walls & shipping container flank silhouettes
            CreateStageBlock("Backdrop_RearWall", stage.transform, new Vector3(2.0f, 2.4f, 4.6f), new Vector3(18f, 4.8f, 0.45f), 0f, matWall);
            CreateStageBlock("Backdrop_PillarL", stage.transform, new Vector3(-2.6f, 2.4f, 3.2f), new Vector3(0.65f, 4.8f, 0.65f), 15f, matSteel);
            CreateStageBlock("Backdrop_PillarM", stage.transform, new Vector3(2.8f, 2.4f, 3.8f), new Vector3(0.65f, 4.8f, 0.65f), 0f, matSteel);
            CreateStageBlock("Backdrop_ContainerL", stage.transform, new Vector3(-4.5f, 1.35f, 2.0f), new Vector3(2.4f, 2.7f, 5.2f), 22f, matContainer);
            CreateStageBlock("Backdrop_CratesR", stage.transform, new Vector3(6.8f, 0.65f, 2.4f), new Vector3(1.3f, 1.3f, 1.3f), -18f, matCrate);

            // Architect Alert Wall Monitor Frame behind Briefing Console
            CreateStageBlock("Architect_DisplayFrame", stage.transform, new Vector3(1.35f, 1.68f, 4.30f), new Vector3(2.6f, 1.35f, 0.12f), 0f, matSteel);
            CreateStageBlock("Architect_DisplaySignal", stage.transform, new Vector3(1.35f, 1.68f, 4.22f), new Vector3(2.36f, 1.12f, 0.05f), 0f, alertGlowMat, castShadow: false);

            // Nathan Kane (AEGIS-1) 3D Hero Operator Rig
            heroRoot = null;
            heroAnim = null;
            var rigPrefab = TacticalAssetGenerator.ResolveCharacterRigPrefab(out Avatar customAvatar);
            var opGo = new GameObject("Hero_NathanKane_AEGIS1");
            opGo.transform.SetParent(stage.transform, false);
            opGo.transform.position = new Vector3(-0.85f, 0.0f, 0.25f);
            opGo.transform.rotation = Quaternion.Euler(0f, 158f, 0f);
            heroRoot = opGo.transform;

            if (rigPrefab != null)
            {
                var rigInst = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, opGo.transform);
                heroAnim = rigInst.GetComponent<Animator>() ?? rigInst.AddComponent<Animator>();
                if (customAvatar != null) heroAnim.avatar = customAvatar;
                heroAnim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Character/GTA_Character.controller");
                heroAnim.applyRootMotion = false;
                foreach (var r in rigInst.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.ToLowerInvariant().Contains("sword")) r.enabled = false;
                }
                AttachKinemationWeaponPropToHand(heroAnim, "Assets/KINEMATION/FPSAnimationPack/Prefabs/MX16A4.prefab",
                    new Vector3(0.02f, 0.04f, 0.02f), new Vector3(0f, 90f, -90f));
            }

            // Overhead fluorescent light fixtures + Reflection Probe for crisp gunmetal speculars
            Material tubeMat = GetOrCreateSavedMat("Assets/Resources/Materials/Menu_FluorescentTube.mat", Color.white, metallic: 0f, smoothness: 0.1f, emission: new Color(0.85f, 0.94f, 1.0f, 1f) * 2.2f);
            CreateStageBlock("Ceiling_Fluorescent_L", stage.transform, new Vector3(-1.4f, 3.6f, 0.8f), new Vector3(1.8f, 0.06f, 0.12f), 0f, tubeMat, castShadow: false);
            CreateStageBlock("Ceiling_Fluorescent_R", stage.transform, new Vector3(3.8f, 3.6f, 1.2f), new Vector3(1.8f, 0.06f, 0.12f), 0f, tubeMat, castShadow: false);

            var probeGo = new GameObject("Safehouse_ReflectionProbe", typeof(ReflectionProbe));
            probeGo.transform.SetParent(stage.transform, false);
            probeGo.transform.position = new Vector3(1.5f, 1.8f, 1.2f);
            var probe = probeGo.GetComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.size = new Vector3(18f, 8f, 14f);
            probe.resolution = 128;

            // Tactical Briefing Table & Intel Props (zero neon cyan slabs)
            Material matRubberMat = GetOrCreateSavedMat("Assets/Resources/Materials/Menu_RubberMat.mat", new Color(0.06f, 0.07f, 0.08f, 1f), metallic: 0.05f, smoothness: 0.22f, emission: Color.black);
            Material matDossierFolder = GetOrCreateSavedMat("Assets/Resources/Materials/Menu_DossierManila.mat", new Color(0.56f, 0.45f, 0.28f, 1f), metallic: 0f, smoothness: 0.18f, emission: Color.black);
            CreateStageBlock("Briefing_ConsoleBase", stage.transform, new Vector3(1.35f, 0.42f, 0.85f), new Vector3(1.85f, 0.84f, 0.98f), 0f, matSteel);
            CreateStageBlock("Briefing_DeskMat", stage.transform, new Vector3(1.35f, 0.85f, 0.85f), new Vector3(1.25f, 0.015f, 0.68f), 0f, matRubberMat, castShadow: false);
            CreateStageBlock("Briefing_DossierFolder", stage.transform, new Vector3(1.15f, 0.865f, 0.82f), new Vector3(0.36f, 0.02f, 0.26f), -12f, matDossierFolder, castShadow: false);
            var mk2 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Models/External/Prop_MK2Grenade.prefab");
            if (mk2 != null)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(mk2, stage.transform);
                g.transform.position = new Vector3(1.82f, 0.89f, 0.72f);
                g.transform.localScale = Vector3.one * 0.9f;
            }
            var lantern = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/gaslantern.FBX");
            if (lantern != null)
            {
                var lInst = (GameObject)PrefabUtility.InstantiatePrefab(lantern, stage.transform);
                lInst.transform.position = new Vector3(1.92f, 0.84f, 1.02f);
                NormalizeStageProp(lInst, targetHeight: 0.34f, fallbackMat: matSteel);
            }

            // Armory Gunsmith Workbench + Rubber Mat + Metal Gunsmith Vise (no glowing cyan slab)
            CreateStageBlock("Armory_WorkbenchBase", stage.transform, new Vector3(4.40f, 0.45f, 0.90f), new Vector3(2.10f, 0.90f, 1.20f), 0f, matSteel);
            CreateStageBlock("Armory_RubberWorkMat", stage.transform, new Vector3(4.40f, 0.91f, 0.90f), new Vector3(1.75f, 0.018f, 0.92f), 0f, matRubberMat, castShadow: false);
            CreateStageBlock("Armory_ViseRail", stage.transform, new Vector3(4.40f, 0.945f, 0.90f), new Vector3(0.68f, 0.045f, 0.14f), 0f, matSteel);
            CreateStageBlock("Armory_ViseCradleL", stage.transform, new Vector3(4.18f, 1.04f, 0.90f), new Vector3(0.055f, 0.17f, 0.08f), 0f, matSteel);
            CreateStageBlock("Armory_ViseCradleR", stage.transform, new Vector3(4.62f, 1.04f, 0.90f), new Vector3(0.055f, 0.17f, 0.08f), 0f, matSteel);
            CreateStageBlock("Armory_PegboardBack", stage.transform, new Vector3(4.40f, 1.95f, 1.65f), new Vector3(2.20f, 1.35f, 0.06f), 0f, matSteel);

            var pivotGo = new GameObject("Armory_WeaponPivot");
            pivotGo.transform.SetParent(stage.transform, false);
            pivotGo.transform.position = new Vector3(4.40f, 1.24f, 0.90f);
            weaponPivot = pivotGo.transform;
        }

        private static void BuildMenuControllers(Transform heroRoot, Animator heroAnim, Transform weaponPivot)
        {
            // Camera
            var camGo = new GameObject("Menu_Camera", typeof(Camera), typeof(AudioListener), typeof(UnityEngine.Rendering.Universal.UniversalAdditionalCameraData));
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(-1.65f, 1.48f, -2.55f);
            camGo.transform.LookAt(new Vector3(-0.15f, 1.18f, 0.35f));
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 120f;

            // Audio & Input
            var audioGo = new GameObject("TacticalAudioManager");
            var audioMgr = audioGo.AddComponent<TacticalAudioManager>();
            var soAudio = new SerializedObject(audioMgr);
            var hgn = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ExternalPacks/WeaponSFX/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_01.wav");
            if (hgn != null && soAudio.FindProperty("pistolFireClip") != null)
                soAudio.FindProperty("pistolFireClip").objectReferenceValue = hgn;
            soAudio.ApplyModifiedPropertiesWithoutUndo();

            var inputGo = new GameObject("FPSInputHub");
            inputGo.AddComponent<FPSInputHub>();

            // AAA 3D Main Menu Controller
            var menuGo = new GameObject("MainMenuController");
            var menu = menuGo.AddComponent<AAA3DMainMenu>();
            var soMenu = new SerializedObject(menu);
            soMenu.FindProperty("menuCamera").objectReferenceValue = cam;
            soMenu.FindProperty("heroOperatorRoot").objectReferenceValue = heroRoot;
            soMenu.FindProperty("heroAnimator").objectReferenceValue = heroAnim;
            soMenu.FindProperty("weaponPivot").objectReferenceValue = weaponPivot;
            soMenu.FindProperty("defaultWeaponMaterial").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Tac_WeaponBase.mat");

            WeaponConfig[] weapons = TacticalAssetGenerator.LoadAllWeapons();
            var arrProp = soMenu.FindProperty("arsenal");
            arrProp.arraySize = weapons.Length;
            for (int i = 0; i < weapons.Length; i++)
                arrProp.GetArrayElementAtIndex(i).objectReferenceValue = weapons[i];

            string[] kinWeaponNames =
            {
                "AK", "ASVal", "DGL50", "Drake-12", "G3", "KXG12", "Kar98k", "Kolibri", "L96X", "M1911",
                "MGX5", "MPS5", "MX16A4", "Mk14EBR", "PDW90", "RPG", "SVD", "Striker-V", "Viper-357", "X18"
            };
            var kinList = new List<GameObject>();
            foreach (string wn in kinWeaponNames)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/KINEMATION/FPSAnimationPack/Prefabs/{wn}.prefab");
                if (p != null) kinList.Add(p);
            }
            var kinProp = soMenu.FindProperty("kinemationWeaponPrefabs");
            if (kinProp != null)
            {
                kinProp.arraySize = kinList.Count;
                for (int i = 0; i < kinList.Count; i++)
                    kinProp.GetArrayElementAtIndex(i).objectReferenceValue = kinList[i];
            }

            soMenu.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildEventSystem()
        {
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            TacticalAssetGenerator.AssignUIActions(es.GetComponent<InputSystemUIInputModule>());
        }

        public static void AttachKinemationWeaponPropToHand(Animator anim, string prefabAssetPath, Vector3 localPos, Vector3 localEuler)
        {
            if (anim == null) return;
            Transform hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null)
            {
                foreach (Transform t in anim.GetComponentsInChildren<Transform>(true))
                {
                    string nl = t.name.ToLowerInvariant();
                    if (nl.Contains("righthand") || nl.Contains("hand_r") || nl.Contains("hand.r") || nl.Contains("r_hand"))
                    {
                        hand = t;
                        break;
                    }
                }
            }
            if (hand == null) return;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabAssetPath);
            if (prefab == null) return;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, hand);
            if (inst == null) return;
            if (PrefabUtility.IsPartOfPrefabInstance(inst))
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            inst.name = "AI_CarbineProp";
            foreach (var mb in inst.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            foreach (var a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
            foreach (var aud in inst.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(aud);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(localEuler);
            inst.transform.localScale = Vector3.one;
        }

        private static void NormalizeStageProp(GameObject inst, float targetHeight, Material fallbackMat)
        {
            if (inst == null) return;
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            Bounds? combined = null;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.On;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || mats[i].shader == null || !mats[i].shader.name.StartsWith("Universal Render Pipeline"))
                    {
                        if (fallbackMat != null) mats[i] = fallbackMat;
                        else if (mats[i] != null && urpLit != null) mats[i].shader = urpLit;
                    }
                }
                r.sharedMaterials = mats;
                if (!combined.HasValue) combined = r.bounds;
                else { var b = combined.Value; b.Encapsulate(r.bounds); combined = b; }
            }
            if (combined.HasValue && combined.Value.size.y > 0.005f)
            {
                float s = Mathf.Clamp(targetHeight / combined.Value.size.y, 0.01f, 40f);
                inst.transform.localScale = Vector3.one * s;
            }
        }

        private static GameObject CreateStageBlock(string name, Transform parent, Vector3 pos, Vector3 scale, float yawDeg, Material mat, bool castShadow = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                if (mat != null) r.sharedMaterial = mat;
                r.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            return go;
        }

        private static Material LoadMat(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Material>($"{TacticalAssetGenerator.TacticalMatsFolder}/{name}.mat");
        }

        private static Material GetOrCreateSavedMat(string path, Color color, float metallic, float smoothness, Color emission)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder("Assets/Resources/Materials"))
                AssetDatabase.CreateFolder("Assets/Resources", "Materials");

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static void RegisterAllBuildScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            if (File.Exists(ScenePath))
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            if (File.Exists(TacticalLevelGenerator.ScenePath))
                scenes.Add(new EditorBuildSettingsScene(TacticalLevelGenerator.ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
