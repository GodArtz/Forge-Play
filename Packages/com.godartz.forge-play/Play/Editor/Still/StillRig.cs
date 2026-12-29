using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Os ossos em cima da foto, no modo 3D: escolher, girar pelos aros e arrastar mão, pé e quadril. A conta é a mesma do Play, do <see cref="PoseBody"/>.
    /// O desenho fica na janela, por cima da imagem: nunca sai na foto salva.
    /// </summary>
    internal sealed class StillRig : VisualElement {
        private enum Doing { Nothing, Pressed, Ring, Reach, Swing, Walk, Spin }

        private const float Near = 8f, DragFrom = 4f;
        private static readonly Color[] AxisColors = { new Color32(0xFF, 0x4B, 0x45, 0xFF), new Color32(0x5B, 0xD9, 0x6A, 0xFF), new Color32(0x4A, 0xA8, 0xFF, 0xFF) };
        private static readonly Color Pale = new Color(1f, 1f, 1f, 0.38f), Amber = new Color32(0xFF, 0xB0, 0x3A, 0xFF), Red = new Color32(0xFF, 0x45, 0x40, 0xFF), Bent = new Color(1f, 0.84f, 0.31f, 0.8f), Shade = new Color(0f, 0f, 0f, 0.45f);
        private static readonly Bone[] Handles = { Bone.LeftHand, Bone.RightHand, Bone.LeftFoot, Bone.RightFoot, Bone.Hips };

        private readonly Func<StillStage> _stage;
        private readonly Func<StillShot> _shot;
        private readonly Action<string, Action<StillShot>> _change;
        private readonly Label _name;
        private readonly Vector3[] _axes = new Vector3[3];

        private Doing _doing;
        private int _ring = -1, _gesture;
        private (int who, Bone bone) _over = (0, Bone.LastBone);
        private Vector2 _pressedAt, _slope;
        private Vector3 _pivot, _axis, _arm, _grip;
        private bool _flat, _bake;
        private float _asked, _lastAngle, _angle, _deep;
        private List<StillShot.Bend> _from;
        // O pé da foto: levar pelo chão e girar cada personagem.
        private const float Round = 12f, Small = 9f;
        private readonly List<(int who, Vector2 at)> _badges = new List<(int, Vector2)>();
        private readonly List<Label> _numbers = new List<Label>();
        private (int who, bool spin) _badge = (-1, false);
        private Vector3 _stood, _walked;
        private float _faced, _touch;
        private bool _backed;

        public int Who { get; private set; }
        public Bone Selected { get; private set; } = Bone.LastBone;
        public bool Dragging => _doing != Doing.Nothing && _doing != Doing.Pressed && (_moving || _doing != Doing.Walk && _doing != Doing.Spin);
        /// <summary>Quem escolheu outro osso, pelo mouse.</summary>
        public Action Picked;

        public StillRig(Func<StillStage> stage, Func<StillShot> shot, Action<string, Action<StillShot>> change) {
            (_stage, _shot, _change) = (stage, shot, change);
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0f;
            style.overflow = Overflow.Hidden;
            Add(_name = new Label { pickingMode = PickingMode.Ignore });
            _name.AddToClassList("forge-bone-tag");
            for (var i = 0; i <= StillShot.MostClones; i++) {
                var n = new Label((i + 1).ToString()) { pickingMode = PickingMode.Ignore };
                n.AddToClassList("forge-badge-number");
                _numbers.Add(n);
                Add(n);
            }
            generateVisualContent += Draw;
        }

        /// <summary>Os ossos respondem ao mouse. Fora disso, só os números no pé de cada um.</summary>
        public Func<bool> Bones = () => true;

        // Medidas --------------------------------------------------------------------------

        private Camera Eye => _stage().Camera;
        private StillSitter Sitter(int who) => _stage().Sitters[Mathf.Clamp(who, 0, _stage().People - 1)];
        private float Wide => Mathf.Max(1f, layout.width);
        private float Tall => Mathf.Max(1f, layout.height);
        private float RingSize => Mathf.Clamp(Tall * 0.13f, 34f, 92f);

        private Vector2 Screen(Vector3 at) {
            var v = Eye.WorldToViewportPoint(at);
            return v.z > 0f ? new Vector2(v.x * Wide, (1f - v.y) * Tall) : new Vector2(-1e5f, -1e5f);
        }

        private Ray RayAt(Vector2 p) => Eye.ViewportPointToRay(new Vector3(p.x / Wide, 1f - p.y / Tall, 0f));

        /// <summary>Quanto vale um ponto da janela, em metros, na distância daquele lugar.</summary>
        private float PixelAt(Vector3 at) {
            var depth = Vector3.Dot(at - Eye.transform.position, Eye.transform.forward);
            return 2f * Mathf.Max(depth, 0.01f) * Mathf.Tan(Eye.fieldOfView * 0.5f * Mathf.Deg2Rad) / Tall;
        }

        private Vector3 OnPlane(Vector2 p, Vector3 through) {
            var ray = RayAt(p);
            return new Plane(Eye.transform.forward, through).Raycast(ray, out var d) ? ray.GetPoint(d) : through;
        }

        private static Bone Next(Bone b) => b == Bone.LeftHand ? Bone.LeftMiddleProximal : b == Bone.RightHand ? Bone.RightMiddleProximal : b == Bone.LeftFoot ? Bone.LeftToes : b == Bone.RightFoot ? Bone.RightToes : Bone.LastBone;

        /// <summary>O ponto de arrastar fica no meio da palma ou do pé, e não no pulso.</summary>
        private static Vector3 Grip(StillSitter c, Bone b) {
            var at = c.BoneOf(b).position;
            var n = Next(b) == Bone.LastBone ? null : c.BoneOf(Next(b));
            return n != null ? Vector3.Lerp(at, n.position, 0.55f) : at;
        }

        /// <summary>Pai humanoide mais próximo que este avatar tem.</summary>
        private static Transform Up(StillSitter c, Bone b) {
            for (var p = HumanTrait.GetParentBone((int)b); p >= 0; p = HumanTrait.GetParentBone(p)) if (c.BoneOf((Bone)p) is { } t && t != null) return t;
            return null;
        }

        /// <summary>Os dedos só aparecem na mão escolhida: de longe seriam um borrão.</summary>
        private bool Shows(int who, Bone b) {
            if (!PoseEditor.IsFinger(b)) return true;
            if (who != Who || Selected == Bone.LastBone) return false;
            var left = PoseBody.IsLeft(b);
            return Selected == (left ? Bone.LeftHand : Bone.RightHand) || PoseEditor.IsFinger(Selected) && PoseBody.IsLeft(Selected) == left;
        }

        // Lugar no chão --------------------------------------------------------------------

        /// <summary>Um número debaixo dos pés de cada um, sempre dentro da foto. Só com mais de uma pessoa.</summary>
        private void Badges() {
            _badges.Clear();
            if (_stage() is not { Alive: true } s || s.People < 2) return;
            for (var i = 0; i < s.People; i++) {
                var at = Screen(s.Sitters[i].Body.position);
                if (at.x < -9e4f) continue;
                at = new Vector2(Mathf.Clamp(at.x, 18f, Wide - 44f), Mathf.Clamp(at.y + 22f, 18f, Tall - 18f));
                // Um atrás do outro: o número de trás sobe.
                while (at.y > 18f && _badges.Exists(b => Mathf.Abs(b.at.x - at.x) < 50f && Mathf.Abs(b.at.y - at.y) < 26f)) at.y -= 4f;
                _badges.Add((i, at));
            }
        }

        private static Vector2 SpinAt(Vector2 badge) => badge + new Vector2(Round + Small + 5f, 0f);

        private bool FindBadge(Vector2 p) {
            _badge = (-1, false);
            Badges();
            foreach (var (who, at) in _badges) {
                if (Vector2.Distance(p, at) < Round + 4f) _badge = (who, false);
                else if (Vector2.Distance(p, SpinAt(at)) < Small + 3f) _badge = (who, true);
            }
            return _badge.who >= 0;
        }

        /// <summary>De quem é o corpo debaixo do ponteiro, ou -1.</summary>
        public int PersonAt(Vector2 p) {
            if (_stage() is not { Alive: true } s) return -1;
            var (best, near) = (-1, float.MaxValue);
            for (var who = 0; who < s.People; who++) {
                var c = Sitter(who);
                var d = float.MaxValue;
                if (c.Human) {
                    foreach (var (b, _) in PoseEditor.Names) if (!PoseEditor.IsFinger(b) && c.BoneOf(b) is { } t && t != null) d = Mathf.Min(d, Away(c, b, t, p));
                } else {
                    Vector2 a = Screen(c.Body.position), way = Screen(c.Body.position + Vector3.up * c.Eye) - a;
                    d = Vector2.Distance(p, a + way * Mathf.Clamp01(Vector2.Dot(p - a, way) / Mathf.Max(way.sqrMagnitude, 1e-4f))) / Mathf.Max(9f, way.magnitude * 0.25f);
                }
                if (d > 1.5f) continue;
                d = Mathf.Max(d, 1f) + Vector3.Distance(c.Body.position, Eye.transform.position) / c.Eye * 2f;
                if (d < near) (near, best) = (d, who);
            }
            return best;
        }

        private void Grab() {
            _gesture++;
            var c = Sitter(Who);
            (_stood, _walked, _faced, _deep) = (c.Body.position, c.Body.position, c.Body.eulerAngles.y, 0f);
            _backed = Vector3.Dot(c.Body.forward, Eye.transform.forward) > 0f;
            _touch = PoseDesk.Solid ? _stage().Touch(Who) : 0f;
        }

        private void Carry(Vector2 p) {
            var s = _stage();
            var by = p - _pressedAt;
            var turn = _faced;
            var goal = _stood;
            if (_doing == Doing.Spin) turn += by.x * (_backed ? 0.7f : -0.7f);
            else {
                var px = PixelAt(_stood);
                var ahead = Vector3.ProjectOnPlane(Eye.transform.forward, Vector3.up).normalized;
                // Quase rente ao chão, um ponto da tela seriam metros: a conta para em três vezes.
                var gain = Mathf.Min(3f, 1f / Mathf.Max(0.05f, Mathf.Abs(Eye.transform.forward.y)));
                goal += Vector3.ProjectOnPlane(Eye.transform.right, Vector3.up).normalized * (by.x * px) + ahead * (_deep - by.y * px * gain);
                goal = Vector3.ClampMagnitude(new Vector3(goal.x, 0f, goal.z), s.Eye * 6f) + Vector3.up * goal.y;
            }
            _walked = PoseDesk.Solid ? s.Walk(Who, _doing == Doing.Spin ? _stood : _walked, goal, turn, _touch) : goal;
            var place = _walked / s.Eye;
            _change("osso " + _gesture, shot => {
                s.Loose(shot);
                var one = shot.One(Who);
                one.place = place;
                if (_doing == Doing.Spin) one.turn = Mathf.DeltaAngle(0f, turn);
            });
            MarkDirtyRepaint();
        }

        // Escolher -------------------------------------------------------------------------

        public void Select(int who, Bone bone) {
            (Who, Selected) = (who, bone);
            _ring = -1;
            MarkDirtyRepaint();
            Picked?.Invoke();
        }

        /// <summary>Um avatar trocado, ou uma dupla que virou solo.</summary>
        public void Settle() {
            if (_stage() is not { } s || Who < s.People && (Selected == Bone.LastBone || Sitter(Who).BoneOf(Selected) != null)) return;
            (Who, Selected) = (Who < s.People ? Who : 0, Bone.LastBone);
        }

        /// <param name="p">Em pontos da janela, a partir do canto de cima da foto.</param>
        public void Hover(Vector2 p) {
            if (_doing != Doing.Nothing) return;
            var (ring, over, badge) = (_ring, _over, _badge);
            Find(p);
            if (ring != _ring || over != _over || badge != _badge) MarkDirtyRepaint();
        }

        public void Leave() {
            if (_doing != Doing.Nothing) return;
            (_ring, _over, _badge) = (-1, (0, Bone.LastBone), (-1, false));
            MarkDirtyRepaint();
        }

        private void Turns(StillSitter c, Transform bone) {
            var local = c.Joints.Axes(Selected, PoseDesk.Limits);
            for (var i = 0; i < 3; i++) _axes[i] = bone.rotation * local[i];
        }

        private static Vector3 Side(Vector3 axis) => Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;

        private void Find(Vector2 p) {
            (_ring, _over) = (-1, (0, Bone.LastBone));
            if (_stage() is not { Alive: true } s) return;
            Settle();
            if (FindBadge(p) || !Bones()) return;
            if (Selected != Bone.LastBone) {
                var c = Sitter(Who);
                var bone = c.BoneOf(Selected);
                Turns(c, bone);
                var size = RingSize * PixelAt(bone.position);
                var best = Near;
                for (var i = 0; i < 3; i++) {
                    if (_axes[i] == Vector3.zero) continue;
                    var side = Side(_axes[i]);
                    for (var k = 0; k < 72; k++) {
                        var away = Quaternion.AngleAxis(k * 5f, _axes[i]) * side;
                        // A metade de trás passa por dentro do corpo e cede para a da frente.
                        var d = Vector2.Distance(Screen(bone.position + away * size), p) + (Vector3.Dot(away, Eye.transform.forward) > 0.15f ? 3f : 0f);
                        if (d >= best) continue;
                        (best, _ring, _arm) = (d, i, away * size);
                    }
                }
                if (_ring >= 0) return;
            }
            var near = float.MaxValue;
            for (var who = 0; who < s.People; who++) {
                var c = Sitter(who);
                if (!c.Human) continue;
                foreach (var (b, _) in PoseEditor.Names) {
                    var t = c.BoneOf(b);
                    if (t == null || !Shows(who, b)) continue;
                    var d = Away(c, b, t, p) * (b == Bone.Head || Array.IndexOf(Handles, b) >= 0 && b != Bone.Hips ? 0.75f : 1f);
                    if (d >= 1f) continue;
                    // Um na frente do outro: quem está mais perto da câmera leva o clique.
                    d += Vector3.Dot(t.position - Eye.transform.position, Eye.transform.forward) / c.Eye * 2f;
                    if (d >= near) continue;
                    (near, _over) = (d, (who, b));
                }
            }
        }

        /// <summary>Distância do ponteiro ao osso: até 1 é dentro da grossura dele.</summary>
        private float Away(StillSitter c, Bone b, Transform t, Vector2 p) {
            var eye = c.Eye;
            Vector3 a = t.position, to = a;
            var thick = 0.035f;
            if (b == Bone.Head) { to = a + (c.Body.rotation * Vector3.up) * eye * 0.13f; c.Where(out _, out var turn); to = a + turn * Vector3.up * (eye * 0.13f); thick = 0.09f; }
            else if (b == Bone.LeftToes || b == Bone.RightToes) thick = 0.02f;
            else if (PoseEditor.IsFinger(b)) { thick = 0.007f; if (((int)b - (int)Bone.LeftThumbProximal) % 3 < 2 && c.BoneOf(b + 1) is { } f && f != null) to = f.position; }
            else if (Next(b) != Bone.LastBone) { if (c.BoneOf(Next(b)) is { } n && n != null) to = n.position; }
            else {
                // O osso vai até o filho dele: o que tem este como pai mais próximo.
                foreach (var (k, _) in PoseEditor.Names) {
                    if (PoseBody.IsSide(k) != PoseBody.IsSide(b) || c.BoneOf(k) is not { } child || child == null || Up(c, k) != t) continue;
                    to = child.position;
                    break;
                }
                if (!PoseBody.IsSide(b)) thick = b == Bone.Neck ? 0.03f : 0.065f;
            }
            Vector2 sa = Screen(a), sb = Screen(to), way = sb - sa;
            var at = way.sqrMagnitude < 1e-4f ? 0f : Mathf.Clamp01(Vector2.Dot(p - sa, way) / way.sqrMagnitude);
            return Vector2.Distance(p, sa + way * at) / Mathf.Max(PoseEditor.IsFinger(b) ? 5f : 9f, thick * eye / PixelAt(a));
        }

        /// <summary>O osso debaixo do ponteiro, para abrir a página da pose já com ele.</summary>
        public bool Pick(Vector2 p) {
            Find(p);
            if (_over.bone == Bone.LastBone) return false;
            Select(_over.who, _over.bone);
            return true;
        }

        // Mexer ----------------------------------------------------------------------------

        /// <summary>Verdadeiro se pegou um osso ou um aro. Falso: o arrasto é da câmera.</summary>
        public bool Press(Vector2 p) {
            if (_stage() is not { Alive: true }) return false;
            Find(p);
            _pressedAt = p;
            (_asked, _deep, _angle) = (0f, 0f, 0f);
            if (_badge.who >= 0) {
                Select(_badge.who, Bone.LastBone);
                Grab();
                _doing = _badge.spin ? Doing.Spin : Doing.Walk;
                return true;
            }
            if (!Bones()) return false;
            if (_ring >= 0) {
                var c = Sitter(Who);
                _pivot = c.BoneOf(Selected).position;
                _axis = _axes[_ring].normalized;
                _arm = Vector3.ProjectOnPlane(_arm, _axis);
                _flat = Mathf.Abs(Vector3.Dot((_pivot - Eye.transform.position).normalized, _axis)) > 0.3f;
                // De perfil o aro vira uma linha: o giro passa a ser o quanto o mouse anda ao longo dela.
                _slope = (Screen(_pivot + Quaternion.AngleAxis(4f, _axis) * _arm) - Screen(_pivot + _arm)) / 4f;
                _slope = _slope.sqrMagnitude > 1e-6f ? _slope / _slope.sqrMagnitude : Vector2.right;
                _lastAngle = Around(p);
                Begin();
                _doing = Doing.Ring;
                MarkDirtyRepaint();
                return true;
            }
            if (_over.bone == Bone.LastBone) return false;
            Select(_over.who, _over.bone);
            _pivot = Sitter(Who).BoneOf(Selected).position;
            _doing = Doing.Pressed;
            return true;
        }

        private float Around(Vector2 p) {
            var ray = RayAt(p);
            if (!new Plane(_axis, _pivot).Raycast(ray, out var d)) return _lastAngle;
            var v = ray.GetPoint(d) - _pivot;
            return v.sqrMagnitude < 1e-10f ? _lastAngle : Vector3.SignedAngle(_arm, v, _axis);
        }

        /// <summary>O gesto parte sempre da pose em que o corpo estava: ir e voltar dá no mesmo lugar.</summary>
        /// <param name="about">Um arrasto do mouse, que o outro lado pode copiar.</param>
        private void Begin(bool about = true) {
            _gesture++;
            var s = _shot();
            _from = s.bends.Select(b => b.Copy()).ToList();
            var c = Sitter(Who);
            var one = s.One(Who);
            // Virar a cabeça à mão assume o lugar de quem a virava para a câmera ou para a companhia.
            _bake = (Selected == Bone.Head || Selected == Bone.Neck) && s.team == "" && (one.looks || one.mate) && one.head > 0f;
            if (_bake) foreach (var b in new[] { Bone.Neck, Bone.Head }) if (c.BoneOf(b) is { } t && t != null) Put(_from, c, b, t.localRotation);
            c.Joints.Both = PoseDesk.Live && about;
            c.Joints.Toward = Quaternion.Inverse(c.Body.rotation) * -Eye.transform.forward;
            // Quem está na foto também é sólido: a mão se molda na pele dele.
            _stage().Company(Who, PoseDesk.Solid || !about);
            c.Joints.Near = s.team != "" || one.Teamed;
            c.Joints.Load(b => _bake && (b == Bone.Neck || b == Bone.Head) ? c.BoneOf(b).localRotation : c.Struck(b), c.StruckHips);
        }

        private void Put(List<StillShot.Bend> into, StillSitter c, Bone b, Quaternion local) => StillShot.Bend.Of(into, Who, b).turn = c.Turned(b, local);

        public void Pull(Vector2 p) {
            if (_doing == Doing.Nothing || _stage() == null) return;
            var c = Sitter(Who);
            if (_doing == Doing.Walk || _doing == Doing.Spin) {
                _lastPointer = p;
                if (_moving || Vector2.Distance(p, _pressedAt) >= DragFrom) { _moving = true; Carry(p); }
                return;
            }
            if (_doing == Doing.Pressed) {
                if (Vector2.Distance(p, _pressedAt) < DragFrom) return;
                _grip = OnPlane(_pressedAt, _pivot);
                Begin();
                _doing = PoseEditor.IsEnd(Selected) || Selected == Bone.Hips ? Doing.Reach : Doing.Swing;
            }
            var back = Quaternion.Inverse(c.Body.rotation);
            switch (_doing) {
                case Doing.Ring:
                    if (_flat) {
                        var now = Around(p);
                        _asked += Mathf.DeltaAngle(_lastAngle, now);
                        _lastAngle = now;
                    } else _asked = Vector2.Dot(p - _pressedAt, _slope);
                    _angle = c.Joints.Turn(Selected, back * _axis, _asked, PoseDesk.Follow, PoseDesk.Limits);
                    break;
                case Doing.Reach:
                    c.Joints.Drag(Selected, c.Body.InverseTransformPoint(_pivot + OnPlane(p, _pivot) - _grip + Eye.transform.forward * _deep), PoseDesk.Follow, PoseDesk.Limits);
                    break;
                case Doing.Swing: {
                    // O ponto da pele que foi pego segue o cursor, girando em volta da junta.
                    Vector3 from = _grip - _pivot, to = OnPlane(p, _pivot) - _pivot;
                    if (from.magnitude < PixelAt(_pivot) * 12f) from = to.normalized * 0.001f + from;
                    PoseBody.Between(from, to, out var angle, out var axis);
                    c.Joints.Turn(Selected, back * axis, angle, PoseDesk.Follow, PoseDesk.Limits);
                    break;
                }
            }
            _lastPointer = p;
            Take("osso " + _gesture, PoseDesk.Live);
        }

        private Vector2 _lastPointer;
        private bool _moving;

        /// <summary>A roda, com a mão ou o pé preso no mouse, leva para o fundo ou para perto.</summary>
        public bool Wheel(float way) {
            if (_doing != Doing.Reach && _doing != Doing.Walk) return false;
            _moving = true;
            _deep += way * Sitter(Who).Eye * (_doing == Doing.Walk ? 0.06f : 0.03f);
            Pull(_lastPointer);
            return true;
        }

        /// <summary>Quem mudou de lugar na conta passa a ser ajuste desta foto.</summary>
        private void Take(string key, bool both) {
            var c = Sitter(Who);
            var changed = c.Joints.Changed().ToList();
            if (both) {
                var sides = new HashSet<Bone>(changed.Select(k => k.bone).Where(PoseBody.IsSide));
                // No quadril os dois pés se mexem por conta própria; espelhar um no outro os tiraria do chão.
                if (sides.Count > 0 && !sides.Any(b => sides.Contains(PoseBody.Other(b)))) {
                    c.Joints.Mirror(sides);
                    changed = c.Joints.Changed().ToList();
                }
            }
            var next = _from.Select(b => b.Copy()).ToList();
            foreach (var (b, local) in changed) Put(next, c, b, local);
            if (c.Joints.MovedHips) StillShot.Bend.Of(next, Who, Bone.Hips).move = c.Moved(c.Joints.HipsLocal);
            next.RemoveAll(b => b.Nothing);
            _change(key, s => {
                s.bends = next;
                if (_bake) s.One(Who).head = 0f;
            });
            MarkDirtyRepaint();
        }

        public void Drop() {
            if (_doing == Doing.Nothing) return;
            // O corpo mudou de tamanho no quadro; quem fotografa não sai do lugar por isso.
            if (Dragging) _change("osso " + _gesture, s => _stage()?.Keep(s));
            _doing = Doing.Nothing;
            _moving = false;
            MarkDirtyRepaint();
        }

        // Ajuda ----------------------------------------------------------------------------

        /// <summary>Uma conta inteira num passo só.</summary>
        private void Once(Action<StillSitter> what, Bone about = Bone.LastBone) {
            var was = Selected;
            Selected = about;
            Begin(false);
            Selected = was;
            var c = Sitter(Who);
            what(c);
            Take("osso " + _gesture, false);
            _change("osso " + _gesture, s => _stage().Keep(s));
        }

        /// <summary>Arruma a pose de todos na foto, sem trocá-la, e deixa o rosto e o corpo à vista da câmera.</summary>
        /// <returns>O que foi corrigido.</returns>
        public List<string> Fix() {
            Settle();
            var all = new List<string>();
            var was = (Who, Selected);
            var s = _stage();
            // Primeiro os corpos: de nada serve arrumar um braço de quem está dentro de outro.
            _gesture++;
            for (var who = 1; who < s.People; who++) {
                var k = who;
                if (_shot().team == "" && !_shot().One(k).Teamed) _change("osso " + _gesture, shot => { if (s.Apart(shot, k)) all.Add($"{k + 1}ª: estava dentro de outro personagem"); });
            }
            for (var who = 0; who < s.People; who++) {
                if (!Sitter(who).Human) continue;
                Who = who;
                List<string> said = null;
                Sitter(who).Where(out var eyes, out _);
                Once(c => said = c.Joints.Fix(new HashSet<Bone>(_from.Where(b => b.who == Who).Select(b => (Bone)b.bone)), c.Pure, c.PureHips, c.Body.InverseTransformPoint(Eye.transform.position), c.Body.InverseTransformPoint(eyes)));
                all.AddRange(s.People > 1 ? said.Select(t => $"{who + 1}ª: {t}") : said);
            }
            (Who, Selected) = was;
            _change("osso " + _gesture, shot => all.AddRange(s.Face(shot)));
            return all;
        }

        public void Mirror(bool fromLeft) => Once(c => {
            c.Joints.Again();
            c.Joints.Mirror(c.Joints.Side(fromLeft));
        });

        public bool Bends(Bone b) => _shot().bends.Any(k => k.who == Who && k.bone == (int)b);

        public void Release(Bone b) {
            if (!Bends(b)) return;
            _gesture++;
            _change("osso " + _gesture, s => { s.bends.RemoveAll(k => k.who == Who && k.bone == (int)b); });
            _change("osso " + _gesture, s => _stage().Keep(s));
        }

        /// <summary>
        /// Vira a sola para a câmera com o que o tornozelo e o joelho deixam. O pé é o escolhido, ou o que já mostra mais a sola.
        /// </summary>
        /// <returns>O que dizer a quem pediu.</returns>
        public string Paw() {
            Settle();
            var c = Sitter(Who);
            var feet = new[] { Bone.LeftFoot, Bone.RightFoot };
            var j = c.Joints;
            Vector3 To(Bone f) => (Quaternion.Inverse(c.Body.rotation) * (Eye.transform.position - c.BoneOf(f).position)).normalized;
            float Seen(Bone f, Quaternion world) => Vector3.Dot(world * Quaternion.Inverse(j.Rest(f)) * Vector3.down, To(f));
            float SeenNow(Bone f) => Seen(f, Quaternion.Inverse(c.Body.rotation) * c.BoneOf(f).rotation);
            var legs = new[] { new[] { Bone.LeftUpperLeg, Bone.LeftLowerLeg, Bone.LeftFoot, Bone.LeftToes }, new[] { Bone.RightUpperLeg, Bone.RightLowerLeg, Bone.RightFoot, Bone.RightToes } };
            var side = Array.FindIndex(legs, l => l.Contains(Selected));
            // Um pé no alto conta mais: o de apoio não mostra a sola.
            if (side < 0) side = SeenNow(feet[0]) + c.BoneOf(feet[0]).position.y / c.Eye * 2f >= SeenNow(feet[1]) + c.BoneOf(feet[1]).position.y / c.Eye * 2f ? 0 : 1;
            var foot = feet[side];
            var knee = legs[side][1];
            var before = SeenNow(foot);
            var after = before;
            Once(k => {
                var pose = new Dictionary<Bone, Quaternion>();
                Quaternion Of(Bone b) => pose.TryGetValue(b, out var q) ? q : k.Struck(b);
                void Keep() { foreach (var (b, q) in j.Changed().ToList()) pose[b] = q; }
                // Um giro de cada vez, sempre o que mais aproxima a sola da câmera.
                for (var pass = 0; pass < 6; pass++) {
                    j.Load(Of, k.StruckHips);
                    var n = j.StartWorld(foot) * Quaternion.Inverse(j.Rest(foot)) * Vector3.down;
                    var best = Vector3.Dot(n, To(foot));
                    (Bone bone, Vector3 axis, float angle) move = (Bone.LastBone, default, 0f);
                    PoseBody.Between(n, To(foot), out var whole, out var straight);
                    var tries = new List<(Bone, Vector3, float)> { (foot, straight, whole), (foot, straight, whole * 0.5f) };
                    foreach (var b in new[] { foot, knee })
                        foreach (var a in j.Axes(b, true))
                            if (a != Vector3.zero) foreach (var d in new[] { -40f, -20f, -8f, 8f, 20f, 40f }) tries.Add((b, j.StartWorld(b) * a, b == foot ? d : d * 0.6f));
                    foreach (var (b, axis, angle) in tries) {
                        j.Turn(b, axis, angle, 0f, true);
                        var seen = Seen(foot, j.World(foot));
                        // O joelho só entra quando ajuda de verdade: a pose tem de continuar a mesma.
                        if (seen <= best + (b == knee ? 0.06f : 0.004f)) continue;
                        (best, move) = (seen, (b, axis, angle));
                    }
                    if (move.bone == Bone.LastBone) break;
                    j.Turn(move.bone, move.axis, move.angle, 0f, true);
                    Keep();
                    after = best;
                }
                j.Load(k.Struck, k.StruckHips);
                j.Set(pose);
            });
            Select(Who, foot);
            var name = PoseEditor.NameOf(foot);
            return after > 0.75f ? name + ": a sola está virada para a câmera"
                : after > before + 0.1f ? name + ": virou o que o tornozelo deixa. Para mostrar mais, arraste o pé para cima ou abaixe a câmera"
                : name + ": o tornozelo não vira mais que isso. Arraste o pé para cima ou abaixe a câmera e use de novo";
        }

        // Desenho --------------------------------------------------------------------------

        private void Draw(MeshGenerationContext ctx) {
            _name.style.display = DisplayStyle.None;
            foreach (var n in _numbers) n.style.display = DisplayStyle.None;
            if (_stage() is not { Alive: true } s || _shot() == null) return;
            Settle();
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;
            if (Bones()) {
                for (var who = 0; who < s.People; who++) if (Sitter(who).Human) Skeleton(p, who);
                Rings(p);
            }
            if (_doing == Doing.Ring || _doing == Doing.Reach || _doing == Doing.Swing) return;
            Badges();
            foreach (var (who, at) in _badges) Badge(p, who, at);
        }

        /// <summary>O número com quatro setas leva pelo chão; a bolinha com a seta em volta gira.</summary>
        private void Badge(Painter2D p, int who, Vector2 at) {
            bool mine = who == Who, walk = _badge == (who, false), spin = _badge == (who, true);
            if (_doing == Doing.Walk || _doing == Doing.Spin) (walk, spin) = (mine && _doing == Doing.Walk, mine && _doing == Doing.Spin);
            var fill = mine ? Red : new Color(0.1f, 0.1f, 0.12f, 0.85f);
            Dot(p, at, Round, fill, walk ? Amber : Color.white);
            p.fillColor = walk ? Amber : Color.white;
            for (var i = 0; i < 4; i++) {
                var way = i == 0 ? Vector2.up : i == 1 ? Vector2.right : i == 2 ? Vector2.down : Vector2.left;
                var side = new Vector2(-way.y, way.x) * 2.6f;
                p.BeginPath();
                p.MoveTo(at + way * 11f);
                p.LineTo(at + way * 7.8f + side);
                p.LineTo(at + way * 7.8f - side);
                p.ClosePath();
                p.Fill();
            }
            var turn = SpinAt(at);
            Dot(p, turn, Small, fill, spin ? Amber : Color.white);
            p.strokeColor = p.fillColor = spin ? Amber : Color.white;
            p.lineWidth = 1.6f;
            p.BeginPath();
            p.Arc(turn, 4.4f, 20f, 300f);
            p.Stroke();
            var tip = turn + new Vector2(Mathf.Cos(300f * Mathf.Deg2Rad), Mathf.Sin(300f * Mathf.Deg2Rad)) * 4.4f;
            p.BeginPath();
            p.MoveTo(tip + new Vector2(3.2f, 1.6f));
            p.LineTo(tip + new Vector2(-1.6f, -3f));
            p.LineTo(tip + new Vector2(-1.8f, 2.8f));
            p.ClosePath();
            p.Fill();
            var n = _numbers[who];
            n.style.display = DisplayStyle.Flex;
            n.style.left = at.x - 10f;
            n.style.top = at.y - 8f;
            if (!walk && !spin) return;
            _name.text = spin ? "Girar" + (_doing == Doing.Spin ? $"  {Mathf.DeltaAngle(0f, Sitter(who).Body.eulerAngles.y):0}°" : "") : "Levar pelo chão";
            _name.style.display = DisplayStyle.Flex;
            _name.style.left = Mathf.Clamp(at.x - 40f, 4f, Wide - 110f);
            _name.style.top = Mathf.Clamp(at.y - 38f, 4f, Tall - 24f);
        }

        private static void Stroke(Painter2D p, Vector2 a, Vector2 b, float width, Color c) {
            p.strokeColor = c;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        private static void Dot(Painter2D p, Vector2 at, float radius, Color fill, Color edge) {
            p.fillColor = fill;
            p.strokeColor = edge;
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.Arc(at, radius, 0f, 360f);
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        private void Skeleton(Painter2D p, int who) {
            var c = Sitter(who);
            var quiet = Dragging;
            foreach (var (b, _) in PoseEditor.Names) {
                var t = c.BoneOf(b);
                if (t == null || !Shows(who, b)) continue;
                bool chosen = who == Who && b == Selected, hot = _doing == Doing.Nothing && _ring < 0 && _over == (who, b);
                var col = chosen ? Red : hot ? Amber : Pale;
                if (quiet && !chosen) col.a *= 0.5f;
                var at = Screen(t.position);
                var up = Up(c, b);
                if (up != null && b != Bone.LeftUpperLeg && b != Bone.RightUpperLeg || up != null && !PoseBody.IsSide(b)) {
                    var from = Screen(up.position);
                    var line = Pale;
                    if (quiet) line.a *= 0.5f;
                    Stroke(p, from, at, 3f, new Color(0f, 0f, 0f, line.a * 0.6f));
                    Stroke(p, from, at, 1.4f, line);
                }
                var small = PoseEditor.IsFinger(b);
                var bent = _shot().bends.Any(k => k.who == who && k.bone == (int)b);
                if (Array.IndexOf(Handles, b) >= 0) {
                    // Argola: este se arrasta e leva o membro inteiro.
                    var g = Screen(Grip(c, b));
                    p.lineWidth = 5f;
                    p.strokeColor = Shade;
                    p.BeginPath(); p.Arc(g, hot || chosen ? 11f : 8.5f, 0f, 360f); p.ClosePath(); p.Stroke();
                    p.lineWidth = 2.4f;
                    p.strokeColor = chosen ? Red : hot ? Amber : new Color(1f, 1f, 1f, quiet ? 0.45f : 0.9f);
                    p.BeginPath(); p.Arc(g, hot || chosen ? 11f : 8.5f, 0f, 360f); p.ClosePath(); p.Stroke();
                    if (bent) Dot(p, g, 2.6f, Bent, Shade);
                } else Dot(p, at, small ? hot || chosen ? 4f : 2.4f : hot || chosen ? 6f : 3.6f, bent && !hot && !chosen ? Bent : col, Shade);
                if (!hot && !(chosen && _over.bone == Bone.LastBone)) continue;
                _name.text = PoseEditor.NameOf(b) + (chosen && Dragging && _doing == Doing.Ring ? $"  {_angle:0}°" : "");
                _name.style.display = DisplayStyle.Flex;
                _name.style.left = Mathf.Clamp(at.x + 16f, 4f, Wide - 90f);
                _name.style.top = Mathf.Clamp(at.y - 26f, 4f, Tall - 24f);
            }
        }

        private void Rings(Painter2D p) {
            if (Selected == Bone.LastBone || _doing == Doing.Reach || _doing == Doing.Swing) return;
            var c = Sitter(Who);
            var bone = c.BoneOf(Selected);
            if (bone == null) return;
            Turns(c, bone);
            var at = bone.position;
            var size = RingSize * PixelAt(at);
            for (var i = 0; i < 3; i++) {
                var turning = _doing == Doing.Ring;
                var axis = turning && i == _ring ? _axis : _axes[i];
                if (axis == Vector3.zero) continue;
                var chosen = i == _ring;
                var col = AxisColors[i];
                col.a = turning && !chosen ? 0.15f : !chosen && _ring >= 0 ? 0.55f : 1f;
                var side = Side(axis);
                if (turning && chosen) Slice(p, at, _arm.normalized * size, axis, col);
                foreach (var back in new[] { true, false }) {
                    // A metade de trás, apagada, mostra para que lado o aro está virado.
                    var tone = col;
                    if (back && !chosen) tone.a *= 0.28f;
                    foreach (var (wide, ink) in new[] { (chosen ? 6.5f : 4.5f, new Color(0f, 0f, 0f, tone.a * 0.4f)), (chosen ? 4f : 2.4f, tone) }) {
                        p.strokeColor = ink;
                        p.lineWidth = wide;
                        p.BeginPath();
                        var open = false;
                        for (var k = 0; k <= 64; k++) {
                            var away = Quaternion.AngleAxis(k * 360f / 64f, axis) * side;
                            if (Vector3.Dot(away, Eye.transform.forward) > 0.02f != back) { open = false; continue; }
                            var q = Screen(at + away * size);
                            if (open) p.LineTo(q); else p.MoveTo(q);
                            open = true;
                        }
                        p.Stroke();
                    }
                }
            }
        }

        /// <summary>Quanto já girou, em fatia cheia.</summary>
        private void Slice(Painter2D p, Vector3 at, Vector3 arm, Vector3 axis, Color c) {
            var done = Mathf.Clamp(_angle, -360f, 360f);
            var steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(done) / 6f), 1, 60);
            p.fillColor = new Color(c.r, c.g, c.b, 0.26f);
            p.BeginPath();
            p.MoveTo(Screen(at));
            for (var i = 0; i <= steps; i++) p.LineTo(Screen(at + Quaternion.AngleAxis(done * i / steps, axis) * arm));
            p.ClosePath();
            p.Fill();
            Stroke(p, Screen(at), Screen(at + arm), 1.5f, new Color(1f, 1f, 1f, 0.6f));
            Stroke(p, Screen(at), Screen(at + Quaternion.AngleAxis(done, axis) * arm), 2f, c);
        }
    }
}
