// Junta as molduras, textos e selos à foto, com o corpo por cima dos que ficam atrás dele.
// Só para Blit: num objeto da cena todos os passos seriam desenhados, um por cima do outro. Lá vale o ForgeThumb.
Shader "Hidden/GodArtz/Forge/ThumbLay" {
    Properties { _MainTex ("Imagem", 2D) = "black" {} _Photo ("Foto", 2D) = "black" {} _Mask ("Corpo", 2D) = "black" {} _Tile ("Pedaço", Vector) = (1, 1, 0, 0) }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _Photo, _Mask;
    float4 _MainTex_ST, _Tile, _Mask_TexelSize;
    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.texcoord, _MainTex); return o; }
    ENDCG
    SubShader {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off
        // 0: por cima de tudo.
        Pass {
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(v2f i) : SV_Target { return tex2D(_MainTex, i.uv); }
            ENDCG
        }
        // 1: um dos pedaços da folha, sozinho.
        Pass {
            ZTest Always
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target { return tex2D(_MainTex, i.uv * _Tile.xy + _Tile.zw); }
            ENDCG
        }
        // 2: por cima de tudo, menos do corpo. Para a tela do estúdio, onde a foto está em outra imagem.
        Pass {
            ZTest Always Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target { return tex2D(_MainTex, i.uv) * (1 - tex2D(_Mask, i.uv).r); }
            ENDCG
        }
        // 3: o mesmo, com a foto na mão. Na beira do corpo a foto já tem o fundo misturado: ali vale a cor do corpo logo ao lado,
        // para não sobrar um fio do fundo antigo entre ele e a peça.
        Pass {
            ZTest Always
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float4 photo = tex2D(_Photo, i.uv), piece = tex2D(_MainTex, i.uv);
                float body = tex2D(_Mask, i.uv).r;
                float3 under = piece.rgb + photo.rgb * (1 - piece.a);
                if (body < 0.004 || piece.a < 0.004) return float4(under, 1);
                float3 mine = photo.rgb;
                if (body < 0.98) {
                    float best = body;
                    for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) {
                        float2 at = i.uv + float2(x, y) * _Mask_TexelSize.xy;
                        float there = tex2Dlod(_Mask, float4(at, 0, 0)).r - (abs(x) + abs(y)) * 0.002;
                        if (there > best) { best = there; mine = tex2Dlod(_Photo, float4(at, 0, 0)).rgb; }
                    }
                }
                // Só onde a peça cobre: numa transparente o fundo de antes continua a aparecer na beira.
                float3 over = lerp(photo.rgb, mine, piece.a);
                return float4(lerp(under, over, body), 1);
            }
            ENDCG
        }
        // 4: só o corpo, recortado, para um quadro pequeno montado em camadas.
        Pass {
            ZTest Always
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target { return float4(tex2D(_MainTex, i.uv).rgb, tex2D(_Mask, i.uv).r); }
            ENDCG
        }
    }
}
