// The storm cloud. Drawn twice: a solid heart, and around it a shell whose edges fray into nothing.
// The face is carved by light: two burning eyes and a jagged mouth, all worked out here.
Shader "Runner/Vapour"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Shell ("Shell (1) or heart (0)", Float) = 0
        _Face ("Has a face", Float) = 0
        _Brew ("Lightning inside", Range(0,2)) = 0.3
        _Eyes ("Eyes: open, slant, glance, squint", Vector) = (1,0.5,0,0)
        _Mouth ("Mouth: half width, open, curve, teeth", Vector) = (0.4,0.1,0,0)
        [HideInInspector] _Src ("", Float) = 1
        [HideInInspector] _Dst ("", Float) = 0
        [HideInInspector] _Write ("", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+20" }

        HLSLINCLUDE
        #include "Storm.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float4 _Eyes, _Mouth;
            half _Shell, _Face, _Brew;
            half _Src, _Dst, _Write;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite [_Write]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Corner { float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Dot
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 local : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half4 color : COLOR0;
            };

            Dot vert (Corner v)
            {
                Dot o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p = v.vertex.xyz;
                // The surface boils slowly.
                half boil = sin(p.x * 3.1 + _Time.y * 1.3) * sin(p.y * 3.7 - _Time.y * 1.1) * sin(p.z * 2.9 + _Time.y * 0.9);
                p += v.normal * (0.03 * boil + (_Shell > 0.5 ? 0.13 : -0.07));
                o.local = v.vertex.xyz;
                o.world = Bend(TransformObjectToWorld(p));
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.color = v.color;
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }

            // x = light of the face, y = the dark hollow around it. p in the cloud's own metres.
            half2 Face(float2 p, half wobble)
            {
                p += wobble * 0.045;
                // --- eyes
                float s = p.x < 0 ? -1 : 1;
                float2 e = float2(p.x * s - 0.43, p.y - 0.17);              // mirrored: x grows outwards
                float ball = length(e / float2(0.27, 0.235)) - 1;
                float lid = (e.y - (0.27 * _Eyes.x - 0.09) - _Eyes.y * e.x * 1.15) / 0.24;      // the brow cuts the top off, slanting inwards when angry
                float under = (-e.y - 0.20 + _Eyes.w * (0.24 - 1.6 * e.x * e.x)) / 0.24;           // a grin pushes the cheeks up
                float eye = max(ball, max(lid, under));
                float2 q = float2(p.x - s * 0.43 - _Eyes.z, p.y - 0.15 - 0.03 * _Eyes.x);
                float pupil = length(q / float2(0.068, 0.105)) - 1;
                half light = smoothstep(0.10, -0.12, eye) * smoothstep(-0.25, 0.30, pupil);
                light *= 0.75 + 0.6 * saturate(-eye);
                // --- mouth
                float2 m = float2(p.x, p.y + 0.43 - _Mouth.z * (p.x * p.x / max(_Mouth.x * _Mouth.x, 0.01) - 0.4));
                float along = saturate(1 - (m.x * m.x) / (_Mouth.x * _Mouth.x));
                float jag = abs(frac(m.x * 5.2 + 0.25) * 2 - 1);
                float half_ = _Mouth.y * sqrt(along) - _Mouth.w * jag * 0.09 * along;
                float mouth = (abs(m.y) - half_) / 0.05;
                half grin = smoothstep(0.35, -0.55, mouth) * step(0.001, along);
                light = max(light, grin * (0.62 + 0.38 * saturate(1 + mouth * 0.25)));
                half hollow = max(smoothstep(0.75, 0.0, eye), smoothstep(2.6, 0.2, mouth) * step(0.001, along));
                return half2(light, hollow);
            }

            half4 frag (Dot i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 v = normalize(_StormEye.xyz - i.world);
                float2 at = i.local.xy + i.local.z * 0.6;
                half4 slow = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, at * 0.20 + float2(_Time.y * 0.012, _Time.y * -0.009));
                half4 wisp = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, at * 0.62 - float2(_Time.y * 0.030, _Time.y * 0.016));
                half mist = slow.r * 0.55 + wisp.r * 0.45;
                n = normalize(n + half3(wisp.gb - 0.5, 0) * 0.7);

                // Light soaks into cloud and comes out soft; edges facing the moon glow.
                Light moon = GetMainLight();
                half facing = saturate(dot(n, v));
                half soak = saturate(dot(n, moon.direction) * 0.55 + 0.45);
                half3 grey = Paint(saturate(i.color.rgb * (0.62 + 0.80 * mist))) * _Color.rgb;
                half3 c = grey * (moon.color * (soak * soak * 0.62) + unity_FogColor.rgb * (1.1 + 0.8 * n.y));
                half lining = pow(1 - facing, 3) * saturate(0.6 - dot(moon.direction, v)) * saturate(n.y + 0.4);
                c += moon.color * (lining * 0.20 * mist);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint k = 0u; k < count; k++)
                {
                    Light bolt = GetAdditionalLight(k, i.world);
                    c += grey * bolt.color * (min(bolt.distanceAttenuation, 0.45) * saturate(dot(n, bolt.direction) * 0.6 + 0.4) * 0.8);
                }
                #endif

                // Lightning deep inside shows through the folds.
                half fold = 1 - i.color.a;
                half brew = _Brew * saturate(slow.g * 1.8 - 0.55) * (0.25 + fold);
                c += half3(0.12, 0.27, 0.62) * brew;

                half alpha = 1;
                half shown = 0;
                if (_Face > 0.5 && i.local.z < 0.05)
                {
                    half2 f = Face(i.local.xy, mist - 0.5);
                    half flat = saturate((0.05 - i.local.z) * 4);
                    c *= 1 - 0.72 * f.y * flat;
                    c += lerp(half3(0.05, 0.42, 2.4), half3(1.35, 2.2, 3.4), f.x * f.x) * (f.x * flat * (0.45 + 1.1 * mist));
                    shown = f.x * flat;
                }
                if (_Shell > 0.5) alpha = max(smoothstep(0.18, 0.85, facing + (mist - 0.5) * 1.5), shown) * 0.94;
                half far = Clear(distance(i.world, _StormEye.xyz));
                return half4(lerp(unity_FogColor.rgb, c, far), alpha);
            }
            ENDHLSL
        }
    }
}
