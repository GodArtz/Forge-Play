// O céu do mapa quando ele vem de uma imagem: panorama ou cubo.
Shader "Hidden/GodArtz/Forge/SkyImage" {
    Properties {
        _Map ("Panorama", 2D) = "black" {} _Cube ("Cubo", Cube) = "black" {}
        // Importar um arquivo no Play refaz o material: o que não estiver declarado aqui se perde e vira zero.
        _Set ("Set", Vector) = (0, 0, 0, 0)
        _Mist ("Mist", Vector) = (0, 0, 0, 0)
    }
    SubShader {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _Map;
            samplerCUBE _Cube;
            float4 _Set; // x: 1 = cubo, y: giro, z: força, w: névoa no horizonte
            float4 _Mist;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o; }
            half4 frag(v2f i) : SV_Target {
                float3 d = normalize(i.dir);
                float s, k;
                sincos(_Set.y, s, k);
                float3 r = float3(d.x * k - d.z * s, d.y, d.x * s + d.z * k);
                float3 c = _Set.x > 0.5 ? texCUBElod(_Cube, float4(r, 0)).rgb
                    : tex2Dlod(_Map, float4(atan2(r.x, r.z) * 0.1591549 + 0.5, asin(clamp(r.y, -1, 1)) * 0.3183099 + 0.5, 0, 0)).rgb;
                c = lerp(c * _Set.z, _Mist.rgb, saturate(_Set.w * (1.6 - saturate(d.y) * 1.2)));
                return half4(c, 1);
            }
            ENDCG
        }
    }
}
