using System;
using System.Collections.Generic;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Conta da pose num esqueleto de rascunho, sem tocar no avatar: giro com os vizinhos acompanhando, braço e perna inteiros,
    /// limites das articulações e espelho. Tudo parte sempre da pose do começo do gesto, por isso ir e voltar dá no mesmo lugar.
    /// Posições e giros são no espaço do avatar.
    /// </summary>
    internal sealed partial class PoseBody : IDisposable {
        private const float Straight = 176f, Folded = 18f, ArmTwist = 85f, LegTwist = 25f, March = 12f, Slack = 0.02f;

        /// <summary>Cotovelo ou joelho: dobra num eixo só e torce um pouco.</summary>
        private sealed class Joint {
            public Limb limb;
            public Bone upper, lower, end;
            public bool arm;
            public float side;
            /// <summary>Eixo do osso de baixo, no espaço dele.</summary>
            public Vector3 along;
            // Como estava no começo do gesto.
            public Quaternion lean;
            public float bend, twist;
        }

        /// <summary>Quem acompanha cada osso, e quanto, com a intensidade no máximo. Negativo gira ao contrário, para compensar.</summary>
        private static readonly Dictionary<Bone, (Bone bone, float part)[]> Friends = new Dictionary<Bone, (Bone, float)[]> {
            [Bone.Hips] = new[] { (Bone.Spine, -0.3f), (Bone.Chest, -0.25f), (Bone.UpperChest, -0.1f), (Bone.Neck, -0.1f) },
            [Bone.Spine] = new[] { (Bone.Hips, 0.12f), (Bone.Chest, 0.4f), (Bone.UpperChest, 0.25f), (Bone.Neck, 0.15f) },
            [Bone.Chest] = new[] { (Bone.Spine, 0.4f), (Bone.UpperChest, 0.35f), (Bone.Neck, 0.15f) },
            [Bone.UpperChest] = new[] { (Bone.Spine, 0.25f), (Bone.Chest, 0.45f), (Bone.Neck, 0.15f) },
            [Bone.Neck] = new[] { (Bone.UpperChest, 0.15f), (Bone.Head, 0.35f) },
            [Bone.Head] = new[] { (Bone.Chest, 0.08f), (Bone.UpperChest, 0.12f), (Bone.Neck, 0.45f) }
        };

        static PoseBody() {
            for (var i = 0; i < 2; i++) {
                Bone S(Bone left) => i == 0 ? left : Other(left);
                Friends[S(Bone.LeftShoulder)] = new[] { (Bone.UpperChest, 0.12f), (S(Bone.LeftUpperArm), 0.4f), (S(Bone.LeftLowerArm), 0.25f) };
                Friends[S(Bone.LeftUpperArm)] = new[] { (Bone.Chest, 0.05f), (Bone.UpperChest, 0.07f), (S(Bone.LeftShoulder), 0.28f), (S(Bone.LeftLowerArm), 0.3f) };
                Friends[S(Bone.LeftLowerArm)] = new[] { (S(Bone.LeftUpperArm), 0.2f), (S(Bone.LeftHand), 0.2f) };
                Friends[S(Bone.LeftHand)] = new[] { (S(Bone.LeftLowerArm), 0.3f) };
                Friends[S(Bone.LeftUpperLeg)] = new[] { (Bone.Hips, 0.08f), (S(Bone.LeftLowerLeg), -0.45f) };
                Friends[S(Bone.LeftLowerLeg)] = new[] { (S(Bone.LeftUpperLeg), -0.35f), (S(Bone.LeftFoot), -0.15f) };
                Friends[S(Bone.LeftFoot)] = new[] { (S(Bone.LeftLowerLeg), 0.12f), (S(Bone.LeftToes), 0.35f) };
                for (var f = 0; f < 5; f++) {
                    var first = (Bone)((int)Bone.LeftThumbProximal + f * 3);
                    Friends[S(first)] = new[] { (S(first + 1), 0.8f), (S(first + 2), 0.65f) };
                    Friends[S(first + 1)] = new[] { (S(first), 0.35f), (S(first + 2), 0.7f) };
                    Friends[S(first + 2)] = new[] { (S(first + 1), 0.5f) };
                }
            }
        }

        private readonly GameObject _ghost;
        private readonly HumanPoseHandler _handler;
        private readonly List<(Transform real, Transform mine)> _pairs = new List<(Transform, Transform)>();
        private readonly Dictionary<Bone, Transform> _bones = new Dictionary<Bone, Transform>();
        /// <summary>De quem está mais perto do quadril para as pontas.</summary>
        private readonly List<Bone> _order = new List<Bone>();
        private readonly Dictionary<Bone, Quaternion> _rest = new Dictionary<Bone, Quaternion>(), _start = new Dictionary<Bone, Quaternion>(), _world = new Dictionary<Bone, Quaternion>();
        private readonly Dictionary<Bone, Vector3> _at = new Dictionary<Bone, Vector3>();
        private readonly List<Joint> _joints = new List<Joint>();
        private readonly Quaternion[] _keep;
        private Vector3 _hipsLocal, _keepHips;
        private HumanPose _pose, _first;

        public bool Has(Bone b) => _bones.ContainsKey(b);
        public Vector3 HipsLocal => _bones[Bone.Hips].localPosition;

        public PoseBody(Animator animator) {
            _animator = animator;
            _ghost = new GameObject("Forge rascunho da pose") { hideFlags = HideFlags.HideAndDontSave };
            _ghost.SetActive(false);
            try {
                var needed = new HashSet<Transform>();
                for (var b = Bone.Hips; b < Bone.LastBone; b++)
                    for (var t = animator.GetBoneTransform(b); t != null && t != animator.transform; t = t.parent) needed.Add(t);
                Copy(animator.transform, _ghost.transform, needed);
                for (var b = Bone.Hips; b < Bone.LastBone; b++) {
                    var t = animator.GetBoneTransform(b);
                    var mine = t == null ? null : _pairs.Find(p => p.real == t).mine;
                    if (mine != null) _bones[b] = mine;
                }
                _keep = new Quaternion[_pairs.Count];
                // Os pares já vêm dos pais para os filhos.
                foreach (var p in _pairs) foreach (var b in _bones) if (b.Value == p.mine) _order.Add(b.Key);
                _handler = new HumanPoseHandler(animator.avatar, _ghost.transform);

                var rest = new Dictionary<string, SkeletonBone>();
                foreach (var b in animator.avatar.humanDescription.skeleton) if (!rest.ContainsKey(b.name)) rest[b.name] = b;
                foreach (var (_, t) in _pairs) if (rest.TryGetValue(t.name, out var r)) t.localRotation = r.rotation;
                foreach (var b in _bones) (_rest[b.Key], _restAt[b.Key], _stand[b.Key]) = (b.Value.rotation, b.Value.position, b.Value.localToWorldMatrix);

                AddJoint(true, -1f, Bone.LeftUpperArm, Bone.LeftLowerArm, Bone.LeftHand, "Left Forearm Stretch");
                AddJoint(true, 1f, Bone.RightUpperArm, Bone.RightLowerArm, Bone.RightHand, "Right Forearm Stretch");
                AddJoint(false, -1f, Bone.LeftUpperLeg, Bone.LeftLowerLeg, Bone.LeftFoot, "Left Lower Leg Stretch");
                AddJoint(false, 1f, Bone.RightUpperLeg, Bone.RightLowerLeg, Bone.RightFoot, "Right Lower Leg Stretch");
            } catch {
                Dispose();
                throw;
            }
        }

        private void Copy(Transform from, Transform to, HashSet<Transform> needed) {
            foreach (Transform c in from) {
                if (!needed.Contains(c)) continue;
                var g = new GameObject(c.name) { hideFlags = HideFlags.HideAndDontSave }.transform;
                g.SetParent(to, false);
                g.localPosition = c.localPosition;
                g.localRotation = c.localRotation;
                g.localScale = c.localScale;
                _pairs.Add((c, g));
                Copy(c, g, needed);
            }
        }

        private void AddJoint(bool arm, float side, Bone upper, Bone lower, Bone end, string stretch) {
            if (!Has(upper) || !Has(lower) || !Has(end)) return;
            var muscle = Array.IndexOf(HumanTrait.MuscleName, stretch);
            var limb = new Limb(_bones[upper], _bones[lower], _bones[end], v => {
                var p = new HumanPose { bodyPosition = Vector3.up, bodyRotation = Quaternion.identity, muscles = new float[HumanTrait.MuscleCount] };
                p.muscles[muscle] = v;
                _handler.SetHumanPose(ref p);
            });
            _joints.Add(new Joint { limb = limb, arm = arm, side = side, upper = upper, lower = lower, end = end, along = _bones[lower].InverseTransformPoint(_bones[end].position).normalized });
        }

        // Lados --------------------------------------------------------------------

        public static bool IsSide(Bone b) => Other(b) != b;

        /// <summary>
        /// Quem se mexe para levar este osso a outro lugar: ele mesmo em mão, pé e quadril; no resto do corpo, o osso que o segura.
        /// O quadril leva o corpo inteiro. LastBone: este só gira, como os dedos.
        /// </summary>
        public static Bone Mover(Func<Bone, bool> has, Bone b) {
            if (b == Bone.LastBone || PoseEditor.IsFinger(b) || b == Bone.LeftToes || b == Bone.RightToes || b == Bone.LeftEye || b == Bone.RightEye || b == Bone.Jaw) return Bone.LastBone;
            if (PoseEditor.IsEnd(b) || b == Bone.Hips) return b;
            for (var up = HumanTrait.GetParentBone((int)b); up >= 0; up = HumanTrait.GetParentBone(up)) if (has((Bone)up)) return (Bone)up;
            return Bone.LastBone;
        }

        public static bool IsLeft(Bone b) => HumanTrait.BoneName[(int)b].StartsWith("Left");

        /// <summary>O mesmo osso do outro lado; os do meio devolvem eles mesmos.</summary>
        public static Bone Other(Bone b) {
            if (b >= Bone.LeftThumbProximal && b <= Bone.LeftLittleDistal) return b + 15;
            if (b >= Bone.RightThumbProximal && b <= Bone.RightLittleDistal) return b - 15;
            if (b >= Bone.LeftUpperLeg && b <= Bone.RightFoot || b >= Bone.LeftShoulder && b <= Bone.RightToes) {
                var pairFrom = b <= Bone.RightFoot ? Bone.LeftUpperLeg : Bone.LeftShoulder;
                return (Bone)((int)pairFrom + (((int)b - (int)pairFrom) ^ 1));
            }
            return b;
        }

        /// <summary>Pai humanoide mais próximo que este avatar tem.</summary>
        private Bone Parent(Bone b) {
            for (var p = HumanTrait.GetParentBone((int)b); p >= 0; p = HumanTrait.GetParentBone(p)) if (Has((Bone)p)) return (Bone)p;
            return Bone.LastBone;
        }

        // Começo do gesto ------------------------------------------------------------

        /// <param name="target">Giro local em que cada osso está, já com a pose manual.</param>
        public void Load(Func<Bone, Quaternion> target, Vector3 hips) {
            foreach (var (real, mine) in _pairs) {
                mine.localPosition = real.localPosition;
                mine.localRotation = real.localRotation;
                mine.localScale = real.localScale;
            }
            foreach (var b in _order) _bones[b].localRotation = target(b);
            _bones[Bone.Hips].localPosition = hips;
            _swivel = 0f;
            _free = null;
            Mark();
            if (PoseDesk.Solid) Remember();
        }

        /// <summary>O começo do gesto passa a ser como o rascunho está agora.</summary>
        private void Mark() {
            foreach (var b in _order) _start[b] = _bones[b].localRotation;
            _hipsLocal = _bones[Bone.Hips].localPosition;
            foreach (var b in _order) {
                _world[b] = _bones[b].rotation;
                _at[b] = _bones[b].position;
            }
            foreach (var j in _joints) {
                j.lean = Split(j, out j.bend, out j.twist);
            }
            _handler.GetHumanPose(ref _first);
        }

        private void Restore() {
            foreach (var b in _order) _bones[b].localRotation = _start[b];
            _bones[Bone.Hips].localPosition = _hipsLocal;
        }

        public Quaternion StartWorld(Bone b) => _world[b];
        /// <summary>Giro do osso na pose T.</summary>
        public Quaternion Rest(Bone b) => _rest[b];
        /// <summary>Giro do osso agora, depois da conta.</summary>
        public Quaternion World(Bone b) => _bones[b].rotation;
        /// <summary>Estes ossos vão para estes giros; os outros, para o começo do gesto.</summary>
        public void Set(Dictionary<Bone, Quaternion> locals) {
            Restore();
            foreach (var k in locals) if (_bones.TryGetValue(k.Key, out var t)) t.localRotation = k.Value;
        }
        public Quaternion StartLocal(Bone b) => _start[b];
        public bool MovedHips => (HipsLocal - _hipsLocal).sqrMagnitude > 1e-12f;

        /// <summary>Quem saiu do lugar desde o começo do gesto.</summary>
        public IEnumerable<(Bone bone, Quaternion local)> Changed() {
            foreach (var b in _order) {
                var q = _bones[b].localRotation;
                if (Quaternion.Angle(q, _start[b]) > 0.05f) yield return (b, q);
            }
        }

        // Eixos dos aros ---------------------------------------------------------------

        /// <summary>
        /// Eixos X, Y e Z do corpo em pose T, no espaço do osso: acompanham o osso e servem em qualquer avatar, com os ossos virados como for.
        /// Com limites, cotovelo e joelho só têm a dobra e a torção; o terceiro vem zerado.
        /// </summary>
        public Vector3[] Axes(Bone b, bool limits) {
            var back = Quaternion.Inverse(_rest[b]);
            var axes = new[] { back * Vector3.right, back * Vector3.up, back * Vector3.forward };
            var j = limits ? _joints.Find(x => x.lower == b) : null;
            if (j == null) return axes;
            var hinge = Quaternion.Inverse(j.limb.Rest) * j.limb.Hinge;
            int fold = Nearest(axes, hinge, -1), roll = Nearest(axes, j.along, fold);
            for (var i = 0; i < 3; i++) axes[i] = i == fold ? hinge : i == roll ? j.along : Vector3.zero;
            return axes;
        }

        private static int Nearest(Vector3[] axes, Vector3 to, int except) {
            var best = -1;
            for (var i = 0; i < axes.Length; i++)
                if (i != except && (best < 0 || Mathf.Abs(Vector3.Dot(axes[i], to)) > Mathf.Abs(Vector3.Dot(axes[best], to)))) best = i;
            return best;
        }

        // Girar --------------------------------------------------------------------------

        /// <param name="follow">0 mexe só no osso; 1 leva os vizinhos ao máximo.</param>
        /// <returns>Quantos graus deu para girar.</returns>
        public float Turn(Bone bone, Vector3 axis, float degrees, float follow, bool limits) {
            if (PoseDesk.Solid && !PoseEditor.IsFinger(bone) && !PoseEditor.IsEnd(bone)) return Roll(bone, axis, degrees, follow, limits);
            return Stop(bone, axis, degrees, follow, limits, PoseDesk.Solid);
        }

        /// <summary>Gira tudo o que foi pedido; o que ficaria dentro do corpo desliza em volta dele. Só para onde não há saída.</summary>
        private float Roll(Bone bone, Vector3 axis, float degrees, float follow, bool limits) {
            degrees = Stop(bone, axis, degrees, follow, limits, false);
            if (!Crossing || Slide(limits)) return degrees;
            float good = 0f, bad = 1f;
            for (var k = 0; k < 5; k++) {
                var half = (good + bad) * 0.5f;
                Spin(bone, axis, degrees * half, follow, limits);
                if (!Crossing || Slide(limits)) good = half; else bad = half;
            }
            Spin(bone, axis, degrees * good, follow, limits);
            if (good > 0f && Crossing) Slide(limits);
            return degrees * good;
        }

        /// <summary>Gira até onde dá e para ali.</summary>
        private float Stop(Bone bone, Vector3 axis, float degrees, float follow, bool limits, bool solid) {
            if (!limits && !solid) {
                Spin(bone, axis, degrees, follow, false);
                return degrees;
            }
            // Anda aos poucos e para no primeiro limite: pular direto para o fim daria a volta e sairia do outro lado.
            var steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(degrees) / (solid ? March * 0.5f : March)));
            var good = 0f;
            for (var i = 1; i <= steps; i++) {
                var t = (float)i / steps;
                Spin(bone, axis, degrees * t, follow, limits);
                if (Allowed(bone, limits, solid)) { good = t; continue; }
                var bad = t;
                for (var k = 0; k < 7; k++) {
                    var half = (good + bad) * 0.5f;
                    Spin(bone, axis, degrees * half, follow, limits);
                    if (Allowed(bone, limits, solid)) good = half; else bad = half;
                }
                Spin(bone, axis, degrees * good, follow, limits);
                break;
            }
            return degrees * good;
        }

        private void Spin(Bone bone, Vector3 axis, float degrees, float follow, bool limits) {
            Restore();
            Friends.TryGetValue(bone, out var friends);
            foreach (var b in _order) {
                var t = _bones[b];
                if (b == bone) {
                    t.rotation = Quaternion.AngleAxis(degrees, axis) * _world[b];
                    Hinge(b, limits, false);
                    continue;
                }
                if (friends == null || follow <= 0f) continue;
                var part = 0f;
                foreach (var f in friends) if (f.bone == b) part = f.part;
                // O peito alto nem sempre existe: o peito faz a parte dele.
                if (b == Bone.Chest && !Has(Bone.UpperChest)) foreach (var f in friends) if (f.bone == Bone.UpperChest) part += f.part;
                if (part == 0f) continue;
                t.rotation = Quaternion.AngleAxis(Mathf.Clamp(degrees, -180f, 180f) * part * follow, axis) * t.rotation;
                // Quem só acompanha nunca dobra de lado, nem com os limites desligados.
                if (!Hinge(b, true, true) && limits) Clamp(b);
            }
            if (bone == Bone.Hips || friends != null && follow > 0f && Array.Exists(friends, f => f.bone == Bone.Hips)) {
                var yaw = bone == Bone.Hips ? Mathf.Abs(degrees * axis.normalized.y) : 0f;
                Plant(1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(35f, 80f, yaw)), bone);
            }
        }

        /// <summary>Os pés ficam onde estavam quando o quadril se mexe.</summary>
        private void Plant(float weight, Bone except) {
            if (weight <= 0f) return;
            foreach (var j in _joints) {
                if (j.arm || j == _aloft || except == j.upper || except == j.lower) continue;
                Reach(j, Vector3.Lerp(_bones[j.end].position, _at[j.end], weight), 0f);
                _bones[j.end].rotation = Quaternion.Slerp(_bones[j.end].rotation, _world[j.end], weight);
            }
        }

        // Arrastar -----------------------------------------------------------------------

        /// <summary>Leva a mão ou o pé até "goal" com o membro inteiro; longe demais, ombro e coluna ajudam. No quadril, o corpo desce e os pés ficam.</summary>
        public void Drag(Bone bone, Vector3 goal, float follow, bool limits) {
            Restore();
            var solid = PoseDesk.Solid;
            if (bone == Bone.Hips) {
                Shift(goal);
                if (!solid || !Crossing || Slide(limits)) return;
                // O corpo desce até as pernas encostarem nele.
                var from = _at[Bone.Hips];
                float good = 0f, bad = 1f;
                for (var i = 0; i < 7; i++) {
                    var t = (good + bad) * 0.5f;
                    Restore();
                    Shift(Vector3.Lerp(from, goal, t));
                    if (Crossing) bad = t; else good = t;
                }
                Restore();
                Shift(Vector3.Lerp(from, goal, good));
                return;
            }
            var j = _joints.Find(x => x.end == bone);
            if (j == null) return;
            if (j.arm && follow > 0f) Lean(j, goal, follow, limits);
            if (limits) goal = Cone(j, goal);
            Quaternion u = _bones[j.upper].rotation, l = _bones[j.lower].rotation, e = _bones[j.end].localRotation;
            void Place(Vector3 at, float turn) {
                _bones[j.upper].rotation = u;
                _bones[j.lower].rotation = l;
                _bones[j.end].localRotation = e;
                Reach(j, at, follow);
                Swivel(j, turn);
                if (limits) Hinge(j.lower, true, true);
                // O pé tende a continuar no nível em que estava.
                if (j.arm) return;
                var off = Quaternion.Angle(_bones[j.end].rotation, _world[j.end]);
                _bones[j.end].rotation = Quaternion.Slerp(_bones[j.end].rotation, _world[j.end], 0.6f * Fade(off));
                if (limits) Clamp(j.end);
            }
            if (!solid) { Place(goal, 0f); return; }
            Around(j, goal, Place);
            Mold(j, limits);
        }

        /// <summary>A perna que está no ar de propósito, como num chute: vai junto com o corpo em vez de ficar presa a um ponto. Null: nenhuma.</summary>
        private Joint _aloft;

        private void Shift(Vector3 goal) {
            var hips = _bones[Bone.Hips];
            hips.position = goal;
            // O corpo não sobe além do que as pernas alcançam.
            for (var i = 0; i < 3; i++)
                foreach (var j in _joints) {
                    if (j.arm || j == _aloft) continue;
                    var from = _bones[j.upper].position - _at[j.end];
                    var longest = Mathf.Max(j.limb.Length * 0.995f, (_at[j.upper] - _at[j.end]).magnitude);
                    if (from.magnitude > longest) hips.position -= from.normalized * (from.magnitude - longest);
                }
            Plant(1f, Bone.LastBone);
        }

        /// <summary>Ombro e coluna vão na direção do alvo, tanto mais quanto mais longe ele está.</summary>
        private void Lean(Joint j, Vector3 goal, float follow, bool limits) {
            Vector3 root = _at[j.upper], from = _at[j.end] - root, to = goal - root;
            float Over(Vector3 v) => Mathf.Clamp01((v.magnitude / j.limb.Length - 0.8f) / 0.55f);
            var more = Mathf.Max(0f, Over(to) - Over(from)) * follow;
            if (more > 0f && Has(Bone.Spine)) {
                var pivot = _at[Bone.Spine];
                Between(root - pivot, goal - pivot, out var angle, out var axis);
                angle = Mathf.Min(angle, 42f) * more * Fade(angle);
                foreach (var (b, part) in new[] { (Bone.Spine, 0.4f), (Bone.Chest, 0.35f), (Bone.UpperChest, 0.25f), (Bone.Neck, -0.35f) }) {
                    if (!Has(b)) continue;
                    _bones[b].rotation = Quaternion.AngleAxis(angle * part, axis) * _bones[b].rotation;
                    if (limits) Clamp(b);
                }
            }
            var shoulder = j.side < 0f ? Bone.LeftShoulder : Bone.RightShoulder;
            if (!Has(shoulder)) return;
            // Medido a partir do braço aberto: de baixo direto para cima, o caminho mais curto não teria um lado certo.
            var open = Frame(Chest()) * new Vector3(j.side, 0f, 0f);
            Quaternion Lift(Vector3 v) {
                Between(open, v, out var turn, out var around);
                return Quaternion.AngleAxis(Mathf.Min(turn * 0.22f, 24f) * follow * Fade(turn), around);
            }
            _bones[shoulder].rotation = Lift(to) * Quaternion.Inverse(Lift(from)) * _bones[shoulder].rotation;
            if (limits) Clamp(shoulder);
        }

        /// <summary>O giro mais curto. ToAngleAxis às vezes devolve o caminho longo, de mais de 180 graus.</summary>
        internal static void Between(Vector3 from, Vector3 to, out float angle, out Vector3 axis) {
            Quaternion.FromToRotation(from, to).ToAngleAxis(out angle, out axis);
            if (angle > 180f) { angle = 360f - angle; axis = -axis; }
        }

        /// <summary>Some perto da meia-volta, onde o giro mais curto troca de lado de repente.</summary>
        private static float Fade(float degrees) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(172f, 110f, degrees));

        /// <summary>Até onde o membro aponta: braço quase todo em volta, menos para trás e por dentro; perna para a frente, pouco para trás.</summary>
        private Vector3 Cone(Joint j, Vector3 goal) {
            var frame = Frame(j.arm ? Chest() : Bone.Hips);
            var middle = frame * (j.arm ? new Vector3(j.side * 0.75f, -0.15f, 0.65f) : new Vector3(j.side * 0.15f, -0.8f, 0.55f));
            var root = _bones[j.upper].position;
            var to = goal - root;
            var most = Mathf.Max(j.arm ? 118f : 72f, Vector3.Angle(middle, _at[j.end] - _at[j.upper]));
            return root + Vector3.RotateTowards(middle.normalized, to.normalized, most * Mathf.Deg2Rad, 0f) * to.magnitude;
        }

        /// <summary>Para onde a junta cai quando o membro aponta para "way".</summary>
        private Vector3 Usual(Joint j, Vector3 way) {
            // O tronco já pode ter se mexido: o que vale é a direção que a junta tem agora.
            var frame = Frame(j.arm ? Chest() : Bone.Hips);
            var w = (Quaternion.Inverse(frame) * way).normalized;
            // O joelho aponta sempre para o lado da frente da perna.
            if (!j.arm) return frame * new Vector3(j.side * 0.12f, w.z, 0.3f - w.y);
            // Braço à frente, cotovelo para baixo e para fora; girando a partir daí ele fica atrás com o braço baixo e para fora com o braço alto.
            // Só não há lado certo atrás das costas, do lado oposto, aonde a mão não chega.
            var middle = new Vector3(j.side * 0.75f, -0.15f, 0.65f).normalized;
            var outer = new Vector3(j.side * 0.65f, 0f, -0.75f).normalized;
            return frame * (Quaternion.FromToRotation(middle, w) * (Vector3.ProjectOnPlane(Vector3.down, middle).normalized + outer).normalized);
        }

        private void Reach(Joint j, Vector3 goal, float follow) {
            Transform u = _bones[j.upper], l = _bones[j.lower];
            Quaternion u1 = u.rotation, l1 = l.rotation;
            Vector3 root = u.position, before = _bones[j.end].position - root, elbow = l.position - root;
            if (before.sqrMagnitude < 1e-10f || (goal - root).sqrMagnitude < 1e-10f) return;
            Vector3 Natural(Vector3 way) => Usual(j, way);
            var now = Vector3.ProjectOnPlane(elbow, before);
            var bent = now.magnitude / j.limb.Length;
            var known = Mathf.InverseLerp(0.01f, 0.06f, bent);
            var usual = Vector3.ProjectOnPlane(Natural(before), before);
            var bend = Vector3.Slerp(usual.normalized, bent > 1e-4f ? now.normalized : usual.normalized, known);

            // A dobra é refeita do zero; o que ela difere do começo (torção, folga da animação) é somado de volta.
            j.limb.Reach(root + before, bend, Straight);
            Quaternion fixU = Quaternion.Inverse(u.rotation) * u1, fixL = Quaternion.Inverse(l.rotation) * l1;
            var to = goal - root;
            var apart = Vector3.Angle(before, to);
            var mix = Mathf.Lerp(Mathf.Clamp01(apart / 80f) * 0.65f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(60f, 130f, apart)));
            var wanted = Vector3.ProjectOnPlane(Natural(to), to);
            // O quanto a junta já fugia do natural vai sumindo conforme o membro se afasta de onde estava.
            var own = Vector3.SignedAngle(usual, bend, before);
            j.limb.Reach(goal, Quaternion.AngleAxis(own * (1f - mix), to) * wanted, Straight);
            Quaternion u2 = u.rotation * fixU, l2 = l.rotation * fixL;
            u.rotation = u2;
            l.rotation = l2;
        }

        private Bone Chest() => Has(Bone.UpperChest) ? Bone.UpperChest : Has(Bone.Chest) ? Bone.Chest : Bone.Spine;

        /// <summary>Quanto o osso saiu da pose T.</summary>
        private Quaternion Frame(Bone b) => _bones[b].rotation * Quaternion.Inverse(_rest[b]);

        // Limites ------------------------------------------------------------------------

        /// <summary>Separa a junta em dobra, torção e a inclinação que sobra, que não é da junta.</summary>
        private Quaternion Split(Joint j, out float bend, out float twist) {
            var rel = Quaternion.Inverse(_bones[j.upper].rotation) * _bones[j.lower].rotation;
            var d = rel * Quaternion.Inverse(j.limb.Rest);
            bend = About(d, j.limb.Hinge);
            var left = Quaternion.Inverse(j.limb.Rest) * Quaternion.Inverse(Quaternion.AngleAxis(bend, j.limb.Hinge)) * rel;
            twist = About(left, j.along);
            return left * Quaternion.Inverse(Quaternion.AngleAxis(twist, j.along));
        }

        private static float About(Quaternion q, Vector3 axis) => Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(Vector3.Dot(new Vector3(q.x, q.y, q.z), axis), q.w) * Mathf.Rad2Deg);

        private static void Range(Joint j, out float lowest, out float highest) {
            lowest = Mathf.Min(j.limb.RestAngle - Straight, j.bend);
            highest = Mathf.Max(j.limb.RestAngle - Folded, j.bend);
        }

        /// <summary>Cotovelo e joelho só dobram no eixo deles.</summary>
        /// <returns>Falso se o osso não é um deles.</returns>
        private bool Hinge(Bone lower, bool limits, bool stop) {
            var j = _joints.Find(x => x.lower == lower);
            if (j == null) return false;
            if (!limits) return true;
            Split(j, out var bend, out var twist);
            Range(j, out var low, out var high);
            // O osso que está sendo girado passa do limite de propósito: é assim que quem chama descobre onde parar.
            if (stop) bend = Mathf.Clamp(bend, low, high);
            var most = Mathf.Max(j.arm ? ArmTwist : LegTwist, Mathf.Abs(j.twist));
            if (stop) twist = Mathf.Clamp(twist, -most, most);
            _bones[j.lower].rotation = _bones[j.upper].rotation * (Quaternion.AngleAxis(bend, j.limb.Hinge) * j.limb.Rest * j.lean * Quaternion.AngleAxis(twist, j.along));
            return true;
        }

        private static int[] MusclesOf(Bone b) {
            var list = new List<int>();
            for (var d = 0; d < 3; d++) {
                var m = HumanTrait.MuscleFromBone((int)b, d);
                if (m >= 0) list.Add(m);
            }
            // Girar a mão ou o pé em torno do membro aparece como torção do osso de cima.
            if (b == Bone.LeftHand || b == Bone.RightHand || b == Bone.LeftFoot || b == Bone.RightFoot) {
                var m = HumanTrait.MuscleFromBone(HumanTrait.GetParentBone((int)b), 0);
                if (m >= 0) list.Add(m);
            }
            return list.ToArray();
        }

        private readonly Dictionary<Bone, int[]> _muscles = new Dictionary<Bone, int[]>();

        private int[] Muscles(Bone b) => _muscles.TryGetValue(b, out var m) ? m : _muscles[b] = MusclesOf(b);

        // A animação do avatar pode já passar do natural: o que ela faz continua valendo.
        private float Low(int m) => Mathf.Min(-1f - _give, _first.muscles[m]);
        private float High(int m) => Mathf.Max(1f + _give, _first.muscles[m]);

        private bool Allowed(Bone b, bool limits, bool solid) => (!limits || Natural(b)) && (!solid || !Crossing);

        private bool Natural(Bone b) {
            var j = _joints.Find(x => x.lower == b);
            if (j != null) {
                Split(j, out var bend, out var twist);
                var most = Mathf.Max(j.arm ? ArmTwist : LegTwist, Mathf.Abs(j.twist));
                if (Mathf.Abs(twist) > most + 0.05f) return false;
                Range(j, out var low, out var high);
                return bend >= low - 0.05f && bend <= high + 0.05f;
            }
            _handler.GetHumanPose(ref _pose);
            foreach (var m in Muscles(b)) if (_pose.muscles[m] < Low(m) - Slack || _pose.muscles[m] > High(m) + Slack) return false;
            return true;
        }

        /// <summary>Traz o osso de volta para dentro do que a articulação permite.</summary>
        private void Clamp(Bone b) {
            if (Natural(b)) return;
            var t = _bones[b];
            var q = t.localRotation;
            for (var i = 0; i < _pairs.Count; i++) _keep[i] = _pairs[i].mine.localRotation;
            _keepHips = _bones[Bone.Hips].localPosition;
            // O humanoide não devolve a pose exatamente igual; a diferença entre as duas idas é só a do limite.
            _handler.SetHumanPose(ref _pose);
            var raw = t.localRotation;
            foreach (var m in Muscles(b)) _pose.muscles[m] = Mathf.Clamp(_pose.muscles[m], Low(m), High(m));
            _handler.SetHumanPose(ref _pose);
            var kept = t.localRotation;
            for (var i = 0; i < _pairs.Count; i++) _pairs[i].mine.localRotation = _keep[i];
            _bones[Bone.Hips].localPosition = _keepHips;
            t.localRotation = q * (Quaternion.Inverse(raw) * kept);
        }

        // Espelho --------------------------------------------------------------------------

        /// <summary>Copia estes ossos para o outro lado, pela pose T dos dois: não depende de como cada osso foi virado no modelo.</summary>
        public void Mirror(HashSet<Bone> from) {
            foreach (var b in _order) {
                var source = Other(b);
                if (source == b || !from.Contains(source) || !Has(source)) continue;
                Bone up = Parent(source), mine = Parent(b);
                if (up == Bone.LastBone || mine == Bone.LastBone) continue;
                var part = Quaternion.Inverse(Frame(up)) * Frame(source);
                _bones[b].rotation = Frame(mine) * new Quaternion(part.x, -part.y, -part.z, part.w) * _rest[b];
            }
        }

        public HashSet<Bone> Side(bool left) {
            var all = new HashSet<Bone>();
            foreach (var b in _order) if (IsSide(b) && IsLeft(b) == left && b != Bone.LeftEye && b != Bone.RightEye) all.Add(b);
            return all;
        }

        public void Again() => Restore();

        public void Dispose() {
            _handler?.Dispose();
            if (_ghost != null) Object.DestroyImmediate(_ghost);
        }
    }
}
