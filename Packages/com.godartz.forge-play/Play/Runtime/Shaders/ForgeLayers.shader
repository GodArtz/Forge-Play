// A pilha de filtros da foto: texturas, desfoques e cores, na foto toda, só no fundo ou só em quem posa. Tudo próprio do Forge.
// As medidas são partes da altura da imagem, nunca pixels: a miniatura, a prévia e a foto grande saem iguais.
Shader "Hidden/GodArtz/Forge/Layers" {
    Properties {
        _MainTex ("Imagem", 2D) = "black" {} _Mask ("Quem posa", 2D) = "black" {}
        // Importar um arquivo no Play refaz o material: o que não estiver declarado aqui se perde e vira zero.
        _Aspect ("Aspect", Float) = 1.3333
        _Split ("Split", Float) = 0
        _Bars ("Bars", Float) = 0
        _Set ("Set", Vector) = (0, 0.5, 0.5, 0)
        _What ("What", Vector) = (0, 0, 0, 0)
        _Tint ("Tint", Vector) = (1, 1, 1, 1)
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #pragma target 3.0
    sampler2D _MainTex, _Mask;
    float4 _MainTex_TexelSize, _Set, _What, _Tint; // _Set: força, tamanho, detalhe, ângulo. _What: tipo, lugar, mistura
    float _Aspect, _Split, _Bars;

    #define IS(n) (abs(_What.x - n) < 0.5)
    #define FLAT float2(_Aspect, 1)

    float2 Fit(float2 uv) { return float2(saturate(uv.x), clamp(uv.y, _Bars + 0.001, 0.999 - _Bars)); }
    // A conta rápida do Unity clareia os tons bem escuros a cada filtro somado
    float3 ToGamma(float3 c) { return lerp(1.055 * pow(max(c, 1e-6), 1 / 2.4) - 0.055, c * 12.92, step(c, 0.0031308)); }
    float3 ToLinear(float3 c) { return lerp(pow((max(c, 0) + 0.055) / 1.055, 2.4), c / 12.92, step(c, 0.04045)); }
    float3 Src(float2 uv) { return ToGamma(saturate(tex2Dlod(_MainTex, float4(Fit(uv), 0, 0)).rgb)); }
    float Area(float2 uv) { float m = _What.y > 0.5 ? tex2Dlod(_Mask, float4(uv, 0, 0)).r : 0; return _What.y < 0.5 ? 1 : _What.y < 1.5 ? 1 - m : m; }
    float Lum(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }
    float Hash(float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }
    float2 Hash2(float2 p) { return float2(Hash(p), Hash(p + 17.17)); }
    float2 Turn(float2 p, float a) { float s, c; sincos(a, s, c); return float2(p.x * c - p.y * s, p.x * s + p.y * c); }
    float Noise(float2 p) {
        float2 i = floor(p), f = frac(p);
        f = f * f * (3 - 2 * f);
        return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
    }
    float Cloud(float2 p) { float v = 0, a = 0.5; for (int i = 0; i < 4; i++) { v += Noise(p) * a; p = Turn(p, 0.6) * 2.03 + 7.1; a *= 0.5; } return v / 0.9375; }
    // Um ponto desta foto, para a borda dos desenhos sair macia em qualquer tamanho.
    float Soft(float cells) { return max(cells * _MainTex_TexelSize.y * 1.5, 0.02); }
    float Heart(float2 p) { p = float2(p.x * 1.16, p.y * 1.16 + 0.12); float a = dot(p, p) - 0.88; return a * a * a - p.x * p.x * p.y * p.y * p.y; }

    // Só dentro do lugar dele, fora das barras e da metade que compara
    float4 Done(float2 uv, float3 was, float3 now, float power) {
        float on = Area(uv) * power;
        if (uv.x < _Split || abs(uv.y - 0.5) > 0.5 - _Bars || on <= 0) return float4(tex2Dlod(_MainTex, float4(uv, 0, 0)).rgb, 1);
        return float4(ToLinear(max(lerp(was, now, on), 0)), 1);
    }
    ENDCG

    SubShader {
        Cull Off ZWrite Off ZTest Always

        Pass { // 0: texturas
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            // Facetas de papel dobrado: para que lado cada pedaço está virado, e o vinco entre eles
            float2 Fold(float2 p) {
                float2 i = floor(p), f = p - i, best = 0;
                float a = 9, b = 9;
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
                    float2 n = float2(x, y), d = n + Hash2(i + n) - f;
                    float far = dot(d, d);
                    if (far < a) { b = a; a = far; best = i + n; } else if (far < b) b = far;
                }
                float2 way = normalize(Hash2(best + 3.3) - 0.5 + 0.0001);
                return float2(dot(way, float2(0.7, 0.7)) * 0.6 + dot(way, f - 0.5) * 0.5, 1 - smoothstep(0, 0.12, sqrt(b) - sqrt(a)));
            }

            float4 frag(v2f_img i) : SV_Target {
                float2 uv = i.uv, p = (uv - 0.5) * FLAT;
                float power = _Set.x, more = _Set.z;
                float each = exp2((0.5 - _Set.y) * 4); // quantos cabem: o tamanho do meio é 1
                float2 q = Turn(p, -_Set.w);
                float3 was = Src(uv), c = was, tint = _Tint.rgb;
                // Quanto de tinta há aqui, e o relevo que clareia de um lado e escurece do outro
                float ink = 0, relief = 0;

                if (IS(0)) {
                    float2 g = p * 260 * each;
                    float2 fiber = Turn(p, 0.5 + Noise(p * 6) * 2.5);
                    ink = saturate(Noise(g) * 0.55 + Noise(g * 0.43 + 9) * 0.35 - 0.12 + Cloud(p * 5 * each) * 0.2);
                    relief = (Noise(g + 0.7) - Noise(g - 0.7)) * 0.22 + (Noise(fiber * float2(14, 190) * each) - 0.5) * 0.4 * more;
                } else if (IS(1)) {
                    // Um fio passa por cima do outro, uma vez cada
                    float2 g = q * 95 * each, w = abs(sin(g * 3.14159));
                    float over = lerp(w.x, w.y, smoothstep(-0.3, 0.3, sin(g.x * 3.14159) * sin(g.y * 3.14159)));
                    ink = (1 - over) * 0.9 + (Noise(g * 0.7) - 0.5) * 0.25;
                    relief = (over - 0.62) * 0.6 * more + (Noise(g * float2(0.12, 2)) + Noise(g * float2(2, 0.12)) - 1) * 0.14;
                } else if (IS(2)) {
                    float2 g = p * 3.2 * each + Cloud(p * 3) * 0.6;
                    float2 big = Fold(g), small = Fold(g * 2.7 + 4.2);
                    ink = saturate(0.24 - big.x * 0.4 - small.x * 0.36 * more);
                    relief = big.x * 0.26 + small.x * 0.26 * more + big.y * 0.2 + small.y * 0.12 * more + (Noise(p * 420) - 0.5) * 0.05;
                } else if (IS(3)) {
                    // Riscos compridos quase em pé, e pontos e fiapos
                    float2 g = q * float2(46 * each, 1.3);
                    float col = floor(g.x), h = Hash(float2(col, 5.1));
                    float len = Noise(float2(col * 3.7, q.y * 5 + h * 40));
                    float line_ = smoothstep(0.1, 0.02, abs(frac(g.x) - 0.5 + (Noise(float2(col, q.y * 3)) - 0.5) * 0.5)) * step(0.58, h) * smoothstep(0.42, 0.68, len);
                    float2 d = p * 30 * each, cell = floor(d);
                    float2 at = Hash2(cell + 8.8) - 0.5;
                    float dust = smoothstep(0.12, 0.05, length((frac(d) - 0.5 - at * 0.7) * lerp(1, float2(0.3, 1.6), step(0.8, Hash(cell + 2.2))))) * step(1 - 0.75 * more, Hash(cell + 1.4));
                    ink = saturate(line_ + dust);
                } else if (IS(4)) {
                    float2 g = p * 520 * each;
                    float a = Noise(g) + Noise(g * 1.7 + 31) - 1;
                    float3 rgb = float3(Noise(g + 11), Noise(g + 47), Noise(g + 83)) - 0.5;
                    c = saturate(was + lerp(a.xxx, rgb * 1.4, more) * 0.75 * power * (1 - 0.5 * Lum(was)));
                    return Done(uv, was, c, 1);
                } else if (IS(5)) {
                    float2 g = Turn(q, 0.7854) * 62 * each;
                    float dark = saturate(1 - Lum(was) + (more - 0.5) * 0.9);
                    ink = 1 - smoothstep(-Soft(62 * each), Soft(62 * each), length(frac(g) - 0.5) - sqrt(dark) * 0.66);
                } else if (IS(6)) {
                    // Cada passada de lápis entra numa sombra mais funda
                    float dark = saturate(1 - Lum(was) + (more - 0.5) * 0.8), n = 58 * each;
                    float2 g = q + (Cloud(p * 7) - 0.5) * 0.02;
                    for (int k = 0; k < 3; k++) {
                        float2 r = Turn(g, 0.7854 + k * 1.05);
                        float s = abs(frac(r.x * n) - 0.5) * 2, wide = saturate((dark - 0.22 - k * 0.22) * 2.2) * 0.62;
                        ink = max(ink, (1 - smoothstep(wide - Soft(n) * 2, wide + Soft(n) * 2, s)) * step(0.01, wide) * (0.65 + 0.35 * Noise(r * float2(n, 26))));
                    }
                } else if (IS(7)) {
                    float2 g = p * 4.5 * each;
                    float a = Cloud(g + Cloud(g * 1.7) * 1.4), b = Cloud(g * 6 + 20);
                    ink = smoothstep(0.76 - 0.42 * more, 0.82 - 0.36 * more, a * 0.6 + b * 0.45) * (0.55 + 0.45 * b) + smoothstep(0.62, 0.72, b) * 0.25 * more;
                    relief = (Cloud(g * 8) - 0.5) * 0.3;
                } else if (IS(8)) {
                    float3 lit = 0;
                    for (int k = 0; k < 3; k++) {
                        float n = 40 * each / (1 + k * 1.3);
                        float2 g = p * n + k * 13.7, cell = floor(g), at = Hash2(cell + k * 5.5);
                        float h = Hash(cell + 3.1 + k), size = lerp(0.35, 1, Hash(cell + 9.2));
                        float2 d = (frac(g) - 0.3 - at * 0.4) / size;
                        if (h < 1 - more * (k == 0 ? 0.95 : 0.6)) continue;
                        float core = exp(-dot(d, d) * 80), ray = exp(-abs(d.x) * 9) * exp(-abs(d.y) * 60) + exp(-abs(d.y) * 9) * exp(-abs(d.x) * 60);
                        // O raio não pode passar para a célula do lado: lá ele não existe.
                        ray *= saturate(1 - length(d * size) * 3.4);
                        lit += (core * 1.3 + ray * (k == 0 ? 0.25 : 0.9)) * (0.5 + 0.5 * Hash(cell + 6.6)) * lerp(1, normalize(float3(Hash(cell + 1), Hash(cell + 2), Hash(cell + 4)) + 0.4) * 1.7, 0.35);
                    }
                    ink = saturate(max(lit.r, max(lit.g, lit.b)));
                    tint = saturate(tint * lit / max(ink, 0.001));
                } else if (IS(9)) {
                    float t = q.x * 1.6 * each + Cloud(q * 2.2 * each) * 1.3 + Lum(was) * 0.5;
                    float3 rainbow = 0.5 + 0.5 * cos(6.28318 * (t + float3(0, 0.33, 0.67)));
                    float shine = pow(saturate(0.5 + 0.5 * sin(t * 12.6 + Cloud(p * 5) * 4)), 6) * more;
                    tint *= saturate(rainbow * 0.85 + 0.15 + shine * 0.7);
                    ink = 0.85;
                    relief = shine * 0.5;
                } else if (IS(10)) {
                    float2 g = q * 11 * each, w = smoothstep(-Soft(11 * each), Soft(11 * each), abs(frac(g) - 0.5) - 0.25);
                    ink = (w.x + w.y) * 0.5;
                    ink = lerp(ink, ink * ink * (0.8 + 0.4 * step(0.5, frac((g.x * 8 + g.y * 8)))), more);
                } else if (IS(11) || IS(13)) {
                    float2 g = q * 13 * each;
                    g.x += 0.5 * fmod(abs(floor(g.y)), 2);
                    float2 d = frac(g) - 0.5;
                    float r = lerp(0.1, 0.44, more), e = Soft(13 * each);
                    if (IS(11)) ink = 1 - smoothstep(r - e, r + e, length(d));
                    else { float h = Heart(d / r); ink = 1 - smoothstep(-e * 1.5, e * 1.5, h); }
                } else if (IS(12)) {
                    float n = 9 * each, w = abs(frac(q.x * n) - 0.5) * 2;
                    ink = 1 - smoothstep(more - Soft(n) * 2, more + Soft(n) * 2, w);
                    ink *= step(0.001, more);
                } else {
                    // Gotas: cada uma mostra a foto virada, como uma lente
                    float2 off = 0;
                    float edge = 0, glint = 0;
                    for (int k = 0; k < 3; k++) {
                        float n = (k == 0 ? 7 : k == 1 ? 15 : 34) * each;
                        float2 g = p * n + k * 7.3, cell = floor(g), at = Hash2(cell + k * 2.9);
                        float size = lerp(0.14, 0.34, Hash(cell + 5.7));
                        float2 d = frac(g) - 0.5 - (at - 0.5) * (1 - size * 2.2);
                        d.y *= 0.86;
                        if (Hash(cell + 7.9 + k) > lerp(0.1, 0.85, more)) continue;
                        float r = length(d) / size + (Noise(g * 3) - 0.5) * 0.2;
                        if (r > 1) continue;
                        off = -d / n * lerp(1, 5, r * r);
                        edge = smoothstep(0.55, 1, r) * (0.5 + d.y / size * 0.5) + smoothstep(0.9, 1, r) * 0.3;
                        glint = smoothstep(0.22, 0.05, length(d / size - float2(-0.35, 0.4)));
                    }
                    float2 to = uv + off / FLAT;
                    c = Area(to) > 0.5 ? Src(to) : was;
                    c = c * (1 - edge * 0.45) + glint * 0.55;
                    return Done(uv, was, saturate(c), power);
                }

                ink = saturate(ink) * power;
                if (_What.z < 0.5) c = lerp(was, tint, ink);
                else if (_What.z < 1.5) c = was * lerp(1, tint, ink);
                else if (_What.z < 2.5) c = 1 - (1 - was) * (1 - tint * ink);
                else {
                    float3 t = lerp(0.5, tint, ink);
                    c = was < 0.5 ? 2 * was * t : 1 - 2 * (1 - was) * (1 - t);
                }
                c = saturate(c * (1 + relief * power));
                return Done(uv, was, c, 1);
            }
            ENDCG
        }

        Pass { // 1: desfoques
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #define TAPS 56

            // O que está do outro lado da borda não entra: quem posa não suja o fundo, nem o contrário.
            void Take(float2 uv, float w, inout float3 sum, inout float n) {
                w *= Area(Fit(uv)) + 0.0005;
                sum += Src(uv) * w;
                n += w;
            }

            float4 frag(v2f_img i) : SV_Target {
                float2 uv = i.uv, one = 1 / FLAT, p = (uv - 0.5) * FLAT;
                float power = _Set.x, size = _Set.y, more = _Set.z;
                float3 was = Src(uv), sum = 0, c;
                float n = 0;
                if (Area(uv) < 0.004) return Done(uv, was, was, 0);
                float jit = frac(52.9829189 * frac(dot(floor(uv * _MainTex_TexelSize.zw), float2(0.06711056, 0.00583715))));

                if (IS(20) || IS(26)) {
                    float r = size * size * 0.12 * (IS(26) ? 1.4 : 1);
                    for (int k = 0; k < TAPS; k++) {
                        float at = sqrt((k + jit) / (float)TAPS), a = k * 2.39996 + jit * 6.28318;
                        Take(uv + float2(cos(a), sin(a)) * at * r * one, exp(-at * at * 1.4), sum, n);
                    }
                    c = sum / n;
                    if (IS(26)) c = lerp(was, 1 - (1 - was) * (1 - c * lerp(0.25, 0.95, more)), 0.85);
                } else if (IS(21) || IS(22) || IS(23)) {
                    float far = length(p), keep = IS(21) ? 1 : smoothstep(more * 0.5, more * 0.5 + 0.25, far);
                    float2 way = Turn(float2(1, 0), _Set.w);
                    for (int k = 0; k < TAPS; k++) {
                        float t = ((k + jit) / (float)TAPS - 0.5) * size * keep;
                        float2 to = IS(21) ? p + way * t * 0.42 : IS(22) ? p * (1 + t * 0.7) : Turn(p, t * 0.9);
                        Take(to * one + 0.5, 1, sum, n);
                    }
                    c = sum / n;
                } else if (IS(24)) {
                    float r = size * size * 0.09;
                    float2 wave = float2(Noise(p * 16) - 0.5, Noise(p * 16 + 40) - 0.5) * more * (0.02 + r);
                    for (int k = 0; k < 20; k++) {
                        float2 h = Hash2(floor(uv * FLAT * 520) * 0.137 + k * 1.31) - 0.5;
                        Take(uv + (h * 2 * r + wave) * one, 1, sum, n);
                    }
                    c = sum / n * 0.96 + 0.03;
                } else if (IS(25)) {
                    float cells = lerp(110, 12, sqrt(size));
                    float2 cell = floor(p * cells) + 0.5;
                    for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) Take((cell + float2(x, y) * 0.18) / cells * one + 0.5, 1, sum, n);
                    c = sum / n;
                } else {
                    // Dos quatro cantos em volta, fica a cor do mais liso: o detalhe vira pincelada e a borda continua.
                    float r = lerp(0.003, 0.022, size) / 4;
                    float best = 1e9;
                    c = was;
                    for (int s = 0; s < 4; s++) {
                        float2 sign_ = float2(s == 0 || s == 3 ? 1 : -1, s < 2 ? 1 : -1);
                        float3 m = 0, d = 0;
                        float w = 0;
                        for (int y = 0; y <= 4; y++) for (int x = 0; x <= 4; x++) {
                            float2 to = Fit(uv + float2(x, y) * sign_ * r * one);
                            float k = Area(to) + 0.0005;
                            float3 v = Src(to);
                            m += v * k;
                            d += v * v * k;
                            w += k;
                        }
                        m /= w;
                        float rough = dot(abs(d / w - m * m), 1);
                        if (rough < best) { best = rough; c = m; }
                    }
                    c = saturate(lerp(Lum(c).xxx, c, 0.75 + more * 0.9));
                }
                return Done(uv, was, saturate(c), power);
            }
            ENDCG
        }

        Pass { // 2: cores
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float2 uv = i.uv;
                float power = _Set.x, size = _Set.y, more = _Set.z;
                float3 was = Src(uv), c = was, tint = _Tint.rgb;
                float l = Lum(was);
                if (IS(40)) c = saturate((l - 0.5) * exp2((more - 0.5) * 2) + 0.5);
                else if (IS(41)) {
                    float at = saturate(pow(l, exp2((0.5 - more) * 2.4)));
                    c = at < 0.5 ? tint * at * 2 : lerp(tint, 1, at * 2 - 1);
                } else if (IS(42)) c = lerp(tint * 0.55, lerp(tint, 1, 0.94), smoothstep(more - 0.45, more + 0.45, l));
                else if (IS(43)) c = saturate((pow(was, exp2((0.5 - size) * 3)) - 0.5) * exp2((more - 0.5) * 2) + 0.5);
                else {
                    float2 o = (uv - 0.5) * 2;
                    c = lerp(was, 1 - (1 - was) * (1 - tint), smoothstep(1.25 - more * 1.1, 1.7 - more * 0.5, length(o)));
                    c = lerp(c, tint, smoothstep(1.25 - more * 1.1, 1.9 - more * 0.4, length(o)) * 0.55);
                }
                return Done(uv, was, c, power);
            }
            ENDCG
        }
    }
}
