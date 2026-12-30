// Soft dots and streaks: glows, smoke, sparks, rain. One draw call for all of them.
// Alpha 0 adds light, alpha 1 covers what is behind. Colours may be brighter than white.
Shader "Runner/Sprites"
{
    Properties { _MainTex ("Dot", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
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
            #pragma multi_compile_instancing
            #include "Storm.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
            CBUFFER_END

            struct Corner { float4 vertex : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Dot { float4 pos : SV_POSITION; half4 color : COLOR0; float2 uv : TEXCOORD0; };

            Dot vert (Corner v)
            {
                Dot o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world = Bend(TransformObjectToWorld(v.vertex.xyz));
                o.pos = TransformWorldToHClip(world);
                o.color = v.color * Clear(distance(world, _StormEye.xyz));
                o.uv = v.uv;
                return o;
            }

            half4 frag (Dot i) : SV_Target { return i.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a; }
            ENDHLSL
        }
    }
}
