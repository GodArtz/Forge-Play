// Chão do estúdio: perto é piso, com sombra e um reflexo leve do fundo; longe vira o próprio fundo.
Shader "Hidden/GodArtz/Forge/StudioFloor" {
    Properties { _Lift ("Mais claro que o piso", Float) = 0 _Edge ("Some ao longe", Float) = 1 }
    CGINCLUDE
    #pragma target 3.0
    #include "UnityCG.cginc"
    #include "Lighting.cginc"
    #include "AutoLight.cginc"
    #include "ForgeStudio.cginc"
    float4 _FsFloor;   // cor; w: 1 = uniforme, sem luz nem sombra (tela verde)
    float4 _FsRange;   // onde começa e termina a passagem para o fundo; z: sombra; w: reflexo
    float4 _FsCenter;
    float _Lift, _Edge;
    struct v2f { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float3 n : TEXCOORD1; UNITY_SHADOW_COORDS(2) };
    v2f vert(appdata_full v) {
        v2f o;
        UNITY_INITIALIZE_OUTPUT(v2f, o);
        o.pos = UnityObjectToClipPos(v.vertex);
        o.at = mul(unity_ObjectToWorld, v.vertex).xyz;
        o.n = UnityObjectToWorldNormal(v.normal);
        UNITY_TRANSFER_SHADOW(o, v.texcoord1.xy);
        return o;
    }
    float Far(float3 at) { return max(_FsFloor.w, _Edge * smoothstep(_FsRange.x, _FsRange.y, length(at.xz - _FsCenter.xz))); }
    ENDCG
    SubShader {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            // O quadro espera o shader ficar pronto; sem isto o piso aparece ciano na primeira vez.
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            half4 frag(v2f i) : SV_Target {
                float3 d = normalize(i.at - _WorldSpaceCameraPos), n = normalize(i.n);
                UNITY_LIGHT_ATTENUATION(shade, i, i.at);
                half3 near_ = _FsFloor.rgb * (1 + _Lift) * lerp(1, shade, _FsRange.z);
                // Com o céu do laboratório o piso escurece junto com a noite
                if (_FsShape.z > 1.5) near_ *= saturate(max(_FsLabHorizon.r, max(_FsLabHorizon.g, _FsLabHorizon.b)) * 1.6 + 0.06);
                float3 r = reflect(d, n);
                r.y = abs(r.y);
                near_ = lerp(near_, StudioBack(normalize(r)), saturate(_FsRange.w * (0.12 + 0.88 * pow(1 - saturate(dot(n, -d)), 4))));
                half3 c = lerp(near_, StudioBack(d), Far(i.at));
                // No fundo de desenho o chão não existe, mas quem posa ainda pisa em algum lugar.
                if (_FsShape.z > 2.5) c *= lerp(1, shade, _FsArtAt.z * (1 - smoothstep(3, 8, length(i.at.xz - _FsCenter.xz))));
                return half4(max(0, c + (FsHash(i.pos.xy) - 0.5) / 200 * sqrt(c + 0.001)), 1);
            }
            ENDCG
        }
        Pass {
            Tags { "LightMode" = "ForwardAdd" }
            Blend OneMinusDstColor One // perto do branco a luz soma menos, e o piso claro não estoura
            ZWrite Off
            CGPROGRAM
            // O quadro espera o shader ficar pronto; sem isto o piso aparece ciano na primeira vez.
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            half4 frag(v2f i) : SV_Target {
                UNITY_LIGHT_ATTENUATION(shade, i, i.at);
                float3 l = normalize(UnityWorldSpaceLightDir(i.at));
                return half4(saturate((_FsFloor.rgb + 0.06) * _LightColor0.rgb * (shade * saturate(dot(normalize(i.n), l)) * (1 - Far(i.at)) * 0.4)), 0);
            }
            ENDCG
        }
    }
    Fallback "VertexLit"
}
