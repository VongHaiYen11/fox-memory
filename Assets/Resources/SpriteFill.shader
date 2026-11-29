// Draws a sprite as a solid-colour silhouette: colour = the SpriteRenderer's Color, shape = the sprite's alpha.
// Used by ItemCarrier for the glowing outline and the flash on enemies that carry an item.
// Unlit, so it stays bright in dark 2D lighting. Lives in Resources so it is included in builds.
Shader "FoxMemory/SpriteFill"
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
                float a = tex2D(_MainTex, i.uv).a;
                return float4(i.color.rgb, a * i.color.a);
            }
            ENDCG
        }
    }
}
