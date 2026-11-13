Shader "Aevareth/Skill Impact Particles"
{
    Properties
    {
        _Shape ("Shape: soft / ring / shard / flare", Float) = 0
        _Opacity ("Presentation fade", Range(0,1)) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 10
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha [_DstBlend]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Shape;
                float _Opacity;
            CBUFFER_END
            struct Input { float4 position : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            Output Vert(Input v)
            {
                Output o; o.position = TransformObjectToHClip(v.position.xyz);
                o.color = v.color; o.uv = v.uv; return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float radius = length(p);
                float mask = pow(saturate(1 - radius), 2);
                if (_Shape > .5 && _Shape < 1.5)
                    mask = (1 - smoothstep(.065, .16, abs(radius - .77))) * saturate((1 - radius) * 3);
                else if (_Shape >= 1.5 && _Shape < 2.5)
                    mask = 1 - smoothstep(.65, 1, abs(p.x) * 2.7 + abs(p.y));
                else if (_Shape >= 2.5)
                    mask = saturate(pow(saturate(1 - abs(p.x)), 14) * (1 - abs(p.y)) +
                        pow(saturate(1 - abs(p.y)), 14) * (1 - abs(p.x)) + mask);
                return half4(i.color.rgb, i.color.a * mask * _Opacity);
            }
            ENDHLSL
        }
    }
}
