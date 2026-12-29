// Acabamento da foto do estúdio: desfoques, brilhos, filtros e efeitos. Tudo próprio do Forge.
// As medidas são partes da altura da imagem, nunca pixels: a miniatura, a prévia e a foto grande saem iguais.
Shader "Hidden/GodArtz/Forge/Finish" {
    Properties {
        _MainTex ("Imagem", 2D) = "black" {} _Glow ("Brilho", 2D) = "black" {}
        // Importar um arquivo no Play refaz o material: o que não estiver declarado aqui se perde e vira zero.
        _Aspect ("Aspect", Float) = 1.3333
        _Mode ("Mode", Float) = 0
        _Radius ("Radius", Float) = 0
        _Focus ("Focus", Vector) = (0, 1, 0.5, 0)
        _Limit ("Limit", Float) = 0
        _Way ("Way", Vector) = (0, 0, 0, 0)
        _GlowTint ("GlowTint", Vector) = (0, 0, 0, 0)
        _Split ("Split", Float) = 0
        _Power ("Power", Float) = 0
        _Gain ("Gain", Vector) = (1, 1, 1, 0)
        _Tone ("Tone", Vector) = (1, 1, 0, 0)
        _Shade ("Shade", Vector) = (0, 0, 0, 0)
        _High ("High", Vector) = (0, 0, 0, 0)
        _DuoA ("DuoA", Vector) = (0, 0, 0, 0)
        _DuoB ("DuoB", Vector) = (0, 0, 0, 0)
        _Adjust ("Adjust", Vector) = (0, 0, 0, 0)
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #pragma target 3.0
    sampler2D _MainTex, _Glow, _Glass;
    float _GlassOn;
    float4 _MainTex_TexelSize, _Focus, _Way, _GlowTint, _Gain, _Tone, _Shade, _High, _DuoA, _DuoB, _Adjust;
    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
    float _Aspect, _Mode, _Radius, _Limit, _Split, _Power;
    float _Fx[14];
    float4 Raw(float2 uv) { return tex2Dlod(_MainTex, float4(uv, 0, 0)); }
    float Lum(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }
    float Hash(float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }
    // Coração com a ponta para baixo, dentro do círculo de raio 1
    float Heart(float2 p) { p = float2(p.x * 1.16, p.y * 1.16 + 0.12); float a = dot(p, p) - 1; a = a + 0.12; return a * a * a - p.x * p.x * p.y * p.y * p.y; }
    ENDCG

    SubShader {
        Cull Off ZWrite Off ZTest Always

        Pass { // 0: a distância de cada ponto vai junto, no lugar da transparência
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float2 duv = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) duv.y = 1 - duv.y;
                #endif
                return float4(tex2D(_MainTex, i.uv).rgb, min(LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, duv)), 900));
            }
            ENDCG
        }

        Pass { // 1: desfoque
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #define TAPS 80
            // 1 fundo, 2 fundo em corações, 3 fundo correndo, 4 miniatura, 5 bordas, 6 zoom, 7 giro
            bool Deep() { return _Mode < 3.5; }
            float Coc(float d) { return smoothstep(_Focus.x, _Focus.x + _Focus.y, d); }
            // O vidro do letreiro: x é quanto dele é desenho ou borda, y é se há vidro aqui. Quem está na frente dele o esconde.
            float2 Glass(float2 uv, float behind) {
                if (_GlassOn < 0.5 || !Deep()) return 0;
                float4 g = tex2Dlod(_Glass, float4(uv, 0, 0));
                return g.r > behind + 0.01 ? 0 : g.gb * (1 - Coc(g.r));
            }
            float4 frag(v2f_img i) : SV_Target {
                float4 c = Raw(i.uv);
                float2 glass = Glass(i.uv, c.a);
                float2 o = (i.uv - 0.5) * 2;
                float k0 = Deep() ? Coc(c.a) : _Mode < 4.5 ? smoothstep(0.1, 0.42, abs(i.uv.y - _Focus.z)) : smoothstep(0.32, 1.25, length(o));
                if (k0 < 0.02) return float4(c.rgb, 1);
                float n = max(1 - glass.x, 0.001);
                float3 sum = c.rgb * n;
                if (_Mode > 2.5 && _Mode < 3.5 || _Mode > 5.5) {
                    // Em linha: para o lado, para o meio ou em volta dele
                    for (int j = -16; j <= 16; j++) {
                        float t = j / 16.0 * _Radius * k0;
                        float2 uv = i.uv;
                        if (_Mode < 3.5) uv.x += t * 3;
                        else if (_Mode < 6.5) uv = 0.5 + (uv - 0.5) * (1 + t * 3.2);
                        else {
                            float2 p = (uv - 0.5) * float2(_Aspect, 1);
                            float s, co;
                            sincos(t * 3.4, s, co);
                            uv = float2(p.x * co - p.y * s, p.x * s + p.y * co) / float2(_Aspect, 1) + 0.5;
                        }
                        float4 q = Raw(uv);
                        // Quem está nítido na frente não vaza para o fundo.
                        float w = _Mode < 3.5 ? smoothstep(0, 0.5, Coc(q.a) / k0) : 1;
                        float2 g = Glass(uv, q.a);
                        w *= (1 - g.x) * (1 - 0.98 * abs(g.y - glass.y));
                        sum += min(q.rgb, 12) * w;
                        n += w;
                    }
                    return float4(lerp(sum / n, c.rgb, glass.x), 1);
                }
                // Cada ponto começa num lugar da mancha: sem isso a borda de quem está nítido vira riscos.
                float jit = frac(52.9829189 * frac(dot(floor(i.uv * _MainTex_TexelSize.zw), float2(0.06711056, 0.00583715))));
                for (int k = 1; k <= TAPS; k++) {
                    float r = sqrt((k - jit) / (float)TAPS), a = k * 2.39996 + jit * 6.28318;
                    float2 p = float2(cos(a), sin(a)) * r;
                    // A mancha sai virada em relação à amostra.
                    if (_Mode > 1.5 && _Mode < 2.5 && Heart(-p) > 0) continue;
                    float2 at = i.uv + p * float2(1 / _Aspect, 1) * _Radius * k0;
                    float4 q = Raw(at);
                    float w = Deep() ? smoothstep(0, 0.5, Coc(q.a) / k0) : 1;
                    // As letras não se espalham, e o vidro não se mistura com o que está fora dele.
                    float2 g = Glass(at, q.a);
                    w *= (1 - g.x) * (1 - 0.98 * abs(g.y - glass.y));
                    // As luzes mandam mais, como numa lente de verdade.
                    float lit = saturate(max(q.r, max(q.g, q.b)) - (_Mode > 1.5 && _Mode < 2.5 ? 0.35 : 0.7));
                    w *= 1 + (_Mode > 1.5 && _Mode < 2.5 ? 30 * lit * lit : 5 * lit);
                    sum += min(q.rgb, 12) * w;
                    n += w;
                }
                return float4(lerp(sum / n, c.rgb, glass.x), 1);
            }
            ENDCG
        }

        Pass { // 2: o que brilha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float2 t = _MainTex_TexelSize.xy;
                float3 c = (Raw(i.uv + t * float2(-1, -1)).rgb + Raw(i.uv + t * float2(1, -1)).rgb + Raw(i.uv + t * float2(-1, 1)).rgb + Raw(i.uv + t).rgb) * 0.25;
                return float4(min(c, 6) * smoothstep(_Limit, _Limit + 0.3, pow(max(c.r, max(c.g, c.b)), 0.4545)), 1);
            }
            ENDCG
        }

        Pass { // 3: espalha numa direção
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float3 sum = 0;
                float n = 0;
                for (int k = -8; k <= 8; k++) {
                    float w = exp(-k * k / 18.0);
                    sum += Raw(i.uv + _Way.xy * k / 8).rgb * w;
                    n += w;
                }
                return float4(sum / n, 1);
            }
            ENDCG
        }

        Pass { // 4: soma
            Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target { return float4(Raw(i.uv).rgb, 1); }
            ENDCG
        }

        Pass { // 5: brilho, filtro e efeitos
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float3 Take(float2 uv) {
                uv = saturate(uv);
                return min(LinearToGammaSpace(max(0, Raw(uv).rgb + tex2Dlod(_Glow, float4(uv, 0, 0)).rgb * _GlowTint.rgb)), 2);
            }
            float Edge(float2 uv) {
                float2 e = float2(1 / _Aspect, 1) / 520;
                float a = Lum(Take(uv + e * float2(-1, 1))), b = Lum(Take(uv + e)), c = Lum(Take(uv - e)), d = Lum(Take(uv + e * float2(1, -1)));
                return smoothstep(0.1, 0.34, length(float2(b - c, a - d)));
            }
            float4 frag(v2f_img i) : SV_Target {
                float2 uv = i.uv, flat_ = float2(_Aspect, 1);
                float4 raw = Raw(uv);
                if (uv.x < _Split) return uv.x > _Split - 0.003 ? 1 : float4(raw.rgb, 1);

                // De onde a imagem vem
                if (_Fx[11] > 0) { float n = lerp(190, 44, _Fx[11]); uv = (floor(uv * n * flat_) + 0.5) / (n * flat_); }
                if (_Fx[8] > 0) {
                    float row = floor(uv.y * 34), h = Hash(float2(row, 3.7)), wide = floor(uv.y * 9), g = Hash(float2(wide, 9.1));
                    uv.x += (h > 1 - 0.3 * _Fx[8] ? (Hash(float2(row, 8.3)) - 0.5) * 0.2 * _Fx[8] : 0) + (g > 0.72 ? (g - 0.86) * 0.22 * _Fx[8] : 0);
                }
                float3 c = Take(uv);
                float2 o = uv - 0.5;
                float split = _Fx[2] * 0.06 * dot(o, o) * 2 + _Fx[8] * 0.007;
                if (split > 0) {
                    float2 by = _Fx[8] > 0 ? float2(split, 0) + o * _Fx[2] * 0.02 : o * split * 2;
                    c.r = Take(uv + by).r;
                    c.b = Take(uv - by).b;
                }
                if (_Fx[13] > 0) {
                    // Cópias coloridas que chegam pelas beiras, como num vidro lapidado
                    float edge = saturate(smoothstep(0.1, 0.5, length(o * flat_)) * _Fx[13] * 1.6);
                    float3 g1 = Take(uv + float2(0.12, 0.04)) * float3(1, 0.3, 0.7), g2 = Take(uv - float2(0.12, 0.04)) * float3(0.3, 0.85, 1);
                    c = lerp(c, 1 - (1 - saturate(c * 0.8)) * (1 - saturate(g1) * 0.75) * (1 - saturate(g2) * 0.75), edge);
                }
                if (_Fx[12] > 0) {
                    float3 p = floor(c * 6 + 0.5) / 6;
                    c = lerp(c, lerp(Lum(p).xxx, p, 1.25), _Fx[12]) * (1 - Edge(uv) * saturate(_Fx[12] * 1.4) * 0.9);
                }

                // Filtro
                if (_Power > 0) {
                    float3 s = (c - 0.5) * _Tone.y + 0.5;
                    float l = Lum(s);
                    s = lerp(l.xxx, s, _Tone.x) * _Gain.rgb;
                    l = saturate(Lum(s));
                    s += _Shade.rgb * (1 - l) * (1 - l) + _High.rgb * l * l;
                    s = lerp(s, s * 0.8 + 0.14, _Tone.z);
                    s = lerp(s, lerp(_DuoA.rgb, _DuoB.rgb, smoothstep(0.02, 0.95, l)), _Tone.w);
                    c = lerp(c, s, _Power);
                }
                c = (c - 0.5) * (1 + _Adjust.y) + 0.5;
                c = lerp(Lum(c).xxx, c, 1 + _Adjust.x) * float3(1 + _Adjust.z * 0.16, 1, 1 - _Adjust.z * 0.2);
                c = max(c, 0);

                // Por cima
                float2 at = i.uv, q = (at - 0.5) * flat_;
                if (_Fx[10] > 0) {
                    float2 cell = mul(float2x2(0.7071, -0.7071, 0.7071, 0.7071), at * flat_) * 92;
                    float ink = smoothstep(-0.08, 0.08, length(frac(cell) - 0.5) - sqrt(saturate(1 - Lum(c))) * 0.62);
                    c = lerp(c, c * lerp(0.35, 1.18, ink), _Fx[10]);
                }
                if (_Fx[9] > 0) {
                    c *= 1 - _Fx[9] * 0.45 * (0.5 + 0.5 * sin(at.y * 1130));
                    c *= 1 + _Fx[9] * 0.14 * sin(at.x * _Aspect * 1500 + float3(0, 2.1, 4.2));
                    c += _Fx[9] * 0.02;
                }
                if (_Fx[3] > 0) {
                    float a = smoothstep(0.85, 0, length((at - float2(1.02, 0.75)) * float2(1, 0.62))), b = smoothstep(0.6, 0, length((at - float2(-0.04, 0.15)) * float2(1, 0.7)));
                    a *= 0.75 + 0.25 * sin(at.y * 9 + at.x * 4);
                    c = 1 - (1 - saturate(c)) * (1 - saturate(a * float3(1, 0.42, 0.12) + b * float3(1, 0.12, 0.35)) * _Fx[3]);
                }
                if (_Fx[6] + _Fx[7] > 0) {
                    float3 lit = 0;
                    for (int k = 0; k < 22; k++) {
                        bool heart = k >= 11;
                        float power = heart ? _Fx[7] : _Fx[6];
                        if (power <= 0) continue;
                        float h = Hash(float2(k, 1.3)), v = Hash(float2(k, 5.9)), size = 0.035 + 0.075 * Hash(float2(k, 7.7));
                        // Mais nas beiras: o meio é de quem está na foto.
                        float2 mid = float2(h < 0.5 ? h * 0.62 : 1 - (1 - h) * 0.62, v);
                        float2 p = (at - mid) * flat_ / size;
                        if (dot(p, p) > 1.6) continue;
                        float turn = (h - 0.5) * 0.9;
                        p = float2(p.x * cos(turn) - p.y * sin(turn), p.x * sin(turn) + p.y * cos(turn));
                        float inside = heart ? smoothstep(0.03, -0.05, Heart(p)) : smoothstep(1, 0.9, length(p)) * (0.55 + 0.45 * smoothstep(0.6, 0.95, length(p)));
                        float3 tint = heart ? lerp(float3(1, 0.3, 0.5), float3(1, 0.66, 0.8), v) : lerp(float3(1, 0.72, 0.4), float3(0.75, 0.6, 1), v);
                        lit += tint * inside * power * (heart ? 0.8 : 0.5) * (0.45 + 0.55 * Hash(float2(k, 2.2)));
                    }
                    c = 1 - (1 - saturate(c)) * (1 - saturate(lit));
                }
                if (_Fx[5] > 0) {
                    float a = atan2(q.y, q.x) / 6.28318 + 0.5, lines_ = 150;
                    float cell = floor(a * lines_), h = Hash(float2(cell, 4.4)), wide = abs(frac(a * lines_) - 0.5) * 2;
                    float from = lerp(0.52, 0.2, _Fx[5]) + (h - 0.42) * 0.3, len = length(q * float2(0.82, 1));
                    float line_ = step(0.42, h) * smoothstep(from, from + 0.3, len) * smoothstep(1, 0.7, wide / saturate((len - from) * 3.5 + 0.12));
                    c = lerp(c, 1, line_ * saturate(_Fx[5] * 1.3));
                }
                if (_Fx[1] > 0) c *= 1 - _Fx[1] * smoothstep(0.25, 1.7, dot((at - 0.5) * 2, (at - 0.5) * 2));
                if (_Fx[0] > 0) {
                    float2 g = floor(at * flat_ * 620);
                    c += (Hash(g * 0.071 + 0.3) + Hash(g * 0.093 + 5.1) - 1) * 0.26 * _Fx[0] * (1 - 0.55 * saturate(Lum(c)));
                }
                if (_Fx[4] > 0) c *= step(0.04 + 0.13 * _Fx[4], 0.5 - abs(at.y - 0.5));
                return float4(GammaToLinearSpace(max(c, 0)), 1);
            }
            ENDCG
        }
    }
}
