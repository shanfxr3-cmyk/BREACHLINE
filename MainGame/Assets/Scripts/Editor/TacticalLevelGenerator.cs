using System.Collections.Generic;
using System.Globalization;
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
    /// Pure Book of the Dead Open-World Level Generator:
    /// loads the real Terrain_ForestSample heightmap/splatmap and 1,913 artist-placed prefabs
    /// from Assets/Resources/BookOfTheDead_SceneLayout.txt, converts terrain layers to matte URP/Lit,
    /// partitions scenery into view/distance-streamed sectors via WorldCellStreamer, and places
    /// grounded tactical spawns, cover nodes, objectives, and NavMesh.
    /// </summary>
    public static class TacticalLevelGenerator
    {
        public const string ScenePath = "Assets/Scenes/TacticalCQB.unity";
        private const string FallbackScenePath = "Assets/Scenes/GTA_StreetSlice.unity";
        private const string TerrainFolder = "Assets/Resources/Terrain";
        private const string LayoutResourcePath = "Assets/Resources/BookOfTheDead_SceneLayout.txt";
        private const string BotdTerrainDataAsset = "Assets/ExternalPacks/BookOfTheDead/Art/Terrain/TerrainData/Terrain_ForestSample.asset";

        private const float SectorSize = 45f;
        private const float GridExtentHalf = 225f; // 450m x 450m streamed grid centered on valley

        private static Terrain _activeTerrain;
        private static Vector3 _valleyCenter = new Vector3(-252.25f, 103.8f, -201.17f);
        private static readonly List<Vector2> _grassSamplePoints = new List<Vector2>(64);
        private static readonly List<float> _grassSampleYs = new List<float>(64);

        private struct PlacementEntry
        {
            public string prefabPath;
            public Vector3 pos;
            public Quaternion rot;
            public Vector3 scale;
        }

        [MenuItem("Tools/TacticalFPS/Build Tactical CQB Level")]
        public static void GenerateLevel()
        {
            TacticalAssetGenerator.GenerateAll();

            if (!AssetDatabase.IsValidFolder("Assets/Scenes") && !Directory.Exists("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _activeTerrain = null;
            _grassSamplePoints.Clear();
            _grassSampleYs.Clear();

            ConfigureEnvironmentLighting();
            BuildPureBookOfTheDeadWorld();
            Physics.SyncTransforms();

            BuildAudioAndMission();
            BuildPlayer();
            BuildSquadMates();
            BuildHostiles();
            BuildEventSystem();

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[TacticalLevelGenerator] Generated pure BookOfTheDead open-world level at {ScenePath}");
        }

        private static void ConfigureEnvironmentLighting()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/GTA_PhotorealSky.mat")
                ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/GTA_GoldenHourSky.mat");
            if (sky != null)
            {
                if (sky.HasProperty("_ZenithColor")) sky.SetColor("_ZenithColor", new Color(0.16f, 0.28f, 0.42f, 1f));
                if (sky.HasProperty("_HorizonColor")) sky.SetColor("_HorizonColor", new Color(0.45f, 0.52f, 0.56f, 1f));
                EditorUtility.SetDirty(sky);
                RenderSettings.skybox = sky;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.58f, 0.72f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.43f, 0.40f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.25f, 0.21f, 1f);
            RenderSettings.ambientIntensity = 0.90f;

            // Crystal-clear foreground & crisp midground (0-32m zero fog washout) fading cleanly into horizon air
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.44f, 0.52f, 0.58f, 1f);
            RenderSettings.fogStartDistance = 32f;
            RenderSettings.fogEndDistance = 168f;

            var sunGo = new GameObject("Sun_DirectionalLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.89f, 0.73f, 1f);
            sun.intensity = 2.25f;
            sun.shadows = LightShadows.Hard;
            sun.shadowStrength = 0.72f;
            sun.shadowBias = 0.025f;
            sun.shadowNormalBias = 0.28f;
            sunGo.transform.rotation = Quaternion.Euler(42f, -24f, 0f);
            RenderSettings.sun = sun;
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

        private static TerrainLayer BuildMatteTerrainLayer(string assetName, string albedoPath, string normalPath, Vector2 tileSize)
        {
            string fullPath = $"{TerrainFolder}/{assetName}.terrainlayer";
            AssetDatabase.DeleteAsset(fullPath);

            var layer = new TerrainLayer
            {
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath),
                normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath),
                maskMapTexture = null,
                normalScale = 0.75f,
                tileSize = tileSize,
                smoothness = 0f,
                metallic = 0f,
                specular = Color.black,
                diffuseRemapMin = Vector4.zero,
                diffuseRemapMax = new Vector4(1f, 1f, 1f, 0f)
            };
            AssetDatabase.CreateAsset(layer, fullPath);
            return layer;
        }

        private static float SampleTerrainWorldY(float wx, float wz)
        {
            if (_activeTerrain != null)
                return _activeTerrain.SampleHeight(new Vector3(wx, 0f, wz)) + _activeTerrain.transform.position.y;
            return _valleyCenter.y;
        }

        private static void BuildPureBookOfTheDeadWorld()
        {
            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 0;

            Vector3 terrainOrigin = new Vector3(-402.7f, 0f, -439.5f);
            var entries = ParseSceneLayout(ref terrainOrigin, out float centerX, out float centerZ);
            _valleyCenter = new Vector3(centerX, 103.8f, centerZ);

            var navRoot = new GameObject("NavMeshRoot");
            navRoot.layer = envLayer;
            var navBuilder = navRoot.AddComponent<RuntimeNavMeshBuilder>();

            // Build & calibrate real Terrain_ForestSample TerrainData with strictly matte URP layers
            _activeTerrain = BuildMatteBookOfTheDeadTerrain(navRoot.transform, terrainOrigin, envLayer);

            // Auto-lock Terrain Y position against real grass/undergrowth Ys from Forest_EnvironmentSample.unity
            if (_activeTerrain != null && _activeTerrain.terrainData != null && _grassSamplePoints.Count > 0)
            {
                var diffs = new List<float>(_grassSamplePoints.Count);
                Vector3 tdPos = _activeTerrain.transform.position;
                Vector3 tdSize = _activeTerrain.terrainData.size;
                for (int i = 0; i < _grassSamplePoints.Count; i++)
                {
                    float nx = (_grassSamplePoints[i].x - tdPos.x) / Mathf.Max(1f, tdSize.x);
                    float nz = (_grassSamplePoints[i].y - tdPos.z) / Mathf.Max(1f, tdSize.z);
                    if (nx < 0.01f || nx > 0.99f || nz < 0.01f || nz > 0.99f) continue;
                    float localH = _activeTerrain.terrainData.GetInterpolatedHeight(nx, nz);
                    diffs.Add(_grassSampleYs[i] - localH);
                }
                if (diffs.Count > 0)
                {
                    diffs.Sort();
                    float calibratedY = diffs[diffs.Count / 2];
                    _activeTerrain.transform.position = new Vector3(tdPos.x, calibratedY, tdPos.z);
                }
            }

            float centerGroundY = SampleTerrainWorldY(centerX, centerZ);
            _valleyCenter = new Vector3(centerX, centerGroundY, centerZ);
            navBuilder.ConfigureBounds(new Vector3(centerX, centerGroundY + 14f, centerZ + 18f), new Vector3(170f, 70f, 175f), 0.38f);

            var persistentCoverRoot = new GameObject("PlayableValley_Colliders");
            persistentCoverRoot.layer = envLayer;
            persistentCoverRoot.transform.SetParent(navRoot.transform, false);

            var worldRoot = new GameObject("BookOfTheDead_StreamedWorld");
            worldRoot.layer = envLayer;
            var streamer = worldRoot.AddComponent<WorldCellStreamer>();

            int gridCount = Mathf.RoundToInt((GridExtentHalf * 2f) / SectorSize); // 10 x 10
            float gridMinX = centerX - GridExtentHalf;
            float gridMinZ = centerZ - GridExtentHalf;

            var sectorRoots = new GameObject[gridCount, gridCount];
            var sectorList = new List<WorldCellStreamer.SectorCell>(gridCount * gridCount + 2);

            for (int gz = 0; gz < gridCount; gz++)
            {
                for (int gx = 0; gx < gridCount; gx++)
                {
                    float sx = gridMinX + (gx + 0.5f) * SectorSize;
                    float sz = gridMinZ + (gz + 0.5f) * SectorSize;
                    float sy = SampleTerrainWorldY(sx, sz);

                    var secGo = new GameObject($"Sector_{gx}_{gz}");
                    secGo.layer = envLayer;
                    secGo.transform.SetParent(worldRoot.transform, false);
                    secGo.transform.position = new Vector3(sx, sy, sz);
                    sectorRoots[gx, gz] = secGo;

                    sectorList.Add(new WorldCellStreamer.SectorCell
                    {
                        id = secGo.name,
                        center = new Vector3(sx, sy, sz),
                        radius = SectorSize * 0.72f,
                        root = secGo,
                        isBackdrop = false
                    });
                }
            }

            var outerBackdropGo = new GameObject("Sector_OuterMountainRim");
            outerBackdropGo.layer = envLayer;
            outerBackdropGo.transform.SetParent(worldRoot.transform, false);
            outerBackdropGo.transform.position = _valleyCenter;
            sectorList.Add(new WorldCellStreamer.SectorCell
            {
                id = outerBackdropGo.name,
                center = _valleyCenter,
                radius = 180f,
                root = outerBackdropGo,
                isBackdrop = true
            });

            // Instantiate all artist-placed Book Of The Dead props
            var prefabCache = new Dictionary<string, GameObject>(128);
            int placedTotal = 0;

            foreach (var e in entries)
            {
                if (!prefabCache.TryGetValue(e.prefabPath, out GameObject prefabAsset))
                {
                    prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(e.prefabPath);
                    prefabCache[e.prefabPath] = prefabAsset;
                }
                if (prefabAsset == null) continue;

                string low = e.prefabPath.ToLowerInvariant();
                bool isUndergrowth = low.Contains("grass") || low.Contains("fern") || low.Contains("clover") ||
                                     low.Contains("shrub") || low.Contains("bush") || low.Contains("plant") ||
                                     low.Contains("sticks") || low.Contains("roots") || low.Contains("scatter");
                bool isTree = low.Contains("pine") || low.Contains("tree");
                bool isSpawnObstruction = isTree || low.Contains("branch") || low.Contains("log") || low.Contains("dead") || low.Contains("broken");
                bool isBackdrop = low.Contains("backdrop");
                if (isBackdrop) continue; // Skip flat cardboard billboard strips; 3D pines fill the horizon cleanly

                float dx = e.pos.x - centerX;
                float dz = e.pos.z - centerZ;
                float dist2D = Mathf.Sqrt(dx * dx + dz * dz);
                if (isSpawnObstruction && dist2D < 10.5f) continue; // Keep spawn clearing open so leaning trunks/boughs never block camera view

                bool isValleyCoverCollider = !isUndergrowth && !isTree && dist2D < 62f;
                Transform targetParent;
                if (isValleyCoverCollider)
                {
                    targetParent = persistentCoverRoot.transform;
                }
                else
                {
                    int gx = Mathf.FloorToInt((e.pos.x - gridMinX) / SectorSize);
                    int gz = Mathf.FloorToInt((e.pos.z - gridMinZ) / SectorSize);
                    if (gx >= 0 && gx < gridCount && gz >= 0 && gz < gridCount)
                        targetParent = sectorRoots[gx, gz].transform;
                    else
                        targetParent = outerBackdropGo.transform;
                }

                bool castShadows = !isUndergrowth && !isTree && !low.Contains("cliff") && !low.Contains("cave") &&
                                   dist2D < 18f && Mathf.Abs(e.scale.y) < 3.5f;
                int propLayer = isUndergrowth ? VolumetricAtmosphere.UndergrowthLayer : envLayer;
                SurfaceMaterial surf = (low.Contains("cliff") || low.Contains("rock")) ? SurfaceMaterial.Concrete : SurfaceMaterial.Wood;

                var inst = InstantiateBotdPrefab(
                    prefabAsset,
                    e.prefabPath,
                    targetParent,
                    e.pos,
                    e.rot,
                    e.scale,
                    propLayer,
                    keepColliders: isValleyCoverCollider,
                    castShadows: castShadows,
                    surf: surf,
                    penCost: surf == SurfaceMaterial.Concrete ? 3 : 1);

                if (inst != null)
                {
                    placedTotal++;
                    if (isValleyCoverCollider && dist2D > 6f && dist2D < 66f && (low.Contains("rock") || low.Contains("log") || low.Contains("stump") || low.Contains("cliff")))
                    {
                        AddCoverNodesAround(inst, persistentCoverRoot.transform);
                    }
                }
            }

            // Enrich foreground valley trail with dense Book Of The Dead grass, clover, and ferns
            ScatterExtraValleyGrassAndFerns(sectorRoots, gridMinX, gridMinZ, gridCount, VolumetricAtmosphere.UndergrowthLayer, prefabCache);
            BuildRavineCreekWater();
            BuildValleyProbes();

            var atmoGo = new GameObject("VolumetricAtmosphere");
            atmoGo.AddComponent<VolumetricAtmosphere>().ConfigureCenter(_valleyCenter);

            streamer.SetSectors(sectorList);
            Debug.Log($"[TacticalLevelGenerator] Spawned {placedTotal} real BookOfTheDead instances + dense valley grass + volumetric sun/mist across {sectorList.Count} streamed sectors.");
        }

        private static List<PlacementEntry> ParseSceneLayout(ref Vector3 terrainOrigin, out float centerX, out float centerZ)
        {
            var result = new List<PlacementEntry>(2000);
            centerX = -252.25f;
            centerZ = -201.17f;

            if (!File.Exists(LayoutResourcePath))
            {
                Debug.LogWarning($"[TacticalLevelGenerator] Missing {LayoutResourcePath}; run tools/export_botd_world.py first.");
                return result;
            }

            string[] lines = File.ReadAllLines(LayoutResourcePath);
            var ci = CultureInfo.InvariantCulture;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (string.IsNullOrEmpty(line)) continue;
                string[] parts = line.Split('|');

                if (parts[0] == "TERRAIN" && parts.Length >= 6)
                {
                    terrainOrigin = new Vector3(
                        float.Parse(parts[1], ci),
                        float.Parse(parts[2], ci),
                        float.Parse(parts[3], ci));
                    centerX = float.Parse(parts[4], ci);
                    centerZ = float.Parse(parts[5], ci);
                    continue;
                }

                if (parts.Length < 11) continue;
                string pPath = parts[0];
                var pos = new Vector3(float.Parse(parts[1], ci), float.Parse(parts[2], ci), float.Parse(parts[3], ci));
                var rot = new Quaternion(float.Parse(parts[4], ci), float.Parse(parts[5], ci), float.Parse(parts[6], ci), float.Parse(parts[7], ci));
                var scl = new Vector3(float.Parse(parts[8], ci), float.Parse(parts[9], ci), float.Parse(parts[10], ci));

                result.Add(new PlacementEntry
                {
                    prefabPath = pPath,
                    pos = pos,
                    rot = rot,
                    scale = scl
                });

                string low = pPath.ToLowerInvariant();
                if (_grassSamplePoints.Count < 48 && (low.Contains("meadow_grass") || low.Contains("grassgreen") || low.Contains("fern_var")))
                {
                    _grassSamplePoints.Add(new Vector2(pos.x, pos.z));
                    _grassSampleYs.Add(pos.y);
                }
            }

            return result;
        }

        private static Terrain BuildMatteBookOfTheDeadTerrain(Transform navRoot, Vector3 terrainOrigin, int envLayer)
        {
            EnsureFolderRecursive(TerrainFolder);
            string tdCopyPath = $"{TerrainFolder}/OpenWorld_TerrainData.asset";
            string matPath = $"{TerrainFolder}/OpenWorld_Terrain.mat";
            AssetDatabase.DeleteAsset(tdCopyPath);
            AssetDatabase.DeleteAsset(matPath);

            TerrainData srcTd = AssetDatabase.LoadAssetAtPath<TerrainData>(BotdTerrainDataAsset);
            TerrainData td;
            if (srcTd != null)
            {
                td = Object.Instantiate(srcTd);
            }
            else
            {
                td = new TerrainData
                {
                    heightmapResolution = 257,
                    alphamapResolution = 256,
                    size = new Vector3(500f, 160f, 500f)
                };
            }

            // Build clean matte BookOfTheDead TerrainLayers (zero specular wet-ice shine)
            var lushGrass = BuildMatteTerrainLayer(
                "BOTD_LushGrass",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/TerrainTextures/Grass_pe1jvwp0/Grass_pe1jvwp0_Albedo.png",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/TerrainTextures/Grass_pe1jvwp0/Grass_pe1jvwp0_normal.png",
                new Vector2(3.2f, 3.2f));

            var driedForest = BuildMatteTerrainLayer(
                "BOTD_DriedForest",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/TerrainTextures/Grass_Dried_omgra0/Grass_Dried_omgra0_Albedo.png",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/TerrainTextures/Grass_Dried_omgra0/Grass_Dried_omgra0_normal.png",
                new Vector2(3.2f, 3.2f));

            // Preserve original splatmap channels cleanly while replacing broken HDRP/missing TerrainLayers
            int layerCount = td.alphamapLayers;
            if (layerCount <= 0)
            {
                td.terrainLayers = new[] { lushGrass, driedForest };
            }
            else
            {
                TerrainLayer[] origLayers = td.terrainLayers;
                var cleanLayers = new TerrainLayer[layerCount];
                for (int i = 0; i < layerCount; i++)
                {
                    TerrainLayer orig = (origLayers != null && i < origLayers.Length) ? origLayers[i] : null;
                    string origTexLow = orig != null && orig.diffuseTexture != null ? orig.diffuseTexture.name.ToLowerInvariant() : string.Empty;
                    bool isWetOrStream = origTexLow.Contains("wet") || origTexLow.Contains("puddle") || origTexLow.Contains("water") || origTexLow.Contains("mud");
                    if (orig != null && orig.diffuseTexture != null && !isWetOrStream)
                    {
                        var clone = Object.Instantiate(orig);
                        clone.maskMapTexture = null;
                        clone.normalScale = 1.25f;
                        clone.tileSize = new Vector2(Mathf.Min(clone.tileSize.x, 3.2f), Mathf.Min(clone.tileSize.y, 3.2f));
                        if (i >= 2) clone.normalMapTexture = null;
                        clone.smoothness = 0f;
                        clone.metallic = 0f;
                        clone.specular = Color.black;
                        clone.diffuseRemapMin = Vector4.zero;
                        bool isGreenOrMoss = origTexLow.Contains("grass") || origTexLow.Contains("moss") || origTexLow.Contains("fern");
                        clone.diffuseRemapMax = isGreenOrMoss
                            ? new Vector4(0.84f, 0.86f, 0.80f, 0f)
                            : new Vector4(0.64f, 0.61f, 0.56f, 0f);
                        string lp = $"{TerrainFolder}/BOTD_Layer_{i}.terrainlayer";
                        AssetDatabase.DeleteAsset(lp);
                        AssetDatabase.CreateAsset(clone, lp);
                        cleanLayers[i] = clone;
                    }
                    else
                    {
                        cleanLayers[i] = (i % 2 == 0) ? lushGrass : driedForest;
                    }
                }
                td.terrainLayers = cleanLayers;
            }

            AssetDatabase.CreateAsset(td, tdCopyPath);

            Shader terrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            var terrainMat = new Material(terrainShader);
            if (terrainMat.HasProperty("_Smoothness")) terrainMat.SetFloat("_Smoothness", 0f);
            if (terrainMat.HasProperty("_SpecularHighlights")) terrainMat.SetFloat("_SpecularHighlights", 0f);
            if (terrainMat.HasProperty("_EnvironmentReflections")) terrainMat.SetFloat("_EnvironmentReflections", 0f);
            terrainMat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            terrainMat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            AssetDatabase.CreateAsset(terrainMat, matPath);

            var terrainGo = new GameObject("OpenWorld_Terrain");
            terrainGo.layer = envLayer;
            terrainGo.transform.SetParent(navRoot, false);
            terrainGo.transform.position = terrainOrigin;

            var terrain = terrainGo.AddComponent<Terrain>();
            terrain.terrainData = td;
            terrain.materialTemplate = terrainMat;
            terrain.heightmapPixelError = 6f;
            terrain.basemapDistance = 180f;
            terrain.drawTreesAndFoliage = false;
            terrain.shadowCastingMode = ShadowCastingMode.Off;

            var col = terrainGo.AddComponent<TerrainCollider>();
            col.terrainData = td;
            terrainGo.AddComponent<SurfaceTag>().Configure(SurfaceMaterial.Gravel, 4);

            return terrain;
        }

        private static GameObject InstantiateBotdPrefab(
            GameObject prefabAsset,
            string assetPath,
            Transform parent,
            Vector3 worldPos,
            Quaternion worldRot,
            Vector3 worldScale,
            int envLayer,
            bool keepColliders,
            bool castShadows,
            SurfaceMaterial surf,
            int penCost)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, parent);
            if (inst == null) return null;

            if (PrefabUtility.IsPartOfPrefabInstance(inst))
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            inst.transform.SetPositionAndRotation(worldPos, worldRot);
            inst.transform.localScale = worldScale;

            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = envLayer;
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

            foreach (var br in inst.GetComponentsInChildren<BillboardRenderer>(true))
                Object.DestroyImmediate(br);

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string rn = r.name.ToLowerInvariant();
                if (rn.Contains("billboard") || rn.Contains("backdrop") || rn.Contains("silhouette"))
                {
                    r.enabled = false;
                    continue;
                }
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }

            if (surf == SurfaceMaterial.Concrete)
            {
                var lodGrp = inst.GetComponentInChildren<LODGroup>(true);
                if (lodGrp != null)
                {
                    LOD[] lods = lodGrp.GetLODs();
                    if (lods != null && lods.Length >= 3)
                    {
                        lods[0].screenRelativeTransitionHeight = 0.48f;
                        lods[1].screenRelativeTransitionHeight = 0.22f;
                        for (int l = 2; l < lods.Length; l++)
                            lods[l].screenRelativeTransitionHeight = Mathf.Max(0.001f, lods[l - 1].screenRelativeTransitionHeight * 0.45f);
                        lodGrp.SetLODs(lods);
                    }
                }
            }

            return inst;
        }

        private static void ScatterExtraValleyGrassAndFerns(
            GameObject[,] sectorRoots,
            float gridMinX,
            float gridMinZ,
            int gridCount,
            int envLayer,
            Dictionary<string, GameObject> prefabCache)
        {
            string[] lushClumps =
            {
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/Plants/GrassGreen_qheqG2/GrassGreen_qheqG2_01_baked_single.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/Plants/GrassGreen_qheqG2/GrassGreen_qheqG2_02_baked_single.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/Plants/GrassGreen_qheqG2/GrassGreen_qheqG2_03_baked_single.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Forest-quixel/MeadowGrass_01/Meadow_Grass_01_Var4_Prefab_baked_single.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Forest-quixel/MeadowGrass_01/Meadow_Grass_01_Var6_Prefab_baked_single.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Forest-quixel/Ferns/Fern_var01_Prefab_baked_single.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Forest-quixel/Ferns/Fern_var02_Prefab_baked_single.prefab",
                "Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Forest-quixel/Clover_01/Clover_01_Var1_Prefab_baked_single.prefab"
            };

            var rng = new System.Random(20261206);
            int placed = 0;

            for (int attempt = 0; attempt < 240 && placed < 140; attempt++)
            {
                float wx = _valleyCenter.x + (float)(rng.NextDouble() * 68.0 - 34.0);
                float wz = _valleyCenter.z + (float)(rng.NextDouble() * 76.0 - 24.0);
                if (Vector2.Distance(new Vector2(wx, wz), new Vector2(_valleyCenter.x, _valleyCenter.z)) < 3.0f)
                    continue;

                string path = lushClumps[rng.Next(lushClumps.Length)];
                if (!prefabCache.TryGetValue(path, out GameObject asset))
                {
                    asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    prefabCache[path] = asset;
                }
                if (asset == null) continue;

                int gx = Mathf.Clamp(Mathf.FloorToInt((wx - gridMinX) / SectorSize), 0, gridCount - 1);
                int gz = Mathf.Clamp(Mathf.FloorToInt((wz - gridMinZ) / SectorSize), 0, gridCount - 1);

                float yaw = (float)(rng.NextDouble() * 360.0);
                float scale = path.Contains("Fern") ? (float)(0.26 + rng.NextDouble() * 0.14) : (float)(0.85 + rng.NextDouble() * 0.45);
                float gy = SampleTerrainWorldY(wx, wz);

                var inst = InstantiateBotdPrefab(
                    asset, path, sectorRoots[gx, gz].transform,
                    new Vector3(wx, gy, wz), Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale,
                    envLayer, keepColliders: false, castShadows: false, surf: SurfaceMaterial.Wood, penCost: 0);

                if (inst != null)
                {
                    SnapBottomToGroundActiveMeshes(inst, wx, wz, gy, 0.04f);
                    placed++;
                }
            }
        }

        private static void SnapBottomToGroundActiveMeshes(GameObject root, float wx, float wz, float groundY, float sinkOffset)
        {
            Bounds? b = null;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
            {
                if (mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<Renderer>();
                if (mr == null || !mr.enabled) continue;

                Bounds localB = mf.sharedMesh.bounds;
                Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                Vector3 ext = localB.extents;
                Vector3 cen = localB.center;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = cen + new Vector3(
                        (i & 1) == 0 ? -ext.x : ext.x,
                        (i & 2) == 0 ? -ext.y : ext.y,
                        (i & 4) == 0 ? -ext.z : ext.z);
                    Vector3 wp = l2w.MultiplyPoint3x4(corner);
                    if (!b.HasValue) b = new Bounds(wp, Vector3.zero);
                    else { var tmp = b.Value; tmp.Encapsulate(wp); b = tmp; }
                }
            }

            if (b.HasValue)
            {
                float bottomOffset = b.Value.min.y - root.transform.position.y;
                root.transform.position = new Vector3(wx, groundY - bottomOffset - sinkOffset, wz);
            }
        }

        private static void BuildRavineCreekWater()
        {
            Material waterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/GTA_CreekWater.mat");
            if (waterMat == null || _activeTerrain == null) return;

            float minY = float.MaxValue;
            float minX = _valleyCenter.x;
            float minZ = _valleyCenter.z + 18f;

            for (float dx = -24f; dx <= 24f; dx += 4f)
            {
                for (float dz = -4f; dz <= 44f; dz += 4f)
                {
                    float wx = _valleyCenter.x + dx;
                    float wz = _valleyCenter.z + dz;
                    float h = SampleTerrainWorldY(wx, wz);
                    if (h < minY)
                    {
                        minY = h;
                        minX = wx;
                        minZ = wz;
                    }
                }
            }

            if (minY > 1e6f) return;
            float creekWaterY = Mathf.Min(minY + 0.36f, _valleyCenter.y - 0.45f);

            var waterGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterGo.name = "Valley_CreekWater";
            waterGo.layer = LayerMask.NameToLayer("Water") >= 0 ? LayerMask.NameToLayer("Water") : 0;
            Object.DestroyImmediate(waterGo.GetComponent<Collider>());
            waterGo.transform.position = new Vector3(minX, creekWaterY, minZ);
            waterGo.transform.localScale = new Vector3(5.5f, 1f, 7.5f); // 55m x 75m nestled inside rocky creek gully
            var rend = waterGo.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = waterMat;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = true;
            }
        }

        private static void BuildValleyProbes()
        {
            var probeGo = new GameObject("Valley_ReflectionProbe");
            probeGo.transform.position = _valleyCenter + Vector3.up * 8f;
            var rp = probeGo.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Realtime;
            rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            rp.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            rp.hdr = false;
            rp.resolution = 64;
            rp.size = new Vector3(180f, 80f, 180f);
            rp.intensity = 0.55f;
            rp.backgroundColor = new Color(0.28f, 0.34f, 0.36f, 1f);
            rp.cullingMask = ~LayerMask.GetMask("Player", "Weapon", "UI", "Water");
        }

        private static void AddCoverNodesAround(GameObject obstacle, Transform parent)
        {
            Vector3 p = obstacle.transform.position;
            CreateCoverNode($"{obstacle.name}_CoverS", parent, new Vector3(p.x, SampleTerrainWorldY(p.x, p.z - 1.6f), p.z - 1.6f), Vector3.back);
            CreateCoverNode($"{obstacle.name}_CoverN", parent, new Vector3(p.x, SampleTerrainWorldY(p.x, p.z + 1.6f), p.z + 1.6f), Vector3.forward);
        }

        private static Vector3 _intelWorldPos;
        private static Vector3 _playerSpawnPos;
        private static Quaternion _playerSpawnRot = Quaternion.identity;

        private static bool HasHorizontalClearance(Vector3 groundPos, float radius)
        {
            Collider[] hits = Physics.OverlapSphere(groundPos + Vector3.up * 1.15f, radius, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] is TerrainCollider) continue;
                return false;
            }
            return true;
        }

        private static Vector3 FindClearGroundPoint(float targetX, float targetZ, float yOffset, float clearanceRadius = 1.6f)
        {
            float baseY = SampleTerrainWorldY(targetX, targetZ);
            for (int ring = 0; ring <= 8; ring++)
            {
                float r = ring * 1.8f;
                int steps = ring == 0 ? 1 : 12;
                for (int s = 0; s < steps; s++)
                {
                    float ang = (s / (float)steps) * Mathf.PI * 2f;
                    float x = targetX + Mathf.Cos(ang) * r;
                    float z = targetZ + Mathf.Sin(ang) * r;
                    float gy = SampleTerrainWorldY(x, z);

                    Vector3 origin = new Vector3(x, gy + 14f, z);
                    if (Physics.SphereCast(origin, 0.45f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (!(hit.collider is TerrainCollider) && hit.point.y > gy + 0.55f)
                            continue;
                    }

                    Vector3 candidate = new Vector3(x, gy, z);
                    if (HasHorizontalClearance(candidate, clearanceRadius))
                        return candidate + Vector3.up * yOffset;
                }
            }
            return new Vector3(targetX, baseY + yOffset, targetZ);
        }

        private static void ComputeOpenPlayerSpawn(Vector3 lookTarget)
        {
            float bestScore = float.MinValue;
            Vector3 bestPos = FindClearGroundPoint(_valleyCenter.x, _valleyCenter.z, 0.08f, 2.2f);

            for (int ring = 0; ring <= 6; ring++)
            {
                float r = ring * 3.0f;
                int steps = ring == 0 ? 1 : 10;
                for (int s = 0; s < steps; s++)
                {
                    float ang = (s / (float)steps) * Mathf.PI * 2f;
                    float x = _valleyCenter.x + Mathf.Cos(ang) * r;
                    float z = _valleyCenter.z + Mathf.Sin(ang) * r;
                    float gy = SampleTerrainWorldY(x, z);
                    Vector3 pos = new Vector3(x, gy, z);
                    if (!HasHorizontalClearance(pos, 2.2f)) continue;

                    Vector3 dir = lookTarget - pos;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 1f) continue;
                    dir.Normalize();

                    float sightClear = 18f;
                    if (Physics.SphereCast(pos + Vector3.up * 1.45f, 0.65f, dir, out RaycastHit hit, 18f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (!(hit.collider is TerrainCollider))
                            sightClear = hit.distance;
                    }

                    float score = sightClear - r * 0.15f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPos = pos + Vector3.up * 0.08f;
                        if (sightClear >= 15f) break;
                    }
                }
            }

            Vector3 fwd = lookTarget - bestPos;
            fwd.y = 0f;
            _playerSpawnPos = bestPos;
            _playerSpawnRot = fwd.sqrMagnitude > 0.01f ? Quaternion.LookRotation(fwd.normalized, Vector3.up) : Quaternion.identity;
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

            // Objective 1: Authentic Forest Recon Camp using real Megascans log/rock + sculpted gaslantern + MK2 Grenade (ZERO cubes)
            _intelWorldPos = FindClearGroundPoint(_valleyCenter.x - 10f, _valleyCenter.z + 24f, 0f, 1.8f);
            var intelGo = new GameObject("Objective_IntelTerminal");
            intelGo.transform.position = _intelWorldPos;
            var colIntel = intelGo.AddComponent<BoxCollider>();
            colIntel.center = new Vector3(0f, 0.55f, 0f);
            colIntel.size = new Vector3(1.5f, 1.1f, 1.2f);
            var matSteel = LoadMat("Tac_SteelDark");
            var matExfil = LoadMat("Tac_ExfilZone");

            var rockCampPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/Rocks/Rock_Sandstone_plras/Rock_Sandstone_plras.prefab")
                ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/AlleyRock_02.FBX");
            if (rockCampPrefab != null)
            {
                var rInst = SpawnPropNormalized(rockCampPrefab, intelGo.transform, new Vector3(0f, -0.08f, 0f), Quaternion.Euler(0f, 22f, 0f), targetHeight: 0.72f, fallbackMat: LoadMat("Tac_GravelFloor"));
                if (rInst != null)
                {
                    foreach (var c in rInst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                }
            }

            var logPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ExternalPacks/BookOfTheDead/Art/Environment/_ExternalContent/Quixel/Megascans/Wood/Wood_Log_qdhxa/Wood_Log_qdhxa_Prefab.prefab");
            if (logPrefab != null)
            {
                var lInst = SpawnPropNormalized(logPrefab, intelGo.transform, new Vector3(-0.35f, -0.05f, 1.25f), Quaternion.Euler(0f, 78f, 0f), targetHeight: 0.62f, fallbackMat: LoadMat("Tac_WoodCover"));
                if (lInst != null)
                {
                    lInst.AddComponent<SurfaceTag>().Configure(SurfaceMaterial.Wood, 1);
                }
            }

            var lanternPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/gaslantern.FBX");
            if (lanternPrefab != null)
            {
                SpawnPropNormalized(lanternPrefab, intelGo.transform, new Vector3(-0.14f, 0.60f, 0.04f), Quaternion.Euler(0f, -25f, 0f), targetHeight: 0.34f, fallbackMat: matSteel);
            }

            var intelLight = new GameObject("IntelCampLight").AddComponent<Light>();
            intelLight.transform.SetParent(intelGo.transform, false);
            intelLight.transform.localPosition = new Vector3(-0.14f, 0.88f, 0.04f);
            intelLight.type = LightType.Point;
            intelLight.color = new Color(1.0f, 0.68f, 0.32f, 1f);
            intelLight.intensity = 2.6f;
            intelLight.range = 8.0f;
            intelLight.shadows = LightShadows.None;
            var mk2Prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Models/External/Prop_MK2Grenade.prefab");
            if (mk2Prefab != null)
            {
                var gInst = (GameObject)PrefabUtility.InstantiatePrefab(mk2Prefab, intelGo.transform);
                gInst.transform.localPosition = new Vector3(0.24f, 0.62f, 0.14f);
                gInst.transform.localScale = Vector3.one * 0.85f;
            }
            intelGo.AddComponent<ObjectiveInteractable>().Configure(ObjectiveKind.IntelTerminal, 2.8f, 2.0f);

            // Objective 2: Natural Forest EVAC Clearing marked by Megascans sandstone boulders & low chemical flare
            Vector3 exfilPos = FindClearGroundPoint(_valleyCenter.x + 8f, _valleyCenter.z + 52f, 0.03f, 2.2f);
            var exfilGo = new GameObject("Objective_ExtractionZone");
            exfilGo.transform.position = exfilPos;
            var flareLight = new GameObject("ExfilFlareLight").AddComponent<Light>();
            flareLight.transform.SetParent(exfilGo.transform, false);
            flareLight.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            flareLight.type = LightType.Point;
            flareLight.color = new Color(0.28f, 0.95f, 0.45f, 1f);
            flareLight.intensity = 2.2f;
            flareLight.range = 8.5f;
            flareLight.shadows = LightShadows.None;

            if (rockCampPrefab != null)
            {
                var ringOffsets = new[] { new Vector3(-1.8f, -0.06f, 1.6f), new Vector3(1.8f, -0.06f, 1.5f), new Vector3(-1.6f, -0.06f, -1.7f), new Vector3(1.7f, -0.06f, -1.6f) };
                for (int r = 0; r < ringOffsets.Length; r++)
                {
                    var bInst = SpawnPropNormalized(rockCampPrefab, exfilGo.transform, ringOffsets[r], Quaternion.Euler(0f, r * 72f, 0f), targetHeight: 0.48f, fallbackMat: LoadMat("Tac_GravelFloor"));
                    if (bInst != null)
                    {
                        foreach (var c in bInst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    }
                }
            }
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

            ComputeOpenPlayerSpawn(_intelWorldPos);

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
            var offsets = new Vector2[]
            {
                new Vector2(-4f, 16f),
                new Vector2(5f, 18f),
                new Vector2(-11f, 28f),
                new Vector2(7f, 32f),
                new Vector2(-3f, 44f),
                new Vector2(9f, 48f),
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 pos = FindClearGroundPoint(_valleyCenter.x + offsets[i].x, _valleyCenter.z + offsets[i].y, 0.05f);
                SpawnHumanoidUnit($"Hostile_OPFOR_{i + 1}", pos, Quaternion.Euler(0f, 195f, 0f), isSquadMate: false);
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
            if (File.Exists(FallbackScenePath))
                scenes.Add(new EditorBuildSettingsScene(FallbackScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
