using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O letreiro de vidro continua nítido com o fundo desfocado. Objeto transparente não entra na profundidade da câmera,
    /// e sem isto o desfoque o trataria como parte do fundo.
    /// </summary>
    internal sealed class GlassMark : System.IDisposable {
        private const CameraEvent When = CameraEvent.AfterEverything;
        private static readonly int Map = Shader.PropertyToID("_FgMap"), MainTex = Shader.PropertyToID("_MainTex");
        private readonly CommandBuffer _order = new CommandBuffer { name = "Forge vidro" };
        private readonly List<(Renderer r, Material m)> _found = new List<(Renderer, Material)>();
        private Material _paint;

        /// <summary>Null: não há vidro nesta foto.</summary>
        public RenderTexture Seen { get; private set; }

        /// <summary>Antes de a câmera desenhar, já no lugar.</summary>
        public void Begin(Camera camera, int wide, int high, IEnumerable<GameObject> held) {
            End(camera);
            _found.Clear();
            foreach (var g in held) {
                if (g == null || !g.activeInHierarchy || !g.TryGetComponent<MeshRenderer>(out var r) || !r.enabled) continue;
                if (r.sharedMaterial is { } m && m != null && m.shader.name == "Hidden/GodArtz/Forge/Seal Glass") _found.Add((r, m));
            }
            if (_found.Count == 0) return;
            if (_paint == null) _paint = new Material(Shader.Find("Hidden/GodArtz/Forge/Glass Mark")) { hideFlags = HideFlags.HideAndDontSave };
            Seen = RenderTexture.GetTemporary(wide, high, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            Seen.filterMode = FilterMode.Point;
            _order.Clear();
            _order.SetRenderTarget(Seen);
            _order.ClearRenderTarget(true, true, Color.clear);
            _order.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
            foreach (var (r, m) in _found) {
                _order.SetGlobalTexture(Map, m.GetTexture(MainTex) is { } t && t != null ? t : Texture2D.blackTexture);
                _order.DrawRenderer(r, _paint, 0, 0);
            }
            camera.AddCommandBuffer(When, _order);
        }

        public void End(Camera camera) {
            if (camera != null) camera.RemoveCommandBuffer(When, _order);
            if (Seen != null) RenderTexture.ReleaseTemporary(Seen);
            Seen = null;
        }

        public void Dispose() {
            End(null);
            _order.Release();
            if (_paint != null) Gone.Drop(_paint);
        }
    }
}
