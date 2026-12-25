using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Enquadramentos prontos.</summary>
    public enum PhotoFrame { Face, Bust, Body }

    /// <summary>
    /// Câmera de fotos. O que aparece no visor e o que vai para o arquivo passam pelo mesmo caminho,
    /// só muda o tamanho, então a foto sai igual à prévia. Fechada, não desenha nada.
    /// </summary>
    public sealed class PhotoCamera : IDisposable {
        private const float MaxPitch = 89f, BlurScale = 3f, MaxBlur = 0.03f, SmoothSecond = 0.05f, LevelSpeed = 6f, FocusSpeed = 12f, FarFocus = 100f;
        public const float Seconds = 5f;
        private const int PaperSide = 64, PaperFoot = 296, Dollies = 3, ThumbWidth = 240, ThumbHeight = 135;
        private static readonly int ShaderMode = Shader.PropertyToID("_VRChatCameraMode");

        private readonly PlaySession _session;
        private readonly PlayerCamera _view;
        private readonly PlayerBody _body;
        private readonly ScreenUi _screen;
        private readonly GameObject _root;
        private readonly Camera _camera, _backdrop;
        private readonly PhotoLensHook _hook;
        private readonly Material _finish, _cut;
        private readonly LayerSwap _self, _others, _items;
        private readonly LensBody _lens;
        private readonly Transform _head;
        private readonly Queue<Action> _done = new Queue<Action>();
        private readonly PhotoDolly[] _dollies = new PhotoDolly[Dollies];
        private readonly RenderTexture[] _thumbs = new RenderTexture[FilterOrder.Length];
        private readonly PhotoPrints _prints;
        private RenderTexture _preview, _interface, _shownInterface, _white, _probe;
        private RemoteCopy _copy;
        private int _copies;
        private Vector3 _at;
        private Quaternion _turn = Quaternion.identity;
        private bool _placed, _settled, _raw, _shooting, _clean, _probing, _pickManual, _dollyStream;
        private float _timer, _probed = 1.5f;
        private int _thumb, _dolly;
        private PhotoShot _before;
        private bool _beforePortrait;

        public static readonly string[] FrameNames = { "Rosto", "Busto", "Corpo inteiro" };
        /// <summary>O enquadramento pronto em uso, até a câmera ser movida.</summary>
        public PhotoFrame? Framed { get; private set; }

        /// <summary>A ordem em que os filtros aparecem.</summary>
        internal static readonly PhotoFilter[] FilterOrder = {
            PhotoFilter.None, PhotoFilter.Film, PhotoFilter.Blueprint, PhotoFilter.Glitch, PhotoFilter.Speed, PhotoFilter.Hypno,
            PhotoFilter.Pixel, PhotoFilter.Sketch, PhotoFilter.Sparkle, PhotoFilter.Trippy, PhotoFilter.Old
        };

        public PhotoOptions Options { get; }
        public PhotoShot Shot { get; private set; }
        public PhotoDolly Dolly => _dollies[_dolly];
        /// <summary>Qual dos três trajetos está em uso.</summary>
        public int DollyIndex {
            get => _dolly;
            set { Dolly.Stop(); _dolly = (value + Dollies) % Dollies; }
        }
        /// <summary>Tira uma foto em cada ponto do trajeto.</summary>
        public bool DollyShoots { get; set; }
        /// <summary>Liga a transmissão local só enquanto o trajeto toca.</summary>
        public bool DollyStreams { get; set; }
        /// <summary>Quadros do emoji animado já tirados, ou zero.</summary>
        public int Recorded { get; private set; }
        /// <summary>Mantém as miniaturas dos filtros atualizadas com o que a lente vê.</summary>
        public bool WantThumbs { get; set; }
        internal RenderTexture Thumb(int i) => _thumbs[i];
        public bool HasRemote => !_others.Empty;
        public bool HasItems => !_items.Empty;
        /// <summary>O adesivo sai sempre sem cenário.</summary>
        public bool ShowsWorld => Shot.world && Options.mode != PhotoMode.Sticker;
        private bool Green => Shot.green && Options.mode != PhotoMode.Sticker;
        /// <summary>Sem cenário e sem tela verde, o fundo do arquivo é transparente.</summary>
        public bool Transparent => !ShowsWorld && !Green;
        /// <summary>Abertura em uso. No automático ela fecha quando o assunto chega perto, para o rosto inteiro ficar nítido.</summary>
        public float Aperture => Shot.focus == PhotoFocus.Auto ? Mathf.Clamp(4.2f / Mathf.Max(FocusAt, 0.1f), PhotoShot.MinAperture, 11f) : Shot.aperture;
        public bool Open { get; private set; }
        /// <summary>Tamanho da prévia em pixels da tela.</summary>
        public Vector2Int PreviewSize { get; set; } = new Vector2Int(640, 360);
        internal RenderTexture Preview => _preview;
        internal Camera Camera => _camera;
        /// <summary>Painéis e menu da tela, quando a máscara os leva para a foto.</summary>
        internal RenderTexture Interface => _shownInterface;
        /// <summary>Distância que está nítida agora.</summary>
        public float FocusAt { get; private set; } = 1.5f;
        /// <summary>Pinta na prévia o que está em foco. Nunca vai para a foto.</summary>
        public bool ShowFocus { get; set; }
        /// <summary>Segundos que faltam para a foto, ou zero.</summary>
        public float Countdown => _timer;
        public int Saving { get; private set; }
        public bool Busy => _shooting || Saving > 0;
        /// <summary>Arquivos da última foto.</summary>
        public IReadOnlyList<string> LastFiles { get; private set; } = new string[0];
        public bool ShowPath { get; set; } = true;
        public event Action<string> Said;
        public event Action Flash;

        /// <summary>Imagem limpa, sem controles, enquanto a transmissão local está ligada. A janela de transmissão lê daqui.</summary>
        public static RenderTexture Stream { get; private set; }
        /// <summary>Abre a janela de transmissão. Quem tem janelas é o editor.</summary>
        public static Action StreamWanted;

        /// <summary>Camada que o jogador vê e a câmera de fotos não: corpo da lente, percurso e espelho pessoal.</summary>
        internal static int HiddenLayer => LayerSwap.Unused(3);

        internal PhotoCamera(PlaySession session, PlayerCamera view, PlayerBody body, ScreenUi screen, Transform parent) {
            _session = session;
            _view = view;
            _body = body;
            _screen = screen;
            Options = PhotoOptions.Load();
            for (var i = 0; i < Dollies; i++) _dollies[i] = new PhotoDolly();
            // Continua de onde a posição ativa parou. Um lugar fixo no mundo não serve para outro teste.
            Shot = Options.slots[Options.slot].saved ? Options.slots[Options.slot].Copy() : new PhotoShot();
            _placed = Shot.saved && Shot.anchor != PhotoAnchor.World;
            if (!_placed) { Shot.anchor = PhotoAnchor.User; Shot.rotation = Quaternion.identity; Shot.mirrored = false; }
            var a = session.Rig.animator;
            _head = a.isHuman ? a.GetBoneTransform(HumanBodyBones.Head) : null;
            // A primeira camada livre é do espelho facial.
            _self = new LayerSwap(LayerSwap.Unused(1));
            _others = new LayerSwap(LayerSwap.Unused(2));
            _items = new LayerSwap(LayerSwap.Unused(4));
            _prints = new PhotoPrints(parent, Collect);
            _finish = new Material(Shader.Find("Hidden/GodArtz/Forge/Photo"));
            _cut = new Material(Shader.Find("Hidden/GodArtz/Forge/Cutout"));

            _root = new GameObject("Câmera de fotos");
            _root.transform.SetParent(parent, false);
            _camera = _root.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.allowHDR = true;
            _camera.allowMSAA = true;
            _camera.nearClipPlane = 0.01f;
            _camera.farClipPlane = 1000f;
            // Depois dos espelhos, antes do jogador.
            _camera.depth = view.Camera.depth - 0.5f;
            _camera.depthTextureMode = DepthTextureMode.Depth;
            // Fotografa o mesmo quadro com fundo branco; a diferença entre as duas imagens é a transparência.
            _backdrop = new GameObject("Fundo branco").AddComponent<Camera>();
            _backdrop.transform.SetParent(_root.transform, false);
            _backdrop.enabled = false;
            _backdrop.allowHDR = _backdrop.allowMSAA = true;
            _backdrop.nearClipPlane = _camera.nearClipPlane;
            _backdrop.farClipPlane = _camera.farClipPlane;
            _backdrop.depth = _camera.depth - 0.1f;
            _backdrop.clearFlags = CameraClearFlags.SolidColor;
            _backdrop.backgroundColor = Color.white;
            _hook = _root.AddComponent<PhotoLensHook>();
            _hook.finish = Finish;
            _lens = new LensBody(parent, HiddenLayer);
            Camera.onPreCull += Before;
            Camera.onPostRender += After;
        }

        // Abrir e fechar --------------------------------------------------------

        public void Toggle() { if (Open) Close(); else Show(); }

        public void Show() {
            if (Open) return;
            Open = true;
            if (!_placed) Front();
            _settled = false;
            Collect();
            _camera.enabled = true;
        }

        /// <summary>À frente de quem olha, apontada para o mesmo lado.</summary>
        private void Front() {
            Shot.position = Vector3.forward * (_session.Body.EyeHeight * 1.1f);
            _placed = true;
        }

        public void Close() {
            if (!Open) return;
            Open = false;
            Framed = null;
            if (_before != null) {
                // O enquadramento pronto é emprestado: a posição do usuário volta para o lugar dela.
                Shot.anchor = _before.anchor;
                Shot.position = _before.position;
                Shot.rotation = _before.rotation;
                Shot.mirrored = _before.mirrored;
                Shot.lookAtMe = _before.lookAtMe;
                Shot.fov = _before.fov;
                Options.portrait = _beforePortrait;
                _before = null;
            }
            _timer = 0f;
            StopDolly();
            _camera.enabled = _backdrop.enabled = false;
            WantThumbs = false;
            _lens.Hide();
            _screen.Target = null;
            Free();
            Drop(ref _interface);
            Drop(ref _shownInterface);
            Drop(ref _probe);
            for (var i = 0; i < _thumbs.Length; i++) Drop(ref _thumbs[i]);
            StoreSlot();
            Options.Save();
        }

        /// <summary>O avatar ou a cópia remota pode ter mudado.</summary>
        private void Collect() {
            _self.Collect(_session.Avatar.gameObject);
            _copy = _session.Others;
            _copies = FixedCopies.Version;
            _others.Collect(FixedCopies.Roots(_copy));
            _items.Collect(_prints.Root, _session.Walk?.Props);
        }

        // Lugar -----------------------------------------------------------------

        private void Frame(PhotoAnchor anchor, out Vector3 at, out Quaternion turn) {
            at = anchor == PhotoAnchor.World ? Vector3.zero : _body.Feet + Vector3.up * (_session.Body.EyeHeight * _body.Upright);
            turn = anchor == PhotoAnchor.User ? Quaternion.Euler(_view.Pitch, _view.Yaw, 0f) : Quaternion.identity;
        }

        private void Pose(out Vector3 at, out Quaternion turn) {
            Frame(Shot.anchor, out var p, out var r);
            at = p + r * Shot.position;
            turn = r * Shot.rotation;
        }

        private void SetPose(Vector3 at, Quaternion turn) {
            Frame(Shot.anchor, out var p, out var r);
            Shot.position = Quaternion.Inverse(r) * (at - p);
            Shot.rotation = Quaternion.Inverse(r) * turn;
        }

        /// <summary>Troca o que a câmera acompanha sem tirá-la do lugar.</summary>
        public void SetAnchor(PhotoAnchor anchor) {
            Pose(out var at, out var turn);
            Shot.anchor = anchor;
            SetPose(at, turn);
        }

        /// <summary>Liga ou desliga a mira no rosto. Ao desligar, a lente continua apontada para onde estava.</summary>
        public void SetLookAtMe(bool on) {
            if (Shot.lookAtMe && !on) SetPose(_at, _turn);
            Shot.lookAtMe = on;
        }

        /// <summary>Na âncora padrão vira a lente para trás; nas outras troca os lados da imagem.</summary>
        public void Flip() {
            if (Shot.anchor == PhotoAnchor.User) Shot.rotation *= Quaternion.Euler(0f, 180f, 0f);
            else Shot.mirrored = !Shot.mirrored;
        }

        public void ResetSliders() {
            Shot.exposure = 0f;
            Shot.fov = PhotoShot.NormalFov;
        }

        /// <summary>Põe a lente na frente do avatar com o rosto, o busto ou o corpo inteiro na imagem.</summary>
        /// <param name="yaw">Para onde fica a frente: a lente vai para lá e olha de volta.</param>
        internal void Suggest(PhotoFrame frame, float yaw) {
            if (!Open) return;
            StopDolly();
            if (_before == null) { _before = Shot.Copy(); _beforePortrait = Options.portrait; }
            var eye = _session.Body.EyeHeight;
            var face = Face;
            float feet = _body.Feet.y, top = Mathf.Clamp(Top(face), face.y + eye * 0.12f, face.y + eye * 0.6f);
            Options.portrait = frame == PhotoFrame.Body;
            Shot.fov = frame == PhotoFrame.Face ? 28f : 32f;
            var low = frame == PhotoFrame.Face ? face.y - eye * 0.24f : frame == PhotoFrame.Bust ? face.y - eye * 0.55f : feet;
            var middle = new Vector3(_body.Feet.x, (low + top) * 0.5f, _body.Feet.z);
            if (frame != PhotoFrame.Body) { middle.x = face.x; middle.z = face.z; }
            var size = Options.PhotoSize;
            var tan = Mathf.Tan(Shot.fov * 0.5f * Mathf.Deg2Rad) * Mathf.Max(1f, size.y / (float)size.x);
            var away = (top - low) * 0.5f * 1.14f / tan;
            // Um pouco de lado, que dá volume ao rosto.
            var turn = Quaternion.Euler(0f, yaw + 12f, 0f);
            Shot.anchor = PhotoAnchor.World;
            Shot.mirrored = Shot.lookAtMe = Shot.level = false;
            SetPose(middle + turn * Vector3.forward * away, turn * Quaternion.Euler(0f, 180f, 0f));
            _settled = false;
            Framed = frame;
        }

        /// <summary>O ponto mais alto da cabeça, com orelhas e cabelo.</summary>
        private float Top(Vector3 face) {
            var reach = _session.Body.EyeHeight * 0.4f;
            var top = face.y;
            var mesh = new Mesh();
            var points = new List<Vector3>();
            foreach (var r in _session.Avatar.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                if (!r.enabled || r.sharedMesh == null) continue;
                r.BakeMesh(mesh, true);
                mesh.GetVertices(points);
                var m = r.transform.localToWorldMatrix;
                for (var i = 0; i < points.Count; i += 4) {
                    var p = m.MultiplyPoint3x4(points[i]);
                    if (p.y > top && Mathf.Abs(p.x - face.x) < reach && Mathf.Abs(p.z - face.z) < reach) top = p.y;
                }
            }
            Object.Destroy(mesh);
            return top;
        }

        /// <summary>Uma foto daqui a pouco, com a imagem já no lugar.</summary>
        internal void ShootIn(float seconds) {
            if (Open && !Busy) _timer = seconds;
        }

        internal void Fly(PlayInput input, float dt) {
            if (Dolly.Playing) return;
            Framed = null;
            Pose(out var at, out var turn);
            var speed = Options.fly * (input.run ? 2f : 1f) * dt;
            at += _turn * new Vector3(input.move.x, 0f, input.move.y) * speed + Vector3.up * (input.lift * speed);
            if (Shot.lookAtMe) {
                // Mirando no avatar, o mouse desloca o rosto dentro da imagem.
                Shot.offset.x = Mathf.Clamp(Shot.offset.x - input.look.x * Options.turn, -25f, 25f);
                Shot.offset.y = Mathf.Clamp(Shot.offset.y - input.look.y * Options.turn, -25f, 25f);
            } else if (input.look != Vector2.zero) {
                var f = turn * Vector3.forward;
                var yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg + input.look.x * 2f * Options.turn;
                // Com o nivelamento ligado, o mouse só gira para os lados.
                var pitch = Shot.level ? 0f : -Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg - (Shot.level ? 0f : input.look.y * 2f * Options.turn);
                turn = Quaternion.Euler(Mathf.Clamp(pitch, -MaxPitch, MaxPitch), yaw, 0f);
            }
            SetPose(at, turn);
        }

        private Vector3 Face {
            get {
                if (_head == null) return _body.Feet + Vector3.up * (_session.Body.EyeHeight * _body.Upright);
                var scale = _session.Body.EyeHeight / _session.Body.DefaultEyeHeight;
                return _head.position + _head.rotation * Quaternion.Inverse(_session.HeadRest) * (_session.EyesFromHead * scale);
            }
        }

        // Posições e percurso ------------------------------------------------------

        /// <summary>Guarda o enquadramento de agora na posição ativa.</summary>
        private void StoreSlot() {
            Options.slots[Options.slot] = Shot.Copy();
            Options.slots[Options.slot].saved = true;
        }

        /// <summary>Vai para outra posição. A que estava ativa fica guardada como está; a nova, se vazia, começa deste enquadramento.</summary>
        public void UseSlot(int i) {
            if (i == Options.slot) return;
            StopDolly();
            StoreSlot();
            var empty = !Options.slots[i].saved;
            Shot = (empty ? Shot : Options.slots[i]).Copy();
            Options.slot = i;
            if (empty) StoreSlot();
            Options.Save();
            _settled = false;
            Say(empty ? $"Posição {i + 1} criada neste enquadramento" : $"Posição {i + 1}");
        }

        /// <summary>Volta a posição ativa ao começo.</summary>
        public void ResetSlot() {
            StopDolly();
            Shot = new PhotoShot();
            Front();
            StoreSlot();
            _settled = false;
            Say($"Posição {Options.slot + 1} redefinida");
        }

        public void AddPoint() {
            if (Dolly.Points.Count >= PhotoDolly.MaxPoints) { Say($"O trajeto aceita até {PhotoDolly.MaxPoints} pontos"); return; }
            var anchor = Dolly.Points.Count > 0 ? Dolly.Anchor : Shot.anchor;
            Frame(anchor, out var p, out var r);
            Dolly.Add(anchor, new DollyPoint {
                position = Quaternion.Inverse(r) * (_at - p), rotation = Quaternion.Inverse(r) * _turn,
                zoom = Shot.fov, exposure = Shot.exposure, aperture = Shot.aperture, focalDistance = FocusAt
            });
            Say($"Ponto {Dolly.Points.Count} adicionado");
        }

        public void PlayDolly() {
            if (Dolly.Playing) { StopDolly(); return; }
            Dolly.Play();
            if (!Dolly.Playing) { Say("O trajeto precisa de pelo menos dois pontos"); return; }
            if (!DollyStreams || Options.mode == PhotoMode.Stream) return;
            _dollyStream = true;
            Options.mode = PhotoMode.Stream;
            StreamWanted?.Invoke();
        }

        private void StopDolly() {
            Dolly.Stop();
            if (!_dollyStream) return;
            _dollyStream = false;
            if (Options.mode == PhotoMode.Stream) Options.mode = PhotoMode.Photo;
        }

        /// <summary>Devolve o arquivo criado, ou null.</summary>
        public string ExportDolly() {
            if (Dolly.Points.Count == 0) { Say("Não há pontos para exportar"); return null; }
            var path = Path.Combine(PhotoFiles.Paths, $"Percurso_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.json");
            if (!Try(() => PhotoFiles.Write(path, Encoding.UTF8.GetBytes(Dolly.ToJson())))) return null;
            Say("Percurso salvo: " + Path.GetFileName(path));
            return path;
        }

        public bool ImportDolly(string path) {
            if (string.IsNullOrEmpty(path)) return false;
            string text = null;
            if (!Try(() => text = File.ReadAllText(path))) return false;
            var ok = Dolly.FromJson(text);
            Say(ok ? $"Percurso com {Dolly.Points.Count} pontos" : "Esse arquivo não é um percurso do Forge");
            return ok;
        }

        private bool Try(Action work) {
            try { work(); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) {
                Say("Não deu para usar o arquivo: " + e.Message);
                return false;
            }
        }

        internal void Say(string text) => Said?.Invoke(text);

        // A cada quadro ----------------------------------------------------------

        internal void Tick(float dt) {
            lock (_done) while (_done.Count > 0) _done.Dequeue()();
            if (!Open || _timer <= 0f) return;
            var before = Mathf.CeilToInt(_timer);
            _timer -= dt;
            if (_timer <= 0f) Shoot();
            else if (Mathf.CeilToInt(_timer) != before) _session.Menu.Play(MenuSound.Turn);
        }

        /// <summary>Começa a contagem, ou a cancela.</summary>
        public void ToggleTimer() {
            if (_timer > 0f) {
                _timer = 0f;
                Say("Temporizador cancelado");
                return;
            }
            if (Busy) return;
            _timer = Seconds;
            _session.Menu.Play(MenuSound.Turn);
        }

        /// <summary>Depois da animação e da câmera do jogador.</summary>
        internal void LateTick(float dt) {
            if (!Open) return;
            if (_copy != _session.Others || _copies != FixedCopies.Version) Collect();
            _prints.Tick(dt);
            if (Dolly.Playing) {
                var p = Dolly.Tick(dt);
                if (Dolly.Reached && DollyShoots) Shoot();
                Frame(Dolly.Anchor, out var fp, out var fr);
                Shot.fov = p.zoom;
                Shot.exposure = p.exposure;
                if (Shot.focus != PhotoFocus.Off) {
                    Shot.aperture = p.aperture;
                    Shot.distance = p.focalDistance;
                }
                // Ao terminar, a câmera fica onde o percurso a deixou.
                SetPose(fp + fr * p.position, fr * p.rotation);
                if (!Dolly.Playing) StopDolly();
            }
            Pose(out var at, out var turn);
            if (Shot.lookAtMe) {
                var to = Face - at;
                if (to.sqrMagnitude > 1e-6f) turn = Quaternion.LookRotation(to) * Quaternion.Euler(Shot.offset.y, -Shot.offset.x, 0f);
            }
            else if (Shot.level && !Dolly.Playing) {
                // Devagar no voo, na hora quando a âncora leva o olhar junto.
                var f = turn * Vector3.forward;
                var flat = Quaternion.Euler(0f, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, 0f);
                var away = Quaternion.Angle(turn, flat);
                turn = _settled && Shot.anchor != PhotoAnchor.User && away > 0.01f ? Quaternion.Slerp(flat, turn, Mathf.Exp(-dt * LevelSpeed)) : flat;
                if (Shot.anchor != PhotoAnchor.User) SetPose(at, turn);
            }
            var k = Shot.smooth && _settled && !Dolly.Playing ? 1f - Mathf.Exp(-dt / (Shot.smoothing * SmoothSecond)) : 1f;
            _settled = true;
            _at = Vector3.Lerp(_at, at, k);
            _turn = Quaternion.Slerp(_turn, turn, k);
            _root.transform.SetPositionAndRotation(_at, _turn);

            var size = Options.mode == PhotoMode.Stream ? Options.StreamSize : PreviewSize;
            if (_preview == null || _preview.width != size.x || _preview.height != size.y) {
                Free();
                _preview = Target(size.x, size.y, "Forge prévia");
            }
            _camera.targetTexture = _preview;
            Backdrop(size.x, size.y);
            Stream = Options.mode == PhotoMode.Stream ? _preview : null;
            Aspect(size);
            Focus(dt);
            Masks();
            var eye = _session.Body.EyeHeight;
            _lens.Place(_at, _turn, eye * 0.07f, Options.lens, _timer > 0f);
            Frame(Dolly.Anchor, out var dp, out var dr);
            _lens.Path(ShowPath && !Dolly.Playing ? Dolly : null, dp, dr, eye * 0.02f);
        }

        private void Aspect(Vector2Int size) {
            _camera.aspect = size.x / (float)size.y;
            // Em pé, o aparelho só gira: o zoom continua sendo do lado curto e o ângulo largo passa a ser o vertical.
            var tan = Mathf.Tan(Shot.fov * 0.5f * Mathf.Deg2Rad);
            if (size.y > size.x) tan *= size.y / (float)size.x;
            _camera.fieldOfView = Mathf.Min(2f * Mathf.Atan(tan) * Mathf.Rad2Deg, 178f);
            _backdrop.aspect = _camera.aspect;
            _backdrop.fieldOfView = _camera.fieldOfView;
        }

        /// <summary>A imagem com fundo branco, quando o fundo é transparente. Ela é desenhada sozinha, antes da principal.</summary>
        private void Backdrop(int w, int h) {
            var on = Transparent;
            _backdrop.enabled = on;
            if (_white != null && (!on || _white.width != w || _white.height != h)) {
                _backdrop.targetTexture = null;
                Drop(ref _white);
            }
            if (on && _white == null) _white = Target(w, h, "Forge fundo branco", RenderTextureFormat.ARGBHalf);
            if (on) _backdrop.targetTexture = _white;
        }

        /// <summary>Onde está o assunto na imagem, de 0 a 1 com origem embaixo.</summary>
        internal Vector2 FocusSpot {
            get {
                if (Shot.pointed) return Shot.point;
                var p = FaceSeen(out var face) ? new Vector2(face.x, face.y) : new Vector2(0.5f, 0.5f);
                return Shot.mirrored ? new Vector2(1f - p.x, p.y) : p;
            }
        }

        private bool FaceSeen(out Vector3 face) {
            face = _camera.WorldToViewportPoint(Face);
            return Shot.avatar && face.z > 0.02f && face.x > 0f && face.x < 1f && face.y > 0f && face.y < 1f;
        }

        /// <summary>Clique na imagem: põe o foco ali. No manual, mede a distância uma vez.</summary>
        internal bool PickFocus(Vector2 at) {
            if (Shot.focus == PhotoFocus.Off) return false;
            Shot.pointed = true;
            Shot.point = at;
            _pickManual = Shot.focus == PhotoFocus.Manual;
            return true;
        }

        private void Focus(float dt) {
            if (Shot.focus == PhotoFocus.Manual) { FocusAt = Shot.distance; return; }
            var to = !Shot.pointed && FaceSeen(out var face) ? face.z : _probed;
            FocusAt = _settled ? Mathf.Lerp(FocusAt, to, 1f - Mathf.Exp(-dt * FocusSpeed)) : to;
        }

        /// <summary>Lê da própria imagem a distância do ponto em foco. Vale para cabelo, roupa e tudo o que não tem colisor.</summary>
        private void Probe(RenderTexture from) {
            var need = Shot.focus == PhotoFocus.Manual ? _pickManual : Shot.focus != PhotoFocus.Off && (Shot.pointed || !FaceSeen(out _));
            if (!need || _probing) return;
            var at = FocusSpot;
            if (Shot.mirrored) at.x = 1f - at.x;
            _finish.SetVector("_Point", at);
            if (_probe == null) _probe = new RenderTexture(1, 1, 0, RenderTextureFormat.RFloat) { name = "Forge distância" };
            Graphics.Blit(from, _probe, _finish, 4);
            _probing = true;
            AsyncGPUReadback.Request(_probe, 0, r => {
                _probing = false;
                if (r.hasError || !Open) return;
                _probed = Mathf.Clamp(r.GetData<float>()[0], 0.02f, FarFocus);
                if (!_pickManual) return;
                _pickManual = false;
                Shot.distance = Mathf.Clamp(_probed, PhotoShot.MinFocus, PhotoShot.MaxFocus);
            });
        }

        private bool Swapped => !Shot.avatar || !Shot.copy || !Shot.items || !ShowsWorld || Green;
        private int Scenery => _view.Camera.cullingMask & ~(1 << HiddenLayer);

        private void Masks() {
            var scene = ShowsWorld && !Green;
            _camera.cullingMask = !Swapped ? Scenery
                : (scene ? Scenery & ~(_self.Mask | _others.Mask | _items.Mask) : 0) | (Shot.avatar ? _self.Mask : 0) | (Shot.copy ? _others.Mask : 0) | (Shot.items ? _items.Mask : 0);
            _backdrop.cullingMask = _camera.cullingMask;
            _camera.clearFlags = scene ? _view.Camera.clearFlags : CameraClearFlags.SolidColor;
            // A exposição multiplica tudo: dividir antes mantém o fundo exatamente na cor escolhida.
            _camera.backgroundColor = scene ? _view.Camera.backgroundColor : Green ? Divide(Shot.GreenColor, Mathf.Pow(2f, Shot.exposure)) : Color.black;

            if (_interface != null && (!Shot.ui || _interface.width != Screen.width || _interface.height != Screen.height)) {
                _screen.Target = null;
                Drop(ref _interface);
            }
            if (_interface == null) Drop(ref _shownInterface);
            if (Shot.ui && _interface == null) {
                _interface = new RenderTexture(Screen.width, Screen.height, 24) { name = "Forge interface" };
                _shownInterface = new RenderTexture(Screen.width, Screen.height, 0) { name = "Forge interface na tela" };
                _screen.Target = _interface;
            }
            if (_interface == null) return;
            _finish.SetVector("_UiArea", Vector2.one);
            Graphics.Blit(_interface, _shownInterface, _finish, 2);
        }

        private static Color Divide(Color c, float by) {
            c = c.linear;
            return new Color(c.r / by, c.g / by, c.b / by, 1f).gamma;
        }

        private void Before(Camera c) {
            if (c != _camera && c != _backdrop) return;
            Shader.SetGlobalFloat(ShaderMode, 2f); // 2 = câmera de fotos no computador, como o VRChat avisa aos shaders
            if (!Swapped && !_raw) return;
            _self.Move();
            _others.Move();
            _items.Move();
        }

        private void After(Camera c) {
            if (c != _camera && c != _backdrop) return;
            Shader.SetGlobalFloat(ShaderMode, 0f);
            _self.Restore();
            _others.Restore();
            _items.Restore();
        }

        // Acabamento ---------------------------------------------------------------

        private void Finish(RenderTexture from, RenderTexture to) {
            if (_raw) { Graphics.Blit(from, to); return; }
            if (!_clean) Probe(from);
            RenderTexture graded = null;
            if (LabLens.ForPhoto != null && ShowsWorld && !Green) {
                // Dentro do estúdio a foto tem o brilho, a vinheta e as barras que se veem na tela.
                graded = RenderTexture.GetTemporary(from.width, from.height, 0, from.format);
                LabLens.ForPhoto.GradePhoto(from, graded);
                from = graded;
            }
            var alpha = Transparent && _white != null;
            RenderTexture cut = null;
            if (alpha) {
                cut = RenderTexture.GetTemporary(from.width, from.height, 0, RenderTextureFormat.ARGBHalf);
                _finish.SetTexture("_White", _white);
                Graphics.Blit(from, cut, _finish, 3);
                from = cut;
            }
            var aspect = from.width / (float)from.height;
            _finish.SetFloat("_Alpha", alpha ? 1f : 0f);
            // O xadrez é só da prévia; na transmissão o fundo fica preto.
            _finish.SetFloat("_Checker", alpha && !_clean && Stream == null ? 1f : 0f);
            _finish.SetFloat("_Aspect", aspect);
            _finish.SetFloat("_Gain", Mathf.Pow(2f, Shot.exposure));
            _finish.SetInt("_Filter", (int)Shot.filter);
            _finish.SetFloat("_Mirror", Shot.mirrored ? 1f : 0f);
            _finish.SetFloat("_T", Time.time % 600f);
            _finish.SetFloat("_ShowFocus", ShowFocus && !_clean && Stream == null && Shot.focus != PhotoFocus.Off ? 1f : 0f);
            _finish.SetFloat("_UiOn", _interface != null ? 1f : 0f);
            if (_interface != null) {
                _finish.SetTexture("_Ui", _interface);
                _finish.SetVector("_UiArea", UiArea(aspect));
            }
            RenderTexture half = null;
            if (Shot.focus != PhotoFocus.Off) {
                // Lente fina com sensor de 24 mm, aumentada: no tamanho real quase não se veria o desfoque num avatar pequeno.
                var length = 0.012f / Mathf.Tan(Shot.fov * 0.5f * Mathf.Deg2Rad);
                var blur = length * length / (Aperture * Mathf.Max(FocusAt - length, 0.02f)) / 0.024f * BlurScale;
                if (aspect < 1f) blur *= aspect;
                _finish.SetFloat("_Focus", FocusAt);
                _finish.SetFloat("_Blur", blur);
                _finish.SetFloat("_BlurMax", MaxBlur);
                half = RenderTexture.GetTemporary(from.width, from.height, 0, RenderTextureFormat.ARGBHalf);
                Graphics.Blit(from, half, _finish, 0);
            }
            Graphics.Blit(half != null ? half : from, to, _finish, 1);
            if (half != null) RenderTexture.ReleaseTemporary(half);
            if (WantThumbs && !_clean) DrawThumb(from);
            if (cut != null) RenderTexture.ReleaseTemporary(cut);
            if (graded != null) RenderTexture.ReleaseTemporary(graded);
        }

        /// <summary>Uma miniatura por quadro, cada uma com o seu filtro sobre a imagem de agora.</summary>
        private void DrawThumb(RenderTexture from) {
            _thumb = (_thumb + 1) % _thumbs.Length;
            if (_thumbs[_thumb] == null) _thumbs[_thumb] = new RenderTexture(ThumbWidth, ThumbHeight, 0) { name = "Forge miniatura" };
            _finish.SetInt("_Filter", (int)FilterOrder[_thumb]);
            _finish.SetFloat("_ShowFocus", 0f);
            _finish.SetFloat("_UiOn", 0f);
            Graphics.Blit(from, _thumbs[_thumb], _finish, 1);
        }

        /// <summary>A interface tem a forma da tela; a foto corta as sobras em vez de esticar.</summary>
        private static Vector4 UiArea(float aspect) {
            var screen = Screen.width / (float)Screen.height;
            return screen > aspect ? new Vector4(aspect / screen, 1f) : new Vector4(1f, screen / aspect);
        }

        private static RenderTexture Target(int w, int h, string name, RenderTextureFormat format = RenderTextureFormat.ARGB32) =>
            // Em 4320p o próprio tamanho já suaviza, e as amostras extras passariam de 1 GB.
            new RenderTexture(w, h, 24, format) { antiAliasing = h * w > 3840 * 2160 ? 1 : 4, name = name };

        // Foto ---------------------------------------------------------------------

        public void Shoot() {
            _timer = 0f;
            if (Open && !_shooting) _hook.StartCoroutine(Options.mode == PhotoMode.Emoji && Options.emojiFrames > 1 ? Record() : Capture());
        }

        private IEnumerator Capture() {
            _shooting = true;
            // O quadro inteiro já foi desenhado e nada mais se mexe: todas as camadas saem do mesmo instante.
            yield return new WaitForEndOfFrame();
            try {
                if (Open) Take();
            } finally {
                _shooting = false;
                Back();
            }
        }

        /// <summary>Emoji animado: os quadros saem um depois do outro, com o avatar em movimento.</summary>
        private IEnumerator Record() {
            _shooting = true;
            var mode = Options.mode;
            int total = Options.emojiFrames, side = PhotoOptions.Square / (total == 4 ? 2 : 4), fps = total == 4 ? 4 : 12;
            var shots = new List<byte[]>();
            var next = Time.time;
            try {
                while (shots.Count < total && Open && Options.mode == mode) {
                    yield return new WaitForEndOfFrame();
                    if (!Open || Time.time < next) continue;
                    next += 1f / fps;
                    var target = Make(new Vector2Int(side, side));
                    if (target == null) yield break;
                    Render(target);
                    shots.Add(Read(target, true, out _, out _));
                    Discard(target);
                    Back();
                    Recorded = shots.Count;
                }
                if (shots.Count < total) { Say("O emoji foi interrompido e não foi salvo"); yield break; }
                var files = new List<string>();
                var size = new Vector2Int(PhotoOptions.Square, PhotoOptions.Square);
                var path = PhotoFiles.NewPhoto(DateTime.Now, size, "Emojis");
                var text = Options.metadata ? Describe(size) : null;
                // A folha lê da esquerda para a direita, de cima para baixo, como o VRChat espera.
                var row = PhotoOptions.Square / side;
                var sheet = new byte[PhotoOptions.Square * PhotoOptions.Square * 4];
                for (var i = 0; i < total; i++) Paste(shots[i], side, side, sheet, PhotoOptions.Square, i % row * side, (row - 1 - i / row) * side, 4);
                Write(sheet, PhotoOptions.Square, PhotoOptions.Square, true, $"{path}_{total}quadros_{fps}fps.png", text, files);
                for (var i = 0; i < total; i++) Write(shots[i], side, side, true, $"{path}_quadros/{i + 1:00}.png", null, files);
                Done(files);
            } finally {
                _shooting = false;
                Recorded = 0;
                Back();
            }
        }

        /// <summary>Devolve as câmeras à prévia.</summary>
        private void Back() {
            _raw = _clean = false;
            if (!Open || _preview == null) return;
            _camera.targetTexture = _preview;
            Backdrop(_preview.width, _preview.height);
            Aspect(new Vector2Int(_preview.width, _preview.height));
            Masks();
        }

        /// <summary>Uma imagem deste tamanho, ou null com o motivo na tela se a placa não aguenta.</summary>
        private RenderTexture Make(Vector2Int size) {
            if (Mathf.Max(size.x, size.y) > SystemInfo.maxTextureSize) { Say($"A placa de vídeo só aceita até {SystemInfo.maxTextureSize} px de lado"); return null; }
            // Cor, profundidade, cópias em alta precisão e, acima de 4K, sem amostras extras.
            long pixels = (long)size.x * size.y, samples = pixels > 3840 * 2160 ? 1 : 4;
            var need = pixels * (16 * samples + 8 + (Shot.focus != PhotoFocus.Off ? 8 : 0) + (Transparent ? 8 + 12 * samples : 0)) >> 20;
            if (need > SystemInfo.graphicsMemorySize * 0.7f) { Say($"Essa foto pede {need} MB da placa de vídeo, que tem {SystemInfo.graphicsMemorySize} MB"); return null; }
            var t = Target(size.x, size.y, "Forge foto");
            if (t.Create()) return t;
            Kill(t);
            Say("A placa de vídeo não conseguiu criar uma imagem desse tamanho");
            return null;
        }

        private void Discard(RenderTexture t) {
            _camera.targetTexture = null;
            Kill(t);
        }

        private static string Kind(PhotoMode mode) {
            switch (mode) {
                case PhotoMode.Gallery: return "Galeria";
                case PhotoMode.Icon: return "Perfil";
                case PhotoMode.Sticker: return "Adesivos";
                case PhotoMode.Print: return "Impressoes";
                case PhotoMode.Emoji: return "Emojis";
                default: return null;
            }
        }

        private void Take() {
            var size = Options.PhotoSize;
            var target = Make(size);
            if (target == null) return;
            var paper = Options.mode == PhotoMode.Print ? new Vector2Int(PaperSide * 2, PaperSide + PaperFoot) : Vector2Int.zero;
            var path = PhotoFiles.NewPhoto(DateTime.Now, size + paper, Kind(Options.mode));
            var text = Options.metadata ? Describe(size) : null;
            var files = new List<string>();
            Render(target);
            var pixels = Read(target, Transparent, out var w, out var h);
            if (Options.mode == PhotoMode.Print) Print(pixels, w, h, Transparent, path, text, files);
            else Write(pixels, w, h, Transparent, path + ".png", text, files);
            if (Options.mode == PhotoMode.Layers) Layers(size, target, path, text, files);
            Discard(target);
            Done(files);
        }

        private void Done(List<string> files) {
            LastFiles = files;
            _session.Menu.Play(MenuSound.Shutter);
            Flash?.Invoke();
        }

        /// <summary>Papel branco com a foto, no disco e como objeto temporário na sala.</summary>
        private void Print(byte[] photo, int w, int h, bool alpha, string path, List<KeyValuePair<string, string>> text, List<string> files) {
            int pw = w + PaperSide * 2, ph = h + PaperSide + PaperFoot;
            var paper = new byte[pw * ph * 3];
            for (var i = 0; i < paper.Length; i++) paper[i] = 248;
            if (alpha) {
                // O papel é opaco: o que era transparente mostra o branco dele.
                var solid = new byte[w * h * 3];
                for (var i = 0; i < w * h; i++) for (var c = 0; c < 3; c++) solid[i * 3 + c] = (byte)((photo[i * 4 + c] * photo[i * 4 + 3] + 248 * (255 - photo[i * 4 + 3])) / 255);
                photo = solid;
            }
            Paste(photo, w, h, paper, pw, PaperSide, PaperFoot, 3);
            Write(paper, pw, ph, false, path + ".png", text, files);
            var eye = _session.Body.EyeHeight;
            var ahead = Quaternion.Euler(0f, _view.Yaw, 0f);
            _prints.Add(paper, pw, ph, _body.Feet + Vector3.up * (eye * 0.85f) + ahead * new Vector3(0.75f, 0f, 1.5f) * eye, ahead * Quaternion.Euler(0f, 22f, 0f), eye * 0.35f);
        }

        /// <summary>Cola uma imagem dentro de outra. As duas começam na linha de baixo.</summary>
        private static void Paste(byte[] from, int w, int h, byte[] to, int toWidth, int x, int y, int channels) {
            for (var r = 0; r < h; r++) Buffer.BlockCopy(from, r * w * channels, to, ((y + r) * toWidth + x) * channels, w * channels);
        }

        /// <summary>Desenha a foto limpa: sem marcador, plano de foco nem xadrez.</summary>
        private void Render(RenderTexture to) {
            _clean = true;
            Aspect(new Vector2Int(to.width, to.height));
            Backdrop(to.width, to.height);
            if (_backdrop.enabled) _backdrop.Render();
            _camera.targetTexture = to;
            _camera.Render();
        }

        /// <summary>Cenário inteiro, avatares, itens e interface com transparência, cada um no seu arquivo. Sem filtro nem desfoque.</summary>
        private void Layers(Vector2Int size, RenderTexture target, string path, List<KeyValuePair<string, string>> text, List<string> files) {
            _cut.SetFloat("_Gain", Mathf.Pow(2f, Shot.exposure));
            _cut.SetFloat("_Mirror", Shot.mirrored ? 1f : 0f);
            _raw = true;
            var black = Target(size.x, size.y, "Forge preto", RenderTextureFormat.ARGBHalf);
            void Draw(RenderTexture to) {
                _camera.targetTexture = to;
                _camera.Render();
            }
            void Keep(string name, bool alpha) => Write(Read(target, alpha, out var w, out var h), w, h, alpha, path + name, text, files);
            if (ShowsWorld || Green) {
                _camera.cullingMask = Green ? 0 : Scenery & ~(_self.Mask | _others.Mask | _items.Mask);
                Draw(black);
                // Comparada consigo mesma não há diferença: o recorte devolve a imagem inteira, sólida.
                _cut.SetTexture("_White", black);
                Graphics.Blit(black, target, _cut);
                Keep("_Ambiente.png", false);
            }
            RenderTexture white = null;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            void Cut(int mask, string name) {
                if (mask == 0) return;
                if (white == null) white = Target(size.x, size.y, "Forge branco", RenderTextureFormat.ARGBHalf);
                _camera.cullingMask = mask;
                _camera.backgroundColor = Color.black;
                Draw(black);
                _camera.backgroundColor = Color.white;
                Draw(white);
                _cut.SetTexture("_White", white);
                Graphics.Blit(black, target, _cut);
                Keep(name, true);
            }
            Cut((Shot.avatar ? _self.Mask : 0) | (Shot.copy && HasRemote ? _others.Mask : 0), "_Avatares.png");
            Cut(Shot.items && HasItems ? _items.Mask : 0, "_Itens.png");
            _camera.targetTexture = null;
            if (white != null) Kill(white);
            Kill(black);
            if (_interface == null) return;
            _finish.SetVector("_UiArea", UiArea(size.x / (float)size.y));
            Graphics.Blit(_interface, target, _finish, 2);
            Keep("_Interface.png", true);
        }

        private static byte[] Read(RenderTexture from, bool alpha, out int w, out int h) {
            var active = RenderTexture.active;
            RenderTexture.active = from;
            var t = new Texture2D(from.width, from.height, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0, false);
            RenderTexture.active = active;
            var pixels = t.GetRawTextureData();
            w = from.width;
            h = from.height;
            Object.Destroy(t);
            return pixels;
        }

        private void Write(byte[] pixels, int w, int h, bool alpha, string path, List<KeyValuePair<string, string>> text, List<string> files) {
            files.Add(path);
            Saving++;
            // Compactar uma foto grande leva segundos: fora do quadro o jogo não trava.
            Task.Run(() => {
                string error = null;
                try {
                    var png = ImageConversion.EncodeArrayToPNG(pixels, alpha ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8_SRGB, (uint)w, (uint)h);
                    PhotoFiles.Write(path, PhotoFiles.WithText(png, text));
                } catch (Exception e) { error = e.Message; }
                lock (_done) _done.Enqueue(() => Saved(path, error));
            });
        }

        private void Saved(string path, string error) {
            Saving--;
            if (error != null) {
                Say("A foto não foi salva: " + error);
                Debug.LogWarning("[GodArtz Forge] A foto não foi salva: " + error);
            } else if (Saving == 0) {
                var first = LastFiles.Count > 0 ? LastFiles[0] : path;
                var folder = "Imagens\\GodArtz Forge\\" + Path.GetFileName(Path.GetDirectoryName(first));
                Say(LastFiles.Count > 1 ? $"{LastFiles.Count} arquivos salvos em {folder}" : $"Salva em {folder}\\{Path.GetFileName(first)}");
            }
        }

        /// <summary>Só o que existe aqui: nada de conta, de mundo ou de pastas do computador.</summary>
        private List<KeyValuePair<string, string>> Describe(Vector2Int size) {
            var c = CultureInfo.InvariantCulture;
            var list = new List<KeyValuePair<string, string>>();
            void Put(string k, string v) => list.Add(new KeyValuePair<string, string>(k, v));
            Put("Software", "GodArtz Forge Play");
            Put("Creation Time", DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz", c));
            Put("Avatar", _session.Avatar.name);
            Put("Resolution", size.x + "x" + size.y);
            Put("Field of View", Shot.fov.ToString("0.#", c));
            Put("Exposure", Shot.exposure.ToString("0.##", c));
            Put("Focus", Shot.focus == PhotoFocus.Off ? "Off" : $"{Shot.focus}, {FocusAt.ToString("0.##", c)} m, f/{Aperture.ToString("0.#", c)}");
            Put("Mode", Options.mode.ToString());
            Put("Filter", Shot.filter.ToString());
            return list;
        }

        // Limpeza --------------------------------------------------------------------

        private static void Kill(RenderTexture t) {
            if (RenderTexture.active == t) RenderTexture.active = null;
            t.Release();
            Object.Destroy(t);
        }

        private static void Drop(ref RenderTexture t) {
            if (t != null) Kill(t);
            t = null;
        }

        private void Free() {
            if (_camera != null) _camera.targetTexture = null;
            if (_backdrop != null) _backdrop.targetTexture = null;
            Stream = null;
            Drop(ref _preview);
            Drop(ref _white);
        }

        public void Dispose() {
            Close();
            Camera.onPreCull -= Before;
            Camera.onPostRender -= After;
            _self.Restore();
            _others.Restore();
            _items.Restore();
            _prints.Dispose();
            _lens.Dispose();
            if (_root != null) Object.Destroy(_root);
            Object.Destroy(_finish);
            Object.Destroy(_cut);
        }
    }

    /// <summary>Recebe a imagem da câmera antes de ela chegar ao destino.</summary>
    [AddComponentMenu("")]
    internal sealed class PhotoLensHook : MonoBehaviour {
        internal Action<RenderTexture, RenderTexture> finish;

        private void OnRenderImage(RenderTexture from, RenderTexture to) {
            if (finish != null) finish(from, to);
            else Graphics.Blit(from, to);
        }
    }
}
