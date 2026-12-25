// Molduras, textos e selos por cima da foto. A imagem já vem com a cor multiplicada pela transparência.
Shader "Hidden/GodArtz/Forge/Thumb" {
    Properties { _MainTex ("Imagem", 2D) = "black" {} }
    SubShader {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_ST;
    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.texcoord, _MainTex); return o; }
    float4 frag(v2f i) : SV_Target { return tex2D(_MainTex, i.uv); }
                ENDCG
        }
    }
}
