using System.Collections.Generic;
using UnityEngine;

namespace TacticalFPS
{
    /// <summary>
    /// Positional 3D tactical audio manager combining real imported .wav clips with
    /// 44.1 kHz multi-stage ballistic thump/crack synthesis (zero robotic sine beeps).
    /// </summary>
    public class TacticalAudioManager : MonoBehaviour
    {
        [Header("Pre-Imported Clips")]
        [SerializeField] private AudioClip[] stoneFootstepClips;
        [SerializeField] private AudioClip pistolFireClip;
        [SerializeField] private AudioClip rifleFireClip;
        [SerializeField] private AudioClip shotgunFireClip;
        [SerializeField] private AudioClip reloadClip;
        [SerializeField] private AudioClip impactClip;

        private const int PoolSize = 20;
        private readonly List<AudioSource> _pool = new List<AudioSource>(PoolSize);
        private int _poolCursor;

        private AudioClip _suppressedCrackClip;
        private AudioClip _rifleCrackClip;
        private AudioClip _shotgunBlastClip;
        private AudioClip _subThumpClip;
        private AudioClip _metalStepClip;
        private AudioClip _woodStepClip;
        private AudioClip _gravelStepClip;
        private AudioClip _fallbackStoneStepClip;
        private AudioClip _fallbackReloadClip;
        private AudioClip _fallbackImpactClip;

        private LayerMask _surfaceMask = ~0;
        private Camera _cachedListenerCam;
        private AudioSource _ui2DSource;
        private AudioClip _uiClickClip;
        private float _sfxScale = 1f;
        private float _voiceScale = 1f;
        private float _ambientScale = 1f;
        private bool _radioFilterEnabled = true;

        public float SfxScale => _sfxScale;
        public float VoiceScale => _voiceScale;
        public float AmbientScale => _ambientScale;
        public bool RadioFilterEnabled => _radioFilterEnabled;

        public void ApplyAudioSettings(float sfx, float vo, float ambient, bool radioFilter)
        {
            _sfxScale = Mathf.Clamp01(sfx);
            _voiceScale = Mathf.Clamp01(vo);
            _ambientScale = Mathf.Clamp01(ambient);
            _radioFilterEnabled = radioFilter;
        }

        private void Awake()
        {
            _surfaceMask &= ~LayerMask.GetMask("Player", "Weapon", "Ignore Raycast", "UI");
            BuildAudioPool();
            SynthesizeLayeredClips();
            BuildUISource();
        }

        private void BuildUISource()
        {
            var go = new GameObject("Audio2D_UI");
            go.transform.SetParent(transform, false);
            _ui2DSource = go.AddComponent<AudioSource>();
            _ui2DSource.playOnAwake = false;
            _ui2DSource.spatialBlend = 0f;
            _uiClickClip = CreateBallisticThumpClip("SFX_UIClick", 0.045f, startHz: 780f, endHz: 240f, gain: 0.24f);
        }

        public void PlayUIClick(float pitch = 1.0f)
        {
            if (_ui2DSource == null || _uiClickClip == null) return;
            _ui2DSource.pitch = pitch;
            _ui2DSource.volume = 0.42f * _sfxScale;
            _ui2DSource.PlayOneShot(_uiClickClip);
        }

        private void BuildAudioPool()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject($"Audio3D_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = 1.8f;
                src.maxDistance = 54f;
                src.dopplerLevel = 0f;
                _pool.Add(src);
            }
        }

        private void SynthesizeLayeredClips()
        {
            _subThumpClip = CreateBallisticThumpClip("SFX_SubThump", 0.14f, startHz: 145f, endHz: 36f, gain: 0.78f);
            _suppressedCrackClip = CreateGunshotBodyClip("SFX_Suppressed", 0.095f, punchHz: 110f, decay: 42f, brightness: 0.18f, slapGain: 0.04f);
            _rifleCrackClip = CreateGunshotBodyClip("SFX_RifleBody", 0.24f, punchHz: 135f, decay: 18f, brightness: 0.34f, slapGain: 0.16f);
            _shotgunBlastClip = CreateGunshotBodyClip("SFX_ShotgunBody", 0.32f, punchHz: 95f, decay: 12f, brightness: 0.28f, slapGain: 0.22f);

            _metalStepClip = CreateFootstepCrunchClip("SFX_StepMetal", 0.075f, thudHz: 95f, brightness: 0.42f);
            _woodStepClip = CreateFootstepCrunchClip("SFX_StepWood", 0.075f, thudHz: 75f, brightness: 0.24f);
            _gravelStepClip = CreateFootstepCrunchClip("SFX_StepGravel", 0.085f, thudHz: 62f, brightness: 0.38f);
            _fallbackStoneStepClip = CreateFootstepCrunchClip("SFX_StepStone", 0.070f, thudHz: 68f, brightness: 0.20f);
            _fallbackReloadClip = CreateMechanicalReloadClip("SFX_ReloadMech");
            _fallbackImpactClip = CreateGunshotBodyClip("SFX_Impact", 0.065f, punchHz: 180f, decay: 55f, brightness: 0.45f, slapGain: 0f);
        }

