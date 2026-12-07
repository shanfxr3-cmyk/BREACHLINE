Shader "GTA/CreekWater"
{
    Properties
    {
        _DeepColor ("Deep Stream Color", Color) = (0.04, 0.06, 0.05, 0.80)
        _ShallowColor ("Shallow Tint Color", Color) = (0.12, 0.16, 0.12, 0.56)
        _ReflectColor ("Sky Reflection Tint", Color) = (0.38, 0.44, 0.42, 1.0)
        _SunSpecColor ("Sun Glint Color", Color) = (1.15, 0.98, 0.72, 1.0)
        _RippleScale ("Ripple Scale", Float) = 1.65
        _FlowSpeed ("Flow Speed", Float) = 0.50
        _SpecPower ("Specular Tightness", Range(16.0, 128.0)) = 64.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "CreekWaterForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _ReflectColor;
                float4 _SunSpecColor;
                float _RippleScale;
                float _FlowSpeed;
                float _SpecPower;
            CBUFFER_END

            float WaveSample(float2 p)
            {
                float w1 = sin(p.x * 2.3 + p.y * 1.4) * 0.5;
                float w2 = cos(p.x * 3.9 - p.y * 2.8) * 0.3;
                float w3 = sin(p.x * 6.7 + p.y * 5.9) * 0.2;
                return w1 + w2 + w3;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 viewVec = _WorldSpaceCameraPos - input.positionWS;
                float viewLenSq = dot(viewVec, viewVec);
                float3 viewDir = viewLenSq > 0.0001 ? (viewVec * rsqrt(viewLenSq)) : float3(0.0, 1.0, 0.0);

                // Keep trig inputs wrapped via fmod so negative world coordinates never precision-jitter
                float2 wp = fmod(input.positionWS.xz * _RippleScale, 62.8318);
                float t = fmod(_Time.y * _FlowSpeed, 62.8318);
                float2 p1 = wp + float2(t * 0.35, -t * 0.90);
                float2 p2 = wp * 1.65 + float2(-t * 0.45, -t * 0.65);

                float h0 = WaveSample(p1) + WaveSample(p2) * 0.65;
                float hx = WaveSample(p1 + float2(0.08, 0.0)) + WaveSample(p2 + float2(0.08, 0.0)) * 0.65;
                float hz = WaveSample(p1 + float2(0.0, 0.08)) + WaveSample(p2 + float2(0.0, 0.08)) * 0.65;
                float3 nRaw = float3((h0 - hx) * 0.45, 1.0, (h0 - hz) * 0.45);
                float3 normalWS = normalize(nRaw);

                // Schlick Fresnel reflection of overcast forest sky
                float ndv = saturate(dot(normalWS, viewDir));
                float fresnel = 0.04 + 0.96 * pow(max(1.0 - ndv, 0.001), 4.0);

                // Safe directional sun glint (zero NaN if _MainLightPosition is uninitialized)
                float3 rawSun = _MainLightPosition.xyz;
                float3 sunDir = dot(rawSun, rawSun) > 0.0001 ? normalize(rawSun) : normalize(float3(0.45, 0.45, 0.76));
                float3 halfSum = sunDir + viewDir;
                float halfLenSq = dot(halfSum, halfSum);
                float3 halfVec = halfLenSq > 0.0001 ? (halfSum * rsqrt(halfLenSq)) : float3(0.0, 1.0, 0.0);
                float ndh = clamp(dot(normalWS, halfVec), 0.001, 1.0);
                float spec = pow(ndh, clamp(_SpecPower, 8.0, 96.0)) * 0.85;

                float3 baseWater = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(ndv * 0.6));
                float3 col = lerp(baseWater, _ReflectColor.rgb, saturate(fresnel * 0.78));
                col += _SunSpecColor.rgb * spec;
                col = MixFog(col, input.fogFactor);

                // Strict upper clamp eliminates FP16 NaN/Inf bloom confetti on Adreno GLES3
                col = clamp(col, float3(0.0, 0.0, 0.0), float3(1.65, 1.65, 1.65));
                float alpha = lerp(_DeepColor.a, 0.92, saturate(fresnel + spec * 0.4));
                return half4((half3)col, (half)alpha);
            }
            ENDHLSL
        }
    }
}
