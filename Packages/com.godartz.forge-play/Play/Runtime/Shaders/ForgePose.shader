// Ossos no corpo: 0 acende a pele de cada osso, 1 diz qual osso está debaixo do cursor, 2 desenha aros, linhas e pontos.
Shader "Hidden/GodArtz/Forge/Pose" {
    Properties { _Color ("Cor", Color) = (0.9, 0.22, 0.21, 1) }
    CGINCLUDE
    #pragma target 4.5
    #include "UnityCG.cginc"
    // Por vértice: 4 ossos e 4 pesos, um byte cada
    StructuredBuffer<uint2> _ForgeSkin;
    int _ForgeWhole;
    float _ForgeOn[56], _ForgeHot[56];
    float4 _ForgePoint;

    float Sum(uint2 s, float glow[56]) {
        float v = 0;
        for (uint k = 0; k < 4; k++) v += glow[min((s.x >> (k * 8)) & 255u, 55u)] * ((s.y >> (k * 8)) & 255u);
        return v / 255;
    }
    ENDCG
    SubShader {
        Cull Back ZWrite Off
        Pass {
            ZTest LEqual
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct v2f { float4 pos : SV_POSITION; float2 g : TEXCOORD0; float3 n : TEXCOORD1; float3 at : TEXCOORD2; };
            v2f vert(float4 v : POSITION, float3 n : NORMAL, uint id : SV_VertexID) {
                v2f o;
                o.pos = UnityObjectToClipPos(v);
                o.at = mul(unity_ObjectToWorld, v).xyz;
                o.n = UnityObjectToWorldNormal(n);
                if (_ForgeWhole >= 0) o.g = float2(_ForgeOn[_ForgeWhole], _ForgeHot[_ForgeWhole]);
                else { uint2 s = _ForgeSkin[id]; o.g = float2(Sum(s, _ForgeOn), Sum(s, _ForgeHot)); }
                return o;
            }
            half4 frag(v2f i) : SV_Target {
                float g = max(i.g.x, i.g.y);
                clip(g - 0.01);
                float edge = pow(1 - saturate(dot(normalize(i.n), normalize(_WorldSpaceCameraPos - i.at))), 2);
                float3 c = lerp(float3(1, 0.62, 0.2), float3(0.92, 0.16, 0.16), saturate(i.g.x / max(g, 0.001)));
                return half4(c + edge * 0.35, saturate(g * (0.42 + edge * 0.55)));
            }
            ENDCG
        }
        Pass {
            // Um quadrinho de poucos pixels: a imagem é ampliada até só caber o que está no cursor
            ZTest LEqual ZWrite On Blend Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct v2f { float4 pos : SV_POSITION; nointerpolation float id : TEXCOORD0; };
            v2f vert(float4 v : POSITION, uint id : SV_VertexID) {
                v2f o;
                o.pos = UnityObjectToClipPos(v);
                float2 at = _ForgePoint.xy;
                at.y *= _ProjectionParams.x;
                o.pos.xy = (o.pos.xy - at * o.pos.w) * _ForgePoint.zw;
                uint b = _ForgeWhole;
                if (_ForgeWhole < 0) {
                    uint2 s = _ForgeSkin[id];
                    b = s.x & 255u;
                }
                o.id = (b + 1) / 255.0;
                return o;
            }
            float4 frag(v2f i) : SV_Target { return float4(i.id, 0, 0, 1); }
            ENDCG
        }
        Pass {
            ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            v2f vert(float4 v : POSITION, float4 color : COLOR, float2 uv : TEXCOORD0) {
                v2f o;
                o.pos = mul(UNITY_MATRIX_VP, float4(v.xyz, 1));
                o.color = color;
                o.uv = uv;
                return o;
            }
            half4 frag(v2f i) : SV_Target {
                float r = abs(i.uv.x);
                // Miolo nítido e um halo em volta
                float w = fwidth(i.uv.x) + 0.02;
                float a = i.uv.y > 0.5 ? 1 : saturate((0.4 - r) / w + 0.5) + 0.35 * pow(saturate(1 - r), 2);
                float white = i.uv.y > 0.5 ? 0 : saturate(0.18 - r) * 2.2;
                return half4(i.color.rgb + white, i.color.a * saturate(a));
            }
            ENDCG
        }
    }
}
