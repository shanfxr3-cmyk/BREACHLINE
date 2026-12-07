Shader "GTA/PhotorealSky"
{
    Properties
    {
        _ZenithColor ("Zenith Sky Color", Color) = (0.20, 0.29, 0.38, 1.0)
        _HorizonColor ("Horizon Mist Color", Color) = (0.50, 0.56, 0.52, 1.0)
        _GroundColor ("Ground Bounce Color", Color) = (0.14, 0.16, 0.13, 1.0)
        _SunColor ("Sun Core & Halo Color", Color) = (1.65, 1.38, 0.98, 1.0)
        _CloudColor ("Overcast Cloud Color", Color) = (0.58, 0.62, 0.60, 1.0)
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.52
        _Exposure ("Sky Exposure", Range(0.2, 3.0)) = 1.18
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
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                half4 _CloudColor;
                half _CloudCoverage;
                half _Exposure;
            CBUFFER_END

            half Hash21(half2 p)
            {
                p = frac(p * half2(127.1h, 311.7h));
                p += dot(p, p + 34.5h);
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

            half CloudFbm(half2 uv)
            {
                half v = ValueNoise(uv) * 0.55h;
                v += ValueNoise(uv * 2.15h + half2(1.7h, -2.3h)) * 0.30h;
                v += ValueNoise(uv * 4.40h + half2(-3.1h, 1.2h)) * 0.15h;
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
                half3 dir = normalize((half3)input.dirWS);
                half up = dir.y;

                // Rayleigh + horizon mist band
                half upperLerp = pow(saturate(up), 0.55h);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, upperLerp);
                half lowerMask = saturate(-up * 4.0h);
                sky = lerp(sky, _GroundColor.rgb, lowerMask);

                // Mie forward scattering halo + crisp HDR solar core
                half3 sunDir = normalize((half3)_MainLightPosition.xyz);
                half sunDot = max(dot(dir, sunDir), 0.001h);
                half mieWide = pow(sunDot, 5.0h) * 0.32h;
                half mieTight = pow(sunDot, 48.0h) * 0.85h;
                half sunDisc = smoothstep(0.9990h, 0.9997h, sunDot) * 4.0h;
                sky += _SunColor.rgb * (mieWide + mieTight + sunDisc) * saturate(up * 3.0h + 0.35h);

                // Drifting procedural forest sky clouds above horizon
                if (up > 0.015h)
                {
                    half2 cloudUv = dir.xz / (up + 0.16h) * 0.95h;
                    cloudUv += half2((half)_Time.y * 0.008h, (half)_Time.y * 0.004h);
                    half n = CloudFbm(cloudUv);
                    half threshold = 1.0h - _CloudCoverage * 0.62h;
                    half cloudMask = smoothstep(threshold - 0.18h, threshold + 0.22h, n) * saturate(up * 4.0h);
                    half3 litCloud = lerp(_CloudColor.rgb, _SunColor.rgb * 0.85h, pow(sunDot, 6.0h) * 0.65h);
                    sky = lerp(sky, litCloud, cloudMask * 0.68h);
                }

                // Exact horizon mist blend so far mountains dissolve seamlessly into fog
                half horizonBand = exp(-abs(up) * 14.0h);
                sky = lerp(sky, _HorizonColor.rgb, horizonBand * 0.72h);

                return half4(sky * _Exposure, 1.0h);
            }
            ENDHLSL
        }
    }
}
