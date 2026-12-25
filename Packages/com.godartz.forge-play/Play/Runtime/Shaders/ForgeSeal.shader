// O selo que o avatar segura: placa, carta e letreiro. A frente e as costas mostram o desenho; a moldura pode acender.
// No vértice, r é onde fica o desenho e g é a moldura.
Shader "Hidden/GodArtz/Forge/Seal" {
    Properties {
        _Color ("Fundo", Color) = (0.1, 0.1, 0.1, 1) _Rim ("Moldura", Color) = (0.9, 0.2, 0.2, 1) _MainTex ("Desenho", 2D) = "black" {}
        _Glow ("Moldura acesa", Float) = 0 _Lit ("Desenho aceso", Float) = 0.15 _Smooth ("Liso", Range(0, 1)) = 0.6 _Metal ("Metal da moldura", Range(0, 1)) = 0
    }
    SubShader {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow exclude_path:deferred exclude_path:prepass nolightmap nodynlightmap nometa nofog
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color, _Rim;
        half _Glow, _Lit, _Smooth, _Metal;
        struct Input { float2 uv_MainTex; fixed4 color : COLOR; };
        void surf(Input i, inout SurfaceOutputStandard o) {
            fixed4 t = tex2D(_MainTex, i.uv_MainTex) * i.color.r;
            fixed3 face = _Color.rgb * (1 - t.a) + t.rgb;
            o.Albedo = lerp(face, _Rim.rgb, i.color.g);
            o.Emission = t.rgb * _Lit * (1 - i.color.g) + _Rim.rgb * i.color.g * _Glow;
            o.Metallic = _Metal * i.color.g;
            o.Smoothness = _Smooth;
        }
        ENDCG
    }
}
