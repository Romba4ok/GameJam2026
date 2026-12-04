// Красная нить доски расследования: лента из GameUI.Board.cs с текстурой шнура и цветом вершин.
Shader "Hidden/ThirteenthHour/BoardRope"
{
    Properties
    {
        _MainTex ("Шнур", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            v2f vert(input v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 colour = tex2D(_MainTex, i.uv);
                #ifndef UNITY_COLORSPACE_GAMMA
                // OnGUI пишет в кадр без перевода в sRGB: переводим сами.
                colour.rgb = LinearToGammaSpace(colour.rgb);
                #endif
                return colour * i.color;
            }
            ENDCG
        }
    }
}
