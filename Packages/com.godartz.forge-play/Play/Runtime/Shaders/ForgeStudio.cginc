// Fundo do estúdio: a mesma conta serve ao céu e ao chão, por isso não há emenda entre os dois.
// Todas as cores chegam em espaço linear.
float4 _FsA, _FsB, _FsC, _FsProp;
float4 _FsShape; // x: espalhamento, y: diagonal, z: tipo (0 degradê, 1 imagem, 2 cor pronta do laboratório, 3 desenho), w: brilho
float4 _FsImage; // x: giro, y: nível de desfoque, z: imagem em cubo, w: quanto clarear
float4 _FsExtra; // x: aurora, y: sol, z: estrelas
float4 _FsFront; // para onde olha a frente do estúdio
float4 _FsLabHorizon, _FsLabGround;
float4 _FsBeat; // a música agora, dos graves aos agudos; zero quando o estúdio não reage
sampler2D _FsMap;
samplerCUBE _FsCube;
half4 _FsMap_HDR, _FsCube_HDR;

// A cor que pinta o quarto inteiro. w: quanto. Fora dele é zero, e a conta não muda nada.
float4 _FrPaint;
// Vale o canal mais forte: o claro continua claro, o escuro continua escuro, e pintar duas vezes dá no mesmo.
float3 FsPainted(float3 c) {
    float m = max(c.r, max(c.g, c.b));
    return lerp(c, _FrPaint.rgb * m + 0.22 * saturate(m - 0.75), _FrPaint.w);
}

float FsHash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float FsHash3(float3 p) { p = frac(p * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yzx + 33.33); return frac((p.x + p.y) * p.z); }
float FsNoise(float2 p) {
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(FsHash(i), FsHash(i + float2(1, 0)), f.x), lerp(FsHash(i + float2(0, 1)), FsHash(i + 1), f.x), f.y);
}

// Misturar pela raiz deixa o meio do degradê claro em vez de sujo
half3 FsMix(half3 a, half3 b, float t) { half3 c = lerp(sqrt(a), sqrt(b), t); return c * c; }

// Fundos simples: formas e traços em três cores. Contas de distância, sem imagem nenhuma.
float4 _FsArt;   // x: qual desenho, y: tamanho, z: giro, w: grossura
float4 _FsArtAt; // xy: onde fica o meio, z: sombra no chão
float _FsFlat;   // 1 enquanto uma foto é desenhada: o desenho fica reto no quadro

float FsEdge(float d, float px) { return saturate(0.5 - d / px); }
float FsOdd(float n) { return n - 2 * floor(n * 0.5); }
float FsTri(float2 p, float r) {
    const float k = 1.7320508;
    p.x = abs(p.x) - r;
    p.y += r / k;
    if (p.x + k * p.y > 0) p = float2(p.x - k * p.y, -k * p.x - p.y) * 0.5;
    p.x -= clamp(p.x, -2 * r, 0);
    return -length(p) * sign(p.y);
}
float FsHeart(float2 p) {
    p.x = abs(p.x);
    if (p.y + p.x > 1) return length(p - float2(0.25, 0.75)) - 0.35355;
    float2 a = p - float2(0, 1), b = p - 0.5 * max(p.x + p.y, 0);
    return sqrt(min(dot(a, a), dot(b, b))) * sign(p.x - p.y);
}
float FsStar(float2 p, float r) {
    const float2 k1 = float2(0.809016994, -0.587785252), k2 = float2(-0.809016994, -0.587785252);
    p.x = abs(p.x);
    p -= 2 * max(dot(k1, p), 0) * k1;
    p -= 2 * max(dot(k2, p), 0) * k2;
    p.x = abs(p.x);
    p.y -= r;
    float2 ba = 0.48 * float2(-k1.y, k1.x) - float2(0, 1);
    float h = clamp(dot(p, ba) / dot(ba, ba), 0, r);
    return length(p - ba * h) * sign(p.y * ba.x - p.x * ba.y);
}

