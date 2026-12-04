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
                _urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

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

            // Optic housing
            if (cfg.opticType != OpticType.Iron)
            {
                float opticLen = cfg.opticType == OpticType.Magnified2x ? 0.14f : 0.065f;
                CreatePart("OpticHousing", PrimitiveType.Cube, root.transform,
                    cfg.sightLocalPos + new Vector3(0f, -0.012f, 0f),
                    new Vector3(0.032f, 0.028f, opticLen),
                    bodyMat, weaponLayer);

                Material reticleMat = CreateWeaponMaterial(new Color(0.95f, 0.22f, 0.15f, 1f), 0f, 0.2f);
                reticleMat.EnableKeyword("_EMISSION");
                reticleMat.SetColor("_EmissionColor", new Color(1.8f, 0.28f, 0.18f, 1f));
                CreatePart("OpticReticleDot", PrimitiveType.Sphere, root.transform,
                    cfg.sightLocalPos,
                    new Vector3(0.003f, 0.003f, 0.003f),
                    reticleMat, weaponLayer);
            }
            else
            {
                CreatePart("FrontSightPost", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, 0.042f, cfg.receiverLength * 0.48f),
                    new Vector3(0.005f, 0.012f, 0.008f),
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

        private static Material CreateWeaponMaterial(Color color, float metallic, float smoothness)
        {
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
                rend.sharedMaterial = mat;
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
