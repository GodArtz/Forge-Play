// A cor própria de cada material, sem luz nem sombra: é daqui que o Forge lê as cores do avatar e da roupa.
Shader "Hidden/GodArtz/Forge/Swatch" {
    SubShader {
        Pass {
            Cull Off ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _FwMap, _FwGlow, _FwGlowMask;
            float4 _FwMap_ST, _FwTint, _FwTone, _FwLight;
            float _FwCut;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0, raw : TEXCOORD1; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy * _FwMap_ST.xy + _FwMap_ST.zw; o.raw = v.texcoord.xy; return o; }
            // Matiz, saturação e claridade que alguns shaders de avatar mudam por cima da textura.
            float3 Tone(float3 c) {
                float4 k = float4(0, -1.0 / 3.0, 2.0 / 3.0, -1);
                float4 p = lerp(float4(c.bg, k.wz), float4(c.gb, k.xy), step(c.b, c.g)), q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
                float d = q.x - min(q.w, q.y);
                float3 h = float3(abs(q.z + (q.w - q.y) / (6 * d + 1e-5)), d / (q.x + 1e-5), q.x);
                h = float3(h.x + _FwTone.x, saturate(h.y * _FwTone.y), saturate(h.z * _FwTone.z));
                return h.z * lerp(1, saturate(abs(frac(h.xxx + float3(1, 2.0 / 3.0, 1.0 / 3.0)) * 6 - 3) - 1), h.y);
            }
            float4 frag(v2f i) : SV_Target {
                float4 c = tex2D(_FwMap, i.uv) * _FwTint;
                if (_FwCut > 0) clip(c.a - _FwCut);
                float3 own = Tone(saturate(c.rgb)), glow = tex2D(_FwGlow, i.raw).rgb * tex2D(_FwGlowMask, i.raw).r * _FwLight.rgb;
                glow /= max(1, max(glow.r, max(glow.g, glow.b)));
                return float4(max(own, glow), 1);
            }
            ENDCG
        }
    }
}
