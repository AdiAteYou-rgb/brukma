Shader "RoadTrip/URP_VolumetricShaft"
{
    Properties
    {
        _ShaftColor ("Sunbeam Color", Color) = (1.0, 0.89, 0.68, 1.0)
        _Intensity ("Intensity", Range(0, 1.0)) = 0.10
        _TurbulenceMap ("Turbulence Dust Map", 2D) = "gray" {}
        _ScrollSpeed ("Dust Drift Speed", Range(0, 0.3)) = 0.035
        _EdgeFade ("Fresnel Edge Softness", Range(0.5, 6.0)) = 2.2
        _SoftDepthFade ("Depth Intersection Fade", Range(0.1, 6.0)) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+50"
            "IgnoreProjector" = "True"
        }
        LOD 100

        Pass
        {
            Name "VolumetricBeam"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShaftColor;
                float _Intensity;
                float _ScrollSpeed;
                float _EdgeFade;
                float _SoftDepthFade;
            CBUFFER_END

            TEXTURE2D(_TurbulenceMap); SAMPLER(sampler_TurbulenceMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float4 screenPos  : TEXCOORD3;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                o.screenPos = ComputeScreenPos(posInputs.positionCS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 vWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 nWS = normalize(i.normalWS);

                // Hide hard edges by fading smoothly toward grazing angles.
                float edge = pow(abs(dot(nWS, vWS)), _EdgeFade);
                // Fade softly at both ends of the shaft cone.
                float lengthFade = smoothstep(0.0, 0.22, i.uv.y) * smoothstep(1.0, 0.25, i.uv.y);

                // Soft scene depth intersection so beams never cut harshly through cars or walls.
                float2 sUV = i.screenPos.xy / max(i.screenPos.w, 1e-4);
                float rawDepth = SampleSceneDepth(sUV);
                float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                float fragEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float depthFade = saturate((sceneEye - fragEye) / max(_SoftDepthFade, 0.05));

                // Fade out very close to camera so walking through a shaft doesn't blind player.
                float camFade = smoothstep(0.6, 3.0, fragEye);

                // Scrolling turbulence dust streaks.
                float2 tUV = float2(i.uv.x * 2.0, i.uv.y * 0.8 - _Time.y * _ScrollSpeed);
                float n0 = SAMPLE_TEXTURE2D(_TurbulenceMap, sampler_TurbulenceMap, tUV).r;
                float n1 = SAMPLE_TEXTURE2D(_TurbulenceMap, sampler_TurbulenceMap, tUV * 1.7 + float2(0.3, _Time.y * _ScrollSpeed * 0.6)).g;
                float dust = lerp(0.55, 1.35, n0 * 0.6 + n1 * 0.4);

                float strength = edge * lengthFade * depthFade * camFade * dust * _Intensity;
                return half4(_ShaftColor.rgb * strength, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
