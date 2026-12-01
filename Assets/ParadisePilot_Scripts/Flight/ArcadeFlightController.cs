using UnityEngine;
using UnityEngine.InputSystem;
using ParadisePilot.Core;

namespace ParadisePilot.Flight
{
    /// <summary>
    /// Wii Sports Resort inspired Arcade Flight Controller for Paradise Pilot's 500m spherical globe.
    /// Implements:
    /// - Pitch-retaining spherical orientation: LookRotationOnSphere(heading, planetUp) * Euler(pitch, 0, 0)
    /// - Target-attitude banking (max 60°) & pitch (±30°) with ~0.2s SmoothDamp easing
    /// - Bank-coupled carving yaw ("nose follows bank": yawRate = currentBank * speedFactor)
    /// - Cruise default throttle with ~2s accelerate/brake ramp, Glide prop/audio cut, and Barrel Roll (button or double-flick)
    /// - Forgiving Soft Stalls, Soft Bounce (reflect + 0.5s realign), Ground Effect (<15m), and Terrain Avoidance (<10m)
    /// - Data-driven FlightFeelProfile ScriptableObject presets (Relaxed, Standard, Sporty)
    /// - Unity Input System ("Flight" action map: Gamepad + Keyboard)
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ArcadeFlightController : MonoBehaviour
    {
        [Header("Flight Feel Profile (ScriptableObject)")]
        [Tooltip("Active tuning profile (Relaxed, Standard, or Sporty). All flight constants live here.")]
        [SerializeField] private FlightFeelProfile feelProfile;

        [Header("Input System")]
        [Tooltip("InputActionAsset containing the 'Flight' action map (Gamepad + Keyboard).")]
        [SerializeField] private InputActionAsset inputActions;

        [Header("Visuals & Audio Hooks")]
        [Tooltip("Child transform that banks and barrel-rolls visually (Plane_Visual).")]
        [SerializeField] private Transform planeModelVisual;

        [Tooltip("Optional PropellerSpinner cut when holding Glide.")]
        [SerializeField] private PropellerSpinner propellerSpinner;

        [Tooltip("Optional engine AudioSource muted smoothly when holding Glide.")]
        [SerializeField] private AudioSource engineAudioSource;

        [Tooltip("Base engine audio volume when cruising at full power.")]
        [SerializeField] private float engineBaseVolume = 0.45f;

        [Header("Accessibility Overrides (Driven by PlayerPrefs in Phase 5)")]
        [SerializeField] private bool invertPitch = false;
        [SerializeField] private bool flightAssistEnabled = true;
        [SerializeField] private bool toggleBoostMode = false;

        // Cached components & references
        private Rigidbody rb;
        private PlanetDescriptor planet;
        private FlightFeelProfile runtimeFallbackProfile;

        // Input Actions ("Flight" map)
        private InputActionMap flightMap;
        private InputAction steerAction;
        private InputAction accelerateAction;
        private InputAction brakeAction;
        private InputAction glideAction;
        private InputAction barrelRollAction;

        // Cached inputs (sampled in Update, consumed in FixedUpdate)
        private Vector2 steerInput;
        private float accelerateInput;
        private float brakeInput;
        private bool glideInput;
        private bool boostToggledOn;
        private bool prevAcceleratePressed;

        // Spherical kinematics state
        private Vector3 tangentHeading = Vector3.forward;
        private float currentPitchDeg;          // Unity Euler X: + = nose down (dive), - = nose up (climb)
        private float pitchVelocity;
        private float currentBankDeg;           // + = banking right, - = banking left
        private float bankVelocity;

        // Throttle & speed state
        private float currentSpeed;
        private float speedVelocity;
        private float targetSpeed;
        private float externalSpeedMultiplier = 1f;
        private float externalUpwardLift;

        // Altitude & surface state
        private float currentAltitude = 20f;
        private bool isInGroundEffect;
        private float groundEffectMultiplier = 1f;
        private bool isTerrainAvoidanceActive;

        // Soft stall state
        private bool isStalling;

        // Soft bounce recovery state
        private float lastBounceTime = -10f;
        private float bounceRealignTimer;
        private Vector3 bounceStartHeading;
        private Vector3 bounceTargetHeading;
        private float bounceStartPitch;
        private float bounceTargetPitch;
        private Vector3 bounceVelocityImpulse;

        // Barrel roll state
        private bool isBarrelRolling;
        private float barrelRollElapsed;
        private float barrelRollDirection = 1f;
        private float lastBarrelRollEndTime = -10f;
        private float barrelRollVisualAngle;

        // Double-flick detection for barrel roll
        private int lastFlickDirection;
        private float lastFlickTime = -10f;
        private bool flickArmed = true;

        // Engine audio smoothing
        private float currentEngineGain = 1f;

        // Public Accessors for Camera, ShimmerRing, HUD, Audio, Accessibility & Debug Overlay
        public FlightFeelProfile ActiveProfile => feelProfile != null ? feelProfile : runtimeFallbackProfile;
        public float CurrentSpeed => currentSpeed;
        public float TargetSpeed => targetSpeed;
        public float NormalizedSpeed
        {
            get
            {
                FlightFeelProfile p = ActiveProfile;
                return Mathf.InverseLerp(p.minFlightSpeed, p.maxFlightSpeed, currentSpeed);
            }
        }
        public float CurrentAltitude => currentAltitude;
        public float CurrentBankAngle => currentBankDeg;
        /// <summary>Positive = nose up (climb), Negative = nose down (dive).</summary>
        public float CurrentPitchAngle => -currentPitchDeg;
        /// <summary>Total visual Z roll on Plane_Visual (degrees), used by ShimmerRing scoring.</summary>
        public float CurrentVisualRoll => -(currentBankDeg + barrelRollVisualAngle);
        public bool IsInSkimBand => currentAltitude < (planet != null ? planet.SkimBandMaxAltitude : 30f);
        public bool IsInCruiseBand => currentAltitude > (planet != null ? planet.CruiseBandMinAltitude : 150f);
        public bool IsInGroundEffect => isInGroundEffect;
        public float GroundEffectFactor => groundEffectMultiplier;
        public bool IsTerrainAvoidanceActive => isTerrainAvoidanceActive;
        public bool IsGliding => glideInput;
        public bool IsBoosting => accelerateInput > 0.1f && !glideInput;
        public bool IsBraking => brakeInput > 0.1f && !glideInput;
        public bool IsStalling => isStalling;
        public bool IsBarrelRolling => isBarrelRolling;
        public bool InvertPitch { get => invertPitch; set => invertPitch = value; }
        public bool FlightAssistEnabled { get => flightAssistEnabled; set => flightAssistEnabled = value; }
        public bool ToggleBoostMode { get => toggleBoostMode; set => toggleBoostMode = value; }

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            if (feelProfile == null)
            {
                runtimeFallbackProfile = ScriptableObject.CreateInstance<FlightFeelProfile>();
                runtimeFallbackProfile.ApplyPresetDefaults(FlightFeelPresetType.Standard);
            }

            if (propellerSpinner == null)
            {
                propellerSpinner = GetComponentInChildren<PropellerSpinner>();
            }

            currentSpeed = ActiveProfile.skimBandSpeed;
            targetSpeed = currentSpeed;
        }

