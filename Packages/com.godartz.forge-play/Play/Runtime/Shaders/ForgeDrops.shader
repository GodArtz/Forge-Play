// A chuva do quarto numa malha só, que cai por conta da placa de vídeo. RoomRain.cs diz onde cada coisa fica.
// 0: gota solta no ar (ou floco, ou bolha). 1: gota que cai do beiral. 2: respingo no chão. 3: véu de chuva ao longe. 4: respingo da gota do beiral.
Shader "Hidden/GodArtz/Forge/Drops" {
    SubShader {
        Tags { "Queue" = "Geometry+495" "IgnoreProjector" = "True" }
        Blend One One, Zero One
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "ForgeStudio.cginc"
            #include "ForgeWorld.cginc"
            float4 _FrSky, _FaAt[8], _FaInk[8];
            float4 _Box, _BoxAt; // o tamanho da nuvem de gotas e o meio dela no chão; w: onde é o chão
            float4 _Roofs[4];    // debaixo destes tetos não chove: de x a x, de z a z
            float4 _RoofTop;     // a altura de cada um
            float4 _Round;       // debaixo de uma cúpula também não: raio e altura
            float4 _Lean;        // xy: para onde o vento deita a chuva, z: o quanto a corrida do trem a deita, w: o tempo já corrido quando a pressa muda
            float _Follow;       // 1: a nuvem de gotas acompanha quem anda, mas cada gota fica no seu lugar da rua
            float _Veil;         // 1: as cortinas de chuva ao longe também acompanham
            float _Rise;         // 1: são bolhas, e sobem
            float _Bright;       // o quanto o véu aparece num lugar escuro
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 more : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 what : TEXCOORD1; float3 tint : TEXCOORD2; }; // what: tipo, força, vida ou altura, sorte

            float In(float2 p, float4 r) { return step(r.x, p.x) * step(p.x, r.y) * step(r.z, p.y) * step(p.y, r.w); }
            v2f vert(appdata i) {
                v2f o;
                float kind = i.more.y, h = i.more.x, t = _FrTime.x, rain = _FrTime.y, some = 1, life = 0, tall, wide = 0.0032, ball = 0, up = 0;
                float2 lean = _Lean.xy * _FrTime.w;
                float3 p = i.vertex.xyz, eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz, way = normalize(float3(lean.x, 1, lean.y));
                o.uv = i.uv;
                if (kind > 2.5 && kind < 3.5) {
                    p.xz += _BoxAt.xz * _Veil;
                    float skew = dot(lean, i.more.zw) + _Lean.z, s = sqrt(1 + skew * skew);
                    o.uv = float2((i.uv.x - skew * i.uv.y) / s, i.uv.y * s);
                    o.what = float4(3, _Bright * (1 - _FwSnow) * smoothstep(0, 0.06, rain), step(1, h), frac(h));
                } else {
                    if (kind < 0.5) {
                        float3 seed = p;
                        // Cada gota vira floco na sua vez.
                        ball = max(_Rise, step(frac(h * 23.7), _FwSnow * 1.01 - 0.005));
                        float speed = _Rise > 0.5 ? -(0.35 + 0.5 * h) : lerp(7.2 + 2 * h, 0.75 + 0.6 * h, ball);
                        lean *= 1 + 1.6 * ball;
                        p.y = _BoxAt.w + _Box.y * frac(seed.y - t * speed / _Box.y);
                        if (_Follow > 0.5) seed.xz = frac(seed.xz - _BoxAt.xz / _Box.xz);
                        p.xz = _BoxAt.xz + (seed.xz - 0.5) * _Box.xz + lean * (p.y - 1.5);
                        p.xz += ball * (0.30 - 0.18 * _Rise) * float2(sin(t * (0.5 + h) + seed.x * 60), cos(t * (0.4 + h * 0.7) + seed.z * 60));
                        way = normalize(float3(lean.x, 1, lean.y));
                        tall = 0.15 + 0.22 * rain + 0.10 * frac(h * 5.3);
                        some = _Rise > 0.5 ? 1 : step(h, 0.12 + 0.88 * rain) * smoothstep(0, 0.06, rain);
                        // Não basta estar fora do teto: o caminho que a gota fez até aqui também não pode ter passado por ele. Vale a ponta de baixo do risco, não o meio.
                        for (int k = 0; k < 4; k++) some *= 1 - step(p.y - tall * 0.5, _RoofTop[k]) * max(In(p.xz, _Roofs[k]), In(p.xz + lean * max(_RoofTop[k] - p.y, 0), _Roofs[k]));
                        if (_Round.x > 0) {
                            float3 a = p / _Round.xyx, d = float3(lean.x, 1, lean.y) / _Round.xyx;
                            a += d * max(0, -dot(a, d) / dot(d, d));
                            some *= step(1, dot(a, a));
                        }
                        if (ball > 0.5) { wide = (_Rise > 0.5 ? 0.007 : 0.010) + 0.011 * frac(h * 9.1); some *= 1.8; }
                    } else if (kind > 1.5 && kind < 2.5) {
                        // O respingo pula, abre e some; depois espera a próxima gota.
                        float each = 0.45 + 1.5 * frac(h * 7.7), beat = t / each + h * 31, turn = floor(beat);
                        life = (beat - turn) * each / 0.26;
                        some = step(life, 1) * step(frac(h * 57 + turn * 0.618), 0.08 + 0.92 * rain) * smoothstep(0, 0.06, rain) * (1 - _FwSnow);
                        up = 1;
                        if (_Follow > 0.5) {
                            p.xz = _BoxAt.xz + (frac((p.xz - _BoxAt.xz) / _Box.xz) - 0.5) * _Box.xz;
                            for (int k = 0; k < 4; k++) some *= 1 - In(p.xz, _Roofs[k]);
                        }
                    } else {
                        // A gota engorda na beira do telhado, cai, e respinga onde bate.
                        float each = 1.5 + 1.7 * h, f = frac(t / each + h * 47), fall = max(f * each - each + 1.25, 0), top = p.y, floor_ = i.more.z, hit = sqrt(max(top - floor_, 0) / 4.9);
                        some = step(frac(h * 7), 0.35 + 0.65 * rain) * (1 - _FwSnow);
                        if (kind < 1.5) {
                            p.y -= 4.9 * fall * fall;
                            tall = 0.014 + 0.17 * saturate(fall * 3);
                            wide = 0.0045;
                            some *= step(fall, hit) * 1.8;
                        } else {
                            p.y = floor_;
                            life = (fall - hit) / 0.28;
                            some *= step(0, life) * step(life, 1) * 1.7;
                            up = 1.35;
                        }
                        // Quase a prumo: perto da parede o vento não a leva para debaixo do telhado.
                        p.xz += lean * (p.y - top) * 0.03;
                    }
                    float3 to = eye - p;
                    float away = length(to);
                    float3 right = normalize(cross(way, to + float3(0.0001, 0, 0)));
                    if (up > 0) {
                        float size = 0.085 * up * (0.7 + 0.6 * frac(h * 13)), seen = max(size, away * 0.0045);
                        p += right * (i.uv.x - 0.5) * seen * 1.5 + float3(0, 1, 0) * (i.uv.y - 0.06) * seen;
                        some *= size / seen * saturate(away * 1.4 - 0.4);
                        kind = 2;
                    } else {
                        float thick = max(wide, away * 0.0011);
                        if (ball > 0.5) tall = thick * 2;
                        p += right * (i.uv.x - 0.5) * thick * 2 + (ball > 0.5 ? normalize(cross(to, right)) : way) * (i.uv.y - 0.5) * tall;
                        // Perto do olho a gota se desfaz: um risco grosso na cara não parece chuva.
                        some *= wide / thick * smoothstep(0.5, 1.7, away);
                        kind = ball > 0.5 ? 1 : 0;
                    }
                    o.what = float4(kind, some, life, h);
                    if (some < 0.003) p = eye;
                }
                // A gota pega a luz de quem está perto dela.
                float3 lamp = 0;
                for (int j = 0; j < 8; j++) {
                    float3 l = _FaAt[j].xyz - p;
                    float d2 = dot(l, l), fall = saturate(1 - sqrt(d2) / max(_FaAt[j].w, 0.01));
                    lamp += _FaInk[j].rgb * fall * fall / (0.6 + d2);
                }
                o.tint = _FrSky.rgb * 0.8 + _FaFog.rgb * (kind == 1 ? (_Rise > 0.5 ? 1.6 : 0.9) : 0.35) + lamp * 0.45;
                o.pos = UnityObjectToClipPos(float4(p, 1));
                return o;
            }
            half4 frag(v2f i) : SV_Target {
                float a, kind = floor(i.what.x + 0.5);
                if (kind == 3) {
                    // Riscos finos em colunas, cada uma com a sua pressa, e rajadas que passam como cortinas.
                    float2 cell = float2(0.085, 1.7);
                    float x = i.uv.x / cell.x, col = floor(x), h = FsHash(float2(col, i.what.w * 91));
                    float y = i.uv.y / cell.y + (_Lean.w > 0 ? _Lean.w : _FrTime.x * max(1, _Lean.z)) * (4.4 + 1.3 * h) + h * 31, r = FsHash(float2(col, floor(y)) + i.what.w * 37), f = frac(y);
                    float thin = max(0.07, fwidth(x) * 0.8);
                    float gust = 0.25 + 1.4 * FsNoise(float2(i.uv.x * 0.13 - _FrTime.x * 0.30, i.uv.y * 0.07 + i.what.w * 50));
                    a = saturate(1 - abs(frac(x) - 0.5) / thin) * min(1, 0.07 / thin) * smoothstep(0, 0.10, f) * smoothstep(0.40, 0.12, f) * step(1 - (0.05 + 0.40 * _FrTime.y), r) * saturate(1.5 - fwidth(y) * 3);
                    a = (a * 0.75 + 0.030 * _FrTime.y * gust) * gust * smoothstep(1, 0.6, i.what.z) * smoothstep(0, 0.16, i.what.z);
                } else if (kind == 2) {
                    // Seis gotinhas que sobem e caem, e a mancha de água que abre embaixo.
                    float2 p = float2((i.uv.x - 0.5) * 1.5, i.uv.y - 0.06);
                    float l = i.what.z;
                    a = 0;
                    for (int k = 0; k < 6; k++) {
                        float r = frac(i.what.w * (17 + k * 7.3) + k * 0.37);
                        float2 at = float2((k - 2.5) * 0.25 * (0.6 + 0.7 * r) * l, (0.7 + 3.6 * frac(r * 7.9)) * l * (1 - l) * 0.95);
                        a += smoothstep(0.050 + 0.02 * r, 0.012, length(p - at));
                    }
                    float base = length(p * float2(1, 3.4)) / (0.10 + 0.55 * l);
                    a = a * 0.9 * (1 - l * l) + 0.45 * smoothstep(1, 0.75, base) * smoothstep(0.35, 0.9, base) * (1 - l);
                } else if (kind == 1) {
                    float r = length(i.uv * 2 - 1);
                    a = _Rise > 0.5 ? smoothstep(1, 0.8, r) * (0.18 + 0.8 * smoothstep(0.45, 0.9, r)) : smoothstep(1, 0.1, r);
                } else {
                    // Num risco mais fino que um ponto, a beirada pode cair fora da gota: sem o corte ela sairia preta.
                    a = saturate(1 - abs(i.uv.x * 2 - 1)) * smoothstep(0, 0.2, i.uv.y) * smoothstep(1, 0.55, i.uv.y);
                }
                return half4(max(FsPainted(i.tint) * a * i.what.y, 0), 0);
            }
            ENDCG
        }
    }
}
