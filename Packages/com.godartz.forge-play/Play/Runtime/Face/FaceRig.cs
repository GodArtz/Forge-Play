using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using PType = UnityEngine.AnimatorControllerParameterType;
using Set = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.FaceTrackingBlendshapesSet;

namespace GodArtz.Forge.Play {
    /// <summary>Um controle do rosto por parâmetro: o Float, os bits que levam o mesmo valor pela rede, ou os dois.</summary>
    internal sealed class FaceChannel {
        /// <summary>Nome sem o prefixo, como "SmileFrownLeft".</summary>
        public string name;
        public ForgeParam value, negative;
        public readonly List<(ForgeParam param, int weight)> bits = new List<(ForgeParam, int)>();
        /// <summary>A conta sobre o rosto. Null: o Forge não conhece este nome.</summary>
        public Func<float[], float> from;
        /// <summary>Valor com o rosto neutro e os dois extremos.</summary>
        public float rest, low, high = 1f;
        /// <summary>Quais chaves do rosto mexem neste controle.</summary>
        public bool[] keys;
        public FaceArea area;

        public IEnumerable<ForgeParam> Params {
            get {
                if (value != null) yield return value;
                foreach (var b in bits) yield return b.param;
                if (negative != null) yield return negative;
            }
        }

        public float Now {
            get {
                if (value != null) return value.Value;
                int sum = 0, all = 0;
                foreach (var (p, w) in bits) {
                    all += w;
                    if (p.Bool) sum += w;
                }
                return all == 0 ? 0f : (negative != null && negative.Bool ? -1f : 1f) * sum / all;
            }
        }

        public void Write(ParamStore store, float v) {
            if (value != null) store.Drive(value, v, FaceDemo.Source);
            if (bits.Count == 0) return;
            var all = 0;
            foreach (var b in bits) all += b.weight;
            var steps = Mathf.RoundToInt(Mathf.Abs(v) * all);
            foreach (var (p, w) in bits) store.Drive(p, (steps & w) != 0 ? 1f : 0f, FaceDemo.Source);
            if (negative != null) store.Drive(negative, v < 0f ? 1f : 0f, FaceDemo.Source);
        }
    }

    /// <summary>Um valor ao vivo para as barras: de -1 a 1 em torno do repouso.</summary>
    internal sealed class FaceMeter {
        public string name;
        public FaceArea area;
        public bool shape, signed;
        public Func<float> read;
        public Func<string> text;
    }

    /// <summary>O Face Tracking de um avatar em teste ou de uma cópia: o que ele tem e como mexer.</summary>
    internal sealed class FaceRig {
        private const string Prefix = "v2/";
        private static readonly string[] Switches = { "EyeTrackingActive", "LipTrackingActive", "ExpressionTrackingActive" };

        private sealed class Shape {
            public SkinnedMeshRenderer mesh;
            public int index;
            public float under, wrote = float.NaN;
            public readonly List<(int key, float weight)> from = new List<(int, float)>();
        }

        public readonly PlaySession session;
        /// <summary>Null no avatar em teste.</summary>
        public readonly FixedCopy copy;
        public readonly List<FaceChannel> channels = new List<FaceChannel>();
        public readonly List<ForgeParam> switches = new List<ForgeParam>();
        /// <summary>Malhas com formas de rosto, ligadas na cena.</summary>
        public readonly List<SkinnedMeshRenderer> meshes = new List<SkinnedMeshRenderer>();
        public readonly List<FaceMeter> paramMeters = new List<FaceMeter>(), shapeMeters = new List<FaceMeter>();
        /// <summary>Movimentos e expressões que este avatar consegue fazer.</summary>
        public readonly List<FaceStep> moves = new List<FaceStep>(), cards = new List<FaceStep>();

        private readonly List<Shape> _shapes = new List<Shape>();
        private readonly List<(ForgeParam param, float value)> _before = new List<(ForgeParam, float)>();
        private readonly bool[] _covers = new bool[FaceKeys.Count];
        private readonly float[] _face = new float[FaceKeys.Count];
        private bool _on;

        public bool ByParams => channels.Count > 0;
        public bool ByDescriptor => _shapes.Count > 0;
        public bool Any => ByParams || ByDescriptor;
        public bool HasEyes { get; }
        public bool Alive => session.Avatar != null && (copy == null || copy.Alive);
        public bool Active => _on;

