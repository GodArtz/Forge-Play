using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// A tela grande do mapa, o painel embaixo dela e as luzes que seguem a música.
    /// As luzes usam a mesma leitura do AudioLink que o painel mostra; não há outra análise.
    /// </summary>
    internal sealed partial class MediaStage : IDisposable {
        internal const float PageWidth = 1920f, CoverHeight = 1080f;
        private const float PanelHeight = 416f, PageHeight = CoverHeight + PanelHeight;
        private const float ScreenWidth = 6f, ScreenHeight = ScreenWidth * CoverHeight / PageWidth, PanelTall = ScreenWidth * PanelHeight / PageWidth;
        // O pé levanta a tela: a dica da mira não cobre os controles.
        private const float Foot = 0.26f, PanelAt = Foot + PanelTall * 0.5f, ScreenAt = Foot + PanelTall + 0.05f + ScreenHeight * 0.5f, BarTall = ScreenHeight + PanelTall;
        private const float SkipSeconds = 10f, NearScale = 0.55f;
        // Com um vídeo tocando, os controles apagam depois deste tempo sem ninguém mexer. Só um clique os traz de volta.
        private const float RestAfter = 5f;

        private static readonly Color Red = WallPage.Red, Dim = WallPage.Dim;
        // Graves, médios-graves, médios-agudos e agudos.
        private static readonly Color[] BandColors = { Red, new Color(1f, 0.5f, 0.16f), new Color(1f, 0.32f, 0.55f), new Color(0.8f, 0.9f, 1f) };

        private readonly PlaySession _session;
        // O da fila escolhida: muda quando se troca de fonte.
        private MediaPlayer _media => _session.Media;
        private readonly WallPage _page;
        /// <summary>Os painéis no mapa, que os espelhos podem esconder.</summary>
        internal List<GameObject> Panels => _page.Parts;
        /// <summary>Uma das telas do player. Todas mostram a mesma página e o mesmo vídeo: o que se faz numa acontece em todas.</summary>
        internal sealed class Face {
            public Transform stand;
            internal Transform picture, shop;
                        internal Renderer seen, cover, shopSeen, panel;
            internal Material image;
            internal readonly List<Material> paints = new List<Material>();

            public bool On => stand.gameObject.activeInHierarchy;
            public void Show(bool on) { if (stand.gameObject.activeSelf != on) stand.gameObject.SetActive(on); }

            /// <summary>O brilho da tela no escuro.</summary>
            public void Bright(float power) { foreach (var p in paints) p.SetFloat("_Power", power); }
        }

        // A primeira é a grande do palco. As outras vêm e vão com os lugares.
        private readonly List<Face> _faces = new List<Face>();
        private readonly Face _main;
        private readonly Transform _stand, _lights;
        private readonly Vector3 _homeAt;
        private readonly Quaternion _homeTurn;
        private readonly bool _hasHome;
        private readonly GameObject _bandLights;
        private readonly List<Transform> _bars = new List<Transform>();
        private readonly Material[] _glow = new Material[4];
        private readonly float[] _level = new float[4];
        private readonly List<Object> _made = new List<Object>();
        private readonly VisualElement _coverBox, _coverImage, _load, _loadBox, _film, _bar, _thin, _controls, _trouble, _at, _volume, _captionBox, _qualityBox, _paceBox, _copy, _skipAd, _field;
        private readonly Label _cover, _coverNote, _coverBlank, _title, _note, _clock, _once, _link, _listName;
        private readonly MenuGlyph _playGlyph, _pauseGlyph, _repeat, _mute, _lamp;
        private readonly LogoView _logo;
        private readonly MediaList _list;
        // O link que está sendo escrito, e um aviso que aparece no lugar dele.
        private bool _writing;
        private string _written = "", _told;
        private float _toldUntil;
        private bool _toldBad;
        private float _awake;
        private bool _waking;
        private Vector3 _aimedAt;

        /// <summary>A fila está na frente do vídeo.</summary>
        internal bool Browsing { get; private set; }
        /// <summary>Todas as telas montadas agora, para os testes.</summary>
        internal IReadOnlyList<Face> Faces => _faces;
        internal WallPage Page => _page;
        /// <summary>Os controles apagaram para não distrair do vídeo.</summary>
        internal bool Resting { get; private set; }

        /// <summary>O jogador está escrevendo: nenhuma tecla pode mexer no avatar.</summary>
        public bool Typing => _writing;
        public bool Visible => _stand.gameObject.activeSelf;
        internal Transform Stand => _stand;
        internal Transform Lights => _lights;
        /// <summary>Perto do avatar em vez do lugar dela na sala.</summary>
        public bool Near { get; private set; }

        /// <param name="room">A sala de teste, ou null na cena do usuário: aí a tela só aparece quando é chamada.</param>
        public MediaStage(PlaySession session, Transform parent, Transform room) {
            _session = session;
            _hasHome = room != null;
            _stand = new GameObject("Tela do mapa").transform;
            _stand.SetParent(parent, false);
            if (_hasHome) _stand.SetPositionAndRotation(room.TransformPoint(TestRoom.Stage), room.rotation * Quaternion.Euler(0f, -90f, 0f));
            _homeAt = _stand.position;
            _homeTurn = _stand.rotation;

            _page = new WallPage(parent, "Painel de mídia", PageWidth, PageHeight) { Viewer = session.Avatar.transform };

            var dark = Lit(new Color(0.05f, 0.05f, 0.06f));
            Box(_stand, "Fundo", new Vector3(0f, (ScreenAt + ScreenHeight * 0.5f + 0.1f) * 0.5f, 0.07f), new Vector3(ScreenWidth + 0.24f, ScreenAt + ScreenHeight * 0.5f + 0.1f, 0.1f), dark, true);
            _faces.Add(_main = Make(_stand));
            if (_hasHome) {
                // Outra, menor, na área de movimento: quem está lá não precisa atravessar o mapa.
                var far = Put(room, TestRoom.Second, Quaternion.Euler(0f, TestRoom.SecondYaw, 0f), 3f);
                far.Bright(1f);
                var tall = (ScreenAt + ScreenHeight * 0.5f + 0.1f);
                Box(far.stand, "Fundo", new Vector3(0f, tall * 0.5f, 0.07f), new Vector3(ScreenWidth + 0.24f, tall, 0.1f), dark, true);
            }

            for (var i = 0; i < 4; i++) {
                _glow[i] = Lit(new Color(0.03f, 0.03f, 0.035f));
                _glow[i].EnableKeyword("_EMISSION");
                _glow[i].globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            _bandLights = new GameObject("Barras");
            _bandLights.transform.SetParent(_stand, false);
            foreach (var side in new[] { -1f, 1f }) {
                // Agudos: traço fino nas laterais da tela. As barras: uma por banda, dos graves junto à tela para fora.
                Box(_bandLights.transform, "Agudos", new Vector3(side * (ScreenWidth * 0.5f + 0.07f), ScreenAt, 0f), new Vector3(0.05f, ScreenHeight, 0.04f), _glow[3], false);
                for (var i = 0; i < 4; i++) _bars.Add(Box(_bandLights.transform, SoundLink.BandNames[i], new Vector3(side * (ScreenWidth * 0.5f + 0.45f + i * 0.36f), 0f, 0.05f), new Vector3(0.22f, 0.02f, 0.06f), _glow[i], false));
            }

            _lights = new GameObject("Luzes da música").transform;
            _lights.SetParent(parent, false);
            if (_hasHome) {
                _lights.SetPositionAndRotation(room.position, room.rotation);
                for (var i = 0; i < 4; i++) {
                    var turn = Quaternion.Euler(0f, i * 90f, 0f);
                    Box(_lights, "Rodapé", turn * new Vector3(0f, 0.09f, TestRoom.Half - 0.13f), new Vector3(TestRoom.Half * 2f - 0.3f, 0.1f, 0.04f), _glow[0], false).localRotation = turn;
                }
                // Da entrada até o palco.
                var way = TestRoom.Stage * 0.6f;
                var along = Quaternion.LookRotation(way);
                foreach (var side in new[] { -1f, 1f }) Box(_lights, "Caminho", way * 0.62f + Vector3.up * 0.004f + along * new Vector3(side * 1.2f, 0f, 0f), new Vector3(0.05f, 0.008f, way.magnitude), _glow[1], false).localRotation = along;
            }
            _stand.gameObject.SetActive(_hasHome);

            // A capa: o que a tela mostra quando não há imagem, como numa música ou enquanto abre.
            var root = _page.Root;
            _coverBox = WallPage.Area(root, 0f, 0f, PageWidth, CoverHeight, new Color(0.035f, 0.02f, 0.025f));
            _coverImage = WallPage.Area(_coverBox, 592f, 110f, 736f, 414f, new Color(1f, 1f, 1f, 0.05f));
            ScreenUi.Round(_coverImage, 18f);
            _coverImage.style.overflow = Overflow.Hidden;
            _coverImage.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            _coverImage.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            _coverImage.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            _coverBlank = WallPage.Put(_coverImage, ScreenUi.Text("", 72f, FontStyle.Bold), 0f, 0f, 736f, 414f);
            _coverBlank.style.color = Red;
            _logo = WallPage.Put(_coverBox, new LogoView(460f), 730f, 80f, 460f, 460f);
            _cover = WallPage.Put(_coverBox, ScreenUi.Text("", 66f, FontStyle.Bold), 120f, 560f, PageWidth - 240f, 170f);
            _cover.style.overflow = Overflow.Hidden;
            _coverNote = WallPage.Put(_coverBox, ScreenUi.Text("", 40f), 180f, 750f, PageWidth - 360f, 130f);
            _coverNote.style.color = Dim;
            _loadBox = WallPage.Area(_coverBox, 460f, 910f, 1000f, 14f, new Color(1f, 1f, 1f, 0.14f));
            ScreenUi.Round(_loadBox, 7f);
            _load = WallPage.Area(_loadBox, 0f, 0f, 0f, 14f, Red);
            ScreenUi.Round(_load, 7f);
            // Só para a mira: um clique no vídeo pausa ou segue.
            _film = WallPage.Area(root, 0f, 0f, PageWidth, CoverHeight, Color.clear);
            _page.Add(_film, "Clique para pausar ou seguir", () => _media.Toggle()).rest = () => Color.clear;
            _list = new MediaList(_page, _media, () => Browsing = false);

            var panel = WallPage.Area(root, 0f, CoverHeight, PageWidth, PanelHeight, new Color(0.075f, 0.07f, 0.08f));
            var thin = WallPage.Area(panel, 0f, 0f, PageWidth, 6f, new Color(1f, 1f, 1f, 0.08f));
            _thin = WallPage.Area(thin, 0f, 0f, 0f, 6f, Red);
            _bar = WallPage.Area(panel, 0f, 0f, PageWidth, PanelHeight, Color.clear);
            _bar.style.transitionProperty = new List<StylePropertyName> { "opacity" };
            _bar.style.transitionDuration = new List<TimeValue> { new TimeValue(350, TimeUnit.Millisecond) };

            // A barra do link: sempre à mão, sem tapar o vídeo.
            _field = WallPage.Area(_bar, 40f, 18f, 810f, 76f, Field);
            ScreenUi.Round(_field, 12f);
            _link = WallPage.Line(_field, "", 32f, 24f, 0f, 762f, 76f);
            _page.Add(_field, "Clique para escrever ou colar o link de um vídeo", Write).rest = () => _writing ? new Color(0.25f, 0.06f, 0.06f, 0.9f) : Field;
            var t = 870f;
            _page.Button(_bar, ref t, "Colar e tocar", "Tocar já o link que você copiou, ou o que está escrito na barra", () => Use(true), 18f, 270f, 76f, 32f, () => _writing && _written != "");
            _page.Button(_bar, ref t, "Pôr na fila", "Guardar o link para depois. O que toca continua", () => Use(false), 18f, 240f, 76f, 32f);
            _listName = _page.Button(_bar, ref t, "Fila", "Ver o que vem depois, trocar a ordem e tirar da fila", () => { Browsing = !Browsing; _list.Open(); }, 18f, 260f, 76f, 32f, () => Browsing);
            _page.Button(_bar, ref t, "Local", "Liga ou desliga o player neste computador. Desligado, nada dele roda em segundo plano, nem o AudioLink. Ligar volta ao mesmo ponto", () => _media.Power(!_media.On), 18f, 180f, 76f, 32f, () => _media.On);

            _title = WallPage.Line(_bar, "", 42f, 40f, 98f, 1420f, 56f, FontStyle.Bold);
            _clock = WallPage.Line(_bar, "", 38f, 1470f, 98f, 410f, 56f);
            _clock.style.unityTextAlign = TextAnchor.MiddleRight;
            _note = WallPage.Line(_bar, "", 28f, 40f, 150f, 1840f, 40f);

            // O player em cima, as escolhas do vídeo embaixo. Nada disso passa por cima da imagem.
            const float Under = 336f;
            _controls = WallPage.Area(_bar, 0f, 0f, PageWidth, PanelHeight, Color.clear);
            _at = _page.Slide(_controls, 40f, 188f, 1840f, "Arraste para outro ponto", (v, done) => { if (done) _media.Seek(v * _media.Length); }, way => _media.Skip(way * SkipSeconds));
            var x = 40f;
            Key(ref x, Glyph.Left, "Anterior", () => _media.Previous());
            _page.Button(_controls, ref x, "−10", "Voltar 10 segundos", () => _media.Skip(-SkipSeconds), Row, KeyWide, KeyTall, 32f);
            x += KeyGap - 20f;
            _playGlyph = Key(ref x, Glyph.Play, "Tocar ou pausar", () => _media.Toggle(), () => Red);
            _pauseGlyph = new MenuGlyph(Glyph.Pause);
            WallPage.Fill(_playGlyph.parent, _pauseGlyph);
            Middle(_pauseGlyph);
            _page.Button(_controls, ref x, "+10", "Avançar 10 segundos", () => _media.Skip(SkipSeconds), Row, KeyWide, KeyTall, 32f);
            x += KeyGap - 20f;
            Key(ref x, Glyph.Right, "Próxima", () => _media.Next());
            _mute = Key(ref x, Glyph.Volume, "Mudo, só para você: a análise continua", () => MediaQueue.Muted = !MediaQueue.Muted);
            _volume = _page.Slide(_controls, x + 6f, Row + 16f, 260f, "Volume de escuta. A roda também muda", (v, _) => { MediaQueue.Volume = v; MediaQueue.Muted = false; }, way => { MediaQueue.Volume += way * 0.05f; MediaQueue.Muted = false; });
            x += 290f;
            _repeat = Key(ref x, Glyph.Loop, "Repetir: não, a fila ou só esta", () => MediaQueue.Repeat = (MediaRepeat)(((int)MediaQueue.Repeat + 1) % 3));
            _once = WallPage.Put(_repeat.parent, ScreenUi.Text("1", 28f, FontStyle.Bold), 68f, 2f, 24f, 32f);
            _lamp = Key(ref x, Glyph.Bars, "Luzes do mapa", () => MediaQueue.MapLights = !MediaQueue.MapLights);
            x = 1640f;
            var copyAt = x;
            _copy = _page.Button(_controls, ref x, "Copiar link", "Copiar o link do que está na tela, com o ponto em que está quando é do YouTube", Copy, Row, 240f, KeyTall, 30f).parent;
            x = copyAt;
            _skipAd = _page.Button(_controls, ref x, "Pular anúncio", "Aperta o botão de pular do YouTube", () => _media.Web?.SkipAd(), Row, 240f, KeyTall, 30f).parent;

            _captionBox = Choices("Legendas", "Legendas neste idioma, se o vídeo tiver. O vídeo reabre no mesmo ponto", 40f, Under, 560f, 160f, MediaQueue.CaptionList.Length, i => MediaQueue.CaptionList[i].name, i => MediaQueue.Captions = i, i => MediaQueue.Captions == i);
            _qualityBox = Choices("Qualidade", "Tamanho da imagem que o Forge mostra; mais linhas pesam mais. O YouTube escolhe a dele por esse tamanho e pela sua internet", 620f, Under, 440f, 166f, Lines.Length, i => Lines[i].ToString(), i => MediaQueue.Quality = Lines[i], i => MediaQueue.Quality == Lines[i]);
            _paceBox = Choices("Velocidade", "Velocidade do vídeo", 1080f, Under, 800f, 186f, Paces.Length, i => Paces[i].ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + "x", i => _media.Pace = Paces[i], i => Mathf.Abs(_media.Pace - Paces[i]) < 0.01f);

            // Falhou, ou está demorando: o que dá para fazer.
            _trouble = WallPage.Area(_bar, 0f, 0f, PageWidth, PanelHeight, Color.clear);
            x = 40f;
            _page.Button(_trouble, ref x, "Tentar de novo", "Abrir de novo", () => _media.Retry(), Row, 360f, 98f, 34f, () => true);
            _page.Button(_trouble, ref x, "Próxima", "Pular para a próxima da fila", () => _media.Next(), Row, 220f, 98f, 34f);
            LocalButtons(ref x);
        }

        // Botões de uma cópia particular, se ela tiver algum.
        partial void LocalButtons(ref float x);
        partial void LocalDraw(bool failed);

        // As telas --------------------------------------------------------------------

        private Face Make(Transform stand) {
            var f = new Face { stand = stand };
            f.cover = _page.Show(stand, "Capa", new Rect(0f, 0f, PageWidth, CoverHeight), new Vector3(0f, ScreenAt, 0f), new Vector2(ScreenWidth, ScreenHeight), true).GetComponent<Renderer>();
            f.panel = _page.Show(stand, "Painel", new Rect(0f, CoverHeight, PageWidth, PanelHeight), new Vector3(0f, PanelAt, 0f), new Vector2(ScreenWidth, PanelTall), true).GetComponent<Renderer>();
            f.image = new Material(Shader.Find("Unlit/Texture"));
            _made.Add(f.image);
            f.picture = WallPage.Quad(stand, "Vídeo", new Vector3(0f, ScreenAt, -0.01f), new Vector2(ScreenWidth, ScreenHeight), f.image);
            f.seen = f.picture.GetComponent<Renderer>();
            f.picture.gameObject.SetActive(false);
            // A fila fica na frente do vídeo e só existe para a mira enquanto está aberta.
            f.shop = _page.Show(stand, "Fila", new Rect(0f, 0f, PageWidth, CoverHeight), new Vector3(0f, ScreenAt, -0.02f), new Vector2(ScreenWidth, ScreenHeight), true);
            f.shopSeen = f.shop.GetComponent<Renderer>();
            f.shop.gameObject.SetActive(false);
            return f;
        }

        /// <summary>Quanto a tela sobe do meio da imagem.</summary>
        internal static float Reach(float width) => ScreenHeight * 0.5f * width / ScreenWidth;

        /// <summary>Mais uma tela do mesmo player. Nada novo é aberto nem desenhado de novo: é a mesma página e o mesmo vídeo.</summary>
        /// <param name="at">O meio da imagem.</param>
        internal Face Put(Transform parent, Vector3 at, Quaternion turn, float width) {
            var stand = new GameObject("Tela do player").transform;
            stand.SetParent(parent, false);
            stand.localRotation = turn;
            stand.localScale = Vector3.one * (width / ScreenWidth);
            stand.localPosition = at + Vector3.down * (ScreenAt * width / ScreenWidth);
            var f = Make(stand);
            var paper = Shader.Find("Hidden/GodArtz/Forge/Paper");
            foreach (var r in new[] { f.cover, f.panel, f.seen, f.shopSeen }) {
                r.sharedMaterial.shader = paper;
                f.paints.Add(r.sharedMaterial);
            }
            _faces.Add(f);
            return f;
        }

        /// <summary>O lugar desta tela foi desmontado.</summary>
        internal void Take(Face f) {
            if (!_faces.Remove(f)) return;
            foreach (var r in new[] { f.cover, f.panel, f.shopSeen }) _page.Drop(r.transform);
            _made.Remove(f.image);
            Object.Destroy(f.image);
            if (f.stand != null) Object.Destroy(f.stand.gameObject);
        }

        /// <summary>Aparece mesmo para alguma câmera: o que o quarto escondeu do mapa não conta.</summary>
        private static bool Shown(Renderer r) => r.isVisible && !r.forceRenderingOff && r.gameObject.activeInHierarchy;

        private bool Any(Func<Face, bool> what) {
            foreach (var f in _faces) if (f.On && what(f)) return true;
            return false;
        }

        private static readonly int[] Lines = { 480, 720, 1080 };
        private static readonly float[] Paces = { 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f };
        private const float KeyWide = 96f, KeyTall = 84f, KeyGap = 14f, Row = 240f;
        private static void Middle(MenuGlyph g) { g.style.left = (KeyWide - 56f) * 0.5f; g.style.top = (KeyTall - 56f) * 0.5f; }

        private MenuGlyph Key(ref float x, Glyph icon, string hint, Action click, Func<Color> rest = null) {
            var at = x;
            var g = _page.Button(_controls, ref at, icon, hint, click, Row, rest);
            g.parent.style.width = KeyWide;
            g.parent.style.height = KeyTall;
            Middle(g);
            x += KeyWide + KeyGap;
            return g;
        }

        /// <summary>Uma caixa com nome e as opções lado a lado: um clique escolhe.</summary>
        private VisualElement Choices(string name, string hint, float x, float y, float width, float lead, int count, Func<int, string> text, Action<int> pick, Func<int, bool> on) {
            var box = WallPage.Area(_controls, x, y, width, 66f, new Color(0f, 0f, 0f, 0.45f));
            ScreenUi.Round(box, 14f);
            WallPage.Line(box, name, 27f, 18f, 0f, lead, 66f, FontStyle.Bold).style.color = Dim;
            var each = (width - lead - 18f - 8f * count) / count;
            var at = lead + 10f;
            for (var i = 0; i < count; i++) {
                var k = i;
                _page.Button(box, ref at, text(i), hint, () => pick(k), 8f, each, 50f, 27f, () => on(k));
                at -= 12f;
            }
            return box;
        }

        private static readonly Color Field = new Color(0f, 0f, 0f, 0.6f);

        private void Say(string text, bool bad = false) { (_told, _toldBad) = (text, bad); _toldUntil = Time.unscaledTime + 4f; }

        private void Write() {
            _writing = true;
            _written = "";
            _toldUntil = 0f;
        }

        /// <summary>O link escrito na barra ou, sem nada escrito, o copiado. Toca já ou vai para a fila.</summary>
        private void Use(bool play) {
            var text = _writing && _written.Trim() != "" ? _written : GUIUtility.systemCopyBuffer;
            _writing = false;
            var why = MediaQueue.Paste(text, play);
            Say(why ?? (play ? "Abrindo o link" : "Está na fila"), why != null);
            if (why == null && play) Browsing = false;
        }

        private void Copy() {
            if (_media.Item is not { IsLink: true } i) return;
            var at = (int)_media.Time;
            GUIUtility.systemCopyBuffer = i.Id == null ? i.at : YouTube.Page(i.Id) + (at > 1 ? "&t=" + at + "s" : "");
            Say("Link copiado");
        }

        private Material Lit(Color c) {
            var m = new Material(Shader.Find("Standard")) { color = c };
            m.SetFloat("_Glossiness", 0.1f);
            _made.Add(m);
            return m;
        }

        private static Transform Box(Transform parent, string name, Vector3 at, Vector3 size, Material paint, bool solid) {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            // Os detalhes de luz não podem prender o pé nem a câmera.
            if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = paint;
            r.shadowCastingMode = solid ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>Traz a tela para a frente de quem anda, ou devolve ao lugar.</summary>
        public void Bring(Vector3 feet, float yaw) {
            if (Near) {
                Near = false;
                _stand.SetPositionAndRotation(_homeAt, _homeTurn);
                _stand.localScale = Vector3.one;
                _stand.gameObject.SetActive(_hasHome);
                return;
            }
            Near = true;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            _stand.SetPositionAndRotation(feet + turn * Vector3.forward * 4f, turn);
            _stand.localScale = Vector3.one * NearScale;
            _stand.gameObject.SetActive(true);
        }

        /// <summary>Teclado enquanto se escreve o link. Enter toca, Esc desiste.</summary>
        public void Type(in PlayInput input) {
            _awake = Time.unscaledTime;
            if (input.escape) { _writing = false; return; }
            if (input.paste) _written += GUIUtility.systemCopyBuffer.Trim();
            foreach (var c in input.typed ?? "") {
                if (c == '\b') { if (_written.Length > 0) _written = _written.Substring(0, _written.Length - 1); }
                else if (c == '\n' || c == '\r') { if (_written.Trim() == "") _writing = false; else Use(true); return; }
                else if (!char.IsControl(c)) _written += c;
            }
        }

        /// <summary>Mira no painel. Devolve a dica do que está na mira, ou null se a mira está fora dele.</summary>
        /// <param name="use">O botão foi apertado neste quadro.</param>
        public string Aim(Ray ray, bool use, bool hold, ref float wheel) {
            if (Resting) {
                // Passar a mira não acende nada. O primeiro clique só acende: não pausa, não rola e não chega ao vídeo.
                if (!Any(f => _page.Meets(ray, f.cover.transform, out _) || _page.Meets(ray, f.panel.transform, out _))) return null;
                wheel = 0f;
                if (use) { _awake = Time.unscaledTime; Resting = false; _waking = true; _bar.style.opacity = 1f; }
                return "";
            }
            if (_waking) { if (hold) return ""; _waking = false; }
            var rolled = wheel != 0f;
            var hint = _page.Aim(ray, use, hold, ref wheel);
            // Parado em cima da imagem não conta como mexer; nos controles, a mira andando conta.
            if (hint != null && (use || hold || rolled || !_page.Hovering(_film) && Vector3.Angle(ray.direction, _aimedAt) > 0.15f)) _awake = Time.unscaledTime;
            _aimedAt = ray.direction;
            return hint == "" ? "Painel de mídia" : hint;
        }

        public bool Holding => _page.Holding;

        public void Tick(float dt) {
            var due = _page.Tick() || Typing;
            Light(dt);
            if (!Visible && _faces.Count == 1) {
                _page.Rest(true);
                return;
            }
            var picture = _media.Picture;
            foreach (var f in _faces) Picture(f, picture);
            foreach (var f in _faces) if (f.shop.gameObject.activeSelf != Browsing) { f.shop.gameObject.SetActive(Browsing); due = true; }
            // Fora da vista nada é escrito.
            var seen = Any(f => Shown(f.cover) || Shown(f.panel) || Shown(f.seen) || Shown(f.shopSeen));
            _page.Rest(!seen);
            if (!due || !seen) return;
            _list.Paint(Browsing);

            var opening = _media.Opening;
            var item = _media.Item;
            var failed = _media.State == MediaState.Failed;
            var stuck = failed || _media.Slow;
            var playing = _media.State == MediaState.Playing;
            WallPage.Show(_coverBox, !Browsing && picture == null);
            WallPage.Show(_film, !Browsing && picture != null);
            if (picture == null && !Browsing) {
                WallPage.Set(_cover, !_media.On ? "Player desligado" : _media.Title != "" ? _media.Title : opening ? "Abrindo a playlist" : "Cole o link de um vídeo");
                WallPage.Set(_coverNote, !_media.On ? "Nada dele roda agora. Local liga e volta ao mesmo ponto" : _media.Problem ?? (item == null && !opening ? MediaQueue.Accepts : opening || item == null ? _media.Status : item.About + " · " + _media.Status));
                WallPage.Show(_loadBox, opening);
                WallPage.Wide(_load, _media.Progress);
                // Enquanto abre, e quando não há capa, quem aparece é o símbolo.
                var blank = opening || item == null || !_media.On;
                var art = blank ? null : YouTube.Thumb(item);
                WallPage.Show(_logo, blank);
                WallPage.Show(_coverImage, !blank);
                if (opening) _logo.Load(_media.Progress); else if (blank) _logo.Light();
                if (_coverImage.style.backgroundImage.value.texture != art) _coverImage.style.backgroundImage = art;
                WallPage.Show(_coverBlank, art == null);
                WallPage.Set(_coverBlank, blank ? "" : MediaList.Badge(item));
            }

            // Com o vídeo na tela e ninguém mirando nela, sobra só um fio com o tempo. O botão de pular o anúncio traz a barra de volta.
            var ad = _media.Web is { CanSkipAd: true };
            Resting = !ad && playing && picture != null && !Browsing && !Typing && !Holding && Time.unscaledTime - _awake > RestAfter;
            _bar.style.opacity = Resting ? 0f : 1f;
            var part = _page.Dragging(_at, out var seek) ? seek : _media.Length > 0f ? _media.Time / _media.Length : 0f;
            WallPage.Wide(_thin, opening ? _media.Progress : part);
            if (Resting) return;

            var told = Time.unscaledTime < _toldUntil;
            WallPage.Set(_link, told ? _told : _writing ? _written + (Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? "|" : "") : "Cole aqui o link de um vídeo");
            // Um link comprido mostra o fim, que é onde se escreve.
            _link.style.unityTextAlign = _writing && !told && _written.Length > 45 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            _link.style.color = told ? _toldBad ? Bad : Color.white : _writing ? Color.white : Dim;
            WallPage.Set(_listName, "Fila (" + MediaQueue.Items.Count + ")");
            WallPage.Set(_title, _media.Title != "" ? _media.Title : opening ? "Abrindo a playlist" : "Nada na fila");
            WallPage.Set(_clock, _media.Length > 0f ? _media.Clock : "");
            WallPage.Set(_note, _media.Problem ?? _media.Note ?? About(item));
            // Um motivo longo diminui em vez de ser cortado.
            _note.style.fontSize = _note.text.Length > 125 ? 22f : 28f;
            _note.style.color = failed ? Bad : Dim;
            WallPage.Show(_trouble, stuck);
            WallPage.Show(_controls, !stuck);
            LocalDraw(failed);
            WallPage.Show(_skipAd, ad);
            var tube = item?.Id != null;
            WallPage.Show(_captionBox, tube);
            WallPage.Show(_paceBox, tube);
            WallPage.Show(_qualityBox, item is { OnSite: true });
            _qualityBox.style.left = tube ? 620f : 40f;
            WallPage.Show(_copy, !ad && item is { IsLink: true });

            WallPage.Show(_playGlyph, !playing);
            WallPage.Show(_pauseGlyph, playing);
            _repeat.Tint = MediaQueue.Repeat == MediaRepeat.Off ? Dim : Red;
            WallPage.Show(_once, MediaQueue.Repeat == MediaRepeat.One);
            _mute.Slash = MediaQueue.Muted;
            _lamp.Tint = MediaQueue.MapLights ? Red : Dim;
            WallPage.Wide(_at, part);
            WallPage.Wide(_volume, MediaQueue.Volume);
        }

        private static readonly Color Bad = new Color(1f, 0.55f, 0.5f);

        /// <summary>O vídeo numa das telas. Fechada ou fora da vista, ela não pede imagem nova.</summary>
        private void Picture(Face f, Texture picture) {
            if (!f.On) return;
            var on = picture != null;
            if (f.picture.gameObject.activeSelf != on) f.picture.gameObject.SetActive(on);
            if (!on) return;
            // Com a fila na frente ninguém vê o vídeo: a imagem descansa e o som segue.
            if (Shown(f.seen) && !Browsing) _media.Seen();
            // O vídeo inteiro, sem esticar; as sobras mostram o fundo.
            var crop = _media.Crop;
            float wide = picture.width * crop.width, tall = picture.height * crop.height, fit = Mathf.Min(ScreenWidth / wide, ScreenHeight / tall);
            f.picture.localScale = new Vector3(wide * fit, tall * fit, 1f);
            f.image.mainTexture = picture;
            f.image.mainTextureScale = crop.size;
            f.image.mainTextureOffset = crop.position;
        }

        private string About(MediaItem item) {
            if (item == null) return MediaQueue.Accepts;
            var tall = _media.Web?.Page?.tall ?? 0;
            var next = MediaQueue.Index + 1 < MediaQueue.Items.Count ? " · A seguir: " + MediaQueue.Items[MediaQueue.Index + 1].Name : "";
            return (string.IsNullOrEmpty(item.channel) ? item.IsLink ? WebSites.Of(item.at) : "Arquivo deste computador" : item.channel) + " · " + _media.Status + (tall > 0 ? $" · {tall}p" : "") + next;
        }

        private void Light(float dt) {
            var on = MediaQueue.MapLights && _media.On;
            if (_lights.gameObject.activeSelf != on) _lights.gameObject.SetActive(on);
            if (_bandLights.activeSelf != on) _bandLights.SetActive(on);
            if (!on) return;
            // De quase na hora até meio segundo para alcançar o valor.
            var follow = 1f - Mathf.Exp(-dt / Mathf.Lerp(0.015f, 0.5f, MediaQueue.Smooth));
            for (var i = 0; i < 4; i++) {
                _level[i] = Mathf.Lerp(_level[i], _media.Link.Bands[i], follow);
                var shown = Mathf.Min(_level[i] * MediaQueue.Glow, MediaQueue.Limit);
                _glow[i].SetColor("_EmissionColor", BandColors[i] * shown);
                for (var b = i; b < _bars.Count; b += 4) {
                    var tall = Mathf.Max(0.02f, shown * BarTall);
                    _bars[b].localScale = new Vector3(0.22f, tall, 0.06f);
                    _bars[b].localPosition = new Vector3(_bars[b].localPosition.x, 0.05f + tall * 0.5f, 0.05f);
                }
            }
        }

        public void Dispose() {
            _page.Dispose();
            foreach (var o in _made) if (o != null) Object.Destroy(o);
            if (_stand != null) Object.Destroy(_stand.gameObject);
            if (_lights != null) Object.Destroy(_lights.gameObject);
        }
    }
}
