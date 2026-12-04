using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using TacticalFPS;

namespace GTA.Editor
{
    /// <summary>
    /// P5 Modular CQB Level Generator:
    /// builds Assets/Scenes/TacticalCQB.unity cleanly via Editor APIs so Unity assigns real GUIDs.
    /// Includes penetrable partitions, metal/wood cover + CoverNodes, NavMesh baker,
    /// player full-body rig, squad mates, tactical AI hostiles, objectives, and audio.
    /// </summary>
    public static class TacticalLevelGenerator
    {
        public const string ScenePath = "Assets/Scenes/TacticalCQB.unity";
        private const string FallbackScenePath = "Assets/Scenes/GTA_StreetSlice.unity";

        [MenuItem("Tools/TacticalFPS/Build Tactical CQB Level")]
        public static void GenerateLevel()
        {
            TacticalAssetGenerator.GenerateAll();

            if (!AssetDatabase.IsValidFolder("Assets/Scenes") && !System.IO.Directory.Exists("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            ConfigureEnvironmentLighting();
            BuildModularCompound();
            BuildAudioAndMission();
            BuildPlayer();
            BuildSquadMates();
            BuildHostiles();
            BuildEventSystem();

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[TacticalLevelGenerator] Generated and saved modular CQB level at {ScenePath}");
        }

        private static void ConfigureEnvironmentLighting()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/GTA_GoldenHourSky.mat");
            if (sky != null) RenderSettings.skybox = sky;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.72f, 0.92f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.84f, 0.68f, 0.52f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.27f, 0.25f, 1f);
            RenderSettings.ambientIntensity = 1.15f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.68f, 0.62f, 0.55f, 1f);
            RenderSettings.fogDensity = 0.008f;

            var sunGo = new GameObject("Sun_DirectionalLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.88f, 0.74f, 1f);
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(46f, -35f, 0f);
            RenderSettings.sun = sun;
        }

