# Paradise Pilot — Credits & Attribution

> Transparent MFA authorship breakdown distinguishing original creative work by the author/creator, third-party Unity Asset Store packs, and engineering/tech-art implementation assisted by Antigravity (AI Tech-Art & Gameplay Engineer).

---

## 1. Original Creative & Design Work (Project Creator)

- **Game Design Document (GDD v2.0)** — Core concept, spherical globe exploration loop, Dual Altitude Bands (Skim vs. Cruise), Ground Effect mechanics, Shimmer Rings / B-Roll documentary photography, TV Episode / House Hunters loop, accessibility philosophy.
- **Art Direction & Worldbuilding** — *Sonic Unleashed* globe + *Wii Sports Resort* golden-hour cel-shaded visual direction, purple/teal/warm-blue shadow palette, episode themes (*The Sunken Spires*, *The Frozen Noon*, *Singing Geoglyphs*, *Inverted Atoll*).
- **Original 3D Modeling (Maya)** — Custom hero aircraft & prop models modeled in Autodesk Maya (integrated as FBXs are imported).
- **Initial Unity Project Setup & Prototype Baseline** — `MainGlobe_Prototype.unity`, `MainGlobe_Prototype_Jay.unity`, initial C# prototype scripts (`PlanetDescriptor`, `SphericalMath`, `ArcadeFlightController`, `FlightCamera`, `ShimmerRing`, `BRollPhotoCapture`, `Adjust_Environment`, `NPC_Navigation`), initial materials (`M_StylizedOcean`, `M_Sandstone`, `Golden Hour Skybox`), audio (`camera shutter.wav`), and Git repository history.

---

## 2. Third-Party Asset Packs (Currently in `Assets/`)

| Package / Folder | Contents Used | Status |
|---|---|---|
| `Assets/Alstra Infinite/Planes LowPoly` | Low-poly aircraft models (`LightPlane.fbx`, etc.) & `PolyPackPlanes.png` | Temporary proxy aircraft/propeller in `MainGlobe_Prototype` until final Maya FBXs are swapped in |
| `Assets/Skyden_Games/Low Poly Environment` | Low-poly environment props (cliffs, houses, watchtower, lake, trees) | Used in `MainGlobe_Prototype_Jay`; available as environment set-dressing |
| `Assets/25 Boats And Ships` | Low-poly boat models/prefabs | Used in `MainGlobe_Prototype_Jay` |
| `Assets/TutorialInfo` | Default Unity URP template Readme/assets | Unity 6 URP template boilerplate |

---

## 3. Tech-Art & Gameplay Engineering Implementation (Antigravity AI Assistant)

*(Updated as each phase is completed.)*

- **Phase 0 (Audit & Documentation Setup):**
  - Full project/scene/URP/layer/script/input/package audit.
  - Created `Docs/TECH_ART_NOTES.md`, `Docs/FLIGHT_FEEL.md`, and `Docs/CREDITS.md`.
- **Phase 1 (Proxy Plane Flight-Ready Setup):**
  - Fixed `TagManager.asset` layers (`Player=6`, `Terrain=8`, `Water=4`; removed duplicate layer 9).
  - Authored `VFXAccessibilityGlobals.cs`, `PropellerSpinner.cs`, `ParadisePilot_Toon.shader`, and `Phase1SetupTool.cs` (Editor prefab/scene builder & Play Mode verifier).
  - Built `Player_Aircraft.prefab` using Unity primitives + creator's `LightPlane_FrontPropeller` snapped precisely to `Propeller_Pivot`, wingtip `TrailRenderer`s, vibrant toon URP materials, Skim-band spawn, and `FlightCamera` hookup.
- **Phase 2 (Wii Sports Resort Flight Feel & Camera):**
  - Created `FlightFeelProfile.cs` ScriptableObject and generated `Relaxed`, `Standard`, and `Sporty` preset assets (`Assets/Data/FlightProfiles/`).
  - Added `"Flight"` Input Action Map (Gamepad + Keyboard) to `Assets/InputSystem_Actions.inputactions`.
  - Upgraded `ArcadeFlightController.cs` (pitch-retaining spherical orientation, target bank/pitch SmoothDamp, bank-coupled yaw, ~2s throttle ramp, Glide prop/audio cut, button & double-flick Barrel Roll, soft stalls, 0.5s soft-bounce realign, ground effect, <10m terrain avoidance) and `FlightCamera.cs` (0.3s/0.4s lazy follow, 25–35% bank roll, look-ahead, speed FOV, planet-level horizon, `_VFXIntensity`-scaled effects).
  - Updated `Docs/FLIGHT_FEEL.md` and `Docs/TECH_ART_NOTES.md`.
- **Phase 3 (Shaders, Lighting, Post-Processing & VFX):**
  - Built 4 openable URP 17 Shader Graphs (`StylizedCurvedOcean.shadergraph`, `SG_ParadiseToon.shadergraph`, `SG_AtmosphereRim.shadergraph`, `SG_ShimmerRing.shadergraph`) + HLSL custom functions (`ParadiseOceanHelpers.hlsl`, `ParadiseToonLighting.hlsl`) and URP `.shader` assets (`ParadisePilot_GoldenSky.shader`, `ParadisePilot_SpeedLinesFullScreen.shader`, `ParadisePilot_RestorationShockwave.shader`).
  - Generated high-density procedural globe meshes (`SM_GlobeOceanSphere`, `SM_AtmosphereSphere`, `SM_ShimmerRingTorus`, `SM_IslandCoastalShoal`) and saved `Assets/Prefabs/ShimmerRing.prefab`.
  - Configured golden-hour lighting, ACES/Bloom/Vignette/SplitToning `SampleSceneProfile.asset`, `PC_Renderer.asset` `FullScreenPassRendererFeature` for speed lines, and authored `SpeedLinesController.cs`, `WaterSkimVFX.cs`, and `RestorationBurstController.cs` (all `_VFXIntensity` scaled).
  - Documented full Shader Graph node chains and properties in `Docs/TECH_ART_NOTES.md`.
- **Phase 3B–10:** *(To be logged per completed phase.)*