        private void OnEnable()
        {
            BindInputActions();
        }

        private void OnDisable()
        {
            UnbindInputActions();
        }

        private void Start()
        {
            planet = PlanetDescriptor.Instance;
            if (planet == null)
            {
                Debug.LogWarning("[ArcadeFlightController] No PlanetDescriptor found. Ensure one exists in the scene.");
            }

            InitializeSphericalOrientation();
        }

        /// <summary>
        /// Swaps the active FlightFeelProfile at runtime (Relaxed / Standard / Sporty).
        /// </summary>
        public void ApplyProfile(FlightFeelProfile newProfile)
        {
            if (newProfile == null) return;
            feelProfile = newProfile;
        }

        /// <summary>Hook for Phase 6 Wind Lanes (+80% speed boost).</summary>
        public void SetExternalSpeedMultiplier(float multiplier)
        {
            externalSpeedMultiplier = Mathf.Max(0.25f, multiplier);
        }

        /// <summary>Hook for Phase 6 Thermals (vertical updraft lift along planetUp).</summary>
        public void AddExternalUpwardLift(float upwardSpeed)
        {
            externalUpwardLift += upwardSpeed;
        }

        private void BindInputActions()
        {
            if (inputActions == null) return;

            flightMap = inputActions.FindActionMap("Flight", false);
            if (flightMap == null)
            {
                Debug.LogWarning("[ArcadeFlightController] 'Flight' action map not found on assigned InputActionAsset.");
                return;
            }

            steerAction = flightMap.FindAction("Steer", false);
            accelerateAction = flightMap.FindAction("Accelerate", false);
            brakeAction = flightMap.FindAction("Brake", false);
            glideAction = flightMap.FindAction("Glide", false);
            barrelRollAction = flightMap.FindAction("BarrelRoll", false);

            flightMap.Enable();
        }