        private static void BuildModularCompound()
        {
            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 0;

            var levelRoot = new GameObject("LevelGeometry");
            levelRoot.layer = envLayer;
            levelRoot.AddComponent<RuntimeNavMeshBuilder>();

            var matConcrete = LoadMat("Tac_ConcreteFloor");
            var matWall = LoadMat("Tac_WallExterior");
            var matDrywall = LoadMat("Tac_DrywallPartition");
            var matMetal = LoadMat("Tac_MetalCrate");
            var matWood = LoadMat("Tac_WoodCover");
            var matGravel = LoadMat("Tac_GravelFloor");

            // Modular floors: entry gravel courtyard + main CQB warehouse slab
            CreateBlock("Floor_Courtyard", levelRoot.transform, new Vector3(0f, -0.25f, -12f), new Vector3(28f, 0.5f, 10f), matGravel, envLayer, SurfaceMaterial.Gravel, 4);
            CreateBlock("Floor_MainHall", levelRoot.transform, new Vector3(0f, -0.25f, 5f), new Vector3(28f, 0.5f, 24f), matConcrete, envLayer, SurfaceMaterial.Concrete, 4);

            // Exterior perimeter walls
            CreateBlock("Wall_North", levelRoot.transform, new Vector3(0f, 2.1f, 17f), new Vector3(28f, 4.2f, 0.5f), matWall, envLayer, SurfaceMaterial.Concrete, 3);
            CreateBlock("Wall_South_Left", levelRoot.transform, new Vector3(-8f, 2.1f, -17f), new Vector3(12f, 4.2f, 0.5f), matWall, envLayer, SurfaceMaterial.Concrete, 3);
            CreateBlock("Wall_South_Right", levelRoot.transform, new Vector3(8f, 2.1f, -17f), new Vector3(12f, 4.2f, 0.5f), matWall, envLayer, SurfaceMaterial.Concrete, 3);
            CreateBlock("Wall_South_Center", levelRoot.transform, new Vector3(0f, 2.1f, -17f), new Vector3(4f, 4.2f, 0.5f), matWall, envLayer, SurfaceMaterial.Concrete, 3);
            CreateBlock("Wall_West", levelRoot.transform, new Vector3(-14f, 2.1f, 0f), new Vector3(0.5f, 4.2f, 34f), matWall, envLayer, SurfaceMaterial.Concrete, 3);
            CreateBlock("Wall_East", levelRoot.transform, new Vector3(14f, 2.1f, 0f), new Vector3(0.5f, 4.2f, 34f), matWall, envLayer, SurfaceMaterial.Concrete, 3);

            // Breach wall separating courtyard from warehouse with 2 wide doorway breaches for flanking
            CreateBlock("BreachWall_W", levelRoot.transform, new Vector3(-10.5f, 2.1f, -7f), new Vector3(7f, 4.2f, 0.45f), matWall, envLayer, SurfaceMaterial.Concrete, 3);
            CreateBlock("BreachWall_Mid", levelRoot.transform, new Vector3(0f, 2.1f, -7f), new Vector3(7f, 4.2f, 0.45f), matWall, envLayer, SurfaceMaterial.Concrete, 3);
            CreateBlock("BreachWall_E", levelRoot.transform, new Vector3(10.5f, 2.1f, -7f), new Vector3(7f, 4.2f, 0.45f), matWall, envLayer, SurfaceMaterial.Concrete, 3);

            // Penetrable drywall interior room partitions (penetration cost = 1)
            CreateBlock("Partition_Office_W", levelRoot.transform, new Vector3(-5.5f, 1.8f, 3.5f), new Vector3(0.22f, 3.6f, 9f), matDrywall, envLayer, SurfaceMaterial.Drywall, 1);
            CreateBlock("Partition_Office_N", levelRoot.transform, new Vector3(-9.5f, 1.8f, 8.0f), new Vector3(6f, 3.6f, 0.22f), matDrywall, envLayer, SurfaceMaterial.Drywall, 1);
            CreateBlock("Partition_EastBay", levelRoot.transform, new Vector3(6.0f, 1.8f, 5.5f), new Vector3(0.22f, 3.6f, 10f), matDrywall, envLayer, SurfaceMaterial.Drywall, 1);
            CreateBlock("Partition_CenterSplit", levelRoot.transform, new Vector3(0f, 1.8f, 9.5f), new Vector3(6.5f, 3.6f, 0.22f), matDrywall, envLayer, SurfaceMaterial.Drywall, 1);

            // Tactical cover crates + auto-generated CoverNodes on safe sides
            CreateCoverCrate("Cover_Courtyard_L", levelRoot.transform, new Vector3(-4.5f, 0.65f, -10.5f), new Vector3(2.2f, 1.3f, 1.1f), matWood, envLayer, SurfaceMaterial.Wood, 1);
            CreateCoverCrate("Cover_Courtyard_R", levelRoot.transform, new Vector3(4.5f, 0.65f, -10.5f), new Vector3(2.2f, 1.3f, 1.1f), matMetal, envLayer, SurfaceMaterial.Metal, 2);

            CreateCoverCrate("Cover_Hall_Center1", levelRoot.transform, new Vector3(-1.5f, 0.7f, -1.5f), new Vector3(2.4f, 1.4f, 1.2f), matMetal, envLayer, SurfaceMaterial.Metal, 2);
            CreateCoverCrate("Cover_Hall_Center2", levelRoot.transform, new Vector3(2.8f, 0.65f, 2.2f), new Vector3(2.0f, 1.3f, 1.2f), matWood, envLayer, SurfaceMaterial.Wood, 1);
            CreateCoverCrate("Cover_WestFlank", levelRoot.transform, new Vector3(-9.8f, 0.65f, 1.0f), new Vector3(2.2f, 1.3f, 1.1f), matWood, envLayer, SurfaceMaterial.Wood, 1);
            CreateCoverCrate("Cover_EastFlank", levelRoot.transform, new Vector3(9.8f, 0.7f, 1.8f), new Vector3(2.2f, 1.4f, 1.1f), matMetal, envLayer, SurfaceMaterial.Metal, 2);
            CreateCoverCrate("Cover_BackNorth_L", levelRoot.transform, new Vector3(-4.2f, 0.7f, 13.0f), new Vector3(2.4f, 1.4f, 1.2f), matMetal, envLayer, SurfaceMaterial.Metal, 2);
            CreateCoverCrate("Cover_BackNorth_R", levelRoot.transform, new Vector3(4.2f, 0.65f, 13.0f), new Vector3(2.4f, 1.3f, 1.2f), matWood, envLayer, SurfaceMaterial.Wood, 1);

            // At most 2 interior point lights (strictly obeys LOW tier 2-additional-light budget)
            CreateCeilingLight("Light_MainHall", levelRoot.transform, new Vector3(0f, 3.8f, 1f), new Color(1.0f, 0.88f, 0.70f, 1f));
            CreateCeilingLight("Light_NorthBay", levelRoot.transform, new Vector3(0f, 3.8f, 11.5f), new Color(0.82f, 0.90f, 1.0f, 1f));
        }

