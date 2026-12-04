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

        public static WeaponViewInstance BuildView(WeaponConfig cfg, Transform parent, Material muzzleFlashMat = null)
        {
            if (_urpLit == null)
                _urpLit = ResolveDefaultShader();

            var root = new GameObject($"Weapon_{cfg.displayName}");
            root.transform.SetParent(parent, false);
            int weaponLayer = LayerMask.NameToLayer("Weapon");
            if (weaponLayer >= 0) root.layer = weaponLayer;

            Material bodyMat = CreateWeaponMaterial(cfg.primaryColor, 0.45f, 0.45f);
            Material accentMat = CreateWeaponMaterial(cfg.accentColor, 0.65f, 0.55f);

            // Receiver
            CreatePart("Receiver", PrimitiveType.Cube, root.transform,
                new Vector3(0f, 0.01f, 0f),
                new Vector3(0.036f, 0.048f, cfg.receiverLength),
                bodyMat, weaponLayer);

            // Barrel / Handguard
            float barrelZ = cfg.receiverLength * 0.5f + cfg.barrelLength * 0.5f;
            CreatePart("Barrel", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.02f, barrelZ),
                new Vector3(0.016f, cfg.barrelLength * 0.5f, 0.016f),
                accentMat, weaponLayer, Quaternion.Euler(90f, 0f, 0f));

            if (cfg.category != WeaponCategory.Sidearm)
            {
                // Handguard shroud
                CreatePart("Handguard", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, 0.014f, cfg.receiverLength * 0.45f + cfg.barrelLength * 0.3f),
                    new Vector3(0.040f, 0.042f, cfg.barrelLength * 0.68f),
                    accentMat, weaponLayer);

                // Stock
                CreatePart("Stock", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, 0.002f, -cfg.receiverLength * 0.5f - 0.11f),
                    new Vector3(0.028f, 0.065f, 0.22f),
                    bodyMat, weaponLayer);
            }

            // Pistol grip mesh
            CreatePart("PistolGripMesh", PrimitiveType.Cube, root.transform,
                cfg.gripLocalPos + new Vector3(0f, 0.015f, 0f),
                new Vector3(0.028f, 0.085f, 0.038f),
                bodyMat, weaponLayer, Quaternion.Euler(14f, 0f, 0f));

            // Magazine mesh
            Vector3 magPos = cfg.category == WeaponCategory.Sidearm
                ? cfg.gripLocalPos + new Vector3(0f, -0.01f, 0f)
                : new Vector3(0f, -0.06f, 0.03f);
            CreatePart("Magazine", PrimitiveType.Cube, root.transform,
                magPos,
                new Vector3(0.022f, cfg.category == WeaponCategory.Shotgun ? 0.03f : 0.11f, 0.042f),
                accentMat, weaponLayer, Quaternion.Euler(8f, 0f, 0f));

            // Optic housing (open sight window around sightLocalPos so ADS view is unobstructed)
            if (cfg.opticType != OpticType.Iron)
            {
                float opticLen = cfg.opticType == OpticType.Magnified2x ? 0.13f : 0.055f;
                // Low rail mount base well below SightPoint Y
                CreatePart("OpticBaseMount", PrimitiveType.Cube, root.transform,
                    cfg.sightLocalPos + new Vector3(0f, -0.017f, 0f),
                    new Vector3(0.032f, 0.008f, opticLen),
                    bodyMat, weaponLayer);
                // Open hood side posts + top bridge framing the clear sight window
                CreatePart("OpticPost_L", PrimitiveType.Cube, root.transform,
                    cfg.sightLocalPos + new Vector3(-0.014f, 0f, 0f),
                    new Vector3(0.004f, 0.026f, opticLen * 0.72f),
                    bodyMat, weaponLayer);
                CreatePart("OpticPost_R", PrimitiveType.Cube, root.transform,
                    cfg.sightLocalPos + new Vector3(0.014f, 0f, 0f),
                    new Vector3(0.004f, 0.026f, opticLen * 0.72f),
                    bodyMat, weaponLayer);
                CreatePart("OpticHood_Top", PrimitiveType.Cube, root.transform,
                    cfg.sightLocalPos + new Vector3(0f, 0.014f, 0f),
                    new Vector3(0.032f, 0.004f, opticLen * 0.72f),
                    bodyMat, weaponLayer);

                Material reticleMat = CreateWeaponMaterial(new Color(0.95f, 0.22f, 0.15f, 1f), 0f, 0.2f);
                if (reticleMat != null)
                {
                    reticleMat.EnableKeyword("_EMISSION");
                    reticleMat.SetColor("_EmissionColor", new Color(1.8f, 0.28f, 0.18f, 1f));
                }
                CreatePart("OpticReticleDot", PrimitiveType.Sphere, root.transform,
                    cfg.sightLocalPos,
                    new Vector3(0.0024f, 0.0024f, 0.0024f),
                    reticleMat, weaponLayer);
            }
            else
            {
                CreatePart("FrontSightPost", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, cfg.sightLocalPos.y - 0.002f, cfg.receiverLength * 0.45f),
                    new Vector3(0.004f, 0.012f, 0.007f),
                    accentMat, weaponLayer);
                CreatePart("RearSight_L", PrimitiveType.Cube, root.transform,
                    new Vector3(-0.008f, cfg.sightLocalPos.y, -cfg.receiverLength * 0.42f),
                    new Vector3(0.004f, 0.011f, 0.006f),
                    accentMat, weaponLayer);
                CreatePart("RearSight_R", PrimitiveType.Cube, root.transform,
                    new Vector3(0.008f, cfg.sightLocalPos.y, -cfg.receiverLength * 0.42f),
                    new Vector3(0.004f, 0.011f, 0.006f),
                    accentMat, weaponLayer);
            }

            // Suppressor mesh (attached at muzzle)
            GameObject suppGo = CreatePart("Suppressor", PrimitiveType.Cylinder, root.transform,
                cfg.muzzleLocalPos + new Vector3(0f, 0f, 0.07f),
                new Vector3(0.028f, 0.07f, 0.028f),
                bodyMat, weaponLayer, Quaternion.Euler(90f, 0f, 0f));
            suppGo.SetActive(cfg.supportsSuppressor && cfg.startSuppressed);

            // IK & Aim sockets (zero-scale / empty transforms)
            Transform gripPt = CreateSocket("GripPoint", root.transform, cfg.gripLocalPos, Quaternion.Euler(78f, 0f, -8f));
            Transform supportPt = CreateSocket("SupportPoint", root.transform, cfg.supportLocalPos, Quaternion.Euler(72f, 18f, 12f));
            Transform sightPt = CreateSocket("SightPoint", root.transform, cfg.sightLocalPos, Quaternion.identity);
            Transform muzzlePt = CreateSocket("MuzzlePoint", root.transform, cfg.muzzleLocalPos, Quaternion.identity);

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

            return new WeaponViewInstance
            {
                Root = root,
                GripPoint = gripPt,
                SupportPoint = supportPt,
                SightPoint = sightPt,
                MuzzlePoint = muzzlePt,
                SuppressorObject = suppGo,
                MuzzleFlashRenderer = flashRend,
                MuzzleLight = light
            };
        }

        public static GameObject BuildAIWeaponProp(Transform handBone, bool isFriendly)
        {
            if (handBone == null) return null;
            if (_urpLit == null)
                _urpLit = ResolveDefaultShader();

            var propRoot = new GameObject("AI_CarbineProp");
            propRoot.transform.SetParent(handBone, false);
            propRoot.transform.localPosition = new Vector3(0f, 0.03f, 0.04f);
            propRoot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            Material bodyMat = CreateWeaponMaterial(new Color(0.14f, 0.15f, 0.16f, 1f), 0.45f, 0.4f);
            CreatePart("AI_Receiver", PrimitiveType.Cube, propRoot.transform, Vector3.zero, new Vector3(0.04f, 0.06f, 0.36f), bodyMat, 0);
            CreatePart("AI_Barrel", PrimitiveType.Cylinder, propRoot.transform, new Vector3(0f, 0.01f, 0.28f), new Vector3(0.018f, 0.15f, 0.018f), bodyMat, 0, Quaternion.Euler(90f, 0f, 0f));

            Material iffMat = CreateWeaponMaterial(isFriendly ? new Color(0.15f, 0.8f, 1f, 1f) : new Color(0.95f, 0.24f, 0.15f, 1f), 0f, 0.2f);
            if (iffMat != null)
            {
                iffMat.EnableKeyword("_EMISSION");
                iffMat.SetColor("_EmissionColor", isFriendly ? new Color(0.2f, 1.1f, 1.5f, 1f) : new Color(1.4f, 0.25f, 0.15f, 1f));
            }
            CreatePart("AI_IFFMarker", PrimitiveType.Cube, propRoot.transform, new Vector3(0f, 0.04f, 0.02f), new Vector3(0.018f, 0.014f, 0.04f), iffMat, 0);

            return propRoot;
        }

        private static Shader ResolveDefaultShader()
        {
            return Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Sprites/Default");
        }

        private static Material CreateWeaponMaterial(Color color, float metallic, float smoothness)
        {
            if (_urpLit == null) return null;
            var mat = new Material(_urpLit);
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
            Object.Destroy(go.GetComponent<Collider>());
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
