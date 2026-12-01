using UnityEngine;

namespace ParadisePilot.Flight
{
    /// <summary>
    /// Spins the aircraft's Propeller_Pivot smoothly around its local forward (+Z) axis.
    /// Responds to aircraft airspeed and glide state (holding Glide cuts prop spin in Phase 2).
    /// Attach directly to Propeller_Pivot whose origin is snapped to the propeller hub center.
    /// </summary>
    public class PropellerSpinner : MonoBehaviour
    {
        [Header("Spin Speed (Degrees / Second)")]
        [Tooltip("Baseline propeller spin speed while cruising.")]
        [SerializeField] private float cruiseSpinSpeed = 1440f;

        [Tooltip("Maximum propeller spin speed while boosting or diving fast.")]
        [SerializeField] private float maxSpinSpeed = 2400f;

        [Tooltip("Idle windmill spin speed while gliding (0 = fully stopped).")]
        [SerializeField] private float glideSpinSpeed = 45f;

        [Header("Responsiveness")]
        [Tooltip("Seconds for propeller spin speed to ease toward target RPM.")]
        [SerializeField] private float spinSmoothTime = 0.25f;

        [Tooltip("Spin direction (+1 clockwise looking forward, -1 counter-clockwise).")]
        [SerializeField] private float spinDirection = 1f;

        [Header("Optional Flight Coupling")]
        [Tooltip("Optional reference to ArcadeFlightController to scale spin speed with airspeed.")]
        [SerializeField] private ArcadeFlightController flightController;

        [Tooltip("Airspeed (m/s) corresponding to baseline cruiseSpinSpeed.")]
        [SerializeField] private float referenceCruiseSpeed = 45f;

        [Tooltip("Airspeed (m/s) corresponding to maxSpinSpeed.")]
        [SerializeField] private float referenceMaxSpeed = 120f;

        private float currentSpinSpeed;
        private float spinVelocity;
        private bool isGliding;

        /// <summary>Current angular velocity in degrees per second.</summary>
        public float CurrentSpinSpeed => currentSpinSpeed;

        /// <summary>Normalized spin factor (0 = stopped/gliding, 1 = max).</summary>
        public float NormalizedSpin => maxSpinSpeed > 0.01f ? Mathf.Clamp01(currentSpinSpeed / maxSpinSpeed) : 0f;

        /// <summary>Whether the propeller is currently cut for gliding.</summary>
        public bool IsGliding => isGliding;

        private void Awake()
        {
            if (flightController == null)
            {
                flightController = GetComponentInParent<ArcadeFlightController>();
            }
            currentSpinSpeed = cruiseSpinSpeed;
        }

        /// <summary>
        /// Enables or disables glide mode (cutting engine thrust & propeller spin).
        /// </summary>
        public void SetGliding(bool gliding)
        {
            isGliding = gliding;
        }

        private void Update()
        {
            float targetSpeed = cruiseSpinSpeed;

            if (isGliding)
            {
                targetSpeed = glideSpinSpeed;
            }
            else if (flightController != null)
            {
                float t = Mathf.InverseLerp(referenceCruiseSpeed, referenceMaxSpeed, flightController.CurrentSpeed);
                targetSpeed = Mathf.Lerp(cruiseSpinSpeed, maxSpinSpeed, t);
            }

            currentSpinSpeed = Mathf.SmoothDamp(currentSpinSpeed, targetSpeed, ref spinVelocity, Mathf.Max(0.01f, spinSmoothTime));

            // Spin strictly around the pivot's local forward (+Z) axis
            transform.Rotate(Vector3.forward, currentSpinSpeed * spinDirection * Time.deltaTime, Space.Self);
        }
    }
}
