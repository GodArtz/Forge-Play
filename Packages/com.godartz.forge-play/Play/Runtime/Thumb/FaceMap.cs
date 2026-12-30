using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O rosto de um avatar, medido uma vez: onde ficam os olhos, a boca e o alto da cabeça, e o relevo da pele.
    /// Tudo na distância entre os olhos dele, para um adesivo assentar igual num rosto grande, pequeno ou com focinho.
    /// </summary>
    internal sealed class FaceMap {
        private const int Cells = 41;
        private const float Side = 2f, Over = 2f, Under = 2.6f;

        /// <summary>O osso que leva o rosto.</summary>
        public readonly Transform bone;
        /// <summary>Boca abaixo dos olhos, alto da cabeça acima deles e o meio dela atrás deles.</summary>
        public float Mouth { get; private set; } = 1.05f;
        public float Crown { get; private set; } = 2.2f;
        public float Core { get; private set; } = -1.4f;
        /// <summary>Como os olhos foram achados. Serve para conferir.</summary>
        public string How { get; private set; }

        // Do rosto (para o lado, para baixo e para a frente) ao osso.
        private Vector3 _right, _down, _ahead, _eyes;
        private float _unit;
        private float[,] _skin;

        /// <summary>A distância entre os olhos, na medida do osso.</summary>
        internal float Unit => _unit;
        internal bool HasSkin => _skin != null;
        /// <summary>Tem ossos de gente: dá para saber o que é mão.</summary>
        public bool Parts { get; private set; }

        /// <param name="head">O osso da cabeça, ou null num avatar que não é de gente.</param>
        /// <param name="rest">Para onde esse osso aponta com o avatar parado, visto da raiz dele.</param>
        /// <param name="view">Do osso da cabeça ao ponto de visão, com o avatar parado e no tamanho dele. Sem osso, da raiz.</param>
        /// <param name="eye">A altura dos olhos nesse tamanho.</param>
        public FaceMap(Transform body, Transform head, Quaternion rest, Vector3 view, float eye, VRCAvatarDescriptor own, VRCAvatarDescriptor.CustomEyeLookSettings set) {
            var skins = body.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null && r.sharedMesh.isReadable).ToList();
            var lids = Lids(skins, own, set).ToList();
            bone = head;
            if (bone == null) {
                // Sem esqueleto de gente, o rosto anda com o osso que mais manda nas pálpebras.
                bone = lids.Select(l => Master(l.skin, l.shape)).FirstOrDefault(b => b != null) ?? body;
                rest = Quaternion.Inverse(body.rotation) * bone.rotation;
                view += Quaternion.Inverse(body.rotation) * (body.position - bone.position);
            }
            var scale = Mathf.Max(0.0001f, bone.lossyScale.y);
            var back = Quaternion.Inverse(rest);
            (_right, _down, _ahead) = (back * Vector3.left, back * Vector3.down, back * Vector3.forward);
            var tall = eye / scale;
            Vector3 Flat(Vector3 p) => new Vector3(Vector3.Dot(p, _right), Vector3.Dot(p, _down), Vector3.Dot(p, _ahead));

            var eyes = back * view / scale;
            _unit = tall * 0.045f;
            How = "visão";
            SkinnedMeshRenderer face = null;
            if (FromLids(lids, Flat, tall, out var a, out var b, out face)) How = "piscar";
            else if (FromBones(body, set, tall, out a, out b)) How = "ossos dos olhos";
            if (How != "visão") { eyes = (a + b) * 0.5f; _unit = Mathf.Abs(Flat(a).x - Flat(b).x); }
            _eyes = eyes;
            Vector3 On(Vector3 p) => Flat(p - _eyes) / _unit;

            Core = head != null ? Mathf.Clamp(On(Vector3.zero).z, -2.6f, -0.7f) : -1.4f;
            if (face == null) face = skins.Where(r => r.gameObject.activeInHierarchy).OrderByDescending(r => Points(r, 1).Count(p => { var q = On(p); return Mathf.Abs(q.x) < 1f && Mathf.Abs(q.y) < 1.2f && q.z > Core; })).FirstOrDefault();
            if (face != null) Relief(face, On);
            Lips(skins, own, On);
            // O alto do meio da cabeça. Orelhas compridas têm os ossos delas: vale o que o osso da cabeça segura.
            Parts = head != null;
            float top = 0f, skull = 0f;
            foreach (var r in skins) {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                float High(IEnumerable<Vector3> all, float most) { foreach (var p in all) { var q = On(p); if (Mathf.Abs(q.x) < 0.45f && Mathf.Abs(q.z - Core) < 1.2f && -q.y > most) most = -q.y; } return most; }
                top = High(Points(r, 3), top);
                skull = High(Points(r, 2, true), skull);
            }
            if (skull > 1f) top = skull;
            if (top > 0f) Crown = Mathf.Clamp(top, 1f, 2.6f);
        }

        // Olhos --------------------------------------------------------------------------------

        private static readonly string[] Shut = { "blink", "まばたき", "eyeclos", "eye_clos", "eyesclos", "eyes_clos", "eye clos", "wink", "ウィンク" };

        /// <summary>O que fecha os olhos deste avatar: primeiro o que ele mesmo diz, depois pelo nome.</summary>
        private static IEnumerable<(SkinnedMeshRenderer skin, int shape)> Lids(List<SkinnedMeshRenderer> skins, VRCAvatarDescriptor own, VRCAvatarDescriptor.CustomEyeLookSettings set) {
            if (own != null && set.eyelidType == VRCAvatarDescriptor.EyelidType.Blendshapes && set.eyelidsSkinnedMesh != null && set.eyelidsBlendshapes is { Length: > 0 }) {
                var r = skins.Find(s => s.sharedMesh == set.eyelidsSkinnedMesh.sharedMesh);
                var at = set.eyelidsBlendshapes[0];
                if (r != null && at >= 0 && at < r.sharedMesh.blendShapeCount) yield return (r, at);
            }
            foreach (var word in Shut) foreach (var r in skins) {
                var n = 0;
                for (var i = 0; i < r.sharedMesh.blendShapeCount && n < 4; i++) if (r.sharedMesh.GetBlendShapeName(i).ToLowerInvariant().Contains(word)) { n++; yield return (r, i); }
            }
        }

        private bool FromLids(List<(SkinnedMeshRenderer skin, int shape)> lids, Func<Vector3, Vector3> flat, float tall, out Vector3 left, out Vector3 right, out SkinnedMeshRenderer face) {
            (left, right, face) = (default, default, null);
            // Quem pisca um olho de cada vez precisa do par.
            var all = new List<(Vector3 at, float w)>();
            SkinnedMeshRenderer of = null;
            foreach (var (skin, shape) in lids.Take(12)) {
                if (of != skin) { all.Clear(); of = skin; }
                all.AddRange(Moves(skin, shape));
                if (all.Count == 0) continue;
                float min = all.Min(m => flat(m.at).x), max = all.Max(m => flat(m.at).x), mid = (min + max) * 0.5f;
                Vector3 l = Vector3.zero, r = Vector3.zero;
                float lw = 0f, rw = 0f;
                foreach (var (at, w) in all) if (flat(at).x < mid) { l += at * w; lw += w; } else { r += at * w; rw += w; }
                if (lw < rw * 0.2f || rw < lw * 0.2f || lw <= 0f || rw <= 0f) continue;
                (l, r) = (l / lw, r / rw);
                Vector3 p = flat(l), q = flat(r);
                var unit = q.x - p.x;
                if (unit < tall * 0.012f || unit > tall * 0.3f || Mathf.Abs(p.y - q.y) > unit * 0.4f) continue;
                (left, right, face) = (l, r, skin);
                return true;
            }
            return false;
        }

        private bool FromBones(Transform body, VRCAvatarDescriptor.CustomEyeLookSettings set, float tall, out Vector3 left, out Vector3 right) {
            (left, right) = (default, default);
            Transform l = null, r = null;
            var animator = body.GetComponent<Animator>();
            if (animator != null && animator.isHuman) (l, r) = (animator.GetBoneTransform(HumanBodyBones.LeftEye), animator.GetBoneTransform(HumanBodyBones.RightEye));
            if (l == null || r == null) (l, r) = (set.leftEye, set.rightEye);
            if (l == null || r == null || !l.IsChildOf(body) || !r.IsChildOf(body)) return false;
            (left, right) = (bone.InverseTransformPoint(l.position), bone.InverseTransformPoint(r.position));
            var unit = Mathf.Abs(Vector3.Dot(left - right, _right));
            return unit > tall * 0.012f && unit < tall * 0.3f && Mathf.Abs(Vector3.Dot(left - right, _down)) < unit * 0.4f;
        }

        // Boca ---------------------------------------------------------------------------------

        private static readonly string[] Open = { "vrc.v_aa", "v_aa", "jawopen", "mouthopen", "mouth_open", "あ" };

        private void Lips(List<SkinnedMeshRenderer> skins, VRCAvatarDescriptor own, Func<Vector3, Vector3> on) {
            var tries = new List<(SkinnedMeshRenderer, int)>();
            const int aa = (int)VRC.SDKBase.VRC_AvatarDescriptor.Viseme.aa;
            if (own != null && own.VisemeSkinnedMesh != null && own.VisemeBlendShapes is { } said && said.Length > aa && !string.IsNullOrEmpty(said[aa])) {
                var r = skins.Find(s => s.sharedMesh == own.VisemeSkinnedMesh.sharedMesh);
                if (r != null) tries.Add((r, r.sharedMesh.GetBlendShapeIndex(said[aa])));
            }
            foreach (var word in Open) foreach (var r in skins) for (var i = 0; i < r.sharedMesh.blendShapeCount; i++) if (r.sharedMesh.GetBlendShapeName(i).ToLowerInvariant().Contains(word)) { tries.Add((r, i)); break; }
            foreach (var (r, shape) in tries.Take(4)) {
                if (shape < 0) continue;
                float y = 0f, all = 0f;
                foreach (var (at, w) in Moves(r, shape)) { y += on(at).y * w; all += w; }
                if (all <= 0f || !(y / all > 0.35f) || y / all > 2.4f) continue;
                Mouth = y / all;
                return;
            }
        }

        // Malha --------------------------------------------------------------------------------

        private readonly Dictionary<SkinnedMeshRenderer, (Matrix4x4 to, bool[] ours)> _seen = new Dictionary<SkinnedMeshRenderer, (Matrix4x4, bool[])>();

        /// <summary>Da malha parada para o osso do rosto, e quais ossos dela nascem dele.</summary>
        private bool Way(SkinnedMeshRenderer r, out Matrix4x4 to, out bool[] ours) {
            if (_seen.TryGetValue(r, out var k)) { (to, ours) = k; return ours != null; }
            (to, ours) = (default, null);
            var bones = r.bones;
            var binds = r.sharedMesh.bindposes;
            if (bones.Length == 0 || binds.Length < bones.Length) {
                // Uma malha sem ossos, pendurada na cabeça.
                if (r.transform.IsChildOf(bone)) (to, ours) = (bone.worldToLocalMatrix * r.transform.localToWorldMatrix, new[] { true });
            } else {
                int near = -1, steps = int.MaxValue;
                var mine = new bool[bones.Length];
                for (var i = 0; i < bones.Length; i++) {
                    var n = 0;
                    var t = bones[i];
                    while (t != null && t != bone) { t = t.parent; n++; }
                    if (t == null) continue;
                    // Encolhido é escondido.
                    mine[i] = bones[i].lossyScale.y > bone.lossyScale.y * 0.01f;
                    if (n < steps) (near, steps) = (i, n);
                }
                if (near >= 0) (to, ours) = (bone.worldToLocalMatrix * bones[near].localToWorldMatrix * binds[near], mine);
            }
            _seen[r] = (to, ours);
            return ours != null;
        }

        private IEnumerable<Vector3> Points(SkinnedMeshRenderer r, int step, bool skull = false) {
            if (!Way(r, out var to, out var ours)) yield break;
            if (skull && r.bones.Length > 0) ours = r.bones.Select(b => b == bone).ToArray();
            var points = r.sharedMesh.vertices;
            var weights = r.sharedMesh.boneWeights;
            for (var i = 0; i < points.Length; i += step) if (Held(weights, i, ours)) yield return to.MultiplyPoint3x4(points[i]);
        }

        private static bool Held(BoneWeight[] weights, int i, bool[] ours) => i >= weights.Length || weights[i].boneIndex0 < ours.Length && ours[weights[i].boneIndex0];

        /// <summary>O meio do caminho de cada ponto que esta forma move de verdade.</summary>
        private List<(Vector3 at, float w)> Moves_(SkinnedMeshRenderer r, int shape) {
            var all = new List<(Vector3, float)>();
            var mesh = r.sharedMesh;
            if (!Way(r, out var to, out _) || mesh.GetBlendShapeFrameCount(shape) == 0) return all;
            var by = new Vector3[mesh.vertexCount];
            mesh.GetBlendShapeFrameVertices(shape, mesh.GetBlendShapeFrameCount(shape) - 1, by, null, null);
            var most = by.Max(d => d.sqrMagnitude);
            if (most < 1e-12f) return all;
            var points = mesh.vertices;
            for (var i = 0; i < by.Length; i++) if (by[i].sqrMagnitude > most * 0.09f) all.Add((to.MultiplyPoint3x4(points[i] + by[i] * 0.5f), by[i].magnitude));
            return all;
        }

        private readonly Dictionary<(SkinnedMeshRenderer, int), List<(Vector3 at, float w)>> _moves = new Dictionary<(SkinnedMeshRenderer, int), List<(Vector3, float)>>();
        private List<(Vector3 at, float w)> Moves(SkinnedMeshRenderer r, int shape) => _moves.TryGetValue((r, shape), out var m) ? m : _moves[(r, shape)] = Moves_(r, shape);

        /// <summary>O osso que mais segura os pontos que esta forma move.</summary>
        private static Transform Master(SkinnedMeshRenderer r, int shape) {
            var mesh = r.sharedMesh;
            var bones = r.bones;
            var weights = mesh.boneWeights;
            if (bones.Length == 0 || weights.Length == 0 || mesh.GetBlendShapeFrameCount(shape) == 0) return null;
            var by = new Vector3[mesh.vertexCount];
            mesh.GetBlendShapeFrameVertices(shape, mesh.GetBlendShapeFrameCount(shape) - 1, by, null, null);
            var sum = new float[bones.Length];
            for (var i = 0; i < by.Length && i < weights.Length; i++) if (weights[i].boneIndex0 < sum.Length) sum[weights[i].boneIndex0] += by[i].magnitude * weights[i].weight0;
            var best = Array.IndexOf(sum, sum.Max());
            return sum[best] > 0f ? bones[best] : null;
        }

        // Relevo -------------------------------------------------------------------------------

        /// <summary>O ponto da pele mais à frente em cada quadradinho do rosto.</summary>
        private void Relief(SkinnedMeshRenderer r, Func<Vector3, Vector3> on) {
            if (!Way(r, out var to, out var ours)) return;
            var mesh = r.sharedMesh;
            var weights = mesh.boneWeights;
            var points = mesh.vertices.Select(p => on(to.MultiplyPoint3x4(p))).ToArray();
            var skin = new float[Cells, Cells];
            for (var x = 0; x < Cells; x++) for (var y = 0; y < Cells; y++) skin[x, y] = float.NaN;
            var found = 0;
            for (var s = 0; s < mesh.subMeshCount; s++) {
                if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                var tris = mesh.GetTriangles(s);
                for (var i = 0; i + 2 < tris.Length; i += 3) {
                    if (!Held(weights, tris[i], ours) || !Held(weights, tris[i + 1], ours) || !Held(weights, tris[i + 2], ours)) continue;
                    Vector3 a = points[tris[i]], b = points[tris[i + 1]], c = points[tris[i + 2]];
                    if (Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < Core) continue;
                    Vector2 p = Cell(a), q = Cell(b), o = Cell(c);
                    var area = (q.x - p.x) * (o.y - p.y) - (o.x - p.x) * (q.y - p.y);
                    if (Mathf.Abs(area) < 1e-6f) continue;
                    int x0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(p.x, Mathf.Min(q.x, o.x)))), x1 = Mathf.Min(Cells - 1, Mathf.FloorToInt(Mathf.Max(p.x, Mathf.Max(q.x, o.x))));
                    int y0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(p.y, Mathf.Min(q.y, o.y)))), y1 = Mathf.Min(Cells - 1, Mathf.FloorToInt(Mathf.Max(p.y, Mathf.Max(q.y, o.y))));
                    for (var x = x0; x <= x1; x++) for (var y = y0; y <= y1; y++) {
                        var v = ((x - p.x) * (o.y - p.y) - (o.x - p.x) * (y - p.y)) / area;
                        var w = ((q.x - p.x) * (y - p.y) - (x - p.x) * (q.y - p.y)) / area;
                        if (v < -0.001f || w < -0.001f || v + w > 1.001f) continue;
                        var z = a.z + (b.z - a.z) * v + (c.z - a.z) * w;
                        if (z < Core || z > 4f || !float.IsNaN(skin[x, y]) && skin[x, y] >= z) continue;
                        if (float.IsNaN(skin[x, y])) found++;
                        skin[x, y] = z;
                    }
                }
            }
            if (found < 40) return;
            // Onde não há pele, a da vizinhança; e tudo alisado, para um cílio ou uma mecha não virar degrau.
            for (var n = 0; n < Cells && found < Cells * Cells; n++) skin = Pass(skin, true, ref found);
            for (var n = 0; n < 2; n++) skin = Pass(skin, false, ref found);
            _skin = skin;
        }

        private static float[,] Pass(float[,] from, bool holes, ref int found) {
            var to = (float[,])from.Clone();
            for (var x = 0; x < Cells; x++) for (var y = 0; y < Cells; y++) {
                if (holes && !float.IsNaN(from[x, y])) continue;
                float sum = 0f, all = 0f;
                for (var i = Mathf.Max(0, x - 1); i <= Mathf.Min(Cells - 1, x + 1); i++) for (var j = Mathf.Max(0, y - 1); j <= Mathf.Min(Cells - 1, y + 1); j++) if (!float.IsNaN(from[i, j])) { sum += from[i, j]; all++; }
                if (all == 0f) continue;
                if (holes) found++;
                to[x, y] = sum / all;
            }
            return to;
        }

        private static Vector2 Cell(Vector2 at) => new Vector2((at.x + Side) / (Side * 2f) * (Cells - 1), (at.y + Over) / (Over + Under) * (Cells - 1));

        /// <summary>Quanto a pele está à frente dos olhos neste ponto do rosto.</summary>
        public float Skin(float u, float v) {
            if (_skin == null) return -0.28f * u * u - 0.06f * v * v;
            var c = Cell(new Vector2(u, v));
            float x = Mathf.Clamp(c.x, 0f, Cells - 1.001f), y = Mathf.Clamp(c.y, 0f, Cells - 1.001f);
            int i = (int)x, j = (int)y;
            return Mathf.Lerp(Mathf.Lerp(_skin[i, j], _skin[i + 1, j], x - i), Mathf.Lerp(_skin[i, j + 1], _skin[i + 1, j + 1], x - i), y - j);
        }

        private const float Reach = 0.22f, Steep = 0.9f;
        /// <summary>A inclinação da pele, para o lado e para baixo.</summary>
        public Vector2 Slope(float u, float v) => new Vector2(Mathf.Clamp((Skin(u + Reach, v) - Skin(u - Reach, v)) / (Reach * 2f), -Steep, Steep), Mathf.Clamp((Skin(u, v + Reach) - Skin(u, v - Reach)) / (Reach * 2f), -Steep, Steep));

        /// <summary>Onde este rosto aparece agora nesta câmera. Null: fora dela.</summary>
        public FaceSpot See(Camera camera) {
            if (bone == null) return null;
            var m = bone.localToWorldMatrix;
            return FaceSpot.Of(this, m.MultiplyPoint3x4(_eyes), m.MultiplyVector(_right * _unit), m.MultiplyVector(_down * _unit), m.MultiplyVector(_ahead * _unit), camera);
        }
    }

    /// <summary>Um rosto como uma foto o vê, em pontos da moldura de 1600 por 1200. É uma cópia: não muda quando a pose muda.</summary>
    internal sealed class FaceSpot {
        private FaceMap _map;
        private Vector3 _eyes, _right, _down, _ahead, _from;
        private Matrix4x4 _lens;
        private float _zoom, _unit;

        /// <summary>O meio dos olhos e quantos pontos há entre eles.</summary>
        public Vector2 At { get; private set; }
        public float Size { get; private set; }
        public float Crown => _map?.Crown ?? 2.2f;
        public float Mouth => _map?.Mouth ?? 1.05f;
        public bool Parts => _map?.Parts ?? true;

        public static FaceSpot Of(FaceMap map, Vector3 eyes, Vector3 right, Vector3 down, Vector3 ahead, Camera camera) {
            var s = new FaceSpot {
                _map = map, _eyes = eyes, _right = right, _down = down, _ahead = ahead, _from = camera.transform.position, _unit = right.magnitude,
                _lens = camera.projectionMatrix * camera.worldToCameraMatrix, _zoom = camera.projectionMatrix.m11 * ThumbArt.High * 0.5f
            };
            if (!s.Look(eyes, out var at, out var size) || size < 1f) return null;
            (s.At, s.Size) = (at, size);
            return s;
        }

        /// <summary>De frente, no meio da folha: as miniaturas e o que é guardado usam este.</summary>
        public static readonly FaceSpot Front = new FaceSpot { At = new Vector2(800f, 540f), Size = 230f };

        private bool Look(Vector3 world, out Vector2 at, out float size) {
            var c = _lens * new Vector4(world.x, world.y, world.z, 1f);
            (at, size) = (default, 0f);
            if (c.w < 0.005f) return false;
            at = new Vector2((c.x / c.w * 0.5f + 0.5f) * ThumbArt.Wide, (0.5f - c.y / c.w * 0.5f) * ThumbArt.High);
            size = _zoom * _unit / c.w;
            return true;
        }

        private Vector3 World(float u, float v, float z) => _eyes + _right * u + _down * v + _ahead * z;

        /// <summary>Como uma peça presa aparece aqui.</summary>
        /// <returns>Falso: atrás da câmera.</returns>
        public bool Show(in ThumbStick s, out FaceSeat seat) {
            seat = new FaceSeat { wide = 1f, tall = 1f };
            if (_map == null) {
                (seat.at, seat.size) = (At + new Vector2(s.u, s.v) * Size, Size);
                return true;
            }
            const float step = 0.12f;
            if (s.way == ThumbWay.Beside) {
                if (!Look(World(0f, 0f, _map.Core * s.deep), out var mid, out seat.size) || !Look(World(0f, 0.5f, _map.Core * s.deep), out var low, out _) || !Look(World(0f, -0.5f, _map.Core * s.deep), out var high, out _)) return false;
                var d = low - high;
                // De cabeça para baixo ou olhando para cima, o lado de baixo quase some: aí a peça fica reta.
                var turn = d.magnitude < seat.size * 0.25f ? 0f : Mathf.Atan2(-d.x, d.y);
                seat.turn = turn * Mathf.Rad2Deg;
                seat.at = mid + (Vector2)(Quaternion.Euler(0f, 0f, seat.turn) * (new Vector2(s.u, s.v) * seat.size));
                return true;
            }
            var skin = s.way == ThumbWay.Skin;
            var slope = skin ? _map.Slope(s.u, s.v) : Vector2.zero;
            var p = World(s.u, s.v, skin ? _map.Skin(s.u, s.v) : _map.Core * s.deep);
            Vector3 right = _right + _ahead * slope.x, down = _down + _ahead * slope.y;
            if (!Look(p, out seat.at, out seat.size) || !Look(p + right * step, out var r1, out _) || !Look(p - right * step, out var r0, out _) || !Look(p + down * step, out var d1, out _) || !Look(p - down * step, out var d0, out _)) return false;
            Vector2 x = (r1 - r0) / (step * 2f) / seat.size, y = (d1 - d0) / (step * 2f) / seat.size;
            (seat.x, seat.y) = (x * seat.size, y * seat.size);
            // O giro da própria peça já entra na conta: ela achata no eixo dela.
            float a = s.turn * Mathf.Deg2Rad, c = Mathf.Cos(a), n = Mathf.Sin(a);
            var normal = Vector3.Cross(right, down).normalized;
            if (Vector3.Dot(normal, _ahead) < 0f) normal = -normal;
            var facing = Vector3.Dot(normal, (_from - p).normalized);
            // Uma orelha ou um chapéu também se vê por trás.
            if (!skin && facing < 0f) x = -x;
            Vector2 i = x * c + y * n, j = y * c - x * n;
            var by = Mathf.Atan2(i.y - j.x, i.x + j.y);
            Vector2 e = new Vector2(Mathf.Cos(by), Mathf.Sin(by)), f = new Vector2(-e.y, e.x);
            seat.turn = by * Mathf.Rad2Deg - s.turn;
            var least = skin ? 0.12f : 0.35f;
            (seat.wide, seat.tall) = (Mathf.Clamp(Vector2.Dot(i, e), least, 1.6f), Mathf.Clamp(Vector2.Dot(j, f), least, 1.6f));
            seat.away = skin ? 1f - Mathf.SmoothStep(0f, 1f, (facing - 0.06f) / 0.24f) : 0f;
            return true;
        }

        /// <summary>O caminho de volta: que lugar do rosto fica neste ponto da foto.</summary>
        /// <returns>A quantos pontos dele se chegou.</returns>
        public float Reach(ref ThumbStick s, Vector2 to) {
            if (_map == null) { (s.u, s.v) = ((to.x - At.x) / Size, (to.y - At.y) / Size); return 0f; }
            if (s.way == ThumbWay.Beside) {
                if (!Show(s, out var b)) return float.MaxValue;
                var by = (Vector2)(Quaternion.Euler(0f, 0f, -b.turn) * (to - b.at)) / b.size;
                (s.u, s.v) = (s.u + by.x, s.v + by.y);
                return 0f;
            }
            var (best, left) = (s, float.MaxValue);
            for (var n = 0; n < 24; n++) {
                if (!Show(s, out var seat)) break;
                var miss = to - seat.at;
                if (seat.away < 0.5f && miss.magnitude < left) (best, left) = (s, miss.magnitude);
                if (miss.magnitude < 0.05f) break;
                var det = seat.x.x * seat.y.y - seat.y.x * seat.x.y;
                if (Mathf.Abs(det) < seat.size * seat.size * 0.01f) det = Mathf.Sign(det) * seat.size * seat.size * 0.01f;
                var by = Vector2.ClampMagnitude(new Vector2(miss.x * seat.y.y - miss.y * seat.y.x, miss.y * seat.x.x - miss.x * seat.x.y) / det, 0.4f) * (n > 10 ? 0.5f : 1f);
                (s.u, s.v) = (Mathf.Clamp(s.u + by.x, -3.5f, 3.5f), Mathf.Clamp(s.v + by.y, -6f, 6f));
            }
            s = best;
            return left;
        }

        /// <summary>Ainda é rosto: daqui para fora a peça só acompanha a cabeça.</summary>
        public bool Face(in ThumbStick s) => Mathf.Abs(s.u) < 1.7f && s.v > -Mathf.Min(1.6f, Crown) && s.v < Mouth + 0.9f;
    }

    /// <summary>Onde uma peça presa cai na foto. x e y são quantos pontos ela anda por medida de rosto.</summary>
    internal struct FaceSeat {
        public Vector2 at, x, y;
        public float size, turn, wide, tall, away;
    }

    /// <summary>Colada na pele, em pé na cabeça como uma orelha, ou ao lado dela, sempre de frente.</summary>
    public enum ThumbWay { Skin, Head, Beside }

    /// <summary>O lugar de uma peça num rosto, em distâncias entre os olhos, a partir do meio deles.</summary>
    [Serializable]
    public struct ThumbStick {
        /// <summary>Como está, e como quer ficar: arrastada para fora do rosto, uma peça de pele passa a acompanhar ao lado.</summary>
        public ThumbWay way, born;
        public float u, v, deep, size, turn, wide, tall;
    }
}
