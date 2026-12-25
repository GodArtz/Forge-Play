using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>As luzes vistas de cima, com o avatar no meio. Um círculo por metro; o facho aponta para o avatar.</summary>
    internal sealed class LightPlan : VisualElement {
        /// <summary>Metros do meio até a borda.</summary>
        public const float Reach = 5f;
        private const float Knob = 25f;

        internal struct Dot {
            /// <summary>Metros a partir do avatar: x para a direita, y para a frente da sala.</summary>
            public Vector2 at;
            public Color color;
            public bool on;
        }

        private readonly float _size;
        private readonly Dot[] _dots = new Dot[4];
        private readonly Label[] _names = new Label[4];
        private int _chosen = -1;
        private float _face;
        private Vector2 _sun;
        private Color _shine;

        private float Half => _size * 0.5f;
        private float Metre => (Half - 34f) / Reach;

        public LightPlan(float size) {
            _size = size;
            generateVisualContent += Draw;
            for (var i = 0; i < 4; i++) {
                _names[i] = WallPage.Put(this, ScreenUi.Text(Lab.LightNames[i], 25f, FontStyle.Bold), 0f, 0f, 200f, 32f);
            }
        }

        private Vector2 Page(Vector2 at) => new Vector2(Half + at.x * Metre, Half - at.y * Metre);
        /// <summary>De um ponto do quadro (0 a 1) para metros em volta do avatar.</summary>
        public Vector2 Metres(Vector2 part) => new Vector2(part.x * _size - Half, Half - part.y * _size) / Metre;

        /// <summary>A luz debaixo deste ponto, ou -1.</summary>
        public int Under(Vector2 part) {
            var p = new Vector2(part.x * _size, part.y * _size);
            var best = -1;
            var near = 62f;
            for (var i = 0; i < 4; i++) {
                var far = Vector2.Distance(p, Page(_dots[i].at));
                // Uma acesa ganha de uma apagada no mesmo lugar.
                if (!_dots[i].on) far += 20f;
                if (far < near) { near = far; best = i; }
            }
            return best;
        }

        /// <param name="face">Para onde o avatar olha, em graus a partir da frente da sala.</param>
        /// <param name="sun">De que lado vem o sol ou a lua; zero quando não há.</param>
        public void Paint(Dot[] dots, int chosen, float face, Vector2 sun, Color shine) {
            var same = chosen == _chosen && Mathf.Abs(Mathf.DeltaAngle(face, _face)) < 1f && (sun - _sun).sqrMagnitude < 0.0004f && shine == _shine;
            for (var i = 0; i < 4 && same; i++) same = (dots[i].at - _dots[i].at).sqrMagnitude < 0.0002f && dots[i].on == _dots[i].on && dots[i].color == _dots[i].color;
            // Redesenhar à toa pesa: parado, a planta fica como está.
            if (same) return;
            dots.CopyTo(_dots, 0);
            _chosen = chosen;
            _face = face;
            _sun = sun;
            _shine = shine;
            for (var i = 0; i < 4; i++) {
                var p = Page(_dots[i].at);
                _names[i].style.left = Mathf.Clamp(p.x - 100f, -40f, _size - 160f);
                var up = p.y > _size - 80f;
                // Duas luzes juntas: o nome da segunda vai para cima.
                for (var k = 0; k < i; k++) if ((Page(_dots[k].at) - p).sqrMagnitude < 75f * 75f) up = true;
                _names[i].style.top = up ? p.y - Knob - 40f : p.y + Knob + 4f;
                _names[i].style.color = _dots[i].on ? Color.white : WallPage.Dim;
            }
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext c) {
            var p = c.painter2D;
            var mid = new Vector2(Half, Half);
            void Disc(Vector2 at, float r, Color color) {
                p.fillColor = color;
                p.BeginPath();
                p.Arc(at, r, 0f, 360f);
                p.Fill();
            }
            void Ring(Vector2 at, float r, Color color, float wide) {
                p.strokeColor = color;
                p.lineWidth = wide;
                p.BeginPath();
                p.Arc(at, r, 0f, 360f);
                p.Stroke();
            }
            Disc(mid, Reach * Metre, new Color(1f, 1f, 1f, 0.05f));
            for (var i = 1; i <= (int)Reach; i++) Ring(mid, i * Metre, new Color(1f, 1f, 1f, i == (int)Reach ? 0.35f : 0.14f), 2f);

            if (_sun != Vector2.zero) {
                var at = Page(_sun.normalized * (Reach + 0.05f));
                var gold = _shine;
                Disc(at, 13f, gold);
                p.strokeColor = gold;
                p.lineWidth = 4f;
                for (var i = 0; i < 8; i++) {
                    var to = Quaternion.Euler(0f, 0f, i * 45f) * Vector3.right;
                    p.BeginPath();
                    p.MoveTo(at + (Vector2)to * 18f);
                    p.LineTo(at + (Vector2)to * 27f);
                    p.Stroke();
                }
            }

            for (var i = 0; i < 4; i++) {
                if (!_dots[i].on) continue;
                var at = Page(_dots[i].at);
                var color = _dots[i].color;
                if (i == 3) { Disc(at, 1.1f * Metre, new Color(color.r, color.g, color.b, 0.14f)); continue; }
                var way = mid - at;
                if (way.sqrMagnitude < 4f) continue;
                var side = new Vector2(-way.y, way.x).normalized * way.magnitude * 0.42f;
                p.fillColor = new Color(color.r, color.g, color.b, i == _chosen ? 0.3f : 0.18f);
                p.BeginPath();
                p.MoveTo(at);
                p.LineTo(mid + side);
                p.LineTo(mid - side);
                p.ClosePath();
                p.Fill();
            }

            // O avatar: ombros, cabeça e a seta do rosto.
            Vector2 Turn(float x, float y) {
                var v = Quaternion.Euler(0f, 0f, _face) * new Vector3(x, y);
                return mid + (Vector2)v;
            }
            p.strokeColor = new Color(0.75f, 0.76f, 0.8f);
            p.lineWidth = 24f;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(Turn(-24f, 2f));
            p.LineTo(Turn(24f, 2f));
            p.Stroke();
            p.fillColor = WallPage.Red;
            p.BeginPath();
            p.MoveTo(Turn(0f, -50f));
            p.LineTo(Turn(-17f, -23f));
            p.LineTo(Turn(17f, -23f));
            p.ClosePath();
            p.Fill();
            Disc(mid, 20f, Color.white);

            for (var i = 0; i < 4; i++) {
                var at = Page(_dots[i].at);
                if (i == _chosen) Ring(at, Knob + 7f, Color.white, 5f);
                if (_dots[i].on) Disc(at, Knob, _dots[i].color);
                else { Disc(at, Knob, new Color(0.17f, 0.17f, 0.19f)); Ring(at, Knob, WallPage.Dim, 3f); }
            }
        }
    }

    /// <summary>O que cai do céu, desenhado por cima da imagem do clima.</summary>
    internal sealed class WeatherArt : VisualElement {
        private readonly Weather _weather;

        public WeatherArt(Weather weather) {
            _weather = weather;
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext c) {
            var p = c.painter2D;
            float w = contentRect.width, h = contentRect.height;
            if (float.IsNaN(w) || w <= 0f) return;
            var dice = new System.Random(7);
            float R() => (float)dice.NextDouble();
            void Line(Color color, float wide, params Vector2[] at) {
                p.strokeColor = color;
                p.lineWidth = wide;
                p.lineCap = LineCap.Round;
                p.BeginPath();
                p.MoveTo(at[0]);
                for (var i = 1; i < at.Length; i++) p.LineTo(at[i]);
                p.Stroke();
            }
            switch (_weather) {
                case Weather.Rain:
                case Weather.Storm:
                    for (var i = 0; i < 46; i++) {
                        var at = new Vector2(R() * w * 0.96f + 6f, R() * (h - 28f));
                        Line(new Color(0.8f, 0.88f, 1f, 0.35f + R() * 0.4f), 2.5f, at, at + new Vector2(-5f, 24f));
                    }
                    if (_weather == Weather.Rain) break;
                    Line(new Color(1f, 0.95f, 0.6f), 6f, new Vector2(w * 0.8f, 4f), new Vector2(w * 0.7f, h * 0.3f), new Vector2(w * 0.79f, h * 0.34f), new Vector2(w * 0.69f, h * 0.66f));
                    break;
                case Weather.Snow:
                    for (var i = 0; i < 42; i++) {
                        p.fillColor = new Color(1f, 1f, 1f, 0.55f + R() * 0.45f);
                        p.BeginPath();
                        p.Arc(new Vector2(6f + R() * (w - 12f), 6f + R() * (h - 12f)), 2f + R() * 4f, 0f, 360f);
                        p.Fill();
                    }
                    break;
                case Weather.Heat:
                    for (var i = 0; i < 3; i++) {
                        var at = new Vector2[13];
                        for (var k = 0; k < at.Length; k++) at[k] = new Vector2(w * (0.14f + 0.3f * i) + Mathf.Sin(k * 1.05f) * 8f, h * (0.92f - k * 0.045f));
                        Line(new Color(1f, 0.72f, 0.35f, 0.85f), 6f, at);
                    }
                    break;
            }
        }
    }
}
