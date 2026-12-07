using UnityEngine;

namespace TacticalFPS
{
    public sealed class WeaponViewInstance
    {
        public GameObject Root;
        public Transform GripPoint;
        public Transform SupportPoint;
        public Transform SightPoint;
        public Transform MuzzlePoint;
        public Transform LaserPoint;
        public GameObject SuppressorObject;
        public Renderer MuzzleFlashRenderer;
        public Light MuzzleLight;
    }

    /// <summary>
    /// Builds clean modular tactical weapon geometry with GripPoint, SupportPoint, SightPoint,
    /// MuzzlePoint, toggleable Suppressor, and Optic reticle directly from a WeaponConfig.
    /// </summary>
    public static class WeaponViewFactory
    {
        private static Shader _urpLit;

        public static WeaponViewInstance BuildView(
            WeaponConfig cfg,
            Transform parent,
            Material muzzleFlashMat = null,
            GameObject bundledViewPrefab = null,
            Material overrideBaseMat = null)
        {
            if (_urpLit == null)
                _urpLit = ResolveDefaultShader(overrideBaseMat);

            int weaponLayer = LayerMask.NameToLayer("Weapon");

            GameObject bundledPrefab = bundledViewPrefab != null
                ? bundledViewPrefab
                : Resources.Load<GameObject>($"Weapons/WeaponView_{cfg.weaponId}");
            if (bundledPrefab != null)
            {
                var instRoot = Object.Instantiate(bundledPrefab, parent, false);
                instRoot.name = $"Weapon_{cfg.displayName}";
                SetLayerRecursive(instRoot, weaponLayer);
                return BindViewInstance(instRoot, cfg);
            }

            var root = BuildBundledWeaponRoot(cfg, muzzleFlashMat, overrideBaseMat);
            root.transform.SetParent(parent, false);
            SetLayerRecursive(root, weaponLayer);
            return BindViewInstance(root, cfg);
        }

