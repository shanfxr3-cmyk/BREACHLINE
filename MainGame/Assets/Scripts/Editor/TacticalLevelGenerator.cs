using System.Collections.Generic;
using System.IO;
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
    /// Builds the BREACHLINE Killhouse CQB Arena (Assets/Scenes/TacticalCQB.unity):
    /// endless flat white studio tarmac at y = 0 framing a clean 3-lane mobile-optimized tactical CQB compound
    /// (Shipping Container Flank + Jersey Barrier Courtyard + Penetrable Wood & Breach Structure)
    /// with SurfaceTags, CoverNodes, runtime-baked NavMesh, SquadMates, Hostiles, and Objectives.
    /// </summary>
    public static class TacticalLevelGenerator
    {
        public const string ScenePath = "Assets/Scenes/TacticalCQB.unity";
        private const string WarehouseGlbPath = "Assets/Models/External/Maps/AbandonedWarehouse.glb";
        private const string TestFloorMatPath = "Assets/Resources/Materials/Test_WhiteFloor.mat";
        private const string TestGridTexPath = "Assets/Resources/Materials/Tex_WhiteTestGrid.png";

        private static Vector3 _valleyCenter = Vector3.zero;
        private static Vector3 _intelWorldPos;
        private static Vector3 _playerSpawnPos;
        private static Quaternion _playerSpawnRot = Quaternion.identity;
        private static bool _usingWarehouseMap;

        [MenuItem("Tools/TacticalFPS/Build Tactical CQB Level")]
        public static void GenerateLevel()
        {
            TacticalAssetGenerator.GenerateAll();

            if (!AssetDatabase.IsValidFolder("Assets/Scenes") && !Directory.Exists("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");
            if (AssetDatabase.IsValidFolder("Assets/Resources/Terrain"))
                AssetDatabase.DeleteAsset("Assets/Resources/Terrain");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            ConfigureEnvironmentLighting();
            BuildKillhouseArena();
            Physics.SyncTransforms();

            BuildAudioAndMission();
            BuildPlayer();
            BuildSquadMates();
            BuildHostiles();
            BuildEventSystem();

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[TacticalLevelGenerator] Generated BREACHLINE Shoot-House CQB arena on endless white studio floor at {ScenePath}");
        }

        private static void ConfigureEnvironmentLighting()
        {
            bool hasWarehouse = File.Exists(WarehouseGlbPath);
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/GTA_PhotorealSky.mat")
                ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/GTA_GoldenHourSky.mat");
            if (sky != null)
            {
                if (sky.HasProperty("_ZenithColor"))
                    sky.SetColor("_ZenithColor", hasWarehouse ? new Color(0.26f, 0.31f, 0.39f, 1f) : new Color(0.70f, 0.80f, 0.92f, 1f));
                if (sky.HasProperty("_HorizonColor"))
                    sky.SetColor("_HorizonColor", hasWarehouse ? new Color(0.42f, 0.47f, 0.54f, 1f) : new Color(0.91f, 0.93f, 0.96f, 1f));
                EditorUtility.SetDirty(sky);
                RenderSettings.skybox = sky;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = hasWarehouse ? new Color(0.68f, 0.74f, 0.82f, 1f) : new Color(0.76f, 0.81f, 0.88f, 1f);
            RenderSettings.ambientEquatorColor = hasWarehouse ? new Color(0.54f, 0.58f, 0.64f, 1f) : new Color(0.68f, 0.70f, 0.74f, 1f);
            RenderSettings.ambientGroundColor = hasWarehouse ? new Color(0.38f, 0.40f, 0.44f, 1f) : new Color(0.56f, 0.58f, 0.62f, 1f);
            RenderSettings.ambientIntensity = hasWarehouse ? 1.05f : 1.05f;

            // Blend outer horizon smoothly while keeping interior warehouse clear and crisp
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = hasWarehouse ? new Color(0.42f, 0.46f, 0.52f, 1f) : new Color(0.86f, 0.89f, 0.93f, 1f);
            RenderSettings.fogStartDistance = hasWarehouse ? 50f : 65f;
            RenderSettings.fogEndDistance = hasWarehouse ? 155f : 190f;

            var sunGo = new GameObject("Sun_DirectionalLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = hasWarehouse ? new Color(0.98f, 0.97f, 0.96f, 1f) : new Color(1.0f, 0.97f, 0.92f, 1f);
            sun.intensity = hasWarehouse ? 1.45f : 1.35f;
            sun.shadows = LightShadows.Hard;
            sun.shadowStrength = hasWarehouse ? 0.42f : 0.56f;
            sun.shadowBias = hasWarehouse ? 0.065f : 0.025f;
            sun.shadowNormalBias = hasWarehouse ? 0.42f : 0.28f;
            sunGo.transform.rotation = Quaternion.Euler(46f, -30f, 0f);
            RenderSettings.sun = sun;

            if (hasWarehouse)
            {
                CreateWarehouseFillLight("Warehouse_BayLight_South", new Vector3(0f, 4.8f, 10f), new Color(0.96f, 0.94f, 0.88f, 1f), 1.8f, 24f);
                CreateWarehouseFillLight("Warehouse_BayLight_North", new Vector3(0f, 4.8f, 22f), new Color(0.86f, 0.92f, 1.00f, 1f), 1.8f, 24f);
            }
        }

        private static void CreateWarehouseFillLight(string name, Vector3 pos, Color col, float intensity, float range)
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

        private static float SampleTerrainWorldY(float wx, float wz) => _valleyCenter.y;

        private static void BuildKillhouseArena()
        {
            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 0;

            _valleyCenter = Vector3.zero;

            var navRoot = new GameObject("NavMeshRoot");
            navRoot.layer = envLayer;
            var navBuilder = navRoot.AddComponent<RuntimeNavMeshBuilder>();

            GameObject warehouseAsset = File.Exists(WarehouseGlbPath)
                ? AssetDatabase.LoadAssetAtPath<GameObject>(WarehouseGlbPath)
                : null;
            _usingWarehouseMap = warehouseAsset != null;

            navBuilder.ConfigureBounds(
                _usingWarehouseMap ? new Vector3(0f, 2.5f, 16f) : new Vector3(0f, 3f, 26f),
                _usingWarehouseMap ? new Vector3(40f, 10f, 40f) : new Vector3(84f, 24f, 96f),
                0.35f);

            // 1) Safety Ground Plane under arena (at y = -0.06 when Warehouse loaded so zero z-fighting with warehouse floor)
            var floorGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floorGo.name = "TestRange_WhiteFloor";
            floorGo.layer = envLayer;
            floorGo.transform.SetParent(navRoot.transform, false);
            floorGo.transform.position = _usingWarehouseMap ? new Vector3(0f, -0.35f, 0f) : Vector3.zero;
            floorGo.transform.rotation = Quaternion.identity;
            floorGo.transform.localScale = new Vector3(120f, 1f, 120f);

            var meshCol = floorGo.GetComponent<Collider>();
            if (meshCol != null) Object.DestroyImmediate(meshCol);
            var boxCol = floorGo.AddComponent<BoxCollider>();
            boxCol.center = new Vector3(0f, -0.05f, 0f);
            boxCol.size = new Vector3(10f, 0.1f, 10f);

            var floorRend = floorGo.GetComponent<Renderer>();
            if (floorRend != null)
            {
                Material floorMat = GetOrCreateWhiteTestFloorMaterial();
                if (_usingWarehouseMap && floorMat != null)
                {
                    const string asphaltPath = "Assets/Resources/Materials/Warehouse_OuterAsphalt.mat";
                    Material darkFloorMat = AssetDatabase.LoadAssetAtPath<Material>(asphaltPath);
                    if (darkFloorMat == null)
                    {
                        darkFloorMat = new Material(floorMat);
                        AssetDatabase.CreateAsset(darkFloorMat, asphaltPath);
                    }
                    else
                    {
                        darkFloorMat.CopyPropertiesFromMaterial(floorMat);
                    }
                    darkFloorMat.SetColor("_BaseColor", new Color(0.26f, 0.27f, 0.29f, 1f));
                    EditorUtility.SetDirty(darkFloorMat);
                    floorRend.sharedMaterial = darkFloorMat;
                }
                else
                {
                    floorRend.sharedMaterial = floorMat;
                }
                floorRend.shadowCastingMode = ShadowCastingMode.Off;
                floorRend.receiveShadows = true;
            }
            floorGo.AddComponent<SurfaceTag>().Configure(SurfaceMaterial.Concrete, 4);

            // Materials from TacticalAssetGenerator modular PBR kit
            Material matWall = LoadMat("Tac_WallExterior");
            Material matDrywall = LoadMat("Tac_DrywallPartition");
            Material matBarrier = LoadMat("Tac_ConcreteBarrier");
            Material matContainer = LoadMat("Tac_ContainerRust");
            Material matMetalCrate = LoadMat("Tac_MetalCrate");
            Material matWood = LoadMat("Tac_WoodCover");
            Material matSteel = LoadMat("Tac_SteelDark");
            Material matConcFloor = LoadMat("Tac_ConcreteFloor");

            var arenaRoot = new GameObject("Killhouse_Arena");
            arenaRoot.layer = envLayer;
            arenaRoot.transform.SetParent(navRoot.transform, false);

            var coverRoot = new GameObject("Killhouse_CoverNodes");
            coverRoot.layer = envLayer;
            coverRoot.transform.SetParent(arenaRoot.transform, false);

            if (_usingWarehouseMap)
            {
                BuildAbandonedWarehouseArena(warehouseAsset, arenaRoot.transform, coverRoot.transform, matBarrier, matWood, envLayer);
                BuildStudioProbe();
                return;
            }

            // 2) Compound Perimeter Walls (46m x 64m open-sky tactical compound)
            CreateArenaWall(arenaRoot.transform, "Perimeter_West", new Vector3(-22.5f, 1.7f, 26f), new Vector3(0.65f, 3.4f, 64f), 0f, matWall, matSteel, envLayer);
            CreateArenaWall(arenaRoot.transform, "Perimeter_East", new Vector3(22.5f, 1.7f, 26f), new Vector3(0.65f, 3.4f, 64f), 0f, matWall, matSteel, envLayer);
            CreateArenaWall(arenaRoot.transform, "Perimeter_SouthW", new Vector3(-13.0f, 1.7f, -5.5f), new Vector3(19.0f, 3.4f, 0.65f), 0f, matWall, matSteel, envLayer);
            CreateArenaWall(arenaRoot.transform, "Perimeter_SouthE", new Vector3(13.0f, 1.7f, -5.5f), new Vector3(19.0f, 3.4f, 0.65f), 0f, matWall, matSteel, envLayer);
            CreateArenaWall(arenaRoot.transform, "Perimeter_NorthW", new Vector3(-13.5f, 1.7f, 58f), new Vector3(18.0f, 3.4f, 0.65f), 0f, matWall, matSteel, envLayer);
            CreateArenaWall(arenaRoot.transform, "Perimeter_NorthE", new Vector3(13.5f, 1.7f, 58f), new Vector3(18.0f, 3.4f, 0.65f), 0f, matWall, matSteel, envLayer);

            // 3) Left Lane — Shipping Container Flank Alley (Metal penetrationCost = 3)
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "Container_SW",
                new Vector3(-14.0f, 1.35f, 14.5f), new Vector3(2.6f, 2.7f, 6.2f), 10f,
                matContainer, envLayer, SurfaceMaterial.Metal, 3, addCoverFrontBack: true, addCoverSides: true);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "MetalCrate_LeftMid",
                new Vector3(-9.4f, 0.6f, 16.0f), new Vector3(1.3f, 1.2f, 1.3f), 15f,
                matMetalCrate, envLayer, SurfaceMaterial.Metal, 3, addCoverFrontBack: true, addCoverSides: false);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "Container_NW",
                new Vector3(-14.8f, 1.35f, 36.0f), new Vector3(2.6f, 2.7f, 6.2f), -8f,
                matContainer, envLayer, SurfaceMaterial.Metal, 3, addCoverFrontBack: true, addCoverSides: true);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "MetalCrate_NW",
                new Vector3(-10.2f, 0.6f, 27.5f), new Vector3(1.4f, 1.2f, 1.4f), -12f,
                matMetalCrate, envLayer, SurfaceMaterial.Metal, 3, addCoverFrontBack: true, addCoverSides: false);

            // 4) Center Courtyard — Concrete Jersey Barriers & Wallbangable Wooden Shoot-House Crates (Wood penCost = 1)
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "Barrier_Spawn",
                new Vector3(-2.5f, 0.55f, 7.5f), new Vector3(3.2f, 1.1f, 0.72f), 6f,
                matBarrier, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: true, addCoverSides: false);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "Barrier_Mid",
                new Vector3(3.2f, 0.55f, 19.5f), new Vector3(3.4f, 1.1f, 0.72f), -8f,
                matBarrier, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: true, addCoverSides: false);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "Barrier_North",
                new Vector3(-3.8f, 0.55f, 36.0f), new Vector3(3.4f, 1.1f, 0.72f), 5f,
                matBarrier, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: true, addCoverSides: false);

            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "WoodBarricade_MidA",
                new Vector3(2.2f, 0.72f, 12.5f), new Vector3(2.0f, 1.44f, 0.45f), -4f,
                matWood, envLayer, SurfaceMaterial.Wood, 1, addCoverFrontBack: true, addCoverSides: false);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "WoodCrate_MidB",
                new Vector3(-1.2f, 0.65f, 27.5f), new Vector3(1.6f, 1.3f, 1.6f), 12f,
                matWood, envLayer, SurfaceMaterial.Wood, 1, addCoverFrontBack: true, addCoverSides: true);

            // 5) Right Lane — Open-Top CQB Breach Room ("Command Killhouse")
            CreateDecorativePart("BreachHouse_Slab", PrimitiveType.Cube, arenaRoot.transform,
                new Vector3(13.0f, 0.005f, 24.5f), new Vector3(11.0f, 0.01f, 13.0f), matConcFloor, envLayer, localSpace: false);

            // South wall with 2.6m breach doorway at x = +10.2..+12.8
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "BreachWall_SW",
                new Vector3(8.85f, 1.6f, 18.0f), new Vector3(2.7f, 3.2f, 0.45f), 0f, matWall, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: false, addCoverSides: false);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "BreachWall_SE",
                new Vector3(15.65f, 1.6f, 18.0f), new Vector3(5.7f, 3.2f, 0.45f), 0f, matWall, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: false, addCoverSides: false);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "BreachWall_SHeader",
                new Vector3(11.5f, 2.775f, 18.0f), new Vector3(2.6f, 0.85f, 0.45f), 0f, matSteel, envLayer, SurfaceMaterial.Metal, 3, addCoverFrontBack: false, addCoverSides: false);

            // North wall with 2.6m exit doorway at x = +13.2..+15.8
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "BreachWall_NW",
                new Vector3(10.35f, 1.6f, 31.0f), new Vector3(5.7f, 3.2f, 0.45f), 0f, matWall, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: false, addCoverSides: false);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "BreachWall_NE",
                new Vector3(17.15f, 1.6f, 31.0f), new Vector3(2.7f, 3.2f, 0.45f), 0f, matWall, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: false, addCoverSides: false);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "BreachWall_NHeader",
                new Vector3(14.5f, 2.775f, 31.0f), new Vector3(2.6f, 0.85f, 0.45f), 0f, matSteel, envLayer, SurfaceMaterial.Metal, 3, addCoverFrontBack: false, addCoverSides: false);

            // Solid East wall & West Courtyard wall with chest-height peek window
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "BreachWall_East",
                new Vector3(18.5f, 1.6f, 24.5f), new Vector3(0.45f, 3.2f, 13.0f), 0f, matWall, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: false, addCoverSides: false);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "BreachWall_WSouth",
                new Vector3(7.5f, 1.6f, 20.25f), new Vector3(0.45f, 3.2f, 4.5f), 0f, matWall, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: false, addCoverSides: false);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "BreachWall_WNorth",
                new Vector3(7.5f, 1.6f, 28.75f), new Vector3(0.45f, 3.2f, 4.5f), 0f, matWall, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: false, addCoverSides: false);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "BreachWindow_Sill",
                new Vector3(7.5f, 0.525f, 24.5f), new Vector3(0.45f, 1.05f, 4.0f), 0f, matBarrier, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: false, addCoverSides: true);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "BreachWindow_Header",
                new Vector3(7.5f, 2.775f, 24.5f), new Vector3(0.45f, 0.85f, 4.0f), 0f, matSteel, envLayer, SurfaceMaterial.Metal, 3, addCoverFrontBack: false, addCoverSides: false);

            // Interior Drywall Partition (penetrable penCost = 1!)
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "BreachInterior_Drywall",
                new Vector3(13.0f, 1.55f, 24.0f), new Vector3(3.6f, 3.1f, 0.24f), 0f, matDrywall, envLayer, SurfaceMaterial.Wood, 1, addCoverFrontBack: true, addCoverSides: false);

            // North EVAC flanking cover barriers
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "Barrier_ExfilW",
                new Vector3(-6.2f, 0.55f, 46.5f), new Vector3(3.2f, 1.1f, 0.72f), -14f, matBarrier, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: true, addCoverSides: false);
            CreateArenaBlock(arenaRoot.transform, coverRoot.transform, "Barrier_ExfilE",
                new Vector3(6.2f, 0.55f, 46.5f), new Vector3(3.2f, 1.1f, 0.72f), 14f, matBarrier, envLayer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: true, addCoverSides: false);

            BuildStudioProbe();
        }

        private static void BuildAbandonedWarehouseArena(
            GameObject warehouseAsset,
            Transform arenaRoot,
            Transform coverRoot,
            Material matBarrier,
            Material matWood,
            int envLayer)
        {
            var wh = (GameObject)PrefabUtility.InstantiatePrefab(warehouseAsset, arenaRoot);
            wh.name = "Warehouse_Interior";
            if (PrefabUtility.IsPartOfPrefabInstance(wh))
                PrefabUtility.UnpackPrefabInstance(wh, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // 1) Upgrade all glTFast materials to standard URP/Lit so zero Android shader stripping occurs
            UpgradeWarehouseMaterialsToURP(wh);

            // 2) Detect interior floor height & total bounds, then center around (0, 0, +16) with floor at y = 0
            Bounds? totalB = null;
            Renderer mainFloorRend = null;
            float bestFloorArea = 0f;
            foreach (var r in wh.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                r.gameObject.layer = envLayer;
                if (!totalB.HasValue) totalB = r.bounds;
                else { var b = totalB.Value; b.Encapsulate(r.bounds); totalB = b; }

                string rl = r.name.ToLowerInvariant();
                if (rl.Contains("plane") && r.bounds.size.y < 1.2f)
                {
                    float area = r.bounds.size.x * r.bounds.size.z;
                    if (area > bestFloorArea)
                    {
                        bestFloorArea = area;
                        mainFloorRend = r;
                    }
                }
            }

            if (totalB.HasValue)
            {
                Bounds tb = totalB.Value;
                float floorY = mainFloorRend != null
                    ? Mathf.Lerp(mainFloorRend.bounds.min.y, mainFloorRend.bounds.max.y, 0.35f)
                    : tb.min.y;
                wh.transform.position += new Vector3(-tb.center.x, -floorY, 16f - tb.center.z);
                Physics.SyncTransforms();

                // Measure post-shift bounds and seal the open West (-X) and South (-Z) sides of the GLB diorama
                Bounds? postOpt = null;
                foreach (var r in wh.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (!postOpt.HasValue) postOpt = r.bounds;
                    else { var b = postOpt.Value; b.Encapsulate(r.bounds); postOpt = b; }
                }
                if (postOpt.HasValue)
                {
                    Bounds pb = postOpt.Value;
                    Material matEnclosure = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Maps/WarehouseMaterials/Mat_WH_mur-arriere.mat")
                                         ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Maps/WarehouseMaterials/Mat_WH_mur-droite.mat")
                                         ?? LoadMat("Tac_WallExterior");
                    Material matTrim = LoadMat("Tac_SteelDark") ?? matBarrier;
                    float wallH = Mathf.Clamp(pb.size.y, 6.2f, 8.2f);
                    float wallCy = wallH * 0.5f - 0.15f;
                    CreateArenaWall(arenaRoot, "WH_Enclosure_West",
                        new Vector3(pb.min.x + 0.45f, wallCy, pb.center.z),
                        new Vector3(0.55f, wallH, pb.size.z + 0.6f), 0f, matEnclosure, matTrim, envLayer);
                    CreateArenaWall(arenaRoot, "WH_Enclosure_South",
                        new Vector3(pb.center.x, wallCy, pb.min.z + 0.45f),
                        new Vector3(pb.size.x + 0.6f, wallH, 0.55f), 0f, matEnclosure, matTrim, envLayer);
                    // Dark industrial roll-up gate accent along South bay
                    CreateArenaBlock(arenaRoot, coverRoot, "WH_SouthBayDoor",
                        new Vector3(pb.center.x, 2.2f, pb.min.z + 0.8f),
                        new Vector3(5.2f, 4.4f, 0.25f), 0f, matTrim, envLayer, SurfaceMaterial.Metal, 3, false, false);
                }
            }

            // 3) Attach colliders, penetrable SurfaceTags, and automatic tactical CoverNodes
            foreach (var mf in wh.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var go = mf.gameObject;
                go.layer = envLayer;
                string nl = go.name.ToLowerInvariant();
                var mr = go.GetComponent<MeshRenderer>();
                string matLower = (mr != null && mr.sharedMaterial != null) ? mr.sharedMaterial.name.ToLowerInvariant() : string.Empty;
                string combo = nl + " " + matLower;

                if (combo.Contains("pandagun"))
                {
                    go.SetActive(false);
                    continue;
                }

                bool isDecal = combo.Contains("graffiti");
                bool isRoof = combo.Contains("toiture") || combo.Contains("poutre-toit");

                if (mr != null)
                {
                    mr.receiveShadows = true;
                    mr.shadowCastingMode = (isDecal || isRoof || combo.Contains("plane_0") || go == mainFloorRend?.gameObject)
                        ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }

                // Skip colliders on decals & overhead roof beams/corrugated ceiling so NavMesh + spawn SphereCast stay clean inside
                if (isDecal || isRoof) continue;

                var mc = go.GetComponent<MeshCollider>();
                if (mc == null) mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;

                bool isWood = combo.Contains("cardboard") || combo.Contains("palette") || combo.Contains("doorswood") || combo.Contains("chaise");
                bool isMetal = combo.Contains("doorsrollup");
                SurfaceMaterial surf = isWood ? SurfaceMaterial.Wood : (isMetal ? SurfaceMaterial.Metal : SurfaceMaterial.Concrete);
                int penCost = isWood ? 1 : 3;
                var stag = go.GetComponent<SurfaceTag>();
                if (stag == null) stag = go.AddComponent<SurfaceTag>();
                stag.Configure(surf, penCost);

                // Register waist-to-shoulder props/columns inside floor area as AI CoverNodes
                if (mr != null && go != mainFloorRend?.gameObject)
                {
                    Bounds rb = mr.bounds;
                    if (rb.size.y >= 0.7f && rb.size.y <= 3.6f && rb.size.x >= 0.45f && rb.size.x <= 5.5f && rb.size.z >= 0.45f && rb.size.z <= 5.5f)
                    {
                        Vector3 groundPt = new Vector3(rb.center.x, 0f, rb.center.z);
                        float ox = rb.extents.x + 0.9f;
                        float oz = rb.extents.z + 0.9f;
                        CreateCoverNode($"{go.name}_CovS", coverRoot, groundPt - Vector3.forward * oz, -Vector3.forward);
                        CreateCoverNode($"{go.name}_CovN", coverRoot, groundPt + Vector3.forward * oz, Vector3.forward);
                        CreateCoverNode($"{go.name}_CovW", coverRoot, groundPt - Vector3.right * ox, -Vector3.right);
                        CreateCoverNode($"{go.name}_CovE", coverRoot, groundPt + Vector3.right * ox, Vector3.right);
                    }
                }
            }

            // 4) Add central CQB tactical barriers so middle firefight lane always has clean waist-high cover
            CreateArenaBlock(arenaRoot, coverRoot, "WH_Barrier_South", new Vector3(-2.6f, 0.55f, 8.2f), new Vector3(3.0f, 1.1f, 0.68f), 8f, matBarrier, envLayer, SurfaceMaterial.Concrete, 3, true, false);
            CreateArenaBlock(arenaRoot, coverRoot, "WH_Crate_Mid", new Vector3(2.8f, 0.65f, 15.5f), new Vector3(1.8f, 1.3f, 1.5f), -12f, matWood, envLayer, SurfaceMaterial.Wood, 1, true, true);
            CreateArenaBlock(arenaRoot, coverRoot, "WH_Barrier_North", new Vector3(-2.4f, 0.55f, 23.0f), new Vector3(3.0f, 1.1f, 0.68f), -6f, matBarrier, envLayer, SurfaceMaterial.Concrete, 3, true, false);

            // 5) Overhead industrial bay lights (Shadows = None -> crisp warehouse atmosphere at 55+ FPS)
            var lightAnchors = new Vector3[]
            {
                new Vector3(-7.5f, 5.2f, 8.5f),
                new Vector3(7.5f, 5.2f, 8.5f),
                new Vector3(-7.5f, 5.2f, 23.5f),
                new Vector3(7.5f, 5.2f, 23.5f),
            };
            for (int i = 0; i < lightAnchors.Length; i++)
            {
                var lGo = new GameObject($"WH_BayLight_{i + 1}");
                lGo.transform.SetParent(arenaRoot, false);
                lGo.transform.position = lightAnchors[i];
                var l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = i % 2 == 0 ? new Color(0.95f, 0.90f, 0.80f, 1f) : new Color(0.80f, 0.88f, 1.0f, 1f);
                l.intensity = 2.4f;
                l.range = 20f;
                l.shadows = LightShadows.None;
            }
        }

        private static void UpgradeWarehouseMaterialsToURP(GameObject whRoot)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (!AssetDatabase.IsValidFolder("Assets/Resources/Maps"))
                AssetDatabase.CreateFolder("Assets/Resources", "Maps");
            if (!AssetDatabase.IsValidFolder("Assets/Resources/Maps/WarehouseMaterials"))
                AssetDatabase.CreateFolder("Assets/Resources/Maps", "WarehouseMaterials");

            var converted = new Dictionary<Material, Material>();
            foreach (var r in whRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                bool anyChanged = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material src = mats[i];
                    if (src == null) continue;
                    if (!converted.TryGetValue(src, out Material dst))
                    {
                        string safe = System.Text.RegularExpressions.Regex.Replace(src.name ?? "", @"[^A-Za-z0-9_-]", "_");
                        if (string.IsNullOrEmpty(safe)) safe = $"Slot_{converted.Count}";
                        string mPath = $"Assets/Resources/Maps/WarehouseMaterials/Mat_WH_{safe}.mat";
                        dst = AssetDatabase.LoadAssetAtPath<Material>(mPath);
                        if (dst == null)
                        {
                            dst = new Material(urpLit);
                            AssetDatabase.CreateAsset(dst, mPath);
                        }
                        else if (dst.shader != urpLit)
                        {
                            dst.shader = urpLit;
                        }

                        Texture baseTex = GetFirstMatTex(src, "baseColorTexture", "_BaseMap", "_MainTex");
                        Texture nrmTex = GetFirstMatTex(src, "normalTexture", "_BumpMap", "_Bump");
                        Texture metRghTex = GetFirstMatTex(src, "metallicRoughnessTexture", "_MetallicGlossMap");
                        Texture occTex = GetFirstMatTex(src, "occlusionTexture", "_OcclusionMap");
                        Texture emiTex = GetFirstMatTex(src, "emissiveTexture", "_EmissionMap");

                        Color col = src.HasProperty("baseColorFactor") ? src.GetColor("baseColorFactor")
                            : (src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                            : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white));

                        dst.SetTexture("_BaseMap", baseTex);
                        Color baseTone = baseTex != null && col.maxColorComponent < 0.05f ? Color.white : col;
                        if (baseTex == null && baseTone.maxColorComponent > 0.60f)
                            baseTone *= 0.55f;
                        dst.SetColor("_BaseColor", baseTone);

                        if (nrmTex != null)
                        {
                            dst.EnableKeyword("_NORMALMAP");
                            dst.SetTexture("_BumpMap", nrmTex);
                            dst.SetFloat("_BumpScale", 0.85f);
                        }
                        if (metRghTex != null)
                        {
                            dst.EnableKeyword("_METALLICSPECGLOSSMAP");
                            dst.SetTexture("_MetallicGlossMap", metRghTex);
                        }
                        if (occTex != null) dst.SetTexture("_OcclusionMap", occTex);

                        string low = src.name.ToLowerInvariant();
                        bool isMetal = low.Contains("toiture") || low.Contains("rollup") || low.Contains("poutre");
                        dst.SetFloat("_Metallic", isMetal ? 0.55f : 0.06f);
                        dst.SetFloat("_Smoothness", isMetal ? 0.42f : 0.24f);

                        if (low.Contains("windowsbacklit"))
                        {
                            dst.EnableKeyword("_EMISSION");
                            if (baseTex != null) dst.SetTexture("_EmissionMap", baseTex);
                            dst.SetColor("_EmissionColor", new Color(0.62f, 0.70f, 0.80f, 1f));
                        }
                        else if (emiTex != null)
                        {
                            dst.EnableKeyword("_EMISSION");
                            dst.SetTexture("_EmissionMap", emiTex);
                            dst.SetColor("_EmissionColor", Color.white);
                        }

                        if (low.Contains("alphamasked") || low.Contains("graffiti") || low.Contains("pandagun"))
                        {
                            dst.SetFloat("_AlphaClip", 1f);
                            dst.SetFloat("_Cutoff", 0.42f);
                            dst.SetFloat("_Cull", 0f);
                            dst.EnableKeyword("_ALPHATEST_ON");
                            dst.SetOverrideTag("RenderType", "TransparentCutout");
                            dst.renderQueue = (int)RenderQueue.AlphaTest;
                        }

                        dst.enableInstancing = true;
                        EditorUtility.SetDirty(dst);
                        converted[src] = dst;
                    }
                    mats[i] = dst;
                    anyChanged = true;
                }
                if (anyChanged) r.sharedMaterials = mats;
            }
        }

        private static Texture GetFirstMatTex(Material m, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (m.HasProperty(names[i]))
                {
                    Texture t = m.GetTexture(names[i]);
                    if (t != null) return t;
                }
            }
            return null;
        }

        private static void CreateArenaWall(Transform parent, string name, Vector3 pos, Vector3 scale, float yawDeg, Material wallMat, Material capMat, int layer)
        {
            var wall = CreateArenaBlock(parent, null, name, pos, scale, yawDeg, wallMat, layer, SurfaceMaterial.Concrete, 3, addCoverFrontBack: false, addCoverSides: false);
            if (wall != null && capMat != null)
            {
                var cap = CreateDecorativePart($"{name}_Cap", PrimitiveType.Cube, wall.transform,
                    new Vector3(0f, 0.5f + 0.04f / Mathf.Max(0.1f, scale.y), 0f),
                    new Vector3(1.06f, 0.08f / Mathf.Max(0.1f, scale.y), 1.02f), capMat, layer, localSpace: true);
                if (cap != null && cap.TryGetComponent(out Renderer r))
                    r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static GameObject CreateArenaBlock(
            Transform parent,
            Transform coverParent,
            string name,
            Vector3 pos,
            Vector3 scale,
            float yawDeg,
            Material mat,
            int layer,
            SurfaceMaterial surf,
            int penCost,
            bool addCoverFrontBack,
            bool addCoverSides)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
            go.transform.localScale = scale;

            var rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                if (mat != null) rend.sharedMaterial = mat;
                rend.shadowCastingMode = ShadowCastingMode.On;
                rend.receiveShadows = true;
            }
            go.AddComponent<SurfaceTag>().Configure(surf, penCost);

            if (coverParent != null)
            {
                Quaternion rot = go.transform.rotation;
                Vector3 groundCenter = new Vector3(pos.x, 0f, pos.z);
                float offZ = scale.z * 0.5f + 0.95f;
                float offX = scale.x * 0.5f + 0.95f;

                if (addCoverFrontBack)
                {
                    Vector3 fOff = rot * Vector3.forward;
                    CreateCoverNode($"{name}_CoverS", coverParent, groundCenter - fOff * offZ, -fOff);
                    CreateCoverNode($"{name}_CoverN", coverParent, groundCenter + fOff * offZ, fOff);
                }
                if (addCoverSides)
                {
                    Vector3 rOff = rot * Vector3.right;
                    CreateCoverNode($"{name}_CoverW", coverParent, groundCenter - rOff * offX, -rOff);
                    CreateCoverNode($"{name}_CoverE", coverParent, groundCenter + rOff * offX, rOff);
                }
            }

            return go;
        }

        private static void CreateCoverNode(string name, Transform parent, Vector3 pos, Vector3 safeNormal)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<CoverNode>().Configure(safeNormal, true);
        }

        private static Material GetOrCreateWhiteTestFloorMaterial()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder("Assets/Resources/Materials"))
                AssetDatabase.CreateFolder("Assets/Resources", "Materials");

            Texture2D gridTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TestGridTexPath);
            if (gridTex == null)
            {
                const int sz = 128;
                var px = new Color32[sz * sz];
                var fill = new Color32(238, 240, 243, 255);
                var line = new Color32(214, 219, 226, 255);
                for (int y = 0; y < sz; y++)
                {
                    bool yEdge = y < 2;
                    for (int x = 0; x < sz; x++)
                    {
                        bool xEdge = x < 2;
                        px[y * sz + x] = (xEdge || yEdge) ? line : fill;
                    }
                }
                var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, mipChain: true);
                tex.SetPixels32(px);
                tex.Apply(false, false);
                File.WriteAllBytes(TestGridTexPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(TestGridTexPath, ImportAssetOptions.ForceSynchronousImport);
                var ti = AssetImporter.GetAtPath(TestGridTexPath) as TextureImporter;
                if (ti != null)
                {
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.anisoLevel = 0;
                    ti.SaveAndReimport();
                }
                gridTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TestGridTexPath);
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(TestFloorMatPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, TestFloorMatPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            if (gridTex != null)
            {
                mat.SetTexture("_BaseMap", gridTex);
                mat.SetTextureScale("_BaseMap", new Vector2(480f, 480f));
            }
            mat.SetColor("_BaseColor", new Color(0.84f, 0.85f, 0.87f, 1f));
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.06f);
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildStudioProbe()
        {
            var probeGo = new GameObject("TestRange_ReflectionProbe");
            probeGo.transform.position = new Vector3(0f, 8f, 24f);
            var rp = probeGo.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Realtime;
            rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            rp.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            rp.hdr = false;
            rp.resolution = 64;
            rp.size = new Vector3(400f, 80f, 400f);
            rp.intensity = _usingWarehouseMap ? 0.45f : 0.72f;
            rp.backgroundColor = _usingWarehouseMap ? new Color(0.32f, 0.36f, 0.42f, 1f) : new Color(0.84f, 0.88f, 0.92f, 1f);
            rp.cullingMask = ~LayerMask.GetMask("Player", "Weapon", "UI", "Water");
        }

        private static bool IsFloorCollider(Collider c)
        {
            if (c == null) return false;
            if (c is TerrainCollider || (c.gameObject != null && c.gameObject.name == "TestRange_WhiteFloor"))
                return true;
            return c.gameObject != null && c.gameObject.name.ToLowerInvariant().Contains("plane") && (c.bounds.size.x * c.bounds.size.z) > 60f;
        }

        private static bool HasHorizontalClearance(Vector3 groundPos, float radius)
        {
            Collider[] hits = Physics.OverlapSphere(groundPos + Vector3.up * 1.15f, radius, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (IsFloorCollider(hits[i])) continue;
                return false;
            }
            return true;
        }

        private static Vector3 FindClearGroundPoint(float targetX, float targetZ, float yOffset, float clearanceRadius = 1.4f)
        {
            float baseY = SampleTerrainWorldY(targetX, targetZ);
            for (int ring = 0; ring <= 8; ring++)
            {
                float r = ring * 1.6f;
                int steps = ring == 0 ? 1 : 12;
                for (int s = 0; s < steps; s++)
                {
                    float ang = (s / (float)steps) * Mathf.PI * 2f;
                    float x = targetX + Mathf.Cos(ang) * r;
                    float z = targetZ + Mathf.Sin(ang) * r;
                    float gy = SampleTerrainWorldY(x, z);

                    Vector3 origin = new Vector3(x, gy + (_usingWarehouseMap ? 2.6f : 14f), z);
                    if (Physics.SphereCast(origin, 0.45f, Vector3.down, out RaycastHit hit, _usingWarehouseMap ? 4.5f : 20f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (!IsFloorCollider(hit.collider) && hit.point.y > gy + 0.55f)
                            continue;
                        if (IsFloorCollider(hit.collider))
                            gy = hit.point.y;
                    }

                    Vector3 candidate = new Vector3(x, gy, z);
                    if (HasHorizontalClearance(candidate, clearanceRadius))
                        return candidate + Vector3.up * yOffset;
                }
            }
            return new Vector3(targetX, baseY + yOffset, targetZ);
        }

        private static void BuildAudioAndMission()
        {
            var audioGo = new GameObject("TacticalAudioManager");
            var audioMgr = audioGo.AddComponent<TacticalAudioManager>();
            var soAudio = new SerializedObject(audioMgr);
            AudioClip hgnShot = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ExternalPacks/WeaponSFX/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_01.wav");
            AudioClip arShot = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ExternalPacks/WeaponSFX/FreeWeaponSFX_v1.1/AssaultRifle/Gunshots/sfx_wpn_ar_gunshot_01.wav");
            AudioClip sgnShot = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ExternalPacks/WeaponSFX/FreeWeaponSFX_v1.1/Shotgun/Gunshots/sfx_wpn_sgn_gunshot_01.wav");
            AudioClip arReload = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ExternalPacks/WeaponSFX/FreeWeaponSFX_v1.1/AssaultRifle/Reload/sfx_wpn_ar_reload_03_magIn.wav");

            soAudio.FindProperty("pistolFireClip").objectReferenceValue = hgnShot != null ? hgnShot : AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Weapon/Pistol_Fire.wav");
            var rifleProp = soAudio.FindProperty("rifleFireClip");
            if (rifleProp != null) rifleProp.objectReferenceValue = arShot;
            var sgnProp = soAudio.FindProperty("shotgunFireClip");
            if (sgnProp != null) sgnProp.objectReferenceValue = sgnShot;
            soAudio.FindProperty("reloadClip").objectReferenceValue = arReload != null ? arReload : AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Weapon/Pistol_Reload.wav");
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

            // Objective 1: Inside East Bay / Killhouse
            _intelWorldPos = _usingWarehouseMap
                ? FindClearGroundPoint(8.5f, 18.5f, 0f, 1.0f)
                : new Vector3(15.6f, 0f, 24.8f);
            var intelGo = new GameObject("Objective_IntelTerminal");
            intelGo.transform.position = _intelWorldPos;
            var colIntel = intelGo.AddComponent<BoxCollider>();
            colIntel.center = new Vector3(0f, 0.45f, 0f);
            colIntel.size = new Vector3(1.2f, 0.9f, 1.0f);
            var matSteel = LoadMat("Tac_SteelDark");
            var matExfil = LoadMat("Tac_ExfilZone");
            var matObjective = LoadMat("Tac_ObjectiveGlow");

            CreateDecorativePart("Intel_TestPedestal", PrimitiveType.Cube, intelGo.transform, new Vector3(0f, 0.30f, 0f), new Vector3(0.75f, 0.60f, 0.55f), matSteel, 0, localSpace: true);
            CreateDecorativePart("Intel_SignalStrip", PrimitiveType.Cube, intelGo.transform, new Vector3(0f, 0.61f, 0f), new Vector3(0.68f, 0.03f, 0.48f), matObjective, 0, localSpace: true);

            var lanternPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/gaslantern.FBX");
            if (lanternPrefab != null)
            {
                SpawnPropNormalized(lanternPrefab, intelGo.transform, new Vector3(-0.14f, 0.62f, 0.04f), Quaternion.Euler(0f, -25f, 0f), targetHeight: 0.34f, fallbackMat: matSteel);
            }

            var intelLight = new GameObject("IntelCampLight").AddComponent<Light>();
            intelLight.transform.SetParent(intelGo.transform, false);
            intelLight.transform.localPosition = new Vector3(-0.14f, 0.90f, 0.04f);
            intelLight.type = LightType.Point;
            intelLight.color = new Color(1.0f, 0.68f, 0.32f, 1f);
            intelLight.intensity = 2.0f;
            intelLight.range = 6.5f;
            intelLight.shadows = LightShadows.None;
            var mk2Prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Models/External/Prop_MK2Grenade.prefab");
            if (mk2Prefab != null)
            {
                var gInst = (GameObject)PrefabUtility.InstantiatePrefab(mk2Prefab, intelGo.transform);
                gInst.transform.localPosition = new Vector3(0.20f, 0.64f, 0.10f);
                gInst.transform.localScale = Vector3.one * 0.85f;
            }
            intelGo.AddComponent<ObjectiveInteractable>().Configure(ObjectiveKind.IntelTerminal, 2.8f, 2.0f);

            // Objective 2: North Courtyard / Warehouse Door Extraction Zone Pad
            Vector3 exfilPos = _usingWarehouseMap
                ? FindClearGroundPoint(0f, 29.0f, 0.02f, 1.2f)
                : new Vector3(0f, 0.02f, 49.5f);
            var exfilGo = new GameObject("Objective_ExtractionZone");
            exfilGo.transform.position = exfilPos;
            CreateDecorativePart("Exfil_PadMarker", PrimitiveType.Cylinder, exfilGo.transform, new Vector3(0f, 0.01f, 0f), new Vector3(3.0f, 0.02f, 3.0f), matExfil, 0, localSpace: true);

            var flareLight = new GameObject("ExfilFlareLight").AddComponent<Light>();
            flareLight.transform.SetParent(exfilGo.transform, false);
            flareLight.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            flareLight.type = LightType.Point;
            flareLight.color = new Color(0.28f, 0.95f, 0.45f, 1f);
            flareLight.intensity = 2.0f;
            flareLight.range = 7.5f;
            flareLight.shadows = LightShadows.None;

            var exfilLantern = lanternPrefab != null
                ? SpawnPropNormalized(lanternPrefab, exfilGo.transform, Vector3.zero, Quaternion.identity, targetHeight: 0.28f, fallbackMat: matExfil)
                : null;
            if (exfilLantern != null) exfilLantern.name = "ExfilBeaconLantern";
            exfilGo.AddComponent<ObjectiveInteractable>().Configure(ObjectiveKind.ExtractionZone, 3.0f, 0.1f);
        }

        private static GameObject SpawnPropNormalized(GameObject asset, Transform parent, Vector3 localPos, Quaternion localRot, float targetHeight, Material fallbackMat)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            if (inst == null) return null;
            if (PrefabUtility.IsPartOfPrefabInstance(inst))
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            inst.transform.localPosition = localPos;
            inst.transform.localRotation = localRot;
            inst.transform.localScale = Vector3.one;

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
            return inst;
        }

        private static void BuildPlayer()
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer < 0) playerLayer = 0;

            _playerSpawnPos = _usingWarehouseMap
                ? FindClearGroundPoint(0f, 5.2f, 0.08f, 1.0f)
                : new Vector3(0f, 0.08f, -1.5f);
            _playerSpawnRot = Quaternion.LookRotation(new Vector3(0.15f, 0f, 1f).normalized, Vector3.up);

            const string kinPlayerPath = "Assets/KINEMATION/FPSAnimationPack/Prefabs/FPSPlayer.prefab";
            var kinPlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(kinPlayerPath);
            if (kinPlayerPrefab != null)
            {
                var kinPlayerGo = (GameObject)PrefabUtility.InstantiatePrefab(kinPlayerPrefab);
                kinPlayerGo.name = "FPS_Player";
                kinPlayerGo.tag = "Player";
                kinPlayerGo.layer = playerLayer;
                kinPlayerGo.transform.SetPositionAndRotation(_playerSpawnPos, _playerSpawnRot);

                if (kinPlayerGo.GetComponent<CharacterController>() == null)
                {
                    var ccKin = kinPlayerGo.AddComponent<CharacterController>();
                    ccKin.height = 1.78f;
                    ccKin.radius = 0.34f;
                    ccKin.center = new Vector3(0f, 0.89f, 0f);
                    ccKin.stepOffset = 0.45f;
                }

                if (kinPlayerGo.GetComponent<FPSInputHub>() == null) kinPlayerGo.AddComponent<FPSInputHub>();
                if (kinPlayerGo.GetComponent<PlayerHealth>() == null) kinPlayerGo.AddComponent<PlayerHealth>();

                var cam = kinPlayerGo.GetComponentInChildren<Camera>(true);
                if (cam != null)
                {
                    cam.tag = "MainCamera";
                    cam.nearClipPlane = 0.03f;
                    cam.farClipPlane = 340f;
                    if (cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() == null)
                        cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                }

                var volGoKin = new GameObject("BodycamVolume", typeof(Volume));
                volGoKin.transform.SetParent(kinPlayerGo.transform, false);
                var bodycamVolKin = volGoKin.GetComponent<Volume>();
                var bodycamKin = kinPlayerGo.GetComponent<BodycamRigEffect>();
                if (bodycamKin == null) bodycamKin = kinPlayerGo.AddComponent<BodycamRigEffect>();
                var soBodycamKin = new SerializedObject(bodycamKin);
                soBodycamKin.FindProperty("postProcessVolume").objectReferenceValue = bodycamVolKin;
                soBodycamKin.ApplyModifiedPropertiesWithoutUndo();

                var bridge = kinPlayerGo.AddComponent<BreachlineKinemationPlayerBridge>();
                var soBridge = new SerializedObject(bridge);
                soBridge.FindProperty("tracerMaterial").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Weapon/GTA_Tracer.mat");
                soBridge.FindProperty("bulletDecalMaterial").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Weapon/GTA_BulletHoleDecal.mat");
                soBridge.ApplyModifiedPropertiesWithoutUndo();

                var hudKin = kinPlayerGo.AddComponent<FPSTouchHUD>();
                var soHudKin = new SerializedObject(hudKin);
                soHudKin.FindProperty("bodycamEffect").objectReferenceValue = bodycamKin;
                soHudKin.ApplyModifiedPropertiesWithoutUndo();
                return;
            }

            var playerGo = new GameObject("FPS_Player");
            playerGo.tag = "Player";
            playerGo.layer = playerLayer;
            playerGo.transform.SetPositionAndRotation(_playerSpawnPos, _playerSpawnRot);

            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.78f;
            cc.radius = 0.34f;
            cc.center = new Vector3(0f, 0.89f, 0f);
            cc.stepOffset = 0.45f;

            playerGo.AddComponent<FPSInputHub>();
            var fpsCtrl = playerGo.AddComponent<FPSController>();
            playerGo.AddComponent<PlayerHealth>();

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

            var camGo = new GameObject("FPS_Camera", typeof(Camera), typeof(AudioListener), typeof(UnityEngine.Rendering.Universal.UniversalAdditionalCameraData));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(playerGo.transform, false);
            var fpsCam = camGo.GetComponent<Camera>();
            fpsCam.farClipPlane = 340f;

            var volGo = new GameObject("BodycamVolume", typeof(Volume));
            volGo.transform.SetParent(playerGo.transform, false);
            var bodycamVol = volGo.GetComponent<Volume>();
            var bodycam = playerGo.AddComponent<BodycamRigEffect>();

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
            Vector3 fwd = _playerSpawnRot * Vector3.forward;
            Vector3 right = _playerSpawnRot * Vector3.right;

            Vector3 aTarget = _playerSpawnPos + fwd * 1.4f - right * 3.0f;
            Vector3 alphaPos = FindClearGroundPoint(aTarget.x, aTarget.z, 0.05f, 1.1f);
            var alpha = SpawnHumanoidUnit("SquadMate_Alpha", alphaPos, _playerSpawnRot, isSquadMate: true);
            alpha.GetComponent<SquadMateAI>()?.Configure(new Vector3(-3.0f, 0f, 1.4f));

            Vector3 bTarget = _playerSpawnPos + fwd * 1.4f + right * 3.0f;
            Vector3 bravoPos = FindClearGroundPoint(bTarget.x, bTarget.z, 0.05f, 1.1f);
            var bravo = SpawnHumanoidUnit("SquadMate_Bravo", bravoPos, _playerSpawnRot, isSquadMate: true);
            bravo.GetComponent<SquadMateAI>()?.Configure(new Vector3(3.0f, 0f, 1.4f));
        }

        private static void BuildHostiles()
        {
            var positions = _usingWarehouseMap
                ? new Vector2[]
                {
                    new Vector2(-5.5f, 12.5f),
                    new Vector2(4.2f, 14.0f),
                    new Vector2(-9.5f, 19.5f),
                    new Vector2(7.5f, 21.0f),
                    new Vector2(-3.5f, 26.0f),
                    new Vector2(4.5f, 27.5f),
                }
                : new Vector2[]
                {
                    new Vector2(3.2f, 21.2f),   // Behind Mid Jersey Barrier
                    new Vector2(-1.4f, 29.5f),  // Center Wood Crate stack
                    new Vector2(-11.2f, 19.0f), // Left Shipping Container Flank
                    new Vector2(-12.2f, 38.5f), // NW Container Lane
                    new Vector2(10.8f, 26.5f),  // Inside CQB Breach House
                    new Vector2(5.2f, 44.5f),   // North EVAC Overwatch
                };

            for (int i = 0; i < positions.Length; i++)
            {
                Vector3 pos = FindClearGroundPoint(positions[i].x, positions[i].y, 0.05f, 1.0f);
                SpawnHumanoidUnit($"Hostile_OPFOR_{i + 1}", pos, Quaternion.Euler(0f, 185f, 0f), isSquadMate: false);
            }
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
                MainMenuGenerator.AttachKinemationWeaponPropToHand(
                    anim,
                    isSquadMate
                        ? "Assets/KINEMATION/FPSAnimationPack/Prefabs/MX16A4.prefab"
                        : "Assets/KINEMATION/FPSAnimationPack/Prefabs/AK.prefab",
                    new Vector3(0.02f, 0.04f, 0.02f),
                    new Vector3(0f, 90f, -90f));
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
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                if (mat != null) r.sharedMaterial = mat;
                if (scale.y < 0.05f) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        private static Material LoadMat(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Material>($"{TacticalAssetGenerator.TacticalMatsFolder}/{name}.mat");
        }

        public static void EnsureBuildScenesRegistered() => RegisterBuildScenes();

        private static void RegisterBuildScenes()
        {
            MainMenuGenerator.RegisterAllBuildScenes();
        }
    }
}
