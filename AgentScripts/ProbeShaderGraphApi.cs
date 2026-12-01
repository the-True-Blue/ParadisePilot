using System;
using System.Linq;
using System.Reflection;
using System.Text;

public static class ProbeShaderGraphApi
{
    public static string Run()
    {
        var sb = new StringBuilder();
        var sgAsm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Unity.ShaderGraph.Editor");
        var urpEdAsm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Unity.RenderPipelines.Universal.Editor");
        var urpRtAsm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Unity.RenderPipelines.Universal.Runtime");

        sb.AppendLine($"SG={sgAsm != null}, URPEd={urpEdAsm != null}, URPRt={urpRtAsm != null}");

        if (sgAsm != null)
        {
            var gd = sgAsm.GetType("UnityEditor.ShaderGraph.GraphData");
            sb.AppendLine("GraphData methods: " + string.Join(", ", gd.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Where(m => m.Name.Contains("Node") || m.Name.Contains("Connect") || m.Name.Contains("Input") || m.Name.Contains("Target") || m.Name.Contains("Initialize"))
                .Select(m => m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")")
                .Distinct().Take(25)));

            var fu = sgAsm.GetType("UnityEditor.ShaderGraph.Internal.FileUtilities") ?? sgAsm.GetType("UnityEditor.ShaderGraph.FileUtilities");
            sb.AppendLine($"FileUtilities={fu?.FullName}");
            if (fu != null)
            {
                sb.AppendLine("FU methods: " + string.Join(", ", fu.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                    .Select(m => m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")")));
            }

            var cf = sgAsm.GetType("UnityEditor.ShaderGraph.CustomFunctionNode");
            sb.AppendLine("CustomFunctionNode props: " + string.Join(", ", cf.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Select(p => p.Name)));
        }

        if (urpRtAsm != null)
        {
            var fsp = urpRtAsm.GetType("FullScreenPassRendererFeature") ?? urpRtAsm.GetTypes().FirstOrDefault(t => t.Name == "FullScreenPassRendererFeature");
            sb.AppendLine($"FullScreenPass={fsp?.FullName}");
            if (fsp != null)
            {
                sb.AppendLine("FSP fields: " + string.Join(", ", fsp.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Select(f => f.Name + ":" + f.FieldType.Name)));
            }
        }

        return sb.ToString();
    }
}
