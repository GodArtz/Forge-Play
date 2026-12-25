// O painel de atalho: aparece por cima do que está perto, abre do meio para as pontas e tem os cantos redondos.
Shader "Hidden/GodArtz/Forge/Quick" {
    Properties { _MainTex ("Página", 2D) = "black" {} _Power ("Brilho", Range(0, 1)) = 1 _Open ("Aberto", Range(0, 1)) = 1 _Tall ("Altura pela largura", Float) = 1 }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float _Power, _Open, _Tall;
    // Quanto falta para a beirada, em larguras do painel. Negativo: fora dele.
    float Inside(float2 uv) {
        float2 p = abs(uv - 0.5) * float2(1, _Tall), half_ = float2(0.5, 0.5 * _Tall * _Open);
        float r = min(0.024, half_.y);
        float2 q = p - half_ + r;
        return r - length(max(q, 0)) - min(max(q.x, q.y), 0);
    }
    ENDCG
    SubShader {
        // Depois dos opacos e antes dos vidros. Fora da imagem de distância: assim ele não faz sombra na parede.
        Tags { "Queue" = "AlphaTest+40" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }
        Cull Back
        Pass {
            ZTest Always
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base i) {
                v2f o;
                o.pos = UnityObjectToClipPos(i.vertex);
                o.uv = i.texcoord;
                return o;
            }
            half4 frag(v2f i) : SV_Target {
                float d = Inside(i.uv);
                clip(d);
                float3 c = tex2D(_MainTex, i.uv).rgb;
                // Um fio vermelho nas bordas, mais vivo enquanto abre.
                float rim = smoothstep(0.0045, 0.0015, d);
                c = lerp(c, float3(0.80, 0.045, 0.035), rim * lerp(1, 0.55, _Open));
                // A marca que a lente do quarto procura.
                return half4(c * _Power, 8);
            }
            ENDCG
        }
    }
}
