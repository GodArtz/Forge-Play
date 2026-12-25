// Explosão de luz atrás de quem posa: miolo branco, línguas de fogo que sobem e raios. Uma placa só.
Shader "Hidden/GodArtz/Forge/Burst" {
    Properties { _Color ("Cor", Color) = (1, 0.5, 0.15, 1) _Power ("Força", Float) = 1 }
    SubShader {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcColor, Zero One
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "ForgeStudio.cginc"
            float4 _Color;
            float _Power;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy * 2 - 1; return o; }
            float Fire(float2 p) { return FsNoise(p) * 0.5 + FsNoise(p * 2.1 + 3.7) * 0.28 + FsNoise(p * 4.3 + 9.1) * 0.15 + FsNoise(p * 8.7 + 1.3) * 0.07; }
            half4 frag(v2f i) : SV_Target {
                float2 p = i.uv * float2(1, 1.15);
                float r = length(p), a = atan2(p.y, p.x), t = _Time.y * 0.45;
                // O desenho corre para fora: a explosão parece continuar crescendo.
                float2 dir = p / max(r, 0.001);
                float puff = Fire(dir * 2.6 + float2(0, -t) + r * 3.2 - t * 1.4);
                float edge = 0.46 + 0.42 * (puff - 0.45);
                float body = smoothstep(edge + 0.2, edge - 0.14, r);
                float ray = pow(FsNoise(float2(a * 5.5, t * 0.6)) * 0.65 + FsNoise(float2(a * 15, 4 + t)) * 0.35, 2.2);
                float glow = exp(-r * 2.6) * 0.75 + ray * smoothstep(1, 0.25, r) * 0.65;
                float heat = body * (0.35 + 0.95 * Fire(p * 5 + float2(0, -t * 2)));
                half3 c = _Color.rgb * (heat * 1.25 + glow) + lerp(_Color.rgb, half3(1, 1, 1), 0.7) * (pow(saturate(1 - r * 2.1), 1.6) * 1.5 + pow(heat, 3) * 0.55);
                c *= smoothstep(1, 0.72, r) * _Power * (1 + 0.8 * _FsBeat.x);
                return half4(1 - exp(-c * 1.35), 0);
            }
            ENDCG
        }
    }
}
