# Paradise Pilot — Tech Art & Engineering Notes

> Living technical breakdown for NYU MFA documentation. Updated at every phase with exact shader node chains, exposed properties, URP pipeline settings, and script architecture in plain language.

---

## 1. Project & Render Pipeline Baseline (Phase 0 Audit)

| Setting | Current Value | Target / Notes |
|---|---|---|
| **Unity Version** | `6000.6.0f1` (Unity 6) | URP `17.6.0`, Shader Graph `17.6.0` |
| **Active Quality Level** | `PC` (`m_CurrentQuality: 1`) | Uses `Assets/Settings/PC_RPAsset.asset` |
| **URP Asset (PC)** | `Assets/Settings/PC_RPAsset.asset` | `Depth Texture: ON`, `Opaque Texture: ON`, `HDR: ON`, `MSAA: Disabled (1x)`, `Shadow Distance: 50m` (increase in Phase 3 for 500m globe), `Forward+` (`PC_Renderer.asset`) |
| **URP Asset (Mobile)** | `Assets/Settings/Mobile_RPAsset.asset` | `Depth Texture: OFF` (enable if Mobile quality is ever targeted) |
| **Renderer Features (PC)** | `ScreenSpaceAmbientOcclusion` | Will add Full Screen Pass Renderer Feature for speed lines in Phase 3 |
| **Global Volume Profile** | `Assets/Settings/SampleSceneProfile.asset` | Currently `Tonemapping: Neutral`, `Bloom: 0.25 intensity / 1.0 threshold`, `Vignette: 0.2`, `MotionBlur: Off`. Will switch to ACES + golden-hour bloom (~1.5 / ~1.0) in Phase 3. |
| **Color Space** | Linear (`m_ActiveColorSpace: 1`) | Correct for URP HDR & ACES tonemapping |
| **Global Accessibility Shader Float** | `_VFXIntensity` (`0.0`–`1.0`, planned) | Every flash, camera shake, speed line, FOV kick, and bloom burst will multiply by `_VFXIntensity` (no strobing). |
| **Global Restoration Shader Float** | `_Restoration` (`0.0`–`1.0`, planned) | Drives world/landmass color restoration and seam dimming across episodes. |

---

## 2. Shaders & Materials Inventory

### Existing at Phase 0 (Pre-Phase 3)

| Asset | Shader | Status | Notes |
|---|---|---|---|
| `Assets/Shaders/StylizedCurvedOcean.shadergraph` | URP Lit Shader Graph (empty) | **Placeholder** | Contains only default Master Stack blocks; 0 properties, 0 nodes, 0 edges. Will be built in Phase 3 (backup to `_v1` first). |
| `Assets/Shaders/StylizedCurvedOcean.mat` | `StylizedCurvedOcean.shadergraph` | Unused | Not assigned in `MainGlobe_Prototype`. |
| `Assets/M_StylizedOcean.mat` | `Universal Render Pipeline/Lit` | Assigned to `Ocean_Sphere` | Flat blue (`#0077B6`), Smoothness `0.85`. Will be swapped to the finished ocean graph in Phase 3. |
| `Assets/M_Sandstone.mat` | `Universal Render Pipeline/Lit` | Assigned to `Island_Test_SeaStack` | Warm coral-sand color (`#F2B2A0`). Will transition to custom Toon/Biome shader in Phase 3/3B. |
| `Assets/Materials/Golden Hour Skybox.mat` | Built-in `Skybox/Cubemap` (or panoramic) | Unused in `MainGlobe_Prototype` | Uses `Golden Hour Sky.png`; scene currently still uses Unity's default procedural skybox. |
| `Assets/Materials/Materials/digital camera full 1.mat` | URP Lit | Assigned to `ShimmerRing_Target/Visual_Ring` | Placeholder ring visual; will be replaced with Fresnel/scrolling-noise Shimmer Ring shader in Phase 3. |

### Shader Breakdowns (Added in Phase 1 & Phase 3)

