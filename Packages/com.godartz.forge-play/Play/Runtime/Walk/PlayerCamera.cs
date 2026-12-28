using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDKBase;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    public enum ViewMode { First, Behind, Front }

    /// <summary>Câmera do modo andar: primeira pessoa com a cabeça escondida, ou terceira pessoa.</summary>
    public sealed class PlayerCamera : IDisposable {
        private const float MaxPitch = 85f, MostUp = 80f, MostDown = 70f, MaxHeadTurn = 75f, DegreesPerUnit = 2f, Smooth = 0.06f, OrbitBack = 0.1f;

        private readonly PlaySession _session;
        private readonly PlayerBody _body;
        private readonly HeadHider _hider;
        private readonly Transform _head, _neck;
        private readonly Vector3 _eyes;
        private readonly List<AudioListener> _muted = new List<AudioListener>();
        private readonly List<Camera> _idle = new List<Camera>();
        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private Vector3 _headAt;
        private bool _placed;
        private float _share;
        private float _distance = 1.6f;
        private Vector2 _orbit;
        private const float ZoomTime = FaceDemo.Travel, FaceFov = 30f, BaseFov = 60f;
        private Vector3 _faceAt;
        private Quaternion _faceTurn;
        private float _faceEye, _close, _nearer = 1f;
        private Vector2 _around;
        private FaceRig _rig;

        private float _study, _studyNear = 1f, _studySize = 1f;
        private Vector2 _studyTurn;
        private Vector3 _studyAt;
        private int _studied = -1;

        public Camera Camera { get; }
        public ViewMode View { get; private set; }
        /// <summary>Girando em volta do avatar, sem virar o corpo dele.</summary>
        public bool Orbiting { get; private set; }
        public float Yaw { get; set; }
        public float Pitch { get; set; }
        /// <summary>Quanto a plataforma giratória virou o avatar em relação à câmera, em terceira pessoa.</summary>
        public float Turned { get; set; }
        /// <summary>Rosto que a câmera acompanha de perto, ou null para voltar ao jogador.</summary>
        internal FaceRig Close { get; set; }
        /// <summary>Corpo em volta do qual a câmera gira enquanto se mexe nos ossos, ou null.</summary>
        internal PoseDesk Study { get; set; }
        /// <summary>De 0, com o jogador, a 1, no rosto.</summary>
        public float Closeness => Mathf.SmoothStep(0f, 1f, Mathf.Max(_close, _study));

        internal PlayerCamera(PlaySession session, PlayerBody body, Transform parent) {
            _session = session;
            _body = body;
            Yaw = body.Yaw;
            var animator = session.Rig.animator;
            if (animator.isHuman) {
                _head = animator.GetBoneTransform(HumanBodyBones.Head);
                _neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            }
            _eyes = session.EyesFromHead;

            var main = Camera.main;
            var go = new GameObject("Câmera") { tag = "MainCamera" };
            go.transform.SetParent(parent, false);
            Camera = go.AddComponent<Camera>();
            if (main != null) {
                Camera.clearFlags = main.clearFlags;
                Camera.backgroundColor = main.backgroundColor;
                Camera.allowHDR = main.allowHDR;
                Camera.allowMSAA = main.allowMSAA;
                Camera.depth = main.depth + 100f;
            }
            Camera.fieldOfView = BaseFov;
            Camera.farClipPlane = 1000f;
            // O Unity reclama de dois ouvintes ao mesmo tempo.
            foreach (var l in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                if (!l.enabled) continue;
                l.enabled = false;
                _muted.Add(l);
            }
            go.AddComponent<AudioListener>();
            // As câmeras da cena desenhariam tudo de novo por baixo desta, sem ninguém ver.
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                if (c == Camera || !c.enabled || c.targetTexture != null || c.targetDisplay != Camera.targetDisplay || c.transform.IsChildOf(session.Avatar.transform)) continue;
                c.enabled = false;
                _idle.Add(c);
            }
            UnityEngine.Camera.onPreCull += Before;
            UnityEngine.Camera.onPostRender += After;
            _hider = new HeadHider(session.Avatar.gameObject, _head, Camera);
        }

        internal void Look(PlayInput input) {
            if (Study != null) {
                _studyTurn.x = Mathf.DeltaAngle(0f, _studyTurn.x + input.look.x * DegreesPerUnit);
                _studyTurn.y = Mathf.Clamp(_studyTurn.y - input.look.y * DegreesPerUnit, -60f, 80f);
                if (input.zoom != 0f) _studyNear = Mathf.Clamp(_studyNear * (1f - input.zoom * 0.1f), 0.22f, 2f);
                input.look = Vector2.zero;
                input.zoom = 0f;
            } else if (Close != null) {
                // De perto o mouse gira em volta do rosto; o avatar não vira junto.
                _around.x = Mathf.Clamp(_around.x + input.look.x * DegreesPerUnit, -100f, 100f);
                _around.y = Mathf.Clamp(_around.y - input.look.y * DegreesPerUnit, -40f, 50f);
                if (input.zoom != 0f) _nearer = Mathf.Clamp(_nearer * (1f - input.zoom * 0.1f), 0.55f, 2.2f);
                input.look = Vector2.zero;
                input.zoom = 0f;
            }
            Orbiting = input.tab && View != ViewMode.First;
            if (Orbiting) {
                _orbit.x = Mathf.DeltaAngle(0f, _orbit.x + input.look.x * DegreesPerUnit);
                _orbit.y = Mathf.Clamp(Pitch + _orbit.y - input.look.y * DegreesPerUnit, -MaxPitch, MaxPitch) - Pitch;
            } else {
                Yaw += input.look.x * DegreesPerUnit;
                Pitch = Mathf.Clamp(Pitch - input.look.y * DegreesPerUnit, -MostUp, MostDown);
            }
            if (input.view) ToggleView();
            if (input.zoom != 0f) _distance = Mathf.Clamp(_distance * (1f - input.zoom * 0.1f), 0.6f, 8f);
        }

        public void ToggleView() => SetView(View == ViewMode.First ? ViewMode.Behind : ViewMode.First);

        public void SetView(ViewMode view) {
            View = view;
            if (view == ViewMode.First) { Yaw += Turned; Turned = 0f; }
            _orbit = Vector2.zero;
            _hider.Active = view == ViewMode.First;
        }

        /// <summary>Depois da animação: vira a cabeça e posiciona a câmera.</summary>
        internal void LateTick(float dt) {
            Follow(dt);
            Approach(dt);
            Circle(dt);
        }

        /// <summary>Leva a câmera do jogador até o rosto e de volta.</summary>
        private void Approach(float dt) {
            var rig = Close != null && Close.Alive ? Close : null;
            if (rig != null) {
                rig.Where(out var at, out var turn, out var eye);
                // Só o giro para os lados: com a cabeça inclinada a imagem não tomba.
                var ahead = Vector3.ProjectOnPlane(turn * Vector3.forward, Vector3.up);
                var flat = ahead.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(ahead) : _faceTurn;
                var soft = _close <= 0f ? 1f : 1f - Mathf.Exp(-dt * 8f);
                if (_close <= 0f) { _around = Vector2.zero; _nearer = 1f; }
                _faceAt = Vector3.Lerp(_faceAt, at, soft);
                _faceTurn = Quaternion.Slerp(_faceTurn, flat, soft);
                _faceEye = eye;
                _rig = rig;
            }
            _close = Mathf.MoveTowards(_close, rig != null ? 1f : 0f, dt / ZoomTime);
            var s = Closeness;
            // Saindo de dentro da cabeça, ela só aparece quando a câmera já está fora do rosto.
            _hider.Active = View == ViewMode.First && s < 0.25f;
            Camera.fieldOfView = Mathf.Lerp(BaseFov, FaceFov, s);
            if (s <= 0f) { _rig = null; return; }

            var side = _faceTurn * Quaternion.Euler(0f, 180f + _around.x, 0f) * Quaternion.Euler(_around.y, 0f, 0f);
            var center = _faceAt + Vector3.up * _faceEye * 0.02f;
            var far = _faceEye * 0.72f * _nearer;
            var count = Physics.SphereCastNonAlloc(center, _faceEye * 0.03f, side * Vector3.back, _hits, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (_hits[i].distance > 0f && !_hits[i].transform.IsChildOf(_session.Avatar.transform) && !(_rig.Alive && _hits[i].transform.IsChildOf(_rig.session.Avatar.transform)))
                    far = Mathf.Min(far, Mathf.Max(_faceEye * 0.3f, _hits[i].distance));
            var t = Camera.transform;
            // Por ângulos, e não pelo caminho mais curto: na meia-volta a imagem viraria de cabeça para baixo.
            Vector3 a = t.eulerAngles, b = side.eulerAngles;
            // Dá a volta no avatar em vez de atravessar a cabeça dele.
            Vector3 from = t.position - center, to = side * Vector3.back * far;
            float fromFar = new Vector2(from.x, from.z).magnitude, toFar = new Vector2(to.x, to.z).magnitude;
            // De dentro dos olhos ela primeiro sai para a frente e só depois se vira.
            var first = View == ViewMode.First;
            float move = first ? Mathf.SmoothStep(0f, 1f, _close / 0.6f) : s, spin = first ? Mathf.SmoothStep(0f, 1f, (_close - 0.25f) / 0.75f) : s;
            var way = fromFar < _faceEye * 0.1f ? b.y + 180f : Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
            var spot = Quaternion.Euler(0f, Mathf.LerpAngle(way, b.y + 180f, s), 0f) * Vector3.forward * Mathf.Lerp(fromFar, toFar, move) + Vector3.up * Mathf.Lerp(from.y, to.y, move);
            t.SetPositionAndRotation(center + spot, Quaternion.Euler(Mathf.LerpAngle(a.x, b.x, spin), Mathf.LerpAngle(a.y, b.y, spin), 0f));
        }

        /// <summary>Gira em volta do corpo em que se mexe. De perto, o centro passa a ser o osso escolhido.</summary>
        private void Circle(float dt) {
            var desk = Study;
            if (desk != null) {
                var body = desk.Subject;
                var t = body.Avatar.transform;
                var eye = body.Body.EyeHeight;
                if (_studied != desk.Turn) {
                    _studied = desk.Turn;
                    // Começa de frente, um pouco de lado, para os braços e as pernas aparecerem separados.
                    _studyTurn = new Vector2(Mathf.DeltaAngle(0f, t.eulerAngles.y + 194f), 6f);
                    _studyNear = 1f;
                }
                var at = t.position + Vector3.up * eye * 0.62f;
                if (desk.Editor.Bones.TryGetValue(desk.Editor.Selected, out var bone) && bone != null) at = Vector3.Lerp(at, bone.position, Mathf.InverseLerp(0.85f, 0.4f, _studyNear));
                var soft = _study <= 0f ? 1f : 1f - Mathf.Exp(-dt * 6f);
                _studyAt = Vector3.Lerp(_studyAt, at, soft);
                _studySize = Mathf.Lerp(_studySize, eye, soft);
            }
            _study = Mathf.MoveTowards(_study, desk != null ? 1f : 0f, dt / 0.6f);
            if (_study <= 0f) return;
            var s = Mathf.SmoothStep(0f, 1f, _study);
            _hider.Active = View == ViewMode.First && s < 0.25f;
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, 40f, s);
            var side = Quaternion.Euler(_studyTurn.y, _studyTurn.x, 0f);
            var far = _studySize * 2.55f * _studyNear;
            var count = Physics.SphereCastNonAlloc(_studyAt, _studySize * 0.05f, side * Vector3.back, _hits, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (_hits[i].distance > 0f && _hits[i].transform.GetComponentInParent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>() == null) far = Mathf.Min(far, Mathf.Max(_studySize * 0.35f, _hits[i].distance));
            var c = Camera.transform;
            Vector3 a = c.eulerAngles, from = c.position - _studyAt, to = side * Vector3.back * far;
            float fromFar = new Vector2(from.x, from.z).magnitude, toFar = new Vector2(to.x, to.z).magnitude;
            var way = fromFar < _studySize * 0.12f ? _studyTurn.x + 180f : Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
            // Dá a volta no corpo em vez de atravessá-lo.
            var spot = Quaternion.Euler(0f, Mathf.LerpAngle(way, _studyTurn.x + 180f, s), 0f) * Vector3.forward * Mathf.Lerp(fromFar, toFar, s) + Vector3.up * Mathf.Lerp(from.y, to.y, s);
            c.SetPositionAndRotation(_studyAt + spot, Quaternion.Euler(Mathf.LerpAngle(a.x, _studyTurn.y, s), Mathf.LerpAngle(a.y, _studyTurn.x, s), 0f));
        }

        /// <summary>
        /// Deitado: o corpo já vem virado pelo colchão. Aqui o quadril dobra, as mãos descansam e a cabeça olha para onde a câmera aponta.
        /// </summary>
        private void Lying(float dt, Chair bed) {
            var t = _session.Avatar.transform;
            var animator = _session.Rig.animator;
            var k = Mathf.SmoothStep(0f, 1f, _body.Lain);
            var eye = _session.Body.EyeHeight;
            var look = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 right = t.right, up = t.up, ahead = t.forward;
            Transform Bone(HumanBodyBones b) => animator.isHuman ? animator.GetBoneTransform(b) : null;
            void Bend(HumanBodyBones b, float degrees) { var bone = Bone(b); if (bone != null) bone.rotation = Quaternion.AngleAxis(degrees * k, right) * bone.rotation; }
            void Point(HumanBodyBones from, HumanBodyBones to, Vector3 goal) {
                Transform a = Bone(from), b = Bone(to);
                if (a == null || b == null) return;
                a.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(b.position - a.position, goal - a.position), k) * a.rotation;
            }
            Bend(HumanBodyBones.Spine, 7f);
            Bend(HumanBodyBones.Chest, 7f);
            var hips = Bone(HumanBodyBones.Hips);
            var chest = Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
            if (bed.OnSide) {
                // De lado, encolhido: uma perna mais dobrada que a outra e as mãos perto do rosto.
                Bend(HumanBodyBones.LeftUpperLeg, -38f);
                Bend(HumanBodyBones.LeftLowerLeg, 44f);
                Bend(HumanBodyBones.RightUpperLeg, -62f);
                Bend(HumanBodyBones.RightLowerLeg, 68f);
                if (chest != null) {
                    var rest = chest.position + ahead * eye * 0.17f - up * eye * 0.13f;
                    Point(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, chest.position + ahead * eye * 0.03f - up * eye * 0.2f);
                    Point(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, chest.position + ahead * eye * 0.02f - up * eye * 0.22f + right * eye * 0.03f);
                    Point(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, rest + up * eye * 0.03f);
                    Point(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, rest);
                }
            } else {
                foreach (var b in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg }) Bend(b, -PlayerBody.Tilt);
                // As mãos cruzadas na barriga.
                if (hips != null) {
                    var belly = hips.position + up * eye * 0.13f + ahead * eye * 0.1f;
                    foreach (var (upper, lower, hand, side) in new[] { (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, -1f), (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 1f) }) {
                        var arm = Bone(upper);
                        if (arm != null) Point(upper, lower, arm.position - up * eye * 0.17f + right * side * eye * 0.06f + ahead * eye * 0.02f);
                        Point(lower, hand, belly + right * side * eye * 0.03f);
                    }
                }
            }
            if (_head != null) {
                // O rosto segue o olhar até onde um pescoço deixa.
                var front = Quaternion.AngleAxis(14f * k, right) * ahead;
                var to = Vector3.RotateTowards(front, look * Vector3.forward, MaxHeadTurn * Mathf.Deg2Rad, 0f);
                var turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(front, to), (1f - _session.Clips.Weight) * (1f - _study));
                if (_neck != null) _neck.rotation = Quaternion.Slerp(Quaternion.identity, turn, 0.45f) * _neck.rotation;
                _head.rotation = Quaternion.Slerp(Quaternion.identity, turn, _neck != null ? 0.55f : 1f) * _head.rotation;
                // Depois de assentar, o corpo não procura mais o travesseiro: virar o rosto não o arrasta.
                if (_body.Lain < 1f) _body.HeadIn = Vector3.Lerp(_body.HeadIn, Quaternion.Inverse(t.rotation) * (_head.position - t.position), 1f - Mathf.Exp(-dt * 10f));
            }
            var at = _head != null ? _head.position : t.position + up * eye;
            Camera.nearClipPlane = Mathf.Clamp(eye * 0.02f, 0.005f, 0.05f);
            _placed = false;
            if (View == ViewMode.First) {
                Camera.transform.SetPositionAndRotation(at + look * (_eyes * (eye / _session.Body.DefaultEyeHeight)), look);
                return;
            }
            if (!Orbiting) _orbit = _orbit.sqrMagnitude < 0.01f ? Vector2.zero : _orbit * Mathf.Exp(-dt / OrbitBack);
            look = Quaternion.Euler(Pitch + _orbit.y, Yaw + _orbit.x + (View == ViewMode.Front ? 180f : 0f), 0f);
            var pivot = at + Vector3.up * eye * 0.18f;
            var far = _distance * eye;
            var count = Physics.SphereCastNonAlloc(pivot, 0.08f, look * Vector3.back, _hits, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (_hits[i].distance > 0f && !_hits[i].transform.IsChildOf(t) && !_hits[i].transform.IsChildOf(bed.Root)) far = Mathf.Min(far, _hits[i].distance);
            Camera.transform.SetPositionAndRotation(pivot + look * Vector3.back * far, look);
        }

        private void Follow(float dt) {
            if (_body.Chair is { Lies: true } bed) { Lying(dt, bed); return; }
            var turn = Quaternion.Euler(0f, _body.Yaw, 0f);
            var tracked = _session.Behaviours.TrackingState[BodyPart.Head] != VRC_AnimatorTrackingControl.TrackingType.Animation;
            // Um movimento de teste ou a pose manual também são donos da cabeça.
            var held = _session.Rig.Suspended || _session.Pose.Holds(HumanBodyBones.Head) || _session.Pose.Holds(HumanBodyBones.Neck);
            // Mexendo nos ossos a cabeça olha reto, sem seguir a câmera de antes.
            var free = held ? 0f : (1f - _session.Clips.Weight) * (1f - _study);
            if (_head != null && tracked && free > 0f) {
                // O pescoço faz parte do movimento, como numa pessoa.
                // Sentado o corpo não gira com a câmera, então a cabeça vira sozinha.
                var side = Mathf.Clamp(Mathf.DeltaAngle(_body.Yaw, Yaw + Turned), -MaxHeadTurn, MaxHeadTurn) * free;
                if (Mathf.Abs(side) > 0.01f) {
                    if (_neck != null) _neck.rotation = Quaternion.AngleAxis(side * 0.4f, Vector3.up) * _neck.rotation;
                    _head.rotation = Quaternion.AngleAxis(side * (_neck != null ? 0.6f : 1f), Vector3.up) * _head.rotation;
                }
                var axis = Quaternion.Euler(0f, _body.Yaw + side, 0f) * Vector3.right;
                if (_neck != null) _neck.rotation = Quaternion.AngleAxis(Pitch * free * 0.35f, axis) * _neck.rotation;
                _head.rotation = Quaternion.AngleAxis(Pitch * free * (_neck != null ? 0.45f : 0.8f), axis) * _head.rotation;
            }

            var eye = _session.Body.EyeHeight;
            var scale = eye / _session.Body.DefaultEyeHeight;
            var look = Quaternion.Euler(Pitch, Yaw, 0f);
            Camera.nearClipPlane = Mathf.Clamp(eye * 0.02f, 0.005f, 0.05f);

            if (View == ViewMode.First) {
                // Suaviza só o balanço da animação: a altura da postura vem direto, para a câmera sair junto com o corpo.
                var motion = _session.Rig.Motion;
                var share = motion != null ? motion.Weight : 0f;
                var posture = motion != null ? motion.HeadAt * share : Vector3.zero;
                // Ao começar a andar ou parar, a altura troca de dono: o que sai da postura entra na parte suavizada, senão a câmera pula.
                if (_placed && motion != null) _headAt -= motion.HeadAt * (share - _share);
                _share = share;
                var at = Quaternion.Inverse(turn) * ((_head != null ? _head.position : _body.Feet + Vector3.up * eye * _body.Upright) - _body.Feet) - posture;
                _headAt = _placed ? Vector3.Lerp(_headAt, at, 1f - Mathf.Exp(-dt / Smooth)) : at;
                _placed = true;
                var offset = _head != null ? look * (_eyes * scale) : Vector3.zero;
                Camera.transform.SetPositionAndRotation(_body.Feet + turn * (_headAt + posture) + offset, look);
                return;
            }

            _placed = false;
            // Ao soltar o Tab a câmera volta para trás do avatar.
            if (!Orbiting) _orbit = _orbit.sqrMagnitude < 0.01f ? Vector2.zero : _orbit * Mathf.Exp(-dt / OrbitBack);
            look = Quaternion.Euler(Pitch + _orbit.y, Yaw + _orbit.x, 0f);
            var pivot = _body.Feet + Vector3.up * eye * Mathf.Max(0.45f, _body.Upright) * 0.95f;
            if (View == ViewMode.Front) look = Quaternion.Euler(Pitch + _orbit.y, Yaw + _orbit.x + 180f, 0f);
            var back = look * Vector3.back;
            var far = _distance * eye;
            var radius = Mathf.Min(0.1f, eye * 0.1f);
            var count = Physics.SphereCastNonAlloc(pivot, radius, back, _hits, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            // O encosto da cadeira fica colado nas costas: se contasse, a câmera entraria na cabeça.
            var chair = _body.Chair?.Root;
            for (var i = 0; i < count; i++)
                if (_hits[i].distance > 0f && !_hits[i].transform.IsChildOf(_session.Avatar.transform)
                    && (chair == null || !_hits[i].transform.IsChildOf(chair))) far = Mathf.Min(far, _hits[i].distance);
            Camera.transform.SetPositionAndRotation(pivot + back * far, look);
        }

        private void Before(Camera c) { if (c == Camera) ShadowReach.Enter(); }
        private void After(Camera c) { if (c == Camera) ShadowReach.Leave(); }

        public void Dispose() {
            UnityEngine.Camera.onPreCull -= Before;
            UnityEngine.Camera.onPostRender -= After;
            ShadowReach.Leave();
            _hider.Dispose();
            foreach (var c in _idle) if (c != null) c.enabled = true;
            foreach (var l in _muted) if (l != null) l.enabled = true;
            if (Camera != null) Object.Destroy(Camera.gameObject);
        }
    }
}