        public static GameObject BuildBundledWeaponRoot(
            WeaponConfig cfg,
            Material muzzleFlashMat = null,
            Material bodyMatOverride = null,
            Material accentMatOverride = null,
            Material darkSteelMatOverride = null,
            Material reticleMatOverride = null,
            GameObject externalPrefabOverride = null)
        {
            if (_urpLit == null)
                _urpLit = ResolveDefaultShader(bodyMatOverride ?? darkSteelMatOverride);

            var root = new GameObject($"Weapon_{cfg.displayName}");
            int weaponLayer = LayerMask.NameToLayer("Weapon");
            if (weaponLayer >= 0) root.layer = weaponLayer;

            Material bodyMat = bodyMatOverride != null ? bodyMatOverride : CreateWeaponMaterial(cfg.primaryColor, 0.28f, 0.34f);
            Material accentMat = accentMatOverride != null ? accentMatOverride : CreateWeaponMaterial(cfg.accentColor, 0.36f, 0.36f);
            Material darkSteelMat = darkSteelMatOverride != null ? darkSteelMatOverride : CreateWeaponMaterial(new Color(0.10f, 0.11f, 0.12f, 1f), 0.35f, 0.36f);

            GameObject externalPrefab = externalPrefabOverride != null
                ? externalPrefabOverride
                : Resources.Load<GameObject>($"Models/External/Weapon_{cfg.weaponId}");
            if (externalPrefab != null)
            {
                var inst = Object.Instantiate(externalPrefab, root.transform, false);
                inst.name = "ExternalWeaponMesh";
                FitExternalWeaponMesh(inst, cfg);
                SetLayerRecursive(inst, weaponLayer);
                BuildOpticAndPeqAttachments(cfg, root.transform, bodyMat, accentMat, darkSteelMat, reticleMatOverride, weaponLayer, includePeqBody: true);
            }
            else
            {
                BuildDetailedWeaponMeshes(cfg, root.transform, bodyMat, accentMat, darkSteelMat, reticleMatOverride, weaponLayer);
            }

            // Suppressor mesh (fluted cylinder + collar attached at muzzle)
            GameObject suppGo = new GameObject("Suppressor");
            suppGo.transform.SetParent(root.transform, false);
            suppGo.transform.localPosition = cfg.muzzleLocalPos + new Vector3(0f, 0f, 0.075f);
            if (weaponLayer >= 0) suppGo.layer = weaponLayer;
            CreatePart("SuppressorBody", PrimitiveType.Cylinder, suppGo.transform,
                Vector3.zero, new Vector3(0.028f, 0.072f, 0.028f), darkSteelMat, weaponLayer, Quaternion.Euler(90f, 0f, 0f));
            CreatePart("SuppressorCollar", PrimitiveType.Cylinder, suppGo.transform,
                new Vector3(0f, 0f, -0.055f), new Vector3(0.032f, 0.014f, 0.032f), accentMat, weaponLayer, Quaternion.Euler(90f, 0f, 0f));
            CreatePart("SuppressorBore", PrimitiveType.Cylinder, suppGo.transform,
                new Vector3(0f, 0f, 0.070f), new Vector3(0.012f, 0.004f, 0.012f), darkSteelMat, weaponLayer, Quaternion.Euler(90f, 0f, 0f));
            suppGo.SetActive(cfg.supportsSuppressor && cfg.startSuppressed);

            // IK & Aim sockets (zero-scale / empty transforms)
            Transform gripPt = CreateSocket("GripPoint", root.transform, cfg.gripLocalPos, Quaternion.Euler(78f, 0f, -8f));
            Transform supportPt = CreateSocket("SupportPoint", root.transform, cfg.supportLocalPos, Quaternion.Euler(72f, 18f, 12f));
            Transform sightPt = CreateSocket("SightPoint", root.transform, cfg.sightLocalPos, Quaternion.identity);
            Transform muzzlePt = CreateSocket("MuzzlePoint", root.transform, cfg.muzzleLocalPos, Quaternion.identity);
            float peqZ = cfg.receiverLength * 0.45f + cfg.barrelLength * 0.48f;
            Vector3 laserLocal = cfg.category != WeaponCategory.Sidearm
                ? new Vector3(0.032f, 0.022f, peqZ)
                : new Vector3(0f, -0.006f, cfg.muzzleLocalPos.z - 0.02f);
            CreateSocket("LaserPoint", root.transform, laserLocal, Quaternion.identity);

            // Muzzle flash quad + light (only active briefly on shot)
            Renderer flashRend = null;
            if (muzzleFlashMat != null)
            {
                var flashGo = CreatePart("MuzzleFlash", PrimitiveType.Quad, muzzlePt, Vector3.forward * 0.05f, new Vector3(0.22f, 0.22f, 1f), muzzleFlashMat, weaponLayer);
                flashRend = flashGo.GetComponent<Renderer>();
                flashRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                flashRend.enabled = false;
            }

            var lightGo = new GameObject("MuzzleLight");
            lightGo.transform.SetParent(muzzlePt, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.68f, 0.28f, 1f);
            light.intensity = 10f;
            light.range = 7f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            return root;
        }

