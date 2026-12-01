# Paradise Pilot — Flight Feel & Tuning Guide

> Complete reference for every flight and camera tuning value in `FlightFeelProfile` ScriptableObjects, what each parameter changes, how it feels higher vs. lower, and which behaviors draw from Nintendo's *Wii Sports Resort: Island Flyover* / *Pilotwings Resort* versus original *Paradise Pilot* spherical-globe mechanics.

---

## 1. Design Lineage: Nintendo Reference vs. Original Design

| Behavior | Source / Inspiration | How It Works in *Paradise Pilot* |
|---|---|---|
| **Auto-Cruise Default Throttle** | *Wii Sports Resort* (Island Flyover) | Plane cruises smoothly without holding gas; player focuses on carving turns and spotting landmarks. |
| **Target-Attitude Banking & Pitch** | *Wii Sports Resort* / *Pilotwings Resort* | Left Stick / WASD maps to a *target* bank angle (Standard max `60°`) and pitch (`±30°`) eased with `SmoothDamp` (~`0.20s`), rather than raw unbounded angular velocity. Releasing stick gently levels wings. |
| **Bank-Coupled Yaw ("Nose Follows Bank")** | *Wii Sports Resort* | Yaw rate around `planetUp` is `currentBankDeg * bankToYawFactor * speedFactor`, carving smooth arcs proportional to wing tilt. |
| **Smooth ~2s Accelerate / Brake Ramp** | *Wii Sports Resort* | Holding Accelerate (`RT`/`A`/`Shift`) or Brake (`LT`/`B`/`Ctrl`) ramps airspeed smoothly over ~`2.0s` instead of jerky instant speed jumps. |
| **Glide (Prop Cut & Audio Fade)** | *Wii Sports Resort* | Holding Glide (`LB`/`Space`) cuts `PropellerSpinner` down to idle windmill spin and smoothly mutes engine audio for serene coasting. |
| **Barrel Roll (Button or Double-Flick)** | *Wii Sports Resort* / *Star Fox* | Pressing `RB`/`X`/`Q`/`E` or double-flicking Left/Right executes a smooth 360° visual roll on `Plane_Visual` with a subtle speed burst while keeping the camera horizon calm. |
| **Forgiving Soft Stalls & Soft Bounce** | *Wii Sports Resort* + Original | Climbing too steeply at low speed triggers a soft stall: nose gently dips (`+16°`), airspeed rebuilds via gravity assist, and flight auto-recovers at `32 m/s`. Grazing terrain/water reflects velocity with outward `planetUp` lift and realigns over `0.5s`. |
| **Lazy Rolling Chase Camera** | *Wii Sports Resort* | Position lags (`0.30s` `SmoothDamp`), rotation lags (`0.40s` exponential damping), camera leans `25–35%` into the plane's bank (scaled by `_VFXIntensity`), looks ahead of the nose + into turns, and widens FOV with speed. |
| **500m Spherical Globe & Pitch-Retaining Math** | **Original** (*Sonic Unleashed* globe inspiration) | Every `FixedUpdate` transports tangent heading on the sphere and computes `LookRotationOnSphere(heading, planetUp) * Quaternion.Euler(pitch, 0, 0)`, retaining climb/dive pitch everywhere including directly over the poles. |
| **Dual Altitude Bands (Skim <30m vs. Cruise >150m)** | **Original** | High-altitude Cruise gives rapid continent-crossing speed (`88 m/s`) and wide `68°+` FOV; diving into Skim slows to agile `48 m/s` with intimate `56°` FOV for landmark photography. |
| **Ground Effect Cushion (<15m)** | **Original** | Skimming within `15m` of water or terrain builds an upward air cushion (`+10 m/s` max) and up to `+18%` speed gain. |
| **Terrain Avoidance Push (<10m)** | **Original** (Accessibility-togglable) | When Flight Assist is enabled, altitude `<10m` or an approaching cliff (`26m` forward spherecast) gently lifts velocity and nudges pitch upward so players never get stuck. |

---

