// Aevareth: sleeping recovery reveal for UI monster portraits.
// Based on Unity's built-in UI/Default shader (stencil masking, RectMask2D clipping and alpha clip are preserved).
// Per-vertex TEXCOORD1 (written by MonsterRecoveryReveal) carries:
//   x = height within the monster's visible silhouette (0 = lowest visible pixel, 1 = highest)
//   y = recovery reveal (current HP / maximum HP, smoothed by the presenter)
//   z = recovery pulse (brightens the reveal boundary briefly)
//   w = silhouette amount (0 = original artwork, 1 = full sleeping effect)
// With w = 0 the output is identical to UI/Default. The Canvas must enable TexCoord1 in its additional shader channels.
Shader "Aevareth/UI/Monster Recovery Reveal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _SilhouetteColor ("Silhouette Colour", Color) = (0.045, 0.055, 0.095, 1)
        _SilhouetteDetail ("Silhouette Detail", Range(0, 0.4)) = 0.12
        _RimColor ("Silhouette Rim", Color) = (0.42, 0.56, 0.78, 1)
        _RimStrength ("Silhouette Rim Strength", Range(0, 1.5)) = 0.55
        _EdgeColor ("Recovery Edge", Color) = (0.46, 1, 0.62, 1)
        _EdgeWidth ("Recovery Edge Width", Range(0.005, 0.2)) = 0.045
        _EdgeGlow ("Recovery Edge Glow", Range(0, 2)) = 0.65
        _EdgeSoftness ("Reveal Softness", Range(0.001, 0.08)) = 0.012

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 recovery : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float4 recovery      : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            fixed4 _SilhouetteColor;
            half _SilhouetteDetail;
            fixed4 _RimColor;
            half _RimStrength;
            fixed4 _EdgeColor;
            float _EdgeWidth;
            half _EdgeGlow;
            float _EdgeSoftness;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                OUT.recovery = v.recovery;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 color = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;
                float height = IN.recovery.x;
                float reveal = saturate(IN.recovery.y);
                half pulse = saturate(IN.recovery.z);
                half amount = saturate(IN.recovery.w);

                // Unrecovered (above the reveal line) becomes a dark silhouette that keeps a little interior shading.
                half above = smoothstep(reveal - _EdgeSoftness, reveal + _EdgeSoftness, height) * amount;
                half luma = dot(color.rgb, half3(0.299, 0.587, 0.114));

                // A cool rim keeps the silhouette readable on dark backgrounds (four neighbouring alpha taps).
                float2 texel = _MainTex_TexelSize.xy;
                half edgeAlpha = min(min(tex2D(_MainTex, IN.texcoord + float2(texel.x, 0)).a, tex2D(_MainTex, IN.texcoord - float2(texel.x, 0)).a),
                                     min(tex2D(_MainTex, IN.texcoord + float2(0, texel.y)).a, tex2D(_MainTex, IN.texcoord - float2(0, texel.y)).a));
                half rim = saturate(color.a - edgeAlpha * IN.color.a) * _RimStrength;

                // Composed in perceptual (gamma) space, so the silhouette reads equally dark in Linear and Gamma projects:
                // a small linear addition would otherwise encode to a bright grey.
                #ifdef UNITY_COLORSPACE_GAMMA
                half3 dark = _SilhouetteColor.rgb + luma * _SilhouetteDetail + _RimColor.rgb * rim;
                #else
                half3 dark = GammaToLinearSpace(LinearToGammaSpace(_SilhouetteColor.rgb) + LinearToGammaSpaceExact(luma) * _SilhouetteDetail +
                                                LinearToGammaSpace(_RimColor.rgb) * rim);
                #endif
                color.rgb = lerp(color.rgb, dark, above);

                // A thin, soft green boundary while recovery is partial; a recovery pulse briefly brightens it.
                half partial = step(0.0005, reveal) * step(reveal, 0.9995);
                half band = saturate(1.0 - abs(height - reveal) / _EdgeWidth);
                color.rgb += _EdgeColor.rgb * (band * band * amount * partial * (_EdgeGlow + pulse));

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
        ENDCG
        }
    }
}
