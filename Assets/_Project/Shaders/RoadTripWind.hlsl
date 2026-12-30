#ifndef ROADTRIP_WIND_INCLUDED
#define ROADTRIP_WIND_INCLUDED

// Global desert wind uniforms updated every frame by DesertWindController.
// Kept outside UnityPerMaterial CBUFFER so SRP Batcher stays 100% happy.
float4 _RoadTripWindDir;    // xy = normalized world XZ wind direction, z = base bend, w = current gust 0..1
float4 _RoadTripWindParams; // x = windTime, y = globalStrength, z = gustWaveFreq, w = flutterScale

float3 RoadTripApplyTreeBend(float3 posOS, float bendStrength, float refHeight)
{
    if (bendStrength <= 0.0001)
    {
        return posOS;
    }

    float gStr = (_RoadTripWindParams.y > 0.0001) ? _RoadTripWindParams.y : 0.45;
    float wTime = (_RoadTripWindParams.y > 0.0001) ? _RoadTripWindParams.x : _Time.y * 1.1;
    float2 wDir = (_RoadTripWindParams.y > 0.0001) ? _RoadTripWindDir.xy : float2(0.86, 0.51);
    float gust = (_RoadTripWindParams.y > 0.0001) ? _RoadTripWindDir.w : 0.35;
    float waveFreq = (_RoadTripWindParams.y > 0.0001) ? _RoadTripWindParams.z : 0.055;

    // Anchor sway smoothly at object root (y <= 0 stays completely fixed in the ground).
    float3 rootWS = unity_ObjectToWorld._m03_m13_m23;
    float hNorm = saturate(posOS.y / max(refHeight, 0.5));
    float heightWeight = hNorm * hNorm;

    float phase = dot(rootWS.xz, wDir) * waveFreq + rootWS.x * 0.029 - rootWS.z * 0.021;
    float gustWave = 0.5 + 0.5 * sin(wTime * 0.65 + phase);
    float primarySway = sin(wTime * 1.35 + phase * 1.7) * 0.62 + sin(wTime * 2.45 + phase * 3.1) * 0.24;
    float lean = (0.32 + gust * 0.65 + gustWave * 0.48 + primarySway * 0.55);

    float2 perp = float2(-wDir.y, wDir.x);
    float crossSway = cos(wTime * 1.05 + phase * 2.3) * 0.24;

    float dispMag = bendStrength * gStr * 0.68 * heightWeight;
    float2 dispWS = (wDir * lean + perp * crossSway) * dispMag;

    // Rotate horizontal world displacement into object space so rotated trees bend in the SAME wind direction.
    float3 dispOS = mul((float3x3)unity_WorldToObject, float3(dispWS.x, 0.0, dispWS.y));
    float3 result = posOS + dispOS;
    // Slight arc-length drop so bending trunks curve naturally instead of stretching taller.
    result.y -= min(dot(dispWS, dispWS) * 0.16, 0.35 * heightWeight);
    return result;
}

float3 RoadTripApplyGrassSway(float3 posOS, float3 posWS, float tipWeight, float waveStrength, float flutterStrength)
{
    if (tipWeight <= 0.0001)
    {
        return posOS;
    }

    float gStr = (_RoadTripWindParams.y > 0.0001) ? _RoadTripWindParams.y : 0.45;
    float wTime = (_RoadTripWindParams.y > 0.0001) ? _RoadTripWindParams.x : _Time.y * 1.25;
    float2 wDir = (_RoadTripWindParams.y > 0.0001) ? _RoadTripWindDir.xy : float2(0.86, 0.51);
    float gust = (_RoadTripWindParams.y > 0.0001) ? _RoadTripWindDir.w : 0.35;
    float flutterScale = (_RoadTripWindParams.y > 0.0001) ? _RoadTripWindParams.w : 1.0;

    float w = tipWeight * tipWeight;
    float wavePhase = dot(posWS.xz, wDir) * 0.18 - wTime * 2.15;
    float gustRipple = 0.5 + 0.5 * sin(wavePhase + sin(posWS.x * 0.07 + posWS.z * 0.06) * 1.4);

    float finePhase = posWS.x * 0.55 + posWS.z * 0.43 + posWS.y * 0.5;
    float flutterX = sin(wTime * 2.6 + finePhase) * 0.65 + sin(wTime * 4.2 + finePhase * 1.8) * 0.35;
    float flutterZ = cos(wTime * 2.1 + finePhase * 1.35) * 0.6;

    float2 windPush = wDir * (0.35 + gust * 0.7 + gustRipple * 0.85) * waveStrength * gStr * 0.24;
    float2 flutter = float2(flutterX, flutterZ) * flutterStrength * flutterScale * (0.55 + gStr * 0.75);
    float2 totalWS = (windPush + flutter) * w;

    float3 dispOS = mul((float3x3)unity_WorldToObject, float3(totalWS.x, 0.0, totalWS.y));
    float3 result = posOS + dispOS;
    result.y -= min(dot(totalWS, totalWS) * 0.32, 0.12 * w);
    return result;
}

#endif
