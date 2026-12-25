using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Contorno em volta de um objeto, desenhado só na câmera pedida. Não mexe nos materiais dele.</summary>
    internal sealed class Outline : IDisposable {
        private const CameraEvent When = CameraEvent.BeforeImageEffects;
        private static readonly int Mask = Shader.PropertyToID("_ForgeOutlineMask"), Width = Shader.PropertyToID("_Width");

        private readonly CommandBuffer _commands = new CommandBuffer { name = "Forge contorno" };
        private readonly Material _material = new Material(Shader.Find("Hidden/GodArtz/Forge/Outline")) { hideFlags = HideFlags.HideAndDontSave };
        private readonly List<Material> _slots = new List<Material>();
        private Camera _camera;

        public Color Paint { set => _material.SetColor("_Color", value); }

        /// <summary>Chamado a cada quadro; com null o contorno some.</summary>
        public void Draw(GameObject target, Camera camera) {
            if (target == null) camera = null;
            if (_camera != camera) {
                if (_camera != null) _camera.RemoveCommandBuffer(When, _commands);
                _camera = camera;
                if (_camera != null) _camera.AddCommandBuffer(When, _commands);
            }
            if (_camera == null) return;
            _material.SetFloat(Width, Mathf.Max(2f, _camera.pixelHeight / 360f));
            _commands.Clear();
            _commands.GetTemporaryRT(Mask, -1, -1, 0, FilterMode.Bilinear, RenderTextureFormat.ARGB32);
            _commands.SetRenderTarget(Mask);
            _commands.ClearRenderTarget(false, true, Color.clear);
            foreach (var r in target.GetComponentsInChildren<Renderer>()) {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                r.GetSharedMaterials(_slots);
                for (var i = 0; i < _slots.Count; i++) if (_slots[i] != null) _commands.DrawRenderer(r, _material, i, 0);
            }
            _commands.Blit(Mask, BuiltinRenderTextureType.CameraTarget, _material, 1);
            _commands.ReleaseTemporaryRT(Mask);
        }

        public void Dispose() {
            if (_camera != null) _camera.RemoveCommandBuffer(When, _commands);
            _camera = null;
            _commands.Release();
            Object.DestroyImmediate(_material);
        }
    }
}
