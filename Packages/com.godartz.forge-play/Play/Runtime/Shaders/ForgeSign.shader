// Letras das placas do mapa. A letra comum do Unity aparece através das paredes e pelas costas; esta não.
Shader "Hidden/GodArtz/Forge/Sign" {
    Properties { _MainTex ("Letras", 2D) = "white" {} }
    SubShader {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; UNITY_FOG_COORDS(1) };
            v2f vert(appdata_full v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                // A cor da letra chega como se vê na tela, e a conta é em luz de verdade.
                o.color = fixed4(GammaToLinearSpace(v.color.rgb), v.color.a);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target {
                fixed4 c = fixed4(i.color.rgb, i.color.a * tex2D(_MainTex, i.uv).a);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
