using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Playables;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Diz que camadas usam um parâmetro e quais escrevem um blendshape. Só relata o que está nos controllers
    /// e o que toca agora; a causa de um problema fica para quem lê.
    /// </summary>
    public sealed class Diagnosis {
        /// <summary>Uma camada de dentro de um controller.</summary>
        public readonly struct Place {
            public readonly AvatarRig.Layer layer;
            public readonly int index, order;
            public readonly string name;
            internal Place(AvatarRig.Layer layer, int index, int order, string name) { this.layer = layer; this.index = index; this.order = order; this.name = name; }
            public override string ToString() => $"{layer.type} › {name}";
            // O VRCFury põe um número na frente dos nomes, que não diz nada a quem lê.
            internal static string Clean(string n) => System.Text.RegularExpressions.Regex.Replace(n, @"^\[VF\d+\]\s*", "");
        }

        public readonly struct Writer {
            public readonly Place place;
            /// <summary>Clipe que escreve agora, ou null se a camada está em outro estado.</summary>
            public readonly string playing;
            public readonly float weight;
            internal Writer(Place place, string playing, float weight) { this.place = place; this.playing = playing; this.weight = weight; }
            public bool Now => playing != null && weight > 0.001f;
        }

        private readonly PlaySession _session;
        private readonly Dictionary<string, List<Place>> _uses = new Dictionary<string, List<Place>>();
        private readonly Dictionary<string, List<Place>> _writers = new Dictionary<string, List<Place>>();
        private readonly Dictionary<AnimationClip, string[]> _shapes = new Dictionary<AnimationClip, string[]>();
        private bool _ready;

        internal Diagnosis(PlaySession session) => _session = session;

        /// <summary>Camadas com transição, velocidade ou mistura que depende do parâmetro.</summary>
        public IReadOnlyList<Place> UsesOf(string parameter) {
            Read();
            return parameter != null && _uses.TryGetValue(parameter, out var l) ? l : (IReadOnlyList<Place>)System.Array.Empty<Place>();
        }

        /// <summary>Blendshapes que alguma camada pode escrever, no formato "objeto / nome".</summary>
        public IEnumerable<string> Shapes { get { Read(); return _writers.Keys; } }

        /// <summary>Quem pode escrever este blendshape, na ordem em que as camadas se aplicam.</summary>
        public List<Writer> WritersOf(string shape) {
            Read();
            var result = new List<Writer>();
            if (!_writers.TryGetValue(shape, out var places)) return result;
            foreach (var p in places) {
                var clip = Playing(p).FirstOrDefault(c => ShapesOf(c).Contains(shape));
                result.Add(new Writer(p, clip != null ? clip.name : null, Weight(p)));
            }
            return result;
        }

        /// <summary>Valor do blendshape na malha agora, ou null se a malha não existe.</summary>
        public float? ValueOf(string shape) {
            var cut = shape.LastIndexOf(" / ", System.StringComparison.Ordinal);
            var t = cut <= 0 ? _session.Avatar.transform : _session.Avatar.transform.Find(shape.Substring(0, cut));
            var r = t != null ? t.GetComponent<SkinnedMeshRenderer>() : null;
            var i = r != null && r.sharedMesh != null ? r.sharedMesh.GetBlendShapeIndex(shape.Substring(cut < 0 ? 0 : cut + 3)) : -1;
            return i < 0 ? (float?)null : r.GetBlendShapeWeight(i);
        }

        /// <summary>O que o parâmetro está causando agora, em linhas de texto.</summary>
        public List<string> Explain(string parameter) {
            var lines = new List<string>();
            var uses = UsesOf(parameter);
            if (uses.Count == 0) { lines.Add("Nenhuma camada do avatar usa este parâmetro."); return lines; }
            foreach (var p in uses) {
                var clips = Playing(p);
                var shapes = clips.SelectMany(ShapesOf).Distinct().ToList();
                lines.Add($"{p} · peso {Weight(p):0.##} · " + (clips.Count == 0 ? "sem clipe tocando" : "tocando " + string.Join(", ", clips.Take(2).Select(c => c.name)) + (clips.Count > 2 ? $" e mais {clips.Count - 2}" : ""))
                    + (shapes.Count > 0 ? $" · {shapes.Count} blendshapes" : ""));
                var rivals = new List<string>();
                foreach (var s in shapes)
                    foreach (var w in WritersOf(s))
                        if (w.Now && w.place.order > p.order) rivals.Add($"{s.Substring(s.LastIndexOf('/') + 1).Trim()} por {w.place.name}");
                if (rivals.Count > 0) lines.Add($"   também escritos por camadas que vêm depois: {string.Join(", ", rivals.Take(4))}" + (rivals.Count > 4 ? $" e mais {rivals.Count - 4}" : ""));
            }
            return lines;
        }

        public float Weight(Place p) =>
            !p.layer.playable.IsValid() ? 0f : _session.Rig.GetWeight(p.layer.type) * (p.index == 0 ? 1f : p.layer.playable.GetLayerWeight(p.index));

        private readonly List<AnimatorClipInfo> _info = new List<AnimatorClipInfo>();

        private List<AnimationClip> Playing(Place p) {
            var result = new List<AnimationClip>();
            if (!p.layer.playable.IsValid()) return result;
            p.layer.playable.GetCurrentAnimatorClipInfo(p.index, _info);
            foreach (var c in _info.OrderByDescending(c => c.weight)) if (c.clip != null && c.weight > 0.001f && !result.Contains(c.clip)) result.Add(c.clip);
            return result;
        }

        private string[] ShapesOf(AnimationClip c) {
            if (_shapes.TryGetValue(c, out var s)) return s;
            return _shapes[c] = AnimationUtility.GetCurveBindings(c)
                .Where(b => b.propertyName.StartsWith("blendShape.")).Select(b => b.path + " / " + b.propertyName.Substring(11)).Distinct().ToArray();
        }

        // Leitura dos controllers, uma vez por teste ----------------------------------

        private void Read() {
            if (_ready) return;
            _ready = true;
            var order = 0;
            foreach (var l in _session.Rig.layers) {
                var source = l.controller;
                while (source is AnimatorOverrideController o) source = o.runtimeAnimatorController;
                if (!(source is AnimatorController c)) continue;
                var layers = c.layers;
                for (var i = 0; i < layers.Length; i++) {
                    var place = new Place(l, i, order++, Place.Clean(layers[i].name));
                    var machine = layers[i].syncedLayerIndex >= 0 ? layers[layers[i].syncedLayerIndex].stateMachine : layers[i].stateMachine;
                    if (machine != null) Walk(machine, place);
                }
            }
        }

        private static void Put(Dictionary<string, List<Place>> map, string key, Place p) {
            if (string.IsNullOrEmpty(key)) return;
            if (!map.TryGetValue(key, out var l)) map[key] = l = new List<Place>();
            if (l.Count == 0 || l[l.Count - 1].order != p.order) l.Add(p);
        }

        private void Walk(AnimatorStateMachine m, Place p) {
            Conditions(m.anyStateTransitions, p);
            Conditions(m.entryTransitions, p);
            foreach (var child in m.states) {
                var s = child.state;
                if (s == null) continue;
                Conditions(s.transitions, p);
                if (s.speedParameterActive) Put(_uses, s.speedParameter, p);
                if (s.timeParameterActive) Put(_uses, s.timeParameter, p);
                if (s.mirrorParameterActive) Put(_uses, s.mirrorParameter, p);
                if (s.cycleOffsetParameterActive) Put(_uses, s.cycleOffsetParameter, p);
                Motion(s.motion, p);
            }
            foreach (var child in m.stateMachines) {
                if (child.stateMachine == null) continue;
                Conditions(m.GetStateMachineTransitions(child.stateMachine), p);
                Walk(child.stateMachine, p);
            }
        }

        private void Conditions(IEnumerable<AnimatorTransitionBase> all, Place p) {
            foreach (var t in all) if (t != null) foreach (var c in t.conditions) Put(_uses, c.parameter, p);
        }

        private void Motion(Motion motion, Place p) {
            if (motion is AnimationClip clip) { foreach (var s in ShapesOf(clip)) Put(_writers, s, p); return; }
            if (!(motion is BlendTree tree)) return;
            var direct = tree.blendType == BlendTreeType.Direct;
            if (!direct) Put(_uses, tree.blendParameter, p);
            if (!direct && tree.blendType != BlendTreeType.Simple1D) Put(_uses, tree.blendParameterY, p);
            foreach (var c in tree.children) {
                if (direct) Put(_uses, c.directBlendParameter, p);
                Motion(c.motion, p);
            }
        }
    }
}
