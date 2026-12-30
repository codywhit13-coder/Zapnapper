// The storm: heavy cloud overhead, lightning far inside it, and fog where the land should be.
Shader "Runner/StormSky"
{
    Properties { _Cover ("Cloud cover", Range(0,1)) = 0.85 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Pass
        {
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Storm.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Cover;
            CBUFFER_END
            float _StormDrift;
            float4 _StormMoon;      // where the moonlight comes from
            half4 _StormMoonColor;
            TEXTURE2D(_StormFront); SAMPLER(sampler_StormFront);

            struct Dot { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            Dot vert (float4 vertex : POSITION)
            {
                Dot o;
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.dir = vertex.xyz;
                return o;
            }

            half4 frag (Dot i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                half3 c = StormSky(dir);
                // Where this line of sight meets a flat layer of cloud above.
                float2 at = dir.xz / (max(dir.y, 0.0) + 0.09) * 0.11 + _StormEye.xz * 0.0005;
                half4 a = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, at + float2(_StormDrift, 0));
                half4 b = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, at * 2.7 - float2(0, _StormDrift * 1.7) + (a.gb - 0.5) * 0.08);
                half thick = a.r * 0.62 + b.r * 0.38;
                half cloud = smoothstep(0.36, 0.66, thick) * smoothstep(0.02, 0.20, dir.y) * _Cover;
                // Bellies are dark; edges catch the little light there is.
                half3 belly = c * 0.32;
                half3 edge = unity_FogColor.rgb * 1.25 + _StormMid.rgb * 0.4;
                c = lerp(c, lerp(edge, belly, smoothstep(0.42, 0.72, thick)), cloud);
                half near = saturate(dot(dir, _StormFlash.xyz) * 3 - 2);
                c += half3(0.40, 0.55, 0.80) * (near * near * _StormFlash.w * (0.25 + cloud * b.r * 1.6));
                // A storm front stands along the horizon: thunderheads worked out beforehand (Art/make_clouds.py), three times round.
                half2 flat = normalize(dir.xz);
                float2 on = float2(atan2(dir.x, dir.z) * 0.4774648 + _StormDrift * 0.25, asin(dir.y) * 1.75);
                // Worked out by hand, because the seam behind you would otherwise show as a line.
                float2 dx = ddx(on), dy = ddy(on);
                dx.x -= round(dx.x); dy.x -= round(dy.x);
                half4 front = SAMPLE_TEXTURE2D_GRAD(_StormFront, sampler_StormFront, on, dx, dy) * step(on.y, 0.995);
                half side = flat.y * _StormMoon.x - flat.x * _StormMoon.z, behind = saturate(dot(flat, _StormMoon.xz));
                half light = (side > 0 ? front.r : front.g) * side * side + front.b * (0.25 + 0.75 * behind);
                half3 heap = _StormMoonColor.rgb * (light * 0.16) + unity_FogColor.rgb * (0.35 + 0.35 * front.b);
                heap += half3(0.40, 0.55, 0.80) * (near * near * _StormFlash.w * front.b * 1.6);
                c = lerp(c, heap, front.a * smoothstep(0.015, 0.16, dir.y));
                // A tiny bit of noise hides colour bands.
                c += (frac(sin(dot(i.pos.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5) / 400.0;
                return half4(max(c, 0), 1);
            }
            ENDHLSL
        }
    }
}
