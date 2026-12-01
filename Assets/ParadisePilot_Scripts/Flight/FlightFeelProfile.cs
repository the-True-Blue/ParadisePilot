using UnityEngine;

namespace ParadisePilot.Flight
{
    public enum FlightFeelPresetType
    {
        Relaxed,
        Standard,
        Sporty
    }

    /// <summary>
    /// Data-driven tuning profile for Paradise Pilot's Wii Sports Resort inspired spherical flight.
    /// Zero hard-coded flight constants: swap between Relaxed, Standard, and Sporty presets at runtime.
    /// </summary>
    [CreateAssetMenu(fileName = "FlightFeelProfile_Standard", menuName = "Paradise Pilot/Flight Feel Profile")]
    public class FlightFeelProfile : ScriptableObject
    {
        [Header("Preset Identity")]
        public FlightFeelPresetType presetType = FlightFeelPresetType.Standard;
        public string presetDisplayName = "Standard (Wii Sports Resort)";
        [TextArea(2, 3)]
        public string description = "Balanced Island Flyover feel: 60° max bank, ±30° pitch, smooth 0.2s attitude easing, and lazy horizon-leveled chase camera.";

        [Header("Speed & Throttle (Cruise Default, ~2s Ramp)")]
        [Tooltip("Base cruising speed in the high-altitude Cruise Band (> 150m).")]
        public float cruiseBandSpeed = 88f;

        [Tooltip("Base agile cruising speed in the low-altitude Skim Band (< 30m).")]
        public float skimBandSpeed = 48f;

        [Tooltip("Multiplier when holding Accelerate/Boost.")]
        public float accelerateMultiplier = 1.55f;

        [Tooltip("Multiplier when holding Brake/Air-Brake.")]
        public float brakeMultiplier = 0.55f;

        [Tooltip("Multiplier when holding Glide (cuts prop spin/audio).")]
        public float glideMultiplier = 0.72f;

        [Tooltip("Time in seconds for accelerate/brake throttle to smoothly ramp (~2s).")]
        public float throttleRampTime = 2.0f;

        [Tooltip("Extra speed gained per second while diving nose-down.")]
        public float diveSpeedGainRate = 14f;

        [Tooltip("Speed lost per second while climbing nose-up.")]
        public float climbSpeedLossRate = 9f;

        [Tooltip("Absolute minimum forward speed (m/s).")]
        public float minFlightSpeed = 16f;

        [Tooltip("Absolute maximum forward speed (m/s).")]
        public float maxFlightSpeed = 145f;

        [Header("Attitude Targets (Wii Sports Resort Style)")]
        [Tooltip("Maximum target bank angle when stick is fully deflected left/right (deg).")]
        [Range(25f, 80f)]
        public float maxBankAngle = 60f;

        [Tooltip("Maximum target pitch up/down angle (deg).")]
        [Range(15f, 50f)]
        public float maxPitchAngle = 30f;

        [Tooltip("SmoothDamp time to ease toward target bank angle (~0.2s).")]
        [Range(0.05f, 0.6f)]
        public float bankSmoothTime = 0.20f;

        [Tooltip("SmoothDamp time to ease toward target pitch angle (~0.2s).")]
        [Range(0.05f, 0.6f)]
        public float pitchSmoothTime = 0.20f;

        [Tooltip("How strongly pitch gently self-levels when stick is released and Flight Assist is on (0-1).")]
        [Range(0f, 1f)]
        public float autoLevelPitchStrength = 0.85f;

        [Tooltip("Nose-follows-bank multiplier: yawRate (deg/s) = currentBankDeg * bankToYawFactor * speedFactor.")]
        public float bankToYawFactor = 0.92f;

        [Tooltip("Reference airspeed (m/s) where speedFactor equals 1.0.")]
        public float yawSpeedReference = 50f;

        [Tooltip("Minimum speed factor applied to bank-coupled yaw at slow speeds.")]
        public float minYawSpeedFactor = 0.75f;

        [Tooltip("Maximum speed factor applied to bank-coupled yaw at high speeds.")]
        public float maxYawSpeedFactor = 1.40f;

        [Header("Barrel Roll")]
        [Tooltip("Duration in seconds of a full 360° barrel roll.")]
        public float barrelRollDuration = 0.55f;

        [Tooltip("Cooldown in seconds between barrel rolls.")]
        public float barrelRollCooldown = 0.35f;

        [Tooltip("Max time window (s) between two quick horizontal stick flicks to trigger a barrel roll.")]
        public float doubleFlickWindow = 0.28f;

        [Tooltip("Horizontal input threshold (0-1) that counts as a flick.")]
        [Range(0.5f, 0.95f)]
        public float doubleFlickThreshold = 0.75f;

        [Tooltip("Subtle forward speed boost (m/s) during a barrel roll.")]
        public float barrelRollSpeedBurst = 8f;

        [Header("Soft Stalls (Forgiving Auto-Recovery)")]
        [Tooltip("Airspeed (m/s) below which a steep climb triggers a gentle soft stall.")]
        public float stallSpeedThreshold = 22f;

