using System;
using System.Collections.Generic;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Os ossos numa câmera: acende o que está debaixo do cursor, escolhe com o clique, gira pelos aros e arrasta mão, pé e quadril.
    /// A tela do jogo e a aba Scene têm um cada, com a mesma pose.
    /// </summary>
    public sealed class PoseTool : IDisposable {
        private const float RingPixels = 92f, Near = 9f, HandlePixels = 20f, DragFrom = 4f;
        public static readonly string[] AxisNames = { "X", "Y", "Z" };
        private static readonly Color[] AxisColors = { new Color32(0xFF, 0x4B, 0x45, 0xFF), new Color32(0x5B, 0xD9, 0x6A, 0xFF), new Color32(0x4A, 0xA8, 0xFF, 0xFF) };
        private static readonly Color Pale = new Color(1f, 1f, 1f, 0.42f), Amber = new Color32(0xFF, 0xB0, 0x3A, 0xFF), Red = new Color32(0xFF, 0x45, 0x40, 0xFF);
        private static readonly Bone[] Handles = { Bone.LeftHand, Bone.RightHand, Bone.LeftFoot, Bone.RightFoot, Bone.Hips };

        private enum Doing { Nothing, Pressed, Ring, Move, Reach, Swing }

        private readonly PoseDesk _desk;
        private readonly PoseArt _art = new PoseArt();
        private readonly Vector3[] _axes = new Vector3[3];
        private Camera _camera;
        private float _pixel;
        private Doing _doing;
        /// <summary>O aro e a seta debaixo do cursor. A seta 3 é o meio, que leva para qualquer lado.</summary>
        private int _ring = -1, _arrow = -1;
        private const int Middle = 3;
        private const float Long = 1.5f;
        private Bone _mover = Bone.LastBone;
        private Vector3 _root, _way;
        private Bone _over = Bone.LastBone, _bone = Bone.LastBone;
        private Vector2 _pressedAt, _lastPointer;
        private Vector3 _axis, _arm, _grip, _handStart, _pivot;
        private bool _flat;
        private Vector2 _slope;
        private float _asked, _lastAngle, _deep;

        public PoseTool(PoseDesk desk) => _desk = desk;

        /// <summary>O mouse é da pose até soltar o botão.</summary>
        public bool Dragging => _doing != Doing.Nothing;
        /// <summary>O cursor está em algo que responde ao clique.</summary>
        public bool Ready => Dragging || _ring >= 0 || _arrow >= 0 || _over != Bone.LastBone;
        /// <summary>Graus já girados pelo aro, ou null.</summary>
        public float? Angle { get; private set; }
        public Bone Selected => _desk.Editor.Selected;

        /// <summary>O que o clique faz agora.</summary>
        public string Hint {
            get {
                if (_doing == Doing.Ring) return $"{PoseEditor.NameOf(_bone)} · {AxisNames[_ring]} {Angle:+0;-0;0}°" + (Mathf.Abs((Angle ?? 0f) - _asked) > 1.5f ? " · limite da articulação" : "");
                if (_doing == Doing.Reach) return "Arrastando " + PoseEditor.NameOf(_bone) + " · a roda aproxima e afasta";
                if (_doing == Doing.Swing) return "Girando " + PoseEditor.NameOf(_bone);
                if (_doing == Doing.Move) return "Levando " + PoseEditor.NameOf(_bone) + (_arrow == Middle ? " · a roda aproxima e afasta" : "");
                if (_arrow >= 0) return "Arraste para levar " + PoseEditor.NameOf(Selected) + new[] { " para os lados", " para cima e para baixo", " para a frente e para trás", "" }[_arrow];
                if (_ring >= 0) return "Arraste para girar " + PoseEditor.NameOf(Selected) + " no eixo " + AxisNames[_ring];
                if (_over == Bone.LastBone) return null;
                return PoseEditor.NameOf(_over) + (PoseEditor.IsEnd(_over) ? " · arraste para levar " + (_over == Bone.LeftHand || _over == Bone.RightHand ? "o braço" : "a perna")
                    : _over == Bone.Hips ? " · arraste para mover o corpo" : " · clique escolhe, arraste gira");
            }
        }

        // Entrada --------------------------------------------------------------------------

        /// <param name="pointer">Em pixels da câmera, com a origem embaixo.</param>
        /// <param name="free">O cursor está sobre a cena, e não sobre um painel.</param>
        public void Tick(Camera camera, Vector2 pointer, bool press, bool hold, float wheel, bool free) {
            _camera = camera;
            var on = _desk.On && camera != null;
            if (!on) {
                Drop();
                _over = Bone.LastBone;
                _ring = _arrow = -1;
                _art.Aim(null);
                return;
            }
            var p = _desk.Editor;
            if (_doing == Doing.Nothing) {
                Look(p, pointer, free);
                if (press && free) Press(p, pointer);
            } else if (!hold) Drop();
            else Pull(p, pointer, wheel);
            _lastPointer = pointer;
        }

        private float PixelAt(Vector3 at) {
            var depth = Vector3.Dot(at - _camera.transform.position, _camera.transform.forward);
            return _camera.orthographic ? 2f * _camera.orthographicSize / _camera.pixelHeight : 2f * Mathf.Max(depth, 0.01f) * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / _camera.pixelHeight;
        }

        /// <summary>Medida da tela: os traços têm o mesmo tamanho em qualquer resolução.</summary>
        private float Unit => Mathf.Max(0.6f, _camera.pixelHeight / 800f);
        private float RingSize(Vector3 at) => PixelAt(at) * RingPixels * Unit;

        private Vector2 Screen(Vector3 at) {
            var s = _camera.WorldToScreenPoint(at);
            return s.z > 0f ? new Vector2(s.x, s.y) : new Vector2(-1e5f, -1e5f);
        }

        private bool Center(PoseEditor p, out Vector3 at, out Transform bone) {
            at = default;
            if (!p.Bones.TryGetValue(p.Selected, out bone) || bone == null) return false;
            at = bone.position;
            return true;
        }

        private void Turns(PoseEditor p, Transform bone) {
            var local = p.Body.Axes(p.Selected, PoseDesk.Limits);
            for (var i = 0; i < 3; i++) _axes[i] = bone.rotation * local[i];
        }

        private Vector3 Way(int i) => _desk.Editor.Animator.transform.rotation * (i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward);
        private static Bone Mover(PoseEditor p, Bone b) => PoseBody.Mover(k => p.Bones.TryGetValue(k, out var t) && t != null, b);

        /// <summary>Uma seta quase de frente para a câmera não tem para onde ser puxada.</summary>
        private bool Arrow(Vector3 at, int i, out Vector3 from, out Vector3 tip) {
            var size = RingSize(at);
            (from, tip) = (at + Way(i) * size * 0.2f, at + Way(i) * size * Long);
            // Quem só gira em volta de outro osso não estica: a seta que aponta ao longo dele não teria para onde ir.
            var p = _desk.Editor;
            if (_doing == Doing.Nothing || _arrow != i) {
                var mover = Mover(p, p.Selected);
                if (mover != p.Selected && mover != Bone.LastBone && mover != Bone.Hips && Mathf.Abs(Vector3.Dot((at - p.Bones[mover].position).normalized, Way(i))) > 0.9f) return false;
            }
            return (Screen(tip) - Screen(at)).magnitude > RingPixels * Unit * 0.45f && Screen(tip).x > -9e4f;
        }

        private static float ToLine(Vector2 p, Vector2 a, Vector2 b) => Vector2.Distance(p, a + (b - a) * Mathf.Clamp01(Vector2.Dot(p - a, b - a) / Mathf.Max((b - a).sqrMagnitude, 1e-4f)));

        private void Look(PoseEditor p, Vector2 pointer, bool free) {
            _ring = _arrow = -1;
            var before = _over;
            _over = Bone.LastBone;
            if (!free) return;
            if (Center(p, out var at, out var bone)) {
                Turns(p, bone);
                var best = Near * Unit;
                var size = RingSize(at);
                if (Mover(p, p.Selected) != Bone.LastBone) {
                    if (Vector2.Distance(pointer, Screen(at)) < 10f * Unit) { _arrow = Middle; return; }
                    for (var i = 0; i < 3; i++) {
                        if (!Arrow(at, i, out var a, out var b)) continue;
                        // A ponta passa do aro e é toda da seta.
                        var d = Mathf.Min(ToLine(pointer, Screen(a), Screen(b)), Vector2.Distance(pointer, Screen(b)) - 6f * Unit);
                        if (d < best) (best, _arrow) = (d, i);
                    }
                }
                for (var i = 0; i < 3; i++) {
                    if (_axes[i] == Vector3.zero) continue;
                    var side = Side(_axes[i]);
                    for (var k = 0; k < 72; k++) {
                        var away = Quaternion.AngleAxis(k * 5f, _axes[i]) * side;
                        // A metade de trás do aro passa por dentro do corpo e cede para a da frente.
                        var d = Vector2.Distance(Screen(at + away * size), pointer) + (Vector3.Dot(away, _camera.transform.forward) > 0.15f ? 3f * Unit : 0f);
                        if (d >= best) continue;
                        best = d;
                        _arrow = -1;
                        _ring = i;
                        _arm = away * size;
                    }
                }
                if (_ring >= 0 || _arrow >= 0) return;
            }
            var close = HandlePixels * Unit;
            foreach (var h in Handles) {
                if (!p.Bones.TryGetValue(h, out var t) || t == null) continue;
                var d = Vector2.Distance(Screen(Grip(p, h)), pointer);
                if (d >= close) continue;
                close = d;
                _over = h;
            }
            if (_over != Bone.LastBone) return;
            var under = _art.Under;
            // De longe os dedos são só a mão.
            if (PoseEditor.IsFinger(under) && Hand(under) is var hand && p.Bones.TryGetValue(hand, out var palm) && PixelAt(palm.position) * 260f * Unit > _desk.Subject.Body.EyeHeight * 0.4f) under = hand;
            _over = p.Bones.ContainsKey(under) ? under : Bone.LastBone;
        }

        private static Bone Hand(Bone finger) => PoseBody.IsLeft(finger) ? Bone.LeftHand : Bone.RightHand;

        /// <summary>O ponto de arrastar fica no meio da palma ou do pé, e não no pulso.</summary>
        private static Vector3 Grip(PoseEditor p, Bone b) {
            var at = p.Bones[b].position;
            var next = b == Bone.LeftHand ? Bone.LeftMiddleProximal : b == Bone.RightHand ? Bone.RightMiddleProximal : b == Bone.LeftFoot ? Bone.LeftToes : b == Bone.RightFoot ? Bone.RightToes : Bone.LastBone;
            return p.Bones.TryGetValue(next, out var t) && t != null ? Vector3.Lerp(at, t.position, 0.55f) : at;
        }

        private static Vector3 Side(Vector3 axis) => Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;

        private void Press(PoseEditor p, Vector2 pointer) {
            _pressedAt = pointer;
            _asked = 0f;
            _deep = 0f;
            if (_ring >= 0) {
                _bone = p.Selected;
                _pivot = p.Bones[_bone].position;
                _axis = _axes[_ring].normalized;
                _arm = Vector3.ProjectOnPlane(_arm, _axis);
                _flat = Mathf.Abs(Vector3.Dot((_pivot - _camera.transform.position).normalized, _axis)) > 0.3f;
                Vector2 a = Screen(_pivot + _arm), b = Screen(_pivot + Quaternion.AngleAxis(4f, _axis) * _arm);
                // De perfil o aro vira uma linha: o giro passa a ser o quanto o mouse anda ao longo dela.
                _slope = (b - a) / 4f;
                _slope = _slope.sqrMagnitude > 1e-6f ? _slope / _slope.sqrMagnitude : Vector2.right;
                _lastAngle = Around(pointer);
                p.Grab(_bone);
                Angle = 0f;
                _doing = Doing.Ring;
                return;
            }
            if (_arrow >= 0) {
                _bone = p.Selected;
                _pivot = p.Bones[_bone].position;
                _mover = Mover(p, _bone);
                _root = p.Bones[_mover].position;
                _way = _arrow == Middle ? Vector3.zero : Way(_arrow);
                // Quanto a seta anda na tela para cada metro.
                var part = PixelAt(_pivot) * 20f;
                _slope = (Screen(_pivot + _way * part) - Screen(_pivot)) / part;
                p.Grab(PoseEditor.IsEnd(_bone) ? _bone : _mover);
                _doing = Doing.Move;
                return;
            }
            if (_over == Bone.LastBone) {
                p.Select(Bone.LastBone);
                return;
            }
            _bone = _over;
            p.Select(_bone);
            _pivot = p.Bones[_bone].position;
            _handStart = _pivot;
            _doing = Doing.Pressed;
        }

        /// <summary>Ângulo do cursor em volta do eixo.</summary>
        private float Around(Vector2 pointer) {
            var ray = _camera.ScreenPointToRay(pointer);
            var plane = new Plane(_axis, _pivot);
            if (!plane.Raycast(ray, out var d)) return _lastAngle;
            var v = ray.GetPoint(d) - _pivot;
            return v.sqrMagnitude < 1e-10f ? _lastAngle : Vector3.SignedAngle(_arm, v, _axis);
        }

        private Vector3 OnPlane(Vector2 pointer, Vector3 through) {
            var ray = _camera.ScreenPointToRay(pointer);
            return new Plane(_camera.transform.forward, through).Raycast(ray, out var d) ? ray.GetPoint(d) : through;
        }

        private void Pull(PoseEditor p, Vector2 pointer, float wheel) {
            if (_doing == Doing.Pressed) {
                if (Vector2.Distance(pointer, _pressedAt) < DragFrom * Unit) return;
                _doing = PoseEditor.IsEnd(_bone) || _bone == Bone.Hips ? Doing.Reach : Doing.Swing;
                _grip = OnPlane(_pressedAt, _pivot);
                p.Grab(_bone);
            }
            switch (_doing) {
                case Doing.Ring:
                    if (_flat) {
                        var now = Around(pointer);
                        _asked += Mathf.DeltaAngle(_lastAngle, now);
                        _lastAngle = now;
                    } else _asked = Vector2.Dot(pointer - _pressedAt, _slope);
                    Angle = p.Spin(_bone, _axis, _asked);
                    break;
                case Doing.Move: {
                    if (_arrow == Middle) _deep += wheel * _desk.Subject.Body.EyeHeight * 0.03f;
                    var by = _arrow == Middle ? OnPlane(pointer, _pivot) - OnPlane(_pressedAt, _pivot) + _camera.transform.forward * _deep : _way * (Vector2.Dot(pointer - _pressedAt, _slope) / Mathf.Max(_slope.sqrMagnitude, 1e-4f));
                    if (PoseEditor.IsEnd(_bone)) p.Drag(_bone, _pivot + by);
                    else if (_mover == Bone.Hips) p.Drag(Bone.Hips, _root + by);
                    else {
                        PoseBody.Between(_pivot - _root, _pivot + by - _root, out var angle, out var axis);
                        p.Spin(_mover, axis, angle);
                    }
                    break;
                }
                case Doing.Reach:
                    _deep += wheel * _desk.Subject.Body.EyeHeight * 0.03f;
                    p.Drag(_bone, _handStart + OnPlane(pointer, _pivot) - _grip + _camera.transform.forward * _deep);
                    break;
                case Doing.Swing: {
                    // O ponto da pele que foi pego segue o cursor, girando em volta da junta.
                    Vector3 from = _grip - _pivot, to = OnPlane(pointer, _pivot) - _pivot;
                    if (from.magnitude < PixelAt(_pivot) * 12f) from = to.normalized * 0.001f + from;
                    PoseBody.Between(from, to, out var angle, out var axis);
                    p.Spin(_bone, axis, angle);
                    break;
                }
            }
        }

        private void Drop() {
            if (_doing == Doing.Nothing) return;
            _doing = Doing.Nothing;
            Angle = null;
            _desk.Editor.Drop();
        }

        // Desenho ----------------------------------------------------------------------------

        /// <summary>Depois que os ossos já estão no lugar do quadro.</summary>
        public void Draw(float dt) {
            if (!_desk.On || _camera == null) return;
            var p = _desk.Editor;
            _art.Aim(_camera);
            _art.Clear();
            var hot = _doing == Doing.Nothing ? _over : Bone.LastBone;
            var soft = 1f - Mathf.Exp(-dt * 14f);
            for (var i = 0; i < 55; i++) {
                var b = (Bone)i;
                _art.On[i] = Mathf.Lerp(_art.On[i], Chain(b, p.Selected) * (Dragging ? 0.55f : 0.8f), soft);
                _art.Hot[i] = Mathf.Lerp(_art.Hot[i], Chain(b, hot) * 0.9f, soft);
            }
            Skeleton(p, hot);
            Marks(p, hot);
            Rings(p);
            _art.Draw(p.Animator, _lastPointer, _doing == Doing.Nothing);
        }

        /// <summary>1 no osso, menos nos que ele leva. Mão e pé também acendem o membro, que vai junto.</summary>
        private static float Chain(Bone b, Bone chosen) {
            if (chosen == Bone.LastBone) return 0f;
            if (b == chosen) return 1f;
            var v = 0.5f;
            for (var up = HumanTrait.GetParentBone((int)b); up >= 0; up = HumanTrait.GetParentBone(up), v *= 0.86f) if ((Bone)up == chosen) return v;
            if (!PoseEditor.IsEnd(chosen)) return 0f;
            var first = HumanTrait.GetParentBone((int)chosen);
            return (int)b == first ? 0.55f : (int)b == HumanTrait.GetParentBone(first) ? 0.38f : 0f;
        }

        private void Skeleton(PoseEditor p, Bone hot) {
            foreach (var kv in p.Bones) {
                if (kv.Value == null) continue;
                var finger = PoseEditor.IsFinger(kv.Key);
                var at = kv.Value.position;
                _pixel = PixelAt(at) * Unit;
                float on = Chain(kv.Key, p.Selected), warm = Chain(kv.Key, hot);
                if (finger && on < 0.1f && warm < 0.1f) continue;
                var c = on > warm ? Color.Lerp(Pale, Red, on * 1.4f) : Color.Lerp(Pale, Amber, warm * 1.4f);
                if (p.Holds(kv.Key) && on <= 0f && warm <= 0f) c = new Color(1f, 0.84f, 0.31f, 0.7f);
                var up = HumanTrait.GetParentBone((int)kv.Key);
                while (up >= 0 && !p.Bones.ContainsKey((Bone)up)) up = HumanTrait.GetParentBone(up);
                if (up >= 0) _art.Line(p.Bones[(Bone)up].position, at, _pixel * (finger ? 4f : 7f + 4f * Mathf.Max(on, warm)), new Color(c.r, c.g, c.b, c.a * 0.55f), c);
                _art.Dot(at, _pixel * (finger ? 7f : 12f + 5f * Mathf.Max(on, warm)), c);
            }
        }

        /// <summary>Argolas de arrastar em mãos, pés e quadril.</summary>
        private void Marks(PoseEditor p, Bone hot) {
            foreach (var h in Handles) {
                if (!p.Bones.TryGetValue(h, out var t) || t == null) continue;
                // Os aros do osso escolhido já ocupam o lugar da argola.
                var pulling = _doing == Doing.Reach && _bone == h;
                if (Dragging && !pulling) continue;
                var at = Grip(p, h);
                _pixel = PixelAt(at) * Unit;
                var c = pulling ? Red : h == hot ? Amber : new Color(1f, 1f, 1f, 0.75f);
                Circle(at, _camera.transform.right, _camera.transform.forward, _pixel * (h == hot || pulling ? 15f : 11f), _pixel * 7f, c, false);
            }
        }

        private void Circle(Vector3 at, Vector3 side, Vector3 axis, float radius, float width, Color c, bool dimBack) {
            const int steps = 64;
            var before = at + side * radius;
            var ca = Shade(side, c, dimBack);
            for (var i = 1; i <= steps; i++) {
                var away = Quaternion.AngleAxis(i * 360f / steps, axis) * side;
                var next = at + away * radius;
                var cb = Shade(away, c, dimBack);
                _art.Line(before, next, width, ca, cb);
                before = next;
                ca = cb;
            }
        }

        private Color Shade(Vector3 away, Color c, bool dimBack) {
            if (dimBack) c.a *= Mathf.Lerp(1f, 0.16f, Mathf.SmoothStep(0f, 1f, Vector3.Dot(away, _camera.transform.forward) * 1.6f + 0.35f));
            return c;
        }

        private void Rings(PoseEditor p) {
            if (!Center(p, out var at, out var bone) ) return;
            Turns(p, bone);
            var size = RingSize(at);
            _pixel = PixelAt(at) * Unit;
            for (var i = 0; i < 3; i++) {
                // Com outra coisa sendo puxada os aros ficam, apagados: o controle não some no meio do gesto.
                var turning = _doing != Doing.Nothing && _doing != Doing.Pressed;
                var axis = turning && i == _ring ? _axis : _axes[i];
                if (axis == Vector3.zero) continue;
                var c = AxisColors[i];
                var chosen = i == _ring && _arrow < 0;
                if (turning && !chosen) c.a = 0.45f; else if (!chosen) c.a = _ring >= 0 || _arrow >= 0 ? 0.5f : 0.9f;
                Circle(at, Side(axis), axis, size, _pixel * (chosen ? 13f : 8f), c, !chosen);
                if (!turning || !chosen) continue;
                var arm = _arm.normalized * size;
                var done = Angle ?? 0f;
                _art.Slice(at, arm, axis, Mathf.Clamp(done, -360f, 360f), new Color(c.r, c.g, c.b, 0.24f));
                _art.Line(at, at + arm, _pixel * 6f, new Color(1f, 1f, 1f, 0.2f), new Color(1f, 1f, 1f, 0.7f));
                var tip = at + Quaternion.AngleAxis(done, axis) * arm;
                _art.Line(at, tip, _pixel * 8f, c, c);
                _art.Dot(tip, _pixel * 20f, c);
            }
            Arrows(p, at);
        }

        /// <summary>Três setas e o ponto do meio, como na aba Scene.</summary>
        private void Arrows(PoseEditor p, Vector3 at) {
            if (Mover(p, p.Selected) == Bone.LastBone) return;
            var busy = _doing != Doing.Nothing && _doing != Doing.Pressed;
            for (var i = 0; i < 3; i++) {
                if (!Arrow(at, i, out var from, out var tip)) continue;
                var mine = _arrow == i;
                var c = mine ? Color.Lerp(AxisColors[i], Color.white, 0.35f) : AxisColors[i];
                c.a = busy && !mine ? 0.45f : !mine && (_ring >= 0 || _arrow >= 0) ? 0.5f : 1f;
                _art.Line(from, tip, _pixel * (mine ? 12f : 9f), c, c);
                // A cabeça da seta: duas abas de frente para a câmera.
                var side = Vector3.Cross(Way(i), _camera.transform.forward).normalized * (_pixel * 8f);
                var back = tip - (tip - from).normalized * (_pixel * 17f);
                _art.Line(tip, back + side, _pixel * 9f, c, c);
                _art.Line(tip, back - side, _pixel * 9f, c, c);
            }
            _art.Dot(at, _pixel * (_arrow == Middle ? 30f : 24f), Red);
            _art.Dot(at, _pixel * (_arrow == Middle ? 21f : 16f), _arrow == Middle ? Amber : Color.white);
        }

        public void Dispose() {
            Drop();
            _art.Dispose();
        }
    }
}
