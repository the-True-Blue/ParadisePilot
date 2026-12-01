Shader "ParadisePilot/RestorationShockwave"
{
    Properties
    {
        [HDR] _CoreColor("Shockwave Color", Color) = (0.45, 1.9, 1.75, 1.0)
        [HDR] _EdgeColor("Shockwave Gold Edge", Color) = (2.2, 1.65, 0.65, 1.0)
        _FresnelPower("Fresnel Power", Range(0.5, 8.0)) = 2.6
        _Alpha("Overall Alpha", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+50" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "RestorationShockwavePass"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _VFXIntensity;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _EdgeColor;
                half  _FresnelPower;
                half  _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs norm = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = NormalizeNormalPerVertex(norm.normalWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 N = normalize(IN.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half fresnel = pow(1.0h - abs(dot(N, V)), _FresnelPower);
                half3 col = lerp(_CoreColor.rgb, _EdgeColor.rgb, fresnel);
                half a = saturate(fresnel * _Alpha * saturate(_VFXIntensity));
                return half4(col * a, a);
            }
            ENDHLSL
        }
    }
}
