using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>As roupas na foto: qual peça está debaixo do ponteiro, o contorno dela e a miniatura de cada uma.</summary>
    internal sealed partial class StillStage {
        public const int MapWide = 800, MapHigh = 600;
        private const int Small = 112;

        private readonly List<(int who, string piece)> _marks = new List<(int, string)>();
        private Texture2D _map;
        private Color32[] _seen;
        private Material _pick;
        private Mesh _baked;
        private Camera _shy;
        private Light _plain;

        /// <summary>O mapa das peças deixou de valer: a foto foi desenhada de novo.</summary>
        public void Moved() => _seen = null;

        private static bool Holes(Material m) => m != null && m.renderQueue >= (int)RenderQueue.AlphaTest;

        /// <summary>A malha como está agora, e onde.</summary>
        private Mesh Shape(Renderer r, out Matrix4x4 at) {
            at = r.localToWorldMatrix;
            if (!(r is SkinnedMeshRenderer s)) return r.GetComponent<MeshFilter>() is { } f && f != null ? f.sharedMesh : null;
            if (s.sharedMesh == null) return null;
            if (_baked == null) _baked = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            s.BakeMesh(_baked, true);
            at = s.transform.localToWorldMatrix;
            return _baked;
        }

        /// <summary>Desenha cada peça com um número e lê de volta. Só quando alguém pergunta.</summary>
        private void Map() {
            if (_seen != null) return;
            if (_map == null) _map = new Texture2D(MapWide, MapHigh, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave };
            if (_pick == null) _pick = new Material(Shader.Find("Hidden/GodArtz/Forge/Pick")) { hideFlags = HideFlags.HideAndDontSave };
            _marks.Clear();
            var target = RenderTexture.GetTemporary(MapWide, MapHigh, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var paper = new MaterialPropertyBlock();
            var active = RenderTexture.active;
            var meshes = new List<Mesh>();
            using var order = new CommandBuffer { name = "Forge peças" };
            order.SetRenderTarget(target);
            order.ClearRenderTarget(true, true, Color.clear);
            order.SetViewProjectionMatrices(_camera.worldToCameraMatrix, _camera.projectionMatrix);
            try {
                for (var who = 0; who < People; who++) {
                    // Escondida ou travada, o clique passa por ela.
                    if (_sitters[who].Away) continue;
                    foreach (var p in _sitters[who].pieces) {
                        if (!p.renderer.enabled) continue;
                        var mesh = Shape(p.renderer, out var at);
                        if (mesh == null) continue;
                        // A próxima malha seria assada por cima desta antes de o desenho sair.
                        if (mesh == _baked) { meshes.Add(_baked); _baked = null; }
                        _marks.Add((who, p.id));
                        var mark = _marks.Count;
                        var mats = p.renderer.sharedMaterials;
                        for (var i = 0; i < mesh.subMeshCount; i++) {
                            var m = mats.Length == 0 ? null : mats[Mathf.Min(i, mats.Length - 1)];
                            var holes = Holes(m) && m.mainTexture != null;
                            paper.SetVector("_Mark", new Vector4((mark & 255) / 255f, (mark >> 8) / 255f, 0f, 1f));
                            paper.SetFloat("_Cut", holes ? 0.35f : 0f);
                            paper.SetTexture("_MainTex", holes ? m.mainTexture : Texture2D.whiteTexture);
                            paper.SetVector("_MainTex_ST", holes ? new Vector4(m.mainTextureScale.x, m.mainTextureScale.y, m.mainTextureOffset.x, m.mainTextureOffset.y) : new Vector4(1f, 1f, 0f, 0f));
                            order.DrawMesh(mesh, at, _pick, i, 0, paper);
                        }
                    }
                }
                Graphics.ExecuteCommandBuffer(order);
                RenderTexture.active = target;
                _map.ReadPixels(new Rect(0, 0, MapWide, MapHigh), 0, 0, false);
                _seen = _map.GetPixels32();
            } finally {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                foreach (var m in meshes) Object.DestroyImmediate(m);
            }
        }

        private int MarkAt(int x, int y) { var c = _seen[y * MapWide + x]; return c.r | c.g << 8; }

        /// <summary>A peça debaixo de um ponto da foto, de 0 a 1 com a origem em cima.</summary>
        public bool PieceAt(Vector2 at, out int who, out string piece) {
            (who, piece) = (-1, "");
            if (!Alive || at.x < 0f || at.x >= 1f || at.y < 0f || at.y >= 1f) return false;
            Map();
            int x = (int)(at.x * MapWide), y = MapHigh - 1 - (int)(at.y * MapHigh);
            // Uma fita fina é difícil de acertar: vale o que estiver a poucos pontos.
            for (var ring = 0; ring <= 4; ring++)
                for (var dy = -ring; dy <= ring; dy++)
                    for (var dx = -ring; dx <= ring; dx++) {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != ring || x + dx < 0 || x + dx >= MapWide || y + dy < 0 || y + dy >= MapHigh) continue;
                        var m = MarkAt(x + dx, y + dy);
                        if (m == 0 || m > _marks.Count) continue;
                        (who, piece) = _marks[m - 1];
                        return true;
                    }
            return false;
        }

        /// <summary>Quantos pontos do mapa são desta peça. Zero: ela não se vê deste ângulo.</summary>
        internal int Area(int who, string piece, out Vector2 middle) {
            Map();
            var mark = _marks.IndexOf((who, piece)) + 1;
            var (n, sum) = (0, Vector2.zero);
            if (mark > 0) for (var y = 0; y < MapHigh; y++) for (var x = 0; x < MapWide; x++) if (MarkAt(x, y) == mark) { n++; sum += new Vector2(x, y); }
            middle = n == 0 ? Vector2.zero : new Vector2(sum.x / n / MapWide, 1f - sum.y / n / MapHigh);
            return n;
        }

        /// <summary>Um ponto da foto em que esta peça está à vista, ou falso.</summary>
        internal bool PointOn(int who, string piece, out Vector2 at) {
            Area(who, piece, out var middle);
            var mark = _marks.IndexOf((who, piece)) + 1;
            var (best, found) = (float.MaxValue, new Vector2(-1f, -1f));
            if (mark > 0) for (var y = 0; y < MapHigh; y++) for (var x = 0; x < MapWide; x++) {
                if (MarkAt(x, y) != mark) continue;
                var p = new Vector2((x + 0.5f) / MapWide, 1f - (y + 0.5f) / MapHigh);
                if ((p - middle).sqrMagnitude < best) (best, found) = ((p - middle).sqrMagnitude, p);
            }
            at = found;
            return best < float.MaxValue;
        }

        /// <summary>Contorno da peça escolhida, em âmbar, e brilho na que está debaixo do ponteiro.</summary>
        public void Mark(Texture2D to, (int who, string piece) chosen, (int who, string piece) over) {
            Map();
            int a = _marks.IndexOf(chosen) + 1, b = _marks.IndexOf(over) + 1;
            var pixels = new Color32[MapWide * MapHigh];
            if (a > 0 || b > 0) {
                Color32 edge = new Color32(0xFF, 0xB0, 0x3A, 0xFF), pale = new Color32(0xFF, 0xFF, 0xFF, 0xE6), fill = new Color32(0xFF, 0xFF, 0xFF, 0x30);
                for (var y = 2; y < MapHigh - 2; y++)
                    for (var x = 2; x < MapWide - 2; x++) {
                        var m = MarkAt(x, y);
                        if (m == 0 || m != a && m != b) continue;
                        var rim = MarkAt(x - 2, y) != m || MarkAt(x + 2, y) != m || MarkAt(x, y - 2) != m || MarkAt(x, y + 2) != m;
                        if (rim) pixels[y * MapWide + x] = m == a ? edge : pale;
                        else if (m == b && a != b) pixels[y * MapWide + x] = fill;
                    }
            }
            to.SetPixels32(pixels);
            to.Apply(false);
        }

        /// <summary>Quanto um arrasto na foto anda no corpo, para a peça ficar debaixo do ponteiro. Em alturas dos olhos, nos eixos dela.</summary>
        /// <param name="by">Em partes da foto.</param>
        public Vector3 Slide(int who, string piece, Vector2 by) {
            var c = _sitters[who];
            var m = c.MoverOf(piece);
            if (m == null) return Vector3.zero;
            var eye = _camera.transform;
            var high = 2f * Mathf.Max(0.01f, Vector3.Dot(m.Middle - eye.position, eye.forward)) * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return Quaternion.Inverse(m.Axes) * (eye.right * (by.x * high * Aspect) - eye.up * (by.y * high)) / c.Eye;
        }

        // Miniaturas -----------------------------------------------------------------------

        /// <summary>A peça sozinha, com os materiais e a textura dela, numa luz neutra.</summary>
        public Texture2D Portrait(int who, string id) {
            var c = _sitters[who];
            var p = c.Find(id);
            if (p == null) return null;
            var (was, layer) = (p.renderer.enabled, p.renderer.gameObject.layer);
            (p.renderer.enabled, p.renderer.forceRenderingOff) = (true, false);
            var mesh = Shape(p.renderer, out var at);
            if (mesh == null || mesh.vertexCount == 0) { (p.renderer.enabled, p.renderer.forceRenderingOff) = (was, c.Hidden); return null; }
            if (mesh == _baked) mesh.RecalculateBounds();
            // A caixa da malha, vista de frente e um pouco de lado e de cima.
            var look = c.Body.rotation * Quaternion.Euler(8f, 162f, 0f);
            var back = Quaternion.Inverse(look);
            Vector3 min = Vector3.one * float.MaxValue, max = -min;
            for (var k = 0; k < 8; k++) {
                var v = back * at.MultiplyPoint3x4(mesh.bounds.center + Vector3.Scale(mesh.bounds.extents, new Vector3(k % 2 * 2 - 1, k / 2 % 2 * 2 - 1, k / 4 * 2 - 1)));
                (min, max) = (Vector3.Min(min, v), Vector3.Max(max, v));
            }
            if (_shy == null) {
                _shy = new GameObject("Miniatura") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
                _shy.transform.SetParent(_holder, false);
                _shy.enabled = false;
                _shy.scene = _scene;
                _shy.cameraType = CameraType.Game;
                _shy.clearFlags = CameraClearFlags.SolidColor;
                _shy.backgroundColor = new Color(0.13f, 0.13f, 0.15f, 1f);
                _shy.orthographic = true;
                _shy.renderingPath = RenderingPath.Forward;
                _shy.cullingMask = 1 << 31;
                _plain = Lamp(_holder, "Luz da miniatura", LightType.Directional);
                _plain.gameObject.hideFlags = HideFlags.HideAndDontSave;
                _plain.shadows = LightShadows.None;
                _plain.enabled = false;
            }
            var lights = _holder.GetComponentsInChildren<Light>().Where(l => l.enabled).ToList();
            var target = RenderTexture.GetTemporary(Small, Small, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var active = RenderTexture.active;
            if (!Unsupported.SetOverrideLightingSettings(_scene)) { (p.renderer.enabled, p.renderer.forceRenderingOff) = (was, c.Hidden); RenderTexture.ReleaseTemporary(target); return null; }
            try {
                foreach (var l in lights) l.enabled = false;
                _plain.enabled = true;
                _plain.intensity = 0.75f;
                _plain.transform.rotation = look * Quaternion.Euler(28f, 22f, 0f);
                RenderSettings.sun = _plain;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.white * 0.62f;
                RenderSettings.fog = false;
                p.renderer.gameObject.layer = 31;
                var size = Mathf.Max(1e-4f, (max - min).magnitude);
                _shy.orthographicSize = Mathf.Max(max.x - min.x, max.y - min.y, 1e-4f) * 0.54f;
                _shy.nearClipPlane = size * 0.05f;
                _shy.farClipPlane = size * 4f;
                var middle = look * ((min + max) * 0.5f);
                _shy.transform.SetPositionAndRotation(middle - look * Vector3.forward * size * 2f, look);
                _shy.targetTexture = target;
                _shy.Render();
                RenderTexture.active = target;
                var image = new Texture2D(Small, Small, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, name = id };
                image.ReadPixels(new Rect(0, 0, Small, Small), 0, 0, false);
                image.Apply(false);
                return image;
            } finally {
                RenderTexture.active = active;
                _shy.targetTexture = null;
                (p.renderer.enabled, p.renderer.gameObject.layer, p.renderer.forceRenderingOff) = (was, layer, c.Hidden);
                _plain.enabled = false;
                foreach (var l in lights) l.enabled = true;
                // As luzes da foto voltam no próximo desenho dela.
                _dressed = null;
                Unsupported.RestoreOverrideLightingSettings();
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private void Unpick() {
            if (_map != null) Object.DestroyImmediate(_map);
            if (_pick != null) Object.DestroyImmediate(_pick);
            if (_baked != null) Object.DestroyImmediate(_baked);
            (_map, _pick, _baked, _seen) = (null, null, null, null);
        }
    }
}
