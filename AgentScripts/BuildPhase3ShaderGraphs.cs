using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class BuildPhase3ShaderGraphs
{
    private static Assembly sgAsm;
    private static Assembly urpEdAsm;

    public static string Run()
    {
        sgAsm = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Unity.ShaderGraph.Editor");
        urpEdAsm = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Unity.RenderPipelines.Universal.Editor");

        var sb = new StringBuilder();
        BuildOceanGraph("Assets/Shaders/StylizedCurvedOcean.shadergraph", sb);
        BuildToonGraph("Assets/Shaders/SG_ParadiseToon.shadergraph", sb);
        BuildAtmosphereRimGraph("Assets/Shaders/SG_AtmosphereRim.shadergraph", sb);
        BuildShimmerRingGraph("Assets/Shaders/SG_ShimmerRing.shadergraph", sb);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // Verify zero shader compilation errors on all 4 generated Shader Graphs + hand-written shaders
        foreach (string path in new[]
        {
            "Assets/Shaders/StylizedCurvedOcean.shadergraph",
            "Assets/Shaders/SG_ParadiseToon.shadergraph",
            "Assets/Shaders/SG_AtmosphereRim.shadergraph",
            "Assets/Shaders/SG_ShimmerRing.shadergraph",
            "Assets/Shaders/ParadisePilot_Toon.shader",
            "Assets/Shaders/ParadisePilot_GoldenSky.shader",
            "Assets/Shaders/ParadisePilot_SpeedLinesFullScreen.shader",
            "Assets/Shaders/ParadisePilot_RestorationShockwave.shader"
        })
        {
            Shader s = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (s == null)
            {
                sb.AppendLine($"CHECK {path}: SHADER NULL");
            }
            else
            {
                bool hasErr = ShaderUtil.ShaderHasError(s);
                sb.AppendLine($"CHECK {path}: name='{s.name}', hasError={hasErr}");
                if (hasErr)
                {
                    var msgs = ShaderUtil.GetShaderMessages(s);
                    foreach (var m in msgs)
                    {
                        if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                            sb.AppendLine($"   ERR line {m.line}: {m.message}");
                    }
                }
            }
        }

        return sb.ToString();
    }

    // -----------------------------------------------------------------------
    // 1. StylizedCurvedOcean.shadergraph
    // -----------------------------------------------------------------------
    private static void BuildOceanGraph(string path, StringBuilder sb)
    {
        object graph = CreateGraph(isLit: false, isTransparent: true, additive: false, doubleSided: false, castShadows: false, out object vertCtx, out object fragCtx);

        // Properties
        var pShallowColor = AddColorProp(graph, "Shallow Color", "_ShallowColor", new Color(0.14f, 0.90f, 0.86f, 1f), hdr: false);
        var pDeepColor = AddColorProp(graph, "Deep Color", "_DeepColor", new Color(0.04f, 0.30f, 0.68f, 1f), hdr: false);
        var pDepthDist = AddFloatProp(graph, "Depth Distance", "_DepthDistance", 18.0f);
        var pFoamColor = AddColorProp(graph, "Foam Color", "_FoamColor", new Color(1.0f, 0.98f, 0.92f, 1f), hdr: false);
        var pFoamDist = AddFloatProp(graph, "Foam Distance", "_FoamDistance", 4.5f);
        var pFoamCutoff = AddFloatProp(graph, "Foam Cutoff", "_FoamCutoff", 0.36f);
        var pRippleScale = AddFloatProp(graph, "Ripple Scale", "_RippleScale", 0.22f);
        var pRippleSpeed = AddFloatProp(graph, "Ripple Speed", "_RippleSpeed", 1.35f);
        var pRippleStrength = AddFloatProp(graph, "Ripple Strength", "_RippleStrength", 0.22f);
        var pGlintColor = AddColorProp(graph, "Sun Glint Color", "_SunGlintColor", new Color(1.9f, 1.55f, 0.88f, 1f), hdr: true);
        var pGlintPower = AddFloatProp(graph, "Sun Glint Power", "_SunGlintPower", 42.0f);
        var pGlintStrength = AddFloatProp(graph, "Sun Glint Strength", "_SunGlintStrength", 1.15f);
        var pWaveFreq = AddFloatProp(graph, "Wave Frequency", "_WaveFrequency", 36.0f);
        var pWaveSpeed = AddFloatProp(graph, "Wave Speed", "_WaveSpeed", 1.2f);
        var pWaveAmp = AddFloatProp(graph, "Wave Amplitude", "_WaveAmplitude", 0.45f);
        var pShallowAlpha = AddFloatProp(graph, "Shallow Alpha", "_ShallowAlpha", 0.72f);
        var pDeepAlpha = AddFloatProp(graph, "Deep Alpha", "_DeepAlpha", 0.96f);

        // --- VERTEX: Radial Vertex Swells ---
        var posOS = AddNode(graph, "PositionNode", -1100, -420);
        SetProp(posOS, "space", EnumVal("UnityEditor.ShaderGraph.CoordinateSpace", "Object"));
        var timeNode = AddNode(graph, "TimeNode", -1100, -240);

        var cfSwell = AddCustomFunctionNode(graph, "OceanRadialSwell", "Assets/Shaders/HLSL/ParadiseOceanHelpers.hlsl", -700, -360,
            new[] { ("PositionOS", "Vector3"), ("TimeSec", "Vector1"), ("WaveFrequency", "Vector1"), ("WaveSpeed", "Vector1"), ("WaveAmplitude", "Vector1") },
            new[] { ("DisplacedPosOS", "Vector3"), ("SwellMask", "Vector1") });

        Connect(graph, posOS, "Out", cfSwell, "PositionOS");
        Connect(graph, timeNode, "Time", cfSwell, "TimeSec");
        Connect(graph, AddPropNode(graph, pWaveFreq, -1000, -140), "Out", cfSwell, "WaveFrequency");
        Connect(graph, AddPropNode(graph, pWaveSpeed, -1000, -80), "Out", cfSwell, "WaveSpeed");
        Connect(graph, AddPropNode(graph, pWaveAmp, -1000, -20), "Out", cfSwell, "WaveAmplitude");
        ConnectToBlock(graph, vertCtx, "VertexDescription.Position", cfSwell, "DisplacedPosOS");

        // --- FRAGMENT: Depth Gradient: (Scene Depth Eye - Screen Position Raw.W) / _DepthDistance -> Saturate -> Lerp ---
        var sceneDepth = AddNode(graph, "SceneDepthNode", -1200, 120);
        SetProp(sceneDepth, "depthSamplingMode", EnumVal("UnityEditor.ShaderGraph.DepthSamplingMode", "Eye"));

        var screenPos = AddNode(graph, "ScreenPositionNode", -1420, 260);
        SetProp(screenPos, "screenSpaceType", EnumVal("UnityEditor.ShaderGraph.ScreenSpaceType", "Raw"));

        var splitScreen = AddNode(graph, "SplitNode", -1200, 260);
        Connect(graph, screenPos, "Out", splitScreen, "In");

        var subDepth = AddNode(graph, "SubtractNode", -980, 180);
        Connect(graph, sceneDepth, "Out", subDepth, "A");
        Connect(graph, splitScreen, "A", subDepth, "B"); // W component = slot A in ShaderGraph SplitNode

        var divDepth = AddNode(graph, "DivideNode", -780, 180);
        Connect(graph, subDepth, "Out", divDepth, "A");
        Connect(graph, AddPropNode(graph, pDepthDist, -980, 320), "Out", divDepth, "B");

        var satDepth = AddNode(graph, "SaturateNode", -600, 180);
        Connect(graph, divDepth, "Out", satDepth, "In");

        var lerpWaterColor = AddNode(graph, "LerpNode", -380, 120);
        Connect(graph, AddPropNode(graph, pShallowColor, -640, 20), "Out", lerpWaterColor, "A");
        Connect(graph, AddPropNode(graph, pDeepColor, -640, 80), "Out", lerpWaterColor, "B");
        Connect(graph, satDepth, "Out", lerpWaterColor, "T");

        // --- FRAGMENT: Scrolling Ripples & Sun Glints ---
        var posWS = AddNode(graph, "PositionNode", -1200, 560);
        SetProp(posWS, "space", EnumVal("UnityEditor.ShaderGraph.CoordinateSpace", "World"));
        var normWS = AddNode(graph, "NormalVectorNode", -1200, 680);
        SetProp(normWS, "space", EnumVal("UnityEditor.ShaderGraph.CoordinateSpace", "World"));
        var viewWS = AddNode(graph, "ViewDirectionNode", -1200, 800);
        SetProp(viewWS, "space", EnumVal("UnityEditor.ShaderGraph.CoordinateSpace", "World"));

        var cfRipples = AddCustomFunctionNode(graph, "OceanRipplesAndGlint", "Assets/Shaders/HLSL/ParadiseOceanHelpers.hlsl", -820, 620,
            new[]
            {
                ("PositionWS", "Vector3"), ("NormalWS", "Vector3"), ("ViewDirWS", "Vector3"),
                ("TimeSec", "Vector1"), ("RippleScale", "Vector1"), ("RippleSpeed", "Vector1"),
                ("RippleStrength", "Vector1"), ("GlintPower", "Vector1"), ("GlintStrength", "Vector1")
            },
            new[] { ("PerturbedNormalWS", "Vector3"), ("SunGlint", "Vector1"), ("FoamNoise", "Vector1") });

        Connect(graph, posWS, "Out", cfRipples, "PositionWS");
        Connect(graph, normWS, "Out", cfRipples, "NormalWS");
        Connect(graph, viewWS, "Out", cfRipples, "ViewDirWS");
        Connect(graph, timeNode, "Time", cfRipples, "TimeSec");
        Connect(graph, AddPropNode(graph, pRippleScale, -1100, 920), "Out", cfRipples, "RippleScale");
        Connect(graph, AddPropNode(graph, pRippleSpeed, -1100, 980), "Out", cfRipples, "RippleSpeed");
        Connect(graph, AddPropNode(graph, pRippleStrength, -1100, 1040), "Out", cfRipples, "RippleStrength");
        Connect(graph, AddPropNode(graph, pGlintPower, -1100, 1100), "Out", cfRipples, "GlintPower");
        Connect(graph, AddPropNode(graph, pGlintStrength, -1100, 1160), "Out", cfRipples, "GlintStrength");

        // --- FRAGMENT: Shoreline Foam Band + Noise ---
        var divFoam = AddNode(graph, "DivideNode", -780, 380);
        Connect(graph, subDepth, "Out", divFoam, "A");
        Connect(graph, AddPropNode(graph, pFoamDist, -980, 420), "Out", divFoam, "B");

        var satFoam = AddNode(graph, "SaturateNode", -600, 380);
        Connect(graph, divFoam, "Out", satFoam, "In");

        var invFoam = AddNode(graph, "OneMinusNode", -440, 380);
        Connect(graph, satFoam, "Out", invFoam, "In");

        var mulFoamNoise = AddNode(graph, "MultiplyNode", -260, 420);
        Connect(graph, invFoam, "Out", mulFoamNoise, "A");
        Connect(graph, cfRipples, "FoamNoise", mulFoamNoise, "B");

        var stepFoam = AddNode(graph, "StepNode", -80, 420);
        Connect(graph, AddPropNode(graph, pFoamCutoff, -260, 520), "Out", stepFoam, "Edge");
        Connect(graph, mulFoamNoise, "Out", stepFoam, "In");

        var lerpFoam = AddNode(graph, "LerpNode", 120, 240);
        Connect(graph, lerpWaterColor, "Out", lerpFoam, "A");
        Connect(graph, AddPropNode(graph, pFoamColor, -80, 260), "Out", lerpFoam, "B");
        Connect(graph, stepFoam, "Out", lerpFoam, "T");

        // Add Sun Glints to water + foam
        var mulGlint = AddNode(graph, "MultiplyNode", 120, 560);
        Connect(graph, cfRipples, "SunGlint", mulGlint, "A");
        Connect(graph, AddPropNode(graph, pGlintColor, -120, 620), "Out", mulGlint, "B");

        var addFinalColor = AddNode(graph, "AddNode", 340, 320);
        Connect(graph, lerpFoam, "Out", addFinalColor, "A");
        Connect(graph, mulGlint, "Out", addFinalColor, "B");

        ConnectToBlock(graph, fragCtx, "SurfaceDescription.BaseColor", addFinalColor, "Out");

        // Alpha: smooth shallow transparency to rich deep ocean, opaque foam
        var lerpAlpha = AddNode(graph, "LerpNode", 120, 740);
        Connect(graph, AddPropNode(graph, pShallowAlpha, -120, 720), "Out", lerpAlpha, "A");
        Connect(graph, AddPropNode(graph, pDeepAlpha, -120, 780), "Out", lerpAlpha, "B");
        Connect(graph, satDepth, "Out", lerpAlpha, "T");

        var addFoamAlpha = AddNode(graph, "AddNode", 300, 740);
        Connect(graph, lerpAlpha, "Out", addFoamAlpha, "A");
        Connect(graph, stepFoam, "Out", addFoamAlpha, "B");

        var satAlpha = AddNode(graph, "SaturateNode", 460, 740);
        Connect(graph, addFoamAlpha, "Out", satAlpha, "In");
        ConnectToBlock(graph, fragCtx, "SurfaceDescription.Alpha", satAlpha, "Out");

        WriteGraph(path, graph);
        sb.AppendLine($"Built {path}");
    }

    // -----------------------------------------------------------------------
    // 2. SG_ParadiseToon.shadergraph
    // -----------------------------------------------------------------------
    private static void BuildToonGraph(string path, StringBuilder sb)
    {
        object graph = CreateGraph(isLit: false, isTransparent: false, additive: false, doubleSided: false, castShadows: true, out object _, out object fragCtx);

        var pBaseMap = AddTex2DProp(graph, "Base Map", "_BaseMap");
        var pBaseColor = AddColorProp(graph, "Base Color", "_BaseColor", new Color(0.95f, 0.42f, 0.30f, 1f), hdr: false);
        var pShadowColor = AddColorProp(graph, "Shadow Tint", "_ShadowColor", new Color(0.30f, 0.23f, 0.45f, 1f), hdr: false);
        var pThreshold = AddFloatProp(graph, "Ramp Threshold", "_RampThreshold", 0.48f);
        var pSmooth = AddFloatProp(graph, "Ramp Smoothness", "_RampSmoothness", 0.04f);
        var pRimColor = AddColorProp(graph, "Rim Color", "_RimColor", new Color(1.0f, 0.88f, 0.62f, 1f), hdr: true);
        var pRimPower = AddFloatProp(graph, "Rim Power", "_RimPower", 3.2f);
        var pRimStrength = AddFloatProp(graph, "Rim Strength", "_RimStrength", 0.65f);
        var pSpecStrength = AddFloatProp(graph, "Specular Strength", "_SpecularStrength", 0.35f);
        var pUseGlobalRest = AddFloatProp(graph, "Use Global Restoration", "_UseGlobalRestoration", 1.0f);
        var pLocalRest = AddFloatProp(graph, "Local Restoration", "_LocalRestoration", 1.0f);

        var sampleTex = AddNode(graph, "SampleTexture2DNode", -780, 0);
        Connect(graph, AddPropNode(graph, pBaseMap, -1040, 0), "Out", sampleTex, "Texture");

        var mulAlbedo = AddNode(graph, "MultiplyNode", -500, 60);
        Connect(graph, sampleTex, "RGBA", mulAlbedo, "A");
        Connect(graph, AddPropNode(graph, pBaseColor, -780, 180), "Out", mulAlbedo, "B");

        var posWS = AddNode(graph, "PositionNode", -780, 280);
        SetProp(posWS, "space", EnumVal("UnityEditor.ShaderGraph.CoordinateSpace", "World"));
        var normWS = AddNode(graph, "NormalVectorNode", -780, 380);
        SetProp(normWS, "space", EnumVal("UnityEditor.ShaderGraph.CoordinateSpace", "World"));
        var viewWS = AddNode(graph, "ViewDirectionNode", -780, 480);
        SetProp(viewWS, "space", EnumVal("UnityEditor.ShaderGraph.CoordinateSpace", "World"));

        var cfToon = AddCustomFunctionNode(graph, "ParadiseToonLit", "Assets/Shaders/HLSL/ParadiseToonLighting.hlsl", -220, 260,
            new[]
            {
                ("Albedo", "Vector3"), ("PositionWS", "Vector3"), ("NormalWS", "Vector3"), ("ViewDirWS", "Vector3"),
                ("ShadowColor", "Vector3"), ("RampThreshold", "Vector1"), ("RampSmoothness", "Vector1"),
                ("RimColor", "Vector3"), ("RimPower", "Vector1"), ("RimStrength", "Vector1"),
                ("SpecularStrength", "Vector1"), ("UseGlobalRestoration", "Vector1"), ("LocalRestoration", "Vector1")
            },
            new[] { ("FinalColor", "Vector3") });

        Connect(graph, mulAlbedo, "Out", cfToon, "Albedo");
        Connect(graph, posWS, "Out", cfToon, "PositionWS");
        Connect(graph, normWS, "Out", cfToon, "NormalWS");
        Connect(graph, viewWS, "Out", cfToon, "ViewDirWS");
        Connect(graph, AddPropNode(graph, pShadowColor, -540, 560), "Out", cfToon, "ShadowColor");
        Connect(graph, AddPropNode(graph, pThreshold, -540, 620), "Out", cfToon, "RampThreshold");
        Connect(graph, AddPropNode(graph, pSmooth, -540, 680), "Out", cfToon, "RampSmoothness");
        Connect(graph, AddPropNode(graph, pRimColor, -540, 740), "Out", cfToon, "RimColor");
        Connect(graph, AddPropNode(graph, pRimPower, -540, 800), "Out", cfToon, "RimPower");
        Connect(graph, AddPropNode(graph, pRimStrength, -540, 860), "Out", cfToon, "RimStrength");
        Connect(graph, AddPropNode(graph, pSpecStrength, -540, 920), "Out", cfToon, "SpecularStrength");
        Connect(graph, AddPropNode(graph, pUseGlobalRest, -540, 980), "Out", cfToon, "UseGlobalRestoration");
        Connect(graph, AddPropNode(graph, pLocalRest, -540, 1040), "Out", cfToon, "LocalRestoration");

        ConnectToBlock(graph, fragCtx, "SurfaceDescription.BaseColor", cfToon, "FinalColor");

        WriteGraph(path, graph);
        sb.AppendLine($"Built {path}");
    }

    // -----------------------------------------------------------------------
    // 3. SG_AtmosphereRim.shadergraph
    // -----------------------------------------------------------------------
    private static void BuildAtmosphereRimGraph(string path, StringBuilder sb)
    {
        object graph = CreateGraph(isLit: false, isTransparent: true, additive: true, doubleSided: false, castShadows: false, out object _, out object fragCtx);

        var pRimColor = AddColorProp(graph, "Atmosphere Rim Color", "_RimColor", new Color(0.45f, 0.88f, 1.0f, 1f), hdr: true);
        var pRimPower = AddFloatProp(graph, "Rim Power", "_RimPower", 3.6f);
        var pRimIntensity = AddFloatProp(graph, "Rim Intensity", "_RimIntensity", 1.35f);
        var pAlphaScale = AddFloatProp(graph, "Alpha Scale", "_AlphaScale", 0.55f);

        var fresnel = AddNode(graph, "FresnelNode", -600, 120);
        Connect(graph, AddPropNode(graph, pRimPower, -840, 160), "Out", fresnel, "Power");

        var mulIntensity = AddNode(graph, "MultiplyNode", -360, 120);
        Connect(graph, fresnel, "Out", mulIntensity, "A");
        Connect(graph, AddPropNode(graph, pRimIntensity, -600, 280), "Out", mulIntensity, "B");

        var mulColor = AddNode(graph, "MultiplyNode", -140, 80);
        Connect(graph, mulIntensity, "Out", mulColor, "A");
        Connect(graph, AddPropNode(graph, pRimColor, -360, 0), "Out", mulColor, "B");

        var mulAlpha = AddNode(graph, "MultiplyNode", -360, 380);
        Connect(graph, fresnel, "Out", mulAlpha, "A");
        Connect(graph, AddPropNode(graph, pAlphaScale, -600, 420), "Out", mulAlpha, "B");

        var satAlpha = AddNode(graph, "SaturateNode", -140, 380);
        Connect(graph, mulAlpha, "Out", satAlpha, "In");

        ConnectToBlock(graph, fragCtx, "SurfaceDescription.BaseColor", mulColor, "Out");
        ConnectToBlock(graph, fragCtx, "SurfaceDescription.Alpha", satAlpha, "Out");

        WriteGraph(path, graph);
        sb.AppendLine($"Built {path}");
    }

    // -----------------------------------------------------------------------
    // 4. SG_ShimmerRing.shadergraph
    // -----------------------------------------------------------------------
    private static void BuildShimmerRingGraph(string path, StringBuilder sb)
    {
        object graph = CreateGraph(isLit: false, isTransparent: true, additive: true, doubleSided: true, castShadows: false, out object _, out object fragCtx);

        var pRingColor = AddColorProp(graph, "Ring Color", "_RingColor", new Color(0.28f, 1.45f, 1.85f, 1f), hdr: true);
        var pAccentColor = AddColorProp(graph, "Golden Shimmer Accent", "_AccentColor", new Color(2.2f, 1.75f, 0.72f, 1f), hdr: true);
        var pFresnelPow = AddFloatProp(graph, "Fresnel Power", "_FresnelPower", 2.2f);
        var pNoiseScale = AddFloatProp(graph, "Noise Scale", "_NoiseScale", 14.0f);
        var pScrollSpeed = AddFloatProp(graph, "Scroll Speed", "_ScrollSpeed", 0.85f);
        var pPulseSpeed = AddFloatProp(graph, "Pulse Speed", "_PulseSpeed", 2.2f);

        // Scrolling UV into Simple Noise
        var uv = AddNode(graph, "UVNode", -1140, 260);
        var timeNode = AddNode(graph, "TimeNode", -1140, 420);
        var mulScroll = AddNode(graph, "MultiplyNode", -920, 420);
        Connect(graph, timeNode, "Time", mulScroll, "A");
        Connect(graph, AddPropNode(graph, pScrollSpeed, -1140, 560), "Out", mulScroll, "B");

        var tiling = AddNode(graph, "TilingAndOffsetNode", -720, 300);
        Connect(graph, uv, "Out", tiling, "UV");
        Connect(graph, mulScroll, "Out", tiling, "Offset");

        var noise = AddNode(graph, "NoiseNode", -480, 300);
        Connect(graph, tiling, "Out", noise, "UV");
        Connect(graph, AddPropNode(graph, pNoiseScale, -720, 460), "Out", noise, "Scale");

        // Fresnel edge shimmer
        var fresnel = AddNode(graph, "FresnelNode", -480, 60);
        Connect(graph, AddPropNode(graph, pFresnelPow, -720, 100), "Out", fresnel, "Power");

        // Soft non-strobing pulse: 0.78 + 0.22 * (0.5 + 0.5 * sin(time * _PulseSpeed))
        var mulPulseT = AddNode(graph, "MultiplyNode", -920, 660);
        Connect(graph, timeNode, "Time", mulPulseT, "A");
        Connect(graph, AddPropNode(graph, pPulseSpeed, -1140, 700), "Out", mulPulseT, "B");

        var sinPulse = AddNode(graph, "SineNode", -720, 660);
        Connect(graph, mulPulseT, "Out", sinPulse, "In");

        var mulPulseAmp = AddNode(graph, "MultiplyNode", -520, 660);
        Connect(graph, sinPulse, "Out", mulPulseAmp, "A");
        SetSlotFloat(mulPulseAmp, "B", 0.14f);

        var addPulseBase = AddNode(graph, "AddNode", -340, 660);
        Connect(graph, mulPulseAmp, "Out", addPulseBase, "A");
        SetSlotFloat(addPulseBase, "B", 0.86f);

        // Blend cyan ring color & golden highlight via scrolling noise
        var lerpCol = AddNode(graph, "LerpNode", -180, 200);
        Connect(graph, AddPropNode(graph, pRingColor, -480, -40), "Out", lerpCol, "A");
        Connect(graph, AddPropNode(graph, pAccentColor, -480, 180), "Out", lerpCol, "B");
        Connect(graph, noise, "Out", lerpCol, "T");

        // Combine Fresnel + Noise + Soft Pulse
        var addShimmer = AddNode(graph, "AddNode", -180, 420);
        Connect(graph, fresnel, "Out", addShimmer, "A");
        Connect(graph, noise, "Out", addShimmer, "B");

        var satShimmer = AddNode(graph, "SaturateNode", 0, 420);
        Connect(graph, addShimmer, "Out", satShimmer, "In");

        var mulPulseAlpha = AddNode(graph, "MultiplyNode", 180, 460);
        Connect(graph, satShimmer, "Out", mulPulseAlpha, "A");
        Connect(graph, addPulseBase, "Out", mulPulseAlpha, "B");

        var mulFinalCol = AddNode(graph, "MultiplyNode", 180, 220);
        Connect(graph, lerpCol, "Out", mulFinalCol, "A");
        Connect(graph, addPulseBase, "Out", mulFinalCol, "B");

        ConnectToBlock(graph, fragCtx, "SurfaceDescription.BaseColor", mulFinalCol, "Out");
        ConnectToBlock(graph, fragCtx, "SurfaceDescription.Alpha", mulPulseAlpha, "Out");

        WriteGraph(path, graph);
        sb.AppendLine($"Built {path}");
    }

    // -----------------------------------------------------------------------
    // GraphData Reflection Helpers (Unity 6000.6 / ShaderGraph 17.6.0)
    // -----------------------------------------------------------------------
    private static object CreateGraph(bool isLit, bool isTransparent, bool additive, bool doubleSided, bool castShadows, out object vertCtx, out object fragCtx)
    {
        var gdType = sgAsm.GetType("UnityEditor.ShaderGraph.GraphData");
        object graph = Activator.CreateInstance(gdType);

        gdType.GetMethod("AddContexts", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Invoke(graph, null);

        var utType = urpEdAsm.GetType("UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget");
        object target = Activator.CreateInstance(utType);

        var subType = urpEdAsm.GetType(isLit
            ? "UnityEditor.Rendering.Universal.ShaderGraph.UniversalLitSubTarget"
            : "UnityEditor.Rendering.Universal.ShaderGraph.UniversalUnlitSubTarget");
        var trySetMethod = utType.GetMethod("TrySetActiveSubTarget", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (trySetMethod != null)
        {
            trySetMethod.Invoke(target, new object[] { subType });
        }
        else
        {
            object subTarget = Activator.CreateInstance(subType);
            SetProp(subTarget, "target", target);
            SetProp(target, "activeSubTarget", subTarget);
        }
        SetEnumProp(target, "surfaceType", isTransparent ? "Transparent" : "Opaque");
        if (isTransparent)
        {
            SetEnumProp(target, "alphaMode", additive ? "Additive" : "Alpha");
            SetEnumProp(target, "zWriteControl", "ForceDisabled");
        }
        SetEnumProp(target, "renderFace", doubleSided ? "Both" : "Front");
        SetProp(target, "castShadows", castShadows);

        var targetType = sgAsm.GetType("UnityEditor.ShaderGraph.Target");
        Array targetsArr = Array.CreateInstance(targetType, 1);
        targetsArr.SetValue(target, 0);

        var bfdType = sgAsm.GetType("UnityEditor.ShaderGraph.BlockFieldDescriptor");
        var bfType = sgAsm.GetType("UnityEditor.ShaderGraph.BlockFields");
        var vertDescType = bfType.GetNestedType("VertexDescription", BindingFlags.Public | BindingFlags.NonPublic);
        var surfDescType = bfType.GetNestedType("SurfaceDescription", BindingFlags.Public | BindingFlags.NonPublic);

        var blockList = new List<object>();
        blockList.Add(vertDescType.GetField("Position", BindingFlags.Public | BindingFlags.Static).GetValue(null));
        blockList.Add(vertDescType.GetField("Normal", BindingFlags.Public | BindingFlags.Static).GetValue(null));
        blockList.Add(vertDescType.GetField("Tangent", BindingFlags.Public | BindingFlags.Static).GetValue(null));
        blockList.Add(surfDescType.GetField("BaseColor", BindingFlags.Public | BindingFlags.Static).GetValue(null));
        if (isTransparent)
        {
            blockList.Add(surfDescType.GetField("Alpha", BindingFlags.Public | BindingFlags.Static).GetValue(null));
        }

        Array blocksArr = Array.CreateInstance(bfdType, blockList.Count);
        for (int i = 0; i < blockList.Count; i++) blocksArr.SetValue(blockList[i], i);

        try
        {
            var initMethod = gdType.GetMethod("InitializeOutputs", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            initMethod.Invoke(graph, new object[] { targetsArr, blocksArr });
        }
        catch (TargetInvocationException tie)
        {
            throw new Exception("InitializeOutputs inner: " + tie.InnerException);
        }

        vertCtx = GetProp(graph, "vertexContext");
        fragCtx = GetProp(graph, "fragmentContext");
        return graph;
    }

    private static object AddNode(object graph, string typeName, float x, float y)
    {
        var t = sgAsm.GetType("UnityEditor.ShaderGraph." + typeName);
        object node = Activator.CreateInstance(t);
        SetNodePos(node, x, y);
        graph.GetType().GetMethod("AddNode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null,
            new[] { sgAsm.GetType("UnityEditor.ShaderGraph.AbstractMaterialNode"), typeof(bool) }, null)
            .Invoke(graph, new object[] { node, true });
        return node;
    }

    private static object AddCustomFunctionNode(object graph, string funcName, string hlslPath, float x, float y,
        (string name, string type)[] inputs, (string name, string type)[] outputs)
    {
        var cfNode = AddNode(graph, "CustomFunctionNode", x, y);
        SetProp(cfNode, "sourceType", EnumVal("UnityEditor.ShaderGraph.HlslSourceType", "File"));
        SetProp(cfNode, "functionName", funcName);
        string guid = AssetDatabase.AssetPathToGUID(hlslPath);
        SetProp(cfNode, "functionSource", guid);

        int slotId = 0;
        var addSlotMethod = cfNode.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .First(m => m.Name == "AddSlot" && m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType.Name == "MaterialSlot");
        var addSlotParms = addSlotMethod.GetParameters();

        void InvokeAddSlot(object s)
        {
            object[] a = new object[addSlotParms.Length];
            a[0] = s;
            for (int i = 1; i < addSlotParms.Length; i++)
                a[i] = addSlotParms[i].HasDefaultValue ? addSlotParms[i].DefaultValue : (addSlotParms[i].ParameterType == typeof(bool) ? (object)true : null);
            addSlotMethod.Invoke(cfNode, a);
        }

        foreach (var inp in inputs)
        {
            object slot = CreateMaterialSlot(slotId++, inp.name, inp.type, isOutput: false);
            InvokeAddSlot(slot);
        }
        foreach (var outp in outputs)
        {
            object slot = CreateMaterialSlot(slotId++, outp.name, outp.type, isOutput: true);
            InvokeAddSlot(slot);
        }

        cfNode.GetType().GetMethod("ValidateNode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(cfNode, null);
        return cfNode;
    }

    private static object CreateMaterialSlot(int id, string name, string slotKind, bool isOutput)
    {
        object slotType = EnumVal("UnityEditor.ShaderGraph.SlotType", isOutput ? "Output" : "Input");
        object stageCap = EnumVal("UnityEditor.ShaderGraph.ShaderStageCapability", "All");
        object valType = EnumVal("UnityEditor.ShaderGraph.SlotValueType", slotKind);

        var msType = sgAsm.GetType("UnityEditor.ShaderGraph.MaterialSlot");
        var factory = msType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .First(m => m.Name == "CreateMaterialSlot" && m.GetParameters().Length >= 6);
        var parms = factory.GetParameters();
        object[] args = new object[parms.Length];
        args[0] = valType;
        args[1] = id;
        args[2] = name;
        args[3] = name;
        args[4] = slotType;
        args[5] = Vector4.zero;
        for (int i = 6; i < parms.Length; i++)
        {
            if (parms[i].ParameterType.Name == "ShaderStageCapability") args[i] = stageCap;
            else args[i] = parms[i].HasDefaultValue ? parms[i].DefaultValue : null;
        }
        return factory.Invoke(null, args);
    }

    private static object AddFloatProp(object graph, string displayName, string refName, float defaultVal)
    {
        var t = sgAsm.GetType("UnityEditor.ShaderGraph.Internal.Vector1ShaderProperty");
        object prop = Activator.CreateInstance(t, nonPublic: true);
        SetProp(prop, "displayName", displayName);
        SetProp(prop, "overrideReferenceName", refName);
        SetProp(prop, "value", defaultVal);
        AddGraphInput(graph, prop);
        return prop;
    }

    private static object AddColorProp(object graph, string displayName, string refName, Color defaultVal, bool hdr)
    {
        var t = sgAsm.GetType("UnityEditor.ShaderGraph.Internal.ColorShaderProperty");
        object prop = Activator.CreateInstance(t, nonPublic: true);
        SetProp(prop, "displayName", displayName);
        SetProp(prop, "overrideReferenceName", refName);
        SetProp(prop, "value", defaultVal);
        SetEnumProp(prop, "colorMode", hdr ? "HDR" : "Default");
        AddGraphInput(graph, prop);
        return prop;
    }

    private static object AddTex2DProp(object graph, string displayName, string refName)
    {
        var t = sgAsm.GetType("UnityEditor.ShaderGraph.Internal.Texture2DShaderProperty");
        object prop = Activator.CreateInstance(t, nonPublic: true);
        SetProp(prop, "displayName", displayName);
        SetProp(prop, "overrideReferenceName", refName);
        AddGraphInput(graph, prop);
        return prop;
    }

    private static void AddGraphInput(object graph, object shaderInput)
    {
        var m = graph.GetType().GetMethod("AddGraphInput", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        m.Invoke(graph, new object[] { shaderInput, -1 });
    }

    private static object AddPropNode(object graph, object shaderProp, float x, float y)
    {
        var pnType = sgAsm.GetType("UnityEditor.ShaderGraph.PropertyNode");
        object pn = Activator.CreateInstance(pnType);
        SetProp(pn, "property", shaderProp);
        SetNodePos(pn, x, y);
        graph.GetType().GetMethod("AddNode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null,
            new[] { sgAsm.GetType("UnityEditor.ShaderGraph.AbstractMaterialNode"), typeof(bool) }, null)
            .Invoke(graph, new object[] { pn, true });
        return pn;
    }

    private static void SetNodePos(object node, float x, float y)
    {
        var dsProp = node.GetType().GetProperty("drawState", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        object ds = dsProp.GetValue(node);
        var posProp = ds.GetType().GetProperty("position");
        posProp.SetValue(ds, new Rect(x, y, 220f, 120f));
        dsProp.SetValue(node, ds);
    }

    private static void Connect(object graph, object fromNode, string fromSlotName, object toNode, string toSlotName)
    {
        object fromSlot = FindSlot(fromNode, fromSlotName, isOutput: true);
        object toSlot = FindSlot(toNode, toSlotName, isOutput: false);
        object fromRef = GetProp(fromSlot, "slotReference");
        object toRef = GetProp(toSlot, "slotReference");

        graph.GetType().GetMethod("Connect", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(graph, new[] { fromRef, toRef });
    }

    private static void ConnectToBlock(object graph, object context, string descriptorName, object fromNode, string fromSlotName)
    {
        var blocks = (System.Collections.IEnumerable)GetProp(context, "blocks");
        object targetBlock = null;
        foreach (object bRef in blocks)
        {
            object blockNode = GetProp(bRef, "value");
            object desc = GetProp(blockNode, "descriptor");
            string name = (string)GetProp(desc, "displayName");
            string stage = GetProp(desc, "controlName") as string ?? "";
            string full = $"{GetProp(desc, "name")}";
            string serDesc = GetProp(blockNode, "serializedDescriptor") as string ?? "";
            if (serDesc == descriptorName || descriptorName.EndsWith("." + full) || full == descriptorName)
            {
                targetBlock = blockNode;
                break;
            }
        }
        if (targetBlock == null)
            throw new Exception($"Could not find master block '{descriptorName}'");

        object fromSlot = FindSlot(fromNode, fromSlotName, isOutput: true);
        var toSlots = GetSlots(targetBlock, isOutput: false);
        object toSlot = toSlots[0];

        graph.GetType().GetMethod("Connect", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(graph, new[] { GetProp(fromSlot, "slotReference"), GetProp(toSlot, "slotReference") });
    }

    private static void SetSlotFloat(object node, string slotName, float val)
    {
        object slot = FindSlot(node, slotName, isOutput: false);
        var valProp = slot.GetType().GetProperty("value");
        if (valProp.PropertyType == typeof(float)) valProp.SetValue(slot, val);
        else if (valProp.PropertyType == typeof(Vector4)) valProp.SetValue(slot, new Vector4(val, val, val, val));
        else if (valProp.PropertyType == typeof(Vector3)) valProp.SetValue(slot, new Vector3(val, val, val));
    }

    private static List<object> GetSlots(object node, bool isOutput)
    {
        var slotType = sgAsm.GetType("UnityEditor.ShaderGraph.MaterialSlot");
        var listType = typeof(List<>).MakeGenericType(slotType);
        object list = Activator.CreateInstance(listType);
        var method = node.GetType().GetMethod(isOutput ? "GetOutputSlots" : "GetInputSlots",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { listType }, null)
            ?? node.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .First(m => m.Name == (isOutput ? "GetOutputSlots" : "GetInputSlots") && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
                .MakeGenericMethod(slotType);
        method.Invoke(node, new[] { list });

        var res = new List<object>();
        foreach (var item in (System.Collections.IEnumerable)list) res.Add(item);
        return res;
    }

    private static object FindSlot(object node, string slotName, bool isOutput)
    {
        var slots = GetSlots(node, isOutput);
        foreach (var s in slots)
        {
            string dn = GetProp(s, "RawDisplayName") as string ?? "";
            string sn = GetProp(s, "shaderOutputName") as string ?? "";
            if (string.Equals(sn, slotName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(dn, slotName, StringComparison.OrdinalIgnoreCase))
                return s;
        }
        // Fallback: if single output requested as "Out", return slots[0]
        if (isOutput && slotName == "Out" && slots.Count > 0) return slots[0];
        if (!isOutput && slotName == "In" && slots.Count > 0) return slots[0];

        string avail = string.Join(", ", slots.Select(s => $"{GetProp(s, "shaderOutputName")}/{GetProp(s, "RawDisplayName")}"));
        throw new Exception($"Slot '{slotName}' (output={isOutput}) not found on {node.GetType().Name}. Available: {avail}");
    }

    private static void WriteGraph(string path, object graph)
    {
        var fu = sgAsm.GetType("UnityEditor.ShaderGraph.FileUtilities");
        var writeMethod = fu.GetMethod("WriteShaderGraphToDisk", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        writeMethod.Invoke(null, new[] { path, graph });
    }

    private static object EnumVal(string enumFullName, string memberName)
    {
        var t = sgAsm.GetType(enumFullName) ?? urpEdAsm.GetType(enumFullName);
        if (t == null)
        {
            string shortName = enumFullName.Contains(".") ? enumFullName.Substring(enumFullName.LastIndexOf('.') + 1) : enumFullName;
            t = sgAsm.GetTypes().Concat(urpEdAsm.GetTypes()).FirstOrDefault(x => x.IsEnum && x.Name == shortName);
        }
        if (t == null) throw new Exception($"Enum '{enumFullName}' not found.");
        return Enum.Parse(t, memberName);
    }

    private static void SetEnumProp(object obj, string name, string memberName)
    {
        var p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (p != null) { p.SetValue(obj, Enum.Parse(p.PropertyType, memberName)); return; }
        var f = obj.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (f != null) { f.SetValue(obj, Enum.Parse(f.FieldType, memberName)); return; }
        throw new Exception($"Enum member '{name}' not found on {obj.GetType().Name}");
    }

    private static void SetProp(object obj, string name, object val)
    {
        for (Type t = obj.GetType(); t != null; t = t.BaseType)
        {
            var p = t.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (p != null && p.CanWrite)
            {
                p.SetValue(obj, p.PropertyType.IsEnum && val is string s ? Enum.Parse(p.PropertyType, s) : val);
                return;
            }
        }
        string backingName = "m_" + char.ToUpperInvariant(name[0]) + name.Substring(1);
        for (Type t = obj.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                 ?? t.GetField(backingName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (f != null)
            {
                f.SetValue(obj, f.FieldType.IsEnum && val is string s ? Enum.Parse(f.FieldType, s) : val);
                return;
            }
        }
        throw new Exception($"Writable property or field '{name}' (or '{backingName}') not found on {obj.GetType().Name}");
    }

    private static object GetProp(object obj, string name)
    {
        var p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (p != null) return p.GetValue(obj);
        var f = obj.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (f != null) return f.GetValue(obj);
        var m = obj.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
        if (m != null) return m.Invoke(obj, null);
        return null;
    }
}
