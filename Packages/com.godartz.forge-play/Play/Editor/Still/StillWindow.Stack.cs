using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Filtros > Somar: a pilha de filtros, o que se ajusta em cada um e o que se pode pôr nela.</summary>
    public sealed partial class StillWindow {
        private int _stackAt;
        private string _stackSeen, _stackOf;
        private VisualElement _stackList, _stackBox;
        private readonly List<KnobRow> _stackBars = new List<KnobRow>();

        internal int StackAt => _shot == null ? -1 : Mathf.Clamp(_stackAt, -1, _shot.finish.layers.Count - 1);

        private FilterLayer Piled(StillShot s) => s == null || s.finish.layers.Count == 0 ? null : s.finish.layers[Mathf.Clamp(_stackAt, 0, s.finish.layers.Count - 1)];

        private void StackPart(VisualElement page) {
            page.Add(ForgeTheme.Text("Cada filtro entra por cima dos outros. Clique num da lista para ajustar.", "forge-hint"));
            page.Add(_stackList = new VisualElement());
            page.Add(_stackBox = new VisualElement());
            (_stackSeen, _stackOf) = (null, null);
            _paints.Add(StackPaint);

            page.Add(ForgeTheme.Text("Pôr um filtro", "forge-section"));
            var shelf = Parts(page, "somar", false, ("Prontos", "Vários de uma vez, já ajustados"), ("Texturas", "Papel, tela, pontos, glitter e outras"), ("Desfoques", "Macio, movimento, vidro, pintura e outros"), ("Cores", "Preto e branco, banho de cor e outros"));
            var ready = Wrap(shelf[0]);
            foreach (var m in FilterMix.All) {
                var mix = m;
                Shot(ready, m.name, m.note + ". Troca os filtros somados por estes. Clique de novo para tirar", () => mix.On(_shot.finish), s => mix.Set(s.finish), () => {
                    var on = mix.On(_shot.finish);
                    Change(null, s => { if (on) s.finish.layers.Clear(); else mix.Set(s.finish); });
                    StackPick(_shot.finish.layers.Count - 1);
                });
            }
            var each = new[] { Wrap(shelf[1]), Wrap(shelf[2]), Wrap(shelf[3]) };
            foreach (var kind in FilterKind.All) {
                var k = kind;
                Shot(each[k.shelf], k.name, k.note + ". Soma com os que já estão na foto. Clique de novo para tirar", () => FilterStack.Has(_shot.finish, k), s => { if (!FilterStack.Has(s.finish, k)) FilterStack.Add(s.finish, k); }, () => StackToggle(k));
            }
        }

        internal void StackToggle(FilterKind k) {
            var on = FilterStack.Has(_shot.finish, k);
            if (!on && StackFull()) return;
            Change(null, s => { if (on) FilterStack.Drop(s.finish, k); else FilterStack.Add(s.finish, k); });
            StackPick(_shot.finish.layers.Count - 1);
        }

        private bool StackFull() {
            if (!FilterStack.Full(_shot.finish)) return false;
            _status.text = Tx.T($"Cabem até {FilterStack.Most} filtros. Tire um para pôr outro");
            return true;
        }

        internal void StackPick(int at) {
            _stackAt = Mathf.Max(0, at);
            Paint();
        }

        internal void StackMove(int at, int by) {
            var to = at;
            Change(null, s => to = FilterStack.Move(s.finish, at, by));
            StackPick(to);
        }

        internal void StackDrop(int at) {
            Change(null, s => s.finish.layers.RemoveAt(at));
            StackPick(Mathf.Min(_stackAt, _shot.finish.layers.Count - 1));
        }

        internal void StackTwin(int at) {
            if (StackFull()) return;
            Change(null, s => s.finish.layers.Insert(at + 1, s.finish.layers[at].Copy()));
            StackPick(at + 1);
        }

        internal void StackSet(string what, Action<FilterLayer> set) => Change(what == null ? null : "somar " + what + _stackAt, s => { if (Piled(s) is { } l) set(l); });

        /// <summary>Só monta de novo quando a lista ou o filtro escolhido mudou.</summary>
        private void StackPaint() {
            if (_shot == null) return;
            var all = _shot.finish.layers;
            var chosen = Mathf.Clamp(_stackAt, 0, Mathf.Max(0, all.Count - 1));
            var seen = chosen + "/" + string.Join(",", all.Select(l => l.kind + ":" + l.area + (l.off ? "x" : "")));
            if (seen != _stackSeen) {
                _stackSeen = seen;
                _stackList.Clear();
                for (var i = all.Count - 1; i >= 0; i--) _stackList.Add(StackRow(all[i], i, i == chosen, all.Count));
                if (all.Count == 0) _stackList.Add(ForgeTheme.Text("Nenhum filtro somado. Comece por um dos prontos.", "forge-hint"));
            }
            var kind = Piled(_shot)?.Kind;
            var of = kind == null ? "" : chosen + "/" + kind.id;
            if (of != _stackOf) {
                _stackOf = of;
                _stackBox.Clear();
                _stackBars.Clear();
                _stackLit.Clear();
                _stackTint = null;
                if (kind != null) StackKnobs(kind);
            }
            foreach (var b in _stackBars) b.Tick();
            foreach (var (b, on) in _stackLit) b.EnableInClassList("forge-on", on());
            if (_stackTint != null && Piled(_shot) is { } now) _stackTint.SetValueWithoutNotify(now.tint.Rgb);
        }

        private readonly List<(Button, Func<bool>)> _stackLit = new List<(Button, Func<bool>)>();
        private ColorField _stackTint;

        private VisualElement StackRow(FilterLayer l, int at, bool on, int count) {
            var row = new VisualElement { tooltip = Tx.T(l.Kind == null ? "Este filtro é de uma versão mais nova do Forge" : l.Kind.note + ". Clique: ajusta este") };
            row.AddToClassList("forge-layer");
            row.EnableInClassList("forge-layer--on", on);
            row.EnableInClassList("forge-layer--off", l.off);
            void Small(Glyph g, string tip, Action click, bool can = true) {
                var b = new Button(click) { tooltip = Tx.T(tip) };
                b.AddToClassList("forge-layer-button");
                b.EnableInClassList("forge-layer-button--faint", !can);
                b.SetEnabled(can);
                b.Add(new MenuGlyph(g) { Tint = on ? Dark : Color.white, Slash = g == Glyph.Eye && l.off });
                row.Add(b);
            }
            Small(Glyph.Eye, l.off ? "Mostrar" : "Esconder", () => { StackPick(at); StackSet(null, x => x.off = !x.off); Paint(); });
            var name = ForgeTheme.Text(Tx.T(FilterStack.Named(l)) + "  ·  " + Tx.T(FilterKind.Areas[Mathf.Clamp(l.area, 0, 2)]), "forge-layer-name");
            name.pickingMode = PickingMode.Ignore;
            row.Add(name);
            Small(Glyph.Up, "Levar para cima: ele muda os que ficam embaixo", () => StackMove(at, 1), at < count - 1);
            Small(Glyph.Down, "Levar para baixo", () => StackMove(at, -1), at > 0);
            Small(Glyph.Plus, "Repetir este filtro, para usar com outro ajuste ou em outro lugar", () => StackTwin(at));
            Small(Glyph.Trash, "Tirar este filtro", () => StackDrop(at));
            row.RegisterCallback<ClickEvent>(e => { if (e.target == row) StackPick(at); });
            return row;
        }

        private void StackKnobs(FilterKind k) {
            _stackBox.Add(ForgeTheme.Text(k.name, "forge-section"));
            Button Lit(VisualElement to, string text, string tip, Func<FilterLayer, bool> on, Action<FilterLayer> click) {
                var b = Press(text, tip, () => { StackSet(null, click); Paint(); });
                _stackLit.Add((b, () => Piled(_shot) is { } l && on(l)));
                to.Add(b);
                return b;
            }
            var where = Wrap(_stackBox);
            for (var i = 0; i < FilterKind.Areas.Length; i++) { var a = i; Lit(where, FilterKind.Areas[i], FilterKind.AreaNotes[i], l => l.area == a, l => l.area = a); }
            var n = k.New();
            void Row(string name, float normal, Func<FilterLayer, float> get, Action<FilterLayer, float> set, string tip, float max = 100f, string unit = "%") {
                var row = new KnobRow(new Knob { name = name, max = max, normal = normal, step = 1f, unit = unit, tip = tip, get = () => Piled(_shot) is { } l ? get(l) : 0f, set = v => StackSet(name, l => set(l, v)) });
                _stackBars.Add(row);
                _stackBox.Add(row);
            }
            Row("Força do filtro", n.power * 100f, l => l.power * 100f, (l, v) => l.power = v / 100f, "Em 0% ele some");
            if (k.size != null) Row(k.size, 50f, l => l.size * 100f, (l, v) => l.size = v / 100f, null);
            if (k.more != null) Row(k.more, n.more * 100f, l => l.more * 100f, (l, v) => l.more = v / 100f, null);
            if (k.turn != null) Row(k.turn, n.turn, l => l.turn, (l, v) => l.turn = v, "Para que lado ele aponta", 180f, "°");
            if (k.tint != null) {
                _stackBox.Add(_stackTint = new ColorField(Tx.T(k.tint)) { showAlpha = false, tooltip = Tx.T("Clique para escolher qualquer cor") });
                _stackTint.RegisterValueChangedCallback(e => StackSet("cor", l => l.tint.Rgb = e.newValue));
            }
            if (k.Blendable) {
                var how = Wrap(_stackBox, "Como mistura");
                for (var i = 0; i < FilterKind.Blends.Length; i++) { var b = i; Lit(how, FilterKind.Blends[i], FilterKind.BlendNotes[i], l => l.blend == b, l => l.blend = b); }
            }
            var back = Wrap(_stackBox);
            back.Add(Press("Voltar ao padrão", "Os ajustes deste filtro voltam ao começo. O lugar onde ele vale fica", () => { StackSet(null, l => l.Kind?.Reset(l)); Paint(); }));
        }
    }
}