        private static WeaponViewInstance BindViewInstance(GameObject root, WeaponConfig cfg)
        {
            Transform gripPt = root.transform.Find("GripPoint") ?? CreateSocket("GripPoint", root.transform, cfg.gripLocalPos, Quaternion.Euler(78f, 0f, -8f));
            Transform supportPt = root.transform.Find("SupportPoint") ?? CreateSocket("SupportPoint", root.transform, cfg.supportLocalPos, Quaternion.Euler(72f, 18f, 12f));
            Transform sightPt = root.transform.Find("SightPoint") ?? CreateSocket("SightPoint", root.transform, cfg.sightLocalPos, Quaternion.identity);
            Transform muzzlePt = root.transform.Find("MuzzlePoint") ?? CreateSocket("MuzzlePoint", root.transform, cfg.muzzleLocalPos, Quaternion.identity);
            Transform laserPt = root.transform.Find("LaserPoint");
            if (laserPt == null && muzzlePt != null)
                laserPt = muzzlePt;

            Transform suppTf = root.transform.Find("Suppressor");
            GameObject suppGo = suppTf != null ? suppTf.gameObject : null;
            if (suppGo != null)
                suppGo.SetActive(cfg.supportsSuppressor && cfg.startSuppressed);

            Renderer flashRend = null;
            Transform flashTf = muzzlePt != null ? muzzlePt.Find("MuzzleFlash") : null;
            if (flashTf != null)
            {
                flashRend = flashTf.GetComponent<Renderer>();
                if (flashRend != null)
                {
                    flashRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    flashRend.enabled = false;
                }
            }

            foreach (var rend in root.GetComponentsInChildren<Renderer>(true))
            {
                if (rend == null || rend == flashRend) continue;
                string rn = rend.name.ToLowerInvariant();
                if (rn.Contains("bullet") || rn.Contains("cartridge") || rn.Contains("casing") || rn.Contains("shell") || rn.Contains("ammo"))
                    rend.enabled = false;
            }

            Light light = null;
            Transform lightTf = muzzlePt != null ? muzzlePt.Find("MuzzleLight") : null;
            if (lightTf != null)
            {
                light = lightTf.GetComponent<Light>();
                if (light != null) light.enabled = false;
            }

            return new WeaponViewInstance
            {
                Root = root,
                GripPoint = gripPt,
                SupportPoint = supportPt,
                SightPoint = sightPt,
                MuzzlePoint = muzzlePt,
                LaserPoint = laserPt,
                SuppressorObject = suppGo,
                MuzzleFlashRenderer = flashRend,
                MuzzleLight = light
            };
        }

        private static void FitExternalWeaponMesh(GameObject inst, WeaponConfig cfg)
        {
            if (inst == null || cfg == null) return;
            // Prefabs baked with an "AlignedPivot" child are already upright (+Y), forward (+Z), centered, and scaled in local space.
            if (inst.transform.Find("AlignedPivot") != null)
                return;

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);

            Vector3 size = b.size;
            if (size.sqrMagnitude < 1e-6f) return;

            if (size.x > size.z * 1.15f)
            {
                inst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                size = new Vector3(size.z, size.y, size.x);
            }

            float targetLen = Mathf.Max(0.24f, cfg.receiverLength + cfg.barrelLength * 0.85f);
            float scale = Mathf.Clamp(targetLen / Mathf.Max(0.05f, size.z), 0.01f, 50f);
            inst.transform.localScale *= scale;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            if (go == null || layer < 0) return;
            go.layer = layer;
            foreach (Transform t in go.transform)
                SetLayerRecursive(t.gameObject, layer);
        }

