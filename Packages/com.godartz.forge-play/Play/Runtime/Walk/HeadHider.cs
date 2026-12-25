using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Esconde a cabeça só enquanto a câmera em primeira pessoa desenha, como o VRChat faz.
    /// Espelhos, outras câmeras e a aba Scene continuam vendo o avatar inteiro.
    /// Respeita o VRC Head Chop: creators.vrchat.com/avatars/avatar-dynamics/vrc-headchop
    /// </summary>
    internal sealed class HeadHider : IDisposable {
        private const float Tiny = 0.0001f; // zero de verdade quebraria a matriz dos ossos

        private struct Bone { public Transform t; public float factor, parent; public Vector3 position, scale; }

        private readonly Camera _camera;
        private readonly Transform _head;
        private readonly VRCHeadChop[] _chops;
        private readonly List<SkinnedMeshRenderer> _forced = new List<SkinnedMeshRenderer>();
        private readonly Dictionary<Transform, float> _wanted = new Dictionary<Transform, float>();
        private readonly List<Bone> _applied = new List<Bone>();

        /// <summary>Falso em terceira pessoa.</summary>
        public bool Active { get; set; } = true;

        public HeadHider(GameObject avatar, Transform head, Camera camera) {
            _head = head;
            _camera = camera;
            _chops = avatar.GetComponentsInChildren<VRCHeadChop>(true);
            // Sem isto o Unity reaproveita a malha já calculada no quadro, com a cabeça no tamanho normal.
            foreach (var r in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
                if (r.forceMatrixRecalculationPerRender) continue;
                r.forceMatrixRecalculationPerRender = true;
                _forced.Add(r);
            }
            Camera.onPreCull += Before;
            Camera.onPostRender += After;
        }

        private void Before(Camera c) { if (c == _camera && Active) Hide(); }
        private void After(Camera c) { if (c == _camera) Show(); }

        private static int Depth(Transform t) {
            var d = 0;
            for (; t != null; t = t.parent) d++;
            return d;
        }

        public void Hide() {
            if (_applied.Count > 0) return;
            _wanted.Clear();
            if (_head != null) _wanted[_head] = 0f;
            foreach (var chop in _chops) {
                if (chop == null || !chop.isActiveAndEnabled || chop.targetBones == null) continue;
                foreach (var b in chop.targetBones)
                    if (b != null && b.transform != null && b.CanApply(false))
                        _wanted[b.transform] = Mathf.Clamp01(b.scaleFactor * chop.globalScaleFactor);
            }
            // De cima para baixo: cada osso desconta o que o pai já encolheu.
            foreach (var t in _wanted.Keys.OrderBy(Depth).ToList()) {
                var factor = Mathf.Max(_wanted[t], Tiny);
                var parent = 1f;
                for (var p = t.parent; p != null; p = p.parent)
                    if (_wanted.TryGetValue(p, out var f)) { parent = Mathf.Max(f, Tiny); break; }
                _applied.Add(new Bone { t = t, position = t.localPosition, scale = t.localScale });
                t.localScale *= factor / parent;
                // O osso visível dentro da cabeça escondida fica no lugar de sempre, não no centro dela.
                if (parent < 1f) t.localPosition /= parent;
            }
        }

        public void Show() {
            foreach (var b in _applied) {
                if (b.t == null) continue;
                b.t.localScale = b.scale;
                b.t.localPosition = b.position;
            }
            _applied.Clear();
        }

        public void Dispose() {
            Camera.onPreCull -= Before;
            Camera.onPostRender -= After;
            Show();
            foreach (var r in _forced) if (r != null) r.forceMatrixRecalculationPerRender = false;
            _forced.Clear();
        }
    }
}
