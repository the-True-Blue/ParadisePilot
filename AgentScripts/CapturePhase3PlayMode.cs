using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using ParadisePilot.Core;
using ParadisePilot.Discovery;
using ParadisePilot.Flight;

public static class CapturePhase3PlayMode
{
    public static async Task<string> Run()
    {
        var errors = new List<string>();
        Application.LogCallback cb = (cond, trace, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                errors.Add($"[{type}] {cond}");
        };

        Application.logMessageReceived += cb;
        try
        {
            if (!EditorApplication.isPlaying)
                EditorApplication.isPlaying = true;

            // Wait until Unity finishes entering Play Mode
            double startWait = EditorApplication.timeSinceStartup;
            while (!EditorApplication.isPlaying && (EditorApplication.timeSinceStartup - startWait) < 10.0)
                await Task.Delay(50);

            // Fly ~0.65s so plane, wingtip trails, 3D Shimmer Ring, Island, Coastal Shoal turquoise lagoon & foam, and golden sun are all framed!
            await Task.Delay(650);

            string outPath = "Screenshots/Phase3_GameView.png";
            Directory.CreateDirectory("Screenshots");

            Camera cam = Camera.main;
            if (cam != null)
            {
                RenderTexture rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
                RenderTexture prevRT = RenderTexture.active;
                RenderTexture prevTarget = cam.targetTexture;
                try
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(outPath, tex.EncodeToPNG());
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

            var sb = new StringBuilder();
            sb.AppendLine($"Errors={errors.Count}");
            foreach (var e in errors) sb.AppendLine("  ERR: " + e);

            var flight = UnityEngine.Object.FindAnyObjectByType<ArcadeFlightController>();
            var slc = UnityEngine.Object.FindAnyObjectByType<SpeedLinesController>();
            var skim = UnityEngine.Object.FindAnyObjectByType<WaterSkimVFX>();
            var rest = UnityEngine.Object.FindAnyObjectByType<RestorationBurstController>();
            if (flight != null)
                sb.AppendLine($"Flight: alt={flight.CurrentAltitude:F1}m, speed={flight.CurrentSpeed:F1}m/s, inSkim={flight.IsInSkimBand}");
            sb.AppendLine($"VFX: SpeedLines={slc != null}, WaterSkim={skim != null}, RestorationBurst={rest != null}, _VFXIntensity={VFXAccessibilityGlobals.VFXIntensity}, _Restoration={VFXAccessibilityGlobals.Restoration}");
            sb.AppendLine($"Captured={outPath} (exists={File.Exists(outPath)})");

            EditorApplication.isPlaying = false;
            return sb.ToString();
        }
        finally
        {
            Application.logMessageReceived -= cb;
        }
    }
}
