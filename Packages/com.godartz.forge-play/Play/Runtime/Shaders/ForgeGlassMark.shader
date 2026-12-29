// Onde o vidro do letreiro está: a distância, o que é desenho ou borda, e se há vidro. O desfoque lê daqui, porque vidro não entra na profundidade da câmera.
Shader "Hidden/GodArtz/Forge/Glass Mark" {
    SubShader {
        Cull Back ZWrite On ZTest LEqual
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _FgMap;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 at : TEXCOORD1; float3 n : TEXCOORD2; fixed4 color : COLOR; };
            v2f vert(appdata_full v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.at = UnityObjectToViewPos(v.vertex);
                o.n = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(v.normal));
                o.color = v.color;
                return o;
            }
            float4 frag(v2f i) : SV_Target {
                float drawn = tex2D(_FgMap, i.uv).a * i.color.r;
                float edge = pow(1 - saturate(abs(dot(normalize(i.at), normalize(i.n)))), 2.5) + i.color.g * 0.45;
                return float4(-i.at.z, saturate(max(drawn, edge)), 1, 1);
            }
            ENDCG
        }
    }
}
