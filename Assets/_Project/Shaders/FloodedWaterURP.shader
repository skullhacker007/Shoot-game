Shader "Shoot/FloodedWaterURP"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.14, 0.31, 0.30, 0.78)
        _DeepColor ("Deep Color", Color) = (0.04, 0.13, 0.15, 0.92)
        _SkyColor ("Sky Reflection Tint", Color) = (0.50, 0.62, 0.68, 1.0)
        _FoamColor ("Ripple Highlight Color", Color) = (0.68, 0.76, 0.76, 1.0)
        _BumpMap ("Ripple Normal A", 2D) = "bump" {}
        _BumpMap2 ("Ripple Normal B", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0.0, 2.0)) = 0.65
        _ScrollSpeed ("Scroll Speed", Float) = 0.045
        _WaveFreq ("Wave Frequency", Float) = 1.6
        _WaveHeight ("Wave Height", Float) = 0.025
        _Shininess ("Sun Specular Power", Range(8.0, 256.0)) = 96.0
        _SpecIntensity ("Specular Intensity", Range(0.0, 3.0)) = 1.15
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "FloodedWaterForward"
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
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float2 uvA         : TEXCOORD1;
                float2 uvB         : TEXCOORD2;
                float3 normalWS    : TEXCOORD3;
                float  fogFactor   : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_BumpMap2);
            SAMPLER(sampler_BumpMap2);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _SkyColor;
                half4 _FoamColor;
                float4 _BumpMap_ST;
                float4 _BumpMap2_ST;
                half _BumpScale;
                half _ScrollSpeed;
                half _WaveFreq;
                half _WaveHeight;
                half _Shininess;
                half _SpecIntensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);

                float wavePhase = fmod(_Time.y, 1000.0) * (float)_WaveFreq;
                float swell = sin(wavePhase + posWS.x * 0.45 + posWS.z * 0.35) * 0.65
                            + cos(wavePhase * 0.78 - posWS.x * 0.28 + posWS.z * 0.52) * 0.35;
                posWS.y += swell * _WaveHeight;

                OUT.positionWS = posWS;
                OUT.positionHCS = TransformWorldToHClip(posWS);

                float2 worldUV = posWS.xz * 0.085;
                float scrollTime = fmod(_Time.y, 1000.0) * (float)_ScrollSpeed;
                OUT.uvA = worldUV * _BumpMap_ST.xy * 0.25 + float2(scrollTime, scrollTime * 0.6);
                OUT.uvB = worldUV * _BumpMap2_ST.xy * 0.40 + float2(-scrollTime * 0.75, scrollTime * 0.45);

                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uvA), _BumpScale);
                half3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap2, sampler_BumpMap2, IN.uvB), _BumpScale * 0.85h);

                // Perturb world-up water normal cleanly with two crossing ripple layers
                half3 ripple = normalize(half3(n1.x + n2.x, 1.0h, n1.y + n2.y));
                half3 N = normalize(IN.normalWS * 0.35h + ripple * 0.65h);
                half3 V = normalize(GetWorldSpaceNormalizeViewDir(IN.positionWS));
                Light mainLight = GetMainLight();
                half3 L = normalize(mainLight.direction);

                if (!isFrontFace)
                {
                    // Viewed from underwater: flip normal downward and approximate Snell's Window
                    // (bright refracted sky overhead, dark internally-reflected water at grazing angles).
                    N = -N;
                    half underNdotV = saturate(dot(N, V));
                    half snellWindow = smoothstep(0.32h, 0.72h, underNdotV);
                    half shimmer = saturate((n1.x + n2.y) * 0.5h + 0.5h);

                    half3 refractedSky = lerp(_ShallowColor.rgb * 1.35h, _SkyColor.rgb * 1.05h, 0.55h + shimmer * 0.25h);
                    refractedSky += mainLight.color * pow(max(saturate(dot(-V, -L)), 1e-4h), 24.0h) * 0.45h;

                    half3 reflectedDeep = lerp(_DeepColor.rgb * 0.85h, _ShallowColor.rgb * 0.65h, shimmer * 0.35h);
                    half3 underCol = lerp(reflectedDeep, refractedSky, snellWindow);
                    underCol = MixFog(underCol, IN.fogFactor);

                    half underAlpha = lerp(0.92h, 0.62h, snellWindow);
                    return half4(underCol, underAlpha);
                }

                half ndotv = saturate(dot(N, V));
                half fresnel = 0.04h + 0.96h * pow(1.0h - ndotv, 4.0h);

                half3 H = normalize(L + V);

                half ndotl = saturate(dot(N, L));
                half spec = pow(max(saturate(dot(N, H)), 1e-4h), _Shininess) * _SpecIntensity;

                half3 ambientSky = SampleSH(N) * 0.5h + _SkyColor.rgb * 0.65h;
                half3 bodyColor = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(ndotl * 0.55h + 0.35h));
                half3 litBody = bodyColor * (mainLight.color * (0.45h + ndotl * 0.55h) + SampleSH(N) * 0.45h);

                // Subtle foam/crest glint where opposing ripples meet
                half crest = saturate((abs(n1.x - n2.y) - 0.32h) * 2.2h);
                half3 waterCol = lerp(litBody, ambientSky, fresnel * 0.72h);
                waterCol += mainLight.color * spec;
                waterCol = lerp(waterCol, _FoamColor.rgb, crest * 0.16h);

                waterCol = MixFog(waterCol, IN.fogFactor);
                half alpha = lerp(_ShallowColor.a, _DeepColor.a, 1.0h - fresnel * 0.45h);
                return half4(waterCol, saturate(alpha + spec * 0.35h));
            }
            ENDHLSL
        }
    }
}
