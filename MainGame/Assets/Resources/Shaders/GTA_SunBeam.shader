Shader "GTA/SunBeam"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1.0, 0.90, 0.66, 0.13)
        _FresnelPower ("Edge Softness Power", Range(0.25, 6.0)) = 2.4
        _NearFade ("Camera Near Fade", Float) = 2.8
        _NoiseScale ("Noise Scale", Float) = 2.6
        _ScrollSpeed ("Scroll Speed", Float) = 0.14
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
            Name "SunBeamForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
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
                half farFade = saturate((half)((145.0 - dist) * 0.012));

                half2 uv = (half2)input.uv;
                half vTop = smoothstep(0.0h, 0.28h, uv.y);
                half vBot = 1.0h - smoothstep(0.15h, 1.0h, uv.y);

                half t = (half)fmod((float)_Time.y * (float)_ScrollSpeed, 64.0);
                half n1 = ValueNoise(uv * _NoiseScale + half2(t * 0.35h, -t * 0.65h));
                half noiseMod = lerp(0.65h, 1.30h, n1);

                half alpha = clamp(_BaseColor.a * vTop * vBot * fresnel * nearFade * farFade * noiseMod, 0.0h, 0.35h);
                return half4(_BaseColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
