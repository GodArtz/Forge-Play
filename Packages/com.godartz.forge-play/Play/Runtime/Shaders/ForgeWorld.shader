// O lado de fora da cúpula. 4: céu de estrelas. 6: vidro da cúpula. 9: mar de nuvens. 10: aves.
Shader "Hidden/GodArtz/Forge/World" {
    Properties { _Kind ("Tipo", Float) = 4 _Src ("Src", Float) = 1 _Dst ("Dst", Float) = 0 _Write ("Profundidade", Float) = 1 }
    SubShader {
        Tags { "IgnoreProjector" = "True" }
        Cull Off
        Pass {
            Blend [_Src] [_Dst], Zero One
            ZWrite [_Write]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "ForgeStudio.cginc"
            #include "ForgeWorld.cginc"
            #include "ForgeGlass.cginc"
            float _Kind;
            float4 _FrSky;
            float4 _Round; // a cúpula: raio e altura
            float _Wet;
            float4 _Gap;    // o vão da cúpula: de que lado em x, o meio e metade dele em z, a altura. Altura zero: não há
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float2 more : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float3 eye : TEXCOORD1; float2 uv : TEXCOORD2; float4 grab : TEXCOORD5; float4 screen : TEXCOORD6; };
            v2f vert(appdata i) {
                v2f o;
                o.uv = i.uv;
                o.eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
                float3 p = i.vertex.xyz;
                if (_Kind > 8.5 && _Kind < 9.5) {
                    // O mar de nuvens incha e afunda bem devagar. uv.x: quanto o vento pode mexer ali.
                    p.y += i.uv.x * (3.4 * (FwFbm(p.xz * 0.045 + _FrTime.x * float2(0.010, 0.004)) - 0.5) + 1.1 * (FsNoise(p.xz * 0.21 - _FrTime.x * 0.02) - 0.5));
                } else if (_Kind > 9.5 && _Kind < 10.5) {
                    // Um bando em V que dá a volta longe. more.x: qual ave; uv.x: quão longe do corpo na asa.
                    float who = i.more.x, row = ceil(who * 0.5), hand = fmod(who, 2) * 2 - 1, a = _FrTime.x * 0.030 + 2.2, r = 44 + 9 * sin(_FrTime.x * 0.013);
                    float3 side = float3(sin(a), 0, cos(a)), front = float3(cos(a), 0, -sin(a));
                    p.y += (sin(_FrTime.x * 4.4 - row * 0.7 + who) * 0.62 + 0.18) * i.uv.x * 1.2;
                    float3 at = side * (r + hand * row * 1.9 + 0.4 * sin(_FrTime.x * 0.7 + who * 2)) - front * row * 1.7 + float3(0, -0.8 + 2.4 * sin(_FrTime.x * 0.021) + 0.3 * sin(_FrTime.x * 0.6 + who), 0);
                    p = at + front * p.z + side * p.x + float3(0, p.y, 0);
                }
                o.at = p;
                o.pos = UnityObjectToClipPos(float4(p, 1));
                o.grab = ComputeGrabScreenPos(o.pos);
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }
            half4 frag(v2f i) : SV_Target {
                float3 v = normalize(i.at - i.eye), c;
                float cover = 1;
                if (_Kind < 4.5) c = FwStars(v);
                else if (_Kind > 9.5) c = lerp(_FaFog.rgb * 0.9, float3(0.10, 0.11, 0.14) * (0.5 + 0.5 * i.uv.y) * (0.4 + 0.6 * _FwOpen), 0.65);
                else if (_Kind > 8.5) c = FwCloudSea(i.at, v, length(i.at - i.eye));
                else {
                    if (_Gap.w > 0) {
                        // O arco do vão, por onde se passa.
                        float2 g = float2(abs(i.at.z - _Gap.y), i.at.y - (_Gap.w - _Gap.z));
                        clip(max(max(g.x, g.y > 0 ? length(g) : 0) - _Gap.z, -i.at.x * _Gap.x));
                    }
                    // Vidro curvo: brilho de lado, gotas paradas e fios que descem pelos gomos.
                    float3 n = normalize(i.at / float3(_Round.x * _Round.x, _Round.y * _Round.y, _Round.x * _Round.x));
                    float graze = pow(1 - saturate(abs(dot(n, v))), 4), wet = _Wet * (0.2 + 0.8 * _FrTime.y);
                    float2 p = float2(atan2(i.at.x, i.at.z) * 3.2, i.at.y * 1.2 - length(i.at.xz) * 0.5);
                    float away = fwidth(p.y) + 0.0001;
                    float2 id = floor(p / 0.055), f = frac(p / 0.055) - 0.5;
                    float h = FsHash(id), life = frac(_FrTime.x * 0.05 * (0.5 + h) + h * 31);
                    float2 o = f - (float2(frac(h * 17), frac(h * 71)) - 0.5) * 0.5;
                    float big = 0.10 + 0.16 * frac(h * 7), dot_ = smoothstep(big, big * 0.6, length(o)) * step(h, wet * 0.75) * smoothstep(1, 0.6, life) * smoothstep(0, 0.05, life);
                    float lit = smoothstep(big * 0.6, 0, length(o - float2(-0.3, 0.3) * big)) * dot_;
                    float col = floor(p.x / 0.19), g = FsHash(float2(col, 5)), y = p.y / 0.9 + _FrTime.x * (0.10 + 0.12 * g) + g * 17, fy = frac(y), k = FsHash(float2(col, floor(y)));
                    float dx = (frac(p.x / 0.19) - 0.5 - (k - 0.5) * 0.5) * 0.19 + 0.006 * sin(p.y * 17 + k * 30);
                    float trail = smoothstep(0.009, 0.002, abs(dx)) * step(0.2, fy) * (1 - fy) * step(k, wet * 0.6), head = smoothstep(0.016, 0.008, length(float2(dx, (fy - 0.2) * 0.9))) * step(k, wet * 0.6);
                    float near = saturate(0.045 / away * 0.12);
                    c = (_FrSky.rgb * 0.5 + 0.012) * (lit * 1.4 + trail * 0.35 + head * 0.9) * near + _FaFog.rgb * graze * 0.25;
                    cover = saturate((dot_ * 0.28 + trail * 0.10) * near + graze * 0.22 + 0.015);
                    // Cada gota é uma lente: o céu claro aparece embaixo dela, de cabeça para baixo.
                    float lens = max(dot_, head) * near * 0.8, up = dot_ > head ? o.y / big : (fy - 0.2) * 0.9 / 0.016;
                    c = lerp(c, c + _FaFog.rgb * lerp(1.9, 0.25, saturate(0.5 + 0.6 * up)), lens);
                    cover = max(cover, lens);
                    if (_FrGlass > 0) {
                        c += FgBehind(i.grab, i.screen, i.screen.w, _FrGlass) * (1 - cover);
                        cover = 1;
                    }
                }
                c = FsPainted(c);
                // Meio nível de ruído: o degradê não vira degraus.
                if (cover > 0.99) { c = sqrt(max(c, 0)) + (FsHash(i.pos.xy + frac(_FrTime.x) * 61) - 0.5) / 255; c *= c; }
                return half4(c, cover);
            }
            ENDCG
        }
    }
}
