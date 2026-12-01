Shader "ParadisePilot/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (0.95, 0.35, 0.28, 1)

        [Header(Cel Shading)]
        _ShadowColor("Shadow Tint (Purple/Teal/Blue)", Color) = (0.29, 0.22, 0.44, 1)
        _RampThreshold("Shadow Threshold", Range(0.0, 1.0)) = 0.48
        _RampSmoothness("Shadow Softness", Range(0.001, 0.25)) = 0.04
        _MidtoneColor("Midtone Tint", Color) = (0.98, 0.88, 0.82, 1)
        _MidtoneStrength("Midtone Band Strength", Range(0.0, 1.0)) = 0.25

        [Header(Rim Light)]
        [HDR] _RimColor("Rim Color", Color) = (1.0, 0.88, 0.62, 1)
        _RimPower("Rim Power", Range(0.5, 8.0)) = 3.2
        _RimStrength("Rim Strength", Range(0.0, 2.0)) = 0.65

        [Header(Specular Pop)]
        _SpecularColor("Specular Color", Color) = (1.0, 0.96, 0.85, 1)
        _SpecularThreshold("Specular Threshold", Range(0.5, 0.999)) = 0.92
        _SpecularStrength("Specular Strength", Range(0.0, 1.5)) = 0.35

        [Header(Restoration)]
        _UseGlobalRestoration("Use Global _Restoration (1=Yes, 0=Local)", Range(0, 1)) = 1
        _LocalRestoration("Local Restoration Override", Range(0, 1)) = 1
        _DormantDesaturation("Dormant Desaturation", Range(0, 1)) = 0.72
        _DormantTint("Dormant Tint", Color) = (0.62, 0.66, 0.74, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            // Global restoration float driven by EpisodeManager / VFXAccessibilityGlobals
            float _Restoration;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half4  _ShadowColor;
                half   _RampThreshold;
                half   _RampSmoothness;
                half4  _MidtoneColor;
                half   _MidtoneStrength;
                half4  _RimColor;
                half   _RimPower;
                half   _RimStrength;
                half4  _SpecularColor;
                half   _SpecularThreshold;
                half   _SpecularStrength;
                half   _UseGlobalRestoration;
                half   _LocalRestoration;
                half   _DormantDesaturation;
                half4  _DormantTint;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = NormalizeNormalPerVertex(normInputs.normalWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half3 N = normalize(IN.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = tex.rgb * _BaseColor.rgb;

                // Restoration color shift (0 = dormant muted palette, 1 = vibrant golden-hour palette)
                half restoration = lerp(_LocalRestoration, saturate(_Restoration), _UseGlobalRestoration);
                half luma = dot(albedo, half3(0.299h, 0.587h, 0.114h));
                half3 dormantAlbedo = lerp(albedo, luma.xxx, _DormantDesaturation) * _DormantTint.rgb;
                albedo = lerp(dormantAlbedo, albedo, restoration);

                // Main directional light + shadows
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 L = normalize(mainLight.direction);

                // Half-Lambert wrap prevents harsh black backfaces
                half halfLambert = dot(N, L) * 0.5h + 0.5h;
                half litRaw = halfLambert * mainLight.shadowAttenuation;

                // Stepped cel ramp
                half litStep = smoothstep(_RampThreshold - _RampSmoothness, _RampThreshold + _RampSmoothness, litRaw);

                // Subtle warm midtone band right along the terminator for golden-hour richness
                half midBand = smoothstep(_RampThreshold - 0.14h, _RampThreshold, litRaw) * (1.0h - litStep);

                // Tinted shadows (never pure black)
                half3 shadowTint = albedo * _ShadowColor.rgb;
                half3 litColor = albedo * mainLight.color;
                half3 diffuse = lerp(shadowTint, litColor, litStep);
                diffuse = lerp(diffuse, albedo * _MidtoneColor.rgb * mainLight.color, midBand * _MidtoneStrength);

                // Soft ambient fill from Spherical Harmonics (subtle so shadow tint stays vibrant)
                half3 ambient = SampleSH(N) * albedo * 0.22h;

                // Crisp cel specular pop
                half3 H = normalize(L + V);
                half ndoth = saturate(dot(N, H));
                half specStep = smoothstep(_SpecularThreshold, _SpecularThreshold + 0.02h, ndoth) * litStep;
                half3 specular = specStep * _SpecularColor.rgb * _SpecularStrength * mainLight.color;

                // Golden-hour Fresnel rim light biased toward light direction
                half fresnel = pow(1.0h - saturate(dot(N, V)), _RimPower);
                half rimMask = smoothstep(0.35h, 0.55h, fresnel) * saturate(halfLambert + 0.25h);
                half3 rim = rimMask * _RimColor.rgb * _RimStrength * lerp(0.4h, 1.0h, restoration);

                half3 finalColor = diffuse + ambient + specular + rim;
                finalColor = MixFog(finalColor, IN.fogFactor);

                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }

        // ShadowCaster Pass
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }

        // DepthOnly Pass (required for URP Depth Texture / Ocean depth gradient)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthOnlyFragment(Varyings input) : SV_TARGET
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // DepthNormals Pass (required for URP SSAO)
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(input.normalOS));
                return output;
            }

            half4 DepthNormalsFragment(Varyings input) : SV_TARGET
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0.0h);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
