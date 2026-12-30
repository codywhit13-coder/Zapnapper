// The light every solid thing shares: moon with shadows, the bolt, the sky, and its reflection.
#ifndef STORM_LIT_INCLUDED
#define STORM_LIT_INCLUDED
#include "Storm.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
    half rim = 1 - saturate(dot(n, v));
    half3 soft = lerp(unity_FogColor.rgb * 0.55, unity_FogColor.rgb * 1.6, n.y * 0.5 + 0.5);
    return c + EnvironmentBRDF(surface, soft, StormSky(reflect(-v, n)) * 1.6, rim * rim * rim * rim) * open;
}
#endif
