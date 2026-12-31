// Everything built: a curved-world, physically based, rain-soaked surface.
// Colours come from the mesh; a mesh colour's alpha says how much it glows.
// uv = where on the surface, in metres; uv.z = what it is made of (see Sculpt.Stuff).
Shader "Runner/Painted"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Glow ("Extra glow", Range(0,1)) = 0
        _Smooth ("Smoothness when damp", Range(0,1)) = 0.58
        _Flood ("Puddles", Range(0,1)) = 1
        [Toggle(_WET)] _Wet ("Puddles, running water and material detail", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Storm.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half _Glow;
            half _Smooth;
            half _Wet;
            half _Flood;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_local_fragment _ _WET
            #include "StormLit.hlsl"

            struct Corner
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                float3 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Dot
            {
                float4 pos : SV_POSITION;
                float3 flat : TEXCOORD0;        // before bending, so the wet pattern stays put
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                float3 uv : TEXCOORD3;
                half2 right : TEXCOORD4;        // which way the road lies
                half4 color : COLOR0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Dot vert (Corner v)
            {
                Dot o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.flat = TransformObjectToWorld(v.vertex.xyz);
                o.world = Bend(o.flat);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.color = v.color;
                o.uv = v.uv;
                o.right = normalize(TransformObjectToWorldDir(float3(1, 0, 0)).xz + 1e-5);
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }

            TEXTURE2D(_StormPath); SAMPLER(sampler_StormPath);

            half Hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }

            // Rows of blocks: x = darkness of the joints, y = a random tone for each block.
            half2 Blocks(float2 uv, float2 size, half joint)
            {
                float row = floor(uv.y / size.y);
                float2 q = float2(uv.x / size.x + 0.5 * row + 0.37 * Hash(float2(row, 3.7)), uv.y / size.y);
                float2 cell = floor(q);
                float2 edge = min(frac(q), 1 - frac(q)) * size;
                return half2(1 - smoothstep(joint * 0.4, joint, min(edge.x, edge.y)), Hash(cell + 0.5));
            }

            // What the thing is made of. Far away it fades out, so that it never shimmers.
            void Stuff(float3 uv, half4 grain, inout half3 paint, inout half smooth)
            {
                half near = saturate(1.3 - 22 * max(fwidth(uv.x), fwidth(uv.y)));
                int kind = (int)(uv.z + 0.5);
                half shade = 1, shine = 0;
                if (kind == 1)          // stone blocks
                {
                    half2 b = Blocks(uv.xy, float2(0.46, 0.24), 0.028);
                    shade = (0.72 + 0.5 * b.y) * (1 - 0.65 * b.x) * (0.8 + 0.4 * grain.r); shine = -0.12 * b.x;
                }
                else if (kind == 2)     // boards
                {
                    float q = uv.x / 0.21; half edge = min(frac(q), 1 - frac(q)) * 0.21;
                    shade = (0.74 + 0.42 * Hash(float2(floor(q), 7.3))) * (1 - 0.6 * (1 - smoothstep(0.004, 0.014, edge))) * (0.68 + 0.62 * grain.r);
                    shine = 0.10;
                }
                else if (kind == 3)     // slates
                {
                    half2 b = Blocks(uv.xy, float2(0.25, 0.20), 0.020);
                    half lap = frac(uv.y / 0.20);
                    shade = (0.60 + 0.70 * b.y) * (1 - 0.6 * b.x) * (0.78 + 0.34 * lap); shine = 0.16 - 0.25 * b.x + 0.12 * b.y;
                }
                else if (kind == 4)     // old plaster
                {
                    shade = 0.50 + 0.85 * grain.r; shine = -0.18;
                    paint = lerp(paint, paint * half3(0.72, 0.80, 0.78), smoothstep(0.55, 0.75, grain.r));
                }
                else if (kind == 5)     // rock in layers
                {
                    shade = 0.52 + 0.95 * grain.r; shine = 0.05 - 0.2 * grain.r;
                }
                else if (kind == 6)     // canvas
                {
                    shade = 0.80 + 0.40 * grain.r; shine = -0.15;
                }
                else if (kind == 7)     // painted planks lying flat, the paint chipped down to the wood
                {
                    float q = uv.y / 0.20; half edge = min(frac(q), 1 - frac(q)) * 0.20;
                    half each = Hash(float2(floor(q), 4.1));
                    half chip = smoothstep(0.60, 0.65, grain.r + (each - 0.5) * 0.10 - saturate(0.03 - edge) * -2.4);
                    paint = lerp(paint * (0.80 + 0.35 * each), half3(0.085, 0.068, 0.052) * (0.6 + grain.g), chip * 0.85);
                    shade = (1 - 0.75 * (1 - smoothstep(0.004, 0.016, edge))) * (0.72 + 0.56 * grain.b);
                    shine = 0.12 - 0.25 * chip;
                }
                else if (kind == 8 || kind == 12)     // heavy soaked cloth; 12 = the sheet that is a hazard
                {
                    half weave = 0.93 + 0.07 * sin(uv.x * 420) * sin(uv.y * 420) * near;
                    shade = (0.62 + 0.75 * grain.r) * weave; shine = -0.10 + 0.2 * grain.r;
                    paint = lerp(paint, paint * half3(0.62, 0.66, 0.70), smoothstep(0.50, 0.66, grain.g) * 0.6);
                }
                else if (kind == 11)    // a rough boulder with moss in its hollows
                {
                    shade = 0.45 + 1.0 * grain.r; shine = -0.34 + 0.15 * grain.r;
                    paint = lerp(paint, half3(0.035, 0.055, 0.025), smoothstep(0.52, 0.40, grain.r) * 0.8);
                }
                else if (kind == 9)     // rusted iron
                {
                    half rust = smoothstep(0.42, 0.60, grain.r);
                    paint = lerp(paint, half3(0.16, 0.055, 0.02), rust * 0.75); shine = 0.22 - 0.5 * rust;
                }
                half amount = kind >= 4 ? 1 : near;       // the road (10) is done already
                paint *= lerp(1, shade, amount);
                smooth += shine * amount;
            }

            half4 frag (Dot i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 n = normalize(i.normal);
                half3 v = normalize(_StormEye.xyz - i.world);
                half glow = saturate(i.color.a + _Glow);
                half3 paint = Paint(i.color.rgb) * _Color.rgb;
                half smooth = _Smooth, puddle = 0;

                #if defined(_WET)
                // Water: puddles and rings of rain on flat ground, running streaks on walls.
                half up = saturate(n.y * 2.5 - 1.4);
                float2 ground = i.flat.xz;
                float2 wall = float2(i.flat.x + i.flat.z, i.flat.y * 0.13);
                int kind = (int)(i.uv.z + 0.5);
                float2 grainAt = kind == 0 ? lerp(wall * 0.55 + float2(0, _Time.y * 0.05), ground * 0.21, up)
                    : kind == 2 ? i.uv.xy * float2(1.7, 0.16) : kind == 7 ? i.uv.xy * float2(0.30, 0.95) : kind == 11 ? i.uv.xy * 1.3 + ground * 0.4 : kind == 5 ? i.uv.xy * float2(0.07, 0.24) : i.uv.xy * float2(0.38, 0.20);
                half4 fine = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, grainAt);
                // The pattern lies at an angle to every stretch of road. In line with it, it came back every 22 metres
                // with its puddles in the same lane.
                float2 askew = float2(dot(ground, float2(0.0381, 0.0239)), dot(ground, float2(-0.0239, 0.0381)));
                half broad = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, askew).r;
                half wet = broad * 0.75 + fine.r * 0.25;
                puddle = smoothstep(0.49, 0.60, wet) * up * _Flood;
                if (kind == 2 || kind == 7) puddle *= 0.25;      // sloping boards shed water, and hazards keep their colour
                float2 on = i.uv.xy / float2(7.5, 10);
                float2 onX = ddx(on), onY = ddy(on);
                half2 lean = 0;
                if (kind == 10)     // the road: water lies in the joints first, then closes over the stones
                {
                    half4 stone = SAMPLE_TEXTURE2D_GRAD(_StormPath, sampler_StormPath, on, onX, onY);
                    half level = lerp(0.02, 1.25, smoothstep(0.50, 0.66, wet));
                    puddle = saturate((level - stone.a) * 4.5) * up;
                    paint *= 1 - 0.50 * smoothstep(0.35, 0.95, level);      // stones round a puddle are soaked dark
                    // Large light and dark stretches, so that the pattern of the stones never shows.
                    half stretch = smoothstep(0.36, 0.64, SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, askew.yx * 0.42 + 0.37).r);
                    paint *= lerp(half3(0.50, 0.60, 0.62), half3(1.25, 1.18, 1.08), stretch);
                    half2 slope = stone.rg * 2 - 1;
                    lean = (i.right * slope.x + half2(-i.right.y, i.right.x) * slope.y) * (1 - puddle);
                    paint *= 0.16 + 2.1 * stone.b * stone.b + 0.7 * stone.b;
                    paint = lerp(paint, half3(0.030, 0.046, 0.026) * (0.5 + fine.g), smoothstep(0.45, 0.10, stone.a) * smoothstep(0.42, 0.58, fine.r) * 0.8);
                    smooth += 0.08 * stone.a - 0.13 + 0.16 * (fine.r - 0.5);
                }
                half2 drops = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, ground * 0.49 + float2(_Time.y * 0.31, _Time.y * -0.23)).gb - 0.5;
                half2 slope = lerp((fine.gb - 0.5) * 0.40, drops * 0.09, puddle);
                n = normalize(n + half3(slope.x, 0, slope.y) * up + half3(slope.x, slope.y * 0.6, -slope.x) * ((1 - up) * 0.6));
                if (kind == 11) { n = normalize(n + half3(fine.g - 0.5, (fine.r - 0.5) * 0.5, fine.b - 0.5) * 1.6); puddle = 0; }
                n = normalize(n - half3(lean.x, 0, lean.y) * 1.25);
                Stuff(i.uv, fine, paint, smooth);
                smooth = lerp(smooth + (fine.r - 0.5) * 0.30, 0.95, puddle);
                // Mud and damp creep up whatever stands on the road.
                if (kind == 2 || kind == 7 || kind == 9)
                {
                    half dirt = (1 - smoothstep(0.02, 0.42 + 0.3 * (fine.r - 0.5), i.flat.y)) * step(-0.2, i.flat.y) * (1 - up);
                    paint = lerp(paint, paint * 0.22 + half3(0.006, 0.006, 0.005), dirt * 0.85);
                }
                #endif

                half3 c = StormLight(paint * (lerp(1.0, 0.26, puddle) * (1 - glow)), smooth, 1, n, v, i.world);
                c += StormLamps(paint * (1 - glow), n, i.flat);
                #if defined(_WET)
                // Still water is a mirror: the pale sky low ahead, with clouds drifting through it.
                half3 back = reflect(-v, n);
                half cloud = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, back.xz / (abs(back.y) + 0.35) * 0.16 + _Time.y * 0.004).r;
                c += StormSky(half3(back.x, back.y * 0.3, back.z)) * half3(0.72, 0.95, 1.25) * (puddle * saturate(1.15 - 0.014 * distance(i.world, _StormEye.xyz)) * lerp(0.10, 1.70, smoothstep(0.40, 0.64, cloud)));
                if (kind == 8 || kind == 12) c += StormThrough(paint, n, i.world, kind == 12) * 1.1;
                #endif
                // Glow is brighter than white, so that Bloom picks it up.
                c += paint * (glow * 0.55 + glow * glow * 2.6);
                return half4(lerp(unity_FogColor.rgb, c, ClearAt(i.flat, i.world)), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "StormShadow.hlsl"
            ENDHLSL
        }
    }
}
