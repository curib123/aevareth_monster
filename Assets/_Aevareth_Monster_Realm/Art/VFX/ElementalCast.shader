Shader "Aevareth/Elemental Cast"
{
    Properties
    {
        _MainTex("Shape atlas",2D)="white"{}
        _Glow("Emission",Range(0,3))=1.4
        _Rim("Painted edge contrast",Range(0,1))=0
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination blend",Float)=1
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+100" "RenderType"="Transparent" "IgnoreProjector"="True"}
        Pass
        {
            Blend SrcAlpha [_DstBlend]
            ZWrite Off ZTest Always Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Glow;
            float _Rim;
            struct Attributes{float4 positionOS:POSITION;fixed4 color:COLOR;float2 uv:TEXCOORD0;};
            struct Varyings{float4 positionCS:SV_POSITION;fixed4 color:COLOR;float2 uv:TEXCOORD0;};
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS=UnityObjectToClipPos(input.positionOS);
                output.color=input.color;output.uv=input.uv;return output;
            }
            fixed4 frag(Varyings input):SV_Target
            {
                fixed4 shape=tex2D(_MainTex,input.uv);
                fixed4 color=shape*input.color;
                fixed3 body=color.rgb*_Glow;
                // One sample/pass: shaded edges remain readable on bright painted arenas.
                fixed core=smoothstep(.12,.72,shape.a);
                color.rgb=lerp(body,lerp(input.color.rgb*.12,body,core),_Rim);
                return color;
            }
            ENDCG
        }
    }
}
