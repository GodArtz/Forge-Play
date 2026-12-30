using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;
using Bone = UnityEngine.HumanBodyBones;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O estúdio do Modo foto: uma cena à parte, só na memória, com uma cópia do avatar.
    /// A cena aberta não recebe nada, e ao fechar tudo some. Só desenha quando alguém pede.
    /// </summary>
    internal sealed partial class StillStage : IDisposable {
        private const float Aspect = 4f / 3f;
        private static readonly int ShaderMode = Shader.PropertyToID("_VRChatCameraMode");

        private readonly Scene _scene;
        private readonly VRCAvatarDescriptor _avatar;
        private readonly Transform _holder;
        /// <summary>A primeira é a principal. As outras nascem quando um clone, uma dupla ou um trio pede.</summary>
        private readonly List<StillSitter> _sitters = new List<StillSitter>();
        /// <summary>De que avatar da cena é cada uma. Vazio: o da principal.</summary>
        private readonly List<string> _from = new List<string>();
        private readonly SealPainter _painter;
        private readonly StudioSet _set;
        private readonly Camera _camera;
        private readonly Material _sky, _lens;
        private readonly FinishLens _finish = new FinishLens();
        private readonly EdgeLine _edge = new EdgeLine();
        /// <summary>Onde o corpo passa por cima das peças: na foto da tela e na que está sendo gravada.</summary>
        private readonly BodyOver _over = new BodyOver(), _overFile = new BodyOver();
        private BodyOver _covers;
        /// <summary>Quem posa, para os filtros que valem só no fundo ou só no personagem.</summary>
        private readonly BodyOver _who = new BodyOver();
        private readonly DepthTap _tap;
        private readonly GlassMark _glass = new GlassMark();
        private readonly Light _sun;
        private readonly Light[] _lamps = new Light[3];
        private readonly float _eye;
        private ThumbSheet _sheet;
        private RenderTexture _bare;
        private Vector2 _focus;
        private string _dressed;
        private bool _skied;

        private StillSitter Main => _sitters[0];
        public List<StillSitter.Piece> pieces => Main.pieces;
        public List<FaceStep> cards => Main.cards;
        public ClothJoin.Report Joined => Main.Joined;
        /// <summary>Altura dos olhos em pé.</summary>
        public float Eye => _eye;
        public bool Human => Main.Human;
        public bool Alive => _sitters.Count > 0 && Main.Alive && _scene.isLoaded;
        public float Natural(SkinnedMeshRenderer mesh, int index) => Main.Natural(mesh, index);
        /// <summary>Quantas aparecem na foto de agora.</summary>
        public int People { get; private set; } = 1;
        internal IReadOnlyList<StillSitter> Sitters => _sitters;
        internal Camera Camera => _camera;
        internal Transform BoneOf(Bone b) => Main.BoneOf(b);
        /// <summary>As peças por cima da foto, para o mouse da janela.</summary>
        internal ThumbSheet Sheet => _sheet ??= new ThumbSheet(_holder);

        public StillStage(VRCAvatarDescriptor avatar) {
            _avatar = avatar;
            _scene = EditorSceneManager.NewPreviewScene();
            _scene.name = "Forge Modo foto";
            try {
                var holder = new GameObject("Forge Modo foto") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(holder, _scene);
                _holder = holder.transform;
                _sitters.Add(new StillSitter(avatar, _holder));
                _from.Add("");
                _eye = Main.Eye;
                _painter = new SealPainter(_holder) { Used = t => _sitters.Any(c => c.Seal != null && c.Seal.Image == t) };

                _set = Scenery(_setRoots);
                _sky = new Material(Shader.Find("Hidden/GodArtz/Forge/StudioSky")) { hideFlags = HideFlags.HideAndDontSave };
                _lens = new Material(Shader.Find("Hidden/GodArtz/Forge/Lens")) { hideFlags = HideFlags.HideAndDontSave };
                _sun = Lamp(_holder, "Sol", LightType.Directional);
                for (var i = 0; i < 3; i++) {
                    _lamps[i] = Lamp(_holder, Lab.LightNames[i], LightType.Spot);
                    _lamps[i].spotAngle = 70f;
                    _lamps[i].innerSpotAngle = 40f;
                }
                var eye = new GameObject("Câmera");
                eye.transform.SetParent(_holder, false);
                _camera = eye.AddComponent<Camera>();
                _camera.enabled = false;
                _camera.scene = _scene;
                _camera.cameraType = CameraType.Game;
                _camera.clearFlags = CameraClearFlags.Skybox;
                _camera.allowHDR = true;
                _camera.nearClipPlane = 0.02f;
                _camera.farClipPlane = 400f;
                _camera.renderingPath = RenderingPath.Forward;
                _tap = eye.AddComponent<DepthTap>();
                _tap.paint = _finish.Paint;
                _tap.enabled = false;
                foreach (var t in holder.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
            } catch {
                Dispose();
                throw;
            }
        }

        private static Light Lamp(Transform parent, string name, LightType type) {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.type = type;
            l.shadowBias = 0.03f;
            l.shadowNormalBias = 0.3f;
            return l;
        }

        // Quem posa --------------------------------------------------------------------------

        private readonly Dictionary<string, PoseTwist> _twists = new Dictionary<string, PoseTwist>();

        private PoseTwist Read(string twist) {
            if (string.IsNullOrEmpty(twist)) return null;
            if (_twists.TryGetValue(twist, out var known)) return known;
            if (_twists.Count > 40) _twists.Clear();
            try { known = JsonUtility.FromJson<PoseTwist>(twist); } catch (ArgumentException) { }
            return _twists[twist] = known;
        }

        /// <summary>Uma cópia de verdade para este lugar, do avatar que ele pede.</summary>
        private void Need(int i, string path) {
            if (i > 0 && i < _sitters.Count && _from[i] == path) return;
            var from = path == "" ? null : ForgePlayLauncher.Avatars().FirstOrDefault(a => SourceCheck.PathOf(a.transform) == path);
            // O avatar da cena pode ter sido apagado: aí ficam as que já há.
            if (from == null) from = _avatar;
            if (i == 0 || from == null) return;
            StillSitter made;
            try {
                made = new StillSitter(from, _holder);
            } catch (Exception e) when (from != _avatar && _avatar != null) {
                Debug.LogException(e);
                made = new StillSitter(_avatar, _holder);
            }
            if (i < _sitters.Count) {
                _sitters[i].Dispose();
                (_sitters[i], _from[i]) = (made, path);
            } else {
                _sitters.Add(made);
                _from.Add(path);
            }
        }

        /// <summary>Todos na pose e no lugar deles, sem desenhar.</summary>
        internal void Pose(StillShot s) {
            Seat(s);
            Look(s);
        }

        /// <summary>A dupla ou o trio vira gente solta, exatamente onde está.</summary>
        internal void Loose(StillShot s) {
            if (s.Team == null) return;
            Pose(s);
            s.Loose((seat, i) => seat.At(_sitters[Mathf.Min(i, _sitters.Count - 1)].Sculptor));
        }

        /// <summary>Põe cada uma na pose e no lugar, com o que segura.</summary>
        private void Seat(StillShot s) {
            var team = Human ? s.Team : null;
            var count = team?.Count ?? 1 + s.clones.Count;
            for (var i = 1; i < count; i++) Need(i, team != null ? "" : s.One(i).avatar);
            People = Mathf.Min(count, _sitters.Count);
            for (var i = 0; i < _sitters.Count; i++) {
                var c = _sitters[i];
                var here = i < People;
                if (c.Body.gameObject.activeSelf != here) c.Body.gameObject.SetActive(here);
                if (!here) { c.Bear(null, null, null); c.Drop(); continue; }
                var one = s.One(i);
                var twist = team == null ? Read(one.twist) : null;
                var asked = i == 0 || team == null ? new Vector2Int(one.left, one.right) : new Vector2Int(-1, -1);
                if (team == null) c.Strike(one.Recipe, one.at, one.flip, twist, one.seal, asked, one.place * _eye, one.turn, s, i);
                else {
                    var seat = team.seats[i];
                    var at = seat.At(c.Sculptor) * _eye;
                    c.Strike(seat.pose, s.at, seat.flip, null, s.SealOf(i), asked, new Vector3(at.x, 0f, at.y), seat.turn, s, i);
                }
                c.Wear(one);
                c.Carry(one.item, twist);
            }
            // O que é de várias tem uma peça só, com a primeira delas.
            StillSitter owner = null;
            for (var i = 0; i < People; i++) {
                var c = _sitters[i];
                if (c.Track == null) { c.Bear(null, null, null); continue; }
                if (!c.Shares) { c.Bear(s.SealOf(i), new List<SealProp.Holder>(), _painter); continue; }
                if (owner != null) { c.Bear(null, null, null); continue; }
                owner = c;
                c.Bear(s.SealOf(i), _sitters.Take(People).Where(k => k != c && k.Track != null && k.Shares).Select(k => k.Hold).ToList(), _painter);
            }
            for (var i = 0; i < People; i++) _sitters[i].Layer(s.One(i).hidden, s.One(i).held);
            _painter.Now();
            var dry = 0;
            if (s.look.rain > 0f) foreach (var c in _sitters.Take(People)) if (dry < 2 && c.Item != null && c.Item.Kind == PoseItem.Umbrella) StudioExtras.Shelter(dry++, c.Item.Shade);
            while (dry < 2) StudioExtras.Shelter(dry++, Vector4.zero);
        }

        /// <summary>Para onde cada uma olha: a câmera, a companhia ou para onde a pose manda.</summary>
        private void Look(StillShot s) {
            var team = People > 1 ? s.Team : null;
            var faces = _sitters.Take(People).Select(c => { c.Where(out var at, out _); return at; }).ToArray();
            for (var i = 0; i < People; i++) {
                var c = _sitters[i];
                var one = s.One(i);
                var look = Vector2.zero;
                if (People > 1 && (team != null ? team.faces : one.mate)) look = c.Look(faces[Nearest(i)], team != null ? 0.45f : one.head, one.eyes);
                else if ((team == null || !team.still) && one.looks) look = c.Look(_camera.transform.position, one.head, one.eyes);
                c.Express(one, look);
                c.Glance(look, one.card != "");
                c.Shift(one);
            }
        }

        internal int Nearest(int who) => Enumerable.Range(0, People).Where(k => k != who).OrderBy(k => (_sitters[k].Body.position - _sitters[who].Body.position).sqrMagnitude).First();

        // Lugar de cada um --------------------------------------------------------------------

        /// <summary>O meio de alguém visto da câmera, e quanto ele ocupa para cada lado e para o fundo. Metros.</summary>
        private Vector3 Seen(StillShot s, int who, out float side) {
            _sitters[who].Extent(PhotoFrame.Body, s.orbit, out var middle, out _, out _, out side);
            side = Mathf.Max(side, _eye * 0.18f);
            return Quaternion.Euler(0f, -s.orbit, 0f) * middle;
        }

        /// <summary>Um lugar livre ao lado de quem já está na foto, para mais um igual a este. Em alturas dos olhos.</summary>
        public Vector3 Free(StillShot s, int who) {
            Pose(s);
            float left = float.MaxValue, right = float.MinValue, sum = 0f;
            for (var i = 0; i < People; i++) {
                var p = Seen(s, i, out var w);
                (left, right, sum) = (Mathf.Min(left, p.x - w), Mathf.Max(right, p.x + w), sum + p.x / People);
            }
            var mine = Seen(s, who, out var wide);
            var at = Quaternion.Euler(0f, -s.orbit, 0f) * _sitters[who].Body.position;
            // Do lado que deixa o grupo mais junto. No empate, à direita da foto.
            float a = left - wide - _eye * 0.03f, b = right + wide + _eye * 0.03f;
            var x = Mathf.Abs(a - sum) <= Mathf.Abs(b - sum) + _eye * 0.01f ? a : b;
            at.x += x - mine.x;
            var place = Quaternion.Euler(0f, s.orbit, 0f) * at / _eye;
            place.y = 0f;
            return place;
        }

        public static readonly (string name, string note)[] Forms = {
            ("Lado a lado", "Uma fila de frente para a câmera, com a principal no meio"), ("Em V", "Os outros um passo atrás, dos dois lados"), ("Fila", "Um atrás do outro, saindo para o lado"), ("Roda", "Um círculo, cada um virado para o meio")
        };

        /// <summary>Arruma todos no chão, com o espaço que cada corpo pede. Já soltos: sem dupla nem trio.</summary>
        public void Form(StillShot s, int form) {
            if (People < 2 || s.team != "") return;
            // Virados para a câmera, é essa a largura que vale.
            for (var i = 0; i < People; i++) (s.One(i).place, s.One(i).turn) = (Vector3.zero, form == 3 ? 0f : s.orbit);
            Pose(s);
            var gap = _eye * 0.04f;
            var wide = new float[People];
            var off = new Vector3[People];
            for (var i = 0; i < People; i++) off[i] = Seen(s, i, out wide[i]);
            var at = new Vector3[People];
            if (form == 3) {
                var round = Mathf.Max(wide.Sum(w => w * 2f + gap) / (Mathf.PI * 2f), wide.Max() + gap);
                for (var i = 0; i < People; i++) {
                    // A principal fica no fundo, de frente para a câmera.
                    var angle = 180f + i * 360f / People;
                    at[i] = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * round;
                    s.One(i).turn = Mathf.Repeat(s.orbit + angle + 360f, 360f) - 180f;
                }
            } else {
                float left = -wide[0], right = wide[0];
                for (var i = 1; i < People; i++) {
                    var back = form == 0 ? 0f : form == 1 ? (i + 1) / 2 * _eye * 0.32f : i * Mathf.Max(_eye * 0.45f, wide.Max() * 1.2f);
                    float x;
                    if (form == 2) x = i * (wide[0] + _eye * 0.06f);
                    else if (i % 2 == 1) { x = left - gap - wide[i]; left = x - wide[i]; }
                    else { x = right + gap + wide[i]; right = x + wide[i]; }
                    at[i] = new Vector3(x - off[i].x, 0f, -back);
                }
                at[0].x -= off[0].x;
            }
            for (var i = 0; i < People; i++) {
                var place = Quaternion.Euler(0f, s.orbit, 0f) * at[i] / _eye;
                place.y = 0f;
                s.One(i).place = place;
            }
            Pose(s);
        }

        /// <summary>Se alguém ficou cortado, a câmera volta a enquadrar todos.</summary>
        /// <param name="always">Mesmo sem ninguém cortado.</param>
        public void Fit(StillShot s, bool always = false) {
            Pose(s);
            Aim(s);
            bool Cut(StillSitter c) {
                c.Where(out var face, out _);
                var v = _camera.WorldToViewportPoint(face);
                if (v.z < 0f || v.x < 0.03f || v.x > 0.97f || v.y < 0.03f || v.y > 0.97f) return true;
                if (s.frame != PhotoFrame.Body) return false;
                v = _camera.WorldToViewportPoint(c.Body.position);
                return v.x < 0.03f || v.x > 0.97f || v.y < -0.02f;
            }
            if (!always && !_sitters.Take(People).Any(Cut)) return;
            (s.angle, s.slide, s.lift, s.distance) = ("", 0f, 0f, Mathf.Max(1f, s.distance));
        }

        /// <summary>O corpo de cada um gira até ficar de frente para quem está mais perto.</summary>
        public void FaceEach(StillShot s, IEnumerable<int> who) {
            Pose(s);
            foreach (var i in who.ToList()) {
                if (People < 2 || i >= People) return;
                var to = _sitters[Nearest(i)].Body.position - _sitters[i].Body.position;
                if (new Vector2(to.x, to.z).magnitude < _eye * 0.02f) continue;
                s.One(i).turn = Mathf.DeltaAngle(0f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            }
        }

        /// <summary>A pele dos outros perto deste, para o gesto que vai começar não entrar neles.</summary>
        internal void Company(int who, bool on) {
            var c = _sitters[who];
            if (!c.Human) return;
            c.Joints.Leave();
            if (!on || People < 2) return;
            Around(c, c.Body.worldToLocalMatrix);
        }

        private void Around(StillSitter c, Matrix4x4 back) {
            c.Joints.Leave();
            foreach (var o in _sitters.Take(People)) if (o != c && o.Human) c.Joints.Meet(o.Joints, back * o.Body.localToWorldMatrix);
        }

        /// <summary>Quanto um corpo entra nos outros, em metros, com ele neste lugar e neste giro. Quem chama prepara a companhia.</summary>
        private static float Deep(BodySkin skin, Matrix4x4 there, Matrix4x4 back, Vector3 by, out Vector3 way) {
            var deep = skin.Against(true, back.MultiplyVector(by), out way) * there.lossyScale.y;
            way = there.MultiplyVector(way) / there.lossyScale.y;
            way.y = 0f;
            return deep;
        }

        /// <summary>Quanto este já entra nos outros. É o que um gesto pode manter.</summary>
        public float Touch(int who) {
            var c = _sitters[who];
            if (!c.Human || People < 2) return 0f;
            var there = c.Body.localToWorldMatrix;
            Around(c, there.inverse);
            var deep = Mathf.Max(0f, Deep(c.Joints.Now(), there, there.inverse, Vector3.zero, out _));
            c.Joints.Leave();
            return deep;
        }

        /// <summary>Leva um corpo pelo chão até "goal" sem ele entrar nos outros: esbarra e desliza em volta deles. Metros.</summary>
        /// <param name="allow">Quanto ele já entrava no começo.</param>
        public Vector3 Walk(int who, Vector3 from, Vector3 goal, float turn, float allow) {
            var c = _sitters[who];
            if (!c.Human || People < 2) return goal;
            var there = Matrix4x4.TRS(from, Quaternion.Euler(0f, turn, 0f), c.Body.lossyScale);
            var back = there.inverse;
            Around(c, back);
            var skin = c.Joints.Now();
            try {
                var at = from;
                var step = Mathf.Max(_eye * 0.05f, Vector3.Distance(from, goal) / 24f);
                for (var i = 0; i < 40; i++) {
                    var next = Vector3.MoveTowards(at, goal, step);
                    var free = false;
                    for (var k = 0; k < 5; k++) {
                        var deep = Deep(skin, there, back, next - from, out var way) - allow;
                        if (free = deep <= _eye * 0.002f) break;
                        var flat = way.magnitude;
                        // Por cima ou por baixo não se sai: vale o rumo contrário ao outro.
                        if (flat < 0.3f) (way, flat) = (Away(c, next), 1f);
                        next += way / flat * (deep / Mathf.Max(flat, 0.5f) + _eye * 0.002f);
                    }
                    if (!free) return at;
                    var moved = Vector3.Distance(at, next);
                    var nearer = Vector3.Distance(at, goal) - Vector3.Distance(next, goal);
                    if (moved < _eye * 0.001f || i > 0 && nearer < _eye * 0.0005f) return nearer > 0f ? next : at;
                    at = next;
                }
                return at;
            } finally {
                c.Joints.Leave();
            }
        }

        private Vector3 Away(StillSitter c, Vector3 at) {
            var near = _sitters.Take(People).Where(o => o != c).OrderBy(o => (o.Body.position - at).sqrMagnitude).First();
            var way = at - near.Body.position;
            way.y = 0f;
            return way.magnitude < _eye * 0.02f ? Quaternion.Euler(0f, _camera.transform.eulerAngles.y, 0f) * Vector3.right : way.normalized;
        }

        /// <summary>Tira este de dentro dos outros, pelo caminho mais curto no chão.</summary>
        /// <returns>Verdadeiro se ele precisou sair do lugar.</returns>
        public bool Apart(StillShot s, int who) {
            Pose(s);
            var c = _sitters[who];
            if (!c.Human || People < 2 || Touch(who) <= _eye * 0.01f) return false;
            var from = c.Body.position;
            var there = c.Body.localToWorldMatrix;
            var back = there.inverse;
            Around(c, back);
            var skin = c.Joints.Now();
            var way = Away(c, from);
            var at = from;
            for (var i = 0; i < 80; i++) {
                var deep = Deep(skin, there, back, at - from, out _);
                if (deep <= 0f) break;
                at += way * Mathf.Max(deep * 0.6f, _eye * 0.01f);
            }
            // Um dedo de folga, para os braços não ficarem encostados.
            at += way * _eye * 0.05f;
            c.Joints.Leave();
            var one = s.One(who);
            one.place = new Vector3(at.x / _eye, one.place.y, at.z / _eye);
            Pose(s);
            return true;
        }

        // Variação -------------------------------------------------------------------------

        private readonly Dictionary<PoseRecipe, PoseCheck> _checks = new Dictionary<PoseRecipe, PoseCheck>();
        private float _loose = -1f;
        /// <summary>De que corpo são as medidas acima.</summary>
        private PoseSculptor _sized;

        /// <summary>Outra versão da mesma pose, que cabe no corpo deste avatar. Vazio quando a pose não varia.</summary>
        public string Vary(StillShot s, int who, float amount) {
            var one = s.One(who);
            var r = one.Recipe;
            // A pose de um grupo é medida para quem está ao lado: variar sozinha a separaria dele.
            if (who >= _sitters.Count || !_sitters[who].Human || r == null || s.team != "" || one.Teamed) return "";
            var from = Read(one.twist);
            // A mão entraria na mesa e o corpo sairia do assento.
            var kept = VaryPart.Look | (r.item == PoseItem.Chair ? VaryPart.Body | VaryPart.Arms | VaryPart.Legs : 0);
            var body = _sitters[who].Sculptor;
            if (_sized != body) {
                (_sized, _loose) = (body, -1f);
                _checks.Clear();
            }
            if (_loose < 0f) _loose = Mathf.Max(body.Check(PoseBook.All.First(p => p.name == "Confiante"), null).torso);
            if (r.seal) body.Use(one.seal);
            try {
                if (r.seal || !_checks.TryGetValue(r, out var was)) { was = body.Check(r, null); if (!r.seal) _checks[r] = was; }
                bool Fits(PoseTwist t) => body.Check(r, t).Natural(was, body, _loose);
                PoseTwist t = null;
                for (var i = 1; i <= 40; i++) {
                    t = PoseTwist.Next(from, kept, amount, r.moves, false);
                    if (i < 8 && t.Far(from) < amount * 0.22f) continue;
                    if (Fits(t)) return JsonUtility.ToJson(t);
                }
                // Enfraquece até caber.
                for (var i = 0; i < 10 && !Fits(t); i++) t = t.At(kept, a => i == 9 ? 0f : a * 0.72f);
                return JsonUtility.ToJson(t);
            } finally {
                body.Twist = null;
                if (r.seal) body.Use(null);
            }
        }

        // Enquadrar ------------------------------------------------------------------------

        /// <summary>O meio do que é fotografado, metade da altura do quadro e metade da fundura.</summary>
        private void Frame(StillShot s, out Vector3 middle, out float reach, out float deep) {
            var around = Quaternion.Euler(0f, s.orbit, 0f);
            deep = 0f;
            if (People > 1 && _only < 0) {
                Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
                foreach (var c in _sitters.Take(People)) {
                    c.Extent(s.frame, s.orbit, out var its, out var low, out var top, out var side);
                    side = Mathf.Max(side, _eye * 0.24f);
                    var p = Quaternion.Inverse(around) * its;
                    min = Vector3.Min(min, new Vector3(p.x - side, low, p.z));
                    max = Vector3.Max(max, new Vector3(p.x + side, top, p.z));
                }
                middle = around * ((min + max) * 0.5f);
                // A que está mais perto da câmera aparece maior: o quadro cabe nela.
                deep = (max.z - min.z) * 0.5f;
                reach = Mathf.Max((max.y - min.y) * 0.5f, (max.x - min.x) * 0.5f / Aspect) * 1.1f;
                // Quadro largo sobra na altura: a sobra vai para o corpo, e não para cima das cabeças.
                middle.y = Mathf.Min(middle.y, Mathf.Max(max.y - reach / 1.1f, reach * 0.85f));
            } else {
                _sitters[Mathf.Clamp(_only, 0, People - 1)].Extent(s.frame, s.orbit, out middle, out var low, out var top, out var side);
                // Num quadro pequeno a expressão precisa ser lida: só o rosto, sem as orelhas nem o cabelo alto.
                if (_small && _only >= 0 && s.frame == PhotoFrame.Face) { low += _eye * 0.045f; top = Mathf.Min(top, low + _eye * 0.2f); middle.y = (low + top) * 0.5f; }
                reach = Mathf.Max((top - low) * 0.5f, side / Aspect) * 1.1f;
            }
        }

        private void Aim(StillShot s) {
            Frame(s, out var middle, out var reach, out var deep);
            _camera.fieldOfView = s.fov;
            var angle = s.angle == "" ? null : CameraShot.Named(s.angle);
            if (angle != null && angle.shoulder && People > 1 && Shoulder(s, angle)) {
                _focus = new Vector2(deep * 2f + _eye * 2.2f, _eye * 1.4f);
                return;
            }
            var turn = Quaternion.Euler(0f, s.orbit + 180f, 0f) * Quaternion.Euler(s.pitch, 0f, 0f);
            middle += turn * new Vector3(s.slide, s.lift, 0f);
            var away = reach * s.distance / Mathf.Tan(s.fov * 0.5f * Mathf.Deg2Rad) + deep;
            var from = middle - turn * Vector3.forward * away;
            // De baixo, a câmera para rente ao chão em vez de atravessá-lo.
            if (from.y < _eye * 0.07f) {
                from.y = _eye * 0.07f;
                turn = Quaternion.LookRotation(middle - from);
            }
            _camera.transform.SetPositionAndRotation(from, turn * Quaternion.Euler(0f, 0f, s.roll));
            _focus = new Vector2(away + deep + _eye * 0.4f, _eye * 1.4f);
        }

        /// <summary>Onde cada pessoa aparece nesta foto, para as peças 2D encostarem nela.</summary>
        internal PopSpots[] Spots(StillShot s) {
            if (!Alive) return new PopSpots[0];
            Seat(s);
            Aim(s);
            Look(s);
            Aim(s);
            _camera.aspect = Aspect;
            return _sitters.Take(People).Where(c => !c.Hidden).Select(c => c.Human ? PopSpots.Of(_camera, c.BoneOf, _eye, c.Above) : PopSpots.Guess(_camera, c.Body, _eye)).Where(p => p != null).ToArray();
        }

        /// <summary>O rosto de cada um nesta foto, na ordem das pessoas. Null: escondida ou atrás da câmera.</summary>
        internal FaceSpot[] Faces(StillShot s) {
            if (!Alive) return new FaceSpot[0];
            Seat(s);
            if (!Still) Aim(s);
            Look(s);
            if (!Still) Aim(s);
            return Seen();
        }

        private FaceSpot[] _faces;
        private FaceSpot[] Seen() {
            _camera.aspect = Aspect;
            return _sitters.Take(People).Select(c => c.Hidden ? null : c.Map.See(_camera)).ToArray();
        }

        /// <summary>A câmera não se mexe enquanto um osso é arrastado.</summary>
        public bool Still { get; set; }

        /// <summary>O corpo mudou de tamanho no quadro: os ajustes da câmera mudam para ela continuar exatamente onde está.</summary>
        public void Keep(StillShot s) {
            if (!Human || s.angle != "" && CameraShot.Named(s.angle) is { shoulder: true } && People > 1) return;
            var from = _camera.transform.position;
            var turned = _camera.transform.rotation;
            Seat(s);
            Look(s);
            Frame(s, out var middle, out var reach, out var deep);
            var turn = Quaternion.Euler(0f, s.orbit + 180f, 0f) * Quaternion.Euler(s.pitch, 0f, 0f);
            // Rente ao chão a câmera já não obedece a esta conta.
            if (Quaternion.Angle(turn * Quaternion.Euler(0f, 0f, s.roll), turned) > 0.1f) return;
            var v = Quaternion.Inverse(turn) * (from - middle);
            s.slide = v.x;
            s.lift = v.y;
            s.distance = Mathf.Clamp((-v.z - deep) * Mathf.Tan(s.fov * 0.5f * Mathf.Deg2Rad) / reach, 0.05f, 6f);
        }

        /// <summary>
        /// Anda com a câmera e olha em volta, como na aba Scene. Os ajustes da foto passam a dar exatamente neste lugar.
        /// O avatar continua sempre na frente dela: onde ele sairia de vista, a câmera para.
        /// </summary>
        /// <param name="step">Quanto andar, em metros: para o lado, para cima e para a frente dela.</param>
        /// <param name="look">Quanto virar, em graus: para o lado e para baixo.</param>
        /// <returns>Falso se ela não pode ir para lá.</returns>
        public bool Fly(StillShot s, Vector3 step, Vector2 look) {
            var from = _camera.transform.position;
            var ahead = _camera.transform.forward;
            var yaw = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg + look.x;
            var pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(ahead.y, -1f, 1f)) * Mathf.Rad2Deg + look.y, -80f, 85f);
            var turn = Quaternion.Euler(pitch, yaw, 0f);
            from += turn * step;
            from.y = Mathf.Max(from.y, _eye * 0.07f);
            var was = (s.angle, s.orbit, s.pitch);
            if (s.angle != "" && CameraShot.Named(s.angle) is { shoulder: true }) s.angle = "";
            (s.orbit, s.pitch) = (Mathf.Repeat(yaw, 360f) - 180f, pitch);
            Frame(s, out var middle, out var reach, out var deep);
            var v = Quaternion.Inverse(turn) * (from - middle);
            var far = (-v.z - deep) * Mathf.Tan(s.fov * 0.5f * Mathf.Deg2Rad) / reach;
            if (far < 0.05f || far > 6f) {
                (s.angle, s.orbit, s.pitch) = was;
                return false;
            }
            (s.slide, s.lift, s.distance) = (v.x, v.y, far);
            _camera.transform.SetPositionAndRotation(from, turn * Quaternion.Euler(0f, 0f, s.roll));
            _focus = new Vector2(-v.z + deep + _eye * 0.4f, _eye * 1.4f);
            return true;
        }

        /// <summary>O rosto volta para a câmera quando quase olhava para ela, e ninguém fica cortado na foto de corpo inteiro.</summary>
        /// <returns>O que mudou.</returns>
        public List<string> Face(StillShot s) {
            var said = new List<string>();
            // Na mesma ordem em que a foto é montada: olhar para a câmera muda a altura das orelhas.
            void Take() {
                Seat(s);
                Aim(s);
                Look(s);
                Aim(s);
            }
            Take();
            if (People == 1 && Human && !s.bends.Any(b => b.bone == (int)Bone.Head || b.bone == (int)Bone.Neck)) {
                Main.Where(out var at, out var turn);
                var off = Vector3.Angle(turn * Vector3.forward, _camera.transform.position - at);
                if (off > 25f && off < 75f && (!s.looks || s.head < 0.75f)) {
                    (s.looks, s.head) = (true, Mathf.Max(s.head, 0.75f));
                    if (s.eyes < 0.5f) s.eyes = 1f;
                    said.Add("o rosto não estava virado para a câmera");
                    Take();
                }
            }
            if (s.frame != PhotoFrame.Body || s.angle != "" && CameraShot.Named(s.angle) is { } a && a.frame != PhotoFrame.Body) return said;
            // As orelhas e o cabelo também: endireitar o corpo leva a cabeça para cima.
            // Quem afasta deixa uma folga: a cabeça segue a câmera, e rente à borda o próximo clique acharia o mesmo corte.
            var edge = 0f;
            bool Top(StillSitter c) {
                if (!c.Human) return false;
                c.Where(out _, out var turn);
                var v = _camera.WorldToViewportPoint(c.BoneOf(Bone.Head).position + turn * Vector3.up * (c.Sculptor.Ears * c.Body.lossyScale.y));
                return v.z > 0f && v.y > 1f - edge;
            }
            bool Cut() => _sitters.Take(People).Any(c => Top(c) || new[] { Bone.Head, Bone.LeftHand, Bone.RightHand, Bone.LeftFoot, Bone.RightFoot }.Any(b => {
                if (c.BoneOf(b) is not { } t || t == null) return false;
                var v = _camera.WorldToViewportPoint(t.position);
                return v.z < 0f || v.x < 0.03f + edge || v.x > 0.97f - edge || v.y < 0.03f + edge || v.y > 0.97f - edge;
            }));
            var far = s.distance;
            if (!Cut()) return said;
            edge = 0.02f;
            for (var i = 0; i < 24 && Cut(); i++) {
                s.distance = Mathf.Min(6f, s.distance * 1.05f);
                Take();
            }
            edge = 0f;
            if (Cut()) s.distance = far; else if (s.distance > far) said.Add("uma parte do corpo saía da foto");
            return said;
        }

        /// <summary>Atrás da mais perto da principal, com o ombro dela na beira da foto.</summary>
        private bool Shoulder(StillShot s, CameraShot shot) {
            var by = _sitters.Skip(1).Take(People - 1).OrderBy(c => (c.Body.position - Main.Body.position).sqrMagnitude).First();
            Main.Where(out var face, out _);
            by.Where(out var near, out _);
            var way = face - near;
            way.y = 0f;
            if (way.sqrMagnitude < 0.0004f) return false;
            way = way.normalized;
            // Para o lado do meio do estúdio que dá para a frente dele.
            var side = Vector3.Cross(Vector3.up, way);
            if (side.z < 0f) side = -side;
            var from = near - way * (_eye * 0.85f * s.distance) + side * (_eye * 0.62f) + Vector3.up * (_eye * 0.12f + s.lift);
            var aim = face - Vector3.up * (_eye * 0.1f) - way * (_eye * 0.12f) + side * s.slide;
            from = aim + Quaternion.Euler(0f, s.orbit - shot.orbit, 0f) * (from - aim);
            from.y += Mathf.Sin((s.pitch - shot.pitch) * Mathf.Deg2Rad) * (from - aim).magnitude;
            _camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(aim - from) * Quaternion.Euler(0f, 0f, s.roll));
            return true;
        }

        // Luz e fundo ----------------------------------------------------------------------

        private void Dress(StillShot shot) {
            var s = shot.look;
            var image = s.back == StudioBack.Image;
            if (image && (shot.sky >= 0 || shot.skyFile != null)) {
                Skies.Recall(new Skies.Mark { own = shot.sky, file = shot.skyFile });
                _skied = true;
            }
            // A outra tela do estúdio, no Play, usa as mesmas cores globais: aqui elas são postas a cada mudança.
            var now = JsonUtility.ToJson(s) + (image ? shot.sky + "/" + (shot.skyFile != null ? shot.skyFile.GetInstanceID() : 0) : "");
            if (now == _dressed) return;
            _dressed = now;
            var clean = s.back == StudioBack.Green;
            for (var i = 0; i < 3; i++) {
                var l = s.Light(i);
                LabSky.Tune(_lamps[i], l);
                // Nas mesmas distâncias da bancada do Estúdio: mais perto, brilharia demais.
                var at = Quaternion.Euler(0f, l.around, 0f) * Vector3.forward * l.away + Vector3.up * l.height;
                _lamps[i].transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.up * _eye * 0.7f - at));
            }
            _sun.enabled = s.sun > 0f;
            _sun.transform.rotation = Quaternion.Euler(48f, 205f, 0f);
            _sun.color = Color.white;
            _sun.intensity = s.sun;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowStrength = 0.6f;
            StudioSet.Ambient(s, out var up, out var side, out var down);
            RenderSettings.skybox = _sky;
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = up;
            RenderSettings.ambientEquatorColor = side;
            RenderSettings.ambientGroundColor = down;
            if (image && Skies.Image != null) {
                // Quem ilumina é a imagem; a luz geral continua a mandar na força da luz com sombra.
                var sky = Skies.Light;
                RenderSettings.ambientSkyColor = sky.up * s.ambient;
                RenderSettings.ambientEquatorColor = sky.side * s.ambient;
                RenderSettings.ambientGroundColor = sky.down * s.ambient;
                var power = s.sun * 1.4f;
                if (sky.force > 0.1f) {
                    _sun.enabled = sky.force * power > 0.01f;
                    _sun.transform.rotation = Quaternion.LookRotation(-Skies.Turned(sky.from, s.imageTurn));
                    _sun.color = sky.sun;
                    _sun.intensity = sky.force * power;
                    _sun.shadowStrength = 0.85f;
                }
            }
            RenderSettings.fog = s.fog > 0f && !clean;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = s.fog * 0.1f;
            RenderSettings.fogColor = s.b.Rgb;
        }

        // Foto -----------------------------------------------------------------------------

        /// <summary>Monta e desenha a foto inteira.</summary>
        /// <param name="file">É a foto que vai ser gravada: sem linhas nem seleção.</param>
        public void Draw(StillShot s, RenderTexture to, bool file = false) {
            if (!Alive) return;
            _covers = s.thumbOn && Thumb.Lent && ThumbSheet.Wants.Any() ? file ? _overFile : _over : null;
            try { Picture(s, to); } finally { _covers = null; }
            _faces = Thumb.Lent && Thumb.Clings ? Seen() : null;
            if (!file) {
                if (_bare == null || _bare.width != to.width || _bare.height != to.height) {
                    if (_bare != null) Object.DestroyImmediate(_bare);
                    _bare = new RenderTexture(to.descriptor) { hideFlags = HideFlags.HideAndDontSave };
                }
                Graphics.CopyTexture(to, _bare);
            }
            Lay(s, to, file);
        }

        /// <summary>Só as peças da moldura mudaram: a foto de baixo é a mesma. Falso quando ela ainda não existe.</summary>
        public bool Again(StillShot s, RenderTexture to) {
            if (!Alive || _bare == null || _bare.width != to.width || _bare.height != to.height) return false;
            // Uma peça passou para trás do corpo: falta saber onde ele está.
            if (s.thumbOn && Thumb.Lent && !_over.Fits(ThumbSheet.Wants, to.width, to.height)) return false;
            Graphics.CopyTexture(_bare, to);
            Lay(s, to, false);
            return true;
        }

        private void Lay(StillShot s, RenderTexture to, bool file) {
            if (!s.thumbOn || !Thumb.Lent) return;
            // Os adesivos vão para onde o rosto está nesta foto.
            if (Thumb.Clings) Thumb.Cling(_faces ??= Faces(s));
            var active = RenderTexture.active;
            try {
                Laid = file ? Sheet.Now(to.width, to.height) : Sheet.Now();
                if (Laid) Sheet.Lay(to, file ? _overFile : _over);
            } finally {
                if (file) Sheet.Release();
                RenderTexture.active = active;
            }
        }

        /// <summary>Falso: este Unity não deixou desenhar a moldura fora do Play.</summary>
        public bool Laid { get; private set; } = true;

        /// <summary>A foto sem as camadas escondidas, que continuam guardadas nela.</summary>
        private void Picture(StillShot s, RenderTexture to) {
            var (look, finish) = (s.look, s.finish);
            (s.look, s.finish) = StillLayers.Shown(s);
            try { Whole(s, to); } finally { (s.look, s.finish) = (look, finish); }
        }

        private void Whole(StillShot s, RenderTexture to) {
            var active = RenderTexture.active;
            var measure = Studio.Measure;
            // As luzes e o céu são os desta cena; os da sua voltam logo depois.
            if (!Unsupported.SetOverrideLightingSettings(_scene)) return;
            var deep = Finish.Deep(s.finish);
            var masked = s.finish.Masked;
            var format = deep ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.DefaultHDR;
            var raw = RenderTexture.GetTemporary(new RenderTextureDescriptor(to.width, to.height, format, 24) { msaaSamples = to.width * to.height > 3840 * 2160 ? 2 : 4 });
            var smooth = RenderTexture.GetTemporary(to.width, to.height, 0, format);
            try {
                Seat(s);
                if (!Still) Aim(s);
                Look(s);
                // A cabeça virou: o quadro se ajeita nela, como no Estúdio.
                if (!Still) Aim(s);
                Dress(s);
                Studio.Measure = () => Human ? new Vector3(Main.Sculptor.Eye, Main.Sculptor.SeatHigh, Main.Sculptor.TableHigh) * Mathf.Max(0.0001f, Main.Body.lossyScale.y) : new Vector3(_eye, _eye * 0.28f, _eye * 0.45f);
                Set.Still(s.look);
                _camera.depthTextureMode = deep ? DepthTextureMode.Depth : DepthTextureMode.None;
                _tap.enabled = deep;
                _camera.targetTexture = raw;
                _camera.aspect = Aspect;
                Shader.SetGlobalFloat(ShaderMode, 2f);
                StudioArt.Straight(true);
                if (s.finish.line > 0) _edge.Begin(_camera, to.width, to.height, _sitters.Take(People).Where(c => !c.Hidden).SelectMany(c => new[] { c.Body.gameObject, c.Seal?.Object, c.Item?.Thing }), new[] { Set.Front });
                if (deep) _glass.Begin(_camera, to.width, to.height, _sitters.Take(People).Where(c => !c.Hidden).Select(c => c.Seal?.Object));
                var people = _covers != null || masked ? _sitters.Take(People).Where(c => !c.Hidden).Select(c => new BodyOver.Person { body = c.Body.gameObject, held = new[] { c.Seal?.Object, c.Item?.Thing } }).ToList() : null;
                _covers?.Begin(_camera, to.width, to.height, _asked ?? ThumbSheet.Wants, people, Set.Front, Set.All);
                if (masked) _who.Begin(_camera, to.width, to.height, new[] { BodyOver.All }, people, Set.Front, Set.All);
                _camera.Render();
                if (s.finish.line > 0) _edge.Measure(_camera, s.finish);
                _covers?.Take(_camera, _edge, s.finish, s.look.bars);
                if (masked) _who.Take(_camera, _edge, s.finish, s.look.bars);
            } catch {
                _covers?.Clear(_camera);
                _who.Clear(_camera);
                _edge.End(_camera);
                _glass.End(_camera);
                throw;
            } finally {
                Studio.Measure = measure;
                StudioArt.Straight(false);
                Shader.SetGlobalFloat(ShaderMode, 0f);
                _camera.targetTexture = null;
                Unsupported.RestoreOverrideLightingSettings();
            }
            Graphics.Blit(raw, smooth);
            RenderTexture.ReleaseTemporary(raw);
            if (s.finish.blur > 0) {
                var soft = RenderTexture.GetTemporary(to.width, to.height, 0, format);
                _finish.Glass = _glass.Seen;
                _finish.Blur(smooth, soft, s.finish, _focus);
                _finish.Glass = null;
                RenderTexture.ReleaseTemporary(smooth);
                smooth = soft;
            }
            _glass.End(_camera);
            // O brilho cresce com a imagem: a foto grande sai igual à prévia.
            var steps = Mathf.Clamp(5 + Mathf.RoundToInt(Mathf.Log(to.height / 1080f, 2f)), 2, 8);
            _lens.SetFloat("_Exposure", Mathf.Pow(2f, s.look.bright));
            _lens.SetFloat("_Vignette", s.look.vignette);
            _lens.SetFloat("_Bars", s.look.bars);
            _lens.SetFloat("_Fade", 1f);
            _lens.SetFloat("_Contrast", 1f);
            _lens.SetFloat("_Saturation", 1f);
            _lens.SetFloat("_Heat", 0f);
            _lens.SetFloat("_Bloom", s.look.bloom / 5f * 2f);
            var step = s.finish.Colors || s.finish.Stacked ? RenderTexture.GetTemporary(to.width, to.height, 0, RenderTextureFormat.DefaultHDR) : to;
            // A linha entra depois da lente, para a cor escolhida sair exata, e antes do filtro, que vale para a foto inteira.
            var plain = s.finish.line > 0 ? RenderTexture.GetTemporary(to.width, to.height, 0, RenderTextureFormat.DefaultHDR) : step;
            LabLens.Grade(_lens, smooth, plain, steps);
            if (plain != step) {
                _edge.Lay(plain, step, s.finish, 0f, s.look.bars);
                RenderTexture.ReleaseTemporary(plain);
            }
            _edge.End(_camera);
            if (step != to) {
                _finish.Mask = masked ? _who.Of(BodyOver.All) : null;
                _finish.Rest(step, to, s.finish, 0f, s.look.bars);
                _finish.Mask = null;
                RenderTexture.ReleaseTemporary(step);
            }
            RenderTexture.ReleaseTemporary(smooth);
            RenderTexture.active = active;
        }

        /// <summary>Grava a foto no projeto e devolve o caminho dela.</summary>
        public string Save(StillShot s, string folder, Vector2Int size) {
            var target = RenderTexture.GetTemporary(size.x, size.y, 0, RenderTextureFormat.ARGB32);
            var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            try {
                Draw(s, target, true);
                var active = RenderTexture.active;
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0, false);
                RenderTexture.active = active;
                Directory.CreateDirectory(folder);
                var name = $"{Clean(Main.Name)} {Clean(s.mix != "" ? s.mix : s.team != "" ? s.team : s.PoseName)} {DateTime.Now:yyyy-MM-dd HH-mm-ss}";
                var path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name}.png");
                File.WriteAllBytes(path, image.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                return path;
            } finally {
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(image);
            }
        }

        private static string Clean(string s) => string.Join("_", s.Split(Path.GetInvalidFileNameChars())).Trim().TrimEnd('.');

        public void Dispose() {
            _sheet?.Dispose();
            _painter?.Dispose();
            Unpick();
            foreach (var c in _sitters) c.Dispose();
            _sitters.Clear();
            _from.Clear();
            _set?.Dispose();
            _spare?.Dispose();
            if (_cutter != null) Object.DestroyImmediate(_cutter);
            _finish.Dispose();
            _who.Dispose();
            _edge.Dispose();
            _over.Dispose();
            _overFile.Dispose();
            _glass.Dispose();
            if (_bare != null) Object.DestroyImmediate(_bare);
            if (_skied && !Application.isPlaying) Skies.Release();
            Object.DestroyImmediate(_sky);
            Object.DestroyImmediate(_lens);
            ThumbView.Forget();
            if (_scene.IsValid()) EditorSceneManager.ClosePreviewScene(_scene);
        }
    }
}
