// O vidro dos espelhos: a imagem refletida, com opacidade e, se pedido, só o avatar recortado.
Shader "Hidden/GodArtz/Forge/Mirror" {
    Properties { _MainTex ("Reflexo", 2D) = "black" {} _Opacity ("Opacidade", Range(0, 1)) = 1 _Solid ("Sem recorte", Float) = 1 _Z ("Profundidade", Float) = 1 }
    SubShader {
        Tags { "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ZWrite [_Z]
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Opacity, _Solid;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_base v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                return o;
            }

            float4 frag(v2f i) : SV_Target {
                float4 c = tex2D(_MainTex, i.uv);
                return float4(c.rgb, (_Solid > 0.5 ? 1 : c.a) * _Opacity);
            }
            ENDCG
        }
    }
}
