// Passagem entre lugares: blocos de seis lados cobrem a imagem, com luz na borda de cada um, e um anel gira no meio.
Shader "Hidden/GodArtz/Forge/Passage" {
    Properties { _MainTex ("Imagem", 2D) = "black" {} }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _State; // x: quanto cobre, y: 1 = da beirada para o meio, z: 1 = abrindo, w: relógio
            float4 _Body, _Light;

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float2 wrap(float2 x, float2 y) { return x - y * floor(x / y); }
            // xy: lugar dentro do bloco; zw: o meio dele
            float4 cell(float2 p) {
                const float2 r = float2(1, 1.7320508), h = r * 0.5;
                float2 a = wrap(p, r) - h, b = wrap(p - h, r) - h;
                float2 g = dot(a, a) < dot(b, b) ? a : b;
                return float4(g, p - g);
            }
            float reach(float2 g) { g = abs(g); return max(dot(g, float2(0.5, 0.8660254)), g.x); }

            half4 frag(v2f_img i) : SV_Target {
                float cover = _State.x, wide = _ScreenParams.x / _ScreenParams.y, t = _State.w;
                float2 q = (i.uv - 0.5) * float2(wide, 1);
                float corner = length(float2(wide, 1)) * 0.5, away = length(q);

                // A imagem é puxada para o meio e as cores se separam enquanto a tela fecha
                float pull = cover * cover * (3 - 2 * cover);
                float2 dir = i.uv - 0.5;
                half3 c = 0;
                for (int k = 0; k < 6; k++) {
                    float s = 1 - pull * (0.05 + 0.045 * k);
                    float split = pull * 0.012;
                    c.r += tex2D(_MainTex, 0.5 + dir * (s + split)).r;
                    c.g += tex2D(_MainTex, 0.5 + dir * s).g;
                    c.b += tex2D(_MainTex, 0.5 + dir * (s - split)).b;
                }
                c /= 6;

                float4 g = cell(q * 9);
                // O meio do bloco em números inteiros: sem isto a conta treme de um ponto para o outro
                float2 id = round(g.zw * float2(2, 1.1547005));
                float order = saturate(length(g.zw) / 9 / corner);
                order = (_State.y > 0.5 ? 1 - order : order) * 0.85 + hash(id) * 0.15;
                float own = saturate((cover * 1.45 - order) / 0.45);
                own = own * own * (3 - 2 * own);
                float edge = reach(g.xy), size = own * 0.53;
                float inside = smoothstep(size + 0.012, size - 0.012, edge) * step(0.001, own);

                // Um bloco: escuro, um pouco mais claro perto do meio da tela, com um fio de luz em volta
                half3 block = _Body.rgb * (0.55 + 0.9 * hash(id + 7)) + _Light.rgb * 0.10 * exp(-away * 3.2);
                float wave = 0.5 + 0.5 * sin(length(g.zw) * 1.6 - t * 6);
                block += _Light.rgb * smoothstep(0.42, 0.5, edge) * (0.05 + 0.30 * wave * wave);
                // O anel no meio: três arcos em alturas e velocidades diferentes
                float around = atan2(q.y, q.x);
                for (int n = 0; n < 3; n++) {
                    float r = 0.24 + n * 0.035, spin = t * (n == 1 ? -2.6 : 1.7 + n * 0.8);
                    float arc = smoothstep(0.15, 0.35, sin(around * (n + 1) + spin));
                    block += _Light.rgb * arc * smoothstep(0.0055, 0.002, abs(away - r)) * smoothstep(0.7, 1, cover) * 1.6;
                }
                c = lerp(c, block, inside);
                // A borda de quem ainda cresce ou encolhe acende
                float live = own * (1 - own) * 4;
                c += _Light.rgb * exp(-abs(edge - size) * 26) * live * 1.5;
                // Ao abrir, uma onda de luz corre para fora
                if (_State.z > 0.5) {
                    float ring = (1 - cover) * corner * 1.35;
                    c += _Light.rgb * exp(-abs(away - ring) * 16) * cover * 0.55;
                }
                return half4(c, 1);
            }
            ENDCG
        }
    }
}
