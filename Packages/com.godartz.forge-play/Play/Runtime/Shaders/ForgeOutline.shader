// Contorno em volta do que está escolhido: a primeira passada pinta a silhueta, a segunda desenha só a borda por fora dela.
Shader "Hidden/GodArtz/Forge/Outline" {
    Properties { _MainTex ("Silhueta", 2D) = "black" {} _Color ("Cor", Color) = (0.9, 0.22, 0.21, 1) _Width ("Largura em pixels", Float) = 3 }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 vert(float4 v : POSITION) : SV_POSITION { return UnityObjectToClipPos(v); }
            float4 frag() : SV_Target { return 1; }
            ENDCG
        }
        Pass {
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _Color;
            float _Width;

            float4 frag(v2f_img i) : SV_Target {
                float line_ = 0, glow = 0;
                for (int k = 0; k < 16; k++) {
                    float a = k * 0.392699;
                    float2 d = float2(cos(a), sin(a)) * _MainTex_TexelSize.xy * _Width;
                    line_ = max(line_, tex2D(_MainTex, i.uv + d).r);
                    glow += tex2D(_MainTex, i.uv + d * 2.5).r + tex2D(_MainTex, i.uv + d * 4).r;
                }
                float inside = tex2D(_MainTex, i.uv).r;
                return float4(_Color.rgb, saturate(max(line_, glow / 32 * 0.7)) * (1 - inside));
            }
            ENDCG
        }
    }
}
