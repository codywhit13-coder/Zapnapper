// The light every solid thing shares: moon with shadows, the bolt, the sky, and its reflection.
#ifndef STORM_LIT_INCLUDED
#define STORM_LIT_INCLUDED
#include "Storm.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// The street lamps nearest the thief, eight at most, side by side so that four cost about as much as one.
float4 _LampX[2], _LampY[2], _LampZ[2], _LampOn[2];

half3 StormLamps(half3 paint, half3 n, float3 at)
{
    half lit = 0;
    for (int k = 0; k < 2; k++)
    {
        float4 x = _LampX[k] - at.x, y = _LampY[k] - at.y, z = _LampZ[k] - at.z;
        float4 far = x * x + y * y + z * z + 0.05;
        half4 facing = saturate((x * n.x + y * n.y + z * n.z) * rsqrt(far) * 0.8 + 0.2);
        half4 near = saturate(1 - far * 0.022);         // nothing left at 6.7 m
        lit += dot(facing * near * near / (1 + far * 0.25), _LampOn[k]);
    }
    return paint * half3(1.0, 0.40, 0.10) * lit;
}

// Light that shines through thin cloth, in the cloth's own colour, seen from its dark side.
half3 StormThrough(half3 paint, half3 n, float3 world, bool hazard)
{
    Light moon = GetMainLight();
    half3 c = moon.color * saturate(0.25 - dot(n, moon.direction));
    #if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
    for (uint k = 0u; k < count; k++)
    {
        Light bolt = GetAdditionalLight(k, world);
        c += bolt.color * (min(bolt.distanceAttenuation, 0.55) * saturate(-dot(n, bolt.direction)));
    }
    #endif
    // Never so bright that a hazard loses its colour or its marks.
    return paint * (hazard ? c / (1.6 + 2.2 * c) : c / (0.8 + 0.45 * c));
}

half3 StormLight(half3 albedo, half smooth, half open, half3 n, half3 v, float3 world)
{
    half alpha = 1;
    BRDFData surface;
    InitializeBRDFData(albedo, 0.0h, half3(0, 0, 0), saturate(smooth), alpha, surface);
    half3 c = LightingPhysicallyBased(surface, GetMainLight(TransformWorldToShadowCoord(world), world, half4(1, 1, 1, 1)), n, v);
    #if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
    for (uint k = 0u; k < count; k++)
    {
        Light bolt = GetAdditionalLight(k, world);
        bolt.distanceAttenuation = min(bolt.distanceAttenuation, 0.55);     // the hand and face beside it must not burn out
        c += LightingPhysicallyBased(surface, bolt, n, v);
    }
    #endif
    // Far away a wet edge is smaller than a dot on the screen, and must not flare up like a lamp.
    c = min(c, lerp(8.0, 0.9, saturate((distance(world, _StormEye.xyz) - 12) * 0.05)));
    half rim = 1 - saturate(dot(n, v));
    half3 soft = lerp(unity_FogColor.rgb * 0.55, unity_FogColor.rgb * 1.6, n.y * 0.5 + 0.5);
    return c + EnvironmentBRDF(surface, soft, StormSky(reflect(-v, n)) * 1.6, rim * rim * rim * rim) * open;
}
#endif
