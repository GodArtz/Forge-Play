using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    public enum FaceIssue { Error, Warning, Note }

    public readonly struct FaceProblem {
        public readonly FaceIssue kind;
        public readonly string title, detail;
        public FaceProblem(FaceIssue kind, string title, string detail) { this.kind = kind; this.title = title; this.detail = detail; }
    }

    /// <summary>
    /// Leva cada controle do rosto ao extremo, um por vez, e mede o que mudou no avatar.
    /// Só entra na lista o que saiu de uma medida ou de uma leitura do próprio avatar.
    /// </summary>
    internal sealed class FaceScan {
        private const float Still = 0.5f, Moved = 1f, Patience = 0.4f, Longest = 1.2f, WeakWeight = 60f, WeakMm = 0.5f, Uneven = 2.5f, Turned = 1f;

        private readonly FaceRig _rig;
        private readonly List<FaceProblem> _found = new List<FaceProblem>();
        private readonly List<(SkinnedMeshRenderer mesh, int index, string name)> _shapes = new List<(SkinnedMeshRenderer, int, string)>();
        private readonly List<Transform> _eyes = new List<Transform>();
        private readonly HashSet<int> _used = new HashSet<int>();
        private readonly Dictionary<int, float> _size = new Dictionary<int, float>();
        private readonly Dictionary<SkinnedMeshRenderer, float> _scale = new Dictionary<SkinnedMeshRenderer, float>();
        private float[] _rest, _now, _last;
        private Quaternion[] _eyeRest;
        private float _change, _wait;

        public IReadOnlyList<FaceProblem> Found => _found;
        public int Tested { get; private set; }
        public int Total { get; private set; }
        public string Current { get; private set; }

        public FaceScan(FaceRig rig) {
            _rig = rig;
            foreach (var m in rig.meshes) for (var i = 0; i < m.sharedMesh.blendShapeCount; i++) _shapes.Add((m, i, m.sharedMesh.GetBlendShapeName(i)));
            var a = rig.session.Rig.animator;
            var look = rig.session.Avatar.customEyeLookSettings;
            foreach (var t in new[] { look.leftEye, look.rightEye, a.isHuman ? a.GetBoneTransform(HumanBodyBones.LeftEye) : null, a.isHuman ? a.GetBoneTransform(HumanBodyBones.RightEye) : null })
                if (t != null && !_eyes.Contains(t)) _eyes.Add(t);
            _rest = new float[_shapes.Count];
            _now = new float[_shapes.Count];
            _last = new float[_shapes.Count];
        }

        private void Add(FaceIssue kind, string title, string detail) => _found.Add(new FaceProblem(kind, title, detail));

        /// <summary>Um passo por quadro, depois da animação.</summary>
        public IEnumerator<bool> Run() {
            ReadAvatar();
            var keys = Enumerable.Range(0, FaceKeys.Count).Where(_rig.MapsKey).ToList();
            Total = _rig.channels.Count + keys.Count;
            _rig.Solo(null, 0f, -1);
            for (var s = Settle(null); s.MoveNext();) yield return true;
            Array.Copy(_now, _rest, _now.Length);
            _eyeRest = _eyes.Select(t => t.localRotation).ToArray();

            foreach (var c in _rig.channels) {
                Current = c.name;
                var moved = new List<string>();
                var any = false;
                foreach (var end in new[] { c.high, c.low }) {
                    if (Mathf.Approximately(end, c.rest)) continue;
                    _rig.Solo(c, end, -1);
                    for (var s = Settle(false); s.MoveNext();) yield return true;
                    any |= Measure(c.name, moved);
                    _rig.Solo(null, 0f, -1);
                    for (var s = Settle(true); s.MoveNext();) yield return true;
                    Stuck(c.name);
                }
                if (!any) Dead(c);
                Tested++;
            }
            foreach (var k in keys) {
                Current = FaceKeys.Names[k];
                _rig.Solo(null, 0f, k);
                for (var s = Settle(false); s.MoveNext();) yield return true;
                Measure(Current, new List<string>());
                _rig.Solo(null, 0f, -1);
                for (var s = Settle(true); s.MoveNext();) yield return true;
                Tested++;
            }
            Current = "tamanho dos movimentos";
            yield return true;
            Sizes();
            Pairs();
            Orphans();
            _found.Sort((a, b) => a.kind.CompareTo(b.kind));
            Current = null;
        }

        // Medida -----------------------------------------------------------------------

        private void Sample() {
            var t = _last;
            _last = _now;
            _now = t;
            _change = 0f;
            for (var i = 0; i < _now.Length; i++) {
                _now[i] = _shapes[i].mesh != null ? _shapes[i].mesh.GetBlendShapeWeight(_shapes[i].index) : 0f;
                _change = Mathf.Max(_change, Mathf.Abs(_now[i] - _last[i]));
            }
        }

        private float FromRest() {
            var far = 0f;
            for (var i = 0; i < _now.Length; i++) far = Mathf.Max(far, Mathf.Abs(_now[i] - _rest[i]));
            for (var i = 0; _eyeRest != null && i < _eyes.Count; i++) if (_eyes[i] != null) far = Mathf.Max(far, Quaternion.Angle(_eyes[i].localRotation, _eyeRest[i]));
            return far;
        }

        /// <summary>Espera o rosto parar. Quem não respondeu ganha mais tempo antes de ser dado como mudo.</summary>
        /// <param name="home">Voltando ao repouso; null na primeira vez.</param>
        private IEnumerator<bool> Settle(bool? home) {
            _wait = 0f;
            var calm = 0;
            // O valor escrito agora só chega ao rosto na animação do próximo quadro.
            yield return true;
            yield return true;
            while (_wait < Longest) {
                Sample();
                _wait += Time.deltaTime;
                calm = _change < Still ? calm + 1 : 0;
                if (calm >= 4 && _wait > (home == null ? Patience * 2f : home.Value ? 0.05f : FromRest() > Moved ? 0.08f : Patience) && (home != true || FromRest() < 2f)) yield break;
                yield return true;
            }
        }

        private bool Measure(string who, List<string> moved) {
            var any = false;
            float best = 0f;
            string bestName = null;
            for (var i = 0; i < _now.Length; i++) {
                var by = _now[i] - _rest[i];
                if (Mathf.Abs(by) <= Moved) continue;
                any = true;
                _used.Add(i);
                moved.Add(_shapes[i].name);
                if (by <= best) continue;
                best = by;
                bestName = _shapes[i].name;
            }
            if (any && best < WeakWeight && best > 0f) Add(FaceIssue.Warning, who + " responde fraco", $"No máximo, {bestName} chega a {best:0}%.");
            for (var i = 0; i < _eyes.Count; i++) if (_eyes[i] != null && Quaternion.Angle(_eyes[i].localRotation, _eyeRest[i]) > Turned) any = _eyesTurn = true;
            return any;
        }

        private bool _eyesTurn;

        private void Stuck(string who) {
            var left = new List<string>();
            for (var i = 0; i < _now.Length; i++) if (Mathf.Abs(_now[i] - _rest[i]) > 5f) left.Add($"{_shapes[i].name} {_now[i]:0}%");
            if (left.Count > 0) Add(FaceIssue.Warning, who + " não volta ao repouso", $"{Longest:0.0} s depois de zerar ainda sobra: {string.Join(", ", left)}.");
        }

        private void Dead(FaceChannel c) {
            var used = c.Params.Any(p => p.UsedByAnimator);
            Add(FaceIssue.Error, c.name + " não mexe em nada", used ? "Está no Animator, mas no extremo nenhum blendshape do rosto nem osso dos olhos mudou." + Similar(c.name) : "Está declarado no avatar, mas nenhuma camada do Animator usa este parâmetro.");
        }

        /// <summary>Formas da malha com o mesmo nome, que poderiam estar ligadas a este controle.</summary>
        private string Similar(string name) {
            var core = FaceKeys.Core(name.Replace("Raiser", "Shrug"), out _);
            var near = _shapes.Where(s => FaceKeys.Core(s.name.Replace("Raiser", "Shrug"), out _) == core).Select(s => s.name).ToList();
            return near.Count == 0 ? "" : $" Na malha existe {string.Join(", ", near)}.";
        }

        // Leitura ----------------------------------------------------------------------

        private void ReadAvatar() {
            var a = _rig.session.Avatar;
            if (!_rig.Any) Add(FaceIssue.Error, "Sem Face Tracking", _rig.Detail);
            if (_rig.ByParams && _rig.switches.Count == 0) Add(FaceIssue.Warning, "Sem EyeTrackingActive e LipTrackingActive", "O avatar não tem como saber que o rastreio foi ligado.");
            if (_rig.session.Rig.Suspended && _rig.copy == null) Add(FaceIssue.Warning, "Animator suspenso", "Os parâmetros não chegam ao rosto enquanto ele estiver suspenso.");
            if (!a.enableFaceTracking) return;
            var valid = a.faceTrackingMeshes?.Where(m => m != null && m.sharedMesh != null).ToList() ?? new List<SkinnedMeshRenderer>();
            if (valid.Count == 0) Add(FaceIssue.Error, "Descritor sem malha", "O Face Tracking do Avatar Descriptor está ligado, mas nenhuma malha válida foi escolhida.");
            var names = new HashSet<string>(valid.SelectMany(m => Enumerable.Range(0, m.sharedMesh.blendShapeCount).Select(i => m.sharedMesh.GetBlendShapeName(i))));
            var mapped = 0;
            foreach (var set in FaceRig.Sets(a)) {
                var list = set.faceTrackingBlendshapeNames;
                for (var i = 0; list != null && i < list.Length && i < FaceKeys.Count; i++) {
                    if (string.IsNullOrEmpty(list[i])) continue;
                    mapped++;
                    if (!names.Contains(list[i])) Add(FaceIssue.Error, $"{FaceKeys.Names[i]} aponta para o que não existe", $"O descritor pede o blendshape \"{list[i]}\", e nenhuma malha dele tem esse nome.");
                }
            }
            if (mapped == 0) Add(FaceIssue.Warning, "Descritor sem mapeamento", "O Face Tracking do Avatar Descriptor está ligado, mas nenhuma chave aponta para um blendshape.");
            var behaviors = a.faceTrackingParameterBehaviors?.Count ?? 0;
            if (behaviors > 0) Add(FaceIssue.Note, $"{behaviors} Parameter Behaviors não simulados", "O Forge ainda não executa esta parte do descritor: confira no jogo.");
        }

        /// <summary>Quanto a forma desloca o ponto que mais anda, em milímetros no mundo.</summary>
        private float Size(int i) {
            if (_size.TryGetValue(i, out var known)) return known;
            var (r, index, _) = _shapes[i];
            var mesh = r.sharedMesh;
            if (!_scale.TryGetValue(r, out var scale)) {
                var bones = r.bones;
                var poses = mesh.bindposes;
                scale = bones.Length > 0 && poses.Length > 0 && bones[0] != null ? (bones[0].localToWorldMatrix * poses[0]).lossyScale.x : r.transform.lossyScale.x;
                _scale[r] = scale = Mathf.Abs(scale);
            }
            var by = new Vector3[mesh.vertexCount];
            mesh.GetBlendShapeFrameVertices(index, mesh.GetBlendShapeFrameCount(index) - 1, by, null, null);
            var most = 0f;
            foreach (var v in by) most = Mathf.Max(most, v.sqrMagnitude);
            return _size[i] = Mathf.Sqrt(most) * scale * 1000f;
        }

        private void Sizes() {
            var empty = new List<string>();
            foreach (var i in _used) {
                if (!FaceKeys.IsFaceShape(_shapes[i].name)) continue;
                var mm = Size(i);
                if (mm < 0.001f) empty.Add(_shapes[i].name);
                else if (mm < WeakMm) Add(FaceIssue.Warning, _shapes[i].name + " quase não aparece", $"No máximo, move {mm:0.00} mm.");
            }
            if (empty.Count == 0) return;
            var eyes = empty.Where(n => FaceKeys.AreaOf(n) == FaceArea.Eyes).ToList();
            var others = empty.Except(eyes).ToList();
            if (eyes.Count > 0 && _eyesTurn) Add(FaceIssue.Note, $"{eyes.Count} blendshapes de olho vazios", string.Join(", ", eyes) + ". Não movem nenhum ponto, mas os ossos dos olhos giram no lugar deles.");
            else others.AddRange(eyes);
            if (others.Count > 0) Add(FaceIssue.Error, others.Count == 1 ? others[0] + " está vazio" : $"{others.Count} blendshapes vazios", string.Join(", ", others) + ". O valor chega a 100%, mas nenhum ponto da malha se move.");
        }

        /// <summary>Lados que faltam, e lados com força muito diferente.</summary>
        private void Pairs() {
            var sides = new Dictionary<string, (int left, int right)>();
            for (var i = 0; i < _shapes.Count; i++) {
                var core = FaceKeys.Core(_shapes[i].name, out var side);
                if (side == null || !FaceKeys.IsFaceShape(_shapes[i].name)) continue;
                var key = _shapes[i].mesh.GetInstanceID() + core;
                if (!sides.TryGetValue(key, out var pair)) pair = (-1, -1);
                sides[key] = side == "left" ? (i, pair.right) : (pair.left, i);
            }
            foreach (var (left, right) in sides.Values) {
                if (left < 0 || right < 0) {
                    var has = _shapes[left < 0 ? right : left].name;
                    Add(FaceIssue.Error, has + " não tem o outro lado", $"Falta na malha o blendshape {(left < 0 ? "esquerdo" : "direito")}: a expressão sai torta.");
                    continue;
                }
                if (!_used.Contains(left) || !_used.Contains(right)) continue;
                float a = Size(left), b = Size(right), big = Mathf.Max(a, b), small = Mathf.Min(a, b);
                if (small > 0.001f && big > small * Uneven) Add(FaceIssue.Warning, $"{_shapes[left].name} e {_shapes[right].name} com forças diferentes", $"Um lado move {a:0.0} mm e o outro {b:0.0} mm.");
            }
        }

        private void Orphans() {
            var idle = Enumerable.Range(0, _shapes.Count).Where(i => !_used.Contains(i) && FaceKeys.IsFaceShape(_shapes[i].name) && Size(i) >= 0.001f).Select(i => _shapes[i].name).Distinct().ToList();
            if (idle.Count > 0) Add(FaceIssue.Note, idle.Count == 1 ? "1 blendshape de rosto sem uso" : $"{idle.Count} blendshapes de rosto sem uso", string.Join(", ", idle) + ". Existem na malha, mas nenhum controle do Face Tracking chegou a movê-los.");
        }
    }
}