## 2. Preset Comparison (`Assets/Data/FlightProfiles/`)

| Parameter | Relaxed (`FlightFeelProfile_Relaxed`) | Standard (`FlightFeelProfile_Standard`) | Sporty (`FlightFeelProfile_Sporty`) |
|---|---:|---:|---:|
| **Cruise / Skim Speed** | `72` / `40` m/s | `88` / `48` m/s | `102` / `56` m/s |
| **Accelerate / Brake / Glide** | `1.40x` / `0.60x` / `0.75x` | `1.55x` / `0.55x` / `0.72x` | `1.70x` / `0.50x` / `0.70x` |
| **Throttle Ramp Time** | `2.2` s | `2.0` s | `1.7` s |
| **Max Bank / Max Pitch** | `45°` / `±22°` | `60°` / `±30°` | `68°` / `±36°` |
| **Bank / Pitch SmoothDamp** | `0.26s` / `0.25s` | `0.20s` / `0.20s` | `0.14s` / `0.15s` |
| **Auto-Level Pitch Strength** | `1.00` (full gentle level) | `0.85` | `0.60` (holds pitch longer) |
| **Bank-to-Yaw Factor** | `0.82` | `0.92` | `1.12` |
| **Barrel Roll Duration / Burst** | `0.65s` / `+5 m/s` | `0.55s` / `+8 m/s` | `0.45s` / `+12 m/s` |
| **Ground Effect Cushion / Speed** | `12 m/s` / `+14%` | `10 m/s` / `+18%` | `9 m/s` / `+22%` |
| **Terrain Avoidance Alt / Push** | `12m` / `18 m/s` | `10m` / `14 m/s` | `8m` / `12 m/s` |
| **Camera Pos / Rot Lag** | `0.34s` / `0.44s` | `0.30s` / `0.40s` | `0.26s` / `0.34s` |
| **Camera Roll with Bank** | `25%` | `30%` | `35%` |
| **Max Speed FOV Bonus** | `+10°` | `+14°` | `+16°` |

---

## 3. Complete Parameter Dictionary (Higher vs. Lower Feel)

### Speed & Throttle

| Parameter | Standard | What It Changes | Higher Feels... | Lower Feels... |
|---|---:|---|---|---|
| `cruiseBandSpeed` | `88` m/s | Base speed above 150m altitude | Faster globe-trotting between continents | Slower, panoramic high-altitude sightseeing |
| `skimBandSpeed` | `48` m/s | Base speed below 30m altitude | Thrilling high-speed island skimming | Relaxed, easy lining up for Shimmer Rings |
| `accelerateMultiplier` | `1.55x` | Top throttle multiplier when boosting | Punchy turbo surge to cross open ocean | Subtle cruising speedup |
| `brakeMultiplier` | `0.55x` | Air-brake speed multiplier | Heavy braking to hover near landmarks | Gentle slowdown that preserves momentum |
| `glideMultiplier` | `0.72x` | Target speed fraction while gliding | Fast sailplane glide | Floaty, slow drift for photography |
| `throttleRampTime` | `2.0` s | Seconds to ramp speed up/down | Heavy, weighty airliner momentum | Instant, snappy arcade speed changes |
| `diveSpeedGainRate` | `14` m/s² | Speed gained per second diving | Exhilarating swoop acceleration into Skim band | Constant-speed, flat-feeling dives |
| `climbSpeedLossRate` | `9` m/s² | Speed bled per second climbing | Realistic gravity drag (can trigger soft stalls) | Effortless vertical climbs without speed loss |

### Target Attitude & Carving

