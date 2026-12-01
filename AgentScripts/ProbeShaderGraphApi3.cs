using System;
using System.Linq;
using System.Text;

public static class ProbeShaderGraphApi3
{
    public static string Run()
    {
        var sb = new StringBuilder();
        var sgAsm = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Unity.ShaderGraph.Editor");
        var types = sgAsm.GetTypes();
        sb.AppendLine("Noise/Fresnel: " + string.Join(", ", types.Where(t => t.Name.Contains("Noise") || t.Name.Contains("Fresnel") || t.Name.Contains("Smoothstep")).Select(t => t.FullName)));
        sb.AppendLine("Properties: " + string.Join(", ", types.Where(t => t.Name.EndsWith("ShaderProperty")).Select(t => t.FullName)));
        sb.AppendLine("Slots: " + string.Join(", ", types.Where(t => t.Name.EndsWith("MaterialSlot")).Select(t => t.Name).Take(25)));
        return sb.ToString();
    }
}
