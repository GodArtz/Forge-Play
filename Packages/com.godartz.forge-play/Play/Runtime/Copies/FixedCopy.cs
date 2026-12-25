using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Uma cópia do avatar, imitando o que ele faz, parada como ele estava ou repetindo uma animação. Só existe no Play.
    /// Tem descriptor próprio, então o SDK a trata como outro jogador: contatos e PhysBones dela tocam e são tocados pelos demais.
    /// Parada, o Animator dela dorme e só acorda enquanto um contato muda, para o FX poder reagir.
    /// </summary>
    public sealed class FixedCopy {
        private const string Source = "Cópia";
        private const float React = 1.5f;
        private const int Settle = 3;

        private readonly GameObject _root;
        private readonly VRCAvatarDescriptor _from;
        private readonly Transform[] _mine, _theirs;
        private readonly Renderer[] _myParts, _theirParts;
        private readonly Transform[] _bones = Array.Empty<Transform>();
        private readonly Quaternion[] _turns = Array.Empty<Quaternion>();
        private readonly Transform _hips;
        private readonly PlaySession _session;
        /// <summary>Peças que a física desta cópia move: imitar não passa por cima dela.</summary>
        private readonly bool[] _loose;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly List<Material> _paintA = new List<Material>(), _paintB = new List<Material>();
        private Vector3 _offset;
        private Vector3 _hipsAt;
        private float _awake, _time;
        private int _quiet;
        private bool _byFace;
        private PoseEditor _pose;
        private AnimationClip _clip;
        private string _stage;

        public string Name { get; }
        /// <summary>De qual avatar ela veio.</summary>
        public string Of { get; }
        public VRCAvatarDescriptor Avatar => _session.Avatar;
        public ParamStore Params => _session.Params;
        /// <summary>Repetindo uma animação; falso é parada na pose.</summary>
        public bool Looping { get; private set; }
        /// <summary>Faz o mesmo que o avatar em teste, ao vivo, e anda junto.</summary>
        public bool Following { get; private set; }
        /// <summary>Esta cópia é o modelo do estúdio: quem escolhe pose, rosto e olhar é ele.</summary>
        internal CastMember Model { get; set; }
        /// <summary>O momento do clipe em segundos, e quanto ele dura.</summary>
        internal float Moment { get => _time; set => _time = Mathf.Clamp(value, 0f, Length - 0.0005f); }
        internal float Length => _clip != null ? Mathf.Max(0.01f, _clip.length) : 1f;
        /// <summary>Movimento escolhido, ou null quando repete o que o avatar fazia.</summary>
        public TestClip Clip { get; private set; }
        /// <summary>Um contato acabou de mudar e o FX está respondendo.</summary>
        public bool Reacting => !Looping && !Following && _awake > 0f;
        /// <summary>Por que o último pedido não valeu, ou null.</summary>
        public string Note { get; private set; }
        public string State => _stage != null && Looping ? "No estúdio: " + _stage : Following ? "Imitando você" : FixedCopies.Selected == this && !Looping ? "Parada · no menu" : Looping ? (_pose != null && _pose.PausedClip ? "Pausada para a pose: " : "Em loop: ") + (Clip != null ? Clip.name : "animação ativa") : Reacting ? _byFace ? "Parada · rosto em demonstração" : "Parada · reagindo a um contato" : "Parada";
        internal PlaySession Session => _session;
        /// <summary>Pose manual desta cópia, por cima do que ela faz.</summary>
        internal PoseEditor Pose {
            get {
                if (Following) Freeze();
                return _pose ??= new PoseEditor(_session, this);
            }
        }
        internal bool Alive => _root != null && Avatar != null;

        internal FixedCopy(PlaySession owner, string name, Vector3 at, Quaternion turn) {
            Name = name;
            Of = owner.Avatar.name;
            var source = _from = owner.Avatar;
            // Nasce desligada: nada nela pode acordar antes de estar pronta.
            _root = new GameObject("[GodArtz Forge Cópia]");
            _root.SetActive(false);
            try {
                var copy = Object.Instantiate(source.gameObject, _root.transform);
                copy.name = $"{source.name} · {name}";
                StandardColliders.RemoveFrom(copy.transform);
                _mine = source.GetComponentsInChildren<Transform>(true).Where(t => t.name != "[GodArtz Forge Colisores]").ToArray();
                _theirs = copy.GetComponentsInChildren<Transform>(true);
                _myParts = source.GetComponentsInChildren<Renderer>(true);
                _theirParts = copy.GetComponentsInChildren<Renderer>(true);
                if (_mine.Length != _theirs.Length || _myParts.Length != _theirParts.Length) throw new InvalidOperationException("O avatar mudou no meio da cópia.");

                // Primeiro como era antes do teste: é daí que o Animator e a física tiram o repouso deles.
                owner.RestoreCopy(copy);
                copy.SetActive(true);
                copy.transform.SetPositionAndRotation(at, turn);
                foreach (var c in copy.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (var c in copy.GetComponentsInChildren<AudioListener>(true)) c.enabled = false;
                foreach (var c in copy.GetComponentsInChildren<Camera>(true)) c.enabled = false;
                foreach (var a in copy.GetComponentsInChildren<AudioSource>(true)) a.mute = true;
                foreach (var r in _theirParts) if (r is SkinnedMeshRenderer s) s.forceMatrixRecalculationPerRender = false;
                _root.SetActive(true);

                _session = PlaySession.BeginCopy(copy.GetComponent<VRCAvatarDescriptor>(), p => Values(owner.Params, p));
                var swinging = new HashSet<Transform>();
                foreach (var b in copy.GetComponentsInChildren<VRCPhysBoneBase>(true)) {
                    b.InitTransforms(true);
                    foreach (var part in b.bones) swinging.Add(part.transform);
                }
                _loose = Array.ConvertAll(_theirs, swinging.Contains);
                var animator = _session.Rig.animator;
                if (animator.isHuman) {
                    _bones = Enumerable.Range(0, (int)HumanBodyBones.LastBone).Select(b => animator.GetBoneTransform((HumanBodyBones)b)).Where(b => b != null).ToArray();
                    _turns = new Quaternion[_bones.Length];
                    _hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                }
                Adopt(owner);
                _session.Rig.Evaluate();
                Dress(false);
                _session.Eyes.Unblink(owner.Eyes);
                Freeze();
            } catch {
                _session?.EndRemote();
                Object.Destroy(_root);
                throw;
            }
            _session.Params.Changed += OnParam;
        }

        /// <summary>Animações de corpo que o próprio avatar traz: emotes, danças e poses.</summary>
        public AnimationClip[] BodyClips() => _session.Rig.layers
            .Where(l => l.controller != null && (l.type == VRCAvatarDescriptor.AnimLayerType.Action || !l.isDefault && (l.type == VRCAvatarDescriptor.AnimLayerType.Base || l.type == VRCAvatarDescriptor.AnimLayerType.Sitting)))
            .SelectMany(l => l.controller.animationClips).Where(a => a != null && a.humanMotion && a.length > 0.2f).Distinct().OrderBy(a => a.name).ToArray();

        // Estado -----------------------------------------------------------------

        private static void Values(ParamStore from, ParamStore to) {
            foreach (var p in from.All) {
                var t = to.Find(p.name);
                if (t != null) t.value = p.Value;
            }
        }

        /// <summary>Mesmos valores e mesmos estados das camadas do avatar em teste.</summary>
        private void Adopt(PlaySession owner) {
            // Entrar num estado já ocupado não é acontecimento: os comportamentos dele já valeram no original.
            _quiet = Settle;
            _session.Quiet = true;
            if (!Mathf.Approximately(_session.Body.EyeHeight, owner.Body.EyeHeight)) _session.Body.SetEyeHeight(owner.Body.EyeHeight);
            foreach (var p in owner.Params.All) {
                var t = Params.Find(p.name);
                if (t != null && !p.DrivenByAnimation) Params.Set(t, p.Value, Source);
            }
            _session.Rig.CopyFrom(owner.Rig);
        }

        /// <summary>O que se vê agora no original: pose, objetos ligados, formas do rosto, materiais e cores animadas.</summary>
        /// <param name="live">A cada quadro, imitando: o que balança fica com a física da própria cópia.</param>
        private void Dress(bool live) {
            for (var i = 0; i < _mine.Length; i++) {
                Transform a = _mine[i], b = _theirs[i];
                if (a == null || b == null) continue;
                if (i > 0 && !(live && _loose[i])) {
                    b.localPosition = a.localPosition;
                    b.localRotation = a.localRotation;
                    b.localScale = a.localScale;
                }
                if (b.gameObject.activeSelf != a.gameObject.activeSelf) b.gameObject.SetActive(a.gameObject.activeSelf);
            }
            for (var i = 0; i < _myParts.Length; i++) {
                Renderer a = _myParts[i], b = _theirParts[i];
                if (a == null || b == null) continue;
                b.enabled = a.enabled;
                a.GetSharedMaterials(_paintA);
                b.GetSharedMaterials(_paintB);
                if (!Same(_paintA, _paintB)) b.sharedMaterials = a.sharedMaterials;
                if (a.HasPropertyBlock()) {
                    a.GetPropertyBlock(_block);
                    b.SetPropertyBlock(_block);
                } else if (b.HasPropertyBlock()) b.SetPropertyBlock(null);
                if (!(a is SkinnedMeshRenderer x) || !(b is SkinnedMeshRenderer y) || x.sharedMesh == null) continue;
                for (int k = 0, n = x.sharedMesh.blendShapeCount; k < n; k++) {
                    var w = x.GetBlendShapeWeight(k);
                    if (y.GetBlendShapeWeight(k) != w) y.SetBlendShapeWeight(k, w);
                }
            }
        }

        private static bool Same(List<Material> a, List<Material> b) {
            if (a.Count != b.Count) return false;
            for (var i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // Modo -------------------------------------------------------------------

        /// <summary>Passa a imitar o avatar em teste, mantendo a distância que tem dele agora. Só vale para o avatar de onde ela veio.</summary>
        internal bool Follow() {
            var s = PlaySession.Current;
            if (s == null || s.Avatar != _from) {
                Note = "Só imita o avatar de onde veio: " + Of;
                FixedCopies.Touch();
                return false;
            }
            if (Looping) Freeze();
            _pose?.ReleaseAll();
            _offset = Avatar.transform.position - _from.transform.position;
            _session.Rig.Suspended = true;
            Following = true;
            Note = null;
            FixedCopies.Touch();
            return true;
        }

        /// <summary>Para exatamente como está agora.</summary>
        public void Freeze() {
            if (Following) {
                Following = false;
                // Enquanto imitava as camadas dormiam: elas assumem os mesmos estados antes de parar.
                if (PlaySession.Current is PlaySession s && s.Avatar == _from) {
                    _session.Rig.Suspended = false;
                    Adopt(s);
                    _session.Rig.Evaluate();
                    Dress(true);
                }
            }
            // A pose manual fica por cima: o que se congela é o que a animação fazia por baixo dela.
            var posed = _pose != null && _pose.Working;
            for (var i = 0; i < _bones.Length; i++) _turns[i] = posed ? _pose.Below(_bones[i]) : _bones[i].localRotation;
            if (_hips != null) _hipsAt = posed ? _pose.BelowHips : _hips.localPosition;
            Looping = false;
            Note = null;
            _awake = 0f;
            _session.Rig.Suspended = true;
            FixedCopies.Touch();
        }

        /// <summary>Repete o que o avatar em teste faz agora. Se ele já não é o desta cópia, ela retoma o que fazia quando nasceu.</summary>
        public void LoopActive() {
            if (Following) Freeze();
            var s = PlaySession.Current;
            _stage = null;
            var same = s != null && s.Avatar == _from;
            if (same) Adopt(s);
            Play(same && s.Clips.Active ? s.Clips.Current : null, same ? s.Clips.Time : 0f);
        }

        public void Loop(TestClip clip) => Play(clip, 0f);

        private void Play(TestClip clip, float time) {
            if (Following) Freeze();
            var asset = clip?.Load();
            Note = clip == null ? null : asset == null ? clip.name + ": arquivo não encontrado"
                : (clip.Own ? ClipReport.Of(asset, _session.Rig.animator)?.refuse : !_session.Rig.animator.isHuman ? "Este movimento só serve em avatar humanoide" : null);
            if (Note != null) { FixedCopies.Touch(); return; }
            _stage = null;
            Clip = clip;
            _clip = asset;
            _time = time;
            Looping = true;
            _session.Rig.Suspended = false;
            _session.Rig.ShowClip(asset != null && asset.humanMotion ? asset : null);
            _session.Rig.ShowOwn(clip != null && clip.Own ? asset : null);
            FixedCopies.Touch();
        }

        /// <summary>O modelo do estúdio faz um clipe, com os dedos à parte.</summary>
        /// <returns>Por que o clipe não serve neste avatar, ou null.</returns>
        internal string Stage(AnimationClip clip, string title, bool own, AnimationClip left, AnimationClip right) {
            var no = own ? ClipReport.Of(clip, _session.Rig.animator)?.refuse : null;
            if (no != null) return no;
            if (Following) Freeze();
            // Trocar só a mão não recomeça o movimento.
            if (_clip != clip) _time = 0f;
            Clip = null;
            _clip = clip;
            _stage = title;
            Note = null;
            Looping = true;
            _session.Rig.Suspended = false;
            _session.Rig.ShowClip(clip.humanMotion ? clip : null, left, right);
            _session.Rig.ShowOwn(own ? clip : null);
            FixedCopies.Touch();
            return null;
        }

        /// <summary>Passa a usar o que o avatar em teste veste agora. Falso se ela veio de outro.</summary>
        internal bool Wear(PlaySession owner) {
            if (owner.Avatar != _from) return false;
            Adopt(owner);
            return true;
        }

        private void OnParam(ForgeParam p) {
            if (!Looping && !Following && p.UsedByAnimator && p.lastSource.StartsWith("Contato ", StringComparison.Ordinal)) {
                _awake = React;
                _byFace = false;
            }
        }

        /// <summary>A demonstração mexe no rosto dela: o FX fica acordado e o corpo não sai da pose.</summary>
        internal void Wake() {
            if (Following) Freeze();
            if (Looping) return;
            _awake = React;
            _byFace = true;
        }

        // Quadro -----------------------------------------------------------------

        internal void Tick(float dt) {
            if (Following) return;
            if (_quiet > 0 && (Looping || _awake > 0f) && --_quiet == 0) _session.Quiet = false;
            if (Looping) {
                if (_pose != null && _pose.PausedClip) dt = 0f;
                // A pasta dos movimentos pode ter sido trocada: o clipe é descarregado e a cópia para onde está.
                if ((Clip != null || _stage != null) && _clip == null) { Freeze(); return; }
                if (_stage != null && Model != null) {
                    var rest = Model.Rests(dt);
                    if (_session.Rig.Suspended != rest) _session.Rig.Suspended = rest;
                    if (rest) return;
                }
                if (_clip != null) {
                    _time = Mathf.Repeat(_time + (_stage != null && Model != null ? Model.Step(dt) : dt), Mathf.Max(0.01f, _clip.length));
                    _session.Rig.SetClipTime(_time);
                }
                if (_stage != null) Model?.Drive(dt);
                _session.Tick(dt);
                return;
            }
            // No menu, o FX fica acordado: um toggle pode ter animação que não acaba.
            if (FixedCopies.Selected == this) _awake = Mathf.Max(_awake, React);
            var on = _awake > 0f;
            if (_session.Rig.Suspended == on) _session.Rig.Suspended = !on;
            if (!on) return;
            _awake -= dt;
            _session.Rig.Tick(dt);
            _session.Behaviours.Tick(dt);
        }

        internal void LateTick(float dt) {
            if (Following) {
                Mimic();
                return;
            }
            var posed = _pose != null && _pose.Working;
            if (Looping) {
                if (_stage != null && Model != null && Model.Resting) {
                    Model.Hold();
                    return;
                }
                if (_stage != null) Model?.BeforeEyes(dt);
                _session.LateTick(dt);
                if (_stage != null) Model?.AfterEyes();
                if (posed) _pose.LateTick(dt);
                if (_stage != null) Model?.Carry(true);
                return;
            }
            if (_session.Rig.Suspended && !posed) return;
            // O FX responde, mas o corpo não sai da pose.
            for (var i = 0; i < _bones.Length; i++) _bones[i].localRotation = _turns[i];
            if (_hips != null) _hips.localPosition = _hipsAt;
            if (posed) _pose.LateTick(dt);
        }

        private void Mimic() {
            if (_from == null || PlaySession.Current?.Avatar != _from) { Freeze(); return; }
            var me = _from.transform;
            var eye = PlaySession.Current.Body.EyeHeight;
            if (!Mathf.Approximately(_session.Body.EyeHeight, eye)) _session.Body.SetEyeHeight(eye);
            Avatar.transform.SetPositionAndRotation(me.position + _offset, me.rotation);
            Dress(true);
        }

        internal void Dispose() {
            _pose?.Dispose();
            if (_session != null) {
                _session.Params.Changed -= OnParam;
                _session.EndRemote();
            }
            if (_root == null) return;
            _root.SetActive(false);
            Object.Destroy(_root);
        }
    }
}
