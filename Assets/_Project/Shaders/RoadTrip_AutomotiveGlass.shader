Shader "RoadTrip/URP_AutomotiveGlass"
{
    Properties
    {
        _TintColor ("Glass Tint", Color) = (0.58, 0.72, 0.78, 0.16)
        _EdgeDustColor ("Edge Dust Tint", Color) = (0.68, 0.56, 0.41, 1)
        _ReflectColor ("Reflection Tint", Color) = (0.90, 0.94, 0.98, 1)
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 3.2
        _ReflectStrength ("Reflection Strength", Range(0, 1.5)) = 0.85
        _Roughness ("Surface Roughness", Range(0, 0.4)) = 0.04
        _DustAmount ("Dust Amount", Range(0, 0.5)) = 0.16
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+10"
        }
        LOD 200

        Pass
        {
            Name "GlassForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TintColor;
                float4 _EdgeDustColor;
                float4 _ReflectColor;
                float _FresnelPower;
                float _ReflectStrength;
                float _Roughness;
                float _DustAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : COLOR;
                half   fogFactor  : TEXCOORD2;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color;
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i, half facing : VFACE) : SV_Target
            {
                float3 nWS = normalize(i.normalWS) * (facing >= 0.0 ? 1.0 : -1.0);
                float3 vWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float fresnel = pow(1.0 - saturate(dot(nWS, vWS)), _FresnelPower);

                float3 reflDir = reflect(-vWS, nWS);
                half3 envCol = GlossyEnvironmentReflection(reflDir, _Roughness, 1.0) * _ReflectColor.rgb;

                Light mainLight = GetMainLight();
                float3 h = normalize(mainLight.direction + vWS);
                float spec = pow(saturate(dot(nWS, h)), 256.0) * 2.2;

                float edgeMask = step(i.color.r, 0.99) * saturate(1.0 - i.color.g);
                float dust = saturate(edgeMask * 0.65 + (1.0 - i.color.b) * 0.2) * _DustAmount;

                float3 col = lerp(_TintColor.rgb, envCol, saturate(fresnel * _ReflectStrength + 0.14));
                col = lerp(col, _EdgeDustColor.rgb, dust);
                col += mainLight.color * spec;

                float alpha = saturate(_TintColor.a + fresnel * 0.56 + dust * 0.5 + spec * 0.45);
                col = MixFog(col, InitializeInputDataFog(float4(i.positionWS, 1.0), i.fogFactor));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
