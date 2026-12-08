Shader "GTA/VolumetricBeam"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1.0, 0.88, 0.65, 0.14)
        _FresnelPower ("Edge Softness Power", Range(0.25, 6.0)) = 2.2
        _NearFade ("Camera Near Fade", Float) = 2.2
        _NoiseScale ("Noise Scale", Float) = 2.8
        _ScrollSpeed ("Scroll Speed", Float) = 0.18
        _IsMist ("Mist Mode", Float) = 0.0
        _SrcBlend ("Src Blend", Float) = 5.0
        _DstBlend ("Dst Blend", Float) = 1.0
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
            Name "VolumetricForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _FresnelPower;
                half _NearFade;
                half _NoiseScale;
                half _ScrollSpeed;
                half _IsMist;
                half _SrcBlend;
                half _DstBlend;
            CBUFFER_END

            half Hash21(half2 p)
            {
                p = frac(p * half2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half ValueNoise(half2 p)
            {
                half2 i = floor(p);
                half2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                half a = Hash21(i);
                half b = Hash21(i + half2(1.0, 0.0));
                half c = Hash21(i + half2(0.0, 1.0));
                half d = Hash21(i + half2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 viewVec = _WorldSpaceCameraPos - input.positionWS;
                float distSq = dot(viewVec, viewVec);
                float dist = sqrt(max(distSq, 0.0001));
                half3 viewDirWS = (half3)(viewVec / dist);
                half3 normalWS = normalize((half3)input.normalWS);

                half ndv = abs(dot(normalWS, viewDirWS));
                half fresnel = pow(saturate(ndv), _FresnelPower);

                // Smooth camera nearfade & far atmospheric rolloff so geometry never pops
                half nearFade = saturate((half)((dist - _NearFade) * 0.28));
                half farFade = saturate((half)((150.0 - dist) * 0.012));

                half2 uv = (half2)input.uv;
                half shapeMask;
                if (_IsMist > 0.5)
                {
                    // Soft radial ellipse mask for drifting valley/creek mist sheets
                    half2 centered = uv * 2.0 - 1.0;
                    half radial = saturate(1.0 - dot(centered, centered));
                    shapeMask = radial * radial * fresnel;
                }
                else
                {
                    // Volumetric sun-shaft cone envelope: top bright source, tapered soft base
                    half vTop = smoothstep(0.0, 0.25, uv.y);
                    half vBot = smoothstep(1.0, 0.12, uv.y);
                    shapeMask = vTop * vBot * fresnel;
                }

                // Dual-octave drifting wispy turbulence (zero texture bandwidth)
                half t = (half)_Time.y * _ScrollSpeed;
                half2 nUv1 = uv * _NoiseScale + half2(t * 0.35, -t * 0.65);
                half2 nUv2 = uv * (_NoiseScale * 1.9) + half2(-t * 0.22, t * 0.45);
                half wispy = ValueNoise(nUv1) * 0.65 + ValueNoise(nUv2) * 0.35;
                half noiseMod = lerp(0.55, 1.35, wispy);

                half alpha = saturate(_BaseColor.a * shapeMask * nearFade * farFade * noiseMod);
                return half4(_BaseColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
