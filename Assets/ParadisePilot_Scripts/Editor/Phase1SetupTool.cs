#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using ParadisePilot.Core;
using ParadisePilot.Discovery;
using ParadisePilot.Flight;

namespace ParadisePilot.EditorTools
{
    /// <summary>
    /// Phase 1 Setup & Verification Editor Tool for Paradise Pilot.
    /// Builds layers, vibrant toon URP materials, Player_Aircraft.prefab with hub-snapped
    /// Propeller_Pivot, wingtip TrailRenderers, Skim-band spawn facing Island_Test_SeaStack,
    /// and FlightCamera wiring. Includes automated Play Mode verification + screenshot capture.
    /// </summary>
    [InitializeOnLoad]
    public static class Phase1SetupTool
    {
        private const string MainScenePath = "Assets/Scenes/MainGlobe_Prototype.unity";
        private const string PrefabDir = "Assets/Prefabs";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player_Aircraft.prefab";
        private const string MaterialsDir = "Assets/Materials/Phase1_Toon";
        private const string LightPlaneFbxPath = "Assets/Alstra Infinite/Planes LowPoly/Models/Version 1.2/LightPlane.fbx";
        private const string ToonShaderName = "ParadisePilot/Toon";
        private const string ScreenshotsDir = "Screenshots";
        private const string GameViewScreenshotPath = "Screenshots/Phase1_GameView.png";
        private const string ReportPath = "Screenshots/Phase1_VerifyReport.txt";

        private const string VerifyPendingKey = "ParadisePilot_Phase1_VerifyPending";
        private const string AutoRunTriggerPath = "Temp/run_phase1.trigger";

        private static bool verifyActive;
        private static double verifyStartTime;
        private static bool captureTaken;
        private static double captureTime;
        private static readonly List<string> runtimeErrors = new List<string>();

        static Phase1SetupTool()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            if (File.Exists(AutoRunTriggerPath))
            {
                File.Delete(AutoRunTriggerPath);
                EditorApplication.delayCall += RunSetupAndVerify;
            }
        }

        [MenuItem("Paradise Pilot/Phase 1/Run Setup + Play Mode Verify", priority = 1)]
        public static void RunSetupAndVerify()
        {
            if (RunPhase1Setup())
            {
                StartPlayModeVerify();
            }
        }

