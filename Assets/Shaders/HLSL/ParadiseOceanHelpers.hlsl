#ifndef PARADISE_OCEAN_HELPERS_INCLUDED
#define PARADISE_OCEAN_HELPERS_INCLUDED

// Smooth 3D value noise for spherical-safe organic ocean ripples (zero checkerboard, zero polar pinch)
float OceanHash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float OceanNoise3D(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);

    float n000 = OceanHash31(i + float3(0, 0, 0));
    float n100 = OceanHash31(i + float3(1, 0, 0));
    float n010 = OceanHash31(i + float3(0, 1, 0));
    float n110 = OceanHash31(i + float3(1, 1, 0));
    float n001 = OceanHash31(i + float3(0, 0, 1));
    float n101 = OceanHash31(i + float3(1, 0, 1));
    float n011 = OceanHash31(i + float3(0, 1, 1));
    float n111 = OceanHash31(i + float3(1, 1, 1));

    float nx00 = lerp(n000, n100, f.x);
    float nx10 = lerp(n010, n110, f.x);
    float nx01 = lerp(n001, n101, f.x);
    float nx11 = lerp(n011, n111, f.x);
    float nxy0 = lerp(nx00, nx10, f.y);
    float nxy1 = lerp(nx01, nx11, f.y);
    return lerp(nxy0, nxy1, f.z);
}

float OceanFBM(float3 p)
{
    float v = 0.0;
    float a = 0.55;
    v += a * OceanNoise3D(p);
    p = p * 2.07 + float3(17.1, 31.7, 11.3);
    a *= 0.5;
    v += a * OceanNoise3D(p);
    p = p * 2.03 + float3(9.4, 23.2, 41.8);
    a *= 0.5;
    v += a * OceanNoise3D(p);
    return v;
}

// Radial vertex swells expanding/contracting smoothly along planet-normal
void OceanRadialSwell_float(
    float3 PositionOS,
    float TimeSec,
    float WaveFrequency,
    float WaveSpeed,
    float WaveAmplitude,
    out float3 DisplacedPosOS,
    out float SwellMask)
{
    float3 radialDir = normalize(PositionOS + float3(0.0, 0.0001, 0.0));
    float n1 = sin(dot(radialDir, float3(1.0, 0.35, 0.65)) * WaveFrequency + TimeSec * WaveSpeed);
    float n2 = cos(dot(radialDir, float3(-0.55, 0.80, 0.42)) * (WaveFrequency * 1.37) - TimeSec * (WaveSpeed * 0.78));
    float n3 = sin(dot(radialDir, float3(0.30, -0.50, 0.90)) * (WaveFrequency * 0.72) + TimeSec * (WaveSpeed * 1.15));
    float wave = (n1 + n2 * 0.7 + n3 * 0.5) / 2.2;
    DisplacedPosOS = PositionOS + radialDir * (wave * WaveAmplitude);
    SwellMask = wave * 0.5 + 0.5;
}

// Organic scrolling normal ripples, crisp golden-hour sun glints, and animated foam noise
void OceanRipplesAndGlint_float(
    float3 PositionWS,
    float3 NormalWS,
    float3 ViewDirWS,
    float TimeSec,
    float RippleScale,
    float RippleSpeed,
    float RippleStrength,
    float GlintPower,
    float GlintStrength,
    out float3 PerturbedNormalWS,
    out float SunGlint,
    out float FoamNoise)
{
    float3 n = normalize(NormalWS);
    float3 v = normalize(ViewDirWS);

    // Build orthonormal tangent basis on sphere (zero polar stretching)
    float3 refAxis = abs(n.y) < 0.99 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
    float3 tangent = normalize(cross(refAxis, n));
    float3 bitangent = normalize(cross(n, tangent));

    // Dual opposing scrolling organic FBM ripple layers
    float3 p1 = PositionWS * RippleScale + float3(TimeSec * RippleSpeed * 0.45, 0.0, TimeSec * RippleSpeed * 0.32);
    float3 p2 = PositionWS * (RippleScale * 1.65) - float3(TimeSec * RippleSpeed * 0.34, TimeSec * RippleSpeed * 0.18, TimeSec * RippleSpeed * 0.41);

    float h0 = OceanFBM(p1) * 0.6 + OceanFBM(p2) * 0.4;
    float hU = OceanFBM(p1 + tangent * 0.35) * 0.6 + OceanFBM(p2 + tangent * 0.35) * 0.4;
    float hV = OceanFBM(p1 + bitangent * 0.35) * 0.6 + OceanFBM(p2 + bitangent * 0.35) * 0.4;

    float dU = (hU - h0) * 3.2 * RippleStrength;
    float dV = (hV - h0) * 3.2 * RippleStrength;
    PerturbedNormalWS = normalize(n - tangent * dU - bitangent * dV);

    // Crisp organic shoreline foam mask noise (0-1)
    FoamNoise = saturate(h0 * 1.15);

    // Main directional light golden sun glint (sparkling crests, never washing out horizon)
    float3 lightDir = normalize(float3(0.5, 0.4, -0.7));
    #if !defined(SHADERGRAPH_PREVIEW)
        Light mainLight = GetMainLight();
        lightDir = normalize(mainLight.direction);
    #endif

    float3 halfVec = normalize(lightDir + v);
    float ndoth = saturate(dot(PerturbedNormalWS, halfVec));
    float spec = pow(ndoth, max(16.0, GlintPower));

    // Crisp Wii Sports Resort / Wind Waker stylized sparkles + subtle wave crest highlight
    float sparkle = smoothstep(0.32, 0.58, spec) * 0.75 + smoothstep(0.75, 0.92, h0) * 0.08;
    float facingSun = saturate(dot(n, lightDir) * 0.7 + 0.3);
    float grazingFade = smoothstep(0.02, 0.22, saturate(dot(n, v))); // Keeps distant horizon rich cobalt, never blown white
    SunGlint = saturate(sparkle * GlintStrength * facingSun * grazingFade);
}

#endif
