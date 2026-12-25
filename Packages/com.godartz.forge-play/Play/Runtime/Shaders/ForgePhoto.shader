// Acabamento da câmera de fotos: desfoque por distância, exposição e filtros. Todos os efeitos são próprios do Forge.
// As medidas são partes da altura da imagem, nunca pixels: assim a foto em qualquer resolução sai igual à prévia.
Shader "Hidden/GodArtz/Forge/Photo" {
    Properties {
        _MainTex ("Imagem", 2D) = "black" {} _Ui ("Interface", 2D) = "black" {} _White ("Fundo branco", 2D) = "white" {}
        // Importar um arquivo no Play refaz o material: o que não estiver declarado aqui se perde e vira zero.
        _Point ("Point", Vector) = (0, 0, 0, 0)
        _UiArea ("UiArea", Vector) = (0, 0, 0, 0)
        _Alpha ("Alpha", Float) = 0
        _Checker ("Checker", Float) = 0
        _Aspect ("Aspect", Float) = 0
        _Gain ("Gain", Float) = 0
        _Filter ("Filter", Float) = 0
        _Mirror ("Mirror", Float) = 0
        _T ("T", Float) = 0
        _ShowFocus ("ShowFocus", Float) = 0
        _UiOn ("UiOn", Float) = 0
        _Focus ("Focus", Float) = 0
        _Blur ("Blur", Float) = 0
        _BlurMax ("BlurMax", Float) = 0
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #pragma target 3.0
    sampler2D _MainTex, _Ui, _White;
    float4 _MainTex_TexelSize, _UiArea, _Point;
    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
    float _Focus, _Blur, _BlurMax, _ShowFocus, _Gain, _Mirror, _UiOn, _T, _Aspect, _Alpha, _Checker;
    int _Filter;

    float Depth(float2 uv) {
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
        #endif
        return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0)));
    }
    // Tamanho do borrão de um ponto nessa distância
    float Coc(float d) { return min(_Blur * abs(d - _Focus) / max(d, 0.01), _BlurMax); }
    ENDCG

    SubShader {
        Cull Off ZWrite Off ZTest Always

        Pass { // 0: desfoque
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float d0 = Depth(i.uv), c0 = Coc(d0);
                float4 sum = tex2Dlod(_MainTex, float4(i.uv, 0, 0));
                float n = 1, r = 0, a = 0, step = _BlurMax * _BlurMax / 180.0;
                r = sqrt(step);
                // Espiral de ângulo áureo: cobre o disco por igual, sem anéis.
                [loop] for (int k = 0; k < 110; k++) {
                    if (r > _BlurMax) break;
                    a += 2.39996323;
                    float2 uv = i.uv + float2(cos(a) / _Aspect, sin(a)) * r;
                    float d = Depth(uv), c = Coc(d);
                    // O fundo não pode vazar por cima do que está nítido na frente dele.
                    if (d > d0) c = min(c, c0 * 2);
                    float soft = step / r + 0.0005;
                    float m = smoothstep(r - soft, r + soft, c);
                    sum += lerp(sum / n, min(tex2Dlod(_MainTex, float4(uv, 0, 0)), 20), m);
                    n++;
                    r += step / r;
                }
                return sum / n;
            }
            ENDCG
        }

        Pass { // 1: exposição, filtro, interface e plano de foco
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            // Cor no espaço em que o olho percebe os tons por igual
            float3 Take(float2 uv) {
                float4 c = tex2Dlod(_MainTex, float4(uv, 0, 0));
                // Com fundo transparente a cor chega multiplicada pela transparência.
                if (_Alpha > 0.5) c.rgb = c.a > 0.004 ? c.rgb / c.a : 0;
                return pow(saturate(c.rgb * _Gain), 1 / 2.2);
            }
            // De onde o filtro tirou a imagem deste ponto: a transparência vem do mesmo lugar.
            static float2 _from;
            float Lum(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }
            float Hash(float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }
            float3 Hue(float h) { return saturate(abs(frac(h + float3(0, 2 / 3.0, 1 / 3.0)) * 6 - 3) - 1); }
            float Edge(float2 uv, float w) {
                float2 e = float2(w / _Aspect, w);
                float a = Lum(Take(uv + e * float2(-1, -1))), b = Lum(Take(uv + e * float2(0, -1))), c = Lum(Take(uv + e * float2(1, -1)));
                float d = Lum(Take(uv + e * float2(-1, 0))), f = Lum(Take(uv + e * float2(1, 0)));
                float g = Lum(Take(uv + e * float2(-1, 1))), h = Lum(Take(uv + e * float2(0, 1))), j = Lum(Take(uv + e * float2(1, 1)));
                return length(float2(c + 2 * f + j - a - 2 * d - g, g + 2 * h + j - a - 2 * b - c));
            }
            float Line(float v, float every, float w) { return 1 - smoothstep(0, w, abs(frac(v / every + 0.5) - 0.5) * every); }

            float3 Effect(float2 uv) {
                float2 c = uv - 0.5; c.x *= _Aspect; // centro, em partes da altura
                float2 p = float2(uv.x * _Aspect, uv.y);
                _from = uv;
                if (_Filter == 1) { // planta técnica
                    float ink = saturate(Edge(uv, 0.0012) * 1.6);
                    float grid = max(Line(p.x, 0.05, 0.0012), Line(p.y, 0.05, 0.0012)) * 0.16 + max(Line(p.x, 0.25, 0.0016), Line(p.y, 0.25, 0.0016)) * 0.16;
                    return lerp(lerp(float3(0.04, 0.2, 0.5), float3(0.1, 0.32, 0.66), Lum(Take(uv))) + grid, float3(0.93, 0.97, 1), ink);
                }
                if (_Filter == 2) { // falha digital
                    float t = floor(_T * 9), row = floor(uv.y * 26), hit = step(0.72, Hash(float2(row, t)));
                    float2 u = uv + float2((Hash(float2(row + 7, t)) - 0.5) * 0.16 * hit, 0);
                    _from = u;
                    float s = 0.006 + 0.012 * Hash(float2(t, 3));
                    float3 g = float3(Take(u + float2(s, 0)).r, Take(u).g, Take(u - float2(s, 0)).b);
                    g += step(0.985, Hash(float2(floor(uv.x * 22), row + t * 13))) * Hue(Hash(float2(row, t + 5))) * 0.55;
                    return g * (0.9 + 0.1 * sin(uv.y * 900));
                }
                if (_Filter == 3) { // velocidade: riscos brancos que entram pela borda e afinam até a ponta
                    float far = length(c); float3 s = 0;
                    for (int k = 0; k < 12; k++) s += Take(0.5 + (uv - 0.5) * (1 - k / 12.0 * 0.1 * smoothstep(0.2, 0.8, far)));
                    float a = atan2(c.y, c.x) / 6.2831853 + 0.5, t = floor(_T * 12), ink = 0;
                    for (int n = 0; n < 2; n++) {
                        float many = n == 0 ? 34 : 78, w = floor(a * many), ray = Hash(float2(w + n * 91, t));
                        float tip = 0.3 + 0.3 * Hash(float2(w, t + 5)), wide = 0.42 * saturate((far - tip) / (1.02 - tip)) * (0.5 + 0.5 * ray);
                        float off = abs(frac(a * many) - 0.5) * 2, soft = 0.0022 * many / max(far, 0.1) * 0.32;
                        ink = max(ink, step(0.5, ray) * (1 - smoothstep(wide - soft, wide + soft, off)) * step(tip, far));
                    }
                    return lerp(s / 12, 1, ink * 0.95);
                }
                if (_Filter == 4) { // hipnose: faixas claras em espiral, com o meio livre
                    float far = length(c), a = atan2(c.y, c.x) + sin(far * 9 - _T * 2) * 0.08;
                    float2 u = float2(cos(a), sin(a)) * far; u.x /= _Aspect; _from = u + 0.5;
                    float wave = sin(atan2(c.y, c.x) * 6 + far * 13 - _T * 3), band = smoothstep(0.3, 0.42, wave);
                    float3 b = Take(u + 0.5);
                    return lerp(b, lerp(b * 0.75, float3(0.86, 0.85, 0.9), band * 0.8), smoothstep(0.24, 0.4, far));
                }
                if (_Filter == 5) { // pixelização
                    float2 n = float2(round(100 * _Aspect), 100);
                    _from = (floor(uv * n) + 0.5) / n;
                    return floor(Take((floor(uv * n) + 0.5) / n) * 12 + 0.5) / 12;
                }
                if (_Filter == 6) { // desenho a lápis
                    float l = Lum(Take(uv)), ink = saturate(Edge(uv, 0.0014) * 1.5), n = Hash(floor(p * 700)) * 0.0025;
                    float h = max(Line(p.x + p.y + n, 0.011, 0.0035) * step(l, 0.55), Line(p.x - p.y + n, 0.011, 0.0035) * step(l, 0.3)) * 0.5;
                    float3 paper = float3(0.96, 0.945, 0.91) - Hash(floor(p * 500)) * 0.03;
                    return lerp(paper * lerp(0.82, 1, smoothstep(0, 0.6, l)), float3(0.13, 0.13, 0.16), saturate(ink + h));
                }
                if (_Filter == 7) { // brilho
                    float3 b = Take(uv);
                    for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) {
                        float2 cell = floor(p / 0.06) + float2(x, y), at = (cell + 0.2 + 0.6 * float2(Hash(cell), Hash(cell + 9))) * 0.06;
                        float light = smoothstep(0.62, 0.95, Lum(Take(float2(at.x / _Aspect, at.y))));
                        float2 d = abs(p - at) / (0.022 + 0.04 * Hash(cell + 4)); float pulse = 0.35 + 0.65 * abs(sin(_T * 2.2 + Hash(cell + 2) * 6.28));
                        float star = saturate(1 - d.x - d.y * 14) + saturate(1 - d.y - d.x * 14) + saturate(0.22 - length(d)) * 4;
                        b += star * light * pulse * step(0.35, Hash(cell + 6)) * lerp(1, Hue(Hash(cell + 3)), 0.3);
                    }
                    return b;
                }
                if (_Filter == 8) { // distorção psicodélica
                    float2 u = uv + 0.016 * float2(sin(p.y * 19 + _T * 1.7) + sin(p.y * 7 - _T), cos(p.x * 17 - _T * 1.3) + cos(p.x * 6 + _T));
                    _from = u;
                    float3 b = Take(u); float l = Lum(b);
                    return lerp(b, Hue(l * 1.4 + length(c) * 0.7 - _T * 0.12) * (0.25 + l), 0.62);
                }
                if (_Filter == 9) { // foto antiga
                    float l = Lum(Take(uv)) * 0.8 + 0.1;
                    // Revelação vencida: laranja nas bordas, esverdeada no meio.
                    float3 tint = lerp(float3(0.98, 0.78, 0.34), float3(1.12, 0.5, 0.16), smoothstep(0.1, 0.85, length(c * float2(0.8, 1))));
                    float3 b = lerp(l * tint, Take(uv), 0.1) + float3(0.1, 0.04, 0);
                    float t = floor(_T * 10);
                    b += (Hash(floor(p * 480) + t) - 0.5) * 0.1;
                    b += step(0.9965, Hash(float2(floor(p.x * 420), t))) * 0.16 * Hash(float2(floor(uv.y * 9), t));
                    return b * lerp(1, 0.5, smoothstep(0.4, 1.05, length(c)));
                }
                if (_Filter == 10) { // filme preto e branco
                    float l = Lum(Take(uv)); l = lerp(l, l * l * (3 - 2 * l), 0.6);
                    l += (Hash(floor(p * 620) + floor(_T * 18)) - 0.5) * 0.07;
                    return l * lerp(1, 0.55, smoothstep(0.45, 1.05, length(c)));
                }
                return Take(uv);
            }

            float4 frag(v2f_img i) : SV_Target {
                float2 uv = i.uv;
                if (_Mirror > 0.5) uv.x = 1 - uv.x;
                float3 c = Effect(uv);
                float a = _Alpha > 0.5 ? saturate(tex2Dlod(_MainTex, float4(_from, 0, 0)).a) : 1;
                if (_ShowFocus > 0.5) {
                    // Listras sobre o que está nítido: marcam sem esconder o avatar.
                    float band = smoothstep(0.35, 0.65, abs(frac((uv.x * _Aspect + uv.y) * 22 + _T * 0.4) * 2 - 1));
                    c = lerp(c, float3(1, 0.24, 0.22), (0.22 + 0.5 * band) * (1 - smoothstep(0.0006, 0.0016, Coc(Depth(uv)))));
                }
                c = pow(saturate(c), 2.2);
                if (_Checker > 0.5) {
                    float2 k = floor(float2(i.uv.x * _Aspect, i.uv.y) * 24);
                    c = lerp(frac((k.x + k.y) * 0.5) > 0.25 ? 0.1 : 0.06, c, a);
                    a = 1;
                }
                if (_UiOn > 0.5) {
                    // A interface não é espelhada nem recebe filtro.
                    float4 u = tex2Dlod(_Ui, float4((i.uv - 0.5) * _UiArea.xy + 0.5, 0, 0));
                    float all = a * (1 - u.a) + u.a;
                    c = all > 0.002 ? (c * a * (1 - u.a) + u.rgb) / all : 0;
                    a = all;
                }
                return float4(c, a);
            }
            ENDCG
        }

        Pass { // 2: interface sozinha, com a cor separada da transparência
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float4 u = tex2D(_MainTex, (i.uv - 0.5) * _UiArea.xy + 0.5);
                return float4(u.a > 0.002 ? saturate(u.rgb / u.a) : 0, u.a);
            }
            ENDCG
        }

        Pass { // 3: fundo preto e fundo branco viram uma imagem com transparência
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float2 uv = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
                #endif
                float3 b = tex2D(_MainTex, i.uv).rgb, d = tex2D(_White, uv).rgb - b;
                return float4(b, saturate(1 - max(d.r, max(d.g, d.b))));
            }
            ENDCG
        }

        Pass { // 4: distância do ponto escolhido
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target { return Depth(_Point.xy); }
            ENDCG
        }
    }
}
