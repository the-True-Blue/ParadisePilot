using UnityEngine;
using System;
using System.Collections;
using ParadisePilot.Core;
using ParadisePilot.Flight;

namespace ParadisePilot.Discovery
{
    public enum InsightStream
    {
        Cultural,   // Architecture, folklore, traditions
        Ecology,    // Wildlife, flora, geothermal
        Recreation, // Surf bays, hiking ridges
        Community   // Harbors, natural spring water
    }

    /// <summary>
    /// Wii Sports Resort inspired Shimmer Ring (i-Point) for Paradise Pilot.
    /// Floats above POIs and hidden landmarks on the 500m stylized planet.
    /// Uses Fresnel/scrolling-noise ring visual, collect burst particles, and gentle _VFXIntensity-scaled flash.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ShimmerRing : MonoBehaviour
    {
        [Header("Landmark Metadata")]
        [SerializeField] private string landmarkID = "poi_aegean_stack";
        [SerializeField] private string locationTitle = "The Sunken Spires";
        [TextArea(2, 4)]
        [SerializeField] private string historicalLore = "Ancient limestone sea stacks where migratory gulls rest amidst the Mediterranean breeze.";
        [SerializeField] private InsightStream streamType = InsightStream.Cultural;

        [Header("Ring Visuals & VFX")]
        [SerializeField] private float ringRadius = 8f;
        [SerializeField] private Color ringColor = new Color(0.25f, 0.92f, 1f, 0.95f);
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private ParticleSystem collectBurstParticles;
        [SerializeField] private Light collectFlashLight;
        [SerializeField] private float collectFlashIntensity = 5.0f;
        [SerializeField] private float collectFlashDuration = 0.35f;
        [SerializeField] private float spinDegreesPerSecond = 28f;

        [Header("Audio")]
        [SerializeField] private AudioClip proximityChirpSound;
        [SerializeField] private AudioClip ringCollectSound;

        [Header("Camera Framing Target")]
        [Tooltip("Transform that the camera will frame when the photo snapshot is taken.")]
        [SerializeField] private Transform photoSubjectTarget;

        [Header("Radar Detection")]
        [Tooltip("Distance at which the cockpit radar starts chirping.")]
        [SerializeField] private float radarDetectionRange = 350f;

        // Events
        public static event Action<ShimmerRing, PhotoScoreData> OnRingCollected;

        private bool isCollected;
        [SerializeField] private AudioSource audioSource;
        private Collider triggerCollider;
        private float nextRadarChirpTime;

        public string LandmarkID => landmarkID;
        public string LocationTitle => locationTitle;
        public string HistoricalLore => historicalLore;
        public InsightStream StreamType => streamType;
        public Transform PhotoSubjectTarget => photoSubjectTarget != null ? photoSubjectTarget : transform;
        public bool IsCollected => isCollected;

        private void Awake()
        {
            triggerCollider = GetComponent<Collider>();
            triggerCollider.isTrigger = true;

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.spatialBlend = 0.7f;
            }
            audioSource.playOnAwake = false;

            if (visualRoot == null)
            {
                Transform child = transform.Find("Visual_Ring");
                if (child != null) visualRoot = child.gameObject;
            }

            if (collectFlashLight != null)
            {
                collectFlashLight.intensity = 0f;
                collectFlashLight.enabled = false;
            }
        }

        private void Start()
        {
            if (PlanetDescriptor.Instance != null)
            {
                Vector3 planetUp = PlanetDescriptor.Instance.GetUpVector(transform.position);
                transform.rotation = SphericalMath.AlignToPlanetNormal(transform.rotation, planetUp);
            }
        }

        private void Update()
        {
            if (isCollected) return;

            if (visualRoot != null)
            {
                visualRoot.transform.Rotate(Vector3.forward, spinDegreesPerSecond * Time.deltaTime, Space.Self);
            }
        }

