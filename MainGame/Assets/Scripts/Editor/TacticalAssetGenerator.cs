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
            EnsureFolder("Assets/Resources", "Materials");
            EnsureFolder("Assets/Resources", "Characters");
            EnsureFolder("Assets/Resources/Characters", "Materials");
            EnsureFolder("Assets/Resources/Characters", "Meshes");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Tactical");
            EnsureFolder("Assets", "Textures");
            EnsureFolder("Assets/Textures", "Tactical");
            EnsureFolder("Assets", "Models");
            EnsureFolder("Assets/Models", "External");
            EnsureFolder("Assets/Resources", "Models");
            EnsureFolder("Assets/Resources/Models", "External");
            EnsureFolder("Assets/Resources", "VFX");

            GenerateWeapons();
            GenerateKitTextures();
            GenerateKitMaterials();
            EnsureSharedResourceMaterials();
            SyncExternalModelsAndMaterials();
            Arm3ViewmodelBaker.BakeAll();
            BakeBundledWeaponPrefabs();
            GenerateDefaultUIInputActions();

            AssetDatabase.SaveAssets();
            if (!BuildPipeline.isBuildingPlayer)
                AssetDatabase.Refresh();
            Debug.Log("[TacticalAssetGenerator] Generated WeaponConfig assets, PBR textures, bundled character/weapon prefabs, and URP materials.");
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
                cfg.receiverLength = 0.135f;
                cfg.barrelLength = 0.088f;
                cfg.gripLocalPos = new Vector3(0f, -0.056f, -0.032f);
                cfg.supportLocalPos = new Vector3(0f, -0.062f, -0.022f);
                cfg.sightLocalPos = new Vector3(0f, 0.044f, -0.012f);
                cfg.muzzleLocalPos = new Vector3(0f, 0.02f, 0.18f);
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
                cfg.startSuppressed = true;
                cfg.opticType = OpticType.Reflex;
                cfg.adsFov = 42f;
                cfg.receiverLength = 0.40f;
                cfg.barrelLength = 0.38f;
                cfg.gripLocalPos = new Vector3(0f, -0.070f, -0.055f);
                cfg.supportLocalPos = new Vector3(0f, -0.046f, 0.105f);
                cfg.sightLocalPos = new Vector3(0f, 0.048f, 0.015f);
                cfg.muzzleLocalPos = new Vector3(0f, 0.02f, 0.46f);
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

            CreateProceduralPBRTexturePair("Fabric", 256, (u, v) =>
            {
                float weave = ((Mathf.FloorToInt(u * 64f) + Mathf.FloorToInt(v * 64f)) & 1) == 0 ? 0.05f : -0.05f;
                float ripstop = (Mathf.Abs((u * 16f) % 1f) < 0.08f || Mathf.Abs((v * 16f) % 1f) < 0.08f) ? 0.06f : 0f;
                float wear = Mathf.PerlinNoise(u * 12f + 2.1f, v * 12f + 6.3f) * 0.10f;
                return Mathf.Clamp01(0.42f + weave + ripstop + wear);
            }, 1.8f);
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
            CreateOrUpdateLitMat("Tac_MetalCrate", new Color(0.22f, 0.26f, 0.22f, 1f), 0.38f, 0.32f, texKey: "Metal", tiling: new Vector2(2f, 1f), bumpScale: 0.70f);
            CreateOrUpdateLitMat("Tac_ContainerRust", new Color(0.24f, 0.28f, 0.21f, 1f), 0.32f, 0.28f, texKey: "Metal", tiling: new Vector2(3f, 1f), bumpScale: 0.75f);
            CreateOrUpdateLitMat("Tac_WoodCover", new Color(0.46f, 0.36f, 0.25f, 1f), 0.0f, 0.22f, texKey: "Wood", tiling: new Vector2(2f, 2f), bumpScale: 0.65f);
            CreateOrUpdateLitMat("Tac_GravelFloor", new Color(0.32f, 0.33f, 0.34f, 1f), 0.0f, 0.16f, texKey: "Gravel", tiling: new Vector2(10f, 5f), bumpScale: 0.70f);
            CreateOrUpdateLitMat("Tac_SteelDark", new Color(0.18f, 0.20f, 0.22f, 1f), 0.42f, 0.34f, texKey: "Metal", tiling: new Vector2(1f, 1f), bumpScale: 0.38f);
            CreateOrUpdateLitMat("Tac_ConcreteBarrier", new Color(0.50f, 0.51f, 0.50f, 1f), 0.0f, 0.18f, texKey: "Concrete", tiling: new Vector2(2f, 1f), bumpScale: 0.65f);
            CreateOrUpdateLitMat("Tac_ObjectiveGlow", new Color(0.14f, 0.62f, 0.72f, 1f), 0.1f, 0.45f, new Color(0.12f, 0.52f, 0.65f, 1f));
            CreateOrUpdateLitMat("Tac_ExfilZone", new Color(0.16f, 0.68f, 0.32f, 1f), 0.1f, 0.35f, new Color(0.12f, 0.55f, 0.24f, 1f));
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

        public static GameObject ResolveFPSPlayerCharacterRigPrefab(out Avatar humanoidAvatar)
        {
            humanoidAvatar = null;
            var fpsRig = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Characters/Operator_FPS_Rig.prefab");
            if (fpsRig != null)
            {
                var anim = fpsRig.GetComponentInChildren<Animator>(true);
                if (anim != null && anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman)
                    humanoidAvatar = anim.avatar;
                else
                    humanoidAvatar = FindExternalHumanoidAvatar();
                return fpsRig;
            }
            return ResolveCharacterRigPrefab(out humanoidAvatar);
        }

        public static GameObject ResolveCharacterRigPrefab(out Avatar humanoidAvatar)
        {
            humanoidAvatar = null;
            var bakedRig = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Characters/Operator_Rig.prefab");
            if (bakedRig != null)
            {
                var anim = bakedRig.GetComponentInChildren<Animator>(true);
                if (anim != null && anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman)
                    humanoidAvatar = anim.avatar;
                else
                    humanoidAvatar = FindExternalHumanoidAvatar();
                return bakedRig;
            }

            // Never fall back directly to raw unsanitized external FBX; use verified Chal_Rig if bake was skipped
            return AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Character/Chal_Rig.fbx");
        }

        private static bool IsCharacterModelName(string path)
        {
            string lower = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            return lower.Contains("operator") || lower.Contains("swat") || lower.Contains("soldier") || lower.Contains("trooper");
        }

        private static Avatar FindExternalHumanoidAvatar()
        {
            if (!Directory.Exists("Assets/Models/External")) return null;
            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Models/External" });
            for (int i = 0; i < modelGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(modelGuids[i]);
                if (!IsCharacterModelName(path)) continue;
                foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (sub is Avatar av && av.isValid && av.isHuman)
                        return av;
                }
            }
            return null;
        }

        private static void EnsureSharedResourceMaterials()
        {
            CreateOrUpdateLitMatInFolder("Assets/Resources/Materials", "Tac_WeaponBase", Color.white, 0.28f, 0.32f, texKey: "Metal", tiling: Vector2.one, bumpScale: 0.45f);
            CreateOrUpdateLitMatInFolder("Assets/Resources/Materials", "Tac_WeaponDarkSteel", new Color(0.10f, 0.11f, 0.12f, 1f), 0.35f, 0.36f, texKey: "Metal", tiling: Vector2.one, bumpScale: 0.40f);
            CreateOrUpdateLitMatInFolder("Assets/Resources/Materials", "Tac_WeaponReticle", new Color(0.95f, 0.20f, 0.12f, 1f), 0f, 0.2f, emission: new Color(1.45f, 0.24f, 0.14f, 1f));

            CreateOrUpdateCustomMat("Assets/Resources/Materials/GTA_SunBeam.mat", "GTA/SunBeam", new Color(1.0f, 0.88f, 0.62f, 0.14f), 2.4f, 2.8f, 2.6f, 0.14f);
            CreateOrUpdateCustomMat("Assets/Resources/Materials/GTA_ValleyMist.mat", "GTA/ValleyMist", new Color(0.56f, 0.63f, 0.60f, 0.16f), 1.35f, 2.8f, 2.2f, 0.08f);
            CreateOrUpdateCustomMat("Assets/Resources/Materials/Tac_DustParticle.mat", "GTA/ValleyMist", new Color(1.0f, 0.92f, 0.74f, 0.42f), 1.0f, 1.2f, 1.5f, 0.05f);
            CreateOrUpdateShaderAssetMat("Assets/Resources/Materials/GTA_PhotorealSky.mat", "GTA/PhotorealSky");
            CreateOrUpdateShaderAssetMat("Assets/Resources/Materials/GTA_CreekWater.mat", "GTA/CreekWater");
        }

        private static void CreateOrUpdateShaderAssetMat(string path, string shaderName)
        {
            Shader s = Shader.Find(shaderName);
            if (s == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(s);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != s)
            {
                mat.shader = s;
            }
            EditorUtility.SetDirty(mat);
        }

        private static void CreateOrUpdateCustomMat(string path, string shaderName, Color baseCol, float fresnel, float nearFade, float noiseScale, float scroll)
        {
            Shader s = Shader.Find(shaderName);
            if (s == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(s);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != s)
            {
                mat.shader = s;
            }
            mat.SetColor("_BaseColor", baseCol);
            mat.SetFloat("_FresnelPower", fresnel);
            mat.SetFloat("_NearFade", nearFade);
            mat.SetFloat("_NoiseScale", noiseScale);
            mat.SetFloat("_ScrollSpeed", scroll);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
        }

        private static Material CreateOrUpdateLitMatInFolder(
            string folder,
            string name,
            Color baseColor,
            float metallic,
            float smoothness,
            Color? emission = null,
            string texKey = null,
            Vector2? tiling = null,
            float bumpScale = 0.75f)
        {
            string path = $"{folder}/{name}.mat";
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
            return mat;
        }

        private static void SyncExternalModelsAndMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            UpgradeExternalPackMaterialsToURP(urpLit);

            // 0) Fix external NormalMap importer flags first so _BumpMap assignments render crisp normals
            var extTextures = new System.Collections.Generic.List<(string lower, Texture2D tex, bool isNormal, bool isMetallic, bool isRough, bool isAo, bool isAlbedo)>();
            string[] extTexGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Models/External" });
            for (int i = 0; i < extTexGuids.Length; i++)
            {
                string tp = AssetDatabase.GUIDToAssetPath(extTexGuids[i]);
                if (IsDedicatedFpsPackPath(tp)) continue;
                string tl = Path.GetFileNameWithoutExtension(tp).ToLowerInvariant();
                bool isNrm = tl.Contains("normal") || tl.Contains("_nrm") || tl.Contains("norm") || tl.EndsWith("_n");
                bool isMet = tl.Contains("metal") || tl.EndsWith("_m");
                bool isRgh = tl.Contains("rough") || tl.EndsWith("_r");
                bool isAo = tl.Contains("ambient") || tl.Contains("occlusion") || tl.EndsWith("_ao");
                bool isAux = tl.Contains("spec") || tl.Contains("gloss") || tl.Contains("height") || tl.Contains("bump") || tl.Contains("opacity") || tl.Contains("alpha") || tl.Contains("emiss") || tl.Contains("mask");
                bool isAlb = !isNrm && !isMet && !isRgh && !isAo && !isAux &&
                             (tl.Contains("basecolor") || tl.Contains("albedo") || tl.Contains("diffuse") || tl.Contains("_bc") || tl.Contains("_d") || tl.Contains("color") || tl.Contains("col"));

                if (isNrm)
                {
                    var ti = AssetImporter.GetAtPath(tp) as TextureImporter;
                    if (ti != null && ti.textureType != TextureImporterType.NormalMap)
                    {
                        ti.textureType = TextureImporterType.NormalMap;
                        ti.SaveAndReimport();
                    }
                }

                var loaded = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                if (loaded != null)
                    extTextures.Add((tl, loaded, isNrm, isMet, isRgh, isAo, isAlb));
            }

            Texture2D fallbackAlbedo = null, fallbackNormal = null;
            for (int i = 0; i < extTextures.Count; i++)
            {
                if (fallbackNormal == null && extTextures[i].isNormal) fallbackNormal = extTextures[i].tex;
                else if (fallbackAlbedo == null && extTextures[i].isAlbedo) fallbackAlbedo = extTextures[i].tex;
            }
            if (fallbackAlbedo == null)
            {
                for (int i = 0; i < extTextures.Count; i++)
                {
                    if (!extTextures[i].isNormal && !extTextures[i].isMetallic && !extTextures[i].isRough && !extTextures[i].isAo &&
                        !extTextures[i].lower.Contains("spec") && !extTextures[i].lower.Contains("height") && !extTextures[i].lower.Contains("bump") && !extTextures[i].lower.Contains("alpha"))
                    {
                        fallbackAlbedo = extTextures[i].tex;
                        break;
                    }
                }
            }
            if (fallbackAlbedo == null)
                fallbackAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TacticalTexFolder}/Tex_Fabric_Albedo.png");
            if (fallbackNormal == null)
                fallbackNormal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TacticalTexFolder}/Tex_Fabric_Normal.png");

            // 1) Preserve 100% original polygons (MeshCompression = Off), set Humanoid rig, and extract/remap URP materials for characters
            string[] allModels = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Models/External" });
            for (int i = 0; i < allModels.Length; i++)
            {
                string mPath = AssetDatabase.GUIDToAssetPath(allModels[i]);
                if (IsDedicatedFpsPackPath(mPath)) continue;
                var mi = AssetImporter.GetAtPath(mPath) as ModelImporter;
                if (mi == null) continue;

                bool dirty = false;
                if (mi.meshCompression != ModelImporterMeshCompression.Off)
                {
                    mi.meshCompression = ModelImporterMeshCompression.Off;
                    dirty = true;
                }

                if (IsCharacterModelName(mPath))
                {
                    if (mi.animationType != ModelImporterAnimationType.Human)
                    {
                        mi.animationType = ModelImporterAnimationType.Human;
                        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                        dirty = true;
                    }
                    if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
                    {
                        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                        dirty = true;
                    }
                }

                if (dirty) mi.SaveAndReimport();

                if (IsCharacterModelName(mPath))
                    ExtractRemapAndBakeCharacter(mPath, mi, urpLit, extTextures, fallbackAlbedo, fallbackNormal);
            }

            // 2) Upgrade any standalone imported legacy Standard materials under Assets/Models/External to URP/Lit
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Models/External" });
            for (int i = 0; i < matGuids.Length; i++)
            {
                string mPath = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                if (IsDedicatedFpsPackPath(mPath)) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(mPath);
                if (mat == null) continue;

                bool changed = UpgradeMaterialToURPLit(mat, urpLit, fallbackAlbedo, fallbackNormal, mPath.ToLowerInvariant().Contains("operator"));
                if (changed) EditorUtility.SetDirty(mat);
            }

            // 3) Auto-bind external weapon FBX/OBJ files into Resources/Models/External/Weapon_<id>.prefab
            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Models/External" });
            if (modelGuids.Length > 0)
            {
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
                        if (IsDedicatedFpsPackPath(mPath)) continue;
                        string nameLower = Path.GetFileNameWithoutExtension(mPath).ToLowerInvariant();
                        bool matched = false;
                        for (int k = 0; k < b.keys.Length; k++)
                        {
                            if (nameLower.Contains(b.keys[k])) { matched = true; break; }
                        }
                        if (!matched) continue;

                        WeaponConfig matchedCfg = AssetDatabase.LoadAssetAtPath<WeaponConfig>($"{WeaponsFolder}/{GetWeaponAssetFile(b.id)}.asset");
                        if (SaveAlignedWeaponExternalPrefab(mPath, prefabPath, b.id, matchedCfg))
                            break;
                    }
                }
            }

            BindExternalPackAssets();
        }

        private static bool IsDedicatedFpsPackPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return false;
            string low = assetPath.Replace('\\', '/').ToLowerInvariant();
            return low.Contains("/fpshands/") || low.Contains("/fpsanims/") || low.Contains("/fpsrifle/") || low.Contains("/maps/");
        }

        private static bool SaveAlignedWeaponExternalPrefab(string sourcePath, string outPrefabPath, string weaponId, WeaponConfig matchedCfg)
        {
            var modelObj = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (modelObj == null) return false;

            var temp = (GameObject)PrefabUtility.InstantiatePrefab(modelObj);
            if (temp == null) return false;
            if (PrefabUtility.IsPartOfPrefabInstance(temp))
                PrefabUtility.UnpackPrefabInstance(temp, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            foreach (var col in temp.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);
            foreach (Transform t in temp.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                if (t == temp.transform) continue;
                string tn = t.name.ToLowerInvariant();
                if (tn.Contains("cal_") || tn.Contains("7_62") || tn.Contains("762") ||
                    tn.Contains("bullet") || tn.Contains("cartridge") || tn.Contains("casing") ||
                    tn.Contains("ammo") || tn.Contains("projectile"))
                {
                    Object.DestroyImmediate(t.gameObject);
                }
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var fallbackMat = AssetDatabase.LoadAssetAtPath<Material>($"{TacticalMatsFolder}/Tac_SteelDark.mat");
            foreach (var r in temp.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null || mats[m].shader == null || mats[m].shader.name == "Hidden/InternalErrorShader" ||
                        (urpLit != null && mats[m].shader != urpLit && !mats[m].shader.name.StartsWith("Universal Render Pipeline")))
                    {
                        if (fallbackMat != null) mats[m] = fallbackMat;
                    }
                }
                r.sharedMaterials = mats;
            }

            var rootWrapper = new GameObject($"Weapon_{weaponId}_Root");
            var alignedPivot = new GameObject("AlignedPivot");
            alignedPivot.transform.SetParent(rootWrapper.transform, false);
            temp.transform.SetParent(alignedPivot.transform, false);
            AlignWeaponPivotGeometry(rootWrapper, alignedPivot, matchedCfg);

            PrefabUtility.SaveAsPrefabAsset(rootWrapper, outPrefabPath);
            Object.DestroyImmediate(rootWrapper);
            return true;
        }

        private static void BindExternalPackAssets()
        {
            if (!Directory.Exists("Assets/ExternalPacks")) return;

            // Preserve 100% polygons on hero weapon/grenade FBXs
            foreach (string folder in new[] { "Assets/ExternalPacks/FA_Weapons", "Assets/ExternalPacks/ChamferZone_AKM", "Assets/ExternalPacks/ChamferZone_Grenade" })
            {
                if (!Directory.Exists(folder)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
                {
                    string mp = AssetDatabase.GUIDToAssetPath(guid);
                    var mi = AssetImporter.GetAtPath(mp) as ModelImporter;
                    if (mi != null && mi.meshCompression != ModelImporterMeshCompression.Off)
                    {
                        mi.meshCompression = ModelImporterMeshCompression.Off;
                        mi.SaveAndReimport();
                    }
                }
            }

            // Wire FA M9T (Black) -> KESTREL-9, ChamferZone WPN_AKM -> M47-CARBINE
            const string m9tPath = "Assets/ExternalPacks/FA_Weapons/GILD/FA FPS Weapons - Free/FA M9T/Prefabs/URP/FA M9T (Black).prefab";
            if (File.Exists(m9tPath))
            {
                var cfg = AssetDatabase.LoadAssetAtPath<WeaponConfig>($"{WeaponsFolder}/Kestrel-9.asset");
                if (SaveAlignedWeaponExternalPrefab(m9tPath, "Assets/Resources/Models/External/Weapon_kestrel9.prefab", "kestrel9", cfg))
                    Debug.Log("[TacticalAssetGenerator] Bound FA M9T (Black) to Weapon_kestrel9");
            }

            const string akmPath = "Assets/ExternalPacks/ChamferZone_AKM/Weapons_ChamferZone/AKM/WPN_AKM.FBX";
            if (File.Exists(akmPath))
            {
                var cfg = AssetDatabase.LoadAssetAtPath<WeaponConfig>($"{WeaponsFolder}/M47-Carbine.asset");
                if (SaveAlignedWeaponExternalPrefab(akmPath, "Assets/Resources/Models/External/Weapon_m47carbine.prefab", "m47carbine", cfg))
                    Debug.Log("[TacticalAssetGenerator] Bound ChamferZone WPN_AKM to Weapon_m47carbine");
            }

            const string grenadePath = "Assets/ExternalPacks/ChamferZone_Grenade/Weapons_ChamferZone/Grenade/WPN_MK2Grenade.FBX";
            if (File.Exists(grenadePath))
            {
                var gObj = AssetDatabase.LoadAssetAtPath<GameObject>(grenadePath);
                if (gObj != null)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(gObj);
                    if (PrefabUtility.IsPartOfPrefabInstance(inst))
                        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    var rends = inst.GetComponentsInChildren<Renderer>(true);
                    if (rends != null && rends.Length > 0)
                    {
                        Bounds gb = rends[0].bounds;
                        for (int k = 1; k < rends.Length; k++) gb.Encapsulate(rends[k].bounds);
                        if (gb.size.y > 0.005f)
                        {
                            float gScale = Mathf.Clamp(0.11f / gb.size.y, 0.001f, 50f);
                            inst.transform.localScale *= gScale;
                        }
                    }
                    PrefabUtility.SaveAsPrefabAsset(inst, "Assets/Resources/Models/External/Prop_MK2Grenade.prefab");
                    Object.DestroyImmediate(inst);
                }
            }

            const string sparksSrc = "Assets/ExternalPacks/Unity_ParticlePack/UnityTechnologies/ParticlePack/EffectExamples/Legacy Particles/Prefabs/SparksEffect.prefab";
            if (File.Exists(sparksSrc))
            {
                var spObj = AssetDatabase.LoadAssetAtPath<GameObject>(sparksSrc);
                if (spObj != null)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(spObj);
                    if (PrefabUtility.IsPartOfPrefabInstance(inst))
                        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
                        GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                    PrefabUtility.SaveAsPrefabAsset(inst, "Assets/Resources/VFX/SparksEffect.prefab");
                    Object.DestroyImmediate(inst);
                }
            }
        }

        private static bool IsValidStandardTexturePath(string tp)
        {
            if (string.IsNullOrEmpty(tp)) return true;
            string low = tp.ToLowerInvariant();
            return !low.EndsWith(".dds.asset") && !low.EndsWith(".dds");
        }

        private static Texture2D FindFolderTextureFallback(string matAssetPath, string matName, bool wantNormal)
        {
            string dir = Path.GetDirectoryName(matAssetPath);
            if (string.IsNullOrEmpty(dir)) return null;
            dir = dir.Replace('\\', '/');

            var searchFolders = new System.Collections.Generic.List<string>(3);
            if (Directory.Exists(dir)) searchFolders.Add(dir);
            string parent = Path.GetDirectoryName(dir)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
            {
                searchFolders.Add(parent);
                string texSub = parent + "/Textures";
                if (Directory.Exists(texSub)) searchFolders.Add(texSub);
            }
            if (searchFolders.Count == 0) return null;

            string[] guids = AssetDatabase.FindAssets("t:Texture2D", searchFolders.ToArray());

            string mn = matName.ToLowerInvariant();
            bool wantFoliage = mn.Contains("branch") || mn.Contains("needle") || mn.Contains("leaf") ||
                               mn.Contains("frond") || mn.Contains("canopy") || mn.Contains("crown") ||
                               mn.Contains("fern") || mn.Contains("grass") || mn.Contains("bush");
            bool wantBark = mn.Contains("trunk") || mn.Contains("bark") || mn.Contains("wood") || mn.Contains("stump");

            Texture2D best = null;
            int bestScore = -1;

            foreach (string g in guids)
            {
                string tp = AssetDatabase.GUIDToAssetPath(g);
                if (!IsValidStandardTexturePath(tp)) continue;

                string tl = Path.GetFileNameWithoutExtension(tp).ToLowerInvariant();
                bool isNorm = tl.Contains("normal") || tl.Contains("_nrm") || tl.EndsWith("_n");
                bool isMask = tl.Contains("maskmap") || tl.Contains("thickness") || tl.Contains("flutter") ||
                              tl.Contains("height") || tl.Contains("peel") || tl.Contains("ao") ||
                              tl.Contains("rough") || tl.Contains("gloss") || tl.Contains("spec") ||
                              tl.Contains("cavity") || tl.Contains("curv") || tl.Contains("fuzz") ||
                              tl.Contains("detail") || tl.Contains("metal");
                if (wantNormal && !isNorm) continue;
                if (!wantNormal && (isNorm || isMask)) continue;

                bool texIsBark = tl.Contains("trunk") || tl.Contains("bark") || tl.Contains("stump");
                bool texIsFoliage = tl.Contains("branch") || tl.Contains("leaf") || tl.Contains("needle") ||
                                    tl.Contains("fern") || tl.Contains("grass") || tl.Contains("bush");
                if (wantFoliage && texIsBark && !texIsFoliage) continue;
                if (wantBark && texIsFoliage && !texIsBark) continue;

                int score = 0;
                if (!wantNormal && (tl.Contains("albedo") || tl.Contains("diffuse") || tl.Contains("basecolor") ||
                                    tl.Contains("color") || tl.Contains("opacity") ||
                                    tl.EndsWith("_a") || tl.EndsWith("_d") || tl.EndsWith("_bc"))) score += 15;
                if (mn.Contains("billboard") && tl.Contains("billboard")) score += 40;
                else if (!mn.Contains("billboard") && tl.Contains("billboard")) score -= 25;
                if (wantFoliage && texIsFoliage) score += 35;
                if (wantBark && texIsBark) score += 35;
                if (mn.Contains("dead") && tl.Contains("dead")) score += 10;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                }
            }
            return best;
        }

        private static bool IsValidStandardTexture(Texture tex)
        {
            if (tex == null) return false;
            return IsValidStandardTexturePath(AssetDatabase.GetAssetPath(tex));
        }

        private static bool IsBotdFoliageMaterial(string lowerPath, string lowerMatName)
        {
            return lowerPath.Contains("bush") || lowerPath.Contains("leaf") || lowerPath.Contains("leaves") ||
                   lowerPath.Contains("fern") || lowerPath.Contains("grass") || lowerPath.Contains("shrub") ||
                   lowerPath.Contains("clover") || lowerPath.Contains("plant") || lowerPath.Contains("perennial") ||
                   lowerPath.Contains("foliage") || lowerPath.Contains("scatter") || lowerPath.Contains("twig") ||
                   lowerPath.Contains("backdrop") ||
                   lowerMatName.Contains("branch") || lowerMatName.Contains("needle") || lowerMatName.Contains("billboard") ||
                   lowerMatName.Contains("leaf") || lowerMatName.Contains("fern") || lowerMatName.Contains("grass") ||
                   lowerMatName.Contains("bush") || lowerMatName.Contains("shrub") || lowerMatName.Contains("canopy") ||
                   lowerMatName.Contains("frond") || lowerMatName.Contains("crown") || lowerMatName.Contains("clump");
        }

        private static void UpgradeExternalPackMaterialsToURP(Shader urpLit)
        {
            if (!Directory.Exists("Assets/ExternalPacks")) return;
            Shader urpSimpleLit = Shader.Find("Universal Render Pipeline/Simple Lit") ?? urpLit;
            Shader urpParticles = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/ExternalPacks" });
            int upgraded = 0;

            for (int i = 0; i < matGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                string lower = path.ToLowerInvariant();
                string matLower = mat.name.ToLowerInvariant();
                bool isParticle = lower.Contains("unity_particlepack") && urpParticles != null;
                bool isNaturePack = lower.Contains("bookofthedead") || lower.Contains("flooded_grounds");
                bool isFoliage = isNaturePack && IsBotdFoliageMaterial(lower, matLower);
                bool isRockOrCliff = isNaturePack && !isFoliage && (lower.Contains("rock") || lower.Contains("cliff") ||
                                     lower.Contains("cave") || lower.Contains("stone") || lower.Contains("granite") ||
                                     lower.Contains("sandstone") || matLower.Contains("rock") || matLower.Contains("cliff") || matLower.Contains("stone"));
                bool isWoodOrBark = isNaturePack && !isFoliage && !isRockOrCliff && (lower.Contains("bark") || lower.Contains("trunk") ||
                                    lower.Contains("wood") || lower.Contains("log") || lower.Contains("stump") ||
                                    lower.Contains("branch") || lower.Contains("root") || lower.Contains("hive"));
                Shader targetShader = isParticle ? urpParticles : (isFoliage ? urpSimpleLit : urpLit);
                bool alreadyUrp = mat.shader != null && mat.shader.name.StartsWith("Universal Render Pipeline");
                bool needsShaderSwap = mat.shader != targetShader;

                Texture texAlbedo = alreadyUrp && mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                Texture texNormal = alreadyUrp && mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                Texture texMetallic = alreadyUrp && mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
                Texture texOcclusion = alreadyUrp && mat.HasProperty("_OcclusionMap") ? mat.GetTexture("_OcclusionMap") : null;
                Vector2 albedoScale = Vector2.one;
                Color baseCol = Color.white;

                if (!alreadyUrp)
                {
                    var so = new SerializedObject(mat);
                    SerializedProperty texEnvs = so.FindProperty("m_SavedProperties.m_TexEnvs");
                    if (texEnvs != null && texEnvs.isArray)
                    {
                        for (int t = 0; t < texEnvs.arraySize; t++)
                        {
                            SerializedProperty entry = texEnvs.GetArrayElementAtIndex(t);
                            string propName = entry.FindPropertyRelative("first")?.stringValue ?? string.Empty;
                            SerializedProperty sec = entry.FindPropertyRelative("second");
                            Texture tex = sec?.FindPropertyRelative("m_Texture")?.objectReferenceValue as Texture;
                            if (tex == null) continue;

                            if (propName == "_BaseMap" || propName == "_BaseColorMap" || propName == "_MainTex")
                            {
                                if (texAlbedo == null || propName == "_BaseColorMap" || propName == "_BaseMap")
                                {
                                    texAlbedo = tex;
                                    SerializedProperty sc = sec.FindPropertyRelative("m_Scale");
                                    if (sc != null && sc.vector2Value.sqrMagnitude > 0.01f) albedoScale = sc.vector2Value;
                                }
                            }
                            else if (propName == "_BumpMap" || propName == "_NormalMap")
                            {
                                if (texNormal == null || propName == "_NormalMap") texNormal = tex;
                            }
                            else if (propName == "_MetallicGlossMap" || propName == "_MaskMap")
                            {
                                if (!isNaturePack && (texMetallic == null || propName == "_MetallicGlossMap")) texMetallic = tex;
                            }
                            else if (propName == "_OcclusionMap")
                            {
                                texOcclusion = tex;
                            }
                        }
                    }

                    SerializedProperty colors = so.FindProperty("m_SavedProperties.m_Colors");
                    if (colors != null && colors.isArray)
                    {
                        for (int c = 0; c < colors.arraySize; c++)
                        {
                            SerializedProperty entry = colors.GetArrayElementAtIndex(c);
                            string propName = entry.FindPropertyRelative("first")?.stringValue ?? string.Empty;
                            if (propName == "_BaseColor" || propName == "_Color" || propName == "_TintColor")
                            {
                                Color col = entry.FindPropertyRelative("second").colorValue;
                                if (col.maxColorComponent > 0.01f) baseCol = col;
                            }
                        }
                    }

                    mat.shader = targetShader;
                }
                else if (needsShaderSwap)
                {
                    mat.shader = targetShader;
                }

                // Reject PC-only DX11 .srgb.dds.asset blobs so FindFolderTextureFallback always binds real RGBA PNGs
                if (!IsValidStandardTexture(texAlbedo)) texAlbedo = null;
                if (!IsValidStandardTexture(texNormal)) texNormal = null;
                if (!IsValidStandardTexture(texOcclusion)) texOcclusion = null;

                // Fallback when HDRP .srgb.dds.asset failed or was white: match PNG in folder / parent / Textures/
                if (texAlbedo == null && !isParticle)
                    texAlbedo = FindFolderTextureFallback(path, mat.name, wantNormal: false);
                if (texAlbedo == null && !isParticle && isFoliage)
                    texAlbedo = FindFolderTextureFallback("Assets/ExternalPacks/BookOfTheDead/Art/Environment/Vegetation/Trees/Pines/Pine_006/Materials/Pine_006.mat", "branch_needles", wantNormal: false);
                if (texNormal == null && !isParticle && isNaturePack)
                    texNormal = FindFolderTextureFallback(path, mat.name, wantNormal: true);

                if (texAlbedo != null)
                {
                    mat.SetTexture("_BaseMap", texAlbedo);
                    if (!alreadyUrp) mat.SetTextureScale("_BaseMap", albedoScale);
                }

                if (!isParticle)
                {
                    Color safeNatureCol;
                    if (isFoliage)
                        safeNatureCol = texAlbedo == null ? new Color(0.20f, 0.28f, 0.15f, 1f) : new Color(0.76f, 0.78f, 0.72f, 1f);
                    else if (isRockOrCliff)
                        safeNatureCol = texAlbedo == null ? new Color(0.32f, 0.31f, 0.28f, 1f) : new Color(0.68f, 0.66f, 0.62f, 1f);
                    else if (isWoodOrBark)
                        safeNatureCol = texAlbedo == null ? new Color(0.26f, 0.20f, 0.15f, 1f) : new Color(0.78f, 0.74f, 0.68f, 1f);
                    else
                        safeNatureCol = texAlbedo == null ? new Color(0.34f, 0.34f, 0.32f, 1f) : new Color(0.80f, 0.80f, 0.78f, 1f);

                    mat.SetColor("_BaseColor", isNaturePack ? safeNatureCol : (texAlbedo != null && baseCol.maxColorComponent < 0.05f ? Color.white : baseCol));

                    if (!isFoliage && texNormal != null)
                    {
                        mat.EnableKeyword("_NORMALMAP");
                        mat.SetTexture("_BumpMap", texNormal);
                        mat.SetFloat("_BumpScale", isRockOrCliff ? 0.85f : (isNaturePack ? 0.65f : 0.85f));
                    }
                    else if (isFoliage)
                    {
                        mat.DisableKeyword("_NORMALMAP");
                        mat.SetTexture("_BumpMap", null);
                    }
                    if (!isNaturePack && texMetallic != null)
                    {
                        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                        mat.SetTexture("_MetallicGlossMap", texMetallic);
                    }
                    else if (isNaturePack)
                    {
                        mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                        mat.SetTexture("_MetallicGlossMap", null);
                        mat.SetTexture("_OcclusionMap", null);
                        mat.SetFloat("_OcclusionStrength", 0.35f);
                        mat.SetFloat("_Metallic", 0f);
                        mat.SetFloat("_Smoothness", isFoliage ? 0.04f : 0.10f);
                        mat.SetFloat("_SpecularHighlights", 0f);
                        mat.SetFloat("_EnvironmentReflections", 0f);
                        mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                        mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                        mat.DisableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", Color.black);
                    }
                    if (!isNaturePack && texOcclusion != null)
                    {
                        mat.SetTexture("_OcclusionMap", texOcclusion);
                    }

                    if (isFoliage)
                    {
                        mat.SetFloat("_Surface", 0f);
                        mat.SetFloat("_AlphaClip", 1f);
                        mat.SetFloat("_Cutoff", 0.34f);
                        mat.SetFloat("_Cull", 0f);
                        mat.SetOverrideTag("RenderType", "TransparentCutout");
                        mat.EnableKeyword("_ALPHATEST_ON");
                        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                    }
                    else if (isNaturePack && (lower.Contains("cliff") || lower.Contains("cave") || lower.Contains("hive")))
                    {
                        mat.SetFloat("_Cull", 0f);
                    }
                    else if (isNaturePack)
                    {
                        mat.SetFloat("_Cull", 2f);
                    }
                    mat.enableInstancing = true;
                }

                EditorUtility.SetDirty(mat);
                upgraded++;
            }

            if (upgraded > 0)
                Debug.Log($"[TacticalAssetGenerator] Upgraded/verified {upgraded} ExternalPacks material(s) to URP.");
        }

        private static void ExtractRemapAndBakeCharacter(
            string mPath,
            ModelImporter mi,
            Shader urpLit,
            System.Collections.Generic.List<(string lower, Texture2D tex, bool isNormal, bool isMetallic, bool isRough, bool isAo, bool isAlbedo)> extTextures,
            Texture2D fallbackAlbedo,
            Texture2D fallbackNormal)
        {
            var modelObj = AssetDatabase.LoadAssetAtPath<GameObject>(mPath);
            if (modelObj == null) return;

            const string charMatFolder = "Assets/Resources/Characters/Materials";
            EnsureFolder("Assets/Resources/Characters", "Materials");

            var slotMap = new System.Collections.Generic.Dictionary<string, Material>();
            foreach (var r in modelObj.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material srcMat = mats[m];
                    if (srcMat == null || string.IsNullOrEmpty(srcMat.name)) continue;
                    if (slotMap.ContainsKey(srcMat.name)) continue;

                    string safeName = SanitizeAssetName(srcMat.name);
                    string matPath = $"{charMatFolder}/SWAT_{safeName}.mat";
                    var dstMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (dstMat == null)
                    {
                        dstMat = new Material(urpLit);
                        AssetDatabase.CreateAsset(dstMat, matPath);
                    }
                    else if (dstMat.shader != urpLit)
                    {
                        dstMat.shader = urpLit;
                    }

                    Texture existingAlb = srcMat.HasProperty("_BaseMap") ? srcMat.GetTexture("_BaseMap")
                        : (srcMat.HasProperty("_MainTex") ? srcMat.GetTexture("_MainTex") : null);
                    Texture existingNrm = srcMat.HasProperty("_BumpMap") ? srcMat.GetTexture("_BumpMap") : null;

                    Texture2D matchedAlb = MatchExternalTexture(srcMat.name, extTextures, wantNormal: false, wantMetallic: false) ?? (existingAlb as Texture2D) ?? fallbackAlbedo;
                    Texture2D matchedNrm = MatchExternalTexture(srcMat.name, extTextures, wantNormal: true, wantMetallic: false) ?? (existingNrm as Texture2D) ?? fallbackNormal;
                    Texture2D matchedMet = MatchExternalTexture(srcMat.name, extTextures, wantNormal: false, wantMetallic: true);

                    string nl = srcMat.name.ToLowerInvariant();
                    bool isGlass = nl.Contains("glass") || nl.Contains("lens") || nl.Contains("visor") || nl.Contains("goggle");

                    if (matchedAlb != null)
                    {
                        dstMat.SetTexture("_BaseMap", matchedAlb);
                        dstMat.SetColor("_BaseColor", isGlass ? new Color(0.28f, 0.56f, 0.78f, 1f) : Color.white);
                    }
                    else
                    {
                        dstMat.SetColor("_BaseColor", isGlass ? new Color(0.24f, 0.46f, 0.66f, 1f) : new Color(0.32f, 0.35f, 0.38f, 1f));
                    }

                    if (matchedNrm != null)
                    {
                        dstMat.EnableKeyword("_NORMALMAP");
                        dstMat.SetTexture("_BumpMap", matchedNrm);
                        dstMat.SetFloat("_BumpScale", 0.85f);
                    }

                    if (isGlass)
                    {
                        dstMat.DisableKeyword("_METALLICSPECGLOSSMAP");
                        dstMat.SetTexture("_MetallicGlossMap", null);
                        dstMat.SetFloat("_Metallic", 0.35f);
                        dstMat.SetFloat("_Smoothness", 0.85f);
                    }
                    else if (matchedMet != null)
                    {
                        dstMat.EnableKeyword("_METALLICSPECGLOSSMAP");
                        dstMat.SetTexture("_MetallicGlossMap", matchedMet);
                        dstMat.SetFloat("_Metallic", 0.06f);
                        dstMat.SetFloat("_Smoothness", 0.24f);
                    }
                    else
                    {
                        dstMat.DisableKeyword("_METALLICSPECGLOSSMAP");
                        dstMat.SetTexture("_MetallicGlossMap", null);
                        dstMat.SetFloat("_Metallic", 0.04f);
                        dstMat.SetFloat("_Smoothness", 0.22f);
                    }

                    dstMat.enableInstancing = true;
                    EditorUtility.SetDirty(dstMat);
                    slotMap[srcMat.name] = dstMat;
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), srcMat.name), dstMat);
                }
            }

            if (slotMap.Count > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.WriteImportSettingsIfDirty(mPath);
                mi.SaveAndReimport();
            }

            BakeSanitizedCharacterPrefab(mPath, slotMap, urpLit);
        }

        private static void BakeSanitizedCharacterPrefab(
            string mPath,
            System.Collections.Generic.Dictionary<string, Material> slotMap,
            Shader urpLit)
        {
            const string outPrefab = "Assets/Resources/Characters/Operator_Rig.prefab";
            const string meshesFolder = "Assets/Resources/Characters/Meshes";
            EnsureFolder("Assets/Resources/Characters", "Meshes");

            var modelObj = AssetDatabase.LoadAssetAtPath<GameObject>(mPath);
            if (modelObj == null) return;

            Avatar sourceAvatar = null;
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(mPath))
            {
                if (sub is Avatar av && av.isValid && av.isHuman)
                {
                    sourceAvatar = av;
                    break;
                }
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelObj);
            if (inst == null) return;
            if (PrefabUtility.IsPartOfPrefabInstance(inst))
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(c);

            var anim = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
            if (sourceAvatar != null) anim.avatar = sourceAvatar;
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Character/GTA_Character.controller");
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;

            // Step A: Scale from actual Humanoid skeleton bones (Head to Foot = 1.50m) so external studio cubes never bias human scale
            Transform headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            Transform hipsBone = anim.GetBoneTransform(HumanBodyBones.Hips);
            Transform lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            if (headBone != null && (lFoot != null || rFoot != null))
            {
                Vector3 footPos = (lFoot != null && rFoot != null)
                    ? (lFoot.position + rFoot.position) * 0.5f
                    : (lFoot != null ? lFoot.position : rFoot.position);
                float skelSpan = Mathf.Abs(headBone.position.y - footPos.y);
                if (skelSpan < 0.01f) skelSpan = Vector3.Distance(headBone.position, footPos);
                if (skelSpan > 0.001f)
                {
                    float scale = Mathf.Clamp(1.50f / skelSpan, 0.0005f, 500f);
                    inst.transform.localScale *= scale;
                }
            }
            else if (TryComputeCharacterBounds(inst, preferSkinned: true, out Bounds preBounds) && preBounds.size.y > 0.005f)
            {
                float scale = Mathf.Clamp(1.78f / preBounds.size.y, 0.0005f, 500f);
                inst.transform.localScale *= scale;
            }

            float anchorX = hipsBone != null ? hipsBone.position.x : inst.transform.position.x;
            float anchorZ = hipsBone != null ? hipsBone.position.z : inst.transform.position.z;
            float footY = (lFoot != null && rFoot != null)
                ? Mathf.Min(lFoot.position.y, rFoot.position.y) - 0.08f
                : ((lFoot != null ? lFoot.position.y : (rFoot != null ? rFoot.position.y : inst.transform.position.y)) - 0.08f);

            // Step B1: Destroy junk-named, flat backdrop, and low-poly primitive box renderers before cleaning high-poly meshes
            int strippedRenderers = 0;
            int strippedTris = 0;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Mesh m = GetRendererMesh(r);
                string combo = (r.name + " " + (m != null ? m.name : string.Empty)).ToLowerInvariant();
                if (r.sharedMaterials != null)
                {
                    for (int i = 0; i < r.sharedMaterials.Length; i++)
                    {
                        if (r.sharedMaterials[i] != null)
                            combo += " " + r.sharedMaterials[i].name.ToLowerInvariant();
                    }
                }

                Bounds rb = ComputeWorldMeshBounds(r);
                float maxDim = Mathf.Max(rb.size.x, Mathf.Max(rb.size.y, rb.size.z));
                bool junkName = IsJunkMeshName(combo);
                bool isFlatBackdrop = rb.size.y < 0.05f * Mathf.Max(rb.size.x, rb.size.z) && Mathf.Max(rb.size.x, rb.size.z) > 0.45f;
                bool isLowPolyBox = m != null && m.vertexCount <= 96 && maxDim > 0.28f;

                if (junkName || isFlatBackdrop || isLowPolyBox || rb.size.sqrMagnitude < 1e-8f)
                {
                    strippedRenderers++;
                    Debug.Log($"[TacticalAssetGenerator] Stripped pre-clean renderer '{r.name}' (verts={(m != null ? m.vertexCount : 0)}, size={rb.size}, junk={junkName}, lowPolyBox={isLowPolyBox})");
                    if (r.gameObject != inst) Object.DestroyImmediate(r.gameObject);
                    else Object.DestroyImmediate(r);
                }
            }

            // Step B2: Clean welded cube submeshes & giant outlier triangles inside surviving high-poly meshes
            int cleanMeshIdx = 0;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                int removed = CleanOutlierGeometryOnRenderer(r, anchorX, anchorZ, footY, meshesFolder, ref cleanMeshIdx, out bool emptied);
                strippedTris += removed;
                if (emptied)
                {
                    strippedRenderers++;
                    if (r.gameObject != inst) Object.DestroyImmediate(r.gameObject);
                    else Object.DestroyImmediate(r);
                }
            }

            // Step B3: Destroy any remaining renderer that is still oversized or detached outside human bounds
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Bounds rb = ComputeWorldMeshBounds(r);
                bool isOversized = rb.size.x > 2.15f || rb.size.y > 2.45f || rb.size.z > 1.90f || rb.size.sqrMagnitude < 1e-8f;
                bool isOutlierPos = hipsBone != null && (Mathf.Abs(rb.center.x - anchorX) > 1.20f || Mathf.Abs(rb.center.z - anchorZ) > 1.20f || rb.min.y < footY - 0.35f || rb.max.y > footY + 2.40f);
                if (isOversized || isOutlierPos)
                {
                    strippedRenderers++;
                    Debug.Log($"[TacticalAssetGenerator] Stripped post-clean outlier '{r.name}' (size={rb.size}, oversized={isOversized}, outlierPos={isOutlierPos})");
                    if (r.gameObject != inst) Object.DestroyImmediate(r.gameObject);
                    else Object.DestroyImmediate(r);
                }
            }

            // Step D: Ground feet to y=0 inside local space and assign verified URP materials
            if (TryComputeCharacterBounds(inst, preferSkinned: false, out Bounds finalBounds) && finalBounds.size.y > 0.35f)
            {
                if (headBone == null)
                {
                    float refine = Mathf.Clamp(1.78f / finalBounds.size.y, 0.5f, 2.0f);
                    inst.transform.localScale *= refine;
                    TryComputeCharacterBounds(inst, preferSkinned: false, out finalBounds);
                }

                float invScaleY = inst.transform.localScale.y > 1e-5f ? 1f / inst.transform.localScale.y : 1f;
                float yShift = -finalBounds.min.y * invScaleY;
                if (Mathf.Abs(yShift) > 0.002f)
                {
                    for (int c = 0; c < inst.transform.childCount; c++)
                    {
                        Transform child = inst.transform.GetChild(c);
                        child.localPosition += new Vector3(0f, yShift, 0f);
                    }
                }
            }

            Material fallbackCharMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Tac_WeaponBase.mat");
            int keptRenderers = 0;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Mesh m = GetRendererMesh(r);
                if (m == null || m.vertexCount == 0)
                {
                    if (r.gameObject != inst) Object.DestroyImmediate(r.gameObject);
                    else Object.DestroyImmediate(r);
                    continue;
                }
                if (r is SkinnedMeshRenderer smr)
                    smr.updateWhenOffscreen = false;

                keptRenderers++;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && slotMap.TryGetValue(mats[i].name, out Material mapped))
                        mats[i] = mapped;
                    else if (mats[i] == null || mats[i].shader == null || mats[i].shader != urpLit)
                        mats[i] = fallbackCharMat;
                }
                r.sharedMaterials = mats;
            }

            const string fpsPrefab = "Assets/Resources/Characters/Operator_FPS_Rig.prefab";
            bool validBounds = TryComputeCharacterBounds(inst, preferSkinned: false, out Bounds verifyB) &&
                               verifyB.size.x <= 2.15f && verifyB.size.z <= 1.95f && verifyB.size.y >= 0.9f && verifyB.size.y <= 2.40f;
            if (keptRenderers > 0 && validBounds)
            {
                GameObject savedRig = PrefabUtility.SaveAsPrefabAsset(inst, outPrefab);
                Debug.Log($"[TacticalAssetGenerator] Baked {outPrefab} from {mPath}: kept={keptRenderers}, strippedRenderers={strippedRenderers}, strippedTris={strippedTris}, size={verifyB.size}");
                BakeFPSVisibleCharacterPrefab(savedRig, sourceAvatar, meshesFolder, fpsPrefab);
            }
            else
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(outPrefab) != null)
                    AssetDatabase.DeleteAsset(outPrefab);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(fpsPrefab) != null)
                    AssetDatabase.DeleteAsset(fpsPrefab);
                Debug.LogWarning($"[TacticalAssetGenerator] Skipped baking {mPath}: kept={keptRenderers}, validBounds={validBounds}, size={verifyB.size}");
            }
            Object.DestroyImmediate(inst);
        }

        private static void BakeFPSVisibleCharacterPrefab(GameObject sourceRigPrefab, Avatar sourceAvatar, string meshesFolder, string fpsOutPrefab)
        {
            if (sourceRigPrefab == null) return;
            var fpsInst = (GameObject)PrefabUtility.InstantiatePrefab(sourceRigPrefab);
            if (fpsInst == null) return;
            if (PrefabUtility.IsPartOfPrefabInstance(fpsInst))
                PrefabUtility.UnpackPrefabInstance(fpsInst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            var anim = fpsInst.GetComponent<Animator>() ?? fpsInst.AddComponent<Animator>();
            if (sourceAvatar != null) anim.avatar = sourceAvatar;

            Transform headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            Transform neckBone = anim.GetBoneTransform(HumanBodyBones.Neck);
            Transform hipsBone = anim.GetBoneTransform(HumanBodyBones.Hips);
            float waistY = hipsBone != null ? hipsBone.position.y + 0.08f : 0.98f;

            var upperBlockingBones = new System.Collections.Generic.HashSet<Transform>();
            AddHierarchyBones(headBone, upperBlockingBones);
            AddHierarchyBones(neckBone, upperBlockingBones);
            AddBoneSafe(anim, HumanBodyBones.UpperChest, upperBlockingBones);
            AddBoneSafe(anim, HumanBodyBones.Chest, upperBlockingBones);
            AddBoneSafe(anim, HumanBodyBones.LeftShoulder, upperBlockingBones);
            AddBoneSafe(anim, HumanBodyBones.RightShoulder, upperBlockingBones);

            var keepArmBones = new System.Collections.Generic.HashSet<Transform>();
            AddHierarchyBones(anim.GetBoneTransform(HumanBodyBones.LeftLowerArm), keepArmBones);
            AddHierarchyBones(anim.GetBoneTransform(HumanBodyBones.RightLowerArm), keepArmBones);
            AddHierarchyBones(anim.GetBoneTransform(HumanBodyBones.LeftHand), keepArmBones);
            AddHierarchyBones(anim.GetBoneTransform(HumanBodyBones.RightHand), keepArmBones);

            var keepLegBones = new System.Collections.Generic.HashSet<Transform>();
            AddHierarchyBones(anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg), keepLegBones);
            AddHierarchyBones(anim.GetBoneTransform(HumanBodyBones.RightUpperLeg), keepLegBones);
            AddHierarchyBones(anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg), keepLegBones);
            AddHierarchyBones(anim.GetBoneTransform(HumanBodyBones.RightLowerLeg), keepLegBones);
            AddHierarchyBones(anim.GetBoneTransform(HumanBodyBones.LeftFoot), keepLegBones);
            AddHierarchyBones(anim.GetBoneTransform(HumanBodyBones.RightFoot), keepLegBones);

            var existing = fpsInst.GetComponentsInChildren<Renderer>(true);
            int fpsMeshIdx = 0;
            int keptFpsRenderers = 0;

            for (int i = 0; i < existing.Length; i++)
            {
                Renderer r = existing[i];
                if (r == null) continue;
                string origName = r.name;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                r.name = origName + "_Shadow";

                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    Mesh src = smr.sharedMesh;
                    Vector3[] worldVerts = ComputeWorldVertices(r, src);
                    Transform[] bones = smr.bones;
                    BoneWeight[] bw = src.boneWeights;
                    if (worldVerts.Length != src.vertexCount || bones == null || bw == null || bw.Length != src.vertexCount)
                        continue;

                    var blockFlags = new bool[bones.Length];
                    var armFlags = new bool[bones.Length];
                    var legFlags = new bool[bones.Length];
                    for (int b = 0; b < bones.Length; b++)
                    {
                        Transform bt = bones[b];
                        if (bt == null) continue;
                        blockFlags[b] = upperBlockingBones.Contains(bt);
                        armFlags[b] = keepArmBones.Contains(bt);
                        legFlags[b] = keepLegBones.Contains(bt);
                    }

                    var keepVert = new bool[src.vertexCount];
                    for (int v = 0; v < src.vertexCount; v++)
                    {
                        BoneWeight w = bw[v];
                        float blockW = SumBoneFlagWeight(w, blockFlags);
                        float armW = SumBoneFlagWeight(w, armFlags);
                        float legW = SumBoneFlagWeight(w, legFlags);

                        bool farFromHead = headBone == null || Vector3.Distance(worldVerts[v], headBone.position) > 0.36f;
                        bool keepArm = armW >= 0.20f && blockW < 0.10f && farFromHead;
                        // Keep shins/boots below upper thigh/pelvis so crouched thighs & belt pouches never clip camera
                        bool keepLower = blockW < 0.10f && legW >= 0.45f && worldVerts[v].y <= waistY - 0.18f;
                        keepVert[v] = keepArm || keepLower;
                    }

                    var newSubTris = new System.Collections.Generic.List<int[]>();
                    int totalKeptTris = 0;
                    for (int s = 0; s < src.subMeshCount; s++)
                    {
                        int[] tris = src.GetTriangles(s);
                        var kept = new System.Collections.Generic.List<int>(tris.Length);
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                        {
                            int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                            if (keepVert[i0] && keepVert[i1] && keepVert[i2])
                            {
                                kept.Add(i0);
                                kept.Add(i1);
                                kept.Add(i2);
                                totalKeptTris++;
                            }
                        }
                        newSubTris.Add(kept.ToArray());
                    }

                    if (totalKeptTris == 0) continue;

                    Mesh fpsMesh = Object.Instantiate(src);
                    fpsMesh.name = $"FPS_{SanitizeAssetName(origName)}_{fpsMeshIdx++}";
                    for (int s = 0; s < newSubTris.Count; s++)
                        fpsMesh.SetTriangles(newSubTris[s], s, calculateBounds: s == newSubTris.Count - 1);
                    fpsMesh.RecalculateBounds();

                    string meshPath = $"{meshesFolder}/{fpsMesh.name}.asset";
                    if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null)
                        AssetDatabase.DeleteAsset(meshPath);
                    AssetDatabase.CreateAsset(fpsMesh, meshPath);

                    Transform parentTf = r.transform == fpsInst.transform ? fpsInst.transform : r.transform.parent;
                    var visGo = new GameObject(origName + "_FPSVisible");
                    visGo.transform.SetParent(parentTf, false);
                    if (r.transform != fpsInst.transform)
                    {
                        visGo.transform.localPosition = r.transform.localPosition;
                        visGo.transform.localRotation = r.transform.localRotation;
                        visGo.transform.localScale = r.transform.localScale;
                    }
                    var visSmr = visGo.AddComponent<SkinnedMeshRenderer>();
                    visSmr.sharedMesh = fpsMesh;
                    visSmr.bones = smr.bones;
                    visSmr.rootBone = smr.rootBone;
                    visSmr.sharedMaterials = smr.sharedMaterials;
                    visSmr.localBounds = fpsMesh.bounds;
                    visSmr.updateWhenOffscreen = true;
                    visSmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    keptFpsRenderers++;
                }
                else if (r is MeshRenderer && (keepArmBones.Contains(r.transform) || keepLegBones.Contains(r.transform)))
                {
                    if (r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                    {
                        Transform parentTf = r.transform == fpsInst.transform ? fpsInst.transform : r.transform.parent;
                        var visGo = new GameObject(origName + "_FPSVisible");
                        visGo.transform.SetParent(parentTf, false);
                        if (r.transform != fpsInst.transform)
                        {
                            visGo.transform.localPosition = r.transform.localPosition;
                            visGo.transform.localRotation = r.transform.localRotation;
                            visGo.transform.localScale = r.transform.localScale;
                        }
                        visGo.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                        var visMr = visGo.AddComponent<MeshRenderer>();
                        visMr.sharedMaterials = r.sharedMaterials;
                        visMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        keptFpsRenderers++;
                    }
                }
            }

            // Cap the waist cut with a solid matte dark liner so looking down never shows a hollow opening inside the pants
            if (hipsBone != null)
            {
                var capGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                capGo.name = "FPS_WaistCap_FPSVisible";
                Object.DestroyImmediate(capGo.GetComponent<Collider>());
                capGo.transform.position = new Vector3(hipsBone.position.x, waistY - 0.025f, hipsBone.position.z);
                capGo.transform.rotation = fpsInst.transform.rotation;
                capGo.transform.localScale = new Vector3(0.28f, 0.035f, 0.20f);
                capGo.transform.SetParent(hipsBone, true);
                var capR = capGo.GetComponent<Renderer>();
                if (capR != null)
                {
                    Material linerMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Tac_WeaponDarkSteel.mat");
                    if (linerMat != null) capR.sharedMaterial = linerMat;
                    capR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                keptFpsRenderers++;
            }

            PrefabUtility.SaveAsPrefabAsset(fpsInst, fpsOutPrefab);
            Debug.Log($"[TacticalAssetGenerator] Baked {fpsOutPrefab}: visibleFpsMeshes={keptFpsRenderers}, shadowMeshes={existing.Length}");
            Object.DestroyImmediate(fpsInst);
        }

        private static void AddHierarchyBones(Transform root, System.Collections.Generic.HashSet<Transform> set)
        {
            if (root == null) return;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                set.Add(t);
        }

        private static void AddBoneSafe(Animator anim, HumanBodyBones bone, System.Collections.Generic.HashSet<Transform> set)
        {
            Transform tf = anim.GetBoneTransform(bone);
            if (tf != null) set.Add(tf);
        }

        private static float SumBoneFlagWeight(BoneWeight w, bool[] flags)
        {
            float sum = 0f;
            if (w.boneIndex0 >= 0 && w.boneIndex0 < flags.Length && flags[w.boneIndex0]) sum += w.weight0;
            if (w.boneIndex1 >= 0 && w.boneIndex1 < flags.Length && flags[w.boneIndex1]) sum += w.weight1;
            if (w.boneIndex2 >= 0 && w.boneIndex2 < flags.Length && flags[w.boneIndex2]) sum += w.weight2;
            if (w.boneIndex3 >= 0 && w.boneIndex3 < flags.Length && flags[w.boneIndex3]) sum += w.weight3;
            return sum;
        }

        private static bool IsJunkMeshName(string comboLower)
        {
            return comboLower.Contains("cube") || comboLower.Contains("box") || comboLower.Contains("plane") ||
                   comboLower.Contains("backdrop") || comboLower.Contains("background") || comboLower.Contains("studio") ||
                   comboLower.Contains("ground") || comboLower.Contains("floor") || comboLower.Contains("sword") ||
                   comboLower.Contains("camera") || comboLower.Contains("lamp") || comboLower.Contains("light") ||
                   comboLower.Contains("cage") || comboLower.Contains("helper") || comboLower.Contains("dummy") ||
                   comboLower.Contains("widget") || comboLower.Contains("wgt") || comboLower.Contains("ctrl") ||
                   comboLower.Contains("gizmo") || comboLower.Contains("collider") || comboLower.Contains("bound") ||
                   comboLower.Contains("icosphere") || comboLower.Contains("pedestal") || comboLower.Contains("platform") ||
                   IsFloatingWeaponName(comboLower);
        }

        private static bool IsFloatingWeaponName(string comboLower)
        {
            if (comboLower.Contains("gunmetal")) return false;
            return comboLower.Contains("vector") || comboLower.Contains("kriss") || comboLower.Contains("smg") ||
                   comboLower.Contains("rifle") || comboLower.Contains("carbine") || comboLower.Contains("pistol") ||
                   comboLower.Contains("weapon") || comboLower.Contains("firearm") ||
                   comboLower.Contains("_gun") || comboLower.Contains("gun_") || comboLower == "gun";
        }

        private static Mesh GetRendererMesh(Renderer r)
        {
            if (r is SkinnedMeshRenderer smr) return smr.sharedMesh;
            if (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf)) return mf.sharedMesh;
            return null;
        }

        private static Bounds ComputeWorldMeshBounds(Renderer r)
        {
            if (r is SkinnedMeshRenderer smr)
            {
                bool prev = smr.updateWhenOffscreen;
                smr.updateWhenOffscreen = true;
                Bounds b = smr.bounds;
                smr.updateWhenOffscreen = prev;
                return b;
            }
            return r.bounds;
        }

        private static Vector3[] ComputeWorldVertices(Renderer r, Mesh src)
        {
            if (r is SkinnedMeshRenderer smr)
            {
                bool prev = smr.updateWhenOffscreen;
                smr.updateWhenOffscreen = true;
                Bounds liveB = smr.bounds;
                var baked = new Mesh();
                smr.BakeMesh(baked, false);
                smr.updateWhenOffscreen = prev;

                Vector3[] lv = baked.vertices;
                Vector3 bakedSz = baked.bounds.size;
                Vector3 scaledSz = Vector3.Scale(bakedSz, smr.transform.lossyScale);
                bool applyLossyScale = liveB.size.magnitude > 0.005f &&
                    Mathf.Abs(scaledSz.magnitude - liveB.size.magnitude) < Mathf.Abs(bakedSz.magnitude - liveB.size.magnitude);
                Matrix4x4 mtx = Matrix4x4.TRS(
                    smr.transform.position,
                    smr.transform.rotation,
                    applyLossyScale ? smr.transform.lossyScale : Vector3.one);

                var worldVerts = new Vector3[lv.Length];
                for (int i = 0; i < lv.Length; i++)
                    worldVerts[i] = mtx.MultiplyPoint3x4(lv[i]);
                Object.DestroyImmediate(baked);
                return worldVerts;
            }
            else
            {
                Vector3[] lv = src.vertices;
                Matrix4x4 mtx = r.transform.localToWorldMatrix;
                var worldVerts = new Vector3[lv.Length];
                for (int i = 0; i < lv.Length; i++)
                    worldVerts[i] = mtx.MultiplyPoint3x4(lv[i]);
                return worldVerts;
            }
        }

        private static int CleanOutlierGeometryOnRenderer(
            Renderer r,
            float anchorX,
            float anchorZ,
            float footY,
            string meshesFolder,
            ref int cleanMeshIdx,
            out bool emptied)
        {
            emptied = false;
            Mesh src = GetRendererMesh(r);
            if (src == null || src.vertexCount == 0 || src.subMeshCount == 0) return 0;

            Vector3[] worldVerts = ComputeWorldVertices(r, src);

            if (worldVerts.Length != src.vertexCount) return 0;

            var outlierVert = new bool[worldVerts.Length];
            for (int i = 0; i < worldVerts.Length; i++)
            {
                Vector3 p = worldVerts[i];
                outlierVert[i] =
                    Mathf.Abs(p.x - anchorX) > 1.25f ||
                    Mathf.Abs(p.z - anchorZ) > 1.15f ||
                    p.y < footY - 0.30f ||
                    p.y > footY + 2.28f;
            }

            int totalRemovedTris = 0;
            bool anyModified = false;
            var newSubTris = new System.Collections.Generic.List<int[]>();
            var sharedMats = r.sharedMaterials;

            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] tris = src.GetTriangles(s);
                string matName = (sharedMats != null && s < sharedMats.Length && sharedMats[s] != null)
                    ? sharedMats[s].name.ToLowerInvariant()
                    : string.Empty;

                if (tris.Length == 0)
                {
                    newSubTris.Add(tris);
                    continue;
                }

                if (IsJunkMeshName(matName))
                {
                    totalRemovedTris += tris.Length / 3;
                    anyModified = true;
                    newSubTris.Add(System.Array.Empty<int>());
                    continue;
                }

                var uniqueVerts = new System.Collections.Generic.HashSet<int>();
                Bounds subB = new Bounds(worldVerts[tris[0]], Vector3.zero);
                for (int k = 0; k < tris.Length; k++)
                {
                    int vi = tris[k];
                    uniqueVerts.Add(vi);
                    subB.Encapsulate(worldVerts[vi]);
                }

                float subMax = Mathf.Max(subB.size.x, Mathf.Max(subB.size.y, subB.size.z));
                bool isBoxSubmesh = uniqueVerts.Count <= 96 && subMax > 0.28f;
                bool isFlatSubmesh = subB.size.y < 0.05f * Mathf.Max(subB.size.x, subB.size.z) && subMax > 0.45f;
                if (isBoxSubmesh || isFlatSubmesh)
                {
                    totalRemovedTris += tris.Length / 3;
                    anyModified = true;
                    newSubTris.Add(System.Array.Empty<int>());
                    continue;
                }

                var kept = new System.Collections.Generic.List<int>(tris.Length);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    if (outlierVert[i0] || outlierVert[i1] || outlierVert[i2])
                    {
                        totalRemovedTris++;
                        anyModified = true;
                        continue;
                    }
                    Vector3 p0 = worldVerts[i0], p1 = worldVerts[i1], p2 = worldVerts[i2];
                    if (Vector3.Distance(p0, p1) > 0.85f || Vector3.Distance(p1, p2) > 0.85f || Vector3.Distance(p2, p0) > 0.85f)
                    {
                        totalRemovedTris++;
                        anyModified = true;
                        continue;
                    }
                    kept.Add(i0);
                    kept.Add(i1);
                    kept.Add(i2);
                }
                newSubTris.Add(kept.ToArray());
            }

            if (!anyModified) return 0;

            int remainingIndices = 0;
            for (int s = 0; s < newSubTris.Count; s++)
                remainingIndices += newSubTris[s].Length;
            if (remainingIndices == 0)
            {
                emptied = true;
                return totalRemovedTris;
            }

            Mesh clean = Object.Instantiate(src);
            clean.name = $"Clean_{SanitizeAssetName(r.name)}_{cleanMeshIdx++}";
            for (int s = 0; s < newSubTris.Count; s++)
                clean.SetTriangles(newSubTris[s], s, calculateBounds: s == newSubTris.Count - 1);
            clean.RecalculateBounds();

            string assetPath = $"{meshesFolder}/{clean.name}.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(clean, assetPath);

            if (r is SkinnedMeshRenderer smrOut)
            {
                smrOut.sharedMesh = clean;
                smrOut.localBounds = clean.bounds;
            }
            else if (r.TryGetComponent(out MeshFilter mfOut))
            {
                mfOut.sharedMesh = clean;
            }
            return totalRemovedTris;
        }

        private static bool TryComputeCharacterBounds(GameObject root, bool preferSkinned, out Bounds bounds)
        {
            bounds = new Bounds(root.transform.position, Vector3.zero);
            bool hasAny = false;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int pass = preferSkinned ? 0 : 1; pass < 2; pass++)
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null) continue;
                    if (pass == 0 && !(r is SkinnedMeshRenderer)) continue;
                    Bounds rb = ComputeWorldMeshBounds(r);
                    if (!hasAny) { bounds = rb; hasAny = true; }
                    else bounds.Encapsulate(rb);
                }
                if (hasAny) return true;
            }
            return false;
        }

        private static Texture2D MatchExternalTexture(
            string matName,
            System.Collections.Generic.List<(string lower, Texture2D tex, bool isNormal, bool isMetallic, bool isRough, bool isAo, bool isAlbedo)> extTextures,
            bool wantNormal,
            bool wantMetallic)
        {
            if (extTextures == null || extTextures.Count == 0) return null;
            string[] rawTokens = matName.ToLowerInvariant().Split(new[] { '_', '-', ' ', '.' }, System.StringSplitOptions.RemoveEmptyEntries);
            var tokens = new System.Collections.Generic.List<string>();
            for (int i = 0; i < rawTokens.Length; i++)
            {
                string t = rawTokens[i];
                if (t.Length < 2) continue;
                if (t == "mat" || t == "material" || t == "mi" || t == "swat" || t == "operator" || t == "default" || t == "lambert" || t == "phong")
                    continue;
                tokens.Add(t);
            }

            Texture2D best = null;
            int bestScore = 0;
            for (int i = 0; i < extTextures.Count; i++)
            {
                var e = extTextures[i];
                if (wantNormal && !e.isNormal) continue;
                if (wantMetallic && !e.isMetallic) continue;
                if (!wantNormal && !wantMetallic && (e.isNormal || e.isMetallic || e.isRough || e.isAo)) continue;

                int score = e.isAlbedo && !wantNormal && !wantMetallic ? 1 : 0;
                for (int k = 0; k < tokens.Count; k++)
                {
                    if (e.lower.Contains(tokens[k]))
                        score += 10;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    best = e.tex;
                }
            }
            return best;
        }

        private static string SanitizeAssetName(string raw)
        {
            var sb = new System.Text.StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                sb.Append(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_');
            }
            return sb.ToString();
        }

        private static bool UpgradeMaterialToURPLit(Material mat, Shader urpLit, Texture2D fallbackAlbedo, Texture2D fallbackNormal, bool isOperator)
        {
            bool changed = false;
            if (mat.shader != urpLit)
            {
                Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                Color col = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                Texture bump = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;

                mat.shader = urpLit;
                if (mainTex != null) mat.SetTexture("_BaseMap", mainTex);
                mat.SetColor("_BaseColor", mainTex != null ? Color.white : col);
                if (bump != null)
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", bump);
                }
                changed = true;
            }

            if (mat.GetTexture("_BaseMap") == null && fallbackAlbedo != null && isOperator)
            {
                mat.SetTexture("_BaseMap", fallbackAlbedo);
                mat.SetColor("_BaseColor", Color.white);
                changed = true;
            }
            if (mat.GetTexture("_BumpMap") == null && fallbackNormal != null && isOperator)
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
            return changed;
        }

        private static void BakeBundledWeaponPrefabs()
        {
            WeaponConfig[] weapons = LoadAllWeapons();
            Material baseMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Tac_WeaponBase.mat");
            Material darkSteelMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Tac_WeaponDarkSteel.mat");
            Material reticleMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Tac_WeaponReticle.mat");
            Material muzzleFlashMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Weapon/GTA_MuzzleFlash.mat");
            if (muzzleFlashMat == null)
                muzzleFlashMat = CreateOrUpdateLitMatInFolder("Assets/Resources/Materials", "Tac_MuzzleFlash", new Color(1f, 0.72f, 0.28f, 1f), 0f, 0.2f, emission: new Color(2.5f, 1.4f, 0.4f, 1f));

            for (int i = 0; i < weapons.Length; i++)
            {
                WeaponConfig cfg = weapons[i];
                if (cfg == null) continue;

                Material bodyMat = CreateOrUpdateLitMatInFolder(
                    "Assets/Resources/Materials",
                    $"Tac_WeaponBody_{cfg.weaponId}",
                    cfg.primaryColor, 0.28f, 0.34f, texKey: "Metal", tiling: Vector2.one, bumpScale: 0.35f);
                Material accentMat = CreateOrUpdateLitMatInFolder(
                    "Assets/Resources/Materials",
                    $"Tac_WeaponAccent_{cfg.weaponId}",
                    cfg.accentColor, 0.36f, 0.36f, texKey: "Metal", tiling: Vector2.one, bumpScale: 0.30f);

                GameObject externalWeapon = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/Models/External/Weapon_{cfg.weaponId}.prefab");
                GameObject root = WeaponViewFactory.BuildBundledWeaponRoot(
                    cfg,
                    muzzleFlashMat,
                    bodyMat != null ? bodyMat : baseMat,
                    accentMat,
                    darkSteelMat,
                    reticleMat,
                    externalWeapon);

                string prefabPath = $"{WeaponsFolder}/WeaponView_{cfg.weaponId}.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Object.DestroyImmediate(root);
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
            bool isSidearm = cfg == null || cfg.category == WeaponCategory.Sidearm;
            float wantLen = cfg != null ? Mathf.Max(0.28f, cfg.receiverLength + cfg.barrelLength * 0.94f) : 0.45f;
            float uniScale = Mathf.Clamp(wantLen / Mathf.Max(0.02f, aSpan.z), 0.01f, 50f);
            Vector3 center = (aMin + aMax) * 0.5f;
            float sightTopY = cfg != null ? cfg.sightLocalPos.y : 0.048f;

            // Anchor grip / receiver along Z instead of raw bbox center so rifle buttstocks extend behind the shoulder
            // and the pistol grip + forend line up cleanly with GripPoint & SupportPoint.
            float gripFraction = isSidearm ? 0.24f : 0.38f;
            float meshGripZ = Mathf.Lerp(aMin.z, aMax.z, gripFraction);
            float targetGripZ = cfg != null ? cfg.gripLocalPos.z : -0.05f;

            alignedPivot.transform.localScale = Vector3.one * uniScale;
            alignedPivot.transform.localPosition = new Vector3(
                -center.x * uniScale,
                sightTopY - (aMax.y * uniScale),
                targetGripZ - (meshGripZ * uniScale));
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
