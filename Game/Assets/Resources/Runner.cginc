// Shared by every shader of the game: the sky's colours, the haze and the light.
#ifndef RUNNER_INCLUDED
#define RUNNER_INCLUDED
#include "UnityCG.cginc"

fixed4 _RunnerZenith, _RunnerMid, _RunnerHorizon, _RunnerDeep;
float4 _RunnerHaze;     // x = haze starts, y = fully hazed (metres)
float4 _RunnerLight;    // direction towards the light; moves with the camera so the runner is always well lit

// The sky's colour in a direction. Far things fade to exactly this, so they never pop into view.
fixed3 SkyColor(float3 dir)
{
    fixed3 c = lerp(_RunnerHorizon.rgb, _RunnerMid.rgb, saturate(dir.y * 3.4));
    c = lerp(c, _RunnerZenith.rgb, saturate(dir.y * 1.7 - 0.3));
    return lerp(c, _RunnerDeep.rgb, saturate(-dir.y * 2.6));
}

float HazeAt(float3 world, float distance)
{
    float far = saturate((distance - _RunnerHaze.x) / (_RunnerHaze.y - _RunnerHaze.x));
    float low = saturate((-world.y - 2.5) / 16.0) * 0.8;      // islands sink into mist below
    return saturate(far + low * (1 - far));
}
#endif
