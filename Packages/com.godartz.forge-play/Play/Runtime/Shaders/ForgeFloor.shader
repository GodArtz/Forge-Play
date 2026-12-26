// O piso do mapa numa conta só: placas, quadriculado de 1 m, caminhos, anéis dos lugares e a luz que escapa das bordas.
// Sem textura: de perto o traço é sempre nítido, e de longe ele se desfaz em vez de tremer.
Shader "Hidden/GodArtz/Forge/Floor" {
    Properties {
        _Color ("Piso", Color) = (0.17, 0.17, 0.19, 1)
        _Line ("Traço", Color) = (0.33, 0.33, 0.37, 1)
        _Glow ("Vermelho", Color) = (0.9, 0.22, 0.21, 1)
    }
    SubShader {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        CGPROGRAM
        // O quadro espera o shader ficar pronto; sem isto o piso aparece ciano na primeira vez.
        #pragma editor_sync_compilation
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        fixed4 _Color, _Line, _Glow;
        float4x4 _FfRoom;   // do mundo para a sala
        float4 _FfRings[7]; // x, z, raio
        float4 _FfPaths[7]; // x, z do fim do caminho, que começa no meio
        float _FfHalf;
        struct Input { float3 worldPos; };

        float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
        // Um traço com borda suave do tamanho de um pixel; mais fino que isso, ele perde força no lugar de piscar.
        float Trace(float far, float half_, float px) { return smoothstep(px, -px, far - half_) * saturate(2 * half_ / max(px, 1e-4)); }
        float Grid(float2 p, float step_, float half_, float2 px) {
            float2 d = abs(frac(p / step_ - 0.5) - 0.5) * step_;
            float2 w = max(half_, px * 0.6);
            float2 l = saturate((w + px * 0.5 - d) / px) * saturate(half_ / w);
            return max(l.x, l.y);
        }

        void surf(Input IN, inout SurfaceOutputStandard o) {
            float2 p = mul(_FfRoom, float4(IN.worldPos, 1)).xz;
            float2 px = max(fwidth(p), 1e-4);
            float w = max(px.x, px.y);
            float edge = _FfHalf - max(abs(p.x), abs(p.y));
            // Placas de 3 m, cada uma com um tom quase igual ao da vizinha.
            float tone = Hash(floor(p / 3 + 0.5) + 7);
            float3 c = _Color.rgb * (0.94 + 0.12 * tone);
            c = lerp(c, _Line.rgb, 0.3 * Grid(p, 1, 0.006, px));
            c = lerp(c, _Color.rgb * 0.35, 0.8 * Grid(p + 1.5, 3, 0.012, px));
            float way = 0, dash = 0, ring = 0, inner = 0;
            for (int i = 0; i < 7; i++) {
                float2 to = _FfPaths[i].xy;
                float len = max(length(to), 1e-3);
                float2 dir = to / len;
                float along = dot(p, dir), side = abs(dot(p, float2(-dir.y, dir.x)));
                float on = step(2.0, along) * step(along, len);
                way = max(way, on * smoothstep(0.72 + w, 0.72 - w, side));
                dash = max(dash, on * Trace(side, 0.025, w) * step(frac(along), 0.55));
                float away = length(p - _FfRings[i].xy), r = _FfRings[i].z;
                if (r <= 0) continue;
                ring = max(ring, Trace(abs(away - r), 0.022, w));
                inner = max(inner, smoothstep(r, 0, away));
            }
            c = lerp(c, _Line.rgb * 0.62, 0.35 * way);
            c = lerp(c, _Line.rgb * 2.2, dash * 0.85);
            c = lerp(c, _Glow.rgb, ring);
            // Encostado na mureta o chão escurece, e a luz dela pinta os primeiros palmos.
            c *= lerp(0.55, 1, smoothstep(0, 0.9, edge));
            o.Albedo = c;
            o.Emission = _Glow.rgb * (ring * 0.45 + inner * 0.012 + 0.16 * exp(-max(edge, 0) * 1.5));
            o.Metallic = 0;
            o.Smoothness = 0.3 + 0.1 * tone;
        }
        ENDCG
    }
    // Dá ao piso o passo que escreve a distância dele. Sem isso a sombra do sol é a do que está atrás do chão.
    FallBack "Diffuse"
}
