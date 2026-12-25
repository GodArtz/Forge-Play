using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using Object = UnityEngine.Object;
using T = UnityEngine.AnimatorControllerParameterType;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O avatar como outro jogador o vê: uma cópia ao lado que só recebe o que a rede leva, com atraso.
    /// Regras de creators.vrchat.com/avatars/animator-parameters: o que anda junto do corpo (IK) vai 10 vezes por segundo,
    /// o resto de 1 a 10; decimais têm 8 bits e chegam suavizados; inteiros e bools mudam de uma vez.
    /// </summary>
    public sealed class RemoteCopy : IDisposable {
        public readonly struct Network {
            public readonly string name;
            /// <summary>Atraso da chegada, e intervalo entre envios dos parâmetros do avatar.</summary>
            public readonly float delay, period;
            public Network(string name, float delay, float period) { this.name = name; this.delay = delay; this.period = period; }
        }

        public static readonly Network[] Networks = {
            new Network("Rede boa", 0.2f, 0.1f), new Network("Rede média", 0.5f, 0.4f), new Network("Rede ruim", 1f, 1f)
        };

        private const string Source = "Rede";
        private const float BodyPeriod = 0.1f, Steps = 127f;

        // Sentar já ajusta InStation, e a altura ajusta os parâmetros de escala.
        private static readonly string[] Body = {
            BuiltinParams.GestureLeft, BuiltinParams.GestureRight, BuiltinParams.AngularY, BuiltinParams.VelocityX, BuiltinParams.VelocityY,
            BuiltinParams.VelocityZ, BuiltinParams.VelocityMagnitude, BuiltinParams.Upright, BuiltinParams.Grounded, BuiltinParams.Seated,
            BuiltinParams.Afk, BuiltinParams.VRMode, BuiltinParams.Viseme, BuiltinParams.Voice
        };
        private static readonly string[] Slow = {
            BuiltinParams.GestureLeftWeight, BuiltinParams.GestureRightWeight, BuiltinParams.TrackingType, BuiltinParams.MuteSelf, BuiltinParams.Earmuffs
        };

        private sealed class Wire { public ForgeParam from, to; public bool body, rounded; public bool Smooth => from.type == T.Float; }

        private sealed class Packet {
            public float time, eye;
            public float[] values;
            public Vector3 position;
            public Quaternion rotation, head, neck;
            /// <summary>Braços levados pelo mouse, ou null.</summary>
            public Quaternion[] arms;
            public bool look;
        }

        private readonly PlaySession _owner, _session;
        private readonly GameObject _root;
        private readonly List<Wire> _wires = new List<Wire>();
        private readonly List<Packet> _packets = new List<Packet>();
        private readonly List<ForgeParam> _contacts = new List<ForgeParam>();
        private readonly List<(float time, ForgeParam to, float value)> _touches = new List<(float, ForgeParam, float)>();
        private readonly HashSet<ForgeParam> _touched = new HashSet<ForgeParam>();
        private readonly Vector3 _offset;
        private readonly Transform[] _mine, _theirs;
        private readonly VRCPhysBoneBase[] _myBones, _theirBones;
        private readonly PhysBoneManager.Grab[] _grabs;
        private readonly AudioSource[] _myAudio, _theirAudio;
        private readonly bool[] _muted;
        private readonly Transform _head, _neck, _ownerHead, _ownerNeck;
        private readonly Transform[] _arms, _ownerArms;
        private Packet _last;
        private float _clock, _nextBody, _nextSlow;
        private bool _listen;

        public Network Quality { get; set; } = Networks[0];
        public VRCAvatarDescriptor Avatar => _session.Avatar;
        public ParamStore Params => _session.Params;

        /// <summary>Quem está vendo é seu amigo.</summary>
        public bool Friend {
            get => Params.Get(BuiltinParams.IsOnFriendsList) != 0f;
            set => Params.Set(BuiltinParams.IsOnFriendsList, value ? 1f : 0f, "Janela");
        }

        /// <summary>Toca o som da cópia no lugar do seu.</summary>
        public bool Listen {
            get => _listen;
            set {
                _listen = value;
                for (var i = 0; i < _myAudio.Length; i++) if (_myAudio[i] != null) _myAudio[i].mute = _muted[i] || value;
                for (var i = 0; i < _theirAudio.Length; i++) if (_theirAudio[i] != null) _theirAudio[i].mute = !value || i < _muted.Length && _muted[i];
            }
        }

        internal RemoteCopy(PlaySession owner) {
            _owner = owner;
            var source = owner.Avatar;
            _offset = source.transform.right * Mathf.Max(0.7f, owner.Body.EyeHeight * 1.1f);
            _myAudio = source.GetComponentsInChildren<AudioSource>(true);
            _muted = _myAudio.Select(a => a.mute).ToArray();

            // Nasce desligada: nada nela pode acordar antes de estar limpa.
            _root = new GameObject("[GodArtz Forge Outros]");
            _root.SetActive(false);
            var copy = Object.Instantiate(source.gameObject, _root.transform);
            copy.name = source.name + " (visto pelos outros)";
            StandardColliders.RemoveFrom(copy.transform);
            var all = source.GetComponentsInChildren<Transform>(true).Where(t => t.name != "[GodArtz Forge Colisores]").ToArray();
            _mine = all;
            _theirs = copy.GetComponentsInChildren<Transform>(true);
            if (_mine.Length != _theirs.Length) { _mine = Array.Empty<Transform>(); _theirs = Array.Empty<Transform>(); }
            owner.RestoreCopy(copy);
            copy.SetActive(true);
            copy.transform.SetPositionAndRotation(source.transform.position + _offset, source.transform.rotation);

            // A cópia fica noutro lugar: quem a tocaria toca o original, e o resultado é repassado.
            foreach (var c in copy.GetComponentsInChildren<ContactBase>(true)) Object.DestroyImmediate(c);
            foreach (var c in copy.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var c in copy.GetComponentsInChildren<AudioListener>(true)) c.enabled = false;
            _myBones = source.GetComponentsInChildren<VRCPhysBoneBase>(true);
            _theirBones = copy.GetComponentsInChildren<VRCPhysBoneBase>(true);
            _grabs = new PhysBoneManager.Grab[_theirBones.Length];
            _theirAudio = copy.GetComponentsInChildren<AudioSource>(true);
            _root.SetActive(true);

            try {
                _session = PlaySession.BeginRemote(copy.GetComponent<VRCAvatarDescriptor>(), StartWith);
            } catch {
                Object.Destroy(_root);
                throw;
            }
            Connect();
            var human = owner.Rig.animator.isHuman;
            if (human) {
                _ownerHead = owner.Rig.animator.GetBoneTransform(HumanBodyBones.Head);
                _ownerNeck = owner.Rig.animator.GetBoneTransform(HumanBodyBones.Neck);
                _head = _session.Rig.animator.GetBoneTransform(HumanBodyBones.Head);
                _neck = _session.Rig.animator.GetBoneTransform(HumanBodyBones.Neck);
            }
            if (human) {
                _ownerArms = HandReach.Bones(owner.Rig.animator);
                _arms = HandReach.Bones(_session.Rig.animator);
            }
            Listen = false;
        }

        /// <summary>Quem entra na sala recebe os valores sincronizados de agora; o resto começa no padrão.</summary>
        private void StartWith(ParamStore theirs) {
            foreach (var p in _owner.Params.All) {
                var t = theirs.Find(p.name);
                if (t == null || !(p.declared && p.synced || Array.IndexOf(Body, p.name) >= 0 || Array.IndexOf(Slow, p.name) >= 0)) continue;
                t.value = p.builtin ? p.Value : Round(p, p.Value);
            }
            theirs.Find(BuiltinParams.IsLocal).value = 0f;
        }

        private void Connect() {
            var used = new HashSet<string>();
            void Add(ForgeParam p, bool body, bool rounded) {
                if (p != null && used.Add(p.name)) _wires.Add(new Wire { from = p, to = Params.FindOrAdd(p.name, p.type), body = body, rounded = rounded });
            }
            foreach (var n in Body) Add(_owner.Params.Find(n), true, false);
            foreach (var n in Slow) Add(_owner.Params.Find(n), false, false);
            foreach (var p in _owner.Params.All) if (!p.builtin && p.declared && p.synced) Add(p, false, true);
            // Cada jogador calcula os contatos por conta própria e chega ao mesmo resultado, sem passar pela rede.
            // Vai cada mudança, e não uma amostra: um contato On Enter dura um quadro só.
            foreach (var n in _owner.ContactParams) {
                var p = _owner.Params.Find(n);
                if (p == null) continue;
                _contacts.Add(p);
                p.Changed += OnContact;
                OnContact(p);
            }
        }

        private void OnContact(ForgeParam p) => _touches.Add((_clock, Params.FindOrAdd(p.name, p.type), p.Value));

        private void ReceiveContacts(float now) {
            _touched.Clear();
            for (var i = 0; i < _touches.Count && _touches[i].time <= now; i++) {
                // Ligou e desligou no mesmo quadro: o segundo espera o próximo, senão o Animator não vê nada.
                if (!_touched.Add(_touches[i].to)) continue;
                Params.Set(_touches[i].to, _touches[i].value, "Contato");
                _touches.RemoveAt(i--);
            }
        }

        /// <summary>O que um número vira ao passar pela rede.</summary>
        private static float Round(ForgeParam p, float v) {
            v = p.ClampToSync(v);
            return p.type == T.Float ? Mathf.Round(v * Steps) / Steps : v;
        }

        /// <summary>Depois que o original terminou o quadro.</summary>
        internal void Send(float dt) {
            _clock += dt;
            if (_clock < _nextBody) return;
            _nextBody = _clock + BodyPeriod;
            var slow = _clock >= _nextSlow;
            if (slow) _nextSlow = _clock + Quality.period - BodyPeriod * 0.5f;
            var before = _packets.Count > 0 ? _packets[_packets.Count - 1] : null;
            var t = _owner.Avatar.transform;
            var p = new Packet {
                time = _clock, eye = _owner.Body.EyeHeight, position = t.position, rotation = t.rotation, values = new float[_wires.Count],
                look = _owner.Walk != null && _ownerHead != null && _owner.Clips.Weight <= 0f,
                head = _ownerHead != null ? _ownerHead.localRotation : Quaternion.identity,
                neck = _ownerNeck != null ? _ownerNeck.localRotation : Quaternion.identity,
                arms = _ownerArms != null && _owner.Walk != null && _owner.Walk.Hands.Visible ? Array.ConvertAll(_ownerArms, b => b.localRotation) : null
            };
            for (var i = 0; i < _wires.Count; i++) {
                var w = _wires[i];
                p.values[i] = !w.body && !slow && before != null ? before.values[i] : w.rounded ? Round(w.from, w.from.Value) : w.from.Value;
            }
            _packets.Add(p);
        }

        internal void Tick(float dt) {
            Receive();
            _session.Tick(dt);
        }

        private Packet _a, _b;
        private float _mix;

        private void Receive() {
            var now = _clock - Quality.delay;
            ReceiveContacts(now);
            while (_packets.Count > 1 && _packets[1].time <= now) _packets.RemoveAt(0);
            if (_packets.Count == 0 || _packets[0].time > now) return;
            _a = _packets[0];
            _b = _packets.Count > 1 ? _packets[1] : _a;
            _mix = _b == _a ? 0f : Mathf.InverseLerp(_a.time, _b.time, now);
            var fresh = _a != _last;
            _last = _a;
            for (var i = 0; i < _wires.Count; i++) {
                var w = _wires[i];
                if (w.Smooth) Params.Set(w.to, Mathf.Lerp(_a.values[i], _b.values[i], _mix), Source);
                else if (fresh) Params.Set(w.to, _a.values[i], Source);
            }
            if (!Mathf.Approximately(_session.Body.EyeHeight, _a.eye)) _session.Body.SetEyeHeight(_a.eye);
            Avatar.transform.SetPositionAndRotation(Vector3.Lerp(_a.position, _b.position, _mix) + _offset, Quaternion.Slerp(_a.rotation, _b.rotation, _mix));
        }

        internal void LateTick(float dt) {
            if (_a != null && _a.look && _b.look) {
                if (_neck != null) _neck.localRotation = Quaternion.Slerp(_a.neck, _b.neck, _mix);
                if (_head != null) _head.localRotation = Quaternion.Slerp(_a.head, _b.head, _mix);
            }
            if (_a != null && (_a.arms != null || _b.arms != null))
                for (var i = 0; i < _arms.Length; i++)
                    _arms[i].localRotation = Quaternion.Slerp(_a.arms?[i] ?? _arms[i].localRotation, _b.arms?[i] ?? _arms[i].localRotation, _mix);
            _session.LateTick(dt);
            CopyGrabs();
        }

        /// <summary>Puxar e fixar PhysBone aparece para todos.</summary>
        private void CopyGrabs() {
            var manager = PhysBoneManager.Inst;
            if (manager == null || _myBones.Length != _theirBones.Length) return;
            for (var i = 0; i < _myBones.Length; i++) {
                if (_myBones[i] == null || _theirBones[i] == null) continue;
                var g = _myBones[i].grab;
                if (g == null) {
                    if (_grabs[i] != null) manager.ReleaseGrab(_grabs[i], _myBones[i].IsPosed);
                    _grabs[i] = null;
                    continue;
                }
                if (_grabs[i] == null)
                    _grabs[i] = manager.AttemptGrab(g.playerId == _myBones[i].playerId ? _theirBones[i].playerId : g.playerId, _theirBones[i].chainId, g.bone);
                if (_grabs[i] != null)
                    _grabs[i].GlobalPosition = Avatar.transform.TransformPoint(_owner.Avatar.transform.InverseTransformPoint(g.GlobalPosition));
            }
        }

        /// <summary>O que você vê e os outros não, ou o contrário.</summary>
        public List<string> Differences() {
            var list = new List<string>();
            for (var i = 0; i < _mine.Length; i++) {
                if (_mine[i] == null || _theirs[i] == null || _mine[i].gameObject.activeSelf == _theirs[i].gameObject.activeSelf) continue;
                list.Add($"Objeto {_mine[i].name}: {(_mine[i].gameObject.activeSelf ? "ligado só para você" : "ligado só para os outros")}");
            }
            foreach (var p in _owner.Params.All) {
                if (p.builtin || p.synced || !p.UsedByAnimator || !p.declared) continue;
                var t = Params.Find(p.name);
                if (t != null && !Mathf.Approximately(t.Value, p.Value))
                    list.Add($"{p.name} não é sincronizado: {p.Value:0.##} para você, {t.Value:0.##} para os outros");
            }
            return list;
        }

        public void Dispose() {
            foreach (var p in _contacts) p.Changed -= OnContact;
            if (PhysBoneManager.Inst != null)
                foreach (var g in _grabs) if (g != null) PhysBoneManager.Inst.ReleaseGrab(g, false);
            for (var i = 0; i < _myAudio.Length; i++) if (_myAudio[i] != null) _myAudio[i].mute = _muted[i];
            _session.EndRemote();
            if (_root == null) return;
            _root.SetActive(false);
            Object.Destroy(_root);
        }
    }
}
