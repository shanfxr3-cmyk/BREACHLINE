# Project Roadmap — Tactical Bodycam FPS (Working Title: BREACHLINE)

**Engine & Target:** Unity `6000.0.32f1`, URP `17.0.4`, Android Vulkan, IL2CPP ARM64  
**Test Devices:** Samsung Galaxy A71 4G (target), Poco M6 Pro 5G  
**Direction:** Original tactical realism first-person shooter with a handheld bodycam look. Original title, maps, weapons, and assets only.

---

## Core Rules
- Preserve the original golden-hour project look as the **HIGH** tier.
- Never hand-write `.unity`, `.prefab`, or `.asset` YAML beyond minimal targeted edits; generate scenes, prefabs, materials, and pipeline assets via headless Editor scripts so Unity assigns real GUIDs.
- Verify every phase with a clean headless Unity import and Android IL2CPP ARM64 build (via Unity DevOps).
- Never claim phone FPS without device measurements; use the in-game overlay (`FPS`, `ms`, resolution, tier) and benchmark mode at every gate.
- Small steps, one commit per milestone, stop at each gate for Galaxy A71 4G numbers.

---

## Phases

### P0 — STABILIZE *(In Progress — awaiting DevOps build + A71 Gate)*
- Add `GTA.Editor.CIBuild.BuildAndroid()` (plus `PreExport` and `IPreprocessBuildWithReport` auto-setup).
- Run clean import and audit/fix missing references, broken shaders/materials, `InputSystemUIInputModule` default actions, and `QualitySettings` Android tier exclusions.
- Configure 3 URP Quality Tiers (`Assets/Settings/`):
  - **LOW (A71 4G Target):** ~0.67x internal render scale with FSR upscaling, 30 fps cap (`vSyncCount = 0`), no HDR, no MSAA, no Bloom/Chromatic Aberration/Film Grain, 1× 1024 shadow cascade at 30 m, hard shadows only, max 2 per-vertex additional lights, textures capped at 1024 (`globalTextureMipmapLimit = 1`), anisotropic 1–2.
  - **MEDIUM:** 0.85x render scale with FSR upscaling, 60 fps cap, HDR on, no MSAA, 2× 1024 shadow cascades at 55 m, soft shadows on, up to 4 per-pixel additional lights, full textures, anisotropic 4, fast Bloom + Vignette + ACES.
  - **HIGH:** Preserves the original look (1.0x render scale, 60 fps cap, HDR, 2× MSAA, 2× 2048 shadow cascades at 85 m, soft shadows on, 8 per-pixel additional lights + shadow support, full textures, anisotropic 8, full Bloom + Lens Dirt + CA + Film Grain + Vignette + ACES + Reflection Probes).
- Add runtime **Performance Overlay** (`FPS`, `ms`, screen & internal resolution, active tier) + tier switcher + deterministic **Benchmark Mode** (Avg FPS, Avg ms, 1% Low FPS, Min FPS).
- **GATE:** Unity DevOps clean APK build + Galaxy A71 4G benchmark numbers.

### P1 — FULL-BODY FIRST PERSON *(Pending)*
- Reuse `Chal_Rig` and existing humanoid locomotion animations for one full-body humanoid.
- Camera mounted on head bone with small forward offset, near clip ~0.05; head & hair meshes shadow-only.
- Looking down shows torso and legs; body yaw follows camera and foot-plants past ~70°.
- Camera-relative weapon aim root (sway, bob, recoil); two-bone IK for both hands onto `GripPoint` and `SupportPoint`; ADS aligns `SightPoint` to camera center.
- No second weapon camera on LOW; lower weapon near walls.
- Touch HUD: fire, ADS toggle, reload, crouch, sprint, lean, optional gyro.
- **GATE:** Headless import + Android build + A71 numbers.

### P2 — BODYCAM LOOK (CHEAP) *(Pending)*
- Lens distortion, vignette, grain, handheld sway, exposure lag, timestamp overlay, intensity slider.
- **GATE:** Headless import + Android build + A71 numbers.

### P3 — WEAPONS *(Pending)*
- 4–6 fictional weapons as `ScriptableObject` configs: recoil patterns, hit zones, simple penetration, suppressor, optics.
- **GATE:** Headless import + Android build + A71 numbers.

### P4 — AI *(Pending)*
- Cover, flanking, suppression, hearing on NavMesh.
- **GATE:** Headless import + Android build + A71 numbers.

### P5 — LEVEL *(Pending)*
- One close-quarters map from a modular kit built by an Editor generator.
- **GATE:** Headless import + Android build + A71 numbers.

### P6 — AUDIO *(Pending)*
- Positional gunshots, suppressed variants, surface-aware footsteps.
- **GATE:** Headless import + Android build + A71 numbers.

### P7 — GAME LOOP *(Pending)*
- Objectives, squad mates, mission end, save system.
- **GATE:** Headless import + Android build + A71 numbers.

### P8 — OPTIMIZE & RELEASE *(Pending)*
- Device tier auto-detection, final profiling pass, signed AAB.
- **GATE:** Final Galaxy A71 4G & Poco M6 Pro 5G verification.
