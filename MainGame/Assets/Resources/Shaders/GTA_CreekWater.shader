Shader "GTA/CreekWater"
{
    Properties
    {
        _DeepColor ("Deep Stream Color", Color) = (0.04, 0.07, 0.06, 0.82)
        _ShallowColor ("Shallow Tint Color", Color) = (0.14, 0.18, 0.14, 0.56)
        _ReflectColor ("Sky Reflection Tint", Color) = (0.45, 0.52, 0.49, 1.0)
        _SunSpecColor ("Sun Glint Color", Color) = (1.5, 1.3, 0.95, 1.0)
        _RippleScale ("Ripple Scale", Float) = 1.85
        _FlowSpeed ("Flow Speed", Float) = 0.55
        _SpecPower ("Specular Tightness", Range(16.0, 256.0)) = 96.0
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
                half fogFactor : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _ReflectColor;
                half4 _SunSpecColor;
                half _RippleScale;
                half _FlowSpeed;
                half _SpecPower;
            CBUFFER_END

            half WaveSample(half2 p)
            {
                half w1 = sin(p.x * 2.3h + p.y * 1.4h) * 0.5h;
                half w2 = cos(p.x * 3.9h - p.y * 2.8h) * 0.3h;
                half w3 = sin(p.x * 7.1h + p.y * 6.2h) * 0.2h;
                return w1 + w2 + w3;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.uv = input.uv;
                output.fogFactor = (half)ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 viewVec = _WorldSpaceCameraPos - input.positionWS;
                half3 viewDir = normalize((half3)viewVec);

                half2 wp = (half2)input.positionWS.xz * _RippleScale;
                half t = (half)_Time.y * _FlowSpeed;
                half2 p1 = wp + half2(t * 0.35h, -t * 0.90h);
                half2 p2 = wp * 1.65h + half2(-t * 0.45h, -t * 0.65h);

                half h0 = WaveSample(p1) + WaveSample(p2) * 0.65h;
                half hx = WaveSample(p1 + half2(0.08h, 0.0h)) + WaveSample(p2 + half2(0.08h, 0.0h)) * 0.65h;
                half hz = WaveSample(p1 + half2(0.0h, 0.08h)) + WaveSample(p2 + half2(0.0h, 0.08h)) * 0.65h;
                half3 normalWS = normalize(half3((h0 - hx) * 0.55h, 1.0h, (h0 - hz) * 0.55h));

                // Schlick Fresnel reflection of overcast canopy/sky
                half ndv = saturate(dot(normalWS, viewDir));
                half fresnel = 0.04h + 0.96h * pow(1.0h - ndv, 4.0h);

                // Sun specular sparkle across ripples
                half3 sunDir = normalize((half3)_MainLightPosition.xyz);
                half3 halfVec = normalize(sunDir + viewDir);
                half ndh = max(dot(normalWS, halfVec), 0.001h);
                half spec = pow(ndh, _SpecPower) * 1.45h;

                half3 baseWater = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(ndv * 0.6h));
                half3 col = lerp(baseWater, _ReflectColor.rgb, saturate(fresnel * 0.85h));
                col += _SunSpecColor.rgb * spec;
                col = MixFog(col, input.fogFactor);

                half alpha = lerp(_DeepColor.a, 0.94h, saturate(fresnel + spec * 0.5h));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
