// Fundo do estúdio em volta de tudo.
Shader "Hidden/GodArtz/Forge/StudioSky" {
    SubShader {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "ForgeStudio.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o; }
            half4 frag(v2f i) : SV_Target {
                half3 c = StudioBack(normalize(i.dir));
                // Um grão invisível tira as faixas do degradê
                return half4(max(0, c + (FsHash(i.pos.xy) - 0.5) / 200 * sqrt(c + 0.001)), 1);
            }
            ENDCG
        }
    }
}
