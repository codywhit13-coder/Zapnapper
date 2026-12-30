// Everything solid. Colours come from the mesh itself; a mesh colour's alpha says how much it glows.
// Light is worked out per corner of the mesh, which is very cheap on phones.
Shader "Runner/Painted"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Glow ("Extra glow", Range(0,1)) = 0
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
            #include "Runner.cginc"

            fixed4 _Color;
            fixed _Glow;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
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
                float3 eye = _WorldSpaceCameraPos - world;
                float distance = length(eye);
                eye /= distance;

                fixed3 paint = v.color.rgb * _Color.rgb;
                fixed3 light = lerp(fixed3(0.40, 0.34, 0.56), fixed3(0.72, 0.68, 0.88), normal.y * 0.5 + 0.5);
                light += fixed3(0.56, 0.49, 0.40) * saturate(dot(normal, _RunnerLight.xyz));
                float rim = 1 - saturate(dot(normal, eye));
                fixed3 lit = paint * light + fixed3(0.42, 0.26, 0.50) * (rim * rim * rim * 0.45);
                lit = lerp(lit, paint, saturate(v.color.a + _Glow));

                o.pos = UnityObjectToClipPos(v.vertex);
                // Glowing things stay visible a little further through the haze.
                o.color.rgb = lerp(lit, SkyColor(-eye), HazeAt(world, distance));
                o.color.a = 1;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target { return i.color; }
            ENDCG
        }
    }
}
