using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// "Evitar atravessar" andando: com uma pose segurada ou a mão levada pelo mouse, o corpo se mexe por baixo,
    /// e o braço que entraria nele desliza até a pele. As animações do avatar passam como são: é assim que elas ficam no jogo.
    /// </summary>
    internal sealed class SolidArms : IDisposable {
        private const float Ease = 22f;

        private readonly PlaySession _session;
        private readonly Dictionary<Bone, Quaternion> _fix = new Dictionary<Bone, Quaternion>(), _want = new Dictionary<Bone, Quaternion>();
        private readonly Dictionary<Bone, Transform> _bones = new Dictionary<Bone, Transform>();
        private PoseBody _body;

        public SolidArms(PlaySession session) => _session = session;

        /// <summary>Algum braço está sendo afastado agora.</summary>
        public bool Working => _fix.Count > 0;

        private bool Wanted {
            get {
                var walk = _session.Walk;
                // Com os ossos abertos quem cuida disso é o próprio arrasto.
                return PoseDesk.Solid && _session.Rig.animator.isHuman && !_session.Rig.Suspended && !_session.Bones.On && (_session.Pose.Active || walk != null && walk.Hands.Visible);
            }
        }

        /// <summary>Depois da pose e da mão, com o corpo já no lugar deste quadro.</summary>
        public void LateTick(float dt, Transform eye) {
            _want.Clear();
            if (Wanted) {
                _body ??= new PoseBody(_session.Rig.animator);
                _body.Both = false;
                _body.Toward = eye != null ? Quaternion.Inverse(_session.Avatar.transform.rotation) * -eye.forward : Vector3.zero;
                // Sem pose, só a mão que o mouse leva: a outra segue a animação.
                var all = _session.Pose.Active;
                if (_body.Keep(all || _session.Walk.Hands.Raised(true), all || _session.Walk.Hands.Raised(false))) foreach (var (bone, local) in _body.Changed()) _want[bone] = Quaternion.Inverse(_body.StartLocal(bone)) * local;
            } else if (_fix.Count == 0) return;
            var soft = 1f - Mathf.Exp(-dt * Ease);
            foreach (var b in _fix.Keys.Union(_want.Keys).ToList()) {
                var has = _want.TryGetValue(b, out var goal);
                if (!has) goal = Quaternion.identity;
                var now = Quaternion.Slerp(_fix.TryGetValue(b, out var f) ? f : Quaternion.identity, goal, soft);
                if (!has && Quaternion.Angle(now, goal) < 0.2f) { _fix.Remove(b); continue; }
                _fix[b] = now;
                if (!_bones.TryGetValue(b, out var t)) _bones[b] = t = _session.Rig.animator.GetBoneTransform(b);
                if (t != null) t.localRotation *= now;
            }
        }

        public void Dispose() {
            _body?.Dispose();
            _body = null;
        }
    }
}
