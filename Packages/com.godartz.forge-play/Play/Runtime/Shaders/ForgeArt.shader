// O desenho de um fundo simples numa imagem pequena, para os botões.
Shader "Hidden/GodArtz/Forge/Art" {
    Properties { _MainTex ("Nada", 2D) = "black" {} _High ("Altura em pontos", Float) = 96 }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "ForgeStudio.cginc"
            float _High;
            half4 frag(v2f_img i) : SV_Target { return half4(FsArt((i.uv * 2 - 1) * float2(4.0 / 3, 1), 2 / _High), 1); }
            ENDCG
        }
    }
}