        [Tooltip("Climb angle (deg nose-up) above which low speed triggers a soft stall.")]
        public float stallClimbAngleThreshold = 20f;

        [Tooltip("Gentle nose-down angle (deg) during stall recovery to rebuild airspeed.")]
        public float stallNoseDropAngle = 16f;

        [Tooltip("Airspeed (m/s) at which soft stall automatically ends.")]
        public float stallRecoverySpeed = 32f;

        [Tooltip("Speed rebuild acceleration (m/s²) while nose drops during a soft stall.")]
        public float stallSpeedRebuildRate = 18f;

        [Header("Soft Bounce Collision Recovery")]
        [Tooltip("Fraction of speed retained after grazing terrain or water.")]
        [Range(0.2f, 0.95f)]
        public float bounceSpeedRetention = 0.65f;

        [Tooltip("Outward planet-up lift ratio added to bounce velocity so plane always escapes.")]
        [Range(0.1f, 0.8f)]
        public float bounceOutwardLiftRatio = 0.38f;

        [Tooltip("Seconds over which plane reflects and smoothly realigns to level heading (0.5s).")]
        public float bounceRealignDuration = 0.50f;

        [Tooltip("Minimum delay between collision bounces (s).")]
        public float bounceCooldown = 0.40f;

        [Header("Ground Effect (< 15m) & Terrain Avoidance (< 10m)")]
        [Tooltip("Peak upward air-cushion velocity (m/s) at 0m altitude inside ground effect.")]
        public float groundEffectMaxCushion = 10f;

        [Tooltip("Maximum speed gain fraction (+18% = 0.18) while skimming inside ground effect.")]
        [Range(0f, 0.4f)]
        public float groundEffectSpeedBonus = 0.18f;

        [Tooltip("Altitude (m) below which gentle terrain avoidance lift engages (when Flight Assist is on).")]
        public float terrainAvoidanceAltitude = 10f;

        [Tooltip("Upward push strength (m/s) from terrain avoidance below 10m.")]
        public float terrainAvoidancePush = 14f;

        [Tooltip("Forward probe distance (m) for gentle anticipatory obstacle lift.")]
        public float terrainLookAheadDistance = 26f;

        [Header("Lazy Follow Camera (Wii Sports Resort Style)")]
        [Tooltip("Follow distance behind plane in Skim Band.")]
        public float skimCameraDistance = 13.5f;

        [Tooltip("Height above plane along planetUp in Skim Band.")]
        public float skimCameraHeight = 4.2f;

        [Tooltip("Base Field of View in Skim Band (deg).")]
        public float skimCameraBaseFOV = 56f;

        [Tooltip("Follow distance behind plane in Cruise Band.")]
        public float cruiseCameraDistance = 23f;

        [Tooltip("Height above plane along planetUp in Cruise Band.")]
        public float cruiseCameraHeight = 7.8f;

        [Tooltip("Base Field of View in Cruise Band (deg).")]
        public float cruiseCameraBaseFOV = 68f;

        [Tooltip("Additional FOV widening (deg) at maximum speed (scaled by _VFXIntensity).")]
        public float speedFovMaxBonus = 14f;

        [Tooltip("Lazy position follow lag time in seconds (~0.3s).")]
        [Range(0.05f, 0.8f)]
        public float cameraPositionLag = 0.30f;

        [Tooltip("Lazy rotation follow lag time in seconds (~0.4s).")]
        [Range(0.05f, 0.8f)]
        public float cameraRotationLag = 0.40f;

        [Tooltip("Fraction of aircraft bank angle applied as camera roll (0.25 - 0.35).")]
        [Range(0f, 0.5f)]
        public float cameraBankRollFactor = 0.30f;

        [Tooltip("Distance ahead of the aircraft nose that the camera looks toward.")]
        public float cameraLookAheadDistance = 14f;

        [Tooltip("Lateral look-ahead offset when banking into a turn.")]
        public float cameraTurnLookAhead = 4.5f;

        [Tooltip("SmoothDamp time for FOV transitions (s).")]
        public float cameraFovSmoothTime = 0.35f;

