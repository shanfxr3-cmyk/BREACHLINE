using UnityEngine;
using UnityEngine.Rendering;
using GTA.Mobile;
using GraphicsTier = GTA.Mobile.GraphicsTier;

namespace TacticalFPS
{
    /// <summary>
    /// PC-class mobile-friendly volumetric atmosphere controller active on ALL quality tiers:
    /// - Angled crepuscular sun-ray shafts aligned parallel to the directional sun
    /// - Low-lying valley & creek mist sheets using Fresnel-faded procedural shader
    /// - Floating golden-hour forest dust motes following the player with near-zero GPU cost
    /// - Spherical small-foliage layer culling + terrain LOD tuning for smooth Adreno 618 30 FPS
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class VolumetricAtmosphere : MonoBehaviour
    {
        public const int UndergrowthLayer = 10; // StreetProp slot reused cleanly for small foliage culling

        [SerializeField] private Vector3 valleyCenter = new Vector3(-252.25f, 103.8f, -201.17f);

        private static VolumetricAtmosphere _instance;
        private Camera _cam;
        private Transform _dustAnchor;
        private GameObject _beamsRoot;
        private GameObject _mistRoot;
        private Material _sunBeamMat;
        private Material _mistMat;
        private Mesh _beamMesh;
        private Mesh _mistQuadMesh;
        private float _nextFollowTime;

        private readonly float[] _layerCulls = new float[32];

        public void ConfigureCenter(Vector3 center) => valleyCenter = center;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsurePresent()
        {
            if (_instance != null) return;
            var existing = FindFirstObjectByType<VolumetricAtmosphere>();
            if (existing != null)
            {
                _instance = existing;
                return;
            }

            if (RenderSettings.sun == null) return;
            var go = new GameObject("VolumetricAtmosphere");
            go.AddComponent<VolumetricAtmosphere>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private void Start()
        {
            BuildVolumetricVisuals();
            ApplyTierTuning(QualityTierController.Instance != null ? QualityTierController.Instance.CurrentTier : GraphicsTier.Low);
            if (QualityTierController.Instance != null)
                QualityTierController.Instance.OnTierChanged += ApplyTierTuning;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            if (QualityTierController.Instance != null)
                QualityTierController.Instance.OnTierChanged -= ApplyTierTuning;
            if (_sunBeamMat != null) Destroy(_sunBeamMat);
            if (_mistMat != null) Destroy(_mistMat);
            if (_beamMesh != null) Destroy(_beamMesh);
            if (_mistQuadMesh != null) Destroy(_mistQuadMesh);
        }

        private void Update()
        {
            if (_dustAnchor == null || Time.time < _nextFollowTime) return;
            _nextFollowTime = Time.time + 0.45f;
            if (_cam == null) _cam = Camera.main;
            if (_cam != null)
                _dustAnchor.position = _cam.transform.position + _cam.transform.forward * 7f;
        }

        public void ApplyTierTuning(GraphicsTier tier)
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam != null)
            {
                float undergrowthDist = tier == GraphicsTier.Low ? 42f : (tier == GraphicsTier.Medium ? 60f : 82f);
                for (int i = 0; i < 32; i++) _layerCulls[i] = 0f;
                _layerCulls[UndergrowthLayer] = undergrowthDist;
                _cam.layerCullDistances = _layerCulls;
                _cam.layerCullSpherical = true;
                _cam.farClipPlane = tier == GraphicsTier.Low ? 250f : (tier == GraphicsTier.Medium ? 300f : 360f);
            }

            Terrain terr = Terrain.activeTerrain;
            if (terr != null)
            {
                terr.heightmapPixelError = tier == GraphicsTier.Low ? 16f : (tier == GraphicsTier.Medium ? 10f : 5f);
                terr.basemapDistance = tier == GraphicsTier.Low ? 78f : (tier == GraphicsTier.Medium ? 125f : 200f);
            }

            // Volumetric beams & mist stay enabled on ALL tiers including Low!
            if (_beamsRoot != null) _beamsRoot.SetActive(true);
            if (_mistRoot != null) _mistRoot.SetActive(true);
        }

