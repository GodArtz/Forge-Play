// Luz que se vê no ar: orbes desfocados e partículas (passada 0 em material próprio), feixes e cápsula.
Shader "Hidden/GodArtz/Forge/Glow" {
    Properties {
        _Color ("Cor", Color) = (1, 1, 1, 1)
        _Soft ("Borda macia", Range(0.02, 1)) = 0.3 _Ring ("Aro", Range(0, 1)) = 0
        _Beam ("Feixe: 0 disco, 1 bordas acesas, 2 miolo aceso", Float) = 0
        _Power ("Força", Float) = 1
    }
    SubShader {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        // Soma sem estourar: sobre um fundo claro o brilho continua macio
        Blend One OneMinusSrcColor, Zero One
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color;
            float _Soft, _Ring, _Beam, _Power;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 v : TEXCOORD2; float away : TEXCOORD3; };
            v2f vert(appdata i) {
                v2f o;
                o.pos = UnityObjectToClipPos(i.vertex);
                o.color = i.color;
                o.uv = i.uv;
                float3 at = mul(unity_ObjectToWorld, i.vertex).xyz;
                o.n = UnityObjectToWorldNormal(i.normal);
                o.v = _WorldSpaceCameraPos - at;
                o.away = -UnityObjectToViewPos(i.vertex).z;
                return o;
            }
            half4 frag(v2f i) : SV_Target {
                float k;
                half3 c = _Color.rgb;
                if (_Beam < 0.5) {
                    float r = length(i.uv * 2 - 1);
                    float disc = smoothstep(1, 1 - _Soft, r);
                    // O desfoque de uma lente de verdade tem a beirada mais clara que o meio
                    k = disc * lerp(1, 0.55 + 0.45 * smoothstep(0.55, 0.95, r), _Ring);
                    c *= i.color.rgb;
                    k *= i.color.a * saturate((i.away - 0.35) / 0.8);
                } else {
                    float face = abs(dot(normalize(i.n), normalize(i.v)));
                    float edge = _Beam < 1.5 ? pow(1 - face, 2.2) * smoothstep(0, 0.3, face) * 1.6 + 0.04 : pow(face, 1.8);
                    k = edge * (_Beam < 1.5 ? pow(1 - i.uv.y, 1.3) * 0.85 + 0.15 : pow(1 - i.uv.y, 1.6));
                }
                return half4(saturate(c * k * _Power), 0);
            }
            ENDCG
        }
    }
}