        /// <summary>
        /// Applies preset defaults for Relaxed, Standard, or Sporty profiles.
        /// </summary>
        public void ApplyPresetDefaults(FlightFeelPresetType type)
        {
            presetType = type;
            switch (type)
            {
                case FlightFeelPresetType.Relaxed:
                    presetDisplayName = "Relaxed (Sightseeing)";
                    description = "Cozy, ultra-forgiving sightseeing preset with gentler 45° banks, ±22° pitch, slower speeds, and subtle 20% camera roll.";
                    cruiseBandSpeed = 72f;
                    skimBandSpeed = 40f;
                    accelerateMultiplier = 1.40f;
                    brakeMultiplier = 0.60f;
                    glideMultiplier = 0.75f;
                    throttleRampTime = 2.2f;
                    diveSpeedGainRate = 10f;
                    climbSpeedLossRate = 7f;
                    minFlightSpeed = 18f;
                    maxFlightSpeed = 120f;

                    maxBankAngle = 45f;
                    maxPitchAngle = 22f;
                    bankSmoothTime = 0.26f;
                    pitchSmoothTime = 0.25f;
                    autoLevelPitchStrength = 1.0f;
                    bankToYawFactor = 0.82f;
                    yawSpeedReference = 45f;
                    minYawSpeedFactor = 0.80f;
                    maxYawSpeedFactor = 1.25f;

                    barrelRollDuration = 0.65f;
                    barrelRollCooldown = 0.45f;
                    barrelRollSpeedBurst = 5f;

                    stallSpeedThreshold = 20f;
                    stallClimbAngleThreshold = 20f;
                    stallNoseDropAngle = 14f;
                    stallRecoverySpeed = 28f;
                    stallSpeedRebuildRate = 20f;

                    groundEffectMaxCushion = 12f;
                    groundEffectSpeedBonus = 0.14f;
                    terrainAvoidanceAltitude = 12f;
                    terrainAvoidancePush = 18f;

                    cameraPositionLag = 0.34f;
                    cameraRotationLag = 0.44f;
                    cameraBankRollFactor = 0.25f;
                    speedFovMaxBonus = 10f;
                    break;

                case FlightFeelPresetType.Sporty:
                    presetDisplayName = "Sporty (Acrobatic)";
                    description = "Snappy stunt & photo-carving preset: 68° bank, ±36° pitch, 0.14s attitude response, sharper carving yaw, and dynamic 35% camera roll.";
                    cruiseBandSpeed = 102f;
                    skimBandSpeed = 56f;
                    accelerateMultiplier = 1.70f;
                    brakeMultiplier = 0.50f;
                    glideMultiplier = 0.70f;
                    throttleRampTime = 1.7f;
                    diveSpeedGainRate = 18f;
                    climbSpeedLossRate = 11f;
                    minFlightSpeed = 16f;
                    maxFlightSpeed = 165f;

                    maxBankAngle = 68f;
                    maxPitchAngle = 36f;
                    bankSmoothTime = 0.14f;
                    pitchSmoothTime = 0.15f;
                    autoLevelPitchStrength = 0.60f;
                    bankToYawFactor = 1.12f;
                    yawSpeedReference = 55f;
                    minYawSpeedFactor = 0.80f;
                    maxYawSpeedFactor = 1.55f;

                    barrelRollDuration = 0.45f;
                    barrelRollCooldown = 0.25f;
                    barrelRollSpeedBurst = 12f;

                    stallSpeedThreshold = 24f;
                    stallClimbAngleThreshold = 24f;
                    stallNoseDropAngle = 18f;
                    stallRecoverySpeed = 35f;
                    stallSpeedRebuildRate = 18f;

                    groundEffectMaxCushion = 9f;
                    groundEffectSpeedBonus = 0.22f;
                    terrainAvoidanceAltitude = 8f;
                    terrainAvoidancePush = 12f;

                    cameraPositionLag = 0.26f;
                    cameraRotationLag = 0.34f;
                    cameraBankRollFactor = 0.35f;
                    speedFovMaxBonus = 16f;
                    break;

                case FlightFeelPresetType.Standard:
                default:
                    presetDisplayName = "Standard (Wii Sports Resort)";
                    description = "Signature Island Flyover feel: 60° max bank, ±30° pitch, 0.2s SmoothDamp attitude easing, 2s throttle ramp, and 30% rolling lazy camera.";
                    cruiseBandSpeed = 88f;
                    skimBandSpeed = 48f;
                    accelerateMultiplier = 1.55f;
                    brakeMultiplier = 0.55f;
                    glideMultiplier = 0.72f;
                    throttleRampTime = 2.0f;
                    diveSpeedGainRate = 14f;
                    climbSpeedLossRate = 9f;
                    minFlightSpeed = 16f;
                    maxFlightSpeed = 145f;

                    maxBankAngle = 60f;
                    maxPitchAngle = 30f;
                    bankSmoothTime = 0.20f;
                    pitchSmoothTime = 0.20f;
                    autoLevelPitchStrength = 0.85f;
                    bankToYawFactor = 0.92f;
                    yawSpeedReference = 50f;
                    minYawSpeedFactor = 0.75f;
                    maxYawSpeedFactor = 1.40f;

                    barrelRollDuration = 0.55f;
                    barrelRollCooldown = 0.35f;
                    barrelRollSpeedBurst = 8f;

                    stallSpeedThreshold = 22f;
                    stallClimbAngleThreshold = 20f;
                    stallNoseDropAngle = 16f;
                    stallRecoverySpeed = 32f;
                    stallSpeedRebuildRate = 18f;

                    groundEffectMaxCushion = 10f;
                    groundEffectSpeedBonus = 0.18f;
                    terrainAvoidanceAltitude = 10f;
                    terrainAvoidancePush = 14f;

                    cameraPositionLag = 0.30f;
                    cameraRotationLag = 0.40f;
                    cameraBankRollFactor = 0.30f;
                    speedFovMaxBonus = 14f;
                    break;
            }
        }
    }
}
