// O que se vê da cúpula: o céu que se abre e o mar de nuvens. Usa FsNoise, de ForgeStudio.cginc.
float4 _FrTime; // x: tempo, y: chuva, z: relâmpago
float4 _FaFog;  // a cor do nevoeiro e quanto ele cobre por metro
float _FwGlow;  // o brilho escolhido no painel
float _FwSnow;  // 0: chuva, 1: neve
float _FwOpen;  // 0: céu fechado, 1: aberto

float FwFbm(float2 p) { return FsNoise(p) * 0.55 + FsNoise(p * 2.3 + 7) * 0.3 + FsNoise(p * 5.1 + 3) * 0.15; }

float3 FwSpark(float2 p, float seed, float rare) {
    float2 id = floor(p), f = frac(p) - 0.5;
    float h = FsHash(id + seed), k = frac(h * 57), px = max(fwidth(p.x) + fwidth(p.y), 0.02);
    f -= (float2(k, frac(h * 131)) - 0.5) * 0.6;
    float size = max(0.05 + 0.05 * k * k, px * 0.55), glow = min(1, 0.10 * 0.10 / (size * size) * 4);
    float tw = 0.7 + 0.3 * sin(_FrTime.x * (0.5 + 1.6 * k) + h * 80);
    return step(rare, h) * smoothstep(size, size * 0.25, length(f)) * glow * tw * (0.35 + 1.5 * pow(frac(h * 311), 4)) * lerp(float3(1, 0.78, 0.58), float3(0.66, 0.82, 1), frac(h * 77));
}
float _FwBow; // o arco-íris da lua, de 0 a 1
static const float3 FwMoon = float3(0.252, 0.225, -0.941);
// O céu da cúpula: nuvens que se abrem e, por trás, as estrelas. Embaixo, um mar de nuvens.
float3 FwStars(float3 d) {
    float3 c;
    float2 flat_ = d.xz / (1 + abs(d.y));
    float s, k;
    sincos(_FrTime.x * 0.0016, s, k);
    float2 p = float2(flat_.x * k - flat_.y * s, flat_.x * s + flat_.y * k);
    float3 stars = FwSpark(p * 46, 1, 0.72) + FwSpark(p * 90 + 7, 2, 0.70) * 0.7;
    float band = p.x * 0.72 + p.y * 0.70 + 0.10 + 0.12 * (FsNoise(p * 3) - 0.5), way = exp(-band * band * 26);
    float dust = FwFbm(p * 9 + 3);
    if (d.y > 0) {
        c = lerp(float3(0.030, 0.040, 0.078), float3(0.005, 0.008, 0.024), smoothstep(0, 0.75, d.y));
        c += way * (float3(0.075, 0.070, 0.120) * smoothstep(0.25, 0.75, dust) + float3(0.09, 0.055, 0.06) * smoothstep(0.55, 0.9, FwFbm(p * 17)));
        c += stars * (0.8 + 1.2 * way) * smoothstep(0, 0.12, d.y);
        // De vez em quando uma estrela cai.
        float beat = _FrTime.x / 11, id = floor(beat), t = frac(beat) * 11;
        float2 from = float2(FsHash(float2(id, 1)), FsHash(float2(id, 2))) * 1.1 - 0.55, go = normalize(float2(FsHash(float2(id, 3)) - 0.5, -0.6)), at = from + go * t * 0.75, o = p - at;
        float along = dot(o, -go), off = dot(o, float2(-go.y, go.x));
        c += float3(0.8, 0.9, 1) * exp(-off * off * 90000) * smoothstep(0.16, 0, along) * step(0, along) * smoothstep(0, 0.1, t) * smoothstep(0.9, 0.5, t) * 0.9;
        // A lua cheia, baixa, com as manchas dela.
        float3 mu = normalize(cross(float3(0, 1, 0), FwMoon)), mo = d - FwMoon;
        float2 mp = float2(dot(mo, mu), dot(mo, cross(FwMoon, mu))) / 0.052;
        float mr = dot(mo, mo), full = smoothstep(1.0, 0.95, length(mp)) * step(0, dot(d, FwMoon));
        c = lerp(c, float3(0.92, 0.90, 0.82) * (0.98 - 0.42 * smoothstep(0.42, 0.68, FwFbm(mp * 1.5 + 4)) - 0.10 * FsNoise(mp * 7)) * (1 - 0.25 * dot(mp, mp)), full);
        c += float3(0.40, 0.46, 0.58) * (exp(-mr * 90) * 0.20 + exp(-mr * 9) * 0.055);
        float2 q = d.xz / (d.y + 0.28);
        float n = FwFbm(q * 0.95 + _FrTime.x * float2(0.010, 0.004)), edge = lerp(0.12, 0.80, _FwOpen) + 0.14 * d.y * _FwOpen;
        float cloud = smoothstep(edge, edge + 0.24, n), thin = smoothstep(edge - 0.10, edge + 0.05, n) - cloud;
        c = lerp(c, float3(0.040, 0.049, 0.074) * (0.45 + 1.0 * n) + float3(0.10, 0.115, 0.14) * exp(-mr * 14) * n, cloud * lerp(0.96, 0.80, exp(-mr * 60))) + float3(0.045, 0.055, 0.085) * thin * 0.7;
        c += float3(0.42, 0.5, 0.72) * _FrTime.z * 0.35 * cloud;
        c = lerp(float3(0.052, 0.064, 0.100), c, smoothstep(-0.02, 0.20, d.y));
        // Chuva e lua ao mesmo tempo: um arco claro do lado contrário dela.
        if (_FwBow > 0.004) {
            float away = acos(clamp(dot(d, -FwMoon), -1, 1)) - 0.725;
            float3 band = float3(away - 0.020, away, away + 0.020) / 0.016;
            c += (exp(-band * band) * float3(0.105, 0.095, 0.125) + 0.012 * smoothstep(0.02, -0.25, away)) * _FwBow * smoothstep(0, 0.16, d.y);
        }
        // Os picos que furam as nuvens, do lado da lua.
        float turn = atan2(d.x, -d.z), in_ = smoothstep(1.75, 0.9, abs(turn - 0.15));
        if (in_ > 0) for (int k = 0; k < 2; k++) {
            float x = turn * (k == 0 ? 3.1 : 2.1) + k * 13, ridge = 1 - abs(FsNoise(float2(x, 3 + k)) * 2 - 1), fine = FwFbm(float2(x * 5, 9 + k));
            float high = (0.015 + (k == 0 ? 0.105 : 0.075) * ridge * ridge + 0.030 * fine) * in_, side = FsNoise(float2(x * 3 + d.y * 34, 5)) ;
            float3 rock = lerp(float3(0.016, 0.021, 0.036), float3(0.12, 0.135, 0.18) * (0.35 + 0.65 * _FwOpen), smoothstep(0.35, 0.8, side) * smoothstep(0.02, 0.09, d.y));
            c = lerp(c, lerp(float3(0.052, 0.064, 0.100), rock, smoothstep(0, 0.075, d.y) * (k == 0 ? 0.62 : 0.9)), smoothstep(0.0022, -0.0022, d.y - high));
        }
    } else {
        float2 q = d.xz / (-d.y + 0.05) * 1.4;
        float n = FwFbm(q * 0.55 + _FrTime.x * 0.006), m = FwFbm(q * 0.55 + float2(0.16, 0.1) + _FrTime.x * 0.006);
        c = lerp(float3(0.024, 0.030, 0.052), float3(0.105, 0.122, 0.172), saturate(0.45 + (n - m) * 3 + (n - 0.5) * 0.7));
        c = lerp(float3(0.052, 0.064, 0.100), c, smoothstep(0, 0.16, -d.y)) + float3(0.42, 0.5, 0.72) * _FrTime.z * 0.12;
    }
    return c;
}

// O mar de nuvens de perto: os mesmos tons do céu de baixo, com volume, e um caminho claro do lado da lua.
float3 FwCloudSea(float3 p, float3 v, float away) {
    float2 q = p.xz * 0.075, wind = _FrTime.x * float2(0.016, 0.007);
    float2 to = -normalize(FwMoon.xz) * 0.20;
    float n = FwFbm(q + wind), m = FwFbm(q + wind + to), k = FwFbm(q * 3.1 + wind * 1.6), l = FwFbm(q * 3.1 + wind * 1.6 + to);
    float lit = saturate(0.42 + (n - m) * 2.6 + (k - l) * 0.9 + (n - 0.5) * 0.8), path = pow(saturate(dot(normalize(p.xz), normalize(FwMoon.xz))), 10) * _FwOpen;
    float3 c = lerp(float3(0.026, 0.033, 0.057), float3(0.118, 0.138, 0.192) * (0.72 + 0.45 * _FwOpen), lit) + float3(0.10, 0.11, 0.13) * path * lit * lit;
    c += float3(0.42, 0.5, 0.72) * _FrTime.z * 0.20 * n;
    return lerp(float3(0.052, 0.064, 0.100), c, exp(-away * 0.011));
}
