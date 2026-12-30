using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;

namespace GodArtz.Forge.Play {
    public enum SwayState { Off, Locked, Free, Pinned, Pulled }

    /// <summary>Uma parte do avatar com física: um PhysBone, os caminhos dele da raiz às pontas e o que está acontecendo com ele.</summary>
    public sealed class SwayChain {
        internal readonly VRCPhysBoneBase bone;
        /// <summary>Cada caminho é uma linha de ossos, sem voltar atrás.</summary>
        internal readonly List<int[]> paths = new List<int[]>();
        internal float[] radius = new float[0];
        private int _known = -1;
        /// <summary>Últimos ossos que ganham uma ponta inventada pelo Endpoint Position. Ela não entra na lista do SDK, e aqui vem depois dela.</summary>
        private readonly List<int> _ends = new List<int>();

        /// <summary>O nome do primeiro osso, que é o que se acha na Hierarchy.</summary>
        public string Name { get; }
        /// <summary>Parte do corpo em que está presa.</summary>
        public string Place { get; }
        public string Parameter => bone != null ? bone.parameter : "";

        internal SwayChain(VRCPhysBoneBase b, string place) {
            bone = b;
            var root = b.GetRootTransform();
            Name = (root != null ? root : b.transform).name;
            Place = place;
            Measure();
        }

        /// <summary>Uma roupa desligada só ganha os ossos quando liga, por isso a leitura se repete.</summary>
        internal void Measure() {
            if (bone == null) return;
            var all = bone.bones;
            if (all.Count != _known) {
                _known = all.Count;
                paths.Clear();
                _ends.Clear();
                var kids = new List<int>[_known];
                for (var i = 0; i < _known; i++) {
                    var p = all[i].parentIndex;
                    if (p >= 0 && p < _known) (kids[p] ??= new List<int>()).Add(i);
                }
                if (bone.endpointPosition != Vector3.zero)
                    for (var i = 0; i < _known; i++)
                        if (kids[i] == null) {
                            kids[i] = new List<int> { _known + _ends.Count };
                            _ends.Add(i);
                        }
                radius = new float[_known + _ends.Count];
                for (var i = 0; i < _known; i++) {
                    // Começa um caminho na raiz e em cada bifurcação.
                    var starts = kids[i] != null && (all[i].parentIndex < 0 || kids[i].Count > 1);
                    if (!starts) continue;
                    foreach (var k in kids[i]) {
                        var way = new List<int> { i, k };
                        for (var at = k; at < _known && kids[at] != null && kids[at].Count == 1;) way.Add(at = kids[at][0]);
                        paths.Add(way.ToArray());
                    }
                }
            }
            if (_known == 0) return;
            var root = bone.GetRootTransform();
            var scale = root == null ? 1f : PhysBoneManager.CalcBoneScale(root.lossyScale);
            for (var i = 0; i < radius.Length; i++) radius[i] = (i < _known ? bone.CalcRadius(bone.CalcBoneRatio(i)) : bone.CalcRadius(1f)) * scale;
        }

        /// <summary>O osso de onde este sai, ou -1.</summary>
        internal int Up(int i) => i < _known ? bone.bones[i].parentIndex : _ends[i - _known];

        /// <summary>Ligada, mas sem nada depois do primeiro osso.</summary>
        internal bool Empty => bone != null && bone.isActiveAndEnabled && paths.Count == 0;

        /// <summary>Está ligada e sendo calculada agora.</summary>
        public bool Live => bone != null && bone.isActiveAndEnabled && paths.Count > 0 && bone.bones.Count == _known;
        public int Bones => _known;
        /// <summary>Na mão o SDK responde que não, porque já há quem puxe.</summary>
        public bool CanPull => bone != null && (bone.IsGrabbed || bone.IsGrabAllowed(-1));
        public bool CanPin => bone != null && bone.IsPoseAllowed(-1);

        public SwayState State => !Live ? SwayState.Off : bone.IsGrabbed ? SwayState.Pulled : bone.IsPosed ? SwayState.Pinned : CanPull ? SwayState.Free : SwayState.Locked;

        internal Vector3 At(int i) {
            var t = bone.bones[i < _known ? i : Up(i)].transform;
            return t == null ? bone.transform.position : i < _known ? t.position : t.TransformPoint(bone.endpointPosition);
        }

        /// <summary>Ponta do caminho mais longo.</summary>
        internal int Tip {
            get {
                int best = 0, most = -1;
                foreach (var p in paths) {
                    var n = 0;
                    for (var i = p[p.Length - 1]; i > 0 && n < radius.Length; i = Up(i)) n++;
                    if (n > most) (best, most) = (p[p.Length - 1], n);
                }
                return best;
            }
        }

        /// <summary>Comprimento até a ponta mais longe, em metros.</summary>
        internal float Length {
            get {
                var sum = 0f;
                for (int i = Tip, n = 0; i > 0 && n < radius.Length; i = Up(i), n++) {
                    var up = Up(i);
                    if (up < 0) break;
                    // Filhos de uma raiz com vários ramos nascem longe dela: essa distância não balança.
                    if (up > 0 || bone.bones[up].childCount <= 1) sum += Vector3.Distance(At(i), At(up));
                }
                return sum;
            }
        }

        internal Vector3 Middle {
            get {
                var sum = Vector3.zero;
                for (var i = 0; i < _known; i++) sum += At(i);
                return _known > 0 ? sum / _known : bone.transform.position;
            }
        }

        /// <summary>Quantos graus o osso mais aberto saiu do repouso.</summary>
        public float Angle {
            get {
                if (!Live) return 0f;
                var most = 0f;
                foreach (var b in bone.bones) if (b.transform != null) most = Mathf.Max(most, Quaternion.Angle(b.transform.localRotation, b.restRotation));
                return most;
            }
        }

        /// <summary>Quanto o osso mais mudado cresceu ou encolheu: 0,2 é 20% maior.</summary>
        public float Stretch {
            get {
                if (!Live) return 0f;
                var most = 0f;
                foreach (var b in bone.bones) {
                    if (b.transform == null || b.parentIndex < 0) continue;
                    var rest = b.restPosition.magnitude;
                    if (rest < 1e-6f) continue;
                    var now = b.transform.localPosition.magnitude / rest - 1f;
                    if (Mathf.Abs(now) > Mathf.Abs(most)) most = now;
                }
                return most;
            }
        }

        /// <summary>O limite de ângulo escolhido no componente.</summary>
        public string Limit => bone == null || bone.limitType == VRCPhysBoneBase.LimitType.None ? "sem limite"
            : bone.limitType == VRCPhysBoneBase.LimitType.Polar ? $"limite {bone.maxAngleX:0}° × {bone.maxAngleZ:0}°" : $"limite {bone.maxAngleX:0}°";
    }
}
