// O selo em bolha: vidro colorido, claro na borda, com o desenho por dentro.
Shader "Hidden/GodArtz/Forge/Seal Glass" {
    Properties {
        _Color ("Fundo", Color) = (0.9, 0.2, 0.2, 0.4) _Rim ("Borda", Color) = (1, 1, 1, 1) _MainTex ("Desenho", 2D) = "black" {}
        _Glow ("Borda acesa", Float) = 0.6 _Lit ("Desenho aceso", Float) = 0.5
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "IgnoreProjector" = "True" }
        // A forma primeiro: as costas do vidro não aparecem por dentro dele.
        Pass { ZWrite On ColorMask 0 }
        CGPROGRAM
        #pragma surface surf Standard alpha:premul exclude_path:deferred exclude_path:prepass nolightmap nodynlightmap nometa nofog noshadow
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color, _Rim;
        half _Glow, _Lit;
        struct Input { float2 uv_MainTex; float3 viewDir; fixed4 color : COLOR; };
        void surf(Input i, inout SurfaceOutputStandard o) {
            fixed4 t = tex2D(_MainTex, i.uv_MainTex) * i.color.r;
            half edge = pow(1 - saturate(abs(dot(normalize(i.viewDir), o.Normal))), 2.5);
            edge = saturate(edge + i.color.g * 0.45);
            o.Albedo = _Color.rgb * (1 - t.a) + t.rgb;
            o.Emission = t.rgb * _Lit + lerp(_Color.rgb, _Rim.rgb, 0.5) * edge * _Glow;
            o.Smoothness = 0.93;
            o.Alpha = saturate(max(_Color.a + edge * 0.5, t.a));
        }
        ENDCG
    }
}
