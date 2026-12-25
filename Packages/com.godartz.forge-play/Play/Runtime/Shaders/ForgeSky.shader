// Céu do laboratório: degradê, sol, lua, estrelas e nuvens. Todas as cores vêm prontas do código.
Shader "Hidden/GodArtz/Forge/Sky" {
    Properties {
        _Top ("Alto", Color) = (0.2, 0.4, 0.8, 1) _Horizon ("Horizonte", Color) = (0.7, 0.8, 0.95, 1) _Ground ("Chao", Color) = (0.2, 0.2, 0.2, 1)
        _SunColor ("Sol", Color) = (1, 1, 1, 1) _CloudColor ("Nuvem", Color) = (1, 1, 1, 1)
        // Importar um arquivo no Play refaz o material: o que não estiver declarado aqui se perde e vira zero.
        _Drift ("Drift", Vector) = (0, 0, 0, 0)
        _Flash ("Flash", Vector) = (0, 0, 0, 0)
        _SunDir ("SunDir", Vector) = (0, 0, 0, 0)
        _MoonDir ("MoonDir", Vector) = (0, 0, 0, 0)
        _Stars ("Stars", Float) = 0
        _Cover ("Cover", Float) = 0
        _Haze ("Haze", Float) = 0
    }
    SubShader {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            half4 _Top, _Horizon, _Ground, _SunColor, _CloudColor;
            float4 _SunDir, _MoonDir, _Drift, _Flash;
            float _Cover, _Stars, _Haze;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata_base v) {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float hash3(float3 p) { p = frac(p * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yzx + 33.33); return frac((p.x + p.y) * p.z); }
            float noise(float2 p) {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }
            float fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 5; k++) { s += a * noise(p); p = p * 2.03 + 17.1; a *= 0.5; } return s; }

            // Um raio desce torto das nuvens ao horizonte. side: quanto ao lado dele; h: altura.
            float bolt(float side, float h, float seed, float thin) {
                float bend = (noise(float2(h * 7, seed)) - 0.5) * 0.22 + (noise(float2(h * 31, seed + 9)) - 0.5) * 0.06 + (noise(float2(h * 90, seed + 21)) - 0.5) * 0.02;
                float off = abs(side - bend);
                return smoothstep(thin, thin * 0.3, off) * 2.2 + 0.0035 / (off + 0.012) * 0.6;
            }

            half4 frag(v2f i) : SV_Target {
                float3 d = normalize(i.dir);
                float up = saturate(d.y);
                half3 c = lerp(_Horizon.rgb, _Top.rgb, pow(up, 0.55));
                float open = 1 - _Cover;

                // Estrelas numa grade fixa no céu, com brilho e tamanho sorteados
                float3 g = d * 160, cell = floor(g);
                float h = hash3(cell);
                float star = step(0.9965, h) * smoothstep(0.5, 0.1, length(frac(g) - 0.5));
                c += star * _Stars * open * smoothstep(0.02, 0.25, d.y) * (0.4 + 0.6 * frac(h * 977));

                float s = saturate(dot(d, _SunDir.xyz));
                c += _SunColor.rgb * (smoothstep(0.9994, 0.9997, s) * 6 + pow(s, 350) * 0.5 + pow(s, 12) * 0.18) * _SunDir.w * lerp(open, 1, 0.15);
                float m = saturate(dot(d, _MoonDir.xyz));
                c += half3(0.85, 0.9, 1) * (smoothstep(0.99965, 0.9998, m) * 1.4 + pow(m, 600) * 0.12) * _MoonDir.w * lerp(open, 1, 0.1);

                float2 uv = d.xz / (d.y + 0.12) * 1.1 + _Drift.xy;
                float n = fbm(uv);
                float cloud = smoothstep(1 - _Cover * 1.05, 1.35 - _Cover * 0.85, n + 0.25) * smoothstep(0.0, 0.12, d.y);
                c = lerp(c, _CloudColor.rgb * (0.72 + 0.5 * fbm(uv * 1.7 + 4)), cloud);

                c = lerp(c, _Ground.rgb, smoothstep(0.0, -0.06, d.y));
                // A neblina cobre o horizonte primeiro; sem isso o chão sumiria antes do céu.
                c = lerp(c, _Horizon.rgb, saturate(_Haze * (1.6 - up * 1.2)));
                float2 flat = normalize(d.xz + 1e-5);
                float ahead = dot(flat, _Flash.xy);
                if (_Flash.w > 0) {
                    // As nuvens acendem por dentro, mais fortes perto do raio.
                    float lit = _Flash.w * (0.22 + 0.78 * pow(saturate(ahead * 0.5 + 0.5), 5)) * (0.45 + 0.9 * fbm(uv * 1.3 + _Flash.z)) * smoothstep(-0.06, 0, d.y);
                    c += half3(0.62, 0.72, 1) * lit * 0.55;
                    if (ahead > 0.5) {
                        float side = flat.x * _Flash.y - flat.y * _Flash.x;
                        float top = 0.72, h = d.y;
                        float shown = smoothstep(top, top - 0.25, h) * smoothstep(-0.02, 0.01, h);
                        float b = bolt(side, h, _Flash.z, 0.0045);
                        // Um galho que sai do meio para o lado.
                        float from = 0.34 + 0.12 * frac(_Flash.z * 7.7), way = frac(_Flash.z * 3.1) > 0.5 ? 1 : -1;
                        b += bolt(side - way * (from - h) * 0.75, h, _Flash.z, 0.0028) * 0.55 * step(h, from) * smoothstep(0.03, 0.09, h);
                        c += half3(0.8, 0.87, 1) * b * shown * saturate(_Flash.w * 1.6);
                    }
                }
                return half4(c, 1);
            }
            ENDCG
        }
    }
}
