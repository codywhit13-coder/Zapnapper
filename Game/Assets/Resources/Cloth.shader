// The thief: rain-soaked wool, leather and skin. A mesh colour's alpha is how smooth that spot is;
// uv is where the spot was when the thief was modelled, so the weave moves with the body.
Shader "Runner/Cloth"
{
    Properties { _Color ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Storm.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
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
            #include "StormLit.hlsl"

            struct Corner { float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; float3 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Dot
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 uv : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half4 color : COLOR0;
            };

            Dot vert (Corner v)
            {
                Dot o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.world = Bend(TransformObjectToWorld(v.vertex.xyz));
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.color = v.color;
                o.uv = v.uv;
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }

            half4 frag (Dot i, half side : VFACE) : SV_Target
            {
                half3 n = normalize(i.normal) * (side > 0 ? 1 : -1);
                half3 v = normalize(_StormEye.xyz - i.world);
                // Coarse weave, and water that has soaked in unevenly.
                float2 at = float2(i.uv.x + i.uv.z * 0.8, i.uv.y);
                half4 weave = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, at * 3.1);
                half soaked = SAMPLE_TEXTURE2D(_StormNoise, sampler_StormNoise, at * float2(0.55, 0.30)).r;
                n = normalize(n + half3(weave.g - 0.5, weave.b - 0.5, 0.5 - weave.g) * 0.35);
                half3 paint = Paint(i.color.rgb) * _Color.rgb * (0.70 + 0.60 * weave.r);
                half smooth = i.color.a + smoothstep(0.42, 0.62, soaked) * 0.16 - (weave.r - 0.5) * 0.25;
                half3 c = StormLight(paint, smooth, lerp(0.15, 0.85, saturate(smooth * 1.4)), n, v, i.world);
                c += StormLamps(paint, n, i.world) * 0.5;
                // Light from behind frays round the edge of wet wool.
                half rim = 1 - saturate(dot(n, v));
                c += unity_FogColor.rgb * (rim * rim * rim * (0.35 + 4.0 * paint));
                // The thief must stand out from the dark road, even with the moon ahead.
                c += paint * half3(0.34, 0.38, 0.46);
                return half4(lerp(unity_FogColor.rgb, c, Clear(distance(i.world, _StormEye.xyz))), 1);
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
