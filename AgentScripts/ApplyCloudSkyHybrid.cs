using System.IO;
using UnityEditor;
using UnityEngine;

public static class ApplyCloudSkyHybrid
{
    public static string Run()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Shader s = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ParadisePilot_GoldenSky.shader");
        if (s == null || ShaderUtil.ShaderHasError(s))
            return "ERROR: ParadisePilot_GoldenSky.shader compile error!";

        Cubemap cube = AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Materials/Golden Hour Sky.png");
        Material skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Phase3_VFX/M_GoldenHour_GradientSky.mat");
        if (cube == null || skyMat == null)
            return $"ERROR: cube={cube != null}, skyMat={skyMat != null}";

        skyMat.shader = s;
        skyMat.SetTexture("_CloudSkyCubemap", cube);
        skyMat.SetFloat("_CloudSkyBlend", 0.92f);
        skyMat.SetFloat("_CloudSkyExposure", 1.12f);
        skyMat.SetFloat("_CloudSkyRotation", 130f);
        skyMat.SetColor("_CloudSkyTint", new Color(1.0f, 0.97f, 0.94f, 1f));
        skyMat.SetFloat("_SunHaloStrength", 0.45f);
        EditorUtility.SetDirty(skyMat);
        AssetDatabase.SaveAssets();

        // Capture preview from Main Camera
        Camera cam = Camera.main;
        if (cam != null)
        {
            RenderTexture rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevRT = RenderTexture.active;
            RenderTexture prevTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes("Screenshots/Phase3_CloudSkyPreview.png", tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevRT;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        return $"OK: Blended Cubemap '{cube.name}' into M_GoldenHour_GradientSky.mat (hasError={ShaderUtil.ShaderHasError(s)})";
    }
}