        public string Method {
            get {
                if (ByParams && ByDescriptor) return "Parâmetros + Descritor";
                if (ByParams) return "Parâmetros";
                return ByDescriptor ? "Descritor" : "Nenhum";
            }
        }

        public string Detail {
            get {
                var bits = channels.Count(c => c.bits.Count > 0);
                var a = ByParams ? $"{channels.Count} controles v2, {bits} deles também em bits para a rede." : null;
                var b = ByDescriptor ? $"{_shapes.Count} blendshapes mapeados no Avatar Descriptor." : null;
                if (a == null && b == null) return "Este avatar não tem parâmetros v2 nem Face Tracking no Avatar Descriptor.";
                return a != null && b != null ? a + " " + b : (a ?? b) + (ByParams ? " O mapeamento do Avatar Descriptor não é usado." : " Nenhum parâmetro v2 declarado.");
            }
        }

        public FaceRig(PlaySession session, FixedCopy copy) {
            this.session = session;
            this.copy = copy;
            FindChannels();
            FindMeshes();
            FindMapping();
            var one = new float[FaceKeys.Count];
            foreach (var c in channels) {
                c.keys = new bool[FaceKeys.Count];
                if (c.from == null) continue;
                c.rest = c.from(one);
                // Os extremos saem de todas as chaves do mesmo lado juntas: MouthX só chega ao fim com os dois lábios.
                float[] up = new float[one.Length], down = new float[one.Length];
                for (var k = 0; k < one.Length; k++) {
                    one[k] = 1f;
                    var v = c.from(one);
                    one[k] = 0f;
                    if (Mathf.Approximately(v, c.rest)) continue;
                    c.keys[k] = _covers[k] = true;
                    (v > c.rest ? up : down)[k] = 1f;
                }
                c.high = c.from(up);
                c.low = c.from(down);
            }
            foreach (var s in _shapes) foreach (var (key, _) in s.from) _covers[key] = true;
            HasEyes = Enumerable.Range(0, FaceKeys.Count).Any(k => _covers[k] && FaceKeys.Names[k].StartsWith("Eye", StringComparison.Ordinal));
            FindSteps();
            FindMeters();
        }

        // Descoberta -------------------------------------------------------------------

        private void FindChannels() {
            // Só o que está declarado no avatar recebe valor de fora; o resto é conta interna do Animator.
            var declared = session.Params.All.Where(p => p.declared).ToList();
            foreach (var p in declared) if (Switches.Contains(p.name.Substring(p.name.LastIndexOf('/') + 1))) switches.Add(p);
            var byPath = new Dictionary<string, FaceChannel>();
            var tracked = declared.Where(p => Tail(p.name) != null).ToList();
            foreach (var p in tracked.Where(p => p.type == PType.Float)) Of(p.name).value = p;
            foreach (var p in tracked.Where(p => p.type != PType.Float)) {
                var path = p.name.TrimEnd("0123456789".ToCharArray());
                if (path.Length < p.name.Length && int.TryParse(p.name.Substring(path.Length), out var weight) && Mathf.IsPowerOfTwo(weight)) Of(path).bits.Add((p, weight));
                else if (p.name.EndsWith("Negative", StringComparison.Ordinal)) Of(p.name.Substring(0, p.name.Length - 8)).negative = p;
                else Of(p.name).value = p;
            }
            channels.Sort((a, b) => a.area.CompareTo(b.area));

            FaceChannel Of(string path) {
                if (byPath.TryGetValue(path, out var c)) return c;
                c = new FaceChannel { name = Tail(path) };
                c.from = FaceKeys.Formula(c.name);
                c.area = FaceKeys.AreaOf(c.name);
                byPath[path] = c;
                channels.Add(c);
                return c;
            }
        }

        private static string Tail(string name) {
            var at = name.LastIndexOf(Prefix, StringComparison.Ordinal);
            return at < 0 || at > 0 && name[at - 1] != '/' ? null : name.Substring(at + Prefix.Length);
        }

