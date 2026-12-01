Shader "ParadisePilot/GoldenHourSky"
{
    Properties
    {
        [Header(Cloud Skybox Cubemap)]
        [NoScaleOffset] _CloudSkyCubemap("Cloud Skybox Cubemap", CUBE) = "" {}
        _CloudSkyBlend("Cloud Cubemap Blend", Range(0.0, 1.0)) = 0.92
        _CloudSkyExposure("Cloud Sky Exposure", Range(0.2, 2.5)) = 1.08
        _CloudSkyRotation("Cloud Sky Rotation (Deg)", Range(0.0, 360.0)) = 45.0
        _CloudSkyTint("Cloud Sky Tint", Color) = (1.0, 0.97, 0.94, 1)

        [Header(Procedural Golden Gradient Fallback)]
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
        _SunHaloColor("Sun Atmospheric Halo", Color) = (1.0, 0.65, 0.32, 1)
        _SunHaloPower("Sun Halo Tightness", Range(2.0, 48.0)) = 12.0
        _SunHaloStrength("Sun Halo Strength", Range(0.0, 2.0)) = 0.52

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

            TEXTURECUBE(_CloudSkyCubemap);
            SAMPLER(sampler_CloudSkyCubemap);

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
                half  _CloudSkyBlend;
                half  _CloudSkyExposure;
                half  _CloudSkyRotation;
                half4 _CloudSkyTint;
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

                Light mainLight = GetMainLight();
                float3 sunDir = normalize(mainLight.direction);

                // Planet-local up so horizon & orange clouds stay level everywhere on the 500m sphere!
                float3 camPlanetUp = length(_WorldSpaceCameraPos) > 1.0
                    ? normalize(_WorldSpaceCameraPos)
                    : float3(0.0, 1.0, 0.0);

                // Orthonormal tangent basis around camPlanetUp (with smooth pole handling)
                float3 refAxis = abs(camPlanetUp.y) < 0.99 ? float3(0.0, 1.0, 0.0) : float3(0.0, 0.0, 1.0);
                float3 localRight = normalize(cross(refAxis, camPlanetUp));
                float3 localForward = normalize(cross(camPlanetUp, localRight));

                // Express view direction in planet-local coordinates so clouds never invert at south pole
                float3 localDir = float3(
                    dot(dir, localRight),
                    dot(dir, camPlanetUp),
                    dot(dir, localForward)
                );

                // Rotate around planet-up to align painted clouds & sunset glow with sun direction
                float rad = _CloudSkyRotation * 0.0174532925;
                float cs = cos(rad);
                float sn = sin(rad);
                float3 rotatedDir = float3(
                    localDir.x * cs - localDir.z * sn,
                    localDir.y,
                    localDir.x * sn + localDir.z * cs
                );

                float elev = localDir.y;

                // 1. Procedural golden-hour gradient base
                half upperT = saturate(elev);
                half horizonGlow = pow(1.0h - abs(elev), _HorizonSharpness);
                half3 skyUpper = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, smoothstep(0.0h, _MidSkyHeight, upperT));
                skyUpper = lerp(skyUpper, _ZenithColor.rgb, smoothstep(_MidSkyHeight, 0.92h, upperT));

                half3 lowerHorizon = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, 0.45h);
                half3 skyLower = lerp(lowerHorizon, _NadirColor.rgb, smoothstep(0.0h, 0.22h, saturate(-elev)));
                half3 gradSky = elev >= 0.0 ? skyUpper : skyLower;

                // 2. Sample user's coral-orange cloud cubemap aligned to the planet horizon
                half3 cloudSample = SAMPLE_TEXTURECUBE(_CloudSkyCubemap, sampler_CloudSkyCubemap, rotatedDir).rgb;
                cloudSample *= _CloudSkyExposure * _CloudSkyTint.rgb;

                half3 sky = lerp(gradSky, cloudSample, _CloudSkyBlend);

                // 3. Soft golden sun disc + subtle atmospheric halo aligned to Main Directional Light
                float sunDot = saturate(dot(dir, sunDir));
                half sunDisc = smoothstep(_SunDiscSize - _SunDiscSoftness, _SunDiscSize + _SunDiscSoftness, sunDot);
                half sunHalo = pow(sunDot, _SunHaloPower) * _SunHaloStrength;
                sky += _SunHaloColor.rgb * sunHalo;
                sky = lerp(sky, _SunColor.rgb, sunDisc);

                // 4. High-altitude starry space backdrop blend (Phase 3B)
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
