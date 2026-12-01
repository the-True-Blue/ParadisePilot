Shader "ParadisePilot/GoldenHourSky"
{
    Properties
    {
        _ZenithColor("Zenith Color (High Sky)", Color) = (0.11, 0.34, 0.72, 1)
        _MidSkyColor("Mid Sky Color", Color) = (0.36, 0.73, 0.88, 1)
        _HorizonColor("Horizon Color (Golden Glow)", Color) = (1.00, 0.73, 0.44, 1)
        _NadirColor("Nadir Color (Lower Space/Sea)", Color) = (0.14, 0.22, 0.42, 1)
        _HorizonSharpness("Horizon Band Exponent", Range(0.5, 8.0)) = 2.6
        _MidSkyHeight("Mid Sky Elevation", Range(0.05, 0.8)) = 0.28

        [Header(Soft Golden Sun Disc)]
        [HDR] _SunColor("Sun Disc Color", Color) = (2.4, 1.85, 1.15, 1)
        _SunDiscSize("Sun Disc Radius (Cos)", Range(0.990, 0.9999)) = 0.9978
        _SunDiscSoftness("Sun Disc Edge Softness", Range(0.0002, 0.01)) = 0.0022
        _SunHaloColor("Sun Atmospheric Halo", Color) = (1.0, 0.68, 0.35, 1)
        _SunHaloPower("Sun Halo Tightness", Range(2.0, 48.0)) = 10.0
        _SunHaloStrength("Sun Halo Strength", Range(0.0, 2.0)) = 0.72

        [Header(Space Star Blend)]
        _SpaceBlend("High Altitude Space Blend", Range(0.0, 1.0)) = 0.0
        _StarDensity("Star Density", Range(50.0, 400.0)) = 180.0
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "GoldenHourSkyPass"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS      : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _NadirColor;
                half  _HorizonSharpness;
                half  _MidSkyHeight;
                half4 _SunColor;
                half  _SunDiscSize;
                half  _SunDiscSoftness;
                half4 _SunHaloColor;
                half  _SunHaloPower;
                half  _SunHaloStrength;
                half  _SpaceBlend;
                half  _StarDensity;
            CBUFFER_END

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirWS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.dirWS);

                // Spherical-friendly horizon: uses world-up or camera-local planet-up smoothly
                // Note: Main Light direction drives sun placement and warm horizon boost
                Light mainLight = GetMainLight();
                float3 sunDir = normalize(mainLight.direction);

                // Compute elevation relative to planet-up at camera position so sky stays golden-hour everywhere on the 500m globe!
                float3 camPlanetUp = length(_WorldSpaceCameraPos) > 1.0
                    ? normalize(_WorldSpaceCameraPos)
                    : float3(0.0, 1.0, 0.0);

                float elev = dot(dir, camPlanetUp); // -1 nadir, 0 horizon, +1 zenith

                // Sky gradient (Horizon -> MidSky -> Zenith)
                half upperT = saturate(elev);
                half horizonGlow = pow(1.0h - abs(elev), _HorizonSharpness);
                half3 skyUpper = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, smoothstep(0.0h, _MidSkyHeight, upperT));
                skyUpper = lerp(skyUpper, _ZenithColor.rgb, smoothstep(_MidSkyHeight, 0.92h, upperT));

                // Lower hemisphere fades smoothly into soft cerulean-indigo horizon mist (never flat tan)
                half3 lowerHorizon = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, 0.45h);
                half3 skyLower = lerp(lowerHorizon, _NadirColor.rgb, smoothstep(0.0h, 0.22h, saturate(-elev)));
                half3 sky = elev >= 0.0 ? skyUpper : skyLower;

                // Golden-hour sun disc + atmospheric halo
                float sunDot = saturate(dot(dir, sunDir));
                half sunDisc = smoothstep(_SunDiscSize - _SunDiscSoftness, _SunDiscSize + _SunDiscSoftness, sunDot);
                half sunHalo = pow(sunDot, _SunHaloPower) * _SunHaloStrength;
                half warmHorizonBoost = horizonGlow * saturate(dot(dir, sunDir) * 0.5 + 0.5) * 0.35h;

                sky += _SunHaloColor.rgb * (sunHalo + warmHorizonBoost);
                sky = lerp(sky, _SunColor.rgb, sunDisc);

                // Optional high-altitude space stars (used in Phase 3B)
                if (_SpaceBlend > 0.001h)
                {
                    float3 starCell = floor(dir * _StarDensity);
                    float rnd = Hash31(starCell);
                    half starMask = step(0.994, rnd) * smoothstep(-0.1, 0.4, elev);
                    half3 spaceCol = half3(0.03h, 0.05h, 0.14h) + starMask * half3(1.1h, 0.96h, 0.85h);
                    sky = lerp(sky, spaceCol + _SunColor.rgb * sunDisc, _SpaceBlend);
                }

                return half4(sky, 1.0h);
            }
            ENDHLSL
        }
    }
}
