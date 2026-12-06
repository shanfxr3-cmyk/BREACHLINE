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
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.64f, 0.76f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.50f, 0.54f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.23f, 0.25f, 1f);
            RenderSettings.ambientIntensity = 1.05f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.56f, 0.60f, 0.65f, 1f);
            RenderSettings.fogDensity = 0.006f;

            var sunGo = new GameObject("Sun_DirectionalLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.90f, 1f);
            sun.intensity = 1.9f;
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
            var matContainerRust = LoadMat("Tac_ContainerRust");
            var matWood = LoadMat("Tac_WoodCover");
            var matGravel = LoadMat("Tac_GravelFloor");
            var matSteelDark = LoadMat("Tac_SteelDark");
            var matBarrier = LoadMat("Tac_ConcreteBarrier");

            // Modular floors: entry gravel courtyard + main CQB warehouse slab
            CreateBlock("Floor_Courtyard", levelRoot.transform, new Vector3(0f, -0.25f, -12f), new Vector3(28f, 0.5f, 10f), matGravel, envLayer, SurfaceMaterial.Gravel, 4);
            CreateBlock("Floor_MainHall", levelRoot.transform, new Vector3(0f, -0.25f, 5f), new Vector3(28f, 0.5f, 24f), matConcrete, envLayer, SurfaceMaterial.Concrete, 4);

            // Exterior perimeter walls with architectural plinths, coping & steel pillars
            CreateWallWithTrim("Wall_North", levelRoot.transform, new Vector3(0f, 2.1f, 17f), new Vector3(28f, 4.2f, 0.5f), matWall, matSteelDark, envLayer, SurfaceMaterial.Concrete, 3);
            CreateWallWithTrim("Wall_South_Left", levelRoot.transform, new Vector3(-8f, 2.1f, -17f), new Vector3(12f, 4.2f, 0.5f), matWall, matSteelDark, envLayer, SurfaceMaterial.Concrete, 3);
            CreateWallWithTrim("Wall_South_Right", levelRoot.transform, new Vector3(8f, 2.1f, -17f), new Vector3(12f, 4.2f, 0.5f), matWall, matSteelDark, envLayer, SurfaceMaterial.Concrete, 3);
            CreateWallWithTrim("Wall_South_Center", levelRoot.transform, new Vector3(0f, 2.1f, -17f), new Vector3(4f, 4.2f, 0.5f), matWall, matSteelDark, envLayer, SurfaceMaterial.Concrete, 3);
            CreateWallWithTrim("Wall_West", levelRoot.transform, new Vector3(-14f, 2.1f, 0f), new Vector3(0.5f, 4.2f, 34f), matWall, matSteelDark, envLayer, SurfaceMaterial.Concrete, 3);
            CreateWallWithTrim("Wall_East", levelRoot.transform, new Vector3(14f, 2.1f, 0f), new Vector3(0.5f, 4.2f, 34f), matWall, matSteelDark, envLayer, SurfaceMaterial.Concrete, 3);

            // Overhead steel warehouse roof trusses for architectural silhouette & shadow interest
            for (float z = -4f; z <= 14f; z += 6f)
                CreateDecorativePart($"RoofTruss_{z:0}", PrimitiveType.Cube, levelRoot.transform, new Vector3(0f, 4.35f, z), new Vector3(27.8f, 0.28f, 0.26f), matSteelDark, envLayer);

            // Breach wall separating courtyard from warehouse + steel doorframe portals at X=-5.25 and X=+5.25
            CreateWallWithTrim("BreachWall_W", levelRoot.transform, new Vector3(-10.5f, 2.1f, -7f), new Vector3(7f, 4.2f, 0.45f), matWall, matSteelDark, envLayer, SurfaceMaterial.Concrete, 3);
            CreateWallWithTrim("BreachWall_Mid", levelRoot.transform, new Vector3(0f, 2.1f, -7f), new Vector3(7f, 4.2f, 0.45f), matWall, matSteelDark, envLayer, SurfaceMaterial.Concrete, 3);
            CreateWallWithTrim("BreachWall_E", levelRoot.transform, new Vector3(10.5f, 2.1f, -7f), new Vector3(7f, 4.2f, 0.45f), matWall, matSteelDark, envLayer, SurfaceMaterial.Concrete, 3);
            BuildDoorPortalFrame(levelRoot.transform, "DoorFrame_W", -5.25f, -7f, 3.5f, 3.1f, matWall, matSteelDark, envLayer);
            BuildDoorPortalFrame(levelRoot.transform, "DoorFrame_E", 5.25f, -7f, 3.5f, 3.1f, matWall, matSteelDark, envLayer);

            // Penetrable drywall interior room partitions (penetration cost = 1) with base skirting trim
            CreateWallWithTrim("Partition_Office_W", levelRoot.transform, new Vector3(-5.5f, 1.8f, 3.5f), new Vector3(0.22f, 3.6f, 9f), matDrywall, matSteelDark, envLayer, SurfaceMaterial.Drywall, 1);
            CreateWallWithTrim("Partition_Office_N", levelRoot.transform, new Vector3(-9.5f, 1.8f, 8.0f), new Vector3(6f, 3.6f, 0.22f), matDrywall, matSteelDark, envLayer, SurfaceMaterial.Drywall, 1);
            CreateWallWithTrim("Partition_EastBay", levelRoot.transform, new Vector3(6.0f, 1.8f, 5.5f), new Vector3(0.22f, 3.6f, 10f), matDrywall, matSteelDark, envLayer, SurfaceMaterial.Drywall, 1);
            CreateWallWithTrim("Partition_CenterSplit", levelRoot.transform, new Vector3(0f, 1.8f, 9.5f), new Vector3(6.5f, 3.6f, 0.22f), matDrywall, matSteelDark, envLayer, SurfaceMaterial.Drywall, 1);

            // Detailed compound tactical cover + auto-generated CoverNodes (uses Assets/Models/External if dropped in)
            CreateConcreteJerseyBarrier("Cover_Courtyard_L", levelRoot.transform, new Vector3(-4.5f, 0.62f, -10.5f), new Vector3(2.4f, 1.24f, 0.85f), matBarrier, matSteelDark, envLayer);
            CreateFuelBarrelCluster("Cover_Courtyard_R", levelRoot.transform, new Vector3(4.5f, 0.65f, -10.5f), new Vector3(2.2f, 1.3f, 1.1f), matContainerRust, matSteelDark, envLayer);

            CreateShippingContainer("Cover_Hall_Center1", levelRoot.transform, new Vector3(-1.5f, 0.85f, -1.5f), new Vector3(2.6f, 1.7f, 1.3f), matMetal, matSteelDark, envLayer);
            CreateDetailedWoodCrate("Cover_Hall_Center2", levelRoot.transform, new Vector3(2.8f, 0.65f, 2.2f), new Vector3(2.0f, 1.3f, 1.2f), matWood, matSteelDark, envLayer);
            CreateDetailedWoodCrate("Cover_WestFlank", levelRoot.transform, new Vector3(-9.8f, 0.65f, 1.0f), new Vector3(2.2f, 1.3f, 1.1f), matWood, matSteelDark, envLayer);
            CreateShippingContainer("Cover_EastFlank", levelRoot.transform, new Vector3(9.8f, 0.85f, 1.8f), new Vector3(2.4f, 1.7f, 1.3f), matContainerRust, matSteelDark, envLayer);
            CreateConcreteJerseyBarrier("Cover_BackNorth_L", levelRoot.transform, new Vector3(-4.2f, 0.62f, 13.0f), new Vector3(2.5f, 1.24f, 0.85f), matBarrier, matSteelDark, envLayer);
            CreateDetailedWoodCrate("Cover_BackNorth_R", levelRoot.transform, new Vector3(4.2f, 0.65f, 13.0f), new Vector3(2.4f, 1.3f, 1.2f), matWood, matSteelDark, envLayer);

            // At most 2 interior point lights (strictly obeys LOW tier 2-additional-light budget) + physical fixtures
            CreateCeilingLight("Light_MainHall", levelRoot.transform, new Vector3(0f, 3.85f, 1f), new Color(1.0f, 0.88f, 0.70f, 1f), matSteelDark);
            CreateCeilingLight("Light_NorthBay", levelRoot.transform, new Vector3(0f, 3.85f, 11.5f), new Color(0.82f, 0.90f, 1.0f, 1f), matSteelDark);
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

            // Objective 1: Tactical Intel Server Rack in North-West bay
            var intelGo = new GameObject("Objective_IntelTerminal");
            intelGo.transform.position = new Vector3(-9.5f, 0f, 13.5f);
            var colIntel = intelGo.AddComponent<BoxCollider>();
            colIntel.center = new Vector3(0f, 0.65f, 0f);
            colIntel.size = new Vector3(1.1f, 1.3f, 0.7f);
            var matSteel = LoadMat("Tac_SteelDark");
            var matGlow = LoadMat("Tac_ObjectiveGlow");
            CreateDecorativePart("IntelDesk", PrimitiveType.Cube, intelGo.transform, new Vector3(0f, 0.42f, 0f), new Vector3(1.1f, 0.84f, 0.68f), matSteel, 0, localSpace: true);
            CreateDecorativePart("IntelTower", PrimitiveType.Cube, intelGo.transform, new Vector3(-0.36f, 0.96f, 0f), new Vector3(0.28f, 0.62f, 0.52f), matSteel, 0, localSpace: true);
            CreateDecorativePart("IntelScreen", PrimitiveType.Cube, intelGo.transform, new Vector3(0.14f, 1.06f, 0.10f), new Vector3(0.56f, 0.36f, 0.05f), matGlow, 0, localSpace: true);
            CreateDecorativePart("IntelAntenna", PrimitiveType.Cylinder, intelGo.transform, new Vector3(-0.36f, 1.50f, -0.18f), new Vector3(0.025f, 0.28f, 0.025f), matSteel, 0, localSpace: true);
            intelGo.AddComponent<ObjectiveInteractable>().Configure(ObjectiveKind.IntelTerminal, 2.8f, 2.0f);

            // Objective 2: Extraction Zone Beacon Pad in South Courtyard
            var exfilGo = new GameObject("Objective_ExtractionZone");
            exfilGo.transform.position = new Vector3(0f, 0.02f, -14.2f);
            var matExfil = LoadMat("Tac_ExfilZone");
            CreateDecorativePart("ExfilPadRing", PrimitiveType.Cylinder, exfilGo.transform, Vector3.zero, new Vector3(3.2f, 0.025f, 3.2f), matExfil, 0, localSpace: true);
            CreateDecorativePart("ExfilBollard_FL", PrimitiveType.Cylinder, exfilGo.transform, new Vector3(-1.55f, 0.22f, 1.55f), new Vector3(0.12f, 0.22f, 0.12f), matExfil, 0, localSpace: true);
            CreateDecorativePart("ExfilBollard_FR", PrimitiveType.Cylinder, exfilGo.transform, new Vector3(1.55f, 0.22f, 1.55f), new Vector3(0.12f, 0.22f, 0.12f), matExfil, 0, localSpace: true);
            CreateDecorativePart("ExfilBollard_BL", PrimitiveType.Cylinder, exfilGo.transform, new Vector3(-1.55f, 0.22f, -1.55f), new Vector3(0.12f, 0.22f, 0.12f), matExfil, 0, localSpace: true);
            CreateDecorativePart("ExfilBollard_BR", PrimitiveType.Cylinder, exfilGo.transform, new Vector3(1.55f, 0.22f, -1.55f), new Vector3(0.12f, 0.22f, 0.12f), matExfil, 0, localSpace: true);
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

            // First-person Operator Rig (pre-culled head/NVG/chest visible copy + full-body ShadowsOnly shadow caster)
            Animator playerAnim = null;
            var rigPrefab = TacticalAssetGenerator.ResolveFPSPlayerCharacterRigPrefab(out Avatar customAvatar);
            if (rigPrefab != null)
            {
                var rigInst = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
                rigInst.transform.SetParent(playerGo.transform, false);
                playerAnim = rigInst.GetComponent<Animator>() ?? rigInst.AddComponent<Animator>();
                if (customAvatar != null) playerAnim.avatar = customAvatar;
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

            SerializedProperty prefabsProp = soWep.FindProperty("bundledWeaponPrefabs");
            if (prefabsProp != null)
            {
                prefabsProp.arraySize = weapons.Length;
                for (int i = 0; i < weapons.Length; i++)
                {
                    GameObject wepPrefab = weapons[i] != null
                        ? AssetDatabase.LoadAssetAtPath<GameObject>($"{TacticalAssetGenerator.WeaponsFolder}/WeaponView_{weapons[i].weaponId}.prefab")
                        : null;
                    prefabsProp.GetArrayElementAtIndex(i).objectReferenceValue = wepPrefab;
                }
            }

            soWep.FindProperty("fpsController").objectReferenceValue = fpsCtrl;
            SerializedProperty baseWepMatProp = soWep.FindProperty("defaultWeaponMaterial");
            if (baseWepMatProp != null)
                baseWepMatProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Tac_WeaponBase.mat");
            soWep.FindProperty("muzzleFlashMaterial").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Weapon/GTA_MuzzleFlash.mat") ??
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Tac_MuzzleFlash.mat");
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
                new Vector3(-3.8f, 0.05f, 0.5f),
                new Vector3(4.2f, 0.05f, 1.2f),
                new Vector3(-9.5f, 0.05f, 3.5f),
                new Vector3(9.5f, 0.05f, 3.8f),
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

            var rigPrefab = TacticalAssetGenerator.ResolveCharacterRigPrefab(out Avatar customAvatar);
            if (rigPrefab != null)
            {
                var rigInst = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
                rigInst.transform.SetParent(go.transform, false);
                var anim = rigInst.GetComponent<Animator>() ?? rigInst.AddComponent<Animator>();
                if (customAvatar != null) anim.avatar = customAvatar;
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

        private static GameObject CreateDecorativePart(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, int layer, Quaternion? rot = null, bool localSpace = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = layer;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            if (localSpace)
                go.transform.localPosition = pos;
            else
                go.transform.position = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void CreateWallWithTrim(string name, Transform parent, Vector3 pos, Vector3 scale, Material wallMat, Material trimMat, int layer, SurfaceMaterial surf, int penCost)
        {
            CreateBlock(name, parent, pos, scale, wallMat, layer, surf, penCost);
            CreateDecorativePart($"{name}_Plinth", PrimitiveType.Cube, parent, new Vector3(pos.x, 0.12f, pos.z), new Vector3(scale.x + 0.06f, 0.24f, scale.z + 0.06f), trimMat, layer);
            CreateDecorativePart($"{name}_Coping", PrimitiveType.Cube, parent, new Vector3(pos.x, pos.y + scale.y * 0.5f - 0.08f, pos.z), new Vector3(scale.x + 0.08f, 0.16f, scale.z + 0.08f), trimMat, layer);
        }

        private static void BuildDoorPortalFrame(Transform parent, string name, float centerX, float centerZ, float width, float height, Material wallMat, Material steelMat, int layer)
        {
            float halfW = width * 0.5f;
            CreateDecorativePart($"{name}_JambL", PrimitiveType.Cube, parent, new Vector3(centerX - halfW + 0.09f, height * 0.5f, centerZ), new Vector3(0.18f, height, 0.54f), steelMat, layer);
            CreateDecorativePart($"{name}_JambR", PrimitiveType.Cube, parent, new Vector3(centerX + halfW - 0.09f, height * 0.5f, centerZ), new Vector3(0.18f, height, 0.54f), steelMat, layer);
            CreateDecorativePart($"{name}_HeaderBeam", PrimitiveType.Cube, parent, new Vector3(centerX, height + 0.12f, centerZ), new Vector3(width + 0.2f, 0.24f, 0.54f), steelMat, layer);
            CreateBlock($"{name}_HeaderWall", parent, new Vector3(centerX, height + 0.66f, centerZ), new Vector3(width, 4.2f - height - 0.24f, 0.45f), wallMat, layer, SurfaceMaterial.Concrete, 3);
        }

        private static bool TryInstantiateExternalModel(string[] keywords, Transform parent, Vector3 worldPos, Vector3 targetSize, int layer)
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Models/External" });
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material fallbackMat = LoadMat("Tac_SteelDark");

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                string lower = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                for (int k = 0; k < keywords.Length; k++)
                {
                    if (!lower.Contains(keywords[k])) continue;
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null) continue;
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                    inst.transform.position = new Vector3(worldPos.x, 0f, worldPos.z);
                    foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                        Object.DestroyImmediate(c);

                    Bounds b = new Bounds(inst.transform.position, Vector3.zero);
                    bool hasBounds = false;
                    foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            if (mats[m] == null || mats[m].shader == null || mats[m].shader.name == "Hidden/InternalErrorShader" || (urpLit != null && mats[m].shader.name == "Standard"))
                            {
                                if (mats[m] != null && urpLit != null && mats[m].shader != null && mats[m].shader.name == "Standard")
                                {
                                    Texture mainTex = mats[m].HasProperty("_MainTex") ? mats[m].GetTexture("_MainTex") : null;
                                    mats[m].shader = urpLit;
                                    if (mainTex != null) mats[m].SetTexture("_BaseMap", mainTex);
                                }
                                else if (fallbackMat != null)
                                {
                                    mats[m] = fallbackMat;
                                }
                            }
                        }
                        r.sharedMaterials = mats;
                        if (!hasBounds) { b = r.bounds; hasBounds = true; }
                        else b.Encapsulate(r.bounds);
                    }

                    if (hasBounds && b.size.sqrMagnitude > 0.0001f)
                    {
                        float sx = targetSize.x / Mathf.Max(0.05f, b.size.x);
                        float sy = targetSize.y / Mathf.Max(0.05f, b.size.y);
                        float sz = targetSize.z / Mathf.Max(0.05f, b.size.z);
                        float uni = Mathf.Clamp(Mathf.Min(sy, Mathf.Max(sx, sz)), 0.01f, 100f);
                        inst.transform.localScale *= uni;
                        inst.transform.position = new Vector3(worldPos.x, (inst.transform.position.y - b.min.y) * uni, worldPos.z);
                    }

                    foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
                        t.gameObject.layer = layer;
                    return true;
                }
            }
            return false;
        }

        private static GameObject CreateColliderHost(string name, Transform parent, Vector3 pos, Vector3 scale, int layer, SurfaceMaterial surf, int penCost)
        {
            var host = new GameObject(name);
            host.layer = layer;
            host.transform.SetParent(parent, false);
            host.transform.position = pos;
            var box = host.AddComponent<BoxCollider>();
            box.size = scale;
            host.AddComponent<SurfaceTag>().Configure(surf, penCost);
            CreateCoverNode($"{name}_CoverN", parent, pos + new Vector3(0f, -pos.y + 0.05f, scale.z * 0.5f + 0.65f), Vector3.forward);
            CreateCoverNode($"{name}_CoverS", parent, pos + new Vector3(0f, -pos.y + 0.05f, -(scale.z * 0.5f + 0.65f)), Vector3.back);
            return host;
        }

        private static void CreateShippingContainer(string name, Transform parent, Vector3 pos, Vector3 scale, Material bodyMat, Material steelMat, int layer)
        {
            var host = CreateColliderHost(name, parent, pos, scale, layer, SurfaceMaterial.Metal, 2);
            if (TryInstantiateExternalModel(new[] { "container", "crate", "cargo" }, host.transform, pos, scale, layer))
                return;

            CreateDecorativePart($"{name}_Hull", PrimitiveType.Cube, parent, pos, scale, bodyMat, layer);
            // Corrugated vertical ribs
            int ribs = 5;
            for (int i = 0; i < ribs; i++)
            {
                float x = Mathf.Lerp(-scale.x * 0.40f, scale.x * 0.40f, (float)i / (ribs - 1));
                CreateDecorativePart($"{name}_Rib_{i}", PrimitiveType.Cube, parent, pos + new Vector3(x, 0f, 0f), new Vector3(0.08f, scale.y * 0.90f, scale.z + 0.06f), bodyMat, layer);
            }
            // Corner steel rails
            CreateDecorativePart($"{name}_TopFrame", PrimitiveType.Cube, parent, pos + new Vector3(0f, scale.y * 0.5f - 0.05f, 0f), new Vector3(scale.x + 0.05f, 0.10f, scale.z + 0.07f), steelMat, layer);
            CreateDecorativePart($"{name}_BotFrame", PrimitiveType.Cube, parent, pos + new Vector3(0f, -scale.y * 0.5f + 0.05f, 0f), new Vector3(scale.x + 0.05f, 0.10f, scale.z + 0.07f), steelMat, layer);
        }

        private static void CreateDetailedWoodCrate(string name, Transform parent, Vector3 pos, Vector3 scale, Material woodMat, Material steelMat, int layer)
        {
            var host = CreateColliderHost(name, parent, pos, scale, layer, SurfaceMaterial.Wood, 1);
            if (TryInstantiateExternalModel(new[] { "crate", "pallet", "box" }, host.transform, pos, scale, layer))
                return;

            // Pallet runners underneath
            CreateDecorativePart($"{name}_Pallet", PrimitiveType.Cube, parent, pos + new Vector3(0f, -scale.y * 0.5f + 0.06f, 0f), new Vector3(scale.x + 0.12f, 0.12f, scale.z + 0.12f), woodMat, layer);
            // Main timber body + steel edge straps
            CreateDecorativePart($"{name}_Body", PrimitiveType.Cube, parent, pos + new Vector3(0f, 0.06f, 0f), new Vector3(scale.x, scale.y - 0.12f, scale.z), woodMat, layer);
            CreateDecorativePart($"{name}_StrapL", PrimitiveType.Cube, parent, pos + new Vector3(-scale.x * 0.44f, 0.06f, 0f), new Vector3(0.08f, scale.y - 0.06f, scale.z + 0.04f), steelMat, layer);
            CreateDecorativePart($"{name}_StrapR", PrimitiveType.Cube, parent, pos + new Vector3(scale.x * 0.44f, 0.06f, 0f), new Vector3(0.08f, scale.y - 0.06f, scale.z + 0.04f), steelMat, layer);
            CreateDecorativePart($"{name}_MidBand", PrimitiveType.Cube, parent, pos + new Vector3(0f, 0.06f, 0f), new Vector3(scale.x + 0.04f, 0.10f, scale.z + 0.04f), steelMat, layer);
        }

        private static void CreateConcreteJerseyBarrier(string name, Transform parent, Vector3 pos, Vector3 scale, Material concreteMat, Material steelMat, int layer)
        {
            var host = CreateColliderHost(name, parent, pos, scale, layer, SurfaceMaterial.Concrete, 3);
            if (TryInstantiateExternalModel(new[] { "barrier", "jersey", "block" }, host.transform, pos, scale, layer))
                return;

            // Flared base footing + tapered mid + narrow top cap
            CreateDecorativePart($"{name}_Base", PrimitiveType.Cube, parent, pos + new Vector3(0f, -scale.y * 0.34f, 0f), new Vector3(scale.x, scale.y * 0.32f, scale.z), concreteMat, layer);
            CreateDecorativePart($"{name}_Mid", PrimitiveType.Cube, parent, pos, new Vector3(scale.x * 0.99f, scale.y * 0.38f, scale.z * 0.68f), concreteMat, layer);
            CreateDecorativePart($"{name}_Top", PrimitiveType.Cube, parent, pos + new Vector3(0f, scale.y * 0.32f, 0f), new Vector3(scale.x * 0.99f, scale.y * 0.34f, scale.z * 0.40f), concreteMat, layer);
            CreateDecorativePart($"{name}_AnchorL", PrimitiveType.Cube, parent, pos + new Vector3(-scale.x * 0.42f, -scale.y * 0.44f, 0f), new Vector3(0.18f, 0.12f, scale.z + 0.04f), steelMat, layer);
            CreateDecorativePart($"{name}_AnchorR", PrimitiveType.Cube, parent, pos + new Vector3(scale.x * 0.42f, -scale.y * 0.44f, 0f), new Vector3(0.18f, 0.12f, scale.z + 0.04f), steelMat, layer);
        }

        private static void CreateFuelBarrelCluster(string name, Transform parent, Vector3 pos, Vector3 scale, Material barrelMat, Material steelMat, int layer)
        {
            var host = CreateColliderHost(name, parent, pos, scale, layer, SurfaceMaterial.Metal, 2);
            if (TryInstantiateExternalModel(new[] { "barrel", "drum", "tank" }, host.transform, pos, scale, layer))
                return;

            float[] xOffsets = { -0.58f, 0.0f, 0.58f };
            float[] zOffsets = { -0.14f, 0.18f, -0.10f };
            for (int i = 0; i < xOffsets.Length; i++)
            {
                Vector3 bPos = new Vector3(pos.x + xOffsets[i], 0.52f, pos.z + zOffsets[i]);
                CreateDecorativePart($"{name}_Drum_{i}", PrimitiveType.Cylinder, parent, bPos, new Vector3(0.56f, 0.52f, 0.56f), i == 1 ? steelMat : barrelMat, layer);
                CreateDecorativePart($"{name}_DrumRingT_{i}", PrimitiveType.Cylinder, parent, bPos + new Vector3(0f, 0.32f, 0f), new Vector3(0.60f, 0.03f, 0.60f), steelMat, layer);
                CreateDecorativePart($"{name}_DrumRingB_{i}", PrimitiveType.Cylinder, parent, bPos - new Vector3(0f, 0.32f, 0f), new Vector3(0.60f, 0.03f, 0.60f), steelMat, layer);
            }
        }

        private static void CreateCoverNode(string name, Transform parent, Vector3 pos, Vector3 safeNormal)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<CoverNode>().Configure(safeNormal, true);
        }

        private static void CreateCeilingLight(string name, Transform parent, Vector3 pos, Color col, Material housingMat = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            if (housingMat != null)
                CreateDecorativePart($"{name}_Fixture", PrimitiveType.Cube, go.transform, Vector3.zero, new Vector3(1.2f, 0.10f, 0.32f), housingMat, 0, localSpace: true);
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