        private static void BuildAudioAndMission()
        {
            var audioGo = new GameObject("TacticalAudioManager");
            var audioMgr = audioGo.AddComponent<TacticalAudioManager>();
            var soAudio = new SerializedObject(audioMgr);
            soAudio.FindProperty("pistolFireClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Weapon/Pistol_Fire.wav");
            soAudio.FindProperty("reloadClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Weapon/Pistol_Reload.wav");
            soAudio.FindProperty("impactClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Weapon/Bullet_Impact.wav");

            SerializedProperty stepsProp = soAudio.FindProperty("stoneFootstepClips");
            var stepPaths = new[]
            {
                "Assets/Audio/Character/Footsteps_Stone_A_01.wav",
                "Assets/Audio/Character/Footsteps_Stone_A_02.wav",
                "Assets/Audio/Character/Footsteps_Stone_A_03.wav",
                "Assets/Audio/Character/Footsteps_Stone_A_04.wav"
            };
            stepsProp.arraySize = stepPaths.Length;
            for (int i = 0; i < stepPaths.Length; i++)
                stepsProp.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(stepPaths[i]);
            soAudio.ApplyModifiedPropertiesWithoutUndo();

            var missionGo = new GameObject("MissionManager");
            missionGo.AddComponent<MissionManager>();

            // Objective 1: Intel Terminal in North-West bay
            var intelGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            intelGo.name = "Objective_IntelTerminal";
            intelGo.transform.position = new Vector3(-9.5f, 0.55f, 13.5f);
            intelGo.transform.localScale = new Vector3(0.9f, 1.1f, 0.6f);
            intelGo.GetComponent<Renderer>().sharedMaterial = LoadMat("Tac_ObjectiveGlow");
            intelGo.AddComponent<ObjectiveInteractable>().Configure(ObjectiveKind.IntelTerminal, 2.8f, 2.0f);

            // Objective 2: Extraction Zone in South Courtyard
            var exfilGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            exfilGo.name = "Objective_ExtractionZone";
            Object.DestroyImmediate(exfilGo.GetComponent<Collider>());
            exfilGo.transform.position = new Vector3(0f, 0.03f, -14.2f);
            exfilGo.transform.localScale = new Vector3(3.2f, 0.03f, 3.2f);
            exfilGo.GetComponent<Renderer>().sharedMaterial = LoadMat("Tac_ExfilZone");
            exfilGo.AddComponent<ObjectiveInteractable>().Configure(ObjectiveKind.ExtractionZone, 2.8f, 0.1f);
        }

        private static void BuildPlayer()
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer < 0) playerLayer = 0;

