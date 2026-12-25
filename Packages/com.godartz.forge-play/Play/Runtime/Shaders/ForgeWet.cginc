// O que a chuva faz na água, seja lago, mar ou poça. Pede FsHash e FsNoise, de ForgeStudio.cginc, e _FrTime já declarado.

// Uma gota por casa, num lugar novo a cada vez: devolve a inclinação do anel que ela abriu.
float2 WetRing(float2 p, float size, float seed, float amount) {
    float2 id = floor(p / size);
    float h = FsHash(id + seed), beat = _FrTime.x * (0.55 + 0.5 * frac(h * 13)) / size + h * 9, turn = floor(beat), life = beat - turn;
    float a = FsHash(id + seed + turn * 0.37), b = frac(a * 91.7);
    float2 d = (frac(p / size) - 0.5 - (float2(a, b) - 0.5) * 0.35) * size;
    float far = length(d), r = life * size * 0.32, w = 0.012 + 0.022 * life;
    // Dois anéis: o de fora e o que vem logo atrás, mais fraco.
    float x = (far - r) / w, y = (far - r * 0.62) / w;
    return d / max(far, 0.001) * (x * exp(-x * x) + 0.5 * y * exp(-y * y) * step(0.25, life)) * (1 - life) * (1 - life) * step(frac(a * 37), amount);
}
float2 WetRings(float2 p) {
    float some = 0.12 + 0.88 * _FrTime.y;
    return WetRing(p, 0.38, 1, some) + WetRing(p + 3.1, 0.59, 2, some) + WetRing(p + 7.7, 0.83, 3, some) * 0.8;
}
