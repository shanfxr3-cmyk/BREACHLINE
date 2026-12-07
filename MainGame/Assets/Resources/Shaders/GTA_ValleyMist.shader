Shader "GTA/ValleyMist"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.72, 0.80, 0.78, 0.16)
        _FresnelPower ("Edge Softness Power", Range(0.25, 6.0)) = 1.35
        _NearFade ("Camera Near Fade", Float) = 2.8
        _NoiseScale ("Noise Scale", Float) = 2.2
        _ScrollSpeed ("Scroll Speed", Float) = 0.08
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ValleyMistForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _FresnelPower;
                half _NearFade;
                half _NoiseScale;
                half _ScrollSpeed;
            CBUFFER_END

            half Hash21(half2 p)
            {
                p = frac(p * half2(123.34h, 456.21h));
                p += dot(p, p + 45.32h);
                return frac(p.x * p.y);
            }

            half ValueNoise(half2 p)
            {
                half2 i = floor(p);
                half2 f = frac(p);
                f = f * f * (3.0h - 2.0h * f);
                half a = Hash21(i);
                half b = Hash21(i + half2(1.0h, 0.0h));
                half c = Hash21(i + half2(0.0h, 1.0h));
                half d = Hash21(i + half2(1.0h, 1.0h));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 viewVec = _WorldSpaceCameraPos - input.positionWS;
                float dist = sqrt(max(dot(viewVec, viewVec), 0.0001));
                half3 viewDirWS = (half3)(viewVec / dist);
                float nLenSq = dot(input.normalWS, input.normalWS);
                half3 normalWS = nLenSq > 0.0001 ? (half3)(input.normalWS * rsqrt(nLenSq)) : half3(0.0h, 0.0h, 1.0h);

                half ndv = max(abs(dot(normalWS, viewDirWS)), 0.001h);
                half fresnel = pow(saturate(ndv), _FresnelPower);

                half nearFade = saturate((half)((dist - _NearFade) * 0.25));
                half farFade = saturate((half)((140.0 - dist) * 0.012));

                half2 uv = (half2)input.uv;
                half2 centered = uv * 2.0h - 1.0h;
                half radial = saturate(1.0h - dot(centered, centered));

                half t = (half)fmod((float)_Time.y * (float)_ScrollSpeed, 64.0);
                half n1 = ValueNoise(uv * _NoiseScale + half2(t * 0.45h, -t * 0.30h));
                half noiseMod = lerp(0.55h, 1.35h, n1);

                half alpha = clamp(_BaseColor.a * radial * radial * fresnel * nearFade * farFade * noiseMod, 0.0h, 0.35h);
                return half4(_BaseColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
