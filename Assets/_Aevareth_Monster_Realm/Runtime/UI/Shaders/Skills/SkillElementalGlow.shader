// Aevareth: elemental glow layer for authored skill animation frames (UI).
// Drawn just behind an existing skill sprite, it reuses that frame's own alpha as a soft halo, so the original artwork
// stays on top, untouched and fully readable. Based on Unity's UI/Default (stencil masking, RectMask2D clipping and alpha
// clip are preserved). Per-vertex data is written by SkillGlowLayer:
//   TEXCOORD1 = the frame's UV rectangle (xMin, yMin, xMax, yMax); taps never read a neighbouring atlas cell
//   TEXCOORD2 = x: cast clock in seconds (the battle presentation clock; frozen for Reduced Motion and Reduced Flash)
// Vertex colour = elemental tint, alpha = glow strength. Without TEXCOORD1 the layer outputs nothing.
// The canvas must enable TexCoord1 and TexCoord2 in its additional shader channels.
Shader "Aevareth/UI/Skill Elemental Glow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [KeywordEnum(Pulse, Flicker, Flow, Smoke, Ripple, Streak)] _Motion ("Elemental motion", Float) = 0
        _Radius ("Halo radius (texels)", Range(1, 32)) = 10
        _Stretch ("Halo stretch (x, y)", Vector) = (1, 1, 0, 0)
        _Gain ("Halo gain", Range(0.5, 4)) = 1.8
        _MotionSpeed ("Motion speed", Range(0, 8)) = 1
        _MotionScale ("Motion scale", Range(0.5, 16)) = 4
        _MotionDepth ("Motion depth", Range(0, 1)) = 0.35
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend (One = additive light, OneMinusSrcAlpha = shadow aura)", Float) = 1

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
        Blend [_SrcBlend] [_DstBlend]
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
            #pragma shader_feature_local _MOTION_PULSE _MOTION_FLICKER _MOTION_FLOW _MOTION_SMOKE _MOTION_RIPPLE _MOTION_STREAK

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 frame    : TEXCOORD1;
                float4 clock    : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float4 frame         : TEXCOORD2;
                float  clock         : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float _Radius;
            float4 _Stretch;
            half _Gain;
            float _MotionSpeed;
            float _MotionScale;
            half _MotionDepth;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                OUT.frame = v.frame;
                OUT.clock = v.clock.x;
                return OUT;
            }

            // Sine-free hash and value noise: stable on mobile half/float precision, no texture needed.
            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash12(i), Hash12(i + float2(1, 0)), u.x),
                            lerp(Hash12(i + float2(0, 1)), Hash12(i + float2(1, 1)), u.x), u.y);
            }

            half Tap(float2 uv, float4 frame)
            {
                return (tex2D(_MainTex, clamp(uv, frame.xy, frame.zw)) + _TextureSampleAdd).a;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float4 frame = IN.frame;
                float2 extent = frame.zw - frame.xy;
                half valid = step(1e-6, extent.x) * step(1e-6, extent.y);
                float2 local = (IN.texcoord - frame.xy) / max(extent, 1e-6);

                // A dilated, softened copy of the frame's own alpha: eight ring taps, four inner taps and the centre.
                float2 r = _MainTex_TexelSize.xy * _Radius * _Stretch.xy;
                float2 h = r * 0.5;
                float2 uv = IN.texcoord;
                half halo = Tap(uv, frame) * 2.0;
                halo += Tap(uv + float2( r.x, 0), frame) + Tap(uv + float2(-r.x, 0), frame);
                halo += Tap(uv + float2(0,  r.y), frame) + Tap(uv + float2(0, -r.y), frame);
                halo += Tap(uv + r * 0.7071, frame) + Tap(uv - r * 0.7071, frame);
                halo += Tap(uv + float2(r.x, -r.y) * 0.7071, frame) + Tap(uv + float2(-r.x, r.y) * 0.7071, frame);
                halo += Tap(uv + float2( h.x,  h.y), frame) + Tap(uv + float2(-h.x,  h.y), frame);
                halo += Tap(uv + float2( h.x, -h.y), frame) + Tap(uv + float2(-h.x, -h.y), frame);
                halo = saturate(halo / 14.0 * _Gain);

                float t = IN.clock;
                half motion = 1.0;
                #if defined(_MOTION_FLICKER)
                    // Electric: brief stepped flicker plus crackling hot spots (Reduced Flash freezes the clock).
                    float step14 = floor(t * 14.0 * _MotionSpeed);
                    motion = lerp(1.0 - _MotionDepth, 1.0, Hash12(float2(step14, 7.31)));
                    motion *= lerp(1.0, 0.55 + 0.9 * Noise(local * _MotionScale * 2.0 + step14 * 1.7), _MotionDepth);
                #elif defined(_MOTION_FLOW)
                    // Water: bands of light flowing through the halo.
                    motion = lerp(1.0, 0.5 + Noise(float2(local.x * _MotionScale, local.y * _MotionScale * 0.5 - t * _MotionSpeed)), _MotionDepth);
                #elif defined(_MOTION_SMOKE)
                    // Dark: drifting wisps erode the aura.
                    float wisps = Noise(local * _MotionScale + float2(t * 0.2, -t * 0.45) * _MotionSpeed) * 0.65 +
                                  Noise(local * _MotionScale * 2.3 - float2(t * 0.35, t * 0.2) * _MotionSpeed) * 0.35;
                    motion = lerp(1.0, smoothstep(0.2, 0.75, wisps + halo * 0.35), _MotionDepth);
                #elif defined(_MOTION_RIPPLE)
                    // Psychic: concentric waves travelling outward.
                    float d = length(local - 0.5);
                    motion = lerp(1.0, 0.55 + 0.45 * (0.5 + 0.5 * sin((d * _MotionScale - t * _MotionSpeed) * 6.2832)), _MotionDepth);
                #elif defined(_MOTION_STREAK)
                    // Air: translucent streaks racing along the halo's long axis.
                    motion = lerp(1.0, 0.35 + 1.2 * Noise(float2(local.x * _MotionScale * 0.35 - t * _MotionSpeed, local.y * _MotionScale * 3.0)), _MotionDepth);
                #else
                    // Land: a gentle organic pulse with a faint leafy shimmer.
                    motion = 1.0 - _MotionDepth * 0.5 * (0.5 + 0.5 * sin(t * 6.2832 * _MotionSpeed));
                    motion *= lerp(1.0, 0.75 + 0.5 * Noise(local * _MotionScale + t * 0.3), _MotionDepth * 0.5);
                #endif

                half4 color = half4(IN.color.rgb, IN.color.a * halo * saturate(motion) * valid);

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
