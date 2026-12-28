using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    public enum Posture { Standing, Crouching, Prone }

    /// <summary>
    /// Cápsula que anda e colide. É separada do avatar, que só copia a posição dela.
    /// Velocidades padrão de um mundo do VRChat, e os mesmos números do simulador oficial de mundos.
    /// </summary>
    public sealed class PlayerBody : IDisposable {
        public const float WalkSpeed = 2f, RunSpeed = 4f, StrafeSpeed = 2f, JumpImpulse = 3f;
        private const float CrouchFactor = 0.35f, ProneFactor = 0.15f;
        // No chão o teclado responde na hora. No ar o embalo do pulo fica, e as teclas somam por segundo cinco vezes a velocidade de andar.
        private const float AirPush = 5f;
        /// <summary>Espaço apertado um instante antes de tocar o chão ainda vale.</summary>
        private const float JumpMemory = 0.1f;
        // Trocar de postura: a maior parte do caminho no começo. Tempo fixo mais um tanto por quanto muda; levantar é mais rápido.
        private const float PostureBase = 0.28f, PosturePerUpright = 0.48f, RiseFactor = 0.75f;
        private const float FallLimit = 30f, MaxRadius = 0.2f, MaxStep = 0.3f;
        private const string Source = "Andar";
        private static readonly string[] Motion = { BuiltinParams.VelocityX, BuiltinParams.VelocityY, BuiltinParams.VelocityZ, BuiltinParams.VelocityMagnitude, BuiltinParams.AngularY };

        private readonly PlaySession _session;
        private readonly CharacterController _capsule;
        private readonly Vector3 _start;
        private readonly float _startYaw;
        /// <summary>Para onde volta quem cai do mapa.</summary>
        internal Vector3 Home { get; set; }
        private Vector2 _speed;
        private float _fall, _yaw, _upright = 1f, _jump, _lift;
        private float _from = 1f, _to = 1f, _time, _duration;
        private bool _grounded = true, _keysUp;
        private float _spun;

        /// <summary>Do pé da cama, 0, a deitado, 1.</summary>
        internal float Lain { get; private set; }
        /// <summary>Onde a cabeça fica no corpo deitado, medido pela câmera.</summary>
        internal Vector3 HeadIn { get; set; }
        private Vector3 _bedFrom;
        private Quaternion _bedTurn;
        private const float LieTime = 1.3f;
        /// <summary>Quanto o tronco sobe do colchão em quem está de costas, em graus.</summary>
        internal const float Tilt = 30f;

        /// <summary>Cadeira em uso, ou null.</summary>
        internal Chair Chair { get; private set; }

        public Posture Posture { get; private set; }
        public Vector3 Position => _capsule.transform.position;
        /// <summary>Onde o avatar aparece: degraus viram uma subida curta em vez de um tranco.</summary>
        public Vector3 Feet => Position + Vector3.up * _lift;
        public float Yaw => _yaw;
        public float Upright => _upright;
        public bool Grounded => _grounded;
        /// <summary>Altura da cápsula em pé, em metros.</summary>
        public float Height => _capsule.height;

        internal PlayerBody(PlaySession session, Transform parent) {
            _session = session;
            var t = session.Avatar.transform;
            _start = Home = t.position;
            _startYaw = _yaw = t.eulerAngles.y;
            var go = new GameObject("Corpo") { layer = 2 }; // Ignore Raycast
            go.transform.SetParent(parent, false);
            go.transform.position = _start;
            _capsule = go.AddComponent<CharacterController>();
            _capsule.slopeLimit = 50f;
            _capsule.minMoveDistance = 0f;
            Fit();
            foreach (var c in session.Avatar.GetComponentsInChildren<Collider>(true))
                if (c.gameObject.activeInHierarchy && c.enabled) Physics.IgnoreCollision(_capsule, c);
        }

        /// <summary>Acompanha a altura do avatar, que pode mudar durante o teste.</summary>
        private void Fit() {
            var height = Mathf.Max(0.2f, _session.Body.EyeHeight * 1.08f);
            if (Mathf.Approximately(height, _capsule.height)) return;
            _capsule.height = height;
            _capsule.radius = Mathf.Min(MaxRadius, height * 0.3f);
            _capsule.skinWidth = _capsule.radius * 0.1f;
            _capsule.stepOffset = Mathf.Min(MaxStep, height * 0.35f);
            // A cápsula flutua a espessura da pele; subir o centro deixa os pés no chão.
            _capsule.center = new Vector3(0f, height * 0.5f + _capsule.skinWidth, 0f);
        }

        public void Teleport(Vector3 position, float yaw) {
            _capsule.enabled = false;
            _capsule.transform.position = position;
            _capsule.enabled = true;
            _yaw = yaw;
            _fall = _lift = _jump = 0f;
            _speed = Vector2.zero;
        }

        /// <summary>Leva os pés ao chão livre mais perto do ponto, já sem assento nem impulso. Falso se não há lugar; aí nada muda.</summary>
        internal bool Arrive(Vector3 target, float yaw) {
            Fit();
            Physics.SyncTransforms();
            for (var i = 0; i < 60; i++) {
                // Espiral de ângulo áureo, do ponto até uns 2 m em volta.
                var spot = target + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (0.26f * Mathf.Sqrt(i));
                if (!Ground(spot, out var floor) || !Free(floor)) continue;
                Chair = null;
                Lain = 0f;
                _session.Body.Seated = false;
                Teleport(floor, yaw);
                _grounded = true;
                // O avatar vai junto agora e a física recomeça: senão cabelo e roupa esticariam pelo mapa.
                _session.Avatar.transform.SetPositionAndRotation(floor, Quaternion.Euler(0f, yaw, 0f));
                _session.Clips.ResetPhysics();
                return true;
            }
            return false;
        }

        private bool Ground(Vector3 at, out Vector3 floor) {
            floor = at;
            var best = float.NegativeInfinity;
            var flat = false;
            foreach (var h in Physics.RaycastAll(at + Vector3.up * 0.5f, Vector3.down, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) {
                if (h.transform.IsChildOf(_session.Avatar.transform) || h.point.y <= best) continue;
                best = h.point.y;
                flat = h.normal.y > 0.8f;
                floor = h.point;
            }
            return flat;
        }

        private bool Free(Vector3 floor) {
            var r = _capsule.radius + 0.05f;
            foreach (var c in Physics.OverlapCapsule(floor + Vector3.up * (r + 0.05f), floor + Vector3.up * Mathf.Max(r + 0.06f, Height - r + 0.05f), r, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(_session.Avatar.transform)) return false;
            return true;
        }

        /// <summary>Levado por uma plataforma: não conta como andar nem como virar.</summary>
        internal void Carry(Vector3 by, float degrees) {
            if (Chair != null) return;
            _capsule.Move(by);
            _spun = degrees;
        }

        internal void Sit(Chair chair) {
            Chair = chair;
            Posture = Posture.Standing;
            _keysUp = false;
            _capsule.enabled = false;
            Lain = 0f;
            HeadIn = Vector3.up * _session.Body.EyeHeight;
            _bedFrom = _session.Avatar.transform.position;
            _bedTurn = _session.Avatar.transform.rotation;
            _session.Body.Seated = !chair.Lies;
        }

        /// <summary>Levanta de onde estiver.</summary>
        internal void Rise() { if (Chair != null) Stand(); }

        private void Stand() {
            var exit = Chair.Exit;
            Chair = null;
            Lain = 0f;
            _session.Body.Seated = false;
            Teleport(exit, _yaw);
            _grounded = true;
        }

        /// <summary>Sentado quem manda é a cadeira: o quadril fica no assento, seja qual for a pose do avatar.</summary>
        private void TickSeated(float dt) {
            _yaw = Chair.Yaw;
            MoveUpright(1f, dt);
            var a = _session.Rig.animator;
            var hips = a.isHuman ? a.GetBoneTransform(HumanBodyBones.Hips) : null;
            var goal = Chair.Seat;
            if (hips != null) goal += Vector3.up * _session.Body.EyeHeight * 0.07f - (hips.position - a.transform.position);
            var ease = 1f - Mathf.Exp(-dt * 10f);
            _capsule.transform.position = Vector3.Lerp(Position, goal, ease);
            var p = _session.Params;
            foreach (var n in Motion) p.Set(n, 0f, Source);
            p.Set(BuiltinParams.Grounded, 1f, Source);
            p.Set(BuiltinParams.Upright, _upright, Source);
            var t = _session.Avatar.transform;
            t.SetPositionAndRotation(Position, Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, _yaw, 0f), ease));
        }

        /// <summary>O corpo todo se deita: a cabeça vai para o travesseiro e o resto sai dela, em qualquer tamanho de avatar.</summary>
        private void TickLying(float dt) {
            _yaw = Chair.Yaw;
            MoveUpright(1f, dt);
            Lain = Mathf.MoveTowards(Lain, 1f, dt / LieTime);
            var k = Mathf.SmoothStep(0f, 1f, Lain);
            var eye = _session.Body.EyeHeight;
            var face = Quaternion.Euler(0f, _yaw, 0f);
            var a = Tilt * Mathf.Deg2Rad;
            var turn = Chair.OnSide ? Quaternion.LookRotation(face * Vector3.forward, face * Vector3.left)
                : Quaternion.LookRotation(face * new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)), face * new Vector3(0f, Mathf.Sin(a), -Mathf.Cos(a)));
            var head = Chair.Seat + Vector3.up * (eye * (Chair.OnSide ? 0.15f : 0.3f) + (Chair.OnSide ? 0.13f : 0f));
            var now = Quaternion.Slerp(_bedTurn, turn, k);
            var at = Vector3.Lerp(_bedFrom, head - turn * HeadIn, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * eye * 0.12f);
            _capsule.transform.position = Chair.Seat;
            var p = _session.Params;
            foreach (var n in Motion) p.Set(n, 0f, Source);
            p.Set(BuiltinParams.Grounded, 1f, Source);
            p.Set(BuiltinParams.Upright, _upright, Source);
            _session.Avatar.transform.SetPositionAndRotation(at, now);
        }

        internal void Tick(PlayInput input, float yaw, float dt) {
            if (dt <= 0f) return;
            Fit();
            if (Chair != null) {
                // Quem sentou ainda andando não levanta no mesmo instante.
                if (input.move == Vector2.zero) _keysUp = true;
                if ((_session.Body.Seated || Chair.Lies) && !input.jump && (!_keysUp || input.move == Vector2.zero)) { if (Chair.Lies) TickLying(dt); else TickSeated(dt); return; }
                Stand();
                input.jump = false;
            }
            var spin = Mathf.DeltaAngle(_yaw + _spun, yaw);
            var turned = spin / dt;
            _spun = 0f;
            _yaw = yaw;

            if (input.crouch) Posture = Posture == Posture.Crouching ? Posture.Standing : Posture.Crouching;
            if (input.prone) Posture = Posture == Posture.Prone ? Posture.Standing : Posture.Prone;

            var seated = _session.Body.Seated;
            var free = !seated && !_session.Behaviours.LocomotionDisabled;
            var wish = free ? Vector2.ClampMagnitude(input.move, 1f) : Vector2.zero;
            var factor = Posture == Posture.Standing ? 1f : Posture == Posture.Crouching ? CrouchFactor : ProneFactor;
            var most = new Vector2(StrafeSpeed, input.run ? RunSpeed : WalkSpeed) * factor;
            if (_grounded || seated) _speed = Vector2.Scale(wish, most);
            else {
                // Virar no ar não muda para onde o corpo já ia.
                var kept = Quaternion.Euler(0f, -spin, 0f) * new Vector3(_speed.x, 0f, _speed.y);
                _speed = new Vector2(Push(kept.x, wish.x, most.x, dt), Push(kept.z, wish.y, most.y, dt));
            }

            _jump = input.jump ? JumpMemory : _jump - dt;
            if (_grounded && _jump > 0f && free) { _fall = JumpImpulse; _grounded = false; _jump = 0f; }
            else if (_grounded) _fall = 0f;
            // Metade da gravidade antes e metade depois de mover: a altura do pulo não depende dos quadros por segundo.
            var pull = _grounded || seated ? 0f : Physics.gravity.y * dt;
            if (seated) _fall = 0f;

            var before = Position;
            var side = Quaternion.Euler(0f, _yaw, 0f) * new Vector3(_speed.x, 0f, _speed.y);
            // Colado ao chão: desce junto degraus e rampas em vez de cair em cada um.
            var stick = _grounded && !seated ? _capsule.stepOffset : 0f;
            var flags = _capsule.Move((side + Vector3.up * (_fall + pull * 0.5f)) * dt);
            _fall += pull;
            if ((flags & CollisionFlags.Above) != 0 && _fall > 0f) _fall = 0f;
            if (seated) _grounded = true;
            else if (stick > 0f) {
                var level = Position;
                if ((_capsule.Move(Vector3.down * stick) & CollisionFlags.Below) != 0) _grounded = true;
                else { Place(level); _grounded = false; }
            } else _grounded = _fall <= 0f && (flags & CollisionFlags.Below) != 0;

            Smooth(before, stick > 0f && _grounded, dt);

            if (Position.y < Home.y - FallLimit) Teleport(Home, _yaw);

            var target = Posture == Posture.Standing ? 1f : Posture == Posture.Crouching ? BodyStates.CrouchUpright : BodyStates.ProneUpright;
            MoveUpright(target, dt);

            // Velocidade que aconteceu de verdade: empurrar uma parede não anima o andar.
            var moved = Quaternion.Euler(0f, -_yaw, 0f) * ((Position - before) / dt);
            var p = _session.Params;
            p.Set(BuiltinParams.VelocityX, Clean(moved.x), Source);
            p.Set(BuiltinParams.VelocityY, _grounded ? 0f : _fall, Source);
            p.Set(BuiltinParams.VelocityZ, Clean(moved.z), Source);
            p.Set(BuiltinParams.VelocityMagnitude, new Vector3(Clean(moved.x), _grounded ? 0f : _fall, Clean(moved.z)).magnitude, Source);
            p.Set(BuiltinParams.AngularY, turned, Source);
            p.Set(BuiltinParams.Grounded, _grounded ? 1f : 0f, Source);
            p.Set(BuiltinParams.Upright, _upright, Source);

            _session.Avatar.transform.SetPositionAndRotation(Feet, Quaternion.Euler(0f, _yaw, 0f));
        }

        /// <summary>Um eixo no ar: a tecla empurra até a velocidade de andar, e nunca freia quem já passou dela.</summary>
        private static float Push(float now, float way, float most, float dt) {
            var by = way * most * AirPush * dt;
            return by > 0f ? Mathf.Max(now, Mathf.Min(now + by, most)) : by < 0f ? Mathf.Min(now, Mathf.Max(now + by, -most)) : now;
        }

        /// <summary>Vai da altura atual até a nova, rápido no começo e freando no fim. Mudar de ideia no meio parte de onde está.</summary>
        private void MoveUpright(float target, float dt) {
            if (target != _to) {
                _from = _upright;
                _to = target;
                _time = 0f;
                _duration = (PostureBase + PosturePerUpright * Mathf.Abs(_to - _from)) * (_to > _from ? RiseFactor : 1f);
            }
            _time += dt;
            var left = 1f - Mathf.Clamp01(_time / Mathf.Max(0.001f, _duration));
            _upright = Mathf.Lerp(_to, _from, left * left * left);
        }

        /// <summary>O que subiu ou desceu além do que uma rampa daria é um degrau: o corpo leva um instante para acompanhar.</summary>
        private void Smooth(Vector3 before, bool walking, float dt) {
            _lift *= Mathf.Exp(-dt / 0.06f);
            if (!walking) return;
            var moved = Position - before;
            var slope = new Vector2(moved.x, moved.z).magnitude * 0.6f;
            var step = Mathf.Abs(moved.y) - slope;
            if (step > 0f) _lift = Mathf.Clamp(_lift - Mathf.Sign(moved.y) * step, -_capsule.stepOffset, _capsule.stepOffset);
        }

        private void Place(Vector3 p) {
            _capsule.enabled = false;
            _capsule.transform.position = p;
            _capsule.enabled = true;
        }

        private static float Clean(float v) => Mathf.Abs(v) < 0.02f ? 0f : v;

        public void Dispose() {
            var p = _session.Params;
            if (Chair != null) _session.Body.Seated = false;
            foreach (var n in Motion) p.Set(n, 0f, Source);
            p.Set(BuiltinParams.Grounded, 1f, Source);
            p.Set(BuiltinParams.Upright, 1f, Source);
            if (_session.Avatar != null) _session.Avatar.transform.SetPositionAndRotation(_start, Quaternion.Euler(0f, _startYaw, 0f));
            if (_capsule != null) Object.Destroy(_capsule.gameObject);
        }
    }
}
