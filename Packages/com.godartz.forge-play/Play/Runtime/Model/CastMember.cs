using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Uma das cópias que posam no estúdio, com tudo o que é só dela: movimento, dedos, rosto e olhar.
    /// Roupa e cores ficam nos parâmetros da própria cópia. Quem não está sendo editado para onde está e não pesa.
    /// </summary>
    internal sealed class CastMember {
        private const float FaceSmooth = 0.12f, NeckYaw = 55f, NeckPitch = 32f;
        // Uma roupa que troca com animação ainda termina antes de a cópia parar.
        private const float Settle = 2f, Glance = 0.6f, Still = 0.2f, Moved = 0.05f;

        private readonly StudioModel _cast;
        private readonly float[] _face = new float[FaceKeys.Count], _speed = new float[FaceKeys.Count], _show = new float[FaceKeys.Count];
        private float _awake = Settle, _still;
        private StillSkin _skin;
        private Vector3 _seen, _faced;

        public int number = 1;
        public FixedCopy copy;
        public ModelMove move;
        /// <summary>O jeito desta vez, ou null: a pose como foi feita.</summary>
        public PoseTwist twist;
        /// <summary>O clipe da pose do Forge que está nela, com os dedos que tocam o corpo.</summary>
        public AnimationClip posed;
        /// <summary>O selo dela, onde ele fica na pose de agora e a peça que o mostra.</summary>
        public SealLook seal;
        public SealTrack track;
        public SealProp prop;
        /// <summary>O guarda-chuva, a flor ou a cadeira da pose, e a cor dele.</summary>
        public PoseProp item;
        public int itemColor;
        public readonly Quaternion[] handRest = new Quaternion[2];
        public Vector3 sealFrom;
        public Quaternion sealFacing;
        private readonly Transform[] _hand = new Transform[2];
        public ModelMove[] own;
        public FaceRig rig;
        public readonly List<StudioModel.Shape> shapes = new List<StudioModel.Shape>();
        /// <summary>A pose do Forge vista no espelho.</summary>
        public bool flip;
        public bool paused, blinks = true;
        public float speed = 1f, follow = 0.35f, cardAmount = 1f;
        public ModelGaze gaze = ModelGaze.Camera;
        public Vector2 look;
        public FaceStep card;
        public readonly HandShape[] hands = new HandShape[2];
        public readonly bool[] autoHand = { true, true }, clipHand = new bool[2], gestureHand = new bool[2];
        public readonly float[] amount = { 1f, 1f };

        public CastMember(StudioModel cast) => _cast = cast;

        public bool Present => copy != null && copy.Alive;
        public Transform Body => copy.Avatar.transform;
        /// <summary>Parada como estava: animação, rosto e olhos não gastam nada.</summary>
        public bool Resting { get; private set; }

        public Transform Hand(int side) => _hand[side];

        public void Unseal() {
            prop?.Dispose();
            prop = null;
        }

        public void DropItem() {
            item?.Dispose();
            item = null;
        }

        /// <summary>O que ela segura e a foto tem de mostrar.</summary>
        public void Held(List<Vector3> to) {
            prop?.Corners(to);
            item?.Corners(to);
        }

        public void Arrive(FixedCopy made, PlaySession session) {
            copy = made;
            for (var i = 0; i < 2; i++) _hand[i] = made.Session.Rig.animator.GetBoneTransform(i == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            made.Model = this;
            made.Params.Set(BuiltinParams.GestureLeft, 0f, "Estúdio");
            made.Params.Set(BuiltinParams.GestureRight, 0f, "Estúdio");
            rig = new FaceRig(made.Session, made);
            shapes.Clear();
            foreach (var mesh in rig.meshes)
                for (var i = 0; i < mesh.sharedMesh.blendShapeCount; i++) {
                    var name = mesh.sharedMesh.GetBlendShapeName(i);
                    // Nomes sem letras são separadores da lista, sem nada dentro.
                    if (name.Any(char.IsLetter)) shapes.Add(new StudioModel.Shape { mesh = mesh, index = i, name = name });
                }
            card = null;
            Array.Clear(_face, 0, _face.Length);
            own = null;
            paused = false;
            _skin = new StillSkin(made.Avatar.gameObject);
            // Espelhos e câmera de fotos precisam conhecer as peças novas.
            FixedCopies.Touch();
            Stir();
        }

        public void Leave() {
            Unseal();
            DropItem();
            track = null;
            _skin?.Dispose();
            _skin = null;
            copy = null;
            rig = null;
            shapes.Clear();
            own = null;
            card = null;
        }

        // Descanso ---------------------------------------------------------------------------

        /// <summary>Algo mudou nela: fica acordada o bastante para mostrar.</summary>
        public void Stir(float time = Settle) => _awake = Mathf.Max(_awake, time);

        /// <summary>Chamado uma vez por quadro. Verdadeiro quando ela pode ficar como está.</summary>
        public bool Rests(float dt) {
            Resting = Calm(dt);
            if (!Resting) _skin.Free();
            return Resting;
        }

        /// <summary>No fim do quadro em que ela está parada.</summary>
        public void Hold() {
            _skin.Hold();
            Carry(false);
        }

        /// <summary>O selo vai com a mão, depois de tudo o que mexe nela.</summary>
        public void Carry(bool moved) {
            if (track != null) _cast.CarrySeal(this, moved);
            item?.Follow(this, moved);
        }

        private bool Calm(float dt) {
            if (_cast.Editing(this)) {
                _awake = Settle;
                return false;
            }
            if (gaze == ModelGaze.Camera || gaze == ModelGaze.You || gaze == ModelGaze.Each) {
                // A câmera parou em outro lugar: ela acorda só para olhar para lá.
                var at = Body.InverseTransformPoint(Goal);
                _still = (at - _seen).sqrMagnitude < 0.00002f ? _still + dt : 0f;
                _seen = at;
                if (_still > Still && (at - _faced).magnitude > Moved) Stir(Glance);
                if (_awake > 0f) _faced = at;
            }
            if (_awake <= 0f) return true;
            _awake -= dt;
            return false;
        }

        private Vector3 Goal => gaze == ModelGaze.You ? _cast.Eyes : gaze == ModelGaze.Each && _cast.Partner(this) is Vector3 face ? face : _cast.Camera.Position;

        internal float Step(float dt) => paused || !_cast.Editing(this) ? 0f : dt * speed;

        // Mira -------------------------------------------------------------------------------

        /// <summary>O raio passa pelo corpo dela, dos pés à cabeça.</summary>
        public bool Over(Ray ray, out float far) {
            far = float.MaxValue;
            if (!Present) return false;
            var animator = copy.Session.Rig.animator;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips), head = animator.GetBoneTransform(HumanBodyBones.Head), left = animator.GetBoneTransform(HumanBodyBones.LeftFoot), right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (hips == null || head == null || left == null || right == null) return false;
            var room = copy.Session.Body.EyeHeight * 0.13f;
            var top = head.position + (head.position - hips.position) * 0.25f;
            for (var i = 0; i <= 5; i++) {
                Near(Vector3.Lerp(hips.position, top, i / 5f), ref far);
                Near(Vector3.Lerp(left.position, hips.position, i / 5f), ref far);
                Near(Vector3.Lerp(right.position, hips.position, i / 5f), ref far);
            }
            return far < float.MaxValue;

            void Near(Vector3 at, ref float best) {
                var along = Vector3.Dot(at - ray.origin, ray.direction);
                if (along > 0f && along < best && (ray.GetPoint(along) - at).sqrMagnitude < room * room) best = along;
            }
        }

        // Rosto e olhar ----------------------------------------------------------------------

        internal void Drive(float dt) {
            if (rig == null) return;
            var eyes = copy.Session.Eyes;
            eyes.NoBlink = !blinks || !_cast.Editing(this) || _cast.Camera.Shooting || card != null && card.face[FaceKeys.Find("EyeClosedLeft")[0]] > 0.3f;
            // O Face Tracking só é ligado quando há o que mostrar: sem ele o avatar pisca e olha pelo Eye Look dele.
            if (card != null && !rig.Active && rig.Any) {
                rig.Begin();
                eyes.Dream = true;
            }
            if (!rig.Active) return;
            var far = 0f;
            for (var k = 0; k < _face.Length; k++) {
                var goal = card != null ? card.face[k] * cardAmount : 0f;
                _face[k] = Mathf.Clamp01(Mathf.SmoothDamp(_face[k], goal, ref _speed[k], FaceSmooth, Mathf.Infinity, dt));
                far = Mathf.Max(far, _face[k], goal);
            }
            if (card == null && far < 0.004f) {
                rig.End();
                eyes.Dream = false;
                Array.Clear(_face, 0, _face.Length);
                return;
            }
            var face = _show;
            Array.Copy(_face, face, face.Length);
            if (rig.HasEyes) {
                var at = eyes.Look;
                // A expressão que já olha para um lado manda mais que o olhar natural.
                if (gaze == ModelGaze.Natural && card != null && Lateral(card.face)) at = Vector2.zero;
                else for (var i = 0; i < Sides.Length; i++) face[Sides[i]] = 0f;
                Raise(face, "EyeLookRight", at.x);
                Raise(face, "EyeLookLeft", -at.x);
                Raise(face, "EyeLookUp", at.y);
                Raise(face, "EyeLookDown", -at.y);
                Raise(face, "EyeClosed", eyes.Blink);
            }
            rig.Apply(face);
        }

        private static readonly int[] Sides = FaceKeys.Find("EyeLook");
        private static bool Lateral(float[] face) => Sides.Any(k => face[k] > 0f);

        private static void Raise(float[] face, string name, float v) {
            if (v <= 0f) return;
            foreach (var k in Keys(name)) face[k] = Mathf.Max(face[k], v);
        }

        private static readonly Dictionary<string, int[]> _keys = new Dictionary<string, int[]>();
        private static int[] Keys(string name) => _keys.TryGetValue(name, out var k) ? k : _keys[name] = FaceKeys.Find(name);

        /// <summary>A pose do quadro já está nos ossos: a cabeça vira por cima dela e os olhos ficam com o que falta.</summary>
        internal void BeforeEyes(float dt) {
            if (rig == null) return;
            var eyes = copy.Session.Eyes;
            if (gaze == ModelGaze.Natural) { eyes.Fixed = null; return; }
            var animator = copy.Session.Rig.animator;
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            var neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            rig.Where(out var at, out var turn, out _);
            var to = gaze == ModelGaze.Manual ? turn * Quaternion.Euler(-look.y * 25f, look.x * 35f, 0f) * Vector3.forward : Goal - at;
            var angles = Angles(turn, to);
            // Atrás dele não há o que olhar: a cabeça não dá a volta.
            var seen = Mathf.InverseLerp(130f, 95f, Mathf.Abs(angles.x));
            if (follow > 0f && head != null && seen > 0f) {
                var part = new Vector2(Mathf.Clamp(angles.x, -NeckYaw, NeckYaw), Mathf.Clamp(angles.y, -NeckPitch, NeckPitch)) * (follow * seen);
                var by = turn * Quaternion.Euler(-part.y, part.x, 0f) * Quaternion.Inverse(turn);
                if (neck != null) {
                    neck.rotation = Quaternion.Slerp(Quaternion.identity, by, 0.4f) * neck.rotation;
                    head.rotation = Quaternion.Slerp(Quaternion.identity, by, 0.6f) * head.rotation;
                } else head.rotation = by * head.rotation;
                if (gaze != ModelGaze.Manual) {
                    rig.Where(out _, out turn, out _);
                    angles = Angles(turn, to);
                }
            }
            eyes.Fixed = gaze == ModelGaze.Manual ? look : eyes.Toward(angles.x, angles.y, new Vector2(32f, 24f)) * seen;
        }

        private static Vector2 Angles(Quaternion turn, Vector3 to) {
            to = Quaternion.Inverse(turn) * to;
            return new Vector2(Mathf.Atan2(to.x, to.z), Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude)) * Mathf.Rad2Deg;
        }

        internal void AfterEyes() {
            if (rig == null) return;
            rig.LateApply();
            foreach (var s in shapes) {
                if (!s.on || s.mesh == null) continue;
                var now = s.mesh.GetBlendShapeWeight(s.index);
                // Valor diferente do que escrevemos = outra animação passou por ele: é para ele que se volta.
                if (!Mathf.Approximately(now, s.wrote)) s.under = now;
                s.wrote = s.value * 100f;
                if (!Mathf.Approximately(now, s.wrote)) s.mesh.SetBlendShapeWeight(s.index, s.wrote);
            }
        }
    }
}
