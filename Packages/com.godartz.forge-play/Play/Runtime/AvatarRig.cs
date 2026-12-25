using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using VRC.SDK3.Avatars.Components;
using LayerType = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.AnimLayerType;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Toca os controllers do avatar empilhados, na ordem do VRChat, sem alterar nenhum asset.</summary>
    public sealed class AvatarRig : IDisposable {
        /// <summary>Peso que vai de um valor a outro em um tempo.</summary>
        internal struct Blend {
            public float from, to, time, duration;
            public bool active;

            public void Start(float current, float goal, float seconds) {
                from = current; to = Mathf.Clamp01(goal); time = 0f; duration = seconds; active = true;
            }

            public float Step(float dt) {
                time += dt;
                if (duration > 0f && time < duration) return Mathf.Lerp(from, to, time / duration);
                active = false;
                return to;
            }
        }

        public sealed class Layer {
            public LayerType type;
            /// <summary>Veio do SDK porque o avatar não tem controller próprio nesta camada.</summary>
            public bool isDefault;
            public string controllerName;
            public AnimatorControllerPlayable playable;
            internal RuntimeAnimatorController controller;
            internal int input;
            internal Blend blend;
            internal readonly Dictionary<int, Blend> inner = new Dictionary<int, Blend>();
        }

        // Ordem de aplicação do VRChat; as poses ficam desligadas até serem pedidas.
        private static readonly LayerType[] Order = {
            LayerType.Base, LayerType.Additive, LayerType.Sitting, LayerType.TPose, LayerType.IKPose,
            LayerType.Gesture, LayerType.Action, LayerType.FX
        };

        // GUIDs dos controllers de exemplo do SDK (Samples/AV3 Demo Assets): são iguais em qualquer projeto.
        private static readonly Dictionary<LayerType, string> DefaultGuid = new Dictionary<LayerType, string> {
            { LayerType.Base, "4e4e1a372a526074884b7311d6fc686b" },
            { LayerType.Additive, "573a1373059632b4d820876efe2d277f" },
            { LayerType.Sitting, "1268460c14f873240981bf15aa88b21a" },
            { LayerType.TPose, "00121b5812372b74f9012473856d8acf" },
            { LayerType.IKPose, "a9b90a833b3486e4b82834c9d1f7c4ee" },
            { LayerType.Gesture, "404d228aeae421f4590305bc4cdaba16" },
            { LayerType.Action, "3e479eeb9db24704a828bffb15406520" },
            { LayerType.FX, "d40be620cf6c698439a2f0a5144919fe" },
        };
        private const string HandsOnlyMaskGuid = "b2b8bad9583e56a46a3e21795e96ad92";

        public readonly VRCAvatarDescriptor avatar;
        public readonly Animator animator;
        public readonly List<Layer> layers = new List<Layer>();
        public readonly List<string> warnings = new List<string>();

        private readonly RuntimeAnimatorController _oldController;
        private readonly bool _oldRootMotion, _oldEnabled;
        private readonly AnimatorCullingMode _oldCulling;
        private readonly AnimatorUpdateMode _oldUpdate;
        private PlayableGraph _graph;
        private AnimationLayerMixerPlayable _mixer;
        private AvatarMask _noMuscles;

        /// <summary>Corpo em movimento no lugar das poses paradas do SDK, ou null se o avatar não as usa.</summary>
        internal BodyMotion Motion { get; private set; }
        private int _motionInput;

        /// <summary>Um movimento de teste. Corpo e dedos de cada mão separados, para um gesto poder ficar com a mão dele.</summary>
        private struct Slot {
            public int input; // corpo, mão esquerda, mão direita
            public float weight;
            public bool used;
        }
        private const float ClipFade = 0.2f, HandFade = 0.12f;
        private readonly Slot[] _slots = new Slot[2];
        private readonly float[] _hands = { 1f, 1f };
        private readonly AvatarMask[] _clipMasks = new AvatarMask[3];
        private readonly ParamStore _params;
        private int _slot = -1;
        private bool _hasClips;
        /// <summary>Os dedos do modelo do estúdio têm clipe próprio, parado no quanto a mão fecha; negativo segue o do corpo.</summary>
        private readonly float[] _fingers = { -1f, -1f };
        /// <summary>Mantém os dedos do clipe mesmo com um gesto ligado: dele fica só o que o FX faz.</summary>
        internal readonly bool[] HoldFingers = new bool[2];
        // Rosto, objetos e materiais de um clipe do usuário: por cima de tudo, para ele aparecer mesmo que o FX escreva o mesmo.
        private int _ownInput, _ownLeaving;
        private float _ownWeight;
        private AnimationClipPlayable _own;

        /// <summary>Uma camada de corpo passou a valer mais.</summary>
        internal event Action<LayerType> Raised;
        internal float ClipWeight => _hasClips ? Mathf.Clamp01(Mathf.Max(_slots[0].weight, _slots[1].weight)) : 0f;

        /// <summary>Animator parado, como quando o jogo deixa de animar um avatar fora de vista.</summary>
        public bool Suspended {
            get => animator != null && !animator.enabled;
            set { if (IsValid) animator.enabled = !value; }
        }

        public bool IsValid => _graph.IsValid() && animator != null;

        public AvatarRig(VRCAvatarDescriptor avatar, ParamStore parameters) {
            this.avatar = avatar;
            _params = parameters;
            animator = avatar.GetComponent<Animator>();
            _oldController = animator.runtimeAnimatorController;
            _oldRootMotion = animator.applyRootMotion;
            _oldEnabled = animator.enabled;
            _oldCulling = animator.cullingMode;
            _oldUpdate = animator.updateMode;

            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.updateMode = AnimatorUpdateMode.Normal;

            _graph = PlayableGraph.Create("GodArtz Forge Play");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

            var found = Collect();
            // A entrada 0 fica vazia: assim a primeira camada de verdade também respeita peso e máscara.
            _mixer = AnimationLayerMixerPlayable.Create(_graph, found.Count + 3 + _slots.Length * _clipMasks.Length);
            AnimationPlayableOutput.Create(_graph, "Avatar", animator).SetSourcePlayable(_mixer);

            var input = 1;
            foreach (var f in found) {
                // Acima de toda pose do corpo e abaixo do FX, que é rosto e roupa.
                if (f.slot.type == LayerType.FX && animator.isHuman) AddClips(ref input);
                Connect(f, input++, parameters);
                if (f.slot.type == LayerType.Base && AddMotion(f.controller, input, parameters)) input++;
            }
            _ownInput = input;
            _mixer.SetLayerMaskFromAvatarMask((uint)_ownInput, NoMuscles());
            _graph.Play();
        }

        private List<(VRCAvatarDescriptor.CustomAnimLayer slot, RuntimeAnimatorController controller)> Collect() {
            var slots = (avatar.baseAnimationLayers ?? Array.Empty<VRCAvatarDescriptor.CustomAnimLayer>())
                .Concat(avatar.specialAnimationLayers ?? Array.Empty<VRCAvatarDescriptor.CustomAnimLayer>()).ToList();
            var result = new List<(VRCAvatarDescriptor.CustomAnimLayer, RuntimeAnimatorController)>();
            foreach (var type in Order) {
                // Avatar genérico só tem Base, Action e FX.
                if (!animator.isHuman && type != LayerType.Base && type != LayerType.Action && type != LayerType.FX) continue;
                var at = slots.FindIndex(s => s.type == type);
                var slot = at >= 0 ? slots[at] : new VRCAvatarDescriptor.CustomAnimLayer { type = type, isDefault = true };
                var controller = slot.isDefault ? null : slot.animatorController;
                if (controller == null) {
                    slot.isDefault = true;
                    // As camadas padrão são poses de humanoide; num genérico não servem.
                    if (!animator.isHuman) continue;
                    controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AssetDatabase.GUIDToAssetPath(DefaultGuid[type]));
                    if (controller == null) {
                        warnings.Add($"Controller padrão da camada {type} não encontrado no SDK; a camada ficou vazia.");
                        continue;
                    }
                }
                result.Add((slot, controller));
            }
            return result;
        }

        private void Connect((VRCAvatarDescriptor.CustomAnimLayer slot, RuntimeAnimatorController controller) item, int input, ParamStore parameters) {
            var type = item.slot.type;
            var playable = AnimatorControllerPlayable.Create(_graph, item.controller);
            _mixer.ConnectInput(input, playable, 0, StartsOff(type) ? 0f : 1f);
            if (type == LayerType.Additive) _mixer.SetLayerAdditive((uint)input, true);
            var mask = MaskOf(item.slot, item.controller);
            if (mask != null) _mixer.SetLayerMaskFromAvatarMask((uint)input, mask);

            layers.Add(new Layer { type = type, isDefault = item.slot.isDefault, controllerName = item.controller.name, controller = item.controller, playable = playable, input = input });
            parameters.AddController(playable);
        }

        private bool AddMotion(RuntimeAnimatorController controller, int input, ParamStore parameters) {
            if (!animator.isHuman || !BodyMotion.Replaces(controller)) return false;
            try {
                Motion = new BodyMotion(animator, parameters, _graph, Find(LayerType.Base).playable);
            } catch (Exception e) {
                warnings.Add("Não deu para criar o movimento do corpo; ficam as poses paradas do SDK. " + e.Message);
                return false;
            }
            _motionInput = input;
            _mixer.ConnectInput(input, Motion.Playable, 0, 1f);
            _mixer.SetLayerMaskFromAvatarMask((uint)input, Motion.Mask);
            return true;
        }

        // Movimento de teste ------------------------------------------------------

        private void AddClips(ref int input) {
            var body = new[] { AvatarMaskBodyPart.Root, AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftLeg, AvatarMaskBodyPart.RightLeg, AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm };
            var parts = new[] { body, new[] { AvatarMaskBodyPart.LeftFingers }, new[] { AvatarMaskBodyPart.RightFingers } };
            for (var i = 0; i < parts.Length; i++) {
                _clipMasks[i] = new AvatarMask { name = "Forge teste", hideFlags = HideFlags.HideAndDontSave };
                for (var p = 0; p < (int)AvatarMaskBodyPart.LastBodyPart; p++)
                    _clipMasks[i].SetHumanoidBodyPartActive((AvatarMaskBodyPart)p, Array.IndexOf(parts[i], (AvatarMaskBodyPart)p) >= 0);
            }
            for (var s = 0; s < _slots.Length; s++) {
                _slots[s].input = input;
                for (var i = 0; i < parts.Length; i++) _mixer.SetLayerMaskFromAvatarMask((uint)input++, _clipMasks[i]);
            }
            _hasClips = true;
        }

        /// <summary>Troca o movimento de teste, ou tira com null. A passagem é suave para não chicotear a roupa.</summary>
        internal void ShowClip(AnimationClip clip, AnimationClip left = null, AnimationClip right = null) {
            if (!_hasClips || !IsValid) return;
            if (clip == null) { _slot = -1; return; }
            _slot = _slot < 0 ? (_slots[0].weight > _slots[1].weight ? 1 : 0) : 1 - _slot;
            Clear(_slot);
            _fingers[0] = _fingers[1] = -1f;
            ref var s = ref _slots[_slot];
            for (var i = 0; i < _clipMasks.Length; i++) {
                var p = AnimationClipPlayable.Create(_graph, i == 1 && left != null ? left : i == 2 && right != null ? right : clip);
                p.SetApplyFootIK(false);
                p.SetSpeed(0);
                _mixer.ConnectInput(s.input + i, p, 0, 0f);
            }
            s.used = true;
            // O de baixo já entra inteiro: quem faz a passagem é o de cima, saindo.
            s.weight = _slot == 0 && _slots[1].weight > 0f ? 1f : 0f;
        }

        /// <summary>Toca o que um clipe do usuário muda fora do corpo, ou tira com null.</summary>
        internal void ShowOwn(AnimationClip clip) {
            if (!IsValid) return;
            // Antes de sair, um quadro com peso 0: é ele que devolve as propriedades ao que eram.
            if (clip == null) { if (_own.IsValid() && _ownLeaving == 0) _ownLeaving = 3; return; }
            DropOwn();
            _own = AnimationClipPlayable.Create(_graph, clip);
            // Ligado por padrão, ele puxa os pés mesmo com o corpo fora da máscara.
            _own.SetApplyFootIK(false);
            _own.SetSpeed(0);
            _ownWeight = 0f;
            _mixer.ConnectInput(_ownInput, _own, 0, 0f);
        }

        private void DropOwn() {
            _ownLeaving = 0;
            if (!_own.IsValid()) return;
            _mixer.DisconnectInput(_ownInput);
            _own.Destroy();
        }

        private void TickOwn(float dt) {
            if (!_own.IsValid()) return;
            if (_ownLeaving == 0) { _ownWeight = Mathf.MoveTowards(_ownWeight, 1f, dt / ClipFade); _mixer.SetInputWeight(_ownInput, _ownWeight); return; }
            _mixer.SetInputWeight(_ownInput, 0f);
            if (--_ownLeaving == 0) DropOwn();
        }

        private void Clear(int slot) {
            ref var s = ref _slots[slot];
            if (s.used)
                for (var i = 0; i < _clipMasks.Length; i++) {
                    var p = _mixer.GetInput(s.input + i);
                    _mixer.SetInputWeight(s.input + i, 0f);
                    _mixer.DisconnectInput(s.input + i);
                    if (p.IsValid()) p.Destroy();
                }
            s.used = false;
            s.weight = 0f;
        }

        internal void SetClipTime(float seconds) {
            if (!IsValid) return;
            if (_own.IsValid() && _ownLeaving == 0) _own.SetTime(seconds);
            if (_slot < 0) return;
            for (var i = 0; i < _clipMasks.Length; i++) _mixer.GetInput(_slots[_slot].input + i).SetTime(i > 0 && _fingers[i - 1] >= 0f ? _fingers[i - 1] : seconds);
        }

        /// <param name="amount">O momento em que o clipe dos dedos fica, ou negativo para acompanhar o corpo.</param>
        internal void SetFingers(bool left, float amount) => _fingers[left ? 0 : 1] = amount;

        private void TickClips(float dt) {
            if (!_hasClips || !_slots[0].used && !_slots[1].used) return;
            for (var h = 0; h < 2; h++) {
                var free = HoldFingers[h] || Mathf.Approximately(_params.Get(h == 0 ? BuiltinParams.GestureLeft : BuiltinParams.GestureRight), 0f);
                _hands[h] = Mathf.MoveTowards(_hands[h], free ? 1f : 0f, dt / HandFade);
            }
            for (var i = 0; i < _slots.Length; i++) {
                ref var s = ref _slots[i];
                if (!s.used) continue;
                // O de baixo só sai depois que o de cima o cobriu.
                var covered = i == 0 && _slot == 1 && _slots[1].weight < 1f;
                if (!covered) s.weight = Mathf.MoveTowards(s.weight, i == _slot ? 1f : 0f, i == 0 && _slot == 1 ? 1f : dt / ClipFade);
                if (s.weight <= 0f && i != _slot) { Clear(i); continue; }
                var w = Mathf.SmoothStep(0f, 1f, s.weight);
                _mixer.SetInputWeight(s.input, w);
                _mixer.SetInputWeight(s.input + 1, w * _hands[0]);
                _mixer.SetInputWeight(s.input + 2, w * _hands[1]);
            }
        }

        private static bool MovesBody(LayerType t) => t == LayerType.Base || t == LayerType.Additive || t == LayerType.Action || t == LayerType.Sitting;

        /// <summary>Alguma camada que põe o corpo em pose usa este parâmetro.</summary>
        internal bool UsedByBody(ForgeParam p) {
            foreach (var l in layers) {
                if (!MovesBody(l.type)) continue;
                foreach (var t in p.targets) if (t.playable.Equals(l.playable)) return true;
            }
            return false;
        }

        private readonly List<AnimatorClipInfo> _clips = new List<AnimatorClipInfo>();

        /// <summary>Retrato do que as camadas de corpo estão tocando, para saber se uma pose mudou.</summary>
        internal void ReadBodyPose(List<int> into) {
            into.Clear();
            foreach (var l in layers) {
                if (!MovesBody(l.type) || !l.playable.IsValid()) continue;
                for (var i = 0; i < l.playable.GetLayerCount(); i++) {
                    var moving = l.playable.IsInTransition(i);
                    into.Add((moving ? l.playable.GetNextAnimatorStateInfo(i) : l.playable.GetCurrentAnimatorStateInfo(i)).fullPathHash);
                    _clips.Clear();
                    if (moving) l.playable.GetNextAnimatorClipInfo(i, _clips); else l.playable.GetCurrentAnimatorClipInfo(i, _clips);
                    var best = 0;
                    for (var k = 1; k < _clips.Count; k++) if (_clips[k].weight > _clips[best].weight) best = k;
                    into.Add(_clips.Count > 0 && _clips[best].clip != null ? _clips[best].clip.GetInstanceID() : 0);
                }
            }
        }

        private static bool StartsOff(LayerType t) =>
            t == LayerType.Action || t == LayerType.Sitting || t == LayerType.TPose || t == LayerType.IKPose;

        private AvatarMask MaskOf(VRCAvatarDescriptor.CustomAnimLayer slot, RuntimeAnimatorController controller) {
            if (slot.type != LayerType.Gesture && slot.type != LayerType.FX) return null;
            if (!slot.isDefault) {
                if (slot.mask != null) return slot.mask;
                // Sem máscara no avatar vale a da primeira camada do controller.
                if (controller is UnityEditor.Animations.AnimatorController ac && ac.layers.Length > 0 && ac.layers[0].avatarMask != null)
                    return ac.layers[0].avatarMask;
            }
            if (slot.type == LayerType.FX) return NoMuscles();
            return slot.isDefault ? AssetDatabase.LoadAssetAtPath<AvatarMask>(AssetDatabase.GUIDToAssetPath(HandsOnlyMaskGuid)) : null;
        }

        /// <summary>FX não mexe nos músculos do corpo, só em objetos, materiais e blendshapes.</summary>
        private AvatarMask NoMuscles() {
            if (_noMuscles != null) return _noMuscles;
            _noMuscles = new AvatarMask { name = "Forge sem músculos", hideFlags = HideFlags.HideAndDontSave };
            for (var i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) _noMuscles.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            return _noMuscles;
        }

        public Layer Find(LayerType type) => layers.Find(l => l.type == type);

        public float GetWeight(LayerType type) {
            var l = Find(type);
            return l == null || !IsValid ? 0f : _mixer.GetInputWeight(l.input);
        }

        /// <summary>Muda o peso da camada inteira (Playable Layer).</summary>
        public void SetWeight(LayerType type, float goal, float seconds = 0f) {
            var l = Find(type);
            if (l == null || !IsValid) return;
            if (goal > (l.blend.active ? l.blend.to : _mixer.GetInputWeight(l.input)) + 0.01f) Raised?.Invoke(type);
            l.blend.Start(_mixer.GetInputWeight(l.input), goal, seconds);
            if (seconds <= 0f) _mixer.SetInputWeight(l.input, l.blend.Step(0f));
        }

        /// <summary>Muda o peso de uma camada de dentro do controller. A camada 0 é sempre 1.</summary>
        public bool SetInnerWeight(LayerType type, int index, float goal, float seconds) {
            var l = Find(type);
            if (l == null || !IsValid || index <= 0 || index >= l.playable.GetLayerCount()) return false;
            var b = new Blend();
            b.Start(l.playable.GetLayerWeight(index), goal, seconds);
            if (seconds <= 0f) l.playable.SetLayerWeight(index, b.Step(0f));
            l.inner[index] = b;
            return true;
        }

        private readonly List<int> _keys = new List<int>();

        internal void Tick(float dt) {
            if (!IsValid) return;
            if (Motion != null) {
                Motion.Tick(dt);
                _mixer.SetInputWeight(_motionInput, Motion.Weight);
            }
            TickClips(dt);
            TickOwn(dt);
            foreach (var l in layers) {
                if (l.blend.active) _mixer.SetInputWeight(l.input, l.blend.Step(dt));
                if (l.inner.Count == 0) continue;
                _keys.Clear();
                _keys.AddRange(l.inner.Keys);
                foreach (var k in _keys) {
                    var b = l.inner[k];
                    if (b.active) l.playable.SetLayerWeight(k, b.Step(dt));
                    if (b.active) l.inner[k] = b; else l.inner.Remove(k);
                }
            }
        }

        /// <summary>Mesmos estados, pesos e momento de outro rig do mesmo avatar.</summary>
        internal void CopyFrom(AvatarRig other) {
            if (!IsValid || !other.IsValid) return;
            foreach (var from in other.layers) {
                var to = Find(from.type);
                if (to == null || to.controller != from.controller) continue;
                to.blend.active = false;
                to.inner.Clear();
                _mixer.SetInputWeight(to.input, other._mixer.GetInputWeight(from.input));
                for (var i = 0; i < from.playable.GetLayerCount(); i++) {
                    var state = from.playable.IsInTransition(i) ? from.playable.GetNextAnimatorStateInfo(i) : from.playable.GetCurrentAnimatorStateInfo(i);
                    if (state.fullPathHash != 0) to.playable.Play(state.fullPathHash, i, state.normalizedTime);
                    if (i > 0) to.playable.SetLayerWeight(i, from.playable.GetLayerWeight(i));
                }
            }
        }

        /// <summary>Aplica as camadas agora, sem esperar o quadro.</summary>
        internal void Evaluate() { if (IsValid) _graph.Evaluate(0f); }

        public void Dispose() {
            if (_graph.IsValid()) _graph.Destroy();
            Motion?.Dispose();
            if (_noMuscles != null) Object.DestroyImmediate(_noMuscles);
            foreach (var m in _clipMasks) if (m != null) Object.DestroyImmediate(m);
            if (animator == null) return;
            animator.runtimeAnimatorController = _oldController;
            animator.applyRootMotion = _oldRootMotion;
            animator.cullingMode = _oldCulling;
            animator.updateMode = _oldUpdate;
            animator.enabled = _oldEnabled;
            if (animator.isActiveAndEnabled) animator.Rebind();
        }
    }
}