        public void PlayGunshot(Vector3 position, WeaponCategory category, bool suppressed)
        {
            if (suppressed)
            {
                // Tight pneumatic thump + muted bolt snap
                float pitch = category == WeaponCategory.Marksman ? 0.86f : Random.Range(0.95f, 1.05f);
                PlayAt(_suppressedCrackClip, position, 0.50f, pitch, maxDist: 20f);
                if (pistolFireClip != null)
                    PlayAt(pistolFireClip, position, 0.16f, pitch * 1.32f, maxDist: 16f);
                return;
            }

            float varPitch = Random.Range(0.96f, 1.04f);
            switch (category)
            {
                case WeaponCategory.Shotgun:
                    PlayAt(shotgunFireClip != null ? shotgunFireClip : _shotgunBlastClip, position, 0.90f, varPitch * 0.96f, maxDist: 56f);
                    PlayAt(_subThumpClip, position, 0.65f, 0.68f * varPitch, maxDist: 52f);
                    break;

                case WeaponCategory.Marksman:
                    PlayAt(rifleFireClip != null ? rifleFireClip : _rifleCrackClip, position, 0.88f, 0.84f * varPitch, maxDist: 60f);
                    PlayAt(_subThumpClip, position, 0.70f, 0.72f * varPitch, maxDist: 56f);
                    break;

                case WeaponCategory.Carbine:
                    PlayAt(rifleFireClip != null ? rifleFireClip : _rifleCrackClip, position, 0.80f, varPitch, maxDist: 52f);
                    PlayAt(_subThumpClip, position, 0.60f, 0.88f * varPitch, maxDist: 48f);
                    break;

                case WeaponCategory.SMG:
                    PlayAt(pistolFireClip != null ? pistolFireClip : _rifleCrackClip, position, 0.68f, 1.18f * varPitch, maxDist: 42f);
                    PlayAt(_subThumpClip, position, 0.45f, 1.12f * varPitch, maxDist: 36f);
                    break;

                default: // Sidearm
                    if (pistolFireClip != null)
                    {
                        PlayAt(pistolFireClip, position, 0.84f, varPitch, maxDist: 44f);
                        PlayAt(_subThumpClip, position, 0.48f, varPitch, maxDist: 38f);
                    }
                    else
                    {
                        PlayAt(_rifleCrackClip, position, 0.75f, 1.10f * varPitch, maxDist: 44f);
                    }
                    break;
            }
        }

        public void PlayFootstep(Vector3 position, bool isSprint)
        {
            SurfaceMaterial surf = SurfaceMaterial.Concrete;
            if (Physics.Raycast(position + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 1.6f, _surfaceMask, QueryTriggerInteraction.Ignore))
            {
                var tag = hit.collider.GetComponent<SurfaceTag>();
                if (tag != null) surf = tag.MaterialType;
            }

            AudioClip clip;
            float pitch = Random.Range(0.90f, 1.08f);
            bool hasStoneWav = stoneFootstepClips != null && stoneFootstepClips.Length > 0;
            AudioClip stoneWav = hasStoneWav ? stoneFootstepClips[Random.Range(0, stoneFootstepClips.Length)] : _fallbackStoneStepClip;

            switch (surf)
            {
                case SurfaceMaterial.Metal:
                    clip = stoneWav;
                    PlayAt(_metalStepClip, position, isSprint ? 0.30f : 0.20f, pitch * 1.15f, maxDist: 16f);
                    break;
                case SurfaceMaterial.Wood:
                case SurfaceMaterial.Drywall:
                    clip = stoneWav;
                    PlayAt(_woodStepClip, position, isSprint ? 0.34f : 0.22f, pitch * 0.88f, maxDist: 16f);
                    break;
                case SurfaceMaterial.Gravel:
                    clip = stoneWav;
                    PlayAt(_gravelStepClip, position, isSprint ? 0.36f : 0.24f, pitch, maxDist: 16f);
                    break;
                default:
                    clip = stoneWav;
                    break;
            }

            PlayAt(clip, position, isSprint ? 0.55f : 0.35f, pitch, maxDist: 16f);
        }

        public void PlayReload(Vector3 position)
        {
            PlayAt(reloadClip != null ? reloadClip : _fallbackReloadClip, position, 0.72f, 1f, maxDist: 12f);
        }

        public void PlayBulletImpact(Vector3 position)
        {
            PlayAt(impactClip != null ? impactClip : _fallbackImpactClip, position, 0.58f, Random.Range(0.88f, 1.12f), maxDist: 26f);
        }

