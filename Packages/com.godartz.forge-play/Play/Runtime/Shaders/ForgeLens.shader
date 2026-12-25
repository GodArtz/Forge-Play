// Lente do modo Andar: exposição, contraste, saturação, brilho das luzes e distorção de calor ao longe.
Shader "Hidden/GodArtz/Forge/Lens" {
    Properties {
        _MainTex ("Imagem", 2D) = "black" {} _Glow ("Brilho", 2D) = "black" {}
        // Importar um arquivo no Play refaz o material: o que não estiver declarado aqui se perde e vira zero.
        _Exposure ("Exposure", Float) = 1
        _Contrast ("Contrast", Float) = 1
        _Saturation ("Saturation", Float) = 1
        _Fade ("Fade", Float) = 1
        _Bloom ("Bloom", Float) = 0
        _Heat ("Heat", Float) = 0
        _Vignette ("Vignette", Float) = 0
        _Bars ("Bars", Float) = 0
        _Warm ("Warm", Float) = 0
        _Grain ("Grain", Float) = 0
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #pragma target 3.0
    sampler2D _MainTex, _Glow;
    float4 _MainTex_TexelSize;
    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
    float _Exposure, _Contrast, _Saturation, _Bloom, _Heat, _Vignette, _Bars, _Fade, _Warm, _Grain;
    half3 Tap(float2 uv, float2 o) { return tex2D(_MainTex, uv + o * _MainTex_TexelSize.xy).rgb; }
    ENDCG

    SubShader {
        Cull Off ZWrite Off ZTest Always

        Pass { // 0: só o que brilha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img i) : SV_Target {
                half3 c = (Tap(i.uv, float2(-1, -1)) + Tap(i.uv, float2(1, -1)) + Tap(i.uv, float2(-1, 1)) + Tap(i.uv, float2(1, 1))) * 0.25;
                half top = max(c.r, max(c.g, c.b));
                return half4(min(c, 8) * smoothstep(0.75, 1.15, top), 1);
            }
            ENDCG
        }

        Pass { // 1: reduz
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img i) : SV_Target {
                return half4((Tap(i.uv, float2(-1, -1)) + Tap(i.uv, float2(1, -1)) + Tap(i.uv, float2(-1, 1)) + Tap(i.uv, float2(1, 1))) * 0.25, 1);
            }
            ENDCG
        }

        Pass { // 2: amplia somando
            Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img i) : SV_Target {
                half3 c = Tap(i.uv, 0) * 4;
                c += (Tap(i.uv, float2(1, 0)) + Tap(i.uv, float2(-1, 0)) + Tap(i.uv, float2(0, 1)) + Tap(i.uv, float2(0, -1))) * 2;
                c += Tap(i.uv, float2(1, 1)) + Tap(i.uv, float2(-1, 1)) + Tap(i.uv, float2(1, -1)) + Tap(i.uv, float2(-1, -1));
                return half4(c / 16, 1);
            }
            ENDCG
        }

        Pass { // 3: junta tudo
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img i) : SV_Target {
                float2 uv = i.uv;
                if (_Heat > 0) {
                    float2 duv = uv;
                    #if UNITY_UV_STARTS_AT_TOP
                    if (_MainTex_TexelSize.y < 0) duv.y = 1 - duv.y;
                    #endif
                    // Só o que está longe treme: o avatar e as mãos ficam firmes.
                    float far = smoothstep(7, 18, LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, duv)));
                    float2 w = float2(sin(uv.y * 95 + _Time.y * 5.3) + sin(uv.y * 41 - _Time.y * 3.1), sin(uv.x * 60 + uv.y * 80 + _Time.y * 4.2));
                    uv += w * _Heat * far * float2(0.0011, 0.0008);
                }
                half4 c = tex2D(_MainTex, uv);
                #if UNITY_UV_STARTS_AT_TOP
                float2 guv = uv;
                #endif
                c.rgb += tex2D(_Glow, uv).rgb * _Bloom;
                c.rgb *= _Exposure;
                // Contraste em volta do cinza médio, no espaço em que o olho percebe os tons por igual
                half3 s = LinearToGammaSpace(max(c.rgb, 0));
                s = (s - 0.5) * _Contrast + 0.5;
                s = lerp(dot(s, half3(0.2126, 0.7152, 0.0722)).xxx, s, _Saturation);
                s *= float3(1 + 0.10 * _Warm, 1 + 0.01 * _Warm, 1 - 0.18 * _Warm);
                if (_Grain > 0) {
                    // Mais nos tons do meio, como no filme.
                    float2 q = floor(i.uv * float2(_MainTex_TexelSize.z / abs(_MainTex_TexelSize.w), 1) * 620) + frac(floor(_Time.y * 18) * 0.618) * 317;
                    float3 r = frac(float3(q.xyx) * 0.1031);
                    r += dot(r, r.yzx + 33.33);
                    float l = dot(s, half3(0.2126, 0.7152, 0.0722));
                    s += (frac((r.x + r.y) * r.z) - 0.5) * 0.16 * _Grain * (0.35 + 0.65 * saturate(1 - abs(l - 0.4) * 1.6));
                }
                // Imagem escurecida: meio nível de ruído, para o degradê não virar degraus.
                if (_Exposure < 0.9) s += (frac(sin(dot(i.uv * _MainTex_TexelSize.zw, float2(12.9898, 78.233)) + _Time.y) * 43758.5453) - 0.5) / 255;
                // Cantos escuros e barras de cinema
                float2 o = (i.uv - 0.5) * 2;
                s *= 1 - _Vignette * smoothstep(0.35, 1.75, dot(o, o));
                s *= step(_Bars, 0.5 - abs(i.uv.y - 0.5)) * _Fade;
                return half4(GammaToLinearSpace(max(s, 0)), c.a);
            }
            ENDCG
        }
    }
}
