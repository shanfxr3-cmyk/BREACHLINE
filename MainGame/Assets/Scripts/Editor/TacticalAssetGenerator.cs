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

        [MenuItem("Tools/TacticalFPS/Generate Weapons & Materials")]
        public static void GenerateAll()
        {
            EnsureFolder("Assets", "Resources");
            EnsureFolder("Assets/Resources", "Weapons");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Tactical");

            GenerateWeapons();
            GenerateKitMaterials();
            GenerateDefaultUIInputActions();

            AssetDatabase.SaveAssets();
            if (!BuildPipeline.isBuildingPlayer)
                AssetDatabase.Refresh();
            Debug.Log("[TacticalAssetGenerator] Generated 5 WeaponConfig assets and modular kit materials.");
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

        private static void GenerateKitMaterials()
        {
            CreateOrUpdateLitMat("Tac_ConcreteFloor", new Color(0.32f, 0.33f, 0.34f, 1f), 0.0f, 0.25f);
            CreateOrUpdateLitMat("Tac_WallExterior", new Color(0.42f, 0.43f, 0.41f, 1f), 0.0f, 0.20f);
            CreateOrUpdateLitMat("Tac_DrywallPartition", new Color(0.62f, 0.60f, 0.54f, 1f), 0.0f, 0.15f);
            CreateOrUpdateLitMat("Tac_MetalCrate", new Color(0.22f, 0.27f, 0.29f, 1f), 0.72f, 0.48f);
            CreateOrUpdateLitMat("Tac_WoodCover", new Color(0.45f, 0.31f, 0.19f, 1f), 0.0f, 0.22f);
            CreateOrUpdateLitMat("Tac_GravelFloor", new Color(0.27f, 0.25f, 0.22f, 1f), 0.0f, 0.12f);
            CreateOrUpdateLitMat("Tac_ObjectiveGlow", new Color(0.15f, 0.78f, 0.95f, 1f), 0.2f, 0.6f, new Color(0.2f, 0.9f, 1.1f, 1f));
            CreateOrUpdateLitMat("Tac_ExfilZone", new Color(0.18f, 0.85f, 0.38f, 1f), 0.1f, 0.4f, new Color(0.15f, 0.8f, 0.3f, 1f));
        }

        private static void CreateOrUpdateLitMat(string name, Color baseColor, float metallic, float smoothness, Color? emission = null)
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

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }

            EditorUtility.SetDirty(mat);
        }

        private static void GenerateDefaultUIInputActions()
        {
            const string assetPath = "Assets/Resources/TacticalUI.inputactions";
            if (!File.Exists(assetPath))
            {
                var temp = ScriptableObject.CreateInstance<InputActionAsset>();
                temp.name = "TacticalUI";
                var map = temp.AddActionMap("UI");
                var pt = map.AddAction("Point", InputActionType.PassThrough, "<Pointer>/position");
                pt.expectedControlType = "Vector2";
                var clk = map.AddAction("Click", InputActionType.PassThrough, "<Pointer>/press");
                clk.expectedControlType = "Button";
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