        private void UnbindInputActions()
        {
            if (flightMap != null)
            {
                flightMap.Disable();
            }
        }

        private void InitializeSphericalOrientation()
        {
            Vector3 planetUp = planet != null ? planet.GetUpVector(transform.position) : transform.position.normalized;
            if (planetUp.sqrMagnitude < 0.0001f) planetUp = Vector3.up;

            Vector3 projected = Vector3.ProjectOnPlane(transform.forward, planetUp);
            if (projected.sqrMagnitude < 0.0001f)
            {
                projected = Vector3.Cross(planetUp, Vector3.right);
                if (projected.sqrMagnitude < 0.0001f)
                {
                    projected = Vector3.Cross(planetUp, Vector3.forward);
                }
            }
            tangentHeading = projected.normalized;

            float sinClimb = Mathf.Clamp(Vector3.Dot(transform.forward.normalized, planetUp), -1f, 1f);
            currentPitchDeg = -Mathf.Asin(sinClimb) * Mathf.Rad2Deg;
            currentPitchDeg = Mathf.Clamp(currentPitchDeg, -ActiveProfile.maxPitchAngle, ActiveProfile.maxPitchAngle);
        }

        private void Update()
        {
            SampleFlightInputs();
            UpdateDoubleFlickBarrelRoll();
            UpdateBarrelRollAnimation();
            UpdateGlidePropAndAudio();
            UpdateVisualAttitude();
        }

        private void FixedUpdate()
        {
            if (planet == null)
            {
                planet = PlanetDescriptor.Instance;
                if (planet == null) return;
            }

            FlightFeelProfile p = ActiveProfile;
            Vector3 planetUp = planet.GetUpVector(transform.position);

            UpdateAltitudeAndGroundEffect(planetUp, p);
            UpdateSoftBounceRealign(planetUp, p);
            UpdateAttitudeAndBankYaw(planetUp, p);
            UpdateAirspeedAndSoftStall(p);
            ApplySphericalOrientationAndVelocity(planetUp, p);

            // Reset per-step thermal lift accumulator after consuming
            externalUpwardLift = 0f;
        }

