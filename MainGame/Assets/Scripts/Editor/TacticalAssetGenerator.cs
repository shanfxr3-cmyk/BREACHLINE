using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using System.IO;
using TacticalFPS;

namespace GTA.Editor
{
    /// <summary>
    /// Headlessly creates fictional WeaponConfig ScriptableObjects and modular kit URP Lit materials
    /// via AssetDatabase so Unity assigns real GUIDs (zero hand-written YAML).
    /// </summary>
    public static class TacticalAssetGenerator
    {
        public const string WeaponsFolder = "Assets/Resources/Weapons";
        public const string TacticalMatsFolder = "Assets/Materials/Tactical";
        public const string TacticalTexFolder = "Assets/Textures/Tactical";

        [MenuItem("Tools/TacticalFPS/Generate Weapons & Materials")]
        public static void GenerateAll()
        {
            EnsureFolder("Assets", "Resources");
            EnsureFolder("Assets/Resources", "Weapons");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Tactical");
            EnsureFolder("Assets", "Textures");
            EnsureFolder("Assets/Textures", "Tactical");
            EnsureFolder("Assets", "Models");
            EnsureFolder("Assets/Models", "External");
            EnsureFolder("Assets/Resources", "Models");
            EnsureFolder("Assets/Resources/Models", "External");

            GenerateWeapons();
            GenerateKitTextures();
            GenerateKitMaterials();
            SyncExternalModelsAndMaterials();
            GenerateDefaultUIInputActions();

            AssetDatabase.SaveAssets();
            if (!BuildPipeline.isBuildingPlayer)
                AssetDatabase.Refresh();
            Debug.Log("[TacticalAssetGenerator] Generated WeaponConfig assets, PBR textures, and modular kit materials.");
        }

        public static WeaponConfig[] LoadAllWeapons()
        {
            return new[]
            {
                AssetDatabase.LoadAssetAtPath<WeaponConfig>($"{WeaponsFolder}/Kestrel-9.asset"),
                AssetDatabase.LoadAssetAtPath<WeaponConfig>($"{WeaponsFolder}/Viper-45.asset"),
                AssetDatabase.LoadAssetAtPath<WeaponConfig>($"{WeaponsFolder}/M47-Carbine.asset"),
                AssetDatabase.LoadAssetAtPath<WeaponConfig>($"{WeaponsFolder}/Sable-12.asset"),
                AssetDatabase.LoadAssetAtPath<WeaponConfig>($"{WeaponsFolder}/Valkyrie-762.asset")
            };
        }

