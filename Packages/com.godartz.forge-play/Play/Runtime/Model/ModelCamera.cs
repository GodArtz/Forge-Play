using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// A câmera 4:3 do estúdio: aponta para a cópia que posa, ou para você quando não há cópia, mostra a prévia e grava a foto no projeto.
    /// O SDK corta a thumbnail em 800 × 600, então a foto já sai nessa proporção e nada dela se perde.
    /// </summary>
    public sealed partial class ModelCamera : IDisposable {
        public const string DefaultFolder = "Assets/GodArtz/Fotos";
        private const string FolderKey = "GodArtz.Forge.Play.PhotoFolder", SizeKey = "GodArtz.Forge.Play.ModelPhotoSize";
        private const float Aspect = 4f / 3f, Rate = 1f / 20f, Settle = 0.45f, Again = 0.6f;
        private static readonly int ShaderMode = Shader.PropertyToID("_VRChatCameraMode");
        public static readonly Vector2Int[] Sizes = { new Vector2Int(800, 600), new Vector2Int(1600, 1200), new Vector2Int(3200, 2400) };

        private readonly PlaySession _session;
        private readonly StudioModel _model;
        private readonly WalkMode _walk;
        private readonly Camera _camera;
        private readonly RenderTexture _preview, _screen;
        private readonly FinishLens _finish = new FinishLens();
        private readonly EdgeLine _edge = new EdgeLine();
        private readonly BodyOver _over = new BodyOver();
        /// <summary>Quem posa, para os filtros que valem só no fundo ou só no personagem.</summary>
        private readonly BodyOver _who = new BodyOver();
        private readonly DepthTap _tap;
        private readonly GlassMark _glass = new GlassMark();
        private readonly LayerSwap _hidden = new LayerSwap(PhotoCamera.HiddenLayer);
        private readonly float _front;
        private Vector3 _anchor;
        private Vector3 _shotAt;
        private float _stirred;
        private Quaternion _shotTurn = Quaternion.identity;
        private float _cost;
        // A prévia enquadra poucos metros.
        private const float Reach = 14f;
        private float _reach, _deep, _wait = -1f, _next, _seenFrom;
        private int _shoot;
        private object _shown;
        private int _late;
        // Do osso da cabeça ao alto do cabelo, medido uma vez por enquadramento em cada um.
        private readonly Dictionary<PlaySession, HeadTop> _tops = new Dictionary<PlaySession, HeadTop>();

        /// <summary>Quem está na foto: a cópia, ou você quando ela não existe.</summary>
        private PlaySession Who => _model.Present ? _model.Copy.Session : _session;

        /// <summary>O enquadramento abre para caber o elenco inteiro. Desligado, mostra só a escolhida.</summary>
        public bool Everyone { get => _everyone; set { _everyone = value; _only = null; Touch(); } }
        private bool _everyone = true;
        private bool Group => _everyone && Shown > 1;
        private int Shown => _only != null ? _only.Count(c => c.Present) : _model.Count;
        private List<CastMember> _only;
        /// <summary>Só estas saem na foto. Null: todas.</summary>
        internal void Only(List<CastMember> these) {
            _only = these;
            Touch();
        }
        /// <summary>Quem sai na foto.</summary>
        internal IEnumerable<CastMember> Posing => _model.Cast.Where(c => c.Present && (_everyone ? !Hides(c) : c.copy.Session == Who));
        private bool Hides(CastMember c) => _only != null && !_only.Contains(c);
        private object Subject => Group ? _model : (object)Who;

        public PhotoFrame Frame { get; private set; } = PhotoFrame.Bust;
        /// <summary>1 é o enquadramento pronto; menos chega mais perto.</summary>
        public float Distance { get; set; } = 1f;
        public float Lift { get; set; }
        public float Slide { get; set; }
        public float Orbit { get; set; } = 10f;
        public float Pitch { get; set; }
        public float Roll { get; set; }
        public float Fov { get; set; } = 28f;
        /// <summary>O seu avatar também sai na foto.</summary>
        public bool ShowsYou { get; set; }
        /// <summary>Alguém está vendo a prévia.</summary>
        internal bool Wanted { get; set; }
        internal bool Shooting => _shoot > 0;
        /// <summary>Igual à foto, para a janela do editor.</summary>
        public RenderTexture Preview => _preview;
        /// <summary>Para a tela dentro do estúdio.</summary>
        internal RenderTexture Screen => _screen;
        /// <summary>Moldura, textos e selos por cima da foto.</summary>
        internal ThumbSheet Thumbs { get; }
        public Vector3 Position => _camera.transform.position;
        /// <summary>A última foto gravada, como caminho do projeto, ou null.</summary>
        public string Last { get; private set; }
        public string Note { get; private set; }
        public Knob[] Knobs { get; }

        /// <summary>Quem abre a escolha de pasta é o editor.</summary>
        public static Action AskFolder;
        /// <summary>Uma foto nova entrou no projeto.</summary>
        public static event Action<string> Saved;

        public static string Folder {
            get => PlayerPrefs.GetString(FolderKey, DefaultFolder);
            set => PlayerPrefs.SetString(FolderKey, value);
        }

        public static int Size {
            get => Mathf.Clamp(PlayerPrefs.GetInt(SizeKey, 1), 0, Sizes.Length - 1);
            set => PlayerPrefs.SetInt(SizeKey, value);
        }

        internal ModelCamera(PlaySession session, StudioModel model, WalkMode walk, Transform parent, float front) {
            _session = session;
            _model = model;
            _walk = walk;
            _front = front;
            var go = new GameObject("Câmera do modelo");
            go.transform.SetParent(parent, false);
            _camera = go.AddComponent<Camera>();
            _camera.enabled = false;
            _tap = go.AddComponent<DepthTap>();
            _tap.paint = _finish.Paint;
            _tap.enabled = false;
            _preview = new RenderTexture(960, 720, 0, RenderTextureFormat.ARGB32) { name = "Forge prévia 4:3" };
            // Sem o brilho da lente: a tela da foto fica no mapa, e a lente de quem joga já passa por ela.
            _screen = new RenderTexture(960, 720, 0, RenderTextureFormat.DefaultHDR) { name = "Forge foto ao vivo" };
            Thumbs = new ThumbSheet(parent);
            Thumb.Ask = Faces;
            Knobs = new[] {
                new Knob { name = "Distância", unit = "×", min = 0.4f, max = 3f, normal = 1f, step = 0.05f, get = () => Distance, set = v => Distance = v },
                new Knob { name = "Altura", unit = "m", min = -1f, max = 1f, normal = 0f, step = 0.01f, get = () => Lift, set = v => Lift = v },
                new Knob { name = "Para o lado", unit = "m", min = -1f, max = 1f, normal = 0f, step = 0.01f, get = () => Slide, set = v => Slide = v },
                new Knob { name = "Em volta", unit = "°", min = -180f, max = 180f, normal = 10f, step = 1f, get = () => Orbit, set = v => Orbit = v },
                new Knob { name = "De cima ou de baixo", unit = "°", min = -40f, max = 60f, normal = 0f, step = 1f, get = () => Pitch, set = v => Pitch = v },
                new Knob { name = "Inclinação", unit = "°", min = -45f, max = 45f, normal = 0f, step = 1f, get = () => Roll, set = v => Roll = v },
                new Knob { name = "Lente", unit = "°", min = 12f, max = 75f, normal = 28f, step = 1f, tip = "Menor achata o rosto, maior deforma. O tamanho dele na foto não muda", get = () => Fov, set = v => Fov = v }
            };
        }

        /// <summary>Um dos três enquadramentos prontos, com o que foi ajustado à mão de volta ao padrão.</summary>
        public void Fit(PhotoFrame frame) {
            Frame = frame;
            _byHand = false;
            _shot = null;
            foreach (var k in Knobs) k.Reset();
            // Uma pose que ainda está chegando é esperada.
            _wait = Mathf.Max(_wait, 0.02f);
        }

        /// <summary>O ângulo pronto em uso, enquanto nada dele foi mexido à mão.</summary>
        public CameraShot Shot => _shot != null && _asked == Values() ? _shot : null;
        private CameraShot _shot;
        private (float, float, float, float, float, float, float) _asked;
        private (float, float, float, float, float, float, float) Values() => (Distance, Lift, Slide, Orbit, Pitch, Roll, Fov);

        /// <summary>Um ângulo pronto. O enquadramento é procurado de novo.</summary>
        public void Use(CameraShot shot) => Use(shot, null, 1f, 0f, 0f);

        internal void Use(CameraShot shot, PhotoFrame? frame, float closer, float lift, float turn) {
            var eye = _session.Body.EyeHeight;
            Fit(frame ?? shot.frame);
            Distance = shot.distance * closer;
            Lift = (shot.lift + lift) * eye;
            Slide = shot.slide * eye;
            Orbit = shot.orbit + turn;
            Pitch = shot.pitch;
            Roll = shot.roll;
            Fov = shot.fov;
            _shot = shot;
            (_high, _top, _under) = (46f, 0f, 0f);
            _asked = Values();
        }

        /// <summary>Os ajustes em texto curto, para saber se algo mudou.</summary>
        internal string Marks => $"{(int)Frame} {Distance:0.00} {Lift:0.00} {Slide:0.00} {Orbit:0.0} {Pitch:0.0} {Roll:0.0} {Fov:0.0}";
        /// <summary>Os do enquadramento de quem acaba de entrar.</summary>
        internal string FreshMarks => _fresh ??= $"{(int)PhotoFrame.Bust} " + string.Format("{0:0.00} {1:0.00} {2:0.00} {3:0.0} {4:0.0} {5:0.0} {6:0.0}", Knobs[0].normal, Knobs[1].normal, Knobs[2].normal, Knobs[3].normal, Knobs[4].normal, Knobs[5].normal, Knobs[6].normal);
        private string _fresh;
        /// <summary>A última mudança veio de um ângulo pronto, e não da mão.</summary>
        internal bool Untouched => !_byHand;
        private bool _byHand;
        internal void Touched() => _byHand = true;

        /// <summary>Guarda a câmera como está. Chamar o que volta a põe no lugar.</summary>
        internal Action Keep() {
            var (frame, shot, asked, v, everyone, only) = (Frame, _shot, _asked, Values(), _everyone, _only);
            return () => {
                _asks = _other = false;
                _again = 0f;
                Frame = frame;
                (Distance, Lift, Slide, Orbit, Pitch, Roll, Fov) = v;
                (_shot, _asked, _everyone, _only) = (shot, asked, everyone, only);
                Touch();
            };
        }

        internal void Write(Montage m) {
            (m.frame, m.shot, m.everyone, m.camera) = ((int)Frame, Shot?.name ?? "", _everyone, new[] { Distance, Lift, Slide, Orbit, Pitch, Roll, Fov });
            m.only = _only?.Where(c => c.Present).Select(c => c.number).ToArray() ?? Array.Empty<int>();
        }

        internal void Read(Montage m, IEnumerable<CastMember> cast) {
            Fit((PhotoFrame)m.frame);
            _everyone = m.everyone;
            _only = m.only.Length == 0 ? null : cast.Where(c => m.only.Contains(c.number)).ToList();
            if (m.camera.Length == 7) (Distance, Lift, Slide, Orbit, Pitch, Roll, Fov) = (m.camera[0], m.camera[1], m.camera[2], m.camera[3], m.camera[4], m.camera[5], m.camera[6]);
            _shot = CameraShot.Named(m.shot);
            _asked = Values();
            Touch();
        }

        /// <summary>Pinta as miniaturas da fita com a foto de agora. Null: ninguém está olhando para elas.</summary>
        internal Action<RenderTexture, FinishLens> Minis { get; set; }
        /// <summary>As miniaturas mostram desfoque de fundo.</summary>
        internal bool MinisDeep { get; set; }
        /// <summary>Elas separam quem posa do fundo.</summary>
        internal bool MinisMask { get; set; }
        // Até onde é nítido, e quanto leva para desfocar tudo.
        private Vector2 _focus = new Vector2(3f, 1f);

        /// <summary>Uma foto pequena de agora, com moldura.</summary>
        internal void Picture(RenderTexture to) { if (_reach > 0f) Draw(to); }

        /// <summary>A pose mudou: o enquadramento procura a cabeça de novo, com os ajustes que já tinha.</summary>
        internal void Touch() => _wait = Settle;

        /// <summary>O elenco mudou de lugar ou de tamanho.</summary>
        internal void Regroup() { if (_wait < 0f) _wait = 0.1f; }

        /// <summary>De onde a onde a foto mostra. Com uma pessoa só, fica guardado a partir dela, para acompanhar quando muda de lugar.</summary>
        private void Measure() {
            var who = Who;
            _seenFrom = Orbit;
            var soft = _shown == Subject && _reach > 0f && (!_model.Present || Group && Studio.Spinning) ? 0.5f : 1f;
            _shown = Subject;
            Vector3 anchor;
            float reach, deep = 0f;
            if (Group) {
                var turn = Quaternion.Euler(0f, _front + Orbit, 0f);
                Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
                foreach (var c in _model.Cast) {
                    if (!c.Present || Hides(c)) continue;
                    Extent(c.copy.Session, out var middle, out var low, out var top, out var side);
                    side = Mathf.Max(side, c.copy.Session.Body.EyeHeight * 0.24f);
                    var p = Quaternion.Inverse(turn) * middle;
                    min = Vector3.Min(min, new Vector3(p.x - side, low, p.z));
                    max = Vector3.Max(max, new Vector3(p.x + side, top, p.z));
                }
                anchor = turn * ((min + max) * 0.5f);
                // A que está mais perto da câmera aparece maior: o quadro cabe nela.
                deep = (max.z - min.z) * 0.5f;
                reach = Mathf.Max((max.y - min.y) * 0.5f, (max.x - min.x) * 0.5f / Aspect) * 1.1f;
                // Quadro largo sobra na altura: a sobra vai para o corpo, e não para cima das cabeças.
                var ground = _model.Cast.Where(c => c.Present).Min(c => c.Body.position.y);
                anchor.y = Mathf.Min(anchor.y, Mathf.Max(max.y - reach / 1.1f, ground + reach * 0.85f));
            } else {
                Extent(who, out var middle, out var low, out var top, out var side);
                anchor = who.Rig.animator.transform.InverseTransformPoint(middle);
                reach = Mathf.Max((top - low) * 0.5f, side / Aspect) * 1.1f;
            }
            // Você anda, agacha e pula: a câmera acompanha sem dar trancos.
            _anchor = Vector3.Lerp(_anchor, anchor, soft);
            _reach = Mathf.Lerp(_reach, reach, soft);
            _deep = Mathf.Lerp(_deep, deep, soft);
        }

        /// <summary>O que o enquadramento pede de uma pessoa: o meio, o mais baixo, o mais alto e quanto ela ocupa para cada lado.</summary>
        private void Extent(PlaySession who, out Vector3 middle, out float low, out float top, out float side) {
            var animator = who.Rig.animator;
            var body = animator.transform;
            FaceRig.Where(who, out var face, out var turned, out var eye);
            var bone = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            var head = bone != null ? bone.position : face;
            var crown = Above(who, bone, eye);
            top = head.y + crown;
            if (Frame == PhotoFrame.Body) {
                Vector3 min = head, max = head;
                for (var b = HumanBodyBones.Hips; animator.isHuman && b < HumanBodyBones.LastBone; b++) {
                    if (b >= HumanBodyBones.LeftEye && b <= HumanBodyBones.Jaw || !(animator.GetBoneTransform(b) is Transform t) || t == null) continue;
                    var p = Quaternion.Inverse(Quaternion.Euler(0f, _front + Orbit, 0f)) * (t.position - body.position);
                    min = b == HumanBodyBones.Hips ? p : Vector3.Min(min, p);
                    max = b == HumanBodyBones.Hips ? p : Vector3.Max(max, p);
                }
                if (!animator.isHuman) min = max = Vector3.zero;
                else {
                    // Deitada, a cabeça e o que há em cima dela ocupam o lado, e não o alto.
                    var p = Quaternion.Inverse(Quaternion.Euler(0f, _front + Orbit, 0f)) * (head + turned * Vector3.up * crown - body.position);
                    min = Vector3.Min(min, new Vector3(p.x, min.y, p.z));
                    max = Vector3.Max(max, new Vector3(p.x, max.y, p.z));
                }
                low = Mathf.Min(body.position.y + min.y - eye * 0.05f, body.position.y);
                top = Mathf.Max(top, body.position.y + max.y + eye * 0.05f);
                side = Mathf.Max(max.x - min.x, max.z - min.z) * 0.5f + eye * 0.08f;
                var c = Quaternion.Euler(0f, _front + Orbit, 0f) * ((min + max) * 0.5f);
                middle = new Vector3(body.position.x + c.x, 0f, body.position.z + c.z);
            } else {
                // Pelo rosto e não pelos pés: inclinado ou agachado, o corpo segue para outro lado.
                low = face.y - eye * (Frame == PhotoFrame.Face ? 0.14f : 0.5f);
                side = 0f;
                middle = Vector3.Lerp(head, face, 0.4f);
            }
            Held(who, ref middle, ref low, ref top, ref side, eye);
            middle.y = (low + top) * 0.5f;
        }

        private float Above(PlaySession who, Transform head, float eye) {
            if (head == null) return eye * 0.2f;
            if (!_tops.TryGetValue(who, out var top)) {
                foreach (var gone in _tops.Keys.Where(k => k.Avatar == null).ToArray()) _tops.Remove(gone);
                _tops[who] = top = new HeadTop(who.Avatar.gameObject, head);
            }
            return top.Above(eye);
        }

        /// <summary>Onde o corpo desta cópia aparece na foto. Null: está atrás da câmera.</summary>
        internal PopSpots Spots(CastMember c) {
            var who = c.copy.Session;
            var animator = who.Rig.animator;
            if (_reach <= 0f) return null;
            var eye = who.Body.EyeHeight;
            _camera.aspect = Aspect;
            if (!animator.isHuman) return PopSpots.Guess(_camera, c.Body, eye);
            return PopSpots.Of(_camera, animator.GetBoneTransform, eye, Above(who, animator.GetBoneTransform(HumanBodyBones.Head), eye));
        }

        private readonly Dictionary<PlaySession, FaceMap> _maps = new Dictionary<PlaySession, FaceMap>();
        private float _clingAt;
        private const float ClingRate = 0.05f;

        /// <summary>O rosto de cada um na foto, pelo número da pessoa. Null: fora dela.</summary>
        internal FaceSpot[] Faces() {
            var who = Posing.ToArray();
            if (_reach <= 0f || who.Length == 0) return Array.Empty<FaceSpot>();
            foreach (var gone in _maps.Keys.Where(k => k.Avatar == null).ToArray()) _maps.Remove(gone);
            _camera.aspect = Aspect;
            var all = new FaceSpot[who.Max(c => c.number)];
            foreach (var c in who) {
                var s = c.copy.Session;
                if (!_maps.TryGetValue(s, out var map)) {
                    var animator = s.Rig.animator;
                    var head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
                    // As medidas são do avatar no tamanho original; ele pode ter crescido no teste.
                    var by = s.Body.EyeHeight / Mathf.Max(0.001f, s.Body.DefaultEyeHeight);
                    _maps[s] = map = new FaceMap(s.Avatar.transform, head, s.HeadRest, (head != null ? s.EyesFromHead : s.Avatar.ViewPosition) * by, s.Body.EyeHeight, s.Avatar, s.Avatar.customEyeLookSettings);
                }
                all[c.number - 1] = map.See(_camera);
            }
            return all;
        }

        /// <summary>Os adesivos acompanham o rosto. Durante uma foto que está sendo gravada eles esperam.</summary>
        private void Cling() {
            Thumb.Person = Math.Max(1, _model.Cast.FirstOrDefault(c => c.Present && c.copy.Session == Who)?.number ?? 1);
            if (_shoot > 0 || Time.unscaledTime < _clingAt || !Thumb.Clings) return;
            _clingAt = Time.unscaledTime + ClingRate;
            Thumb.Cling(Faces());
        }

        private readonly List<Vector3> _corners = new List<Vector3>();

        /// <summary>O selo que ela segura também precisa caber.</summary>
        private void Held(PlaySession who, ref Vector3 middle, ref float low, ref float top, ref float side, float eye) {
            var member = _model.Cast.FirstOrDefault(c => c.Present && c.copy.Session == who);
            if (member == null || Frame == PhotoFrame.Face) return;
            var prop = member.prop;
            _corners.Clear();
            member.Held(_corners);
            if (_corners.Count == 0) return;
            var across = Quaternion.Euler(0f, _front + Orbit, 0f) * Vector3.right;
            float left = -side, right = side;
            foreach (var p in _corners) {
                if ((prop == null || prop.Legs <= 0f) && p.y - eye * 0.04f < low) low = p.y - eye * 0.04f;
                top = Mathf.Max(top, p.y + eye * 0.05f);
                var x = Vector3.Dot(p - middle, across);
                left = Mathf.Min(left, x - eye * 0.05f);
                right = Mathf.Max(right, x + eye * 0.05f);
            }
            // Em busto a pessoa também precisa de lugar ao lado do selo.
            if (Frame != PhotoFrame.Body) { left = Mathf.Min(left, -eye * 0.24f); right = Mathf.Max(right, eye * 0.24f); }
            middle += across * ((left + right) * 0.5f);
            side = (right - left) * 0.5f;
        }

        /// <summary>Gira em volta arrastando a própria foto.</summary>
        internal void Pull(Vector2 by) {
            Orbit = Mathf.Repeat(Orbit + by.x * 200f + 180f, 360f) - 180f;
            Pitch = Mathf.Clamp(Pitch + by.y * 90f, -40f, 60f);
        }

        /// <summary>O raio que sai por um ponto da foto, de 0 a 1 com a origem em cima.</summary>
        internal Ray Through(Vector2 at) {
            _camera.aspect = Aspect;
            return _camera.ViewportPointToRay(new Vector3(at.x, 1f - at.y, 0f));
        }

        private void Aim() {
            var middle = Group ? _anchor : Who.Rig.animator.transform.TransformPoint(_anchor);
            // Medido da frente do estúdio: girar a cópia mostra outro lado dela na foto.
            var turn = Quaternion.Euler(0f, _front + Orbit + 180f, 0f) * Quaternion.Euler(Pitch, 0f, 0f);
            middle += turn * new Vector3(Slide, Lift, 0f);
            _camera.fieldOfView = Fov;
            var eye = _session.Body.EyeHeight;
            if (_shot != null && _shot.shoulder && Group && Shoulder()) {
                _focus = new Vector2(_deep * 2f + eye * 2.2f, eye * 1.4f);
                return;
            }
            var away = _reach * Distance / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) + _deep;
            var at = middle - turn * Vector3.forward * away;
            _focus = new Vector2(away + _deep + eye * 0.4f, eye * 1.4f);
            // De baixo, a câmera para rente ao chão em vez de atravessá-lo.
            var ground = (_model.Present ? _model.Copy.Avatar.transform.position.y : _session.Avatar.transform.position.y) + _session.Body.EyeHeight * 0.07f;
            if (at.y < ground) {
                at.y = ground;
                turn = Quaternion.LookRotation(middle - at);
            }
            _camera.transform.SetPositionAndRotation(at, turn * Quaternion.Euler(0f, 0f, Roll));
            // Sem isto um tubo de neon podia cair entre a câmera e o avatar.
            if (Studio.Look.said != "" && Studio.Look.face == StudioLook.Free && _wait < 0f) Studio.Look.face = Quaternion.LookRotation(Vector3.ProjectOnPlane(at - middle, Vector3.up)).eulerAngles.y;
        }

        /// <summary>Atrás da cópia mais perto da escolhida, com o ombro dela na beira da foto.</summary>
        private bool Shoulder() {
            var to = _model.Current;
            CastMember by = null;
            foreach (var c in _model.Cast)
                if (c != to && c.Present && !Hides(c) && (by == null || (c.Body.position - to.Body.position).sqrMagnitude < (by.Body.position - to.Body.position).sqrMagnitude)) by = c;
            if (by == null) return false;
            FaceRig.Where(to.copy.Session, out var face, out _, out var eye);
            FaceRig.Where(by.copy.Session, out var near, out _, out _);
            var way = face - near;
            way.y = 0f;
            if (way.sqrMagnitude < 0.0004f) return false;
            // Para o lado do meio do estúdio que dá para a frente dele: atrás ficam as telas.
            var ahead = Quaternion.Euler(0f, _front, 0f) * Vector3.forward;
            way = way.normalized;
            var side = Vector3.Cross(Vector3.up, way);
            if (Vector3.Dot(side, ahead) < 0f) side = -side;
            var from = near - way * (eye * 0.85f * Distance) + side * (eye * 0.62f) + Vector3.up * (eye * 0.12f + Lift);
            var aim = face - Vector3.up * (eye * 0.1f) - way * (eye * 0.12f) + side * Slide;
            // "Em volta" e "De cima" continuam valendo, a partir daqui.
            from = aim + Quaternion.Euler(0f, Orbit - _shot.orbit, 0f) * (from - aim);
            from.y += Mathf.Sin((Pitch - _shot.pitch) * Mathf.Deg2Rad) * (from - aim).magnitude;
            _camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(aim - from) * Quaternion.Euler(0f, 0f, Roll));
            return true;
        }

        // Quadro ---------------------------------------------------------------------------

        internal void Tick(float dt) {
            // No começo do quadro tudo do anterior já está no lugar: pose, olhos, cabelo e roupa.
            Shoot();
            if (!Studio.Inside) {
                _shoot = 0;
                Thumbs.Release();
                return;
            }
            AvatarTraits.Look(_session);
            Cling();
            if (Thumb.On) Thumbs.Tick();
            if (_shown != Subject) {
                if (_wait < 0f) _wait = 0.02f;
            } else if (_wait < 0f && Wanted && (!_model.Present || Group && Studio.Spinning)) _wait = Again;
            else if (_wait < 0f && Group && Mathf.Abs(Mathf.DeltaAngle(_seenFrom, Orbit)) > 4f) _wait = 0.05f;
            if (_wait >= 0f && (_wait -= dt) < 0f) Measure();
            if (_reach <= 0f) return;
            // A pose nova precisa ter chegado para o ângulo olhar para ela.
            if (_again > 0f && (_again -= dt) <= 0f) _asks = true;
            if (_asks && _wait < 0f) Find();
            Aim();
        }

        private void Shoot() {
            if (!Studio.Inside || _reach <= 0f) return;
            if (_shoot > 0) {
                if (_shoot == 1 && Thumb.On && Thumb.Pieces.Count > 0 && !Thumbs.Prepared && --_late > 0) return;
                if (--_shoot == 0) Write();
                return;
            }
            if (!Wanted || Time.unscaledTime < _next) return;
            // A prévia gasta no máximo uma parte do tempo: com quatro avatares ela desenha menos vezes, para andar continuar liso.
            // Com o botão do mouse apertado, ou a câmera indo para outro lugar, ela se apressa: é quando se olha para ela.
            var at = _camera.transform;
            var busy = Input.GetMouseButton(0) || (at.position - _shotAt).sqrMagnitude > 0.0001f || Quaternion.Angle(at.rotation, _shotTurn) > 0.2f;
            (_shotAt, _shotTurn) = (at.position, at.rotation);
            // Sem ninguém mexendo a foto quase não muda: descansa mais.
            if (busy || Studio.Spinning) _stirred = Time.unscaledTime;
            var calm = Time.unscaledTime - _stirred > 3f;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Draw(_model.Watched ? _preview : null);
            _cost = Mathf.Lerp(_cost, (float)watch.Elapsed.TotalSeconds, 0.3f);
            _next = Time.unscaledTime + Mathf.Clamp(_cost * (busy ? 4f : calm ? 24f : 11f), Rate, busy ? 0.125f : calm ? 0.8f : 0.4f);
        }

        /// <param name="to">Onde fica a foto acabada. Null: só a tela do estúdio é atualizada.</param>
        private void Draw(RenderTexture to) {
            var size = to != null ? to : _screen;
            var live = to == null || to == _preview;
            // O que a mira experimenta só aparece na tela: a foto salva usa o que foi aplicado.
            var finish = live ? Finish.Shown : Finish.Now;
            var minis = to == null ? Minis : null;
            var deep = Finish.Deep(finish) || minis != null && MinisDeep;
            var masked = finish.Masked || minis != null && MinisMask;
            var view = _walk.View.Camera;
            _camera.cullingMask = view.cullingMask & ~(1 << PhotoCamera.HiddenLayer);
            // Você já tem uma camada só sua: tirá-la da foto não custa nada.
            if (_model.Present && !ShowsYou) _camera.cullingMask &= ~_walk.SelfMask;
            _camera.clearFlags = view.clearFlags;
            _camera.backgroundColor = view.backgroundColor;
            _camera.allowHDR = view.allowHDR;
            _camera.nearClipPlane = 0.02f;
            _camera.farClipPlane = view.farClipPlane;
            _camera.renderingPath = view.renderingPath;
            _camera.depthTextureMode = deep ? view.depthTextureMode | DepthTextureMode.Depth : view.depthTextureMode;
            _tap.enabled = deep;
            var format = deep ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.DefaultHDR;
            var active = RenderTexture.active;
            _hidden.Collect(_model.Cast.Where(c => c.Present && Hides(c)).SelectMany(c => new[] { c.copy.Avatar.gameObject, c.prop?.Object }).Append(_walk.RoomMirrorOn ? _walk.MirrorRoot : null).ToArray());
            var raw = RenderTexture.GetTemporary(new RenderTextureDescriptor(size.width, size.height, format, 24) { msaaSamples = size.width * size.height > 3840 * 2160 ? 2 : 4 });
            var smooth = RenderTexture.GetTemporary(size.width, size.height, 0, format);
            Shader.SetGlobalFloat(ShaderMode, 2f);
            _hidden.Move();
            StudioArt.Straight(true);
            try {
                _camera.targetTexture = raw;
                _camera.aspect = Aspect;
                if (finish.line > 0) _edge.Begin(_camera, size.width, size.height, _model.Cast.Where(c => c.Present).SelectMany(c => new[] { c.copy.Avatar.gameObject, c.prop?.Object, c.item?.Thing }).Append(_session.Avatar.gameObject), new[] { _walk.StudioFront });
                if (deep) _glass.Begin(_camera, size.width, size.height, _model.Cast.Where(c => c.Present).Select(c => c.prop?.Object));
                // A foto gravada usa a sombra inteira do projeto.
                if (live) ShadowReach.Enter(Reach);
                var wants = Thumb.On ? ThumbSheet.Wants.ToList() : new List<int>();
                var covers = wants.Count > 0;
                var people = covers || masked ? _model.Cast.Where(c => c.Present).Select(c => new BodyOver.Person { body = c.copy.Avatar.gameObject, held = new[] { c.prop?.Object, c.item?.Thing } })
                    .Append(new BodyOver.Person { body = _session.Avatar.gameObject, held = Array.Empty<GameObject>() }).ToList() : null;
                if (covers) _over.Begin(_camera, size.width, size.height, wants, people, _walk.StudioFront, _walk.StudioAll);
                if (masked) _who.Begin(_camera, size.width, size.height, new[] { BodyOver.All }, people, _walk.StudioFront, _walk.StudioAll);
                _camera.Render();
                if (finish.line > 0) _edge.Measure(_camera, finish);
                if (covers) _over.Take(_camera, _edge, finish, Studio.Look.bars);
                if (masked) _who.Take(_camera, _edge, finish, Studio.Look.bars);
            } catch {
                _over.Clear(_camera);
                _who.Clear(_camera);
                _edge.End(_camera);
                _glass.End(_camera);
                throw;
            } finally {
                ShadowReach.Leave();
                _hidden.Restore();
                StudioArt.Straight(false);
                Shader.SetGlobalFloat(ShaderMode, 0f);
                _camera.targetTexture = null;
            }
            Graphics.Blit(raw, smooth);
            _finish.Glass = _glass.Seen;
            _finish.Mask = masked ? _who.Of(BodyOver.All) : null;
            if (minis != null) {
                // Metade e metade de novo, para a miniatura não serrilhar.
                var half = RenderTexture.GetTemporary(size.width / 2, size.height / 2, 0, format);
                var small = RenderTexture.GetTemporary(size.width / 4, size.height / 4, 0, format);
                Graphics.Blit(smooth, half);
                Graphics.Blit(half, small);
                minis(small, _finish);
                RenderTexture.ReleaseTemporary(half);
                RenderTexture.ReleaseTemporary(small);
            }
            if (finish.blur > 0) {
                var soft = RenderTexture.GetTemporary(size.width, size.height, 0, format);
                _finish.Blur(smooth, soft, finish, _focus);
                // Comparando, a metade da esquerda fica como veio da câmera.
                if (live && Finish.Compare) Graphics.CopyTexture(smooth, 0, 0, 0, 0, size.width / 2, size.height, soft, 0, 0, 0, 0);
                RenderTexture.ReleaseTemporary(smooth);
                smooth = soft;
            }
            _finish.Glass = null;
            _glass.End(_camera);
            // O mesmo brilho, vinheta e barras que se veem na tela.
            var split = live && Finish.Compare ? 0.5f : 0f;
            if (to != null) Develop(smooth, to, finish, split, true);
            if (to != null && Thumb.On && Thumb.Pieces.Count > 0) Thumbs.Lay(to, _over);
            if (live) Develop(smooth, _screen, finish, split, false);
            if (live && Thumb.On) Thumbs.Cover(_over);
            _finish.Mask = null;
            _edge.End(_camera);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(raw);
            RenderTexture.ReleaseTemporary(smooth);
        }

        internal Vector2 Focus => _focus;

        /// <param name="whole">Com o acabamento inteiro da lente. A tela do mapa só leva os cantos e as barras: o resto quem põe é a lente de quem joga.</param>
        private void Develop(RenderTexture from, RenderTexture to, PhotoFinish finish, float split, bool whole) {
            RenderTexture Between() => RenderTexture.GetTemporary(from.width, from.height, 0, RenderTextureFormat.DefaultHDR);
            var step = finish.Colors || split > 0f || finish.Stacked ? Between() : to;
            var lens = LabLens.ForPhoto;
            // A linha entra depois da lente, para a cor escolhida sair exata, e antes do filtro, que vale para a foto inteira.
            var plain = finish.line > 0 ? Between() : step;
            if (lens == null) Graphics.Blit(from, plain); else if (whole) lens.GradePhoto(from, plain); else lens.FramePhoto(from, plain);
            if (plain != step) {
                _edge.Lay(plain, step, finish, split, Studio.Look.bars);
                RenderTexture.ReleaseTemporary(plain);
            }
            if (step == to) return;
            _finish.Rest(step, to, finish, split, Studio.Look.bars);
            RenderTexture.ReleaseTemporary(step);
        }

        // Foto -----------------------------------------------------------------------------

        /// <summary>Grava no projeto daqui a dois quadros, com os olhos abertos se ele ia piscar.</summary>
        public void Save() {
            if (!Studio.Inside) { _walk.Tell("Entre no estúdio para tirar a foto"); return; }
            if (_reach <= 0f || _shoot > 0) return;
            if (!Inside(Folder)) { Fail("A pasta precisa ficar dentro de Assets"); return; }
            if (Thumb.Clings) Thumb.Cling(Faces());
            _shoot = 4;
            _late = 60;
            // A imagem das peças é refeita no tamanho da foto, para o texto sair nítido.
            if (Thumb.On && Thumb.Pieces.Count > 0) Thumbs.Prepare(Sizes[Size].x, Sizes[Size].y);
        }

        /// <summary>Só dentro de Assets o Unity enxerga a foto.</summary>
        public static bool Inside(string folder) => folder != null && (folder == "Assets" || folder.StartsWith("Assets/", StringComparison.Ordinal)) && !folder.Contains("..");

        private void Fail(string why) {
            Note = why;
            _walk.Tell("A foto não foi salva: " + why);
        }

        private void Write() {
            var size = Sizes[Size];
            var target = RenderTexture.GetTemporary(size.x, size.y, 0, RenderTextureFormat.ARGB32);
            Texture2D image = null;
            try {
                Draw(target);
                var active = RenderTexture.active;
                RenderTexture.active = target;
                image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0, false);
                RenderTexture.active = active;
                Directory.CreateDirectory(Folder);
                var name = $"{Clean(_session.Avatar.name)} {Clean(Group ? $"elenco de {_model.Count}" : _model.Present ? _model.MoveName : "ao vivo")} {DateTime.Now:yyyy-MM-dd HH-mm-ss}";
                var path = AssetDatabase.GenerateUniqueAssetPath($"{Folder}/{name}.png");
                File.WriteAllBytes(path, image.EncodeToPNG());
                Last = path;
                Note = $"Salva: {Path.GetFileName(path)} ({size.x} × {size.y})";
                _session.Menu.Play(MenuSound.Shutter);
                _walk.Tell("Foto salva em " + Folder);
                _session.Log("Foto", path);
                // Importar no meio do quadro estraga as imagens que ele ainda usa: fica para depois dele.
                EditorApplication.delayCall += () => {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                    EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));
                    Saved?.Invoke(path);
                };
            } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) {
                Fail(e.Message);
            } finally {
                RenderTexture.ReleaseTemporary(target);
                Thumbs.Release();
                if (image != null) Object.Destroy(image);
            }
        }

        private static string Clean(string s) => string.Join("_", s.Split(Path.GetInvalidFileNameChars())).Trim().TrimEnd('.');

        public void Dispose() {
            Thumb.Store();
            Minis = null;
            _finish.Dispose();
            _edge.Dispose();
            _over.Dispose();
            _who.Dispose();
            _glass.Dispose();
            if (Thumb.Ask == Faces) Thumb.Ask = null;
            Thumbs.Dispose();
            ThumbPictures.Forget();
            ThumbView.Forget();
            _screen.Release();
            Object.Destroy(_screen);
            _preview.Release();
            Object.Destroy(_preview);
        }
    }
}
