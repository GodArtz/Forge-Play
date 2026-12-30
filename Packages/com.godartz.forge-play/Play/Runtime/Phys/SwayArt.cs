using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Desenha as fitas da física numa câmera só. Espelhos e fotos não as veem.</summary>
    internal sealed class SwayArt : IDisposable {
        private const CameraEvent When = CameraEvent.BeforeImageEffects;
        private const float Ribbon = 0f, Dashes = 1f, Diamond = 2f, Solid = 3f;
        private static readonly int Clock = Shader.PropertyToID("_ForgeSwayTime");

        public static readonly Color Free = new Color32(0x25, 0xE8, 0xD2, 0xFF), Pulled = new Color32(0xFF, 0x4F, 0xD0, 0xFF),
            Pinned = new Color32(0xA0, 0x84, 0xFF, 0xFF), Locked = new Color32(0x9A, 0xAE, 0xC8, 0xFF);

        public static Color Of(SwayState s) => s == SwayState.Pulled ? Pulled : s == SwayState.Pinned ? Pinned : s == SwayState.Free ? Free : Locked;

        private readonly CommandBuffer _commands = new CommandBuffer { name = "Forge física" };
        private readonly Material _material = new Material(Shader.Find("Hidden/GodArtz/Forge/Sway")) { hideFlags = HideFlags.HideAndDontSave };
        private readonly Mesh _mesh = new Mesh { name = "Forge física", hideFlags = HideFlags.HideAndDontSave };
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Vector2> _uvs = new List<Vector2>(), _kinds = new List<Vector2>();
        private readonly List<int> _faces = new List<int>();
        private Camera _camera;

        /// <summary>Escolhe a câmera; com null nada mais é desenhado.</summary>
        public void Aim(Camera camera) {
            if (_camera == camera) return;
            if (_camera != null) _camera.RemoveCommandBuffer(When, _commands);
            _camera = camera;
            if (_camera != null) _camera.AddCommandBuffer(When, _commands);
        }

        private int Point(Vector3 at, Color c, float x, float y, float kind, float speed) {
            _points.Add(at);
            _colors.Add(c);
            _uvs.Add(new Vector2(x, y));
            _kinds.Add(new Vector2(kind, speed));
            return _points.Count - 1;
        }

        private void Quad(int n) {
            _faces.Add(n); _faces.Add(n + 1); _faces.Add(n + 3);
            _faces.Add(n); _faces.Add(n + 3); _faces.Add(n + 2);
        }

        /// <summary>Uma fita contínua: as dobras dividem os mesmos pontos, para o vidro não escurecer onde os ossos se juntam.</summary>
        /// <param name="half">Metade da largura em cada ponto, em metros.</param>
        public void Strip(IReadOnlyList<Vector3> at, IReadOnlyList<float> half, Color c, bool dashed, float speed) {
            var eye = _camera.transform;
            var run = 0f;
            for (var i = 0; i < at.Count; i++) {
                var way = i == 0 ? at[1] - at[0] : i == at.Count - 1 ? at[i] - at[i - 1] : (at[i] - at[i - 1]).normalized + (at[i + 1] - at[i]).normalized;
                var side = Vector3.Cross(way, _camera.orthographic ? eye.forward : at[i] - eye.position).normalized * half[i];
                if (i > 0) run += Vector3.Distance(at[i], at[i - 1]) / Mathf.Max(1e-5f, (half[i] + half[i - 1]) * 0.5f);
                var n = Point(at[i] - side, c, -1f, run, dashed ? Dashes : Ribbon, speed);
                Point(at[i] + side, c, 1f, run, dashed ? Dashes : Ribbon, speed);
                if (i > 0) Quad(n - 2);
            }
        }

        /// <summary>Losango de frente para a câmera: onde a física começa.</summary>
        public void Gem(Vector3 at, float half, Color c) {
            var t = _camera.transform;
            var n = Point(at - (t.right + t.up) * half, c, -1f, -1f, Diamond, 0f);
            Point(at + (t.right - t.up) * half, c, 1f, -1f, Diamond, 0f);
            Point(at + (t.up - t.right) * half, c, -1f, 1f, Diamond, 0f);
            Point(at + (t.right + t.up) * half, c, 1f, 1f, Diamond, 0f);
            Quad(n);
        }

        /// <summary>Traço fino, como o elástico entre a mão e o osso.</summary>
        public void Line(Vector3 a, Vector3 b, float half, Color c) {
            var eye = _camera.transform.position;
            Vector3 sa = Vector3.Cross(b - a, a - eye).normalized * half, sb = Vector3.Cross(b - a, b - eye).normalized * half;
            var n = Point(a - sa, c, -1f, 0f, Solid, 0f);
            Point(a + sa, c, 1f, 0f, Solid, 0f);
            Point(b - sb, c, -1f, 1f, Solid, 0f);
            Point(b + sb, c, 1f, 1f, Solid, 0f);
            Quad(n);
        }

        /// <summary>Aro no tamanho real da colisão, em volta do osso.</summary>
        public void Hoop(Vector3 at, Vector3 way, float radius, float half, Color c) {
            const int sides = 20;
            var turn = way.sqrMagnitude > 1e-12f ? Quaternion.LookRotation(way) : Quaternion.identity;
            var before = at + turn * Vector3.right * radius;
            for (var i = 1; i <= sides; i++) {
                var a = i * Mathf.PI * 2f / sides;
                var next = at + turn * new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                Line(before, next, half, c);
                before = next;
            }
        }

        public void Clear() {
            _points.Clear();
            _colors.Clear();
            _uvs.Clear();
            _kinds.Clear();
            _faces.Clear();
        }

        public void Draw() {
            if (_camera == null) return;
            _commands.Clear();
            _mesh.Clear();
            if (_points.Count == 0) return;
            _mesh.indexFormat = _points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _mesh.SetVertices(_points);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetUVs(1, _kinds);
            _mesh.SetTriangles(_faces, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            _commands.SetGlobalFloat(Clock, Time.unscaledTime % 1000f);
            _commands.DrawMesh(_mesh, Matrix4x4.identity, _material, 0, 0);
        }

        public void Dispose() {
            Aim(null);
            _commands.Release();
            Object.DestroyImmediate(_mesh);
            Object.DestroyImmediate(_material);
        }
    }
}
