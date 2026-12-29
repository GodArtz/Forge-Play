// Cada peça de uma cor só: o Modo foto lê aqui qual está debaixo do ponteiro.
Shader "Hidden/GodArtz/Forge/Pick" {
    Properties { _MainTex ("Textura da peça", 2D) = "white" {} _Mark ("Número da peça", Vector) = (0, 0, 0, 0) _Cut ("Corte da transparência", Float) = 0 }
    SubShader {
        Cull Off ZWrite On ZTest LEqual
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST, _Mark;
            float _Cut;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.texcoord, _MainTex); return o; }
            float4 frag(v2f i) : SV_Target {
                if (_Cut > 0) clip(tex2D(_MainTex, i.uv).a - _Cut);
                return _Mark;
            }
            ENDCG
        }
    }
}
