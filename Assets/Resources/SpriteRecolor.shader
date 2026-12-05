// Recolours a sprite into one hue while keeping its shading: each pixel's brightness picks a shade between
// near-black and the SpriteRenderer's Color (very bright pixels, like eyes, stay light).
// Used for the purple villain fox in two-player Story Mode. Lives in Resources so it is included in builds.
Shader "FoxMemory/SpriteRecolor"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float4 tex = tex2D(_MainTex, i.uv);
                float lum = dot(tex.rgb, float3(0.299, 0.587, 0.114));
                float3 shadow = i.color.rgb * 0.18;
                float3 mid = i.color.rgb * 1.5;
                float3 rgb = lum < 0.6 ? lerp(shadow, mid, lum / 0.6) : lerp(mid, float3(0.95, 0.9, 1.0), (lum - 0.6) / 0.4);
                return float4(saturate(rgb), tex.a * i.color.a);
            }
            ENDCG
        }
    }
}
