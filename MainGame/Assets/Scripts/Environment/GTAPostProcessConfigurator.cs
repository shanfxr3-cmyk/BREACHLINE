using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GTA.Mobile
{
    /// <summary>
    /// Ensures console-grade URP Post-Processing (ACES Filmic, Lens Dirt Bloom, Chromatic Aberration,
    /// Film Grain, Vignette, Color Adjustments), Trilight golden-hour ambient bounce lighting,
    /// atmospheric fog, and live runtime ReflectionProbe capture are active without dark/unbaked blacks.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Volume))]
    public class GTAPostProcessConfigurator : MonoBehaviour
    {
        [SerializeField] private Texture lensDirtTexture;
        [SerializeField] private bool applyGoldenHourFog = true;

        private GraphicsTier _activeTier = GraphicsTier.High;

        private void OnEnable()
        {
            SyncTierFromController();
            ApplySettings();
        }

        private void Start()
        {
            SyncTierFromController();
            ApplySettings();
            if (Application.isPlaying && _activeTier != GraphicsTier.Low)
                StartCoroutine(RefreshReflectionProbesNextFrame());
        }

        public void ApplyTier(GraphicsTier tier)
        {
            _activeTier = tier;
            ApplySettings();
        }

        private void SyncTierFromController()
        {
            if (QualityTierController.Instance != null)
                _activeTier = QualityTierController.Instance.CurrentTier;
            else if (Application.isPlaying && Application.isMobilePlatform)
                _activeTier = GraphicsTier.Low;
        }

        private IEnumerator RefreshReflectionProbesNextFrame()
        {
            yield return null;
            if (_activeTier == GraphicsTier.Low) yield break;
            DynamicGI.UpdateEnvironment();
            var probes = FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            foreach (var probe in probes)
            {
                if (probe == null) continue;
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                probe.RenderProbe();
            }
        }

        public void ApplySettings()
        {
            bool enableBloom = true;
            bool highBloom = _activeTier != GraphicsTier.Low;
            bool enableCaAndGrain = _activeTier != GraphicsTier.Low;
            bool enableVignette = true;

            var volume = GetComponent<Volume>();
            if (volume != null)
            {
                volume.isGlobal = true;
                VolumeProfile profile = Application.isPlaying ? volume.profile : volume.sharedProfile;
                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<VolumeProfile>();
                    if (Application.isPlaying)
                        volume.profile = profile;
                    else
                        volume.sharedProfile = profile;
                }

                if (!profile.TryGet(out Tonemapping tonemapping))
                    tonemapping = profile.Add<Tonemapping>(true);
                tonemapping.active = true;
                tonemapping.mode.Override(TonemappingMode.ACES);

                if (!profile.TryGet(out Bloom bloom))
                    bloom = profile.Add<Bloom>(true);
                bloom.active = enableBloom;
                bloom.threshold.Override(0.95f);
                bloom.intensity.Override(highBloom ? 0.55f : 0.40f);
                bloom.scatter.Override(0.68f);
                bloom.highQualityFiltering.Override(highBloom);
                if (highBloom && lensDirtTexture != null)
                {
                    bloom.dirtTexture.Override(lensDirtTexture);
                    bloom.dirtIntensity.Override(1.5f);
                }
                else
                {
                    bloom.dirtIntensity.Override(0f);
                }

                if (!profile.TryGet(out ChromaticAberration ca))
                    ca = profile.Add<ChromaticAberration>(true);
                ca.active = enableCaAndGrain;
                ca.intensity.Override(0.045f);

                if (!profile.TryGet(out FilmGrain grain))
                    grain = profile.Add<FilmGrain>(true);
                grain.active = enableCaAndGrain;
                grain.type.Override(FilmGrainLookup.Medium3);
                grain.intensity.Override(0.12f);
                grain.response.Override(0.8f);

                if (!profile.TryGet(out Vignette vignette))
                    vignette = profile.Add<Vignette>(true);
                vignette.active = enableVignette;
                vignette.intensity.Override(0.14f);
                vignette.smoothness.Override(0.45f);
                vignette.rounded.Override(true);

                if (!profile.TryGet(out SplitToning split))
                    split = profile.Add<SplitToning>(true);
                split.active = true;
                split.shadows.Override(new Color(0.86f, 0.92f, 0.98f, 1f));
                split.highlights.Override(new Color(1.06f, 0.96f, 0.82f, 1f));
                split.balance.Override(-10f);

                if (!profile.TryGet(out ColorAdjustments colorAdj))
                    colorAdj = profile.Add<ColorAdjustments>(true);
                colorAdj.active = true;
                colorAdj.postExposure.Override(0.55f);
                colorAdj.contrast.Override(10f);
                colorAdj.saturation.Override(12f);
                colorAdj.colorFilter.Override(new Color(1.03f, 0.99f, 0.94f, 1f));
            }

            // Guarantee bright indirect lighting even when running without pre-baked lightmaps
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.78f, 1.0f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.95f, 0.74f, 0.52f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.34f, 0.32f, 1f);
            RenderSettings.ambientIntensity = 1.25f;
            DynamicGI.UpdateEnvironment();

            if (applyGoldenHourFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.86f, 0.68f, 0.50f, 1f);
                RenderSettings.fogDensity = 0.0042f;
            }
        }
    }
}
