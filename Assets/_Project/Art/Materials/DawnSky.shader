Shader "TED/DawnSky"
{
    // Bầu trời vẽ bằng công thức, không cần ảnh: ngày có mây bông và đồi xa, đêm có sao lấp lánh, dải ngân hà mờ và trăng.
    // _Night do DayNightLighting đặt (0 ngày, 1 đêm).
    Properties
    {
        _Night("Đêm", Range(0,1)) = 0
        _DayTop("Ngày: đỉnh trời", Color) = (0.36,0.64,0.90,1)
        _DayMid("Ngày: giữa", Color) = (0.62,0.83,0.95,1)
        _DayLow("Ngày: chân trời", Color) = (0.94,0.94,0.91,1)
        _NightTop("Đêm: đỉnh trời", Color) = (0.05,0.07,0.20,1)
        _NightMid("Đêm: giữa", Color) = (0.10,0.14,0.34,1)
        _NightLow("Đêm: chân trời", Color) = (0.27,0.30,0.54,1)
        _CloudAmount("Lượng mây", Range(0,1)) = 0.5
        _StarAmount("Lượng sao", Range(0,1)) = 0.55
        _MoonDir("Hướng trăng", Vector) = (0.42,0.20,0.87,0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Night, _CloudAmount, _StarAmount;
            float4 _DayTop, _DayMid, _DayLow, _NightTop, _NightMid, _NightLow, _MoonDir;
            CBUFFER_END

            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float3 p : POSITION) { V o; o.pos = TransformObjectToHClip(p); o.dir = p; return o; }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float3 hash33(float3 p) { p = frac(p * float3(.1031, .1030, .0973)); p += dot(p, p.yxz + 33.33); return frac((p.xxy + p.yxx) * p.zyx); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1,0)), f.x), lerp(hash21(i + float2(0,1)), hash21(i + 1), f.x), f.y);
            }
            float fbm(float2 p)
            {
                float s = 0, a = .5;
                for (int k = 0; k < 4; k++) { s += a * noise(p); p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p) + 7.1; a *= .5; }
                return s;
            }
            // Sao nằm trong lưới 3D quanh người xem; mỗi ô nhiều nhất một sao, nhấp nháy lệch nhịp.
            float3 stars(float3 d, float n, float chance, float size, float twinkle)
            {
                float3 p = d * n, c = floor(p), h = hash33(c);
                if (h.x > chance) return 0;
                float3 q = c + .5 + (hash33(c + 17.3) - .5) * .5;
                float r = size * lerp(.6, 1.25, h.y);
                float core = 1 - smoothstep(r * .25, r, length(p - q));
                float t = 1 - twinkle + twinkle * (.5 + .5 * sin(_Time.y * lerp(1.2, 3.6, h.z) + h.y * 40));
                return core * t * lerp(float3(.78, .87, 1), float3(1, .93, .80), h.z);
            }
            float ridge(float a, float seed)
            {
                return .5 + .28 * sin(a * 3 + seed) + .16 * sin(a * 7 + seed * 2.3) + .10 * sin(a * 13 + seed * 4.1) + .03 * sin(a * 29 + seed);
            }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y, up = saturate(h);
                float3 day = lerp(lerp(_DayLow.rgb, _DayMid.rgb, smoothstep(0, .20, up)), _DayTop.rgb, smoothstep(.15, .75, up));
                float3 night = lerp(lerp(_NightLow.rgb, _NightMid.rgb, smoothstep(0, .22, up)), _NightTop.rgb, smoothstep(.15, .7, up));

                // Nắng: đĩa mềm và quầng ấm.
                float sd = saturate(dot(d, _MainLightPosition.xyz));
                day += float3(1, .82, .55) * (pow(sd, 24) * .16 + smoothstep(.9988, .9994, sd) * 1.2);

                // Mây bông.
                float2 uv = d.xz / (max(h, 0) + .22) * 1.15 + _Time.y * float2(.006, .002);
                float m = fbm(uv), lo = lerp(.68, .40, _CloudAmount);
                float cloud = smoothstep(lo, lo + .13, m) * smoothstep(.02, .14, h);
                float lit = saturate(.5 + (m - fbm(uv + float2(.10, .14))) * 3.2);
                day = lerp(day, lerp(_DayMid.rgb * .55 + float3(.40, .33, .38), float3(1, .985, .96), lit), cloud * .92);

                if (_Night > .01)
                {
                    float band = exp(-pow(dot(d, normalize(float3(.55, .52, -.65))) * 3.6, 2));
                    float3 s = stars(d, 95, .30 + .55 * _StarAmount, .20, .55) * .85 + stars(d, 34, .10 + .32 * _StarAmount, .13, .8) * 1.7;
                    s += stars(d, 150, band * .8, .24, .3) * .5;
                    night += float3(.10, .10, .22) * band * fbm(d.xz * 5 + d.y * 3) * .55;
                    float3 md = normalize(_MoonDir.xyz);
                    float ang = acos(clamp(dot(d, md), -1, 1));
                    float disc = 1 - smoothstep(.036, .0385, ang);
                    float bite = smoothstep(.030, .044, acos(clamp(dot(d, normalize(md + float3(.022, .012, 0))), -1, 1)));
                    s *= (1 - disc) * (1 - cloud * .75) * smoothstep(.0, .10, h);
                    night = lerp(night, _NightMid.rgb * 1.35, cloud * .38);
                    night += s;
                    night += float3(.55, .65, .95) * (exp(-ang * 9) * .30 + exp(-ang * 34) * .28);
                    night = lerp(night, float3(1.0, .96, .84), disc * lerp(.18, 1, bite));
                }
                float3 col = lerp(day, night, smoothstep(0, 1, _Night));

                // Hai lớp đồi xa mờ dần vào chân trời.
                float a = atan2(d.x, d.z);
                float far = .035 + .060 * ridge(a, 1.7), near = .008 + .042 * ridge(a, 4.9);
                float3 low = lerp(_DayLow.rgb, _NightLow.rgb, _Night);
                float3 cf = lerp(low, lerp(float3(.33, .58, .68), float3(.035, .05, .16), _Night), .50);
                float3 cn = lerp(low, lerp(float3(.25, .50, .38), float3(.02, .035, .10), _Night), .66);
                col = lerp(col, lerp(low, cf, saturate(h / far + .15)), 1 - smoothstep(far - .0015, far + .0015, h));
                col = lerp(col, lerp(low, cn, saturate(h / near * .8 + .2)), 1 - smoothstep(near - .0015, near + .0015, h));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
