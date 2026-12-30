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
                // A tiny bit of noise hides colour bands.
                c += (frac(sin(dot(i.pos.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5) / 400.0;
                return half4(max(c, 0), 1);
            }
            ENDHLSL
        }
    }
}
