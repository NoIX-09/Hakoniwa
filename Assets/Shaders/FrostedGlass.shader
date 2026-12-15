Shader "Hakoniwa/FrostedGlass"
{
    Properties
    {
        _MainTex ("Blur Source", 2D) = "white" {}
        _Color ("Frost Tint (RGB) and Milkiness (A)", Color) = (1,1,1,0.6)
        _Size ("Panel Size Px", Vector) = (1000,600,0,0)
        _Radius ("Corner Radius Px", Float) = 30
        _Brightness ("Scene Lift", Float) = 0.06
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            float4 _Size;
            float _Radius;
            float _Brightness;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.texcoord;
                return o;
            }

            float RoundedMask(float2 uv, float2 size, float radius)
            {
                float2 px = uv * size;
                float2 halfSize = size * 0.5;
                float2 q = abs(px - halfSize) - halfSize + radius;
                float dist = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
                return saturate(0.5 - dist);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 t = _MainTex_TexelSize.xy * 1.35;

                // 9-tap soft blur on top of the low-res scene capture
                fixed3 blur = tex2D(_MainTex, uv).rgb * 0.20;
                blur += tex2D(_MainTex, uv + float2(t.x, 0)).rgb * 0.12;
                blur += tex2D(_MainTex, uv - float2(t.x, 0)).rgb * 0.12;
                blur += tex2D(_MainTex, uv + float2(0, t.y)).rgb * 0.12;
                blur += tex2D(_MainTex, uv - float2(0, t.y)).rgb * 0.12;
                blur += tex2D(_MainTex, uv + t).rgb * 0.08;
                blur += tex2D(_MainTex, uv - t).rgb * 0.08;
                blur += tex2D(_MainTex, uv + float2(t.x, -t.y)).rgb * 0.08;
                blur += tex2D(_MainTex, uv + float2(-t.x, t.y)).rgb * 0.08;

                // 轻微提亮，再混入很淡的磨砂玻璃底色
                blur = saturate(blur + _Brightness);
                float milk = _Color.a;
                fixed3 frosted = lerp(blur, _Color.rgb, milk);

                float mask = RoundedMask(uv, _Size.xy, _Radius);
                fixed4 col;
                col.rgb = frosted * i.color.rgb;
                col.a = mask * i.color.a;
                return col;
            }
            ENDCG
        }
    }
}
