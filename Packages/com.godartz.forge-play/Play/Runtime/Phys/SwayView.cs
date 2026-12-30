using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A física na tela do jogo: a lista do que balança, os testes e o que a parte escolhida está fazendo.</summary>
    internal sealed class SwayView : IDisposable {
        private const float Width = 392f, Pad = 18f;
        private const int Rows = 7;
        private static readonly Color Back = new Color(0.05f, 0.09f, 0.1f, 0.88f), Idle = new Color(0.14f, 0.2f, 0.22f, 0.95f), Over = new Color(0.2f, 0.3f, 0.32f, 1f),
            Chosen = new Color32(0x0C, 0x7F, 0x74, 0xFF), Dim = new Color(0.66f, 0.74f, 0.76f), Off = new Color(0.42f, 0.46f, 0.5f);

        private sealed class Spot { public VisualElement box; public Action run; public Func<bool> on, can; }
        private sealed class Line { public VisualElement box, dot; public Label name, place; public SwayChain chain; }

        private readonly SwayDesk _desk;
        private readonly WalkMode _walk;
        private readonly PlaySession _session;
        private readonly ScreenUi _ui;
        private readonly VisualElement _panel, _bar, _fill, _pager;
        private readonly Label _count, _page, _name, _now, _rules, _said, _force, _tag;
        private readonly List<Spot> _spots = new List<Spot>();
        private readonly Line[] _lines = new Line[Rows];
        private int _from;
        private SwayChain _shown;
        private bool _sliding;

        public SwayTool Tool { get; }

        public SwayView(PlaySession session, WalkMode walk, ScreenUi ui) {
            _session = session;
            _desk = session.Sway;
            _walk = walk;
            _ui = ui;
            Tool = new SwayTool(_desk);
            _panel = new VisualElement { pickingMode = PickingMode.Ignore };
            var s = _panel.style;
            s.position = Position.Absolute;
            s.left = ScreenHud.Margin;
            s.top = ScreenHud.Margin + 104f + 22f;
            s.width = Width;
            s.paddingLeft = s.paddingRight = Pad;
            s.paddingTop = 14f;
            s.paddingBottom = 14f;
            s.backgroundColor = Back;
            s.borderLeftWidth = 4f;
            s.borderLeftColor = SwayArt.Free;
            ScreenUi.Round(_panel, ScreenHud.Corner);
            ui.Root.Add(_panel);

            _panel.Add(Left("Física", 25f, FontStyle.Bold));
            _panel.Add(_count = Left("", 15f));
            _count.style.color = Dim;
            _count.style.marginBottom = 6f;
            for (var i = 0; i < Rows; i++) AddLine(i);
            _pager = Row(6f);
            Add(_pager, "‹", () => _from = Mathf.Max(0, _from - Rows), null, () => _from > 0);
            _page = ScreenUi.Text("", 15f);
            _page.style.flexGrow = 1.4f;
            _page.style.flexBasis = 0f;
            _page.style.height = 28f;
            _pager.Add(_page);
            Add(_pager, "›", () => _from += Rows, null, () => _from + Rows < _desk.Chains.Count);
            foreach (var c in _pager.Children()) c.style.height = 28f;

            _panel.Add(_name = Left("", 19f, FontStyle.Bold));
            _name.style.marginTop = 10f;
            _panel.Add(_now = Left("", 15f));
            _panel.Add(_rules = Left("", 14f));
            _rules.style.color = Dim;
            _rules.style.whiteSpace = WhiteSpace.Normal;

            Func<bool> live = () => _desk.Selected != null && _desk.Selected.Live;
            var a = Row(8f);
            Add(a, "Puxar e soltar", () => _desk.Tug(), null, () => live() && _desk.Selected.CanPull);
            Add(a, "Empurrar", () => _desk.Shake(), null, live);
            var b = Row(6f);
            Add(b, "Testar todas", () => _desk.Review());
            Add(b, "Soltar fixadas", () => _desk.ReleasePins(), null, () => _desk.Pins > 0);
            _panel.Add(_said = Left("", 15f));
            _said.style.whiteSpace = WhiteSpace.Normal;
            _said.style.marginTop = 6f;

            Head("Vento");
            var c1 = Row(5f);
            Add(c1, "Desligado", () => _desk.Wind = SwayWind.Off, () => _desk.Wind == SwayWind.Off);
            Add(c1, "Na escolhida", () => _desk.Wind = SwayWind.One, () => _desk.Wind == SwayWind.One, live);
            Add(c1, "Em todas", () => _desk.Wind = SwayWind.All, () => _desk.Wind == SwayWind.All);
            var d = Row(6f);
            d.style.alignItems = Align.Center;
            _bar = new VisualElement { pickingMode = PickingMode.Ignore };
            _bar.style.flexGrow = 1f;
            _bar.style.height = 26f;
            _bar.style.marginLeft = 3f;
            _bar.style.backgroundColor = Idle;
            _bar.style.overflow = Overflow.Hidden;
            ScreenUi.Round(_bar, 7f);
            _bar.Add(_fill = new VisualElement { pickingMode = PickingMode.Ignore });
            _fill.style.height = 26f;
            _fill.style.backgroundColor = Chosen;
            d.Add(_bar);
            d.Add(_force = ScreenUi.Text("", 16f, FontStyle.Bold));
            _force.style.width = 62f;

            var legend = Row(10f);
            foreach (var (color, text) in new[] { (SwayArt.Free, "solta"), (SwayArt.Pulled, "puxada"), (SwayArt.Pinned, "fixada"), (SwayArt.Locked, "não puxa") }) {
                var item = new VisualElement { pickingMode = PickingMode.Ignore };
                item.style.flexDirection = FlexDirection.Row;
                item.style.alignItems = Align.Center;
                item.style.flexGrow = 1f;
                item.Add(Dot(color));
                var l = Left(text, 13f);
                l.style.color = Dim;
                item.Add(l);
                legend.Add(item);
            }
            var g = Row(10f);
            Add(g, "Fechar  Esc", () => _desk.On = false);
            var note = Left("Arraste puxa, e o direito fixa o que está puxado. Solto, o direito gira a câmera. Andar mantém a marcação; Shift + B volta ao cursor", 13f);
            note.style.color = Dim;
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.marginTop = 8f;
            _panel.Add(note);

            _tag = ScreenUi.Text("", 17f, FontStyle.Bold);
            _tag.style.position = Position.Absolute;
            _tag.style.whiteSpace = WhiteSpace.NoWrap;
            _tag.style.backgroundColor = Back;
            _tag.style.borderLeftWidth = 4f;
            _tag.style.paddingLeft = _tag.style.paddingRight = 12f;
            _tag.style.paddingTop = _tag.style.paddingBottom = 5f;
            ScreenUi.Round(_tag, 7f);
            ui.Root.Add(_tag);
            Show(_panel, false);
            Show(_tag, false);
        }

        // Montagem ---------------------------------------------------------------------

        private static Label Left(string text, float size, FontStyle weight = FontStyle.Normal) {
            var l = ScreenUi.Text(text, size, weight);
            l.style.unityTextAlign = TextAnchor.MiddleLeft;
            return l;
        }

        private static VisualElement Dot(Color c) {
            var d = new VisualElement { pickingMode = PickingMode.Ignore };
            d.style.width = d.style.height = 10f;
            d.style.marginLeft = 3f;
            d.style.marginRight = 6f;
            d.style.flexShrink = 0f;
            d.style.backgroundColor = c;
            d.style.rotate = new Rotate(45f);
            return d;
        }

        private void Head(string text) {
            var l = Left(text, 13f, FontStyle.Bold);
            l.style.color = Dim;
            l.style.marginTop = 11f;
            _panel.Add(l);
        }

        private VisualElement Row(float top) {
            var r = new VisualElement { pickingMode = PickingMode.Ignore };
            r.style.flexDirection = FlexDirection.Row;
            r.style.marginTop = top;
            r.style.marginLeft = r.style.marginRight = -3f;
            _panel.Add(r);
            return r;
        }

        private void Add(VisualElement row, string text, Action run, Func<bool> on = null, Func<bool> can = null) {
            var l = ScreenUi.Text(text, 16f);
            l.style.flexGrow = 1f;
            l.style.flexBasis = 0f;
            l.style.height = 34f;
            l.style.marginLeft = l.style.marginRight = 3f;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            ScreenUi.Round(l, 7f);
            row.Add(l);
            _spots.Add(new Spot { box = l, run = run, on = on, can = can });
        }

        private void AddLine(int i) {
            var box = Row(3f);
            box.style.alignItems = Align.Center;
            box.style.height = 27f;
            box.style.paddingRight = 9f;
            box.style.paddingLeft = 6f;
            ScreenUi.Round(box, 6f);
            var dot = Dot(Color.white);
            box.Add(dot);
            var name = Left("", 16f);
            name.style.flexGrow = 1f;
            name.style.flexShrink = 1f;
            name.style.overflow = Overflow.Hidden;
            name.style.textOverflow = TextOverflow.Ellipsis;
            name.style.whiteSpace = WhiteSpace.NoWrap;
            box.Add(name);
            var place = ScreenUi.Text("", 13f);
            place.style.color = Dim;
            place.style.marginLeft = 8f;
            place.style.whiteSpace = WhiteSpace.NoWrap;
            box.Add(place);
            var line = _lines[i] = new Line { box = box, dot = dot, name = name, place = place };
            _spots.Add(new Spot { box = box, run = () => _desk.Select(line.chain), on = () => line.chain != null && line.chain == _desk.Selected, can = () => line.chain != null && line.chain.Live });
        }

        private static void Show(VisualElement e, bool on) {
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != d) e.style.display = d;
        }

        // Quadro ------------------------------------------------------------------------

        /// <param name="free">O cursor está solto para a física.</param>
        /// <param name="aim">Andando, com a marcação ligada: vale o meio da tela, e quem puxa é a mira de sempre.</param>
        public void Tick(PlayInput input, bool press, bool hold, bool pin, bool free, bool aim) {
            var on = _desk.On;
            var panel = on && !aim && !_session.HideHelp && !_walk.Paused;
            Show(_panel, panel);
            var at = _ui.Ready ? _ui.FromScreen(input.pointer) : Vector2.zero;
            var inside = panel && _panel.worldBound.Contains(at);
            SwayChain hover = null;
            if (panel) {
                if (press && free && inside) Click(at);
                if (_sliding && hold) SwayDesk.Force = Mathf.InverseLerp(_bar.worldBound.xMin, _bar.worldBound.xMax, at.x);
                else _sliding = false;
                Refresh(at, free);
                if (inside && free) hover = Array.Find(_lines, l => l.chain != null && l.box.worldBound.Contains(at))?.chain;
            } else _sliding = false;
            var camera = _walk.View.Camera;
            if (aim) Tool.Tick(camera, new Vector2(camera.pixelWidth * 0.5f, camera.pixelHeight * 0.5f), false, false, false, 0f, !_walk.Paused);
            else Tool.Tick(camera, input.pointer, press && free, hold && free, pin, input.zoom, free && !inside && !_sliding);
            if (!aim && !Tool.Ready) _desk.Over = hover;
            var hint = on && free && !aim && !_walk.Paused ? Tool.Hint : null;
            Show(_tag, hint != null);
            if (hint == null) return;
            Tx.Put(_tag, hint);
            _tag.style.borderLeftColor = _desk.Over != null ? SwayArt.Of(_desk.Over.State) : SwayArt.Free;
            var wide = _tag.resolvedStyle.width;
            var last = _ui.Width - 160f - wide;
            _tag.style.left = Mathf.Min(at.x + 26f, last);
            _tag.style.top = Mathf.Min(at.y + (at.x + 26f > last ? 64f : 18f), _ui.Height - 40f);
        }

        private void Click(Vector2 at) {
            if (_bar.worldBound.Contains(at)) { _sliding = true; return; }
            foreach (var s in _spots) {
                if (s.can != null && !s.can() || s.box.resolvedStyle.display == DisplayStyle.None || !s.box.worldBound.Contains(at)) continue;
                s.run();
                return;
            }
        }

        private void Refresh(Vector2 at, bool free) {
            var all = _desk.Chains;
            var live = all.Count(c => c.Live);
            Tx.Put(_count, live == all.Count ? $"{live} partes · clique numa no corpo ou na lista" : $"{live} partes · desligadas: {all.Count - live} · clique para escolher");
            // Escolher no corpo leva a lista até lá.
            if (_shown != _desk.Selected) {
                _shown = _desk.Selected;
                for (var i = 0; i < all.Count; i++) if (all[i] == _shown) _from = i / Rows * Rows;
            }
            if (_from >= all.Count) _from = 0;
            Show(_pager, all.Count > Rows);
            Tx.Put(_page, $"{_from / Rows + 1} de {(all.Count + Rows - 1) / Rows}");
            for (var i = 0; i < Rows; i++) {
                var l = _lines[i];
                l.chain = _from + i < all.Count ? all[_from + i] : null;
                l.box.style.visibility = l.chain != null ? Visibility.Visible : Visibility.Hidden;
                Show(l.box, all.Count > Rows || l.chain != null);
                if (l.chain == null) continue;
                var state = l.chain.State;
                if (l.name.text != l.chain.Name) l.name.text = l.chain.Name;
                Tx.Put(l.place, state == SwayState.Off ? "desligada" : l.chain.Place);
                l.dot.style.backgroundColor = state == SwayState.Off ? Off : SwayArt.Of(state);
            }
            var c = _desk.Selected;
            if (c != null) { if (_name.text != c.Name) _name.text = c.Name; } else Tx.Put(_name, "Nenhuma escolhida");
            Tx.Put(_now, Now(c));
            Tx.Put(_rules, Rules(c));
            Tx.Put(_said, _desk.Busy ? "Testando…" : _desk.Said ?? "");
            Show(_said, _desk.Busy || _desk.Said != null);
            _fill.style.width = new Length(SwayDesk.Force * 100f, LengthUnit.Percent);
            Tx.Put(_force, Mathf.RoundToInt(SwayDesk.Force * 100f) + "%");
            foreach (var s in _spots) {
                var can = s.can == null || s.can();
                s.box.style.opacity = can ? 1f : 0.45f;
                s.box.style.backgroundColor = s.on != null && s.on() ? Chosen : can && free && s.box.worldBound.Contains(at) ? Over : Idle;
            }
        }

        /// <summary>Por que a parte não é calculada.</summary>
        public static string WhyOff(SwayChain c) => c.Empty ? "Sem ossos para mover: falta um osso filho ou o Endpoint Position" : "Desligada agora: a peça dela está escondida";

        /// <summary>O que a parte está fazendo neste quadro.</summary>
        public static string Now(SwayChain c) {
            if (c == null) return "Passe o mouse: ela acende no corpo";
            if (!c.Live) return WhyOff(c);
            var stretch = Mathf.RoundToInt(c.Stretch * 100f);
            return $"Aberta {c.Angle:0}°" + (stretch == 0 ? "" : stretch > 0 ? $" · esticada {stretch}%" : $" · encolhida {-stretch}%");
        }

        /// <summary>O que o componente permite, e os parâmetros que ele escreve.</summary>
        public static string Rules(SwayChain c) {
            if (c == null) return "Cada fita mostra uma física, da raiz à ponta";
            return (c.CanPull ? c.CanPin ? "Puxa e fixa" : "Puxa, mas não fixa" : "Não deixa puxar") + " · " + c.Limit + (string.IsNullOrEmpty(c.Parameter) ? "" : " · " + c.Parameter);
        }

        public void Dispose() => Tool.Dispose();
    }
}
