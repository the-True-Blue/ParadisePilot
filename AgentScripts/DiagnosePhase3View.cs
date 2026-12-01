using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class DiagnosePhase3View
{
    public static string Run()
    {
        var sb = new StringBuilder();
        Camera cam = Camera.main;
        GameObject ocean = GameObject.Find("Ocean_Sphere");
        GameObject atmo = GameObject.Find("Atmosphere_Rim_Sphere");
        GameObject island = GameObject.Find("Island_Test_SeaStack");
        GameObject player = GameObject.Find("Player_Root");
        GameObject ring = GameObject.Find("ShimmerRing_Target");

        sb.AppendLine($"Cam pos={cam.transform.position}, far={cam.farClipPlane}, fog={RenderSettings.fog}, fogDens={RenderSettings.fogDensity}");
        sb.AppendLine($"Player pos={player?.transform.position}, Island pos={island?.transform.position}, Ring pos={ring?.transform.position}");
        sb.AppendLine($"Ocean active={ocean?.activeInHierarchy}, scale={ocean?.transform.lossyScale}, mat={ocean?.GetComponent<MeshRenderer>()?.sharedMaterial?.shader?.name}");
        sb.AppendLine($"Atmo active={atmo?.activeInHierarchy}, scale={atmo?.transform.lossyScale}, mat={atmo?.GetComponent<MeshRenderer>()?.sharedMaterial?.shader?.name}");

        // Check actual generated HLSL of StylizedCurvedOcean for how SceneDepth and ScreenPosition are wired!
        var oceanMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/M_StylizedOcean.mat");
        sb.AppendLine($"OceanMat renderQueue={oceanMat.renderQueue}, _ShallowColor={oceanMat.GetColor("_ShallowColor")}, _DeepColor={oceanMat.GetColor("_DeepColor")}, _DepthDistance={oceanMat.GetFloat("_DepthDistance")}, _FoamDistance={oceanMat.GetFloat("_FoamDistance")}");

        // Capture Edit Mode camera view directly at spawn point (facing Ring + Island!)
        RenderTexture rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        RenderTexture prevRT = RenderTexture.active;
        RenderTexture prevTarget = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        File.WriteAllBytes("Screenshots/Phase3_SpawnDebug.png", tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        cam.targetTexture = prevTarget;
        RenderTexture.active = prevRT;
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);

        return sb.ToString();
    }
}
