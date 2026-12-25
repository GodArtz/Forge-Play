// O que acende no quarto. 0: luzinhas do cordão. 2: imagem com brilho em volta (o símbolo). 3: tela no teto.
Shader "Hidden/GodArtz/Forge/Ember" {
    Properties { _MainTex ("Imagem", 2D) = "black" {} _Kind ("Tipo", Float) = 0 _Color ("Cor", Color) = (1, 1, 1, 1) _Power ("Força", Float) = 1 _Idle ("Sem vídeo", Float) = 0 }
    SubShader {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcColor, Zero One
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "ForgeStudio.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST, _Color, _FrTime;
            float _Kind, _Power, _Idle, _FwMoves;
            float4x4 _FwParts[40]; // o mesmo lugar das peças que se mexem de ForgeRoom.cginc
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 more : TEXCOORD1; float4 lit : TEXCOORD2; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float beat : TEXCOORD1; };
            v2f vert(appdata i) {
                v2f o;
                o.color = i.color;
                o.uv = i.uv;
                o.beat = 1;
                if (_Kind < 0.5) {
                    // Cada luzinha vira para quem olha e pisca no seu tempo, bem devagar.
                    float3 at = UnityObjectToViewPos(_FwMoves > 0.5 ? mul(_FwParts[(int)(i.lit.x + 0.5)], float4(i.vertex.xyz, 1)).xyz : i.vertex.xyz);
                    at.xy += (i.uv - 0.5) * i.more.y;
                    o.pos = mul(UNITY_MATRIX_P, float4(at, 1));
                    o.beat = 0.72 + 0.28 * sin(_FrTime.x * (0.5 + frac(i.more.x * 7) * 0.7) + i.more.x * 50);
                } else o.pos = UnityObjectToClipPos(i.vertex);
                return o;
            }
            half4 frag(v2f i) : SV_Target {
                float t = _FrTime.x;
                half3 c;
                if (_Kind < 0.5) {
                    float r = length(i.uv * 2 - 1);
                    c = _Color.rgb * (smoothstep(0.17, 0.08, r) * 1.5 + pow(saturate(1 - r), 3) * 0.42) * i.beat;
                } else if (_Kind < 2.5) {
                    float2 uv = i.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                    float3 a = tex2D(_MainTex, uv).rgb;
                    float halo = tex2Dlod(_MainTex, float4(uv, 0, 4)).g * 0.45 + tex2Dlod(_MainTex, float4(uv, 0, 5.3)).g * 0.6;
                    float2 e = min(i.uv, 1 - i.uv);
                    c = (a.g * lerp(_Color.rgb, 1, 0.22) * 1.1 + _Color.rgb * halo * 0.8) * smoothstep(0, 0.12, min(e.x, e.y));
                } else {
                    c = tex2D(_MainTex, i.uv * _MainTex_ST.xy + _MainTex_ST.zw).rgb;
                    if (_Idle > 0.5) {
                        // Sem vídeo, um céu limpo que gira devagar.
                        float2 p = (i.uv - 0.5) * float2(1.78, 1), q;
                        float s, k;
                        sincos(t * 0.006, s, k);
                        p = float2(p.x * k - p.y * s, p.x * s + p.y * k);
                        c = lerp(float3(0.006, 0.010, 0.030), float3(0.030, 0.016, 0.045), i.uv.y);
                        float band = p.x * 0.6 + p.y * 0.8;
                        c += float3(0.075, 0.055, 0.10) * exp(-band * band * 16) * (FsNoise(p * 7) + FsNoise(p * 19));
                        for (int j = 0; j < 2; j++) {
                            q = p * (34 + j * 38);
                            float h = FsHash(floor(q) + j * 9), tw = 0.6 + 0.4 * sin(t * (0.4 + h) + h * 90);
                            c += 1.6 * step(0.8, h) * smoothstep(0.26, 0.02, length(frac(q) - 0.5)) * tw * frac(h * 41) * lerp(float3(1, 0.8, 0.6), float3(0.7, 0.85, 1), frac(h * 77));
                        }
                        float2 e = min(i.uv, 1 - i.uv);
                        c *= smoothstep(0, 0.16, min(e.x * 1.78, e.y));
                    }
                }
                return half4(saturate(c * _Power), 0);
            }
            ENDCG
        }
    }
}
