// O que a lente do quarto faz antes do brilho: sombra nos cantos, névoa e desfoque de longe. E a cópia da vista para os vidros.
Shader "Hidden/GodArtz/Forge/Mood" {
    Properties { _MainTex ("Imagem", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    #pragma target 3.0
    sampler2D _MainTex, _Corners, _Far, _Low;
    float4 _MainTex_TexelSize, _Tan, _Mist, _Mood; // _Tan: meia tela a 1 metro. _Mood: cantos, desfoque, onde ele começa e onde é todo
    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
    float2 Deep(float2 uv) {
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
        #endif
        return uv;
    }
    float Away(float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(Deep(uv), 0, 0))); }
    // A distância na metade do tamanho, já em metros: muito mais barata de ler muitas vezes.
    float Low(float2 uv) { return tex2Dlod(_Low, float4(uv, 0, 0)).r; }
    float3 Spot(float2 uv) { float d = Low(uv); return float3((uv * 2 - 1) * _Tan.xy * d, d); }
    float Grain(float2 p) { return frac(52.9829189 * frac(dot(floor(p), float2(0.06711056, 0.00583715)))); }
    ENDCG

    SubShader {
        Cull Off ZWrite Off ZTest Always

        Pass { // 0: quanto cada ponto está encoberto pelo que tem em volta
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #define TAPS 10
            float4 frag(v2f_img i) : SV_Target {
                float3 p = Spot(i.uv);
                if (p.z > 24) return 1;
                float2 t = _MainTex_TexelSize.xy * float2(1, sign(_MainTex_TexelSize.y)) * 2;
                // Dos dois vizinhos, o que está na mesma superfície.
                float3 a = Spot(i.uv + float2(t.x, 0)) - p, b = p - Spot(i.uv - float2(t.x, 0)), c = Spot(i.uv + float2(0, t.y)) - p, d = p - Spot(i.uv - float2(0, t.y));
                float3 n = normalize(cross(abs(a.z) < abs(b.z) ? a : b, abs(c.z) < abs(d.z) ? c : d));
                n *= dot(n, p) > 0 ? -1 : 1;
                const float r = 0.42;
                float2 reach = min(r / p.z * 0.5 / _Tan.xy, 0.16 * float2(_Tan.y / _Tan.x, 1));
                float turn = Grain(i.uv * _ScreenParams.xy) * 6.28318, sum = 0;
                for (int k = 0; k < TAPS; k++) {
                    float far = (k + 0.5) / TAPS, s, o;
                    sincos(k * 2.39996 + turn, s, o);
                    float3 v = Spot(i.uv + float2(o, s) * far * reach) - p;
                    float vv = dot(v, v), f = max(r * r - vv, 0);
                    sum += f * f * f * max((dot(v, n) - 0.012 - 0.004 * p.z) / (0.0004 + vv), 0);
                }
                return saturate(1 - sum * 3.2 * r / (r * r * r * r * r * r * TAPS) * smoothstep(24, 14, p.z));
            }
            ENDCG
        }

        Pass { // 1: alisa sem passar de uma superfície para outra
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float mine = Low(i.uv), sum = 0, n = 0.0001;
                for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) {
                    float2 uv = i.uv + float2(x, y) * 1.5 * abs(_MainTex_TexelSize.xy);
                    float w = saturate(1 - abs(Low(uv) - mine) / (0.03 + 0.03 * mine));
                    sum += tex2Dlod(_MainTex, float4(uv, 0, 0)).r * w;
                    n += w;
                }
                return sum / n;
            }
            ENDCG
        }

        Pass { // 2: só o que está longe, com o quanto dele em a
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float4 c = tex2D(_MainTex, i.uv);
                float w = smoothstep(_Mood.z, _Mood.w, Away(i.uv)) * step(c.a, 4);
                return float4(min(c.rgb, 6) * w, w);
            }
            ENDCG
        }

        Pass { // 3: espalha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float4 sum = tex2Dlod(_MainTex, float4(i.uv, 0, 0));
                for (int k = 1; k <= 18; k++) {
                    float r = sqrt(k / 18.0) * _Mood.y, s, o;
                    sincos(k * 2.39996, s, o);
                    sum += tex2Dlod(_MainTex, float4(i.uv + float2(o * _Tan.y / _Tan.x, s) * r, 0, 0));
                }
                return sum / 19;
            }
            ENDCG
        }

        Pass { // 4: junta
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float4 c = tex2D(_MainTex, i.uv);
                // O painel de atalho se marca na transparência: sombra, névoa e borrado são do que está atrás dele.
                if (c.a > 4) return float4(c.rgb, 1);
                float d = Away(i.uv);
                // O que brilha não escurece com o canto em que está.
                float dark = _Mood.x * (1 - smoothstep(0.55, 1.3, max(c.r, max(c.g, c.b)))), open = lerp(1, tex2D(_Corners, i.uv).r, dark);
                c.rgb *= open * lerp(float3(1.0, 0.93, 0.90), 1, open);
                if (_Mood.y > 0) {
                    float4 far = tex2D(_Far, i.uv);
                    c.rgb = lerp(c.rgb, far.rgb / max(far.a, 0.001), smoothstep(_Mood.z, _Mood.w, d) * step(0.002, far.a));
                }
                // A paisagem já tem a névoa dela: esta para de crescer dentro do quarto.
                c.rgb = lerp(c.rgb, _Mist.rgb, 1 - exp(-min(d, 14) * _Mist.w));
                return c;
            }
            ENDCG
        }

        Pass { // 5: a distância, menor
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target { return min(Away(i.uv), 900); }
            ENDCG
        }

        Pass { // 6: a vista, menor
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target {
                float2 t = abs(_MainTex_TexelSize.xy);
                return float4(min((tex2D(_MainTex, i.uv + t * float2(-0.5, -0.5)).rgb + tex2D(_MainTex, i.uv + t * float2(0.5, -0.5)).rgb + tex2D(_MainTex, i.uv + t * float2(-0.5, 0.5)).rgb + tex2D(_MainTex, i.uv + t * 0.5).rgb) * 0.25, 8), 1);
            }
            ENDCG
        }
    }
}
