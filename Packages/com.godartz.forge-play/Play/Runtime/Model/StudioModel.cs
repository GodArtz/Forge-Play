using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    public enum ModelGaze { Natural, Camera, You, Manual, Each }

    /// <summary>Uma pose ou animação que o modelo pode fazer.</summary>
    public sealed class ModelMove {
        public string name;
        internal PoseRecipe recipe;
        public AnimationClip clip;
        public bool Moves => recipe == null || recipe.moves;
    }

    /// <summary>
    /// O elenco do estúdio: até quatro cópias do avatar que ficam posando enquanto o usuário anda e muda o resto.
    /// Os controles mexem em uma por vez, a escolhida. Pose, dedos, rosto, olhar e lugar são escolhidos cada um à parte. Some ao parar o teste; o avatar não é tocado.
    /// </summary>
    public sealed partial class StudioModel : IDisposable {
        private const string ClipsKey = "GodArtz.Forge.Play.ModelClips";
        public const int MaxClips = 60, MaxCast = 4;
        public static readonly string[] GazeNames = { "Natural", "Câmera da foto", "Você", "Manual", "Outra cópia" };
        public static readonly string[] GazeNotes = { "Olha em volta e pisca sozinho", "Olha para a câmera que tira a foto", "Olha para onde você está", "Escolha nas barras", "Olha para o rosto da cópia mais perto. Sozinha, olha para a câmera" };
        public static readonly string[] GestureNames = { "Neutro", "Punho", "Mão aberta", "Apontar", "Paz", "Rock", "Arma", "Joinha" };

        /// <summary>Uma forma de rosto mexida à mão.</summary>
        public sealed class Shape {
            public SkinnedMeshRenderer mesh;
            public int index;
            public string name;
            public float value;
            internal float under, wrote = float.NaN;
            public bool on;
        }

        private readonly PlaySession _session;
        private readonly WalkMode _walk;
        private readonly Func<Vector3> _middle;
        private readonly float _front;
        private readonly Dictionary<(PoseRecipe, bool), AnimationClip> _baked = new Dictionary<(PoseRecipe, bool), AnimationClip>();
        private readonly Dictionary<HandShape, AnimationClip> _handClips = new Dictionary<HandShape, AnimationClip>();
        private readonly List<CastMember> _cast = new List<CastMember>();
        // Sem cópias ele continua aqui, com as últimas escolhas à espera da próxima.
        private CastMember _now;
        private PoseSculptor _sculptor;
        private List<ModelMove> _added;

        /// <summary>A cópia que os controles mexem, ou null.</summary>
        public FixedCopy Copy => _now.copy;
        public bool Present => _now.Present;
        /// <summary>Quantas cópias posam agora.</summary>
        public int Count => _cast.Count;
        /// <summary>O número da escolhida, de 1 a 4.</summary>
        public int Number => _now.number;
        internal CastMember Current => _now;
        internal IReadOnlyList<CastMember> Cast => _cast;
        internal Vector3 Eyes => _walk.View.Camera.transform.position;
        public ModelCamera Camera { get; }
        /// <summary>Filtros, luzes, moldura e o resto da edição da foto.</summary>
        public PhotoEdit Edit { get; }
        public ModelMove Move { get => _now.move; private set => _now.move = value; }
        public string MoveName => Move?.name ?? "";
        /// <summary>Muda quando a cópia aparece, some ou troca de movimento.</summary>
        public int Version { get; private set; }
        /// <summary>O último pedido que não deu certo, ou null.</summary>
        public string Note { get; private set; }

        public bool Paused { get => _now.paused; set => _now.paused = value; }
        public float Speed { get => _now.speed; set => _now.speed = value; }
        private const string BlinkKey = "GodArtz.Forge.Play.StudioBlink";
        /// <summary>Vale para todas as cópias, também as que vierem, e fica guardado: desligado numa, a do lado não continua piscando.</summary>
        public bool Blinks {
            get => PlayerPrefs.GetInt(BlinkKey, 1) != 0;
            set {
                PlayerPrefs.SetInt(BlinkKey, value ? 1 : 0);
                foreach (var c in _cast) c.Stir();
            }
        }
        public ModelGaze Gaze { get => _now.gaze; set => _now.gaze = value; }
        public Vector2 Look { get => _now.look; set => _now.look = value; }
        /// <summary>Quanto a cabeça vai junto com o olhar.</summary>
        public float Follow { get => _now.follow; set => _now.follow = value; }
        /// <summary>As luzes do estúdio iluminam a cópia em vez de quem anda.</summary>
        public bool Lit { get; set; } = true;
        /// <summary>A janela do editor está mostrando a prévia.</summary>
        public bool Watched { get; set; }
        public FaceStep Card { get => _now.card; private set => _now.card = value; }
        public float CardAmount { get => _now.cardAmount; set => _now.cardAmount = value; }

        /// <summary>Um arquivo do projeto, escolhido pelo usuário na janela do editor.</summary>
        public static Action AskClip;
        /// <summary>Abre o painel das fotos prontas.</summary>
        internal static Action OpenMixes;

        public Knob[] Time { get; }
        public Knob[] Place { get; }
        public Knob[] GazeKnobs { get; }
        public Knob[] Hands { get; }
        public Knob FaceAmount { get; }
        public Knob Space { get; }

        internal StudioModel(PlaySession session, WalkMode walk, Transform parent, Func<Vector3> middle, float front) {
            _session = session;
            _walk = walk;
            _middle = middle;
            _front = front;
            _room = parent;
            _now = new CastMember(this);
            Space = new Knob { name = "Espaço entre elas", min = 0.6f, max = 2f, normal = 1f, step = 0.05f, tip = "Aproxima ou afasta a arrumação escolhida", get = () => _space, set = v => { if (Team != null && Team.seats[0].pose.shares) { Say("Elas seguram o mesmo selo: a distância fica"); return; } _space = v; Settle(); }, text = Percent };
            Camera = new ModelCamera(session, this, walk, parent, front);
            OpenMixes = walk.OpenMixes;
            Edit = new PhotoEdit(this);
            Studio.Measure = () => { var k = Mathf.Max(0.0001f, _session.Avatar.transform.lossyScale.y); return new Vector3(Sculptor.Eye, Sculptor.SeatHigh, Sculptor.TableHigh) * k; };
            Time = new[] {
                new Knob { name = "Momento", min = 0f, max = 1f, normal = 0f, step = 0.01f, tip = "O quadro da animação. Mexer aqui já pausa",
                    get = () => Present ? Copy.Moment / Copy.Length : 0f, set = v => { if (!Present) return; Paused = true; Copy.Moment = v * Copy.Length; },
                    text = v => Present ? $"{v * Copy.Length:0.00} de {Copy.Length:0.00} s" : "" },
                new Knob { name = "Velocidade", unit = "×", min = 0.1f, max = 2f, normal = 1f, step = 0.05f, get = () => Speed, set = v => Speed = v }
            };
            Place = new[] {
                Spot("Para o lado", "m", -2.5f, 2.5f, p => p.x, (ref Vector3 p, float v) => p.x = v), Spot("Para a frente", "m", -2.5f, 2.5f, p => p.z, (ref Vector3 p, float v) => p.z = v),
                Spot("Altura", "m", -1f, 1.5f, p => p.y, (ref Vector3 p, float v) => p.y = v),
                new Knob { name = "Giro", unit = "°", min = -180f, max = 180f, normal = 0f, step = 1f, get = () => Turn, set = v => Turn = v }
            };
            GazeKnobs = new[] {
                new Knob { name = "Olhos para o lado", min = -1f, max = 1f, normal = 0f, step = 0.05f, tip = "Negativo é a esquerda dele", get = () => Look.x, set = v => { Look = new Vector2(v, Look.y); Gaze = ModelGaze.Manual; } },
                new Knob { name = "Olhos para cima", min = -1f, max = 1f, normal = 0f, step = 0.05f, get = () => Look.y, set = v => { Look = new Vector2(Look.x, v); Gaze = ModelGaze.Manual; } },
                new Knob { name = "Cabeça acompanha", min = 0f, max = 1f, normal = 0.35f, step = 0.05f, tip = "A cabeça vira junto com o olhar, sem mudar a pose", get = () => Follow, set = v => Follow = v, text = Percent }
            };
            Hands = Enumerable.Range(0, 2).Select(i => new Knob {
                name = i == 0 ? "Mão esquerda fecha" : "Mão direita fecha", min = 0f, max = 1f, normal = 1f, step = 0.05f, tip = "Da mão relaxada até a forma escolhida", text = Percent,
                get = () => _now.amount[i], set = v => { _now.amount[i] = v; Fingers(); }
            }).ToArray();
            FaceAmount = new Knob { name = "Força da expressão", min = 0f, max = 1f, normal = 1f, step = 0.05f, text = Percent, get = () => CardAmount, set = v => CardAmount = v };
        }

        private static string Percent(float v) => Mathf.RoundToInt(v * 100f) + "%";

        private delegate void Put(ref Vector3 p, float v);

        /// <summary>Medido a partir do centro do estúdio, com a frente dele para a frente.</summary>
        private Knob Spot(string name, string unit, float min, float max, Func<Vector3, float> read, Put write) => new Knob {
            name = name, unit = unit, min = min, max = max, normal = 0f, step = 0.01f,
            get = () => Present ? read(At) : 0f,
            set = v => { if (!Present) return; var p = At; write(ref p, v); At = p; }
        };

        private Quaternion Front => Quaternion.Euler(0f, _front, 0f);
        private Transform Body => Copy.Avatar.transform;

        public Vector3 At {
            get => Local(Body.position);
            private set { Body.position = World(value); Camera.Regroup(); }
        }

        public float Turn {
            get => Present ? Mathf.DeltaAngle(_front, Body.eulerAngles.y) : 0f;
            set { if (!Present) return; Body.rotation = Quaternion.Euler(0f, _front + value, 0f); Camera.Regroup(); }
        }

        // Aparecer e sumir -----------------------------------------------------------------

        /// <summary>Põe a primeira cópia no centro do estúdio, já na pose, com quem anda ao lado dela.</summary>
        public void Pose() {
            if (Present || !Add()) return;
            Camera.Fit(Camera.Frame);
            FixedCopies.Say("Cópia posicionada. Ande em volta à vontade");
        }

        /// <summary>Mais uma cópia, vestida como você está agora. Ela passa a ser a escolhida.</summary>
        public bool Add() {
            if (!Studio.Inside) { _walk.Tell("Entre no estúdio para posicionar a cópia"); return false; }
            if (!_session.Rig.animator.isHuman) { _walk.Tell("As poses são para avatar humanoide"); return false; }
            if (_cast.Count >= MaxCast) { Tell($"O elenco tem até {MaxCast} cópias"); return false; }
            var number = 1;
            while (Has(number)) number++;
            var spot = Vector3.zero;
            var eye = _session.Body.EyeHeight;
            for (var i = 1; _cast.Exists(c => Flat(c.Body.position - World(spot)) < eye * 0.35f) && i < 9; i++) spot = new Vector3((i % 2 == 1 ? 1f : -1f) * ((i + 1) / 2) * eye * 0.5f, 0f, 0f);
            var made = FixedCopies.Make(_session, "Modelo " + number, World(spot), Front);
            if (made == null) return false;
            var first = _cast.Count == 0;
            var hadMenu = HasMenu;
            _now.Stir();
            if (!first) _now = new CastMember(this) { gaze = _now.gaze, follow = _now.follow, look = _now.look };
            _now.number = number;
            _now.Arrive(made, _session);
            _cast.Add(_now);
            _cast.Sort((a, b) => a.number.CompareTo(b.number));
            Camera.Only(null);
            Show(first ? Move != null && (Move.recipe != null || Move.clip != null) ? Move : Poses[0] : Array.Find(Poses, p => p.name == Openers[number - 1]));
            if (hadMenu) FixedCopies.Select(made);
            Clear();
            Changed();
            return true;
        }

        private static readonly string[] Openers = { "Relaxado", "Mão na cintura", "Paz e amor", "Braços cruzados" };

        /// <summary>Escolher uma pose já traz a cópia, se ela ainda não está aqui.</summary>
        public void Start(ModelMove m) {
            if (!Present) Pose();
            Show(m);
        }

        /// <summary>Tira a escolhida. As outras ficam.</summary>
        public void Remove() {
            if (Copy != null) FixedCopies.Remove(Copy);
            _now.Leave();
            Gone();
        }

        public void RemoveAll() {
            foreach (var c in _cast) {
                if (c.copy != null) FixedCopies.Remove(c.copy);
                c.Leave();
            }
            Gone();
        }

        public void Toggle() { if (Present) Remove(); else Pose(); }

        /// <summary>Quem já não existe sai da lista. A escolhida passa a ser outra, se houver.</summary>
        private void Gone() {
            foreach (var c in _cast) if (!c.Present) c.Leave();
            if (_cast.RemoveAll(c => c.copy == null) == 0) return;
            if (!_now.Present && _cast.Count > 0) _now = _cast[_cast.Count - 1];
            Seals();
            Changed();
        }

        private void Changed() {
            Camera.Regroup();
            Version++;
        }

        // Elenco ---------------------------------------------------------------------------

        public static readonly string[] Lineups = { "Dupla", "Trio", "Fila", "Costas com costas", "Frente e fundo" };
        public static readonly string[] LineupNotes = { "Duas lado a lado, um pouco viradas uma para a outra", "A escolhida na frente e uma de cada lado", "Todas lado a lado, de três a quatro", "Duas de costas, com o rosto para a câmera", "A escolhida perto da câmera e as outras atrás" };
        private static readonly int[] Needs = { 2, 3, 3, 2, 2 };
        private float _space = 1f;
        private CastMember _lead;

        /// <summary>A arrumação em uso, ou -1.</summary>
        public int Lineup { get; private set; } = -1;

        internal CastMember Find(int number) => _cast.Find(c => c.number == number);
        public bool Has(int number) => Find(number) != null;
        public string NameOf(int number) => Find(number)?.move?.name ?? "";

        /// <summary>Escolhe a cópia deste número; se o lugar está vago, traz mais uma.</summary>
        public void Pick(int number) {
            if (Find(number) is CastMember c) Choose(c);
            else if (_cast.Count == 0) Pose();
            else Add();
        }

        /// <summary>Os controles e o menu radial passam para esta cópia. A de antes para onde está.</summary>
        internal void Choose(CastMember c) {
            if (c != _now) {
                _now.Stir();
                _now = c;
                if (_session.Bones.On && _session.Bones.Target != null) _session.Bones.Target = c.copy;
                Version++;
                Camera.Regroup();
            }
            FixedCopies.Select(c.copy);
        }

        /// <summary>Alguém pode estar vendo ou mexendo nela agora; as outras param.</summary>
        internal bool Editing(CastMember c) => c == _now && Studio.Inside || FixedCopies.Selected == c.copy || _session.Bones.On && _session.Bones.Target == c.copy || _session.Face != null && _session.Face.Target == c.copy;

        /// <summary>A cópia mais perto de quem mira, ou null.</summary>
        internal CastMember Over(Ray ray, out float far) {
            far = float.MaxValue;
            CastMember best = null;
            foreach (var c in _cast) if (c.Over(ray, out var at) && at < far) { far = at; best = c; }
            return best;
        }

        /// <summary>Arruma o elenco, com as cópias que faltarem já posando. A escolhida é a principal.</summary>
        public void Arrange(int kind) {
            var lead = Present ? _now : null;
            if (lead == null) { Pose(); lead = _now; }
            while (Present && _cast.Count < Needs[kind]) if (!Add()) break;
            if (!lead.Present) return;
            if (_now != lead) {
                var menu = HasMenu;
                _now = lead;
                if (menu) FixedCopies.Select(lead.copy);
            }
            _lead = lead;
            Lineup = kind;
            Team = null;
            Camera.Only(null);
            Settle();
            Clear();
            Camera.Fit(Camera.Frame);
            // De lado, uma taparia a outra.
            Camera.Orbit = 0f;
            Changed();
            FixedCopies.Say($"{Lineups[kind]}: {_cast.Count} cópias. Clique numa delas para mudar só ela");
        }

        private void Settle() {
            if (Lineup < 0 && Team == null) return;
            var order = Order();
            for (var i = 0; i < order.Count; i++) {
                var (at, turn) = Team != null ? Seat(i) : Spot(Lineup, i, order.Count);
                order[i].Body.SetPositionAndRotation(World(new Vector3(at.x, 0f, at.y) * (_session.Body.EyeHeight * _space)), Quaternion.Euler(0f, _front + turn, 0f));
            }
            Camera.Regroup();
        }

        // Poses de grupo -------------------------------------------------------------------

        public static PoseTeam[] Duos => PoseBook.Duos;
        public static PoseTeam[] Trios => PoseBook.Trios;
        /// <summary>As românticas e as de filme, de duas ou de três.</summary>
        public static PoseTeam[] Loves => PoseBook.Loves;
        public static PoseTeam[] Films => PoseBook.Films;
        private static (string name, PoseTeam[] teams)[] _together;
        /// <summary>As poses de grupo sem selo, por assunto.</summary>
        public static (string name, PoseTeam[] teams)[] Together => _together ??= new[] { ("Dupla", Duos), ("Trio", Trios), ("Românticas", Loves), ("Ação", Films) };

        /// <summary>A pose de dupla ou de trio em uso, ou null.</summary>
        public PoseTeam Team { get; private set; }

        /// <summary>Cada cópia no lugar e na pose dela, com as que faltarem. A escolhida fica com o papel principal.</summary>
        public void Group(PoseTeam team) {
            var lead = Present ? _now : null;
            if (lead == null) { Pose(); lead = _now; }
            while (Present && _cast.Count < team.Count) if (!Add()) break;
            if (!lead.Present || _cast.Count < team.Count) return;
            _lead = lead;
            Team = team;
            Lineup = -1;
            _space = 1f;
            var menu = HasMenu;
            var order = Order();
            var look = lead.seal ??= First(lead.number);
            for (var i = team.Count - 1; i >= 0; i--) {
                _now = order[i];
                _now.flip = team.seats[i].flip;
                if (team.seats[i].pose.shares) _now.seal = look;
                Watch(_now, team, 0.35f);
                Show(new ModelMove { name = team.name, recipe = team.seats[i].pose });
                _now.Stir();
            }
            if (menu) FixedCopies.Select(lead.copy);
            Settle();
            Clear();
            // Quem não faz parte da pose fica fora da foto.
            Camera.Fit(Camera.Frame);
            Camera.Everyone = true;
            Camera.Only(order.GetRange(0, team.Count));
            Camera.Orbit = 0f;
            if (Array.Exists(team.seats, t => t.pose.seal)) Camera.Search(false, 0.2f);
            Changed();
            FixedCopies.Say($"{team.name}: clique numa delas para mudar só ela");
        }

        /// <summary>Para onde ela olha neste grupo: para a outra, para onde a pose manda ou para a câmera.</summary>
        private static void Watch(CastMember c, PoseTeam team, float follow) {
            if (team != null && team.faces) (c.gaze, c.follow) = (ModelGaze.Each, 0.45f);
            else if (team != null && team.still) (c.gaze, c.follow, c.look) = (ModelGaze.Manual, 0f, default);
            else if (c.gaze == ModelGaze.Each || c.gaze == ModelGaze.Manual && c.follow == 0f) (c.gaze, c.follow, c.look) = (ModelGaze.Camera, follow, default);
        }

        private List<CastMember> Order() => _cast.OrderBy(c => c == _lead ? 0 : 1).ToList();

        /// <summary>Quem sobra fica atrás, ao lado.</summary>
        private (Vector2 at, float turn) Seat(int i) => i < Team.Count ? (Team.seats[i].At(Sculptor), Team.seats[i].turn) : (new Vector2(i % 2 == 0 ? 0.9f : -0.9f, -0.9f), 0f);

        /// <summary>Lado e frente, em alturas de olho, e o giro. O quarto e os que sobram vão para trás.</summary>
        private static (Vector2 at, float turn) Spot(int kind, int i, int count) {
            var side = i % 2 == 0 ? 1f : -1f;
            switch (kind) {
                case 0: return i < 2 ? (new Vector2(side * 0.27f, 0f), side * -10f) : (new Vector2(side * 0.62f, -0.4f), side * -14f);
                case 1: return i == 0 ? (new Vector2(0f, 0.2f), 0f) : i < 3 ? (new Vector2(side * 0.5f, -0.12f), side * -14f) : (new Vector2(0.24f, -0.62f), 0f);
                case 2: return (new Vector2((i - (count - 1) * 0.5f) * 0.52f, 0f), 0f);
                case 3: return i < 2 ? (new Vector2(side * 0.13f, 0f), side * 68f) : (new Vector2(side * 0.66f, -0.3f), side * 20f);
                default: return i == 0 ? (new Vector2(0f, 0.45f), 0f) : i < 3 ? (new Vector2(side * 0.42f, -0.35f), side * -8f) : (new Vector2(0f, -0.8f), 0f);
            }
        }

        /// <summary>A roupa, as cores e os ajustes do menu que você usa agora passam para a escolhida.</summary>
        public void Dress() {
            if (!Present) return;
            int left = GestureOf(true), right = GestureOf(false);
            if (!Copy.Wear(_session)) { Tell("Só veste o avatar de onde ela veio"); return; }
            SetGesture(true, left);
            SetGesture(false, right);
            if (Move != null) Apply();
        }

        /// <summary>Em cima da plataforma os pés ficam no alto dela, e não dentro.</summary>
        private static float Rise(Vector3 at) => new Vector2(at.x, at.z).magnitude < StudioSet.DiscRadius ? StudioSet.DiscTall : 0f;
        private Vector3 World(Vector3 at) => _middle() + Front * at + Vector3.up * Rise(at);
        private Vector3 Local(Vector3 to) {
            var at = Quaternion.Inverse(Front) * (to - _middle());
            return at - Vector3.up * Rise(at);
        }
        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        /// <summary>Quem anda sai de dentro das cópias.</summary>
        private void Clear() {
            if (_cast.Count == 1) _walk.MakeWay(_now.Body.position);
            else _walk.MakeWay(_cast.ConvertAll(c => c.Body.position), Front);
        }

        // Pose -----------------------------------------------------------------------------

        public static readonly ModelMove[] Poses = PoseBook.All.Select(r => new ModelMove { name = r.name, recipe = r }).ToArray();
        /// <summary>Os nomes das estantes de poses e quantas há em cada uma, na mesma ordem.</summary>
        public static readonly (string name, int count)[] Shelves = Array.ConvertAll(PoseBook.Shelves, s => (s.name, s.poses.Length));
        /// <summary>Danças, emotes e poses que o próprio avatar traz.</summary>
        public ModelMove[] Own => _now.own ??= Present ? Copy.BodyClips().Where(c => !c.name.StartsWith("proxy_", StringComparison.Ordinal)).Select(c => new ModelMove { name = c.name, clip = c }).ToArray() : Array.Empty<ModelMove>();
        /// <summary>Clipes do projeto apontados pelo usuário. A lista fica neste computador; os arquivos não são tocados.</summary>
        public IReadOnlyList<ModelMove> Added => _added ??= PlayerPrefs.GetString(ClipsKey, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(Find).Where(c => c != null).Select(c => new ModelMove { name = c.name, clip = c }).ToList();

        private static string Key(AnimationClip c) => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(c, out var id, out long file) ? id + ":" + file : null;

        private static AnimationClip Find(string key) {
            var parts = key.Split(':');
            var path = AssetDatabase.GUIDToAssetPath(parts[0]);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => Key(c) == key);
        }

        /// <summary>Guarda um clipe do projeto na lista e já o mostra.</summary>
        public void Add(AnimationClip clip) {
            if (clip == null || Key(clip) == null) return;
            var known = Added.FirstOrDefault(m => m.clip == clip);
            if (known == null) {
                if (_added.Count >= MaxClips) { Tell($"A lista guarda até {MaxClips} clipes"); return; }
                _added.Add(known = new ModelMove { name = clip.name, clip = clip });
                Keep();
            }
            if (Present) Show(known);
            Version++;
        }

        public void Forget(ModelMove m) {
            if (!Added.Contains(m)) return;
            _added.Remove(m);
            Keep();
            Version++;
        }

        private void Keep() => PlayerPrefs.SetString(ClipsKey, string.Join("|", _added.Where(m => m.clip != null).Select(m => Key(m.clip))));

        private void Tell(string text) {
            Note = text;
            _walk.Tell(text);
        }

        public void Show(ModelMove m) => Show(m, null);

        internal void Show(ModelMove m, PoseTwist twist) {
            if (!Present || m == null) return;
            var (before, was) = (Move, _now.twist);
            Move = m;
            _now.twist = m.recipe == null ? null : twist;
            var no = Apply();
            if (no != null) {
                Move = before;
                _now.twist = was;
                Tell(m.name + ": " + no);
                return;
            }
            Note = null;
            Paused = false;
            if (m.recipe == null || !m.recipe.seal) _now.track = null;
            Seals();
            Camera.Touch();
            Version++;
        }

        internal bool Human => _session.Rig.animator.isHuman;
        internal PoseSculptor Sculptor => _sculptor ??= new PoseSculptor(_session.Rig.animator, _session.EyesFromHead * (_session.Body.EyeHeight / _session.Body.DefaultEyeHeight));

        /// <summary>A pose do Forge vista no espelho: o braço de um lado passa para o outro.</summary>
        public bool Flipped {
            get => _now.flip;
            set {
                if (_now.flip == value) return;
                _now.flip = value;
                if (Present && Move?.recipe != null) Show(Move, _now.twist);
            }
        }

        private string Apply() {
            var clip = Move.clip;
            if (Move.recipe != null && Move.recipe.seal) clip = BakeSeal(Move.recipe);
            else if (Move.recipe != null && _now.twist != null) clip = BakeVaried(Move.recipe);
            else if (Move.recipe is PoseRecipe r && !_baked.TryGetValue((r, _now.flip), out clip)) {
                _baked[(r, _now.flip)] = clip = Sculptor.Bake("Forge · " + r.name, r.seconds, r.moves ? 24 : 8, r.shape, _now.flip);
            }
            if (clip == null) return "o arquivo não está mais no projeto";
            _now.posed = Move.recipe != null ? clip : null;
            AnimationClip left = Finger(0), right = Finger(1);
            var no = Copy.Stage(clip, Move.name, Move.recipe == null, left, right);
            if (no == null) Fingers();
            return no;
        }

        /// <summary>Anda um quadro, de 30 por segundo, com a animação pausada.</summary>
        public void Nudge(int frames) {
            if (!Present) return;
            Paused = true;
            Copy.Moment = Mathf.Repeat(Copy.Moment + frames / 30f, Copy.Length);
        }

        // Mãos -----------------------------------------------------------------------------

        /// <summary>A forma de cada mão, ou null quando ela é da animação.</summary>
        private HandShape Hand(int side) {
            if (_now.clipHand[side]) return null;
            if (!_now.autoHand[side]) return _now.hands[side];
            var r = Move?.recipe;
            var first = side == 0 != _now.flip;
            var name = r == null ? null : first ? r.left : r.right;
            if (name == PoseBook.SealHand) return Sculptor.Grip(first ? -1 : 1, Seal.Size(Sculptor.Eye).z).shape;
            if (r != null && Sculptor.RestedIn(_now.posed, first ? 0 : 1) is { } rested) return rested;
            var i = r == null ? -1 : HandShape.Find(_now.twist?.Fingers(first ? 0 : 1) ?? name);
            return i < 0 ? null : HandShape.All[i];
        }

        private AnimationClip Finger(int side) {
            var h = Hand(side);
            if (h == null) return null;
            if (!_handClips.TryGetValue(h, out var clip)) _handClips[h] = clip = PoseSculptor.Fingers(h, h);
            return clip;
        }

        private void Fingers() {
            if (!Present) return;
            for (var i = 0; i < 2; i++) {
                var h = Hand(i);
                // Só a mão aberta varia: o gesto de paz tem de continuar sendo paz.
                var soft = _now.twist != null && _now.autoHand[i] && (h?.name == "Reta" || h?.name == "Aberta") ? _now.twist.Close(i == 0 != _now.flip ? 0 : 1) : 1f;
                Copy.Session.Rig.SetFingers(i == 0, h == null ? -1f : _now.amount[i] * soft * 0.999f);
                // Com a mão do avatar, o gesto manda nos dedos; sem ela, só no que o FX faz.
                Copy.Session.Rig.HoldFingers[i] = !_now.gestureHand[i];
            }
        }

        /// <param name="shape">Índice em HandShape.All; -1 é a da pose, -2 a da animação e -3 a do gesto do avatar.</param>
        public void SetHand(bool left, int shape) {
            var i = left ? 0 : 1;
            _now.autoHand[i] = shape == -1;
            _now.clipHand[i] = shape == -2;
            _now.gestureHand[i] = shape == -3;
            if (_now.gestureHand[i]) _now.autoHand[i] = true;
            if (shape >= 0) _now.hands[i] = HandShape.All[shape];
            if (Present && Move != null) Apply();
        }

        public int HandOf(bool left) {
            var i = left ? 0 : 1;
            return _now.gestureHand[i] ? -3 : _now.autoHand[i] ? -1 : _now.clipHand[i] ? -2 : Array.IndexOf(HandShape.All, _now.hands[i]);
        }

        // Rosto ----------------------------------------------------------------------------

        public bool HasFace => _now.rig != null && _now.rig.Any;
        public IReadOnlyList<FaceStep> Cards => _now.rig?.cards ?? (IReadOnlyList<FaceStep>)Array.Empty<FaceStep>();
        public IReadOnlyList<Shape> Shapes => _now.shapes;

        public void Express(FaceStep card) => Card = Card == card ? null : card;

        /// <summary>O gesto que o menu do avatar usaria. Muda o que o FX dele liga a esse gesto, como a expressão.</summary>
        public void SetGesture(bool left, int gesture) {
            if (Present) Copy.Session.Body.SetGesture(left, gesture);
        }

        public int GestureOf(bool left) => Present ? Mathf.RoundToInt(Copy.Params.Get(left ? BuiltinParams.GestureLeft : BuiltinParams.GestureRight)) : 0;

        public static void SetShape(Shape s, float value) {
            if (!s.on) {
                // Voltar ao padrão passa por aqui com o valor que já está na malha: nada a segurar.
                if (Mathf.Approximately(value * 100f, s.mesh.GetBlendShapeWeight(s.index))) return;
                s.under = s.mesh.GetBlendShapeWeight(s.index);
                s.wrote = float.NaN;
                s.on = true;
            }
            s.value = Mathf.Clamp01(value);
        }

        /// <summary>Tira tudo o que foi posto no rosto.</summary>
        public void ClearFace() {
            Card = null;
            SetGesture(true, 0);
            SetGesture(false, 0);
            foreach (var s in _now.shapes) Free(s);
        }

        /// <summary>A barra de uma forma. Voltar ao padrão devolve a forma à animação.</summary>
        public static Knob KnobOf(Shape s) => new Knob {
                name = s.name, min = 0f, max = 1f, step = 0.02f, text = v => Mathf.RoundToInt(v * 100f).ToString(),
                get = () => s.on ? s.value : s.mesh != null ? Mathf.Clamp01(s.mesh.GetBlendShapeWeight(s.index) * 0.01f) : 0f, set = v => SetShape(s, v), home = () => { Free(s); return s.mesh != null ? s.mesh.GetBlendShapeWeight(s.index) * 0.01f : 0f; }
        };

        internal static void Free(Shape s) {
            if (s.on && s.mesh != null) s.mesh.SetBlendShapeWeight(s.index, s.under);
            s.on = false;
            s.value = 0f;
        }

        // Lugar ----------------------------------------------------------------------------

        public void Center() {
            if (!Present) return;
            At = Vector3.zero;
            Turn = 0f;
        }

        /// <summary>Para o lugar em que o usuário está, virada como ele; ele fica ao lado.</summary>
        public void Bring() {
            if (!Present) return;
            var goal = Local(_walk.Body.Position);
            At = new Vector3(Mathf.Clamp(goal.x, Place[0].min, Place[0].max), Mathf.Clamp(goal.y, 0f, Place[2].max), Mathf.Clamp(goal.z, Place[1].min, Place[1].max));
            Body.rotation = Quaternion.Euler(0f, _walk.View.Yaw, 0f);
            _walk.MakeWay(Body.position);
        }

        public void FaceYou() => FaceTo(_walk.Body.Position);
        public void FaceCamera() => FaceTo(Camera.Position);

        private void FaceTo(Vector3 to) {
            if (!Present) return;
            to -= Body.position;
            to.y = 0f;
            if (to.magnitude < 0.05f) return;
            Body.rotation = Quaternion.LookRotation(to);
            Camera.Regroup();
        }

        /// <summary>Os mesmos ajustes de osso do modo B, por cima da pose da cópia.</summary>
        public void Bones() {
            if (!Present) return;
            _session.Bones.Target = Copy;
            _session.Bones.On = true;
        }

        /// <summary>O menu R passa a controlar roupas e cores da cópia, ou volta para você.</summary>
        public void Menu() { if (Present) FixedCopies.Select(FixedCopies.Selected == Copy ? null : Copy); }
        public bool HasMenu => Present && FixedCopies.Selected == Copy;

        /// <summary>Para onde a cópia olha, em graus.</summary>
        internal float Facing => Body.eulerAngles.y;
        /// <summary>Onde a luz do estúdio mira: o meio do elenco.</summary>
        internal Vector3? Stand => Present && Lit ? _cast.Aggregate(Vector3.zero, (sum, c) => sum + (c.Present ? c.Body.position : Body.position)) / _cast.Count : (Vector3?)null;

        // Quadro ---------------------------------------------------------------------------

        internal void Tick(float dt) {
            if (_cast.Exists(c => !c.Present)) Gone();
            if (_later.Count > 0) RunLater();
            Rescale();
            Resize();
            _painter?.Tick();
            Develop(dt);
            Flow(dt);
            Shelters();
            Camera.Tick(dt);
        }

        public void Dispose() {
            // Parar o teste dentro do estúdio também é sair dele.
            if (Studio.Inside) Leave(); else RemoveAll();
            OpenMixes = null;
            Studio.Measure = null;
            DropPictures();
            Camera.Dispose();
            DropSeals();
            _sculptor?.Dispose();
            foreach (var c in _baked.Values) Object.DestroyImmediate(c);
            foreach (var c in _varied) Object.DestroyImmediate(c.clip);
            foreach (var c in _handClips.Values) Object.DestroyImmediate(c);
        }
    }
}
