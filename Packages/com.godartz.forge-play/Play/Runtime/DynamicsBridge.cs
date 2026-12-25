using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using Advanced = VRC.Dynamics.ContactReceiver.AdvancedParameter;
using T = UnityEngine.AnimatorControllerParameterType;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Liga PhysBones, contatos e raycasts aos nossos parâmetros. O SDK os liga ao Animator, que fica sem controller
    /// enquanto as camadas tocam, então a ligação dele não chega a lugar nenhum.
    /// </summary>
    internal sealed class DynamicsBridge : IDisposable {
        private readonly PlaySession _session;
        private ParamStore Params => _session.Params;

        public int PhysBones { get; private set; }
        public int Receivers { get; private set; }
        public int Raycasts { get; private set; }
        /// <summary>Parâmetros de contatos que todos os jogadores calculam (sem Local Only).</summary>
        public HashSet<string> SharedContacts { get; } = new HashSet<string>();

        /// <summary>Tudo o que contatos, PhysBones e raycasts escrevem.</summary>
        public HashSet<string> Written { get; } = new HashSet<string>();

        public DynamicsBridge(PlaySession session) {
            _session = session;
            foreach (var b in session.Avatar.GetComponentsInChildren<VRCPhysBoneBase>(true)) { Link(b); PhysBones++; }
            foreach (var r in session.Avatar.GetComponentsInChildren<ContactReceiver>(true)) { Link(r); Receivers++; }
            foreach (var r in session.Avatar.GetComponentsInChildren<VRCRaycast>(true)) { Link(r); Raycasts++; }
            // Objetos que começam desligados só se inicializam depois, e o SDK refaz a ligação dele. Entramos em seguida.
            VRCPhysBoneBase.OnInitialize += OnPhysBone;
            ContactBase.OnInitialize += OnContact;
            VRCRaycast.OnInitializeParameters += OnRaycast;
        }

        public void Dispose() {
            VRCPhysBoneBase.OnInitialize -= OnPhysBone;
            ContactBase.OnInitialize -= OnContact;
            VRCRaycast.OnInitializeParameters -= OnRaycast;
        }

        private bool Mine(Component c) => c != null && _session.Avatar != null && c.transform.IsChildOf(_session.Avatar.transform);

        private void OnPhysBone(VRCPhysBoneBase b) { if (Mine(b)) Link(b); }
        private void OnRaycast(VRCRaycast r) { if (Mine(r)) Link(r); }
        private bool OnContact(ContactBase c) {
            if (c is ContactReceiver r && Mine(r)) Link(r);
            return true;
        }

        private IAnimParameterAccess Access(string name, T type, string source) {
            Written.Add(name);
            return new ForgeParamAccess(Params, Params.FindOrAdd(name, type), source);
        }

        private void Link(VRCPhysBoneBase b) {
            if (string.IsNullOrEmpty(b.parameter)) return;
            var source = "PhysBone " + b.name;
            b.param_IsGrabbed = Access(b.parameter + VRCPhysBoneBase.PARAM_ISGRABBED, T.Bool, source);
            b.param_IsPosed = Access(b.parameter + VRCPhysBoneBase.PARAM_ISPOSED, T.Bool, source);
            b.param_Angle = Access(b.parameter + VRCPhysBoneBase.PARAM_ANGLE, T.Float, source);
            b.param_Stretch = Access(b.parameter + VRCPhysBoneBase.PARAM_STRETCH, T.Float, source);
            b.param_Squish = Access(b.parameter + VRCPhysBoneBase.PARAM_SQUISH, T.Float, source);
        }

        private void Link(VRCRaycast r) {
            if (string.IsNullOrEmpty(r.Parameter)) return;
            var source = "Raycast " + r.name;
            r.param_Hit = Access(r.Parameter + VRCRaycast.PARAM_HIT, T.Bool, source);
            r.param_Ratio = Access(r.Parameter + VRCRaycast.PARAM_RATIO, T.Float, source);
            r.param_Distance = Access(r.Parameter + VRCRaycast.PARAM_DISTANCE, T.Float, source);
        }

        private void Link(ContactReceiver r) {
            if (string.IsNullOrWhiteSpace(r.parameter)) return;
            var source = "Contato " + r.name;
            IAnimParameterAccess Access(string name, T type, string from) {
                if (!r.localOnly) SharedContacts.Add(name);
                return this.Access(name, type, from);
            }
            IAnimParameterAccess F(string suffix) => Access(r.parameter + suffix, T.Float, source);

            r.paramAccess = Access(r.parameter, r.receiverType == ContactReceiver.ReceiverType.Proximity ? T.Float : T.Bool, source);
            if (r.HasAdvancedParameter(Advanced.SenderType)) r.param_SenderType = Access(r.parameter + ContactReceiver.PARAM_SENDER_TYPE, T.Int, source);
            if (r.HasAdvancedParameter(Advanced.SenderLocalPosition)) {
                r.param_SenderLocalPositionX = F(ContactReceiver.PARAM_SENDER_LOCAL_POSITION_X);
                r.param_SenderLocalPositionY = F(ContactReceiver.PARAM_SENDER_LOCAL_POSITION_Y);
                r.param_SenderLocalPositionZ = F(ContactReceiver.PARAM_SENDER_LOCAL_POSITION_Z);
            }
            if (r.HasAdvancedParameter(Advanced.SenderLossyScale)) {
                r.param_SenderLossyScaleX = F(ContactReceiver.PARAM_SENDER_LOSSY_SCALE_X);
                r.param_SenderLossyScaleY = F(ContactReceiver.PARAM_SENDER_LOSSY_SCALE_Y);
                r.param_SenderLossyScaleZ = F(ContactReceiver.PARAM_SENDER_LOSSY_SCALE_Z);
            }
            if (r.HasAdvancedParameter(Advanced.SenderVelocity)) {
                r.param_SenderVelocityX = F(ContactReceiver.PARAM_SENDER_VELOCITY_X);
                r.param_SenderVelocityY = F(ContactReceiver.PARAM_SENDER_VELOCITY_Y);
                r.param_SenderVelocityZ = F(ContactReceiver.PARAM_SENDER_VELOCITY_Z);
                r.param_SenderVelocityMagnitude = F(ContactReceiver.PARAM_SENDER_VELOCITY_MAGNITUDE);
            }
            if (r.HasAdvancedParameter(Advanced.PointSeparation)) r.param_PointSeparation = F(ContactReceiver.PARAM_POINT_SEPARATION);
            if (r.HasAdvancedParameter(Advanced.ProximitySpeed) && r.receiverType == ContactReceiver.ReceiverType.Proximity)
                r.param_ProximitySpeed = F(ContactReceiver.PARAM_PROXIMITY_SPEED);
            if (!r.HasAdvancedParameter(Advanced.CollisionTags) || r.collisionTags == null) return;
            r.param_CollisionTags = new Dictionary<string, IAnimParameterAccess>();
            r.param_CollisionTagsEnabledSet = new HashSet<string>();
            foreach (var tag in r.collisionTags)
                if (!string.IsNullOrWhiteSpace(tag))
                    r.param_CollisionTags[tag] = Access(r.parameter + ContactReceiver.PARAM_COLLISION_TAG_PREFIX + tag, T.Bool, source);
        }
    }
}
