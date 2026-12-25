using System;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using Random = UnityEngine.Random;
using Settings = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.CustomEyeLookSettings;
using Rotations = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Olhos e piscar do Eye Look, por cima das animações, como o VRChat faz sem rastreio ocular.
    /// Os tempos são nossos: o VRChat só documenta o que os dois controles (calmo/agitado, tímido/confiante) significam.
    /// </summary>
    public sealed class EyeSimulator {
        private const float Close = 0.07f, Reopen = 0.13f, ViewCone = 40f;

        private readonly PlaySession _session;
        private readonly Settings _set;
        private readonly SkinnedMeshRenderer _mesh;
        private readonly int[] _shapes = { -1, -1, -1 }; // piscar, olhar para cima, olhar para baixo
        private readonly float[] _base = new float[3], _wrote = { float.NaN, float.NaN, float.NaN };
        private Vector2 _goal, _look;
        private bool _atViewer, _active;
        private float _nextLook, _nextBlink = 2f, _blink = -1f;

        /// <summary>O avatar tem Eye Look configurado.</summary>
        public bool Available { get; }
        public bool Enabled { get; set; } = true;
        /// <summary>A demonstração do rosto está no comando dos olhos.</summary>
        internal bool Tracked { get; set; }
        /// <summary>O modelo do estúdio olha para um ponto certo, em vez de passear.</summary>
        internal Vector2? Fixed { get; set; }
        internal bool NoBlink { get; set; }
        /// <summary>Com o Face Tracking no comando, só pensa: quem escreve no rosto lê daqui.</summary>
        internal bool Dream { get; set; }
        /// <summary>Para onde os olhos apontam: -1 a 1, direita e cima positivas.</summary>
        public Vector2 Look => _look;
        public float Blink { get; private set; }

        internal EyeSimulator(PlaySession session) {
            _session = session;
            _set = session.Avatar.customEyeLookSettings;
            Available = session.Avatar.enableEyeLook;
            _mesh = _set.eyelidsSkinnedMesh;
            if (_set.eyelidType != VRCAvatarDescriptor.EyelidType.Blendshapes || _mesh == null || _mesh.sharedMesh == null || _set.eyelidsBlendshapes == null) return;
            for (var i = 0; i < 3 && i < _set.eyelidsBlendshapes.Length; i++)
                if (_set.eyelidsBlendshapes[i] < _mesh.sharedMesh.blendShapeCount) _shapes[i] = _set.eyelidsBlendshapes[i];
        }

        /// <summary>Numa cópia recém-vestida: a pálpebra volta ao que a animação deixou, mesmo que o original estivesse no meio de um piscar.</summary>
        internal void Unblink(EyeSimulator from) {
            for (var i = 0; i < 3; i++)
                if (_shapes[i] >= 0 && from._shapes[i] == _shapes[i] && Mathf.Approximately(from._mesh.GetBlendShapeWeight(_shapes[i]), from._wrote[i])) _mesh.SetBlendShapeWeight(_shapes[i], from._base[i]);
        }

        internal void LateTick(float dt) {
            if (Dream && Tracked) {
                Think(dt);
                _look = Vector2.Lerp(_look, _goal, 1f - Mathf.Exp(-dt * 25f));
                return;
            }
            if (!Available) return;
            var on = Enabled && !Tracked && _session.Behaviours.TrackingState[BodyPart.Eyes] != VRC_AnimatorTrackingControl.TrackingType.Animation;
            if (!on) {
                // A animação assume dali em diante; o que deixamos escrito não pode ficar preso.
                if (_active) Apply(Vector2.zero, 0f);
                _active = false;
                return;
            }
            _active = true;
            Think(dt);
            _look = Vector2.Lerp(_look, _goal, 1f - Mathf.Exp(-dt * 25f));
            Apply(_look, Blink);
        }

        private void Think(float dt) {
            var excited = _set.eyeMovement?.excitement ?? 0.5f;
            var confident = _set.eyeMovement?.confidence ?? 0.5f;
            _nextLook -= dt;
            if (_nextLook <= 0f) {
                _nextLook = Random.Range(0.6f, 2f) * Mathf.Lerp(2.2f, 0.6f, excited);
                _atViewer = Random.value < Mathf.Lerp(0.25f, 0.85f, confident);
                _goal = Vector2.Scale(Random.insideUnitCircle, new Vector2(0.8f, 0.45f)) * Mathf.Lerp(0.6f, 1f, excited);
            }
            if (_atViewer) _goal = Viewer() ?? Vector2.zero;
            if (Fixed is Vector2 look) _goal = look;
            if (NoBlink) {
                Blink = 0f;
                _blink = -1f;
                return;
            }

            if (_blink < 0f) {
                _nextBlink -= dt;
                if (_nextBlink <= 0f) _blink = 0f;
            }
            if (_blink < 0f) return;
            _blink += dt;
            Blink = _blink < Close ? _blink / Close : 1f - (_blink - Close) / Reopen;
            if (_blink < Close + Reopen) return;
            Blink = 0f;
            _blink = -1f;
            // Às vezes pisca duas vezes seguidas, como gente.
            _nextBlink = Random.value < 0.15f ? 0.1f : Random.Range(2f, 6f);
        }

        /// <summary>Direção de quem está olhando para o avatar, se estiver na frente dele.</summary>
        private Vector2? Viewer() {
            var view = _session.Walk?.View;
            if (view != null && view.View == ViewMode.First) return null;
            var camera = view != null ? view.Camera : Camera.main;
            if (_set.leftEye == null || _set.rightEye == null || camera == null) return null;
            var to = Quaternion.Inverse(_session.Avatar.transform.rotation) * (camera.transform.position - (_set.leftEye.position + _set.rightEye.position) * 0.5f);
            if (to.z <= 0f) return null;
            var yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            var pitch = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            if (Mathf.Abs(yaw) > ViewCone || Mathf.Abs(pitch) > ViewCone) return null;
            return new Vector2(Part(_set, yaw, _set.eyesLookingRight), Part(_set, pitch, _set.eyesLookingUp));
        }

        /// <summary>De um ângulo a partir da frente do rosto ao olhar de -1 a 1, pelos limites do avatar.</summary>
        /// <param name="usual">Limite de quem não tem ossos de olho configurados.</param>
        internal Vector2 Toward(float yaw, float pitch, Vector2 usual) => Toward(_set, !Tracked && Available, yaw, pitch, usual);

        internal static Vector2 Toward(in Settings set, bool bones, float yaw, float pitch, Vector2 usual) {
            if (!bones || set.leftEye == null || set.eyesLookingStraight == null || set.eyeGazeMode == Settings.EyeGazeMode.FaceTracking)
                return new Vector2(Mathf.Clamp(yaw / usual.x, -1f, 1f), Mathf.Clamp(pitch / usual.y, -1f, 1f));
            return new Vector2(Part(set, yaw, yaw >= 0f ? set.eyesLookingRight : set.eyesLookingLeft), Part(set, pitch, pitch >= 0f ? set.eyesLookingUp : set.eyesLookingDown));
        }

        private static float Part(in Settings set, float angle, Rotations limit) {
            if (limit == null || set.eyesLookingStraight == null) return 0f;
            var max = Quaternion.Angle(Safe(set.eyesLookingStraight.left), Safe(limit.left));
            return max < 1f ? 0f : Mathf.Clamp(angle / max, -1f, 1f);
        }

        private void Apply(Vector2 look, float blink) {
            Turn(_set, look);
            if (_set.eyelidType == VRCAvatarDescriptor.EyelidType.Blendshapes) {
                Shape(0, blink);
                if (_set.eyeGazeMode != Settings.EyeGazeMode.BoneRotation) return;
                Shape(1, Mathf.Max(0f, look.y) * (1f - blink));
                Shape(2, Mathf.Max(0f, -look.y) * (1f - blink));
            } else if (_set.eyelidType == VRCAvatarDescriptor.EyelidType.Bones) {
                Lid(_set.upperLeftEyelid, look.y, blink, r => r.upper.left);
                Lid(_set.upperRightEyelid, look.y, blink, r => r.upper.right);
                Lid(_set.lowerLeftEyelid, look.y, blink, r => r.lower.left);
                Lid(_set.lowerRightEyelid, look.y, blink, r => r.lower.right);
            }
        }

        /// <summary>Vira os dois olhos pelos ossos, dentro dos limites do avatar.</summary>
        internal static void Turn(in Settings set, Vector2 look) {
            if (set.eyeGazeMode == Settings.EyeGazeMode.FaceTracking) return;
            Turn(set, set.leftEye, look, r => r.left);
            Turn(set, set.rightEye, look, r => r.right);
        }

        private static void Turn(in Settings set, Transform eye, Vector2 look, Func<Rotations, Quaternion> side) {
            if (eye == null || set.eyesLookingStraight == null || set.eyesLookingUp == null || set.eyesLookingDown == null || set.eyesLookingLeft == null || set.eyesLookingRight == null) return;
            var straight = Safe(side(set.eyesLookingStraight));
            var back = Quaternion.Inverse(straight);
            var v = back * Quaternion.Slerp(straight, Safe(side(look.y >= 0f ? set.eyesLookingUp : set.eyesLookingDown)), Mathf.Abs(look.y));
            var h = back * Quaternion.Slerp(straight, Safe(side(look.x >= 0f ? set.eyesLookingRight : set.eyesLookingLeft)), Mathf.Abs(look.x));
            eye.localRotation = straight * h * v;
        }

        private void Lid(Transform lid, float up, float blink, Func<Settings.EyelidRotations, Quaternion> part) {
            if (lid == null || _set.eyelidsDefault == null || _set.eyelidsClosed == null) return;
            var open = Safe(part(_set.eyelidsDefault));
            var follow = up >= 0f ? _set.eyelidsLookingUp : _set.eyelidsLookingDown;
            if (follow != null) open = Quaternion.Slerp(open, Safe(part(follow)), Mathf.Abs(up));
            lid.localRotation = Quaternion.Slerp(open, Safe(part(_set.eyelidsClosed)), blink);
        }

        // Campo nunca preenchido vem como (0,0,0,0), que não é uma rotação.
        private static Quaternion Safe(Quaternion q) => q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w < 0.5f ? Quaternion.identity : q;

        /// <summary>Soma ao que a animação já fecha: um olho fechado por expressão não abre ao piscar.</summary>
        private void Shape(int i, float amount) {
            if (_shapes[i] < 0) return;
            var now = _mesh.GetBlendShapeWeight(_shapes[i]);
            // Valor diferente do que escrevemos = uma animação passou por ele neste quadro.
            if (!Mathf.Approximately(now, _wrote[i])) _base[i] = now;
            var value = Mathf.Max(_base[i], amount * 100f);
            if (!Mathf.Approximately(now, value)) _mesh.SetBlendShapeWeight(_shapes[i], value);
            _wrote[i] = value;
        }
    }
}
