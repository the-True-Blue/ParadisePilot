using UnityEngine;
using ParadisePilot.Core;

namespace ParadisePilot.Flight
{
    /// <summary>
    /// Spawns stylized water spray & wake particles directly on the curved ocean surface
    /// whenever the aircraft skims below 3m altitude over water.
    /// Emission scales smoothly with airspeed and global _VFXIntensity (0-1).
    /// </summary>
    public class WaterSkimVFX : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ArcadeFlightController flightController;
        [SerializeField] private ParticleSystem sprayParticles;
        [SerializeField] private ParticleSystem wakeParticles;

        [Header("Skim Thresholds")]
        [Tooltip("Maximum altitude above water (m) that triggers water skim spray & wake.")]
        [SerializeField] private float maxSkimAltitude = 3.0f;

        [Tooltip("Height offset above ocean sphere surface so particles never Z-fight.")]
        [SerializeField] private float surfaceOffset = 0.25f;

        [Tooltip("Peak spray emission rate (particles/sec) at 0m altitude & full speed.")]
        [SerializeField] private float maxSprayRate = 55f;

        [Tooltip("Peak wake ribbon emission rate (particles/sec) at 0m altitude.")]
        [SerializeField] private float maxWakeRate = 32f;

        private PlanetDescriptor planet;
        private bool isSkimmingWater;

        public bool IsSkimmingWater => isSkimmingWater;

        private void Awake()
        {
            if (flightController == null)
            {
                flightController = GetComponentInParent<ArcadeFlightController>();
            }
        }

        private void Start()
        {
            planet = PlanetDescriptor.Instance;
            SetEmissionRates(0f, 0f);
        }

        private void LateUpdate()
        {
            if (flightController == null) return;
            if (planet == null)
            {
                planet = PlanetDescriptor.Instance;
                if (planet == null) return;
            }

            Vector3 pos = flightController.transform.position;
            Vector3 planetUp = planet.GetUpVector(pos);
            Vector3 down = -planetUp;

            // Check if directly above Water layer within maxSkimAltitude
            bool overWater = false;
            float waterAlt = maxSkimAltitude + 1f;
            Vector3 waterPoint = planet.Center + planetUp * (planet.OceanRadius + surfaceOffset);

            if (Physics.Raycast(pos, down, out RaycastHit hit, maxSkimAltitude + 1.5f, planet.WaterLayer | planet.TerrainLayer))
            {
                int hitMask = 1 << hit.collider.gameObject.layer;
                if ((hitMask & planet.WaterLayer.value) != 0 && hit.distance <= maxSkimAltitude)
                {
                    overWater = true;
                    waterAlt = hit.distance;
                    waterPoint = hit.point + planetUp * surfaceOffset;
                }
            }
            else
            {
                // Fallback to geometric ocean sphere radius
                float oceanAlt = planet.GetAltitudeAboveOcean(pos);
                if (oceanAlt <= maxSkimAltitude)
                {
                    overWater = true;
                    waterAlt = Mathf.Max(0f, oceanAlt);
                }
            }

            isSkimmingWater = overWater;
            float vfx = VFXAccessibilityGlobals.VFXIntensity;

            if (!overWater || vfx <= 0.001f)
            {
                SetEmissionRates(0f, 0f);
                return;
            }

            float proximity = 1f - Mathf.Clamp01(waterAlt / Mathf.Max(0.1f, maxSkimAltitude));
            float speedFactor = Mathf.Clamp01(flightController.CurrentSpeed / 55f);
            float intensity = proximity * speedFactor * vfx;

            Vector3 forwardTangent = Vector3.ProjectOnPlane(flightController.transform.forward, planetUp).normalized;
            if (forwardTangent.sqrMagnitude < 0.001f) forwardTangent = Vector3.Cross(planetUp, Vector3.right).normalized;
            Quaternion surfaceRot = Quaternion.LookRotation(forwardTangent, planetUp);

            if (sprayParticles != null)
            {
                sprayParticles.transform.SetPositionAndRotation(waterPoint, surfaceRot);
            }
            if (wakeParticles != null)
            {
                wakeParticles.transform.SetPositionAndRotation(waterPoint - forwardTangent * 1.4f, surfaceRot);
            }

            SetEmissionRates(maxSprayRate * intensity, maxWakeRate * intensity);
        }

        private void SetEmissionRates(float sprayRate, float wakeRate)
        {
            if (sprayParticles != null)
            {
                var em = sprayParticles.emission;
                em.rateOverTime = sprayRate;
            }
            if (wakeParticles != null)
            {
                var em = wakeParticles.emission;
                em.rateOverTime = wakeRate;
            }
        }
    }
}
