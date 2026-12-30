// A física na tela: fitas de vidro com setas que correm da raiz à ponta. Nada aqui se parece com os ossos da pose, que são pele acesa e aros.
Shader "Hidden/GodArtz/Forge/Sway" {
    SubShader {
        Pass {
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            // uv: x atravessa a fita de -1 a 1, y corre por ela em larguras. kind.x: 0 fita, 1 fita tracejada, 2 losango, 3 traço cheio. kind.y: velocidade das setas
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 kind : TEXCOORD1; };
            float _ForgeSwayTime;
            v2f vert(float4 v : POSITION, float4 color : COLOR, float2 uv : TEXCOORD0, float2 kind : TEXCOORD1) {
                v2f o;
                o.pos = mul(UNITY_MATRIX_VP, float4(v.xyz, 1));
                o.color = color;
                o.uv = uv;
                o.kind = kind;
                return o;
            }
            float Step(float edge, float x) { return saturate((x - edge) / max(fwidth(x), 1e-4) + 0.5); }
            half4 frag(v2f i) : SV_Target {
                float3 c = i.color.rgb;
                float a;
                if (i.kind.x > 2.5) a = 1 - Step(0.8, abs(i.uv.x));
                else if (i.kind.x > 1.5) {
                    float d = abs(i.uv.x) + abs(i.uv.y);
                    float inner = 1 - Step(0.5, d);
                    a = (1 - Step(0.95, d)) * lerp(0.95, 0.8, inner);
                    c = lerp(lerp(c, c * 0.12, Step(0.8, d)), 0.04, inner * 0.8);
                } else {
                    float r = abs(i.uv.x);
                    float inside = 1 - Step(0.97, r);
                    float rim = Step(0.6, r) * inside;
                    // Um fio escuro por fora: sem ele a fita some em cabelo e roupa claros
                    float shade = Step(0.8, r) * inside;
                    a = 0.3 * inside + rim * 0.7;
                    c = lerp(c * lerp(0.35, 1, rim), c * 0.12, shade);
                    if (i.kind.x > 0.5) {
                        // Não deixa puxar: a fita fica picotada e sem setas
                        a *= lerp(0.25, 1, Step(0.45, abs(frac(i.uv.y * 0.5) - 0.5) * 2));
                    } else if (i.kind.y > 0.001) {
                        float way = frac((i.uv.y - r * 0.8) * 0.36 - _ForgeSwayTime * i.kind.y);
                        float arrow = Step(0.34, 0.5 - abs(way - 0.5) + 0.0) * (1 - Step(0.62, r));
                        a = max(a, arrow * 0.95);
                        c = lerp(c, lerp(i.color.rgb, 1, 0.45), arrow);
                    }
                }
                clip(a - 0.004);
                return half4(c, a * i.color.a);
            }
            ENDCG
        }
    }
}
