// Peças grandes dos cenários do estúdio: prédios, colunas, árvores e montanhas. Ao longe viram o próprio fundo.
Shader "Hidden/GodArtz/Forge/Scenery" {
    Properties {
        _Color ("Cor", Color) = (0.5, 0.5, 0.5, 1) _Light ("Luz", Color) = (1, 1, 1, 1) _Other ("Outra luz", Color) = (1, 1, 1, 1)
        _Kind ("0 liso, 1 janelas, 2 linhas, 3 folhas, 4 neve no alto, 5 cristal", Float) = 0 _Power ("Força da luz", Float) = 1 _Haze ("Some ao longe", Float) = 0.03
    }
    SubShader {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off
        Pass {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "ForgeStudio.cginc"
            float4 _Color, _Light, _Other, _FsCenter;
            float _Kind, _Power, _Haze;
            struct v2f { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float3 own : TEXCOORD3; };
            v2f vert(appdata_base v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.at = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.n = UnityObjectToWorldNormal(v.normal);
                o.uv = v.texcoord.xy;
                o.own = v.vertex.xyz;
                return o;
            }
            half4 frag(v2f i) : SV_Target {
                float3 d = normalize(i.at - _WorldSpaceCameraPos), n = normalize(i.n);
                half3 paint = _Color.rgb, shine = 0;
                if (_Kind > 3.5 && _Kind < 4.5) paint = lerp(_Color.rgb, _Light.rgb, smoothstep(0.42, 0.62, n.y + 0.25 * FsNoise(i.own.xz * 0.9) + saturate(i.own.y * 0.03)));
                if (_Kind > 2.5 && _Kind < 3.5) {
                    // Folhas: manchas claras e escuras, em dois tamanhos
                    float leaf = FsNoise(i.own.xy * 9 + i.own.z * 7) * 0.6 + FsNoise(i.own.zy * 23 + i.own.x * 19) * 0.4;
                    paint = lerp(_Color.rgb * 0.62, _Light.rgb, leaf);
                }
                half3 c = paint * (max(0, ShadeSH9(half4(n, 1))) + _LightColor0.rgb * saturate(dot(n, normalize(_WorldSpaceLightPos0.xyz)) * 0.6 + 0.25));
                if (_Kind > 0.5 && _Kind < 1.5) {
                    // Janelas: uma grade em cada parede, umas acesas e outras não
                    float2 grid = i.uv * float2(2.5, 2.0), cell = floor(grid), in_ = abs(frac(grid) - 0.5);
                    float pick = FsHash(cell + floor(i.uv.x * 0.02) * 17);
                    float wall = step(abs(n.y), 0.5), pane = smoothstep(0.36, 0.30, in_.x) * smoothstep(0.34, 0.27, in_.y);
                    half3 tone = pick > 0.86 ? _Light.rgb : pick > 0.74 ? _Other.rgb : half3(1, 0.72, 0.42);
                    shine = tone * wall * pane * step(0.56, pick) * (0.35 + 0.65 * frac(pick * 91)) * _Power * (1 + 1.5 * (frac(pick * 53) > 0.5 ? _FsBeat.y : _FsBeat.z));
                    // De longe as janelas pequenas virariam chuvisco
                    float blur = saturate(fwidth(grid.x) + fwidth(grid.y));
                    shine = lerp(shine, tone * wall * 0.10 * _Power, blur);
                } else if (_Kind > 1.5 && _Kind < 2.5) {
                    float2 w = fwidth(i.uv), l = abs(frac(i.uv + 0.5) - 0.5) / max(w, 1e-5);
                    shine = _Light.rgb * saturate(1.6 - min(l.x, l.y)) * _Power * smoothstep(0.75, 0.15, max(w.x, w.y)) * (1 + 1.1 * _FsBeat.x);
                }
                if (_Kind > 4.5) {
                    // Cristal: aceso na borda e mais forte perto da ponta
                    float rim = pow(1 - saturate(abs(dot(n, d))), 2);
                    shine = lerp(_Light.rgb, _Other.rgb, saturate(i.uv.y)) * (0.12 + 0.75 * rim + 0.35 * i.uv.y * i.uv.y) * _Power * (1 + 1.2 * _FsBeat.y);
                    c *= 0.6;
                }
                float far = 1 - exp(-pow(length(i.at - _FsCenter.xyz) * _Haze, 2));
                c = lerp(c + shine, StudioBack(d) + shine * 0.35, saturate(far));
                return half4(max(0, c), 1);
            }
            ENDCG
        }
    }
}