        private static void BuildDetailedWeaponMeshes(
            WeaponConfig cfg,
            Transform root,
            Material bodyMat,
            Material accentMat,
            Material darkSteelMat,
            Material reticleMatOverride,
            int weaponLayer)
        {
            // Lower + upper receiver split + Picatinny rail notches
            CreatePart("LowerReceiver", PrimitiveType.Cube, root,
                new Vector3(0f, 0.002f, 0f),
                new Vector3(0.033f, 0.026f, cfg.receiverLength * 0.94f),
                darkSteelMat, weaponLayer);
            CreatePart("UpperReceiver", PrimitiveType.Cube, root,
                new Vector3(0f, 0.021f, 0f),
                new Vector3(0.036f, 0.024f, cfg.receiverLength),
                bodyMat, weaponLayer);
            CreatePart("TopRailSpine", PrimitiveType.Cube, root,
                new Vector3(0f, 0.035f, cfg.receiverLength * 0.06f),
                new Vector3(0.020f, 0.006f, cfg.receiverLength * 0.85f),
                darkSteelMat, weaponLayer);

            // Picatinny rail notches
            int railCount = cfg.category == WeaponCategory.Sidearm ? 4 : 7;
            for (int r = 0; r < railCount; r++)
            {
                float rz = Mathf.Lerp(-cfg.receiverLength * 0.34f, cfg.receiverLength * 0.42f, (float)r / Mathf.Max(1, railCount - 1));
                CreatePart($"RailSlot_{r}", PrimitiveType.Cube, root,
                    new Vector3(0f, 0.0385f, rz),
                    new Vector3(0.022f, 0.003f, 0.011f),
                    accentMat, weaponLayer);
            }

            // Ejection port recess + charging handle spur
            CreatePart("EjectionPort", PrimitiveType.Cube, root,
                new Vector3(0.017f, 0.022f, cfg.receiverLength * 0.08f),
                new Vector3(0.005f, 0.012f, 0.044f),
                darkSteelMat, weaponLayer);
            CreatePart("ChargingHandle", PrimitiveType.Cube, root,
                new Vector3(-0.020f, 0.026f, -cfg.receiverLength * 0.40f),
                new Vector3(0.018f, 0.006f, 0.012f),
                accentMat, weaponLayer);

            // Trigger guard + trigger
            CreatePart("TriggerGuard", PrimitiveType.Cube, root,
                new Vector3(0f, -0.022f, cfg.gripLocalPos.z + 0.045f),
                new Vector3(0.010f, 0.004f, 0.040f),
                darkSteelMat, weaponLayer);
            CreatePart("Trigger", PrimitiveType.Cube, root,
                new Vector3(0f, -0.014f, cfg.gripLocalPos.z + 0.048f),
                new Vector3(0.004f, 0.016f, 0.006f),
                accentMat, weaponLayer, Quaternion.Euler(-16f, 0f, 0f));

            // Heavy barrel + muzzle brake/flash hider
            float barrelZ = cfg.receiverLength * 0.5f + cfg.barrelLength * 0.5f;
            CreatePart("Barrel", PrimitiveType.Cylinder, root,
                new Vector3(0f, 0.020f, barrelZ),
                new Vector3(0.015f, cfg.barrelLength * 0.5f, 0.015f),
                darkSteelMat, weaponLayer, Quaternion.Euler(90f, 0f, 0f));
            CreatePart("MuzzleBrake", PrimitiveType.Cylinder, root,
                new Vector3(0f, 0.020f, cfg.muzzleLocalPos.z - 0.016f),
                new Vector3(0.022f, 0.018f, 0.022f),
                accentMat, weaponLayer, Quaternion.Euler(90f, 0f, 0f));

            if (cfg.category != WeaponCategory.Sidearm)
            {
                // Ventilated quad-rail handguard + PEQ laser box
                float hgLen = cfg.barrelLength * 0.70f;
                float hgZ = cfg.receiverLength * 0.45f + cfg.barrelLength * 0.30f;
                CreatePart("HandguardMain", PrimitiveType.Cylinder, root,
                    new Vector3(0f, 0.016f, hgZ),
                    new Vector3(0.042f, hgLen * 0.5f, 0.042f),
                    accentMat, weaponLayer, Quaternion.Euler(90f, 0f, 0f));
                CreatePart("HandguardRailL", PrimitiveType.Cube, root,
                    new Vector3(-0.022f, 0.016f, hgZ),
                    new Vector3(0.006f, 0.012f, hgLen * 0.92f),
                    darkSteelMat, weaponLayer);
                CreatePart("HandguardRailR", PrimitiveType.Cube, root,
                    new Vector3(0.022f, 0.016f, hgZ),
                    new Vector3(0.006f, 0.012f, hgLen * 0.92f),
                    darkSteelMat, weaponLayer);

                // Skeletal collapsible buttstock: buffer tube + cheekpiece + rubber buttpad
                float stockZ = -cfg.receiverLength * 0.5f - 0.11f;
                CreatePart("BufferTube", PrimitiveType.Cylinder, root,
                    new Vector3(0f, 0.016f, stockZ + 0.02f),
                    new Vector3(0.024f, 0.10f, 0.024f),
                    darkSteelMat, weaponLayer, Quaternion.Euler(90f, 0f, 0f));
                CreatePart("StockCheekRest", PrimitiveType.Cube, root,
                    new Vector3(0f, 0.014f, stockZ - 0.03f),
                    new Vector3(0.030f, 0.038f, 0.13f),
                    bodyMat, weaponLayer);
                CreatePart("StockButtpad", PrimitiveType.Cube, root,
                    new Vector3(0f, -0.006f, stockZ - 0.10f),
                    new Vector3(0.032f, 0.088f, 0.018f),
                    darkSteelMat, weaponLayer);
            }

            // Contoured pistol grip + backstrap
            CreatePart("PistolGripMesh", PrimitiveType.Cube, root,
                cfg.gripLocalPos + new Vector3(0f, 0.015f, 0f),
                new Vector3(0.028f, 0.086f, 0.036f),
                bodyMat, weaponLayer, Quaternion.Euler(16f, 0f, 0f));
            CreatePart("GripBackstrap", PrimitiveType.Cylinder, root,
                cfg.gripLocalPos + new Vector3(0f, 0.014f, -0.014f),
                new Vector3(0.022f, 0.042f, 0.022f),
                darkSteelMat, weaponLayer, Quaternion.Euler(16f, 0f, 0f));

            // Curved two-piece magazine / shotgun tube
            if (cfg.category == WeaponCategory.Shotgun)
            {
                CreatePart("UnderTubeMag", PrimitiveType.Cylinder, root,
                    new Vector3(0f, -0.004f, barrelZ * 0.88f),
                    new Vector3(0.020f, cfg.barrelLength * 0.42f, 0.020f),
                    darkSteelMat, weaponLayer, Quaternion.Euler(90f, 0f, 0f));
            }
            else if (cfg.category == WeaponCategory.Sidearm)
            {
                CreatePart("Magazine", PrimitiveType.Cube, root,
                    cfg.gripLocalPos + new Vector3(0f, -0.008f, 0f),
                    new Vector3(0.022f, 0.095f, 0.034f),
                    accentMat, weaponLayer, Quaternion.Euler(16f, 0f, 0f));
            }
            else
            {
                CreatePart("MagUpper", PrimitiveType.Cube, root,
                    new Vector3(0f, -0.042f, 0.038f),
                    new Vector3(0.022f, 0.065f, 0.046f),
                    accentMat, weaponLayer, Quaternion.Euler(4f, 0f, 0f));
                CreatePart("MagLower", PrimitiveType.Cube, root,
                    new Vector3(0f, -0.096f, 0.048f),
                    new Vector3(0.022f, 0.065f, 0.044f),
                    accentMat, weaponLayer, Quaternion.Euler(16f, 0f, 0f));
            }

            BuildOpticAndPeqAttachments(cfg, root, bodyMat, accentMat, darkSteelMat, reticleMatOverride, weaponLayer, includePeqBody: cfg.category != WeaponCategory.Sidearm);
        }

