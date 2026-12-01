#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using ParadisePilot.Core;
using ParadisePilot.Flight;

namespace ParadisePilot.EditorTools
{
    /// <summary>
    /// Phase 2 Setup & Verification Tool:
    /// - Creates FlightFeelProfile ScriptableObject presets (Relaxed, Standard, Sporty)
    /// - Wires Standard profile, InputSystem_Actions ('Flight' map), and PropellerSpinner onto Player_Aircraft.prefab
    /// - Verifies MainGlobe_Prototype wiring and runs automated 2s Play Mode flight & barrel-roll test + screenshot
    /// </summary>
    [InitializeOnLoad]
    public static class Phase2SetupTool
    {
        private const string MainScenePath = "Assets/Scenes/MainGlobe_Prototype.unity";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player_Aircraft.prefab";
        private const string ProfilesDir = "Assets/Data/FlightProfiles";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string ScreenshotsDir = "Screenshots";
        private const string GameViewScreenshotPath = "Screenshots/Phase2_GameView.png";
        private const string ReportPath = "Screenshots/Phase2_VerifyReport.txt";

        private const string VerifyPendingKey = "ParadisePilot_Phase2_VerifyPending";
        private const string AutoRunTriggerPath = "Temp/run_phase2.trigger";

        private static bool verifyActive;
        private static double verifyStartTime;
        private static bool barrelRollTested;
        private static bool barrelRollStarted;
        private static bool captureTaken;
        private static double captureTime;
        private static readonly List<string> runtimeErrors = new List<string>();

        static Phase2SetupTool()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            if (File.Exists(AutoRunTriggerPath))
            {
                File.Delete(AutoRunTriggerPath);
                EditorApplication.delayCall += RunSetupAndVerify;
            }
        }

        [MenuItem("Paradise Pilot/Phase 2/Run Setup + Play Mode Verify", priority = 10)]
        public static void RunSetupAndVerify()
        {
            if (RunPhase2Setup())
            {
                StartPlayModeVerify();
            }
        }

