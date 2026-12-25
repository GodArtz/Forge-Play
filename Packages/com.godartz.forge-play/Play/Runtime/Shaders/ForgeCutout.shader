// Junta duas fotos da mesma cena, uma com fundo preto e outra com fundo branco, numa imagem com transparência de verdade.
// O que não muda entre as duas é sólido; o que muda deixa o fundo passar. Funciona com qualquer shader de avatar.
Shader "Hidden/GodArtz/Forge/Cutout" {
    Properties { _MainTex ("Fundo preto", 2D) = "black" {} _White ("Fundo branco", 2D) = "white" {} _Mirror ("Espelhar", Float) = 1 _Gain ("Claridade", Float) = 1 }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _White;
            float4 _MainTex_TexelSize;
            float _Mirror, _Gain;

            // rgb já multiplicado pela transparência
            float4 Read(float2 uv) {
                float3 b = tex2D(_MainTex, uv).rgb, w = tex2D(_White, uv).rgb;
                float3 d = w - b;
                return float4(b, saturate(1 - max(d.r, max(d.g, d.b))));
            }

            float4 frag(v2f_img i) : SV_Target {
                // No espelho, com os lados trocados.
                float2 uv = float2(_Mirror > 0.5 ? 1 - i.uv.x : i.uv.x, i.uv.y);
                float4 c = Read(uv);
                if (c.a > 0.02) return float4(saturate(c.rgb / c.a * _Gain), c.a);
                // Pixel vazio leva a cor do vizinho: sem isso o filtro da tela puxaria preto para a borda.
                float4 sum = 0;
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++) sum += Read(uv + float2(x, y) * _MainTex_TexelSize.xy);
                return float4(sum.a > 0.02 ? saturate(sum.rgb / sum.a * _Gain) : 0, 0);
            }
            ENDCG
        }
    }
}