        private void BuildVolumetricVisuals()
        {
            Shader beamShader = Shader.Find("GTA/VolumetricBeam");
            if (beamShader == null) return;

            _sunBeamMat = new Material(beamShader) { enableInstancing = true };
            _sunBeamMat.SetColor("_BaseColor", new Color(1.0f, 0.90f, 0.66f, 0.115f));
            _sunBeamMat.SetFloat("_FresnelPower", 2.4f);
            _sunBeamMat.SetFloat("_NearFade", 2.6f);
            _sunBeamMat.SetFloat("_NoiseScale", 2.6f);
            _sunBeamMat.SetFloat("_ScrollSpeed", 0.14f);
            _sunBeamMat.SetFloat("_IsMist", 0f);
            _sunBeamMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            _sunBeamMat.SetFloat("_DstBlend", (float)BlendMode.One);

            _mistMat = new Material(beamShader) { enableInstancing = true };
            _mistMat.SetColor("_BaseColor", new Color(0.72f, 0.80f, 0.78f, 0.16f));
            _mistMat.SetFloat("_FresnelPower", 1.35f);
            _mistMat.SetFloat("_NearFade", 2.8f);
            _mistMat.SetFloat("_NoiseScale", 2.2f);
            _mistMat.SetFloat("_ScrollSpeed", 0.08f);
            _mistMat.SetFloat("_IsMist", 1f);
            _mistMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            _mistMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);

            _beamMesh = CreateTaperedBeamMesh(segments: 10);
            _mistQuadMesh = CreateQuadMesh();

            Vector3 sunDir = RenderSettings.sun != null
                ? RenderSettings.sun.transform.forward
                : Quaternion.Euler(34f, -38f, 0f) * Vector3.forward;

            // Align beam local -Y along sunray direction so rays stream downward through pine canopy
            Quaternion beamRot = Quaternion.FromToRotation(Vector3.down, sunDir.normalized);

            _beamsRoot = new GameObject("VolumetricSunBeams");
            _beamsRoot.transform.SetParent(transform, false);

            var rayOffsets = new[]
            {
                new Vector4(-14f, 0f, 10f, 1.0f),
                new Vector4(4f, 0f, 8f, 1.25f),
                new Vector4(-8f, 0f, 22f, 1.15f),
                new Vector4(11f, 0f, 20f, 0.95f),
                new Vector4(-22f, 0f, 28f, 1.10f),
                new Vector4(0f, 0f, 34f, 1.35f),
                new Vector4(16f, 0f, 36f, 1.05f),
                new Vector4(-12f, 0f, 44f, 1.20f),
                new Vector4(7f, 0f, 49f, 1.30f),
                new Vector4(-26f, 0f, 14f, 1.00f),
                new Vector4(21f, 0f, 28f, 1.10f),
                new Vector4(2f, 0f, -4f, 0.95f)
            };

            Terrain terrain = Terrain.activeTerrain;
            float baseGroundY = valleyCenter.y;

