using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ParadisePilot.Core;
using ParadisePilot.Flight;

namespace ParadisePilot.Discovery
{
    /// <summary>
    /// Orchestrates the golden-hour Restoration Burst when an Episode's Shimmer Rings are completed:
    /// - Smoothly transitions global _Restoration from 0 -> 1 over burstDuration (default 3s)
    /// - Expands a luminous Fresnel shockwave sphere from the epicenter
    /// - Gently swells Global Volume Bloom and adds subtle camera trauma (all strictly multiplied by _VFXIntensity)
    /// </summary>
    public class RestorationBurstController : MonoBehaviour
    {
        public static RestorationBurstController Instance { get; private set; }

        [Header("Shockwave Visuals")]
        [SerializeField] private Transform shockwaveSphere;
        [SerializeField] private Renderer shockwaveRenderer;
        [SerializeField] private float burstDuration = 3.0f;
        [SerializeField] private float startRadius = 4f;
        [SerializeField] private float maxRadius = 280f;

        [Header("Post-Processing Bloom Swell (Scaled by _VFXIntensity)")]
        [SerializeField] private Volume globalVolume;
        [SerializeField] private float bloomBoostAmount = 0.85f;
        [SerializeField] private float cameraTraumaAmount = 0.28f;

        [Header("Startup State")]
        [Tooltip("Initial global _Restoration value at scene start (1 = vibrant preview, 0 = dormant episode start).")]
        [Range(0f, 1f)]
        [SerializeField] private float initialRestoration = 1f;

        private static readonly int AlphaID = Shader.PropertyToID("_Alpha");
        private MaterialPropertyBlock propBlock;
        private Coroutine activeRoutine;
        private bool isBursting;

        public bool IsBursting => isBursting;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            propBlock = new MaterialPropertyBlock();

            if (globalVolume == null)
            {
                globalVolume = FindAnyObjectByType<Volume>();
            }
            if (shockwaveSphere != null)
            {
                shockwaveSphere.gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            VFXAccessibilityGlobals.Restoration = initialRestoration;
        }

        /// <summary>
        /// Triggers the 3-second Restoration Burst centered at epicenter.
        /// </summary>
        public void TriggerRestorationBurst(Vector3 epicenter)
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
            }
            activeRoutine = StartCoroutine(BurstRoutine(epicenter));
        }

        private IEnumerator BurstRoutine(Vector3 epicenter)
        {
            isBursting = true;
            float vfx = VFXAccessibilityGlobals.VFXIntensity;

            FlightCamera flightCam = FindAnyObjectByType<FlightCamera>();
            if (flightCam != null && vfx > 0.001f)
            {
                flightCam.AddTrauma(cameraTraumaAmount);
            }

            Bloom bloom = null;
            float baseBloomIntensity = 1.5f;
            if (globalVolume != null && globalVolume.profile != null && globalVolume.profile.TryGet(out bloom))
            {
                baseBloomIntensity = bloom.intensity.value;
            }

            if (shockwaveSphere != null)
            {
                shockwaveSphere.position = epicenter;
                shockwaveSphere.localScale = Vector3.one * (startRadius * 2f);
                shockwaveSphere.gameObject.SetActive(vfx > 0.001f);
            }

            float elapsed = 0f;
            float duration = Mathf.Max(0.5f, burstDuration);
            float startRestoration = VFXAccessibilityGlobals.Restoration >= 0.99f ? 0f : VFXAccessibilityGlobals.Restoration;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smoothT = t * t * (3f - 2f * t);

                // Drive global _Restoration smoothly 0 -> 1
                VFXAccessibilityGlobals.Restoration = Mathf.Lerp(startRestoration, 1f, smoothT);

                // Smooth non-strobing bell curve for bloom & shockwave alpha
                float bell = Mathf.Sin(t * Mathf.PI);

                if (shockwaveSphere != null && shockwaveSphere.gameObject.activeSelf)
                {
                    float currentRadius = Mathf.Lerp(startRadius, maxRadius, 1f - Mathf.Pow(1f - t, 2.2f));
                    shockwaveSphere.localScale = Vector3.one * (currentRadius * 2f);

                    if (shockwaveRenderer != null)
                    {
                        shockwaveRenderer.GetPropertyBlock(propBlock);
                        propBlock.SetFloat(AlphaID, bell * 0.9f);
                        shockwaveRenderer.SetPropertyBlock(propBlock);
                    }
                }

                if (bloom != null)
                {
                    bloom.intensity.value = baseBloomIntensity + (bell * bloomBoostAmount * VFXAccessibilityGlobals.VFXIntensity);
                }

                yield return null;
            }

            VFXAccessibilityGlobals.Restoration = 1f;
            if (bloom != null)
            {
                bloom.intensity.value = baseBloomIntensity;
            }
            if (shockwaveSphere != null)
            {
                shockwaveSphere.gameObject.SetActive(false);
            }

            isBursting = false;
            activeRoutine = null;
        }
    }
}