        private void SampleFlightInputs()
        {
            if (flightMap != null && flightMap.enabled)
            {
                steerInput = steerAction != null ? steerAction.ReadValue<Vector2>() : Vector2.zero;
                float rawAccel = accelerateAction != null ? accelerateAction.ReadValue<float>() : 0f;
                brakeInput = brakeAction != null ? brakeAction.ReadValue<float>() : 0f;
                glideInput = glideAction != null && glideAction.IsPressed();

                if (toggleBoostMode)
                {
                    bool pressed = rawAccel > 0.5f;
                    if (pressed && !prevAcceleratePressed)
                    {
                        boostToggledOn = !boostToggledOn;
                    }
                    prevAcceleratePressed = pressed;
                    if (brakeInput > 0.2f || glideInput) boostToggledOn = false;
                    accelerateInput = boostToggledOn ? 1f : 0f;
                }
                else
                {
                    accelerateInput = rawAccel;
                }

                if (barrelRollAction != null && barrelRollAction.WasPressedThisFrame())
                {
                    float dir = Mathf.Abs(steerInput.x) > 0.15f ? Mathf.Sign(steerInput.x) : 1f;
                    if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) dir = -1f;
                    else if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) dir = 1f;
                    TryStartBarrelRoll(dir);
                }
            }
            else
            {
                // Graceful keyboard fallback if InputActionAsset was not assigned in Inspector
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                            - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                    float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                            - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                    steerInput = Vector2.ClampMagnitude(new Vector2(x, y), 1f);
                    accelerateInput = kb.leftShiftKey.isPressed ? 1f : 0f;
                    brakeInput = kb.leftCtrlKey.isPressed ? 1f : 0f;
                    glideInput = kb.spaceKey.isPressed;
                    if (kb.qKey.wasPressedThisFrame) TryStartBarrelRoll(-1f);
                    else if (kb.eKey.wasPressedThisFrame) TryStartBarrelRoll(1f);
                }
            }
        }

        private void UpdateDoubleFlickBarrelRoll()
        {
            FlightFeelProfile p = ActiveProfile;
            float sx = steerInput.x;

            if (Mathf.Abs(sx) < 0.35f)
            {
                flickArmed = true;
                return;
            }

            if (flickArmed && Mathf.Abs(sx) >= p.doubleFlickThreshold)
            {
                int dir = sx > 0f ? 1 : -1;
                flickArmed = false;

                if (dir == lastFlickDirection && (Time.time - lastFlickTime) <= p.doubleFlickWindow)
                {
                    TryStartBarrelRoll(dir);
                    lastFlickDirection = 0;
                    lastFlickTime = -10f;
                }
                else
                {
                    lastFlickDirection = dir;
                    lastFlickTime = Time.time;
                }
            }
        }

        public bool TryStartBarrelRoll(float direction)
        {
            FlightFeelProfile p = ActiveProfile;
            if (isBarrelRolling || (Time.time - lastBarrelRollEndTime) < p.barrelRollCooldown)
            {
                return false;
            }

            isBarrelRolling = true;
            barrelRollElapsed = 0f;
            barrelRollDirection = direction >= 0f ? 1f : -1f;
            currentSpeed = Mathf.Min(currentSpeed + p.barrelRollSpeedBurst, p.maxFlightSpeed);
            return true;
        }

        private void UpdateBarrelRollAnimation()
        {
            if (!isBarrelRolling)
            {
                barrelRollVisualAngle = 0f;
                return;
            }

            FlightFeelProfile p = ActiveProfile;
            barrelRollElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(barrelRollElapsed / Mathf.Max(0.05f, p.barrelRollDuration));

            // Smooth ease-in-out 360° roll
            float eased = t * t * (3f - 2f * t);
            barrelRollVisualAngle = barrelRollDirection * 360f * eased;

            if (t >= 1f)
            {
                isBarrelRolling = false;
                barrelRollVisualAngle = 0f;
                lastBarrelRollEndTime = Time.time;
            }
        }

        private void UpdateGlidePropAndAudio()
        {
            if (propellerSpinner != null)
            {
                propellerSpinner.SetGliding(glideInput);
            }

            if (engineAudioSource != null)
            {
                float targetGain = glideInput ? 0.0f : 1.0f;
                currentEngineGain = Mathf.MoveTowards(currentEngineGain, targetGain, Time.deltaTime * 4.5f);
                engineAudioSource.volume = engineBaseVolume * currentEngineGain;
                engineAudioSource.pitch = Mathf.Lerp(0.65f, 1.35f, NormalizedSpeed) * Mathf.Lerp(0.55f, 1f, currentEngineGain);
            }
        }

        private void UpdateAltitudeAndGroundEffect(Vector3 planetUp, FlightFeelProfile p)
        {
            if (planet.SampleSurfaceAltitude(transform.position, 400f, out RaycastHit _, out float sampledAlt))
            {
                currentAltitude = sampledAlt;
            }
            else
            {
                currentAltitude = planet.GetAltitudeAboveOcean(transform.position);
            }

            // Ground effect (< 15m)
            if (currentAltitude <= planet.GroundEffectThreshold)
            {
                isInGroundEffect = true;
                groundEffectMultiplier = SphericalMath.CalculateGroundEffect(currentAltitude, planet.GroundEffectThreshold, p.groundEffectSpeedBonus);
            }
            else
            {
                isInGroundEffect = false;
                groundEffectMultiplier = 1f;
            }

            // Terrain avoidance (< 10m) when Flight Assist is enabled
            isTerrainAvoidanceActive = flightAssistEnabled && currentAltitude < p.terrainAvoidanceAltitude;
        }

        private void UpdateSoftBounceRealign(Vector3 planetUp, FlightFeelProfile p)
        {
            if (bounceRealignTimer <= 0f) return;

            bounceRealignTimer = Mathf.Max(0f, bounceRealignTimer - Time.fixedDeltaTime);
            float duration = Mathf.Max(0.05f, p.bounceRealignDuration);
            float progress = 1f - (bounceRealignTimer / duration);
            float smooth = progress * progress * (3f - 2f * progress);

            Vector3 startTan = Vector3.ProjectOnPlane(bounceStartHeading, planetUp).normalized;
            Vector3 targetTan = Vector3.ProjectOnPlane(bounceTargetHeading, planetUp).normalized;
            if (startTan.sqrMagnitude > 0.001f && targetTan.sqrMagnitude > 0.001f)
            {
                tangentHeading = Vector3.Slerp(startTan, targetTan, smooth).normalized;
            }
            currentPitchDeg = Mathf.Lerp(bounceStartPitch, bounceTargetPitch, smooth);
            bounceVelocityImpulse = Vector3.Lerp(bounceVelocityImpulse, Vector3.zero, Time.fixedDeltaTime * 5f);
        }

        private void UpdateAttitudeAndBankYaw(Vector3 planetUp, FlightFeelProfile p)
        {
            // Keep tangent heading strictly perpendicular to planetUp as we travel around the sphere
            Vector3 projectedHeading = Vector3.ProjectOnPlane(tangentHeading, planetUp);
            if (projectedHeading.sqrMagnitude > 0.0001f)
            {
                tangentHeading = projectedHeading.normalized;
            }

            // Map stick X -> target bank angle (max ±60° in Standard)
            float targetBank = steerInput.x * p.maxBankAngle;
            currentBankDeg = Mathf.SmoothDamp(currentBankDeg, targetBank, ref bankVelocity, Mathf.Max(0.02f, p.bankSmoothTime), Mathf.Infinity, Time.fixedDeltaTime);

            // Map stick Y -> target pitch angle (±30° in Standard).
            // Convention: negative Euler X = nose UP (climb), positive Euler X = nose DOWN (dive).
            float pitchInput = invertPitch ? steerInput.y : -steerInput.y;
            float targetPitch;

            if (isStalling)
            {
                // Soft stall gently dips the nose so airspeed rebuilds and auto-recovers
                targetPitch = p.stallNoseDropAngle;
            }
            else if (Mathf.Abs(pitchInput) < 0.05f && flightAssistEnabled)
            {
                // Gently ease toward level horizon when stick is neutral
                targetPitch = Mathf.Lerp(currentPitchDeg, 0f, p.autoLevelPitchStrength);
            }
            else
            {
                targetPitch = pitchInput * p.maxPitchAngle;
            }

            // Terrain avoidance gentle upward pitch nudge below 10m
            if (isTerrainAvoidanceActive)
            {
                float avoidFactor = 1f - Mathf.Clamp01(currentAltitude / Mathf.Max(0.1f, p.terrainAvoidanceAltitude));
                float safeClimbPitch = -Mathf.Lerp(4f, 14f, avoidFactor);
                targetPitch = Mathf.Min(targetPitch, safeClimbPitch);
            }

            // Forward terrain probe (Flight Assist anticipatory pull-up)
            if (flightAssistEnabled && Physics.SphereCast(transform.position, 1.5f, transform.forward, out RaycastHit aheadHit, p.terrainLookAheadDistance, planet.TerrainLayer))
            {
                float urgency = 1f - Mathf.Clamp01(aheadHit.distance / Mathf.Max(1f, p.terrainLookAheadDistance));
                targetPitch = Mathf.Min(targetPitch, -Mathf.Lerp(6f, 18f, urgency));
            }

            if (bounceRealignTimer <= 0f)
            {
                currentPitchDeg = Mathf.SmoothDamp(currentPitchDeg, targetPitch, ref pitchVelocity, Mathf.Max(0.02f, p.pitchSmoothTime), Mathf.Infinity, Time.fixedDeltaTime);
                currentPitchDeg = Mathf.Clamp(currentPitchDeg, -p.maxPitchAngle, p.maxPitchAngle);
            }

            // Nose follows bank: yawRate = currentBank * bankToYawFactor * speedFactor
            float speedFactor = Mathf.Clamp(currentSpeed / Mathf.Max(1f, p.yawSpeedReference), p.minYawSpeedFactor, p.maxYawSpeedFactor);
            float yawRateDegPerSec = currentBankDeg * p.bankToYawFactor * speedFactor;

            if (Mathf.Abs(yawRateDegPerSec) > 0.001f)
            {
                tangentHeading = (Quaternion.AngleAxis(yawRateDegPerSec * Time.fixedDeltaTime, planetUp) * tangentHeading).normalized;
                tangentHeading = Vector3.ProjectOnPlane(tangentHeading, planetUp).normalized;
            }
        }

        private void UpdateAirspeedAndSoftStall(FlightFeelProfile p)
        {
            // Base cruise speed interpolates cleanly between Skim Band and Cruise Band
            float bandT = Mathf.InverseLerp(planet.SkimBandMaxAltitude, planet.CruiseBandMinAltitude, currentAltitude);
            float baseBandSpeed = Mathf.Lerp(p.skimBandSpeed, p.cruiseBandSpeed, bandT);

            if (glideInput)
            {
                targetSpeed = baseBandSpeed * p.glideMultiplier;
            }
            else if (accelerateInput > 0.05f)
            {
                targetSpeed = Mathf.Lerp(baseBandSpeed, baseBandSpeed * p.accelerateMultiplier, accelerateInput);
            }
            else if (brakeInput > 0.05f)
            {
                targetSpeed = Mathf.Lerp(baseBandSpeed, baseBandSpeed * p.brakeMultiplier, brakeInput);
            }
            else
            {
                targetSpeed = baseBandSpeed;
            }

            // Ground effect speed gain (< 15m)
            if (isInGroundEffect)
            {
                targetSpeed *= groundEffectMultiplier;
            }

            // External speed multiplier (e.g. Phase 6 Wind Lanes)
            targetSpeed *= externalSpeedMultiplier;
            targetSpeed = Mathf.Clamp(targetSpeed, p.minFlightSpeed, p.maxFlightSpeed);

            // Smooth throttle ramp (~2s SmoothDamp)
            float smoothTime = Mathf.Max(0.15f, p.throttleRampTime * 0.45f);
            currentSpeed = Mathf.SmoothDamp(currentSpeed, targetSpeed, ref speedVelocity, smoothTime, Mathf.Infinity, Time.fixedDeltaTime);

            // Dive speeds up, steep climb bleeds airspeed naturally
            float pitchSin = Mathf.Sin(currentPitchDeg * Mathf.Deg2Rad); // + diving, - climbing
            if (pitchSin > 0.05f)
            {
                currentSpeed += pitchSin * p.diveSpeedGainRate * Time.fixedDeltaTime;
            }
            else if (pitchSin < -0.05f)
            {
                currentSpeed += pitchSin * p.climbSpeedLossRate * Time.fixedDeltaTime;
            }

            // Soft stall detection & automatic recovery
            float climbDeg = -currentPitchDeg;
            if (!isStalling && climbDeg >= p.stallClimbAngleThreshold && currentSpeed <= p.stallSpeedThreshold)
            {
                isStalling = true;
            }
            else if (isStalling)
            {
                currentSpeed += p.stallSpeedRebuildRate * Time.fixedDeltaTime;
                if (currentSpeed >= p.stallRecoverySpeed)
                {
                    isStalling = false;
                }
            }

            currentSpeed = Mathf.Clamp(currentSpeed, p.minFlightSpeed, p.maxFlightSpeed);
        }

        private void ApplySphericalOrientationAndVelocity(Vector3 planetUp, FlightFeelProfile p)
        {
            // Phase 2 Core Math Fix: retains pitch every FixedUpdate on the sphere
            Quaternion levelRotation = SphericalMath.LookRotationOnSphere(tangentHeading, planetUp);
            Quaternion targetRotation = levelRotation * Quaternion.Euler(currentPitchDeg, 0f, 0f);
            rb.MoveRotation(targetRotation);

            Vector3 forwardDir = targetRotation * Vector3.forward;
            Vector3 velocity = forwardDir * currentSpeed;

            // Ground effect soft upward cushion (< 15m)
            if (isInGroundEffect)
            {
                float geFactor = 1f - Mathf.Clamp01(currentAltitude / Mathf.Max(0.1f, planet.GroundEffectThreshold));
                velocity += planetUp * (geFactor * p.groundEffectMaxCushion);
            }

            // Terrain avoidance gentle upward push (< 10m)
            if (isTerrainAvoidanceActive)
            {
                float avoidFactor = 1f - Mathf.Clamp01(currentAltitude / Mathf.Max(0.1f, p.terrainAvoidanceAltitude));
                velocity += planetUp * (avoidFactor * p.terrainAvoidancePush);
            }

            // Thermal updrafts (Phase 6 hook)
            if (Mathf.Abs(externalUpwardLift) > 0.01f)
            {
                velocity += planetUp * externalUpwardLift;
            }

            // Soft bounce impulse decay
            if (bounceRealignTimer > 0f)
            {
                velocity += bounceVelocityImpulse;
            }

            rb.linearVelocity = velocity;
        }

        private void UpdateVisualAttitude()
        {
            if (planeModelVisual == null) return;

            // Root transform carries true physical pitch; Plane_Visual rolls cleanly with bank + barrel roll
            float subtlePitchAccent = Mathf.Clamp(-pitchVelocity * 0.06f, -6f, 6f);
            float totalRoll = -(currentBankDeg + barrelRollVisualAngle);
            planeModelVisual.localRotation = Quaternion.Euler(subtlePitchAccent, 0f, totalRoll);
        }

        private void OnCollisionEnter(Collision collision)
        {
            FlightFeelProfile p = ActiveProfile;
            if (Time.time - lastBounceTime < p.bounceCooldown) return;
            if (collision.contactCount == 0) return;

            ContactPoint contact = collision.GetContact(0);
            Vector3 surfaceNormal = contact.normal;
            Vector3 planetUp = planet != null ? planet.GetUpVector(transform.position) : transform.position.normalized;

            // Reflect incoming velocity off the surface normal and retain forgiving speed
            Vector3 incomingVel = rb.linearVelocity.sqrMagnitude > 1f ? rb.linearVelocity : transform.forward * currentSpeed;
            Vector3 reflectedVel = Vector3.Reflect(incomingVel, surfaceNormal) * p.bounceSpeedRetention;

            // Guarantee outward radial bias so aircraft always rebounds cleanly away from ocean/cliffs
            float outwardDot = Vector3.Dot(reflectedVel, planetUp);
            float minOutward = currentSpeed * p.bounceOutwardLiftRatio;
            if (outwardDot < minOutward)
            {
                reflectedVel += planetUp * (minOutward - outwardDot);
            }

            // Begin smooth 0.5s reflect + realign transition
            bounceStartHeading = tangentHeading;
            Vector3 projectedReflect = Vector3.ProjectOnPlane(reflectedVel, planetUp);
            bounceTargetHeading = projectedReflect.sqrMagnitude > 0.01f ? projectedReflect.normalized : tangentHeading;
            bounceStartPitch = currentPitchDeg;
            bounceTargetPitch = -12f; // Gentle upward escape nose angle
            bounceRealignTimer = p.bounceRealignDuration;
            bounceVelocityImpulse = reflectedVel - (transform.forward * (currentSpeed * p.bounceSpeedRetention));

            currentSpeed = Mathf.Max(p.minFlightSpeed, currentSpeed * p.bounceSpeedRetention);
            isStalling = false;
            lastBounceTime = Time.time;

            rb.linearVelocity = reflectedVel;
        }
    }
}