        private void PlayAt(AudioClip clip, Vector3 pos, float volume, float pitch, float maxDist)
        {
            if (clip == null || _pool.Count == 0) return;

            if (_cachedListenerCam == null) _cachedListenerCam = Camera.main;
            if (_cachedListenerCam != null)
            {
                float cullDist = maxDist * 1.15f;
                if ((_cachedListenerCam.transform.position - pos).sqrMagnitude > cullDist * cullDist)
                    return;
            }

            AudioSource src = _pool[_poolCursor];
            _poolCursor = (_poolCursor + 1) % _pool.Count;
            src.transform.position = pos;
            src.clip = clip;
            src.volume = volume * _sfxScale;
            src.pitch = pitch;
            src.maxDistance = maxDist;
            src.Play();
        }

        private static AudioClip CreateBallisticThumpClip(string name, float duration, float startHz, float endHz, float gain)
        {
            const int sampleRate = 44100;
            int samples = Mathf.Max(512, Mathf.RoundToInt(duration * sampleRate));
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float freq = Mathf.Lerp(endHz, startHz, Mathf.Exp(-t * 38f));
                phase += freq * Mathf.PI * 2f / sampleRate;
                float env = Mathf.Min(1f, t / 0.002f) * Mathf.Exp(-t * 24f);
                data[i] = Mathf.Clamp(Mathf.Sin(phase) * env * gain, -1f, 1f);
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateGunshotBodyClip(string name, float duration, float punchHz, float decay, float brightness, float slapGain)
        {
            const int sampleRate = 44100;
            int samples = Mathf.Max(512, Mathf.RoundToInt(duration * sampleRate));
            float[] data = new float[samples];
            float lp1 = 0f;
            float lp2 = 0f;
            float phase = 0f;
            uint seed = 0x9E3779B9u;
            int slapOffset = Mathf.RoundToInt(0.048f * sampleRate);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                seed = seed * 1664525u + 1013904223u;
                float white = ((seed & 0xFFFF) / 32768f) - 1f;

                // Two-pole smoothed blast noise (warm low-mid body without harsh static hiss)
                float alpha = Mathf.Lerp(0.06f, brightness, Mathf.Exp(-t * 34f));
                lp1 = Mathf.Lerp(lp1, white, alpha);
                lp2 = Mathf.Lerp(lp2, lp1, alpha * 0.85f);

                // Fast downward pressure punch
                float freq = Mathf.Lerp(40f, punchHz, Mathf.Exp(-t * 42f));
                phase += freq * Mathf.PI * 2f / sampleRate;
                float punch = Mathf.Sin(phase) * Mathf.Exp(-t * 28f) * 0.55f;

                float attack = Mathf.Min(1f, t / 0.0015f);
                float env = attack * Mathf.Exp(-t * decay);
                float body = Mathf.Clamp((lp2 * 1.9f + punch) * env, -1f, 1f);
                data[i] = body;
            }

            if (slapGain > 0.001f && slapOffset < samples)
            {
                for (int i = slapOffset; i < samples; i++)
                    data[i] = Mathf.Clamp(data[i] + data[i - slapOffset] * slapGain, -1f, 1f);
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateFootstepCrunchClip(string name, float duration, float thudHz, float brightness)
        {
            const int sampleRate = 44100;
            int samples = Mathf.Max(512, Mathf.RoundToInt(duration * sampleRate));
            float[] data = new float[samples];
            float lp = 0f;
            float phase = 0f;
            uint seed = 0x517CC1B7u;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed & 0xFFFF) / 32768f) - 1f;
                lp = Mathf.Lerp(lp, noise, brightness);

                phase += thudHz * Mathf.Exp(-t * 14f) * Mathf.PI * 2f / sampleRate;
                float heel = Mathf.Sin(phase) * Mathf.Exp(-t * 45f) * 0.5f;
                float grit = lp * Mathf.Exp(-t * 50f) * 0.65f;
                float attack = Mathf.Min(1f, t / 0.003f);
                data[i] = Mathf.Clamp((heel + grit) * attack, -1f, 1f);
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateMechanicalReloadClip(string name)
        {
            const int sampleRate = 44100;
            float duration = 0.34f;
            int samples = Mathf.RoundToInt(duration * sampleRate);
            float[] data = new float[samples];
            float lp = 0f;
            uint seed = 0x7A91E3C5u;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                seed = seed * 1664525u + 1013904223u;
                float n = ((seed & 0xFFFF) / 32768f) - 1f;
                lp = Mathf.Lerp(lp, n, 0.35f);

                // Two crisp mechanical bolt/mag clacks (t=0.02s and t=0.19s)
                float c1 = t >= 0.01f ? Mathf.Exp(-(t - 0.01f) * 85f) : 0f;
                float c2 = t >= 0.18f ? Mathf.Exp(-(t - 0.18f) * 75f) : 0f;
                data[i] = Mathf.Clamp(lp * (c1 * 0.85f + c2 * 1.1f), -1f, 1f);
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
