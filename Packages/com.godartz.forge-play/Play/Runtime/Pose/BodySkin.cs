using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// A pele de um avatar medida na malha dele: em volta de cada osso, a que distância ela está em cada direção.
    /// Cintura, busto, quadril, coxa e focinho têm a forma deste corpo, com a roupa justa que ele veste. Acompanha os ossos do rascunho a que foi ligada.
    /// Diz quanto um ponto entra no corpo, e molda a mão e os dedos ao que eles tocam.
    /// </summary>
    internal sealed class BodySkin {
        private const int Rows = 9, Turns = 16;

        /// <summary>Um pedaço do corpo: do osso "from" para a frente do eixo dele. A cabeça é medida a partir do meio.</summary>
        internal sealed class Part {
            public Bone from;
            /// <summary>0 e 1 são os braços, 2 e 3 as pernas; -1 é o tronco e -2 a cabeça.</summary>
            public int limb;
            /// <summary>Parte de cima, de baixo ou a ponta do membro.</summary>
            public int piece;
            public Vector3 off, axis, e1, e2;
            public float length, start, end, most, mean;
            public float[] skin;
            // Onde está agora.
            public Vector3 at;
            public Quaternion turn, back;
            public Part Copy() => (Part)MemberwiseClone();
        }

        private sealed class Data {
            public int key;
            public Part[] parts;
            public readonly float[] finger = new float[2];
        }

        // O Estúdio e a mesa da pose medem o mesmo corpo: uma vez basta.
        private static readonly ConditionalWeakTable<Animator, Data> Known = new ConditionalWeakTable<Animator, Data>();

        private readonly Animator _animator;
        private readonly Dictionary<Bone, Transform> _bones;
        private readonly Dictionary<Bone, Quaternion> _rest;
        private readonly Dictionary<Bone, Vector3> _restAt;
        private readonly Dictionary<Bone, Matrix4x4> _stand;
        private Data _data;
        private Part[] _parts;

        /// <param name="stand">Os ossos do rascunho na pose T.</param>
        public BodySkin(Animator animator, Dictionary<Bone, Transform> bones, Dictionary<Bone, Quaternion> rest, Dictionary<Bone, Vector3> restAt, Dictionary<Bone, Matrix4x4> stand) =>
            (_animator, _bones, _rest, _restAt, _stand) = (animator, bones, rest, restAt, stand);

        public IReadOnlyList<Part> Parts => _parts;
        private bool Has(Bone b) => _bones.ContainsKey(b);
        private Quaternion Frame(Bone b) => _bones[b].rotation * Quaternion.Inverse(_rest[b]);
        private static Bone S(Bone left, int limb) => limb % 2 == 0 ? left : (Bone)((int)left + 1);

        // Medir ----------------------------------------------------------------------------

        /// <summary>Mede de novo só se a roupa que aparece mudou.</summary>
        public void Measure() {
            var key = 17;
            var shown = new List<SkinnedMeshRenderer>();
            if (_animator != null)
                foreach (var r in _animator.GetComponentsInChildren<SkinnedMeshRenderer>(false)) {
                    if (!r.enabled || r.sharedMesh == null || r.sharedMesh.vertexCount == 0) continue;
                    shown.Add(r);
                    key = key * 31 + r.GetHashCode() * 7 + r.sharedMesh.GetHashCode();
                }
            if (_data != null && _data.key == key) return;
            if (_animator != null && Known.TryGetValue(_animator, out var known) && known.key == key) _data = known;
            else {
                _data = Take(shown);
                _data.key = key;
                if (_animator != null) { Known.Remove(_animator); Known.Add(_animator, _data); }
            }
            _parts = Array.ConvertAll(_data.parts, p => p.Copy());
        }

        private sealed class Bins {
            public readonly List<float>[] body = new List<float>[Rows * Turns], cloth = new List<float>[Rows * Turns];
        }

        private Data Take(List<SkinnedMeshRenderer> shown) {
            var data = new Data();
            var clouds = new List<(Dictionary<Bone, List<Vector3>> points, int count)>();
            foreach (var r in shown) {
                var c = Cloud(r);
                if (c.Count > 0) clouds.Add((c, c.Values.Sum(v => v.Count)));
            }
            // O corpo é a malha que está em mais ossos; as outras são roupa e enfeite.
            clouds = clouds.OrderByDescending(c => c.points.Count).ThenByDescending(c => c.count).ToList();
            var arm = Vector3.Distance(_restAt[Bone.LeftUpperArm], _restAt[Bone.LeftLowerArm]) + Vector3.Distance(_restAt[Bone.LeftLowerArm], _restAt[Bone.LeftHand]);
            var leg = Vector3.Distance(_restAt[Bone.LeftUpperLeg], _restAt[Bone.LeftLowerLeg]) + Vector3.Distance(_restAt[Bone.LeftLowerLeg], _restAt[Bone.LeftFoot]);
            var shoulder = Vector3.Distance(_restAt[Bone.LeftUpperArm], _restAt[Bone.RightUpperArm]) * 0.5f;
            List<Vector3> Of(int cloud, params Bone[] bones) {
                var all = new List<Vector3>();
                foreach (var b in bones) if (clouds[cloud].points.TryGetValue(b, out var l)) all.AddRange(l);
                return all;
            }
            var parts = new List<Part>();

            Part Tube(Bone from, Vector3 to, int limb, int piece, Bone[] of, Vector2 usual, float below, float above) {
                var a = _restAt[from];
                var p = new Part { from = from, limb = limb, piece = piece, length = Mathf.Max(Vector3.Distance(a, to), 1e-4f) };
                p.axis = (to - a) / p.length;
                p.e1 = Vector3.ProjectOnPlane(Mathf.Abs(p.axis.y) > 0.8f ? Vector3.right : Vector3.up, p.axis).normalized;
                p.e2 = Vector3.Cross(p.axis, p.e1);
                var clouds_ = Enumerable.Range(0, clouds.Count).Select(i => Of(i, of)).ToList();
                (p.start, p.end) = (0f, p.length);
                // Abaixo do quadril e além dos dedos do pé o corpo continua: até onde vão os pontos dele.
                if (clouds_.Count > 0 && clouds_[0].Count >= 30 && (below > 0f || above > 0f)) {
                    var along = clouds_[0].Select(v => Vector3.Dot(v - a, p.axis)).ToList();
                    p.start = Mathf.Clamp(Of_(along, 0.03f), -below, 0f);
                    p.end = Mathf.Clamp(Of_(along, 0.97f), p.length * 0.6f, p.length + above);
                } else p.start = -below * 0.5f;
                var bins = new Bins();
                for (var i = 0; i < clouds_.Count; i++)
                    foreach (var v in clouds_[i]) {
                        var q = v - a;
                        var t = Vector3.Dot(q, p.axis);
                        var row = Mathf.RoundToInt((t - p.start) / (p.end - p.start) * (Rows - 1));
                        if (row < 0 || row >= Rows) continue;
                        q -= p.axis * t;
                        Put(bins, i == 0, row, Mathf.Atan2(Vector3.Dot(q, p.e2), Vector3.Dot(q, p.e1)), q.magnitude);
                    }
                Skin(p, bins, (row, turn) => {
                    // Malha que o Unity não deixa ler: um tubo oval, com as proporções de sempre.
                    var angle = turn * Mathf.PI * 2f / Turns;
                    return 1f / new Vector2(Mathf.Cos(angle) / usual.x, Mathf.Sin(angle) / usual.y).magnitude;
                });
                parts.Add(p);
                return p;
            }

            var spine = new[] { Bone.Hips, Bone.Spine, Bone.Chest, Bone.UpperChest, Bone.Neck }.Where(Has).ToList();
            var trunk = new[] { Bone.Hips, Bone.Spine, Bone.Chest, Bone.UpperChest, Bone.LeftShoulder, Bone.RightShoulder };
            for (var i = 0; i < spine.Count; i++) {
                var neck = spine[i] == Bone.Neck;
                Tube(spine[i], _restAt[i + 1 < spine.Count ? spine[i + 1] : Bone.Head], -1, i, neck ? new[] { Bone.Neck } : trunk, neck ? new Vector2(shoulder * 0.4f, shoulder * 0.4f) : new Vector2(shoulder * 0.8f, shoulder * 0.55f), i == 0 ? leg * 0.25f : 0f, 0f);
            }
            for (var limb = 0; limb < 4; limb++) {
                var isArm = limb < 2;
                Bone u = S(isArm ? Bone.LeftUpperArm : Bone.LeftUpperLeg, limb), l = S(isArm ? Bone.LeftLowerArm : Bone.LeftLowerLeg, limb), e = S(isArm ? Bone.LeftHand : Bone.LeftFoot, limb);
                Vector2 R(float r) => Vector2.one * ((isArm ? arm : leg) * r);
                Tube(u, _restAt[l], limb, 0, new[] { u }, R(isArm ? 0.09f : 0.14f), 0f, 0f);
                Tube(l, _restAt[e], limb, 1, new[] { l }, R(isArm ? 0.075f : 0.09f), 0f, 0f);
                var next = isArm ? limb == 0 ? Bone.LeftMiddleProximal : Bone.RightMiddleProximal : S(Bone.LeftToes, limb);
                var tip = Has(next) ? _restAt[next] : _restAt[e] + (isArm ? (_restAt[e] - _restAt[l]).normalized * arm * 0.15f : Vector3.forward * leg * 0.14f);
                Tube(e, tip, limb, 2, isArm ? new[] { e } : new[] { e, next }, isArm ? new Vector2(arm * 0.035f, arm * 0.08f) : R(0.06f), 0f, isArm ? arm * 0.12f : leg * 0.2f);
            }

            var h = new Part { from = Bone.Head, limb = -2, off = new Vector3(0f, shoulder * 0.7f, 0f), axis = Vector3.up, e1 = Vector3.right, e2 = Vector3.forward };
            var heads = Enumerable.Range(0, clouds.Count).Select(i => Of(i, Bone.Head).Select(v => v - _restAt[Bone.Head]).ToList()).ToList();
            var most = heads.Count == 0 ? null : heads[0].Count >= 40 ? heads[0] : heads.OrderByDescending(x => x.Count).First();
            var round = shoulder * 0.75f;
            if (most != null && most.Count >= 40) {
                (float mid, float half) Span(Func<Vector3, float> of) { var all = most.Select(of).ToList(); float low = Of_(all, 0.04f), high = Of_(all, 0.96f); return ((low + high) * 0.5f, (high - low) * 0.5f); }
                var (x, y, z) = (Span(v => v.x), Span(v => v.y), Span(v => v.z));
                h.off = new Vector3(0f, y.mid, z.mid);
                round = Mathf.Clamp((x.half + y.half + z.half) / 3f, shoulder * 0.4f, shoulder * 6f);
            }
            var into = new Bins();
            for (var i = 0; i < heads.Count; i++)
                foreach (var v in heads[i]) {
                    var q = v - h.off;
                    var m = q.magnitude;
                    if (m < 1e-5f) continue;
                    Put(into, i == 0, Mathf.RoundToInt(Mathf.Acos(Mathf.Clamp(q.y / m, -1f, 1f)) / Mathf.PI * (Rows - 1)), Mathf.Atan2(q.z, q.x), m);
                }
            Skin(h, into, (_, __) => round);
            h.length = h.mean;
            parts.Add(h);

            for (var side = 0; side < 2; side++) {
                // Um dedo: do osso à pele, no meio dele.
                var away = new List<float>();
                for (var b = side == 0 ? Bone.LeftIndexProximal : Bone.RightIndexProximal; b <= (side == 0 ? Bone.LeftLittleIntermediate : Bone.RightLittleIntermediate); b++) {
                    if (((int)b - (int)Bone.LeftThumbProximal) % 3 == 2 || !Has(b) || !Has(b + 1)) continue;
                    Vector3 a = _restAt[b], way = _restAt[b + 1] - a;
                    if (clouds.Count > 0) foreach (var v in Of(0, b)) {
                        var t = Vector3.Dot(v - a, way) / Mathf.Max(way.sqrMagnitude, 1e-10f);
                        if (t > 0.1f && t < 0.9f) away.Add(Vector3.Distance(v, a + way * t));
                    }
                }
                data.finger[side] = away.Count < 12 ? arm * 0.018f : Mathf.Clamp(Of_(away, 0.5f), arm * 0.006f, arm * 0.06f);
            }
            data.parts = parts.ToArray();
            return data;
        }

        private static float Of_(List<float> all, float at) {
            all.Sort();
            return all[Mathf.Clamp(Mathf.RoundToInt((all.Count - 1) * at), 0, all.Count - 1)];
        }

        private static void Put(Bins bins, bool body, int row, float angle, float away) {
            var turn = Mathf.RoundToInt(Mathf.Repeat(angle / (Mathf.PI * 2f), 1f) * Turns) % Turns;
            var to = body ? bins.body : bins.cloth;
            (to[row * Turns + turn] ??= new List<float>()).Add(away);
        }

        /// <summary>De pontos soltos a uma superfície inteira: os buracos copiam os vizinhos.</summary>
        private static void Skin(Part p, Bins bins, Func<int, int, float> usual) {
            const int n = Rows * Turns;
            var r = new float[n];
            var sum = 0f;
            var some = 0;
            for (var i = 0; i < n; i++) {
                r[i] = -1f;
                if (bins.body[i] == null) continue;
                r[i] = Of_(bins.body[i], 0.85f);
                sum += r[i];
                some++;
            }
            var own = some > n / 6;
            var mean = own ? sum / some : 0f;
            for (var i = 0; i < n; i++) {
                if (bins.cloth[i] == null) continue;
                var c = Of_(bins.cloth[i], 0.6f);
                // Roupa justa conta como corpo. Saia rodada e casaco aberto cedem: a mão entra neles, como na vida.
                if (r[i] >= 0f) r[i] = Mathf.Max(r[i], Mathf.Min(c, r[i] + mean * 0.22f));
                else if (!own || c < mean * 1.3f) r[i] = c;
            }
            var known = r.Count(v => v >= 0f);
            if (known < n / 8) for (var i = 0; i < n; i++) r[i] = usual(i / Turns, i % Turns);
            else {
                for (var pass = 0; pass < Rows + Turns && known < n; pass++) {
                    var next = (float[])r.Clone();
                    for (var i = 0; i < n; i++) {
                        if (r[i] >= 0f) continue;
                        float all = 0f, count = 0f;
                        foreach (var k in Beside(i)) if (r[k] >= 0f) { all += r[k]; count++; }
                        if (count == 0f) continue;
                        next[i] = all / count;
                        known++;
                    }
                    r = next;
                }
                var soft = new float[n];
                for (var i = 0; i < n; i++) {
                    float all = 0f, count = 0f;
                    foreach (var k in Beside(i)) { all += r[k]; count++; }
                    soft[i] = r[i] * 0.6f + all / count * 0.4f;
                }
                r = soft;
            }
            (p.skin, p.most, p.mean) = (r, r.Max(), r.Average());
        }

        private static IEnumerable<int> Beside(int i) {
            int row = i / Turns, turn = i % Turns;
            yield return row * Turns + (turn + 1) % Turns;
            yield return row * Turns + (turn + Turns - 1) % Turns;
            if (row > 0) yield return i - Turns;
            if (row < Rows - 1) yield return i + Turns;
        }

        /// <summary>Os pontos da pele de uma malha na pose T, por osso que mais os leva.</summary>
        private Dictionary<Bone, List<Vector3>> Cloud(SkinnedMeshRenderer r) {
            var into = new Dictionary<Bone, List<Vector3>>();
            var mesh = r.sharedMesh;
            if (!mesh.isReadable) return into;
            var bones = r.bones;
            var binds = mesh.bindposes;
            var n = Mathf.Min(bones.Length, binds.Length);
            var known = new Dictionary<Transform, Bone>();
            foreach (var b in _bones.Keys) { var t = _animator.GetBoneTransform(b); if (t != null) known[t] = b; }
            var mine = new Bone[n];
            var to = new Matrix4x4[n];
            var any = false;
            for (var i = 0; i < n; i++) {
                mine[i] = Bone.LastBone;
                if (bones[i] == null || !Kin(bones[i], known, out var kin, out var bone)) continue;
                mine[i] = bone;
                to[i] = _stand[bone] * kin.worldToLocalMatrix * bones[i].localToWorldMatrix * binds[i];
                any = true;
            }
            if (!any) return into;
            var points = mesh.vertices;
            Shapes(r, mesh, points);
            var most = new Bone[points.Length];
            using (var counts = mesh.GetBonesPerVertex())
            using (var weights = mesh.GetAllBoneWeights()) {
                if (counts.Length != points.Length) return into;
                for (int v = 0, at = 0; v < counts.Length; at += counts[v], v++) {
                    most[v] = Bone.LastBone;
                    if (counts[v] == 0) continue;
                    // O primeiro peso é sempre o maior.
                    var first = weights[at];
                    if (first.boneIndex >= n || mine[first.boneIndex] == Bone.LastBone) continue;
                    var sum = Vector3.zero;
                    var all = 0f;
                    for (var k = at; k < at + Mathf.Min((int)counts[v], 4); k++) {
                        var w = weights[k];
                        if (w.boneIndex >= n || mine[w.boneIndex] == Bone.LastBone) continue;
                        sum += to[w.boneIndex].MultiplyPoint3x4(points[v]) * w.weight;
                        all += w.weight;
                    }
                    points[v] = sum / all;
                    most[v] = mine[first.boneIndex];
                }
            }
            void Add(Bone b, Vector3 p) { if (!into.TryGetValue(b, out var l)) into[b] = l = new List<Vector3>(); l.Add(p); }
            var skip = Mathf.Max(1, points.Length / 25000);
            for (var v = 0; v < points.Length; v += skip) if (most[v] != Bone.LastBone) Add(most[v], points[v]);
            if (points.Length > 9000) return into;
            // Corpo de poucos polígonos: o meio dos triângulos grandes também é pele.
            var grain = Vector3.Distance(_restAt[Bone.LeftUpperArm], _restAt[Bone.LeftLowerArm]) * 0.12f;
            var tris = mesh.triangles;
            for (var i = 0; i + 2 < tris.Length; i += 3) {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                if (most[a] == Bone.LastBone || most[b] == Bone.LastBone || most[c] == Bone.LastBone) continue;
                var cut = Mathf.Min(6, Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max((points[a] - points[b]).sqrMagnitude, (points[b] - points[c]).sqrMagnitude, (points[c] - points[a]).sqrMagnitude)) / grain));
                for (var x = 0; x <= cut && cut > 1; x++)
                    for (var y = 0; y <= cut - x; y++) {
                        float u = (float)x / cut, w = (float)y / cut, z = 1f - u - w;
                        if (u > 0.99f || w > 0.99f || z > 0.99f) continue;
                        Add(u >= w && u >= z ? most[a] : w >= z ? most[b] : most[c], points[a] * u + points[b] * w + points[c] * z);
                    }
            }
            return into;
        }

        /// <summary>O osso do corpo que leva este: ele mesmo, ou o de cima quando é um osso de apoio curto, como busto e torção. Cabelo, rabo e saia ficam de fora.</summary>
        private static bool Kin(Transform t, Dictionary<Transform, Bone> known, out Transform kin, out Bone bone) {
            var steps = 0;
            var last = t;
            for (kin = t; kin != null; last = kin, kin = kin.parent, steps++) {
                if (!known.TryGetValue(kin, out bone)) continue;
                if (steps == 0) return true;
                return steps <= 2 && bone != Bone.Head && Tall(last, known) < 3;
            }
            bone = Bone.LastBone;
            return false;
        }

        private static int Tall(Transform t, Dictionary<Transform, Bone> known) {
            var most = 0;
            foreach (Transform c in t) if (!known.ContainsKey(c)) most = Mathf.Max(most, Tall(c, known) + 1);
            return most;
        }

        /// <summary>As formas ligadas mudam o corpo: busto maior, barriga que some debaixo da roupa.</summary>
        private static void Shapes(SkinnedMeshRenderer r, Mesh mesh, Vector3[] points) {
            Vector3[] move = null;
            var done = 0;
            for (var i = 0; i < mesh.blendShapeCount && done < 32; i++) {
                var w = r.GetBlendShapeWeight(i);
                if (Mathf.Abs(w) < 1f || mesh.GetBlendShapeFrameCount(i) == 0) continue;
                var frame = mesh.GetBlendShapeFrameCount(i) - 1;
                var full = mesh.GetBlendShapeFrameWeight(i, frame);
                if (Mathf.Abs(full) < 0.01f) continue;
                move ??= new Vector3[points.Length];
                mesh.GetBlendShapeFrameVertices(i, frame, move, null, null);
                for (var v = 0; v < points.Length; v++) points[v] += move[v] * (w / full);
                done++;
            }
        }

        // Encostar -------------------------------------------------------------------------

        /// <summary>A pele de quem está perto, já no espaço deste corpo. Fica parada durante o gesto.</summary>
        public readonly List<Part> Guests = new List<Part>();

        /// <summary>Traz a pele de outro corpo para perto deste.</summary>
        /// <param name="to">Do espaço dele para o deste.</param>
        public void Meet(BodySkin other, Matrix4x4 to) {
            var turn = to.rotation;
            var size = to.lossyScale.x;
            foreach (var p in other._parts) {
                var g = p.Copy();
                g.at = to.MultiplyPoint3x4(p.at);
                g.turn = turn * p.turn;
                g.back = Quaternion.Inverse(g.turn);
                (g.length, g.start, g.end, g.most, g.mean) = (p.length * size, p.start * size, p.end * size, p.most * size, p.mean * size);
                if (Mathf.Abs(size - 1f) > 1e-4f) g.skin = Array.ConvertAll(p.skin, v => v * size);
                Guests.Add(g);
            }
        }

        /// <summary>Quanto este corpo, levado para o lado por "shift", entra em quem está perto.</summary>
        /// <param name="limbs">Conta também braços e pernas, e não só tronco e cabeça.</param>
        /// <param name="way">Para onde ele sairia.</param>
        public float Against(bool limbs, Vector3 shift, out Vector3 way) {
            var worst = float.NegativeInfinity;
            way = Vector3.zero;
            foreach (var p in _parts) {
                if (!limbs && p.limb >= 0) continue;
                // Pele e pelo cedem um pouco: encostar não é atravessar.
                var fat = p.mean * 0.85f;
                for (var k = 0; k < (p.limb == -2 ? 1 : 3); k++) {
                    var at = shift + p.at + (p.limb == -2 ? Vector3.zero : p.turn * p.axis * Mathf.Lerp(p.start, p.end, 0.15f + k * 0.35f));
                    foreach (var g in Guests) {
                        var deep = Into(g, at, fat, out var to);
                        if (deep > worst) (worst, way) = (deep, to);
                    }
                }
            }
            return worst;
        }

        /// <summary>As partes vão para onde os ossos estão.</summary>
        public void Follow() {
            foreach (var p in _parts) {
                p.turn = Frame(p.from);
                p.back = Quaternion.Inverse(p.turn);
                p.at = _bones[p.from].position + p.turn * p.off;
            }
        }

        private static float At(Part p, float row, float turn, out float up, out float around) {
            row = Mathf.Clamp(row, 0f, Rows - 1.001f);
            turn = Mathf.Repeat(turn, Turns);
            int a = (int)row, c = (int)turn % Turns, d = (c + 1) % Turns;
            float x = row - a, y = turn - (int)turn;
            float r00 = p.skin[a * Turns + c], r01 = p.skin[a * Turns + d], r10 = p.skin[(a + 1) * Turns + c], r11 = p.skin[(a + 1) * Turns + d];
            float low = Mathf.Lerp(r00, r01, y), high = Mathf.Lerp(r10, r11, y);
            up = high - low;
            around = Mathf.Lerp(r01 - r00, r11 - r10, x);
            return Mathf.Lerp(low, high, x);
        }

        /// <summary>Quanto uma bolinha entra nesta parte; negativo é a folga. Longe dela, -infinito.</summary>
        /// <param name="way">Para fora da pele.</param>
        public static float Into(Part p, Vector3 point, float fat, out Vector3 way) {
            way = Vector3.zero;
            var q = p.back * (point - p.at);
            var near = p.mean * 1.2f;
            if (p.limb == -2) {
                var m = q.magnitude;
                if (m > p.most + fat + near) return float.NegativeInfinity;
                var out_ = m < 1e-5f ? Vector3.forward : q / m;
                var r = At(p, Mathf.Acos(Mathf.Clamp(out_.y, -1f, 1f)) / Mathf.PI * (Rows - 1), Mathf.Atan2(out_.z, out_.x) / (Mathf.PI * 2f) * Turns, out _, out _);
                way = p.turn * out_;
                return r - m + fat;
            }
            var t = Vector3.Dot(q, p.axis);
            // Uma folga nas pontas: com o corpo dobrado, entre um osso e o outro sobraria um vão.
            var spare = p.length * 0.12f;
            if (t < p.start - spare || t > p.end + spare) return float.NegativeInfinity;
            var v = q - p.axis * t;
            var far = v.magnitude;
            if (far > p.most + fat + near) return float.NegativeInfinity;
            var dir = far < 1e-5f ? (Mathf.Abs(p.axis.z) < 0.8f ? Vector3.forward : Vector3.up) : v / far;
            var step = (p.end - p.start) / (Rows - 1);
            var skin = At(p, (t - p.start) / step, Mathf.Atan2(Vector3.Dot(dir, p.e2), Vector3.Dot(dir, p.e1)) / (Mathf.PI * 2f) * Turns, out var up, out var around);
            var normal = dir - p.axis * Mathf.Clamp(up / step, -1.2f, 1.2f) - Vector3.Cross(p.axis, dir) * Mathf.Clamp(around * Turns / (Mathf.PI * 2f) / Mathf.Max(skin, 1e-5f), -1.2f, 1.2f);
            var size = normal.magnitude;
            way = p.turn * (normal / size);
            return (skin - far) / size + fat;
        }

        /// <summary>O mesmo, com o corpo todo menos o próprio membro.</summary>
        /// <param name="arms">Conta também o outro braço.</param>
        public float Into(Vector3 point, float fat, int own, bool arms, out Vector3 way) {
            var worst = float.NegativeInfinity;
            way = Vector3.zero;
            foreach (var p in _parts) {
                if (p.limb == own || !arms && p.limb >= 0 && p.limb < 2) continue;
                var d = Into(p, point, fat, out var to);
                if (d > worst) (worst, way) = (d, to);
            }
            // A mão se deita também na pele de outra pessoa.
            foreach (var p in Guests) {
                var d = Into(p, point, fat, out var to);
                if (d > worst) (worst, way) = (d, to);
            }
            return worst;
        }

        /// <summary>A folga até uma região só: -1 tronco, -2 cabeça, 2 pernas. Dentro de qualquer outra parte, vale ela.</summary>
        public float Onto(int region, Vector3 point, float fat, int own, out Vector3 way) {
            var all = Into(point, fat, own, false, out way);
            if (all > 0f) return all;
            var worst = float.NegativeInfinity;
            var spare = Half(own) * 3f;
            foreach (var p in _parts) {
                if (region < 0 ? p.limb != region : p.limb < 2) continue;
                // De longe também: a mão da receita pode ter parado a um palmo de uma perna fina.
                var d = Into(p, point, fat + spare, out var to) - spare;
                if (d > worst) (worst, way) = (d, to);
            }
            return worst;
        }

        /// <summary>O pior de cinco pontos da palma: o meio, a base, as juntas e os dois cantos.</summary>
        public float Pressed(int region, int limb, out Vector3 way) {
            var hand = S(Bone.LeftHand, limb);
            var frame = Frame(hand);
            Vector3 at = _bones[hand].position, along = frame * Way(limb);
            var flat = Flat(limb);
            var side = Vector3.Cross(along, frame * Vector3.down).normalized * Mathf.Max(0f, flat.y - flat.x);
            var worst = float.NegativeInfinity;
            way = Vector3.zero;
            for (var k = 0; k < 5; k++) {
                var d = Onto(region, at + along * (k == 0 ? 0.7f : k == 1 ? 0.3f : 1f) + (k < 3 ? Vector3.zero : k == 3 ? side : -side), flat.x, limb, out var to);
                // Quem diz para que lado fica a pele é o meio da palma; os outros só afastam.
                if (k == 0) (worst, way) = (d, to);
                else if (d > worst && d > 0f) worst = d;
            }
            return worst;
        }

        /// <summary>O ponto da pele da cabeça neste rumo, nos eixos dela.</summary>
        public Vector3 Face(Vector3 way) {
            var p = Head;
            way = way.normalized;
            var far = At(p, Mathf.Acos(Mathf.Clamp(way.y, -1f, 1f)) / Mathf.PI * (Rows - 1), Mathf.Atan2(way.z, way.x) / (Mathf.PI * 2f) * Turns, out _, out _);
            return p.at + p.turn * way * far;
        }

        public Part PartOf(int limb, int piece) => Array.Find(_parts, p => p.limb == limb && (limb < 0 || p.piece == piece));
        public Part Head => Array.Find(_parts, p => p.limb == -2);

        /// <summary>Meia altura e meia largura da palma ou do pé.</summary>
        public Vector2 Flat(int limb) {
            var p = PartOf(limb, 2);
            float Of(int turn) { var sum = 0f; for (var row = Rows / 2 - 1; row <= Rows / 2 + 1; row++) sum += p.skin[row * Turns + turn % Turns] / 3f; return sum; }
            float R(int turn) => Mathf.Max(Of(turn), Of(turn + Turns / 2));
            var (high, wide) = (R(0), R(Turns / 4));
            return new Vector2(Mathf.Min(high, wide), Mathf.Max(high, wide));
        }

        /// <summary>Um ponto da pele do tronco, na altura de "point" e no rumo pedido.</summary>
        /// <param name="wide">Quanto a pele fica longe do meio do corpo ali.</param>
        public Vector3 Trunk(Vector3 point, Vector3 way, out float wide) {
            Part best = null;
            var least = float.MaxValue;
            foreach (var p in _parts) {
                if (p.limb != -1) continue;
                var t = Vector3.Dot(p.back * (point - p.at), p.axis);
                var off = t < p.start ? p.start - t : t > p.end ? t - p.end : 0f;
                if (off < least) (least, best) = (off, p);
            }
            var local = best.back * way;
            local = (local - best.axis * Vector3.Dot(local, best.axis)).normalized;
            var along = Mathf.Clamp(Vector3.Dot(best.back * (point - best.at), best.axis), best.start, best.end);
            wide = At(best, (along - best.start) / (best.end - best.start) * (Rows - 1), Mathf.Atan2(Vector3.Dot(local, best.e2), Vector3.Dot(local, best.e1)) / (Mathf.PI * 2f) * Turns, out _, out _);
            return best.at + best.turn * (best.axis * along + local * wide);
        }

        // A mão no corpo --------------------------------------------------------------------

        private Vector3 Way(int limb) {
            var middle = limb == 0 ? Bone.LeftMiddleProximal : Bone.RightMiddleProximal;
            var hand = S(Bone.LeftHand, limb);
            return Has(middle) ? _restAt[middle] - _restAt[hand] : PartOf(limb, 2).axis * PartOf(limb, 2).length;
        }

        /// <summary>Do pulso às juntas dos dedos: metade da mão.</summary>
        public float Half(int limb) => Way(limb).magnitude;
        public Vector3 Palm(int limb) { var h = S(Bone.LeftHand, limb); return _bones[h].position + Frame(h) * Way(limb) * 0.7f; }

        /// <summary>Deita a palma na pele que está debaixo dela, tanto mais quanto mais perto.</summary>
        /// <param name="reach">Até que distância a pele chama a mão, em mãos.</param>
        /// <returns>De 0, longe, a 1, encostada.</returns>
        public float Lay(int limb, float reach, bool arms) {
            var hand = S(Bone.LeftHand, limb);
            var half = Half(limb);
            var gap = -Into(Palm(limb), Flat(limb).x, limb, arms, out var way);
            if (float.IsInfinity(gap) || gap > half * 2f * reach) return 0f;
            var much = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(half * 0.12f, half * 2f * reach, gap));
            var palm = Frame(hand) * Vector3.down;
            // As costas da mão também encostam: atrás do corpo ela não dá meia-volta.
            if (Vector3.Dot(palm, way) > 0.3f) palm = -palm;
            PoseBody.Between(palm, -way, out var angle, out var axis);
            _bones[hand].rotation = Quaternion.AngleAxis(Mathf.Min(angle, 75f) * much, axis) * _bones[hand].rotation;
            return much;
        }

        /// <summary>Punho fechado, dedo apontado e sinal de paz são gestos: esses dedos ficam como estão.</summary>
        public bool Open(int limb) {
            var hand = Frame(S(Bone.LeftHand, limb));
            float low = float.MaxValue, high = 0f;
            for (var f = 1; f < 5; f++) {
                var b = Finger(limb, f, 0);
                if (!Has(b)) continue;
                var last = Has(b + 2) ? b + 2 : Has(b + 1) ? b + 1 : b;
                var bent = Vector3.Angle(hand * Along(b), Frame(last) * Along(b));
                (low, high) = (Mathf.Min(low, bent), Mathf.Max(high, bent));
            }
            return high < 115f && high - low < 75f;
        }

        private static Bone Finger(int limb, int finger, int joint) => (Bone)((int)(limb == 0 ? Bone.LeftThumbProximal : Bone.RightThumbProximal) + finger * 3 + joint);
        private Vector3 Along(Bone b) => Has(b + 1) && ((int)b - (int)Bone.LeftThumbProximal) % 3 < 2 ? (_restAt[b + 1] - _restAt[b]).normalized : ((int)b - (int)Bone.LeftThumbProximal) % 3 > 0 && Has(b - 1) ? (_restAt[b] - _restAt[b - 1]).normalized : Way(b < Bone.RightThumbProximal ? 0 : 1).normalized;

        /// <summary>Uma mão solta, com os dedos um pouco dobrados: é como ficam os que não encontram pele.</summary>
        public void Ease(int limb) {
            var hand = Frame(S(Bone.LeftHand, limb));
            for (var f = 1; f < 5; f++) {
                var bent = 0f;
                for (var k = 0; k < 3; k++) {
                    var b = Finger(limb, f, k);
                    if (!Has(b)) continue;
                    bent += k == 0 ? 12f : k == 1 ? 20f : 12f;
                    _bones[b].rotation = hand * Quaternion.AngleAxis(bent, Vector3.Cross(Along(Has(Finger(limb, f, 0)) ? Finger(limb, f, 0) : b), Vector3.down).normalized) * _rest[b];
                }
            }
        }

        private static readonly float[] Least = { -28f, 0f, 0f }, Most = { 70f, 85f, 55f };

        /// <summary>Fecha cada dedo, junta por junta, até ele encostar na pele. Sem pele debaixo dele, fica como estava.</summary>
        public void Fingers(int limb, float much, bool arms) {
            if (much <= 0f) return;
            var fat = _data.finger[limb];
            var hand = Frame(S(Bone.LeftHand, limb));
            var open = Open(limb);
            for (var f = 0; f < 5; f++) {
                var bones = new List<Bone>();
                for (var k = 0; k < 3; k++) if (Has(Finger(limb, f, k))) bones.Add(Finger(limb, f, k));
                if (bones.Count == 0) continue;
                var was = bones.ConvertAll(b => _bones[b].localRotation);
                float Deep(int k) {
                    Vector3 a = _bones[bones[k]].position, b = k + 1 < bones.Count ? _bones[bones[k + 1]].position : a + _bones[bones[k]].rotation * Quaternion.Inverse(_rest[bones[k]]) * Along(bones[k]) * Size(bones, k);
                    return Mathf.Max(Into(b, fat, limb, arms, out _), Into((a + b) * 0.5f, fat, limb, arms, out _));
                }
                if (f == 0 || !open) {
                    // O polegar e os dedos de um gesto só saem de dentro.
                    float All() { var d = float.NegativeInfinity; for (var k = 0; k < bones.Count; k++) d = Mathf.Max(d, Deep(k)); return d; }
                    var first = _bones[bones[0]];
                    var turn = first.rotation;
                    var axis = f == 0 ? hand * Way(limb).normalized : hand * Vector3.Cross(Along(bones[0]), Vector3.down).normalized;
                    var (best, least) = (0f, All());
                    for (var a = 8f; a <= 56f && least > fat * 0.3f; a += 8f)
                        foreach (var s in new[] { a, -a }) {
                            first.rotation = Quaternion.AngleAxis(s, axis) * turn;
                            var d = All();
                            if (d < least - fat * 0.05f) (best, least) = (s, d);
                        }
                    first.rotation = Quaternion.AngleAxis(best * much, axis) * turn;
                    continue;
                }
                var bent = 0f;
                var start = 0f;
                for (var k = 0; k < bones.Count; k++) {
                    var b = bones[k];
                    var t = _bones[b];
                    var axis = Vector3.Cross(Along(bones[0]), Vector3.down).normalized;
                    // Quanto ele já dobrava aqui.
                    t.localRotation = was[k];
                    var whole = Vector3.SignedAngle(Along(b), Vector3.ProjectOnPlane(Quaternion.Inverse(hand) * Frame(b) * Along(b), axis), axis);
                    if (k == 0) start = 0f;
                    var usual = Mathf.Clamp(whole - start, Least[k], Most[k]);
                    start = whole;
                    void Bend(float angle) => t.rotation = hand * Quaternion.AngleAxis(bent + angle, axis) * _rest[b];
                    float good = Least[k], hit = float.NaN;
                    for (var a = Least[k]; a <= Most[k]; a += 7f) {
                        Bend(a);
                        if (Deep(k) > 0f) { hit = a; break; }
                        good = a;
                    }
                    if (!float.IsNaN(hit)) {
                        for (var i = 0; i < 4 && hit > good; i++) {
                            var half = (good + hit) * 0.5f;
                            Bend(half);
                            if (Deep(k) > 0f) hit = half; else good = half;
                        }
                    } else good = usual;
                    Bend(good);
                    bent += good;
                }
                if (much < 1f) for (var k = 0; k < bones.Count; k++) _bones[bones[k]].localRotation = Quaternion.Slerp(was[k], _bones[bones[k]].localRotation, much);
            }
        }

        private float Size(List<Bone> bones, int k) => k == 0 ? Half(bones[0] < Bone.RightThumbProximal ? 0 : 1) * 0.5f : Vector3.Distance(_restAt[bones[k]], _restAt[bones[k - 1]]) * 0.85f;
    }
}