        private static void GenerateWeapons()
        {
            CreateOrUpdateWeapon("Kestrel-9", cfg =>
            {
                cfg.weaponId = "kestrel9";
                cfg.displayName = "KESTREL-9";
                cfg.category = WeaponCategory.Sidearm;
                cfg.fireMode = WeaponFireMode.Semi;
                cfg.baseDamage = 34f;
                cfg.rpm = 380f;
                cfg.pellets = 1;
                cfg.magazineSize = 15;
                cfg.reserveAmmoMax = 90;
                cfg.reloadDuration = 1.25f;
                cfg.hipSpreadDeg = 2.0f;
                cfg.adsSpreadDeg = 0.25f;
                cfg.penetrationPower = 1;
                cfg.penetrationDamageRetention = 0.50f;
                cfg.recoilPattern = new[]
                {
                    new Vector2(0.0f, 1.5f), new Vector2(0.2f, 1.7f), new Vector2(-0.2f, 1.8f)
                };
                cfg.kickbackPosZ = -0.025f;
                cfg.kickPitchDeg = 5.0f;
                cfg.supportsSuppressor = true;
                cfg.startSuppressed = false;
                cfg.opticType = OpticType.Iron;
                cfg.adsFov = 54f;
                cfg.receiverLength = 0.17f;
                cfg.barrelLength = 0.10f;
                cfg.gripLocalPos = new Vector3(0f, -0.055f, -0.04f);
                cfg.supportLocalPos = new Vector3(0f, -0.058f, -0.03f);
                cfg.sightLocalPos = new Vector3(0f, 0.044f, -0.02f);
                cfg.muzzleLocalPos = new Vector3(0f, 0.02f, 0.19f);
                cfg.primaryColor = new Color(0.14f, 0.15f, 0.17f, 1f);
                cfg.accentColor = new Color(0.24f, 0.25f, 0.26f, 1f);
            });

            CreateOrUpdateWeapon("Viper-45", cfg =>
            {
                cfg.weaponId = "viper45";
                cfg.displayName = "VIPER-45";
                cfg.category = WeaponCategory.SMG;
                cfg.fireMode = WeaponFireMode.Auto;
                cfg.baseDamage = 25f;
                cfg.rpm = 800f;
                cfg.pellets = 1;
                cfg.magazineSize = 30;
                cfg.reserveAmmoMax = 150;
                cfg.reloadDuration = 1.45f;
                cfg.hipSpreadDeg = 2.6f;
                cfg.adsSpreadDeg = 0.35f;
                cfg.penetrationPower = 1;
                cfg.penetrationDamageRetention = 0.52f;
                cfg.recoilPattern = new[]
                {
                    new Vector2(0.0f, 1.0f), new Vector2(0.3f, 1.1f), new Vector2(-0.25f, 1.2f),
                    new Vector2(0.4f, 1.15f), new Vector2(-0.35f, 1.25f), new Vector2(0.2f, 1.1f)
                };
                cfg.kickbackPosZ = -0.022f;
                cfg.kickPitchDeg = 3.2f;
                cfg.supportsSuppressor = true;
                cfg.startSuppressed = true;
                cfg.opticType = OpticType.Reflex;
                cfg.adsFov = 48f;
                cfg.receiverLength = 0.24f;
                cfg.barrelLength = 0.18f;
                cfg.gripLocalPos = new Vector3(0f, -0.055f, -0.05f);
                cfg.supportLocalPos = new Vector3(0f, -0.025f, 0.16f);
                cfg.sightLocalPos = new Vector3(0f, 0.058f, -0.01f);
                cfg.muzzleLocalPos = new Vector3(0f, 0.02f, 0.30f);
                cfg.primaryColor = new Color(0.12f, 0.13f, 0.14f, 1f);
                cfg.accentColor = new Color(0.26f, 0.28f, 0.24f, 1f);
            });

            CreateOrUpdateWeapon("M47-Carbine", cfg =>
            {
                cfg.weaponId = "m47carbine";
                cfg.displayName = "M47-CARBINE";
                cfg.category = WeaponCategory.Carbine;
                cfg.fireMode = WeaponFireMode.Auto;
                cfg.baseDamage = 35f;
                cfg.rpm = 680f;
                cfg.pellets = 1;
                cfg.magazineSize = 30;
                cfg.reserveAmmoMax = 150;
                cfg.reloadDuration = 1.65f;
                cfg.hipSpreadDeg = 3.0f;
                cfg.adsSpreadDeg = 0.18f;
                cfg.penetrationPower = 2;
                cfg.penetrationDamageRetention = 0.62f;
                cfg.recoilPattern = new[]
                {
                    new Vector2(0.0f, 1.3f), new Vector2(0.2f, 1.4f), new Vector2(-0.3f, 1.5f),
                    new Vector2(0.45f, 1.6f), new Vector2(-0.4f, 1.5f), new Vector2(0.3f, 1.65f)
                };
                cfg.kickbackPosZ = -0.032f;
                cfg.kickPitchDeg = 4.2f;
                cfg.supportsSuppressor = true;
                cfg.startSuppressed = false;
                cfg.opticType = OpticType.Reflex;
                cfg.adsFov = 45f;
                cfg.receiverLength = 0.28f;
                cfg.barrelLength = 0.26f;
                cfg.gripLocalPos = new Vector3(0f, -0.055f, -0.05f);
                cfg.supportLocalPos = new Vector3(0f, -0.025f, 0.22f);
                cfg.sightLocalPos = new Vector3(0f, 0.060f, -0.01f);
                cfg.muzzleLocalPos = new Vector3(0f, 0.02f, 0.40f);
                cfg.primaryColor = new Color(0.16f, 0.16f, 0.15f, 1f);
                cfg.accentColor = new Color(0.32f, 0.29f, 0.23f, 1f);
            });

            CreateOrUpdateWeapon("Sable-12", cfg =>
            {
                cfg.weaponId = "sable12";
                cfg.displayName = "SABLE-12";
                cfg.category = WeaponCategory.Shotgun;
                cfg.fireMode = WeaponFireMode.Shotgun;
                cfg.baseDamage = 19f;
                cfg.rpm = 110f;
                cfg.pellets = 8;
                cfg.magazineSize = 8;
                cfg.reserveAmmoMax = 40;
                cfg.reloadDuration = 1.9f;
                cfg.hipSpreadDeg = 5.5f;
                cfg.adsSpreadDeg = 3.2f;
                cfg.penetrationPower = 1;
                cfg.penetrationDamageRetention = 0.45f;
                cfg.recoilPattern = new[] { new Vector2(0.0f, 4.2f), new Vector2(0.4f, 4.5f) };
                cfg.kickbackPosZ = -0.065f;
                cfg.kickPitchDeg = 8.5f;
                cfg.supportsSuppressor = false;
                cfg.startSuppressed = false;
                cfg.opticType = OpticType.Iron;
                cfg.adsFov = 52f;
                cfg.receiverLength = 0.26f;
                cfg.barrelLength = 0.34f;
                cfg.gripLocalPos = new Vector3(0f, -0.055f, -0.06f);
                cfg.supportLocalPos = new Vector3(0f, -0.025f, 0.24f);
                cfg.sightLocalPos = new Vector3(0f, 0.046f, -0.01f);
                cfg.muzzleLocalPos = new Vector3(0f, 0.02f, 0.47f);
                cfg.primaryColor = new Color(0.11f, 0.12f, 0.13f, 1f);
                cfg.accentColor = new Color(0.28f, 0.20f, 0.14f, 1f);
            });

            CreateOrUpdateWeapon("Valkyrie-762", cfg =>
            {
                cfg.weaponId = "valkyrie762";
                cfg.displayName = "VALKYRIE-762";
                cfg.category = WeaponCategory.Marksman;
                cfg.fireMode = WeaponFireMode.Semi;
                cfg.baseDamage = 68f;
                cfg.rpm = 220f;
                cfg.pellets = 1;
                cfg.magazineSize = 20;
                cfg.reserveAmmoMax = 80;
                cfg.reloadDuration = 1.85f;
                cfg.hipSpreadDeg = 4.2f;
                cfg.adsSpreadDeg = 0.08f;
                cfg.penetrationPower = 3;
                cfg.penetrationDamageRetention = 0.72f;
                cfg.recoilPattern = new[] { new Vector2(0.0f, 2.8f), new Vector2(0.3f, 3.1f), new Vector2(-0.2f, 3.0f) };
                cfg.kickbackPosZ = -0.052f;
                cfg.kickPitchDeg = 6.8f;
                cfg.supportsSuppressor = true;
                cfg.startSuppressed = false;
                cfg.opticType = OpticType.Magnified2x;
                cfg.adsFov = 30f;
                cfg.receiverLength = 0.30f;
                cfg.barrelLength = 0.38f;
                cfg.gripLocalPos = new Vector3(0f, -0.055f, -0.06f);
                cfg.supportLocalPos = new Vector3(0f, -0.025f, 0.25f);
                cfg.sightLocalPos = new Vector3(0f, 0.064f, -0.02f);
                cfg.muzzleLocalPos = new Vector3(0f, 0.02f, 0.53f);
                cfg.primaryColor = new Color(0.15f, 0.17f, 0.14f, 1f);
                cfg.accentColor = new Color(0.22f, 0.24f, 0.21f, 1f);
            });
        }