        private static void BuildOpticAndPeqAttachments(
            WeaponConfig cfg,
            Transform root,
            Material bodyMat,
            Material accentMat,
            Material darkSteelMat,
            Material reticleMatOverride,
            int weaponLayer,
            bool includePeqBody)
        {
            if (includePeqBody && cfg.category != WeaponCategory.Sidearm)
            {
                float hgZ = cfg.receiverLength * 0.45f + cfg.barrelLength * 0.30f;
                float peqZ = hgZ + cfg.barrelLength * 0.175f;
                CreatePart("PEQLaserBody", PrimitiveType.Cube, root,
                    new Vector3(0.027f, 0.024f, peqZ),
                    new Vector3(0.020f, 0.018f, 0.058f),
                    darkSteelMat, weaponLayer);
                CreatePart("PEQRailClamp", PrimitiveType.Cube, root,
                    new Vector3(0.015f, 0.020f, peqZ),
                    new Vector3(0.012f, 0.014f, 0.038f),
                    accentMat, weaponLayer);
            }

            if (cfg.opticType != OpticType.Iron)
            {
                float opticLen = cfg.opticType == OpticType.Magnified2x ? 0.13f : 0.058f;
                CreatePart("OpticBaseMount", PrimitiveType.Cube, root,
                    cfg.sightLocalPos + new Vector3(0f, -0.019f, 0f),
                    new Vector3(0.032f, 0.010f, opticLen),
                    darkSteelMat, weaponLayer);
                CreatePart("OpticSideL", PrimitiveType.Cube, root,
                    cfg.sightLocalPos + new Vector3(-0.016f, -0.001f, 0f),
                    new Vector3(0.0045f, 0.028f, opticLen * 0.72f),
                    bodyMat, weaponLayer);
                CreatePart("OpticSideR", PrimitiveType.Cube, root,
                    cfg.sightLocalPos + new Vector3(0.016f, -0.001f, 0f),
                    new Vector3(0.0045f, 0.028f, opticLen * 0.72f),
                    bodyMat, weaponLayer);
                CreatePart("OpticHood_Top", PrimitiveType.Cube, root,
                    cfg.sightLocalPos + new Vector3(0f, 0.014f, 0f),
                    new Vector3(0.036f, 0.0045f, opticLen * 0.74f),
                    bodyMat, weaponLayer);

                Material reticleMat = reticleMatOverride != null
                    ? reticleMatOverride
                    : CreateWeaponMaterial(new Color(0.95f, 0.20f, 0.12f, 1f), 0f, 0.2f);
                if (reticleMat != null && reticleMatOverride == null)
                {
                    reticleMat.EnableKeyword("_EMISSION");
                    reticleMat.SetColor("_EmissionColor", new Color(1.45f, 0.24f, 0.14f, 1f));
                }
                // Crisp open-window holographic reticle: center dot + subtle 4-way ticks inside the optic frame
                CreatePart("OpticReticleDot", PrimitiveType.Sphere, root,
                    cfg.sightLocalPos,
                    new Vector3(0.0016f, 0.0016f, 0.0016f),
                    reticleMat, weaponLayer);
                CreatePart("OpticTick_L", PrimitiveType.Cube, root,
                    cfg.sightLocalPos + new Vector3(-0.0055f, 0f, 0f),
                    new Vector3(0.0042f, 0.0006f, 0.0006f),
                    reticleMat, weaponLayer);
                CreatePart("OpticTick_R", PrimitiveType.Cube, root,
                    cfg.sightLocalPos + new Vector3(0.0055f, 0f, 0f),
                    new Vector3(0.0042f, 0.0006f, 0.0006f),
                    reticleMat, weaponLayer);
                CreatePart("OpticTick_B", PrimitiveType.Cube, root,
                    cfg.sightLocalPos + new Vector3(0f, -0.0055f, 0f),
                    new Vector3(0.0006f, 0.0042f, 0.0006f),
                    reticleMat, weaponLayer);
            }
            else
            {
                CreatePart("FrontSightPost", PrimitiveType.Cube, root,
                    new Vector3(0f, cfg.sightLocalPos.y - 0.002f, cfg.receiverLength * 0.45f),
                    new Vector3(0.004f, 0.012f, 0.007f),
                    accentMat, weaponLayer);
                CreatePart("RearSight_L", PrimitiveType.Cube, root,
                    new Vector3(-0.008f, cfg.sightLocalPos.y, -cfg.receiverLength * 0.42f),
                    new Vector3(0.004f, 0.011f, 0.006f),
                    accentMat, weaponLayer);
                CreatePart("RearSight_R", PrimitiveType.Cube, root,
                    new Vector3(0.008f, cfg.sightLocalPos.y, -cfg.receiverLength * 0.42f),
                    new Vector3(0.004f, 0.011f, 0.006f),
                    accentMat, weaponLayer);
            }
        }

