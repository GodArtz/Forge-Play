// Céus próprios em panorama, feitos por conta. Passada 1: abre um panorama ou um cubo num panorama pequeno, para medir a luz dele.
Shader "Hidden/GodArtz/Forge/SkyMaker" {
    Properties { _MainTex ("Panorama", 2D) = "black" {} _Cube ("Cubo", Cube) = "black" {} }
    CGINCLUDE
    #pragma target 3.0
    #include "UnityCG.cginc"
    float3 Toward(float2 uv) {
        float a = (uv.x - 0.5) * 6.2831853, h = (uv.y - 0.5) * 3.14159265;
        return float3(sin(a) * cos(h), sin(h), cos(a) * cos(h));
    }
    ENDCG
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 _Top, _Horizon, _Ground, _Cloud, _Shade, _SunColor;
            float4 _Sun;   // para onde está; w: raio do disco, em radianos
            float4 _Air;   // x: nuvens, y: estrelas, z: clarão em volta do sol, w: semente
            float4 _BoxAt[6], _BoxColor[6]; // caixas de luz: volta, altura, meia largura e meia altura, em radianos

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float hash3(float3 p) { p = frac(p * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yzx + 33.33); return frac((p.x + p.y) * p.z); }
            float noise(float2 p) {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }
            float fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 6; k++) { s += a * noise(p); p = p * 2.03 + 17.1; a *= 0.5; } return s; }

            float4 frag(v2f_img i) : SV_Target {
                float3 d = Toward(i.uv);
                float up = saturate(d.y), near_ = saturate(dot(d, _Sun.xyz));
                float3 c = lerp(_Horizon.rgb, _Top.rgb, pow(up, 0.5));
                c += _SunColor.rgb * (pow(near_, 6) * 0.05 + pow(near_, 60) * 0.12) * _Air.z;
                float3 g = d * 120, cell = floor(g);
                float h = hash3(cell);
                c += step(0.994, h) * smoothstep(0.5, 0.1, length(frac(g) - 0.5)) * _Air.y * smoothstep(0, 0.2, d.y) * (0.4 + 2 * frac(h * 977));
                float angle = acos(clamp(dot(d, _Sun.xyz), -1, 1));
                float disc = smoothstep(_Sun.w * 1.15, _Sun.w * 0.85, angle);
                float2 uv = d.xz / (d.y + 0.16) * 1.25 + _Air.w;
                float n = fbm(uv), thick = smoothstep(1 - _Air.x * 1.05, 1.45 - _Air.x * 0.85, n + 0.25) * smoothstep(0, 0.1, d.y) * step(0.01, _Air.x);
                // O lado da nuvem que olha para o sol é mais claro
                float lit = saturate(0.55 + (n - fbm(uv + normalize(_Sun.xz + 1e-4) * 0.16)) * 3.2);
                float3 cloud = lerp(_Shade.rgb, _Cloud.rgb, lit) + _SunColor.rgb * pow(near_, 14) * 0.05 * _Air.z;
                c = lerp(c + disc * _SunColor.rgb, cloud, thick);
                c = lerp(c, _Ground.rgb, smoothstep(0.01, -0.05, d.y));
                for (int k = 0; k < 6; k++) {
                    float2 at = float2(atan2(d.x, d.z), asin(clamp(d.y, -1, 1))) - _BoxAt[k].xy;
                    at.x = (frac(at.x / 6.2831853 + 0.5) - 0.5) * 6.2831853 * cos(_BoxAt[k].y);
                    float2 e = abs(at) - _BoxAt[k].zw;
                    c += _BoxColor[k].rgb * smoothstep(0.03, -0.03, max(e.x, e.y));
                }
                return float4(max(c, 0), 1);
            }
            ENDCG
        }
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            sampler2D _MainTex;
            samplerCUBE _Cube;
            float4 _Read; // x: 1 = cubo, y: nível
            float4 frag(v2f_img i) : SV_Target {
                float4 c = 0;
                // Dezesseis pontos por casa: um sol pequeno não pode escapar da medida
                for (int x = 0; x < 4; x++) for (int y = 0; y < 4; y++) {
                    float2 uv = i.uv + (float2(x, y) - 1.5) / 4 * float2(1.0 / 64, 1.0 / 32);
                    c += _Read.x > 0.5 ? texCUBElod(_Cube, float4(Toward(uv), _Read.y)) : tex2Dlod(_MainTex, float4(uv, 0, _Read.y));
                }
                return float4(min(c.rgb / 16, 5000), 1);
            }
            ENDCG
        }
    }
}