        private static void CreateOrUpdateWeapon(string fileName, System.Action<WeaponConfig> configure)
        {
            string path = $"{WeaponsFolder}/{fileName}.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<WeaponConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<WeaponConfig>();
                AssetDatabase.CreateAsset(cfg, path);
            }
            configure(cfg);
            EditorUtility.SetDirty(cfg);
        }

        private static void GenerateKitTextures()
        {
            CreateProceduralPBRTexturePair("Concrete", 256, (u, v) =>
            {
                float seam = (Mathf.Abs(u % 0.5f) < 0.010f || Mathf.Abs(v % 0.5f) < 0.010f) ? -0.07f : 0f;
                float n = Mathf.PerlinNoise(u * 12f + 1.3f, v * 12f + 2.7f) * 0.10f
                        + Mathf.PerlinNoise(u * 44f + 5.1f, v * 44f + 3.4f) * 0.07f;
                return Mathf.Clamp01(0.76f + n + seam);
            }, 1.4f);

            CreateProceduralPBRTexturePair("Wall", 256, (u, v) =>
            {
                // Subtle architectural poured-concrete wall panels (no harsh cartoon brick lines)
                float panelX = Mathf.Abs(u - 0.5f);
                float panelY = Mathf.Abs(v - 0.5f);
                bool joint = panelX > 0.492f || panelY > 0.492f;
                float weather = Mathf.PerlinNoise(u * 10f + 7.2f, v * 14f + 1.9f) * 0.10f
                              + Mathf.PerlinNoise(u * 38f + 2.1f, v * 38f + 4.3f) * 0.06f;
                return Mathf.Clamp01(joint ? 0.67f : (0.76f + weather));
            }, 1.2f);

            CreateProceduralPBRTexturePair("Wood", 256, (u, v) =>
            {
                float plank = (v * 4f) % 1f;
                bool seam = plank < 0.025f;
                float grain = Mathf.PerlinNoise(u * 4f, v * 38f) * 0.14f + Mathf.PerlinNoise(u * 16f, v * 8f) * 0.06f;
                return Mathf.Clamp01(seam ? 0.52f : (0.74f + grain));
            }, 1.6f);

            CreateProceduralPBRTexturePair("Metal", 256, (u, v) =>
            {
                float rib = Mathf.Sin(u * Mathf.PI * 14f) * 0.08f;
                float brush = Mathf.PerlinNoise(u * 6f, v * 48f) * 0.08f;
                return Mathf.Clamp01(0.76f + rib + brush);
            }, 2.2f);

            CreateProceduralPBRTexturePair("Gravel", 256, (u, v) =>
            {
                float n1 = Mathf.PerlinNoise(u * 24f + 3.1f, v * 24f + 8.4f) * 0.14f;
                float n2 = Mathf.PerlinNoise(u * 64f + 1.7f, v * 64f + 4.9f) * 0.12f;
                return Mathf.Clamp01(0.66f + n1 + n2);
            }, 2.0f);
        }

