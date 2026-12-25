// Uma página do mapa com brilho regulável, para não ofuscar no escuro.
Shader "Hidden/GodArtz/Forge/Paper" {
    Properties { _MainTex ("Página", 2D) = "black" {} _Power ("Brilho", Range(0, 1)) = 1 }
    SubShader {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull Back
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Power;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base i) {
                v2f o;
                o.pos = UnityObjectToClipPos(i.vertex);
                o.uv = TRANSFORM_TEX(i.texcoord, _MainTex);
                return o;
            }
            half4 frag(v2f i) : SV_Target { return half4(tex2D(_MainTex, i.uv).rgb * _Power, 1); }
            ENDCG
        }
    }
}
