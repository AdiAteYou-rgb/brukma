Shader "RoadTrip/URP_WeatheredPBR"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.8, 0.8, 0.8, 1)
        _BaseMap ("Albedo Map", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2.5)) = 1.0
        _RoughnessMap ("Detail Mask (R=Rough, G=Metal, B=AO)", 2D) = "gray" {}
        _TurbulenceMap ("Turbulence Noise (RGBA)", 2D) = "gray" {}

        _Metallic ("Metallic", Range(0, 1)) = 0.0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        _RoughnessVariation ("Roughness Variation", Range(0, 1)) = 0.25

        [Toggle] _UseTriplanar ("Use Triplanar Mapping", Float) = 1.0
        [Toggle] _TriplanarWorldSpace ("Triplanar World Space", Float) = 0.0
        _TriplanarScale ("Triplanar Scale (pow2 for Origin Snap)", Float) = 1.0
        _TriplanarSharpness ("Triplanar Blend Sharpness", Range(1, 16)) = 4.0

        _EdgeWearColor ("Edge Wear Color", Color) = (0.54, 0.35, 0.23, 1)
        _EdgeWearStrength ("Edge Wear Strength", Range(0, 1)) = 0.35
        _EdgeWearThreshold ("Edge Wear Threshold", Range(0.05, 0.95)) = 0.38
        _EdgeWearMetallic ("Edge Wear Metallic", Range(0, 1)) = 0.15
        _EdgeWearSmoothness ("Edge Wear Smoothness", Range(0, 1)) = 0.25

        _GrimeColor ("Crevice Grime Color", Color) = (0.14, 0.11, 0.09, 1)
        _GrimeStrength ("Crevice AO / Grime Strength", Range(0, 1)) = 0.65

        _DirtColor ("Desert Dust Color", Color) = (0.72, 0.58, 0.40, 1)
        _DirtStrength ("Dust Accumulation Strength", Range(0, 1)) = 0.30
        _DirtWorldHeight ("World Dust Height", Float) = 1.15

        _GroundBounceColor ("Ground Bounce GI Color", Color) = (0.55, 0.43, 0.30, 1)
        _GroundBounceStrength ("Ground Bounce GI Strength", Range(0, 1)) = 0.28

        _SubsurfaceColor ("Subsurface Color", Color) = (0.95, 0.42, 0.28, 1)
        _SubsurfaceStrength ("Subsurface Strength", Range(0, 1.5)) = 0.0

        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionStrength ("Emission Strength", Range(0, 10)) = 0.0

        _ClearCoatMask ("Clear Coat", Range(0, 1)) = 0.0
        _ClearCoatSmoothness ("Clear Coat Smoothness", Range(0, 1)) = 0.85

        _TreeWindBend ("Tree Wind Bend", Range(0, 1)) = 0.0
        _TreeWindHeight ("Tree Wind Reference Height", Float) = 5.5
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
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float _BumpScale;
            float _Metallic;
            float _Smoothness;
            float _RoughnessVariation;
            float _UseTriplanar;
            float _TriplanarWorldSpace;
            float _TriplanarScale;
            float _TriplanarSharpness;
            float4 _EdgeWearColor;
            float _EdgeWearStrength;
            float _EdgeWearThreshold;
            float _EdgeWearMetallic;
            float _EdgeWearSmoothness;
            float4 _GrimeColor;
            float _GrimeStrength;
            float4 _DirtColor;
            float _DirtStrength;
            float _DirtWorldHeight;
            float4 _GroundBounceColor;
            float _GroundBounceStrength;
            float4 _SubsurfaceColor;
            float _SubsurfaceStrength;
            float4 _EmissionColor;
            float _EmissionStrength;
            float _ClearCoatMask;
            float _ClearCoatSmoothness;
            float _TreeWindBend;
            float _TreeWindHeight;
        CBUFFER_END

        #include "RoadTripWind.hlsl"

        TEXTURE2D(_BaseMap);        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);        SAMPLER(sampler_BumpMap);
        TEXTURE2D(_RoughnessMap);   SAMPLER(sampler_RoughnessMap);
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
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float3 normalOS   : TEXCOORD3;
                float4 tangentWS  : TEXCOORD4;
                float2 uv         : TEXCOORD5;
                float4 color      : COLOR;
                half   fogFactor  : TEXCOORD6;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 7);
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 displacedOS = RoadTripApplyTreeBend(input.positionOS.xyz, _TreeWindBend, _TreeWindHeight);
                VertexPositionInputs posInputs = GetVertexPositionInputs(displacedOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                // Keep object-space triplanar coordinates un-displaced so bark texture never swims during wind bend!
                output.positionOS = input.positionOS.xyz;
                output.normalWS = normInputs.normalWS;
                output.normalOS = input.normalOS;
                output.tangentWS = float4(normInputs.tangentWS, input.tangentOS.w);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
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

            float3 ComputeTriplanarWeights(float3 n, float sharpness)
            {
                float3 w = pow(abs(n) + 1e-5, sharpness);
                return w / max(w.x + w.y + w.z, 1e-5);
            }

            float3 BlendWhiteoutNormal(float3 nBase, float3 nSample)
            {
                return SafeNormalize(float3(nBase.xy + nSample.xy, nBase.z * nSample.z), float3(0, 0, 1));
            }

            float4 SampleTriplanarColor(TEXTURE2D_PARAM(tex, samp), float3 p, float3 w)
            {
                float4 cx = SAMPLE_TEXTURE2D(tex, samp, p.zy);
                float4 cy = SAMPLE_TEXTURE2D(tex, samp, p.xz);
                float4 cz = SAMPLE_TEXTURE2D(tex, samp, p.xy);
                return cx * w.x + cy * w.y + cz * w.z;
            }

            float3 SampleTriplanarNormalWS(TEXTURE2D_PARAM(normTex, samp), float3 p, float3 w, float3 nRef, float scale, float isWorld)
            {
                float3 nx = UnpackNormalScale(SAMPLE_TEXTURE2D(normTex, samp, p.zy), scale);
                float3 ny = UnpackNormalScale(SAMPLE_TEXTURE2D(normTex, samp, p.xz), scale);
                float3 nz = UnpackNormalScale(SAMPLE_TEXTURE2D(normTex, samp, p.xy), scale);

                // Sign-safe whiteout triplanar normal blend
                float3 ax = float3(nRef.x * nx.z, nx.y + nRef.y, nx.x + nRef.z);
                float3 ay = float3(ny.x + nRef.x, nRef.y * ny.z, ny.y + nRef.z);
                float3 az = float3(nz.x + nRef.x, nz.y + nRef.y, nRef.z * nz.z);

                float3 blended = SafeNormalize(ax * w.x + ay * w.y + az * w.z, nRef);
                if (isWorld < 0.5)
                {
                    blended = SafeNormalize(TransformObjectToWorldNormal(blended), float3(0, 1, 0));
                }
                return blended;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 normalWSBase = SafeNormalize(input.normalWS, float3(0, 1, 0));
                float3 normalOSBase = SafeNormalize(input.normalOS, float3(0, 1, 0));

                // Vertex color defaults: Unity assigns (1,1,1,1) when mesh has no vertex colors.
                // Our MeshDetailBaker encodes R=EdgeWear, G=CreviceAO, B=GroundDust, A=1.
                float edgeCurvature = input.color.r;
                float vertexAO = lerp(1.0, saturate(input.color.g), _GrimeStrength);
                float bottomMask = saturate(input.color.b);
                // Detect unbaked white (1,1,1) so unbaked primitives don't get covered in solid edge wear!
                float isUnbaked = step(0.995, input.color.r * input.color.g * input.color.b);
                edgeCurvature = lerp(edgeCurvature, 0.0, isUnbaked);
                bottomMask = lerp(bottomMask, 0.25, isUnbaked);

                float4 albedoSample;
                float4 detailSample;
                float4 turbSample;
                float3 normalWS;

                if (_UseTriplanar > 0.5)
                {
                    float isWorld = _TriplanarWorldSpace;
                    float3 p = (isWorld > 0.5 ? input.positionWS : input.positionOS) * _TriplanarScale;
                    float3 nRef = isWorld > 0.5 ? normalWSBase : normalOSBase;
                    float3 tw = ComputeTriplanarWeights(nRef, _TriplanarSharpness);

                    albedoSample = SampleTriplanarColor(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), p, tw);
                    detailSample = SampleTriplanarColor(TEXTURE2D_ARGS(_RoughnessMap, sampler_RoughnessMap), p, tw);
                    turbSample = SampleTriplanarColor(TEXTURE2D_ARGS(_TurbulenceMap, sampler_TurbulenceMap), p * 0.5, tw);
                    normalWS = SampleTriplanarNormalWS(TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), p, tw, nRef, _BumpScale, isWorld);
                }
                else
                {
                    albedoSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                    detailSample = SAMPLE_TEXTURE2D(_RoughnessMap, sampler_RoughnessMap, input.uv);
                    turbSample = SAMPLE_TEXTURE2D(_TurbulenceMap, sampler_TurbulenceMap, input.uv * 0.5);
                    float3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                    float sgn = input.tangentWS.w;
                    float3 tangentWS = SafeNormalize(input.tangentWS.xyz, float3(1, 0, 0));
                    float3 bitangent = sgn * cross(normalWSBase, tangentWS);
                    half3x3 tbn = half3x3(tangentWS, bitangent, normalWSBase);
                    normalWS = SafeNormalize(TransformTangentToWorld(normalTS, tbn), normalWSBase);
                }

                // Macro color modulation via turbulence so flat surfaces never look uniform.
                float macroBreakup = lerp(0.88, 1.12, turbSample.r);
                float3 baseAlbedo = albedoSample.rgb * _BaseColor.rgb * macroBreakup;

                float roughnessTex = detailSample.r;
                float metalTex = detailSample.g;
                float texAO = lerp(1.0, detailSample.b, 0.45);

                float smoothness = clamp(_Smoothness + (0.5 - roughnessTex) * _RoughnessVariation, 0.04, 0.90);
                float metallic = saturate(_Metallic * lerp(0.85, 1.15, metalTex));

                // 1) Crevice AO & dark grime accumulation.
                float grimeMask = saturate((1.0 - vertexAO) * (0.65 + 0.55 * turbSample.g));
                baseAlbedo = lerp(baseAlbedo, _GrimeColor.rgb, grimeMask * _GrimeStrength * 0.72);
                smoothness = lerp(smoothness, min(smoothness, 0.18), grimeMask * _GrimeStrength);

                // 2) Edge Wear (convex ridges modulated by turbulence noise).
                float edgeNoise = edgeCurvature * lerp(0.55, 1.45, turbSample.r);
                float edgeMask = smoothstep(_EdgeWearThreshold, _EdgeWearThreshold + 0.25, edgeNoise) * _EdgeWearStrength;
                baseAlbedo = lerp(baseAlbedo, _EdgeWearColor.rgb, edgeMask);
                metallic = lerp(metallic, _EdgeWearMetallic, edgeMask);
                smoothness = lerp(smoothness, _EdgeWearSmoothness, edgeMask);

                // 3) Ground dust accumulation (bottom gradient + upward-ish surfaces).
                float worldHeightFade = 1.0 - saturate(input.positionWS.y / max(_DirtWorldHeight, 0.1));
                float upDust = saturate(normalWS.y * 0.5 + 0.5);
                float dustMask = saturate((bottomMask * 0.65 + worldHeightFade * 0.55) * lerp(0.45, 1.0, upDust) * lerp(0.4, 1.3, turbSample.b));
                dustMask *= _DirtStrength;
                baseAlbedo = lerp(baseAlbedo, _DirtColor.rgb, dustMask);
                metallic *= (1.0 - dustMask * 0.85);
                smoothness = lerp(smoothness, 0.12, dustMask);

                float finalAO = saturate(vertexAO * texAO);

                // Build URP InputData & SurfaceData (Forward+ compliant).
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);

                // Warm desert ground-bounce GI approximation on lower-facing normals.
                float bounceWeight = saturate(-normalWS.y * 0.5 + 0.42);
                inputData.bakedGI += _GroundBounceColor.rgb * (bounceWeight * _GroundBounceStrength * finalAO);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = baseAlbedo;
                surfaceData.metallic = metallic;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.emission = _EmissionColor.rgb * _EmissionStrength;
                surfaceData.occlusion = finalAO;
                surfaceData.alpha = 1.0;
                surfaceData.clearCoatMask = _ClearCoatMask * (1.0 - edgeMask) * (1.0 - dustMask * 0.7);
                surfaceData.clearCoatSmoothness = clamp(_ClearCoatSmoothness, 0.04, 0.88);

                half4 col = UniversalFragmentPBR(inputData, surfaceData);

                // Optional subsurface wrap lighting (hands, taillight lenses).
                if (_SubsurfaceStrength > 0.001)
                {
                    Light mainLight = GetMainLight(inputData.shadowCoord);
                    float3 backDir = SafeNormalize(mainLight.direction + normalWS * 0.45, mainLight.direction);
                    float backLit = pow(saturate(dot(inputData.viewDirectionWS, -backDir)), 3.0);
                    float wrap = saturate((0.45 - dot(normalWS, mainLight.direction)) * 0.8);
                    col.rgb += _SubsurfaceColor.rgb * mainLight.color * (backLit * 0.8 + wrap * 0.25) * _SubsurfaceStrength;
                }

                // Guard against NaN/Inf/firefly spikes exploding HDR Bloom.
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
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 displacedOS = RoadTripApplyTreeBend(input.positionOS.xyz, _TreeWindBend, _TreeWindHeight);
                float3 posWS = TransformObjectToWorld(displacedOS);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif

                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDir));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = posCS;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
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
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 displacedOS = RoadTripApplyTreeBend(input.positionOS.xyz, _TreeWindBend, _TreeWindHeight);
                output.positionCS = TransformObjectToHClip(displacedOS);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                return 0;
            }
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
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings DNVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 displacedOS = RoadTripApplyTreeBend(input.positionOS.xyz, _TreeWindBend, _TreeWindHeight);
                output.positionCS = TransformObjectToHClip(displacedOS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DNFrag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n);
                    float2 remapped = saturate(oct * 0.5 + 0.5);
                    return half4(PackFloat2To888(remapped), 0.0);
                #else
                    return half4(n, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