        private static void CreateProceduralPBRTexturePair(string key, int size, System.Func<float, float, float> heightFn, float normalStrength)
        {
            string albedoPath = $"{TacticalTexFolder}/Tex_{key}_Albedo.png";
            string normalPath = $"{TacticalTexFolder}/Tex_{key}_Normal.png";

            float[] heights = new float[size * size];
            Color32[] albedoPx = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float h = heightFn(u, v);
                    heights[y * size + x] = h;
                    byte c = (byte)Mathf.RoundToInt(h * 255f);
                    albedoPx[y * size + x] = new Color32(c, c, c, 255);
                }
            }

            WritePngAsset(albedoPath, size, albedoPx, isNormal: false);

            Color32[] normPx = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int yUp = (y + 1) % size;
                int yDn = (y - 1 + size) % size;
                for (int x = 0; x < size; x++)
                {
                    int xR = (x + 1) % size;
                    int xL = (x - 1 + size) % size;
                    float dX = (heights[y * size + xR] - heights[y * size + xL]) * normalStrength;
                    float dY = (heights[yUp * size + x] - heights[yDn * size + x]) * normalStrength;
                    Vector3 n = new Vector3(-dX, -dY, 1f).normalized;
                    byte r = (byte)Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f);
                    byte g = (byte)Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f);
                    byte b = (byte)Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f);
                    normPx[y * size + x] = new Color32(r, g, b, 255);
                }
            }

            WritePngAsset(normalPath, size, normPx, isNormal: true);
        }

        private static void WritePngAsset(string path, int size, Color32[] pixels, bool isNormal)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (isNormal && importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    dirty = true;
                }
                if (importer.wrapMode != TextureWrapMode.Repeat)
                {
                    importer.wrapMode = TextureWrapMode.Repeat;
                    dirty = true;
                }
                if (dirty) importer.SaveAndReimport();
            }
        }

        private static void GenerateKitMaterials()
        {
            CreateOrUpdateLitMat("Tac_ConcreteFloor", new Color(0.42f, 0.43f, 0.44f, 1f), 0.04f, 0.26f, texKey: "Concrete", tiling: new Vector2(8f, 8f), bumpScale: 0.45f);
            CreateOrUpdateLitMat("Tac_WallExterior", new Color(0.56f, 0.57f, 0.58f, 1f), 0.02f, 0.20f, texKey: "Wall", tiling: new Vector2(5f, 1.5f), bumpScale: 0.55f);
            CreateOrUpdateLitMat("Tac_DrywallPartition", new Color(0.66f, 0.67f, 0.65f, 1f), 0.0f, 0.16f, texKey: "Concrete", tiling: new Vector2(3f, 1.5f), bumpScale: 0.28f);
            CreateOrUpdateLitMat("Tac_MetalCrate", new Color(0.24f, 0.30f, 0.35f, 1f), 0.70f, 0.48f, texKey: "Metal", tiling: new Vector2(2f, 1f), bumpScale: 0.70f);
            CreateOrUpdateLitMat("Tac_ContainerRust", new Color(0.26f, 0.31f, 0.24f, 1f), 0.55f, 0.40f, texKey: "Metal", tiling: new Vector2(3f, 1f), bumpScale: 0.75f);
            CreateOrUpdateLitMat("Tac_WoodCover", new Color(0.46f, 0.36f, 0.25f, 1f), 0.0f, 0.22f, texKey: "Wood", tiling: new Vector2(2f, 2f), bumpScale: 0.65f);
            CreateOrUpdateLitMat("Tac_GravelFloor", new Color(0.32f, 0.33f, 0.34f, 1f), 0.0f, 0.16f, texKey: "Gravel", tiling: new Vector2(10f, 5f), bumpScale: 0.70f);
            CreateOrUpdateLitMat("Tac_SteelDark", new Color(0.22f, 0.24f, 0.27f, 1f), 0.72f, 0.46f, texKey: "Metal", tiling: new Vector2(1f, 1f), bumpScale: 0.38f);
            CreateOrUpdateLitMat("Tac_ConcreteBarrier", new Color(0.55f, 0.56f, 0.57f, 1f), 0.0f, 0.20f, texKey: "Concrete", tiling: new Vector2(2f, 1f), bumpScale: 0.55f);
            CreateOrUpdateLitMat("Tac_ObjectiveGlow", new Color(0.15f, 0.78f, 0.95f, 1f), 0.2f, 0.6f, new Color(0.2f, 0.9f, 1.1f, 1f));
            CreateOrUpdateLitMat("Tac_ExfilZone", new Color(0.18f, 0.85f, 0.38f, 1f), 0.1f, 0.4f, new Color(0.15f, 0.8f, 0.3f, 1f));
        }

        private static void CreateOrUpdateLitMat(
            string name,
            Color baseColor,
            float metallic,
            float smoothness,
            Color? emission = null,
            string texKey = null,
            Vector2? tiling = null,
            float bumpScale = 0.75f)
        {
            string path = $"{TacticalMatsFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;

            if (!string.IsNullOrEmpty(texKey))
            {
                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TacticalTexFolder}/Tex_{texKey}_Albedo.png");
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TacticalTexFolder}/Tex_{texKey}_Normal.png");
                Vector2 tile = tiling ?? Vector2.one;
                if (albedo != null)
                {
                    mat.SetTexture("_BaseMap", albedo);
                    mat.SetTextureScale("_BaseMap", tile);
                }
                if (normal != null)
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetTextureScale("_BumpMap", tile);
                    mat.SetFloat("_BumpScale", bumpScale);
                }
            }

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }

            EditorUtility.SetDirty(mat);
        }

        public static GameObject ResolveCharacterRigPrefab(out Avatar humanoidAvatar)
        {
            humanoidAvatar = null;
            if (Directory.Exists("Assets/Models/External"))
            {
                string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Models/External" });
                for (int i = 0; i < modelGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(modelGuids[i]);
                    string lower = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                    if (!lower.Contains("operator") && !lower.Contains("swat") && !lower.Contains("soldier") && !lower.Contains("trooper"))
                        continue;

                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (go == null) continue;
                    foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
                    {
                        if (sub is Avatar av && av.isValid && av.isHuman)
                        {
                            humanoidAvatar = av;
                            return go;
                        }
                    }
                }
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Character/Chal_Rig.fbx");
        }

        private static void SyncExternalModelsAndMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            // 0) Preserve 100% original polygons (MeshCompression = Off) and auto-rig characters as Humanoid
            string[] allModels = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Models/External" });
            for (int i = 0; i < allModels.Length; i++)
            {
                string mPath = AssetDatabase.GUIDToAssetPath(allModels[i]);
                var mi = AssetImporter.GetAtPath(mPath) as ModelImporter;
                if (mi == null) continue;

                bool dirty = false;
                if (mi.meshCompression != ModelImporterMeshCompression.Off)
                {
                    mi.meshCompression = ModelImporterMeshCompression.Off;
                    dirty = true;
                }

                string lower = Path.GetFileNameWithoutExtension(mPath).ToLowerInvariant();
                if (lower.Contains("operator") || lower.Contains("swat") || lower.Contains("soldier") || lower.Contains("trooper"))
                {
                    if (mi.animationType != ModelImporterAnimationType.Human)
                    {
                        mi.animationType = ModelImporterAnimationType.Human;
                        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                        dirty = true;
                    }
                }

                if (dirty) mi.SaveAndReimport();
            }

            // Locate external textures for auto-pairing if material lacks BaseMap/Normal
            Texture2D fallbackAlbedo = null, fallbackNormal = null;
            string[] extTexGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Models/External" });
            for (int i = 0; i < extTexGuids.Length; i++)
            {
                string tp = AssetDatabase.GUIDToAssetPath(extTexGuids[i]);
                string tl = Path.GetFileNameWithoutExtension(tp).ToLowerInvariant();
                if (fallbackNormal == null && (tl.Contains("normal") || tl.Contains("_nrm") || tl.EndsWith("_n")))
                    fallbackNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                else if (fallbackAlbedo == null && (tl.Contains("basecolor") || tl.Contains("albedo") || tl.Contains("diffuse") || tl.Contains("_bc")))
                    fallbackAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            }

            // 1) Upgrade any imported legacy Standard materials under Assets/Models/External to URP/Lit
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Models/External" });
            for (int i = 0; i < matGuids.Length; i++)
            {
                string mPath = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(mPath);
                if (mat == null) continue;

                bool changed = false;
                if (mat.shader != urpLit)
                {
                    Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                    Color col = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                    Texture bump = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;

                    mat.shader = urpLit;
                    if (mainTex != null) mat.SetTexture("_BaseMap", mainTex);
                    mat.SetColor("_BaseColor", col);
                    if (bump != null)
                    {
                        mat.EnableKeyword("_NORMALMAP");
                        mat.SetTexture("_BumpMap", bump);
                    }
                    changed = true;
                }

                if (mat.GetTexture("_BaseMap") == null && fallbackAlbedo != null && mPath.ToLowerInvariant().Contains("operator"))
                {
                    mat.SetTexture("_BaseMap", fallbackAlbedo);
                    changed = true;
                }
                if (mat.GetTexture("_BumpMap") == null && fallbackNormal != null && mPath.ToLowerInvariant().Contains("operator"))
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", fallbackNormal);
                    changed = true;
                }
                if (!mat.enableInstancing)
                {
                    mat.enableInstancing = true;
                    changed = true;
                }
                if (changed) EditorUtility.SetDirty(mat);
            }

            // 2) Auto-bind external weapon FBX/OBJ files into Resources/Models/External/Weapon_<id>.prefab
            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Models/External" });
            if (modelGuids.Length == 0) return;

            var bindings = new (string id, string[] keys)[]
            {
                ("kestrel9", new[] { "pistol", "handgun", "revolver", "blastera", "blaster_a", "sidearm" }),
                ("viper45", new[] { "smg", "uzi", "mp5", "blasterb", "blaster_b", "submachine" }),
                ("m47carbine", new[] { "carbine", "rifle", "assault", "m4", "ak", "blasterc", "blaster_c" }),
                ("sable12", new[] { "shotgun", "pump", "blasterd", "blaster_d" }),
                ("valkyrie762", new[] { "sniper", "marksman", "dmr", "blastere", "blaster_e" }),
            };

            foreach (var b in bindings)
            {
                string prefabPath = $"Assets/Resources/Models/External/Weapon_{b.id}.prefab";
                for (int i = 0; i < modelGuids.Length; i++)
                {
                    string mPath = AssetDatabase.GUIDToAssetPath(modelGuids[i]);
                    string nameLower = Path.GetFileNameWithoutExtension(mPath).ToLowerInvariant();
                    bool matched = false;
                    for (int k = 0; k < b.keys.Length; k++)
                    {
                        if (nameLower.Contains(b.keys[k])) { matched = true; break; }
                    }
                    if (!matched) continue;

                    var modelObj = AssetDatabase.LoadAssetAtPath<GameObject>(mPath);
                    if (modelObj == null) continue;

                    var temp = (GameObject)PrefabUtility.InstantiatePrefab(modelObj);
                    if (PrefabUtility.IsPartOfPrefabInstance(temp))
                        PrefabUtility.UnpackPrefabInstance(temp, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

                    foreach (var col in temp.GetComponentsInChildren<Collider>(true))
                        Object.DestroyImmediate(col);
                    foreach (var r in temp.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            if (mats[m] == null || mats[m].shader == null || mats[m].shader.name == "Standard" || mats[m].shader.name == "Hidden/InternalErrorShader")
                            {
                                var fallback = AssetDatabase.LoadAssetAtPath<Material>($"{TacticalMatsFolder}/Tac_SteelDark.mat");
                                if (fallback != null) mats[m] = fallback;
                            }
                        }
                        r.sharedMaterials = mats;
                    }

                    WeaponConfig matchedCfg = AssetDatabase.LoadAssetAtPath<WeaponConfig>($"{WeaponsFolder}/{GetWeaponAssetFile(b.id)}.asset");
                    var rootWrapper = new GameObject($"Weapon_{b.id}_Root");
                    var alignedPivot = new GameObject("AlignedPivot");
                    alignedPivot.transform.SetParent(rootWrapper.transform, false);
                    temp.transform.SetParent(alignedPivot.transform, false);
                    AlignWeaponPivotGeometry(rootWrapper, alignedPivot, matchedCfg);

                    PrefabUtility.SaveAsPrefabAsset(rootWrapper, prefabPath);
                    Object.DestroyImmediate(rootWrapper);
                    break;
                }
            }
        }

        private static string GetWeaponAssetFile(string weaponId)
        {
            switch (weaponId)
            {
                case "kestrel9": return "Kestrel-9";
                case "viper45": return "Viper-45";
                case "m47carbine": return "M47-Carbine";
                case "sable12": return "Sable-12";
                case "valkyrie762": return "Valkyrie-762";
                default: return weaponId;
            }
        }

        private static void AlignWeaponPivotGeometry(GameObject rootWrapper, GameObject alignedPivot, WeaponConfig cfg)
        {
            var filters = alignedPivot.GetComponentsInChildren<MeshFilter>(true);
            if (filters == null || filters.Length == 0) return;

            alignedPivot.transform.localPosition = Vector3.zero;
            alignedPivot.transform.localRotation = Quaternion.identity;
            alignedPivot.transform.localScale = Vector3.one;

            // Gather vertices in rootWrapper local space
            int totalVerts = 0;
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i].sharedMesh != null)
                    totalVerts += filters[i].sharedMesh.vertexCount;
            }
            if (totalVerts == 0) return;

            var pts = new Vector3[totalVerts];
            int idx = 0;
            Vector3 vMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 vMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i].sharedMesh;
                if (mesh == null) continue;
                Vector3[] mv = mesh.vertices;
                Transform tf = filters[i].transform;
                for (int k = 0; k < mv.Length; k++)
                {
                    Vector3 p = rootWrapper.transform.InverseTransformPoint(tf.TransformPoint(mv[k]));
                    pts[idx++] = p;
                    vMin = Vector3.Min(vMin, p);
                    vMax = Vector3.Max(vMax, p);
                }
            }

            Vector3 span = vMax - vMin;
            // Rank the 3 local axes by span: narrowest = width (X), middle = height (Y), longest = length (Z)
            int[] axes = { 0, 1, 2 };
            System.Array.Sort(axes, (a, b) => span[a].CompareTo(span[b]));
            Vector3 up = AxisUnit(axes[1]);
            Vector3 fwd = AxisUnit(axes[2]);

            // 1) Point muzzle end (+Z): muzzle front 25% always has smaller height span than rear grip/stock 25%
            float lMin = float.MaxValue, lMax = float.MinValue;
            for (int i = 0; i < idx; i++)
            {
                float d = Vector3.Dot(pts[i], fwd);
                if (d < lMin) lMin = d;
                if (d > lMax) lMax = d;
            }
            float lSpan = Mathf.Max(0.001f, lMax - lMin);
            float fLo = lMin + 0.26f * lSpan;
            float fHi = lMin + 0.74f * lSpan;
            float backHMin = float.MaxValue, backHMax = float.MinValue;
            float frontHMin = float.MaxValue, frontHMax = float.MinValue;
            for (int i = 0; i < idx; i++)
            {
                float d = Vector3.Dot(pts[i], fwd);
                float h = Vector3.Dot(pts[i], up);
                if (d <= fLo) { if (h < backHMin) backHMin = h; if (h > backHMax) backHMax = h; }
                if (d >= fHi) { if (h < frontHMin) frontHMin = h; if (h > frontHMax) frontHMax = h; }
            }
            if ((frontHMax - frontHMin) > (backHMax - backHMin))
                fwd = -fwd;

            // 2) Point sights/rail UP (+Y): top edge extends farther toward muzzle (+fwd) than bottom grip/mag
            float hMin = float.MaxValue, hMax = float.MinValue;
            for (int i = 0; i < idx; i++)
            {
                float h = Vector3.Dot(pts[i], up);
                if (h < hMin) hMin = h;
                if (h > hMax) hMax = h;
            }
            float hSpan = Mathf.Max(0.001f, hMax - hMin);
            float topSumZ = 0f, botSumZ = 0f;
            int topCnt = 0, botCnt = 0;
            for (int i = 0; i < idx; i++)
            {
                float h = Vector3.Dot(pts[i], up);
                float d = Vector3.Dot(pts[i], fwd);
                if (h >= hMax - 0.18f * hSpan) { topSumZ += d; topCnt++; }
                if (h <= hMin + 0.18f * hSpan) { botSumZ += d; botCnt++; }
            }
            float topMeanZ = topCnt > 0 ? topSumZ / topCnt : 0f;
            float botMeanZ = botCnt > 0 ? botSumZ / botCnt : 0f;
            if (topMeanZ < botMeanZ)
                up = -up;

            Quaternion alignRot = Quaternion.Inverse(Quaternion.LookRotation(fwd, up));
            alignedPivot.transform.localRotation = alignRot;

            Vector3 aMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 aMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < idx; i++)
            {
                Vector3 ap = alignRot * pts[i];
                aMin = Vector3.Min(aMin, ap);
                aMax = Vector3.Max(aMax, ap);
            }
            Vector3 aSpan = aMax - aMin;
            float wantLen = cfg != null ? Mathf.Max(0.24f, cfg.receiverLength + cfg.barrelLength * 0.90f) : 0.45f;
            float uniScale = Mathf.Clamp(wantLen / Mathf.Max(0.02f, aSpan.z), 0.01f, 50f);
            Vector3 center = (aMin + aMax) * 0.5f;
            float sightTopY = cfg != null ? cfg.sightLocalPos.y : 0.048f;

            alignedPivot.transform.localScale = Vector3.one * uniScale;
            alignedPivot.transform.localPosition = new Vector3(
                -center.x * uniScale,
                sightTopY - (aMax.y * uniScale),
                -center.z * uniScale);
        }

        private static Vector3 AxisUnit(int axis)
        {
            if (axis == 0) return Vector3.right;
            if (axis == 1) return Vector3.up;
            return Vector3.forward;
        }

        private static void GenerateDefaultUIInputActions()
        {
            const string assetPath = "Assets/Resources/TacticalUI.inputactions";
            bool needsWrite = !File.Exists(assetPath) || !File.ReadAllText(assetPath).Contains("<Touchscreen>/touch*/position");
            if (needsWrite)
            {
                var temp = ScriptableObject.CreateInstance<InputActionAsset>();
                temp.name = "TacticalUI";
                var map = temp.AddActionMap("UI");
                var pt = map.AddAction("Point", InputActionType.PassThrough);
                pt.expectedControlType = "Vector2";
                pt.AddBinding("<Pointer>/position");
                pt.AddBinding("<Touchscreen>/touch*/position");

                var clk = map.AddAction("Click", InputActionType.PassThrough);
                clk.expectedControlType = "Button";
                clk.AddBinding("<Pointer>/press");
                clk.AddBinding("<Touchscreen>/touch*/press");

                var scr = map.AddAction("ScrollWheel", InputActionType.PassThrough, "<Mouse>/scroll");
                scr.expectedControlType = "Vector2";
                map.AddAction("MiddleClick", InputActionType.PassThrough, "<Mouse>/middleButton").expectedControlType = "Button";
                map.AddAction("RightClick", InputActionType.PassThrough, "<Mouse>/rightButton").expectedControlType = "Button";
                map.AddAction("Navigate", InputActionType.PassThrough, "<Gamepad>/dpad").expectedControlType = "Vector2";
                map.AddAction("Submit", InputActionType.Button, "*/{Submit}");
                map.AddAction("Cancel", InputActionType.Button, "*/{Cancel}");

                File.WriteAllText(assetPath, temp.ToJson());
                Object.DestroyImmediate(temp);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            }
        }

        public static bool AssignUIActions(InputSystemUIInputModule uiInput)
        {
            if (uiInput == null) return false;
            const string assetPath = "Assets/Resources/TacticalUI.inputactions";
            if (!File.Exists(assetPath))
                GenerateDefaultUIInputActions();

            var mainAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(assetPath);
            if (mainAsset == null) return false;

            bool changed = false;
            if (uiInput.actionsAsset != mainAsset)
            {
                uiInput.actionsAsset = mainAsset;
                changed = true;
            }

            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is InputActionReference actRef && actRef.action != null)
                {
                    switch (actRef.action.name)
                    {
                        case "Point": if (uiInput.point != actRef) { uiInput.point = actRef; changed = true; } break;
                        case "Click": if (uiInput.leftClick != actRef) { uiInput.leftClick = actRef; changed = true; } break;
                        case "ScrollWheel": if (uiInput.scrollWheel != actRef) { uiInput.scrollWheel = actRef; changed = true; } break;
                        case "MiddleClick": if (uiInput.middleClick != actRef) { uiInput.middleClick = actRef; changed = true; } break;
                        case "RightClick": if (uiInput.rightClick != actRef) { uiInput.rightClick = actRef; changed = true; } break;
                        case "Navigate": if (uiInput.move != actRef) { uiInput.move = actRef; changed = true; } break;
                        case "Submit": if (uiInput.submit != actRef) { uiInput.submit = actRef; changed = true; } break;
                        case "Cancel": if (uiInput.cancel != actRef) { uiInput.cancel = actRef; changed = true; } break;
                    }
                }
            }

            return changed;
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
