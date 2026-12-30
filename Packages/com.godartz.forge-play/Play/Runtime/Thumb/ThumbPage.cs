using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O editor de thumbnail, em duas abas da gaveta: o que dá para pôr, e as camadas com os ajustes da peça escolhida.
    /// </summary>
    internal sealed class ThumbPage {
        private const float Side = 40f, Card = 222f, Tall = 214f, Gap = 12f, Top = 160f;
        private const int Rows = 5, Bars = 3, Slots = 4;
        internal const string FollowTip = "Textos, selos e molduras desviam do rosto e das mãos quando a pose ou a câmera muda. O que você travou ou arrastou fica parado";
        private static readonly string[] Tabs = { "Modelos", "Molduras", "Faixas", "Formas", "Adesivos", "Marcas", "Texto", "Selos" };
        private static readonly ThumbKind[] Kinds = { ThumbKind.Frame, ThumbKind.Band, ThumbKind.Shape, ThumbKind.Sticker, ThumbKind.Mark };

        private readonly WallPage _page;
        private readonly VisualElement _pieces, _root;
        private readonly VisualElement[] _tabs = new VisualElement[Tabs.Length];
        private readonly VisualElement[] _mine = new VisualElement[Slots];
        private readonly (VisualElement box, Label name, Label eye)[] _rows = new (VisualElement, Label, Label)[Rows];
        private readonly WallRow[] _bars = new WallRow[Bars];
        private readonly List<(string id, Label why)> _badges = new List<(string, Label)>();
        private readonly VisualElement _tools, _chips;
        private readonly Label _none, _count, _write, _typed, _more;
        private readonly VisualElement[] _types = new VisualElement[ThumbModels.Types];
        private int _family, _familyDrawn = -1;
        private int _tab, _first, _bar, _shelf, _kept = -1;
        private bool _drop;
        private ThumbPiece _of;

        public ThumbPage(WallPage page, VisualElement parent) {
            _page = page;
            _pieces = WallPage.Area(parent, 0f, 0f, 980f, 1180f, WallPage.Back);
            _root = WallPage.Area(parent, 0f, 0f, 980f, 1180f, WallPage.Back);
            for (var i = 0; i < Tabs.Length; i++) {
                var k = i;
                var x = 40f + i % 4 * 230f;
                Put(_pieces, ref x, 10f + i / 4 * 72f, Tabs[i], "Abrir " + Tabs[i], () => Open(k), () => _tab == k, 218f, 62f, 30f);
                _tabs[i] = WallPage.Area(_pieces, 40f, Top, 920f, 900f, Color.clear);
            }

            // Camadas e cores
            {
                var x = Side;
                Put(_root, ref x, 10f, "Na foto", "As peças saem na foto. Desligado, a foto sai limpa e nada se perde", () => Thumb.On = !Thumb.On, () => Thumb.On, 196f, 66f, 28f);
                _page.Switch();
                Put(_root, ref x, 10f, "Linhas", "Verde: margem segura para o texto. Amarelo: o que aparece onde a imagem é mostrada quadrada. Não saem na foto", () => Thumb.Guides = !Thumb.Guides, () => Thumb.Guides, 184f, 66f, 28f);
                _page.Switch();
                Put(_root, ref x, 10f, "Limpar", "Tira todas as peças. Desfazer, embaixo da foto, traz de volta", Thumb.RemoveAll, null, 128f, 66f, 28f);
                _page.Last.why = () => Thumb.Pieces.Count > 0 ? null : "Não há peças na foto";
                Put(_root, ref x, 10f, "Prender no rosto", "A peça escolhida acompanha o rosto quando a pose ou a câmera muda. Clique de novo para soltar", Thumb.StickChosen, () => Thumb.AllStuck, 290f, 66f, 28f);
                _page.Last.why = () => Thumb.Selected != null && Thumb.Chosen.Any(Thumb.Sticks) ? null : "Escolha um adesivo, uma imagem ou um texto";
            }
            for (var i = 0; i < Rows; i++) {
                var k = i;
                var x = Side;
                var box = WallPage.Area(_root, 0f, 88f + i * 60f, 1f, 1f, Color.clear);
                var name = Put(box, ref x, 0f, "", "Escolher esta peça. A de cima da lista fica na frente", () => Thumb.Select(Row(k)), () => Row(k) != null && Row(k) == Thumb.Selected, 590f, 54f, 28f);
                name.style.unityTextAlign = TextAnchor.MiddleLeft;
                name.style.paddingLeft = 18f;
                name.style.whiteSpace = WhiteSpace.NoWrap;
                name.style.overflow = Overflow.Hidden;
                name.style.textOverflow = TextOverflow.Ellipsis;
                var eye = Put(box, ref x, 0f, "", "Mostrar ou esconder", () => { if (Row(k) != null) Thumb.Hide(Row(k)); }, null, 140f, 54f, 24f);
                Put(box, ref x, 0f, "×", "Apagar esta peça", () => Thumb.Remove(Row(k)), null, 54f, 54f, 34f);
                _rows[i] = (box, name, eye);
            }
            {
                var x = 862f;
                Put(_root, ref x, 88f, "▲", "Peças mais à frente", () => _first = Mathf.Max(0, _first - 1), null, 78f, 114f, 30f);
                x = 862f;
                Put(_root, ref x, 268f, "▼", "Peças mais atrás", () => _first = Mathf.Min(Mathf.Max(0, Thumb.Pieces.Count - Rows), _first + 1), null, 78f, 114f, 30f);
                _count = WallPage.Line(_root, "", 24f, 862f, 210f, 90f, 50f);
                _count.style.unityTextAlign = TextAnchor.MiddleCenter;
                _count.style.color = WallPage.Dim;
            }
            _none = WallPage.Line(_root, "", 32f, Side, 480f, 900f, 200f);
            _none.style.whiteSpace = WhiteSpace.Normal;
            _none.style.color = WallPage.Dim;
            _tools = WallPage.Area(_root, 0f, 0f, 1f, 1f, Color.clear);
            {
                var x = Side;
                Put(_tools, ref x, 396f, "Duplicar", "Outra igual, ao lado", Thumb.Double, null, 142f, 62f, 26f);
                Put(_tools, ref x, 396f, "Frente", "Uma camada para a frente", () => Thumb.Raise(1), null, 124f, 62f, 26f);
                Put(_tools, ref x, 396f, "Trás", "Uma camada para trás", () => Thumb.Raise(-1), null, 104f, 62f, 26f);
                Put(_tools, ref x, 396f, "No meio", "No meio da largura e sem giro", Thumb.Middle, null, 136f, 62f, 26f);
                Put(_tools, ref x, 396f, "Espelhar", "Vira para o outro lado", Thumb.Flip, null, 142f, 62f, 26f);
                Put(_tools, ref x, 396f, "Apagar", "Tira a peça", Thumb.Erase, null, 130f, 62f, 26f);
                x = Side;
                for (var i = 0; i < Thumb.Inks.Length; i++) {
                    var k = i;
                    Put(_tools, ref x, 470f, Thumb.Inks[i], "Os quadros abaixo mudam esta cor", () => Thumb.Ink = k, () => Thumb.Ink == k, 146f, 56f, 26f);
                    if (k == 1) _page.Last.why = () => Thumb.OneInk ? "Esta peça tem uma cor só" : null;
                }
                _more = Put(_tools, ref x, 470f, "", "Mais barras para esta peça", () => { _bar = _bar + Bars < Thumb.Knobs.Length ? _bar + Bars : 0; _of = null; }, null, 234f, 56f, 26f);
                _chips = WallPage.Area(_tools, Side, 538f, 900f, 66f, Color.clear);
                x = 0f;
                foreach (var (name, color) in Thumb.Paints) {
                    var c = color;
                    var chip = Put(_chips, ref x, 0f, "", name, () => Thumb.Paint(c), () => Thumb.Selected != null && Thumb.InkOf(Thumb.Selected, Thumb.Ink) == c, 61f, 62f, 20f).parent;
                    ScreenUi.Round(WallPage.Area(chip, 6f, 6f, 49f, 50f, c), 8f);
                }
                for (var i = 0; i < Bars; i++) _bars[i] = new WallRow(page, _tools, Side, 622f + i * WallRow.Tall);
            }

            // Modelos
            for (var i = 0; i < ThumbModels.All.Length; i++) {
                var k = i;
                Mini(_tabs[0], i, 0f, ThumbModels.All[i].name, ThumbModels.All[i].note + ". O nome e os selos vêm do seu avatar", () => { _family = k; Thumb.Use(ThumbModels.All[k].build(), true); }, () => _family == k);
            }
            // Os tipos do estilo de cima.
            for (var i = 0; i < ThumbModels.Types; i++) {
                var k = i;
                _types[i] = _page.Card(_tabs[0], i * 186f, 458f, 176f, 172f, "", null, "Outro jeito do estilo escolhido em cima", () => Thumb.Use(ThumbModels.Type(_family, k).build(), true), null, null);
            }
            WallPage.Line(_tabs[0], "Meus modelos", 30f, 0f, 640f, 400f, 44f, FontStyle.Bold);
            for (var i = 0; i < Slots; i++) {
                var k = i;
                _mine[i] = Mini(_tabs[0], i, 688f, "", "Usar este modelo seu", () => { if (_drop) { Thumb.Forget(_shelf + k); _drop = false; } else Thumb.UseMine(_shelf + k); }, () => _drop);
            }
            {
                var x = 0f;
                Put(_tabs[0], ref x, 914f, "Guardar como modelo", "Guarda a thumbnail de agora, com peças, cores e lugares", () => Thumb.Keep(), null, 320f, 84f, 28f);
                Put(_tabs[0], ref x, 914f, "Apagar um", "Depois clique no modelo que quer apagar. De novo, desiste", () => _drop = !_drop && Thumb.Mine.Count > 0, () => _drop, 180f, 84f, 28f);
                Put(_tabs[0], ref x, 914f, "Mais", "Os outros modelos seus", () => { _shelf = _shelf + Slots < Thumb.Mine.Count ? _shelf + Slots : 0; _kept = -1; }, null, 108f, 84f, 28f);
                Put(_tabs[0], ref x, 914f, "Seguir a pose", FollowTip, () => Thumb.Follow = !Thumb.Follow, () => Thumb.Follow, 260f, 84f, 28f);
            }

            // Desenhos
            for (var t = 0; t < Kinds.Length; t++) {
                var kind = Kinds[t];
                var names = ThumbArt.Names(kind);
                for (var i = 0; i < names.Length; i++) {
                    var k = i;
                    var tip = kind == ThumbKind.Frame ? "Clique em outra para trocar, ou nesta de novo para tirar" : "Põe na foto. Depois arraste para o lugar";
                    Mini(_tabs[t + 1], i, 0f, names[i], tip, () => Thumb.Add(kind, k), kind == ThumbKind.Frame ? () => Thumb.Pieces.Any(p => p.kind == ThumbKind.Frame && p.style == k) : (Func<bool>)null);
                }
                var tips = WallPage.Line(_tabs[t + 1], "Arraste a peça na foto. A roda e a bolinha do canto aumentam; a bolinha de cima gira.", 27f, 0f, 700f, 900f, 80f);
                tips.style.whiteSpace = WhiteSpace.Normal;
                tips.style.color = WallPage.Dim;
            }

            // Texto
            {
                var at = _tabs[6];
                var x = 0f;
                Put(at, ref x, 0f, "+ Nome do avatar", "Um texto com o nome do avatar", () => Thumb.AddText("nome", AvatarTraits.Name), null, 340f, 80f, 32f);
                Put(at, ref x, 0f, "+ Texto livre", "Um texto novo, já pronto para escrever", () => Thumb.AddText(), null, 280f, 80f, 32f);
                _write = Put(at, ref x, 0f, "Escrever", "Escreve com o teclado no texto escolhido. Enter termina", () => Thumb.Write(!Thumb.Writing), () => Thumb.Writing, 260f, 80f, 32f);
                _typed = WallPage.Line(at, "", 36f, 0f, 92f, 900f, 64f, FontStyle.Bold);
                x = 0f;
                _racks = new VisualElement[Thumb.FontShelves.Length];
                for (var i = 0; i < _racks.Length; i++) {
                    var k = i;
                    Put(at, ref x, 166f, Thumb.FontShelves[i].name, "Letras deste estilo", () => _rack = k, () => _rack == k, 140f, 60f, 23f);
                    _racks[i] = WallPage.Area(at, 0f, 240f, 920f, 520f, Color.clear);
                }
                for (var r = 0; r < _racks.Length; r++) for (var i = 0; i < Thumb.FontShelves[r].fonts.Length; i++) {
                    var k = Thumb.FontShelves[r].fonts[i];
                    var left = i % 3 * 306f;
                    var b = Put(_racks[r], ref left, i / 3 * 168f, "", Thumb.Fonts[k], () => {
                        if (Thumb.Selected?.kind == ThumbKind.Text) Thumb.Font(k); else Thumb.AddText("", "Texto", k);
                    }, () => Thumb.Selected?.kind == ThumbKind.Text && Thumb.Selected.style == k, 294f, 156f, 24f).parent;
                    _samples.Add((b, k, r));
                    var foot = WallPage.Line(b, Thumb.Fonts[k], 23f, 0f, 112f, 294f, 34f);
                    foot.style.unityTextAlign = TextAnchor.MiddleCenter;
                    foot.style.color = new Color(1f, 1f, 1f, 0.7f);
                }
            }

            // Selos
            {
                var at = _tabs[7];
                for (var i = 0; i < AvatarTraits.All.Length; i++) {
                    var (id, name) = AvatarTraits.All[i];
                    var x = i % 2 * 462f;
                    var b = Put(at, ref x, i / 2 * 84f, "", "Põe ou tira este selo. Vale mesmo que o Forge não tenha achado", () => Thumb.Badge(id), () => Thumb.HasBadge(id), 450f, 76f, 24f).parent;
                    var icon = WallPage.Area(b, 14f, 14f, 48f, 48f, Color.clear);
                    var inks = ThumbArt.Icon(id, 48f);
                    icon.generateVisualContent += to => ThumbArt.Paint(to, inks, Color.white, Color.white);
                    WallPage.Line(b, name, 29f, 78f, 6f, 360f, 36f, FontStyle.Bold);
                    var why = WallPage.Line(b, "", 21f, 78f, 40f, 362f, 30f);
                    why.style.color = new Color(1f, 1f, 1f, 0.72f);
                    _badges.Add((id, why));
                }
                var left = 0f;
                for (var i = 0; i < Thumb.BadgeStyles.Length; i++) {
                    var k = i;
                    Put(at, ref left, 604f, Thumb.BadgeStyles[i], "O jeito de todos os selos", () => Thumb.StyleBadges(k), () => Thumb.BadgeStyle == k, 218f, 72f, 30f);
                }
                left = 0f;
                for (var i = 0; i < Thumb.Rows.Length; i++) {
                    var k = i;
                    Put(at, ref left, 690f, Thumb.Rows[i], "Enfileira os selos nesta borda, dentro da margem segura", () => Thumb.LineUp(k), () => Thumb.Row == k, 218f, 72f, 30f);
                }
                left = 0f;
                Put(at, ref left, 776f, "Pôr os achados", "Todos os que o Forge achou no avatar, e só eles", Thumb.FoundOnly, null, 448f, 84f, 32f);
                Put(at, ref left, 776f, "Todos iguais a este", "As cores e o tamanho do selo escolhido vão para os outros", Thumb.MatchBadges, null, 448f, 84f, 32f);
            }
            Open(0);
        }

        private readonly List<(VisualElement box, int font, int rack)> _samples = new List<(VisualElement, int, int)>();
        private VisualElement[] _racks;
        private readonly HashSet<int> _racked = new HashSet<int>();
        private int _rack;
        private ThumbPiece _rackOf;

        /// <summary>A prateleira aberta. As letras dela só são carregadas na primeira vez.</summary>
        private void DrawRack() {
            for (var i = 0; i < _racks.Length; i++) WallPage.Show(_racks[i], i == _rack);
            if (!_racked.Add(_rack)) return;
            foreach (var (box, font, rack) in _samples) if (rack == _rack)
                box.Add(ThumbView.Make(new ThumbPiece { kind = ThumbKind.Text, style = font, text = "Ação 7", x = 147f, y = 62f, size = ThumbView.Sample(font, "Ação 7", 0.5f, 264f) }, true));
        }

        private Label Put(VisualElement parent, ref float x, float y, string text, string hint, Action click, Func<bool> on, float width, float height, float size) {
            var b = _page.Button(parent, ref x, text, hint, click, y, width, height, size, on);
            x -= 8f;
            return b;
        }

        /// <summary>Um quadro com o desenho em cima e o nome embaixo. O desenho nasce quando a aba abre pela primeira vez.</summary>
        private VisualElement Mini(VisualElement parent, int i, float y, string name, string hint, Action click, Func<bool> on) =>
            _page.Card(parent, i % 4 * (Card + Gap), y + i / 4 * (Tall + Gap), Card, Tall, name, null, hint, click, on, null);

        /// <summary>A de cima da lista é a que fica na frente.</summary>
        private ThumbPiece Row(int i) {
            var at = Thumb.Pieces.Count - 1 - _first - i;
            return at >= 0 && at < Thumb.Pieces.Count ? Thumb.Pieces[at] : null;
        }

        private readonly HashSet<int> _drawn = new HashSet<int>();

        private void Open(int tab) {
            _tab = tab;
            _drop = false;
            for (var i = 0; i < _tabs.Length; i++) WallPage.Show(_tabs[i], i == tab);
        }

        /// <summary>As miniaturas da aba, uma vez só.</summary>
        private void Draw() {
            if (!_drawn.Add(_tab)) return;
            const float wide = Card - 20f;
            if (_tab == 0) {
                var i = 0;
                foreach (var shot in _tabs[0].Children().Take(ThumbModels.All.Length).Select(b => b[1])) {
                    var all = ThumbModels.All[i++].build();
                    foreach (var p in all) if (p.id == "nome") p.text = AvatarTraits.Name;
                    shot.style.backgroundColor = new Color(0.3f, 0.31f, 0.36f);
                    ThumbView.Mini(shot, all, wide);
                }
            } else if (_tab <= Kinds.Length) {
                var kind = Kinds[_tab - 1];
                for (var i = 0; i < ThumbArt.Names(kind).Length; i++) {
                    var shot = _tabs[_tab][i][1];
                    shot.style.backgroundColor = new Color(0.3f, 0.31f, 0.36f);
                    var p = Thumb.New(kind, i);
                    var s = ThumbArt.SizeOf(kind, i);
                    // Peça pequena ganha o quadro todo.
                    var zoom = Mathf.Min(1360f / s.x, 1020f / s.y);
                    if (s.x < ThumbArt.Wide && s.y < ThumbArt.High) p.size = zoom;
                    else if (kind == ThumbKind.Band) { p.x = i == 5 ? 320f : i == 6 ? 1280f : 800f; p.y = i == 3 ? 940f : i == 4 ? 260f : 600f; }
                    p.shade = 0f;
                    ThumbView.Mini(shot, new[] { p }, wide);
                }
            }
        }

        private void DrawTypes() {
            _familyDrawn = _family;
            for (var i = 0; i < _types.Length; i++) {
                var (name, _, build) = ThumbModels.Type(_family, i);
                var all = build();
                foreach (var p in all) if (p.id == "nome") p.text = AvatarTraits.Name;
                WallPage.Set(_types[i].parent.Q<Label>(), name);
                _types[i].Clear();
                _types[i].style.backgroundColor = new Color(0.3f, 0.31f, 0.36f);
                ThumbView.Mini(_types[i], all, 156f);
            }
        }

        private void DrawMine() {
            _kept = Thumb.KeptVersion;
            if (_shelf >= Thumb.Mine.Count) _shelf = 0;
            for (var i = 0; i < Slots; i++) {
                var here = _shelf + i < Thumb.Mine.Count;
                WallPage.Show(_mine[i].parent, here);
                _mine[i].Clear();
                if (!here) continue;
                var k = Thumb.Mine[_shelf + i];
                _mine[i].parent.Q<Label>().text = Tx.T(k.name);
                _mine[i].style.backgroundColor = new Color(0.3f, 0.31f, 0.36f);
                ThumbView.Mini(_mine[i], k.pieces, Card - 20f);
            }
        }

        /// <param name="part">0: nada. 1: o que dá para pôr. 2: as camadas e os ajustes da peça escolhida.</param>
        public void Show(int part) {
            WallPage.Show(_pieces, part == 1);
            WallPage.Show(_root, part == 2);
        }

        public void Paint() {
            Draw();
            if (_tab == 0 && _kept != Thumb.KeptVersion) DrawMine();
            if (_tab == 0 && _familyDrawn != _family) DrawTypes();
            _first = Mathf.Clamp(_first, 0, Mathf.Max(0, Thumb.Pieces.Count - Rows));
            for (var i = 0; i < Rows; i++) {
                var p = Row(i);
                WallPage.Show(_rows[i].box, p != null);
                if (p == null) continue;
                WallPage.Set(_rows[i].name, p.Title);
                WallPage.Set(_rows[i].eye, p.hidden ? "Escondida" : "Visível");
                _rows[i].name.style.color = p.hidden ? WallPage.Dim : Color.white;
            }
            WallPage.Set(_count, Thumb.Pieces.Count == 0 ? "" : Thumb.Pieces.Count.ToString());
            var s = Thumb.Selected;
            WallPage.Show(_tools, s != null);
            WallPage.Show(_none, s == null);
            WallPage.Set(_none, Thumb.Pieces.Count == 0 ? "Escolha um modelo pronto em Thumbnail, ou ponha peças uma a uma. Tudo aparece na foto na hora." : "Clique numa peça, na foto ou na lista, para mudar cor, tamanho e contorno.");
            if (_of != s) {
                if (_of != null || s == null || _bar >= Thumb.Knobs.Length) _bar = 0;
                _of = s;
                for (var i = 0; i < Bars; i++) _bars[i].Use(_bar + i < Thumb.Knobs.Length ? Thumb.Knobs[_bar + i] : null);
            }
            if (s != null) {
                foreach (var b in _bars) b.Paint();
                WallPage.Set(_more, _bar + Bars < Thumb.Knobs.Length ? "Mais barras" : "Primeiras barras");
            }
            if (_tab == 6) {
                // Escolher um texto abre a prateleira da letra dele.
                if (_rackOf != s && s?.kind == ThumbKind.Text) _rack = Mathf.Max(0, Array.FindIndex(Thumb.FontShelves, q => q.fonts.Contains(s.style)));
                _rackOf = s;
                DrawRack();
                var text = s != null && (s.kind == ThumbKind.Text || s.kind == ThumbKind.Badge) ? s.text : null;
                WallPage.Set(_write, Thumb.Writing ? "Concluir" : "Escrever");
                WallPage.Set(_typed, text == null ? "Escolha um texto ou ponha um novo" : text + (Thumb.Writing && Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? "|" : ""));
                _typed.style.color = text == null ? WallPage.Dim : Color.white;
            }
            if (_tab == 7) foreach (var (id, why) in _badges) WallPage.Set(why, AvatarTraits.Reason(id));
        }
    }
}
