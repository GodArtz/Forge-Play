// Chuva do estúdio: uma malha só, que cai por conta da placa de vídeo. As gotas não atravessam o guarda-chuva.
Shader "Hidden/GodArtz/Forge/Rain" {
    Properties { _Color ("Cor", Color) = (0.8, 0.9, 1, 1) _Amount ("Quanto", Range(0, 1)) = 1 _Tall ("Altura", Float) = 3 }
    SubShader {
        Tags { "Queue" = "Transparent+30" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcColor, Zero One
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "ForgeStudio.cginc"
            float4 _Color, _FsDry0, _FsDry1; // xyz: alto do guarda-chuva, w: raio
            float _Amount, _Tall;
            // uv: canto; more: 0 gota ou 1 respingo, velocidade, tamanho, ordem
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 more : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 kind : TEXCOORD1; };
            float Dry(float3 at, float4 top) { return step(at.y, top.y) * smoothstep(top.w, top.w * 0.93, length(at.xz - top.xz)); }
            v2f vert(appdata i) {
                v2f o;
                float unit_ = length(unity_ObjectToWorld._m01_m11_m21), k = step(i.more.w, _Amount);
                float3 p = i.vertex.xyz, at;
                if (i.more.x < 0.5) {
                    p.y = frac(p.y - _Time.y * i.more.y / _Tall) * _Tall;
                    p.x += p.y * 0.07;
                    at = mul(unity_ObjectToWorld, float4(p, 1)).xyz;
                    float3 to = _WorldSpaceCameraPos - at, way = normalize(float3(0.07, 1, 0)), side = normalize(cross(way, to));
                    float far = length(to);
                    k *= saturate((far / unit_ - 0.7) * 1.4) * (1 - Dry(at, _FsDry0)) * (1 - Dry(at, _FsDry1)) * smoothstep(0, 0.12, p.y);
                    // Ao longe a gota fica com pelo menos um ponto da tela.
                    float wide = max(0.0022 * unit_, far * 0.0009);
                    k *= 0.35 + 0.65 * i.more.z;
                    at += way * i.uv.y * 0.16 * (0.6 + i.more.z) * unit_ + side * (i.uv.x - 0.5) * wide * 2;
                } else {
                    float life = _Time.y * i.more.y + i.more.z * 7, turn = floor(life);
                    life -= turn;
                    p.xz += (float2(FsHash(p.xz + turn), FsHash(p.zx + turn * 1.7)) - 0.5) * 0.8;
                    p.y = 0.008;
                    at = mul(unity_ObjectToWorld, float4(p, 1)).xyz;
                    k *= (1 - life) * 0.55 * (1 - Dry(at, _FsDry0)) * (1 - Dry(at, _FsDry1));
                    at.xz += (i.uv - 0.5) * (0.02 + 0.11 * life) * (0.6 + i.more.z) * unit_;
                }
                o.pos = k < 0.004 ? float4(2, 2, 2, 1) : mul(UNITY_MATRIX_VP, float4(at, 1));
                o.uv = i.uv;
                o.kind = float2(i.more.x, k);
                return o;
            }
            half4 frag(v2f i) : SV_Target {
                float a;
                if (i.kind.x < 0.5) a = (1 - abs(i.uv.x * 2 - 1)) * smoothstep(0, 0.35, i.uv.y) * smoothstep(1, 0.8, i.uv.y);
                else { float r = length(i.uv * 2 - 1); a = smoothstep(0.62, 0.8, r) * smoothstep(1, 0.86, r); }
                return half4(saturate(FsPainted(_Color.rgb) * a * i.kind.y), 0);
            }
            ENDCG
        }
    }
}
