Shader "Shoot/GrassTopWindURP"
{
    Properties
    {
        _BaseMap ("Albedo (RGB) Alpha (A)", 2D) = "white" {}
        _BaseColor ("Tint Color", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.45
        _WindSpeed ("Wind Speed", Float) = 1.9
        _WindStrength ("Top Tip Wind Strength", Float) = 0.085
        _WindFreq ("Gust Spatial Frequency", Float) = 0.45
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
        }

        Cull Off

        Pass
        {
            Name "GrassForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                half4  color       : COLOR;
                float  fogFactor   : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BaseMap_ST;
                half _Cutoff;
                half _WindSpeed;
                half _WindStrength;
                half _WindFreq;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);

                // Strictly pin the bottom 32% (root/ground contact) so land/roots never slide;
                // only the upper blade tips sway gently in wind gusts.
                float heightMask = smoothstep(0.32, 0.96, saturate(IN.uv.y));
                heightMask *= heightMask;

                float phase = _Time.y * _WindSpeed + posWS.x * _WindFreq + posWS.z * (_WindFreq * 0.72);
                float gust = sin(phase) * 0.65 + sin(phase * 1.65 + 1.3) * 0.35;

                posWS.x += gust * _WindStrength * heightMask;
                posWS.z += gust * (_WindStrength * 0.45) * heightMask;

                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                clip(tex.a - _Cutoff);

                Light mainLight = GetMainLight();
                half ndotl = saturate(abs(dot(normalize(IN.normalWS), mainLight.direction)) * 0.55h + 0.45h);
                half3 ambient = SampleSH(normalize(IN.normalWS));
                half3 lit = tex.rgb * (mainLight.color * ndotl + ambient * 0.85h);

                lit = MixFog(lit, IN.fogFactor);
                return half4(lit, 1.0h);
            }
            ENDHLSL
        }
    }
}
