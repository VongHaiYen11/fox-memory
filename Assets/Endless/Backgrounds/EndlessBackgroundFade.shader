// Endless Mode zone backgrounds: URP 2D "Sprite-Unlit-Default" plus a fade by WORLD X, so two zones' skies can
// meet seamlessly at the pit between their ground: everything left of _VisMinX is invisible, it fades in over
// _FadeIn world units, and everything right of _VisMaxX is invisible again. Set per zone by EndlessBackgrounds.
// Unlit is the same look as the campaign's lit sprites there (one white Global Light 2D, intensity 1).
Shader "Fox Memory/Endless Background Fade"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _VisMinX ("Visible From X (fade starts)", Float) = -1000000
        _FadeIn ("Fade-In Width", Float) = 8
        _VisMaxX ("Visible Up To X", Float) = 1000000

        // Legacy properties (as in Sprite-Unlit-Default).
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex FadeVertex
            #pragma fragment FadeFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
                float worldX : TEXCOORD5;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _VisMinX;
                float _FadeIn;
                float _VisMaxX;
            CBUFFER_END

            Varyings FadeVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                o.worldX = TransformObjectToWorld(input.positionOS).x;
                return o;
            }

            half4 FadeFragment(Varyings input) : SV_Target
            {
                half4 c = CommonUnlitFragment(input, input.color);
                float visible = saturate((input.worldX - _VisMinX) / max(_FadeIn, 0.001));
                if (input.worldX > _VisMaxX) visible = 0;
                c.a *= visible;
                return c;
            }
            ENDHLSL
        }
    }
}