        public sealed class AIWeaponMount
        {
            public Transform BodyRoot;
            public Transform WeaponRoot;
            public Transform GripPoint;
            public Transform SupportPoint;
            public Transform RUpper, RLower, RHand, LUpper, LLower, LHand;
            public Quaternion RUpperBind, RLowerBind, LUpperBind, LLowerBind;
            public TwoBoneIKSolver.HandBasis RBasis, LBasis;
        }

        public static AIWeaponMount CreateAndAttachAIWeapon(Animator anim, Transform bodyRoot, bool isFriendly)
        {
            if (bodyRoot == null) return null;
            if (_urpLit == null)
                _urpLit = ResolveDefaultShader();

            Transform existing = bodyRoot.Find("AI_CarbineProp");
            GameObject propRoot = existing != null ? existing.gameObject : null;
            Transform gripPt;
            Transform supportPt;

            if (propRoot == null)
            {
                propRoot = new GameObject("AI_CarbineProp");
                propRoot.transform.SetParent(bodyRoot, false);
                propRoot.transform.localPosition = new Vector3(0.08f, 1.24f, 0.25f);
                propRoot.transform.localRotation = Quaternion.Euler(6f, -24f, 0f);
                propRoot.transform.localScale = Vector3.one;

                GameObject extAkm = Resources.Load<GameObject>("Models/External/Weapon_m47carbine");
                if (extAkm != null)
                {
                    var akmInst = Object.Instantiate(extAkm, propRoot.transform, false);
                    akmInst.name = "AI_ExternalAKM";
                    akmInst.transform.localScale = Vector3.one * 0.88f;
                    foreach (var c in akmInst.GetComponentsInChildren<Collider>(true))
                        Object.Destroy(c);
                }
                else
                {
                    Material bodyMat = CreateFlatWeaponMaterial(new Color(0.11f, 0.12f, 0.13f, 1f), 0.55f, 0.42f);
                    Material accentMat = CreateFlatWeaponMaterial(new Color(0.20f, 0.22f, 0.20f, 1f), 0.35f, 0.35f);
                    CreatePart("AI_Receiver", PrimitiveType.Cube, propRoot.transform, Vector3.zero, new Vector3(0.036f, 0.055f, 0.34f), bodyMat, 0);
                    CreatePart("AI_Stock", PrimitiveType.Cube, propRoot.transform, new Vector3(0f, -0.01f, -0.20f), new Vector3(0.028f, 0.065f, 0.16f), accentMat, 0);
                    CreatePart("AI_Magazine", PrimitiveType.Cube, propRoot.transform, new Vector3(0f, -0.065f, 0.04f), new Vector3(0.024f, 0.11f, 0.045f), accentMat, 0, Quaternion.Euler(10f, 0f, 0f));
                    CreatePart("AI_Barrel", PrimitiveType.Cylinder, propRoot.transform, new Vector3(0f, 0.01f, 0.25f), new Vector3(0.015f, 0.13f, 0.015f), bodyMat, 0, Quaternion.Euler(90f, 0f, 0f));
                }

                Material iffMat = CreateFlatWeaponMaterial(isFriendly ? new Color(0.15f, 0.8f, 1f, 1f) : new Color(0.95f, 0.24f, 0.15f, 1f), 0f, 0.2f);
                if (iffMat != null)
                {
                    iffMat.EnableKeyword("_EMISSION");
                    iffMat.SetColor("_EmissionColor", isFriendly ? new Color(0.2f, 1.1f, 1.5f, 1f) : new Color(1.4f, 0.25f, 0.15f, 1f));
                }
                CreatePart("AI_IFFMarker", PrimitiveType.Cube, propRoot.transform, new Vector3(0f, 0.034f, 0.02f), new Vector3(0.012f, 0.009f, 0.024f), iffMat, 0);

                gripPt = CreateSocket("AI_GripPoint", propRoot.transform, new Vector3(0f, -0.045f, -0.06f), Quaternion.identity);
                supportPt = CreateSocket("AI_SupportPoint", propRoot.transform, new Vector3(0f, -0.025f, 0.14f), Quaternion.identity);
            }
            else
            {
                gripPt = propRoot.transform.Find("AI_GripPoint");
                supportPt = propRoot.transform.Find("AI_SupportPoint");
            }

            if (anim == null) return null;

            var mount = new AIWeaponMount
            {
                BodyRoot = bodyRoot,
                WeaponRoot = propRoot.transform,
                GripPoint = gripPt,
                SupportPoint = supportPt,
                RUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm),
                RLower = anim.GetBoneTransform(HumanBodyBones.RightLowerArm),
                RHand = anim.GetBoneTransform(HumanBodyBones.RightHand),
                LUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm),
                LLower = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm),
                LHand = anim.GetBoneTransform(HumanBodyBones.LeftHand),
                RBasis = TwoBoneIKSolver.ComputeHandBasis(anim, isRight: true),
                LBasis = TwoBoneIKSolver.ComputeHandBasis(anim, isRight: false)
            };
            if (mount.RUpper != null) mount.RUpperBind = mount.RUpper.localRotation;
            if (mount.RLower != null) mount.RLowerBind = mount.RLower.localRotation;
            if (mount.LUpper != null) mount.LUpperBind = mount.LUpper.localRotation;
            if (mount.LLower != null) mount.LLowerBind = mount.LLower.localRotation;
            return mount;
        }

        public static void UpdateAIWeaponTwoHandIK(AIWeaponMount mount)
        {
            if (mount == null || mount.WeaponRoot == null || mount.BodyRoot == null || mount.RUpper == null || mount.LUpper == null)
                return;

            mount.RUpper.localRotation = mount.RUpperBind;
            if (mount.RLower != null) mount.RLower.localRotation = mount.RLowerBind;
            mount.LUpper.localRotation = mount.LUpperBind;
            if (mount.LLower != null) mount.LLower.localRotation = mount.LLowerBind;

            Vector3 chestCenter = mount.BodyRoot.position + Vector3.up * 1.32f;
            Vector3 rightPole = chestCenter + mount.BodyRoot.right * 0.45f - mount.BodyRoot.up * 0.35f - mount.BodyRoot.forward * 0.15f;
            Vector3 leftPole = chestCenter - mount.BodyRoot.right * 0.45f - mount.BodyRoot.up * 0.35f - mount.BodyRoot.forward * 0.15f;

            TwoBoneIKSolver.SolveWeaponTwoHandIK(
                mount.RUpper, mount.RLower, mount.RHand, mount.RBasis,
                mount.LUpper, mount.LLower, mount.LHand, mount.LBasis,
                mount.WeaponRoot, mount.GripPoint, mount.SupportPoint,
                rightPole, leftPole, isSidearm: false);
        }

        private static Material CreateFlatWeaponMaterial(Color color, float metallic, float smoothness)
        {
            Material mat = CreateWeaponMaterial(color, metallic, smoothness);
            if (mat != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
                if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }
            return mat;
        }

        private static Shader ResolveDefaultShader(Material overrideBaseMat = null)
        {
            if (overrideBaseMat != null && overrideBaseMat.shader != null)
                return overrideBaseMat.shader;
            var resMat = Resources.Load<Material>("Materials/Tac_WeaponBase");
            if (resMat != null && resMat.shader != null)
                return resMat.shader;
            return Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Sprites/Default");
        }

        private static Material CreateWeaponMaterial(Color color, float metallic, float smoothness)
        {
            if (_urpLit == null)
                _urpLit = ResolveDefaultShader();
            if (_urpLit == null) return null;
            var baseMat = Resources.Load<Material>("Materials/Tac_WeaponBase");
            var mat = baseMat != null ? new Material(baseMat) : new Material(_urpLit);
            mat.color = color;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            return mat;
        }

        private static GameObject CreatePart(string name, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat, int layer, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            if (layer >= 0) go.layer = layer;
            var rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                if (mat != null) rend.sharedMaterial = mat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        private static Transform CreateSocket(string name, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            return go.transform;
        }
    }
}
