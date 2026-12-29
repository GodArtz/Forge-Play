using System;
using System.Linq;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>As luzes: uma por vez no painel, com a cor num seletor, e as três na foto, para arrastar.</summary>
    public sealed partial class StillWindow {
        private const int LampPage = 5;
        private static readonly (string name, Color color)[] LampPaints = {
            ("Vela", new Color(1f, 0.6f, 0.26f)), ("Quente", new Color(1f, 0.8f, 0.6f)), ("Branca", Color.white), ("Fria", new Color(0.72f, 0.84f, 1f)), ("Vermelho", new Color(1f, 0.2f, 0.18f)),
            ("Rosa", new Color(1f, 0.42f, 0.75f)), ("Roxo", new Color(0.62f, 0.35f, 1f)), ("Azul", new Color(0.25f, 0.45f, 1f)), ("Ciano", new Color(0.25f, 0.95f, 1f)), ("Verde", new Color(0.35f, 1f, 0.5f)), ("Dourado", new Color(1f, 0.75f, 0.2f))
        };

        private LampPins _pins;
        private LampPlan _plan;
        private int _lamp, _lampHaul;
        private bool _lampHeld;

        internal int Lamp => _lamp;
        internal LampPins Pins => _pins;
        internal LampPlan Plan => _plan;
        /// <summary>As luzes aparecem na foto e respondem ao mouse.</summary>
        internal bool Lighting => !_flat && !_clean && !Peeking && _tab == LampPage && _stage != null && _shot != null && !_shot.Locked(StillLayer.Lights) && !_shot.Off(StillLayer.Lights);

        private LabLight LampOf(int i) => _shot.look.Light(i);

        private void Pinned(VisualElement view) {
            view.Add(_pins = new LampPins(() => _stage, () => _shot, () => _lamp));
            _paints.Add(() => {
                _pins.style.display = Lighting ? DisplayStyle.Flex : DisplayStyle.None;
                if (Lighting) _pins.Redraw();
            });
        }

        internal void ChooseLamp(int i) {
            _lamp = i;
            Part("luz", 1);
        }

        /// <summary>Uma mudança de um arrasto só, num passo só.</summary>
        private void Move(string how, Action<LabLight> what) {
            var i = _lamp;
            Change(how + " " + _lampHaul, s => what(s.look.Light(i)));
        }

        private bool SeizeLamp(Vector2 at) {
            if (!Lighting) return false;
            var i = _pins.At(at);
            if (i < 0) return false;
            ChooseLamp(i);
            _pins.Take(i);
            _lampHaul++;
            return _lampHeld = true;
        }

        private void HaulLamp(Vector2 by) => Move("levar luz", l => _pins.Pull(l, by));

        private void LampWheel(float way) => Move("levar luz", l => l.away = Mathf.Clamp(l.away * Mathf.Pow(0.94f, way), LabLight.Near, LabLight.Far));

        private void LightPage(VisualElement page) {
            var part = Parts(page, "luz", true, ("Prontas", "Um clique troca as três luzes"), ("Cada luz", "Cor, força e lugar de cada uma. Também dá para arrastar na foto"), ("Geral", "A luz que vem de todos os lados"));
            var sets = Wrap(part[0]);
            foreach (var set in Studio.LightSets.Concat(Studio.MoreLights))
                Shot(sets, set.name, set.note, () => { var on = false; Studio.With(_shot.look, () => on = Studio.Lit(set.set)); return on; }, s => { s.look.power = 1f; set.set(s.look); });

            var row = new VisualElement();
            row.AddToClassList("forge-parts");
            part[1].Add(row);
            for (var i = 0; i < 3; i++) {
                var k = i;
                var b = Press("", Lab.LightNames[i] + ": escolher esta luz. Ou clique nela na foto", () => ChooseLamp(k));
                b.AddToClassList("forge-lamp");
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList("forge-lamp-dot");
                b.Add(dot);
                var name = ForgeTheme.Text(Lab.LightNames[i], "forge-lamp-name");
                name.pickingMode = PickingMode.Ignore;
                b.Add(name);
                _states.Add((b, () => _lamp == k));
                _paints.Add(() => {
                    if (_shot?.look == null) return;
                    var l = LampOf(k);
                    dot.style.backgroundColor = l.on ? l.Shade : Color.clear;
                });
                row.Add(b);
            }
            part[1].Add(_plan = new LampPlan(() => _shot, () => _lamp, i => { ChooseLamp(i); _lampHaul++; }, (around, away) => Move("levar luz", l => (l.around, l.away) = (around, away))));
            part[1].Add(ForgeTheme.Text("Visto de cima, com a câmera embaixo. Arraste uma luz aqui ou na foto; na foto, para cima e para baixo muda a altura e a roda do mouse, a distância.", "forge-hint"));

            bool On() => LampOf(_lamp).on;
            var act = Wrap(part[1]);
            State(act, "Ligada", "Liga e desliga esta luz", On, s => s.look.Light(_lamp).on = !s.look.Light(_lamp).on);
            State(act, "Faz sombra", "Só uma ou duas com sombra costumam ficar melhor", () => LampOf(_lamp).shadow, s => s.look.Light(_lamp).shadow = !s.look.Light(_lamp).shadow);
            var one = new VisualElement();
            part[1].Add(one);
            _paints.Add(() => one.SetEnabled(_shot?.look != null && On()));
            var color = new ColorField(Tx.T("Cor da luz")) { showAlpha = false, tooltip = Tx.T("Clique para escolher qualquer cor") };
            color.RegisterValueChangedCallback(e => Change("cor da luz " + _lamp, s => s.look.Light(_lamp).Shade = e.newValue));
            _paints.Add(() => { if (_shot?.look != null) color.SetValueWithoutNotify(LampOf(_lamp).Shade); });
            one.Add(color);
            var paints = Wrap(one);
            foreach (var (name, c) in LampPaints) Swatch(paints, name, c, () => Near(LampOf(_lamp).Shade, c), () => Change(null, s => s.look.Light(_lamp).Shade = c));
            void Of(VisualElement to, string name, float min, float max, float normal, float step, string unit, Func<LabLight, float> get, Action<LabLight, float> set, string tip) =>
                Bar(to, name, min, max, normal, step, unit, s => get(s.look.Light(_lamp)), (s, v) => set(s.look.Light(_lamp), v), tip);
            Of(one, "Força", 0f, 10f, 1f, 0.1f, "", l => l.power, (l, v) => l.power = v, "Quanto ela ilumina");
            Of(one, "Altura", 0f, 4f, 2f, 0.1f, "m", l => l.height, (l, v) => l.height = v, "Ou arraste a luz para cima e para baixo na foto");
            Of(one, "Distância", LabLight.Near, LabLight.Far, LabLight.Away, 0.1f, "m", l => l.away, (l, v) => l.away = v, "Mais perto fica mais forte e mais macia");
            var fine = new Foldout { text = Tx.T("Ajuste fino"), value = false };
            one.Add(fine);
            Of(fine, "Em volta", -180f, 180f, 0f, 1f, "°", l => Mathf.DeltaAngle(0f, l.around), (l, v) => l.around = v, "0 é de frente do avatar, 180 é de trás");
            Of(fine, "Temperatura", 1500f, 12000f, 6500f, 100f, "K", l => l.kelvin, (l, v) => l.kelvin = v, "Baixa é quente, alta é azulada");

            foreach (var (name, tip, get, set, normal) in new (string, string, Func<StillShot, float>, Action<StillShot, float>, float)[] {
                ("De frente", "Uma luz larga, como a do sol", s => s.look.sun, (s, v) => s.look.sun = v, 0.6f), ("De todos os lados", "Clareia as sombras", s => s.look.ambient, (s, v) => s.look.ambient = v, 0.8f)
            }) Percent(part[2], name, normal, get, set, tip, null, 2f);
            Percent(part[2], "Brilho em volta das luzes", 0.3f, s => s.look.bloom, (s, v) => s.look.bloom = v, "O que é claro espalha luz", null, 2f);
            Bar(part[2], "Exposição", -2f, 2f, 0f, 0.1f, "", s => s.look.bright, (s, v) => s.look.bright = v, "A foto inteira mais clara ou mais escura");
        }

        private static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.03f;
    }

    /// <summary>As três luzes por cima da foto, num aro em volta do avatar: na frente ele passa embaixo, atrás passa em cima.</summary>
    internal sealed class LampPins : VisualElement {
        private const float Flat = 0.24f, Hit = 20f;
        private readonly Func<StillStage> _stage;
        private readonly Func<StillShot> _shot;
        private readonly Func<int> _chosen;
        private readonly Label[] _names = new Label[3];
        private float _way = 1f;

        public LampPins(Func<StillStage> stage, Func<StillShot> shot, Func<int> chosen) {
            (_stage, _shot, _chosen) = (stage, shot, chosen);
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0f;
            for (var i = 0; i < 3; i++) {
                Add(_names[i] = new Label(Lab.LightNames[i]) { pickingMode = PickingMode.Ignore });
                _names[i].AddToClassList("forge-bone-tag");
            }
            generateVisualContent += Paint;
            RegisterCallback<GeometryChangedEvent>(e => Redraw());
        }

        private float Reach => Mathf.Min(layout.width * 0.36f, layout.height * 0.48f);

        private Vector2 Middle {
            get {
                var v = _stage()?.LampAim() ?? new Vector2(0.5f, 0.5f);
                return new Vector2(Mathf.Clamp(v.x, 0.3f, 0.7f) * layout.width, Mathf.Clamp(v.y, 0.42f, 0.62f) * layout.height);
            }
        }

        private static float Turn(StillShot s, LabLight l) => (l.around - s.orbit) * Mathf.Deg2Rad;
        private Vector2 Foot(float turn) => Middle + new Vector2(-Mathf.Sin(turn), Mathf.Cos(turn) * Flat) * Reach;
        private float Rise => layout.height * 0.105f;

        /// <summary>Onde uma luz aparece, em pontos da foto.</summary>
        public Vector2 Spot(int i) {
            var s = _shot();
            var l = s.look.Light(i);
            var p = Foot(Turn(s, l)) + Vector2.down * ((l.height - 1.2f) * Rise);
            return new Vector2(Mathf.Clamp(p.x, 14f, Mathf.Max(14f, layout.width - 14f)), Mathf.Clamp(p.y, 14f, Mathf.Max(14f, layout.height - 14f)));
        }

        public int At(Vector2 p) {
            var (best, found) = (Hit * Hit, -1);
            for (var i = 0; i < 3; i++) {
                var d = (Spot(i) - p).sqrMagnitude;
                if (d < best || i == _chosen() && d < Hit * Hit) (best, found) = (i == _chosen() ? -1f : d, i);
            }
            return found;
        }

        /// <summary>O lado para onde ela gira é o do começo do arrasto: assim ela passa da frente para trás sem parar na beirada.</summary>
        public void Take(int i) => _way = Mathf.Cos(Turn(_shot(), _shot().look.Light(i))) >= 0f ? -1f : 1f;

        public void Pull(LabLight l, Vector2 by) {
            l.around = Mathf.Repeat(l.around + by.x * _way / Mathf.Max(1f, Reach) * 62f + 180f, 360f) - 180f;
            l.height = Mathf.Clamp(l.height - by.y / Mathf.Max(1f, Rise), 0f, 4f);
        }

        public void Redraw() {
            MarkDirtyRepaint();
            var s = _shot();
            if (s?.look == null || !(layout.width > 20f)) return;
            for (var i = 0; i < 3; i++) {
                var p = Spot(i);
                var l = s.look.Light(i);
                _names[i].text = Tx.T(Lab.LightNames[i] + (l.on ? "" : " (desligada)"));
                _names[i].style.opacity = l.on ? 1f : 0.6f;
                // Foto pequena, ou uma luz em cima da outra: só o nome da escolhida.
                var tight = layout.width < 460f || Enumerable.Range(0, 3).Any(k => k != i && Mathf.Abs(Spot(k).y - p.y) < 20f && Mathf.Abs(Spot(k).x - p.x) < 130f);
                _names[i].style.display = i == _chosen() || !tight ? DisplayStyle.Flex : DisplayStyle.None;
                // O nome fica do lado de fora, para não cobrir o avatar.
                var right = p.x < layout.width * 0.5f ? p.x > 120f : p.x > layout.width - 120f;
                if (right) { _names[i].style.left = StyleKeyword.Auto; _names[i].style.right = layout.width - p.x + 16f; }
                else { _names[i].style.right = StyleKeyword.Auto; _names[i].style.left = p.x + 16f; }
                _names[i].style.top = Mathf.Clamp(p.y - 9f, 0f, Mathf.Max(0f, layout.height - 20f));
            }
        }

        private void Paint(MeshGenerationContext to) {
            var s = _shot();
            if (s?.look == null || !(layout.width > 20f)) return;
            var p = to.painter2D;
            p.lineCap = LineCap.Round;
            // O aro: a metade de trás mais apagada.
            for (var half = 0; half < 2; half++) {
                p.strokeColor = new Color(1f, 1f, 1f, half == 0 ? 0.22f : 0.5f);
                p.lineWidth = half == 0 ? 1f : 1.6f;
                p.BeginPath();
                for (var i = 0; i <= 24; i++) {
                    var a = (half == 0 ? 90f : -90f) * Mathf.Deg2Rad + i / 24f * Mathf.PI;
                    if (i == 0) p.MoveTo(Foot(a)); else p.LineTo(Foot(a));
                }
                p.Stroke();
            }
            foreach (var i in Enumerable.Range(0, 3).OrderBy(k => k == _chosen() ? 2f : Mathf.Cos(Turn(s, s.look.Light(k))))) {
                var l = s.look.Light(i);
                var (at, foot, middle, on) = (Spot(i), Foot(Turn(s, l)), Middle, i == _chosen());
                var c = l.Shade;
                var size = (on ? 11f : 8.5f) * Mathf.Lerp(0.85f, 1.1f, Mathf.Cos(Turn(s, l)) * 0.5f + 0.5f);
                p.lineWidth = 1.4f;
                p.strokeColor = new Color(1f, 1f, 1f, l.on ? 0.45f : 0.2f);
                p.BeginPath();
                p.MoveTo(foot);
                p.LineTo(at);
                p.Stroke();
                if (l.on) {
                    // Para onde ela aponta.
                    var way = (middle - at).normalized;
                    var side = new Vector2(-way.y, way.x);
                    var far = Mathf.Min((middle - at).magnitude * 0.6f, 90f);
                    p.fillColor = new Color(c.r, c.g, c.b, on ? 0.3f : 0.17f);
                    p.BeginPath();
                    p.MoveTo(at);
                    p.LineTo(at + way * far + side * far * 0.28f);
                    p.LineTo(at + way * far - side * far * 0.28f);
                    p.ClosePath();
                    p.Fill();
                }
                p.fillColor = l.on ? c : new Color(0.16f, 0.16f, 0.18f, 0.9f);
                p.strokeColor = on ? new Color(0.9f, 0.22f, 0.21f) : new Color(0f, 0f, 0f, 0.75f);
                p.lineWidth = on ? 3f : 1.6f;
                p.BeginPath();
                p.Arc(at, size, 0f, 360f);
                p.ClosePath();
                p.Fill();
                p.Stroke();
            }
        }
    }

    /// <summary>As luzes vistas de cima, com o avatar no meio e a câmera embaixo: arrastar muda o lado e a distância.</summary>
    internal sealed class LampPlan : VisualElement {
        private readonly Func<StillShot> _shot;
        private readonly Func<int> _chosen;
        private int _held = -1;

        public LampPlan(Func<StillShot> shot, Func<int> chosen, Action<int> pick, Action<float, float> move) {
            (_shot, _chosen) = (shot, chosen);
            AddToClassList("forge-lamp-plan");
            generateVisualContent += Paint;
            RegisterCallback<PointerDownEvent>(e => {
                if (e.button != 0 || _shot()?.look == null) return;
                Vector2 at = e.localPosition;
                _held = Enumerable.Range(0, 3).OrderBy(i => (Spot(i) - at).sqrMagnitude - (i == _chosen() ? 60f : 0f)).First();
                if ((Spot(_held) - at).magnitude > 22f) { _held = -1; return; }
                pick(_held);
                this.CapturePointer(e.pointerId);
                e.StopPropagation();
            });
            RegisterCallback<PointerMoveEvent>(e => {
                if (_held < 0 || !this.HasPointerCapture(e.pointerId)) return;
                var d = (Vector2)e.localPosition - Middle;
                if (d.sqrMagnitude < 4f) return;
                var around = Mathf.Repeat(Mathf.Atan2(-d.x, d.y) * Mathf.Rad2Deg + _shot().orbit + 180f, 360f) - 180f;
                move(around, Mathf.Clamp(d.magnitude / Reach * LabLight.Far, LabLight.Near, LabLight.Far));
                MarkDirtyRepaint();
            });
            RegisterCallback<PointerUpEvent>(e => { _held = -1; this.ReleasePointer(e.pointerId); });
            RegisterCallback<PointerCaptureOutEvent>(e => _held = -1);
            schedule.Execute(() => MarkDirtyRepaint()).Every(150);
        }

        private Vector2 Middle => contentRect.center;
        private float Reach => Mathf.Max(1f, contentRect.height * 0.5f - 10f);

        public Vector2 Spot(int i) {
            var s = _shot();
            var l = s.look.Light(i);
            var a = (l.around - s.orbit) * Mathf.Deg2Rad;
            return Middle + new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * (Mathf.Clamp(l.away, LabLight.Near, LabLight.Far) / LabLight.Far * Reach);
        }

        private void Paint(MeshGenerationContext to) {
            var s = _shot();
            if (s?.look == null || !(contentRect.width > 20f)) return;
            var p = to.painter2D;
            void Ring(Vector2 at, float r, Color fill, Color edge, float wide) {
                (p.fillColor, p.strokeColor, p.lineWidth) = (fill, edge, wide);
                p.BeginPath();
                p.Arc(at, r, 0f, 360f);
                p.ClosePath();
                if (fill.a > 0f) p.Fill();
                p.Stroke();
            }
            for (var i = 1; i <= 2; i++) Ring(Middle, Reach * i / 2f, Color.clear, new Color(1f, 1f, 1f, 0.14f), 1f);
            // O avatar: ombros e cabeça.
            p.fillColor = new Color(0.7f, 0.7f, 0.75f);
            p.BeginPath();
            p.MoveTo(Middle + new Vector2(-11f, -3f));
            p.LineTo(Middle + new Vector2(11f, -3f));
            p.LineTo(Middle + new Vector2(8f, 5f));
            p.LineTo(Middle + new Vector2(-8f, 5f));
            p.ClosePath();
            p.Fill();
            Ring(Middle, 5.5f, new Color(0.92f, 0.92f, 0.95f), new Color(0f, 0f, 0f, 0.5f), 1f);
            // A câmera, com o que ela vê.
            var eye = Middle + Vector2.up * (Reach + 1f);
            p.fillColor = new Color(1f, 1f, 1f, 0.05f);
            p.BeginPath();
            p.MoveTo(eye);
            p.LineTo(Middle + new Vector2(-Reach * 0.5f, 0f));
            p.LineTo(Middle + new Vector2(Reach * 0.5f, 0f));
            p.ClosePath();
            p.Fill();
            p.fillColor = new Color(0.9f, 0.22f, 0.21f);
            p.BeginPath();
            p.MoveTo(eye + new Vector2(-8f, 6f));
            p.LineTo(eye + new Vector2(8f, 6f));
            p.LineTo(eye + new Vector2(0f, -6f));
            p.ClosePath();
            p.Fill();
            for (var n = 0; n < 3; n++) {
                var i = (_chosen() + 1 + n) % 3;
                var l = s.look.Light(i);
                var on = i == _chosen();
                if (l.on) {
                    p.strokeColor = new Color(l.Shade.r, l.Shade.g, l.Shade.b, 0.6f);
                    p.lineWidth = 2f;
                    p.BeginPath();
                    p.MoveTo(Spot(i));
                    p.LineTo(Middle + (Spot(i) - Middle).normalized * 13f);
                    p.Stroke();
                }
                Ring(Spot(i), on ? 9f : 7f, l.on ? l.Shade : new Color(0.16f, 0.16f, 0.18f), on ? new Color(0.9f, 0.22f, 0.21f) : new Color(0f, 0f, 0f, 0.7f), on ? 3f : 1.5f);
            }
        }
    }
}
