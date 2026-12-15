Shader "Hakoniwa/BlendSkybox"
{
    Properties
    {
        _TexA ("Bright Sky (LatLong)", 2D) = "black" {}
        _Blend ("Night Blend", Range(0, 1)) = 0
        _Exposure ("Exposure", Float) = 1
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Saturation ("Saturation", Range(0, 2)) = 1
        _Yaw ("Yaw", Range(0, 360)) = 20
        _PitchA ("Bright Pitch", Float) = 24
        _MoonDir ("Moon Direction", Vector) = (0.35, 0.45, -0.82, 0)
        _GalaxyNormal ("Galaxy Plane Normal", Vector) = (0.45, 0.35, -0.82, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _TexA;
            float _Blend;
            float _Exposure;
            fixed4 _Tint;
            float _Saturation;
            float _Yaw;
            float _PitchA;
            float4 _MoonDir;
            float4 _GalaxyNormal;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i + float3(0.0, 0.0, 0.0));
                float n100 = Hash31(i + float3(1.0, 0.0, 0.0));
                float n010 = Hash31(i + float3(0.0, 1.0, 0.0));
                float n110 = Hash31(i + float3(1.0, 1.0, 0.0));
                float n001 = Hash31(i + float3(0.0, 0.0, 1.0));
                float n101 = Hash31(i + float3(1.0, 0.0, 1.0));
                float n011 = Hash31(i + float3(0.0, 1.0, 1.0));
                float n111 = Hash31(i + float3(1.0, 1.0, 1.0));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            float Fbm3(float3 p)
            {
                float v = Noise3(p) * 0.65;
                v += Noise3(p * 2.03 + float3(17.1, 3.7, 9.3)) * 0.35;
                return v;
            }

            // 对采样方向做纯旋转（偏航 + 俯仰），保持球面等距，不产生极点拉伸/接缝
            float3 RotateSky(float3 dir, float yawDeg, float pitchDeg)
            {
                float ang = yawDeg * UNITY_PI / 180.0;
                float cs = cos(ang);
                float sn = sin(ang);
                float3 d = float3(dir.x * cs - dir.z * sn, dir.y, dir.x * sn + dir.z * cs);
                float pitch = pitchDeg * UNITY_PI / 180.0;
                float cp = cos(pitch);
                float sp = sin(pitch);
                return float3(d.x, d.y * cp + d.z * sp, -d.y * sp + d.z * cp);
            }

            float2 EquirectUV(float3 d)
            {
                float u = atan2(d.z, d.x) / (2.0 * UNITY_PI) + 0.5;
                float v = asin(clamp(d.y, -1.0, 1.0)) / UNITY_PI + 0.5;
                return float2(u, v);
            }

            // 球面均匀星点：在等距柱状网格的 3x3 邻格里找星，用球面弦长算圆点，无极点/接缝问题
            float3 StarLayer(float3 rd, float2 grid, float density, float bright,
                             float rMin, float rMax, float seed, float bandBoost)
            {
                float2 uv = EquirectUV(rd);
                float2 baseCell = floor(uv * grid);
                float3 acc = float3(0.0, 0.0, 0.0);
                float cellDensity = saturate(density * (0.45 + 0.70 * bandBoost));

                for (int oy = -1; oy <= 1; oy++)
                {
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        float2 cell = baseCell + float2((float)ox, (float)oy);
                        cell.x = cell.x - floor(cell.x / grid.x) * grid.x;
                        if (cell.y < 0.0 || cell.y >= grid.y)
                        {
                            continue;
                        }

                        float2 id = cell + seed * 71.0;
                        float rnd = Hash21(id);
                        if (rnd > cellDensity)
                        {
                            continue;
                        }

                        float2 jitter = float2(0.14 + 0.72 * Hash21(id + 1.9),
                                               0.14 + 0.72 * Hash21(id + 4.3));
                        float2 suv = (cell + jitter) / grid;
                        float lon = (suv.x - 0.5) * 2.0 * UNITY_PI;
                        float lat = (suv.y - 0.5) * UNITY_PI;
                        float cl = cos(lat);
                        float3 sd = float3(cl * cos(lon), sin(lat), cl * sin(lon));
                        float dist = length(rd - sd);

                        float sizeVar = Hash21(id + 7.1);
                        float rad = lerp(rMin, rMax, sizeVar * sizeVar);
                        float b = pow(Hash21(id + 11.7), 2.0);
                        float core = exp(-(dist * dist) / max(rad * rad, 1e-8));
                        float halo = exp(-(dist * dist) / max(rad * rad * 3.0, 1e-8)) * 0.045;
                        float tw = 0.74 + 0.26 * sin(_Time.y * (1.3 + 4.0 * sizeVar) + rnd * 57.0);

                        float3 tint = lerp(float3(0.72, 0.84, 1.0), float3(1.0, 0.86, 0.68),
                                           Hash21(id + 17.3));
                        tint = lerp(tint, float3(1.0, 1.0, 1.0), 0.45);
                        acc += tint * (core + halo) * b * bright * tw * (0.60 + 0.60 * bandBoost);
                    }
                }
                return acc;
            }

            float3 NightSky(float3 rd)
            {
                // 夜空渐变：地平线深蓝 -> 天顶近黑
                float up = saturate(rd.y);
                float3 horizon = float3(0.022, 0.034, 0.090);
                float3 mid = float3(0.007, 0.013, 0.040);
                float3 zenith = float3(0.0025, 0.0045, 0.016);
                float3 col = lerp(horizon, mid, smoothstep(0.0, 0.32, up));
                col = lerp(col, zenith, smoothstep(0.28, 0.95, up));

                // 地平线附近一点冷色薄雾光，让天空有层次
                float hg = exp(-abs(rd.y) * 7.0);
                col += float3(0.018, 0.030, 0.075) * hg;

                // 银河：通过天球的大圆带 + 噪声云团/暗尘
                float3 gn = normalize(_GalaxyNormal.xyz);
                float gd = dot(rd, gn);
                float band = exp(-(gd * gd) / (0.20 * 0.20));
                float warp = Fbm3(rd * 3.2 + float3(2.1, 5.3, 1.7));
                float n1 = Fbm3(rd * 5.2 + warp * 1.7 + float3(4.0, 1.0, 8.0));
                float n2 = Fbm3(rd * 10.0 + warp * 2.4 + float3(11.0, 7.0, 2.0));
                float clouds = smoothstep(0.34, 0.78, n1);
                float dust = smoothstep(0.42, 0.72, n2) * smoothstep(0.15, 0.55, n1);

                float gran = 0.70 + 0.60 * n2;
                float3 mwCol = lerp(float3(0.06, 0.09, 0.26), float3(0.28, 0.30, 0.62), clouds);
                mwCol = lerp(mwCol, float3(0.56, 0.43, 0.70), clouds * 0.50);
                col += mwCol * gran * band * (0.28 + 0.92 * clouds) * 0.58;
                col *= 1.0 - band * dust * 0.40;

                // 星点：三档密度/大小，银河带里更密更亮
                float bandBoost = 0.25 + 2.20 * band;
                col += StarLayer(rd, float2(84.0, 42.0), 0.10, 2.6, 0.0016, 0.0030, 1.0, bandBoost);
                col += StarLayer(rd, float2(150.0, 75.0), 0.32, 1.2, 0.0009, 0.0017, 2.0, bandBoost);
                col += StarLayer(rd, float2(260.0, 130.0), 0.50, 0.50, 0.00045, 0.0009, 3.0, bandBoost);

                // 月亮：亮盘 + 月海暗纹 + 两层月晕
                float3 md = normalize(_MoonDir.xyz);
                float mang = acos(clamp(dot(rd, md), -1.0, 1.0));
                float disk = smoothstep(0.038, 0.034, mang);
                float halo = exp(-mang * 18.0) * 0.52 + exp(-mang * 4.5) * 0.16;
                col += float3(0.45, 0.62, 1.0) * halo * 0.32;

                float3 moonTangent = normalize(cross(md, float3(0.0, 1.0, 0.001)));
                float3 moonBitangent = cross(md, moonTangent);
                float2 muv = float2(dot(rd, moonTangent), dot(rd, moonBitangent)) / 0.035;
                float maria = Fbm3(float3(muv * 1.8, 2.3));
                float3 moonCol = float3(2.0, 1.96, 1.82) * lerp(0.78, 1.0, smoothstep(0.32, 0.68, maria));
                col = lerp(col, moonCol, disk);

                return col;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float3 rd = RotateSky(dir, _Yaw, 0.0);

                fixed3 bright = tex2D(_TexA, EquirectUV(RotateSky(rd, 0.0, _PitchA))).rgb;
                fixed3 col = bright;
                if (_Blend > 0.001)
                {
                    col = lerp(bright, NightSky(rd), _Blend);
                }

                float lum = dot(col, float3(0.299, 0.587, 0.114));
                col = lerp(float3(lum, lum, lum), col, _Saturation);
                col = col * _Tint.rgb * _Exposure;

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
