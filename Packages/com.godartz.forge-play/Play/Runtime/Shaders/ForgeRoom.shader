// O quarto inteiro numa conta só: as luzes dele são conhecidas, então nada aqui pede luz, sombra nem reflexo ao Unity.
Shader "Hidden/GodArtz/Forge/Room" {
    SubShader {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "ForgeStudio.cginc"
            #include "ForgeRoom.cginc"
            #include "ForgeWet.cginc"
            // Posições no espaço do quarto. w: alcance.
            float4 _FaAt[8], _FaInk[8];
            float _FaShade[8]; // quanto cada luz tem de cúpula: mais para cima e para baixo do que para os lados
            float4 _FaFloorHue, _FaWallHue; // a cor que o chão e as paredes devolvem
            float4 _FrGuide;   // o fio de luz no pé dos móveis, para achar o caminho no escuro
            float4 _FaFeet[12]; // o que pisa no chão: meio e meio tamanho
            float4 _FaOpen;    // a luz do céu aberto; w: 1 onde há um lado de fora sem vidro
            float4 _FaFog;     // nevoeiro: a cor e quanto cobre por metro
            float _FwFrost;    // quanta neve já pousou
            float2 _FwSea;     // y: até onde o ar é seco e o nevoeiro não conta
            float4 _FrSky;     // a luz que entra pela janela
            float4 _FrFill;    // o pouco que vem de todos os lados
            float4 _Glare;     // a cor das lâmpadas já somadas na malha; w: 1 a malha diz onde há telhado, 2 as oito luzes são todas do lugar
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; nointerpolation float2 kind : TEXCOORD1; float3 at : TEXCOORD2; float3 n : TEXCOORD3; float3 eye : TEXCOORD4; float4 baked : TEXCOORD5; };
            v2f vert(appdata i) {
                v2f o;
                float3 n = i.normal, p = Moved(i, n);
                o.pos = UnityObjectToClipPos(float4(p, 1));
                o.color = i.color;
                o.uv = i.uv;
                o.kind = i.kind;
                o.at = p;
                o.baked = i.lit * float4(_Glare.rgb, min(_Glare.w, 1)) * step(_FwMoves, 0.5);
                o.n = n;
                o.eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
                return o;
            }
            float Fbm(float2 p) { return FsNoise(p) * 0.6 + FsNoise(p * 2.7 + 7) * 0.4; }
            float Near(float2 p, float2 c, float2 h) { return length(max(abs(p - c) - h, 0)); }
            half4 frag(v2f i) : SV_Target {
                float kind = floor(i.kind.x + 0.5), gloss = i.kind.y;
                float3 v = normalize(i.eye - i.at), n = normalize(i.n);
                n *= dot(n, v) < 0 ? -1 : 1;
                half3 c = i.color.rgb;
                float shade = 1, soft = 0;
                // O que brilha por conta própria: a cúpula do abajur e as velas.
                if (kind == 5) {
                    float3 ink = _FaInk[(int)(gloss + 0.5)].rgb;
                    float mid = 0.55 + 0.45 * pow(saturate(dot(n, v)), 1.5);
                    return half4(lerp(_FaFog.rgb, ink * c * mid * i.color.a * 0.62 + c * 0.012, exp(-max(0, length(i.eye - i.at) - 14) * _FaFog.w * 0.7)), 1);
                }
                if (kind == 1) { // tábuas do chão
                    float2 q = float2(i.uv.x / 0.16, i.uv.y);
                    float row = floor(q.x), end = frac(q.y / 1.5 + FsHash(float2(row, 3)));
                    float tone = FsHash(float2(row, floor(q.y / 1.5 + FsHash(float2(row, 3)))));
                    float grain = Fbm(float2(i.uv.x * 60, i.uv.y * 3 + tone * 40));
                    float seam = smoothstep(0, 0.05, min(frac(q.x), 1 - frac(q.x))) * smoothstep(0, 0.006, min(end, 1 - end));
                    c *= (0.7 + 0.45 * tone) * (0.75 + 0.45 * grain) * (0.35 + 0.65 * seam);
                } else if (kind == 4) { // pedra
                    float2 q = i.uv / float2(0.34, 0.16);
                    q.x += 0.5 * fmod(abs(floor(q.y)), 2);
                    float2 f = min(frac(q), 1 - frac(q)) * float2(0.34, 0.16);
                    c *= (0.65 + 0.55 * FsHash(floor(q))) * (0.75 + 0.4 * Fbm(i.uv * 22)) * lerp(0.35, 1, smoothstep(0.002, 0.012, min(f.x, f.y)));
                } else if (kind == 3) { // reboco
                    // No tampo redondo o desenho sairia em raios: ali ele corre no chão.
                    c *= 0.9 + 0.16 * Fbm(abs(n.y) > 0.9 ? i.at.xz * 5 : i.uv * 9);
                } else if (kind == 6) { // tapete felpudo
                    float a = Fbm(i.uv * float2(55, 90)), b = Fbm(i.uv * 7);
                    c *= 0.5 + 0.75 * a * (0.7 + 0.5 * b);
                    n = normalize(n + float3(a - 0.5, 0, b - 0.5) * 0.7);
                    soft = 0.5;
                } else if (kind == 2 || kind == 9) { // tecido: rugas largas e trama fina
                    float2 q = i.uv * 5;
                    float a = Fbm(q), dx = Fbm(q + float2(0.09, 0)) - a, dy = Fbm(q + float2(0, 0.09)) - a;
                    float3 t = normalize(cross(n, float3(0.13, 0.31, 0.94))), s = cross(n, t);
                    n = normalize(n - (t * dx + s * dy) * 1.5);
                    float fine = 1 - saturate(fwidth(i.uv.x) * 260);
                    c *= 0.9 + 0.2 * a + 0.12 * fine * (sin(i.uv.x * 1500) * sin(i.uv.y * 1500));
                    soft = 0.35;
                } else if (kind == 14) { // papel de arroz: deixa passar um pouco da luz de trás
                    c *= 0.92 + 0.12 * Fbm(i.uv * 30);
                    soft = 0.8;
                }
                else if (kind == 17) { // o que está ao relento e pega neve
                    float a = Fbm(i.at.xz * 2.1 + i.at.y), b = Fbm(i.at.xz * 14 + i.at.y * 9);
                    c *= 0.6 + 0.7 * b;
                    float white = smoothstep(0.86, 1.2, saturate(n.y) * 0.95 + a * 0.35 + (_FwFrost - 0.5) * 0.8 + 0.1 * b);
                    c = lerp(c, float3(0.62, 0.68, 0.78) * (0.85 + 0.2 * b), white);
                    n = normalize(n + float3(b - 0.5, 0, Fbm(i.at.zx * 14) - 0.5) * lerp(0.7, 0.2, white));
                    soft = 0.4;
                } else if (kind == 18) { // tronco: veio comprido
                    c *= 0.55 + 0.5 * Fbm(float2(i.uv.x * 2.5, i.uv.y * 55)) + 0.35 * Fbm(float2(i.uv.x * 0.7 + floor(i.uv.y * 4) * 9, 3));
                }
                // Ao relento o chão escurece molhado, e a água se junta em poças onde ele é plano.
                float pool = 0;
                float2 open_ = min(i.at.xz - _FaRoof.xz, _FaRoof.yw - i.at.xz);
                float wet = _FaOpen.w > 0.5 && (kind == 17 || kind == 3) ? smoothstep(-0.02, -0.2, min(open_.x, open_.y)) * (kind == 17 ? saturate(1 - _FwFrost * 1.6) : 1) * (1 - i.baked.w) : 0;
                if (wet > 0.001) {
                    float up = abs(normalize(i.n).y);
                    pool = wet * (kind == 3 ? step(0, i.n.y) : 1) * smoothstep(0.95, 0.992, up) * smoothstep(0.60, 0.66, (_Glare.w > 0.5 ? -0.08 : 0) + FsNoise(i.at.xz * 0.9 + 11) * 0.65 + FsNoise(i.at.xz * 2.9) * 0.35);
                    c *= (1 - (kind == 3 ? 0.10 : 0.28) * wet) * (1 - (kind == 3 ? 0.30 : 0.55) * pool);
                    float2 ring = pool > 0.01 ? WetRings(i.at.xz) * 0.35 : 0;
                    n = normalize(lerp(n, float3(-ring.x, 1, -ring.y), pool));
                    gloss = max(gloss, 0.25 * wet + 0.9 * pool);
                }
                // Cantos e o pé dos móveis: a sombra que ninguém projeta.
                float porch = step(_FaRoom.w + 0.05, i.at.z);
                // Do lado de fora das paredes, em toda a volta da casa.
                float shut = 0;
                if (_Glare.w > 0.5 && (i.at.x < _FaRoom.x - 0.07 || i.at.x > _FaRoom.y + 0.07 || i.at.z < _FaRoom.z - 0.07 || i.at.y > _FaPorch.z + 0.08)) porch = shut = 1;
                float3 far = float3(min(i.at.x - _FaRoom.x + porch * 9, _FaRoom.y - i.at.x), min(i.at.y, _FaPorch.z - i.at.y), porch > 0.5 ? i.at.z - _FaRoom.w : min(i.at.z - _FaRoom.z, _FaRoom.w - i.at.z));
                if (_FaOpen.w > 0.5 && porch > 0.5) far = 9;
                float3 an = abs(n);
                shade *= lerp(0.55 + 0.45 * smoothstep(0, 0.55, far.x), 1, an.x) * lerp(0.6 + 0.4 * smoothstep(0, 0.5, far.y), 1, an.y) * lerp(0.6 + 0.4 * smoothstep(0, 0.5, far.z), 1, an.z);
                // Some aos poucos com a altura: um corte seco piscaria no tampo que ficasse bem em cima dele.
                float low = smoothstep(0.055, 0.03, i.at.y) * smoothstep(-0.1, -0.07, i.at.y) * smoothstep(0.3, 0.5, n.y);
                float foot = 9;
                if (low > 0.001) {
                    float d = 1;
                    for (int j = 0; j < 12; j++) d = min(d, Near(i.at.xz, _FaFeet[j].xy, _FaFeet[j].zw));
                    // Escura e estreita bem no pé, larga e fraca em volta.
                    foot = d;
                    shade *= lerp(1, 1 - 0.58 * exp(-max(d, 0) * 13) - 0.24 * exp(-max(d, 0) * 3.6), low);
                }
                half3 lit = i.baked.rgb + _FrFill.rgb * (0.75 + 0.25 * n.y);
                if (_FaOpen.w > 0.5) {
                    // Céu aberto: vem de cima, e debaixo do telhado só entra pelos lados.
                    float2 in_ = min(i.at.xz - _FaRoof.xz, _FaRoof.yw - i.at.xz);
                    lit += _FaOpen.rgb * (0.62 + 0.38 * n.y) * lerp(1, _FaOpen.w > 1.5 ? 0.82 : 0.42, max(smoothstep(-0.4, 1.6, min(in_.x, in_.y)), i.baked.w * 0.8));
                }
                // Chão escuro também mostra o fio de luz.
                float3 shine = _FrGuide.rgb * low * exp(-max(foot, 0) * 6) * (0.10 + 0.5 * dot(c, 0.33)) / max(shade, 0.3), back = 0;
                for (int k = 0; k < 8; k++) {
                    float3 to = _FaAt[k].xyz - i.at;
                    float d2 = dot(to, to), d = sqrt(d2), fall = saturate(1 - d / _FaAt[k].w);
                    // A parede segura as luzes de dentro.
                    if (k < 3) fall *= 1 - shut * step(_Glare.w, 1.5);
                    float3 l = to / max(d, 0.001);
                    float a = fall * fall / (0.12 + d2);
                    back += _FaInk[k].rgb * fall * fall / (1.3 + d2);
                    // A cúpula do abajur abre dois leques de luz na parede e deixa o meio mais calmo.
                    a *= lerp(1, 0.55 + 1.05 * smoothstep(0.35, 0.85, abs(l.y)), _FaShade[k]);
                    lit += _FaInk[k].rgb * a * saturate((dot(n, l) + soft) / (1 + soft));
                    if (gloss > 0.01) shine += _FaInk[k].rgb * a * pow(saturate(dot(n, normalize(l + v))), 38) * gloss * 1.5;
                }
                // A poça devolve o céu, e mais ainda vista de lado.
                shine += _FaFog.rgb * pool * (0.12 + 0.80 * pow(1 - saturate(dot(n, v)), 3)) * max(0, 1 + 3 * (n.x - n.z));
                // O que já bateu no chão e nas paredes volta com a cor deles.
                lit += back * lerp(_FaFloorHue.rgb, _FaWallHue.rgb, n.y * 0.5 + 0.5) * 1.25;
                // A janela é uma luz grande: vale o ponto dela mais perto daqui.
                {
                    float pane = porch > 0.5 ? _FaPorch.y + 0.4 : _FaRoom.w + 0.02, open = porch > 0.5 ? 1 - saturate(_FaOpen.w) : 0.55 + 0.45 * smoothstep(_FaPorch.x + 1, _FaPorch.x - 0.6, i.at.x);
                    float3 to = float3(clamp(i.at.x, _FaRoom.x + 0.5, _FaRoom.y - 0.5), clamp(i.at.y, 0.3, 3), pane) - i.at;
                    float d2 = dot(to, to);
                    float a = saturate(dot(n, to / sqrt(max(d2, 0.0001))) * 0.8 + 0.2) / (1 + d2 * 0.42);
                    // As gotas no vidro tremem na luz que chega às paredes.
                    float run = Fbm(float2(i.at.x * 2.2 + i.at.y * 0.6, i.at.y * 1.4 + i.at.z + _FrTime.x * 0.16)) * 0.6 + Fbm(float2(i.at.x * 7 - i.at.z * 3, i.at.y * 2.5 + _FrTime.x * 0.45)) * 0.4;
                    lit += _FrSky.rgb * a * open * lerp(1, 0.45 + 1.1 * run, _FrTime.y);
                    if (gloss > 0.01) {
                        // O chão encerado devolve um pouco da janela.
                        float3 r = reflect(-v, n);
                        float t = (pane - i.at.z) / max(r.z, 0.02);
                        float3 h = i.at + r * t;
                        // Quanto mais longe o vidro, mais o reflexo se espalha: a ponta dele some aos poucos, e não numa linha.
                        float far_ = 0.5 + 0.55 * t;
                        float in_ = smoothstep(0.02, 0.5, r.z) * smoothstep(_FaRoom.x, _FaRoom.x + far_, h.x) * smoothstep(_FaRoom.y, _FaRoom.y - far_, h.x) * smoothstep(0, 0.4, h.y) * smoothstep(3.6, 2.7, h.y) * open;
                        shine += _FrSky.rgb * in_ * gloss * (0.1 + 0.9 * pow(1 - saturate(dot(n, v)), 4)) * 0.8;
                    }
                }
                // O veludo do tecido visto de lado.
                float rim = pow(1 - saturate(dot(n, v)), 3) * soft * 0.7;
                c = c * lit * shade * (1 + rim) + shine * shade;
                c = lerp(_FaFog.rgb, c, exp(-max(0, length(i.eye - i.at) - _FwSea.y) * _FaFog.w));
                c = FsPainted(c);
                // Meio nível de ruído: no escuro o degradê não vira degraus.
                c = sqrt(max(c, 0)) + (FsHash(i.pos.xy + frac(_FrTime.x) * 61) - 0.5) / 255;
                return half4(c * c, 1);
            }
            ENDCG
        }

        Pass {
            // Só a distância, para a sombra dos cantos e os filtros. Nenhuma luz do quarto faz sombra.
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "ForgeRoom.cginc"
            float4 vert(appdata i) : SV_POSITION { float3 n = i.normal; return UnityObjectToClipPos(float4(Moved(i, n), 1)); }
            half4 frag() : SV_Target { return 0; }
            ENDCG
        }
    }
}
