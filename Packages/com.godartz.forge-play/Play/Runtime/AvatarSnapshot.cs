using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Estado do avatar antes do teste, para voltar ao padrão sem sair do Play.</summary>
    internal sealed class AvatarSnapshot {
        private struct Pose { public bool active; public Vector3 position, scale; public Quaternion rotation; }

        private readonly Dictionary<Transform, Pose> _poses = new Dictionary<Transform, Pose>();
        private readonly Dictionary<SkinnedMeshRenderer, float[]> _shapes = new Dictionary<SkinnedMeshRenderer, float[]>();
        private readonly Dictionary<Renderer, (Material[] materials, bool enabled, MaterialPropertyBlock block)> _renderers = new Dictionary<Renderer, (Material[], bool, MaterialPropertyBlock)>();

        public AvatarSnapshot(GameObject root) {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                _poses[t] = new Pose { active = t.gameObject.activeSelf, position = t.localPosition, rotation = t.localRotation, scale = t.localScale };
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) {
                MaterialPropertyBlock block = null;
                if (r.HasPropertyBlock()) r.GetPropertyBlock(block = new MaterialPropertyBlock());
                _renderers[r] = (r.sharedMaterials, r.enabled, block);
                if (r is SkinnedMeshRenderer s && s.sharedMesh != null)
                    _shapes[s] = Enumerable.Range(0, s.sharedMesh.blendShapeCount).Select(s.GetBlendShapeWeight).ToArray();
            }
        }

        /// <summary>Deixa uma cópia do avatar como ele estava antes do teste. A ordem dos objetos é a mesma nos dois.</summary>
        public void ApplyTo(GameObject source, GameObject copy) {
            Pair<Transform>(source, copy, (from, to) => {
                if (from == source.transform || !_poses.TryGetValue(from, out var p)) return;
                to.localPosition = p.position;
                to.localRotation = p.rotation;
                to.gameObject.SetActive(p.active);
            }, true);
            Pair<Transform>(source, copy, (from, to) => { if (_poses.TryGetValue(from, out var p)) to.localScale = p.scale; }, true);
            Pair<Renderer>(source, copy, (from, to) => {
                if (_renderers.TryGetValue(from, out var r)) {
                    to.sharedMaterials = r.materials;
                    to.enabled = r.enabled;
                    to.SetPropertyBlock(r.block);
                }
                if (!(from is SkinnedMeshRenderer f) || !(to is SkinnedMeshRenderer t) || t.sharedMesh == null || !_shapes.TryGetValue(f, out var shapes)) return;
                for (var i = 0; i < shapes.Length && i < t.sharedMesh.blendShapeCount; i++) t.SetBlendShapeWeight(i, shapes[i]);
            }, false);
        }

        private void Pair<T>(GameObject source, GameObject copy, System.Action<T, T> each, bool known) where T : Component {
            // O que o Forge pôs no avatar depois da foto não existe na cópia.
            var a = source.GetComponentsInChildren<T>(true).Where(c => !known || _poses.ContainsKey(c.transform)).ToArray();
            var b = copy.GetComponentsInChildren<T>(true);
            if (a.Length != b.Length) return;
            for (var i = 0; i < a.Length; i++) each(a[i], b[i]);
        }

        public void Restore() {
            foreach (var kv in _poses) {
                if (kv.Key == null) continue;
                kv.Key.localPosition = kv.Value.position;
                kv.Key.localRotation = kv.Value.rotation;
                kv.Key.localScale = kv.Value.scale;
                if (kv.Key.gameObject.activeSelf != kv.Value.active) kv.Key.gameObject.SetActive(kv.Value.active);
            }
            foreach (var kv in _renderers) {
                if (kv.Key == null) continue;
                kv.Key.sharedMaterials = kv.Value.materials;
                kv.Key.enabled = kv.Value.enabled;
                kv.Key.SetPropertyBlock(kv.Value.block);
            }
            foreach (var kv in _shapes) {
                if (kv.Key == null || kv.Key.sharedMesh == null) continue;
                for (var i = 0; i < kv.Value.Length && i < kv.Key.sharedMesh.blendShapeCount; i++) kv.Key.SetBlendShapeWeight(i, kv.Value[i]);
            }
        }
    }
}