| Parameter | Standard | What It Changes | Higher Feels... | Lower Feels... |
|---|---:|---|---|---|
| `maxBankAngle` | `60°` | Peak wing bank at full stick deflection | Dramatic knife-edge turns & huge ring scores | Flat, stable, beginner-friendly turns |
| `maxPitchAngle` | `30°` | Peak climb/dive angle | Steep rollercoaster dives & climbs | Gentle, calm altitude adjustments |
| `bankSmoothTime` | `0.20` s | SmoothDamp time to reach target bank | Heavy, lazy wing inertia | Instant, twitchy arcade snap |
| `pitchSmoothTime` | `0.20` s | SmoothDamp time to reach target pitch | Smooth, floating vertical arcs | Crisp, immediate nose response |
| `autoLevelPitchStrength` | `0.85` | Self-leveling when stick is neutral | Plane always returns to level horizon automatically | Plane holds its climb/dive angle hands-free |
| `bankToYawFactor` | `0.92` | Turn rate per degree of bank | Tight, agile circling around sea stacks | Wide, sweeping airliner turns |
| `yawSpeedReference` | `50` m/s | Speed where yaw speed-factor = 1.0 | Tighter turns need faster airspeed | Responsive turns even at slow skim speeds |

### Barrel Roll, Soft Stalls & Soft Bounce

| Parameter | Standard | What It Changes | Higher Feels... | Lower Feels... |
|---|---:|---|---|---|
| `barrelRollDuration` | `0.55` s | Time for 360° roll | Slow, graceful display roll | Snappy, high-energy stunt snap |
| `doubleFlickWindow` | `0.28` s | Max gap between double-flicks | Easier to trigger accidentally when wobbling | Requires crisp, intentional double-tap |
| `stallSpeedThreshold` | `22` m/s | Speed that triggers soft stall in steep climb | Stalls happen sooner when climbing slowly | Almost impossible to stall |
| `stallNoseDropAngle` | `16°` | Nose-down dip during soft stall | Faster, steeper speed recovery | Barely noticeable gentle dip |
| `bounceSpeedRetention` | `0.65` | Speed kept after grazing a cliff/ocean | Bouncy, energetic ricochet | Soft, cushioned deflection |
| `bounceRealignDuration` | `0.50` s | Time to smoothly realign heading after bounce | Long, gliding recovery arc | Quick snap back to player steering |

### Ground Effect, Terrain Avoidance & Lazy Camera

| Parameter | Standard | What It Changes | Higher Feels... | Lower Feels... |
|---|---:|---|---|---|
| `groundEffectMaxCushion` | `10` m/s | Peak upward buoyancy at 0m alt | Springy hovercraft cushion over waves | Subtle skim lift; easier to kiss the water |
| `groundEffectSpeedBonus` | `0.18` | Up to +18% speed bonus <15m | Exciting speed surge when wave-skimming | Purely visual low flying |
| `terrainAvoidanceAltitude` | `10` m | Height where auto-lift assists player | Extra-safe clearance above beaches/water | Closer skimming allowed before assist engages |
| `cameraPositionLag` | `0.30` s | Lazy camera chase delay | Dreamy, swooping drift behind turns | Rigid, glued-to-tail camera |
| `cameraRotationLag` | `0.40` s | Lazy camera turn-follow delay | Sweeping cinematic side-glimpses of the wings | Locked forward view |
| `cameraBankRollFactor` | `0.30` | Camera lean with plane bank (25–35%) | Immersive banking horizon tilt | Flat, motion-sickness-free horizon (0% when `_VFXIntensity = 0`) |
| `speedFovMaxBonus` | `14°` | Extra FOV at top speed | Dramatic warp-speed rush (scaled by `_VFXIntensity`) | Calm, fixed focal length |

---

## 4. Controls (`InputSystem_Actions` → `"Flight"` Action Map)

| Action | Gamepad | Keyboard |
|---|---|---|
| **Steer (Bank / Pitch)** | Left Stick | `W/A/S/D` or Arrow Keys |
| **Accelerate (Boost)** | `RT` or `A` (South) | `Left Shift` |
| **Brake (Air-Brake)** | `LT` or `B` (East) | `Left Ctrl` |
| **Glide (Cut Prop & Audio)** | `LB` (Left Shoulder) | `Space` |
| **Barrel Roll** | `RB` / `X` (West) or Double-Flick Left/Right | `Q` (Left) / `E` (Right) or Double-Tap `A`/`D` |
| **Look** | Right Stick | Mouse Delta |
