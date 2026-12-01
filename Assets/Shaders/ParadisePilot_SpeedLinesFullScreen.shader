Shader "ParadisePilot/SpeedLinesFullScreen"
{
    Properties
    {
        [HDR] _LineColor("Speed Line Color", Color) = (1.0, 0.96, 0.84, 1.0)
        _SpeedLineIntensity("Speed Line Intensity (Driven by Script)", Range(0.0, 1.0)) = 0.0
        _InnerRadius("Clear Center Radius", Range(0.15, 0.75)) = 0.42
        _OuterRadius("Full Edge Radius", Range(0.45, 1.2)) = 0.88
        _RayCount("Radial Ray Count", Range(24.0, 180.0)) = 84.0
        _ScrollSpeed("Radial Scroll Speed", Range(0.5, 10.0)) = 4.2
        _LineThreshold("Line Density Threshold", Range(0.55, 0.95)) = 0.78
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 100
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "SpeedLinesFullScreenPass"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _VFXIntensity;

            CBUFFER_START(UnityPerMaterial)
                half4 _LineColor;
                half  _SpeedLineIntensity;
                half  _InnerRadius;
                half  _OuterRadius;
                half  _RayCount;
                half  _ScrollSpeed;
                half  _LineThreshold;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half4 sceneCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                // Accessibility rule: strictly multiply by global _VFXIntensity (0-1)
                half effectiveIntensity = saturate(_SpeedLineIntensity) * saturate(_VFXIntensity);
                if (effectiveIntensity <= 0.001h)
                {
                    return sceneCol;
                }

                // Aspect-corrected radial coordinates centered on screen
                float2 centered = (uv - 0.5) * 2.0;
                centered.x *= _ScreenParams.x / max(1.0, _ScreenParams.y);
                float dist = length(centered);
                float angle = atan2(centered.y, centered.x);

                // Smooth non-strobing radial streak noise
                float sector = floor((angle / 6.2831853 + 0.5) * _RayCount);
                float bandTime = _Time.y * _ScrollSpeed;
                float radialWave = sin(dist * 7.5 - bandTime + Hash21(float2(sector, 1.37)) * 6.2831853) * 0.5 + 0.5;
                float raySeed = Hash21(float2(sector, 7.91));

                float streak = smoothstep(_LineThreshold, _LineThreshold + 0.14, raySeed * (0.55 + 0.45 * radialWave));
                float edgeMask = smoothstep(_InnerRadius, _OuterRadius, dist);

                half lineAlpha = saturate(streak * edgeMask * effectiveIntensity * 0.55h);
                half3 outCol = lerp(sceneCol.rgb, _LineColor.rgb, lineAlpha);

                return half4(outCol, sceneCol.a);
            }
            ENDHLSL
        }
    }
}
