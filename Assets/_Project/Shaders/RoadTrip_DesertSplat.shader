Shader "RoadTrip/URP_DesertSplat"
{
    Properties
    {
        _SandMap ("Sand Albedo", 2D) = "white" {}
        _SandNormal ("Sand Normal", 2D) = "bump" {}
        _SandColor ("Sand Tint", Color) = (0.76, 0.62, 0.44, 1)

        _RockMap ("Sandstone Rock Albedo", 2D) = "gray" {}
        _RockNormal ("Sandstone Rock Normal", 2D) = "bump" {}
        _RockColor ("Rock Tint", Color) = (0.62, 0.45, 0.30, 1)

        _MossMap ("Desert Lichen/Moss Albedo", 2D) = "gray" {}
        _MossNormal ("Desert Lichen/Moss Normal", 2D) = "bump" {}
        _MossColor ("Moss Tint", Color) = (0.45, 0.44, 0.30, 1)

        _MudMap ("Wet Mud Albedo", 2D) = "gray" {}
        _MudNormal ("Wet Mud Normal", 2D) = "bump" {}
        _MudColor ("Mud Tint", Color) = (0.34, 0.25, 0.16, 1)

        _TurbulenceMap ("Turbulence Noise (RGBA)", 2D) = "gray" {}

        [Toggle] _UseVertexRoadMask ("Use Vertex B Road Shoulder & A RelHeight", Float) = 0.0
        _TileScale ("World UV Scale (pow2 of 64)", Float) = 0.0625
        _SlopeThreshold ("Rock Slope Threshold", Range(0.2, 0.98)) = 0.80
        _SlopeSoftness ("Rock Slope Softness", Range(0.02, 0.4)) = 0.16
        _BumpScale ("Normal Scale", Range(0, 2)) = 1.15
        _GroundBounceColor ("Ground Bounce GI", Color) = (0.58, 0.46, 0.32, 1)
        _GroundBounceStrength ("Ground Bounce Strength", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "Queue" = "Geometry"
        }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _SandColor;
            float4 _RockColor;
            float4 _MossColor;
            float4 _MudColor;
            float _UseVertexRoadMask;
            float _TileScale;
            float _SlopeThreshold;
            float _SlopeSoftness;
            float _BumpScale;
            float4 _GroundBounceColor;
            float _GroundBounceStrength;
        CBUFFER_END

        TEXTURE2D(_SandMap);        SAMPLER(sampler_SandMap);
        TEXTURE2D(_SandNormal);     SAMPLER(sampler_SandNormal);
        TEXTURE2D(_RockMap);        SAMPLER(sampler_RockMap);
        TEXTURE2D(_RockNormal);     SAMPLER(sampler_RockNormal);
        TEXTURE2D(_MossMap);        SAMPLER(sampler_MossMap);
        TEXTURE2D(_MossNormal);     SAMPLER(sampler_MossNormal);
        TEXTURE2D(_MudMap);         SAMPLER(sampler_MudMap);
        TEXTURE2D(_MudNormal);      SAMPLER(sampler_MudNormal);
        TEXTURE2D(_TurbulenceMap);  SAMPLER(sampler_TurbulenceMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float4 color      : COLOR;
                half   fogFactor  : TEXCOORD3;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 4);
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                OUTPUT_SH(output.normalWS, output.vertexSH);
                return output;
            }

            float3 SafeNormalize(float3 v, float3 fallback)
            {
                float lenSq = dot(v, v);
                return (lenSq > 1e-8) ? v * rsqrt(lenSq) : fallback;
            }

            float3 SampleTriplanarNormal(TEXTURE2D_PARAM(tex, samp), float3 p, float3 w, float3 nRef, float scale)
            {
                float3 nx = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, samp, p.zy), scale);
                float3 ny = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, samp, p.xz), scale);
                float3 nz = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, samp, p.xy), scale);
                float3 ax = float3(nRef.x * nx.z, nx.y + nRef.y, nx.x + nRef.z);
                float3 ay = float3(ny.x + nRef.x, nRef.y * ny.z, ny.y + nRef.z);
                float3 az = float3(nz.x + nRef.x, nz.y + nRef.y, nRef.z * nz.z);
                return SafeNormalize(ax * w.x + ay * w.y + az * w.z, nRef);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 nWS = SafeNormalize(input.normalWS, float3(0, 1, 0));
                float3 pWS = input.positionWS;
                float3 pSample = pWS * _TileScale;
                float3 tw = pow(abs(nWS) + 1e-5, 4.0);
                tw /= max(tw.x + tw.y + tw.z, 1e-5);

                // Dual-scale sampling eliminates tiling repetition over vast desert expanses.
                float2 uvNear = pWS.xz * _TileScale;
                float2 uvFar  = pWS.xz * (_TileScale * 0.25);

                float4 turb = SAMPLE_TEXTURE2D(_TurbulenceMap, sampler_TurbulenceMap, pWS.xz * 0.015625);
                float4 turbFine = SAMPLE_TEXTURE2D(_TurbulenceMap, sampler_TurbulenceMap, pWS.xz * 0.0625);

                // 1) Sand layer (flat desert floor & dunes).
                float3 sandCol = lerp(
                    SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, uvNear).rgb,
                    SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, uvFar + float2(0.37, 0.19)).rgb,
                    0.42) * _SandColor.rgb;
                float3 sandNormTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_SandNormal, sampler_SandNormal, uvNear), _BumpScale * 0.75);
                float3 sandNormWS = SafeNormalize(float3(nWS.x + sandNormTS.x, nWS.y * sandNormTS.z, nWS.z + sandNormTS.y), nWS);

                // 2) Stratified Sandstone Rock layer (triplanar for cliffs/mesas).
                float3 rockSampleX = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, pSample.zy * float2(1.0, 1.5)).rgb;
                float3 rockSampleY = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, pSample.xz).rgb;
                float3 rockSampleZ = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, pSample.xy * float2(1.0, 1.5)).rgb;
                float strata = 0.78 + 0.22 * sin(pWS.y * 1.45 + turb.r * 5.0);
                float3 rockCol = (rockSampleX * tw.x + rockSampleY * tw.y + rockSampleZ * tw.z) * _RockColor.rgb * strata;
                float3 rockNormWS = SampleTriplanarNormal(TEXTURE2D_ARGS(_RockNormal, sampler_RockNormal), pSample, tw, nWS, _BumpScale * 1.15);

                // 3) Desert Moss / Dry Lichen layer (turbulence-splatted into rock bases & crevices).
                float3 mossCol = SAMPLE_TEXTURE2D(_MossMap, sampler_MossMap, uvNear * 1.5).rgb * _MossColor.rgb;
                float3 mossNormTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_MossNormal, sampler_MossNormal, uvNear * 1.5), _BumpScale);
                float3 mossNormWS = SafeNormalize(float3(nWS.x + mossNormTS.x, nWS.y * mossNormTS.z, nWS.z + mossNormTS.y), nWS);

                // 4) Wet Mud / Gravel Shoulder layer.
                float3 mudCol = SAMPLE_TEXTURE2D(_MudMap, sampler_MudMap, uvNear * 1.25).rgb * _MudColor.rgb;
                float3 mudNormTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_MudNormal, sampler_MudNormal, uvNear * 1.25), _BumpScale);
                float3 mudNormWS = SafeNormalize(float3(nWS.x + mudNormTS.x, nWS.y * mudNormTS.z, nWS.z + mudNormTS.y), nWS);

                // Texture splatting weights: slope + height + noise + road/mud proximity.
                float useMask = step(0.5, _UseVertexRoadMask);
                float rockWeight = 1.0 - smoothstep(_SlopeThreshold - _SlopeSoftness, _SlopeThreshold + _SlopeSoftness, nWS.y + (turb.g - 0.5) * 0.14);
                float relY = lerp(pWS.y, input.color.a * 25.0, useMask);
                float highRock = smoothstep(5.5, 16.0, relY + (turb.r - 0.5) * 5.0);
                rockWeight = saturate(max(rockWeight, highRock * 0.72));

                float mossWeight = smoothstep(0.46, 0.74, turb.b * 0.7 + turbFine.r * 0.45) * (1.0 - rockWeight * 0.55);
                // Boost moss near lower cliff transition and shaded hollows.
                mossWeight = saturate(mossWeight + (1.0 - input.color.g) * 0.45);

                // Road shoulder gravel/dirt blend (legacy straight-X mask or curved-chunk vertex B mask).
                float legacyShoulder = 1.0 - smoothstep(6.2, 13.5, abs(input.positionOS.x) + (turbFine.g - 0.5) * 2.2);
                float vertexShoulder = saturate(input.color.b + (turbFine.g - 0.5) * 0.28 * input.color.b);
                float roadShoulder = lerp(legacyShoulder, vertexShoulder, useMask);
                // Mud bank halo around right shoulder mud pit (uses vertex color R baked for mud zone!).
                float mudWeight = saturate(max(roadShoulder * 0.35, input.color.r));

                float3 albedo = lerp(sandCol, mossCol, mossWeight * 0.68);
                float3 finalNormWS = lerp(sandNormWS, mossNormWS, mossWeight * 0.65);
                float smoothness = lerp(0.08, 0.14, mossWeight);

                albedo = lerp(albedo, rockCol, rockWeight);
                finalNormWS = lerp(finalNormWS, rockNormWS, rockWeight);
                smoothness = lerp(smoothness, 0.16, rockWeight);

                albedo = lerp(albedo, mudCol, mudWeight);
                finalNormWS = lerp(finalNormWS, mudNormWS, mudWeight);
                smoothness = lerp(smoothness, 0.38, mudWeight * input.color.r);

                // Macro dune/desert variation so distant hills read organically.
                albedo *= lerp(0.86, 1.12, turb.r);
                float ao = lerp(0.55, 1.0, input.color.g);
                finalNormWS = SafeNormalize(finalNormWS, nWS);

                InputData inputData = (InputData)0;
                inputData.positionWS = pWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = finalNormWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(pWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(pWS);
                inputData.fogCoord = InitializeInputDataFog(float4(pWS, 1.0), input.fogFactor);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, finalNormWS);
                inputData.bakedGI += _GroundBounceColor.rgb * (_GroundBounceStrength * saturate(1.0 - finalNormWS.y) * ao);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0;
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = ao;
                surfaceData.alpha = 1.0;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.rgb = (any(isnan(col.rgb)) || any(isinf(col.rgb))) ? half3(0, 0, 0) : clamp(col.rgb, 0.0, 6.0);
                col.rgb = MixFog(col.rgb, inputData.fogCoord);
                return col;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SVert
            #pragma fragment SFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings SVert(Attributes i)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 l = normalize(_LightPosition - posWS);
                #else
                    float3 l = _LightDirection;
                #endif
                float4 pCS = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, l));
                #if UNITY_REVERSED_Z
                    pCS.z = min(pCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    pCS.z = max(pCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = pCS;
                return o;
            }
            half4 SFrag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DVert
            #pragma fragment DFrag
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings DVert(Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half4 DFrag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings DNVert(Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 DNFrag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5)), 0.0);
                #else
                    return half4(n, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
