Shader "GTA/Volumetric Sun Shaft"
{
    Properties
    {
        _BaseMap ("Shaft Texture", 2D) = "white" {}
        [HDR] _Color ("Tint Color", Color) = (1.0, 0.72, 0.35, 0.22)
        _FresnelPower ("Edge Softness", Range(0.5, 4.0)) = 1.6
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Color;
                half _FresnelPower;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posInputs.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half texAlpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).r;
                half3 n = normalize(IN.normalWS);
                half3 v = normalize(IN.viewDirWS);
                half viewFade = pow(max(abs(dot(n, v)), 1.0e-4), _FresnelPower);
                half vertFade = saturate(IN.uv.y * 1.4) * saturate((1.0 - IN.uv.y) * 2.5);
                half4 col = _Color;
                col.a *= texAlpha * viewFade * vertFade;
                return col;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