        [MenuItem("Paradise Pilot/Phase 2/1. Create Profiles & Wire Prefab", priority = 11)]
        public static bool RunPhase2Setup()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[Phase2Setup] Exit Play Mode before running Phase 2 Setup.");
                return false;
            }

            try
            {
                EnsureFolder(ProfilesDir);

                FlightFeelProfile relaxed = CreateOrUpdateProfile(
                    $"{ProfilesDir}/FlightFeelProfile_Relaxed.asset", FlightFeelPresetType.Relaxed);
                FlightFeelProfile standard = CreateOrUpdateProfile(
                    $"{ProfilesDir}/FlightFeelProfile_Standard.asset", FlightFeelPresetType.Standard);
                FlightFeelProfile sporty = CreateOrUpdateProfile(
                    $"{ProfilesDir}/FlightFeelProfile_Sporty.asset", FlightFeelPresetType.Sporty);

                AssetDatabase.SaveAssets();

                InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
                if (inputAsset == null)
                {
                    Debug.LogError($"[Phase2Setup] Could not load InputActionAsset at {InputActionsPath}");
                    return false;
                }

                // Wire Player_Aircraft.prefab cleanly
                using (var editScope = new PrefabUtility.EditPrefabContentsScope(PlayerPrefabPath))
                {
                    GameObject prefabRoot = editScope.prefabContentsRoot;
                    ArcadeFlightController flight = prefabRoot.GetComponent<ArcadeFlightController>();
                    PropellerSpinner spinner = prefabRoot.GetComponentInChildren<PropellerSpinner>();
                    Transform planeVisual = prefabRoot.transform.Find("Plane_Visual");

                    if (flight != null)
                    {
                        SerializedObject so = new SerializedObject(flight);
                        so.FindProperty("feelProfile").objectReferenceValue = standard;
                        so.FindProperty("inputActions").objectReferenceValue = inputAsset;
                        if (planeVisual != null) so.FindProperty("planeModelVisual").objectReferenceValue = planeVisual;
                        if (spinner != null) so.FindProperty("propellerSpinner").objectReferenceValue = spinner;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                // Open MainGlobe_Prototype and verify Player_Root & FlightCamera references
                Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
                ArcadeFlightController sceneFlight = UnityEngine.Object.FindAnyObjectByType<ArcadeFlightController>();
                if (sceneFlight != null)
                {
                    SerializedObject so = new SerializedObject(sceneFlight);
                    so.FindProperty("feelProfile").objectReferenceValue = standard;
                    so.FindProperty("inputActions").objectReferenceValue = inputAsset;
                    PropellerSpinner sceneSpinner = sceneFlight.GetComponentInChildren<PropellerSpinner>();
                    if (sceneSpinner != null) so.FindProperty("propellerSpinner").objectReferenceValue = sceneSpinner;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(sceneFlight);
                }

                FlightCamera flightCam = UnityEngine.Object.FindAnyObjectByType<FlightCamera>();
                if (flightCam != null && sceneFlight != null)
                {
                    SerializedObject camSO = new SerializedObject(flightCam);
                    camSO.FindProperty("targetFlightController").objectReferenceValue = sceneFlight;
                    camSO.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(flightCam);
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[Phase2Setup] Created 3 FlightFeelProfiles (Relaxed, Standard, Sporty), wired 'Flight' InputActionAsset & Standard profile to Player_Aircraft.prefab and MainGlobe_Prototype.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Phase2Setup] Failed: {ex}");
                return false;
            }
        }

        [MenuItem("Paradise Pilot/Phase 2/2. Verify Play Mode & Capture Game View", priority = 12)]
        public static void StartPlayModeVerify()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Phase2Verify] Already in Play Mode.");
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
                barrelRollTested = false;
                barrelRollStarted = false;
                captureTaken = false;
                verifyStartTime = EditorApplication.timeSinceStartup;
                runtimeErrors.Clear();
                Application.logMessageReceived += OnLogMessageReceived;
                EditorApplication.update += OnVerifyUpdate;
                Debug.Log("[Phase2Verify] Entered Play Mode — testing Wii Sports Resort flight, barrel roll, and lazy chase camera...");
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

            // At 0.6s, trigger a barrel roll to verify roll animation + lazy camera stability
            if (!barrelRollTested && elapsed >= 0.6)
            {
                barrelRollTested = true;
                ArcadeFlightController flight = UnityEngine.Object.FindAnyObjectByType<ArcadeFlightController>();
                if (flight != null)
                {
                    barrelRollStarted = flight.TryStartBarrelRoll(1f);
                }
            }

            // Capture screenshot mid-flight at 1.4s (after roll & trails build up)
            if (!captureTaken && elapsed >= 1.4)
            {
                captureTaken = true;
                captureTime = EditorApplication.timeSinceStartup;
                CaptureCameraPng(Camera.main, GameViewScreenshotPath, 1280, 720);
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
            sb.AppendLine("=== PARADISE PILOT PHASE 2 VERIFICATION REPORT ===");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Runtime Errors/Exceptions: {runtimeErrors.Count}");
            foreach (string err in runtimeErrors)
            {
                sb.AppendLine($"  ERROR: {err}");
            }

            ArcadeFlightController flight = UnityEngine.Object.FindAnyObjectByType<ArcadeFlightController>();
            FlightCamera cam = UnityEngine.Object.FindAnyObjectByType<FlightCamera>();
            PropellerSpinner spinner = UnityEngine.Object.FindAnyObjectByType<PropellerSpinner>();

            if (flight != null)
            {
                FlightFeelProfile p = flight.ActiveProfile;
                sb.AppendLine($"ActiveProfile -> {(p != null ? p.name : "NULL")} ({(p != null ? p.presetDisplayName : "N/A")})");
                if (p != null)
                {
                    sb.AppendLine($"Tuning -> maxBank:{p.maxBankAngle}°, maxPitch:±{p.maxPitchAngle}°, bankSmooth:{p.bankSmoothTime}s, ramp:{p.throttleRampTime}s, camPosLag:{p.cameraPositionLag}s, camRotLag:{p.cameraRotationLag}s, camRoll:{p.cameraBankRollFactor:P0}");
                }
                sb.AppendLine($"FlightState -> alt:{flight.CurrentAltitude:F2}m, speed:{flight.CurrentSpeed:F2}m/s, pitch:{flight.CurrentPitchAngle:F2}°, bank:{flight.CurrentBankAngle:F2}°, visualRoll:{flight.CurrentVisualRoll:F2}°, inSkim:{flight.IsInSkimBand}, inGE:{flight.IsInGroundEffect}, stalling:{flight.IsStalling}");
                sb.AppendLine($"BarrelRollTest -> triggered:{barrelRollStarted}");
            }
            if (spinner != null)
            {
                sb.AppendLine($"PropellerSpinner -> spin:{spinner.CurrentSpinSpeed:F1} deg/s, gliding:{spinner.IsGliding}");
            }
            if (cam != null && Camera.main != null)
            {
                sb.AppendLine($"FlightCamera -> FOV:{Camera.main.fieldOfView:F2}°, farClip:{Camera.main.farClipPlane}");
            }

            InputActionAsset ia = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            InputActionMap fMap = ia != null ? ia.FindActionMap("Flight", false) : null;
            sb.AppendLine($"InputSystem -> FlightMapPresent:{fMap != null}, ActionCount:{(fMap != null ? fMap.actions.Count : 0)}");
            sb.AppendLine($"Screenshot -> {Path.GetFullPath(GameViewScreenshotPath)} (exists={File.Exists(GameViewScreenshotPath)})");

            File.WriteAllText(ReportPath, sb.ToString());
            Debug.Log(sb.ToString());
        }

        private static void CaptureCameraPng(Camera cam, string outputPath, int width, int height)
        {
            if (cam == null) return;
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

        private static FlightFeelProfile CreateOrUpdateProfile(string path, FlightFeelPresetType type)
        {
            FlightFeelProfile profile = AssetDatabase.LoadAssetAtPath<FlightFeelProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<FlightFeelProfile>();
                profile.ApplyPresetDefaults(type);
                AssetDatabase.CreateAsset(profile, path);
            }
            else
            {
                profile.ApplyPresetDefaults(type);
                EditorUtility.SetDirty(profile);
            }
            return profile;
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