            var playerGo = new GameObject("FPS_Player");
            playerGo.tag = "Player";
            playerGo.layer = playerLayer;
            playerGo.transform.position = new Vector3(0f, 0.05f, -14.0f);

            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.78f;
            cc.radius = 0.34f;
            cc.center = new Vector3(0f, 0.89f, 0f);
            cc.stepOffset = 0.35f;

            playerGo.AddComponent<FPSInputHub>();
            var fpsCtrl = playerGo.AddComponent<FPSController>();
            playerGo.AddComponent<PlayerHealth>();

            // Full-body humanoid Chal_Rig + Animator
            Animator playerAnim = null;
            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Character/Chal_Rig.fbx");
            if (rigPrefab != null)
            {
                var rigInst = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
                rigInst.transform.SetParent(playerGo.transform, false);
                playerAnim = rigInst.GetComponent<Animator>() ?? rigInst.AddComponent<Animator>();
                playerAnim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Character/GTA_Character.controller");
                playerAnim.applyRootMotion = false;
            }

            // Camera + AudioListener + URP Additional Camera Data
            var camGo = new GameObject("FPS_Camera", typeof(Camera), typeof(AudioListener), typeof(UnityEngine.Rendering.Universal.UniversalAdditionalCameraData));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(playerGo.transform, false);
            var fpsCam = camGo.GetComponent<Camera>();

            // Bodycam Volume + Effect
            var volGo = new GameObject("BodycamVolume", typeof(Volume));
            volGo.transform.SetParent(playerGo.transform, false);
            var bodycamVol = volGo.GetComponent<Volume>();
            var bodycam = playerGo.AddComponent<BodycamRigEffect>();

            // WeaponController wired with 5 fictional WeaponConfigs + VFX materials
            var weaponCtrl = playerGo.AddComponent<WeaponController>();
            var soWep = new SerializedObject(weaponCtrl);
            WeaponConfig[] weapons = TacticalAssetGenerator.LoadAllWeapons();
            SerializedProperty arrProp = soWep.FindProperty("arsenal");
            arrProp.arraySize = weapons.Length;
            for (int i = 0; i < weapons.Length; i++)
                arrProp.GetArrayElementAtIndex(i).objectReferenceValue = weapons[i];

            soWep.FindProperty("fpsController").objectReferenceValue = fpsCtrl;
            soWep.FindProperty("muzzleFlashMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Weapon/GTA_MuzzleFlash.mat");
            soWep.FindProperty("tracerMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Weapon/GTA_Tracer.mat");
            soWep.FindProperty("bulletDecalMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Weapon/GTA_BulletHoleDecal.mat");
            soWep.ApplyModifiedPropertiesWithoutUndo();

            var soFps = new SerializedObject(fpsCtrl);
            if (playerAnim != null) soFps.FindProperty("animator").objectReferenceValue = playerAnim;
            soFps.FindProperty("fpsCamera").objectReferenceValue = fpsCam;
            soFps.FindProperty("weaponController").objectReferenceValue = weaponCtrl;
            soFps.FindProperty("bodycamEffect").objectReferenceValue = bodycam;
            soFps.ApplyModifiedPropertiesWithoutUndo();

            var soBodycam = new SerializedObject(bodycam);
            soBodycam.FindProperty("fpsController").objectReferenceValue = fpsCtrl;
            soBodycam.FindProperty("postProcessVolume").objectReferenceValue = bodycamVol;
            soBodycam.ApplyModifiedPropertiesWithoutUndo();

            var hud = playerGo.AddComponent<FPSTouchHUD>();
            var soHud = new SerializedObject(hud);
            soHud.FindProperty("weaponController").objectReferenceValue = weaponCtrl;
            soHud.FindProperty("bodycamEffect").objectReferenceValue = bodycam;
            soHud.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildSquadMates()
        {
            var alpha = SpawnHumanoidUnit("SquadMate_Alpha", new Vector3(-2.2f, 0.05f, -15.0f), Quaternion.identity, isSquadMate: true);
            alpha.GetComponent<SquadMateAI>()?.Configure(new Vector3(-2.4f, 0f, -2.2f));
            var bravo = SpawnHumanoidUnit("SquadMate_Bravo", new Vector3(2.2f, 0.05f, -15.0f), Quaternion.identity, isSquadMate: true);
            bravo.GetComponent<SquadMateAI>()?.Configure(new Vector3(2.4f, 0f, -2.2f));
        }

