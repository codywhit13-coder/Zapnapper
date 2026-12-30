// The violet storm sky, with clouds overhead and a sea of cloud far below the islands.
Shader "Runner/StormSky"
{
    Properties { _Clouds ("Clouds", 2D) = "gray" {} }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Pass
        {
            Cull Off
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Runner.cginc"

            sampler2D _Clouds;
            float4 _RunnerFlash;    // xyz = direction of far-off lightning, w = strength
            float _RunnerDrift;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.dir = vertex.xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                fixed3 c = SkyColor(dir);
                float up = step(0, dir.y);
                float steep = abs(dir.y) + 0.04;
                // Where this line of sight meets a flat layer of cloud above or below.
                float2 at = dir.xz / steep * lerp(0.36, 0.16, up) + _WorldSpaceCameraPos.xz * lerp(0.006, 0.0006, up);
                float a = tex2D(_Clouds, at + float2(_RunnerDrift, 0)).r;
                float b = tex2D(_Clouds, at * 2.3 - float2(0, _RunnerDrift * 1.7)).r;
                float cloud = smoothstep(0.40, 0.62, a * 0.62 + b * 0.38) * saturate(abs(dir.y) * 5 - 0.12);
                fixed3 above = lerp(c * 0.55, fixed3(0.47, 0.32, 0.62), smoothstep(0.35, 0.75, b));
                fixed3 below = lerp(fixed3(0.36, 0.25, 0.56), fixed3(0.56, 0.42, 0.74), b);
                c = lerp(c, lerp(below, above, up), cloud * lerp(0.62, 0.8, up));
                float near = saturate(dot(dir, _RunnerFlash.xyz) * 3 - 2);
                c += fixed3(0.55, 0.42, 0.75) * (near * near * _RunnerFlash.w * (0.35 + cloud));
                // A tiny bit of noise hides colour bands.
                c += (frac(sin(dot(i.pos.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5) / 128.0;
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