/// p: do meio do quadro, com a metade da altura valendo 1. px: o tamanho de um ponto da imagem nessa medida.
half3 FsArt(float2 p, float px) {
    float kind = _FsArt.x, w = _FsArt.w, s, k;
    p -= _FsArtAt.xy;
    sincos(_FsArt.z, s, k);
    p = float2(p.x * k + p.y * s, p.y * k - p.x * s);
    float size = max(_FsArt.y, 0.05), step_ = 0.28 * size, e = px / step_;
    float2 q = p / step_;
    // As linhas ímpares andam meio passo.
    float row = floor(q.y), odd = FsOdd(row);
    float2 g = float2(q.x + 0.5 * odd, q.y), cell = float2(floor(g.x), row), f = frac(g) - 0.5;
    float one = 0, two = 0, m;
    if (kind < 1.5) {
        m = FsEdge(length(f) - lerp(0.08, 0.48, w), e);
        one = m * (1 - odd); two = m * odd;
    } else if (kind < 2.5) {
        m = FsEdge(abs(f.y) - w * 0.5, e);
        one = m * (1 - odd); two = m * odd;
    } else if (kind < 3.5) {
        float n = 2 * max(3, round(10 / size)), t = atan2(p.y, p.x) * n * 0.1591549, side = FsOdd(floor(t));
        m = FsEdge((abs(frac(t) - 0.5) - w * 0.5) * 6.2831853 / n * length(p), px);
        one = m * (1 - side); two = m * side;
    } else if (kind < 4.5) {
        float2 l = 0.5 - abs(frac(q) - 0.5);
        one = FsEdge(min(l.x, l.y) - w * 0.2, e);
        two = FsEdge(length(l) - w * 0.42, e);
    } else if (kind < 5.5) {
        float2 l = (abs(frac(q * 0.5) - 0.5) - 0.25) * 2;
        float a = FsEdge(l.x, e), b = FsEdge(l.y, e);
        one = a * b + (1 - a) * (1 - b);
    } else if (kind < 6.5) {
        float y = q.y + 0.35 * sin(q.x * 3.1415927), line_ = FsOdd(floor(y));
        m = FsEdge((abs(frac(y) - 0.5) - w * 0.5) * 0.8, e);
        one = m * (1 - line_); two = m * line_;
    } else if (kind < 7.5) {
        float2 c = float2(q.x * 0.45, q.y * 1.5);
        float r = floor(c.y);
        c.x += FsHash(float2(r, 3.7)) * 7;
        float pick = FsHash(float2(floor(c.x), r) + 0.5);
        float2 d = (frac(c) - 0.5) / float2(0.45, 1.5);
        m = FsEdge(length(float2(max(abs(d.x) - 0.35 - 0.3 * pick, 0), d.y)) - lerp(0.03, 0.26, w), e);
        one = m * step(pick, 0.6); two = m - one;
    } else if (kind < 8.5) {
        float up = FsOdd(cell.x) > 0.5 ? -1 : 1;
        m = FsEdge(FsTri(float2(f.x, f.y * up), lerp(0.12, 0.46, w)), e);
        one = m * step(0, up); two = m - one;
    } else if (kind < 9.5) {
        float r = lerp(0.25, 0.85, w);
        m = FsEdge(FsHeart(f / r + float2(0, 0.55)) * r, e);
        one = m * (1 - odd); two = m * odd;
    } else if (kind < 10.5) {
        m = FsEdge(FsStar(f, lerp(0.14, 0.5, w)), e);
        one = m * (1 - odd); two = m * odd;
    } else if (kind < 11.5) {
        float r = length(p), disc = 0.8 * size;
        one = FsEdge(r - disc, px);
        two = FsEdge(abs(r - disc * 1.12) - w * 0.1 * size, px);
    } else if (kind < 12.5) {
        float2 l = frac(q * 2) - 0.5;
        float r = saturate(0.5 - p.y * 0.5) * lerp(0.35, 0.95, w);
        one = r > 0.02 ? FsEdge(length(l) - r * 0.75, e * 2) : 0;
    } else {
        float h = FsHash(cell + 0.31), h2 = FsHash(cell.yx + 7.7), h3 = FsHash(cell + 19.3);
        float2 d = f - (float2(h2, h3) - 0.5) * 0.35;
        sincos(h * 6.2831853, s, k);
        d = float2(d.x * k + d.y * s, d.y * k - d.x * s);
        float r = lerp(0.1, 0.32, w), t = r * 0.28;
        float far = h3 < 0.3 ? abs(length(d) - r * 0.75) - t * 0.6 : h3 < 0.6 ? length(float2(max(abs(d.x) - r, 0), d.y)) - t : h3 < 0.8 ? FsTri(d, r) : min(max(abs(d.x) - r, abs(d.y) - t), max(abs(d.y) - r, abs(d.x) - t));
        m = FsEdge(far, e);
        one = m * step(h2, 0.5); two = m - one;
    }
    return lerp(lerp(_FsA.rgb, _FsB.rgb, saturate(one)), _FsC.rgb, saturate(two));
}

