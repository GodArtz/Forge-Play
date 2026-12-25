using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDKBase;
using LayerType = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.AnimLayerType;
using Tracking = VRC.SDKBase.VRC_AnimatorTrackingControl.TrackingType;

namespace GodArtz.Forge.Play {
    public enum BodyPart { Head, LeftHand, RightHand, Hip, LeftFoot, RightFoot, LeftFingers, RightFingers, Eyes, Mouth }

    /// <summary>
    /// Executa os comportamentos de estado do VRChat. O SDK só avisa que o estado entrou; quem faz o efeito é esta classe.
    /// Precisa ser ligada ANTES de criar as camadas, porque o SDK chama Initialize na criação de cada cópia.
    /// </summary>
    public sealed class StateBehaviours : IDisposable {
        private readonly PlaySession _session;
        private readonly Dictionary<BodyPart, Tracking> _tracking = new Dictionary<BodyPart, Tracking>();
        private readonly ParameterDriver _driver;
        private readonly AnimatorAudio _audio;

        public bool LocomotionDisabled { get; private set; }
        public bool PoseSpace { get; private set; }
        public IReadOnlyDictionary<BodyPart, Tracking> TrackingState => _tracking;

        internal StateBehaviours(PlaySession session) {
            _session = session;
            _driver = new ParameterDriver(session);
            _audio = new AnimatorAudio(session);
            foreach (BodyPart p in Enum.GetValues(typeof(BodyPart))) _tracking[p] = Tracking.Tracking;

            VRC_AnimatorLayerControl.Initialize += InitLayer;
            VRC_PlayableLayerControl.Initialize += InitPlayable;
            VRC_AnimatorTrackingControl.Initialize += InitTracking;
            VRC_AnimatorLocomotionControl.Initialize += InitLocomotion;
            VRC_AnimatorTemporaryPoseSpace.Initialize += InitPoseSpace;
            VRC_AnimatorPlayAudio.Initialize += _audio.Init;
            VRC_AvatarParameterDriver.OnApplySettings += OnDriver;
            VRC_AnimatorFaceTrackingBlendshapesSet.OnApplySettings += OnFaceSet;
        }

        public void Dispose() {
            VRC_AnimatorLayerControl.Initialize -= InitLayer;
            VRC_PlayableLayerControl.Initialize -= InitPlayable;
            VRC_AnimatorTrackingControl.Initialize -= InitTracking;
            VRC_AnimatorLocomotionControl.Initialize -= InitLocomotion;
            VRC_AnimatorTemporaryPoseSpace.Initialize -= InitPoseSpace;
            VRC_AnimatorPlayAudio.Initialize -= _audio.Init;
            VRC_AvatarParameterDriver.OnApplySettings -= OnDriver;
            VRC_AnimatorFaceTrackingBlendshapesSet.OnApplySettings -= OnFaceSet;
        }

        internal void Tick(float dt) => _audio.Tick(dt);

        private void InitLayer(VRC_AnimatorLayerControl b) => b.ApplySettings += OnLayer;
        private void InitPlayable(VRC_PlayableLayerControl b) => b.ApplySettings += OnPlayable;
        private void InitTracking(VRC_AnimatorTrackingControl b) => b.ApplySettings += OnTracking;
        private void InitLocomotion(VRC_AnimatorLocomotionControl b) => b.ApplySettings += OnLocomotion;
        private void InitPoseSpace(VRC_AnimatorTemporaryPoseSpace b) => b.ApplySettings += OnPoseSpace;

        private void OnLayer(VRC_AnimatorLayerControl b, Animator a) {
            if (!_session.Owns(a)) return;
            var type = LayerOf(b.playable.ToString());
            if (_session.Rig.SetInnerWeight(type, b.layer, b.goalWeight, b.blendDuration))
                _session.Log("Camada", $"{type}: camada interna {b.layer} vai para {b.goalWeight:0.##} em {b.blendDuration:0.##} s");
            else
                _session.Log("Camada", $"{type}: camada interna {b.layer} não existe ou é a 0 (ignorado)");
        }

        private void OnPlayable(VRC_PlayableLayerControl b, Animator a) {
            if (!_session.Owns(a)) return;
            var type = LayerOf(b.layer.ToString());
            _session.Rig.SetWeight(type, b.goalWeight, b.blendDuration);
            _session.Log("Camada", $"{type} vai para {b.goalWeight:0.##} em {b.blendDuration:0.##} s");
        }

        private static LayerType LayerOf(string name) => (LayerType)Enum.Parse(typeof(LayerType), name);

        private void OnTracking(VRC_AnimatorTrackingControl b, Animator a) {
            if (!_session.Owns(a)) return;
            Set(BodyPart.Head, b.trackingHead);
            Set(BodyPart.LeftHand, b.trackingLeftHand);
            Set(BodyPart.RightHand, b.trackingRightHand);
            Set(BodyPart.Hip, b.trackingHip);
            Set(BodyPart.LeftFoot, b.trackingLeftFoot);
            Set(BodyPart.RightFoot, b.trackingRightFoot);
            Set(BodyPart.LeftFingers, b.trackingLeftFingers);
            Set(BodyPart.RightFingers, b.trackingRightFingers);
            Set(BodyPart.Eyes, b.trackingEyes);
            Set(BodyPart.Mouth, b.trackingMouth);
        }

        private void Set(BodyPart part, Tracking value) {
            if (value == Tracking.NoChange || _tracking[part] == value) return;
            _tracking[part] = value;
            _session.Log("Rastreio", $"{part}: {(value == Tracking.Animation ? "animação" : "rastreio")}");
        }

        private void OnLocomotion(VRC_AnimatorLocomotionControl b, Animator a) {
            if (!_session.Owns(a) || LocomotionDisabled == b.disableLocomotion) return;
            LocomotionDisabled = b.disableLocomotion;
            _session.Log("Andar", LocomotionDisabled ? "bloqueado" : "liberado");
        }

        private void OnPoseSpace(VRC_AnimatorTemporaryPoseSpace b, Animator a) {
            if (!_session.Owns(a)) return;
            PoseSpace = b.enterPoseSpace;
            _session.Log("Pose", PoseSpace ? "visão movida para a cabeça" : "visão normal");
        }

        private void OnDriver(VRC_AvatarParameterDriver b, Animator a) {
            if (_session.Owns(a)) _driver.Run(b);
        }

        // O rosto nativo do VRChat ainda não é simulado; o aviso evita parecer um defeito do avatar.
        private void OnFaceSet(VRC_AnimatorFaceTrackingBlendshapesSet b, Animator a) {
            if (_session.Owns(a)) _session.Log("Rosto", "Face Tracking Blendshapes Set acionado (ainda não simulado)");
        }
    }
}
