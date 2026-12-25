// O que se mexe na malha do quarto: a coberta, o gato, os planetas e os picos de fora. A imagem e a distância de cada ponto usam a mesma conta.
float4 _FaRoom;    // esquerda, direita, fundo e vidro
float4 _FaPorch;   // onde a varanda começa, a beirada dela e o teto
float4 _FrBody[2]; // quem está debaixo da coberta: x, começo em z, quanto, altura
float4 _FrTime;    // x: tempo, y: chuva, z: relâmpago, w: vento
float4 _FaRoof;    // o que tapa o céu aberto: de x a x, de z a z
float4x4 _FwParts[40]; // onde está cada peça dos bichos e das pessoas, no espaço do quarto
float _FwMoves;        // 1: é a malha deles
struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; float2 kind : TEXCOORD1; float4 lit : TEXCOORD2; };

float3 Moved(appdata i, inout float3 n) {
    float3 p = i.vertex.xyz;
    if (_FwMoves > 0.5) {
        float4x4 m = _FwParts[(int)(i.lit.x + 0.5)];
        n = mul((float3x3)m, n);
        p = mul(m, float4(p, 1)).xyz;
        return p;
    }
    if (abs(i.kind.x - 9) < 0.5) {
        // A coberta sobe por cima de quem está deitado.
        for (int k = 0; k < 2; k++) {
            float4 b = _FrBody[k];
            float x = (p.x - b.x) / 0.21, side = exp(-x * x) * smoothstep(0.3, 0.55, p.y), along = smoothstep(b.y, b.y - 0.45, p.z), up = b.z * b.w * side * along;
            p.y += up;
            n.x += up * 2 * x / 0.21 * step(0.4, n.y);
        }
    }
    return p;
}
