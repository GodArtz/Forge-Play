using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    public enum ThumbKind { Frame, Band, Shape, Sticker, Mark, Text, Badge, Face, Picture }

    /// <summary>Uma peça por cima da foto. Medidas numa folha de 1600 × 1200, com o ponto no meio da peça.</summary>
    [Serializable]
    public sealed class ThumbPiece {
        public ThumbKind kind;
        public int style;
        public float x = 800f, y = 600f, size = 1f, wide = 1f, tall = 1f, turn, alpha = 1f, thick = 1f, edge, shade;
        public Color a = Color.white, b = Color.black, rim = Color.black, dark = Color.black;
        public bool flip, hidden;
        /// <summary>Travada: não se escolhe na foto, não muda, não some e fica quando o modelo troca.</summary>
        public bool locked;
        /// <summary>Posta à mão, e não por um modelo; e já confirmada, para passar de um preset ao outro.</summary>
        public bool mine, kept;
        public string text = "";
        /// <summary>Nos selos, qual é. Nos textos, "nome" e "linha" passam de um modelo para o outro.</summary>
        public string id = "";
        /// <summary>A letra de um selo; -1 é a dele. Num texto a letra é o estilo.</summary>
        public int font = -1;
        /// <summary>Num texto de várias linhas: ao centro, à esquerda ou à direita, e o vão entre elas.</summary>
        public int align;
        public float line = 1f;
        /// <summary>O que do corpo passa por cima desta peça. Zero: nada. Ver BodyOver.</summary>
        public int over;
        /// <summary>Segue a pose, a partir do lugar de origem; e já foi posta à mão num lugar.</summary>
        public bool auto, put;
        public ThumbHome home;
        /// <summary>Numa moldura do 3D interativo, qual é e a ordem da peça nela.</summary>
        public string pop = "";
        public List<ThumbSpan> spans = new List<ThumbSpan>();
        /// <summary>De quem é o rosto em que ela está presa, a partir de 1. Zero: solta na foto.</summary>
        public int face;
        /// <summary>O lugar nesse rosto. Com ele, lugar, tamanho e giro acima são refeitos a cada foto.</summary>
        public ThumbStick stick;
        /// <summary>O rosto virou ou saiu da foto: 1 é sumida.</summary>
        [NonSerialized] internal float away;
        /// <summary>Muda quando o desenho precisa ser refeito; mover e girar não precisam.</summary>
        [NonSerialized] internal int stamp;

        /// <summary>Outra igual, para fazer contas. Os trechos são os mesmos.</summary>
        internal ThumbPiece Copy() => (ThumbPiece)MemberwiseClone();

        public string Title {
            get {
                if (kind == ThumbKind.Text) return text.Trim() == "" ? "Texto vazio" : text.Length > 60 ? text.Substring(0, 60).Replace('\n', ' ') + "…" : text.Replace('\n', ' ');
                if (kind == ThumbKind.Badge) return "Selo " + text;
                if (kind == ThumbKind.Picture) return "Imagem " + ThumbPictures.NameOf(id);
                return (kind == ThumbKind.Frame ? "Moldura " : kind == ThumbKind.Mark ? "Marca " : "") + ThumbArt.Names(kind)[Mathf.Clamp(style, 0, ThumbArt.Names(kind).Length - 1)];
            }
        }
    }

    /// <summary>
    /// O editor de thumbnail: as peças em camadas, da de trás para a da frente, e tudo o que se faz com elas.
    /// Fica guardado neste computador, por projeto. Nada vai para a cena nem para o avatar.
    /// </summary>
    public static partial class Thumb {
        [Serializable] private sealed class Sheet { public List<ThumbPiece> pieces = new List<ThumbPiece>(); }
        [Serializable] private sealed class Shelf { public List<Kept> all = new List<Kept>(); }
        [Serializable] internal sealed class Kept { public string name; public string json; [NonSerialized] public List<ThumbPiece> pieces; }

        public const int MaxPieces = 40, MaxKept = 12;
        private const string Key = "GodArtz.Forge.Play.Thumb", KeptKey = Key + "Kept", OnKey = Key + "On", LookKey = Key + "Badge";
        private const int MostUndo = 40;

        public static readonly (string name, Color color)[] Paints = {
            ("Branco", Color.white), ("Preto", new Color(0.04f, 0.04f, 0.05f)), ("Cinza", new Color(0.5f, 0.5f, 0.54f)), ("Vermelho", new Color(0.9f, 0.16f, 0.17f)), ("Laranja", new Color(1f, 0.5f, 0.1f)), ("Dourado", new Color(1f, 0.8f, 0.2f)),
            ("Verde", new Color(0.3f, 0.85f, 0.4f)), ("Ciano", new Color(0.15f, 0.9f, 0.95f)), ("Azul", new Color(0.2f, 0.42f, 0.98f)), ("Violeta", new Color(0.55f, 0.28f, 0.95f)), ("Rosa", new Color(1f, 0.4f, 0.7f)), ("Rosa claro", new Color(1f, 0.82f, 0.9f))
        };
        /// <summary>Letras que vêm com o Windows. A que faltar é trocada pela comum.</summary>
        public static readonly string[] Fonts = { "Impact", "Arial Black", "Bahnschrift", "Segoe UI", "Georgia", "Comic Sans MS", "Segoe Print", "Segoe Script", "Consolas",
            "Bebas Neue", "Bowlby One", "Black Ops One", "Russo One", "Bungee", "Bangers", "Lilita One", "Bubblegum Sans", "Chango", "Gochi Hand", "Pacifico", "Kaushan Script", "Great Vibes",
            "Sedgwick Ave Display", "Abril Fatface", "Cinzel Decorative", "Poiret One", "Limelight", "Audiowide", "Press Start 2P", "VT323", "Rubik Glitch", "Creepster", "Rye", "UnifrakturCook" };
        /// <summary>Até aqui, as letras são do Windows. As outras vêm com o Forge, na pasta Fontes.</summary>
        public const int OwnFonts = 9;
        /// <summary>A letra que vem com o Forge, pelo nome.</summary>
        internal static Func<string, Font> FontFile;
        /// <summary>As letras por jeito, na ordem em que os quadros aparecem.</summary>
        public static readonly (string name, int[] fonts)[] FontShelves = { ("Fortes", new[] { 0, 1, 2, 9, 10, 11, 12, 13, 14 }), ("Elegantes", new[] { 4, 3, 23, 24, 25, 26 }), ("Fofas", new[] { 5, 15, 16, 17, 18 }), ("À mão", new[] { 6, 7, 19, 20, 21, 22 }), ("Digitais", new[] { 8, 27, 28, 29, 30 }), ("Temáticas", new[] { 31, 32, 33 }) };
        public static readonly string[] BadgeStyles = { "Pílula", "Só ícone", "Cartão", "Contorno" };
        public static readonly string[] Rows = { "Embaixo", "Em cima", "À esquerda", "À direita" };
        public static readonly string[] Inks = { "Cor 1", "Cor 2", "Contorno", "Sombra" };

        private static List<ThumbPiece> _pieces;
        private static List<Kept> _kept;
        private static readonly List<string> Past = new List<string>(), Next = new List<string>();
        private static string _what;
        private static float _when;
        private static int _count;

        public static IReadOnlyList<ThumbPiece> Pieces => _pieces ??= Load();
        /// <summary>Muda a cada alteração de qualquer peça.</summary>
        public static int Version { get; private set; }
        /// <summary>Desenha de novo sem mudar nada: os selos falam o idioma escolhido.</summary>
        internal static void Redraw() => Version++;
        /// <summary>As peças saem na foto.</summary>
        public static bool On {
            get => _lent ? _lentOn : PlayerPrefs.GetInt(OnKey, 0) != 0;
            set {
                if (On == value) return;
                if (_lent) { Touched?.Invoke(null); _lentOn = value; } else PlayerPrefs.SetInt(OnKey, value ? 1 : 0);
                Version++;
            }
        }
        private static bool _guides = true;
        /// <summary>As linhas de área segura, que só existem na tela.</summary>
        public static bool Guides { get => _guides; set { _guides = value; Version++; } }
        private static bool _ruled = true;
        /// <summary>A ferramenta aberta é a que usa essas linhas.</summary>
        internal static bool Ruled { get => _ruled; set { if (_ruled == value) return; _ruled = value; Version++; } }
        private static bool _editing;
        /// <summary>O painel do editor está aberto: a foto mostra a seleção e deixa arrastar as peças.</summary>
        public static bool Editing { get => _editing; internal set { if (_editing == value) return; _editing = value; Writing = false; Version++; } }
        /// <summary>O teclado escreve no texto escolhido.</summary>
        public static bool Writing { get; private set; }
        /// <summary>Qual cor da peça os botões de cor mudam.</summary>
        public static int Ink { get; set; }
        public static bool CanUndo => Past.Count > 0;
        public static bool CanRedo => Next.Count > 0;
        public static int BadgeStyle {
            get => _lent ? _lentLook : PlayerPrefs.GetInt(LookKey, 0);
            private set { if (_lent) _lentLook = value; else PlayerPrefs.SetInt(LookKey, value); }
        }

        // Emprestada ao Modo foto: as peças são as da foto dele, e a folha guardada do estúdio não muda.
        private static bool _lent, _lentOn;
        private static int _lentLook;
        internal static bool Lent => _lent;
        /// <summary>O que está sendo mudado aos poucos, ou null.</summary>
        internal static string Doing => _what;

        /// <summary>Passa a mostrar estas peças, sem guardar nada. GiveBack devolve a folha do estúdio.</summary>
        internal static void Lend(string json, bool on) {
            var at = _lent ? Marked() : Array.Empty<int>();
            if (!_lent) _lentLook = 0;
            _lent = true;
            _lentOn = on;
            _pieces = Read(string.IsNullOrEmpty(json) ? "{}" : json);
            var badge = _pieces.Find(p => p.kind == ThumbKind.Badge);
            if (badge != null) _lentLook = badge.style;
            Past.Clear();
            Next.Clear();
            Remark(at);
            Writing = false;
            _what = null;
            (_laidFor, _glide) = (null, null);
            Version++;
        }

        internal static void GiveBack() { if (_lent) Clear(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() {
            _lent = false;
            _pieces = null;
            _kept = null;
            Touched = null;
            Past.Clear();
            Next.Clear();
            Selected = null;
            _editing = Writing = false;
            _guides = true;
            Ink = 0;
            _what = null;
            (_faces, Ask, Person) = (Array.Empty<FaceSpot>(), null, 1);
            Version++;
        }

        // Guardar --------------------------------------------------------------------------

        internal static List<ThumbPiece> Read(string json) {
            try {
                var all = JsonUtility.FromJson<Sheet>(json)?.pieces ?? new List<ThumbPiece>();
                foreach (var p in all) { p.stamp = ++_count; p.text ??= ""; p.pop ??= ""; p.spans ??= new List<ThumbSpan>(); }
                return all;
            } catch (ArgumentException) { return new List<ThumbPiece>(); }
        }

        private static List<ThumbPiece> Load() => Read(PlayerPrefs.GetString(Key, "{}"));
        private static string Write(IEnumerable<ThumbPiece> all) => JsonUtility.ToJson(new Sheet { pieces = all.Select(Filed).ToList() });
        /// <summary>Guarda quando o teste para ou quando uma alteração termina.</summary>
        internal static string Snapshot() => Write(Pieces);
        /// <summary>Volta a um momento guardado. Desfazer também desfaz isto.</summary>
        internal static void Recall(string json) {
            Before(null);
            _pieces = Read(json);
            Selected = null;
            Writing = false;
            Changed();
            Store();
        }

        private static bool _trying;

        /// <summary>Mostra uma peça, ou um par, sem pôr na foto. A moldura entra no lugar da que está. Chamar o que volta tira.</summary>
        internal static Action Peek(params ThumbPiece[] made) {
            var p = made[0];
            var (was, on, chosen) = (Pieces as List<ThumbPiece>, On, Selected);
            // Desligada, o que estava na folha não aparece nem na experiência.
            var all = on ? was.Where(q => p.kind != ThumbKind.Frame || q.kind != ThumbKind.Frame).ToList() : new List<ThumbPiece>();
            foreach (var m in made) m.stamp = ++_count;
            if (p.kind == ThumbKind.Frame) all.Insert(0, p); else all.AddRange(made);
            _trying = true;
            _pieces = all;
            Selected = null;
            if (!on) PlayerPrefs.SetInt(OnKey, 1);
            Version++;
            return () => {
                _trying = false;
                _pieces = was;
                Selected = chosen;
                if (!on) PlayerPrefs.SetInt(OnKey, 0);
                Version++;
            };
        }

        /// <summary>Tira tudo, sem nada para desfazer. Os modelos guardados ficam.</summary>
        internal static void Restart() {
            _pieces = new List<ThumbPiece>();
            Past.Clear();
            Next.Clear();
            Selected = null;
            Writing = false;
            On = false;
            Version++;
            Store();
        }

        internal static void RemoveKinds(params ThumbKind[] kinds) {
            if (!Pieces.Any(p => kinds.Contains(p.kind) && !p.locked)) return;
            Before(null);
            _pieces.RemoveAll(p => kinds.Contains(p.kind) && !p.locked);
            if (Selected != null && !_pieces.Contains(Selected)) Selected = null;
            Writing = false;
            Changed();
            Store();
        }

        /// <summary>As peças que você pôs passam a ficar quando o preset muda.</summary>
        internal static void KeepMine() { foreach (var p in Pieces) if (p.mine) p.kept = true; Store(); }

        /// <param name="all">Falso: só as confirmadas.</param>
        internal static List<ThumbPiece> Own(bool all) => Pieces.Where(p => p.mine && (all || p.kept) && (p.kind == ThumbKind.Sticker || p.kind == ThumbKind.Mark || p.kind == ThumbKind.Shape || p.kind == ThumbKind.Face || p.kind == ThumbKind.Picture || p.kind == ThumbKind.Text && p.id == "")).ToList();

        /// <summary>De volta por cima da moldura nova, sem outro passo para desfazer.</summary>
        internal static void PutBack(List<ThumbPiece> own) {
            var gone = own.Where(p => !Pieces.Contains(p)).ToList();
            if (gone.Count == 0) return;
            _pieces.AddRange(gone.Take(MaxPieces - _pieces.Count));
            Changed();
            Store();
        }

        internal static void Store() { if (_pieces != null && !_trying && !_lent) PlayerPrefs.SetString(Key, Write(_pieces)); }

        /// <summary>Antes de mudar: o que se faz de uma vez só, como arrastar uma barra, volta de uma vez só.</summary>
        internal static Action<string> Touched;
        private static void Before(string what) {
            var again = what != null && what == _what && Time.unscaledTime - _when < 1.2f;
            _what = what;
            _when = Time.unscaledTime;
            if (again) return;
            Touched?.Invoke(what);
            Past.Add(Write(Pieces));
            if (Past.Count > MostUndo) Past.RemoveAt(0);
            Next.Clear();
        }

        private static void Changed(ThumbPiece redraw = null) {
            if (redraw != null) redraw.stamp = ++_count;
            Sort();
            Version++;
        }

        /// <summary>Muda as cores de todas de uma vez. Quem muda diz se mudou alguma coisa.</summary>
        internal static void Recolor(Func<List<ThumbPiece>, bool> change) {
            // A mudança é feita numa cópia: sem nada a mudar, não nasce um passo de Desfazer.
            var was = Snapshot();
            var now = Read(was);
            if (!change(now)) return;
            var old = Read(was);
            for (var i = 0; i < now.Count && i < old.Count; i++) if (old[i].locked) now[i] = old[i];
            if (Write(now) == was) return;
            var at = Marked();
            Before(null);
            _pieces = now;
            Remark(at);
            Changed();
            Store();
        }

        public static void Undo() => Step(Past, Next);
        public static void Redo() => Step(Next, Past);

        private static void Step(List<string> from, List<string> to) {
            if (from.Count == 0) return;
            var at = Marked();
            to.Add(Write(Pieces));
            _pieces = Read(from[from.Count - 1]);
            from.RemoveAt(from.Count - 1);
            Remark(at);
            Writing = false;
            _what = null;
            (_laidFor, _glide) = (null, null);
            Changed();
            Store();
        }

        // Peças ----------------------------------------------------------------------------

        public static void Select(ThumbPiece p) {
            if (Selected == p && !Grouped) return;
            Selected = p;
            Writing = false;
            Version++;
        }

        private static ThumbPiece Put(ThumbPiece p, bool behind = false) {
            if (Pieces.Count >= MaxPieces) {
                PlaySession.Current?.Walk?.Tell($"Cabem até {MaxPieces} peças. Apague uma para pôr outra");
                return null;
            }
            Before(null);
            p.stamp = ++_count;
            p.mine = true;
            // Um texto ou selo novo procura espaço sozinho; um desenho espera você arrastar.
            p.auto = p.kind == ThumbKind.Text || p.kind == ThumbKind.Badge;
            // Os selos ficam juntos: um novo não sai da fila que você arrumou.
            if (p.kind == ThumbKind.Badge && _pieces.Any(q => q.kind == ThumbKind.Badge && q.put)) Mine_(p);
            Home(p);
            // A moldura nova fica atrás do que já está escrito.
            if (behind) _pieces.Insert(0, p); else _pieces.Add(p);
            On = true;
            Select(p);
            Changed();
            Store();
            return p;
        }

        /// <summary>Uma peça nova no meio da foto. Moldura só existe uma: clicar em outra troca.</summary>
        public static void Add(ThumbKind kind, int style) {
            var old = kind == ThumbKind.Frame ? Pieces.FirstOrDefault(p => p.kind == ThumbKind.Frame) : null;
            if (old != null) {
                if (old.locked) return;
                if (old.style == style) { Remove(old); return; }
                Before(null);
                old.style = style;
                // Outra moldura já não é a do 3D interativo.
                (old.auto, old.pop) = (false, "");
                On = true;
                Select(old);
                Changed(old);
                Store();
                return;
            }
            var n = New(kind, style);
            if (kind == ThumbKind.Band) {
                if (style == 3) n.y = 940f;
                if (style == 4) n.y = 260f;
                if (style == 5) n.x = 320f;
                if (style == 6) n.x = 1280f;
                if (style < 3 || style > 6) n.y = 980f;
            }
            Put(n, kind == ThumbKind.Frame || kind == ThumbKind.Band && style >= 3 && style <= 6);
        }

        internal static ThumbPiece New(ThumbKind kind, int style) {
            var red = Paints[3].color;
            var p = new ThumbPiece { kind = kind, style = style, a = red, b = Color.white };
            if (kind == ThumbKind.Frame) { p.a = style == 4 ? Color.white : style == 7 ? Paints[1].color : red; p.b = style == 7 ? red : Color.white; }
            if (kind == ThumbKind.Band && (style >= 3 && style <= 7)) { p.a = Paints[1].color; p.b = red; p.alpha = style == 7 ? 0.8f : 0.9f; }
            if (kind == ThumbKind.Sticker) {
                p.a = style == 0 || style == 1 || style == 4 ? Paints[5].color : style == 2 || style == 8 ? Paints[10].color : style == 6 ? Paints[4].color : Color.white;
                p.b = style == 6 ? Paints[5].color : style == 8 ? Paints[5].color : style == 2 ? red : style == 10 ? red : style == 9 || style == 11 || style == 3 ? Paints[1].color : Color.white;
                p.shade = 0.4f;
            }
            if (kind == ThumbKind.Face) {
                var f = ThumbFaces.Of(style);
                (p.a, p.b, p.turn) = (f.a, f.b, f.turn);
                // A mão na frente do rosto também passa na frente do que está nele.
                if (f.way == ThumbWay.Skin) p.over = BodyOver.Arms;
            }
            if (kind == ThumbKind.Picture) p.a = Color.white;
            if (kind == ThumbKind.Mark) { p.shade = style == 7 ? 0f : 0.4f; if (style == 7) p.a = Paints[5].color; if (style == 5) p.a = Paints[6].color; }
            if (kind == ThumbKind.Text) { p.a = Color.white; p.rim = Paints[1].color; p.edge = 0.5f; p.shade = 0.5f; p.text = Tx.T("Texto"); }
            if (kind == ThumbKind.Badge) { p.a = Paints[1].color; p.b = Color.white; p.rim = red; p.shade = 0.35f; }
            return p;
        }

        public static void AddText(string id = "", string text = "Texto", int font = 0) {
            var p = New(ThumbKind.Text, font);
            p.text = text;
            p.id = id;
            p.y = 1000f;
            p.edge = 0.5f;
            if (Put(p) != null) Writing = id == "";
        }

        public static void Remove(ThumbPiece p) {
            if (p == null || p.locked || !Pieces.Contains(p)) return;
            Before(null);
            _pieces.Remove(p);
            if (Selected == p) { Selected = null; Writing = false; } else Others.Remove(p);
            Changed();
            Store();
        }

        public static void RemoveAll() {
            if (Pieces.Count == 0) return;
            Before(null);
            _pieces.Clear();
            Selected = null;
            Writing = false;
            Changed();
            Store();
        }

        /// <summary>Muda a peça escolhida, ou o grupo inteiro. As mudanças seguidas de mesmo nome se desfazem juntas.</summary>
        /// <param name="redraw">Falso quando só o lugar mudou.</param>
        public static void Edit(string what, Action<ThumbPiece> change, bool redraw = true, ThumbPiece of = null) {
            var all = of != null ? new[] { of } : Chosen.Where(p => !p.locked).ToArray();
            if (all.Length == 0) return;
            Before(what);
            foreach (var p in all) {
                var was = ThumbHome.Of(p);
                if (p.face > 0) Loosen(p);
                change(p);
                if (p.face > 0) Fasten(p, p.x != was.x || p.y != was.y);
                // Num texto, a largura é o espaço das letras: não tira a peça do lugar.
                if (p.kind == ThumbKind.Text) was.wide = p.wide;
                // Trocar o desenho ou virar também não.
                if (was.flip != p.flip) p.home.flip = !p.home.flip;
                (was.style, was.flip) = (p.style, p.flip);
                if (!was.Near(ThumbHome.Of(p))) Mine_(p);
                if (redraw) p.stamp = ++_count;
            }
            Changed();
        }

        public static void Hide(ThumbPiece p) => Edit(null, q => q.hidden = !q.hidden, false, p);
        public static void Lock(ThumbPiece p) => Edit(null, q => q.locked = !q.locked, false, p);

        /// <summary>Muda a ordem: 0 é a de trás de todas.</summary>
        public static void Move(ThumbPiece p, int to) {
            var at = p == null ? -1 : _pieces.IndexOf(p);
            to = Mathf.Clamp(to, 0, Pieces.Count - 1);
            if (at < 0 || at == to) return;
            Before(null);
            _pieces.RemoveAt(at);
            _pieces.Insert(to, p);
            Changed();
            Store();
        }

        public static void Flip() => Edit(null, p => p.flip = !p.flip, false);

        public static Color InkOf(ThumbPiece p, int ink) => ink == 0 ? p.a : ink == 1 ? p.b : ink == 2 ? p.rim : p.dark;
        /// <summary>A escolha de uma cor também liga o contorno ou a sombra que estava em zero.</summary>
        public static void Paint(Color c, int? ink = null) {
            var i = ink ?? Ink;
            Edit("cor" + i, p => {
                if (Worded(p) && i == LetterInk(p)) Even(p, s => s.inked = false);
                if (i == 0) p.a = c;
                else if (i == 1) p.b = c;
                else if (i == 2) { p.rim = c; if (p.edge <= 0f) p.edge = 0.5f; }
                else { p.dark = c; if (p.shade <= 0f) p.shade = 0.5f; }
            });
        }


        // Barras ----------------------------------------------------------------------------

        private static Knob Bar(string name, string unit, float min, float max, float normal, float step, Func<ThumbPiece, float> get, Action<ThumbPiece, float> set, string tip, bool redraw = true) => new Knob {
            name = name, unit = unit, min = min, max = max, normal = normal, step = step, tip = tip, get = () => Selected == null ? normal : get(Selected), set = v => { if (Chosen.Any(p => !Mathf.Approximately(get(p), v))) Edit(name, p => set(p, v), redraw); }
        };

        private static readonly Knob
            Scale = new Knob { name = "Tamanho", unit = "×", min = MinSize, max = MaxSize, normal = 1f, step = 0.05f, tip = "Também com a roda, em cima da peça. Num grupo, todas mudam na mesma proporção", get = () => Selected == null ? 1f : Scaled(Selected), set = v => { if (Selected != null) Resize(v); } },
            Turn = Bar("Giro", "°", -180f, 180f, 0f, 1f, Turned, (p, v) => p.turn = v, "Também pela bolinha acima da peça", false),
            Glass = Bar("Opacidade", "", 0.05f, 1f, 1f, 0.05f, p => p.alpha, (p, v) => p.alpha = v, "Menor deixa a foto aparecer", false),
            Rim = Bar("Contorno", "", 0f, 1f, 0f, 0.05f, p => p.edge, (p, v) => p.edge = v, "Grossura da linha em volta"),
            Shade = Bar("Sombra", "", 0f, 1f, 0f, 0.05f, p => p.shade, (p, v) => p.shade = v, "Separa a peça do fundo"),
            Wide = Bar("Largura", "×", 0.3f, 4f, 1f, 0.05f, Widened, (p, v) => p.wide = v, "Estica só para os lados"),
            Tall = Bar("Altura", "×", 0.3f, 4f, 1f, 0.05f, Raised, (p, v) => p.tall = v, "Estica só para cima e para baixo"),
            Thick = Bar("Grossura", "×", 0.3f, 3f, 1f, 0.05f, p => p.thick, (p, v) => p.thick = v, "Quanto a moldura entra na foto"),
            Space = Bar("Espaço das letras", "×", 0.3f, 4f, 1f, 0.05f, Widened, (p, v) => p.wide = v, "Maior afasta uma letra da outra"),
            Lines = Bar("Espaço das linhas", "×", 0.5f, 2.5f, 1f, 0.05f, p => p.line, (p, v) => p.line = v, "Só num texto de mais de uma linha");
        private static readonly Knob[]
            OfFrame = { Thick, Scale, Glass, Rim, Shade, Turn }, OfText = { Scale, Rim, Shade, Turn, Space, Lines, Glass },
            OfBadge = { Scale, Rim, Shade, Turn, Glass }, OfMany = { Scale, Rim, Shade, Turn, Glass }, OfArt = { Scale, Turn, Wide, Tall, Rim, Shade, Glass };

        /// <summary>As barras que fazem sentido para a peça escolhida.</summary>
        public static Knob[] Knobs => Selected == null ? Array.Empty<Knob>() : Grouped && Others.Any(p => Family(p) != Family(Selected)) ? OfMany : Selected.kind == ThumbKind.Frame ? OfFrame : Selected.kind == ThumbKind.Text ? OfText : Selected.kind == ThumbKind.Badge ? OfBadge : OfArt;

        private static int Family(ThumbPiece p) => p.kind == ThumbKind.Frame ? 0 : p.kind == ThumbKind.Text ? 1 : p.kind == ThumbKind.Badge ? 2 : 3;

        // Teclado ---------------------------------------------------------------------------

        public static void Write(bool on) => Writing = on && Selected != null && (Selected.kind == ThumbKind.Text || Selected.kind == ThumbKind.Badge);

        internal static void Type(in PlayInput input) {
            if (Selected == null || input.escape) { Writing = false; Store(); return; }
            var text = Selected.text;
            if (input.paste) text += (GUIUtility.systemCopyBuffer ?? "").Replace("\r", "").Replace("\n", " ").Trim();
            foreach (var c in input.typed ?? "") {
                if (c == '\b') { if (text.Length > 0) text = text.Substring(0, text.Length - 1); }
                else if (c == '\n' || c == '\r') { Writing = false; break; }
                else if (!char.IsControl(c)) text += c;
            }
            // Um texto comprido, feito no Modo foto, não é cortado aqui.
            var most = Mathf.Max(60, Selected.text.Length);
            if (text.Length > most) text = text.Substring(0, most);
            if (text != Selected.text) Say(text);
            if (!Writing) Store();
        }

        // Selos -----------------------------------------------------------------------------

        public static bool HasBadge(string id) => Pieces.Any(p => p.kind == ThumbKind.Badge && p.id == id);

        /// <summary>Põe ou tira um selo da foto, tenha sido achado ou não.</summary>
        public static void Badge(string id) {
            var old = Pieces.FirstOrDefault(p => p.kind == ThumbKind.Badge && p.id == id);
            if (old != null) Remove(old);
            else Put(BadgeOf(id));
            Line(null, _row);
        }

        private static ThumbPiece BadgeOf(string id) {
            var p = New(ThumbKind.Badge, BadgeStyle);
            p.id = id;
            p.text = Tx.T(AvatarTraits.All.First(t => t.id == id).name);
            // O selo novo copia a cara dos que já estão na foto.
            var like = Pieces.LastOrDefault(q => q.kind == ThumbKind.Badge);
            if (like != null) { p.style = like.style; p.size = like.size; p.a = like.a; p.b = like.b; p.rim = like.rim; p.edge = like.edge; p.shade = like.shade; p.dark = like.dark; p.alpha = like.alpha; p.font = like.font; }
            return p;
        }

        /// <summary>Só os achados no avatar, em fila.</summary>
        public static void FoundOnly() {
            Before(null);
            _pieces.RemoveAll(p => p.kind == ThumbKind.Badge && !p.locked && !AvatarTraits.Has(p.id));
            foreach (var t in AvatarTraits.All)
                if (AvatarTraits.Has(t.id) && !HasBadge(t.id) && _pieces.Count < MaxPieces) { var p = BadgeOf(t.id); p.auto = true; p.stamp = ++_count; _pieces.Add(p); }
            if (Selected != null && !_pieces.Contains(Selected)) Selected = null;
            On = true;
            Line(null, _row);
            Changed();
            Store();
        }

        private static int _row;
        public static int Row => _row;

        /// <summary>Enfileira os selos numa borda, dentro da área segura.</summary>
        public static void LineUp(int row) { Before(null); Line(null, row); foreach (var p in Pieces) if (p.kind == ThumbKind.Badge && !p.locked) Mine_(p); Changed(); Store(); }

        public static void StyleBadges(int style) {
            Before(null);
            BadgeStyle = style;
            foreach (var p in Pieces) if (p.kind == ThumbKind.Badge && !p.locked) { p.style = style; p.stamp = ++_count; }
            Line(null, _row);
            Changed();
            Store();
        }

        /// <summary>A cor da peça escolhida vai para todos os selos.</summary>
        public static void MatchBadges() {
            if (Selected == null || Selected.kind != ThumbKind.Badge) return;
            Before(null);
            foreach (var p in Pieces) if (p.kind == ThumbKind.Badge && p != Selected && !p.locked) {
                p.a = Selected.a; p.b = Selected.b; p.rim = Selected.rim; p.dark = Selected.dark; p.edge = Selected.edge; p.shade = Selected.shade; p.size = Selected.size; p.alpha = Selected.alpha; p.font = Selected.font;
                p.stamp = ++_count;
            }
            Line(null, _row);
            Changed();
            Store();
        }

        internal static Vector2 BadgeSize(ThumbPiece p) {
            var letters = ThumbView.Letters(p);
            var s = p.style == 1 ? new Vector2(92f, 92f) : p.style == 2 ? new Vector2(Mathf.Max(132f, letters * 0.72f + 28f), 132f) : new Vector2(letters + 104f, 72f);
            return s * p.size;
        }

        private static void Line(List<ThumbPiece> of, int row) {
            _row = row;
            var all = (of ?? _pieces).Where(p => p.kind == ThumbKind.Badge && !p.locked).ToList();
            if (all.Count == 0) return;
            const float gap = 16f, edge = 100f;
            if (row >= 2) {
                var y = 600f - (all.Sum(p => BadgeSize(p).y) + gap * (all.Count - 1)) * 0.5f;
                foreach (var p in all) {
                    var s = BadgeSize(p);
                    p.x = row == 2 ? edge + s.x * 0.5f : 1600f - edge - s.x * 0.5f;
                    p.y = y + s.y * 0.5f;
                    p.turn = 0f;
                    y += s.y + gap;
                }
                Homed(all);
                return;
            }
            // O que não cabe numa linha vai para outra, sempre centralizada.
            var lines = new List<List<ThumbPiece>> { new List<ThumbPiece>() };
            var used = 0f;
            foreach (var p in all) {
                var w = BadgeSize(p).x;
                if (used > 0f && used + w > 1600f - edge * 2f) { lines.Add(new List<ThumbPiece>()); used = 0f; }
                lines[lines.Count - 1].Add(p);
                used += w + gap;
            }
            var tall = all.Max(p => BadgeSize(p).y) + gap;
            for (var i = 0; i < lines.Count; i++) {
                var x = 800f - (lines[i].Sum(p => BadgeSize(p).x) + gap * (lines[i].Count - 1)) * 0.5f;
                foreach (var p in lines[i]) {
                    var w = BadgeSize(p).x;
                    p.x = x + w * 0.5f;
                    p.y = row == 0 ? 1100f - (lines.Count - 1 - i) * tall - tall * 0.5f : edge + i * tall + tall * 0.5f;
                    p.turn = 0f;
                    x += w + gap;
                }
            }
            Homed(all);
        }

        // Modelos ---------------------------------------------------------------------------

        internal static IReadOnlyList<Kept> Mine {
            get {
                if (_kept != null) return _kept;
                try { _kept = JsonUtility.FromJson<Shelf>(PlayerPrefs.GetString(KeptKey, "{}"))?.all ?? new List<Kept>(); } catch (ArgumentException) { _kept = new List<Kept>(); }
                foreach (var k in _kept) k.pieces = Read(k.json);
                return _kept;
            }
        }

        public static int KeptVersion { get; private set; }

        /// <summary>Guarda a thumbnail de agora como modelo seu.</summary>
        public static bool Keep(string name = null) {
            if (Pieces.Count == 0 || Mine.Count >= MaxKept) {
                PlaySession.Current?.Walk?.Tell(Pieces.Count == 0 ? "Ponha alguma peça antes de guardar" : $"Cabem até {MaxKept} modelos. Apague um para guardar outro");
                return false;
            }
            var n = Mine.Count + 1;
            while (string.IsNullOrWhiteSpace(name) || _kept.Any(k => k.name == name)) name = "Meu modelo " + n++;
            var json = Write(Pieces);
            _kept.Add(new Kept { name = name, json = json, pieces = Read(json) });
            StoreKept();
            return true;
        }

        public static void Forget(int i) {
            if (i < 0 || i >= Mine.Count) return;
            _kept.RemoveAt(i);
            StoreKept();
        }

        private static void StoreKept() {
            PlayerPrefs.SetString(KeptKey, JsonUtility.ToJson(new Shelf { all = _kept }));
            KeptVersion++;
        }

        public static void UseMine(int i) {
            if (i < 0 || i >= Mine.Count) return;
            var all = Read(Mine[i].json);
            // Um modelo seu fica como você o guardou.
            foreach (var p in all) p.locked = p.auto = false;
            Use(all, false);
        }

        /// <summary>Troca tudo pelo modelo, mantendo o nome que você já escreveu e os selos que você escolheu.</summary>
        /// <summary>Nome comprido encolhe até caber na foto e na faixa em que ele está. Nome curto fica como o modelo pede.</summary>
        internal static void Fit(ThumbPiece p, List<ThumbPiece> all) {
            var wide = ThumbView.Wide(p);
            if (!(wide > 1f)) return;
            // Num canto estreito a margem é menor.
            var edge = Mathf.Min(p.x, ThumbArt.Wide - p.x) < 250f && Mathf.Abs(p.turn) < 45f ? 45f : 90f;
            float turn = p.turn * Mathf.Deg2Rad, c = Mathf.Abs(Mathf.Cos(turn)), s = Mathf.Abs(Mathf.Sin(turn)), room = 1600f;
            if (c > 0.2f) room = Mathf.Min(room, 2f * (Mathf.Min(p.x, ThumbArt.Wide - p.x) - edge) / c);
            if (s > 0.2f) room = Mathf.Min(room, 2f * (Mathf.Min(p.y, ThumbArt.High - p.y) - edge) / s);
            foreach (var b in all) {
                if (b.kind == ThumbKind.Mark && b.style == 7 && new Vector2(b.x - p.x, b.y - p.y).magnitude < 70f) room = Mathf.Min(room, ThumbArt.SizeOf(b.kind, b.style).x * b.size * b.wide * 0.9f);
                if (b.kind != ThumbKind.Band || b.style >= 3 && b.style <= 6 || b.style == 9 || new Vector2(b.x - p.x, b.y - p.y).magnitude > 70f) continue;
                var on = ThumbArt.SizeOf(b.kind, b.style).x * b.size * b.wide;
                room = Mathf.Min(room, on * (b.style == 2 || b.style == 11 ? 0.7f : 0.84f));
            }
            if (wide > room) p.size *= room / wide;
        }

        /// <param name="keep">O que você arrastou também fica, no lugar do parecido do modelo.</param>
        internal static void Use(List<ThumbPiece> all, bool dress, bool keep = false) {
            Before(null);
            foreach (var p in all) {
                p.stamp = ++_count;
                if (p.kind != ThumbKind.Text || p.id == "") continue;
                var mine = Pieces.FirstOrDefault(q => q.kind == ThumbKind.Text && q.id == p.id && q.text != "");
                if (mine != null) { p.text = mine.text; p.spans = mine.spans.Select(s => s.Copy()).ToList(); }
                else if (p.id == "nome" && dress) p.text = AvatarTraits.Name;
            }
            foreach (var p in all) if (p.kind == ThumbKind.Text && p.id != "") Fit(p, all);
            if (dress) {
                var like = all.Find(p => p.kind == ThumbKind.Badge);
                if (like != null) {
                    var at = all.IndexOf(like);
                    all.Remove(like);
                    var old = Pieces.Where(p => p.kind == ThumbKind.Badge).ToList();
                    var ids = old.Count > 0 ? old.Select(p => (p.id, p.text)).ToList() : AvatarTraits.All.Where(t => AvatarTraits.Has(t.id)).Select(t => (t.id, text: Tx.T(t.name))).ToList();
                    foreach (var (id, text) in ids) {
                        var p = JsonUtility.FromJson<ThumbPiece>(JsonUtility.ToJson(like));
                        p.id = id;
                        p.text = text;
                        p.stamp = ++_count;
                        all.Insert(at++, p);
                    }
                    BadgeStyle = like.style;
                    // O lugar pedido no modelo é a borda em que o selo dele estava.
                    var row = like.y > 800f ? 0 : like.y < 300f ? 1 : like.x < 800f ? 2 : 3;
                    Line(all, row);
                }
            }
            // As travadas ficam no lugar das parecidas do modelo.
            var held = Pieces.Where(p => (p.locked || keep && p.put) && !all.Contains(p)).ToList();
            // A faixa do nome do modelo não fica vazia quando o nome é o seu, em outro lugar.
            if (keep) foreach (var t in all.Where(p => p.kind == ThumbKind.Text && p.id != "" && held.Any(q => q.kind == p.kind && q.id == p.id)).ToList())
                all.RemoveAll(b => (b.kind == ThumbKind.Band && (b.style < 3 || b.style > 6) || b.kind == ThumbKind.Mark && b.style == 7) && new Vector2(b.x - t.x, b.y - t.y).magnitude < 70f);
            if (dress) foreach (var p in all) if (Able(p)) p.auto = true;
            all.RemoveAll(p => held.Any(q => q.kind == p.kind && (p.kind == ThumbKind.Frame || p.id != "" && q.id == p.id)));
            foreach (var p in held) if (p.kind == ThumbKind.Frame) all.Insert(0, p); else all.Add(p);
            Homed(all.Where(p => !held.Contains(p)));
            _laidFor = null;
            _pieces = all;
            Selected = null;
            Writing = false;
            On = true;
            Changed();
            Store();
        }
    }
}
