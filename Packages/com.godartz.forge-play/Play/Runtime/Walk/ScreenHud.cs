using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    internal enum HudAction { None, Pause, Radial, Cursor, Chat, Mic, Face, View }

    /// <summary>Painéis dos cantos, mira, dica do momento e lista de teclas sobre a tela do jogo.</summary>
    internal sealed class ScreenHud {
        public const float Margin = 28f, Corner = 12f, ColumnWidth = 110f, ColumnHeight = 320f;
        public static readonly Color Panel = new Color(0.1f, 0.1f, 0.13f, 0.62f), Active = new Color32(0x14, 0xCF, 0x94, 0xFF);
        private static readonly Color KeyBack = new Color(0.06f, 0.06f, 0.08f, 0.95f), Dark = new Color(0.07f, 0.07f, 0.09f, 0.9f);
        private static readonly Color Icon = new Color(0.86f, 0.86f, 0.88f), Red = new Color32(0xE5, 0x39, 0x35, 0xFF);

        private sealed class Cell {
            public HudAction action;
            public VisualElement box;
            public MenuGlyph icon;
            public Label key;
        }

        private readonly PlaySession _session;
        private readonly ScreenUi _ui;
        private readonly VisualElement _left, _right, _help, _aim, _dot;
        private readonly MenuGlyph _leftHand, _rightHand, _mouse, _toLeft, _toRight, _toUp;
        private readonly Label _note, _hint, _test, _live;
        private float _wide, _aimSize = 1f;
        private readonly List<Cell> _cells = new List<Cell>();

        public ScreenHud(PlaySession session, ScreenUi ui) {
            _session = session;
            _ui = ui;

            _aim = Box(ui.Root, 11f, 11f);
            // Borda escura: o ponto precisa aparecer sobre avatar branco e sobre chão escuro.
            _aim.style.backgroundColor = new Color(0f, 0f, 0f, 0.5f);
            _aim.style.left = _aim.style.top = new Length(50f, LengthUnit.Percent);
            _aim.style.marginLeft = _aim.style.marginTop = -5.5f;
            ScreenUi.Round(_aim, 5.5f);
            _dot = Box(_aim, 7f, 7f);
            _dot.style.left = _dot.style.top = 2f;
            ScreenUi.Round(_dot, 3.5f);

            _left = Box(ui.Root, 295f, 104f);
            _left.style.left = _left.style.top = Margin;
            _left.style.backgroundColor = Panel;
            ScreenUi.Round(_left, Corner);
            Add(_left, HudAction.Pause, Glyph.Bars, "Esc", 0);
            Add(_left, HudAction.Radial, Glyph.Ring, "R", 1);
            Add(_left, HudAction.Cursor, Glyph.Cursor, "Tab", 2);
            Add(_left, HudAction.Chat, Glyph.Bubble, "Y", 3).box.style.opacity = 0.35f;

            _right = Box(ui.Root, ColumnWidth, ColumnHeight);
            _right.style.right = _right.style.top = Margin;
            _right.style.backgroundColor = Panel;
            Add(_right, HudAction.Mic, Glyph.Mic, "V", 0);
            Add(_right, HudAction.Face, Glyph.FaceScan, "F4", 1);
            Add(_right, HudAction.View, Glyph.View, "F5", 2);
            var line = Box(_right, 82f, 2f);
            line.style.left = 14f;
            line.style.top = 205f;
            line.style.backgroundColor = new Color(1f, 1f, 1f, 0.28f);
            _leftHand = Art(_right, Glyph.Wave, 14f, 217f, 36f);
            _leftHand.style.scale = new Scale(new Vector3(-1f, 1f, 1f));
            _rightHand = Art(_right, Glyph.Wave, 60f, 217f, 36f);
            _toUp = Art(_right, Glyph.Arrow, 48f, 257f, 14f);
            _toUp.style.rotate = new Rotate(-90f);
            _toLeft = Art(_right, Glyph.Arrow, 22f, 282f, 14f);
            _toLeft.style.rotate = new Rotate(180f);
            _toRight = Art(_right, Glyph.Arrow, 74f, 282f, 14f);
            _mouse = Art(_right, Glyph.Mouse, 40f, 275f, 30f);
            _mouse.Tint = Color.white;
            _mouse.Accent = Active;

            _live = ScreenUi.Text("Transmitindo", 15f, FontStyle.Bold);
            _live.style.position = Position.Absolute;
            _live.style.right = Margin;
            _live.style.top = Margin + ColumnHeight + 8f;
            _live.style.width = ColumnWidth;
            _live.style.height = 26f;
            _live.style.backgroundColor = Red;
            ScreenUi.Round(_live, 6f);
            ui.Root.Add(_live);

            _help = Box(ui.Root, 800f, 0f);
            var h = _help.style;
            h.height = StyleKeyword.Auto;
            h.left = h.top = new Length(50f, LengthUnit.Percent);
            h.translate = new Translate(new Length(-50f, LengthUnit.Percent), new Length(-50f, LengthUnit.Percent));
            // Opaca: atrás dela há sempre um mapa cheio de cor.
            h.backgroundColor = new Color(Dark.r, Dark.g, Dark.b, 1f);
            h.paddingTop = h.paddingBottom = 22f;
            h.paddingLeft = h.paddingRight = 20f;
            h.flexDirection = FlexDirection.Row;
            h.flexWrap = Wrap.Wrap;
            ScreenUi.Round(_help, Corner);
            FillHelp();

            _note = Message(ui.Root, 30f);
            _hint = Message(ui.Root, 84f);
            _test = Message(ui.Root, 0f);
            _test.style.bottom = StyleKeyword.Auto;
            _test.style.top = Margin;
            _test.style.fontSize = 16f;
            _test.style.backgroundColor = RadialView.Test;
            _test.style.color = (Color)new Color32(0x22, 0x1C, 0x08, 0xFF);
        }

        // Montagem ----------------------------------------------------------------

        private static VisualElement Box(VisualElement parent, float width, float height) {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            e.style.width = width;
            e.style.height = height;
            parent.Add(e);
            return e;
        }

        private static MenuGlyph Art(VisualElement parent, Glyph g, float x, float y, float size) {
            var e = new MenuGlyph(g) { Tint = Icon };
            e.style.position = Position.Absolute;
            e.style.left = x;
            e.style.top = y;
            e.style.width = e.style.height = size;
            parent.Add(e);
            return e;
        }

        private static Label Message(VisualElement parent, float bottom) {
            var l = ScreenUi.Text("", 20f);
            l.style.position = Position.Absolute;
            l.style.bottom = bottom;
            l.style.left = new Length(50f, LengthUnit.Percent);
            l.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), 0f);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.paddingLeft = l.style.paddingRight = 18f;
            l.style.paddingTop = l.style.paddingBottom = 8f;
            l.style.backgroundColor = Dark;
            ScreenUi.Round(l, 9f);
            parent.Add(l);
            return l;
        }

        private static Label Key(string text) {
            var l = ScreenUi.Text(text, 17f, FontStyle.Bold);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.backgroundColor = KeyBack;
            ScreenUi.Round(l, 5f);
            return l;
        }

        /// <summary>No painel da esquerda a tecla fica embaixo do ícone; na coluna, ao lado.</summary>
        private Cell Add(VisualElement panel, HudAction action, Glyph glyph, string key, int index) {
            var row = panel == _left;
            var box = row ? Box(panel, 73f, 104f) : Box(panel, ColumnWidth, 62f);
            ScreenUi.Round(box, Corner);
            box.style.left = row ? 1.5f + index * 73f : 0f;
            box.style.top = row ? 0f : 4f + index * 62.5f;
            var c = new Cell { action = action, box = box, icon = row ? Art(box, glyph, 16f, 15f, 41f) : Art(box, glyph, 12f, 12f, 38f), key = Key(key) };
            var k = c.key.style;
            k.position = Position.Absolute;
            k.height = 24f;
            k.left = row ? 12f : 57f;
            k.width = row ? 49f : 40f;
            k.top = row ? 63f : 19f;
            box.Add(c.key);
            _cells.Add(c);
            return c;
        }

        /// <summary>As teclas por assunto, em duas colunas, e embaixo como sair daqui.</summary>
        private void FillHelp() {
            VisualElement Column(bool right) {
                var c = new VisualElement { pickingMode = PickingMode.Ignore };
                c.style.width = new Length(50f, LengthUnit.Percent);
                c.style.paddingRight = right ? 0f : 12f;
                c.style.paddingLeft = right ? 12f : 0f;
                _help.Add(c);
                return c;
            }
            VisualElement left = Column(false), other = Column(true);
            var groups = PlayInput.Groups;
            for (var g = 0; g < groups.Length; g++) {
                var to = g % 2 == 0 ? left : other;
                var title = ScreenUi.Text(groups[g].title, 19f, FontStyle.Bold);
                title.style.unityTextAlign = TextAnchor.MiddleLeft;
                title.style.height = 34f;
                title.style.marginTop = g < 2 ? 0f : 14f;
                title.style.borderBottomWidth = 1f;
                title.style.borderBottomColor = new Color(1f, 1f, 1f, 0.16f);
                title.style.marginBottom = 4f;
                to.Add(title);
                foreach (var pair in groups[g].keys) {
                    var row = new VisualElement { pickingMode = PickingMode.Ignore };
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.alignItems = Align.Center;
                    row.style.height = 34f;
                    var k = Key(pair[0]);
                    k.style.width = 132f;
                    k.style.height = 26f;
                    k.style.fontSize = 16f;
                    k.style.flexShrink = 0f;
                    k.style.backgroundColor = new Color(0.2f, 0.2f, 0.23f);
                    row.Add(k);
                    var what = ScreenUi.Text(pair[1], 16f);
                    what.style.unityTextAlign = TextAnchor.MiddleLeft;
                    what.style.marginLeft = 10f;
                    what.style.flexShrink = 1f;
                    row.Add(what);
                    to.Add(row);
                }
            }
            var back = ScreenUi.Text("Clique na tela para voltar a controlar o avatar", 20f, FontStyle.Bold);
            back.style.color = RadialView.Test;
            back.style.width = new Length(100f, LengthUnit.Percent);
            back.style.marginTop = 18f;
            _help.Add(back);
        }

        // A cada quadro -------------------------------------------------------------

        /// <summary>O ponteiro está em cima de um painel: o clique não pode passar para o cenário.</summary>
        /// <param name="action">O comando que está debaixo dele, ou None.</param>
        public bool Hit(Vector2 pointer, out HudAction action) {
            action = HudAction.None;
            if (_session.HideHelp || !_ui.Ready) return false;
            var at = _ui.FromScreen(pointer);
            foreach (var c in _cells) if (c.box.worldBound.Contains(at)) action = c.action;
            return _left.worldBound.Contains(at) || _right.worldBound.Contains(at);
        }

        private static void Show(VisualElement e, bool on) {
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != d) e.style.display = d;
        }

        private static void Say(Label l, string text) {
            Show(l, text != null);
            if (text != null && l.text != text) l.text = text;
        }

        private bool IsOn(HudAction a, WalkMode w) {
            switch (a) {
                case HudAction.Pause: return w.Paused;
                case HudAction.Radial: return w.MenuOpen;
                case HudAction.Cursor: return w.FreeCursor || w.View.Orbiting;
                case HudAction.Mic: return _session.Params.Get(BuiltinParams.MuteSelf) == 0f;
                case HudAction.Face: return w.Face != FaceMode.Off;
                case HudAction.View: return w.View.View != ViewMode.First;
                default: return false;
            }
        }

        public void Tick(WalkMode w) {
            var panels = !_session.HideHelp;
            Show(_left, panels);
            Show(_right, panels);
            if (panels) {
                var under = w.Under;
                foreach (var c in _cells) {
                    var on = IsOn(c.action, w);
                    c.box.style.backgroundColor = c.action == under ? new Color(1f, 1f, 1f, 0.16f) : Color.clear;
                    var mic = c.action == HudAction.Mic;
                    c.icon.Tint = mic ? on ? Icon : Red : on ? Active : Icon;
                    c.icon.Slash = mic && !on;
                    c.key.style.backgroundColor = on ? Active : KeyBack;
                    c.key.style.color = on ? new Color(0.02f, 0.16f, 0.11f) : Icon;
                }
                bool left = w.Hands.Left, right = w.Hands.Right;
                _leftHand.Tint = left ? Active : Icon;
                _rightHand.Tint = right ? Active : Icon;
                _toUp.Tint = left && right ? Active : Icon;
                _toLeft.Tint = left && !right ? Active : Icon;
                _toRight.Tint = right && !left ? Active : Icon;
                // Com o quadro do rosto ao lado, os dois viram uma peça só.
                ScreenUi.Round(_right, w.FaceSide > 0f ? 0f : Corner, Corner, Corner, w.FaceSide > ColumnHeight - Corner ? 0f : Corner);
            }
            Show(_live, panels && Mirrors.Streaming);
            Say(_test, panels && _session.OnlyHere is string only ? "TESTE · " + only + " · apenas no Forge" : null);
            // Em tela estreita a faixa desce para não cobrir os painéis dos cantos.
            if (_ui.Ready) _test.style.top = _ui.Width < 1150f ? Margin + 116f : Margin;
            Show(_help, w.Paused);
            Say(_note, w.Waiting && !w.Paused ? "Clique na tela para controlar o avatar" : null);
            Say(_hint, w.Waiting || w.MovingMenu ? null : w.Notice ?? (w.MenuOpen ? null : w.Hint));
            // Em terceira pessoa o centro da tela é o próprio avatar: a mira só atrapalharia.
            Show(_aim, !w.CameraOn && !w.MenuOpen && !w.FreeCursor && !w.Waiting && w.View.View == ViewMode.First && w.View.Closeness <= 0f);
            // A mira abre sobre o que se clica e pisca no clique.
            _wide = Mathf.MoveTowards(_wide, Time.frameCount - WallPage.HotFrame <= 1 ? 1f : 0f, Time.unscaledDeltaTime * 9f);
            var tap = Mathf.Clamp01(1f - (Time.unscaledTime - WallPage.TapAt) * 5f);
            var size = 1f + 0.6f * _wide + 0.7f * tap;
            if (size != _aimSize) _aim.style.scale = new Scale(new Vector3(_aimSize = size, size, 1f));
            _dot.style.backgroundColor = w.Hint != null ? Red : Color.white;
        }
    }
}
