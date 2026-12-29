using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>O que aparece com várias peças escolhidas, e a escrita: o texto todo ou só um trecho.</summary>
    internal sealed partial class ThumbBox {
        private VisualElement _group, _align, _spread, _say, _part, _words;
        private TextField _text;
        private readonly List<(Button button, int font)> _fonts = new List<(Button, int)>();
        private VisualElement[] _racks;
        private Button[] _rackTabs;
        private Label _fontOf;
        private Button _sameFont;
        private int _rack = -1;
        private ColorField _partInk;
        private Label _partOf;
        private KnobRow _partSize;
        private Button[] _sides;
        /// <summary>O trecho em que se mexe. Iguais: o texto todo.</summary>
        private int _from, _to;
        private ThumbPiece _written;
        private string _wordsOf;

        internal (int from, int to) Part => (_from, _to);
        internal TextField Text => _text;

        private void GroupPart() {
            _piece.Add(_group = new VisualElement());
            _group.Add(ForgeTheme.Text("Tamanho, cor, contorno e giro mudam em todas. A bolinha do canto aumenta o grupo inteiro.", "forge-hint"));
            var size = Wrap(_group, null);
            var same = ForgeTheme.Button("Mesmo tamanho", Thumb.SameSize);
            same.tooltip = Tx.T("Todas com a altura da última escolhida, a do contorno vermelho");
            size.Add(same);
        }

        private void AlignPart() {
            _align = Wrap(_piece, "Alinhar");
            for (var i = 0; i < Thumb.Sides.Length; i++) {
                var k = i;
                var b = ForgeTheme.Button(Thumb.Sides[i].name, () => Thumb.Align(k));
                b.tooltip = Tx.T(Thumb.Sides[i].tip + ". Com uma peça só, na margem segura da foto");
                _align.Add(b);
            }
            _spread = Wrap(_piece, null);
            foreach (var (name, down) in new[] { ("Espalhar de lado", false), ("Espalhar em pé", true) }) {
                var b = ForgeTheme.Button(name, () => Thumb.Spread(down));
                b.tooltip = Tx.T("O mesmo vão entre uma e outra. As das pontas não saem do lugar");
                _spread.Add(b);
            }
        }

        private void FillGroup() {
            var many = Thumb.Chosen.Count;
            _group.style.display = many > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            _spread.style.display = many > 2 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void WordPart() {
            _piece.Add(_say = new VisualElement());
            _say.Add(_text = new TextField(Tx.T("Texto")) { maxLength = Thumb.MaxText, multiline = true, tooltip = Tx.T("Enter faz outra linha. Marque letras com o mouse para mudar só elas" )});
            _text.AddToClassList("forge-words");
            _text.RegisterValueChangedCallback(e => {
                if (Thumb.Selected == null || e.newValue == Thumb.Selected.text) return;
                Thumb.Say(e.newValue);
                (_from, _to) = (0, 0);
            });
            // O que está marcado no campo vira o trecho; clicar numa cor depois não o perde.
            _text.schedule.Execute(() => {
                if (!Focused) return;
                int a = _text.textSelection.cursorIndex, b = _text.textSelection.selectIndex;
                if (a != b) Pick(Mathf.Min(a, b), Mathf.Max(a, b));
            }).Every(120);
            var sides = Wrap(_say, null);
            _sides = Thumb.Aligns.Select((n, i) => {
                var b = ForgeTheme.Button(n, () => Thumb.AlignText(i));
                b.tooltip = Tx.T("Num texto de mais de uma linha, onde cada uma começa");
                sides.Add(b);
                return b;
            }).ToArray();

            _say.Add(_part = new VisualElement());
            _part.AddToClassList("forge-card");
            _part.Add(_partOf = ForgeTheme.Text("", "forge-card-title"));
            _part.Add(_words = new VisualElement());
            _words.AddToClassList("forge-wrap");
            _part.Add(_partInk = new ColorField(Tx.T("Cor do trecho")) { showAlpha = false });
            _partInk.RegisterValueChangedCallback(e => Thumb.Mark(_from, _to, "cor", s => (s.inked, s.ink) = (true, e.newValue)));
            _part.Add(_partSize = new KnobRow(new Knob {
                name = "Tamanho do trecho", unit = "×", min = 0.4f, max = 2.5f, normal = 1f, step = 0.05f, tip = "Em relação ao resto do texto", get = () => Thumb.SpanAt(_from).size,
                set = v => { if (_to > _from && !Mathf.Approximately(Thumb.SpanAt(_from).size, v)) Thumb.Mark(_from, _to, "tamanho", s => s.size = v); }
            }));
            var back = ForgeTheme.Button("Trecho igual ao resto", () => Thumb.Mark(_from, _to, null, s => (s.inked, s.font, s.size) = (false, -1, 1f)));
            _part.Add(back);
            FontPart();
        }

        /// <summary>As letras, cada uma escrita com ela mesma. Com um trecho marcado, mudam só ele.</summary>
        private void FontPart() {
            _say.Add(_fontOf = ForgeTheme.Text("Letra", "forge-section"));
            var tabs = Wrap(_say, null);
            tabs.AddToClassList("forge-shelves");
            var all = Thumb.FontShelves;
            _racks = new VisualElement[all.Length];
            _rackTabs = new Button[all.Length];
            for (var i = 0; i < all.Length; i++) {
                var k = i;
                _rackTabs[i] = ForgeTheme.Button(all[i].name, () => OpenRack(k));
                tabs.Add(_rackTabs[i]);
                _racks[i] = Wrap(_say, null);
            }
            _say.Add(_sameFont = ForgeTheme.Button("Letra igual à do texto", () => Thumb.Mark(_from, _to, "letra", s => s.font = -1)));
            _sameFont.tooltip = Tx.T("O trecho volta a ter a letra do resto");
        }

        /// <summary>Uma prateleira de letras. A letra só é carregada quando a prateleira dela abre.</summary>
        internal void OpenRack(int at) {
            _rack = at;
            for (var i = 0; i < _racks.Length; i++) {
                _racks[i].style.display = i == at ? DisplayStyle.Flex : DisplayStyle.None;
                _rackTabs[i].EnableInClassList("forge-on", i == at);
            }
            if (_racks[at].childCount == 0) foreach (var f in Thumb.FontShelves[at].fonts) {
                var k = f;
                var b = StillWindow.Picture(Thumb.Fonts[k], Thumb.Fonts[k] + ". Com um trecho marcado, muda só o trecho", () => UseFont(k), out var art);
                ThumbView.Mini(art, new[] { new ThumbPiece { kind = ThumbKind.Text, style = k, text = "Abç", size = ThumbView.Sample(k, "Abç", 4.6f, 1350f) } }, TileWide);
                _racks[at].Add(b);
                _fonts.Add((b, k));
            }
            LightFonts();
        }

        internal void UseFont(int k) {
            if (!Thumb.Worded(Thumb.Selected)) return;
            if (_to > _from) Thumb.Mark(_from, _to, "letra", s => s.font = k); else Thumb.Font(k);
        }

        private int FontNow() {
            var s = Thumb.Selected;
            if (!Thumb.Worded(s)) return -1;
            var span = _to > _from ? Thumb.SpanAt(_from).font : -1;
            return Mathf.Clamp(span < 0 ? Thumb.FontOf(s) : span, 0, Thumb.Fonts.Length - 1);
        }

        private void LightFonts() {
            var now = FontNow();
            foreach (var (b, k) in _fonts) b.EnableInClassList("forge-on", k == now);
        }

        private bool Focused => _text.focusController?.focusedElement is VisualElement e && (e == _text || _text.Contains(e));

        /// <summary>O trecho que os ajustes mudam. O mesmo de novo: volta ao texto todo.</summary>
        internal void Pick(int from, int to) {
            if (_from == from && _to == to) return;
            (_from, _to) = (from, to);
            FillWords();
        }

        /// <summary>Põe o cursor no texto, com tudo marcado: é só escrever por cima.</summary>
        internal void Write() {
            if (!Thumb.Worded(Thumb.Selected)) return;
            _text.schedule.Execute(() => {
                _text.Focus();
                _text.textSelection.SelectAll();
            }).ExecuteLater(60);
        }

        private void FillWords() {
            var s = Thumb.Selected;
            var here = Thumb.Worded(s);
            _say.style.display = here ? DisplayStyle.Flex : DisplayStyle.None;
            if (!here) { _written = null; return; }
            var alone = !Thumb.Grouped;
            if (_written != s) {
                // Depois de desfazer, a peça é outra com o mesmo texto: o trecho continua valendo.
                if (_written == null || _written.text != s.text) (_from, _to) = (0, 0);
                _written = s;
            }
            if (_to > s.text.Length) (_from, _to) = (0, 0);
            _text.style.display = alone ? DisplayStyle.Flex : DisplayStyle.None;
            if (_text.value != s.text) _text.SetValueWithoutNotify(s.text);
            var lines = Thumb.Chosen.Any(p => p.kind == ThumbKind.Text && p.text.Contains('\n'));
            for (var i = 0; i < _sides.Length; i++) {
                _sides[i].parent.style.display = lines ? DisplayStyle.Flex : DisplayStyle.None;
                _sides[i].EnableInClassList("forge-on", s.align == i);
            }
            _part.style.display = alone && s.text.Trim() != "" ? DisplayStyle.Flex : DisplayStyle.None;
            var some = _to > _from;
            _fontOf.text = Tx.T((some ? "Letra do trecho: " : "Letra: ") + Thumb.Fonts[FontNow()]);
            _sameFont.style.display = some && Thumb.SpanAt(_from).font >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (_rack < 0) OpenRack(Mathf.Max(0, Array.FindIndex(Thumb.FontShelves, q => q.fonts.Contains(FontNow()))));
            LightFonts();
            _partOf.text = Tx.T(some ? "Trecho: " + s.text.Substring(_from, _to - _from).Replace('\n', ' ') : "Mudar só um trecho");
            if (_wordsOf != s.text) {
                _wordsOf = s.text;
                _words.Clear();
                foreach (var (from, to) in Thumb.Words(s.text).Take(24)) {
                    var b = ForgeTheme.Button(s.text.Substring(from, to - from), () => { if (_from == from && _to == to) Pick(0, 0); else Pick(from, to); });
                    b.tooltip = Tx.T("Muda só esta palavra. Para letras soltas, marque-as no campo do texto");
                    b.userData = (from, to);
                    _words.Add(b);
                }
            }
            foreach (var b in _words.Children()) { var (from, to) = ((int, int))b.userData; b.EnableInClassList("forge-on", some && from < _to && to > _from); }
            foreach (var e in _part.Children().Skip(2)) e.style.display = some ? DisplayStyle.Flex : DisplayStyle.None;
            if (!some) return;
            _partInk.SetValueWithoutNotify(Thumb.ColorAt(_from));
            // Num selo a placa tem altura certa: só a cor e a letra mudam.
            _partSize.style.display = s.kind == ThumbKind.Text ? DisplayStyle.Flex : DisplayStyle.None;
            _partSize.Tick();
        }
    }
}
