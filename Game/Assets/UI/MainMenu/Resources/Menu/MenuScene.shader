// Живой фон меню одним проходом: параллакс, шестерня, стрелки Биг-Бена, фонари, отражения, туман и три слоя дождя.
// Все координаты заданы в пикселях референса 1672x941.
Shader "Hidden/ThirteenthHour/MenuScene"
{
    Properties
    {
        _MainTex ("Фон", 2D) = "black" {}
        _Noise ("Дождь (RGB) и туман (A)", 2D) = "black" {}
        _Masks ("Туман, дорога, спокойная зона", 2D) = "black" {}
        _Gear ("Шестерня", 2D) = "black" {}
        _CogTex ("Шестерня инвентаря", 2D) = "black" {}
        _FogColor ("Туман", Color) = (0.21, 0.30, 0.34, 1)
        _RainColor ("Дождь", Color) = (0.72, 0.80, 0.86, 1)
        _LampColor ("Фонари", Color) = (0.87, 0.64, 0.34, 1)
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
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Noise, _Masks, _Gear, _CogTex;
            float4 _Cog;         // шестерня инвентаря и журнала: x, y, поворот, включена
            float4 _CogDial;     // циферблат, за ободом которого она вращается: x, y, радиус
            float4 _FogColor, _RainColor, _LampColor;
            float4 _Lamps[10];   // x, y, радиус, сила
            float4 _State;       // время, зажигание фонарей, туман, дождь
            float4 _Move;        // параллакс x, y; поворот шестерни; угол минутной стрелки
            float4 _Reveal;      // яркость кадра, проявление часов, механика (1 — главное меню), мокрая дорога
            float _Alpha;

            struct v2f { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            float Segment(float2 p, float2 end, float width)
            {
                float h = saturate(dot(p, end) / dot(end, end));
                return saturate(width + 0.6 - length(p - end * h));
            }

            float4 frag(v2f i) : SV_Target
            {
                const float2 size = float2(1672, 941);
                float t = _State.x;
                float2 screen = float2(i.uv.x, 1 - i.uv.y) * size;
                // Параллакс только в правой части: часы и место под кнопками неподвижны.
                float depth = smoothstep(560, 900, screen.x);
                float2 p = lerp(screen, size * 0.5 + (screen - size * 0.5) * 0.994 + _Move.xy, depth);

                float4 masks = tex2D(_Masks, float2(p.x / size.x, 1 - p.y / size.y));
                float road = masks.g * max(_Reveal.z, _Reveal.w);
                float2 look = p;
                look.x += sin(p.y * 0.42 + t * 2.1) * 0.9 * road;
                float3 colour = tex2D(_MainTex, float2(look.x / size.x, 1 - look.y / size.y)).rgb;
                float light = dot(colour, float3(0.3, 0.59, 0.11));
                float ripple = tex2D(_Noise, p / float2(260, 40) + float2(0, t * 0.11)).a - 0.5;
                colour *= 1 + road * ripple * saturate(light * 6) * 0.5;

                if (_Reveal.z > 0.5)
                {
                    // Шестерня часового механизма: вращается за ободом, тень от обода неподвижна.
                    float2 q = p - float2(337.5, 84.2);
                    float outside = length(p - float2(81.5, 226.3)) - 267.5;
                    if (dot(q, q) < 8100 && outside > 0)
                    {
                        float s, c;
                        sincos(-_Move.z, s, c);
                        float2 r = float2(c * q.x - s * q.y, s * q.x + c * q.y);
                        float4 gear = tex2D(_Gear, float2(r.x / 180 + 0.5, 0.5 - r.y / 180));
                        float shade = lerp(0.35, 1.0, saturate(outside / 70));
                        float glint = pow(saturate(dot(normalize(q + 0.001), float2(0.55, -0.83))), 24) * (0.5 + 0.5 * sin(t * 0.9));
                        colour = lerp(colour, gear.rgb * (shade + glint * 0.5), gear.a * saturate(outside));
                    }
                    // Медленный блик по бронзе обода.
                    float ring = saturate(1 - abs(outside + 22) / 30);
                    float sweep = atan2(p.y - 226.3, p.x - 81.5);
                    colour *= 1 + ring * exp(-pow((sweep + 1.0 + 0.55 * sin(t * 0.23)) * 6, 2)) * 0.45;
                    // Стрелки Биг-Бена.
                    float2 face = p - float2(1542, 242.8);
                    if (dot(face, face) < 625)
                    {
                        float minute = _Move.w;
                        float hour = (minute - 5.683) / 12; // в начальный момент как на референсе: минутная на 54, часовая на 12
                        float ink = max(Segment(face, float2(sin(minute), -cos(minute)) * 18, 0.7),
                                        Segment(face, float2(sin(hour), -cos(hour)) * 11, 1.2));
                        ink = max(ink, saturate(3 - length(face)));
                        colour = lerp(colour, float3(0.016, 0.011, 0.006), ink * 0.95);
                    }
                }

                // Инвентарь и журнал: малая шестерня вращается за большим циферблатом.
                if (_Cog.w > 0.5)
                {
                    float2 q = p - _Cog.xy;
                    float beyond = length(p - _CogDial.xy) - _CogDial.z;
                    if (dot(q, q) < 4900 && beyond > 0)
                    {
                        float s, c;
                        sincos(-_Cog.z, s, c);
                        float2 r = float2(c * q.x - s * q.y, s * q.x + c * q.y);
                        float4 cog = tex2D(_CogTex, float2(r.x / 144 + 0.5, 0.5 - r.y / 144));
                        colour = lerp(colour, cog.rgb * lerp(0.55, 1.0, saturate(beyond / 24)), cog.a * saturate(beyond));
                    }
                }

                // Газовые фонари: мягкое неровное горение и подсветка мокрого воздуха.
                float glow = 0;
                for (int n = 0; n < 10; n++)
                {
                    float4 lamp = _Lamps[n];
                    if (lamp.w <= 0) continue;
                    float2 d = (p - lamp.xy) / lamp.z;
                    float near = exp(-dot(d, d) * 1.4) * lamp.w;
                    float flicker = 0.55 * sin(t * 7.3 + n * 2.1) * sin(t * 3.1 + n * 5.7) + (tex2D(_Noise, float2(t * 0.19, n * 0.137)).a - 0.5) * 1.4;
                    colour *= 1 + near * flicker * 0.17;
                    colour += _LampColor.rgb * near * (0.012 + 0.012 * flicker);
                    colour *= 1 - saturate(near * 1.5) * (1 - _State.y) * 0.85;
                    float wide = exp(-dot(d, d) * 0.22) * lamp.w;
                    colour += _LampColor.rgb * wide * 0.006 * (1 + flicker) * _State.y;
                    glow = max(glow, wide);
                    // Отражение того же фонаря на дороге ниже.
                    colour *= 1 + road * exp(-pow((p.x - lamp.x) / lamp.z, 2)) * flicker * 0.06;
                }

                // Туман: две медленные волны шума под нарисованной маской.
                float drift = t;
                float a = tex2D(_Noise, p / float2(760, 430) + drift * float2(0.0085, 0.0012)).a;
                float b = tex2D(_Noise, p / float2(410, 250) - drift * float2(0.0121, 0.0021)).a;
                float cloud = smoothstep(0.12, 0.62, a * b * 1.6 + a * 0.15);
                colour = lerp(colour, _FogColor.rgb + _LampColor.rgb * glow * 0.05, masks.r * cloud * _State.z * 0.4);

                // Дождь под небольшим углом: дальний, средний и ближний слой.
                float2 slant = float2(p.x + p.y * 0.14, p.y);
                float far = tex2D(_Noise, (slant - float2(0, t * 520)) / float2(390, -390)).r;
                float middle = tex2D(_Noise, (slant - float2(0, t * 820)) / float2(520, -520) + 0.37).g;
                float close = tex2D(_Noise, (slant - float2(0, t * 1320)) / float2(760, -760) + 0.71).b;
                float rain = far * 0.075 + middle * 0.10 + close * 0.075;
                float3 drop = lerp(_RainColor.rgb, _LampColor.rgb * 2.2, saturate(glow * 1.3));
                colour += drop * rain * (0.35 + glow * 1.4) * (1 - masks.b * 0.82) * _State.w * 0.55;

                float corner = 1 - smoothstep(280, 430, length(screen - float2(80, 90)));
                colour *= _Reveal.x * lerp(1, _Reveal.y, corner);
                #ifndef UNITY_COLORSPACE_GAMMA
                // OnGUI пишет в кадр без перевода в sRGB: переводим сами, иначе фон темнее референса.
                colour = LinearToGammaSpace(colour);
                #endif
                return float4(colour, _Alpha);
            }
            ENDCG
        }
    }
}
