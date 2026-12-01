using UnityEngine;
using ParadisePilot.Core;

namespace ParadisePilot.Flight
{
    /// <summary>
    /// Drives the Full Screen Pass Renderer Feature speed-lines material based on aircraft airspeed & boost.
    /// Always respects global _VFXIntensity (0-1) for accessibility (zero strobing).
    /// </summary>
    public class SpeedLinesController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ArcadeFlightController flightController;
        [SerializeField] private Material speedLinesMaterial;

        [Header("Speed Thresholds (m/s)")]
        [Tooltip("Airspeed where subtle edge speed lines begin to fade in.")]
        [SerializeField] private float minSpeedThreshold = 62f;

        [Tooltip("Airspeed where speed lines reach peak intensity.")]
        [SerializeField] private float maxSpeedThreshold = 128f;

        [Tooltip("Extra intensity boost while holding Accelerate/Boost.")]
        [Range(0f, 0.5f)]
        [SerializeField] private float boostBonusIntensity = 0.25f;

        [Tooltip("SmoothDamp time (s) for intensity transitions (no sudden flashes).")]
        [SerializeField] private float smoothTime = 0.25f;

        private static readonly int SpeedLineIntensityID = Shader.PropertyToID("_SpeedLineIntensity");

        private float currentIntensity;
        private float intensityVelocity;

        public float CurrentIntensity => currentIntensity;

        private void Awake()
        {
            if (flightController == null)
            {
                flightController = GetComponentInParent<ArcadeFlightController>();
                if (flightController == null)
                {
                    flightController = FindAnyObjectByType<ArcadeFlightController>();
                }
            }
        }

        private void OnDisable()
        {
            if (speedLinesMaterial != null)
            {
                speedLinesMaterial.SetFloat(SpeedLineIntensityID, 0f);
            }
        }

        private void Update()
        {
            if (speedLinesMaterial == null || flightController == null) return;

            float speedFactor = Mathf.InverseLerp(minSpeedThreshold, maxSpeedThreshold, flightController.CurrentSpeed);
            float target = speedFactor;
            if (flightController.IsBoosting)
            {
                target = Mathf.Clamp01(target + boostBonusIntensity);
            }

            // Accessibility rule: multiply by global _VFXIntensity
            target *= VFXAccessibilityGlobals.VFXIntensity;

            currentIntensity = Mathf.SmoothDamp(currentIntensity, target, ref intensityVelocity, Mathf.Max(0.05f, smoothTime));
            speedLinesMaterial.SetFloat(SpeedLineIntensityID, currentIntensity);
        }
    }
}
