using UnityEngine;
using ParadisePilot.Core;

namespace ParadisePilot.Flight
{
    /// <summary>
    /// Wii Sports Resort style Lazy Spherical Chase Camera for Paradise Pilot.
    /// Implements:
    /// - Lazy position follow (~0.3s lag) and lazy rotation follow (~0.4s lag)
    /// - Subtle roll with aircraft bank (25-35%, scaled by accessibility & _VFXIntensity)
    /// - Forward & turn-leading look-ahead
    /// - Dynamic FOV widening with speed and altitude band (scaled by accessibility & _VFXIntensity)
    /// - Planet-normal horizon leveling everywhere on the 500m sphere (including poles)
    /// - Smooth Perlin trauma camera shake (zero strobing, scaled by _VFXIntensity)
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class FlightCamera : MonoBehaviour
    {
        [Header("Target & Fallback Profile")]
        [SerializeField] private ArcadeFlightController targetFlightController;

        [Header("Accessibility Multipliers (Driven by Phase 5 Options)")]
        [Range(0f, 1.5f)]
        [SerializeField] private float cameraRollScale = 1f;

        [Range(0f, 1.5f)]
        [SerializeField] private float cameraFovScale = 1f;

        [Range(0f, 1.5f)]
        [SerializeField] private float cameraShakeScale = 1f;

        [Header("Camera Shake Tuning")]
        [SerializeField] private float maxShakeAngle = 2.2f;
        [SerializeField] private float shakeFrequency = 11f;
        [SerializeField] private float traumaDecayRate = 1.8f;

        private Camera cam;
        private PlanetDescriptor planet;

        private Vector3 positionVelocity;
        private float fovVelocity;
        private float currentCameraRoll;
        private float rollVelocity;
        private float shakeTrauma;
        private float shakeSeed;

        public float CameraRollScale { get => cameraRollScale; set => cameraRollScale = Mathf.Clamp(value, 0f, 1.5f); }
        public float CameraFovScale { get => cameraFovScale; set => cameraFovScale = Mathf.Clamp(value, 0f, 1.5f); }
        public float CameraShakeScale { get => cameraShakeScale; set => cameraShakeScale = Mathf.Clamp(value, 0f, 1.5f); }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            shakeSeed = Random.Range(0f, 100f);
        }

        private void Start()
        {
            planet = PlanetDescriptor.Instance;
            if (targetFlightController == null)
            {
                targetFlightController = FindAnyObjectByType<ArcadeFlightController>();
            }

            if (cam != null && targetFlightController != null && targetFlightController.ActiveProfile != null)
            {
                cam.fieldOfView = targetFlightController.ActiveProfile.skimCameraBaseFOV;
            }
        }

        /// <summary>
        /// Adds smooth camera shake trauma (0-1). Multiplied automatically by _VFXIntensity and cameraShakeScale.
        /// </summary>
        public void AddTrauma(float amount)
        {
            shakeTrauma = Mathf.Clamp01(shakeTrauma + amount);
        }

