Shader "RoadTrip/ProceduralDesertSky"
{
    Properties
    {
        _ZenithColor ("Zenith Sky Color", Color) = (0.31, 0.49, 0.72, 1)
        _HorizonColor ("Horizon Haze Color", Color) = (0.85, 0.76, 0.60, 1)
        _GroundColor ("Ground Bounce Hemisphere", Color) = (0.45, 0.36, 0.25, 1)
        _SunColor ("Sun Core Color", Color) = (1.0, 0.93, 0.78, 1)
        _SunHaloColor ("Sun Mie Halo Color", Color) = (1.0, 0.78, 0.48, 1)
        _SunDirection ("Direction Toward Sun", Vector) = (0.54, 0.47, 0.69, 0)
        _SunSize ("Sun Disc Angular Radius", Range(0.005, 0.08)) = 0.022
        _CloudMap ("Cirrus Turbulence Map", 2D) = "gray" {}
        _CloudColor ("Cloud Color", Color) = (0.98, 0.92, 0.82, 1)
        _CloudOpacity ("Cloud Opacity", Range(0, 0.6)) = 0.28
        _CloudSpeed ("Cloud Drift Speed", Range(0, 0.02)) = 0.0025
        _Exposure ("Sky Exposure", Range(0.2, 2.5)) = 1.08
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
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _HorizonColor;
                float4 _GroundColor;
                float4 _SunColor;
                float4 _SunHaloColor;
                float4 _SunDirection;
                float _SunSize;
                float4 _CloudColor;
                float _CloudOpacity;
                float _CloudSpeed;
                float _Exposure;
            CBUFFER_END

            TEXTURE2D(_CloudMap); SAMPLER(sampler_CloudMap);

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dirWS : TEXCOORD0; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.dirWS = i.positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dirWS);
                float3 sunDir = normalize(_SunDirection.xyz);
                float y = d.y;

                // Rayleigh zenith-to-horizon gradient + dusty golden haze band.
                float skyT = pow(saturate(y), 0.52);
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, skyT);

                // Ground hemisphere below horizon.
                float groundT = smoothstep(0.0, -0.18, y);
                sky = lerp(sky, _GroundColor.rgb, groundT);

                // Warm horizon atmospheric glow near sun azimuth.
                float sunDot = saturate(dot(d, sunDir));
                float horizonGlow = exp(-abs(y) * 5.2) * pow(sunDot, 2.5);
                sky += _SunHaloColor.rgb * horizonGlow * 0.42;

                // Wispy high-altitude cirrus clouds above horizon.
                if (y > 0.02)
                {
                    float2 cloudUV = d.xz / (y + 0.16) * 0.22 + float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.35);
                    float c0 = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, cloudUV).r;
                    float c1 = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, cloudUV * 2.1 - float2(0.15, _Time.y * _CloudSpeed * 0.5)).g;
                    float cloudMask = smoothstep(0.46, 0.80, c0 * 0.65 + c1 * 0.45);
                    cloudMask *= smoothstep(0.02, 0.22, y) * _CloudOpacity;
                    float3 cCol = lerp(_CloudColor.rgb, _SunHaloColor.rgb * 1.15, pow(sunDot, 4.0) * 0.6);
                    sky = lerp(sky, cCol, cloudMask);
                }

                // Mie scattering halo + crisp HDR solar disc.
                float halo = pow(sunDot, 24.0) * 0.55 + pow(sunDot, 260.0) * 1.4;
                float disc = smoothstep(cos(_SunSize * 1.35), cos(_SunSize * 0.65), dot(d, sunDir)) * smoothstep(-0.02, 0.02, y);
                sky += _SunHaloColor.rgb * halo + _SunColor.rgb * disc * 3.8;

                return half4(sky * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