        public void ProcessRadarPing(Vector3 aircraftPosition)
        {
            if (isCollected) return;

            float distance = Vector3.Distance(aircraftPosition, transform.position);
            if (distance > radarDetectionRange) return;

            float normalizedDist = distance / radarDetectionRange;
            float chirpInterval = Mathf.Lerp(0.12f, 1.2f, normalizedDist);

            if (Time.time >= nextRadarChirpTime)
            {
                nextRadarChirpTime = Time.time + chirpInterval;
                if (proximityChirpSound != null && audioSource != null)
                {
                    audioSource.pitch = Mathf.Lerp(1.4f, 0.9f, normalizedDist);
                    audioSource.PlayOneShot(proximityChirpSound, 0.4f);
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (isCollected) return;

            ArcadeFlightController flight = other.GetComponentInParent<ArcadeFlightController>();
            if (flight != null)
            {
                CollectRing(flight);
            }
        }

        private void CollectRing(ArcadeFlightController flight)
        {
            isCollected = true;
            if (triggerCollider != null) triggerCollider.enabled = false;

            // 1. Play tactile chime cleanly without immediately destroying AudioSource
            if (ringCollectSound != null && audioSource != null)
            {
                audioSource.pitch = 1.0f;
                audioSource.PlayOneShot(ringCollectSound, 0.9f);
            }

            // 2. Collect burst particles & smooth _VFXIntensity-scaled flash (no strobing)
            float vfx = VFXAccessibilityGlobals.VFXIntensity;
            if (collectBurstParticles != null && vfx > 0.01f)
            {
                collectBurstParticles.Play();
            }
            if (collectFlashLight != null && vfx > 0.01f)
            {
                StartCoroutine(FlashLightRoutine(vfx));
            }

            // 3. Score using visual bank (CurrentVisualRoll), speed, and golden-hour approach alignment
            PhotoScoreData scoreData = CalculateBRollScore(flight);

            // 4. Notify listeners (Postcard UI, Photo Capture, Episode Manager)
            OnRingCollected?.Invoke(this, scoreData);

            // 5. Hide ring geometry immediately while letting chime & burst particles finish
            if (visualRoot != null)
            {
                visualRoot.SetActive(false);
            }
            StartCoroutine(DisableAfterVFXRoutine());
        }

        private IEnumerator FlashLightRoutine(float vfxIntensity)
        {
            collectFlashLight.enabled = true;
            float peak = collectFlashIntensity * vfxIntensity;
            float elapsed = 0f;
            float dur = Mathf.Max(0.1f, collectFlashDuration);

            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                // Smooth ease-out fade (zero strobing)
                collectFlashLight.intensity = Mathf.Lerp(peak, 0f, t * t);
                yield return null;
            }

            collectFlashLight.intensity = 0f;
            collectFlashLight.enabled = false;
        }

        private IEnumerator DisableAfterVFXRoutine()
        {
            yield return new WaitForSeconds(1.8f);
            gameObject.SetActive(false);
        }

        private PhotoScoreData CalculateBRollScore(ArcadeFlightController flight)
        {
            PhotoScoreData data = new PhotoScoreData();
            data.LandmarkTitle = locationTitle;
            data.Lore = historicalLore;
            data.Stream = streamType;

            // Criterion 1: Visual bank angle (CurrentVisualRoll from Phase 2)
            float rollAngle = Mathf.Abs(flight.CurrentVisualRoll);
            bool highBank = rollAngle >= 25f;

            // Criterion 2: Airspeed through the ring
            bool highSpeed = flight.CurrentSpeed >= 52f;

            // Criterion 3: Clean approach / golden-hour framing
            float approachDot = Mathf.Abs(Vector3.Dot(flight.transform.forward, transform.forward));
            bool cleanApproach = approachDot >= 0.55f;

            int stars = 1;
            if (highBank || highSpeed) stars++;
            if (highBank && highSpeed && cleanApproach) stars = 3;

            data.StarRating = stars;
            data.Airspeed = flight.CurrentSpeed;
            data.BankAngle = rollAngle;

            return data;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = ringColor;
            Gizmos.DrawWireSphere(transform.position, ringRadius);
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * 4f);
        }
    }

    [System.Serializable]
    public struct PhotoScoreData
    {
        public string LandmarkTitle;
        public string Lore;
        public InsightStream Stream;
        public int StarRating; // 1 to 3 Stars
        public float Airspeed;
        public float BankAngle;
    }
}
