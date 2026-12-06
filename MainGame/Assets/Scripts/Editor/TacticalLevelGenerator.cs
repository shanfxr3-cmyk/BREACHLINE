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
    /// Open-World Book of the Dead + Flooded Grounds Level Generator:
    /// builds a 360m x 360m URP Terrain valley populated with Flooded Grounds outposts
    /// and Book of the Dead forests, cliffs, rocks, stumps, and foliage partitioned into
    /// view/distance-streamed cells via WorldCellStreamer for 30+ FPS on mobile GPUs.
    /// </summary>
    public static class TacticalLevelGenerator
    {
        public const string ScenePath = "Assets/Scenes/TacticalCQB.unity";
        private const string FallbackScenePath = "Assets/Scenes/GTA_StreetSlice.unity";
        private const string TerrainFolder = "Assets/Resources/Terrain";

        private const float WorldSize = 360f;
        private const float WorldHalf = 180f;
        private const float MaxTerrainHeight = 36f;
        private const int HeightmapRes = 257;
        private const int AlphamapRes = 256;
        private const float SectorSize = 45f;

        private static Terrain _activeTerrain;

        [MenuItem("Tools/TacticalFPS/Build Tactical CQB Level")]
        public static void GenerateLevel()
        {
            TacticalAssetGenerator.GenerateAll();

            if (!AssetDatabase.IsValidFolder("Assets/Scenes") && !System.IO.Directory.Exists("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _activeTerrain = null;

            ConfigureEnvironmentLighting();
            BuildOpenWorldBookOfTheDeadMap();
            BuildAudioAndMission();
            BuildPlayer();
            BuildSquadMates();
            BuildHostiles();
            BuildEventSystem();

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[TacticalLevelGenerator] Generated open-world BookOfTheDead + Flooded Grounds level at {ScenePath}");
        }

        private static void ConfigureEnvironmentLighting()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/GTA_GoldenHourSky.mat");
            if (sky != null) RenderSettings.skybox = sky;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.58f, 0.66f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.45f, 0.48f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.20f, 0.18f, 1f);
            RenderSettings.ambientIntensity = 1.0f;

            // Misty pine forest fog hides cell culling seamlessly on mobile draw distance
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.44f, 0.49f, 0.52f, 1f);
            RenderSettings.fogDensity = 0.0115f;

            var sunGo = new GameObject("Sun_DirectionalLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.93f, 0.84f, 1f);
            sun.intensity = 1.75f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(38f, -32f, 0f);
            RenderSettings.sun = sun;
        }

        private static float RoadCenterX(float wz)
        {
            return 6.0f * Mathf.Sin(wz * 0.032f);
        }

        private static float SmoothFalloff(float dist, float flatRadius, float blendWidth)
        {
            if (dist <= flatRadius) return 1f;
            if (dist >= flatRadius + blendWidth) return 0f;
            float t = (dist - flatRadius) / blendWidth;
            return 1f - (t * t * (3f - 2f * t));
        }

        private static float EvaluateOpenWorldHeight(float wx, float wz)
        {
            // Gentle north-rising forest valley + macro rolling hills
            float nx = (wx + WorldHalf) / WorldSize;
            float nz = (wz + WorldHalf) / WorldSize;
            float macro = Mathf.PerlinNoise(nx * 4.2f + 1.3f, nz * 4.2f + 2.7f) * 4.6f;
            float detail = Mathf.PerlinNoise(nx * 11.5f + 5.1f, nz * 11.5f + 8.4f) * 1.15f;

            float valleyGrade = 2.0f + Mathf.Clamp(wz + 50f, 0f, 150f) * 0.012f;
            float rawH = valleyGrade + macro * 0.55f + detail * 0.35f;

            // Raised canyon rim & mountain slopes past tactical valley (r > 72m)
            float radial = Mathf.Sqrt(wx * wx + (wz - 12f) * (wz - 12f));
            if (radial > 72f)
            {
                float rimT = Mathf.Clamp01((radial - 72f) / 92f);
                float ridgeNoise = 0.55f + 0.90f * Mathf.PerlinNoise(nx * 5.6f + 12f, nz * 5.6f + 3f);
                rawH += rimT * rimT * 24f * ridgeNoise;
            }

            // Smoothly level the winding forest road & 5 tactical outpost clearings
            float roadDist = Mathf.Abs(wx - RoadCenterX(wz));
            float roadMask = (wz >= -135f && wz <= 125f) ? SmoothFalloff(roadDist, 4.2f, 7.5f) : 0f;
            float roadTargetH = valleyGrade + 1.6f;

            float spawnMask = SmoothFalloff(Vector2.Distance(new Vector2(wx, wz), new Vector2(RoadCenterX(-34f), -34f)), 9f, 10f);
            float guardMask = SmoothFalloff(Vector2.Distance(new Vector2(wx, wz), new Vector2(0f, -10f)), 10f, 10f);
            float cabinMask = SmoothFalloff(Vector2.Distance(new Vector2(wx, wz), new Vector2(-17f, 18f)), 11f, 11f);
            float barnMask = SmoothFalloff(Vector2.Distance(new Vector2(wx, wz), new Vector2(14f, 45f)), 13f, 12f);
            float exfilMask = SmoothFalloff(Vector2.Distance(new Vector2(wx, wz), new Vector2(RoadCenterX(68f), 68f)), 9f, 10f);

            float flatMask = Mathf.Max(roadMask, Mathf.Max(spawnMask, Mathf.Max(guardMask, Mathf.Max(cabinMask, Mathf.Max(barnMask, exfilMask)))));
            return Mathf.Lerp(rawH, roadTargetH, flatMask);
        }

        private static float SampleTerrainWorldY(float wx, float wz)
        {
            if (_activeTerrain != null)
                return _activeTerrain.SampleHeight(new Vector3(wx, 0f, wz)) + _activeTerrain.transform.position.y;
            return EvaluateOpenWorldHeight(wx, wz);
        }

        private static void EnsureFolderRecursive(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string[] parts = folderPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{cur}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        private static TerrainLayer CreateAndSaveTerrainLayer(string assetName, string albedoPath, string normalPath, Vector2 tileSize)
        {
            string fullPath = $"{TerrainFolder}/{assetName}.terrainlayer";
            AssetDatabase.DeleteAsset(fullPath);

            var layer = new TerrainLayer
            {
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath),
                normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath),
                normalScale = 0.85f,
                tileSize = tileSize,
                smoothness = 0.08f,
                metallic = 0f
            };
            AssetDatabase.CreateAsset(layer, fullPath);
            return layer;
        }

        private static Terrain BuildSculptedTerrain(Transform navMeshParent, int envLayer)
        {
            EnsureFolderRecursive(TerrainFolder);

            string tdPath = $"{TerrainFolder}/OpenWorld_TerrainData.asset";
            string matPath = $"{TerrainFolder}/OpenWorld_Terrain.mat";
            AssetDatabase.DeleteAsset(tdPath);
            AssetDatabase.DeleteAsset(matPath);

            var td = new TerrainData
            {
                heightmapResolution = HeightmapRes,
                alphamapResolution = AlphamapRes,
                size = new Vector3(WorldSize, MaxTerrainHeight, WorldSize)
            };

            // 1. Heightmap
            float[,] heights = new float[HeightmapRes, HeightmapRes];
            for (int z = 0; z < HeightmapRes; z++)
            {
                float wz = -WorldHalf + ((float)z / (HeightmapRes - 1)) * WorldSize;
                for (int x = 0; x < HeightmapRes; x++)
                {
                    float wx = -WorldHalf + ((float)x / (HeightmapRes - 1)) * WorldSize;
                    heights[z, x] = Mathf.Clamp01(EvaluateOpenWorldHeight(wx, wz) / MaxTerrainHeight);
                }
            }
            td.SetHeights(0, 0, heights);

            // 2. Real BookOfTheDead + Flooded Grounds TerrainLayers
            TerrainLayer grassLush = CreateAndSaveTerrainLayer(
                "Layer_LushGrass",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/TerrainTextures/Grass_pe1jvwp0/Grass_pe1jvwp0_Albedo.png",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/TerrainTextures/Grass_pe1jvwp0/Grass_pe1jvwp0_normal.png",
                new Vector2(10f, 10f));

            TerrainLayer grassDried = CreateAndSaveTerrainLayer(
                "Layer_DriedForest",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/TerrainTextures/Grass_Dried_omgra0/Grass_Dried_omgra0_Albedo.png",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/TerrainTextures/Grass_Dried_omgra0/Grass_Dried_omgra0_normal.png",
                new Vector2(9f, 9f));

            TerrainLayer roadAsphalt = CreateAndSaveTerrainLayer(
                "Layer_RoadAsphalt",
                "Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Content/Textures/GR_Asphalt1_AS.png",
                "Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Content/Textures/GR_Asphalt1_N.png",
                new Vector2(7f, 7f));

            TerrainLayer mossRock = CreateAndSaveTerrainLayer(
                "Layer_MossRock",
                "Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Content/Textures/GR_Moss1_AS.png",
                "Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Content/Textures/GR_Moss1_N.png",
                new Vector2(12f, 12f));

            td.terrainLayers = new[] { grassLush, grassDried, roadAsphalt, mossRock };

            // 3. Splatmap blending: asphalt road, clearing earth, mossy steep slopes, lush forest floor
            float[,,] splat = new float[AlphamapRes, AlphamapRes, 4];
            for (int z = 0; z < AlphamapRes; z++)
            {
                float normZ = (float)z / (AlphamapRes - 1);
                float wz = -WorldHalf + normZ * WorldSize;
                for (int x = 0; x < AlphamapRes; x++)
                {
                    float normX = (float)x / (AlphamapRes - 1);
                    float wx = -WorldHalf + normX * WorldSize;

                    float steepness = td.GetSteepness(normX, normZ);
                    float roadDist = Mathf.Abs(wx - RoadCenterX(wz));
                    float roadW = (wz >= -135f && wz <= 125f) ? SmoothFalloff(roadDist, 3.0f, 3.4f) : 0f;

                    float cabinClearing = SmoothFalloff(Vector2.Distance(new Vector2(wx, wz), new Vector2(-17f, 18f)), 7f, 6f);
                    float barnClearing = SmoothFalloff(Vector2.Distance(new Vector2(wx, wz), new Vector2(14f, 45f)), 8f, 7f);

                    float rockW = Mathf.Clamp01((steepness - 18f) / 18f);
                    float dryW = Mathf.Clamp01(Mathf.PerlinNoise(normX * 7f, normZ * 7f) * 0.7f + (cabinClearing + barnClearing) * 0.65f);
                    float lushW = Mathf.Max(0.15f, 1.0f - dryW * 0.6f);

                    // Road overrides undergrowth cleanly
                    float envScale = 1f - roadW;
                    float w0 = lushW * (1f - rockW) * envScale;
                    float w1 = dryW * (1f - rockW) * envScale;
                    float w2 = roadW;
                    float w3 = rockW * envScale;

                    float sum = Mathf.Max(0.0001f, w0 + w1 + w2 + w3);
                    splat[z, x, 0] = w0 / sum;
                    splat[z, x, 1] = w1 / sum;
                    splat[z, x, 2] = w2 / sum;
                    splat[z, x, 3] = w3 / sum;
                }
            }
            td.SetAlphamaps(0, 0, splat);
            AssetDatabase.CreateAsset(td, tdPath);

            Shader terrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            var terrainMat = new Material(terrainShader);
            AssetDatabase.CreateAsset(terrainMat, matPath);

            var terrainGo = new GameObject("OpenWorld_Terrain");
            terrainGo.layer = envLayer;
            terrainGo.transform.SetParent(navMeshParent, false);
            terrainGo.transform.position = new Vector3(-WorldHalf, 0f, -WorldHalf);

            var terrain = terrainGo.AddComponent<Terrain>();
            terrain.terrainData = td;
            terrain.materialTemplate = terrainMat;
            terrain.heightmapPixelError = 12f;
            terrain.basemapDistance = 95f;
            terrain.drawTreesAndFoliage = false;
            terrain.shadowCastingMode = ShadowCastingMode.Off;

            var tCollider = terrainGo.AddComponent<TerrainCollider>();
            tCollider.terrainData = td;
            terrainGo.AddComponent<SurfaceTag>().Configure(SurfaceMaterial.Gravel, 4);

            return terrain;
        }

        private static void BuildOpenWorldBookOfTheDeadMap()
        {
            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 0;

            var navRoot = new GameObject("NavMeshRoot");
            navRoot.layer = envLayer;
            var navBuilder = navRoot.AddComponent<RuntimeNavMeshBuilder>();
            navBuilder.ConfigureBounds(new Vector3(0f, 18f, 16f), new Vector3(170f, 60f, 175f), 0.38f);

            _activeTerrain = BuildSculptedTerrain(navRoot.transform, envLayer);

            var outpostsParent = new GameObject("FloodedGrounds_Outposts");
            outpostsParent.layer = envLayer;
            outpostsParent.transform.SetParent(navRoot.transform, false);

            var tacticalCoverParent = new GameObject("PlayableValley_RocksAndCover");
            tacticalCoverParent.layer = envLayer;
            tacticalCoverParent.transform.SetParent(navRoot.transform, false);

            // Build persistent Flooded Grounds outposts inside NavMeshRoot (colliders always active)
            BuildFloodedGroundsOutposts(outpostsParent.transform, envLayer);

            // Build view/distance-streamed sectors across full 360m x 360m world
            var worldRoot = new GameObject("OpenWorld_BookOfTheDead_Sectors");
            worldRoot.layer = envLayer;
            var streamer = worldRoot.AddComponent<WorldCellStreamer>();

            int gridCount = Mathf.RoundToInt(WorldSize / SectorSize); // 8 x 8 = 64 sectors
            var sectorRoots = new GameObject[gridCount, gridCount];
            var sectorList = new List<WorldCellStreamer.SectorCell>(gridCount * gridCount + 4);

            for (int gz = 0; gz < gridCount; gz++)
            {
                for (int gx = 0; gx < gridCount; gx++)
                {
                    float cx = -WorldHalf + (gx + 0.5f) * SectorSize;
                    float cz = -WorldHalf + (gz + 0.5f) * SectorSize;
                    float cy = SampleTerrainWorldY(cx, cz);

                    var secGo = new GameObject($"Sector_{gx}_{gz}");
                    secGo.layer = envLayer;
                    secGo.transform.SetParent(worldRoot.transform, false);
                    secGo.transform.position = new Vector3(cx, cy, cz);
                    sectorRoots[gx, gz] = secGo;

                    sectorList.Add(new WorldCellStreamer.SectorCell
                    {
                        id = secGo.name,
                        center = new Vector3(cx, cy, cz),
                        radius = SectorSize * 0.72f,
                        root = secGo,
                        isBackdrop = false
                    });
                }
            }

            PopulateBookOfTheDeadForestAndCliffs(sectorRoots, tacticalCoverParent.transform, gridCount, envLayer);
            BuildHorizonBackdrops(worldRoot.transform, sectorList, envLayer);
            streamer.SetSectors(sectorList);
        }

        private static void BuildFloodedGroundsOutposts(Transform parent, int envLayer)
        {
            // 1. South Checkpoint along the forest road (GuardHouse + Fence Gate + Abandoned Car)
            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Buildings/GuardHouse/GuardHouse_A.prefab",
                parent, -5.2f, -10.0f, 82f, 1.0f, envLayer, keepColliders: true, castShadows: true, SurfaceMaterial.Wood, 1, addCoverNodes: true, sinkOffset: 0.12f);

            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Buildings/Structures1/Struct_Fence1_Gate_A.prefab",
                parent, RoadCenterX(-11.0f), -11.0f, 0f, 1.0f, envLayer, keepColliders: true, castShadows: true, SurfaceMaterial.Metal, 2, addCoverNodes: false, sinkOffset: 0.08f);

            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Props/Prop_Car_A.prefab",
                parent, 4.2f, -11.5f, -24f, 1.0f, envLayer, keepColliders: true, castShadows: true, SurfaceMaterial.Metal, 2, addCoverNodes: true, sinkOffset: 0.06f);

            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Props/Prop_Car_A.prefab",
                parent, -6.5f, -22.5f, 16f, 1.0f, envLayer, keepColliders: true, castShadows: true, SurfaceMaterial.Metal, 2, addCoverNodes: true, sinkOffset: 0.06f);

            // 2. West Timber Cabin Outpost (Cabin1 + Radio Tower + Large Table + Outhouse)
            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Buildings/Cabins/Cabin1.prefab",
                parent, -20.5f, 18.0f, 90f, 1.0f, envLayer, keepColliders: true, castShadows: true, SurfaceMaterial.Wood, 1, addCoverNodes: true, sinkOffset: 0.14f);

            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Buildings/Cabins/Outhouse_A.prefab",
                parent, -25.0f, 10.5f, 40f, 1.0f, envLayer, keepColliders: true, castShadows: true, SurfaceMaterial.Wood, 1, addCoverNodes: true, sinkOffset: 0.10f);

            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Buildings/Structures1/Struct_RadioTower_A.prefab",
                parent, -24.5f, 25.0f, 25f, 1.0f, envLayer, keepColliders: true, castShadows: false, SurfaceMaterial.Metal, 2, addCoverNodes: false, sinkOffset: 0.12f);

            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Props/Prop_LargeTable_A.prefab",
                parent, -13.5f, 15.5f, 0f, 1.0f, envLayer, keepColliders: true, castShadows: true, SurfaceMaterial.Wood, 1, addCoverNodes: true, sinkOffset: 0.04f);

            // 3. North-East Bridge & Barn Logistics Yard (Barn1 + Bridge + Large Pipe + Boat)
            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Buildings/Barns/Barn1_End_A.prefab",
                parent, 15.5f, 41.0f, -90f, 1.0f, envLayer, keepColliders: true, castShadows: true, SurfaceMaterial.Wood, 1, addCoverNodes: true, sinkOffset: 0.14f);

            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Buildings/Barns/Barn1_Mid_A.prefab",
                parent, 15.5f, 45.8f, -90f, 1.0f, envLayer, keepColliders: true, castShadows: true, SurfaceMaterial.Wood, 1, addCoverNodes: false, sinkOffset: 0.14f);

            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Buildings/Barns/Barn1_End_B.prefab",
                parent, 15.5f, 50.6f, -90f, 1.0f, envLayer, keepColliders: true, castShadows: true, SurfaceMaterial.Wood, 1, addCoverNodes: true, sinkOffset: 0.14f);

            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Buildings/Bridge/BLD_Bridge_A.prefab",
                parent, 6.5f, 36.0f, 12f, 1.0f, envLayer, keepColliders: true, castShadows: false, SurfaceMaterial.Concrete, 3, addCoverNodes: true, sinkOffset: 0.12f);

            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Backgrounds/BGR_LargePipe_A.prefab",
                parent, 11.5f, 56.5f, 80f, 1.0f, envLayer, keepColliders: true, castShadows: false, SurfaceMaterial.Metal, 2, addCoverNodes: true, sinkOffset: 0.10f);

            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Props/Prop_Boat_A.prefab",
                parent, 22.0f, 37.5f, -45f, 1.0f, envLayer, keepColliders: true, castShadows: true, SurfaceMaterial.Wood, 1, addCoverNodes: true, sinkOffset: 0.08f);

            // 4. North Extraction Pavilion
            PlaceExternalPrefab("Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Buildings/Structures1/Struct_Pavilion_A.prefab",
                parent, RoadCenterX(74f) - 5.5f, 74.0f, 20f, 1.0f, envLayer, keepColliders: true, castShadows: true, SurfaceMaterial.Wood, 1, addCoverNodes: true, sinkOffset: 0.10f);
        }

        private static bool IsInPlayableClearingOrRoad(float wx, float wz)
        {
            if (Mathf.Abs(wx - RoadCenterX(wz)) < 6.4f && wz > -140f && wz < 130f)
                return true;

            var p = new Vector2(wx, wz);
            if (Vector2.Distance(p, new Vector2(RoadCenterX(-34f), -34f)) < 11.5f) return true;
            if (Vector2.Distance(p, new Vector2(0f, -10f)) < 12.5f) return true;
            if (Vector2.Distance(p, new Vector2(-17f, 18f)) < 14.5f) return true;
            if (Vector2.Distance(p, new Vector2(14f, 45f)) < 16.5f) return true;
            if (Vector2.Distance(p, new Vector2(RoadCenterX(68f), 68f)) < 11.5f) return true;
            return false;
        }

        private static Transform ResolveSectorParent(GameObject[,] sectors, int gridCount, float wx, float wz)
        {
            int gx = Mathf.Clamp(Mathf.FloorToInt((wx + WorldHalf) / SectorSize), 0, gridCount - 1);
            int gz = Mathf.Clamp(Mathf.FloorToInt((wz + WorldHalf) / SectorSize), 0, gridCount - 1);
            return sectors[gx, gz].transform;
        }

        private static void PopulateBookOfTheDeadForestAndCliffs(GameObject[,] sectors, Transform tacticalCoverParent, int gridCount, int envLayer)
        {
            string[] pinePrefabs =
            {
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Pines/Pine_002_new/Pine_002_M_baked_hierarchy.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Pines/Pine_002_new/Pine_002_L_baked_hierarchy.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Pines/Pine_002_new/Pine_002_S2_baked_hierarchy.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Pines/Pine_004_new/pine_004_1_baked_hierarchy.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Pines/Pine_005/Pine_005_01_baked_hierarchy.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Pines/Pine_006/pine_006_01_baked_hierarchy.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Pines/PineDead_001/PineDead_02.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Pines/PineDead_001/PineDead_03.prefab"
            };

            string[] rockAndCliffPrefabs =
            {
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/Rock_06/Rock_06.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/Rock_31/Rock_31.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/FlatRock_01/FlatRock_01.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/SmallCliff_01/SmallCliff_A.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/Rocks/Rock_Granite_rcCwC/Rock_Granite_rcCwC_Prefab.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/RockSlussen_01/RockSlussen_01.prefab"
            };

            string[] groundDetailPrefabs =
            {
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Generic_Stump/Stump_04/Stump_04.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Ground/Roots/Roots_System_01_Prefab.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Ground/Roots/Roots_System_02_Prefab.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Forest-quixel/BroadleafShrub_01/Broadleaf_Shrub_01_Var1_Prefab.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Forest-quixel/Ferns/Fern_var01_Prefab_baked_single.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/Plants/Bush_b/Bush_b1_4x4x4_PF_baked_single.prefab"
            };

            // Hero tactical rocks/stumps inside the valley corridor (kept active for NavMesh + AI CoverNodes)
            var tacticalCoverPlacements = new (string path, float x, float z, float yaw, float scale, SurfaceMaterial surf)[]
            {
                ("Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/Rock_06/Rock_06.prefab", -8.5f, -24.0f, 25f, 1.0f, SurfaceMaterial.Concrete),
                ("Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/Rock_31/Rock_31.prefab", 9.0f, -18.5f, -45f, 1.0f, SurfaceMaterial.Concrete),
                ("Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Generic_Stump/Stump_04/Stump_04.prefab", -7.5f, -1.5f, 15f, 1.0f, SurfaceMaterial.Wood),
                ("Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/FlatRock_01/FlatRock_01.prefab", 8.5f, 6.0f, 110f, 1.0f, SurfaceMaterial.Concrete),
                ("Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/SmallCliff_01/SmallCliff_A.prefab", -26.5f, 34.0f, 55f, 1.0f, SurfaceMaterial.Concrete),
                ("Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/Rock_06/Rock_06.prefab", -4.5f, 26.5f, -20f, 0.9f, SurfaceMaterial.Concrete),
                ("Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/Rock_31/Rock_31.prefab", 2.5f, 52.0f, 70f, 1.0f, SurfaceMaterial.Concrete),
                ("Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Generic_Stump/Stump_04/Stump_04.prefab", -9.0f, 44.0f, -60f, 1.0f, SurfaceMaterial.Wood)
            };

            foreach (var c in tacticalCoverPlacements)
            {
                PlaceExternalPrefab(c.path, tacticalCoverParent, c.x, c.z, c.yaw, c.scale, envLayer,
                    keepColliders: true, castShadows: false, c.surf, 3, addCoverNodes: true, sinkOffset: 0.16f);
            }

            // Dramatic Rock Passage Cave & Yosemite cliffs flanking the valley
            PlaceExternalPrefab("Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/Cave/Rock_Passagecave_A.prefab",
                ResolveSectorParent(sectors, gridCount, -38f, 2f), -38f, 2f, 80f, 1.0f, envLayer,
                keepColliders: false, castShadows: false, SurfaceMaterial.Concrete, 3, addCoverNodes: false, sinkOffset: 0.45f);
            PlaceExternalPrefab("Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/Yosemite_01/Cliff_01_Curved_A_Prefab.prefab",
                ResolveSectorParent(sectors, gridCount, 48f, 18f), 48f, 18f, -110f, 1.0f, envLayer,
                keepColliders: false, castShadows: false, SurfaceMaterial.Concrete, 3, addCoverNodes: false, sinkOffset: 0.60f);

            // Deterministic forest scatter across all 360m x 360m sectors
            var rng = new System.Random(20261206);

            // ~180 Pines across valley and surrounding ridges
            int placedTrees = 0;
            for (int attempt = 0; attempt < 340 && placedTrees < 180; attempt++)
            {
                float wx = (float)(rng.NextDouble() * 320.0 - 160.0);
                float wz = (float)(rng.NextDouble() * 320.0 - 160.0);
                if (IsInPlayableClearingOrRoad(wx, wz)) continue;

                string prefab = pinePrefabs[rng.Next(pinePrefabs.Length)];
                float yaw = (float)(rng.NextDouble() * 360.0);
                float scale = (float)(0.85 + rng.NextDouble() * 0.42);

                Transform secParent = ResolveSectorParent(sectors, gridCount, wx, wz);
                if (PlaceExternalPrefab(prefab, secParent, wx, wz, yaw, scale, envLayer,
                    keepColliders: false, castShadows: false, SurfaceMaterial.Wood, 1, addCoverNodes: false, sinkOffset: 0.22f))
                {
                    placedTrees++;
                }
            }

            // ~55 Cliffs & Boulders scattered in streamed sectors
            int placedRocks = 0;
            for (int attempt = 0; attempt < 120 && placedRocks < 55; attempt++)
            {
                float wx = (float)(rng.NextDouble() * 300.0 - 150.0);
                float wz = (float)(rng.NextDouble() * 300.0 - 150.0);
                if (IsInPlayableClearingOrRoad(wx, wz)) continue;

                string prefab = rockAndCliffPrefabs[rng.Next(rockAndCliffPrefabs.Length)];
                float yaw = (float)(rng.NextDouble() * 360.0);
                float scale = (float)(0.8 + rng.NextDouble() * 0.55);

                Transform secParent = ResolveSectorParent(sectors, gridCount, wx, wz);
                if (PlaceExternalPrefab(prefab, secParent, wx, wz, yaw, scale, envLayer,
                    keepColliders: false, castShadows: false, SurfaceMaterial.Concrete, 3, addCoverNodes: false, sinkOffset: 0.28f))
                {
                    placedRocks++;
                }
            }

            // ~95 Stumps, Roots, Shrubs, Ferns near forest floor
            int placedDetails = 0;
            for (int attempt = 0; attempt < 180 && placedDetails < 95; attempt++)
            {
                float wx = (float)(rng.NextDouble() * 240.0 - 120.0);
                float wz = (float)(rng.NextDouble() * 240.0 - 120.0);
                if (IsInPlayableClearingOrRoad(wx, wz)) continue;

                string prefab = groundDetailPrefabs[rng.Next(groundDetailPrefabs.Length)];
                float yaw = (float)(rng.NextDouble() * 360.0);
                float scale = (float)(0.85 + rng.NextDouble() * 0.45);

                Transform secParent = ResolveSectorParent(sectors, gridCount, wx, wz);
                if (PlaceExternalPrefab(prefab, secParent, wx, wz, yaw, scale, envLayer,
                    keepColliders: false, castShadows: false, SurfaceMaterial.Wood, 0, addCoverNodes: false, sinkOffset: 0.08f))
                {
                    placedDetails++;
                }
            }
        }

        private static void BuildHorizonBackdrops(Transform worldRoot, List<WorldCellStreamer.SectorCell> sectorList, int envLayer)
        {
            var horizons = new (string name, Vector3 pos, float yaw, string path, float scale)[]
            {
                ("Backdrop_NW", new Vector3(-95f, 0f, 115f), 25f, "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Backdrop/ForestBackdrop_A_Prefab.prefab", 1.25f),
                ("Backdrop_NE", new Vector3(95f, 0f, 118f), -35f, "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Backdrop/ForestBackdrop_B_Prefab.prefab", 1.25f),
                ("Backdrop_Lighthouse", new Vector3(88f, 0f, 92f), -130f, "Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Buildings/LightHouse/LightHouse_A.prefab", 1.0f),
                ("Backdrop_Factory", new Vector3(-88f, 0f, 84f), 35f, "Assets/ExternalPacks/Flooded_Grounds/Flooded_Grounds/Prefabs/Backgrounds/BGR_Factory_A.prefab", 1.0f),
                ("Backdrop_SouthRidge", new Vector3(0f, 0f, -135f), 180f, "Assets/ExternalPacks/BookOfTheDead/Art/Environment/Cliffs/Yosemite_01/Cliff_01_Prefab.prefab", 1.2f)
            };

            foreach (var h in horizons)
            {
                float cy = SampleTerrainWorldY(h.pos.x, h.pos.z);
                var bucket = new GameObject(h.name);
                bucket.layer = envLayer;
                bucket.transform.SetParent(worldRoot, false);
                bucket.transform.position = new Vector3(h.pos.x, cy, h.pos.z);

                PlaceExternalPrefab(h.path, bucket.transform, h.pos.x, h.pos.z, h.yaw, h.scale, envLayer,
                    keepColliders: false, castShadows: false, SurfaceMaterial.Wood, 1, addCoverNodes: false, sinkOffset: 0.4f);

                sectorList.Add(new WorldCellStreamer.SectorCell
                {
                    id = h.name,
                    center = new Vector3(h.pos.x, cy, h.pos.z),
                    radius = 65f,
                    root = bucket,
                    isBackdrop = true
                });
            }
        }

        private static bool PlaceExternalPrefab(
            string assetPath,
            Transform parent,
            float wx,
            float wz,
            float yawDeg,
            float uniformScale,
            int layer,
            bool keepColliders,
            bool castShadows,
            SurfaceMaterial surf,
            int penCost,
            bool addCoverNodes,
            float sinkOffset)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return false;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) return false;

            if (PrefabUtility.IsPartOfPrefabInstance(inst))
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            inst.transform.position = new Vector3(wx, SampleTerrainWorldY(wx, wz), wz);
            inst.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            inst.transform.localScale = Vector3.one * uniformScale;

            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            }

            if (!keepColliders)
            {
                foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);
            }
            else
            {
                inst.AddComponent<SurfaceTag>().Configure(surf, penCost);
            }

            Material fallbackMat = LoadMat("Tac_ConcreteBarrier");
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            bool pathSuggestsFoliage = assetPath.ToLowerInvariant().Contains("vegetation")
                || assetPath.ToLowerInvariant().Contains("plants")
                || assetPath.ToLowerInvariant().Contains("ferns")
                || assetPath.ToLowerInvariant().Contains("shrub");

            Bounds renderBounds = new Bounds(inst.transform.position, Vector3.zero);
            bool hasBounds = false;

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                var mats = r.sharedMaterials;
                bool changed = false;

                for (int i = 0; i < mats.Length; i++)
                {
                    Material mat = mats[i];
                    if (mat == null || mat.shader == null || !mat.shader.name.StartsWith("Universal Render Pipeline"))
                    {
                        if (mat != null && urpLit != null)
                        {
                            Texture albedo = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : (mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null);
                            Texture normal = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                            mat.shader = urpLit;
                            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
                            if (normal != null) mat.SetTexture("_BumpMap", normal);
                            EditorUtility.SetDirty(mat);
                        }
                        else if (fallbackMat != null)
                        {
                            mats[i] = fallbackMat;
                            changed = true;
                            continue;
                        }
                    }

                    if (pathSuggestsFoliage && mat != null && mat.shader != null && mat.shader.name.StartsWith("Universal Render Pipeline"))
                    {
                        string mn = mat.name.ToLowerInvariant();
                        bool isCanopyOrLeaf = mn.Contains("needle") || mn.Contains("leaf") || mn.Contains("leaves")
                            || mn.Contains("branch") || mn.Contains("fern") || mn.Contains("bush") || mn.Contains("shrub") || mn.Contains("foliage");
                        if (isCanopyOrLeaf)
                        {
                            mat.SetFloat("_AlphaClip", 1f);
                            mat.SetFloat("_Cutoff", 0.42f);
                            mat.SetFloat("_Cull", 0f);
                            mat.SetFloat("_Smoothness", 0.12f);
                            mat.EnableKeyword("_ALPHATEST_ON");
                            mat.renderQueue = (int)RenderQueue.AlphaTest;
                            EditorUtility.SetDirty(mat);
                        }
                    }
                }

                if (changed) r.sharedMaterials = mats;

                if (!hasBounds) { renderBounds = r.bounds; hasBounds = true; }
                else renderBounds.Encapsulate(r.bounds);
            }

            // Guard accidental 100x cm-scale FBX imports on non-backdrop props
            if (hasBounds)
            {
                float maxDim = Mathf.Max(renderBounds.size.x, Mathf.Max(renderBounds.size.y, renderBounds.size.z));
                if (maxDim > 75f && !assetPath.Contains("Backdrop"))
                {
                    float rescale = 18f / maxDim;
                    inst.transform.localScale *= rescale;
                    renderBounds = RecalculateBounds(inst);
                }

                // Flush bottom cleanly onto sampled terrain surface
                float groundY = SampleTerrainWorldY(wx, wz);
                float bottomOffset = renderBounds.min.y - inst.transform.position.y;
                inst.transform.position = new Vector3(wx, groundY - bottomOffset - sinkOffset, wz);
                renderBounds = RecalculateBounds(inst);

                if (addCoverNodes && renderBounds.size.x > 0.8f)
                {
                    float padZ = renderBounds.extents.z + 0.85f;
                    CreateCoverNode($"{inst.name}_CoverN", parent, new Vector3(wx, SampleTerrainWorldY(wx, wz + padZ), wz + padZ), Vector3.forward);
                    CreateCoverNode($"{inst.name}_CoverS", parent, new Vector3(wx, SampleTerrainWorldY(wx, wz - padZ), wz - padZ), Vector3.back);
                }
            }

            return true;
        }

        private static Bounds RecalculateBounds(GameObject root)
        {
            Bounds b = new Bounds(root.transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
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

            // Objective 1: Tactical Intel Terminal beside the Cabin1 Outpost
            float intelX = -14.2f;
            float intelZ = 17.5f;
            float intelY = SampleTerrainWorldY(intelX, intelZ);
            var intelGo = new GameObject("Objective_IntelTerminal");
            intelGo.transform.position = new Vector3(intelX, intelY, intelZ);
            var colIntel = intelGo.AddComponent<BoxCollider>();
            colIntel.center = new Vector3(0f, 0.65f, 0f);
            colIntel.size = new Vector3(1.1f, 1.3f, 0.7f);
            var matSteel = LoadMat("Tac_SteelDark");
            var matGlow = LoadMat("Tac_ObjectiveGlow");
            CreateDecorativePart("IntelDesk", PrimitiveType.Cube, intelGo.transform, new Vector3(0f, 0.42f, 0f), new Vector3(1.1f, 0.84f, 0.68f), matSteel, 0, localSpace: true);
            CreateDecorativePart("IntelTower", PrimitiveType.Cube, intelGo.transform, new Vector3(-0.36f, 0.96f, 0f), new Vector3(0.28f, 0.62f, 0.52f), matSteel, 0, localSpace: true);
            CreateDecorativePart("IntelScreen", PrimitiveType.Cube, intelGo.transform, new Vector3(0.14f, 1.06f, 0.10f), new Vector3(0.56f, 0.36f, 0.05f), matGlow, 0, localSpace: true);
            CreateDecorativePart("IntelAntenna", PrimitiveType.Cylinder, intelGo.transform, new Vector3(-0.36f, 1.50f, -0.18f), new Vector3(0.025f, 0.28f, 0.025f), matSteel, 0, localSpace: true);
            var mk2Prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Models/External/Prop_MK2Grenade.prefab");
            if (mk2Prefab != null)
            {
                var gInst = (GameObject)PrefabUtility.InstantiatePrefab(mk2Prefab, intelGo.transform);
                gInst.transform.localPosition = new Vector3(0.38f, 0.89f, -0.15f);
                gInst.transform.localScale = Vector3.one * 0.8f;
            }
            intelGo.AddComponent<ObjectiveInteractable>().Configure(ObjectiveKind.IntelTerminal, 2.8f, 2.0f);

            // Objective 2: Extraction Zone Beacon at North Forest Clearing
            float exfilZ = 68.0f;
            float exfilX = RoadCenterX(exfilZ);
            float exfilY = SampleTerrainWorldY(exfilX, exfilZ) + 0.03f;
            var exfilGo = new GameObject("Objective_ExtractionZone");
            exfilGo.transform.position = new Vector3(exfilX, exfilY, exfilZ);
            var matExfil = LoadMat("Tac_ExfilZone");
            CreateDecorativePart("ExfilPadRing", PrimitiveType.Cylinder, exfilGo.transform, Vector3.zero, new Vector3(3.2f, 0.025f, 3.2f), matExfil, 0, localSpace: true);
            CreateDecorativePart("ExfilBollard_FL", PrimitiveType.Cylinder, exfilGo.transform, new Vector3(-1.55f, 0.22f, 1.55f), new Vector3(0.12f, 0.22f, 0.12f), matExfil, 0, localSpace: true);
            CreateDecorativePart("ExfilBollard_FR", PrimitiveType.Cylinder, exfilGo.transform, new Vector3(1.55f, 0.22f, 1.55f), new Vector3(0.12f, 0.22f, 0.12f), matExfil, 0, localSpace: true);
            CreateDecorativePart("ExfilBollard_BL", PrimitiveType.Cylinder, exfilGo.transform, new Vector3(-1.55f, 0.22f, -1.55f), new Vector3(0.12f, 0.22f, 0.12f), matExfil, 0, localSpace: true);
            CreateDecorativePart("ExfilBollard_BR", PrimitiveType.Cylinder, exfilGo.transform, new Vector3(1.55f, 0.22f, -1.55f), new Vector3(0.12f, 0.22f, 0.12f), matExfil, 0, localSpace: true);
            exfilGo.AddComponent<ObjectiveInteractable>().Configure(ObjectiveKind.ExtractionZone, 3.0f, 0.1f);
        }

        private static void BuildPlayer()
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer < 0) playerLayer = 0;

            float px = RoadCenterX(-34f);
            float pz = -34f;
            float py = SampleTerrainWorldY(px, pz) + 0.08f;

            var playerGo = new GameObject("FPS_Player");
            playerGo.tag = "Player";
            playerGo.layer = playerLayer;
            playerGo.transform.position = new Vector3(px, py, pz);

            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.78f;
            cc.radius = 0.34f;
            cc.center = new Vector3(0f, 0.89f, 0f);
            cc.stepOffset = 0.42f;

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
            fpsCam.farClipPlane = 320f;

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
            float baseX = RoadCenterX(-31.5f);
            float az = -31.5f;
            float ax = baseX - 2.3f;
            float bx = baseX + 2.3f;

            var alpha = SpawnHumanoidUnit("SquadMate_Alpha", new Vector3(ax, SampleTerrainWorldY(ax, az) + 0.05f, az), Quaternion.identity, isSquadMate: true);
            alpha.GetComponent<SquadMateAI>()?.Configure(new Vector3(-2.3f, 0f, 2.6f));

            var bravo = SpawnHumanoidUnit("SquadMate_Bravo", new Vector3(bx, SampleTerrainWorldY(bx, az) + 0.05f, az), Quaternion.identity, isSquadMate: true);
            bravo.GetComponent<SquadMateAI>()?.Configure(new Vector3(2.3f, 0f, 2.6f));
        }

        private static void BuildHostiles()
        {
            var xzSpawns = new Vector2[]
            {
                new Vector2(-2.0f, -8.5f),
                new Vector2(3.2f, -13.0f),
                new Vector2(-12.5f, 12.5f),
                new Vector2(-16.5f, 21.5f),
                new Vector2(9.5f, 40.5f),
                new Vector2(13.5f, 49.0f),
            };

            for (int i = 0; i < xzSpawns.Length; i++)
            {
                float x = xzSpawns[i].x;
                float z = xzSpawns[i].y;
                float y = SampleTerrainWorldY(x, z) + 0.05f;
                SpawnHumanoidUnit($"Hostile_OPFOR_{i + 1}", new Vector3(x, y, z), Quaternion.Euler(0f, 180f, 0f), isSquadMate: false);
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
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void CreateCoverNode(string name, Transform parent, Vector3 pos, Vector3 safeNormal)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<CoverNode>().Configure(safeNormal, true);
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