        private void FindMeshes() {
            var a = session.Avatar;
            var asked = new List<SkinnedMeshRenderer> { a.VisemeSkinnedMesh, a.customEyeLookSettings.eyelidsSkinnedMesh };
            if (a.faceTrackingMeshes != null) asked.AddRange(a.faceTrackingMeshes);
            foreach (var r in a.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                if (r.sharedMesh == null || r.sharedMesh.blendShapeCount == 0) continue;
                if (asked.Contains(r) || Enumerable.Range(0, r.sharedMesh.blendShapeCount).Count(i => FaceKeys.IsFaceShape(r.sharedMesh.GetBlendShapeName(i))) >= 5) meshes.Add(r);
            }
        }

        private void FindMapping() {
            var a = session.Avatar;
            if (!a.enableFaceTracking || a.faceTrackingMeshes == null) return;
            foreach (var mesh in a.faceTrackingMeshes) {
                if (mesh == null || mesh.sharedMesh == null) continue;
                foreach (var set in Sets(a)) {
                    if (set.faceTrackingBlendshapeNames == null || set.setWeight <= 0f) continue;
                    for (var k = 0; k < FaceKeys.Count && k < set.faceTrackingBlendshapeNames.Length; k++) {
                        var name = set.faceTrackingBlendshapeNames[k];
                        var index = string.IsNullOrEmpty(name) ? -1 : mesh.sharedMesh.GetBlendShapeIndex(name);
                        if (index < 0) continue;
                        var shape = _shapes.Find(s => s.mesh == mesh && s.index == index);
                        if (shape == null) _shapes.Add(shape = new Shape { mesh = mesh, index = index });
                        var by = set.faceTrackingBlendshapeMultipliers;
                        shape.from.Add((k, set.setWeight * (by != null && k < by.Length ? by[k] : 1f)));
                    }
                }
            }
        }

        /// <summary>Com nomes repetidos só o último conjunto começa valendo, como avisa o SDK.</summary>
        public static IEnumerable<Set> Sets(VRCAvatarDescriptor a) {
            var all = a.faceTrackingBlendshapesSetList;
            if (all == null) yield break;
            for (var i = 0; i < all.Count; i++) {
                var set = all[i];
                if (set == null) continue;
                var later = false;
                for (var j = i + 1; j < all.Count; j++) later |= all[j] != null && !string.IsNullOrEmpty(set.setName) && all[j].setName == set.setName;
                if (!later) yield return set;
            }
        }

        private bool Can(FaceStep s) => s.needs.All(any => any.Any(k => _covers[k]));

        private void FindSteps() {
            moves.AddRange(FaceSteps.Moves.Where(Can));
            cards.AddRange(FaceSteps.Cards.Where(Can));
            // Nenhum controle fica de fora da demonstração, nem os que o Forge não conhece.
            foreach (var c in channels) {
                if (c.from == null) moves.Add(new FaceStep { title = c.name, hold = 0.5f, face = new float[FaceKeys.Count], extra = c });
                else if (!moves.Any(m => m.needs.Any(any => any.Any(k => c.keys[k])))) {
                    var s = new FaceStep { title = c.name, hold = 0.5f, face = new float[FaceKeys.Count] };
                    for (var k = 0; k < FaceKeys.Count; k++) if (c.keys[k]) s.face[k] = 1f;
                    moves.Add(s);
                }
            }
        }

        private void FindMeters() {
            foreach (var c in channels) {
                paramMeters.Add(new FaceMeter {
                    name = c.name, area = c.area, signed = c.low < c.rest,
                    read = () => Around(c.Now, c.rest, c.low, c.high), text = () => c.Now.ToString("0.00")
                });
            }
            foreach (var mesh in meshes) {
                for (var i = 0; i < mesh.sharedMesh.blendShapeCount; i++) {
                    var k = i;
                    var name = mesh.sharedMesh.GetBlendShapeName(i);
                    if (!FaceKeys.IsFaceShape(name) && !_shapes.Any(s => s.mesh == mesh && s.index == k)) continue;
                    shapeMeters.Add(new FaceMeter {
                        name = name, shape = true, area = FaceKeys.AreaOf(name),
                        read = () => mesh != null ? mesh.GetBlendShapeWeight(k) * 0.01f : 0f, text = () => mesh != null ? mesh.GetBlendShapeWeight(k).ToString("0") : ""
                    });
                }
            }
            shapeMeters.Sort((a, b) => a.area != b.area ? a.area.CompareTo(b.area) : string.CompareOrdinal(a.name, b.name));
        }

