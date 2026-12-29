using UnityEngine;
using VRC.SDKBase;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Mover as mãos com a roda do mouse apertada, como no VRChat do computador: a primeira direção escolhe a mão
    /// (direita, esquerda ou, para cima, as duas) e dali em diante o mouse a leva. Ao soltar, o braço espera um instante e desce;
    /// nesse meio-tempo já dá para escolher a outra mão, as duas ou a mesma. Cada braço tem o próprio ritmo.
    /// </summary>
    internal sealed class HandReach {
        public enum State { Ready, Choosing, Moving }

        // Tempos medidos quadro a quadro numa gravação do jogo.
        private const float Pause = 0.35f, Fall = 0.5f, Rise = 0.22f;
        private const float Choice = 0.6f, DegreesPerUnit = 3.5f;

        private sealed class Arm {
            public Limb limb;
            public Transform hand;
            public BodyPart part;
            public float side;
            /// <summary>Para onde vão os dedos e a palma, no espaço do osso da mão.</summary>
            public Vector3 fingers, palm;
            public bool knowsHand;
            /// <summary>Levado pelo mouse. Solto, ele espera e desce sozinho.</summary>
            public bool on;
            public float weight, free;
            /// <summary>Aberto para o lado e para cima, em graus.</summary>
            public Vector2 at;
        }

        private readonly PlaySession _session;
        private readonly Arm[] _arms;
        private Vector2 _pull, _goal;
        private float _since;

        public State Now { get; private set; }
        public bool Left => Now == State.Moving && _arms[0].on;
        public bool Right => Now == State.Moving && _arms[1].on;
        /// <summary>Algum braço está fora da animação.</summary>
        public bool Visible => _arms[0].weight > 0f || _arms[1].weight > 0f;
        public bool Raised(bool left) => _arms[left ? 0 : 1].weight > 0f;
        private bool Possible => _arms[0].limb != null && _arms[1].limb != null;

        /// <summary>Braço, antebraço e mão dos dois lados, para copiar a pose em outro avatar igual.</summary>
        public static Transform[] Bones(Animator a) => new[] {
            a.GetBoneTransform(HumanBodyBones.LeftUpperArm), a.GetBoneTransform(HumanBodyBones.LeftLowerArm), a.GetBoneTransform(HumanBodyBones.LeftHand),
            a.GetBoneTransform(HumanBodyBones.RightUpperArm), a.GetBoneTransform(HumanBodyBones.RightLowerArm), a.GetBoneTransform(HumanBodyBones.RightHand)
        };

        public HandReach(PlaySession session) {
            _session = session;
            _arms = new[] { Make(true), Make(false) };
        }

        private Arm Make(bool left) {
            var arm = new Arm { side = left ? -1f : 1f, part = left ? BodyPart.LeftHand : BodyPart.RightHand };
            var a = _session.Rig.animator;
            var known = _session.Rig.Motion?.ArmOf(left);
            if (known == null) return arm;
            Transform B(HumanBodyBones l, HumanBodyBones r) => a.GetBoneTransform(left ? l : r);
            arm.hand = B(HumanBodyBones.LeftHand, HumanBodyBones.RightHand);
            arm.limb = new Limb(B(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm), B(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm), arm.hand, known);
            var index = B(HumanBodyBones.LeftIndexProximal, HumanBodyBones.RightIndexProximal);
            var last = B(HumanBodyBones.LeftLittleProximal, HumanBodyBones.RightLittleProximal) ?? B(HumanBodyBones.LeftRingProximal, HumanBodyBones.RightRingProximal)
                ?? B(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal);
            if (index == null || last == null) return arm;
            var fingers = (index.position + last.position) * 0.5f - arm.hand.position;
            var palm = Vector3.Cross(fingers, index.position - last.position) * arm.side;
            if (palm.sqrMagnitude < 1e-12f) return arm;
            var back = Quaternion.Inverse(arm.hand.rotation);
            arm.fingers = back * fingers.normalized;
            arm.palm = back * palm.normalized;
            arm.knowsHand = true;
            return arm;
        }

        /// <summary>Devolve true enquanto o mouse é das mãos, e a câmera deve ficar parada.</summary>
        public bool Tick(bool hold, Vector2 mouse, float dt) {
            if (!Possible || _session.Clips.TakesBody || _session.Pose.Active || _session.Rig.Suspended) {
                Now = State.Ready;
                foreach (var arm in _arms) { arm.on = false; arm.weight = 0f; }
                return false;
            }
            _since += dt;
            if (!hold) {
                if (Now == State.Moving) foreach (var arm in _arms) if (arm.on) { arm.on = false; arm.free = 0f; }
                Now = State.Ready;
            } else if (Now == State.Moving) {
                var outward = _arms[1].on ? mouse.x : -mouse.x;
                _goal.x = Mathf.Clamp(_goal.x + outward * DegreesPerUnit, -28f, 100f);
                _goal.y = Mathf.Clamp(_goal.y + mouse.y * DegreesPerUnit, -78f, 78f);
            } else {
                if (Now == State.Ready) _pull = Vector2.zero;
                Now = State.Choosing;
                _pull += mouse;
                if (_pull.magnitude >= Choice) Choose();
            }
            // Quem já estava no ar chega à posição nova sem dar um salto.
            var ease = 1f - Mathf.Exp(-dt / Mathf.Lerp(0.14f, 0.045f, _since / 0.4f));
            foreach (var arm in _arms) {
                if (arm.on) {
                    arm.weight = Mathf.MoveTowards(arm.weight, 1f, dt / Rise);
                    arm.at = Vector2.Lerp(arm.at, _goal, ease);
                } else if (arm.weight > 0f && (arm.free += dt) > Pause) arm.weight = Mathf.MoveTowards(arm.weight, 0f, dt / Fall);
            }
            return hold;
        }

        private void Choose() {
            var sideways = Mathf.Abs(_pull.x) > Mathf.Abs(_pull.y);
            // Para baixo não escolhe nada.
            if (!sideways && _pull.y < 0f) { _pull = Vector2.zero; return; }
            _arms[0].on = !sideways || _pull.x < 0f;
            _arms[1].on = !sideways || _pull.x > 0f;
            // Para o lado o braço sai aberto e baixo; para cima as duas sobem à frente do peito.
            _goal = sideways ? new Vector2(58f, -50f) : new Vector2(34f, -8f);
            // A mesma mão, ainda no ar, continua de onde está.
            if (sideways) foreach (var arm in _arms) if (arm.on && arm.weight > 0.3f) _goal = arm.at;
            foreach (var arm in _arms) if (arm.on && arm.weight <= 0f) arm.at = _goal;
            _since = 0f;
            Now = State.Moving;
        }

        /// <summary>Depois da animação, que todo quadro devolve os braços ao lugar.</summary>
        public void LateTick() {
            foreach (var arm in _arms)
                if (arm.weight > 0f && _session.Behaviours.TrackingState[arm.part] != VRC_AnimatorTrackingControl.TrackingType.Animation) Move(arm, Mathf.SmoothStep(0f, 1f, arm.weight));
        }

        private void Move(Arm arm, float weight) {
            Transform u = arm.limb.upper, l = arm.limb.lower, h = arm.hand;
            Quaternion u0 = u.localRotation, l0 = l.localRotation, h0 = h.localRotation;
            var body = _session.Avatar.transform.rotation;
            float yaw = arm.at.x * Mathf.Deg2Rad, up = arm.at.y * Mathf.Deg2Rad;
            var way = new Vector3(arm.side * Mathf.Sin(yaw) * Mathf.Cos(up), Mathf.Sin(up), Mathf.Cos(yaw) * Mathf.Cos(up));
            // Baixo ou bem aberto o braço estica; à frente e no alto o cotovelo dobra.
            var stretch = Mathf.Max(Mathf.SmoothStep(0f, 1f, (-arm.at.y - 12f) / 45f), Mathf.SmoothStep(0f, 1f, (arm.at.x - 48f) / 42f) * (1f - Mathf.Clamp01((arm.at.y - 25f) / 50f)));
            var elbow = new Vector3(arm.side * 0.75f, -0.8f, -0.35f);
            arm.limb.Reach(u.position + body * way * (arm.limb.Length * Mathf.Lerp(0.66f, 0.96f, stretch)), body * elbow, 170f);
            if (arm.knowsHand) {
                // Embaixo os dedos apontam para o chão, no meio para a frente, no alto para cima com a palma para a frente.
                var tilt = Mathf.Clamp(arm.at.y * 1.35f + 12f, -88f, 88f) * Mathf.Deg2Rad;
                var fore = Quaternion.Inverse(body) * (h.position - l.position).normalized;
                var fingers = new Vector3(fore.x * 0.65f, Mathf.Sin(tilt), Mathf.Cos(tilt)).normalized;
                var palm = new Vector3(0f, -Mathf.Cos(tilt), Mathf.Sin(tilt));
                var goal = body * Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(Quaternion.LookRotation(arm.fingers, arm.palm));
                // Metade do giro do pulso fica no antebraço, como num braço de verdade.
                var axis = (h.position - l.position).normalized;
                var turn = goal * Quaternion.Inverse(h.rotation);
                var twist = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(turn.x, turn.y, turn.z), axis), turn.w) * Mathf.Rad2Deg;
                l.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(0f, twist) * 0.5f, axis) * l.rotation;
                h.rotation = goal;
            }
            if (weight >= 1f) return;
            u.localRotation = Quaternion.Slerp(u0, u.localRotation, weight);
            l.localRotation = Quaternion.Slerp(l0, l.localRotation, weight);
            h.localRotation = Quaternion.Slerp(h0, h.localRotation, weight);
        }
    }
}
