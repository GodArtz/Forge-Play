using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Pose manual de um corpo, o do avatar em teste ou o de uma cópia: segura ossos no ângulo escolhido, por cima da animação, só durante o teste.
    /// Soltar um osso o devolve à animação, que continua por baixo. A conta é do <see cref="PoseBody"/>; aqui ficam o que está preso, o desfazer e a transição.
    /// </summary>
    public sealed class PoseEditor {
        private struct Hold { public Quaternion from; public Vector3 turn; public Quaternion Value => from * Quaternion.Euler(turn); }

        /// <summary>Tudo o que a pose manual muda. Nunca é alterado depois de guardado no desfazer.</summary>
        private sealed class State {
            public Dictionary<HumanBodyBones, Hold> held = new Dictionary<HumanBodyBones, Hold>();
            /// <summary>Posição guardada que está por baixo dos ossos manuais, ou null.</summary>
            public Dictionary<HumanBodyBones, Quaternion> under;
            public Vector3? hips;
            public bool Empty => held.Count == 0 && under == null && hips == null;
            public State Copy() => new State { held = new Dictionary<HumanBodyBones, Hold>(held), under = under, hips = hips };
        }

        private const int MaxUndo = 100;
        /// <summary>Mudanças seguidas no mesmo osso contam como uma só ao desfazer.</summary>
        private const float SameEdit = 0.6f;
        private const float Ease = 13f, EaseDrag = 32f;

        /// <summary>Ossos que dá para mexer, com o nome mostrado. Olhos e boca têm controles próprios.</summary>
        public static readonly IReadOnlyList<(HumanBodyBones bone, string name)> Names = MakeNames();

        private readonly PlaySession _session;
        private readonly FixedCopy _copy;
        private readonly Animator _animator;
        private readonly Dictionary<HumanBodyBones, Transform> _bones = new Dictionary<HumanBodyBones, Transform>();
        private readonly List<State> _undo = new List<State>(), _redo = new List<State>();
        private readonly Dictionary<HumanBodyBones, Quaternion> _shown = new Dictionary<HumanBodyBones, Quaternion>(), _below = new Dictionary<HumanBodyBones, Quaternion>();
        private readonly Transform _hips;
        private State _state = new State(), _start;
        private Vector3? _shownHips;
        private Vector3 _belowHips;
        private PoseBody _body;
        private PoseSculptor _sculptor;
        private HumanBodyBones _last = HumanBodyBones.LastBone;
        private float _lastTime;
        private bool _dragging;

        /// <summary>Osso escolhido, ou LastBone.</summary>
        public HumanBodyBones Selected { get; private set; } = HumanBodyBones.LastBone;
        public bool Active => !_state.Empty;
        public int Count => _state.held.Count;
        public IEnumerable<HumanBodyBones> Held => _state.held.Keys;
        public IReadOnlyDictionary<HumanBodyBones, Transform> Bones => _bones;
        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;
        /// <summary>A prévia que tocava foi pausada pela edição.</summary>
        public bool PausedClip { get; private set; }
        /// <summary>Segurando ossos ou ainda voltando à animação.</summary>
        internal bool Working => Active || _shown.Count > 0 || _shownHips != null;
        /// <summary>Todos os ossos já chegaram aonde iam.</summary>
        internal bool Settled { get; private set; } = true;
        internal Animator Animator => _animator;
        /// <summary>O que o aviso amarelo diz, ou null.</summary>
        internal string Notice => !Active ? null : _state.under != null ? "pose manual: " + (Ready ?? "posição guardada") + (Count > 0 ? $" e {Count} ossos" : "") : Count == 1 ? "pose manual: 1 osso" : $"pose manual: {Count} ossos";

        internal PoseEditor(PlaySession session, FixedCopy copy = null) {
            _session = session;
            _copy = copy;
            var a = _animator = session.Rig.animator;
            if (!a.isHuman) return;
            foreach (var (bone, _) in Names) {
                var t = a.GetBoneTransform(bone);
                if (t != null) _bones[bone] = t;
            }
            _bones.TryGetValue(HumanBodyBones.Hips, out _hips);
        }

        public static string NameOf(HumanBodyBones bone) {
            foreach (var n in Names) if (n.bone == bone) return n.name;
            return bone.ToString();
        }

        public static bool IsFinger(HumanBodyBones b) => b >= HumanBodyBones.LeftThumbProximal && b <= HumanBodyBones.RightLittleDistal;
        /// <summary>Arrastar este osso leva o membro inteiro.</summary>
        public static bool IsEnd(HumanBodyBones b) => b == HumanBodyBones.LeftHand || b == HumanBodyBones.RightHand || b == HumanBodyBones.LeftFoot || b == HumanBodyBones.RightFoot;

        public bool Holds(HumanBodyBones bone) => _state.held.ContainsKey(bone) || _state.under != null;

        public void Select(HumanBodyBones bone) { if (bone == HumanBodyBones.LastBone || _bones.ContainsKey(bone)) Selected = bone; }

        /// <summary>Giro em graus a partir de onde o osso estava quando foi pego.</summary>
        public Vector3 TurnOf(HumanBodyBones bone) => _state.held.TryGetValue(bone, out var h) ? h.turn : Vector3.zero;

        // Mexer ----------------------------------------------------------------------

        internal PoseBody Body => _body ??= new PoseBody(_animator);

        /// <summary>Onde o osso deve estar, sem esperar a transição.</summary>
        private Quaternion Goal(HumanBodyBones b, Transform t) =>
            _state.held.TryGetValue(b, out var h) ? h.Value : _state.under != null && _state.under.TryGetValue(b, out var u) ? u : _below.TryGetValue(b, out var q) && _shown.ContainsKey(b) ? q : t.localRotation;

        private void Load() {
            Body.Both = PoseDesk.Live;
            var eye = _session.Walk?.View.Camera;
            Body.Toward = eye != null ? Quaternion.Inverse(_animator.transform.rotation) * -eye.transform.forward : Vector3.zero;
            Body.Load(b => _bones.TryGetValue(b, out var t) ? Goal(b, t) : _animator.GetBoneTransform(b).localRotation, _state.hips ?? (_shownHips != null ? _belowHips : _hips.localPosition));
        }

        private void Before(HumanBodyBones bone) {
            if (_dragging) return;
            if (bone != _last || Time.unscaledTime - _lastTime > SameEdit) {
                Record();
                _start = _state;
                Load();
            }
            _last = bone;
            _lastTime = Time.unscaledTime;
            Hush();
        }

        /// <summary>O movimento que toca para enquanto se mexe nos ossos.</summary>
        private void Hush() {
            if (_copy != null) { PausedClip = _copy.Looping; return; }
            var c = _session.Clips;
            if (c == null || !c.TakesBody || c.Paused) return;
            c.SetPaused(true);
            PausedClip = true;
        }

        /// <summary>Um gesto do mouse vale por um desfazer só. Entre os dois, cada mudança parte da pose do começo.</summary>
        internal void Grab(HumanBodyBones bone) {
            _last = HumanBodyBones.LastBone;
            Before(bone);
            _dragging = true;
        }

        internal void Drop() {
            if (!_dragging) return;
            _dragging = false;
            _last = HumanBodyBones.LastBone;
            // Um clique que não mexeu em nada não ocupa um desfazer.
            if (ReferenceEquals(_state, _start) && _undo.Count > 0) _undo.RemoveAt(_undo.Count - 1);
        }

        /// <summary>Guarda o resultado da conta: quem mudou passa a ser osso manual.</summary>
        private void Take(HumanBodyBones exact = HumanBodyBones.LastBone, Vector3 degrees = default, bool both = true) {
            var changed = Body.Changed().ToList();
            if (both && PoseDesk.Live) {
                var sides = new HashSet<HumanBodyBones>(changed.Select(c => c.bone).Where(PoseBody.IsSide));
                // No quadril os dois pés se mexem por conta própria; espelhar um no outro os tiraria do chão.
                if (sides.Count > 0 && !sides.Any(b => sides.Contains(PoseBody.Other(b)))) {
                    Body.Mirror(sides);
                    changed = Body.Changed().ToList();
                }
            }
            var next = _start.Copy();
            foreach (var (bone, local) in changed) {
                if (!_bones.ContainsKey(bone)) continue;
                if (!next.held.TryGetValue(bone, out var h)) h.from = Body.StartLocal(bone);
                h.turn = bone == exact && Quaternion.Angle(h.from * Quaternion.Euler(degrees), local) < 0.1f ? degrees : Signed((Quaternion.Inverse(h.from) * local).eulerAngles);
                next.held[bone] = h;
            }
            if (Body.MovedHips) next.hips = Body.HipsLocal;
            _state = next;
        }

        private static Vector3 Signed(Vector3 e) => new Vector3(Mathf.DeltaAngle(0f, e.x), Mathf.DeltaAngle(0f, e.y), Mathf.DeltaAngle(0f, e.z));

        /// <summary>Giro nos eixos do osso, a partir de onde ele foi pego.</summary>
        public void Turn(HumanBodyBones bone, Vector3 degrees) {
            if (!_bones.ContainsKey(bone)) return;
            Before(bone);
            var from = _start.held.TryGetValue(bone, out var h) ? h.from : Body.StartLocal(bone);
            var local = from * Quaternion.Euler(degrees);
            var world = Body.StartWorld(bone);
            (world * Quaternion.Inverse(Body.StartLocal(bone)) * local * Quaternion.Inverse(world)).ToAngleAxis(out var angle, out var axis);
            if (angle > 180f) angle -= 360f;
            if (float.IsInfinity(axis.x) || Mathf.Abs(angle) < 0.001f) { axis = Vector3.up; angle = 0f; }
            Body.Turn(bone, axis, angle, PoseDesk.Follow, PoseDesk.Limits);
            Take(bone, degrees);
        }

        /// <summary>Giro em volta de um eixo do mundo, desde o começo do gesto.</summary>
        /// <returns>Quantos graus a articulação deixou.</returns>
        internal float Spin(HumanBodyBones bone, Vector3 axis, float degrees) {
            Before(bone);
            var done = Body.Turn(bone, Quaternion.Inverse(_animator.transform.rotation) * axis, degrees, PoseDesk.Follow, PoseDesk.Limits);
            Take();
            return done;
        }

        /// <summary>Leva a mão, o pé ou o quadril a um ponto do mundo.</summary>
        internal void Drag(HumanBodyBones bone, Vector3 goal) {
            Before(bone);
            Body.Drag(bone, _animator.transform.InverseTransformPoint(goal), PoseDesk.Follow, PoseDesk.Limits);
            Take();
        }

        /// <summary>Copia braço, perna e dedos de um lado para o outro.</summary>
        public void Mirror(bool fromLeft) {
            if (_bones.Count == 0) return;
            _last = HumanBodyBones.LastBone;
            _lastTime = float.NegativeInfinity;
            Before(HumanBodyBones.LastBone);
            Body.Again();
            Body.Mirror(Body.Side(fromLeft));
            _last = HumanBodyBones.LastBone;
            Take();
        }

        /// <summary>Deixa a pose solta e natural sem trocá-la, com a força da mesa: defeitos, equilíbrio, coluna, braços e dedos.</summary>
        /// <returns>O que foi corrigido, em uma linha.</returns>
        public string Fix() {
            if (_bones.Count == 0) return "Este avatar não é humanoide";
            _last = HumanBodyBones.LastBone;
            _lastTime = float.NegativeInfinity;
            var camera = _copy == null ? _session.Walk?.View.Camera : null;
            var had = _undo.Count;
            Before(HumanBodyBones.LastBone);
            var said = Body.Fix(new HashSet<HumanBodyBones>(_state.held.Keys), b => _below.TryGetValue(b, out var q) && _shown.ContainsKey(b) ? q : _animator.GetBoneTransform(b).localRotation, BelowHips, camera != null ? _animator.transform.InverseTransformPoint(camera.transform.position) : (Vector3?)null, null, PoseDesk.Power);
            _last = HumanBodyBones.LastBone;
            if (said.Count == 0) {
                if (_undo.Count > had) _undo.RemoveAt(_undo.Count - 1);
                return "Nada para corrigir: a pose está boa";
            }
            Take(HumanBodyBones.LastBone, default, false);
            return "Corrigido: " + string.Join("; ", said);
        }

        // Posições guardadas -----------------------------------------------------------

        internal PoseShot Shoot() {
            var shot = new PoseShot { rig = _animator.avatar, hips = _state.hips ?? (_shownHips != null ? _belowHips : _hips.localPosition) };
            foreach (var b in _bones) shot.turns[b.Key] = Goal(b.Key, b.Value);
            return shot;
        }

        /// <summary>O corpo inteiro vai para a posição guardada, com transição.</summary>
        internal void Show(PoseShot shot) {
            Record();
            Hush();
            _state = new State { under = shot.turns, hips = shot.hips };
        }

        private PoseShot _ready;
        private string _readyName;
        /// <summary>A pose pronta em que este corpo está, ou null.</summary>
        public string Ready => _ready != null && _state.under == _ready.turns ? _readyName : null;

        /// <summary>Uma pose pronta do Modo foto, montada para este corpo: a mão na cintura chega à cintura dele.</summary>
        public void Strike(string name) {
            var recipe = Array.Find(PoseBook.All, r => r.name == name);
            if (recipe == null || _bones.Count == 0) return;
            _sculptor ??= new PoseSculptor(_animator, _session.EyesFromHead * (_session.Body.EyeHeight / _session.Body.DefaultEyeHeight));
            Show(_ready = _sculptor.Shot(recipe));
            _readyName = name;
        }

        internal bool Shows(PoseShot shot) => _state.under == shot.turns && _state.held.Count == 0;

        // Soltar, desfazer ---------------------------------------------------------------

        public void Release(HumanBodyBones bone) {
            if (!Holds(bone)) return;
            Record();
            _state = _state.Copy();
            _state.held.Remove(bone);
            if (_state.under != null) {
                _state.under = new Dictionary<HumanBodyBones, Quaternion>(_state.under);
                _state.under.Remove(bone);
                if (_state.under.Count == 0) _state.under = null;
            }
            if (bone == HumanBodyBones.Hips) _state.hips = null;
        }

        /// <summary>Todos os ossos voltam à animação. Dá para desfazer.</summary>
        public void ReleaseAll() {
            PausedClip = false;
            _dragging = false;
            if (!Active) return;
            Record();
            _state = new State();
        }

        public void Undo() => Swap(_undo, _redo);
        public void Redo() => Swap(_redo, _undo);

        private void Swap(List<State> from, List<State> to) {
            if (from.Count == 0 || _dragging) return;
            to.Add(_state);
            _state = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            _last = HumanBodyBones.LastBone;
            if (_copy != null) PausedClip = Active && _copy.Looping;
        }

        private void Record() {
            if (_undo.Count >= MaxUndo) _undo.RemoveAt(0);
            _undo.Add(_state);
            _redo.Clear();
            _last = HumanBodyBones.LastBone;
        }

        // Quadro ---------------------------------------------------------------------------

        /// <summary>O giro que a animação deu ao osso, sem a pose manual.</summary>
        internal Quaternion Below(Transform t) {
            foreach (var b in _bones) if (b.Value == t) return _shown.ContainsKey(b.Key) && _below.TryGetValue(b.Key, out var q) ? q : t.localRotation;
            return t.localRotation;
        }

        internal Vector3 BelowHips => _shownHips != null ? _belowHips : _hips.localPosition;

        /// <summary>Depois da animação, que todo quadro devolve os ossos ao lugar.</summary>
        internal void LateTick(float dt) {
            if (_copy == null && PausedClip && (!_session.Clips.Active || !_session.Clips.Paused)) PausedClip = false;
            if (!Working) { Settled = true; return; }
            var soft = 1f - Mathf.Exp(-dt * (_dragging ? EaseDrag : Ease));
            var far = 0f;
            foreach (var kv in _bones) {
                var b = kv.Key;
                var t = kv.Value;
                if (t == null) continue;
                var below = t.localRotation;
                _below[b] = below;
                var has = _state.held.TryGetValue(b, out var h);
                var goal = has ? h.Value : below;
                if (!has && _state.under != null && _state.under.TryGetValue(b, out var u)) { goal = u; has = true; }
                var showing = _shown.TryGetValue(b, out var q);
                if (!has && !showing) continue;
                q = Quaternion.Slerp(showing ? q : below, goal, soft);
                var left = Quaternion.Angle(q, goal);
                far = Mathf.Max(far, left);
                if (!has && left < 0.2f) { _shown.Remove(b); q = below; } else _shown[b] = q;
                t.localRotation = q;
            }
            if (_hips != null && (_state.hips != null || _shownHips != null)) {
                _belowHips = _hips.localPosition;
                var goal = _state.hips ?? _belowHips;
                var at = Vector3.Lerp(_shownHips ?? _belowHips, goal, soft);
                var near = (at - goal).sqrMagnitude < 1e-6f * _belowHips.sqrMagnitude;
                _shownHips = _state.hips == null && near ? (Vector3?)null : at;
                _hips.localPosition = _shownHips ?? _belowHips;
                if (!near) far = 90f;
            }
            Settled = far < 0.5f;
        }

        internal void Dispose() {
            _body?.Dispose();
            _body = null;
            _sculptor?.Dispose();
            _sculptor = null;
        }

        private static List<(HumanBodyBones, string)> MakeNames() {
            var all = new List<(HumanBodyBones, string)> {
                (HumanBodyBones.Hips, "Quadril"), (HumanBodyBones.Spine, "Coluna"), (HumanBodyBones.Chest, "Peito"), (HumanBodyBones.UpperChest, "Peito alto"),
                (HumanBodyBones.Neck, "Pescoço"), (HumanBodyBones.Head, "Cabeça")
            };
            void Pair(HumanBodyBones left, HumanBodyBones right, string name) {
                all.Add((left, name + " E"));
                all.Add((right, name + " D"));
            }
            Pair(HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, "Ombro");
            Pair(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, "Braço");
            Pair(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, "Antebraço");
            Pair(HumanBodyBones.LeftHand, HumanBodyBones.RightHand, "Mão");
            Pair(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, "Coxa");
            Pair(HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, "Canela");
            Pair(HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, "Pé");
            Pair(HumanBodyBones.LeftToes, HumanBodyBones.RightToes, "Dedos do pé");
            var fingers = new[] { "Polegar", "Indicador", "Médio", "Anelar", "Mínimo" };
            for (var side = 0; side < 2; side++)
                for (var f = 0; f < fingers.Length; f++)
                    for (var k = 0; k < 3; k++)
                        all.Add(((HumanBodyBones)((int)(side == 0 ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal) + f * 3 + k), $"{fingers[f]} {k + 1} {(side == 0 ? "E" : "D")}"));
            return all;
        }
    }
}