        private static float Around(float v, float rest, float low, float high) {
            if (v >= rest) return high - rest < 1e-4f ? 0f : Mathf.Clamp01((v - rest) / (high - rest));
            return rest - low < 1e-4f ? 0f : -Mathf.Clamp01((rest - v) / (rest - low));
        }

        // Comando ----------------------------------------------------------------------

        /// <summary>Guarda como estava e liga o Face Tracking, como o programa de rastreio faz ao conectar.</summary>
        public void Begin() {
            if (_on) return;
            _on = true;
            _before.Clear();
            foreach (var p in switches) _before.Add((p, p.Value));
            foreach (var c in channels) foreach (var p in c.Params) _before.Add((p, p.Value));
            foreach (var p in switches) session.Params.Set(p, 1f, FaceDemo.Source);
            foreach (var s in _shapes) {
                s.under = s.mesh.GetBlendShapeWeight(s.index);
                s.wrote = float.NaN;
            }
            // Com o rastreio dos olhos ligado quem pisca é ele.
            session.Eyes.Tracked = HasEyes;
        }

        public void Apply(float[] face, FaceChannel extra = null, float amount = 0f) {
            if (!_on || !Alive) return;
            Array.Copy(face, _face, face.Length);
            foreach (var c in channels) c.Write(session.Params, c.from != null ? c.from(face) : c == extra ? amount : 0f);
            copy?.Wake();
        }

        /// <summary>Um controle só, ou uma chave só do descritor, com todo o resto em repouso.</summary>
        public void Solo(FaceChannel only, float value, int key) {
            if (!_on || !Alive) return;
            Array.Clear(_face, 0, _face.Length);
            if (key >= 0) _face[key] = 1f;
            foreach (var c in channels) c.Write(session.Params, c == only ? value : c.rest);
            copy?.Wake();
        }

        public bool MapsKey(int key) => _shapes.Any(s => s.from.Any(f => f.key == key));

        /// <summary>Depois da animação: as formas que o Avatar Descriptor liga direto ao rosto.</summary>
        public void LateApply() {
            if (!_on) return;
            foreach (var s in _shapes) {
                if (s.mesh == null) continue;
                var now = s.mesh.GetBlendShapeWeight(s.index);
                // Valor diferente do que escrevemos = uma animação passou por ele neste quadro.
                if (!Mathf.Approximately(now, s.wrote)) s.under = now;
                var add = 0f;
                foreach (var (key, weight) in s.from) add += _face[key] * weight * 100f;
                var goal = Mathf.Max(s.under, add);
                if (!Mathf.Approximately(now, goal)) s.mesh.SetBlendShapeWeight(s.index, goal);
                s.wrote = goal;
            }
        }

        /// <summary>Devolve parâmetros, formas e o piscar.</summary>
        public void End() {
            if (!_on) return;
            _on = false;
            if (!Alive) return;
            foreach (var (p, v) in _before) session.Params.Drive(p, v, FaceDemo.Source);
            foreach (var s in _shapes)
                if (s.mesh != null && Mathf.Approximately(s.mesh.GetBlendShapeWeight(s.index), s.wrote)) s.mesh.SetBlendShapeWeight(s.index, s.under);
            session.Eyes.Tracked = false;
            copy?.Wake();
        }

        // Lugar do rosto ---------------------------------------------------------------

        /// <summary>Centro do rosto e para onde ele aponta, no mundo.</summary>
        public void Where(out Vector3 at, out Quaternion turn, out float eye) => Where(session, out at, out turn, out eye);

        public static void Where(PlaySession session, out Vector3 at, out Quaternion turn, out float eye) {
            var root = session.Avatar.transform;
            var animator = session.Rig.animator;
            var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            eye = session.Body.EyeHeight;
            turn = head != null ? head.rotation * Quaternion.Inverse(session.HeadRest) : root.rotation;
            at = head != null ? head.position + turn * (session.EyesFromHead * (eye / session.Body.DefaultEyeHeight)) : root.position + root.up * eye;
        }
    }
}
