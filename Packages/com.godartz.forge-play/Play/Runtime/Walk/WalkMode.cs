using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Modo de andar com o avatar. Liga e desliga durante o teste sem recomeçá-lo.</summary>
    public sealed class WalkMode : IDisposable {
        private const float Reach = 3f, RoomAbove = 300f;
        private const string Pulling = "Puxando · botão direito fixa a pose";

        private readonly PlaySession _session;
        private readonly GameObject _root;
        private readonly TestRoom _room;
        private readonly ScreenUi _ui;
        private ScreenUi _photoUi;
        private readonly PhotoCamera _photo;
        /// <summary>O visor da câmera de fotos, montado na primeira vez que ela abre.</summary>
        private PhotoView _visor;
        private readonly ScreenHud _hud;
        private readonly ScreenMenu _menu;
        private readonly MirrorView _mirror;
        private readonly PersonalMirror _personal;
        private readonly MirrorGroups _groups;
        private readonly FaceMirror _face;
        private readonly FaceView _faceView;
        private readonly PoseView _poseView;
        private readonly SwayView _swayView;
        /// <summary>A física está marcada, mas o jogador anda e o mouse é da câmera.</summary>
        private bool _swayRoam, _swaying;
        private bool _poseLook, _poseHold, _posePress;
        private readonly MediaStage _stage;
        private readonly LabSky _sky;
        /// <summary>O som do clima.</summary>
        public WeatherSounds Sounds { get; }
        private readonly LabStage _lab;
        private readonly StudioSet _studio;
        private readonly Passage _passage;
        /// <summary>O quarto de dormir, que só existe com alguém dentro.</summary>
        private RestRoom _rest;
        internal RestRoom Room => _rest;
        /// <summary>O painel principal, por atalho.</summary>
        internal QuickPanel Handy { get; }
        private readonly StickTwice _twice = new StickTwice();
        private bool _mirrorSlept;
        private float _liedAt;
        private StudioStage _studioPage;
        private readonly MirrorStage _mirrorPage;
        private readonly CheckStage _checks;
        private bool _clean, _mirrorBack, _mirrorWas;
        private int _framing;
        private PhotoFrame _frame = PhotoFrame.Bust;
        private readonly ThingGrabber _things;
        private readonly Vector3 _center;
        private readonly float _centerYaw;
        private string _arrival;
        private float _arrivedAt;
        private string _notice;
        private float _noticeUntil;
        private Vector2 _pointerBefore;
        private float _tabHeld;
        private bool _tabFree, _walkHeld, _flying;
        private readonly BoneGrabber _grabber;
        internal HandReach Hands { get; }
        internal SolidArms Solid { get; }

        public PlayerBody Body { get; }
        public PlayerCamera View { get; }
        /// <summary>O teste está na sala do Forge: a cena não tinha chão ou o usuário pediu.</summary>
        public bool UsesRoom => _room != null;
        internal Vector3 Center => _center;
        public bool MenuOpen => _menu.Open;
        /// <summary>Itens soltos da sala, que a máscara da câmera separa do cenário.</summary>
        internal GameObject Props => _room?.Props;
        /// <summary>Resultado do último teleporte, por alguns segundos, ou null.</summary>
        public string Arrival => _arrival != null && Time.unscaledTime - _arrivedAt < 4f ? _arrival : null;
        /// <summary>Nome e descrição de cada destino do mapa.</summary>
        public static IReadOnlyList<(string name, string note)> Places { get; } = Array.ConvertAll(TestRoom.Places, p => (p.name, p.note));
        /// <summary>O painel de luz foi trazido para perto.</summary>
        public bool PanelNear => _lab.Near;
        public bool RoomMirrorOn => _mirror != null && _mirror.Visible;
        public bool PersonalMirrorOn => _personal.Visible;
        public bool FaceMirrorOn => _face.Visible;
        public FaceMode Face => _face.Mode;
        /// <summary>Lado do quadro do rosto encostado nos atalhos, ou zero.</summary>
        public float FaceSide => _face.Docked;
        public int FacePixels => _face.Pixels;
        /// <summary>Tamanho real dos reflexos. Zero: o espelho não está trabalhando.</summary>
        public Vector2Int RoomPixels => _mirror?.Pixels ?? Vector2Int.zero;
        public Vector2Int PersonalPixels => _personal.Pixels;
        /// <summary>Prévia de alinhamento na pose IK. É só uma simulação.</summary>
        public bool Calibrating => _personal.Calibrating;
        /// <summary>Escolhendo o lugar do menu radial na tela.</summary>
        public bool MovingMenu => _menu.Moving;
        /// <summary>Aviso curto do Forge, ou null.</summary>
        public string Notice => _notice != null && Time.unscaledTime < _noticeUntil ? _notice : null;
        /// <summary>Cursor solto de propósito: modo mão ou Tab segurado.</summary>
        public bool FreeCursor => HandMode || _tabFree || PhotoCursor || PoseCursor || _menu.Moving;
        /// <summary>O cursor está livre para os ossos; com o botão direito ele vira a câmera.</summary>
        private bool PoseCursor => Handling && !_menu.Open && !_poseLook;
        /// <summary>Parado, com o mouse nos ossos ou na física do avatar.</summary>
        private bool Handling => _session.Bones.On || _session.Sway.On && !_swayRoam;
        /// <summary>O cursor está livre para os controles da câmera de fotos.</summary>
        private bool PhotoCursor => CameraOn && !_menu.Open && !_walkHeld && !_flying;
        public bool CameraOn => _photo.Open;
        /// <summary>A tela de mídia foi trazida para perto.</summary>
        public bool ScreenNear => _stage.Near;
        internal MediaStage Stage => _stage;
        /// <summary>Escrevendo um link na tela do mapa.</summary>
        public bool Typing => _stage.Typing || Thumb.Writing || Words.Writing;
        /// <summary>Esc soltou o mouse e a lista de teclas está na tela.</summary>
        public bool Paused { get; private set; }
        /// <summary>O mouse é do editor: só um clique na tela devolve o controle.</summary>
        public bool Waiting => Paused || !FreeCursor && !PlayInput.Locked && PlayInput.Override == null;
        /// <summary>Cursor solto e câmera parada, para pegar qualquer parte do avatar.</summary>
        public bool HandMode { get; private set; }
        /// <summary>O que dá para fazer com o que está na mira, ou null.</summary>
        public string Hint { get; private set; }

        internal WalkMode(PlaySession session) {
            _session = session;
            _root = new GameObject("[GodArtz Forge Andar]");
            var t = session.Avatar.transform;
            Physics.SyncTransforms();
            var floor = TestRoom.HasFloor(t);
            _center = t.position;
            _centerYaw = t.eulerAngles.y;
            // Com cenário próprio a sala fica bem acima dele: a cena não é trocada nem se mistura.
            if (floor && Lab.ForceRoom) _center += Vector3.up * RoomAbove;
            if (!floor || Lab.ForceRoom) _room = new TestRoom(_root.transform, _center, _centerYaw, SeatHeight(), session.Body.EyeHeight);
            Physics.SyncTransforms();
            Body = new PlayerBody(session, _root.transform) { Home = _center };
            if (_center != t.position) Body.Arrive(_center, _centerYaw);
            View = new PlayerCamera(session, Body, _root.transform);
            // A ordem é a das camadas: o rosto embaixo, os painéis e o menu por cima.
            _ui = new ScreenUi(_root.transform, 1000);
            _groups = new MirrorGroups(session);
            _face = new FaceMirror(session, _ui, _root.transform, View.Camera, _groups);
            _hud = new ScreenHud(session, _ui);
            _faceView = new FaceView(session, this, _ui);
            _poseView = new PoseView(session, this, _ui);
            _swayView = new SwayView(session, this, _ui);
            _menu = new ScreenMenu(session.Menu, _ui);
            _photo = new PhotoCamera(session, View, Body, _ui, _root.transform);
            _grabber = new BoneGrabber(View.Camera);
            _stage = new MediaStage(session, _root.transform, _room?.Root);
            Hands = new HandReach(session);
            Solid = new SolidArms(session);
            Sounds = new WeatherSounds(_root.transform);
            _echo = new Echo(_root.transform);
            WallPage.Sound = session.Menu.Play;
            _sky = new LabSky(session, _root.transform, Quaternion.Euler(0f, _centerYaw, 0f), View.Camera);
            _sky.Storm.Thunder = near => Sounds.Clap(near, 0.75f * Mathf.Sin((_sky.Storm.Around - View.Camera.transform.eulerAngles.y) * Mathf.Deg2Rad));
            _lab = new LabStage(this, t, _root.transform, _room?.Root);
            if (_room != null) {
                _studio = new StudioSet(_room, StudioSet.ScaleOf(session.Body.EyeHeight), () => _stage.Near ? new[] { _room.Root, _stage.Lights } : new[] { _room.Root, _stage.Lights, _stage.Stand }, () => _session.Media?.Link);
                // O resto do estúdio só é montado quando alguém entra nele.
                _lab.InStudio.SetActive(false);
                _checks = new CheckStage(this, session, _root.transform, _room.Root, _sky);
                _mirrorPage = new MirrorStage(t, _root.transform, _room);
                OutOfPhotos(_mirrorPage.InStudio);
            }
            _groups.Panels(_stage.Panels.Concat(_lab.Panels).Where(p => _lab.InStudio == null || !p.transform.IsChildOf(_lab.InStudio.transform))
                .Concat(_checks == null ? Enumerable.Empty<GameObject>() : _checks.Panels)
                .Concat(_mirrorPage == null ? Enumerable.Empty<GameObject>() : _mirrorPage.Panels.Where(p => !p.transform.IsChildOf(_mirrorPage.InStudio.transform))));
            if (_room != null) {
                _mirror = new MirrorView(_groups, _root.transform, View.Camera, 2.6f, 2.4f, true, _photo.Camera) { Border = true };
                _mirror.Place(_room.MirrorSpots[0], _centerYaw);
            }
            _personal = new PersonalMirror(session, Body, View, _groups, _root.transform);
            Handy = new QuickPanel(this, session, _root.transform);
            _things = new ThingGrabber(View.Camera, _center.y);
            _things.Add(_sky.Loose);
            // Depois da lente do laboratório: a passagem cobre a imagem já pronta.
            _passage = Passage.Add(View.Camera, _ui);
            if (_room != null) foreach (var thing in _room.Things) _things.Add(thing);
            FixedCopies.Follow(_center);
            PlayInput.SetLock(true);
        }

        /// <summary>Os painéis de dentro do estúdio não saem nas fotos nem no espelho.</summary>
        private static void OutOfPhotos(GameObject panel) {
            foreach (var part in panel.GetComponentsInChildren<Transform>(true)) {
                part.gameObject.layer = PhotoCamera.HiddenLayer;
                if (part.TryGetComponent<Renderer>(out var drawn)) drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>As telas do estúdio e o modelo que posa. Montados na primeira visita, com a passagem cobrindo a tela: quem não vai ao estúdio não paga por eles.</summary>
        private void NeedStudio() {
            if (_studioPage != null || _studio == null) return;
            NeedModel();
            _studioPage = new StudioStage(this, _session.Avatar.transform, _root.transform, _room.Root, _lab.InStudio);
            foreach (var panel in _studioPage.Stands) OutOfPhotos(panel);
        }

        private void NeedModel() => Model ??= new StudioModel(_session, this, _root.transform, () => _studio.Center, _centerYaw);

        /// <summary>Na primeira visita, uma parte do estúdio por quadro, com a tela já coberta: num quadro só a imagem pararia.</summary>
        private bool StudioReady() {
            if (!Drawn()) return false;
            if (_studio == null || _studioPage != null) return true;
            if (AvatarTraits.Look(_session)) return false;
            if (Model == null) NeedModel(); else NeedStudio();
            return false;
        }

        private void NeedVisor() {
            if (_visor != null) return;
            // Numa página própria, por baixo: o visor nunca sai na foto, mesmo quando os painéis saem.
            _photoUi = new ScreenUi(_root.transform, 999);
            _visor = new PhotoView(_photo, _photoUi, ToggleCamera);
        }

        /// <summary>Assento na altura do joelho, para os pés alcançarem o chão em qualquer avatar.</summary>
        private float SeatHeight() {
            var a = _session.Rig.animator;
            var knee = a.isHuman ? a.GetBoneTransform(HumanBodyBones.LeftLowerLeg) : null;
            var foot = a.isHuman ? a.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
            if (knee == null || foot == null) return _session.Body.EyeHeight * 0.28f;
            return Vector3.Distance(knee.position, foot.position) + Mathf.Max(0f, foot.position.y - a.transform.position.y);
        }

        /// <summary>O espelho da parede da sala.</summary>
        public void ToggleRoomMirror() {
            if (_mirror == null) return;
            if (_mirror.Visible) _mirror.Hide(); else _mirror.Show();
            // No estúdio os dois dividem o mesmo lugar.
            if (Studio.Inside) Tell(_mirror.Visible ? "Espelho no lugar da tela da foto" : "A tela da foto voltou");
        }

        /// <summary>Aparece à frente de quem olha; o que ele segue depois é o Tracking escolhido.</summary>
        public void TogglePersonalMirror() {
            _personal.Toggle();
            if (!PersonalMirrorOn) return;
            if (Mirrors.Personal.opacity < 0.02f) Tell("Espelho pessoal com opacidade 0%: ajuste em Options > Personal Mirror");
            else if (Mirrors.Personal.grabbable) Tell("Clique no espelho e arraste para mover");
        }

        /// <summary>Volta todos os ajustes do espelho pessoal ao padrão e o traz para a frente.</summary>
        public void ResetPersonalMirror() {
            Mirrors.ResetPersonal();
            _personal.Lock(false);
            _personal.Calibrate(false);
            _personal.Front();
            Tell("Espelho pessoal restaurado");
        }

        /// <summary>O espelho pessoal está preso a um ponto do mundo.</summary>
        public bool MirrorLocked => _personal.Locked;

        public void ToggleMirrorLock() {
            _personal.Lock(!_personal.Locked);
            Tell(_personal.Locked ? "Espelho travado neste ponto. Mire nele para destravar" : "Espelho solto: volta a acompanhar você");
        }

        public void ToggleCalibration() => _personal.Calibrate(!Calibrating);

        /// <summary>Desliga, ou liga no último tamanho usado.</summary>
        public void ToggleFaceMirror() => SetFace(_face.Visible ? FaceMode.Off : Mirrors.Face.last);
        /// <summary>Desligado, grande, compacto, recorte livre e desligado de novo.</summary>
        public void NextFaceMirror() => SetFace((FaceMode)(((int)_face.Mode + 1) % 4));

        public void SetFace(FaceMode mode) {
            _face.Set(mode);
            if (FaceMirrorOn && Mirrors.Face.opacity < 0.02f) Tell("Espelho facial com opacidade 0%: ajuste em Options > Face Mirror");
        }

        /// <summary>Só o espelho facial: ajustes no padrão e, se estiver ligado, o quadro grande.</summary>
        public void ResetFaceMirror() {
            Mirrors.ResetFace();
            if (FaceMirrorOn) _face.Set(FaceMode.Large);
            Tell("Espelho facial restaurado");
        }

        /// <summary>Janela com o rosto para o OBS capturar. Continua com o espelho escondido.</summary>
        public void ToggleFaceStream() {
            Mirrors.Streaming = !Mirrors.Streaming;
            if (Mirrors.Streaming) Mirrors.StreamWanted?.Invoke();
        }

        /// <summary>Mostra um aviso curto na tela.</summary>
        internal void Tell(string text) {
            _notice = text;
            _noticeUntil = Time.unscaledTime + 4f;
        }

        /// <summary>Solta o cursor e deixa arrastar o menu radial pela tela.</summary>
        public void MoveMenu() {
            if (_menu.Moving) return;
            _grabber.Release(false);
            _personal.Release();
            HandMode = Paused = false;
            _menu.Move();
            Relock();
        }

        /// <summary>Traz a tela de mídia para a frente ou a devolve ao lugar.</summary>
        public void BringScreen() {
            _stage.Bring(Body.Position, View.Yaw);
            _studio?.Reveal(_stage.Stand, _stage.Near);
            _rest?.Reveal(_stage.Stand, _stage.Near);
        }

        /// <summary>Traz o painel de luz e clima para perto ou o guarda.</summary>
        public void BringPanel() => _lab.Bring(Body.Position, View.Yaw, _session.Body.EyeHeight);

        public void RestoreThings() => _things.RestoreAll();

        /// <summary>Acende a luz móvel à frente do avatar, pronta para pegar.</summary>
        public void BringLamp() {
            Lab.Light(3).on = true;
            if (_things.Held == _sky.Loose) _things.Drop(false);
            var eye = _session.Body.EyeHeight;
            _sky.Loose.Root.position = Body.Position + Vector3.up * eye + Quaternion.Euler(0f, View.Yaw, 0f) * new Vector3(0.25f, 0f, 0.8f) * Mathf.Max(0.5f, eye);
        }

        /// <summary>Leva o avatar a um lugar do mapa, ou ao quarto. Antes larga o que está na mão e levanta. Na cena do usuário só existe o centro.</summary>
        public void GoTo(int place) {
            if (place != 0 && _room == null) return;
            _passage.Finish();
            _opens = null;
            // Entrar no estúdio ou no quarto e sair deles tem passagem; o resto do mapa é direto.
            if (place == TestRoom.RestPlace) Visit();
            else if (Rest.Inside || _studio != null && (place == TestRoom.StudioPlace) != _studio.On) _passage.Play(Threshold(place == TestRoom.StudioPlace), () => Land(place), place == TestRoom.StudioPlace ? StudioReady : Drawn);
            else Land(place);
        }

        /// <summary>As imagens dos botões do ambiente só podem ser tiradas fora do estúdio.</summary>
        private bool Drawn() => Studio.Inside || Rest.Inside || LabShots.Left == 0;

        private static PassageLook Bedside => new PassageLook { title = Rest.World.title, note = Rest.World.note, light = Rest.World.light, sound = RoomTunes.Passes[0] };

        private static PassageLook Threshold(bool entering) => entering
            ? new PassageLook { title = "ESTÚDIO", note = Studio.Name, light = Studio.Accent, sound = RoomTunes.Passes[2] }
            : new PassageLook { title = "LABORATÓRIO", note = "Tudo volta como estava", inward = false, sound = RoomTunes.Passes[1] };

        private void Land(int place) {
            _grabber.Release(false);
            _personal.Release();
            _things.Drop(false);
            var p = TestRoom.Places[place];
            var yaw = _centerYaw + p.yaw;
            _arrivedAt = Time.unscaledTime;
            // A plataforma precisa existir antes de os pés procurarem o chão.
            Enter(place == TestRoom.StudioPlace);
            Sleep(false);
            var at = _center + Quaternion.Euler(0f, _centerYaw, 0f) * p.at;
            if (!Body.Arrive(at, yaw)) {
                _arrival = "Não há chão livre em " + p.name;
                return;
            }
            View.Yaw = yaw;
            View.Turned = 0f;
            View.Pitch = Studio.Inside ? _studioPage.Raise(Body.Position, _session.Body.EyeHeight) : 0f;
            _arrival = "Você está em: " + p.name;
        }

        // O quarto -------------------------------------------------------------------

        /// <summary>Monta o quarto ou o desmonta. Ele, os sons e as imagens dele só existem com alguém dentro.</summary>
        private void Sleep(bool inside) {
            if (_room == null || inside == (_rest != null)) return;
            if (!inside) {
                _rest.Dispose();
                _rest = null;
                if (_mirrorSlept) _mirror.Show();
                return;
            }
            _mirrorSlept = _mirror.Visible;
            _mirror.Hide();
            var hide = new List<Transform> { _room.Root, _stage.Lights };
            if (!_stage.Near) hide.Add(_stage.Stand);
            _rest = new StarRoom(_session, _root.transform, _room.Root.TransformPoint(TestRoom.RestFloor), _room.Root.rotation, hide, () => Body.Rise());
            Tell(Rest.World.hello + ". " + Quick.Main + " abre o painel");
        }

        /// <summary>Chega ao quarto, com a tela coberta.</summary>
        private void Dream() {
            _grabber.Release(false);
            _personal.Release();
            _things.Drop(false);
            _arrivedAt = Time.unscaledTime;
            Enter(false);
            Sleep(true);
            var yaw = _rest.ArriveYaw + _centerYaw;
            if (!Body.Arrive(_rest.Root.TransformPoint(_rest.Arrive), yaw)) return;
            View.Yaw = yaw;
            View.Pitch = View.Turned = 0f;
            _arrival = "Você está em: " + Rest.World.name;
        }

        /// <summary>Vai ao quarto, de qualquer lugar do mapa.</summary>
        internal void Visit() {
            if (_room == null || _passage.Busy || _rest != null) return;
            _passage.Play(Bedside, Dream, Drawn);
        }

        /// <summary>Troca de lugar dentro do mesmo quarto, com a tela coberta. arrive monta o lugar e diz onde se chega.</summary>
        internal void Hop(string title, string note, Color light, Func<(Vector3 at, float yaw)> arrive) {
            if (_rest == null || _passage.Busy) return;
            var room = _rest;
            _passage.Play(new PassageLook { title = title, note = note, light = light, sound = RoomTunes.Passes[1] }, () => {
                if (_rest != room) return;
                _grabber.Release(false);
                _personal.Release();
                _things.Drop(false);
                Body.Rise();
                var (at, yaw) = arrive();
                yaw += _centerYaw;
                if (!Body.Arrive(room.Root.TransformPoint(at), yaw)) return;
                View.Yaw = yaw;
                View.Pitch = View.Turned = 0f;
                _arrival = "Você está em: " + Rest.World.name;
            }, Drawn);
        }

        private void ToggleQuick() {
            if (Handy.On) { Handy.Close(); return; }
            if (CameraOn || Handling || _menu.Moving) { Tell(CameraOn ? "Feche a câmera de fotos para abrir o painel" : _session.Sway.On && !_session.Bones.On ? "Feche a física (Esc) para abrir o painel" : _session.Bones.On ? "Feche os ossos (B) para abrir o painel" : "Termine de mover o menu primeiro"); return; }
            if (_passage.Busy) return;
            if (_menu.Open) ToggleMenu();
            Handy.Open();
        }

        private readonly Echo _echo;

        /// <summary>O espaço em que se está agora. Numa cena que não é a do Forge, o ar livre.</summary>
        private Hollow Around() {
            var at = Body.Position;
            if (_rest != null) return _rest.SpaceAt(at);
            if (_room == null) return new Hollow("Ar livre", 30f, 30f, 12f, 0.2f, 0.7f);
            if (Studio.Inside) return new Hollow("Estúdio", 9f, 9f, 4f, 0.30f);
            return new Hollow("Laboratório", 30f, 30f, 8f, 0.16f, 0.30f);
        }

        /// <summary>Entrar e sair andando pela porta.</summary>
        private void TickRest(float dt) {
            if (_room == null) return;
            if (!_passage.Busy && Body.Chair == null) {
                if (_rest != null) {
                    if (_rest.AtDoor(Body.Position)) _passage.Play(Threshold(false), LeaveRest, Drawn);
                } else if (!Studio.Inside && _room.AtRest(Body.Position)) Visit();
            }
            _rest?.Tick(dt, Body.Chair, Body.Position);
        }

        /// <summary>De volta ao mapa, em frente à porta.</summary>
        private void LeaveRest() {
            _things.Drop(false);
            Sleep(false);
            Body.Arrive(_center + Quaternion.Euler(0f, _centerYaw, 0f) * (TestRoom.RestDoor + new Vector3(0f, 0f, 1.7f)), _centerYaw);
            View.Yaw = _centerYaw;
            View.Pitch = View.Turned = 0f;
        }

        // Estúdio --------------------------------------------------------------------

        private void Enter(bool on) {
            if (_studio == null || _studio.On == on) return;
            if (on) NeedStudio();
            else {
                Model.Leave();
                _studioPage.Restart();
            }
            _studio.Switch(on);
            if (on && StudioModel.HasMontage) Tell("Estúdio limpo. Para voltar ao que você tinha montado: Recuperar a última montagem");
            _mirror.CastsShadow = !on;
            // O centro do estúdio é da foto ao vivo; o espelho volta como estava ao sair.
            if (on) {
                _mirrorWas = _mirror.Visible;
                _mirror.Hide();
                _opens?.Invoke(_studioPage);
                _opens = null;
            } else if (_mirrorWas) _mirror.Show();
        }

        /// <summary>A cópia que posa no estúdio. Null até a primeira visita a ele, e sempre que a sala do Forge não está em uso.</summary>
        public StudioModel Model { get; private set; }
        /// <summary>A camada em que só você está.</summary>
        internal int SelfMask => _groups.Self;
        /// <summary>O móvel do estúdio que fica na frente de quem posa, ou null.</summary>
        internal GameObject StudioFront => _studio?.Front;
        internal GameObject StudioAll => _studio?.All;
        internal GameObject MirrorRoot => _mirror?.Root.gameObject;

        /// <summary>Quem está dentro de um lugar que vai ser ocupado passa para o lado, de olho no painel.</summary>
        internal void MakeWay(Vector3 spot) {
            var eye = _session.Body.EyeHeight;
            var from = Body.Position - spot;
            from.y = 0f;
            if (from.magnitude > eye * 0.55f) return;
            // De lado para a linha até as telas: a cópia não as tapa, e a foto e a gaveta cabem juntas na vista.
            var ahead = _studioPage.Middle - spot;
            var turn = Quaternion.Euler(0f, Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, 0f);
            var side = Vector3.Dot(turn * Vector3.right, _studio.Center - spot) > 0f ? 1f : -1f;
            var to = turn * new Vector3(1.05f * side, 0f, 0.15f) * Mathf.Max(0.7f, eye / 1.4f);
            var at = spot + to;
            at.y = Mathf.Min(spot.y, _studio.Center.y);
            var yaw = _studioPage.Facing(at);
            if (!Body.Arrive(at, yaw)) return;
            View.Yaw = yaw;
            View.Pitch = _studioPage.Raise(at, eye);
            View.Turned = 0f;
        }

        /// <summary>O mesmo, com um elenco: vai para o lugar livre mais perto, em volta dele.</summary>
        internal void MakeWay(List<Vector3> spots, Quaternion front) {
            var eye = _session.Body.EyeHeight;
            bool Free(Vector3 at) => spots.TrueForAll(s => new Vector2(at.x - s.x, at.z - s.z).magnitude > eye * 0.75f);
            if (Free(Body.Position)) return;
            var best = Vector3.zero;
            var near = float.MaxValue;
            for (var i = 0; i < 36; i++) {
                var at = _studio.Center + front * Quaternion.Euler(0f, i % 12 * 30f, 0f) * Vector3.forward * (eye * (1f + i / 12 * 0.4f));
                var far = (at - Body.Position).sqrMagnitude;
                // Perto demais das telas elas não cabem na vista; atrás do elenco, ele as tapa.
                var ahead = Vector3.Dot(at - _studio.Center, (_studioPage.Middle - _studio.Center).normalized);
                far += 6f * Mathf.Max(0f, Mathf.Abs(ahead) - 0.3f);
                if (far >= near || !Free(at)) continue;
                near = far;
                best = at;
            }
            if (near == float.MaxValue) return;
            var yaw = _studioPage.Facing(best);
            if (!Body.Arrive(best, yaw)) return;
            View.Yaw = yaw;
            View.Pitch = _studioPage.Raise(best, eye);
            View.Turned = 0f;
        }

        /// <summary>Vai ao estúdio, se ainda não está nele.</summary>
        public void OpenStudio() { if (!Studio.Inside) GoTo(TestRoom.StudioPlace); }

        /// <summary>Abre o editor de thumbnail: vai ao estúdio, com a foto no centro e o painel dele à esquerda.</summary>
        public void OpenThumb() => OpenLeft(s => s.OpenThumb());
        /// <summary>Abre as fotos prontas, no mesmo lugar.</summary>
        public void OpenMixes() => OpenLeft(s => s.OpenMixes());
        /// <summary>Abre o fundo por palavras, no mesmo lugar.</summary>
        public void OpenWords() => OpenLeft(s => s.OpenWords());

        private void OpenLeft(Action<StudioStage> open) {
            if (_studio == null) return;
            if (!Studio.Inside) {
                OpenStudio();
                _opens = open;
                return;
            }
            if (RoomMirrorOn) ToggleRoomMirror();
            open(_studioPage);
        }

        /// <summary>A página pedida de fora do estúdio, aberta na chegada.</summary>
        private Action<StudioStage> _opens;

        /// <summary>Tira da vista os painéis da tela e, no estúdio, também os dele e o espelho. H traz de volta.</summary>
        public void HidePanels() {
            _session.HideHelp = true;
            Tell("H traz os painéis de volta");
        }

        /// <summary>Liga e desliga a reação do estúdio à música, e diz se há música chegando.</summary>
        public void ToggleReact() {
            Studio.React = !Studio.React;
            Tell(!Studio.React ? "O estúdio não reage mais à música" : "O estúdio reage à música. " + (_session.Media?.Link.Describe() ?? ""));
        }

        /// <summary>O enquadramento pronto em uso na câmera de fotos.</summary>
        public PhotoFrame? Framed => _photo.Framed;

        /// <summary>Abre a câmera de fotos com o avatar já enquadrado.</summary>
        public void FramePhoto(PhotoFrame frame) {
            _frame = frame;
            if (!CameraOn) ToggleCamera();
            if (Studio.Inside && !Studio.Spinning) {
                // Quem clicou estava olhando para o painel: o avatar volta a ficar de frente para o estúdio.
                View.Yaw = _centerYaw;
                View.Pitch = View.Turned = 0f;
            }
            // O corpo leva dois quadros para virar.
            _framing = 3;
        }

        public void TakePhoto() {
            if (!CameraOn || Framed == null) FramePhoto(_frame);
            _photo.ShootIn(1f);
        }

        private void TickStudio() {
            if (_framing > 0 && --_framing == 0) _photo.Suggest(_frame, Studio.Inside ? _centerYaw : Body.Yaw);
            if (_studio == null) return;
            // O estúdio só olha a planta: quem anda longe num quarto passaria por cima dele.
            var holds = !Rest.Inside && _studio.Holds(Body.Position);
            // Quem entra ou sai andando passa pela mesma cena.
            if (holds != _studio.On && !_passage.Busy) _passage.Play(Threshold(holds), () => Enter(holds), holds ? StudioReady : Drawn);
            LabShots.Rush = _passage.Covered && !_studio.On;
            _studio.Tick();
            var clean = _studio.On && _session.HideHelp;
            if (clean != _clean) {
                _clean = clean;
                if (clean) {
                    _mirrorBack = _mirror.Visible;
                    _mirror.Hide();
                } else if (_mirrorBack) _mirror.Show();
            }
            _mirrorPage.InStudio.SetActive(!_studio.On || !clean && _mirror.Visible);
            if (_studioPage == null) return;
            _studioPage.Clean(clean || !_studio.On, _mirror.Visible);
            Model.Camera.Wanted = _studio.On && (_studioPage.Seen(View.Camera) || Model.Watched);
            if (_studio.On && !clean) _studioPage.Tick();
        }

        /// <summary>A plataforma leva o avatar e as cópias que estão nela.</summary>
        private void Turntable(bool walking, float dt) {
            if (walking) View.Turned = Mathf.MoveTowards(Mathf.DeltaAngle(0f, View.Turned), 0f, 720f * dt);
            if (_studio == null || !_studio.On || !Studio.Spinning) return;
            var by = Studio.Look.spin * dt;
            var turn = Quaternion.Euler(0f, by, 0f);
            var middle = _studio.Center;
            _studio.Spin(by);
            foreach (var c in FixedCopies.All) {
                var t = c.Avatar.transform;
                if (_studio.OnDisc(t.position)) t.SetPositionAndRotation(middle + turn * (t.position - middle), turn * t.rotation);
            }
            if (walking || Body.Chair != null || !Body.Grounded || !_studio.OnDisc(Body.Position)) return;
            var from = Body.Position - middle;
            Body.Carry(turn * from - from, by);
            // Em primeira pessoa o olhar vai junto; em terceira a câmera fica e o avatar gira na frente dela.
            if (View.View == ViewMode.First) View.Yaw += by; else View.Turned = Mathf.DeltaAngle(0f, View.Turned + by);
        }

        public void ToggleCamera() {
            _session.Bones.On = _session.Sway.On = false;
            _photo.Toggle();
            if (_photo.Open) NeedVisor(); else _visor?.Hide();
            _walkHeld = _flying = false;
            Relock();
        }

        private void Relock() => PlayInput.SetLock(!Paused && !FreeCursor);

        public void ToggleMenu() {
            _grabber.Release(false);
            _personal.Release();
            HandMode = Paused = false;
            _menu.Toggle();
            // Com o menu aberto o mouse continua preso: quem anda é o cursor do próprio menu.
            Relock();
        }

        public void ToggleHand() {
            if (_menu.Open) return;
            _session.Bones.On = _session.Sway.On = false;
            _grabber.Release(false);
            HandMode = !HandMode;
            Relock();
        }

        private void Escape() {
            if (Paused) Paused = false;
            else if (_menu.Moving) _menu.EndMove(false);
            else if (_menu.Open) { ToggleMenu(); return; }
            else if (Handy.On) { Handy.Close(); return; }
            else if (CameraOn && _visor?.ClosePanel() == true) return;
            else if (HandMode) { ToggleHand(); return; }
            else if (_session.Bones.On) _session.Bones.On = false;
            else if (_session.Sway.On) _session.Sway.On = false;
            else Paused = true;
            Relock();
        }

        /// <summary>O usuário foi para outro programa: o mouse é dele até clicar na tela de novo.</summary>
        public void Pause() {
            if (Paused) return;
            _grabber.Release(false);
            Paused = true;
            Relock();
        }

        private void ToggleMute() => _session.Params.Set(BuiltinParams.MuteSelf, _session.Params.Get(BuiltinParams.MuteSelf) == 0f ? 1f : 0f, "Tela");

        /// <summary>Clique com o cursor solto.</summary>
        private void Press(ref PlayInput input) {
            // Ajustando o menu, o clique é dos botões do ajuste.
            if (_menu.Moving && !Paused) return;
            var panel = _hud.Hit(input.pointer, out var action);
            if (!panel && !Paused && PhotoCursor && !HandMode) {
                _visor?.Press(input.pointer);
                input.use = input.click = false;
                return;
            }
            if (!panel && !Paused && PoseCursor) {
                _posePress = true;
                input.use = input.click = false;
                return;
            }
            if (!panel) {
                if (!Waiting) return;
                Paused = false;
                Relock();
                return;
            }
            // O clique é do painel: não puxa nem senta no que está atrás.
            input.use = input.hold = input.click = false;
            if (action != HudAction.None && action != HudAction.Radial) {
                WallPage.TapAt = Time.unscaledTime;
                _session.Menu.Play(action == HudAction.Chat ? MenuSound.Deny : MenuSound.Select, 0.8f);
            }
            switch (action) {
                case HudAction.Chat: Tell("O chat só existe dentro do jogo"); break;
                case HudAction.Pause: Escape(); break;
                case HudAction.Radial: ToggleMenu(); break;
                case HudAction.Mic: ToggleMute(); break;
                case HudAction.Face: NextFaceMirror(); break;
                case HudAction.View: View.ToggleView(); break;
                case HudAction.Cursor:
                    Paused = false;
                    ToggleHand();
                    Relock();
                    break;
            }
        }

        internal void Tick(float dt) {
            var input = PlayInput.Read(_menu.Open && !_menu.Moving, FreeCursor);
            if (_stage.Typing) {
                if (!Paused) _stage.Type(input);
                input = input.MouseOnly();
            } else if (Thumb.Writing) {
                if (!Paused) Thumb.Type(input);
                input = input.MouseOnly();
            } else if (Words.Writing) {
                if (!Paused) Words.Type(input);
                input = input.MouseOnly();
            }
            if (input.help) _session.HideHelp = !_session.HideHelp;
            if (input.escape) Escape();
            if (input.erase && !Paused && !Typing && Studio.Inside && Thumb.On && Thumb.Editing) Model?.Edit.Erase();
            if (input.press) Press(ref input);
            _pointerNow = input.pointer;
            if (Paused) input = new PlayInput();
            if (_menu.Moving) {
                if (!Paused) _menu.Edit(input);
                if (!_menu.Moving) Relock();
                // Nada do jogo responde enquanto o menu está sendo movido.
                input = new PlayInput { pointer = input.pointer };
            }
            UseBones(ref input);
            UseSway(ref input);
            UsePhoto(ref input, dt);
            // Um toque no Tab é do painel; segurado, é do cursor.
            if (Paused || _menu.Moving || CameraOn || Handling) _tabHeld = 0f;
            else if (input.tab) _tabHeld += Time.unscaledDeltaTime;
            else {
                if (_tabHeld > 0f && _tabHeld < Quick.Tap) input.panel = true;
                _tabHeld = 0f;
            }
            if (!CameraOn) input.tab &= _tabHeld >= Quick.Tap;
            var free = input.tab && !CameraOn && View.View == ViewMode.First;
            if (free != _tabFree) {
                _tabFree = free;
                // Soltar o Tab fora da aba Game não pode roubar o mouse do editor.
                if (free || Application.isFocused) Relock();
            }
            if (input.hand) ToggleHand();
            if (input.menu) ToggleMenu();
            if (_twice.Tick(input.stick, Quick.Look.down, dt)) input.panel = true;
            if (input.panel) ToggleQuick();
            if (Handy.On && (CameraOn || Handling || _passage.Covered)) Handy.Close(false);
            if (input.mirror) TogglePersonalMirror();
            if (input.face) ToggleFaceMirror();
            if (input.faceNext) NextFaceMirror();
            if (input.mute) ToggleMute();
            if (input.others) _session.SetOthers(_session.Others == null);
            if (Waiting || _menu.Moving) FixedCopies.DropKey();
            else FixedCopies.Key(input.copies, dt);
            if (input.copyLoop) FixedCopies.ToggleLoop(_session);
            if (input.home) GoTo(0);
            if (input.afk) _session.Body.Afk = !_session.Body.Afk;
            if (input.leftGesture > 0) _session.Body.SetGesture(true, input.leftGesture - 1);
            if (input.rightGesture > 0) _session.Body.SetGesture(false, input.rightGesture - 1);
            if (CameraOn && !HandMode && !_walkHeld) input.use = input.pin = false;
            // Com a roda apertada o mouse leva as mãos e a câmera espera. Com a câmera de fotos aberta, a roda é do voo.
            if (Hands.Tick(input.fly && !CameraOn && !_menu.Open && !FreeCursor && !_grabber.Holding && !_personal.Holding, input.look, dt)) {
                input.look = Vector2.zero;
                input.zoom = 0f;
            }
            Aim(ref input);
            View.Look(input);
            // Um quadro muito longo atravessaria paredes.
            dt = Mathf.Min(dt, 0.05f);
            if (_passage.Covered) {
                input.move = Vector2.zero;
                input.jump = false;
            }
            Turntable(input.move != Vector2.zero, dt);
            Body.Tick(input, View.Yaw + View.Turned, dt);
            _passage.Tick(Time.unscaledDeltaTime);
            TickStudio();
            TickRest(dt);
            Handy.Tick(Time.unscaledDeltaTime);
            _ui.Tick();
            _menu.Tick(dt);
            _menu.Steer(input);
            _hud.Tick(this);
            _poseView.Tick(_poseInput, _posePress, _poseHold, _session.Bones.On && PoseCursor && !Paused, Time.deltaTime);
            _swayView.Tick(_poseInput, _posePress, _poseHold, _swayPin, _session.Sway.On && PoseCursor && !Paused, _swayRoam);
            _faceView.Tick(input.move != Vector2.zero || input.jump, Time.deltaTime);
            _stage.Tick(dt);
            var lit = Studio.Inside && Model?.Stand is Vector3 stand ? stand : Body.Position;
            _lab.Tick(Body.Position, lit);
            _checks?.Tick(Body.Position, dt);
            Model?.Tick(dt);
            _sky.Tick(lit, View.Camera, dt);
            Sounds.Tick(Lab.Look, dt);
            _echo.Tick(Around(), View.Camera.transform.position, dt);
            NearMirror();
            _photoUi?.Tick();
            _photo.Tick(dt);
            if (CameraOn) {
                NeedVisor();
                _visor.Tick(_pointer, _held, PhotoCursor && !Paused && !HandMode, _flying, dt);
                HideSystemCursor();
            }
        }

        private PlayInput _poseInput;
        private bool _posing;

        /// <summary>Mexendo nos ossos o mouse é deles, o direito gira a câmera em volta do corpo, e andar fecha.</summary>
        private void UseBones(ref PlayInput input) {
            var desk = _session.Bones;
            if (input.bones && !_menu.Open && !Paused) desk.On = !desk.On;
            if (desk.On && (input.move != Vector2.zero || input.jump)) {
                desk.On = false;
                if (desk.Editor.Active) Tell("A pose continua. B volta aos ossos, e Repouso devolve tudo à animação");
            }
            if (desk.On != _posing) {
                _posing = desk.On;
                _poseLook = false;
                if (_posing) {
                    if (CameraOn) { _photo.Toggle(); _visor?.Hide(); }
                    HandMode = false;
                    _grabber.Release(false);
                    _personal.Release();
                    _session.Face.Released = true;
                }
                Relock();
            }
            View.Study = desk.On ? desk : null;
            _poseInput = input;
            _poseHold = input.hold;
            if (!desk.On) {
                if (!_session.Sway.On) _posePress = false;
                return;
            }
            var look = input.walk && !_menu.Open && !Paused && !_poseView.Tool.Dragging;
            if (look != _poseLook) {
                _poseLook = look;
                Relock();
            }
            if (_menu.Open) return;
            if (input.prone) desk.Editor.Undo();
            if (input.redo) desk.Editor.Redo();
            // Durante o arraste a roda leva a mão para longe ou para perto; fora dele, aproxima a câmera.
            if (_poseView.Tool.Dragging) input.zoom = 0f; else _poseInput.zoom = 0f;
            if (!look) input.look = Vector2.zero;
            input.crouch = input.prone = input.use = input.hold = input.pin = input.fly = input.tab = input.view = false;
        }

        private bool _swayPin;

        /// <summary>Parado, o mouse puxa a física e o direito gira a câmera em volta do corpo. Andando, a marcação fica e a mira puxa como sempre.</summary>
        private void UseSway(ref PlayInput input) {
            var desk = _session.Sway;
            _swayPin = false;
            if (input.sway && !_menu.Open && !Paused) {
                if (desk.On && _swayRoam) _swayRoam = false;
                else if (desk.On) desk.On = false;
                else if (desk.Possible) desk.On = true;
                else Tell("Este avatar não tem PhysBones");
            }
            var moves = input.move != Vector2.zero || input.jump;
            if (desk.On != _swaying) {
                _swaying = desk.On;
                _swayRoam = _poseLook = false;
                if (_swaying) {
                    if (CameraOn) { _photo.Toggle(); _visor?.Hide(); }
                    HandMode = false;
                    _grabber.Release(false);
                    _personal.Release();
                    _session.Face.Released = true;
                }
                Relock();
            } else if (desk.On && !_swayRoam && moves && !_menu.Open) {
                _swayRoam = true;
                _poseLook = false;
                desk.LetGo(false);
                Tell("A física continua marcada. Shift + B volta ao cursor, e Esc tira a marcação");
                Relock();
            } else if (_swayRoam != _wasRoaming) Relock();
            _wasRoaming = _swayRoam;
            if (!desk.On) return;
            if (_swayRoam) { _posePress = false; return; }
            View.Study = desk;
            var tool = _swayView.Tool;
            // Puxando, o direito fixa; solto, ele gira a câmera.
            _swayPin = tool.Dragging && input.pin;
            var look = input.walk && !_menu.Open && !Paused && !tool.Dragging && !_swayPin && !_pinHeld;
            _pinHeld = input.walk && (_pinHeld || _swayPin);
            if (look != _poseLook) {
                _poseLook = look;
                Relock();
            }
            if (_menu.Open) return;
            if (tool.Dragging) input.zoom = 0f; else _poseInput.zoom = 0f;
            if (!look) input.look = Vector2.zero;
            input.crouch = input.prone = input.use = input.hold = input.pin = input.fly = input.tab = input.view = false;
        }

        private bool _wasRoaming, _pinHeld;

        /// <summary>O espelho da sala atende no lugar mais perto do avatar.</summary>
        private void NearMirror() {
            _groups.Tick();
            if (_mirror == null) return;
            var best = 0;
            for (var i = 1; i < _room.MirrorSpots.Length; i++)
                if ((_room.MirrorSpots[i] - Body.Position).sqrMagnitude < (_room.MirrorSpots[best] - Body.Position).sqrMagnitude) best = i;
            Mirrors.Spot = best;
            _mirror.Place(_room.MirrorSpots[best], _centerYaw);
            var kind = Mirrors.Room;
            _mirror.World = kind != RoomMirrorKind.Clear;
            _mirror.Ui = kind == RoomMirrorKind.Full;
            _mirror.Cheap = kind == RoomMirrorKind.Light;
            _mirror.Clear = kind == RoomMirrorKind.Clear;
            _mirror.Size = Mirrors.Size;
            _mirrorPage.Tick(View.Camera.transform, _mirror.Visible, _mirror.Pixels, _mirror.Short);
            // Recortado, o espelho deixa ver o que está atrás: a placa de quando ele está parado não pode tapar.
            for (var i = 0; i < _room.Boards.Length; i++) {
                var show = !(_mirror.Visible && _mirror.Clear && i == best);
                if (_room.Boards[i].activeSelf != show) _room.Boards[i].SetActive(show);
            }
        }

        /// <summary>O cursor solto está em cima deste comando do canto.</summary>
        internal HudAction Under => FreeCursor && _hud.Hit(_pointerNow, out var a) ? a : HudAction.None;
        private Vector2 _pointer, _pointerNow;
        private bool _held;

        /// <summary>Botão direito anda como sempre; roda apertada voa e o avatar espera; solto, o mouse é dos controles.</summary>
        private void UsePhoto(ref PlayInput input, float dt) {
            if (!CameraOn) return;
            _pointer = input.pointer;
            _held = input.hold;
            var inside = input.pointer.x >= 0 && input.pointer.y >= 0 && input.pointer.x < Screen.width && input.pointer.y < Screen.height;
            var can = (inside || _walkHeld || _flying) && !Paused && !_menu.Open && !HandMode;
            bool walk = can && input.walk && !input.fly, fly = can && input.fly;
            if (walk != _walkHeld || fly != _flying) {
                _walkHeld = walk;
                _flying = fly;
                Relock();
            }
            if (fly) {
                _photo.Fly(input, dt);
                // Pilotando, o botão esquerdo dispara sem soltar a câmera.
                if (input.use) _photo.Shoot();
                input.use = input.jump = input.crouch = input.prone = false;
            }
            if (PhotoCursor && !HandMode) {
                if (input.zoom != 0f && _visor?.Wheel(input.pointer, input.zoom) == true) input.zoom = 0f;
                // Com o cursor no visor, Z é o zoom: o avatar não deita nem agacha.
                input.jump = input.crouch = input.prone = false;
            }
            if (walk) { input.pin = false; return; }
            if (_menu.Open || HandMode && !fly) return;
            input.move = input.look = Vector2.zero;
            input.run = false;
            input.hold = false;
        }

        // O cursor do Windows some dentro da aba Game: quem aparece é o verde do visor.
        private void HideSystemCursor() {
            if (PlayInput.Override != null || PlayInput.Locked) return;
            var p = _pointer;
            var inside = p.x >= 0 && p.y >= 0 && p.x < Screen.width && p.y < Screen.height;
            Cursor.visible = !(inside && PhotoCursor && !Paused && !HandMode);
        }

        private readonly Outline _mark = new Outline { Paint = Color.white };
        private Transform _aimed, _aimedBefore;

        /// <summary>Objeto ou assento na mira: contorno em volta, e um toque ao chegar nele.</summary>
        private void Mark(Transform t) {
            if (t != null) {
                WallPage.HotFrame = Time.frameCount;
                if (t != _aimedBefore) _session.Menu.Play(MenuSound.Hover, 0.4f);
            }
            _aimedBefore = _aimed = t;
        }

        private void Aim(ref PlayInput input) {
            Hint = null;
            _aimed = null;
            var contacts = _session.Contacts;
            if (contacts.ByMouse && (!input.hold || _menu.Open)) contacts.Release();
            if (_menu.Open || Handling) return;
            var ray = FreeCursor ? View.Camera.ScreenPointToRay(input.pointer) : new Ray(View.Camera.transform.position, View.Camera.transform.forward);
            if (_grabber.Holding) {
                if (input.pin || !input.hold) _grabber.Release(input.pin);
                else {
                    if (FreeCursor) _grabber.Follow(ray, input.zoom); else _grabber.Move(input.look, input.zoom);
                    input.look = Vector2.zero;
                    input.zoom = 0f;
                    Hint = contacts.Current != null ? Touching(contacts.Current) : Pulling;
                    return;
                }
            }
            if (_personal.Holding) {
                if (input.hold) {
                    if (_personal.Turning) {
                        // Com o cursor solto o movimento vem da posição dele na tela.
                        _personal.Turn(FreeCursor ? (input.pointer - _pointerBefore) * 0.1f : input.look);
                        input.look = Vector2.zero;
                    } else _personal.Reach(input.zoom);
                    _pointerBefore = input.pointer;
                    input.zoom = 0f;
                    Hint = _personal.Turning ? "Mova o mouse para girar o espelho" : Mirrors.Personal.immersive ? "Arraste para mover · a roda aproxima e afasta" : "Arraste para mover";
                    return;
                }
                _personal.Release();
            }
            // O painel aberto está mais perto que tudo.
            if (_things.Held == null && !_lab.Holding && !_stage.Holding && !StudioHolding && Handy.Aim(ray, input.use, input.hold, ref input.zoom) is string quick) {
                Hint = quick;
                input.use = input.hold = input.pin = false;
                return;
            }
            var onMirror = _things.Held == null && !_lab.Holding && !_stage.Holding && !StudioHolding && _personal.Over(ray, out var near_) && !Blocked(ray) && !Closer(ray, near_);
            _personal.Mark(onMirror, input.look != Vector2.zero || FreeCursor && input.pointer != _pointerBefore);
            if (onMirror) {
                _pointerBefore = input.pointer;
                if (_personal.AimPin(ray, input.use, ref input.zoom) is string pin) {
                    Hint = pin;
                    return;
                }
            }
            if (onMirror && _personal.Look(ray, out var far, out var handle)) {
                if (handle) Hint = "Clique e arraste para girar o espelho";
                if (input.use) {
                    // O próprio cabelo ou cauda, entre os olhos e o vidro, vem primeiro.
                    if (!handle && _grabber.TryGrab(ray, far)) {
                        input.look = Vector2.zero;
                        Hint = Pulling;
                        return;
                    }
                    _personal.Take(ray, far, handle);
                    _pointerBefore = input.pointer;
                }
                return;
            }
            // Outra cópia do elenco, na frente das telas: um clique passa os controles para ela.
            if (Studio.Inside && !_clean && Model != null && Model.Count > 1 && _things.Held == null && !_lab.Holding && !_stage.Holding && !StudioHolding
                && Model.Over(ray, out var away) is CastMember other && (other != Model.Current || !Model.HasMenu) && !Blocked(ray) && !Closer(ray, away)) {
                Hint = $"Clique para mudar a cópia {other.number}: {other.move?.name}";
                if (input.use) Model.Choose(other);
                return;
            }
            // A tela vem antes do que está atrás dela, mas o avatar na frente continua podendo ser puxado.
            string screen = null;
            if (_rest != null && !_lab.Holding && !_stage.Holding) screen = _rest.Aim(ray, input.use, input.hold, ref input.zoom);
            if (screen == null && (_lab.Holding || _stage.Holding || StudioHolding || !Blocked(ray))) {
                // Quem está sendo arrastado tem a vez, mesmo com a mira já em outro painel.
                if (Studio.Inside && !_clean && !_lab.Holding && !_stage.Holding) screen = _studioPage.Aim(ray, input.use, input.hold, ref input.zoom);
                if (screen == null && !_lab.Holding && !StudioHolding) screen = _stage.Aim(ray, input.use, input.hold, ref input.zoom);
                if (screen == null && !StudioHolding) screen = _lab.Aim(ray, input.use, input.hold, ref input.zoom);
                if (screen == null && _checks != null && !StudioHolding && !_lab.Holding && !_stage.Holding) screen = _checks.Aim(ray, input.use, input.hold, ref input.zoom);
                if (screen == null && _mirrorPage != null && !StudioHolding && !_lab.Holding && !_stage.Holding) screen = _mirrorPage.Aim(ray, input.use, input.hold, ref input.zoom);
            }
            if (screen != null) {
                Hint = screen == "" && _stage.Resting ? null : screen;
                return;
            }
            if (_things.Held != null) {
                _things.Reach(input.zoom);
                input.zoom = 0f;
                Hint = "Botão direito solta · a roda aproxima e afasta";
                if (input.pin) {
                    _things.Drop(true);
                    _session.Menu.Play(MenuSound.Back, 0.8f);
                }
                return;
            }
            var thing = _things.Look(ray, Reach + (View.View == ViewMode.First ? 0f : 2f));
            var chair = Body.Chair == null && _room != null && Rest.Look.seats ? (_rest != null ? _rest.Spots : _room.Chairs).Find(c => Looking(ray, c)) : null;
            var toy = _rest != null && thing == null ? _rest.Look(ray, Body.Position, Reach) : null;
            if (toy != null) chair = null;
            // A cama vem sem deitar; quem ainda não viu onde se liga fica sabendo.
            var bed = chair != null && _rest != null && !Rest.Look.lying && (chair == _rest.Spots[0] || chair == _rest.Spots[1]);
            if (bed) chair = null;
            Mark(thing != null ? thing.Root : chair?.Root);
            if (thing != null) Hint = "Clique para pegar: " + thing.Root.name;
            else if (toy != null) Hint = toy.hint();
            else if (bed && !Quick.Look.taught) Hint = "Deitar está desligado. Ligue no painel, tecla " + Quick.Main + ", parte Assentos";
            else if (chair != null) Hint = (chair.Lies ? "Clique para deitar: " : "Clique para sentar: ") + chair.Root.name;
            else if (contacts.Current != null) Hint = Touching(contacts.Current);
            else if (contacts.Pick(ray) is VRC.Dynamics.ContactReceiver near) {
                Hint = "Clique e segure: contato " + near.name;
                // O mesmo clique ainda pode puxar o PhysBone que está ali, como a mão no jogo.
                if (input.use) contacts.Touch(near, true);
            }
            // Deitado a frase vai embora: ninguém dorme com letreiro na frente.
            else if (Body.Chair is { Lies: true }) Hint = Time.unscaledTime - _liedAt < 6f ? "Espaço ou andar para levantar · H esconde os painéis" : null;
            else if (Body.Chair != null) Hint = "Espaço ou andar para levantar";
            else if (HandMode) Hint = "Modo mão: clique e arraste · G volta à câmera";
            else if (_tabFree) Hint = "Cursor solto · solte o Tab para voltar";
            if (!input.use) return;
            if (thing != null || chair != null || toy != null) {
                WallPage.TapAt = Time.unscaledTime;
                _session.Menu.Play(MenuSound.Select, 0.8f);
            }
            if (thing != null) _things.Take(thing);
            else if (toy != null) toy.use();
            else if (chair != null) {
                Body.Sit(chair);
                _liedAt = Time.unscaledTime;
                // Quem senta de frente para o encosto não quer ficar olhando para ele.
                View.Yaw = chair.Yaw;
                View.Pitch = chair.Lies ? -3f : 0f;
            }
            else if (_grabber.TryGrab(ray)) {
                if (_session.Sway.On && _grabber.Chain is VRC.Dynamics.VRCPhysBoneBase pulled) _session.Sway.Select(pulled);
                input.look = Vector2.zero;
                Hint = Pulling;
            }
        }

        private bool StudioHolding => _studioPage != null && _studioPage.Holding;

        /// <summary>Algum objeto do mapa está na frente do espelho.</summary>
        private static bool Closer(Ray ray, float far) => Physics.Raycast(ray, out var hit, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.distance > 0f;

        /// <summary>O corpo do avatar está no caminho da mira, fora da primeira pessoa.</summary>
        private bool Blocked(Ray ray) {
            if (View.View == ViewMode.First) return false;
            var eye = _session.Body.EyeHeight;
            for (var i = 0; i <= 6; i++)
                if (Vector3.Cross(ray.direction, Body.Position + Vector3.up * (eye * Body.Upright * i / 6f) - ray.origin).magnitude < eye * 0.14f) return true;
            return false;
        }

        private string Touching(VRC.Dynamics.ContactReceiver r) {
            var p = _session.Params.Find(r.parameter);
            return "Tocando " + r.name + (p == null ? " · sem parâmetro" : $" · {p.name} = {p.Value:0.##}");
        }

        private bool Looking(Ray ray, Chair chair) {
            return Vector3.Distance(Body.Position, chair.Seat) < Reach
                   && Physics.Raycast(ray, out var hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                   && hit.transform.IsChildOf(chair.Root);
        }

        internal void LateTick(float dt) {
            View.LateTick(dt);
            Handy.LateTick(dt);
            Hands.LateTick();
            Solid.LateTick(dt, View.Camera != null ? View.Camera.transform : null);
            _grabber.LateTick();
            if (_things.Held != null && !_things.Held.Root.gameObject.activeInHierarchy) _things.Drop(false);
            var ray = FreeCursor ? View.Camera.ScreenPointToRay(_pointerNow) : new Ray(View.Camera.transform.position, View.Camera.transform.forward);
            _things.LateTick(ray, dt);
            _poseView.Tool.Draw(dt);
            _swayView.Tool.Draw(dt);
            _posePress = false;
            _photo.LateTick(dt);
            _personal.LateTick(ray);
            _mark.Draw(_aimed != null && !_clean ? _aimed.gameObject : null, View.Camera);
            _mirror?.LateTick();
            _face.LateTick();
        }

        public void Dispose() {
            PlayInput.SetLock(false);
            Solid.Dispose();
            WallPage.Sound = null;
            _mark.Dispose();
            Mirrors.Streaming = false;
            _poseView.Dispose();
            _swayView.Dispose();
            _grabber.Dispose();
            _mirror?.Dispose();
            _personal.Dispose();
            _menu.Dispose();
            _visor?.Dispose();
            _photo.Dispose();
            _photoUi?.Dispose();
            _face.Dispose();
            _groups.Dispose();
            Handy.Dispose();
            _rest?.Dispose();
            _stage.Dispose();
            _checks?.Dispose();
            _lab.Dispose();
            Model?.Dispose();
            _studioPage?.Dispose();
            _mirrorPage?.Dispose();
            _studio?.Dispose();
            Sounds.Dispose();
            _echo.Dispose();
            _sky.Dispose();
            _ui.Dispose();
            View.Dispose();
            Body.Dispose();
            _room?.Dispose();
            if (_root == null) return;
            // Destroy só age no fim do quadro; desligar já tira o chão se o teste recomeçar agora.
            _root.SetActive(false);
            Object.Destroy(_root);
        }
    }
}
