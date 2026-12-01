using System;
using System.Linq;
using System.Reflection;
using System.Text;

public static class ProbeShaderGraphApi2
{
    public static string Run()
    {
        var sb = new StringBuilder();
        var sgAsm = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Unity.ShaderGraph.Editor");
        var urpEdAsm = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Unity.RenderPipelines.Universal.Editor");

        var gd = sgAsm.GetType("UnityEditor.ShaderGraph.GraphData");
        sb.AppendLine("GD Add/Connect: " + string.Join(" | ", gd.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Where(m => m.Name.StartsWith("Add") || m.Name == "Connect" || m.Name.Contains("Block") || m.Name.Contains("Property"))
            .Select(m => m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")")
            .Distinct().Take(35)));

        var ut = urpEdAsm.GetType("UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget");
        sb.AppendLine("UniversalTarget props: " + string.Join(", ", ut.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Select(p => p.Name)));

        foreach (var nName in new[] { "SceneDepthNode", "ScreenPositionNode", "SplitNode", "SubtractNode", "DivideNode", "SaturateNode", "LerpNode", "OneMinusNode", "StepNode", "SimpleNoiseNode", "FresnelEffectNode", "TimeNode", "SineNode", "MultiplyNode", "AddNode", "PositionNode", "NormalVectorNode", "ViewDirectionNode", "UVNode", "TilingAndOffsetNode", "SampleTexture2DNode", "CustomFunctionNode", "PropertyNode" })
        {
            var t = sgAsm.GetType("UnityEditor.ShaderGraph." + nName);
            sb.AppendLine($"{nName}: {(t != null ? "OK" : "MISSING")}");
        }

        var cf = sgAsm.GetType("UnityEditor.ShaderGraph.CustomFunctionNode");
        sb.AppendLine("CF methods: " + string.Join(" | ", cf.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Where(m => m.Name.Contains("Slot") || m.Name.Contains("Add") || m.Name.Contains("Validate"))
            .Select(m => m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")")
            .Distinct().Take(15)));

        return sb.ToString();
    }
}
