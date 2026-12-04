using System.Collections.Generic;
using UnityEngine;

namespace TacticalFPS
{
    /// <summary>
    /// Positional 3D tactical audio manager with pooled AudioSources:
    /// positional gunshots, suppressed variants, and surface-aware footsteps.
    /// Generates lightweight procedural fallback clips so audio always works even on clean scenes.
    /// </summary>
    public class TacticalAudioManager : MonoBehaviour
    {
        [Header("Optional Pre-Imported Clips")]
        [SerializeField] private AudioClip[] stoneFootstepClips;
        [SerializeField] private AudioClip pistolFireClip;
        [SerializeField] private AudioClip reloadClip;
        [SerializeField] private AudioClip impactClip;

        private const int PoolSize = 14;
        private readonly List<AudioSource> _pool = new List<AudioSource>(PoolSize);
        private int _poolCursor;

        private AudioClip _suppressedShotClip;
        private AudioClip _rifleShotClip;
        private AudioClip _shotgunShotClip;
        private AudioClip _metalStepClip;
        private AudioClip _woodStepClip;
        private AudioClip _gravelStepClip;
        private AudioClip _fallbackStoneStepClip;
        private AudioClip _fallbackReloadClip;
        private AudioClip _fallbackImpactClip;

        private LayerMask _surfaceMask = ~0;

        private void Awake()
        {
            _surfaceMask &= ~LayerMask.GetMask("Player", "Weapon", "Ignore Raycast", "UI");
            BuildAudioPool();
            SynthesizeMissingClips();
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
                src.minDistance = 1.5f;
                src.maxDistance = 48f;
                src.dopplerLevel = 0f;
                _pool.Add(src);
            }
        }

        private void SynthesizeMissingClips()
        {
            _suppressedShotClip = CreateNoiseBurstClip("SFX_Suppressed", 0.085f, decay: 38f, lowpassAlpha: 0.25f);
            _rifleShotClip = CreateNoiseBurstClip("SFX_Rifle", 0.16f, decay: 22f, lowpassAlpha: 0.65f);
            _shotgunShotClip = CreateNoiseBurstClip("SFX_Shotgun", 0.22f, decay: 16f, lowpassAlpha: 0.50f);

            _metalStepClip = CreateStepClip("SFX_StepMetal", 0.09f, 920f, 0.35f);
            _woodStepClip = CreateStepClip("SFX_StepWood", 0.08f, 240f, 0.20f);
            _gravelStepClip = CreateNoiseBurstClip("SFX_StepGravel", 0.07f, decay: 42f, lowpassAlpha: 0.55f);
            _fallbackStoneStepClip = CreateStepClip("SFX_StepStone", 0.07f, 160f, 0.12f);
            _fallbackReloadClip = CreateStepClip("SFX_Reload", 0.14f, 620f, 0.30f);
            _fallbackImpactClip = CreateNoiseBurstClip("SFX_Impact", 0.06f, decay: 52f, lowpassAlpha: 0.72f);
        }

        public void PlayGunshot(Vector3 position, WeaponCategory category, bool suppressed)
        {
            AudioClip clip;
            float vol;
            float pitch;

            if (suppressed)
            {
                clip = _suppressedShotClip;
                vol = 0.42f;
                pitch = category == WeaponCategory.Marksman ? 0.88f : Random.Range(0.96f, 1.06f);
            }
            else
            {
                switch (category)
                {
                    case WeaponCategory.Shotgun:
                        clip = _shotgunShotClip;
                        vol = 0.95f;
                        pitch = Random.Range(0.92f, 1.0f);
                        break;
                    case WeaponCategory.Carbine:
                    case WeaponCategory.Marksman:
                        clip = _rifleShotClip;
                        vol = 0.88f;
                        pitch = category == WeaponCategory.Marksman ? 0.82f : Random.Range(0.95f, 1.05f);
                        break;
                    default:
                        clip = pistolFireClip != null ? pistolFireClip : _rifleShotClip;
                        vol = 0.78f;
                        pitch = category == WeaponCategory.SMG ? Random.Range(1.06f, 1.15f) : Random.Range(0.96f, 1.04f);
                        break;
                }
            }

            PlayAt(clip, position, vol, pitch, maxDist: suppressed ? 18f : 48f);
        }

        public void PlayFootstep(Vector3 position, bool isSprint)
        {
            SurfaceMaterial surf = SurfaceMaterial.Concrete;
            if (Physics.Raycast(position + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 1.6f, _surfaceMask, QueryTriggerInteraction.Ignore))
            {
                var tag = hit.collider.GetComponent<SurfaceTag>();
                if (tag != null) surf = tag.MaterialType;
            }

            AudioClip clip = null;
            float pitch = Random.Range(0.92f, 1.08f);
            switch (surf)
            {
                case SurfaceMaterial.Metal:
                    clip = _metalStepClip;
                    break;
                case SurfaceMaterial.Wood:
                case SurfaceMaterial.Drywall:
                    clip = _woodStepClip;
                    break;
                case SurfaceMaterial.Gravel:
                    clip = _gravelStepClip;
                    break;
                default:
                    if (stoneFootstepClips != null && stoneFootstepClips.Length > 0)
                        clip = stoneFootstepClips[Random.Range(0, stoneFootstepClips.Length)];
                    else
                        clip = _fallbackStoneStepClip;
                    break;
            }

            PlayAt(clip, position, isSprint ? 0.55f : 0.35f, pitch, maxDist: 16f);
        }

        public void PlayReload(Vector3 position)
        {
            PlayAt(reloadClip != null ? reloadClip : _fallbackReloadClip, position, 0.65f, 1f, maxDist: 12f);
        }

        public void PlayBulletImpact(Vector3 position)
        {
            PlayAt(impactClip != null ? impactClip : _fallbackImpactClip, position, 0.55f, Random.Range(0.9f, 1.1f), maxDist: 24f);
        }

        private void PlayAt(AudioClip clip, Vector3 pos, float volume, float pitch, float maxDist)
        {
            if (clip == null || _pool.Count == 0) return;
            AudioSource src = _pool[_poolCursor];
            _poolCursor = (_poolCursor + 1) % _pool.Count;
            src.transform.position = pos;
            src.clip = clip;
            src.volume = volume;
            src.pitch = pitch;
            src.maxDistance = maxDist;
            src.Play();
        }

        private static AudioClip CreateNoiseBurstClip(string name, float duration, float decay, float lowpassAlpha)
        {
            const int sampleRate = 22050;
            int samples = Mathf.Max(256, Mathf.RoundToInt(duration * sampleRate));
            float[] data = new float[samples];
            float prev = 0f;
            uint seed = 0x9E3779B9u;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                seed = seed * 1664525u + 1013904223u;
                float white = ((seed & 0xFFFF) / 32768f) - 1f;
                prev = Mathf.Lerp(prev, white, lowpassAlpha);
                float env = Mathf.Exp(-t * decay);
                data[i] = Mathf.Clamp(prev * env * 1.4f, -1f, 1f);
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateStepClip(string name, float duration, float resonanceHz, float metallicMix)
        {
            const int sampleRate = 22050;
            int samples = Mathf.Max(256, Mathf.RoundToInt(duration * sampleRate));
            float[] data = new float[samples];
            uint seed = 0x517CC1B7u;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed & 0xFFFF) / 32768f) - 1f;
                float tone = Mathf.Sin(t * resonanceHz * Mathf.PI * 2f);
                float env = Mathf.Exp(-t * 36f);
                data[i] = Mathf.Clamp((noise * (1f - metallicMix) + tone * metallicMix) * env, -1f, 1f);
            }

            var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
