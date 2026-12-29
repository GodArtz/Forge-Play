using System;
using System.Collections.Generic;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>Como a mão de um avatar pega uma placa pela borda de baixo: quatro dedos atrás e o polegar na frente.</summary>
    internal sealed class SealGrip {
        /// <summary>Dedos medidos na pele deste avatar.</summary>
        public HandShape shape;
        /// <summary>Do pulso à borda, para cima, e do pulso às costas da placa, para a frente.</summary>
        public float edge, back;
        /// <summary>Giro da mão a partir de como ela fica em pé, com a placa de frente.</summary>
        public Quaternion turn;
    }

    /// <summary>Onde o selo está em cada momento da pose: preso às mãos, ou solto no ar e no chão.</summary>
    internal sealed class SealTrack {
        public int frames;
        public Vector3 size;
        public float legs;
        /// <summary>A partir dos pés do avatar.</summary>
        public Vector3[] at;
        public Quaternion[] turn;
        /// <summary>A partir da mão esquerda e da direita, e quanto cada uma o segura.</summary>
        public Vector3[][] handAt = new Vector3[2][];
        public Quaternion[][] handTurn = new Quaternion[2][];
        public float[][] hold = new float[2][];

        public SealTrack(int frames) {
            this.frames = frames;
            at = new Vector3[frames];
            turn = new Quaternion[frames];
            for (var i = 0; i < 2; i++) { handAt[i] = new Vector3[frames]; handTurn[i] = new Quaternion[frames]; hold[i] = new float[frames]; }
        }
    }

    internal sealed partial class PoseSculptor {
        // A pele da mão --------------------------------------------------------------------

        private sealed class HandSkin {
            public Transform[] bones;
            /// <summary>Até quatro ossos por ponto: qual, quanto e o ponto visto por ele.</summary>
            public int[] bone;
            public Vector4[] near;
            public bool[] thumb, index;
            public int Count => thumb.Length;
            public Vector3[] now;
        }

        private static readonly Vector3[] Ends = Directions();
        private static Vector3[] Directions() {
            var all = new List<Vector3>();
            for (var x = -1; x <= 1; x++) for (var y = -1; y <= 1; y++) for (var z = -1; z <= 1; z++) if (x != 0 || y != 0 || z != 0) all.Add(new Vector3(x, y, z).normalized);
            return all.ToArray();
        }

        private const float Tilt = 12f, MaxPoints = 700f;
        private readonly HandSkin[] _hands = new HandSkin[2];
        private readonly Dictionary<(int side, int thick), SealGrip> _grips = new Dictionary<(int, int), SealGrip>();
        private readonly Vector3?[] _tips = new Vector3?[2];
        private readonly Dictionary<(int side, int thick), float> _overs = new Dictionary<(int, int), float>();
        private bool _outlined;
        private float _bust, _ears, _mane, _armThick;

        /// <summary>O quanto o peito vem para a frente do meio dos ombros, com a roupa.</summary>
        public float Bust { get { Outline(); return _bust; } }
        /// <summary>Do osso da cabeça ao alto das orelhas e do cabelo, e à lateral dele na altura dos olhos.</summary>
        public float Ears { get { Outline(); return _ears; } }
        public float Mane { get { Outline(); return _mane; } }
        public float ArmThick { get { Outline(); return _armThick; } }

        private Transform Kin(Transform t) {
            while (t != null && !_map.ContainsKey(t)) t = t.parent;
            return t;
        }

        /// <summary>O contorno do corpo em pé, medido uma vez na malha.</summary>
        private void Outline() {
            if (_outlined) return;
            _outlined = true;
            Reset();
            List<float> bust = new List<float>(), ears = new List<float>(), mane = new List<float>();
            var trunk = new HashSet<Transform>();
            foreach (var b in _spine) trunk.Add(_bones[b]);
            var head = _bones[Bone.Head];
            var middle = (At(Bone.LeftUpperArm) + At(Bone.RightUpperArm)) * 0.5f;
            foreach (var r in _animator.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                var mesh = r.sharedMesh;
                if (!r.enabled || mesh == null || !mesh.isReadable) continue;
                var bones = r.bones;
                var binds = mesh.bindposes;
                var to = new Matrix4x4[Mathf.Min(bones.Length, binds.Length)];
                var part = new int[to.Length];
                for (var i = 0; i < to.Length; i++) {
                    var kin = Kin(bones[i]);
                    if (kin == null) continue;
                    var g = _map[kin];
                    part[i] = g == head ? 2 : trunk.Contains(g) ? 1 : 0;
                    if (part[i] != 0) to[i] = g.localToWorldMatrix * kin.worldToLocalMatrix * bones[i].localToWorldMatrix * binds[i];
                }
                if (Array.TrueForAll(part, p => p == 0)) continue;
                var points = mesh.vertices;
                var weights = mesh.boneWeights;
                for (var i = 0; i < weights.Length; i += 3) {
                    var b = weights[i].boneIndex0;
                    if (b >= part.Length || part[b] == 0) continue;
                    var p = to[b].MultiplyPoint3x4(points[i]);
                    if (part[b] == 1) { if (Mathf.Abs(p.x - middle.x) < Wide && p.y < middle.y) bust.Add(p.z - middle.z); continue; }
                    p -= At(Bone.Head);
                    ears.Add(p.y);
                    if (Mathf.Abs(p.y - Eyes.y) < Skull * 0.8f && p.z > -Skull * 0.3f) mane.Add(Mathf.Abs(p.x));
                }
            }
            float Of(List<float> v, float part, float normal) { if (v.Count < 20) return normal; v.Sort(); return v[(int)((v.Count - 1) * part)]; }
            _bust = Mathf.Clamp(Of(bust, 0.985f, Deep), Deep * 0.4f, Deep * 2.6f);
            _ears = Mathf.Clamp(Of(ears, 0.995f, Skull * 2f), Skull, Eye * 0.6f);
            _mane = Mathf.Clamp(Of(mane, 0.93f, Cheek), Cheek, Eye * 0.24f);
            _armThick = Thick(_animator, Bone.LeftUpperArm, Bone.LeftLowerArm) ?? Wide * 0.3f;
        }

        private static Bone Finger(int side, int finger, int joint) => (Bone)((int)(side < 0 ? Bone.LeftThumbProximal : Bone.RightThumbProximal) + finger * 3 + joint);

        private HandSkin Skin(int side) {
            var at = side < 0 ? 0 : 1;
            if (_hands[at] != null) return _hands[at];
            var bones = new List<Transform> { _bones[Side(Bone.LeftHand, side)] };
            var finger = new List<int> { -1 };
            for (var f = 0; f < 5; f++) for (var k = 0; k < 3; k++) if (_bones.TryGetValue(Finger(side, f, k), out var t)) { bones.Add(t); finger.Add(f); }
            var bone = new List<int>();
            var near = new List<Vector4>();
            List<bool> thumb = new List<bool>(), index = new List<bool>();
            var kept = Stand();
            foreach (var r in _animator.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                var mesh = r.sharedMesh;
                if (!r.enabled || mesh == null || !mesh.isReadable) continue;
                var its = r.bones;
                var binds = mesh.bindposes;
                var n = Mathf.Min(its.Length, binds.Length);
                var to = new Matrix4x4[n];
                var which = new int[n];
                var any = false;
                for (var i = 0; i < n; i++) {
                    var kin = Kin(its[i]);
                    which[i] = kin == null ? -1 : bones.IndexOf(_map[kin]);
                    if (which[i] < 0) continue;
                    any = true;
                    to[i] = kin.worldToLocalMatrix * its[i].localToWorldMatrix * binds[i];
                }
                if (!any) continue;
                var points = mesh.vertices;
                var weights = mesh.boneWeights;
                for (var i = 0; i < weights.Length; i++) {
                    var w = weights[i];
                    if (w.boneIndex0 >= n || which[w.boneIndex0] < 0) continue;
                    void Add(int b, float much) {
                        var ok = much > 0f && b < n && which[b] >= 0;
                        bone.Add(ok ? which[b] : 0);
                        var p = ok ? to[b].MultiplyPoint3x4(points[i]) : Vector3.zero;
                        near.Add(new Vector4(p.x, p.y, p.z, ok ? much : 0f));
                    }
                    Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
                    var f = finger[which[w.boneIndex0]];
                    thumb.Add(f == 0);
                    index.Add(f == 1);
                }
            }
            if (thumb.Count < 40) {
                // Malha que não se deixa ler: os próprios ossos, com a grossura de um dedo.
                bone.Clear(); near.Clear(); thumb.Clear(); index.Clear();
                for (var b = 0; b < bones.Count; b++) foreach (var way in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back }) {
                    var p = bones[b].InverseTransformPoint(bones[b].position + way * Hand * (b == 0 ? 0.13f : 0.06f));
                    for (var k = 0; k < 4; k++) { bone.Add(b); near.Add(new Vector4(p.x, p.y, p.z, k == 0 ? 1f : 0f)); }
                    thumb.Add(finger[b] == 0);
                    index.Add(finger[b] == 1);
                }
            }
            // Uma luva cheia de detalhes não precisa de todos os pontos.
            var step = Mathf.Max(1, Mathf.CeilToInt(thumb.Count / MaxPoints));
            var s = new HandSkin { bones = bones.ToArray() };
            var keep = new SortedSet<int>();
            for (var i = 0; i < thumb.Count; i += step) keep.Add(i);
            // As pontas ficam todas: é nelas que a mão encosta.
            var far = new Dictionary<(int, int), (float, int)>();
            for (var i = 0; i < thumb.Count; i++) for (var k = 0; k < Ends.Length; k++) {
                var along = Vector3.Dot(near[i * 4], Ends[k]);
                if (!far.TryGetValue((bone[i * 4], k), out var most) || along > most.Item1) far[(bone[i * 4], k)] = (along, i);
            }
            foreach (var (_, i) in far.Values) keep.Add(i);
            var count = keep.Count;
            (s.bone, s.near, s.thumb, s.index, s.now) = (new int[count * 4], new Vector4[count * 4], new bool[count], new bool[count], new Vector3[count]);
            var next = 0;
            foreach (var from in keep) {
                var i = next++;
                for (var k = 0; k < 4; k++) (s.bone[i * 4 + k], s.near[i * 4 + k]) = (bone[from * 4 + k], near[from * 4 + k]);
                (s.thumb[i], s.index[i]) = (thumb[from], index[from]);
            }
            Back(kept);
            return _hands[at] = s;
        }

        /// <summary>Fica em pé para uma medida, que pode ser pedida no meio de uma pose, e diz como estava.</summary>
        private (Transform bone, Vector3 at, Quaternion turn)[] Stand() {
            var kept = new (Transform, Vector3, Quaternion)[_local.Count];
            var i = 0;
            foreach (var kv in _local) {
                kept[i++] = (kv.Key, kv.Key.localPosition, kv.Key.localRotation);
                kv.Key.SetLocalPositionAndRotation(kv.Value.at, kv.Value.turn);
            }
            return kept;
        }

        private static void Back((Transform bone, Vector3 at, Quaternion turn)[] kept) {
            foreach (var (bone, at, turn) in kept) bone.SetLocalPositionAndRotation(at, turn);
        }

        /// <summary>A pele da mão com esta forma, vista do pulso, com a mão parada como em pé.</summary>
        private Vector3[] Posed(int side, HandShape h, Quaternion turn) {
            var s = Skin(side);
            var kept = Stand();
            _handler.GetHumanPose(ref _pose);
            for (var f = 0; f < 5; f++) {
                for (var k = 0; k < 3; k++) _pose.muscles[HumanTrait.MuscleFromBone((int)Finger(side, f, k), 2)] = h.Curl(f, k);
                _pose.muscles[HumanTrait.MuscleFromBone((int)Finger(side, f, 0), 1)] = h.spread[f];
            }
            _handler.SetHumanPose(ref _pose);
            var turns = new Quaternion[s.bones.Length];
            for (var i = 1; i < turns.Length; i++) turns[i] = s.bones[i].localRotation;
            Stand();
            for (var i = 1; i < turns.Length; i++) s.bones[i].localRotation = turns[i];
            var from = s.bones[0].position;
            var to = Array.ConvertAll(s.bones, b => b.localToWorldMatrix);
            for (var i = 0; i < s.Count; i++) {
                var sum = Vector3.zero;
                var all = 0f;
                for (var k = i * 4; k < i * 4 + 4; k++) {
                    var p = s.near[k];
                    if (p.w <= 0f) continue;
                    sum += to[s.bone[k]].MultiplyPoint3x4(p) * p.w;
                    all += p.w;
                }
                s.now[i] = turn * (sum / all - from);
            }
            Back(kept);
            return s.now;
        }

        private Quaternion HandTurn(int side, Vector3 way, Vector3 palm) {
            Bone hand = Side(Bone.LeftHand, side), middle = side < 0 ? Bone.LeftMiddleProximal : Bone.RightMiddleProximal;
            var along = Has(middle) ? _at[middle] - _at[hand] : new Vector3(side, 0f, 0f);
            return Quaternion.LookRotation(way, palm) * Quaternion.Inverse(Quaternion.LookRotation(along, Vector3.down));
        }

        /// <summary>Procura dedos e lugar da borda em que nenhum ponto da pele entra na placa.</summary>
        internal SealGrip Grip(int side, float thick) {
            var key = (side, Mathf.RoundToInt(thick / Eye * 2000f));
            if (_grips.TryGetValue(key, out var known)) return known;
            // O jeito de a mão se deitar é da mão, e não da placa: procura-se uma vez só.
            var at = side < 0 ? 0 : 1;
            _pitches[at] ??= Search(side, Eye * 0.02f, Pitches).pitch;
            return _grips[key] = Loosen(side, thick, Search(side, thick, new[] { _pitches[at].Value }).grip);
        }

        private static readonly float[] Pitches = { 0f, 16f, 30f };
        private readonly float?[] _pitches = new float?[2];

        private (SealGrip grip, float pitch) Search(int side, float thick, float[] pitches) {
            var chosen = pitches[0];
            var tilt = Tilt * Mathf.Deg2Rad;
            var upright = HandTurn(side, new Vector3(-side * Mathf.Sin(tilt), Mathf.Cos(tilt), 0f), Vector3.forward);
            var skin = Skin(side);
            const int steps = 26;
            float From(int i) => Hand * Mathf.Lerp(0.2f, 1f, i / (steps - 1f));
            // Primeiro os quatro dedos, o mais planos que esta mão consegue.
            var best = new SealGrip { shape = HandShape.All[2], edge = Hand * 0.6f, back = Hand * 0.15f, turn = upright };
            var least = float.MaxValue;
            var back = new float[steps];
            // A mão deitada para trás abre lugar para a placa entre o polegar e a palma, e os dedos voltam dobrados até ela.
            foreach (var pitch in pitches) {
                var turn = Quaternion.AngleAxis(-pitch, Vector3.right) * upright;
                var flat = float.MaxValue;
                var curl = 0.8f;
                foreach (var c in new[] { 1.2f, 1f, 0.86f, 0.74f, 0.62f, 0.5f, 0.3f, 0.1f, -0.1f }) {
                    if (pitch == 0f && c < 0.5f) break;
                    var p = Posed(side, HandShape.Grip(c, 0f, 0f, 0f), turn);
                    float most = -Hand, palm = -Hand;
                    for (var i = 0; i < p.Length; i++) {
                        if (skin.thumb[i]) continue;
                        if (p[i].y > Hand * 0.45f) most = Mathf.Max(most, p[i].z); else if (p[i].y > Hand * 0.25f) palm = Mathf.Max(palm, p[i].z);
                    }
                    if (most >= flat && (pitch == 0f || most > palm + Hand * 0.02f)) continue;
                    flat = Mathf.Min(flat, most);
                    curl = c;
                }
                foreach (var spread in new[] { -1.8f, -1.2f, -0.6f, 0f, 0.7f })
                    foreach (var root in new[] { -1.8f, -1.2f, -0.6f, 0f, 0.8f })
                        foreach (var tip in new[] { -1.2f, -0.3f, 0.7f }) {
                            var shape = HandShape.Grip(curl, spread, root, tip);
                            var p = Posed(side, shape, turn);
                            for (var e = 0; e < steps; e++) {
                                back[e] = -Hand;
                                for (var i = 0; i < p.Length; i++) if (!skin.thumb[i] && p[i].y > From(e)) back[e] = Mathf.Max(back[e], p[i].z);
                            }
                            for (var e = 0; e < steps; e++) {
                                var d = back[e] + Hand * 0.015f;
                                if (d < -Hand * 0.5f) continue;
                                float gap = float.MaxValue, over = 0f, front = d + thick;
                                var clear = true;
                                for (var i = 0; i < p.Length && clear; i++) {
                                    if (!skin.thumb[i] || p[i].y < From(e) - Hand * 0.03f) continue;
                                    if (p[i].z < front + Hand * 0.012f) clear = false;
                                    gap = Mathf.Min(gap, p[i].z - front);
                                    over = Mathf.Max(over, p[i].y - From(e));
                                }
                                if (!clear) continue;
                                var held = over > Hand * 0.05f;
                                var cost = pitch * 0.004f + From(e) / Hand + d / Hand * 0.8f + (held ? gap / Hand * 1.5f - Mathf.Min(over / Hand, 0.35f) * 1.3f : 0.9f);
                                if (cost >= least) continue;
                                (least, chosen) = (cost, pitch);
                                best = new SealGrip { shape = shape, edge = From(e), back = d, turn = turn };
                            }
                        }
            }
            return (best, chosen);
        }

        /// <summary>Quatro dedos iguais parecem de luva: cada um dobra e se abre um pouco diferente, enquanto a pele não entrar na placa.</summary>
        private SealGrip Loosen(int side, float thick, SealGrip grip) {
            var skin = Skin(side);
            foreach (var much in new[] { 1f, 0.75f, 0.5f, 0.25f }) {
                var shape = grip.shape.Fanned(much);
                var p = Posed(side, shape, grip.turn);
                var back = -Hand;
                for (var i = 0; i < p.Length; i++) if (!skin.thumb[i] && p[i].y > grip.edge) back = Mathf.Max(back, p[i].z);
                back += Hand * 0.015f;
                // Dedo dobrado é mais grosso: a placa se afasta um pouco, e o polegar tem de continuar na frente dela.
                if (back > grip.back + Hand * 0.14f) continue;
                back = Mathf.Max(back, grip.back);
                var clear = true;
                for (var i = 0; i < p.Length && clear; i++) clear = !skin.thumb[i] || p[i].y < grip.edge - Hand * 0.03f || p[i].z >= back + thick + Hand * 0.004f;
                if (clear) return new SealGrip { shape = shape, edge = grip.edge, back = back, turn = grip.turn };
            }
            return grip;
        }

        /// <summary>A ponta do indicador que aponta, vista do pulso, com a mão como em pé.</summary>
        private Vector3 Tip(int side) {
            var at = side < 0 ? 0 : 1;
            if (_tips[at] is Vector3 known) return known;
            var p = Posed(side, HandShape.All[HandShape.Find("Apontar")], Quaternion.identity);
            var skin = Skin(side);
            var middle = side < 0 ? Bone.LeftMiddleProximal : Bone.RightMiddleProximal;
            var along = (Has(middle) ? _at[middle] - _at[Side(Bone.LeftHand, side)] : new Vector3(side, 0f, 0f)).normalized;
            var best = along * Hand;
            var far = float.MinValue;
            for (var i = 0; i < p.Length; i++) if (skin.index[i] && Vector3.Dot(p[i], along) > far) { far = Vector3.Dot(p[i], along); best = p[i]; }
            _tips[at] = best;
            return best;
        }

        /// <summary>O quanto a palma desce do pulso, onde a mão relaxada cruza uma borda desta grossura.</summary>
        private float Over(int side, float thick) {
            var key = (side, Mathf.RoundToInt(thick / Eye * 2000f));
            if (_overs.TryGetValue(key, out var known)) return known;
            var way = LayWay(side);
            var p = Posed(side, HandShape.All[HandShape.Find("Reta")], HandTurn(side, way, Vector3.down));
            var low = 0f;
            foreach (var q in p) if (Mathf.Abs(q.z - way.z * Hand * PalmAt) < thick * 0.5f + Hand * 0.3f) low = Mathf.Max(low, -q.y);
            return _overs[key] = low + Hand * 0.015f;
        }

        private const float PalmAt = 0.42f;
        /// <summary>A mão apoiada fica um pouco virada para fora.</summary>
        private static Vector3 LayWay(int side) => new Vector3(side * 0.25f, 0f, 1f).normalized;

        // O selo na pose --------------------------------------------------------------------

        /// <summary>O selo que as receitas seguram, ou null.</summary>
        public SealLook Seal { get; private set; }
        /// <summary>Largura, altura e grossura; e o quanto de pé ele tem quando fica no chão.</summary>
        public Vector3 Size { get; private set; }
        public float Legs { get; private set; }
        public Vector3 SealAt { get; private set; }
        public Quaternion SealTurn { get; private set; }
        private readonly float[] _holds = new float[2];

        /// <summary>Mede as mãos antes de montar: medir mexe no rascunho.</summary>
        public void Use(SealLook look) {
            Seal = look;
            if (look == null) return;
            var was = Twist;
            Twist = null;
            Outline();
            var thick = look.Size(Eye).z;
            foreach (var side in new[] { -1, 1 }) { Grip(side, thick); Tip(side); Over(side, thick); }
            Twist = was;
            Begin();
        }

        private void Begin() {
            if (Seal == null) return;
            Size = Seal.Size(Eye);
            Legs = 0f;
            _holds[0] = _holds[1] = 0f;
        }

        /// <summary>Num selo de grupo: nem tão pequeno que as mãos se encontrem, nem tão grande que entre em alguém.</summary>
        public void Limit(float min, float max, float high) {
            var s = Size;
            var k = Mathf.Clamp(s.x, min * Eye, max * Eye) / s.x;
            s = new Vector3(s.x * k, Mathf.Min(s.y * k, high * Eye), s.z);
            Size = s;
        }

        /// <summary>De pé no chão, com o alto nesta altura: placa e letreiro ganham pés; carta e bolha crescem.</summary>
        public void Stand(float top) {
            if (Seal.HasLegs) { Legs = Mathf.Max(0f, top - Size.y); return; }
            var k = top / Size.y;
            Size = new Vector3(Mathf.Min(Size.x * k, Eye * 0.7f), top, Size.z);
        }

        public void Put(Vector3 at, Quaternion turn) => (SealAt, SealTurn) = (at, turn);

        /// <summary>Segura pela borda de baixo. left e right são os lugares na borda; NaN deixa a mão livre.</summary>
        /// <param name="shared">Outra cópia segura o mesmo: o lugar não pode mudar.</param>
        public void Grab(Vector3 at, Quaternion turn, float left, float right, Vector3 elbow, bool shared = false) {
            if (!shared) Twist?.OnSeal(Eye, ref at, ref turn);
            for (var n = 0; n < (shared ? 1 : 4); n++) {
                var off = Vector3.zero;
                var hands = 0;
                foreach (var side in new[] { -1, 1 }) {
                    var x = side < 0 ? left : right;
                    if (float.IsNaN(x)) continue;
                    var g = Grip(side, Size.z);
                    var wrist = at + turn * new Vector3(x, -Size.y * 0.5f - g.edge, -Size.z * 0.5f - g.back);
                    Vector3 pole = elbow, way = Vector3.up;
                    var shrug = 0f;
                    Twist?.OnReach(side, ref pole, ref way, ref shrug);
                    Bone hand = Side(Bone.LeftHand, side);
                    Bend(Side(Bone.LeftUpperArm, side), Side(Bone.LeftLowerArm, side), hand, wrist, Out(side, pole), Hinge(side));
                    // A mão continua a linha do antebraço em vez de ficar reta em pé. Gira no plano da placa, em volta de onde a segura, e nada entra nela.
                    var fore = Quaternion.Inverse(turn) * (At(hand) - At(Side(Bone.LeftLowerArm, side)));
                    var natural = fore.y > 0f ? Mathf.Atan2(-fore.x, fore.y) * Mathf.Rad2Deg - side * Tilt : 0f;
                    var lean = Quaternion.AngleAxis(Mathf.Clamp(natural * 0.6f + side * -1.5f, -16f, 16f), Vector3.forward);
                    wrist = at + turn * (new Vector3(x, -Size.y * 0.5f, 0f) + lean * new Vector3(0f, -g.edge, -Size.z * 0.5f - g.back));
                    Bend(Side(Bone.LeftUpperArm, side), Side(Bone.LeftLowerArm, side), hand, wrist, Out(side, pole), Hinge(side));
                    _bones[hand].rotation = turn * lean * g.turn * _turn[hand];
                    _holds[side < 0 ? 0 : 1] = 1f;
                    off += At(hand) - wrist;
                    hands++;
                }
                // O braço não chegou: o selo vem até ele.
                if (hands == 0 || shared || off.magnitude < Eye * 0.0005f) break;
                at += off / hands;
            }
            Put(at, turn);
        }

        /// <summary>No ar entre um lançamento e a volta: a mão espera no lugar.</summary>
        public void Release() => _holds[0] = _holds[1] = 0f;

        /// <summary>Leva a ponta do indicador a um ponto.</summary>
        public void Touch(int side, Vector3 tip, Vector3 way, Vector3 palm, Vector3 elbow) {
            var turn = HandTurn(side, way.normalized, palm.normalized);
            var hand = Side(Bone.LeftHand, side);
            Bend(Side(Bone.LeftUpperArm, side), Side(Bone.LeftLowerArm, side), hand, tip - turn * Tip(side), Out(side, elbow), Hinge(side));
            _bones[hand].rotation = turn * _turn[hand];
        }

        /// <summary>Onde está a ponta do indicador agora.</summary>
        public Vector3 TipNow(int side) {
            var hand = Side(Bone.LeftHand, side);
            return At(hand) + _bones[hand].rotation * Quaternion.Inverse(_turn[hand]) * Tip(side);
        }

        /// <summary>A palma descansa num ponto da borda de cima, com os dedos para a frente.</summary>
        public void Lay(int side, Vector3 top, Vector3 elbow) {
            var way = LayWay(side);
            var turn = HandTurn(side, way, Vector3.down);
            var hand = Side(Bone.LeftHand, side);
            Bend(Side(Bone.LeftUpperArm, side), Side(Bone.LeftLowerArm, side), hand, top - way * (Hand * PalmAt) + Vector3.up * Over(side, Size.z), Out(side, elbow), Hinge(side));
            _bones[hand].rotation = turn * _turn[hand];
        }

        /// <summary>Segura com esta mão sem ser pela borda: equilibrado na ponta do dedo.</summary>
        public void Carry(int side) => _holds[side < 0 ? 0 : 1] = 1f;

        internal Quaternion RestOf(int hand) => _turn[hand == 0 ? Bone.LeftHand : Bone.RightHand];

        private void Record(SealTrack track, int f, bool flip) {
            Vector3 M(Vector3 v) => flip ? new Vector3(-v.x, v.y, v.z) : v;
            Quaternion Q(Quaternion q) => flip ? new Quaternion(q.x, -q.y, -q.z, q.w) : q;
            track.size = Size;
            track.legs = Legs;
            track.at[f] = M(SealAt);
            track.turn[f] = Q(SealTurn);
            for (var i = 0; i < 2; i++) {
                var b = i == 0 ? Bone.LeftHand : Bone.RightHand;
                var to = flip ? 1 - i : i;
                var back = Quaternion.Inverse(_bones[b].rotation * Quaternion.Inverse(_turn[b]));
                track.handAt[to][f] = M(back * (SealAt - At(b)));
                track.handTurn[to][f] = Q(back * SealTurn);
                track.hold[to][f] = _holds[i];
            }
        }

        /// <summary>Onde o selo ficou na última pose gravada.</summary>
        public SealTrack Track { get; private set; }

        // Medida: o selo dentro do corpo ou de um braço ----------------------------------------

        private void MeasureSeal(PoseCheck c) {
            if (Seal == null) return;
            Vector3 hips = At(Bone.Hips), neck = (At(Bone.LeftUpperArm) + At(Bone.RightUpperArm)) * 0.5f;
            Quaternion chest = Quaternion.Inverse(Chest), skull = Quaternion.Inverse(_bones[Bone.Head].rotation * Quaternion.Inverse(_turn[Bone.Head])), box = Quaternion.Inverse(SealTurn);
            for (var x = 0; x < 7; x++) for (var y = 0; y < 5; y++) {
                var at = SealAt + SealTurn * new Vector3(Size.x * (x / 6f - 0.5f), Size.y * (y / 4f - 0.5f), -Size.z * 0.5f);
                var along = Vector3.Dot(at - hips, neck - hips) / (neck - hips).sqrMagnitude;
                if (along > -0.15f && along < 1.05f) {
                    var q = chest * (at - Vector3.Lerp(hips, neck, along));
                    c.seal = Mathf.Max(c.seal, 1f - new Vector2(q.x / Wide, q.z / Mathf.Max(Bust, 0.01f)).magnitude);
                }
                var h = skull * (at - At(Bone.Head)) - new Vector3(0f, Eyes.y, 0f);
                c.seal = Mathf.Max(c.seal, 1f - new Vector3(h.x / Mane, h.y / (Skull * 1.3f), h.z / Snout).magnitude);
                for (var leg = -1; leg <= 1; leg += 2) {
                    Vector3 a = At(Side(Bone.LeftUpperLeg, leg)), b = At(Side(Bone.LeftLowerLeg, leg));
                    c.seal = Mathf.Max(c.seal, 1f - Vector3.Distance(at, Vector3.Lerp(a, b, Vector3.Dot(at - a, b - a) / (b - a).sqrMagnitude)) / Thigh);
                }
            }
            for (var side = -1; side <= 1; side += 2) {
                Vector3 a = At(Side(Bone.LeftUpperArm, side)), b = At(Side(Bone.LeftLowerArm, side)), e = At(Side(Bone.LeftHand, side));
                for (var k = 0; k <= 10; k++) {
                    var q = box * ((k < 5 ? Vector3.Lerp(a, b, k / 5f) : Vector3.Lerp(b, e, (k - 5) / 5.5f)) - SealAt);
                    var in_ = Mathf.Min(Size.x * 0.5f + ArmThick - Mathf.Abs(q.x), Mathf.Min(Size.y * 0.5f + ArmThick * 0.6f - Mathf.Abs(q.y), Size.z * 0.5f + ArmThick * 0.6f - Mathf.Abs(q.z)));
                    c.seal = Mathf.Max(c.seal, in_ / ArmThick);
                }
            }
        }
    }
}
