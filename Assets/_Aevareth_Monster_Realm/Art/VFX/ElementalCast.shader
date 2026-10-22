Shader "Aevareth/Elemental Cast"
{
    Properties
    {
        _MainTex("Shape atlas",2D)="white"{}
        _Glow("Emission",Range(0,3))=1.4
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
                fixed4 color=tex2D(_MainTex,input.uv)*input.color;
                color.rgb*=_Glow;
                return color;
            }
            ENDCG
        }
    }
}
