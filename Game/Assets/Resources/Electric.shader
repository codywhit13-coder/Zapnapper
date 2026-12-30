// The stolen lightning: a white-hot core inside an electric blue sheath, far brighter than white.
// Made for LineRenderers: uv.x runs along the line, uv.y across it.
Shader "Runner/Electric"
{
    Properties
    {
        [HDR] _Core ("Core", Color) = (6, 8, 10, 1)
        [HDR] _Sheath ("Sheath", Color) = (0.25, 0.9, 3.2, 1)
        _Power ("Power", Range(0,2)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Storm.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Core;
                half4 _Sheath;
                half _Power;
            CBUFFER_END

            struct Corner { float4 vertex : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Dot { float4 pos : SV_POSITION; half fade : COLOR0; float2 uv : TEXCOORD0; };

            Dot vert (Corner v)
            {
                Dot o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world = Bend(TransformObjectToWorld(v.vertex.xyz));
                o.pos = TransformWorldToHClip(world);
                o.fade = v.color.a * Clear(distance(world, _StormEye.xyz));
                o.uv = v.uv;
                return o;
            }

            half4 frag (Dot i) : SV_Target
            {
                half across = abs(i.uv.y * 2 - 1);
                half core = saturate(1 - across * 5.5);
                half edge = 1 - across;
                half3 c = _Core.rgb * (core * core) + _Sheath.rgb * (edge * edge * edge);
                return half4(c * (i.fade * _Power), 0);
            }
            ENDHLSL
        }
    }
}
