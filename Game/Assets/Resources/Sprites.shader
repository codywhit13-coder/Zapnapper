// Soft dots and streaks: glows, shadows, smoke, rain. One draw call for all of them.
// Alpha 0 adds light, alpha 1 covers what is behind.
Shader "Runner/Sprites"
{
    Properties { _MainTex ("Dot", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Runner.cginc"

            sampler2D _MainTex;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR0; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float fade = 1 - saturate((distance(world, _WorldSpaceCameraPos) - _RunnerHaze.x) / (_RunnerHaze.y - _RunnerHaze.x));
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * fade;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target { return i.color * tex2D(_MainTex, i.uv).a; }
            ENDCG
        }
    }
}
