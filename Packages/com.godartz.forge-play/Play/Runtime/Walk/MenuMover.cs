using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Ajuste da posição do menu radial na tela do jogo: arrastar, nove pontos, ajuste fino, aplicar, cancelar e restaurar.</summary>
    internal sealed class MenuMover {
        private const float Step = 0.005f, BarWidth = 760f, BarHeight = 104f, Point = 22f;
        private static readonly Color Back = new Color(0.07f, 0.07f, 0.09f, 0.94f), Cell = new Color(1f, 1f, 1f, 0.12f), Over = new Color(1f, 1f, 1f, 0.28f);
        private static readonly Color Guide = new Color(1f, 1f, 1f, 0.35f);

        private sealed class Key { public VisualElement box; public Color rest; public Action run; }

        private readonly ScreenUi _ui;
        private readonly VisualElement _all, _area, _across, _down, _bar, _grip;
        private readonly Label _where;
        private readonly List<Key> _keys = new List<Key>(), _points = new List<Key>();
        private Vector2 _center, _pull;
        private float _half;
        private bool _dragging;

        public bool Active { get; private set; }
        /// <summary>Posição em prévia, de 0 a 1.</summary>
        public Vector2 At { get; private set; }

        public MenuMover(ScreenUi ui) {
            _ui = ui;
            ui.Root.Add(_all = new VisualElement { pickingMode = PickingMode.Ignore });
            _all.style.position = Position.Absolute;
            _all.style.left = _all.style.right = _all.style.top = _all.style.bottom = 0f;
            _all.style.display = DisplayStyle.None;
            _area = WallPage.Area(_all, 0f, 0f, 1f, 1f, Color.clear);
            _area.style.borderLeftWidth = _area.style.borderRightWidth = _area.style.borderTopWidth = _area.style.borderBottomWidth = 2f;
            _area.style.borderLeftColor = _area.style.borderRightColor = _area.style.borderTopColor = _area.style.borderBottomColor = Guide;
            _across = WallPage.Area(_all, 0f, 0f, 1f, 2f, Guide);
            _down = WallPage.Area(_all, 0f, 0f, 2f, 1f, Guide);
            for (var i = 0; i < 9; i++) {
                var to = new Vector2(i % 3 * 0.5f, i / 3 * 0.5f);
                var p = WallPage.Area(_all, 0f, 0f, Point, Point, Color.white);
                ScreenUi.Round(p, 5f);
                _points.Add(new Key { box = p, rest = new Color(1f, 1f, 1f, 0.8f), run = () => At = to });
            }
            // Marca o ponto de pegar no meio do menu.
            _grip = WallPage.Put(_all, new MenuGlyph(Glyph.Move) { Tint = ScreenHud.Active }, 0f, 0f, 52f, 52f);

            _bar = WallPage.Area(_all, 0f, 0f, BarWidth, BarHeight, Back);
            ScreenUi.Round(_bar, ScreenHud.Corner);
            _where = ScreenUi.Text("", 17f);
            WallPage.Put(_bar, _where, 0f, 8f, BarWidth, 28f);
            var x = 16f;
            Button("Aplicar", 130f, new Color(ScreenHud.Active.r * 0.7f, ScreenHud.Active.g * 0.7f, ScreenHud.Active.b * 0.7f, 1f), () => End(true));
            Button("Cancelar", 130f, Cell, () => End(false));
            Button("Restaurar padrão", 190f, Cell, () => At = MenuSettings.NormalAt);
            x += 10f;
            Arrow(Glyph.Left, Vector2.left);
            Arrow(Glyph.Right, Vector2.right);
            Arrow(Glyph.Up, Vector2.down);
            Arrow(Glyph.Down, Vector2.up);

            VisualElement Box(float width, Color rest, Action run) {
                var b = WallPage.Area(_bar, x, 44f, width, 46f, rest);
                ScreenUi.Round(b, 8f);
                _keys.Add(new Key { box = b, rest = rest, run = run });
                x += width + 8f;
                return b;
            }

            void Button(string text, float width, Color rest, Action run) => WallPage.Put(Box(width, rest, run), ScreenUi.Text(text, 18f, FontStyle.Bold), 0f, 0f, width, 46f);

            void Arrow(Glyph g, Vector2 way) => WallPage.Put(Box(56f, Cell, () => Shift(way)), new MenuGlyph(g), 15f, 10f, 26f, 26f);
        }

        /// <summary>Anda a partir de onde o menu está na tela, e não de um ponto que a margem já corrigiu.</summary>
        private void Shift(Vector2 way) {
            var now = new Vector2(_center.x / _ui.Width, _center.y / _ui.Height);
            At = new Vector2(Mathf.Clamp01(now.x + way.x * Step), Mathf.Clamp01(now.y + way.y * Step * _ui.Width / _ui.Height));
        }

        public void Begin() {
            At = MenuSettings.At;
            Active = true;
            _dragging = false;
            _all.style.display = DisplayStyle.Flex;
        }

        public void End(bool keep) {
            if (!Active) return;
            Active = false;
            if (keep) MenuSettings.At = At;
            _all.style.display = DisplayStyle.None;
        }

        /// <summary>O centro em medidas da página, sempre com o círculo inteiro dentro da tela.</summary>
        public Vector2 Fit(Vector2 at, float half) => new Vector2(Mathf.Clamp(_ui.Width * at.x, half, _ui.Width - half), Mathf.Clamp(_ui.Height * at.y, half, _ui.Height - half));

        /// <summary>Verdadeiro quando o ajuste terminou neste quadro.</summary>
        public bool Tick(PlayInput input) {
            if (!Active || !_ui.Ready) return false;
            var at = _ui.FromScreen(input.pointer);
            if (_dragging && !input.hold) _dragging = false;
            if (_dragging) {
                var c = at + _pull;
                At = new Vector2(Mathf.Clamp01(c.x / _ui.Width), Mathf.Clamp01(c.y / _ui.Height));
                return false;
            }
            var key = _keys.Find(k => k.box.worldBound.Contains(at));
            var from = (at - _center).magnitude;
            if (key == null && from > _half * 0.3f) key = _points.Find(k => k.box.worldBound.Contains(at));
            foreach (var k in _keys) k.box.style.backgroundColor = k == key ? k.rest == Cell ? Over : Color.Lerp(k.rest, Color.white, 0.25f) : k.rest;
            foreach (var k in _points) k.box.style.backgroundColor = k == key ? ScreenHud.Active : k.rest;
            if (!input.press) return false;
            if (key != null) key.run();
            else if (from < _half) {
                _dragging = true;
                _pull = _center - at;
            }
            return !Active;
        }

        public void Draw(Vector2 center, float half) {
            _center = center;
            _half = half;
            if (!Active) return;
            float w = _ui.Width, h = _ui.Height;
            Put(_area, half, half, Mathf.Max(0f, w - 2f * half), Mathf.Max(0f, h - 2f * half));
            Put(_across, 0f, h * 0.5f - 1f, w, 2f);
            Put(_down, w * 0.5f - 1f, 0f, 2f, h);
            for (var i = 0; i < 9; i++) {
                var p = Fit(new Vector2(i % 3 * 0.5f, i / 3 * 0.5f), half);
                Put(_points[i].box, p.x - Point * 0.5f, p.y - Point * 0.5f, Point, Point);
            }
            Put(_grip, center.x - 26f, center.y - 26f, 52f, 52f);
            _where.text = Tx.T($"Arraste o menu pelo centro ou clique num ponto · X {center.x / w * 100f:0.0}%  Y {center.y / h * 100f:0.0}% · Esc cancela");
            if (_dragging) return;
            // Do lado oposto ao menu, para nunca ficar por cima dele. No meio exato, em cima.
            _bar.style.left = (w - BarWidth) * 0.5f;
            _bar.style.top = center.y > h * 0.499f ? 16f : h - BarHeight - 16f;

            static void Put(VisualElement e, float x, float y, float width, float height) {
                e.style.left = x;
                e.style.top = y;
                e.style.width = width;
                e.style.height = height;
            }
        }
    }
}
