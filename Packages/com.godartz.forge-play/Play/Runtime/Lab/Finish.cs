using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>O acabamento da foto do estúdio: filtro, desfoque, brilho e efeitos, cada um com a sua força. Guarda só números.</summary>
    [Serializable]
    public sealed class PhotoFinish {
        public int filter, blur, glow;
        public float filterPower = 1f, blurPower = 0.5f, glowPower = 0.5f, focusY = 0.5f;
        /// <summary>Ajustes por cima do filtro. Zero é como a imagem veio.</summary>
        public float color, contrast, warm;
        /// <summary>Os efeitos ligados, um bit cada, e a força de todos.</summary>
        public int fx;
        public float[] power = NewPower();
        /// <summary>O contorno de quem posa: 0 nenhum, 1 uma cor, 2 duas cores, 3 brilho. As grossuras são partes da altura da foto.</summary>
        public int line;
        public float lineWide = 0.01f, lineMore = 0.006f;
        public Tint lineA = new Tint(0xFFFFFF), lineB = new Tint(0x000000);
        /// <summary>A pilha: filtros que somam um no outro, por cima do resto do acabamento.</summary>
        public List<FilterLayer> layers = new List<FilterLayer>();

        private static float[] NewPower() {
            var all = new float[Finish.Effects.Length];
            for (var i = 0; i < all.Length; i++) all[i] = 0.5f;
            return all;
        }

        public bool Has(int effect) => (fx & 1 << effect) != 0;
        /// <summary>A cor, o brilho ou os efeitos mudam a imagem.</summary>
        internal bool Colors => filter > 0 || glow > 0 || fx != 0 || color != 0f || contrast != 0f || warm != 0f;
        public bool Any => Colors || blur > 0 || line > 0 || layers.Count > 0;
        internal bool Stacked => layers.Exists(l => l.Shows);
        /// <summary>Algum filtro da pilha separa quem posa do fundo.</summary>
        internal bool Masked => layers.Exists(l => l.Shows && l.area != (int)FilterArea.Whole);
        internal PhotoFinish With(Action<PhotoFinish> change) {
            var next = JsonUtility.FromJson<PhotoFinish>(JsonUtility.ToJson(this));
            change(next);
            return next;
        }
    }

    /// <summary>As listas de acabamento e o que está em uso na foto. Vale só dentro do estúdio.</summary>
    public static class Finish {
        internal sealed class Filter {
            public string name, note;
            public Vector3 gain = Vector3.one, shade, high;
            public float sat = 1f, con = 1f, fade, duo;
            public Color dark = Color.black, light = Color.white;
        }

        private static Vector3 V(float r, float g, float b) => new Vector3(r, g, b);

        internal static readonly Filter[] Filters = {
            new Filter { name = "Sem filtro", note = "A cor como sai do estúdio" },
            new Filter { name = "Vivo", note = "Cores fortes e mais contraste", sat = 1.35f, con = 1.1f },
            new Filter { name = "Rubi", note = "Preto e vermelho, a cara da GodArtz", sat = 0.55f, con = 1.2f, gain = V(1.08f, 0.92f, 0.92f), shade = V(0.07f, -0.03f, -0.02f), high = V(0.02f, -0.02f, -0.02f) },
            new Filter { name = "Cinema", note = "Sombras azuladas e pele quente, como nos filmes", sat = 1.05f, con = 1.12f, shade = V(-0.05f, 0.02f, 0.07f), high = V(0.08f, 0.02f, -0.07f) },
            new Filter { name = "Rosa sonho", note = "Rosado e macio", sat = 1.02f, con = 0.92f, gain = V(1.05f, 0.97f, 1.02f), shade = V(0.09f, 0.02f, 0.08f), high = V(0.04f, -0.02f, 0.02f) },
            new Filter { name = "Dourado", note = "Fim de tarde", sat = 1.1f, con = 1.02f, gain = V(1.08f, 1f, 0.86f), shade = V(0.05f, 0.01f, -0.02f), high = V(0.05f, 0.03f, -0.06f) },
            new Filter { name = "Noite azul", note = "Frio e fechado", sat = 0.8f, con = 1.08f, gain = V(0.84f, 0.94f, 1.12f), shade = V(-0.02f, 0f, 0.06f) },
            new Filter { name = "Cyber", note = "Roxo nas sombras, ciano nas luzes", sat = 1.2f, con = 1.12f, shade = V(0.1f, -0.03f, 0.14f), high = V(-0.07f, 0.04f, 0.07f) },
            new Filter { name = "Vapor", note = "Rosa e azul de fim de tarde digital", sat = 1.1f, con = 0.95f, shade = V(0.08f, 0f, 0.2f), high = V(0.1f, -0.05f, 0.04f), fade = 0.3f },
            new Filter { name = "Veneno", note = "Verde de filme de suspense", sat = 0.75f, con = 1.15f, gain = V(0.92f, 1.04f, 0.88f), shade = V(-0.02f, 0.05f, 0f), high = V(0.02f, 0.04f, -0.05f) },
            new Filter { name = "Polaroide", note = "Claro e lavado, como foto antiga", sat = 0.85f, con = 0.95f, gain = V(1.04f, 1f, 0.94f), high = V(0.02f, 0f, -0.05f), fade = 0.75f },
            new Filter { name = "Anos 70", note = "Quente e desbotado", sat = 0.9f, con = 1f, gain = V(1.08f, 0.98f, 0.8f), shade = V(0.08f, 0.03f, 0f), fade = 0.45f },
            new Filter { name = "Sépia", note = "Marrom de álbum antigo", sat = 0f, con = 1.05f, duo = 0.92f, dark = new Color(0.1f, 0.06f, 0.04f), light = new Color(1f, 0.9f, 0.72f) },
            new Filter { name = "Preto e branco", note = "Sem cor, com meio-tom suave", sat = 0f, con = 1.05f },
            new Filter { name = "Noir", note = "Preto e branco duro, de filme policial", sat = 0f, con = 1.5f, gain = V(0.94f, 0.94f, 0.94f) },
            new Filter { name = "Sangue e osso", note = "Duas cores: vermelho escuro e branco", sat = 0f, con = 1.25f, duo = 1f, dark = new Color(0.16f, 0f, 0.02f), light = new Color(1f, 0.93f, 0.9f) },
            new Filter { name = "Duas cores neon", note = "Roxo escuro e rosa aceso", sat = 0f, con = 1.15f, duo = 1f, dark = new Color(0.1f, 0.02f, 0.32f), light = new Color(1f, 0.62f, 0.86f) }
        };

        internal static readonly (string name, string note, int mode, float radius)[] Blurs = {
            ("Sem desfoque", "Tudo nítido", 0, 0f),
            ("Fundo suave", "O fundo sai de foco e quem posa fica nítido", 1, 0.014f),
            ("Fundo cremoso", "Desfoque forte, de lente cara", 1, 0.034f),
            ("Luz em corações", "As luzes do fundo viram corações. Melhor com orbes ou cidade", 2, 0.06f),
            ("Fundo correndo", "O fundo passa rápido e quem posa fica parado", 3, 0.05f),
            ("Miniatura", "Só uma faixa nítida: tudo parece de brinquedo", 4, 0.02f),
            ("Bordas", "Nítido no meio e macio em volta", 5, 0.024f),
            ("Zoom", "As beiras correm para o meio", 6, 0.05f),
            ("Giro", "As beiras rodam em volta do meio", 7, 0.05f)
        };

        /// <summary>Onde começa a brilhar, até onde espalha, a cor e o desenho: 0 redondo, 1 estrela, 2 risco.</summary>
        internal static readonly (string name, string note, float limit, float radius, Vector3 tint, int kind)[] Glows = {
            ("Sem brilho", "Só o Bloom do visual", 0f, 0f, V(0f, 0f, 0f), 0),
            ("Suave", "Um véu em volta do que é claro", 0.6f, 0.045f, V(0.75f, 0.75f, 0.75f), 0),
            ("Sonho", "A imagem inteira brilha, macia", 0f, 0.05f, V(0.42f, 0.42f, 0.42f), 0),
            ("Romântico", "Véu rosado por cima de tudo", 0.1f, 0.07f, V(0.62f, 0.3f, 0.42f), 0),
            ("Estrelas", "Raios em cruz nas luzes fortes", 0.72f, 0.13f, V(1.15f, 1.1f, 1.02f), 1),
            ("Risco de cinema", "Um risco azul deitado em cada luz", 0.62f, 0.4f, V(0.7f, 1.35f, 3f), 2),
            ("Halo vermelho", "O contorno das luzes avermelha, como em filme", 0.65f, 0.03f, V(1.2f, 0.22f, 0.1f), 0),
            ("Névoa", "Luz espalhada no ar", 0.25f, 0.12f, V(0.6f, 0.62f, 0.68f), 0)
        };

        /// <summary>A ordem é a do shader.</summary>
        public static readonly (string name, string note)[] Effects = {
            ("Granulado", "Grão de filme"), ("Cantos escuros", "Puxa o olho para o meio"), ("Cor separada", "Vermelho e azul saem do lugar nas beiras"), ("Luz vazada", "Manchas quentes, como filme que pegou luz"),
            ("Barras de cinema", "Faixas pretas em cima e embaixo"), ("Linhas de ação", "Riscos de mangá vindo das beiras"), ("Luzes", "Bolas de luz desfocadas na frente"), ("Corações", "Corações macios na frente"),
            ("Falha digital", "Faixas fora do lugar"), ("Tela antiga", "Linhas de televisão"), ("Quadrinhos", "Pontinhos de revista"), ("Pixels", "Quadradinhos de jogo antigo"),
            ("Desenho", "Contorno preto e poucas cores"), ("Prisma", "Cópias coloridas nas beiras")
        };

        /// <summary>O acabamento em uso.</summary>
        public static PhotoFinish Now { get; internal set; } = new PhotoFinish();
        /// <summary>O que a mira está experimentando, ou null. Só aparece na tela, nunca na foto salva.</summary>
        internal static PhotoFinish Trying { get; set; }
        internal static PhotoFinish Shown => Trying ?? Now;
        /// <summary>A metade esquerda da prévia fica como era antes do acabamento.</summary>
        public static bool Compare { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() {
            Now = new PhotoFinish();
            Trying = null;
            Compare = false;
        }

        internal static bool Deep(PhotoFinish f) => f.blur > 0 && Blurs[f.blur].mode <= 3;

        public static string Describe() {
            var f = Now;
            var all = new System.Text.StringBuilder();
            void Say(string kind, string name, float power) => all.Append(kind).Append(name).Append("  ").Append(Mathf.RoundToInt(power * 100f)).Append("%\n");
            if (f.filter > 0) Say("", Filters[f.filter].name, f.filterPower);
            if (f.blur > 0) Say("", Blurs[f.blur].name, f.blurPower);
            if (f.glow > 0) Say("", Glows[f.glow].name, f.glowPower);
            for (var i = 0; i < Effects.Length; i++) if (f.Has(i)) Say("", Effects[i].name, f.power[i]);
            if (f.line > 0) all.Append("Contorno\n");
            foreach (var l in f.layers) if (l.Shows) Say("", l.Kind.name, l.power);
            return all.ToString().TrimEnd();
        }
    }

    /// <summary>Aplica o acabamento numa imagem. Com tudo desligado ninguém o chama, e ele não custa nada.</summary>
    internal sealed class FinishLens : IDisposable {
        private readonly Material _paint = new Material(Shader.Find("Hidden/GodArtz/Forge/Finish")) { hideFlags = HideFlags.HideAndDontSave };
        private readonly float[] _fx = new float[Finish.Effects.Length];

        internal Material Paint => _paint;
        /// <summary>Onde está o letreiro de vidro nesta foto, de <see cref="GlassMark"/>. Null: não há.</summary>
        internal RenderTexture Glass;
        private readonly StackLens _stack = new StackLens();
        /// <summary>Onde há alguém nesta foto, de <see cref="BodyOver"/>. Null: não foi medido.</summary>
        internal RenderTexture Mask;

        /// <param name="bars">A altura das barras de cinema do visual.</param>
        public void Stack(RenderTexture from, RenderTexture to, PhotoFinish f, float split, float bars) =>
            _stack.Lay(from, to, f, Mask, split, f.Has(4) ? Mathf.Max(bars, 0.04f + 0.13f * Mathf.Max(0.01f, f.power[4])) : bars);

        /// <summary>O que vem depois da lente e do contorno: filtro, brilho, efeitos e a pilha. Sem nada ligado, só copia.</summary>
        public void Rest(RenderTexture from, RenderTexture to, PhotoFinish f, float split, float bars) {
            var stacked = f.Stacked;
            if (!f.Colors && split <= 0f) { if (stacked) Stack(from, to, f, split, bars); else Graphics.Blit(from, to); return; }
            var mid = stacked ? RenderTexture.GetTemporary(from.width, from.height, 0, RenderTextureFormat.DefaultHDR) : to;
            Color(from, mid, f, split);
            if (!stacked) return;
            Stack(mid, to, f, split, bars);
            RenderTexture.ReleaseTemporary(mid);
        }

        /// <param name="focus">Até que distância é nítido, e quanto leva para desfocar tudo.</param>
        public void Blur(RenderTexture from, RenderTexture to, PhotoFinish f, Vector2 focus) {
            var b = Finish.Blurs[f.blur];
            _paint.SetFloat("_Aspect", from.width / (float)from.height);
            _paint.SetFloat("_Mode", b.mode);
            _paint.SetFloat("_Radius", b.radius * f.blurPower * 2f);
            _paint.SetVector("_Focus", new Vector4(focus.x, focus.y, f.focusY, 0f));
            _paint.SetFloat("_GlassOn", Glass != null ? 1f : 0f);
            _paint.SetTexture("_Glass", Glass != null ? Glass : (Texture)Texture2D.blackTexture);
            Graphics.Blit(from, to, _paint, 1);
        }

        public void Color(RenderTexture from, RenderTexture to, PhotoFinish f, float split) {
            var glow = f.glow > 0 ? Spread(from, Finish.Glows[f.glow]) : null;
            _paint.SetTexture("_Glow", glow != null ? glow : (Texture)Texture2D.blackTexture);
            _paint.SetVector("_GlowTint", Finish.Glows[f.glow].tint * (f.glowPower * 2f));
            var s = Finish.Filters[f.filter];
            _paint.SetFloat("_Aspect", from.width / (float)from.height);
            _paint.SetFloat("_Split", split);
            _paint.SetFloat("_Power", f.filter > 0 ? f.filterPower : 0f);
            _paint.SetVector("_Gain", s.gain);
            _paint.SetVector("_Tone", new Vector4(s.sat, s.con, s.fade, s.duo));
            _paint.SetVector("_Shade", s.shade);
            _paint.SetVector("_High", s.high);
            _paint.SetVector("_DuoA", s.dark);
            _paint.SetVector("_DuoB", s.light);
            _paint.SetVector("_Adjust", new Vector4(f.color, f.contrast, f.warm, 0f));
            for (var i = 0; i < _fx.Length; i++) _fx[i] = f.Has(i) ? Mathf.Max(0.01f, f.power[i]) : 0f;
            _paint.SetFloatArray("_Fx", _fx);
            Graphics.Blit(from, to, _paint, 5);
            if (glow != null) RenderTexture.ReleaseTemporary(glow);
        }

        /// <summary>O brilho nasce numa imagem pequena, de altura fixa: a foto grande brilha igual à prévia.</summary>
        private RenderTexture Spread(RenderTexture from, (string name, string note, float limit, float radius, Vector3 tint, int kind) g) {
            const int high = 240;
            var wide = Mathf.RoundToInt(high * from.width / (float)from.height);
            RenderTexture Small() => RenderTexture.GetTemporary(wide, high, 0, RenderTextureFormat.DefaultHDR);
            // Uma parada no meio do caminho, para um ponto de luz pequeno não piscar.
            var half = from.height > high * 3 ? RenderTexture.GetTemporary(wide * 2, high * 2, 0, RenderTextureFormat.DefaultHDR) : null;
            if (half != null) Graphics.Blit(from, half);
            var lit = Small();
            _paint.SetFloat("_Limit", g.limit);
            Graphics.Blit(half != null ? half : from, lit, _paint, 2);
            if (half != null) RenderTexture.ReleaseTemporary(half);
            RenderTexture Run(RenderTexture a, Vector2 way) {
                // Duas passadas: a segunda, curta, apaga os degraus da primeira.
                var b = Small();
                _paint.SetVector("_Way", new Vector4(way.x * high / wide, way.y, 0f, 0f));
                Graphics.Blit(a, b, _paint, 3);
                var c = Small();
                _paint.SetVector("_Way", new Vector4(way.x * high / wide, way.y, 0f, 0f) * 0.22f);
                Graphics.Blit(b, c, _paint, 3);
                RenderTexture.ReleaseTemporary(b);
                return c;
            }
            RenderTexture end;
            if (g.kind == 0) {
                var side = Run(lit, new Vector2(g.radius, 0f));
                end = Run(side, new Vector2(0f, g.radius));
                RenderTexture.ReleaseTemporary(side);
            } else {
                end = Run(lit, new Vector2(g.radius, 0f));
                if (g.kind == 1) {
                    var up = Run(lit, new Vector2(0f, g.radius));
                    Graphics.Blit(up, end, _paint, 4);
                    RenderTexture.ReleaseTemporary(up);
                }
            }
            RenderTexture.ReleaseTemporary(lit);
            return end;
        }

        public void Dispose() {
            _stack.Dispose();
            Gone.Drop(_paint);
        }
    }

    /// <summary>Guarda a distância de cada ponto junto com a imagem, só enquanto algum desfoque de fundo pede.</summary>
    [AddComponentMenu(""), ExecuteAlways]
    internal sealed class DepthTap : MonoBehaviour {
        internal Material paint;
        private void OnRenderImage(RenderTexture from, RenderTexture to) => Graphics.Blit(from, to, paint, 0);
    }
}
