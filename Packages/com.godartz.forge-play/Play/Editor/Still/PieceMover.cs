using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Leva uma peça para outro lugar sem soltá-la do corpo: ela continua a seguir a pose.
    /// Uma malha com ossos ganha ossos substitutos, presos aos de verdade; os do avatar não saem do lugar.
    /// </summary>
    internal sealed class PieceMover {
        private readonly Renderer _mesh;
        private readonly Transform _body, _anchor, _main;
        private readonly Quaternion _rest = Quaternion.identity;
        private readonly Vector3 _pivot;
        private readonly Transform[] _bones, _copies;
        private readonly (Vector3 at, Quaternion turn, Vector3 size) _home;
        private bool _out;

        public PieceMover(Renderer mesh, Transform body, IReadOnlyDictionary<Bone, Transform> bones, Func<Bone, Quaternion> rest) {
            (_mesh, _body) = (mesh, body);
            var t = mesh.transform;
            _home = (t.localPosition, t.localRotation, t.localScale);
            _main = t;
            var middle = mesh is SkinnedMeshRenderer m && m.sharedMesh != null ? m.sharedMesh.bounds.center : mesh.GetComponent<MeshFilter>() is { } f && f != null && f.sharedMesh != null ? f.sharedMesh.bounds.center : Vector3.zero;
            _pivot = middle;
            if (mesh is SkinnedMeshRenderer s && s.sharedMesh != null && s.bones.Any(b => b != null)) {
                _bones = s.bones;
                _copies = new Transform[_bones.Length];
                var at = Heavy(s);
                _main = _bones[at];
                var binds = s.sharedMesh.bindposes;
                _pivot = at < binds.Length ? binds[at].MultiplyPoint3x4(middle) : _main.InverseTransformPoint(s.bounds.center);
            }
            _anchor = body;
            for (var up = _main; up != null && up != body; up = up.parent) {
                var found = bones.FirstOrDefault(b => b.Value == up);
                if (found.Value == null) continue;
                (_anchor, _rest) = (up, rest(found.Key));
                break;
            }
        }

        /// <summary>O osso que mais segura a peça.</summary>
        private int Heavy(SkinnedMeshRenderer s) {
            var first = Array.FindIndex(_bones, b => b != null);
            if (!s.sharedMesh.isReadable) return Near(s, first);
            var sum = new float[_bones.Length];
            foreach (var w in s.sharedMesh.GetAllBoneWeights()) if (w.boneIndex < sum.Length && _bones[w.boneIndex] != null) sum[w.boneIndex] += w.weight;
            var best = Array.IndexOf(sum, sum.Max());
            return _bones[best] != null ? best : first;
        }

        /// <summary>Malha travada não conta os pesos: vale o osso que passa mais perto do meio da peça.</summary>
        private int Near(SkinnedMeshRenderer s, int first) {
            var binds = s.sharedMesh.bindposes;
            var middle = s.sharedMesh.bounds.center;
            var (best, least) = (first, float.MaxValue);
            void Try(int i, Vector3 at) {
                var far = (at - middle).sqrMagnitude;
                if (far < least) (best, least) = (i, far);
            }
            for (var i = 0; i < _bones.Length && i < binds.Length; i++) {
                if (_bones[i] == null || Mathf.Approximately(binds[i].determinant, 0f)) continue;
                var tip = binds[i].inverse.MultiplyPoint3x4(Vector3.zero);
                Try(i, tip);
                var up = Array.IndexOf(_bones, _bones[i].parent);
                if (_bones[i].parent == null || up < 0 || up >= binds.Length || Mathf.Approximately(binds[up].determinant, 0f)) continue;
                var start = binds[up].inverse.MultiplyPoint3x4(Vector3.zero);
                var along = tip - start;
                if (along.sqrMagnitude > 0f) Try(up, start + along * Mathf.Clamp01(Vector3.Dot(middle - start, along) / along.sqrMagnitude));
            }
            return best;
        }

        /// <summary>Os eixos do corpo em pose T, levados até onde a parte dele está agora.</summary>
        public Quaternion Axes => _anchor == _body ? _body.rotation : _anchor.rotation * Quaternion.Inverse(_rest);

        /// <summary>O meio da peça, no lugar de origem.</summary>
        public Vector3 Middle => _bones != null || !_out ? _main.TransformPoint(_pivot) : _main.parent.TransformPoint(_home.at + _home.turn * Vector3.Scale(_home.size, _pivot));

        public void Put(StillShot.Move m, float eye) {
            Rest();
            var axes = Axes;
            var turn = axes * Quaternion.Euler(m.turn) * Quaternion.Inverse(axes);
            var from = Middle;
            var to = from + axes * m.at * eye;
            Vector3 At(Vector3 p) => to + turn * (p - from) * m.size;
            _out = true;
            if (_bones == null) {
                var t = _mesh.transform;
                t.SetPositionAndRotation(At(t.position), turn * t.rotation);
                t.localScale = _home.size * m.size;
                return;
            }
            for (var i = 0; i < _bones.Length; i++) {
                var b = _bones[i];
                if (b == null) continue;
                if (_copies[i] == null) {
                    _copies[i] = new GameObject("Forge peça") { hideFlags = HideFlags.HideAndDontSave }.transform;
                    _copies[i].SetParent(b, false);
                }
                _copies[i].SetPositionAndRotation(At(b.position), turn * b.rotation);
                _copies[i].localScale = Vector3.one * m.size;
            }
            ((SkinnedMeshRenderer)_mesh).bones = _copies;
        }

        /// <summary>De volta ao lugar de origem.</summary>
        public void Rest() {
            if (!_out || _mesh == null) return;
            _out = false;
            if (_bones != null) { ((SkinnedMeshRenderer)_mesh).bones = _bones; return; }
            var t = _mesh.transform;
            t.SetLocalPositionAndRotation(_home.at, _home.turn);
            t.localScale = _home.size;
        }
    }
}
