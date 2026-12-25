using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Medidores do rosto: um equalizador com todos os controles e as barras dos que estão ativos. O mesmo na tela do jogo e na janela.</summary>
    public sealed class FaceMeters : VisualElement {
        private const float On = 0.03f, Keep = 0.35f;
        private static readonly Color Dim = new Color(1f, 1f, 1f, 0.62f);

        private sealed class Row {
            public VisualElement box;
            public Label name, value;
            public FaceBar bar;
            public FaceMeter meter;
            public float level, quiet;
        }

        private readonly Label _title, _status;
        private readonly FaceBar _progress;
        private readonly FaceBands _params, _shapes;
        private readonly Label _paramCount, _shapeCount;
        private readonly Row[] _paramRows, _shapeRows;
        private readonly List<FaceMeter> _loud = new List<FaceMeter>();
        private FaceRig _rig;

        public FaceMeters(int rows, float size) {
            pickingMode = PickingMode.Ignore;
            Add(_title = Text("", size * 1.45f, Color.white, FontStyle.Bold));
            Add(_status = Text("", size * 0.92f, Dim));
            Add(_progress = new FaceBar { Tint = new Color32(0xE5, 0x39, 0x35, 0xFF) });
            _progress.style.height = size * 0.8f;
            _progress.style.marginTop = size * 0.3f;
            _progress.style.marginBottom = size * 0.5f;
            _paramCount = Head(size);
            Add(_params = new FaceBands { style = { height = size * 3.6f } });
            _paramRows = Rows(rows, size);
            _shapeCount = Head(size);
            Add(_shapes = new FaceBands { style = { height = size * 3.6f } });
            _shapeRows = Rows(rows, size);
        }

        private static Label Text(string text, float size, Color color, FontStyle weight = FontStyle.Normal) {
            var l = ScreenUi.Text(text, size, weight);
            l.style.color = color;
            l.style.unityTextAlign = TextAnchor.MiddleLeft;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            l.style.flexShrink = 0f;
            return l;
        }

        private Label Head(float size) {
            var l = Text("", size * 0.92f, Dim, FontStyle.Bold);
            l.style.marginTop = size * 0.5f;
            l.style.marginBottom = size * 0.25f;
            Add(l);
            return l;
        }

        private Row[] Rows(int count, float size) {
            var all = new Row[count];
            for (var i = 0; i < count; i++) {
                var r = all[i] = new Row { box = new VisualElement { pickingMode = PickingMode.Ignore } };
                r.box.style.flexDirection = FlexDirection.Row;
                r.box.style.alignItems = Align.Center;
                r.box.style.height = size * 1.55f;
                r.box.style.flexShrink = 0f;
                r.box.Add(r.name = Text("", size, Color.white));
                r.name.style.width = new Length(48f, LengthUnit.Percent);
                r.box.Add(r.bar = new FaceBar());
                r.bar.style.flexGrow = 1f;
                r.bar.style.height = size * 1.1f;
                r.box.Add(r.value = Text("", size, Color.white, FontStyle.Bold));
                r.value.style.width = size * 3f;
                r.value.style.unityTextAlign = TextAnchor.MiddleRight;
                r.box.style.opacity = 0f;
                Add(r.box);
            }
            return all;
        }

        private static void Say(Label l, string text) { if (l.text != text) l.text = text; }

        public void Tick(FaceDemo face, float dt) {
            var rig = face.Rig;
            if (rig != _rig) {
                _rig = rig;
                foreach (var r in _paramRows) r.meter = null;
                foreach (var r in _shapeRows) r.meter = null;
                _params.Use(rig.paramMeters);
                _shapes.Use(rig.shapeMeters);
            }
            Say(_title, face.Title);
            Say(_status, face.TargetName + " · " + face.Status);
            _progress.Set(face.Progress, false, 1f);
            Show(_params, rig.ByParams);
            Show(_paramCount, rig.ByParams);
            Say(_paramCount, $"PARÂMETROS · {Fill(_params, _paramRows, rig.paramMeters, dt)} ativos de {rig.paramMeters.Count}");
            Say(_shapeCount, $"BLENDSHAPES · {Fill(_shapes, _shapeRows, rig.shapeMeters, dt)} ativos de {rig.shapeMeters.Count}");
        }

        private static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Cada medidor ativo fica na mesma linha até calar: assim nada pula de lugar.</summary>
        private int Fill(FaceBands bands, Row[] rows, List<FaceMeter> meters, float dt) {
            bands.Tick(dt);
            _loud.Clear();
            for (var i = 0; i < meters.Count; i++) if (Mathf.Abs(bands.Goal(i)) > On) _loud.Add(meters[i]);
            var count = _loud.Count;
            foreach (var r in rows) {
                if (r.meter == null) continue;
                r.quiet = _loud.Remove(r.meter) ? 0f : r.quiet + dt;
                if (r.quiet > Keep) r.meter = null;
            }
            foreach (var r in rows) {
                if (r.meter == null && _loud.Count > 0) {
                    r.meter = _loud[0];
                    _loud.RemoveAt(0);
                    r.quiet = 0f;
                    r.level = 0f;
                    r.name.text = r.meter.name;
                    r.bar.Tint = FaceKeys.AreaColors[(int)r.meter.area];
                }
                var on = r.meter != null && r.quiet <= 0f;
                r.box.style.opacity = Mathf.MoveTowards(r.box.resolvedStyle.opacity, on ? 1f : 0f, dt * (on ? 10f : 4f));
                if (r.meter == null) continue;
                r.level = Mathf.Lerp(r.level, r.meter.read(), 1f - Mathf.Exp(-dt * 22f));
                r.bar.Set(r.level, r.meter.signed, 1f);
                Say(r.value, r.meter.text());
            }
            return count;
        }
    }

    /// <summary>Uma barra com brilho. Com sinal, ela parte do meio.</summary>
    internal sealed class FaceBar : VisualElement {
        private float _value = -9f, _glow;
        private bool _signed;
        private Color _tint = Color.white;

        public Color Tint { set { if (_tint == value) return; _tint = value; MarkDirtyRepaint(); } }

        public FaceBar() {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public void Set(float value, bool signed, float glow) {
            if (Mathf.Abs(value - _value) < 0.002f && signed == _signed && glow == _glow) return;
            _value = value;
            _signed = signed;
            _glow = glow;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext c) {
            var r = contentRect;
            if (r.width < 8f || r.height < 3f) return;
            var p = c.painter2D;
            p.lineCap = LineCap.Round;
            var thick = r.height * 0.42f;
            float left = r.xMin + r.height * 0.6f, right = r.xMax - r.height * 0.6f, y = r.center.y;
            Line(p, left, right, y, thick, new Color(1f, 1f, 1f, 0.09f));
            var from = _signed ? (left + right) * 0.5f : left;
            if (_signed) Line(p, from, from + 0.01f, y, thick * 0.6f, new Color(1f, 1f, 1f, 0.3f));
            var v = Mathf.Clamp(_value, _signed ? -1f : 0f, 1f);
            if (Mathf.Abs(v) < 0.01f) return;
            var to = from + (v > 0f ? right - from : from - left) * v;
            for (var i = 3; i >= 1; i--) Line(p, from, to, y, thick * (1f + i * 0.5f), Fade(_tint, 0.1f * _glow * Mathf.Abs(v)));
            Line(p, from, to, y, thick, _tint);
            // Fio claro por dentro e a ponta acesa.
            Line(p, from, to, y - thick * 0.16f, thick * 0.28f, new Color(1f, 1f, 1f, 0.32f));
            Line(p, to, to + 0.01f, y, thick * 1.9f, Fade(_tint, 0.35f));
            Line(p, to, to + 0.01f, y, thick * 0.85f, Color.Lerp(_tint, Color.white, 0.8f));
        }

        internal static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, a);

        internal static void Line(Painter2D p, float x0, float x1, float y, float width, Color color) {
            p.lineWidth = width;
            p.strokeColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(x0, y));
            p.LineTo(new Vector2(x1, y));
            p.Stroke();
        }
    }

    /// <summary>Todos os controles lado a lado, como um equalizador: apagados em repouso, acesos quando mexem.</summary>
    internal sealed class FaceBands : VisualElement {
        private List<FaceMeter> _meters = new List<FaceMeter>();
        private float[] _goal = new float[0], _level = new float[0];

        public FaceBands() {
            pickingMode = PickingMode.Ignore;
            style.flexShrink = 0f;
            generateVisualContent += Draw;
        }

        public float Goal(int i) => _goal[i];

        public void Use(List<FaceMeter> meters) {
            _meters = meters;
            _goal = new float[meters.Count];
            _level = new float[meters.Count];
            MarkDirtyRepaint();
        }

        public void Tick(float dt) {
            var changed = false;
            for (var i = 0; i < _goal.Length; i++) {
                _goal[i] = Mathf.Clamp(_meters[i].read(), -1f, 1f);
                var goal = Mathf.Abs(_goal[i]);
                // Sobe na hora e cai devagar.
                var next = goal > _level[i] ? Mathf.Lerp(_level[i], goal, 1f - Mathf.Exp(-dt * 25f)) : Mathf.MoveTowards(_level[i], goal, dt * 2.2f);
                if (Mathf.Abs(next - _level[i]) < 0.0005f) continue;
                _level[i] = next;
                changed = true;
            }
            if (changed) MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext c) {
            var r = contentRect;
            if (_meters.Count == 0 || r.width < 8f) return;
            var p = c.painter2D;
            p.lineCap = LineCap.Round;
            var step = r.width / _meters.Count;
            var width = Mathf.Min(step * 0.6f, 7f);
            float low = r.yMax - width, high = r.yMin + width * 1.4f;
            for (var i = 0; i < _meters.Count; i++) {
                var x = r.xMin + step * (i + 0.5f);
                var color = FaceKeys.AreaColors[(int)_meters[i].area];
                var v = _level[i];
                Line(low, high, width, FaceBar.Fade(color, 0.1f));
                Line(low, low - 0.01f, width, FaceBar.Fade(color, 0.55f));
                if (v < 0.01f) continue;
                var top = Mathf.Lerp(low, high, v);
                Line(low, top, width * 2.6f, FaceBar.Fade(color, 0.12f * v));
                Line(low, top, width * 1.7f, FaceBar.Fade(color, 0.2f * v));
                Line(low, top, width, color);
                Line(top, top - 0.01f, width * 0.8f, Color.Lerp(color, Color.white, 0.75f));

                void Line(float y0, float y1, float w, Color ink) {
                    p.lineWidth = w;
                    p.strokeColor = ink;
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, y0));
                    p.LineTo(new Vector2(x, y1));
                    p.Stroke();
                }
            }
        }
    }
}
