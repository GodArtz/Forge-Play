using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Os ossos na tela do jogo: painel à esquerda, nome ao lado do cursor e as posições guardadas.</summary>
    internal sealed class PoseView : IDisposable {
        private const float Width = 372f, Pad = 18f;
        private static readonly Color Back = new Color(0.07f, 0.07f, 0.09f, 0.86f), Idle = new Color(0.2f, 0.2f, 0.23f, 0.95f), Over = new Color(0.29f, 0.29f, 0.33f, 1f),
            Chosen = new Color32(0x2E, 0x7D, 0x32, 0xFF), Red = new Color32(0xE5, 0x39, 0x35, 0xFF), Dim = new Color(0.68f, 0.68f, 0.72f);

        private sealed class Spot { public VisualElement box; public Action run; public Func<bool> on, can; }

        private readonly PoseDesk _desk;
        private readonly WalkMode _walk;
        private readonly PlaySession _session;
        private readonly ScreenUi _ui;
        private readonly VisualElement _panel, _bar, _fill;
        private readonly Label _title, _who, _follow, _tag;
        private readonly Label _power, _said, _shelf, _ready;
        private readonly List<Spot> _spots = new List<Spot>();
        private readonly VisualElement[] _pictures = new VisualElement[PoseDesk.Slots];
        private readonly Label[] _numbers = new Label[PoseDesk.Slots];
        private bool _sliding;

        public PoseTool Tool { get; }

        public PoseView(PlaySession session, WalkMode walk, ScreenUi ui) {
            _session = session;
            _desk = session.Bones;
            _walk = walk;
            _ui = ui;
            Tool = new PoseTool(_desk);
            _panel = new VisualElement { pickingMode = PickingMode.Ignore };
            var s = _panel.style;
            s.position = Position.Absolute;
            s.left = ScreenHud.Margin;
            s.top = ScreenHud.Margin + 104f + 22f;
            s.width = Width;
            s.paddingLeft = s.paddingRight = Pad;
            s.paddingTop = 14f;
            s.paddingBottom = 16f;
            s.backgroundColor = Back;
            ScreenUi.Round(_panel, ScreenHud.Corner);
            ui.Root.Add(_panel);

            _panel.Add(_title = Left("Ossos", 25f, FontStyle.Bold));
            _panel.Add(_who = Left("", 15f));
            _who.style.color = Dim;

            var a = Row(10f);
            Add(a, "Desfazer  Z", () => _desk.Editor.Undo(), null, () => _desk.Editor.CanUndo);
            Add(a, "Refazer  Y", () => _desk.Editor.Redo(), null, () => _desk.Editor.CanRedo);
            var b = Row(6f);
            Add(b, "Soltar osso", () => _desk.Editor.Release(_desk.Editor.Selected), null, () => _desk.Editor.Holds(_desk.Editor.Selected));
            Add(b, "Repouso", () => _desk.Editor.ReleaseAll(), null, () => _desk.Editor.Active);

            Head("Espelhar");
            var c = Row(6f);
            Add(c, "E → D", () => _desk.Editor.Mirror(true));
            Add(c, "D → E", () => _desk.Editor.Mirror(false));
            Add(c, "Ao vivo", () => PoseDesk.Live = !PoseDesk.Live, () => PoseDesk.Live);

            Head("Vizinhos acompanham");
            var d = Row(6f);
            d.style.alignItems = Align.Center;
            _bar = new VisualElement { pickingMode = PickingMode.Ignore };
            _bar.style.flexGrow = 1f;
            _bar.style.height = 30f;
            _bar.style.marginLeft = 3f;
            _bar.style.backgroundColor = Idle;
            _bar.style.overflow = Overflow.Hidden;
            ScreenUi.Round(_bar, 7f);
            _bar.Add(_fill = new VisualElement { pickingMode = PickingMode.Ignore });
            _fill.style.height = 30f;
            _fill.style.backgroundColor = Red;
            d.Add(_bar);
            d.Add(_follow = ScreenUi.Text("", 17f, FontStyle.Bold));
            _follow.style.width = 62f;
            var e = Row(6f);
            Add(e, "Limites do corpo", () => PoseDesk.Limits = !PoseDesk.Limits, () => PoseDesk.Limits);
            Add(e, "Evitar atravessar", () => PoseDesk.Solid = !PoseDesk.Solid, () => PoseDesk.Solid);
            var fix = Row(6f);
            Add(fix, "Analisar e corrigir", () => { _said.text = Tx.T(_desk.Editor.Fix()); Show(_said, true); });
            fix[0].style.flexGrow = 5f;
            Add(fix, "−", () => PoseDesk.Power -= 0.1f, null, () => PoseDesk.Power > 0.001f);
            fix.Add(_power = ScreenUi.Text("", 17f, FontStyle.Bold));
            _power.style.width = 56f;
            Add(fix, "+", () => PoseDesk.Power += 0.1f, null, () => PoseDesk.Power < 0.999f);
            _panel.Add(_said = Left("", 14f));
            _said.style.whiteSpace = WhiteSpace.Normal;
            _said.style.marginTop = 5f;
            Show(_said, false);

            Head("Poses prontas");
            _shelf = Step(5f, by => _desk.StepShelf(by));
            _ready = Step(5f, by => _desk.StepPose(by));

            Head("Posições · clique guarda ou mostra, × apaga");
            var f = Row(6f);
            for (var i = 0; i < PoseDesk.Slots; i++) Slot(f, i);

            Head("");
            var g = Row(0f);
            Add(g, "Fechar  Esc", () => _desk.On = false);
            var note = Left("Direito gira a câmera · roda aproxima · andar fecha", 13f);
            note.style.color = Dim;
            note.style.marginTop = 8f;
            _panel.Add(note);

            _tag = ScreenUi.Text("", 17f, FontStyle.Bold);
            _tag.style.position = Position.Absolute;
            _tag.style.whiteSpace = WhiteSpace.NoWrap;
            _tag.style.backgroundColor = Back;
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

        private void Head(string text) {
            var l = Left(text, 13f, FontStyle.Bold);
            l.style.color = Dim;
            l.style.marginTop = 12f;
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
            var l = ScreenUi.Text(text, 17f);
            l.style.flexGrow = 1f;
            l.style.flexBasis = 0f;
            l.style.height = 36f;
            l.style.marginLeft = l.style.marginRight = 3f;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            ScreenUi.Round(l, 7f);
            row.Add(l);
            _spots.Add(new Spot { box = l, run = run, on = on, can = can });
        }

        /// <summary>Uma linha com seta para os dois lados e o nome no meio.</summary>
        private Label Step(float top, Action<int> go) {
            var r = Row(top);
            Add(r, "‹", () => go(-1));
            var name = ScreenUi.Text("", 17f, FontStyle.Bold);
            name.style.flexGrow = 6f;
            name.style.flexBasis = 0f;
            name.style.height = 32f;
            name.style.whiteSpace = WhiteSpace.NoWrap;
            r.Add(name);
            Add(r, "›", () => go(1));
            foreach (var c in r.Children()) c.style.height = 32f;
            return name;
        }

        private void Slot(VisualElement row, int index) {
            var box = _pictures[index] = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.flexGrow = 1f;
            box.style.flexBasis = 0f;
            box.style.height = 82f;
            box.style.marginLeft = box.style.marginRight = 3f;
            box.style.borderTopWidth = box.style.borderBottomWidth = box.style.borderLeftWidth = box.style.borderRightWidth = 2f;
            ScreenUi.Round(box, 7f);
            var n = _numbers[index] = ScreenUi.Text("+", 22f, FontStyle.Bold);
            n.style.flexGrow = 1f;
            box.Add(n);
            var away = ScreenUi.Text("×", 17f, FontStyle.Bold);
            away.style.position = Position.Absolute;
            away.style.right = away.style.top = 0f;
            away.style.width = away.style.height = 21f;
            away.style.backgroundColor = Back;
            ScreenUi.Round(away, 0f, 5f, 0f, 5f);
            box.Add(away);
            row.Add(box);
            // O × vem antes: ele fica por cima da miniatura.
            _spots.Add(new Spot { box = away, run = () => PoseDesk.Forget(index), can = () => PoseDesk.Shots[index] != null });
            _spots.Add(new Spot { box = box, run = () => { if (PoseDesk.Shots[index] == null) _desk.Keep(index); else _desk.Recall(index); } });
        }

        private static void Show(VisualElement e, bool on) {
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != d) e.style.display = d;
        }

        // Quadro ------------------------------------------------------------------------

        /// <param name="free">O cursor está solto para os ossos.</param>
        public void Tick(PlayInput input, bool press, bool hold, bool free, float dt) {
            var on = _desk.On;
            var panel = on && !_session.HideHelp && !_walk.Paused;
            Show(_panel, panel);
            var at = _ui.Ready ? _ui.FromScreen(input.pointer) : Vector2.zero;
            var inside = panel && _panel.worldBound.Contains(at);
            if (panel) {
                if (press && free && inside) Click(at);
                if (_sliding && hold) PoseDesk.Follow = Mathf.InverseLerp(_bar.worldBound.xMin, _bar.worldBound.xMax, at.x);
                else _sliding = false;
                Refresh(at, free);
            }
            Tool.Tick(_walk.View.Camera, input.pointer, press && free, hold && free, input.zoom, free && !inside && !_sliding);
            var hint = on && free && !_walk.Paused ? Tool.Hint : null;
            Show(_tag, hint != null);
            if (hint == null) return;
            Tx.Put(_tag, hint);
            // Perto da borda direita a etiqueta desce e encosta antes dos ícones, sem cobrir o corpo.
            var wide = _tag.resolvedStyle.width;
            var last = _ui.Width - 160f - wide;
            _tag.style.left = Mathf.Min(at.x + 26f, last);
            _tag.style.top = Mathf.Min(at.y + (at.x + 26f > last ? 64f : 18f), _ui.Height - 40f);
        }

        private void Click(Vector2 at) {
            if (_bar.worldBound.Contains(at)) { _sliding = true; return; }
            foreach (var s in _spots) {
                if (s.can != null && !s.can() || !s.box.worldBound.Contains(at)) continue;
                s.run();
                if (_desk.Note != null) _walk.Tell(_desk.Note);
                return;
            }
        }

        private void Refresh(Vector2 at, bool free) {
            var p = _desk.Editor;
            var name = p.Selected == HumanBodyBones.LastBone ? "Ossos" : PoseEditor.NameOf(p.Selected);
            Tx.Put(_title, name);
            var who = _desk.TargetName + (p.Selected == HumanBodyBones.LastBone ? " · clique numa parte do corpo" : p.Count > 0 ? $" · {p.Count} ossos manuais" : "") + (p.PausedClip ? " · animação pausada" : "");
            Tx.Put(_who, who);
            _fill.style.width = new Length(PoseDesk.Follow * 100f, LengthUnit.Percent);
            var follow = Mathf.RoundToInt(PoseDesk.Follow * 100f) + "%";
            Tx.Put(_follow, follow);
            var power = Mathf.RoundToInt(PoseDesk.Power * 100f) + "%";
            Tx.Put(_power, power);
            Tx.Put(_shelf, _desk.Shelf);
            Tx.Put(_ready, _desk.ReadyName);
            foreach (var s in _spots) {
                var can = s.can == null || s.can();
                var small = s.box.parent != null && Array.IndexOf(_pictures, s.box.parent) >= 0;
                if (small) { Show(s.box, can); continue; }
                s.box.style.opacity = can ? 1f : 0.4f;
                s.box.style.backgroundColor = s.on != null && s.on() ? Chosen : can && free && s.box.worldBound.Contains(at) ? Over : Idle;
            }
            for (var i = 0; i < PoseDesk.Slots; i++) {
                var shot = PoseDesk.Shots[i];
                var box = _pictures[i];
                box.style.backgroundImage = shot?.Picture != null ? Background.FromRenderTexture(shot.Picture) : new StyleBackground(StyleKeyword.None);
                var line = _desk.Showing(i) ? Red : Color.clear;
                box.style.borderTopColor = box.style.borderBottomColor = box.style.borderLeftColor = box.style.borderRightColor = line;
                var text = shot == null ? "+" : shot.Picture == null ? (i + 1).ToString() : "";
                Tx.Put(_numbers[i], text);
            }
        }

        public void Dispose() => Tool.Dispose();
    }
}
