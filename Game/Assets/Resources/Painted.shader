// Everything solid: a curved-world, physically based, rain-soaked surface.
// Colours come from the mesh; a mesh colour's alpha says how much it glows.
Shader "Runner/Painted"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Glow ("Extra glow", Range(0,1)) = 0
        _Smooth ("Smoothness when damp", Range(0,1)) = 0.58
        _Wet ("Puddles and running water", Range(0,1)) = 1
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Corner
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Dot
            {
                float4 pos : SV_POSITION;
                float3 flat : TEXCOORD0;        // before bending, so the wet pattern stays put
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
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
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }

            half4 frag (Dot i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 n = normalize(i.normal);
                half3 v = normalize(_StormEye.xyz - i.world);
                half up = saturate(n.y * 2.5 - 1.4);

                // Water: puddles and rings of rain on flat ground, running streaks on walls.
                float2 ground = i.flat.xz;
                float2 wall = float2(i.flat.x + i.flat.z, i.flat.y * 0.13);
                half4 broad = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, ground * 0.045);
                half4 fine = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, lerp(wall * 0.55 + float2(0, _Time.y * 0.05), ground * 0.21, up));
                half puddle = smoothstep(0.49, 0.60, broad.r * 0.7 + fine.r * 0.3) * up * _Wet;
                half2 drops = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, ground * 0.55 + float2(_Time.y * 0.31, _Time.y * 0.17)).gb
                            + SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, ground * 0.43 - float2(_Time.y * 0.23, _Time.y * 0.35)).gb - 1.0;
                half2 slope = lerp((fine.gb - 0.5) * 0.40, drops * 0.10, puddle) * _Wet;
                n = normalize(n + half3(slope.x, 0, slope.y) * up + half3(slope.x, 0, -slope.x) * ((1 - up) * 0.5));

                half glow = saturate(i.color.a + _Glow);
                half3 paint = Paint(i.color.rgb) * _Color.rgb;
                half smooth = lerp(_Smooth + (fine.r - 0.5) * 0.30 * _Wet, 0.94, puddle);
                half3 albedo = paint * (lerp(1.0, 0.45, puddle) * (1 - glow));

                half alpha = 1;
                BRDFData surface;
                InitializeBRDFData(albedo, 0.0h, half3(0, 0, 0), saturate(smooth), alpha, surface);

                Light moon = GetMainLight(TransformWorldToShadowCoord(i.world), i.world, half4(1, 1, 1, 1));
                half3 c = LightingPhysicallyBased(surface, moon, n, v);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint k = 0u; k < count; k++)
                {
                    Light bolt = GetAdditionalLight(k, i.world);
                    bolt.distanceAttenuation = min(bolt.distanceAttenuation, 0.55);     // the hand and face beside it must not burn out
                    c += LightingPhysicallyBased(surface, bolt, n, v);
                }
                #endif

                // What the sky gives: soft light from above, and its reflection in everything wet.
                half3 mirror = StormSky(reflect(-v, n));
                half rim = 1 - saturate(dot(n, v));
                half3 soft = lerp(unity_FogColor.rgb * 0.55, unity_FogColor.rgb * 1.6, n.y * 0.5 + 0.5);
                c += EnvironmentBRDF(surface, soft, mirror * 1.6, rim * rim * rim * rim);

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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Corner { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float4 vert (Corner v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world = Bend(TransformObjectToWorld(v.vertex.xyz));
                float4 pos = TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(v.normal), _LightDirection));
                return ApplyShadowClamping(pos);
            }

            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