        private void LateUpdate()
        {
            if (targetFlightController == null) return;
            if (planet == null)
            {
                planet = PlanetDescriptor.Instance;
                if (planet == null) return;
            }

            FlightFeelProfile p = targetFlightController.ActiveProfile;
            if (p == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0.00001f) return;

            Transform target = targetFlightController.transform;
            Vector3 planetUp = planet.GetUpVector(target.position);
            float vfxIntensity = VFXAccessibilityGlobals.VFXIntensity;

            // 1. Blend camera framing between Skim Band and Cruise Band
            float alt = targetFlightController.CurrentAltitude;
            float bandFactor = Mathf.InverseLerp(planet.SkimBandMaxAltitude, planet.CruiseBandMinAltitude, alt);

            float targetDistance = Mathf.Lerp(p.skimCameraDistance, p.cruiseCameraDistance, bandFactor);
            float targetHeight = Mathf.Lerp(p.skimCameraHeight, p.cruiseCameraHeight, bandFactor);
            float baseFOV = Mathf.Lerp(p.skimCameraBaseFOV, p.cruiseCameraBaseFOV, bandFactor);

            // 2. Compute ideal chase position behind plane along planet-tangent forward + planetUp
            Vector3 forwardTangent = Vector3.ProjectOnPlane(target.forward, planetUp);
            if (forwardTangent.sqrMagnitude < 0.0001f)
            {
                forwardTangent = Vector3.Cross(planetUp, Vector3.right);
            }
            forwardTangent.Normalize();

            Vector3 rightTangent = Vector3.Cross(planetUp, forwardTangent).normalized;

            Vector3 idealPosition = target.position - (forwardTangent * targetDistance) + (planetUp * targetHeight);

            // Lazy position follow (~0.3s lag via SmoothDamp)
            transform.position = Vector3.SmoothDamp(
                transform.position,
                idealPosition,
                ref positionVelocity,
                Mathf.Max(0.02f, p.cameraPositionLag),
                Mathf.Infinity,
                dt);

            // 3. Look ahead of the plane + lead slightly into banked turns
            float bankNormalized = p.maxBankAngle > 0.01f
                ? Mathf.Clamp(targetFlightController.CurrentBankAngle / p.maxBankAngle, -1f, 1f)
                : 0f;

            Vector3 lookTarget = target.position
                               + (target.forward * p.cameraLookAheadDistance)
                               + (rightTangent * (bankNormalized * p.cameraTurnLookAhead));

            Vector3 lookDir = (lookTarget - transform.position).normalized;
            if (lookDir.sqrMagnitude < 0.0001f) lookDir = forwardTangent;

            // Horizon stays level with planetUp, then gently leans 25-35% into aircraft bank
            Quaternion horizonRotation = Quaternion.LookRotation(lookDir, planetUp);

            float targetRollDeg = -targetFlightController.CurrentBankAngle
                                * p.cameraBankRollFactor
                                * cameraRollScale
                                * vfxIntensity;

            currentCameraRoll = Mathf.SmoothDamp(
                currentCameraRoll,
                targetRollDeg,
                ref rollVelocity,
                Mathf.Max(0.05f, p.cameraRotationLag * 0.7f),
                Mathf.Infinity,
                dt);

            Quaternion rolledTargetRotation = horizonRotation * Quaternion.Euler(0f, 0f, currentCameraRoll);

            // Smooth Perlin shake (zero strobing, scaled by _VFXIntensity)
            if (shakeTrauma > 0.001f)
            {
                float shakeAmt = shakeTrauma * shakeTrauma * maxShakeAngle * cameraShakeScale * vfxIntensity;
                float t = Time.time * shakeFrequency;
                float pitchShake = (Mathf.PerlinNoise(shakeSeed, t) * 2f - 1f) * shakeAmt;
                float yawShake = (Mathf.PerlinNoise(shakeSeed + 31.7f, t) * 2f - 1f) * shakeAmt;
                rolledTargetRotation *= Quaternion.Euler(pitchShake, yawShake, 0f);
                shakeTrauma = Mathf.Max(0f, shakeTrauma - traumaDecayRate * dt);
            }

            // Lazy rotation follow (~0.4s time constant)
            float rotLerp = 1f - Mathf.Exp(-dt / Mathf.Max(0.02f, p.cameraRotationLag));
            transform.rotation = Quaternion.Slerp(transform.rotation, rolledTargetRotation, rotLerp);

            // 4. Dynamic FOV widening with speed (scaled by _VFXIntensity & accessibility)
            if (cam != null)
            {
                float speedFovBonus = targetFlightController.NormalizedSpeed * p.speedFovMaxBonus * cameraFovScale * vfxIntensity;
                float desiredFOV = baseFOV + speedFovBonus;
                cam.fieldOfView = Mathf.SmoothDamp(
                    cam.fieldOfView,
                    desiredFOV,
                    ref fovVelocity,
                    Mathf.Max(0.05f, p.cameraFovSmoothTime),
                    Mathf.Infinity,
                    dt);
            }
        }
    }
}