        private static void BuildHostiles()
        {
            var spawns = new[]
            {
                new Vector3(-3.0f, 0.05f, -4.0f),
                new Vector3(3.5f, 0.05f, -3.5f),
                new Vector3(-9.5f, 0.05f, 2.5f),
                new Vector3(9.5f, 0.05f, 3.0f),
                new Vector3(-3.5f, 0.05f, 11.5f),
                new Vector3(4.0f, 0.05f, 12.0f),
            };

            for (int i = 0; i < spawns.Length; i++)
                SpawnHumanoidUnit($"Hostile_OPFOR_{i + 1}", spawns[i], Quaternion.Euler(0f, 180f, 0f), isSquadMate: false);
        }

        private static GameObject SpawnHumanoidUnit(string unitName, Vector3 pos, Quaternion rot, bool isSquadMate)
        {
            var go = new GameObject(unitName);
            go.transform.position = pos;
            go.transform.rotation = rot;

            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.38f;
            agent.height = 1.8f;
            agent.speed = isSquadMate ? 4.2f : 3.4f;
            agent.stoppingDistance = isSquadMate ? 1.8f : 1.2f;

            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Character/Chal_Rig.fbx");
            if (rigPrefab != null)
            {
                var rigInst = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
                rigInst.transform.SetParent(go.transform, false);
                var anim = rigInst.GetComponent<Animator>() ?? rigInst.AddComponent<Animator>();
                anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Character/GTA_Character.controller");
                anim.applyRootMotion = false;
                foreach (var r in rigInst.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.ToLowerInvariant().Contains("sword")) r.enabled = false;
                }
            }

            if (isSquadMate) go.AddComponent<SquadMateAI>();
            else go.AddComponent<TacticalAI>();
            return go;
        }

        private static void BuildEventSystem()
        {
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            TacticalAssetGenerator.AssignUIActions(es.GetComponent<InputSystemUIInputModule>());
        }

        private static GameObject CreateBlock(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, int layer, SurfaceMaterial surf, int penCost)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            go.AddComponent<SurfaceTag>().Configure(surf, penCost);
            return go;
        }

        private static void CreateCoverCrate(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, int layer, SurfaceMaterial surf, int penCost)
        {
            CreateBlock(name, parent, pos, scale, mat, layer, surf, penCost);

            // Place CoverNodes on North & South faces so agents can take cover from either side
            CreateCoverNode($"{name}_CoverN", parent, pos + new Vector3(0f, -pos.y + 0.05f, scale.z * 0.5f + 0.65f), Vector3.forward);
            CreateCoverNode($"{name}_CoverS", parent, pos + new Vector3(0f, -pos.y + 0.05f, -(scale.z * 0.5f + 0.65f)), Vector3.back);
        }

        private static void CreateCoverNode(string name, Transform parent, Vector3 pos, Vector3 safeNormal)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<CoverNode>().Configure(safeNormal, true);
        }

        private static void CreateCeilingLight(string name, Transform parent, Vector3 pos, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = 6.5f;
            l.range = 14f;
            l.shadows = LightShadows.None;
        }

        private static Material LoadMat(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Material>($"{TacticalAssetGenerator.TacticalMatsFolder}/{name}.mat");
        }

        public static void EnsureBuildScenesRegistered() => RegisterBuildScenes();

        private static void RegisterBuildScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
            if (System.IO.File.Exists(FallbackScenePath))
                scenes.Add(new EditorBuildSettingsScene(FallbackScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
