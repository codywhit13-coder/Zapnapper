// Shared by every shader of the game: the curve of the world, the storm's sky and its fog.
#ifndef STORM_INCLUDED
#define STORM_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float4 _StormEye;       // where the camera is; also right while shadows are drawn
float4 _StormCurve;     // x = how strongly the world curves down (0 = flat), y = metres before it starts
half4 _StormZenith, _StormMid;
float4 _StormFlash;     // xyz = direction of far-off lightning, w = strength

TEXTURE2D(_StormNoise); // r = soft noise, gb = its slope
SAMPLER(sampler_StormNoise);

// Far things sink below the horizon. Only the picture bends; the rules never see it.
float3 Bend(float3 world)
{
    float far = max(0.0, distance(world.xz, _StormEye.xz) - _StormCurve.y);
    world.y -= _StormCurve.x * far * far;
    return world;
}

// How much is left to see: exponential squared fog, from Unity's Lighting settings.
half Clear(float distance)
{
    float f = unity_FogParams.x * distance;
    return saturate(exp2(-f * f));
}

// Islands also sink into mist below the path.
half ClearAt(float3 flat, float3 world)
{
    half low = saturate((-flat.y - 3.0) / 18.0) * 0.8;
    return Clear(distance(world, _StormEye.xyz)) * (1 - low);
}

// The sky in a direction. At the horizon it is exactly the fog, so far things never pop into view.
half3 StormSky(float3 dir)
{
    half3 c = lerp(unity_FogColor.rgb, _StormMid.rgb, smoothstep(0.0, 0.34, dir.y));
    c = lerp(c, _StormZenith.rgb, smoothstep(0.2, 0.75, dir.y));
    half near = saturate(dot(dir, _StormFlash.xyz) * 3 - 2);
    return c + half3(0.30, 0.42, 0.62) * (near * near * _StormFlash.w);
}

// Mesh colours are painted as they look on screen; light is worked out in linear.
half3 Paint(half3 c) { return c * (c * (c * 0.305306011h + 0.682171111h) + 0.012522878h); }
#endif
