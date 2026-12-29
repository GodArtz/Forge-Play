// Contorno de quem posa: a silhueta, a distância de cada ponto até ela e as linhas por cima da foto.
Shader "Hidden/GodArtz/Forge/Edge" {
    Properties { _MainTex ("Imagem", 2D) = "black" {} }
    CGINCLUDE
    #pragma target 3.0
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    // Longe de tudo: ainda não se sabe de borda nenhuma perto.
    #define NOWHERE -100000.0
    ENDCG
    SubShader {
        Cull Off ZWrite Off ZTest Always
        // 0: a silhueta. Quem cobre o corpo, como a mesa, entra com zero.
        Pass {
            ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            sampler2D _FoMap;
            float4 _FoMap_ST;
            float _FoCut, _FoMark;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy * _FoMap_ST.xy + _FoMap_ST.zw; return o; }
            float4 frag(v2f i) : SV_Target {
                if (_FoCut > 0) clip(tex2D(_FoMap, i.uv).a - _FoCut);
                return _FoMark;
            }
            ENDCG
        }
        // 1: cada ponto da silhueta conhece o próprio lugar, em pontos da imagem.
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target { return tex2D(_MainTex, i.uv).r > 0.1 ? float4(floor(i.uv * _MainTex_TexelSize.zw) + 0.5, 0, 0) : float4(NOWHERE, NOWHERE, 0, 0); }
            ENDCG
        }
        // 2: pergunta aos vizinhos, cada vez mais perto, quem sabe de uma borda mais próxima.
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float _Step;
            float4 frag(v2f_img i) : SV_Target {
                float2 here = floor(i.uv * _MainTex_TexelSize.zw) + 0.5, best = NOWHERE;
                float least = 1e12;
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
                    float2 to = here + float2(x, y) * _Step;
                    if (any(to < 0) || any(to > _MainTex_TexelSize.zw)) continue;
                    float2 at = tex2Dlod(_MainTex, float4(to * _MainTex_TexelSize.xy, 0, 0)).xy;
                    float2 d = at - here;
                    float far = dot(d, d);
                    if (at.x > -1 && far < least) { least = far; best = at; }
                }
                return float4(best, 0, 0);
            }
            ENDCG
        }
        // 3: as linhas por cima da foto, sem cobrir ninguém.
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            sampler2D _Body, _Near;
            float4 _LineA, _LineB, _Wide; // x: a primeira, y: a segunda, z: 1 = brilho que some
            float2 _Size;
            float _Split, _Cinema;
            float4 frag(v2f_img i) : SV_Target {
                float4 c = tex2D(_MainTex, i.uv);
                float2 near_ = tex2D(_Near, i.uv).xy;
                if (near_.x < 0 || i.uv.x < _Split || abs(i.uv.y - 0.5) > 0.5 - _Cinema) return c;
                // Meio coberto na beira: a borda cai no meio do ponto, e não nos cantos dele.
                float far = length(i.uv * _Size - near_) + 0.5 - tex2D(_Body, near_ / _Size).r;
                float inner = saturate(_Wide.x - far + 0.5), all = saturate(_Wide.x + _Wide.y - far + 0.5);
                float3 paint = lerp(_LineB.rgb, _LineA.rgb, inner);
                if (_Wide.z > 0.5) {
                    float t = saturate(1 - max(far - _Wide.x, 0) / max(_Wide.y, 1));
                    all = t * t;
                }
                c.rgb = lerp(c.rgb, paint, all * (1 - tex2D(_Body, i.uv).r));
                return c;
            }
            ENDCG
        }
    }
}