half3 FsArtBack(float3 d) {
    if (_FsFlat > 0.5) {
        // Reto no quadro: some a diferença entre parede e chão, como num cartaz.
        float3 v = mul((float3x3)UNITY_MATRIX_V, d);
        return FsArt(v.xy / max(-v.z, 0.0001) * unity_CameraProjection._m11, 2 / _ScreenParams.y);
    }
    // Andando pelo estúdio o desenho fica parado na parede do fundo; nas costas de quem olha e nos pés sobra a cor lisa.
    float2 f = normalize(_FsFront.xz);
    float around = atan2(d.z * f.x - d.x * f.y, -(d.x * f.x + d.z * f.y)), up = asin(clamp(d.y, -1, 1));
    half3 c = FsArt(float2(around, up - 0.12) / 0.42, 2 / (_ScreenParams.y * unity_CameraProjection._m11 * 0.42));
    return lerp(_FsA.rgb, c, smoothstep(3.0, 2.4, abs(around)) * smoothstep(1.2, 0.8, abs(up)));
}

half3 StudioBack(float3 d) {
    if (_FsShape.z > 2.5) return FsArtBack(d);
    if (_FsShape.z > 1.5) return lerp(_FsLabHorizon.rgb, _FsLabGround.rgb, smoothstep(0.0, -0.18, d.y));
    // Lado e frente do estúdio, sem depender de para onde a sala está virada
    float2 f = normalize(_FsFront.xz);
    float side = d.x * f.y - d.z * f.x, front = d.x * f.x + d.z * f.y;
    half3 c;
    if (_FsShape.z > 0.5) {
        float s, k;
        sincos(_FsImage.x, s, k);
        float3 r = float3(d.x * k - d.z * s, d.y, d.x * s + d.z * k);
        if (_FsImage.z > 0.5) c = DecodeHDR(texCUBElod(_FsCube, float4(r, _FsImage.y)), _FsCube_HDR);
        else c = DecodeHDR(tex2Dlod(_FsMap, float4(atan2(r.x, r.z) * 0.1591549 + 0.5, asin(clamp(r.y, -1, 1)) * 0.3183099 + 0.5, 0, _FsImage.y)), _FsMap_HDR);
        c *= _FsImage.w;
    } else {
        float high = asin(clamp(d.y, -1, 1)) * 57.29578 + side * _FsShape.y * 30;
        float t = saturate(0.5 + (high - 6) / (_FsShape.x * 100));
        t = smoothstep(0, 1, t);
        c = t < 0.5 ? FsMix(_FsA.rgb, _FsB.rgb, t * 2) : FsMix(_FsB.rgb, _FsC.rgb, t * 2 - 1);
    }

    if (_FsExtra.z > 0) {
        float3 g = d * 140, cell = floor(g);
        float h = FsHash3(cell);
        float beat = 0.65 + 0.35 * sin(_Time.y * (1 + h * 3) + h * 400);
        c += step(0.994, h) * smoothstep(0.5, 0.08, length(frac(g) - 0.5)) * smoothstep(-0.05, 0.15, d.y) * beat * _FsExtra.z * (0.3 + frac(h * 977)) * (1 + 2.2 * _FsBeat.w);
        // Faixa de poeira clara que cruza o fundo
        float band = d.y * 0.8 - side * 0.55 - 0.18;
        c += _FsProp.rgb * exp(-band * band * 14) * (0.25 + 0.75 * FsNoise(d.xy * 5 + 3) * FsNoise(d.zy * 9)) * 0.55 * _FsExtra.z * smoothstep(-0.1, 0.1, d.y) * (1 + 0.9 * _FsBeat.x);
    }
    if (_FsExtra.x > 0) {
        float a = atan2(side, front), up = 0;
        for (int k = 0; k < 3; k++) {
            float base_ = 0.07 + k * 0.1 + 0.07 * sin(a * (2 + k) + _Time.y * 0.11 * (k + 1) + k * 2.1) + 0.03 * sin(a * 7 + _Time.y * 0.17 + k);
            float e = d.y - base_;
            float2 around = float2(side, front) * (11 + k * 7);
            float ray = 0.45 + 0.55 * FsNoise(around + _Time.y * 0.12) * (0.6 + 0.8 * FsNoise(around * 3.1));
            float glow = smoothstep(-0.03, 0.02, e) * exp(-max(e, 0) * (5 + k)) * ray;
            c += lerp(_FsProp.rgb, _FsC.rgb, saturate(e * 3.2)) * glow * _FsExtra.x * (0.75 - k * 0.15) * (1 + 1.3 * (k == 0 ? _FsBeat.x : k == 1 ? _FsBeat.y : _FsBeat.z));
        }
    }
    if (_FsExtra.y > 0) {
        // Atrás de quem está de frente para o estúdio
        float3 to = normalize(float3(-f.x, 0.17, -f.y));
        float s2 = saturate(dot(d, to));
        c += _FsProp.rgb * (smoothstep(0.978, 0.984, s2) * 0.75 + pow(s2, 40) * 0.5 + pow(s2, 7) * 0.22 * (1 + 1.4 * _FsBeat.x)) * _FsExtra.y;
    }
    return c * _FsShape.w;
}
