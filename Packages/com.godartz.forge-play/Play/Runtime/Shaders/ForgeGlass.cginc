// O que está atrás de um vidro, levemente borrado. A imagem vem de RoomLens.cs, e só a câmera de quem anda a tem: nas outras, _FrGlass é zero.
sampler2D _FrBack;
float _FrGlass; // o tamanho da mancha, em partes da altura da tela
UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

float3 FgBehind(float4 grab, float4 screen, float mine, float size) {
    float2 g = grab.xy / grab.w, s = screen.xy / screen.w, flip = float2(1, (_ProjectionParams.x < 0) ? 1 : -1);
    float wide = _ScreenParams.y / _ScreenParams.x;
    float3 sum = tex2Dlod(_FrBack, float4(g, 0, 0)).rgb;
    float n = 1;
    for (int k = 1; k <= 14; k++) {
        float r = sqrt(k / 14.0), a = k * 2.39996;
        float2 o = float2(cos(a) * wide, sin(a)) * r * size;
        // Quem está deste lado do vidro não vaza para a vista.
        float w = step(mine, LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(s + o * flip, 0, 0))));
        sum += tex2Dlod(_FrBack, float4(g + o, 0, 0)).rgb * w;
        n += w;
    }
    return sum / n;
}
