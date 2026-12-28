using System;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>O espelho pessoal: onde ele fica, o que ele segue, o arraste e a prévia de calibração.</summary>
    internal sealed class PersonalMirror : IDisposable {
        private const float Ahead = 1.15f, SnapStep = 15f, MaxPitch = 85f, Nearest = 0.25f, Farthest = 8f, TurnSpeed = 4f, MarkTime = 2.5f;
        private static readonly HumanBodyBones[] Tracked = {
            HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.Hips, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot
        };

        private readonly PlaySession _session;
        private readonly PlayerBody _body;
        private readonly PlayerCamera _look;
        private readonly MirrorView _view;
        private readonly Transform _handle;
        private readonly Transform[] _dots = new Transform[Tracked.Length], _bones = new Transform[Tracked.Length];
        private readonly Material _red, _green;
        private Vector3 _at, _localAt, _grip;
        private Quaternion _turn = Quaternion.identity, _localTurn = Quaternion.identity;
        private MirrorTracking _follows;
        private float _far, _pitch, _yaw, _rayYaw;
        private float _marked;
        private WallPage _page;
        private GameObject _pin;
        private Label _pinText;
        private readonly Outline _outline = new Outline();
        private readonly Transform _parent;
        private bool _entered, _snapped, _wasVisible, _wasPosed;

        public bool Visible => _view.Visible;
        public bool Holding { get; private set; }
        /// <summary>O que está na mão é a bola de girar.</summary>
        public bool Turning { get; private set; }
        public bool Calibrating { get; private set; }
        /// <summary>Preso a um ponto do mundo: não acompanha ninguém e não sai do lugar com o clique.</summary>
        public bool Locked { get; private set; }
        /// <summary>A mira está no vidro e o mouse se mexeu há pouco: contorno e botão à vista.</summary>
        public bool Marked => _marked > 0f;
        private MirrorTracking Follows => Locked ? MirrorTracking.World : Mirrors.Tracking;
        public Vector2Int Pixels => _view.Pixels;

        public PersonalMirror(PlaySession session, PlayerBody body, PlayerCamera look, MirrorGroups groups, Transform parent) {
            _session = session;
            _body = body;
            _look = look;
            _parent = parent;
            // Do tamanho do avatar, para caber inteiro a um passo de distância.
            var eye = session.Body.EyeHeight;
            _view = new MirrorView(groups, parent, look.Camera, eye * 0.95f, eye * 1.35f, false, null) { Clear = true };
            _view.Hide();
            _red = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.9f, 0.22f, 0.21f) };
            _green = new Material(Shader.Find("Unlit/Color")) { color = ScreenHud.Active };
            _handle = Ball("Girar", _red, eye * 0.06f);
            _handle.localPosition = _view.Glass.localPosition + Vector3.right * (_view.Width * 0.5f + eye * 0.07f);
            var a = session.Rig.animator;
            for (var i = 0; i < _dots.Length; i++) {
                _dots[i] = Ball("Ponto", _green, eye * 0.022f);
                _bones[i] = a.isHuman ? a.GetBoneTransform(Tracked[i]) : null;
            }
        }

        private Transform Ball(string name, Material paint, float size) {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.layer = PhotoCamera.HiddenLayer;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(_view.Root, false);
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = paint;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        public void Toggle() {
            if (!Visible) {
                // Travado, volta para onde foi deixado.
                if (!Locked) Front();
                _view.Show();
                return;
            }
            if (Calibrating) {
                _wasVisible = false;
                Calibrate(false);
                return;
            }
            Release();
            _view.Hide();
        }

        /// <summary>Prende o espelho no ponto em que está, ou o solta para seguir o avatar de novo.</summary>
        public void Lock(bool on) {
            if (Locked == on) return;
            Release();
            Locked = on;
            if (on && !Visible) { Front(); _view.Show(); }
            Store();
        }

        /// <summary>À frente de quem olha, em pé no chão.</summary>
        public void Front() {
            Release();
            _pitch = 0f;
            _yaw = _look.Yaw;
            _turn = Quaternion.Euler(0f, _yaw, 0f);
            _at = _body.Position + _turn * Vector3.forward * (_session.Body.EyeHeight * Ahead) + _view.Glass.localPosition;
            Store();
        }

        /// <summary>Prévia de alinhamento: pose IK com os pontos dos rastreadores marcados no vidro. Não calibra nada.</summary>
        public void Calibrate(bool on) {
            if (Calibrating == on) return;
            Calibrating = on;
            if (on) {
                Locked = false;
                _wasVisible = Visible;
                _wasPosed = _session.Body.IKPose;
                _session.Body.IKPose = true;
                Front();
                if (!Visible) _view.Show();
                return;
            }
            _session.Body.IKPose = _wasPosed;
            Release();
            if (!_wasVisible) _view.Hide();
        }

        // O que ele segue -----------------------------------------------------------

        private void Reference(out Vector3 at, out Quaternion turn) {
            at = Vector3.zero;
            turn = Quaternion.identity;
            if (_follows == MirrorTracking.World) return;
            at = _body.Position;
            if (_follows == MirrorTracking.Playspace) return;
            at = _look.View == ViewMode.First ? _look.Camera.transform.position : at + Vector3.up * (_session.Body.EyeHeight * _body.Upright);
            turn = Quaternion.Euler(_look.Pitch, _look.Yaw, 0f);
        }

        private void Store() {
            _follows = Follows;
            Reference(out var at, out var turn);
            _localAt = Quaternion.Inverse(turn) * (_at - at);
            _localTurn = Quaternion.Inverse(turn) * _turn;
        }

        // Arraste -------------------------------------------------------------------

        private static bool HasHandle => Mirrors.Personal.grabbable && Mirrors.Personal.immersive;

        /// <summary>O espelho está na mira e pode ser pego. Invisível ele não captura nada.</summary>
        public bool Look(Ray ray, out float far, out bool handle) {
            far = 0f;
            handle = false;
            if (!Visible || Locked || !Mirrors.Personal.grabbable || Mirrors.Personal.opacity < 0.02f) return false;
            if (HasHandle) {
                var to = _handle.position - ray.origin;
                var along = Vector3.Dot(to, ray.direction);
                if (along > 0f && (to - ray.direction * along).magnitude < _session.Body.EyeHeight * 0.05f) {
                    far = along;
                    return handle = true;
                }
            }
            return _view.Hit(ray, out far);
        }

        /// <summary>A mira está no vidro, dê ou não para pegar.</summary>
        public bool Over(Ray ray, out float far) {
            far = 0f;
            return Visible && Mirrors.Personal.opacity >= 0.02f && _view.Hit(ray, out far);
        }

        /// <summary>Contorno e botão aparecem quando a mira entra ou o mouse anda, e somem se ele fica parado: o reflexo é o que importa.</summary>
        public void Mark(bool over, bool moved) {
            if (!over) { _marked = 0f; _entered = false; return; }
            if (moved || !_entered) _marked = MarkTime;
            _entered = true;
            _marked -= Time.unscaledDeltaTime;
        }

        /// <summary>O botão de travar. Devolve a dica, ou null se a mira não está nele.</summary>
        public string AimPin(Ray ray, bool use, ref float wheel) {
            if (!Marked || _pin == null || !_pin.activeSelf) return null;
            var hint = _page.Aim(ray, use, false, ref wheel);
            return string.IsNullOrEmpty(hint) ? null : hint;
        }

        private void MakePin() {
            const float wide = 520f, tall = 96f;
            _page = new WallPage(_parent, "Travar espelho", wide, tall) { Viewer = _session.Avatar.transform };
            var x = 0f;
            _pinText = _page.Button(WallPage.Area(_page.Root, 0f, 0f, wide, tall, WallPage.Back), ref x, "", "Clique: prende o espelho neste ponto, ou solta", () => _session.Walk.ToggleMirrorLock(), 0f, wide, tall, 40f, () => Locked);
            _page.Switch();
            // O fundo da página é opaco: cantos redondos deixariam pontas pretas no vidro.
            ScreenUi.Round(_pinText.parent, 0f);
            var size = _view.Width * 0.5f;
            _pin = _page.Show(_view.Root, "Travar", new Rect(0f, 0f, wide, tall), _view.Glass.localPosition + new Vector3(0f, _view.Height * 0.5f - size * tall / wide * 0.75f, -0.004f), new Vector2(size, size * tall / wide), true).gameObject;
            _pin.layer = PhotoCamera.HiddenLayer;
        }

        public void Take(Ray ray, float far, bool handle) {
            Holding = true;
            Turning = handle;
            _far = far;
            _rayYaw = YawOf(ray);
            _grip = Quaternion.Euler(0f, -_rayYaw, 0f) * (_at - ray.GetPoint(far));
            Angles();
        }

        public void Release() => Holding = Turning = false;

        private static float YawOf(Ray ray) => Mathf.Atan2(ray.direction.x, ray.direction.z) * Mathf.Rad2Deg;

        private void Angles() {
            var e = _turn.eulerAngles;
            _pitch = Mathf.DeltaAngle(0f, e.x);
            _yaw = e.y;
        }

        public void Reach(float zoom) {
            if (Mirrors.Personal.immersive) _far = Mathf.Clamp(_far * (1f + zoom * 0.1f), Nearest, Farthest);
        }

        public void Turn(Vector2 by) {
            _yaw += by.x * TurnSpeed;
            _pitch = Mathf.Clamp(_pitch + by.y * TurnSpeed, -MaxPitch, MaxPitch);
        }

        /// <summary>Depois da câmera deste quadro.</summary>
        public void LateTick(Ray ray) {
            var marked = Visible && (Marked || Holding);
            _outline.Draw(marked ? _view.Glass.gameObject : null, _look.Camera);
            if (marked && _pin == null) MakePin();
            if (_pin != null && _pin.activeSelf != (marked && !Holding)) _pin.SetActive(marked && !Holding);
            if (marked) {
                WallPage.Set(_pinText, Locked ? "Destravar" : "Travar no mundo");
                _page.Tick();
            }
            if (!Visible) return;
            var o = Mirrors.Personal;
            if (Holding && !o.grabbable) Release();
            var snapNow = o.snap && !_snapped && !Locked;
            _snapped = o.snap;
            if (Holding || snapNow) {
                if (!Holding) Angles();
                else if (!Turning) {
                    var now = YawOf(ray);
                    _yaw += Mathf.DeltaAngle(_rayYaw, now);
                    _rayYaw = now;
                    _at = ray.GetPoint(_far) + Quaternion.Euler(0f, now, 0f) * _grip;
                }
                _turn = o.snap ? Quaternion.Euler(Mathf.Round(_pitch / SnapStep) * SnapStep, Mathf.Round(_yaw / SnapStep) * SnapStep, 0f) : Quaternion.Euler(_pitch, _yaw, 0f);
                Store();
            } else if (_follows != Follows) Store(); // troca a referência sem sair do lugar
            else {
                Reference(out var at, out var turn);
                _at = at + turn * _localAt;
                _turn = turn * _localTurn;
            }
            _view.Pose(_at, _turn);
            _view.World = o.world;
            _view.Others = o.others;
            _view.Ui = o.ui;
            _view.Border = o.border;
            _view.Opacity = o.opacity;
            if (_handle.gameObject.activeSelf != HasHandle) _handle.gameObject.SetActive(HasHandle);
            for (var i = 0; i < _dots.Length; i++) {
                var show = Calibrating && _bones[i] != null;
                if (_dots[i].gameObject.activeSelf != show) _dots[i].gameObject.SetActive(show);
                if (show) _dots[i].position = _view.Seen(i == 0 ? Eyes() : _bones[i].position);
            }
            _view.LateTick();
        }

        /// <summary>O ponto da cabeça é o dos olhos, onde ficaria o visor; o osso fica no pescoço.</summary>
        private Vector3 Eyes() => _bones[0].position + _bones[0].rotation * Quaternion.Inverse(_session.HeadRest) * _session.EyesFromHead * (_session.Body.EyeHeight / _session.Body.DefaultEyeHeight);

        public void Dispose() {
            if (Calibrating) _session.Body.IKPose = _wasPosed;
            _page?.Dispose();
            _outline.Dispose();
            _view.Dispose();
            Object.Destroy(_red);
            Object.Destroy(_green);
        }
    }
}
