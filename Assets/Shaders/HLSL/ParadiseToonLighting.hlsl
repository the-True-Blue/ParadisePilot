#ifndef PARADISE_TOON_LIGHTING_INCLUDED
#define PARADISE_TOON_LIGHTING_INCLUDED

float _Restoration;

void ParadiseToonLit_float(
    float3 Albedo,
    float3 PositionWS,
    float3 NormalWS,
    float3 ViewDirWS,
    float3 ShadowColor,
    float RampThreshold,
    float RampSmoothness,
    float3 RimColor,
    float RimPower,
    float RimStrength,
    float SpecularStrength,
    float UseGlobalRestoration,
    float LocalRestoration,
    out float3 FinalColor)
{
    float3 N = normalize(NormalWS);
    float3 V = normalize(ViewDirWS);

    // Restoration blend (0 = muted dormant world, 1 = vibrant golden-hour world)
    float rest = lerp(LocalRestoration, saturate(_Restoration), UseGlobalRestoration);
    float luma = dot(Albedo, float3(0.299, 0.587, 0.114));
    float3 dormant = lerp(Albedo, luma.xxx, 0.70) * float3(0.62, 0.67, 0.76);
    float3 baseCol = lerp(dormant, Albedo, rest);

    float3 lightDir = normalize(float3(0.45, 0.55, 0.70));
    float3 lightCol = float3(1.0, 0.92, 0.76);
    float shadowAtten = 1.0;

    #if !defined(SHADERGRAPH_PREVIEW)
        float4 shadowCoord = TransformWorldToShadowCoord(PositionWS);
        Light mainLight = GetMainLight(shadowCoord);
        lightDir = normalize(mainLight.direction);
        lightCol = mainLight.color;
        shadowAtten = mainLight.shadowAttenuation;
    #endif

    // Stepped half-Lambert ramp with tinted shadows (never black)
    float halfLambert = dot(N, lightDir) * 0.5 + 0.5;
    float litRaw = halfLambert * shadowAtten;
    float litStep = smoothstep(RampThreshold - RampSmoothness, RampThreshold + RampSmoothness, litRaw);

    float3 shaded = lerp(baseCol * ShadowColor, baseCol * lightCol, litStep);

    // Crisp cel specular highlight
    float3 H = normalize(lightDir + V);
    float spec = smoothstep(0.90, 0.925, saturate(dot(N, H))) * litStep * SpecularStrength;

    // Golden-hour rim light
    float fresnel = pow(1.0 - saturate(dot(N, V)), max(0.5, RimPower));
    float rimMask = smoothstep(0.35, 0.55, fresnel) * saturate(halfLambert + 0.25);
    float3 rim = rimMask * RimColor * RimStrength * lerp(0.4, 1.0, rest);

    FinalColor = shaded + (spec * lightCol) + rim;
}

#endif
