// Fundo do estúdio: a mesma conta serve ao céu e ao chão, por isso não há emenda entre os dois.
// Todas as cores chegam em espaço linear.
float4 _FsA, _FsB, _FsC, _FsProp;
float4 _FsShape; // x: espalhamento, y: diagonal, z: tipo (0 degradê, 1 imagem, 2 cor pronta do laboratório), w: brilho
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

half3 StudioBack(float3 d) {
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
