// The storm cloud. It always faces the camera, so real vapour was worked out beforehand
// (Art/make_clouds.py): how it answers to light from six sides and to the lightning inside it.
// Here those answers are mixed by the light that is there now, and the vapour is kept rolling.
Shader "Runner/Vapour"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _AngryA ("Angry: right, left, above, solid", 2D) = "black" {}
        _AngryB ("Angry: behind, front, own light, lightning", 2D) = "black" {}
        _SmugA ("Smug", 2D) = "black" {}
        _SmugB ("Smug", 2D) = "black" {}
        _Smug ("Smug (1) or angry (0)", Range(0,1)) = 0
        _Open ("Eyes open", Range(0,1)) = 1
        _Fire ("Strength of eyes and mouth", Float) = 1
        _Brew ("Lightning inside", Float) = 0.3
        _Roll ("How fast it rolls", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }
        HLSLINCLUDE
        #include "Storm.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half _Smug, _Open, _Fire, _Brew, _Roll;
        CBUFFER_END
        TEXTURE2D(_AngryA); TEXTURE2D(_AngryB); TEXTURE2D(_SmugA); TEXTURE2D(_SmugB);
        SAMPLER(sampler_AngryA);

        // It is thick, not a card, so it counts as a little nearer than it is drawn.
        float4 Place(float3 world)
        {
            float4 pos = TransformWorldToHClip(world), nearer = TransformWorldToHClip(world + normalize(_StormEye.xyz - world) * 1.3);
            pos.z = nearer.z / nearer.w * pos.w;
            return pos;
        }

        // Over the ground it thins out instead of being cut off.
        half Hover(float3 world)
        {
            float3 to = world - _StormEye.xyz;
            float down = -to.y / max(_StormEye.y, 0.1);        // 1 = exactly on the ground
            return down <= 0.01 ? 1 : smoothstep(-1.0, 0.7, length(to) * (1 / down - 1));
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Dot { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float2 at : TEXCOORD1; float2 uv : TEXCOORD2; };

            Dot vert (float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Dot o;
                o.world = Bend(TransformObjectToWorld(vertex.xyz));
                o.pos = Place(o.world);
                o.at = vertex.xy;
                o.uv = uv;
                return o;
            }

            void Look(float2 uv, inout half4 a, inout half4 b, half share)
            {
                if (_Smug < 0.99)
                {
                    a += SAMPLE_TEXTURE2D(_AngryA, sampler_AngryA, uv) * (share * (1 - _Smug));
                    b += SAMPLE_TEXTURE2D(_AngryB, sampler_AngryA, uv) * (share * (1 - _Smug));
                }
                if (_Smug > 0.01)
                {
                    a += SAMPLE_TEXTURE2D(_SmugA, sampler_AngryA, uv) * (share * _Smug);
                    b += SAMPLE_TEXTURE2D(_SmugB, sampler_AngryA, uv) * (share * _Smug);
                }
            }

            // How bright the vapour is, lit from this direction.
            half Lit(half3 to, half4 a, half4 b)
            {
                half3 w = to * to;
                return w.x * (to.x > 0 ? a.r : a.g) + w.y * (to.y > 0 ? a.b : b.g * 0.35) + w.z * (to.z > 0 ? b.r : b.g);
            }

            half4 frag (Dot i) : SV_Target
            {
                float t = _Time.y * _Roll;
                half4 n = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, i.at * 0.13 + float2(t * 0.010, -t * 0.014));
                half face = exp(-(i.at.x * i.at.x * 0.55 + i.at.y * i.at.y * 0.9));
                // It rolls up and outwards for ever: two copies take turns, each starting again while it cannot be seen.
                float2 flow = (i.at * float2(0.10, 0.09) + float2(0, 0.10) + (n.gb - 0.5) * 0.9) * (0.055 * (1 - 0.80 * face));
                float p = frac(t * 0.16), q = frac(t * 0.16 + 0.5);
                half share = abs(p * 2 - 1);
                half4 a = 0, b = 0;
                Look(i.uv - flow * (p - 0.5), a, b, 1 - share);
                Look(i.uv - flow * (q - 0.5), a, b, share);

                // Shreds: its edges are torn, and small detail keeps it as crisp as the stones.
                half2 tear = half2(SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, i.at * 0.47 + float2(-t * 0.016, t * 0.022)).r,
                                   SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, i.at * 1.31 + n.gb * 0.3 - float2(t * 0.02, 0)).r);
                half rag = tear.x * 0.6 + tear.y * 0.4;
                a.a = saturate(a.a * 1.45 - rag * 0.75 * (1 - a.a * 0.45));
                // Below, it dissolves into rain.
                a.a *= smoothstep(-2.75, -1.15, i.at.y + (n.r - 0.5) * 1.2);

                float3x3 mine = float3x3(normalize(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20)),
                                         normalize(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21)),
                                         normalize(float3(UNITY_MATRIX_M._m02, UNITY_MATRIX_M._m12, UNITY_MATRIX_M._m22)));
                Light moon = GetMainLight();
                half3 c = moon.color * (Lit(mul(mine, moon.direction), a, b) * 0.36);
                c += unity_FogColor.rgb * (a.b * 0.55 + b.g * 0.22);
                // Its belly is heavy with rain, and dark like the storm behind it.
                c *= lerp(0.38, 1, smoothstep(-1.7, 0.9, i.at.y)) * (0.82 + 0.36 * tear.y);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint k = 0u; k < count; k++)
                {
                    Light bolt = GetAdditionalLight(k, i.world);
                    c += bolt.color * (min(bolt.distanceAttenuation, 0.20) * Lit(mul(mine, bolt.direction), a, b) * 0.42);
                }
                #endif
                c = lerp(dot(c, half3(0.3, 0.5, 0.2)).xxx * half3(0.86, 1.0, 1.20), c, 0.50) * _Color.rgb;       // slate, like the clouds behind it

                // Lids: the eyes narrow along their own slant.
                float2 e = float2(abs(i.at.x) - 0.72, i.at.y - lerp(0.25, 0.30, _Smug));
                half eye = saturate(1.6 - length(e / float2(0.62, 0.34)) * 1.2);
                half shut = smoothstep(0.24 * _Open - 0.05, 0.24 * _Open + 0.04, abs(e.y - e.x * lerp(0.42, 0.10, _Smug)));
                half fire = b.a * (1 - eye * shut) * _Fire;
                c += lerp(half3(0.05, 0.30, 1.3), half3(1.3, 2.3, 3.7), saturate(fire * 1.1)) * (fire * 1.35);
                c += half3(0.055, 0.140, 0.34) * (b.b * _Fire * lerp(1, 0.35 + 0.65 * _Open, eye) * 1.10);
                // Lightning deep in the thick of it shows through the creases.
                half deep = saturate(n.r * 2.4 - 1.05) * saturate(1.1 - b.g) * (1 - face);
                c += half3(0.10, 0.21, 0.48) * (deep * _Brew);

                half far = Clear(distance(i.world, _StormEye.xyz));
                half solid = a.a * Hover(i.world);
                return half4(lerp(unity_FogColor.rgb, c, far) * solid, solid);
            }
            ENDHLSL
        }

        // Lamps and lights drawn later must not shine through the thick of it.
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            struct Dot { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float2 uv : TEXCOORD1; };
            Dot vert (float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Dot o;
                o.world = Bend(TransformObjectToWorld(vertex.xyz));
                o.pos = Place(o.world);
                o.uv = uv;
                return o;
            }
            half4 frag (Dot i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_AngryA, sampler_AngryA, i.uv).a * Hover(i.world) - 0.8);
                return 0;
            }
            ENDHLSL
        }
    }
}
