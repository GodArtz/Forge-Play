using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Desenha os ossos numa câmera só: a pele de cada osso acesa, linhas, pontos e aros. Também diz qual osso está debaixo do cursor,
    /// pela própria malha, então cabelo e roupa contam. Não mexe em material nem em malha do avatar.
    /// </summary>
    internal sealed class PoseArt : IDisposable {
        private const CameraEvent When = CameraEvent.BeforeImageEffects;
        private const int Small = 3;
        private static readonly int Skin = Shader.PropertyToID("_ForgeSkin"), Whole = Shader.PropertyToID("_ForgeWhole"), OnId = Shader.PropertyToID("_ForgeOn"),
            HotId = Shader.PropertyToID("_ForgeHot"), Point = Shader.PropertyToID("_ForgePoint");

        private struct Part { public Renderer renderer; public int slots, whole; public ComputeBuffer skin; }

        private readonly CommandBuffer _commands = new CommandBuffer { name = "Forge ossos" };
        private readonly Material _material = new Material(Shader.Find("Hidden/GodArtz/Forge/Pose")) { hideFlags = HideFlags.HideAndDontSave };
        private readonly Mesh _mesh = new Mesh { name = "Forge ossos", hideFlags = HideFlags.HideAndDontSave };
        private readonly RenderTexture _small = new RenderTexture(Small, Small, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
        private readonly ComputeBuffer _none = new ComputeBuffer(1, 8);
        private readonly List<Part> _parts = new List<Part>();
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _faces = new List<int>();
        private readonly float[] _on = new float[56], _hot = new float[56];
        private Camera _camera;
        private Animator _of;
        private bool _asking;

        /// <summary>Quanto cada osso está aceso, de 0 a 1.</summary>
        public float[] On => _on;
        public float[] Hot => _hot;
        /// <summary>Osso debaixo do cursor na última leitura, ou LastBone.</summary>
        public HumanBodyBones Under { get; private set; } = HumanBodyBones.LastBone;

        // Malhas -----------------------------------------------------------------------

        private void Read(Animator animator) {
            _of = animator;
            foreach (var p in _parts) p.skin?.Release();
            _parts.Clear();
            var known = new Dictionary<Transform, int>();
            foreach (var (bone, _) in PoseEditor.Names) {
                var t = animator.GetBoneTransform(bone);
                if (t != null) known[t] = (int)bone;
            }
            int Of(Transform t) {
                for (; t != null; t = t.parent) if (known.TryGetValue(t, out var b)) return b;
                return -1;
            }
            foreach (var r in animator.GetComponentsInChildren<Renderer>(true)) {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!(r is SkinnedMeshRenderer s)) {
                    var bone = Of(r.transform);
                    if (bone >= 0) _parts.Add(new Part { renderer = r, whole = bone, slots = r.sharedMaterials.Length });
                    continue;
                }
                var mesh = s.sharedMesh;
                if (mesh == null || mesh.vertexCount == 0) continue;
                var bones = s.bones;
                if (bones.Length == 0) {
                    var bone = Of(s.rootBone != null ? s.rootBone : s.transform);
                    if (bone >= 0) _parts.Add(new Part { renderer = r, whole = bone, slots = mesh.subMeshCount });
                    continue;
                }
                if (!mesh.isReadable) continue;
                var ids = Array.ConvertAll(bones, Of);
                var data = new uint[mesh.vertexCount * 2];
                using (var counts = mesh.GetBonesPerVertex())
                using (var weights = mesh.GetAllBoneWeights()) {
                    if (counts.Length == 0) continue;
                    var at = 0;
                    var sum = new float[56];
                    for (var v = 0; v < counts.Length; v++) {
                        var used = 0u;
                        int n = counts[v], from = at;
                        // Vários ossos do cabelo são todos da cabeça: os pesos se somam.
                        for (var k = 0; k < n; k++) {
                            var w = weights[from + k];
                            var id = w.boneIndex < ids.Length ? ids[w.boneIndex] : -1;
                            if (id >= 0) sum[id] += w.weight;
                        }
                        uint names = 0, parts = 0;
                        for (var k = 0; k < 4; k++) {
                            var best = -1;
                            for (var q = 0; q < n; q++) {
                                var bi = weights[from + q].boneIndex;
                                var id = bi < ids.Length ? ids[bi] : -1;
                                if (id >= 0 && sum[id] > 0.002f && (best < 0 || sum[id] > sum[best])) best = id;
                            }
                            // Sem osso nenhum aponta para a vaga 55, que nunca acende.
                            names |= (uint)(best < 0 ? 55 : best) << (k * 8);
                            if (best < 0) continue;
                            parts |= (uint)Mathf.RoundToInt(Mathf.Clamp01(sum[best]) * 255f) << (k * 8);
                            sum[best] = 0f;
                            used++;
                        }
                        for (var q = 0; q < n; q++) {
                            var bi = weights[from + q].boneIndex;
                            if (bi < ids.Length && ids[bi] >= 0) sum[ids[bi]] = 0f;
                        }
                        at += n;
                        data[v * 2] = names;
                        data[v * 2 + 1] = parts;
                    }
                }
                var buffer = new ComputeBuffer(mesh.vertexCount, 8);
                buffer.SetData(data);
                _parts.Add(new Part { renderer = r, whole = -1, slots = mesh.subMeshCount, skin = buffer });
            }
        }

        // Traços -------------------------------------------------------------------------

        public void Clear() {
            _points.Clear();
            _colors.Clear();
            _uvs.Clear();
            _faces.Clear();
        }

        /// <summary>Linha virada para a câmera. A largura é a do brilho inteiro; o miolo tem 40% dela.</summary>
        public void Line(Vector3 a, Vector3 b, float width, Color ca, Color cb) {
            var eye = _camera.transform.position;
            var way = b - a;
            Vector3 sa = Vector3.Cross(way, a - eye).normalized * width * 0.5f, sb = Vector3.Cross(way, b - eye).normalized * width * 0.5f;
            Quad(a - sa, a + sa, b + sb, b - sb, ca, ca, cb, cb);
        }

        public void Dot(Vector3 at, float size, Color c) {
            var t = _camera.transform;
            const int sides = 14;
            var n = _points.Count;
            _points.Add(at); _colors.Add(c); _uvs.Add(Vector2.zero);
            for (var i = 0; i < sides; i++) {
                var a = i * Mathf.PI * 2f / sides;
                _points.Add(at + (t.right * Mathf.Cos(a) + t.up * Mathf.Sin(a)) * size * 0.5f);
                _colors.Add(c);
                _uvs.Add(new Vector2(1f, 0f));
                _faces.Add(n); _faces.Add(n + 1 + i); _faces.Add(n + 1 + (i + 1) % sides);
            }
        }

        /// <summary>Fatia cheia entre dois ângulos, para mostrar quanto já girou.</summary>
        public void Slice(Vector3 at, Vector3 from, Vector3 axis, float degrees, Color c) {
            var steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(degrees) / 5f), 1, 144);
            for (var i = 0; i < steps; i++) {
                var n = _points.Count;
                _points.Add(at);
                _points.Add(at + Quaternion.AngleAxis(degrees * i / steps, axis) * from);
                _points.Add(at + Quaternion.AngleAxis(degrees * (i + 1) / steps, axis) * from);
                for (var k = 0; k < 3; k++) { _colors.Add(c); _uvs.Add(Vector2.up); _faces.Add(n + k); }
            }
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ca, Color cb, Color cc, Color cd) {
            var n = _points.Count;
            _points.Add(a); _points.Add(b); _points.Add(c); _points.Add(d);
            _colors.Add(ca); _colors.Add(cb); _colors.Add(cc); _colors.Add(cd);
            _uvs.Add(new Vector2(-1f, 0f)); _uvs.Add(new Vector2(1f, 0f)); _uvs.Add(new Vector2(1f, 0f)); _uvs.Add(new Vector2(-1f, 0f));
            _faces.Add(n); _faces.Add(n + 1); _faces.Add(n + 2);
            _faces.Add(n); _faces.Add(n + 2); _faces.Add(n + 3);
        }

        // Quadro ---------------------------------------------------------------------------

        /// <summary>Escolhe a câmera; com null nada mais é desenhado.</summary>
        public void Aim(Camera camera) {
            if (_camera == camera) return;
            if (_camera != null) _camera.RemoveCommandBuffer(When, _commands);
            _camera = camera;
            if (_camera != null) _camera.AddCommandBuffer(When, _commands);
        }

        public void Draw(Animator animator, Vector2 pointer, bool pick) {
            if (_camera == null) return;
            if (_of != animator) Read(animator);
            _commands.Clear();
            _commands.SetGlobalFloatArray(OnId, _on);
            _commands.SetGlobalFloatArray(HotId, _hot);
            _mesh.Clear();
            if (_points.Count > 0) {
                _mesh.indexFormat = _points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                _mesh.SetVertices(_points);
                _mesh.SetColors(_colors);
                _mesh.SetUVs(0, _uvs);
                _mesh.SetTriangles(_faces, 0, false);
                _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            }
            var lit = false;
            for (var i = 0; i < 55 && !lit; i++) lit = _on[i] > 0.01f || _hot[i] > 0.01f;
            if (lit) Bodies(0);
            if (_points.Count > 0) _commands.DrawMesh(_mesh, Matrix4x4.identity, _material, 0, 2);
            if (!pick) { Under = HumanBodyBones.LastBone; return; }
            var size = new Vector2(_camera.pixelWidth, _camera.pixelHeight);
            _commands.SetGlobalVector(Point, new Vector4(pointer.x / size.x * 2f - 1f, pointer.y / size.y * 2f - 1f, size.x / Small, size.y / Small));
            _commands.SetRenderTarget(_small);
            _commands.ClearRenderTarget(true, true, Color.clear);
            Bodies(1);
            _commands.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            if (_asking) return;
            _asking = true;
            // A resposta chega alguns quadros depois, sem parar a placa de vídeo.
            _commands.RequestAsyncReadback(_small, 0, TextureFormat.RGBA32, r => {
                _asking = false;
                if (r.hasError) return;
                var id = r.GetData<Color32>()[Small * Small / 2].r;
                Under = id == 0 || id > 55 ? HumanBodyBones.LastBone : (HumanBodyBones)(id - 1);
            });
        }

        private void Bodies(int pass) {
            foreach (var p in _parts) {
                if (p.renderer == null || !p.renderer.enabled || !p.renderer.gameObject.activeInHierarchy || p.renderer.forceRenderingOff) continue;
                _commands.SetGlobalInt(Whole, p.whole);
                _commands.SetGlobalBuffer(Skin, p.skin ?? _none);
                for (var i = 0; i < p.slots; i++) _commands.DrawRenderer(p.renderer, _material, i, pass);
            }
        }

        public void Dispose() {
            Aim(null);
            foreach (var p in _parts) p.skin?.Release();
            _parts.Clear();
            _none.Release();
            _commands.Release();
            Object.DestroyImmediate(_mesh);
            Object.DestroyImmediate(_material);
            _small.Release();
            Object.DestroyImmediate(_small);
        }
    }
}
