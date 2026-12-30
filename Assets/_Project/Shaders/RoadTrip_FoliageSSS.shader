Shader "RoadTrip/URP_FoliageSSS"
{
    Properties
    {
        _BaseColor ("Tint Color", Color) = (0.72, 0.78, 0.56, 1)
        _BaseMap ("Alpha-Masked Leaf Texture", 2D) = "white" {}
        _Cutoff ("Alpha Cutout Threshold", Range(0.05, 0.9)) = 0.42

        _SSSColor ("Subsurface Translucency Color", Color) = (0.78, 0.86, 0.34, 1)
        _SSSStrength ("Subsurface Strength", Range(0, 2.5)) = 0.95
        _SSSPower ("Subsurface Sharpness", Range(1, 10)) = 3.2
        _GroundBounceColor ("Ground Bounce GI", Color) = (0.56, 0.44, 0.30, 1)

        _WindSpeed ("Wind Speed", Range(0, 4)) = 1.15
        _WindStrength ("Wind Sway Amplitude", Range(0, 0.35)) = 0.065
        _TreeWindBend ("Synchronized Tree Trunk Bend", Range(0, 1)) = 0.0
        _TreeWindHeight ("Tree Wind Reference Height", Float) = 5.5
        _GrassWindWave ("Grass/Fern Wind Wave", Range(0, 2)) = 0.0
        _Smoothness ("Leaf Smoothness", Range(0, 1)) = 0.22
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
        }
        LOD 250

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Cutoff;
            float4 _SSSColor;
            float _SSSStrength;
            float _SSSPower;
            float4 _GroundBounceColor;
            float _WindSpeed;
            float _WindStrength;
            float _TreeWindBend;
            float _TreeWindHeight;
            float _GrassWindWave;
            float _Smoothness;
        CBUFFER_END

        #include "RoadTripWind.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        float3 ApplyWind(float3 posOS, float3 posWS, float weight)
        {
            // Synchronize canopy bend identically with bark trunks!
            float3 bentOS = RoadTripApplyTreeBend(posOS, _TreeWindBend, _TreeWindHeight);

            if (_GrassWindWave > 0.001)
            {
                return RoadTripApplyGrassSway(bentOS, posWS, weight, _GrassWindWave, _WindStrength);
            }

            float gStr = (_RoadTripWindParams.y > 0.0001) ? _RoadTripWindParams.y : 0.45;
            float t = (_RoadTripWindParams.y > 0.0001) ? (_RoadTripWindParams.x * _WindSpeed) : (_Time.y * _WindSpeed);
            float fScale = (_RoadTripWindParams.y > 0.0001) ? _RoadTripWindParams.w : 1.0;
            float phase = posWS.x * 0.45 + posWS.z * 0.37 + posWS.y * 0.6;
            float swayX = sin(t + phase) * 0.7 + sin(t * 2.1 + phase * 1.6) * 0.3;
            float swayZ = cos(t * 0.85 + phase * 1.3) * 0.6;
            float flutter = _WindStrength * fScale * (0.55 + gStr * 0.75) * weight;
            bentOS.x += swayX * flutter;
            bentOS.z += swayZ * flutter * 0.65;
            return bentOS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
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
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float4 color      : COLOR;
                half   fogFactor  : TEXCOORD3;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 4);
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);

                float3 roughWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 displacedOS = ApplyWind(input.positionOS.xyz, roughWS, input.color.a);
                VertexPositionInputs posInputs = GetVertexPositionInputs(displacedOS);

                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                OUTPUT_SH(o.normalWS, o.vertexSH);
                return o;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                clip(tex.a - _Cutoff);

                float3 nWS = normalize(input.normalWS) * (facing >= 0.0 ? 1.0 : -1.0);
                // Bias leaf normal gently upward for lush canopy shading.
                nWS = normalize(lerp(nWS, float3(0, 1, 0), 0.35));

                float ao = lerp(0.45, 1.0, input.color.g);
                float3 tintVar = lerp(float3(0.84, 0.80, 0.72), float3(1.10, 1.06, 0.96), input.color.r);
                float3 albedo = tex.rgb * _BaseColor.rgb * tintVar;

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // Wrap diffuse + direct specular.
                float wrapNdotL = saturate((dot(nWS, mainLight.direction) + 0.45) / 1.45);
                float3 direct = albedo * mainLight.color * wrapNdotL * lerp(0.45, 1.0, mainLight.shadowAttenuation);

                // Backlit Subsurface Scattering (sun shining through thin desert fronds).
                float3 backLightDir = normalize(mainLight.direction + nWS * 0.32);
                float sss = pow(saturate(dot(viewDir, -backLightDir)), _SSSPower);
                float sssMask = saturate(tex.a * input.color.a + 0.35);
                float3 translucency = _SSSColor.rgb * mainLight.color * (sss * _SSSStrength * sssMask * lerp(0.35, 1.0, mainLight.shadowAttenuation));

                // Ambient SH + warm sand ground bounce GI.
                float3 gi = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, nWS);
                gi += _GroundBounceColor.rgb * (0.28 * saturate(-nWS.y * 0.5 + 0.55));
                float3 ambient = albedo * gi * ao;

                float3 color = direct + translucency + ambient;
                float fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                color = MixFog(color, fogCoord);
                return half4(color, 1.0);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SVert
            #pragma fragment SFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings SVert(Attributes i)
            {
                Varyings o;
                float3 roughWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 dispOS = ApplyWind(i.positionOS.xyz, roughWS, i.color.a);
                float3 posWS = TransformObjectToWorld(dispOS);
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
                o.uv = i.uv;
                return o;
            }
            half4 SFrag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a;
                clip(a - _Cutoff);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DVert
            #pragma fragment DFrag
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings DVert(Attributes i)
            {
                Varyings o;
                float3 roughWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformObjectToHClip(ApplyWind(i.positionOS.xyz, roughWS, i.color.a));
                o.uv = i.uv;
                return o;
            }
            half4 DFrag(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; };
            Varyings DNVert(Attributes i)
            {
                Varyings o;
                float3 roughWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformObjectToHClip(ApplyWind(i.positionOS.xyz, roughWS, i.color.a));
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                return o;
            }
            half4 DNFrag(Varyings i, half facing : VFACE) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                float3 n = normalize(i.normalWS) * (facing >= 0.0 ? 1.0 : -1.0);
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
