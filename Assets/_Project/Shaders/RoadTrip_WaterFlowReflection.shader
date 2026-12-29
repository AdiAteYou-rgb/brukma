Shader "RoadTrip/URP_WaterFlowReflection"
{
    Properties
    {
        _ShallowColor ("Shallow Water Tint", Color) = (0.30, 0.28, 0.21, 0.86)
        _DeepColor ("Deep Muddy Tint", Color) = (0.14, 0.16, 0.13, 0.94)
        _FoamColor ("Turbulence Foam Color", Color) = (0.76, 0.72, 0.64, 1)

        _FlowMap ("Flow Vector Map (RG)", 2D) = "gray" {}
        _WaterNormal ("Ripple Normal Map", 2D) = "bump" {}
        _TurbulenceMap ("Turbulence Map", 2D) = "gray" {}

        _TileScale ("Ripple UV Scale", Float) = 0.25
        _FlowStrength ("Flow Distortion Strength", Range(0, 0.5)) = 0.14
        _FlowSpeed ("Flow Cycle Speed", Range(0, 1.5)) = 0.22
        _NormalStrength ("Ripple Normal Strength", Range(0, 2)) = 0.45
        _ReflectionDistort ("Reflection Distortion", Range(0, 0.15)) = 0.032
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 3.8
        _ReflectionStrength ("Reflection Strength", Range(0, 1.2)) = 0.92
        _FoamThreshold ("Foam Streak Threshold", Range(0.3, 0.95)) = 0.72
        _EdgeFade ("Edge Alpha Feather", Range(0.05, 0.5)) = 0.20
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
        }
        LOD 250

        Pass
        {
            Name "WaterForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _FoamColor;
                float _TileScale;
                float _FlowStrength;
                float _FlowSpeed;
                float _NormalStrength;
                float _ReflectionDistort;
                float _FresnelPower;
                float _ReflectionStrength;
                float _FoamThreshold;
                float _EdgeFade;
            CBUFFER_END

            TEXTURE2D(_FlowMap);             SAMPLER(sampler_FlowMap);
            TEXTURE2D(_WaterNormal);         SAMPLER(sampler_WaterNormal);
            TEXTURE2D(_TurbulenceMap);       SAMPLER(sampler_TurbulenceMap);
            TEXTURE2D(_PlanarReflectionTex); SAMPLER(sampler_PlanarReflectionTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.screenPos = ComputeScreenPos(posInputs.positionCS);
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 worldUV = input.positionWS.xz * _TileScale;
                float2 flowUV = input.positionWS.xz * (_TileScale * 0.25);

                // Dual-phase flow map distortion so water ripples flow organically without stretching.
                float2 flow = SAMPLE_TEXTURE2D(_FlowMap, sampler_FlowMap, flowUV).rg * 2.0 - 1.0;
                float t = _Time.y * _FlowSpeed;
                float phase0 = frac(t);
                float phase1 = frac(t + 0.5);
                float flowBlend = abs(2.0 * phase0 - 1.0);

                float2 uv0 = worldUV + flow * (phase0 * _FlowStrength * 4.0) + float2(t * 0.04, t * 0.06);
                float2 uv1 = worldUV + flow * (phase1 * _FlowStrength * 4.0) + float2(-t * 0.03, t * 0.05);

                float3 n0 = UnpackNormalScale(SAMPLE_TEXTURE2D(_WaterNormal, sampler_WaterNormal, uv0), _NormalStrength);
                float3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_WaterNormal, sampler_WaterNormal, uv1), _NormalStrength);
                float3 nTS = normalize(lerp(n0, n1, flowBlend));
                float3 nWS = normalize(float3(nTS.x, 1.0, nTS.y));

                float turb0 = SAMPLE_TEXTURE2D(_TurbulenceMap, sampler_TurbulenceMap, uv0 * 0.7).r;
                float turb1 = SAMPLE_TEXTURE2D(_TurbulenceMap, sampler_TurbulenceMap, uv1 * 0.7).g;
                float turb = lerp(turb0, turb1, flowBlend);

                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float NdotV = saturate(dot(nWS, viewDir));
                float fresnel = saturate(pow(1.0 - NdotV, _FresnelPower) * 0.9 + 0.14);

                // Planar reflection sampling with flow-ripple UV distortion.
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 1e-4);
                float2 reflUV = saturate(screenUV + nTS.xy * _ReflectionDistort);
                half3 planarCol = SAMPLE_TEXTURE2D(_PlanarReflectionTex, sampler_PlanarReflectionTex, reflUV).rgb;
                // Fallback to sky-probe color if planar reflection texture is black (not yet populated).
                float3 reflectDir = reflect(-viewDir, nWS);
                half3 probeCol = GlossyEnvironmentReflection(reflectDir, 0.06, 1.0);
                float hasPlanar = step(0.002, dot(planarCol, float3(1, 1, 1)));
                half3 reflectionCol = lerp(probeCol, planarCol, hasPlanar);

                // Water body color + organic turbulence-masked puddle/shoreline edge + foam streaks.
                float2 radial = (input.uv - 0.5) * 2.0;
                float rectDist = max(abs(radial.x), abs(radial.y));
                float ellipDist = length(radial);
                float edgeNoise = SAMPLE_TEXTURE2D(_TurbulenceMap, sampler_TurbulenceMap, input.uv * 2.4 + flow * 0.15).r;
                float puddleDist = lerp(ellipDist, rectDist, 0.35) + (edgeNoise - 0.5) * 0.36;
                float edgeMask = 1.0 - smoothstep(1.0 - _EdgeFade * 2.2, 1.02, puddleDist);

                float3 waterBody = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(edgeMask * 0.85));
                float foam = smoothstep(_FoamThreshold, _FoamThreshold + 0.18, turb + (1.0 - edgeMask) * 0.24) * smoothstep(0.05, 0.30, edgeMask);

                // Sun specular sparkle.
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float3 halfVec = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(nWS, halfVec)), 192.0) * 1.8 * mainLight.shadowAttenuation;

                float3 col = lerp(waterBody, reflectionCol, fresnel * _ReflectionStrength);
                col = lerp(col, _FoamColor.rgb * (0.65 + 0.35 * mainLight.color), foam * 0.36);
                col += mainLight.color * spec;

                float alpha = saturate(lerp(_ShallowColor.a, _DeepColor.a, edgeMask) * smoothstep(0.0, 0.28, edgeMask) + foam * 0.20);
                col = MixFog(col, InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
