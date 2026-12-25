using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Laboratório > Thumbnail: as mesmas peças do painel do estúdio, com teclado de verdade, seletor de cor e lista completa.</summary>
    internal sealed class ThumbBox : ForgePlayTab {
        private readonly List<(Button button, Func<bool> on)> _states = new List<(Button, Func<bool>)>();
        private readonly List<KnobRow> _bars = new List<KnobRow>();
        private readonly List<(string id, Button button)> _badges = new List<(string, Button)>();
        private readonly VisualElement _all, _photo, _list, _piece, _bars0, _mine;
        private readonly Label _hint;
        private readonly TextField _text;
        private readonly DropdownField _font;
        private readonly ColorField[] _inks = new ColorField[4];
        private readonly Button _undo, _redo;
        private int _version = -1, _kept = -1;
        private ThumbPiece _of;
        private StudioModel _seen;

        private static WalkMode Walk => PlaySession.Current?.Walk;

        /// <param name="still">No Modo foto: a foto, o Desfazer e o Salvar são os da janela.</param>
        public ThumbBox(bool still = false) {
            style.flexGrow = 0f;
            Add(ForgeTheme.Text("Thumbnail", "forge-section"));
            Add(_hint = ForgeTheme.Text("", "forge-hint"));
            Add(_all = new VisualElement());
            _all.Add(_photo = new VisualElement());
            _photo.style.width = 320f;
            _photo.style.height = 240f;
            _photo.style.marginBottom = 6f;
            var top = Wrap(_all, null);
            top.Add(ForgeTheme.Button("Abrir no estúdio", () => Walk?.OpenThumb(), true));
            State(top, "Na foto", "As peças saem na foto. Desligado, a foto sai limpa", () => Thumb.On, () => Thumb.On = !Thumb.On);
            top.Add(_undo = ForgeTheme.Button("Desfazer", Thumb.Undo));
            top.Add(_redo = ForgeTheme.Button("Refazer", Thumb.Redo));
            top.Add(ForgeTheme.Button("Salvar foto", () => Walk?.Model?.Camera.Save()));

            var models = Wrap(_all, "Modelos");
            foreach (var m in ThumbModels.All) {
                var build = m.build;
                var b = ForgeTheme.Button(m.name, () => Thumb.Use(build(), true));
                b.tooltip = m.note + ". O nome e os selos vêm do seu avatar";
                models.Add(b);
            }
            _all.Add(_mine = new VisualElement());
            if (still) {
                foreach (var e in top.Children().Where((_, i) => i != 1).Append(_photo)) e.style.display = DisplayStyle.None;
                _hint.text = "Na foto: arraste a peça. A bolinha do canto muda o tamanho, a de cima gira e o X apaga. Com uma peça escolhida, a roda muda o tamanho dela.";
            }

            _all.Add(ForgeTheme.Text("Pôr uma peça", "forge-card-title"));
            foreach (var (name, kind) in new[] { ("Moldura", ThumbKind.Frame), ("Faixa", ThumbKind.Band), ("Forma", ThumbKind.Shape), ("Adesivo", ThumbKind.Sticker), ("Marca", ThumbKind.Mark) }) {
                var k = kind;
                var pick = new DropdownField(name, new List<string> { "Escolher…" }.Concat(ThumbArt.Names(kind)).ToList(), 0);
                pick.RegisterValueChangedCallback(e => {
                    var i = pick.index - 1;
                    pick.SetValueWithoutNotify("Escolher…");
                    if (i >= 0) Thumb.Add(k, i);
                });
                _all.Add(pick);
            }
            var words = Wrap(_all, null);
            words.Add(ForgeTheme.Button("+ Nome do avatar", () => Thumb.AddText("nome", AvatarTraits.Name)));
            words.Add(ForgeTheme.Button("+ Texto livre", () => { Thumb.AddText(); Thumb.Write(false); }));

            var badges = Wrap(_all, "Selos");
            foreach (var (id, name) in AvatarTraits.All) {
                var b = ForgeTheme.Button(name, () => Thumb.Badge(id));
                badges.Add(b);
                _badges.Add((id, b));
            }
            var looks = Wrap(_all, null);
            looks.Add(ForgeTheme.Button("Pôr os achados", Thumb.FoundOnly, true));
            for (var i = 0; i < Thumb.BadgeStyles.Length; i++) { var k = i; State(looks, Thumb.BadgeStyles[i], "O jeito de todos os selos", () => Thumb.BadgeStyle == k, () => Thumb.StyleBadges(k)); }
            for (var i = 0; i < Thumb.Rows.Length; i++) { var k = i; State(looks, Thumb.Rows[i], "Enfileira os selos nesta borda", () => Thumb.Row == k, () => Thumb.LineUp(k)); }

            _all.Add(ForgeTheme.Text("Camadas, da frente para trás", "forge-card-title"));
            _all.Add(_list = new VisualElement());

            _all.Add(_piece = new VisualElement());
            _piece.Add(ForgeTheme.Text("Peça escolhida", "forge-card-title"));
            _piece.Add(_text = new TextField("Texto") { maxLength = 60 });
            _text.RegisterValueChangedCallback(e => { if (Thumb.Selected != null && e.newValue != Thumb.Selected.text) Thumb.Say(e.newValue); });
            _piece.Add(_font = new DropdownField("Letra", Thumb.Fonts.ToList(), 0));
            _font.RegisterValueChangedCallback(e => { if (Thumb.Selected?.kind == ThumbKind.Text && _font.index >= 0) Thumb.Font(_font.index); });
            for (var i = 0; i < _inks.Length; i++) {
                var k = i;
                _piece.Add(_inks[i] = new ColorField(Thumb.Inks[i]) { showAlpha = false });
                _inks[i].RegisterValueChangedCallback(e => Thumb.Paint(e.newValue, k));
            }
            _piece.Add(_bars0 = new VisualElement());
            var act = Wrap(_piece, null);
            act.Add(ForgeTheme.Button("Duplicar", Thumb.Double));
            act.Add(ForgeTheme.Button("Frente", () => Thumb.Raise(1)));
            act.Add(ForgeTheme.Button("Trás", () => Thumb.Raise(-1)));
            act.Add(ForgeTheme.Button("No meio", Thumb.Middle));
            act.Add(ForgeTheme.Button("Espelhar", Thumb.Flip));
            act.Add(ForgeTheme.Button("Apagar", () => Thumb.Remove(Thumb.Selected)));
        }

        private void State(VisualElement parent, string text, string tip, Func<bool> on, Action click) {
            var b = ForgeTheme.Button(text, click);
            b.tooltip = tip;
            parent.Add(b);
            _states.Add((b, on));
        }

        private void Fill() {
            _version = Thumb.Version;
            _list.Clear();
            foreach (var p in Thumb.Pieces.Reverse()) {
                var row = new VisualElement();
                row.AddToClassList("forge-row");
                var name = ForgeTheme.Button(p.Title, () => Thumb.Select(p));
                name.EnableInClassList("forge-on", p == Thumb.Selected);
                name.AddToClassList("forge-grow");
                row.Add(name);
                row.Add(ForgeTheme.Button(p.hidden ? "Mostrar" : "Esconder", () => Thumb.Hide(p)));
                row.Add(ForgeTheme.Button("Apagar", () => Thumb.Remove(p)));
                _list.Add(row);
            }
            if (Thumb.Pieces.Count == 0) _list.Add(ForgeTheme.Text("Nenhuma peça. Comece por um modelo.", "forge-hint"));
            var s = Thumb.Selected;
            _piece.style.display = s == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (_of != s) {
                _of = s;
                _bars0.Clear();
                _bars.Clear();
                foreach (var k in Thumb.Knobs) { var row = new KnobRow(k); _bars0.Add(row); _bars.Add(row); }
            }
            if (s == null) return;
            var worded = s.kind == ThumbKind.Text || s.kind == ThumbKind.Badge;
            _text.style.display = worded ? DisplayStyle.Flex : DisplayStyle.None;
            _font.style.display = s.kind == ThumbKind.Text ? DisplayStyle.Flex : DisplayStyle.None;
            if (_text.value != s.text) _text.SetValueWithoutNotify(s.text);
            if (s.kind == ThumbKind.Text) _font.SetValueWithoutNotify(Thumb.Fonts[Mathf.Clamp(s.style, 0, Thumb.Fonts.Length - 1)]);
            for (var i = 0; i < _inks.Length; i++) _inks[i].SetValueWithoutNotify(Thumb.InkOf(s, i));
        }

        private void Mine() {
            _kept = Thumb.KeptVersion;
            _mine.Clear();
            var name = new TextField("Meus modelos") { tooltip = "Nome do modelo novo" };
            var row = new VisualElement();
            row.AddToClassList("forge-row");
            name.AddToClassList("forge-grow");
            row.Add(name);
            row.Add(ForgeTheme.Button("Guardar", () => Thumb.Keep(name.value.Trim())));
            _mine.Add(row);
            for (var i = 0; i < Thumb.Mine.Count; i++) {
                var k = i;
                var line = new VisualElement();
                line.AddToClassList("forge-row");
                var b = ForgeTheme.Button(Thumb.Mine[i].name, () => Thumb.UseMine(k));
                b.AddToClassList("forge-grow");
                line.Add(b);
                line.Add(ForgeTheme.Button("Apagar", () => Thumb.Forget(k)));
                _mine.Add(line);
            }
        }

        public override void Tick(PlaySession s) {
            var m = s.Walk?.Model;
            var here = m != null && Studio.Inside;
            _hint.text = s.Walk?.UsesRoom != true ? "Precisa da sala do Forge e do modo Andar." : here ? "Moldura, nome e selos por cima da foto do estúdio. Para arrastar as peças, use a foto dentro dele." : "Entre no estúdio para montar a thumbnail.";
            _all.style.display = here ? DisplayStyle.Flex : DisplayStyle.None;
            // A prévia acabada pesa um pouco mais: só enquanto esta parte está à vista.
            if (m != null && here && panel != null && worldBound.width > 0f) m.Watched = true;
            if (!here) return;
            if (_seen != m) { _seen = m; _version = _kept = -1; _of = null; _photo.style.backgroundImage = Background.FromRenderTexture(m.Camera.Preview); }
            _photo.MarkDirtyRepaint();
            Refresh();
        }

        /// <summary>As listas, os botões e as barras como as peças estão agora.</summary>
        internal void Refresh() {
            if (_version != Thumb.Version) Fill();
            if (_kept != Thumb.KeptVersion) Mine();
            _undo.SetEnabled(Thumb.CanUndo);
            _redo.SetEnabled(Thumb.CanRedo);
            foreach (var (button, on) in _states) button.EnableInClassList("forge-on", on());
            foreach (var (id, button) in _badges) {
                button.EnableInClassList("forge-on", Thumb.HasBadge(id));
                button.tooltip = AvatarTraits.Reason(id);
            }
            foreach (var b in _bars) b.Tick();
        }
    }
}
