// Plain colour with simple fixed shading and distance haze. No lights needed, very cheap on phones.
Shader "Runner/Flat"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _Color;
            fixed4 _RunnerSky;
            float4 _RunnerHaze;     // x = haze starts, y = fully hazed (metres)

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 normal = UnityObjectToWorldNormal(v.normal);
                float shade = 0.62 + 0.30 * saturate(normal.y) + 0.08 * normal.x - 0.12 * saturate(-normal.y);
                float distance = length(world - _WorldSpaceCameraPos);
                float haze = saturate((distance - _RunnerHaze.x) / (_RunnerHaze.y - _RunnerHaze.x));
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = lerp(_Color * shade, _RunnerSky, haze);
                o.color.a = 1;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target { return i.color; }
            ENDCG
        }
    }
}
