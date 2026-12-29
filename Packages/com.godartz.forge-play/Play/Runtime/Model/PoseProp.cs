using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>O guarda-chuva, a flor ou a cadeira de uma pose. Segue a mão, ou o corpo, só quando ele se mexe.</summary>
    internal sealed class PoseProp : IDisposable {
        public const float Canopy = 0.47f;
        private static readonly HumanBodyBones[] Knuckles = { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate };
        public static readonly (Color ground, Color rim)[] Paints = {
            (Hex(0xC4262E), Hex(0x1A1A1E)), (Hex(0x17171C), Hex(0xB0B4BC)), (Hex(0xF4F1EE), Hex(0xC4262E)), (Hex(0xF07FB0), Hex(0xF7F0F2)), (Hex(0x6A46C8), Hex(0xE2D8FF)), (Hex(0x2273C9), Hex(0xE8F2FF)), (Hex(0xE8B23A), Hex(0x3A2A18))
        };

        private readonly GameObject _go;
        internal GameObject Thing => _go;
        private readonly Mesh _mesh = new Mesh { name = "Forge objeto", hideFlags = HideFlags.DontSave };
        private readonly Material _paint;
        private readonly Transform[] _bones = new Transform[4];
        private Vector3 _from;
        private Quaternion _facing;
        private float _eye, _tall;
        private string _shape = "";
        private int _side = -1;

        public PoseItem Kind { get; private set; }

        private static Color Hex(int v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);

        public PoseProp(Transform parent) {
            _go = new GameObject("Objeto da pose") { hideFlags = HideFlags.DontSave };
            _go.transform.SetParent(parent, false);
            _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _paint = new Material(Shader.Find("Hidden/GodArtz/Forge/Seal")) { hideFlags = HideFlags.DontSave };
            _go.AddComponent<MeshRenderer>().sharedMaterial = _paint;
        }

        /// <param name="tall">Da mão ao alto do guarda-chuva, ou a altura do assento.</param>
        public void Dress(PoseItem kind, float eye, float tall, int color, Vector2 seat) {
            var shape = $"{kind}/{eye:F4}/{tall:F4}/{seat.x:F3}";
            (Kind, _eye, _tall) = (kind, eye, tall);
            if (shape != _shape) {
                _shape = shape;
                if (kind == PoseItem.Umbrella) Umbrella(_mesh, eye, tall); else if (kind == PoseItem.Rose) Rose(_mesh, eye); else Chair(_mesh, eye, tall, seat);
            }
            var (ground, rim) = kind == PoseItem.Rose ? (color == 2 ? Hex(0xF6EFEA) : color == 3 ? Hex(0xF07FB0) : color == 6 ? Hex(0xF0B838) : Hex(0xC8101E), Hex(0x2F7A3A)) : kind == PoseItem.Chair ? (Hex(0x2B2D31), Hex(0x73777E)) : Paints[color % Paints.Length];
            _paint.SetColor("_Color", ground);
            _paint.SetColor("_Rim", rim);
            _paint.SetFloat("_Lit", 0f);
            _paint.SetFloat("_Smooth", kind == PoseItem.Umbrella ? 0.38f : kind == PoseItem.Rose ? 0.25f : 0.55f);
            _side = -1;
        }

        public void Follow(CastMember c, bool moved) => Follow(c.Body, c.move.recipe, c.flip, c.copy.Session.Rig.animator, moved);

        internal void Follow(Transform body, PoseRecipe recipe, bool flip, Animator animator, bool moved) {
            if (!moved && _side >= 0 && body.position == _from && body.rotation == _facing) return;
            (_from, _facing) = (body.position, body.rotation);
            var scale = body.lossyScale.y;
            _go.transform.localScale = Vector3.one * (scale / Mathf.Max(0.0001f, _go.transform.parent != null ? _go.transform.parent.lossyScale.y : 1f));
            if (Kind == PoseItem.Chair) {
                _side = 0;
                _go.transform.SetPositionAndRotation(body.position, body.rotation);
                return;
            }
            var side = recipe.itemLeft != flip ? 0 : 1;
            if (side != _side) {
                _side = side;
                for (var i = 0; i < 4; i++) _bones[i] = animator.GetBoneTransform(Knuckles[i] + side * (HumanBodyBones.RightIndexProximal - HumanBodyBones.LeftIndexProximal));
            }
            var tilt = recipe.tilt;
            if (flip) tilt = new Vector3(tilt.x, -tilt.y, -tilt.z);
            var turn = body.rotation * Quaternion.Euler(tilt);
            var hand = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var at = hand.position;
            if (Array.TrueForAll(_bones, b => b != null)) {
                at = Vector3.zero;
                foreach (var b in _bones) at += b.position * 0.25f;
                // O cabo cruza o punho: fica entre o que a mão pede e o que a pose quer.
                var axis = (_bones[0].position - _bones[2].position).normalized;
                if (Vector3.Dot(axis, turn * Vector3.up) > 0.3f) turn = Quaternion.FromToRotation(turn * Vector3.up, Vector3.Slerp(turn * Vector3.up, axis, Kind == PoseItem.Rose ? 0.5f : 0.25f)) * turn;
                at += (hand.position - at) * 0.08f;
            }
            _go.transform.SetPositionAndRotation(at, turn);
        }

        /// <summary>Do alto do objeto à mão, na medida deste corpo.</summary>
        internal static float TallOf(PoseSculptor s, PoseRecipe r, PoseTwist twist) {
            if (r.item == PoseItem.Rose) return s.Eye * 0.2f;
            if (r.item != PoseItem.Umbrella) return s.SeatHigh;
            // Com a variação dela: a mão muda de altura e o tecido não pode cortar as orelhas.
            s.Twist = twist;
            try {
                s.Reset();
                r.shape(s, 0f);
            } finally { s.Twist = null; }
            return s.At(HumanBodyBones.Head).y + s.Ears + s.Eye * 0.06f - s.At(r.itemLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).y;
        }

        /// <summary>O alto do guarda-chuva e o raio dele, no mundo.</summary>
        public Vector4 Shade { get { var p = _go.transform.TransformPoint(new Vector3(0f, _tall, 0f)); return new Vector4(p.x, p.y, p.z, Canopy * _eye * _go.transform.lossyScale.y); } }

        /// <summary>O que a foto precisa mostrar dele.</summary>
        public void Corners(List<Vector3> to) {
            if (Kind == PoseItem.Umbrella) {
                to.Add(_go.transform.TransformPoint(new Vector3(0f, _tall, 0f)));
                foreach (var x in new[] { -0.8f, 0.8f }) to.Add(_go.transform.TransformPoint(new Vector3(x * Canopy * _eye, _tall - 0.13f * _eye, 0f)));
            } else if (Kind == PoseItem.Rose) to.Add(_go.transform.TransformPoint(new Vector3(0f, _tall, 0f)));
        }

        public void Dispose() {
            Gone.Drop(_go);
            Gone.Drop(_mesh);
            Gone.Drop(_paint);
        }

        // Formas ------------------------------------------------------------------------------

        private sealed class Clay {
            public readonly List<Vector3> at = new List<Vector3>(), normals = new List<Vector3>();
            public readonly List<Color> colors = new List<Color>();
            public readonly List<int> faces = new List<int>();

            public int Point(Vector3 p, Vector3 n, bool rim) {
                at.Add(p);
                normals.Add(n);
                colors.Add(rim ? new Color(0f, 1f, 0f) : Color.clear);
                return at.Count - 1;
            }

            /// <summary>Um triângulo que se vê dos dois lados.</summary>
            public void Both(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, bool rim, bool under) {
                var flat = Vector3.Cross(b - a, c - a);
                var turned = Vector3.Dot(flat, na + nb + nc) < 0f;
                foreach (var s in new[] { 1f, -1f }) {
                    int i = Point(a, na * s, rim || s < 0f && under), j = Point(b, nb * s, rim || s < 0f && under), k = Point(c, nc * s, rim || s < 0f && under);
                    faces.AddRange(turned == s > 0f ? new[] { i, k, j } : new[] { i, j, k });
                }
            }

            public void Tube(IReadOnlyList<Vector3> way, Func<int, float> thick, bool rim, int sides = 8) {
                var first = at.Count;
                for (var i = 0; i < way.Count; i++) {
                    var along = (way[Mathf.Min(i + 1, way.Count - 1)] - way[Mathf.Max(i - 1, 0)]).normalized;
                    var x = Vector3.Cross(along, Mathf.Abs(along.z) > 0.9f ? Vector3.right : Vector3.forward).normalized;
                    var y = Vector3.Cross(along, x);
                    for (var k = 0; k <= sides; k++) {
                        var a = k * Mathf.PI * 2f / sides;
                        var n = x * Mathf.Cos(a) + y * Mathf.Sin(a);
                        Point(way[i] + n * thick(i), n, rim);
                        if (i == 0 || k == 0) continue;
                        int c = first + i * (sides + 1) + k, p = c - sides - 1;
                        faces.AddRange(new[] { p - 1, c, c - 1, p - 1, p, c });
                    }
                }
            }

            public void Box(Vector3 c, Vector3 half, bool rim) {
                for (var axis = 0; axis < 3; axis++) foreach (var s in new[] { -1f, 1f }) {
                    Vector3 n = default, u = default, v = default;
                    n[axis] = s; u[(axis + 1) % 3] = 1f; v[(axis + 2) % 3] = 1f;
                    var i = at.Count;
                    for (var k = 0; k < 4; k++) Point(c + Vector3.Scale(n + u * (k < 2 ? -1f : 1f) + v * (k % 2 == 0 ? -1f : 1f), half), n, rim);
                    faces.AddRange(s > 0f ? new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 } : new[] { i, i + 1, i + 2, i + 1, i + 3, i + 2 });
                }
            }

            public void To(Mesh m) {
                m.Clear();
                m.SetVertices(at);
                m.SetNormals(normals);
                m.SetColors(colors);
                m.SetUVs(0, new Vector2[at.Count]);
                m.SetTriangles(faces, 0);
                m.RecalculateBounds();
            }
        }

        private static void Umbrella(Mesh mesh, float eye, float tall) {
            var c = new Clay();
            const int panels = 8, steps = 5, rings = 5;
            float r = Canopy * eye, deep = 0.17f * eye;
            // Oito gomos: a barra sobe entre duas varetas, como tecido esticado.
            Vector3 P(int ring, int k) {
                float part = ring / (float)rings, a = k * Mathf.PI * 2f / (panels * steps), into = Mathf.Abs(Mathf.Sin(a * panels * 0.5f));
                var away = r * Mathf.Sin(part * 1.25f) / Mathf.Sin(1.25f) * (1f - 0.075f * into * part);
                var y = tall - deep * (1f - Mathf.Cos(part * 1.25f)) / (1f - Mathf.Cos(1.25f)) + deep * 0.1f * into * part * part;
                return new Vector3(Mathf.Sin(a) * away, y, Mathf.Cos(a) * away);
            }
            Vector3 N(int ring, int k) => Vector3.Cross(P(ring, k + 1) - P(ring, k - 1), (ring == 0 ? new Vector3(P(1, k).x, 0f, P(1, k).z) : P(Mathf.Min(rings, ring + 1), k) - P(ring - 1, k))).normalized;
            Vector3 Up(int ring, int k) { if (ring == 0) return Vector3.up; var n = N(ring, k); return n.y < 0f ? -n : n; }
            for (var ring = 0; ring < rings; ring++) for (var k = 0; k < panels * steps; k++) {
                var hem = false;
                Vector3 a = P(ring, k), b = P(ring, k + 1), d = P(ring + 1, k), e = P(ring + 1, k + 1);
                if (ring > 0) c.Both(a, b, e, Up(ring, k), Up(ring, k + 1), Up(ring + 1, k + 1), hem, false);
                c.Both(a, e, d, Up(ring, k), Up(ring + 1, k + 1), Up(ring + 1, k), hem, false);
            }
            for (var i = 0; i < panels; i++) {
                var way = new List<Vector3>();
                for (var ring = 0; ring <= rings; ring++) way.Add(P(ring, i * steps) - Vector3.up * eye * 0.004f);
                c.Tube(way, _ => eye * 0.0022f, true, 5);
                c.Tube(new[] { P(rings, i * steps), P(rings, i * steps) + new Vector3(P(rings, i * steps).x, -deep * 0.5f, P(rings, i * steps).z).normalized * eye * 0.014f }, _ => eye * 0.004f, true, 6);
                c.Tube(new[] { new Vector3(0f, tall - deep * 0.95f, 0f), P(3, i * steps) - Vector3.up * eye * 0.004f }, _ => eye * 0.0016f, true, 4);
            }
            c.Tube(new[] { new Vector3(0f, -0.13f * eye, 0f), new Vector3(0f, tall + 0.045f * eye, 0f) }, i => eye * (i == 0 ? 0.0055f : 0.0042f), true);
            // O cabo em gancho.
            var hook = new List<Vector3>();
            for (var i = 0; i <= 12; i++) { var a = Mathf.PI * i / 12f; hook.Add(new Vector3(eye * 0.028f * (1f - Mathf.Cos(a)), -0.13f * eye - eye * 0.028f * Mathf.Sin(a), 0f)); }
            hook.Insert(0, new Vector3(0f, -0.05f * eye, 0f));
            hook.Add(hook[hook.Count - 1] + Vector3.up * eye * 0.02f);
            c.Tube(hook, _ => eye * 0.0088f, false, 10);
            c.To(mesh);
        }

        private static void Rose(Mesh mesh, float eye) {
            var c = new Clay();
            var top = 0.15f * eye;
            var stem = new List<Vector3>();
            for (var i = 0; i <= 8; i++) { var k = i / 8f; stem.Add(new Vector3(Mathf.Sin(k * 2.6f) * eye * 0.008f, Mathf.Lerp(-0.075f * eye, top, k), 0f)); }
            c.Tube(stem, _ => eye * 0.0032f, true, 6);
            // Pétalas em espiral: as de dentro em pé, as de fora abertas.
            for (var i = 0; i < 15; i++) {
                float k = i / 14f, around = i * 137.5f * Mathf.Deg2Rad, open = Mathf.Lerp(0.05f, 1.05f, k), size = eye * Mathf.Lerp(0.026f, 0.046f, k);
                Vector3 outward = new Vector3(Mathf.Sin(around), 0f, Mathf.Cos(around)), across = new Vector3(outward.z, 0f, -outward.x);
                Vector3 Petal(float u, float v) {
                    // Curva para fora na ponta e em concha de lado a lado.
                    var lean = open * (0.35f + 0.8f * v);
                    var wide = size * 0.78f * Mathf.Sin(Mathf.Clamp01(0.22f + 0.7f * v) * Mathf.PI) * u;
                    return stem[8] + across * wide + outward * (size * (0.1f + k * 0.18f) + size * v * Mathf.Sin(lean) - Mathf.Abs(u) * size * 0.24f) + Vector3.up * (size * v * Mathf.Cos(lean) - size * 0.12f * k);
                }
                const int n = 4;
                Vector3 Nor(float u, float v) { var q = (Vector3.Cross(Petal(u + 0.05f, v) - Petal(u - 0.05f, v), Petal(u, v + 0.05f) - Petal(u, v - 0.05f)) * 1e6f).normalized; return Vector3.Dot(q, outward) < 0f ? -q : q; }
                for (var x = 0; x < n; x++) for (var y = 0; y < n; y++) {
                    float u = x * 2f / n - 1f, w = u + 2f / n, v = y / (float)n, z = v + 1f / n;
                    c.Both(Petal(u, v), Petal(w, v), Petal(w, z), Nor(u, v), Nor(w, v), Nor(w, z), false, false);
                    c.Both(Petal(u, v), Petal(w, z), Petal(u, z), Nor(u, v), Nor(w, z), Nor(u, z), false, false);
                }
            }
            foreach (var (high, turn) in new[] { (0.055f, 40f), (0.085f, 215f), (0.146f, 0f), (0.146f, 120f), (0.146f, 240f) }) {
                var small = high > 0.1f;
                var q = Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(small ? 70f : 50f, 0f, 0f);
                float tall = eye * (small ? 0.024f : 0.046f), wide = eye * (small ? 0.005f : 0.013f);
                var foot = new Vector3(0f, high * eye, 0f);
                Vector3 a = foot, b = foot + q * new Vector3(-wide, tall * 0.45f, 0f), d = foot + q * new Vector3(wide, tall * 0.45f, 0f), e = foot + q * new Vector3(0f, tall, 0f), up = q * Vector3.back;
                c.Both(a, b, d, up, up, up, true, false);
                c.Both(b, e, d, up, up, up, true, false);
            }
            c.To(mesh);
        }

        /// <param name="seat">Meia largura e fundo do assento.</param>
        private static void Chair(Mesh mesh, float eye, float high, Vector2 seat) {
            var c = new Clay();
            float w = seat.x, d = seat.y, z = -d * 0.35f, t = eye * 0.011f;
            c.Box(new Vector3(0f, high - t, z), new Vector3(w, t, d * 0.5f), false);
            foreach (var x in new[] { -1f, 1f }) {
                c.Box(new Vector3(x * (w - t), (high - t * 2f) * 0.5f, z + d * 0.5f - t), new Vector3(t * 0.7f, (high - t * 2f) * 0.5f, t * 0.7f), true);
                c.Box(new Vector3(x * (w - t), high * 0.95f, z - d * 0.5f - t), new Vector3(t * 0.7f, high * 0.95f, t * 0.7f), true);
            }
            c.Box(new Vector3(0f, high * 1.68f, z - d * 0.5f - t), new Vector3(w, high * 0.2f, t * 0.8f), false);
            c.To(mesh);
        }
    }
}
