using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Um fundo simples pronto: três cores e um desenho.</summary>
    internal sealed class StudioArt {
        public string name, note;
        public int kind;
        /// <summary>O fundo, o desenho e a segunda cor dele.</summary>
        public int back, one, two;
        public float size = 1f, turn, wide = 0.5f, y;

        /// <summary>O fundo vira este. As luzes ficam claras e macias: num fundo chapado o personagem precisa ser visto inteiro.</summary>
        public void Set(StudioLook s) {
            s.back = StudioBack.Art;
            (s.a, s.b, s.c, s.floor) = (new Tint(back), new Tint(one), new Tint(two), new Tint(back));
            (s.art, s.artSize, s.artTurn, s.artWide, s.artX, s.artY) = (kind, size, turn, wide, 0f, y);
            (s.scene, s.prop, s.extra) = (StudioScene.None, StudioProp.None, StudioExtra.None);
            s.orbs = s.dust = s.fog = s.rain = s.burst = s.tone = 0f;
            (s.bloom, s.vignette, s.bars, s.bright) = (0f, 0f, 0f, 0f);
            Studio.Light(s, "Luz suave");
        }

        public bool On(StudioLook s) {
            static bool Near(Tint x, int y) { Color a = x.Rgb, b = new Tint(y).Rgb; return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f; }
            return s.back == StudioBack.Art && s.art == kind && Near(s.a, back) && Near(s.b, one) && Near(s.c, two);
        }

        /// <summary>Os desenhos, na ordem do shader. O primeiro é o número 1.</summary>
        public static readonly string[] Kinds = { "Bolinhas", "Listras", "Raios", "Grade", "Xadrez", "Ondas", "Traços", "Triângulos", "Corações", "Estrelas", "Círculo", "Pontilhado", "Confete" };
        /// <summary>O meio destes aparece: dá para levá-lo para trás da cabeça.</summary>
        public static bool Centered(int kind) => kind == 3 || kind == 11;
        /// <summary>No xadrez não há o que engrossar.</summary>
        public static bool Thick(int kind) => kind != 5;

        private static StudioArt A(string name, string note, int kind, int back, int one, int two, float size = 1f, float turn = 0f, float wide = 0.5f, float y = 0f) =>
            new StudioArt { name = name, note = note, kind = kind, back = back, one = one, two = two, size = size, turn = turn, wide = wide, y = y };

        public static readonly StudioArt[] All = {
            A("Raios rubi", "Raios vermelhos saindo de trás do corpo", 3, 0xC62828, 0xE53935, 0xE53935, 1f, 0f, 0.5f, 0.1f),
            A("Bolinhas doces", "Bolinhas brancas e rosa", 1, 0xFFC4DD, 0xFFFFFF, 0xFF8DBB, 1f, 0f, 0.4f),
            A("Listras", "Faixas em diagonal, em dois azuis", 2, 0x2F6FED, 0x5B8FF7, 0x5B8FF7, 1.2f, 35f, 0.5f),
            A("Traços no escuro", "Traços soltos, vermelhos e brancos", 7, 0x17151A, 0xE53935, 0xF2EEEE, 1f, 25f, 0.3f),
            A("Círculo", "Um disco grande atrás de quem posa", 11, 0xF4EDE4, 0xFF7A59, 0x2B2B33, 1f, 0f, 0.35f, 0.05f),
            A("Quadrinhos", "Pontinhos de revista que crescem para baixo", 12, 0xFFD23F, 0xFF8A1F, 0xFF8A1F, 0.7f, 15f, 0.6f),
            A("Caderno", "Quadriculado azul em papel claro", 4, 0xF7F6F1, 0x9DB8E8, 0x9DB8E8, 0.6f, 0f, 0.12f),
            A("Corações", "Corações em lilás", 9, 0xB79CF7, 0xE4D8FF, 0xFFFFFF, 1f, -12f, 0.45f),
            A("Estrelas", "Estrelas amarelas no azul da noite", 10, 0x1E2A5A, 0xFFD54A, 0xFFF3C4, 1f, 15f, 0.35f),
            A("Triângulos", "Triângulos em verde e areia", 8, 0x1F8A7A, 0x3BB8A4, 0xF3E3B5, 1f, 0f, 0.55f),
            A("Xadrez", "Quadrados pretos e brancos", 5, 0xF3F3F3, 0x1A1A1E, 0x1A1A1E, 1f, 45f),
            A("Ondas", "Ondas macias em turquesa", 6, 0x7ADCE0, 0xA8ECEE, 0xFFFFFF, 1f, 0f, 0.45f),
            A("Festa", "Confete colorido no creme", 13, 0xFFF6E6, 0xFF5E7E, 0x35B6FF, 1f, 0f, 0.55f)
        };

        private static readonly Texture2D[] Pictures = new Texture2D[All.Length];

        /// <summary>O desenho de verdade em pequeno. Feito uma vez.</summary>
        public static Texture2D Picture(int i) {
            const int high = 96, wide = high * 4 / 3;
            if (Pictures[i] != null) return Pictures[i];
            var a = All[i];
            var paint = new Material(Shader.Find("Hidden/GodArtz/Forge/Art")) { hideFlags = HideFlags.HideAndDontSave };
            // Do dobro do tamanho para a metade: as beiras saem macias.
            RenderTexture big = RenderTexture.GetTemporary(wide * 2, high * 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), small = RenderTexture.GetTemporary(wide, high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var active = RenderTexture.active;
            try {
                paint.SetVector("_FsA", new Tint(a.back).Rgb.linear);
                paint.SetVector("_FsB", new Tint(a.one).Rgb.linear);
                paint.SetVector("_FsC", new Tint(a.two).Rgb.linear);
                paint.SetVector("_FsArt", Pack(a.kind, a.size, a.turn, a.wide));
                paint.SetVector("_FsArtAt", new Vector4(0f, a.y, 0f, 0f));
                paint.SetFloat("_High", high * 2);
                Graphics.Blit(null, big, paint);
                Graphics.Blit(big, small);
                RenderTexture.active = small;
                var t = new Texture2D(wide, high, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, name = a.name };
                t.ReadPixels(new Rect(0, 0, wide, high), 0, 0, false);
                t.Apply(false);
                return Pictures[i] = t;
            } finally {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(big);
                RenderTexture.ReleaseTemporary(small);
                Gone.Drop(paint);
            }
        }

        internal static Vector4 Pack(int kind, float size, float turn, float wide) => new Vector4(kind, size, turn * Mathf.Deg2Rad, wide);

        private static readonly int Flat = Shader.PropertyToID("_FsFlat");
        /// <summary>Enquanto uma foto é desenhada o desenho fica reto no quadro dela.</summary>
        internal static void Straight(bool on) => Shader.SetGlobalFloat(Flat, on ? 1f : 0f);
    }

    public static partial class Studio {
        private static Knob OfArt(string name, string unit, float min, float max, float step, float scale, Func<StudioLook, float> get, Action<StudioLook, float> set, string tip) => K(name, unit, min, max, step, scale, get, set, tip);

        /// <summary>As barras do desenho. As duas últimas só mudam os que têm um meio à vista.</summary>
        internal static readonly Knob[] ArtKnobs = {
            OfArt("Tamanho do desenho", "%", 25f, 300f, 5f, 100f, s => s.artSize, (s, v) => s.artSize = v, "Formas maiores ou menores"),
            OfArt("Grossura do desenho", "%", 5f, 100f, 5f, 100f, s => s.artWide, (s, v) => s.artWide = v, "Quanto as formas ocupam do fundo"),
            OfArt("Giro do desenho", "°", -180f, 180f, 5f, 1f, s => s.artTurn, (s, v) => s.artTurn = v, "Inclina o desenho"),
            OfArt("Sombra no chão", "%", 0f, 100f, 5f, 100f, s => s.artShade, (s, v) => s.artShade = v, "Onde quem posa pisa. Em 0% ele fica solto, como recortado"),
            OfArt("Meio, para os lados", "%", -100f, 100f, 5f, 100f, s => s.artX, (s, v) => s.artX = v, "Leva o meio dos raios ou do círculo. 0% é o meio da foto"),
            OfArt("Meio, para cima", "%", -100f, 100f, 5f, 100f, s => s.artY, (s, v) => s.artY = v, "Leva o meio dos raios ou do círculo. 0% é o meio da foto")
        };
    }
}