        [MenuItem("Paradise Pilot/Phase 1/1. Run Phase 1 Setup Only", priority = 2)]
        public static bool RunPhase1Setup()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[Phase1Setup] Exit Play Mode before running Phase 1 Setup.");
                return false;
            }

            try
            {
                // 1. Open MainGlobe_Prototype
                Scene activeScene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
                if (!activeScene.IsValid())
                {
                    Debug.LogError($"[Phase1Setup] Failed to open scene at {MainScenePath}");
                    return false;
                }

                // 2. Ensure Layers (Water=4 built-in, Player=6, Terrain=8, clear duplicate layer 9)
                EnsureLayers();
                int playerLayer = LayerMask.NameToLayer("Player");
                int terrainLayer = LayerMask.NameToLayer("Terrain");
                int waterLayer = LayerMask.NameToLayer("Water");

                if (playerLayer < 0 || terrainLayer < 0 || waterLayer < 0)
                {
                    Debug.LogError($"[Phase1Setup] Missing layers! Player={playerLayer}, Terrain={terrainLayer}, Water={waterLayer}");
                    return false;
                }

                // 3. Create / update vibrant Toon URP Materials
                EnsureFolder(MaterialsDir);
                EnsureFolder(PrefabDir);

                Material matCoral = CreateOrUpdateToonMaterial(
                    $"{MaterialsDir}/M_Plane_Body_Coral.mat",
                    new Color(0.95f, 0.30f, 0.24f, 1f),    // Vibrant Wii Sports Resort coral red
                    new Color(0.29f, 0.20f, 0.42f, 1f),    // Purple-plum shadow tint
                    new Color(1.00f, 0.88f, 0.58f, 1f),    // Golden-hour rim
                    0.48f, 0.04f, 0.70f, 0.35f);

                Material matGold = CreateOrUpdateToonMaterial(
                    $"{MaterialsDir}/M_Plane_Accent_Gold.mat",
                    new Color(1.00f, 0.82f, 0.26f, 1f),    // Sunlit golden yellow
                    new Color(0.42f, 0.29f, 0.49f, 1f),    // Warm violet-amber shadow
                    new Color(1.00f, 0.95f, 0.75f, 1f),
                    0.46f, 0.05f, 0.65f, 0.40f);

                Material matCream = CreateOrUpdateToonMaterial(
                    $"{MaterialsDir}/M_Plane_Trim_Cream.mat",
                    new Color(1.00f, 0.96f, 0.89f, 1f),    // Crisp warm cream wings
                    new Color(0.36f, 0.42f, 0.62f, 1f),    // Cool periwinkle shadow
                    new Color(1.00f, 0.92f, 0.72f, 1f),
                    0.48f, 0.04f, 0.55f, 0.25f);

                Material matCanopy = CreateOrUpdateToonMaterial(
                    $"{MaterialsDir}/M_Plane_Canopy_Teal.mat",
                    new Color(0.18f, 0.78f, 0.72f, 1f),    // Tropical sky-teal glass
                    new Color(0.11f, 0.29f, 0.42f, 1f),    // Deep ocean-blue shadow
                    new Color(0.85f, 0.98f, 1.00f, 1f),
                    0.44f, 0.04f, 0.90f, 0.85f);

                Material matPropeller = CreateOrUpdateToonMaterial(
                    $"{MaterialsDir}/M_Propeller_Slate.mat",
                    new Color(0.20f, 0.26f, 0.38f, 1f),    // Warm slate-navy blades
                    new Color(0.14f, 0.14f, 0.28f, 1f),    // Deep indigo shadow
                    new Color(1.00f, 0.86f, 0.54f, 1f),
                    0.46f, 0.05f, 0.80f, 0.55f);

                Material matIsland = CreateOrUpdateToonMaterial(
                    $"{MaterialsDir}/M_Island_ToonSandstone.mat",
                    new Color(0.95f, 0.66f, 0.48f, 1f),    // Golden sandstone sea stack
                    new Color(0.30f, 0.25f, 0.45f, 1f),    // Purple-blue shadow tint
                    new Color(1.00f, 0.88f, 0.62f, 1f),
                    0.48f, 0.05f, 0.55f, 0.15f);

                Material matTrail = CreateOrUpdateTrailMaterial($"{MaterialsDir}/M_Wingtip_Trail.mat");

                AssetDatabase.SaveAssets();

                // 4. Configure Planet_Core, Ocean_Sphere, Island_Test_SeaStack
                PlanetDescriptor planet = UnityEngine.Object.FindAnyObjectByType<PlanetDescriptor>();
                if (planet == null)
                {
                    Debug.LogError("[Phase1Setup] PlanetDescriptor not found in scene.");
                    return false;
                }

                SerializedObject planetSO = new SerializedObject(planet);
                planetSO.FindProperty("terrainLayer").intValue = 1 << terrainLayer;
                planetSO.FindProperty("waterLayer").intValue = 1 << waterLayer;
                planetSO.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(planet);

                GameObject oceanObj = GameObject.Find("Ocean_Sphere");
                if (oceanObj != null)
                {
                    oceanObj.layer = waterLayer;
                    EditorUtility.SetDirty(oceanObj);
                }

                GameObject islandObj = GameObject.Find("Island_Test_SeaStack");
                if (islandObj != null)
                {
                    islandObj.layer = terrainLayer;
                    MeshRenderer islandRenderer = islandObj.GetComponent<MeshRenderer>();
                    if (islandRenderer != null)
                    {
                        islandRenderer.sharedMaterial = matIsland;
                    }
                    EditorUtility.SetDirty(islandObj);
                }

                // 5. Remove old Player_Aircraft / Player_Root from scene so we build cleanly
                RemoveExistingByName("Player_Aircraft");
                RemoveExistingByName("Player_Root");

                // 6. Build Proxy Plane hierarchy and save Player_Aircraft.prefab
                GameObject playerRoot = BuildProxyAircraft(
                    playerLayer,
                    matCoral, matGold, matCream, matCanopy, matPropeller, matTrail,
                    out ArcadeFlightController flightController);

                // Save prefab asset and keep scene instance (playerRoot) connected as Player_Root
                PrefabUtility.SaveAsPrefabAssetAndConnect(
                    playerRoot, PlayerPrefabPath, InteractionMode.AutomatedAction);
                playerRoot.name = "Player_Root";
                flightController = playerRoot.GetComponent<ArcadeFlightController>();

                // 7. Spawn plane in Skim Band (~20m altitude above 500m ocean) facing Island_Test_SeaStack
                Vector3 planetCenter = planet.Center;
                float oceanRadius = planet.OceanRadius;
                float spawnAltitude = 20f; // Inside Skim band (< 30m)
                Vector3 islandPos = islandObj != null ? islandObj.transform.position : new Vector3(0f, oceanRadius, 0f);

                // Place plane ~145m south (+Z) of North-Pole sea stack, snapped to radius 520m
                Vector3 rawSpawnDir = new Vector3(0f, oceanRadius, 145f).normalized;
                Vector3 spawnPos = planetCenter + rawSpawnDir * (oceanRadius + spawnAltitude);
                Vector3 spawnUp = SphericalMath.GetPlanetUp(spawnPos, planetCenter);
                Vector3 islandAimPoint = islandPos + SphericalMath.GetPlanetUp(islandPos, planetCenter) * 18f;
                Quaternion spawnRot = SphericalMath.LookRotationOnSphere(islandAimPoint - spawnPos, spawnUp);

                playerRoot.transform.SetPositionAndRotation(spawnPos, spawnRot);
                EditorUtility.SetDirty(playerRoot);

                // 8. Reposition ShimmerRing_Target cleanly along approach toward island & stop PlayOnAwake bug
                ShimmerRing ring = UnityEngine.Object.FindAnyObjectByType<ShimmerRing>();
                if (ring != null)
                {
                    Vector3 midDir = Vector3.Slerp(rawSpawnDir, islandPos.normalized, 0.5f).normalized;
                    Vector3 ringPos = planetCenter + midDir * (oceanRadius + 22f);
                    Vector3 ringUp = SphericalMath.GetPlanetUp(ringPos, planetCenter);
                    Quaternion ringRot = SphericalMath.LookRotationOnSphere(islandAimPoint - ringPos, ringUp);
                    ring.transform.SetPositionAndRotation(ringPos, ringRot);

                    AudioSource ringAudio = ring.GetComponent<AudioSource>();
                    if (ringAudio != null)
                    {
                        ringAudio.playOnAwake = false;
                        EditorUtility.SetDirty(ringAudio);
                    }
                    EditorUtility.SetDirty(ring);
                }

                // 9. Wire Main Camera & FlightCamera
                Camera mainCam = Camera.main;
                if (mainCam != null)
                {
                    mainCam.farClipPlane = 4000f; // Ensure 1000m planet & sky never clip
                    FlightCamera flightCam = mainCam.GetComponent<FlightCamera>();
                    if (flightCam != null)
                    {
                        SerializedObject camSO = new SerializedObject(flightCam);
                        camSO.FindProperty("targetFlightController").objectReferenceValue = flightController;
                        camSO.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(flightCam);
                    }

                    // Snap camera cleanly behind plane in Skim pose
                    Vector3 forwardTangent = Vector3.ProjectOnPlane(spawnRot * Vector3.forward, spawnUp).normalized;
                    Vector3 camPos = spawnPos - forwardTangent * 14f + spawnUp * 4.5f;
                    Vector3 lookAt = spawnPos + (spawnRot * Vector3.forward) * 10f;
                    mainCam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation((lookAt - camPos).normalized, spawnUp));
                    EditorUtility.SetDirty(mainCam);
                }

                // 10. Save scene & assets
                EditorSceneManager.MarkSceneDirty(activeScene);
                EditorSceneManager.SaveScene(activeScene);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[Phase1Setup] Phase 1 complete: Layers fixed, Player_Aircraft.prefab created with hub-snapped Propeller_Pivot + locators + trails, plane spawned in Skim band facing island, FlightCamera wired.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Phase1Setup] Setup failed: {ex}");
                return false;
            }
        }

        [MenuItem("Paradise Pilot/Phase 1/2. Verify Play Mode & Capture Game View", priority = 3)]
        public static void StartPlayModeVerify()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Phase1Verify] Already in Play Mode.");
                return;
            }

            Directory.CreateDirectory(ScreenshotsDir);
            SessionState.SetBool(VerifyPendingKey, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(VerifyPendingKey, false))
            {
                SessionState.SetBool(VerifyPendingKey, false);
                verifyActive = true;
                captureTaken = false;
                verifyStartTime = EditorApplication.timeSinceStartup;
                runtimeErrors.Clear();
                Application.logMessageReceived += OnLogMessageReceived;
                EditorApplication.update += OnVerifyUpdate;
                Debug.Log("[Phase1Verify] Entered Play Mode — running 1.5s flight & propeller check...");
            }
            else if (state == PlayModeStateChange.ExitingPlayMode && verifyActive)
            {
                CleanupVerify();
            }
        }

        private static void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                runtimeErrors.Add($"[{type}] {condition}");
            }
        }

        private static void OnVerifyUpdate()
        {
            if (!verifyActive || !EditorApplication.isPlaying)
            {
                CleanupVerify();
                return;
            }

            double elapsed = EditorApplication.timeSinceStartup - verifyStartTime;

            // Wait 1.5s so plane flies forward, trails emit, propeller spins, and camera settles
            if (!captureTaken && elapsed >= 1.5)
            {
                captureTaken = true;
                captureTime = EditorApplication.timeSinceStartup;

                // Capture deterministic Game Camera PNG (works even if Game View tab is unfocused)
                CaptureCameraPng(Camera.main, GameViewScreenshotPath, 1280, 720);

                // Write telemetry verification report
                WriteVerifyReport();
            }

            if (captureTaken && (EditorApplication.timeSinceStartup - captureTime) >= 0.25)
            {
                CleanupVerify();
                EditorApplication.isPlaying = false;
            }
        }

        private static void WriteVerifyReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== PARADISE PILOT PHASE 1 VERIFICATION REPORT ===");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Runtime Errors/Exceptions: {runtimeErrors.Count}");
            foreach (string err in runtimeErrors)
            {
                sb.AppendLine($"  ERROR: {err}");
            }

            PlanetDescriptor planet = UnityEngine.Object.FindAnyObjectByType<PlanetDescriptor>();
            ArcadeFlightController flight = UnityEngine.Object.FindAnyObjectByType<ArcadeFlightController>();
            PropellerSpinner spinner = UnityEngine.Object.FindAnyObjectByType<PropellerSpinner>();
            FlightCamera cam = UnityEngine.Object.FindAnyObjectByType<FlightCamera>();
            GameObject ocean = GameObject.Find("Ocean_Sphere");

            sb.AppendLine($"Layers -> Player:{LayerMask.NameToLayer("Player")}, Terrain:{LayerMask.NameToLayer("Terrain")}, Water:{LayerMask.NameToLayer("Water")}");
            if (planet != null)
            {
                sb.AppendLine($"PlanetDescriptor -> terrainMask:{planet.TerrainLayer.value}, waterMask:{planet.WaterLayer.value}");
            }
            if (ocean != null)
            {
                sb.AppendLine($"Ocean_Sphere -> layer:{ocean.layer} ({LayerMask.LayerToName(ocean.layer)})");
            }
            if (flight != null)
            {
                sb.AppendLine($"Player_Root -> name:{flight.name}, layer:{flight.gameObject.layer} ({LayerMask.LayerToName(flight.gameObject.layer)}), alt:{flight.CurrentAltitude:F2}m, speed:{flight.CurrentSpeed:F2}m/s, inSkim:{flight.IsInSkimBand}, inGroundEffect:{flight.IsInGroundEffect}");
            }
            if (spinner != null)
            {
                sb.AppendLine($"PropellerSpinner -> pivot:{spinner.name}, spinDegPerSec:{spinner.CurrentSpinSpeed:F1}, localEuler:{spinner.transform.localEulerAngles}");
            }
            sb.AppendLine($"FlightCamera -> present:{cam != null}, farClip:{(Camera.main != null ? Camera.main.farClipPlane : 0f)}");
            sb.AppendLine($"Screenshot -> {Path.GetFullPath(GameViewScreenshotPath)} (exists={File.Exists(GameViewScreenshotPath)})");

            File.WriteAllText(ReportPath, sb.ToString());
            Debug.Log(sb.ToString());
        }

        private static void CaptureCameraPng(Camera cam, string outputPath, int width, int height)
        {
            if (cam == null)
            {
                Debug.LogError("[Phase1Verify] Main Camera is null; cannot capture Game View screenshot.");
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? ScreenshotsDir);
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevRT = RenderTexture.active;
            RenderTexture prevTarget = cam.targetTexture;

            try
            {
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                File.WriteAllBytes(outputPath, tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
                Debug.Log($"[Phase1Verify] Captured Game View screenshot: {outputPath}");
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevRT;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
        }

        private static void CleanupVerify()
        {
            verifyActive = false;
            Application.logMessageReceived -= OnLogMessageReceived;
            EditorApplication.update -= OnVerifyUpdate;
        }

        private static GameObject BuildProxyAircraft(
            int playerLayer,
            Material matCoral,
            Material matGold,
            Material matCream,
            Material matCanopy,
            Material matPropeller,
            Material matTrail,
            out ArcadeFlightController flightController)
        {
            GameObject root = new GameObject("Player_Root");
            root.tag = "Player";
            root.layer = playerLayer;

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearDamping = 0f;
            rb.angularDamping = 0.05f;

            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            capsule.direction = 2; // Z-axis (nose to tail)
            capsule.radius = 1.1f;
            capsule.height = 4.6f;
            capsule.center = Vector3.zero;

            flightController = root.AddComponent<ArcadeFlightController>();

            // Bank / Pitch Visual Pivot
            GameObject planeVisual = new GameObject("Plane_Visual");
            planeVisual.transform.SetParent(root.transform, false);
            planeVisual.transform.localPosition = Vector3.zero;
            planeVisual.transform.localRotation = Quaternion.identity;
            planeVisual.transform.localScale = Vector3.one;

            SerializedObject flightSO = new SerializedObject(flightController);
            flightSO.FindProperty("planeModelVisual").objectReferenceValue = planeVisual.transform;
            flightSO.ApplyModifiedPropertiesWithoutUndo();

            // Proxy Fuselage container (drop-in replacement target for final Maya FBX)
            GameObject fuselage = new GameObject("Fuselage_Mesh");
            fuselage.transform.SetParent(planeVisual.transform, false);

            CreateVisualPrimitive("Body_Capsule", PrimitiveType.Capsule, fuselage.transform,
                new Vector3(0f, 0f, -0.05f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.95f, 1.85f, 0.95f), matCoral);

            CreateVisualPrimitive("Nose_Cowling", PrimitiveType.Cylinder, fuselage.transform,
                new Vector3(0f, 0.02f, 1.72f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.74f, 0.36f, 0.74f), matGold);

            CreateVisualPrimitive("Cockpit_Canopy", PrimitiveType.Sphere, fuselage.transform,
                new Vector3(0f, 0.44f, 0.25f), Quaternion.identity, new Vector3(0.76f, 0.56f, 1.48f), matCanopy);

            CreateVisualPrimitive("Wing_Main", PrimitiveType.Cube, fuselage.transform,
                new Vector3(0f, 0.26f, 0.12f), Quaternion.identity, new Vector3(6.4f, 0.14f, 1.25f), matCream);

            CreateVisualPrimitive("Wing_Stripe_L", PrimitiveType.Cube, fuselage.transform,
                new Vector3(-2.65f, 0.27f, 0.12f), Quaternion.identity, new Vector3(0.95f, 0.16f, 1.27f), matGold);

            CreateVisualPrimitive("Wing_Stripe_R", PrimitiveType.Cube, fuselage.transform,
                new Vector3(2.65f, 0.27f, 0.12f), Quaternion.identity, new Vector3(0.95f, 0.16f, 1.27f), matGold);

            CreateVisualPrimitive("Tail_Vertical", PrimitiveType.Cube, fuselage.transform,
                new Vector3(0f, 0.66f, -1.72f), Quaternion.identity, new Vector3(0.14f, 1.12f, 0.85f), matCoral);

            CreateVisualPrimitive("Tail_Horizontal", PrimitiveType.Cube, fuselage.transform,
                new Vector3(0f, 0.20f, -1.82f), Quaternion.identity, new Vector3(2.25f, 0.12f, 0.62f), matGold);

            // Propeller_Pivot snapped precisely to geometric hub center of imported LightPlane_FrontPropeller
            GameObject propPivot = new GameObject("Propeller_Pivot");
            propPivot.transform.SetParent(planeVisual.transform, false);
            propPivot.transform.localPosition = new Vector3(0f, 0.02f, 2.22f);
            propPivot.transform.localRotation = Quaternion.identity;
            propPivot.transform.localScale = Vector3.one;

            PropellerSpinner spinner = propPivot.AddComponent<PropellerSpinner>();
            SerializedObject spinnerSO = new SerializedObject(spinner);
            spinnerSO.FindProperty("flightController").objectReferenceValue = flightController;
            spinnerSO.ApplyModifiedPropertiesWithoutUndo();

            Mesh propMesh = FindImportedPropellerMesh();
            if (propMesh != null)
            {
                GameObject propMeshObj = new GameObject("Propeller_Mesh");
                propMeshObj.transform.SetParent(propPivot.transform, false);

                MeshFilter mf = propMeshObj.AddComponent<MeshFilter>();
                mf.sharedMesh = propMesh;

                MeshRenderer mr = propMeshObj.AddComponent<MeshRenderer>();
                mr.sharedMaterial = matPropeller;

                // Determine spin axis (thinnest bounds axis of the blade mesh) and align it to local +Z
                Bounds b = propMesh.bounds;
                Vector3 sz = b.size;
                Quaternion alignRot;
                if (sz.x <= sz.y && sz.x <= sz.z)
                {
                    alignRot = Quaternion.Euler(0f, 90f, 0f); // Local X -> +Z
                }
                else if (sz.y <= sz.x && sz.y <= sz.z)
                {
                    alignRot = Quaternion.Euler(90f, 0f, 0f); // Local Y -> +Z
                }
                else
                {
                    alignRot = Quaternion.identity; // Already along Z
                }

                float maxSpan = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z));
                float targetDiameter = 1.65f;
                float uniformScale = maxSpan > 0.0001f ? (targetDiameter / maxSpan) : 1f;
                Vector3 scaleVec = Vector3.one * uniformScale;

                // Offset mesh child by exact negated rotated+scaled bounds.center so hub sits at Propeller_Pivot (0,0,0)
                Vector3 hubOffset = -(alignRot * Vector3.Scale(b.center, scaleVec));
                propMeshObj.transform.localRotation = alignRot;
                propMeshObj.transform.localScale = scaleVec;
                propMeshObj.transform.localPosition = hubOffset;

                Debug.Log($"[Phase1Setup] Snapped '{propMesh.name}' to Propeller_Pivot hub center. BoundsCenter={b.center}, BoundsSize={b.size}, AlignEuler={alignRot.eulerAngles}, Scale={uniformScale:F3}, MeshLocalOffset={hubOffset}");
            }
            else
            {
                Debug.LogWarning("[Phase1Setup] Could not find LightPlane_FrontPropeller mesh; creating fallback primitive blade.");
                CreateVisualPrimitive("Propeller_Mesh_Fallback", PrimitiveType.Cube, propPivot.transform,
                    Vector3.zero, Quaternion.identity, new Vector3(1.5f, 0.16f, 0.06f), matPropeller);
            }

            // Locators
            GameObject wingtipL = new GameObject("Locator_Wingtip_L");
            wingtipL.transform.SetParent(planeVisual.transform, false);
            wingtipL.transform.localPosition = new Vector3(-3.2f, 0.26f, -0.45f);
            AttachWingtipTrail(wingtipL, matTrail);

            GameObject wingtipR = new GameObject("Locator_Wingtip_R");
            wingtipR.transform.SetParent(planeVisual.transform, false);
            wingtipR.transform.localPosition = new Vector3(3.2f, 0.26f, -0.45f);
            AttachWingtipTrail(wingtipR, matTrail);

            GameObject exhaust = new GameObject("Locator_Exhaust");
            exhaust.transform.SetParent(planeVisual.transform, false);
            exhaust.transform.localPosition = new Vector3(0f, -0.18f, -2.05f);

            SetLayerRecursively(root, playerLayer);
            return root;
        }

        private static Mesh FindImportedPropellerMesh()
        {
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(LightPlaneFbxPath);
            if (subAssets != null)
            {
                foreach (UnityEngine.Object asset in subAssets)
                {
                    if (asset is Mesh m && m.name.IndexOf("Propeller", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return m;
                    }
                }
            }
            return null;
        }

        private static GameObject CreateVisualPrimitive(
            string name,
            PrimitiveType type,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && material != null)
            {
                mr.sharedMaterial = material;
            }

            return go;
        }

        private static void AttachWingtipTrail(GameObject locator, Material trailMat)
        {
            TrailRenderer tr = locator.AddComponent<TrailRenderer>();
            tr.time = 0.65f;
            tr.minVertexDistance = 0.25f;
            tr.startWidth = 0.18f;
            tr.endWidth = 0.0f;
            tr.emitting = true;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.sharedMaterial = trailMat;

            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.98f, 0.90f), 0.0f),
                    new GradientColorKey(new Color(1.0f, 0.86f, 0.58f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.75f, 0.0f),
                    new GradientAlphaKey(0.0f, 1.0f)
                }
            );
            tr.colorGradient = grad;
        }

        private static Material CreateOrUpdateToonMaterial(
            string assetPath,
            Color baseColor,
            Color shadowColor,
            Color rimColor,
            float threshold,
            float smoothness,
            float rimStrength,
            float specStrength)
        {
            Shader shader = Shader.Find(ToonShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[Phase1Setup] Shader '{ToonShaderName}' not found; falling back to URP Lit.");
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_ShadowColor")) mat.SetColor("_ShadowColor", shadowColor);
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", rimColor);
            if (mat.HasProperty("_RampThreshold")) mat.SetFloat("_RampThreshold", threshold);
            if (mat.HasProperty("_RampSmoothness")) mat.SetFloat("_RampSmoothness", smoothness);
            if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", rimStrength);
            if (mat.HasProperty("_SpecularStrength")) mat.SetFloat("_SpecularStrength", specStrength);
            if (mat.HasProperty("_UseGlobalRestoration")) mat.SetFloat("_UseGlobalRestoration", 1f);
            if (mat.HasProperty("_LocalRestoration")) mat.SetFloat("_LocalRestoration", 1f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateTrailMaterial(string assetPath)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            // Configure clean transparent fade for wingtip ribbon trails
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1f, 0.98f, 0.92f, 0.85f));
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureLayers()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return;

            SerializedObject tagManager = new SerializedObject(assets[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            if (layers == null || !layers.isArray) return;

            // Layer 4 is built-in Water; put Player on 6, Terrain on 8, clear duplicate Water on 9
            layers.GetArrayElementAtIndex(6).stringValue = "Player";
            layers.GetArrayElementAtIndex(8).stringValue = "Terrain";
            if (layers.GetArrayElementAtIndex(9).stringValue == "Water")
            {
                layers.GetArrayElementAtIndex(9).stringValue = string.Empty;
            }

            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void RemoveExistingByName(string objectName)
        {
            GameObject existing = GameObject.Find(objectName);
            while (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
                existing = GameObject.Find(objectName);
            }
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        private static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
#endif
