// The shadow pass every solid shader shares.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;

struct Corner { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };

float4 vert (Corner v) : SV_POSITION
{
    UNITY_SETUP_INSTANCE_ID(v);
    float3 world = Bend(TransformObjectToWorld(v.vertex.xyz));
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(v.normal), _LightDirection)));
}

half4 frag () : SV_Target { return 0; }
