using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Onde um filtro da pilha vale.</summary>
    internal enum FilterArea { Whole, Back, Person }

    /// <summary>Um filtro da pilha: o que é, onde vale e os ajustes dele. O primeiro da lista fica embaixo.</summary>
    [Serializable]
    public sealed class FilterLayer {
        /// <summary>O número do tipo, que nunca muda: as fotos guardadas usam ele.</summary>
        public int kind;
        public int area, blend;
        public bool off;
        public float power = 0.6f, size = 0.5f, more = 0.5f, turn;
        public Tint tint = new Tint(0xFFFFFF);

        internal FilterKind Kind => FilterKind.Of(kind);
        internal bool Shows => !off && power > 0.001f && Kind != null;
        internal FilterLayer Copy() => JsonUtility.FromJson<FilterLayer>(JsonUtility.ToJson(this));
    }

    /// <summary>Um tipo de filtro da pilha, com os ajustes que ele tem. Null: ele não tem aquele ajuste.</summary>
    internal sealed class FilterKind {
        public const int Textures = 0, Blurs = 1, Colors = 2;
        public static readonly string[] Shelves = { "Texturas", "Desfoques", "Cores" };
        public static readonly string[] Areas = { "Foto toda", "Só o fundo", "Só o personagem" };
        public static readonly string[] AreaNotes = { "Vale na foto inteira", "Quem posa fica como está, com a roupa, o cabelo e o que segura", "O fundo fica como está" };
        public static readonly string[] Blends = { "Por cima", "Escurecer", "Clarear", "Luz suave" };
        public static readonly string[] BlendNotes = { "A cor da textura cobre a foto", "A textura só escurece, como tinta no papel", "A textura só clareia, como luz", "Clareia o claro e escurece o escuro, sem tapar a foto" };

        public int id, shelf, blend, color = 0xFFFFFF;
        public string name, note, size, more, turn, tint;
        public float power = 0.6f, more0 = 0.5f, turn0;
        public FilterArea area;
        public bool Blendable => shelf == Textures;

        public FilterLayer New() => new FilterLayer { kind = id, area = (int)area, blend = blend, power = power, more = more0, turn = turn0, tint = new Tint(color) };

        /// <summary>Os ajustes voltam ao começo. O lugar onde ele vale fica.</summary>
        public void Reset(FilterLayer l) {
            var n = New();
            (l.power, l.size, l.more, l.turn, l.blend, l.tint) = (n.power, n.size, n.more, n.turn, n.blend, n.tint);
        }

        private static FilterKind T(int id, string name, string note, string size, string more, string tint, int color, int blend, float power = 0.6f, string turn = null) =>
            new FilterKind { id = id, name = name, note = note, size = size, more = more, tint = tint, color = color, blend = blend, power = power, turn = turn };
        private static FilterKind B(int id, string name, string note, string size, string more = null, string turn = null, FilterArea area = FilterArea.Back) =>
            new FilterKind { id = id, shelf = Blurs, name = name, note = note, size = size, more = more, turn = turn, area = area, power = 1f };
        private static FilterKind C(int id, string name, string note, string more, string tint, int color, FilterArea area, float power, string size = null, float more0 = 0.5f) =>
            new FilterKind { id = id, shelf = Colors, name = name, note = note, more = more, tint = tint, color = color, area = area, power = power, size = size, more0 = more0 };

        public static readonly FilterKind[] All = {
            T(0, "Papel", "Fibras e grão de papel de desenho", "Tamanho do grão", "Fibras", "Cor do papel", 0x8A7A66, 1),
            T(1, "Tela de pintura", "O tecido de um quadro", "Tamanho da trama", "Relevo", "Cor da tela", 0x8C8478, 1, 0.6f, "Ângulo"),
            T(2, "Papel amassado", "Dobras de papel que foi amassado", "Tamanho das dobras", "Dobras miúdas", "Cor da sombra", 0x6E6A70, 1),
            T(3, "Filme riscado", "Riscos e poeira de filme velho", "Tamanho dos riscos", "Poeira", "Cor dos riscos", 0xFFF6E0, 2, 0.6f, "Ângulo"),
            T(4, "Grão", "Pontinhos soltos, de foto com pouca luz", "Tamanho do grão", "Grão colorido", null, 0xFFFFFF, 3, 0.5f),
            T(5, "Pontos de revista", "Bolinhas de quadrinho, maiores onde é escuro", "Tamanho dos pontos", "Quanto escurece", "Cor da tinta", 0x1A1220, 1, 0.7f, "Ângulo"),
            T(6, "Hachura", "Riscos de lápis nas sombras", "Distância dos riscos", "Quanto risca", "Cor do lápis", 0x1C1A24, 1, 0.7f, "Ângulo"),
            T(7, "Parede velha", "Manchas e tinta descascada", "Tamanho das manchas", "Quanta mancha", "Cor da mancha", 0x2E2620, 1),
            T(8, "Glitter", "Pontos que brilham, com raios nos maiores", "Tamanho do brilho", "Quantidade", "Cor do brilho", 0xFFF0F6, 2, 0.8f),
            T(9, "Holográfico", "Arco-íris de adesivo metálico", "Largura das cores", "Brilho", "Tom", 0xFFFFFF, 3, 0.6f, "Ângulo"),
            T(10, "Xadrez", "Quadradinhos de toalha", "Tamanho dos quadrados", "Contraste da trama", "Cor do xadrez", 0xFFB7D5, 1, 0.6f, "Ângulo"),
            T(11, "Bolinhas", "Bolinhas iguais, em fileiras", "Tamanho das bolinhas", "Largura de cada uma", "Cor das bolinhas", 0xFFFFFF, 0, 0.5f, "Ângulo"),
            T(12, "Listras", "Faixas retas", "Largura das listras", "Quanto cobre", "Cor das listras", 0xFFFFFF, 0, 0.4f, "Ângulo"),
            T(13, "Coraçõezinhos", "Corações iguais, em fileiras", "Tamanho dos corações", "Largura de cada um", "Cor dos corações", 0xFF8FBF, 0, 0.6f, "Ângulo"),
            T(14, "Vidro molhado", "Gotas de chuva que entortam a foto", "Tamanho das gotas", "Quantidade", null, 0xFFFFFF, 0, 0.8f),

            B(20, "Desfoque macio", "Tudo fora de foco por igual", "Quanto desfoca"),
            B(21, "Movimento", "Arrasta a imagem para um lado", "Comprimento", null, "Ângulo"),
            B(22, "Zoom correndo", "Risca do meio para fora", "Comprimento", "Miolo nítido"),
            B(23, "Rodando", "Risca em volta do meio", "Comprimento", "Miolo nítido"),
            B(24, "Vidro fosco", "Como atrás de um vidro de banheiro", "Quanto espalha", "Ondas do vidro"),
            B(25, "Quadradinhos", "Blocos de jogo antigo", "Tamanho dos blocos"),
            B(26, "Sonho", "Um véu claro e macio por cima", "Quanto espalha", "Claridade", null, FilterArea.Whole),
            B(27, "Pintura a óleo", "Pinceladas no lugar dos detalhes", "Tamanho do pincel", "Cor viva", null, FilterArea.Whole),

            C(40, "Preto e branco", "Tira a cor", "Contraste", null, 0xFFFFFF, FilterArea.Back, 1f),
            C(41, "Banho de cor", "Uma cor só, com a luz e a sombra da foto", "Claridade", "Cor", 0xE53935, FilterArea.Back, 0.7f),
            C(42, "Duas cores", "Sombra de uma cor, luz branca", "Onde muda", "Cor da sombra", 0x5B2A86, FilterArea.Whole, 0.9f),
            C(43, "Claro e escuro", "Clareia ou escurece, e muda o contraste", "Contraste", null, 0xFFFFFF, FilterArea.Back, 1f, "Claridade", 0.7f),
            C(44, "Beiras coloridas", "Uma cor que entra pelas beiras da foto", "Até onde entra", "Cor", 0xFF5C9A, FilterArea.Whole, 0.7f)
        };

        private static readonly Dictionary<int, FilterKind> ById = All.ToDictionary(k => k.id);
        public static FilterKind Of(int id) => ById.TryGetValue(id, out var k) ? k : null;
    }

    /// <summary>Uma pilha pronta, para começar com um clique.</summary>
    internal sealed class FilterMix {
        public string name, note;
        public Func<FilterLayer[]> make;

        private static FilterLayer L(int kind, FilterArea area, float power, float size = 0.5f, float more = -1f, int color = -1, int blend = -1, float turn = -1f) {
            var l = FilterKind.Of(kind).New();
            (l.area, l.power, l.size) = ((int)area, power, size);
            if (more >= 0f) l.more = more;
            if (color >= 0) l.tint = new Tint(color);
            if (blend >= 0) l.blend = blend;
            if (turn >= 0f) l.turn = turn;
            return l;
        }

        private const FilterArea Whole = FilterArea.Whole, Back = FilterArea.Back, Person = FilterArea.Person;

        public static readonly FilterMix[] All = {
            new FilterMix { name = "Só você em cor", note = "Fundo preto e branco, um pouco mais escuro", make = () => new[] { L(40, Back, 1f), L(43, Back, 1f, 0.38f) } },
            new FilterMix { name = "Fundo de sonho", note = "Fundo macio com glitter", make = () => new[] { L(20, Back, 1f, 0.45f), L(8, Back, 0.9f, 0.55f, 0.5f) } },
            new FilterMix { name = "Boneca metálica", note = "Arco-íris e glitter só no personagem", make = () => new[] { L(9, Person, 0.55f), L(8, Person, 0.7f, 0.35f, 0.4f) } },
            new FilterMix { name = "Página de mangá", note = "Preto e branco, hachura e pontos", make = () => new[] { L(40, Whole, 1f, 0.5f, 0.65f), L(5, Back, 0.6f, 0.4f), L(6, Person, 0.45f, 0.4f) } },
            new FilterMix { name = "Quadro pintado", note = "Pinceladas e tecido na foto toda", make = () => new[] { L(27, Whole, 1f, 0.45f), L(1, Whole, 0.4f, 0.4f) } },
            new FilterMix { name = "Pôster rasgado", note = "Papel amassado, manchas e cor lavada", make = () => new[] { L(43, Whole, 1f, 0.55f, 0.4f), L(2, Whole, 0.7f), L(7, Back, 0.7f) } },
            new FilterMix { name = "Atrás do vidro", note = "Fundo de vidro fosco com gotas", make = () => new[] { L(24, Back, 1f, 0.55f), L(14, Back, 0.9f) } },
            new FilterMix { name = "Velocidade", note = "Fundo riscado e beiras vermelhas", make = () => new[] { L(22, Back, 1f, 0.6f), L(44, Whole, 0.6f, 0.5f, 0.45f, 0xE53935) } },
            new FilterMix { name = "Filme caseiro", note = "Riscos, poeira e grão", make = () => new[] { L(43, Whole, 1f, 0.53f, 0.38f), L(3, Whole, 0.6f), L(4, Whole, 0.5f, 0.6f, 0.4f) } },
            new FilterMix { name = "Papel de carta", note = "Fundo rosado com coraçõezinhos", make = () => new[] { L(41, Back, 0.55f, 0.5f, 0.65f, 0xFFA6CB), L(13, Back, 0.6f, 0.5f, 0.45f, 0xFFFFFF) } }
        };

        public void Set(PhotoFinish f) => f.layers = make().ToList();
        public bool On(PhotoFinish f) {
            var mine = make();
            return f.layers.Count == mine.Length && !mine.Where((l, i) => JsonUtility.ToJson(l) != JsonUtility.ToJson(f.layers[i])).Any();
        }
    }

    /// <summary>O que se faz com a pilha. O Modo foto e o Estúdio usam as mesmas contas.</summary>
    internal static class FilterStack {
        /// <summary>Cada um custa um desenho da foto inteira.</summary>
        public const int Most = 8;

        public static bool Full(PhotoFinish f) => f.layers.Count >= Most;
        public static bool Has(PhotoFinish f, FilterKind k) => f.layers.Exists(l => l.kind == k.id);

        /// <summary>Põe por cima dos outros. Devolve o lugar dele, ou -1 com a pilha cheia.</summary>
        public static int Add(PhotoFinish f, FilterKind k) {
            if (Full(f)) return -1;
            f.layers.Add(k.New());
            return f.layers.Count - 1;
        }

        /// <summary>Tira o de cima deste tipo.</summary>
        public static void Drop(PhotoFinish f, FilterKind k) {
            var at = f.layers.FindLastIndex(l => l.kind == k.id);
            if (at >= 0) f.layers.RemoveAt(at);
        }

        /// <summary>Leva um lugar para cima ou para baixo e devolve onde ficou.</summary>
        public static int Move(PhotoFinish f, int at, int by) {
            var to = Mathf.Clamp(at + by, 0, f.layers.Count - 1);
            if (at < 0 || at >= f.layers.Count || to == at) return at;
            var l = f.layers[at];
            f.layers.RemoveAt(at);
            f.layers.Insert(to, l);
            return to;
        }

        public static string Named(FilterLayer l) => l.Kind == null ? "?" : l.Kind.name;
    }

    /// <summary>Desenha a pilha. Sem filtro nela ninguém o chama.</summary>
    internal sealed class StackLens : IDisposable {
        private readonly Material _paint = new Material(Shader.Find("Hidden/GodArtz/Forge/Layers")) { hideFlags = HideFlags.HideAndDontSave };

        /// <param name="mask">Onde há alguém na foto. Null: não foi medido, e quem depende dele não aparece.</param>
        /// <param name="split">Até onde, da esquerda, a foto fica como estava, para comparar.</param>
        /// <param name="bars">A altura das barras de cinema: nada passa por cima delas.</param>
        public void Lay(RenderTexture from, RenderTexture to, PhotoFinish f, RenderTexture mask, float split, float bars) {
            var last = f.layers.FindLastIndex(l => Paints(l, mask));
            if (last < 0) { Graphics.Blit(from, to); return; }
            _paint.SetTexture("_Mask", mask != null ? mask : (Texture)Texture2D.blackTexture);
            _paint.SetFloat("_Aspect", from.width / (float)from.height);
            _paint.SetFloat("_Split", split);
            _paint.SetFloat("_Bars", bars);
            var now = from;
            for (var i = 0; i <= last; i++) {
                var l = f.layers[i];
                if (!Paints(l, mask)) continue;
                var next = i == last ? to : RenderTexture.GetTemporary(from.width, from.height, 0, RenderTextureFormat.DefaultHDR);
                var k = l.Kind;
                _paint.SetVector("_Set", new Vector4(l.power, l.size, l.more, l.turn * Mathf.Deg2Rad));
                _paint.SetVector("_What", new Vector4(l.kind, l.area, l.blend, 0f));
                // As contas são feitas na cor que se vê, não na luz.
                _paint.SetVector("_Tint", (Vector4)l.tint.Rgb);
                Graphics.Blit(now, next, _paint, k.shelf);
                if (now != from) RenderTexture.ReleaseTemporary(now);
                now = next;
            }
        }

        private static bool Paints(FilterLayer l, RenderTexture mask) => l.Shows && (l.area == (int)FilterArea.Whole || mask != null);

        public void Dispose() => Gone.Drop(_paint);
    }
}
