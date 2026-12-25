using System.Collections.Generic;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Do osso da cabeça ao ponto mais alto, com cabelo e orelhas. A medida vem da malha parada, virada com a cabeça:
    /// a orelha que mexe sozinha não muda o quadro, e o Estúdio e o Modo foto enquadram igual.
    /// </summary>
    internal sealed class HeadTop {
        private readonly Transform _head;
        // Um a cada quatro pontos basta para saber a altura.
        private const int Step = 4;
        private readonly Dictionary<SkinnedMeshRenderer, (Mesh mesh, Vector3[] at)> _known = new Dictionary<SkinnedMeshRenderer, (Mesh, Vector3[])>();
        private readonly SkinnedMeshRenderer[] _all;

        public HeadTop(GameObject avatar, Transform head) {
            _head = head;
            _all = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        }

        /// <param name="eye">Altura dos olhos: diz até onde, para os lados, ainda é a cabeça.</param>
        public float Above(float eye) {
            var top = 0f;
            var turn = _head.localToWorldMatrix;
            foreach (var r in _all) {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r.sharedMesh == null) continue;
                if (!_known.TryGetValue(r, out var k) || k.mesh != r.sharedMesh) _known[r] = k = (r.sharedMesh, Points(r));
                foreach (var p in k.at) {
                    var v = turn.MultiplyVector(p);
                    if (v.y > top && Mathf.Abs(v.x) < eye * 0.25f && Mathf.Abs(v.z) < eye * 0.25f) top = v.y;
                }
            }
            return Mathf.Clamp(top, eye * 0.13f, eye * 0.6f);
        }

        /// <summary>Os pontos presos à cabeça ou ao que nasce dela, vistos do osso dela, como a malha foi feita.</summary>
        private Vector3[] Points(SkinnedMeshRenderer r) {
            var mesh = r.sharedMesh;
            var bones = r.bones;
            var binds = mesh.bindposes;
            if (!mesh.isReadable || bones.Length == 0 || binds.Length < bones.Length) return new Vector3[0];
            // A cabeça, ou o osso dela que estiver mais perto quando a peça não usa a cabeça.
            int near = -1, steps = int.MaxValue;
            var ours = new bool[bones.Length];
            for (var i = 0; i < bones.Length; i++) {
                var n = 0;
                var t = bones[i];
                while (t != null && t != _head) { t = t.parent; n++; }
                if (t == null) continue;
                // Encolhido é escondido.
                ours[i] = bones[i].lossyScale.y > _head.lossyScale.y * 0.01f;
                if (n < steps) (near, steps) = (i, n);
            }
            if (near < 0) return new Vector3[0];
            var seen = _head.worldToLocalMatrix * bones[near].localToWorldMatrix * binds[near];
            var points = mesh.vertices;
            var weights = mesh.boneWeights;
            var found = new List<Vector3>();
            for (var i = 0; i < points.Length && i < weights.Length; i += Step) {
                var b = weights[i].boneIndex0;
                if (b < ours.Length && ours[b]) found.Add(seen.MultiplyPoint3x4(points[i]));
            }
            return found.ToArray();
        }
    }
}