#### 1. `StylizedCurvedOcean.shadergraph` (`Assets/Shaders/StylizedCurvedOcean.shadergraph` + `Assets/Shaders/HLSL/ParadiseOceanHelpers.hlsl`) — Built in Phase 3
- **Type:** Unity URP Unlit Transparent Shader Graph (`SurfaceType: Transparent`, `AlphaMode: Alpha`, `ZWrite: Off`, `CastShadows: Off`) — requires URP **Depth Texture ON** (`PC_RPAsset.asset`).
- **Why Custom Function (`ParadiseOceanHelpers.hlsl`) for ripples & swells:** On a 500m sphere, standard 2D UV scrolling pinches heavily at the poles (where `Island_Test_SeaStack` sits). Computing triplanar 3-octave FBM ripples and radial outward vertex swells in a Custom Function node keeps the Shader Graph clean and openable for MFA breakdown stills while completely eliminating polar distortion.
- **Step-by-Step Node Chain (`Node → Setting → Connection`):**
  - **Vertex Context (Radial Swells):**
    1. `Position (Object)` + `Time` + `_WaveFrequency` / `_WaveSpeed` / `_WaveAmplitude` → `CustomFunction (OceanRadialSwell)` → `VertexDescription.Position`. *Why:* Displaces every ocean vertex outward along its radial sphere normal `normalize(PositionOS)` so waves swell organically around the 500m globe.
  - **Fragment Context — Depth Gradient (Exact Formula):**
    1. `Scene Depth (Sampling Mode: Eye)` → `Subtract.A`. *Why:* Samples the linear eye-space depth of opaque terrain/seabed behind the transparent water.
    2. `Screen Position (Mode: Raw)` → `Split (A/W)` → `Subtract.B`. *Why:* Extracts the water pixel's own eye-space depth (`Raw.W`).
    3. `Subtract (DepthEye - ScreenW)` → `Divide.A` with `_DepthDistance` (`26`) → `Saturate` → `Lerp.T` between `_ShallowColor` (`#1AF0E0` turquoise) and `_DeepColor` (`#0D57C2` cobalt). *Why:* Produces the tropical lagoon-to-deep-ocean color gradient around every island and shoal.
  - **Fragment Context — Shoreline Foam:**
    1. `Subtract (DepthEye - ScreenW)` → `Divide (_FoamDistance = 6.5)` → `Saturate` → `One Minus` → `Multiply` with `FoamNoise` (from `OceanRipplesAndGlint`) → `Step (Edge: _FoamCutoff = 0.30)` → `Lerp.T` blending water color to `_FoamColor` (`#FFFBF0`). *Why:* Creates crisp, animated *Wind Waker*/*Wii Sports Resort* shoreline foam strictly along shallow edges.
  - **Fragment Context — Ripples & Golden Sun Glints:**
    1. `Position (World)` + `Normal (World)` + `View Direction (World)` + `Time` + `_RippleScale` / `_RippleSpeed` / `_RippleStrength` / `_SunGlintPower` / `_SunGlintStrength` → `CustomFunction (OceanRipplesAndGlint)`. *Why:* Perturbs sphere-tangent normals with dual scrolling 3-octave FBM noise and computes crisp Blinn-Phong golden sun sparkles with a grazing-angle fade so the horizon stays rich cobalt.
    2. `SunGlint * _SunGlintColor (HDR)` → `Add` onto foam-blended water → `SurfaceDescription.BaseColor`. *Why:* Triggers ACES Bloom for glittering golden-hour highlights on wave crests.
  - **Fragment Context — Alpha:** `Lerp(_ShallowAlpha, _DeepAlpha, depthT) + FoamMask` → `Saturate` → `SurfaceDescription.Alpha`. *Why:* Keeps shallow lagoons translucent over sandy shoals while deep water and shoreline foam stay solid.
- **Exposed Properties:** `_ShallowColor`, `_DeepColor`, `_DepthDistance`, `_FoamColor`, `_FoamDistance`, `_FoamCutoff`, `_RippleScale`, `_RippleSpeed`, `_RippleStrength`, `_SunGlintColor` (HDR), `_SunGlintPower`, `_SunGlintStrength`, `_WaveFrequency`, `_WaveSpeed`, `_WaveAmplitude`, `_ShallowAlpha`, `_DeepAlpha`.

#### 2. `SG_ParadiseToon.shadergraph` + `ParadiseToonLighting.hlsl` & `ParadisePilot/Toon` — Phase 1 / Phase 3
- **Type:** Unity URP Opaque Shader Graph (`Assets/Shaders/SG_ParadiseToon.shadergraph`, calling `ParadiseToonLit` in `Assets/Shaders/HLSL/ParadiseToonLighting.hlsl`) alongside SRP-Batcher HLSL fallback `Assets/Shaders/ParadisePilot_Toon.shader`.
- **Node Chain (`SG_ParadiseToon.shadergraph`):**
  1. `SampleTexture2D (_BaseMap)` × `_BaseColor` → `Albedo` input of `CustomFunction (ParadiseToonLit)`. *Why:* Combines texture and tint color.
  2. `Position (World)`, `Normal (World)`, `View Direction (World)` + `_ShadowColor`, `_RampThreshold`, `_RampSmoothness`, `_RimColor`, `_RimPower`, `_RimStrength`, `_SpecularStrength`, `_UseGlobalRestoration`, `_LocalRestoration` → `CustomFunction (ParadiseToonLit)` → `SurfaceDescription.BaseColor`. *Why:* Computes stepped half-Lambert cel shading (`dot(N,L)*0.5+0.5 * shadowAttenuation`), purple/teal/warm-blue tinted shadows (never black), crisp cel specular pop, sun-biased Fresnel rim light, and global `_Restoration` desaturation-to-vibrance blending.
- **Exposed Properties:** `_BaseMap`, `_BaseColor`, `_ShadowColor`, `_RampThreshold`, `_RampSmoothness`, `_RimColor`, `_RimPower`, `_RimStrength`, `_SpecularStrength`, `_UseGlobalRestoration`, `_LocalRestoration`.

#### 3. `SG_AtmosphereRim.shadergraph` (`Assets/Shaders/SG_AtmosphereRim.shadergraph`) — Built in Phase 3
- **Type:** URP Unlit Transparent Additive Shader Graph on `Atmosphere_Rim_Sphere` (radius `542m` around the `500m` planet).
- **Node Chain:** `Fresnel Effect (_RimPower = 4.6)` → `Multiply (_RimIntensity = 0.72)` → `Multiply (_RimColor HDR)` → `BaseColor`; `Fresnel * _AlphaScale (0.32)` → `Saturate` → `Alpha`. *Why:* Creates a luminous *Sonic Unleashed* sky-cyan atmospheric rim hugging the curved globe horizon.
- **Exposed Properties:** `_RimColor` (HDR), `_RimPower`, `_RimIntensity`, `_AlphaScale`.

#### 4. `ParadisePilot/GoldenHourSky` (`Assets/Shaders/ParadisePilot_GoldenSky.shader`) — Built in Phase 3
- **Why hand-written URP `.shader`:** Unity Shader Graph cannot target the `Skybox` queue/projection with planet-local tangent-frame cubemap orientation (`normalize(_WorldSpaceCameraPos)`) and `GetMainLight()` sun-disc alignment cleanly.
- **What it does:** Samples the creator's coral-orange cloud cubemap (`Assets/Materials/Golden Hour Sky.png`) oriented to the planet-local horizon (so clouds never invert when flying over the South Pole!), blends cleanly with a golden-hour gradient fallback, overlays a soft HDR golden sun disc + halo locked to the Main Directional Light, and supports `_SpaceBlend` starfield fading at high altitude for Phase 3B.
- **Exposed Properties:** `_CloudSkyCubemap`, `_CloudSkyBlend`, `_CloudSkyExposure`, `_CloudSkyRotation`, `_CloudSkyTint`, `_ZenithColor`, `_MidSkyColor`, `_HorizonColor`, `_NadirColor`, `_HorizonSharpness`, `_MidSkyHeight`, `_SunColor` (HDR), `_SunDiscSize`, `_SunDiscSoftness`, `_SunHaloColor`, `_SunHaloPower`, `_SunHaloStrength`, `_SpaceBlend`, `_StarDensity`.

#### 5. `SG_ShimmerRing.shadergraph` (`Assets/Shaders/SG_ShimmerRing.shadergraph`) — Built in Phase 3
- **Type:** URP Unlit Transparent Additive Double-Sided Shader Graph on `ShimmerRing.prefab`'s 3D Torus Mesh (`Assets/Meshes/SM_ShimmerRingTorus.asset`).
- **Node Chain:**
  1. `UV` + (`Time * _ScrollSpeed`) → `Tiling And Offset` → `Simple Noise (_NoiseScale = 14)` → blends `_RingColor` (electric cyan) and `_AccentColor` (warm gold) via `Lerp`. *Why:* Animates shimmering energy bands wrapping around the ring.
  2. `Fresnel Effect (_FresnelPower = 2.0)` + `Simple Noise` → `Saturate`. *Why:* Brightens ring edges so hoops read clearly against bright sky and ocean.
  3. `Time * _PulseSpeed (2.2)` → `Sine` × `0.14` + `0.86` → multiplies both Color and Alpha. *Why:* Gentle, non-strobing breathing glow (accessibility-safe).
- **Exposed Properties:** `_RingColor` (HDR), `_AccentColor` (HDR), `_FresnelPower`, `_NoiseScale`, `_ScrollSpeed`, `_PulseSpeed`.

#### 6. `ParadisePilot/SpeedLinesFullScreen` (`Assets/Shaders/ParadisePilot_SpeedLinesFullScreen.shader`) & `FullScreenPassRendererFeature` — Built in Phase 3
- **Why hand-written URP `.shader`:** Uses URP 17's native `Blit.hlsl` (`Vert`, `Varyings`, `_BlitTexture`) so `FullScreenPassRendererFeature` (`SpeedLines_FullScreenPass` on `Assets/Settings/PC_Renderer.asset`, `BeforeRenderingPostProcessing`) executes directly inside Unity 6 Render Graph with zero blit allocation issues.
- **What it does:** Draws aspect-corrected radial anime speed streaks around the screen perimeter (`smoothstep(_InnerRadius, _OuterRadius, dist)`), strictly multiplied by `_SpeedLineIntensity * _VFXIntensity` (0 = completely hidden, zero strobing).
- **Exposed Properties:** `_LineColor` (HDR), `_SpeedLineIntensity`, `_InnerRadius`, `_OuterRadius`, `_RayCount`, `_ScrollSpeed`, `_LineThreshold`.

#### 7. `ParadisePilot/RestorationShockwave` (`Assets/Shaders/ParadisePilot_RestorationShockwave.shader`) — Built in Phase 3
- **What it does:** Additive Fresnel energy shell driven by `RestorationBurstController` (`_Alpha * _VFXIntensity`) that expands over 3 seconds while global `_Restoration` sweeps `0 → 1`.

### Phase 3 Lighting, Post-Processing & VFX Scripts

- **Golden-Hour Lighting & Global Volume (`Assets/Settings/SampleSceneProfile.asset`, `PC_RPAsset.asset`):**
  - Directional Light at `Euler(22°, -48°, 0°)`, warm `#FFE0A8`, intensity `2.15`, Soft Shadows ON; `PC_RPAsset.shadowDistance` raised `50m → 250m`.
  - Global Volume: **ACES Tonemapping**, **Bloom** (`intensity 1.5`, `threshold 1.0`, `scatter 0.65`, HQ filtering ON), **Vignette** (`0.18`, twilight indigo `#1C2445`), **Color Adjustments** (`Saturation +14`, `Contrast +6`), **Split Toning** (cool purple-blue shadows, warm golden highlights), MotionBlur OFF.
  - `RenderSettings`: Trilight Ambient (`Sky #6BB2EE`, `Equator #F5C794`, `Ground #3B3468` — never black shadows) + subtle warm-blue exponential fog (`0.00028`).
- **`SpeedLinesController.cs`** (`Assets/ParadisePilot_Scripts/Flight/SpeedLinesController.cs`, attached to `Player_Root`): Smoothly maps airspeed (`62–128 m/s`) + boost bonus into `_SpeedLineIntensity` × `_VFXIntensity`.
- **`WaterSkimVFX.cs`** (`Assets/ParadisePilot_Scripts/Flight/WaterSkimVFX.cs`, attached to `Player_Root`): Raycasts downward to `Water` layer; below `3m` altitude snaps twin `WaterSkim_Spray` & `WaterSkim_Wake` `ParticleSystem`s onto the curved ocean surface and scales emission by proximity × speed × `_VFXIntensity`.
- **`RestorationBurstController.cs`** (`Assets/ParadisePilot_Scripts/Discovery/RestorationBurstController.cs`, attached to `RestorationBurst_Manager`): Runs a 3-second smooth `_Restoration` (`0 → 1`) sweep, expands `Restoration_Shockwave_Sphere`, gently swells Global Volume Bloom + subtle camera trauma — all multiplied by `_VFXIntensity`.
- **`ShimmerRing.cs`** (upgraded in Phase 3): Now scores with `ArcadeFlightController.CurrentVisualRoll`, plays `CollectBurst_Particles` + smooth ease-out `CollectFlash_Light` (scaled by `_VFXIntensity`), and keeps audio alive until chime & particles finish before disabling.

#### `ParadisePilot/Toon` (`Assets/Shaders/ParadisePilot_Toon.shader`) — Added in Phase 1
- **Why hand-written URP HLSL (Phase 1):** Built as a lightweight, SRP-Batcher-compatible URP 17 HLSL shader so Phase 1 proxy plane and island materials immediately render with stepped cel-shading, tinted shadows, rim light, and URP `DepthOnly`/`DepthNormals` passes without waiting for Shader Graph node authoring. *(In Phase 3 we will also mirror this logic into a Shader Graph with Custom Function nodes for MFA node-graph breakdown stills.)*
- **Pipeline / Step-by-Step Lighting Chain:**
  1. `SampleTexture2D(_BaseMap) * _BaseColor` → produces raw surface albedo.
  2. `Restoration Blend`: Computes luminance (`dot(albedo, (0.299, 0.587, 0.114))`), desaturates + multiplies by `_DormantTint`, then `lerp(dormantAlbedo, albedo, restoration)` using global `_Restoration` (or `_LocalRestoration`). *Why:* Lets Episode restoration bursts wash vivid color across the world cleanly.
  3. `Half-Lambert Wrap`: `dot(N, L) * 0.5 + 0.5` multiplied by `mainLight.shadowAttenuation`. *Why:* Wraps light smoothly around low-poly curved hulls and prevents harsh black backfaces.
  4. `Stepped Cel Ramp`: `smoothstep(_RampThreshold - _RampSmoothness, _RampThreshold + _RampSmoothness, litRaw)`. *Why:* Creates crisp anime/cel-shaded light/shadow bands like *Sonic Unleashed* and *Wii Sports Resort*.
  5. `Warm Terminator Midtone Band`: Thin band near `_RampThreshold` blended with `_MidtoneColor`. *Why:* Adds golden-hour warmth right at the light/shadow edge.
  6. `Tinted Shadow Lerp`: `lerp(albedo * _ShadowColor, albedo * mainLight.color, litStep)`. *Why:* Keeps every shadow tinted purple, teal, or warm blue — never muddy black.
  7. `Cel Specular Pop`: `smoothstep(_SpecularThreshold, _SpecularThreshold + 0.02, dot(N, H)) * litStep`. *Why:* Adds a crisp painted highlight on canopies and glossy fuselage paint.
  8. `Fresnel Rim Light`: `pow(1 - saturate(dot(N, V)), _RimPower)` stepped and biased toward the sun (`halfLambert + 0.25`). *Why:* Separates the aircraft silhouette against bright golden skies and deep blue oceans.
  9. `ShadowCaster`, `DepthOnly`, `DepthNormals` passes included so URP shadows, SSAO, and Phase 3 ocean depth gradients work automatically.
- **Exposed Properties:** `_BaseMap`, `_BaseColor`, `_ShadowColor`, `_RampThreshold`, `_RampSmoothness`, `_MidtoneColor`, `_MidtoneStrength`, `_RimColor`, `_RimPower`, `_RimStrength`, `_SpecularColor`, `_SpecularThreshold`, `_SpecularStrength`, `_UseGlobalRestoration`, `_LocalRestoration`, `_DormantDesaturation`, `_DormantTint`.

---

## 3. Scripts Architecture & Plain-English Math

### `ParadisePilot.Core`

#### `VFXAccessibilityGlobals.cs` (Added in Phase 1)
- **Path:** `Assets/ParadisePilot_Scripts/Core/VFXAccessibilityGlobals.cs`
- **Attached to:** Static bootstrap utility (`RuntimeInitializeOnLoadMethod` + `InitializeOnLoadMethod`).
- **What it does:** Synchronizes global shader floats `_VFXIntensity` (`0`–`1`, persisted in `PlayerPrefs`) and `_Restoration` (`0`–`1`) so every flash, shake, speed line, FOV kick, and bloom burst respects accessibility settings from boot.

### `ParadisePilot.Flight` — Phase 1 & Phase 2 Scripts

#### `FlightFeelProfile.cs` (Added in Phase 2)
- **Path:** `Assets/ParadisePilot_Scripts/Flight/FlightFeelProfile.cs`
- **Assets:** `Assets/Data/FlightProfiles/FlightFeelProfile_{Relaxed,Standard,Sporty}.asset`
- **What it does:** ScriptableObject holding every flight and camera tuning constant (zero hard-coded magic numbers). Includes `ApplyPresetDefaults(FlightFeelPresetType)` so Relaxed, Standard, and Sporty presets can be swapped live.

#### `ArcadeFlightController.cs` (Upgraded in Phase 2)
- **Path:** `Assets/ParadisePilot_Scripts/Flight/ArcadeFlightController.cs`
- **Attached to:** `Player_Root` (`Assets/Prefabs/Player_Aircraft.prefab`)
- **Key math in plain words:**
  - *Pitch-retaining spherical orientation:* Maintains a tangent heading vector perpendicular to `planetUp` (`ProjectOnPlane(heading, planetUp).normalized`) plus a scalar `currentPitchDeg`. Every `FixedUpdate`, rotates heading around `planetUp` by `yawRate = currentBankDeg * bankToYawFactor * speedFactor`, then sets `rb.MoveRotation(SphericalMath.LookRotationOnSphere(tangentHeading, planetUp) * Quaternion.Euler(currentPitchDeg, 0, 0))`. Pitch is never wiped out as the plane curves around the 500m sphere.
  - *Target-attitude smoothing:* Stick X/Y set target bank (`±60°`) and pitch (`±30°`), smoothed with `Mathf.SmoothDamp` (~`0.20s`).
  - *Soft Stall & Soft Bounce:* Steep slow climbs gently dip the nose (`+16°`) to rebuild airspeed and auto-recover; grazing terrain/water reflects velocity with upward `planetUp` bias and smoothly slerps heading/pitch back to level flight over `0.5s`.
  - *Ground Effect & Terrain Avoidance:* Below `15m`, blends upward buoyancy + up to `+18%` speed gain; below `10m` (when Flight Assist is on), adds gentle upward lift and forward cliff-probe pitch pull-up.
  - *Input System:* Reads the `"Flight"` action map (`Steer`, `Accelerate`, `Brake`, `Glide`, `BarrelRoll`, `Look`) from `InputSystem_Actions.inputactions` (Gamepad + Keyboard) plus double-flick horizontal barrel-roll detection.

#### `FlightCamera.cs` (Upgraded in Phase 2)
- **Path:** `Assets/ParadisePilot_Scripts/Flight/FlightCamera.cs`
- **Attached to:** `Main Camera`
- **Key math in plain words:**
  - *Lazy follow:* Uses `Vector3.SmoothDamp` (`0.30s` lag) for chase position and exponential damping (`1 - exp(-dt / 0.40s)`) for rotation.
  - *Horizon + Bank Roll:* Builds a planet-level frame via `Quaternion.LookRotation(lookDir, planetUp)` so the horizon stays flat everywhere on the globe, then tilts `25–35%` of `CurrentBankAngle` around camera forward (`scaled by cameraRollScale * _VFXIntensity`).
  - *Dynamic Speed FOV & Shake:* Widens FOV smoothly with airspeed and applies Perlin-noise trauma shake — both multiplied by `_VFXIntensity` (0–1) with zero strobing.

#### `PropellerSpinner.cs` (Added in Phase 1)
- **Path:** `Assets/ParadisePilot_Scripts/Flight/PropellerSpinner.cs`
- **Attached to:** `Player_Root/Plane_Visual/Propeller_Pivot` inside `Assets/Prefabs/Player_Aircraft.prefab`
- **What it does:** Spins `Propeller_Pivot` continuously around its local forward (`+Z`) axis. Scales RPM smoothly with `ArcadeFlightController.CurrentSpeed` via `Mathf.SmoothDamp`, and exposes `SetGliding(bool)` so Phase 2 glide mode cuts prop spin cleanly.
- **Hub-Snap Math (in `Phase1SetupTool.cs`):** Inspects `LightPlane_FrontPropeller`'s `Mesh.bounds`, aligns its thinnest axis (blade thickness / spin axis) onto local `+Z`, scales uniformly to `1.65m` diameter, and sets `Propeller_Mesh.localPosition = -(alignRot * Vector3.Scale(bounds.center, scale))` so the geometric hub center sits at exact `(0, 0, 0)` of `Propeller_Pivot` with zero wobble.

#### `Phase1SetupTool.cs` (Editor Tool — Added in Phase 1)
- **Path:** `Assets/ParadisePilot_Scripts/Editor/Phase1SetupTool.cs`
- **Where used:** Unity Editor menu `Paradise Pilot → Phase 1 → Run Setup + Play Mode Verify`.
- **What it does:** Idempotently configures layers (`Player=6`, `Terrain=8`, `Water=4`), fixes `PlanetDescriptor` masks and `Ocean_Sphere` layer, generates vibrant `ParadisePilot/Toon` materials, builds and saves `Assets/Prefabs/Player_Aircraft.prefab` (with `Fuselage_Mesh` proxy primitives, hub-snapped `Propeller_Pivot`, `Locator_Wingtip_L/R` with `TrailRenderer`s, `Locator_Exhaust`), spawns the plane in Skim band (~20m alt) facing `Island_Test_SeaStack`, wires `FlightCamera`, and runs an automated 1.5s Play Mode check + Game View PNG capture (`Screenshots/Phase1_GameView.png`).

#### `PlanetDescriptor.cs`
- **Path:** `Assets/ParadisePilot_Scripts/Core/PlanetDescriptor.cs`
- **Attached to:** `Planet_Core` in `MainGlobe_Prototype`
- **What it does:** Singleton that defines the planet sphere (`oceanRadius = 500`, `center = (0,0,0)`), altitude band thresholds (`Skim < 30m`, `Cruise > 150m`, `Ground Effect <= 15m`), and physics layer masks for terrain and water.
- **Key math in plain words:**
  - *Up vector:* Points straight away from the planet center `(0,0,0)` to the object's position.
  - *Gravity vector:* Exact opposite of Up (points toward planet center).
  - *Surface altitude:* Fires a ray straight down toward the planet center against `terrainLayer | waterLayer`; if nothing is hit, falls back to distance from planet center minus `oceanRadius` (500m).

#### `SphericalMath.cs`
- **Path:** `Assets/ParadisePilot_Scripts/Core/SphericalMath.cs`
- **Attached to:** Static utility class (not a component).
- **What it does:** Pure math library for flying and placing objects anywhere on a 500m sphere without gimbal lock or World-Y assumptions.
- **Key math in plain words:**
  - `GetPlanetUp(pos, center)`: Normalizes `pos - center` so "Up" is always perpendicular to the globe surface.
  - `AlignToPlanetNormal(rot, planetUp)`: Finds the shortest rotation that tilts an object's current local Up onto `planetUp` while preserving its heading.
  - `LookRotationOnSphere(forward, planetUp)`: Flattens a heading direction onto the tangent plane perpendicular to `planetUp`, then builds a clean horizon-level rotation.
  - `LatLongToCartesian(lat, lon, R)` / `CartesianToLatLong(unitPos)`: Converts spherical coordinates (latitude/longitude in degrees) to 3D world coordinates on a sphere of radius `R` (and back).
  - `GreatCircleDistance(A, B, center, R)`: Measures the shortest curved surface distance along the globe using `R * acos(dot(uA, uB))`.
  - `CalculateGroundEffect(alt, threshold, maxBonus)`: Linearly ramps a lift/speed bonus from `1.0x` at 15m up to `1.25x` at 0m above the surface.

### `ParadisePilot.Flight`

#### `ArcadeFlightController.cs`
- **Path:** `Assets/ParadisePilot_Scripts/Flight/ArcadeFlightController.cs`
- **Attached to:** `Player_Aircraft` in `MainGlobe_Prototype`
- **What it does:** Drives non-gravity spherical flight around the planet with dual altitude bands (Skim vs. Cruise), ground-effect cushioning below 15m, decoupled visual banking on a child transform, and a forgiving soft-bounce collision handler.
- **Key math in plain words:**
  - Realigns root Up to `planetUp` every `FixedUpdate`, turns left/right around `planetUp`, pitches nose up/down around local Right, and sets `Rigidbody.linearVelocity = forward * currentSpeed + planetUp * cushion`.
  - On collision, reflects velocity off the contact normal, dampens speed, and adds outward `planetUp` bias so the plane never gets stuck in terrain or water.
  - *(Phase 0 Audit Notes: Currently uses legacy `Input.GetAxis`/`Input.GetKey`, and `AlignToPlanetNormal` removes pitch each physics step — both scheduled to be fixed in Phase 2 with `SphericalMath.LookRotationOnSphere` + Pitch retention and the New Input System `Flight` map.)*

#### `FlightCamera.cs`
- **Path:** `Assets/ParadisePilot_Scripts/Flight/FlightCamera.cs`
- **Attached to:** `Main Camera` in `MainGlobe_Prototype`
- **What it does:** Smooth spherical chase camera that transitions distance, height, and FOV between Skim Band (close, intimate 55° FOV) and Cruise Band (wide 75° FOV) while keeping the horizon aligned with `planetUp`.
- **Key math in plain words:**
  - Computes `bandFactor = InverseLerp(30, 150, altitude)` to blend follow distance, height, and FOV.
  - Places the camera behind the plane along the planet-tangent forward vector plus `planetUp * height`, and aims ahead of the nose (`target.position + target.forward * lookAheadDistance`).

### `ParadisePilot.Discovery`

#### `ShimmerRing.cs`
- **Path:** `Assets/ParadisePilot_Scripts/Discovery/ShimmerRing.cs`
- **Attached to:** `ShimmerRing_Target` in `MainGlobe_Prototype`
- **What it does:** Collectible aerial landmark ring inspired by *Wii Sports Resort* i-Points. Tracks distance for proximity radar chirping and triggers scoring + `OnRingCollected` event when flown through.
- **Key math in plain words:**
  - Maps normalized distance to a chirp interval (`0.12s` close to `1.2s` far) and pitch (`1.4` close to `0.9` far).
  - Scores 1–3 stars from bank angle, airspeed, and approach alignment (`abs(dot(planeForward, ringForward))`).
  - *(Phase 0 Audit Notes: Currently reads root `eulerAngles.z` instead of visual bank and immediately deactivates GameObject on collect, cutting off its own AudioSource — scheduled to be fixed in Phase 4.)*

#### `BRollPhotoCapture.cs`
- **Path:** `Assets/ParadisePilot_Scripts/Discovery/BRollPhotoCapture.cs`
- **Attached to:** `Main Camera` in `MainGlobe_Prototype`
- **What it does:** Listens for `ShimmerRing.OnRingCollected`, plays shutter audio + viewfinder flash, renders `Main Camera` into a temporary `RenderTexture`, copies pixels into a `Texture2D`, and hands it to `PostcardCardUI`.
- **Key math in plain words:** Renders one frame to an offscreen 640×360 buffer at `WaitForEndOfFrame()`, reads pixels into a persistent `Texture2D`, then destroys the temporary `RenderTexture`.

### Root / Prototype Helper Scripts (No Namespace)

#### `Adjust_Environment.cs`
- **Path:** `Assets/ParadisePilot_Scripts/Adjust_Environment.cs`
- **Attached to:** Used in `MainGlobe_Prototype_Jay` (not in `MainGlobe_Prototype`)
- **What it does:** Aligns a prop's Up vector to `planetUp` on `Start()`. *(Note: Will throw `NullReferenceException` if `PlanetDescriptor.Instance` is missing because it does not `return` after logging a warning.)*

#### `NPC_Navigation.cs`
- **Path:** `Assets/ParadisePilot_Scripts/NPC_Navigation.cs`
- **Attached to:** Used in `MainGlobe_Prototype_Jay` (not in `MainGlobe_Prototype`)
- **What it does:** Orbits an NPC (e.g., boat) around a target transform using `RotateAround` and continuously aligns its Up vector to `planetUp`.
