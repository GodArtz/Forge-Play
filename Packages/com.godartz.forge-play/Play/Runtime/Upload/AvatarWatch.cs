using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Lê, num quadro, tudo o que as animações do avatar podem mexer: peças, blendshapes, materiais, cores, ossos.
    /// Um período de observação ensina o que já se mexe sozinho, para isso não contar como resposta.
    /// </summary>
    internal sealed class AvatarWatch {
        public enum Kind { Part, Shape, Material, Look, Bone, Body, Fingers, Other }

        private sealed class Probe {
            public Kind kind;
            public string name;
            public GameObject at;
            public Func<double> read;
            public double slack;
        }

        private static readonly (string one, string many)[] Words = {
            ("peça", "peças"), ("blendshape", "blendshapes"), ("material trocado", "materiais trocados"), ("cor ou brilho", "cores ou brilhos"),
            ("osso", "ossos"), ("osso do corpo", "ossos do corpo"), ("osso dos dedos", "ossos dos dedos"), ("outro valor", "outros valores"),
        };

        private readonly GameObject _root;
        private readonly List<Probe> _probes = new List<Probe>();
        private readonly double[] _low, _high;
        private readonly int[] _stirs;
        private readonly bool[] _alive;
        private int _frames;
        private double[] _now, _last, _rest;
        private readonly HashSet<int> _changed = new HashSet<int>();

        public int Count => _probes.Count;
        /// <summary>O que mudou em algum momento desde a última chamada a Hold.</summary>
        public bool Any => _changed.Count > 0;

        public AvatarWatch(PlaySession session, ClipCatalog clips) {
            _root = session.Avatar.gameObject;
            var bones = new HashSet<Transform>();
            foreach (var b in clips.values) {
                if (b.type == typeof(Animator)) continue;
                var o = AnimationUtility.GetAnimatedObject(_root, b);
                if (o == null) continue;
                if (o is Transform t) { bones.Add(t); continue; }
                Add(o, b);
            }
            foreach (var b in clips.objects) {
                var o = AnimationUtility.GetAnimatedObject(_root, b);
                if (o == null) continue;
                var binding = b;
                _probes.Add(new Probe { kind = Kind.Material, name = o.name, at = Holder(o), slack = 0.5, read = () => AnimationUtility.GetObjectReferenceValue(_root, binding, out var v) && v != null ? v.GetInstanceID() : 0 });
            }
            var animator = session.Rig.animator;
            if (animator.isHuman)
                for (var i = 0; i < (int)HumanBodyBones.LastBone; i++) {
                    var t = animator.GetBoneTransform((HumanBodyBones)i);
                    if (t == null || i == (int)HumanBodyBones.LeftEye || i == (int)HumanBodyBones.RightEye) continue;
                    bones.Remove(t);
                    // O corpo balança ao respirar; os dedos ficam quase parados.
                    var finger = i >= (int)HumanBodyBones.LeftThumbProximal && i <= (int)HumanBodyBones.RightLittleDistal;
                    Turn(t, finger ? Kind.Fingers : Kind.Body, finger ? 4 : 8);
                }
            foreach (var t in bones) { Turn(t, Kind.Bone, 3); Move(t); }
            var n = _probes.Count;
            _now = new double[n];
            _last = new double[n];
            _rest = new double[n];
            _stirs = new int[n];
            _alive = new bool[n];
            _low = new double[n];
            _high = new double[n];
        }

        private static GameObject Holder(UnityEngine.Object o) => o is GameObject g ? g : o is Component c ? c.gameObject : null;

        private void Add(UnityEngine.Object o, EditorCurveBinding b) {
            var p = new Probe { name = o.name, at = Holder(o) };
            if (o is GameObject g && b.propertyName == "m_IsActive") {
                p.kind = Kind.Part;
                p.slack = 0.5;
                p.read = () => g != null && g.activeSelf ? 1 : 0;
            } else if (o is SkinnedMeshRenderer s && b.propertyName.StartsWith("blendShape.")) {
                var i = s.sharedMesh != null ? s.sharedMesh.GetBlendShapeIndex(b.propertyName.Substring(11)) : -1;
                if (i < 0) return;
                p.kind = Kind.Shape;
                p.name = b.propertyName.Substring(11);
                p.slack = 1;
                p.read = () => s != null ? s.GetBlendShapeWeight(i) : 0;
            } else {
                p.kind = b.propertyName.StartsWith("material.") ? Kind.Look : b.propertyName == "m_Enabled" ? Kind.Part : Kind.Other;
                p.slack = p.kind == Kind.Part ? 0.5 : 0.004;
                p.read = () => AnimationUtility.GetFloatValue(_root, b, out var v) ? v : 0;
            }
            _probes.Add(p);
        }

        private Quaternion[] _turns = new Quaternion[0];

        /// <summary>Quantos graus o osso está do repouso; o repouso é o do último Hold.</summary>
        private void Turn(Transform t, Kind kind, double slack) {
            var at = _turns.Length;
            Array.Resize(ref _turns, at + 1);
            _turns[at] = t.localRotation;
            _probes.Add(new Probe { kind = kind, name = t.name, at = t.gameObject, slack = slack, read = () => t != null ? Quaternion.Angle(_turns[at], t.localRotation) : 0 });
            _onHold += () => { if (t != null) _turns[at] = t.localRotation; };
        }

        private void Move(Transform t) {
            Vector3 place = t.localPosition, size = t.localScale;
            _probes.Add(new Probe { kind = Kind.Bone, name = t.name, at = t.gameObject, slack = 2, read = () => t == null ? 0 : (t.parent != null ? t.parent.TransformVector(t.localPosition - place) : t.localPosition - place).magnitude * 1000.0 });
            _probes.Add(new Probe { kind = Kind.Bone, name = t.name, at = t.gameObject, slack = 0.01, read = () => t == null ? 0 : (t.localScale - size).magnitude });
            _onHold += () => { if (t == null) return; place = t.localPosition; size = t.localScale; };
        }

        private Action _onHold;

        private void Read() {
            (_last, _now) = (_now, _last);
            for (var i = 0; i < _probes.Count; i++) _now[i] = _probes[i].read();
        }

        /// <summary>Começa a aprender o que se mexe sozinho.</summary>
        public void Learn() {
            Hold();
            _frames = 0;
            Array.Clear(_stirs, 0, _stirs.Length);
            Array.Copy(_rest, _low, _rest.Length);
            Array.Copy(_rest, _high, _rest.Length);
        }

        public void LearnMore() {
            Read();
            for (var i = 0; i < _now.Length; i++) {
                if (_now[i] < _low[i]) _low[i] = _now[i];
                if (_now[i] > _high[i]) _high[i] = _now[i];
                if (Math.Abs(_now[i] - _last[i]) > 0.0001) _stirs[i]++;
            }
            _frames++;
        }

        /// <summary>Um valor que não para quieto com o avatar parado não serve de resposta. Os do corpo ficam: ele respira, e a folga cuida disso.</summary>
        public void EndLearning() {
            for (var i = 0; i < _probes.Count; i++) {
                var k = _probes[i].kind;
                if (k == Kind.Body || k == Kind.Fingers) continue;
                _alive[i] |= k != Kind.Bone && _stirs[i] > _frames / 4 || _high[i] - _low[i] > _probes[i].slack;
            }
            Name();
        }

        private void Name() => Restless = _probes.Where((_, i) => _alive[i]).Select(p => p.name).Distinct().ToList();

        /// <summary>Mudou com o avatar parado, sem ninguém tocar em nada: dali em diante fica fora da conta.</summary>
        public void Exclude(IEnumerable<int> which) {
            foreach (var i in which) if (_probes[i].kind != Kind.Body && _probes[i].kind != Kind.Fingers) _alive[i] = true;
            Name();
        }

        public bool Excluded(int i) => _alive[i];
        /// <summary>Peça e material só mudam a pedido; o resto pode ter vida própria.</summary>
        public bool Doubtful(int i) => _probes[i].kind == Kind.Shape || _probes[i].kind == Kind.Look || _probes[i].kind == Kind.Bone || _probes[i].kind == Kind.Other;

        /// <summary>O que se mexia sozinho e ficou fora da conta.</summary>
        public IReadOnlyList<string> Restless { get; private set; } = new string[0];

        /// <summary>O estado de agora passa a ser o repouso.</summary>
        public void Hold() {
            _onHold?.Invoke();
            Read();
            Array.Copy(_now, _rest, _now.Length);
            Array.Copy(_now, _last, _now.Length);
            _changed.Clear();
        }

        private bool Away(int i) => !_alive[i] && Math.Abs(_now[i] - _rest[i]) > _probes[i].slack + (_high[i] - _low[i]) * 1.5;

        /// <summary>Lê de novo. Diz se está quieto desde a leitura anterior.</summary>
        public bool Look() {
            Read();
            var calm = true;
            for (var i = 0; i < _now.Length; i++) {
                if (Away(i)) _changed.Add(i);
                if (calm && !_alive[i] && Math.Abs(_now[i] - _last[i]) > _probes[i].slack * 0.25 + (_high[i] - _low[i])) calm = false;
            }
            return calm;
        }

        /// <summary>O que ainda está fora do repouso.</summary>
        public List<int> Left() => _changed.Where(Away).ToList();
        public List<int> Changed() => _changed.ToList();
        public void Forget() => _changed.Clear();

        /// <summary>Osso solto: orelha, cauda, cabelo. Muitos avatares os mexem de tempos em tempos.</summary>
        public bool Loose(int i) => _probes[i].kind == Kind.Bone;

        /// <summary>Só mudou o que está numa peça desligada agora.</summary>
        public bool Hidden(IEnumerable<int> which) => which.All(i => _probes[i].kind != Kind.Part && _probes[i].at != null && !_probes[i].at.activeInHierarchy);

        public string Describe(IEnumerable<int> which) {
            var parts = new List<string>();
            foreach (var g in which.Select(i => _probes[i]).GroupBy(p => p.kind).OrderBy(g => g.Key)) {
                var names = g.Select(p => p.name).Distinct().ToList();
                var word = names.Count == 1 ? Words[(int)g.Key].one : Words[(int)g.Key].many;
                parts.Add($"{names.Count} {word}" + (g.Key == Kind.Fingers ? "" : $" ({string.Join(", ", names.Take(3))}{(names.Count > 3 ? "…" : "")})"));
            }
            return string.Join(" · ", parts);
        }
    }
}
