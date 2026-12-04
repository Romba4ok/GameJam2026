// Сияние вокруг лампы в тумане: мягкий круг лицом к камере, который гаснет за стенами и вблизи.
Shader "ThirteenthHour/Halo"
{
    Properties { _Color ("Цвет", Color) = (0.2, 0.15, 0.08, 1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Input { float4 pos : POSITION; };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float eye : TEXCOORD1;
                float radius : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings vert(Input i)
            {
                float3 view = TransformWorldToView(TransformObjectToWorld(float3(0, 0, 0)));
                float radius = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                view.xy += i.pos.xy * radius * 2;
                Varyings o;
                o.clip = TransformWViewToHClip(view);
                o.uv = i.pos.xy * 2;
                o.eye = -view.z;
                o.radius = radius;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float d = saturate(1 - length(i.uv));
                float glow = d * d * d + d * d * d * d * d * d;
                float scene = LinearEyeDepth(SampleSceneDepth(i.clip.xy / _ScaledScreenParams.xy), _ZBufferParams);
                float open = saturate((scene - (i.eye - i.radius * 0.6)) / i.radius);
                float near = saturate((i.eye - 0.5) / 1.5);
                return half4(_Color.rgb * (glow * open * near * ComputeFogIntensity(i.fog)), 1);
            }
            ENDHLSL
        }
    }
}
