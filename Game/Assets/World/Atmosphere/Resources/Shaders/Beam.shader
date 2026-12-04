// Луч света из окна: прибавляет яркость вдоль полотна, тает по краям, к концу, у стен и вблизи, внутри плывёт пыль.
Shader "ThirteenthHour/Beam"
{
    Properties { _Color ("Цвет", Color) = (0.1, 0.13, 0.2, 1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+5" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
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

            struct Input { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings vert(Input i)
            {
                Varyings o;
                o.world = TransformObjectToWorld(i.pos.xyz);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float across = smoothstep(0, 1, 1 - abs(i.uv.x * 2 - 1));
                float along = (1 - i.uv.y) * smoothstep(0, 0.12, i.uv.y);
                float dust = 0.82 + 0.18 * sin(i.uv.x * 19 + sin(i.uv.y * 7 + _Time.y * 0.35) * 2) * sin(i.uv.y * 11 - _Time.y * 0.5);
                // Полотно, видимое с ребра, выдало бы себя полоской.
                float facing = abs(dot(normalize(i.normal), normalize(GetWorldSpaceViewDir(i.world))));
                float eye = -TransformWorldToView(i.world).z;
                float scene = LinearEyeDepth(SampleSceneDepth(i.clip.xy / _ScaledScreenParams.xy), _ZBufferParams);
                float soft = saturate((scene - eye) / 0.8) * saturate((eye - 0.5) / 2);
                return half4(_Color.rgb * (across * along * dust * facing * facing * soft * ComputeFogIntensity(i.fog)), 1);
            }
            ENDHLSL
        }
    }
}