            for (int i = 0; i < rayOffsets.Length; i++)
            {
                Vector4 o = rayOffsets[i];
                float wx = valleyCenter.x + o.x;
                float wz = valleyCenter.z + o.z;
                float gy = terrain != null ? terrain.SampleHeight(new Vector3(wx, 0f, wz)) + terrain.transform.position.y : baseGroundY;

                var beamGo = new GameObject($"SunBeam_{i}");
                beamGo.transform.SetParent(_beamsRoot.transform, false);
                beamGo.transform.rotation = beamRot;
                beamGo.transform.position = new Vector3(wx, gy + 1.5f, wz) - sunDir.normalized * 13f;
                float radius = 3.2f * o.w;
                beamGo.transform.localScale = new Vector3(radius, 28f, radius);

                beamGo.AddComponent<MeshFilter>().sharedMesh = _beamMesh;
                var mr = beamGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _sunBeamMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            _mistRoot = new GameObject("ValleyMistSheets");
            _mistRoot.transform.SetParent(transform, false);

            var mistOffsets = new[]
            {
                new Vector3(-6f, 0.8f, 12f),
                new Vector3(8f, 0.9f, 18f),
                new Vector3(-16f, 1.1f, 26f),
                new Vector3(2f, 0.8f, 29f),
                new Vector3(14f, 1.0f, 38f),
                new Vector3(-9f, 0.9f, 42f),
                new Vector3(6f, 1.0f, 52f),
                new Vector3(-20f, 1.2f, 16f)
            };

            for (int i = 0; i < mistOffsets.Length; i++)
            {
                Vector3 o = mistOffsets[i];
                float wx = valleyCenter.x + o.x;
                float wz = valleyCenter.z + o.z;
                float gy = terrain != null ? terrain.SampleHeight(new Vector3(wx, 0f, wz)) + terrain.transform.position.y : baseGroundY;

                var mistGo = new GameObject($"MistLayer_{i}");
                mistGo.transform.SetParent(_mistRoot.transform, false);
                mistGo.transform.position = new Vector3(wx, gy + o.y, wz);
                mistGo.transform.rotation = Quaternion.Euler(90f + RandomPitch(i), i * 37f, 0f);
                float sz = 16f + (i % 3) * 4f;
                mistGo.transform.localScale = new Vector3(sz, sz, 1f);

                mistGo.AddComponent<MeshFilter>().sharedMesh = _mistQuadMesh;
                var mr = mistGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _mistMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            BuildFloatingDustParticles();
        }

        private static float RandomPitch(int idx) => ((idx % 2 == 0) ? 1f : -1f) * 3.5f;

        private void BuildFloatingDustParticles()
        {
            var anchor = new GameObject("ForestDustMotes");
            anchor.transform.SetParent(transform, false);
            anchor.transform.position = valleyCenter + Vector3.up * 2f;
            _dustAnchor = anchor.transform;

            var ps = anchor.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.065f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.94f, 0.78f, 0.38f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 38;

            var emission = ps.emission;
            emission.rateOverTime = 7f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(14f, 5f, 14f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.95f, 0.8f), 0f), new GradientColorKey(new Color(1f, 0.95f, 0.8f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.25f), new GradientAlphaKey(0.45f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            var psr = anchor.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                Material spark = Resources.Load<Material>("Materials/Tac_DustParticle");
                if (spark == null)
                {
                    Shader pShader = Shader.Find("GTA/VolumetricBeam")
                        ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Particles/Standard Unlit");
                    if (pShader != null)
                    {
                        spark = new Material(pShader) { enableInstancing = true };
                        spark.SetColor("_BaseColor", new Color(1.0f, 0.94f, 0.78f, 0.42f));
                        if (spark.HasProperty("_IsMist"))
                        {
                            spark.SetFloat("_IsMist", 1f);
                            spark.SetFloat("_FresnelPower", 1.0f);
                            spark.SetFloat("_NearFade", 1.2f);
                            spark.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                            spark.SetFloat("_DstBlend", (float)BlendMode.One);
                        }
                        else
                        {
                            spark.SetFloat("_Surface", 1f);
                        }
                    }
                }
                if (spark != null) psr.sharedMaterial = spark;
            }
        }

        private static Mesh CreateTaperedBeamMesh(int segments)
        {
            var mesh = new Mesh { name = "VolumetricBeamCone" };
            int vCount = (segments + 1) * 2;
            var verts = new Vector3[vCount];
            var norms = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segments * 6];

            const float topR = 0.42f;
            const float botR = 1.0f;

            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float ang = u * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                Vector3 n = new Vector3(c, 0f, s).normalized;

                int topIdx = i * 2;
                int botIdx = topIdx + 1;
                verts[topIdx] = new Vector3(c * topR, 0.5f, s * topR);
                verts[botIdx] = new Vector3(c * botR, -0.5f, s * botR);
                norms[topIdx] = n;
                norms[botIdx] = n;
                uvs[topIdx] = new Vector2(u, 0f);
                uvs[botIdx] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int i0 = i * 2;
                int i1 = i0 + 1;
                int i2 = i0 + 2;
                int i3 = i0 + 3;
                tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                tris[ti++] = i2; tris[ti++] = i3; tris[ti++] = i1;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateQuadMesh()
        {
            var mesh = new Mesh { name = "VolumetricMistQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f)
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
