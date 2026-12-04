using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GTA.Mobile
{
    /// <summary>
    /// Ensures console-grade URP Post-Processing (ACES Filmic, Lens Dirt Bloom, Chromatic Aberration,
    /// Film Grain, Vignette, Color Adjustments) and golden-hour atmospheric fog are active.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Volume))]
    public class GTAPostProcessConfigurator : MonoBehaviour
    {
        [SerializeField] private Texture lensDirtTexture;
        [SerializeField] private bool applyGoldenHourFog = true;

        private void OnEnable()
        {
            ApplySettings();
        }

        public void ApplySettings()
        {
            var volume = GetComponent<Volume>();
            if (volume == null) return;

            volume.isGlobal = true;
            VolumeProfile profile = volume.sharedProfile;
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                volume.sharedProfile = profile;
            }

            if (!profile.TryGet(out Tonemapping tonemapping))
                tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.active = true;
            tonemapping.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out Bloom bloom))
                bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.72f);
            bloom.highQualityFiltering.Override(true);
            if (lensDirtTexture != null)
            {
                bloom.dirtTexture.Override(lensDirtTexture);
                bloom.dirtIntensity.Override(2.2f);
            }

            if (!profile.TryGet(out ChromaticAberration ca))
                ca = profile.Add<ChromaticAberration>(true);
            ca.active = true;
            ca.intensity.Override(0.065f);

            if (!profile.TryGet(out FilmGrain grain))
                grain = profile.Add<FilmGrain>(true);
            grain.active = true;
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.22f);
            grain.response.Override(0.8f);

            if (!profile.TryGet(out Vignette vignette))
                vignette = profile.Add<Vignette>(true);
            vignette.active = true;
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.35f);
            vignette.rounded.Override(true);

            if (!profile.TryGet(out ColorAdjustments colorAdj))
                colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.active = true;
            colorAdj.postExposure.Override(0.15f);
            colorAdj.contrast.Override(18f);
            colorAdj.saturation.Override(12f);
            colorAdj.colorFilter.Override(new Color(1.03f, 0.98f, 0.92f, 1f));

            if (applyGoldenHourFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.78f, 0.56f, 0.39f, 1f);
                RenderSettings.fogDensity = 0.0075f;
            }
        }
    }
}
