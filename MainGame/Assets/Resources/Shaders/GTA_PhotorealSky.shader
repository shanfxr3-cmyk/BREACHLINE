Shader "GTA/PhotorealSky"
{
    Properties
    {
        _ZenithColor ("Zenith Sky Color", Color) = (0.16, 0.28, 0.42, 1.0)
        _HorizonColor ("Horizon Mist Color", Color) = (0.45, 0.52, 0.56, 1.0)
        _GroundColor ("Ground Bounce Color", Color) = (0.12, 0.14, 0.11, 1.0)
        _SunColor ("Sun Core & Halo Color", Color) = (1.35, 1.12, 0.82, 1.0)
        _CloudColor ("Overcast Cloud Color", Color) = (0.50, 0.54, 0.52, 1.0)
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.55
        _Exposure ("Sky Exposure", Range(0.2, 2.5)) = 1.05
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "PhotorealSky"
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _HorizonColor;
                float4 _GroundColor;
                float4 _SunColor;
                float4 _CloudColor;
                float _CloudCoverage;
                float _Exposure;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float CloudFbm(float2 uv)
            {
                float v = ValueNoise(uv) * 0.55;
                v += ValueNoise(uv * 2.15 + float2(1.7, -2.3)) * 0.30;
                v += ValueNoise(uv * 4.40 + float2(-3.1, 1.2)) * 0.15;
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dirWS = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float dirLenSq = dot(input.dirWS, input.dirWS);
                float3 dir = dirLenSq > 0.0001 ? normalize(input.dirWS) : float3(0.0, 1.0, 0.0);
                float up = dir.y;

                // Rayleigh + horizon mist band
                float upperLerp = pow(saturate(up), 0.55);
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, upperLerp);
                float lowerMask = saturate(-up * 4.0);
                sky = lerp(sky, _GroundColor.rgb, lowerMask);

                // Safe main light direction (never normalize zero vector -> zero NaNs on probe capture)
                float3 rawSun = _MainLightPosition.xyz;
                float3 sunDir = dot(rawSun, rawSun) > 0.0001 ? normalize(rawSun) : normalize(float3(0.45, 0.45, 0.76));
                float sunDot = saturate(dot(dir, sunDir));
                float mieWide = pow(max(sunDot, 0.001), 5.0) * 0.28;
                float mieTight = pow(max(sunDot, 0.001), 32.0) * 0.65;
                float sunDisc = smoothstep(0.9990, 0.9997, sunDot) * 1.6;
                sky += _SunColor.rgb * (mieWide + mieTight + sunDisc) * saturate(up * 3.0 + 0.35);

                // Drifting procedural forest sky clouds above horizon
                if (up > 0.02)
                {
                    float2 cloudUv = dir.xz / (up + 0.18) * 0.92;
                    cloudUv += float2(_Time.y * 0.006, _Time.y * 0.003);
                    float n = CloudFbm(cloudUv);
                    float threshold = 1.0 - _CloudCoverage * 0.60;
                    float cloudMask = smoothstep(threshold - 0.18, threshold + 0.22, n) * saturate(up * 4.0);
                    float3 litCloud = lerp(_CloudColor.rgb, _SunColor.rgb * 0.78, pow(max(sunDot, 0.001), 6.0) * 0.55);
                    sky = lerp(sky, litCloud, cloudMask * 0.68);
                }

                // Exact horizon mist blend so far mountains dissolve seamlessly into fog
                float horizonBand = exp(-abs(up) * 13.0);
                sky = lerp(sky, _HorizonColor.rgb, horizonBand * 0.78);

                // Strict upper clamp prevents FP16 Inf/NaN fireflies in HDR Bloom & ReflectionProbes
                sky = clamp(sky * _Exposure, float3(0.0, 0.0, 0.0), float3(2.2, 2.2, 2.2));
                return half4((half3)sky, 1.0h);
            }
            ENDHLSL
        }
    }
}
