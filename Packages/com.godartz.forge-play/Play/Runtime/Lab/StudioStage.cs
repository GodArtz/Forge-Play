using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// As telas do estúdio, lado a lado: a barra de assuntos, a foto ao vivo e uma gaveta por vez.
    /// A foto fica inteira à vista em qualquer assunto. Esta classe desenha a barra e os visuais, e cuida das outras.
    /// </summary>
    internal sealed class StudioStage : IDisposable {
        /// <summary>A largura do painel de céu, clima e luz, que é deitado.</summary>
        public const float Width = 2f, LeftTurn = 0f;
        /// <summary>O alto de todas as telas, a distância da foto e o meio dela, do centro da plataforma.</summary>
        public const float Top = 0.3f + PhotoStage.Tall, Far = 2.92f, PhotoX = -0.7f;
        public const float DrawerWide = 1.86f, DrawerTurn = 0f, RailWide = Rail * Unit;
        public static readonly Vector3 DrawerAt = new Vector3(1.56f, 0f, Far);
        // Com o espelho no lugar da foto, a gaveta dá lugar a ele.
        private static readonly Vector3 AsideAt = new Vector3(2.32f, 0f, 2.6f);
        private const float AsideTurn = 22f, PageWidth = 980f, Rail = 260f, Short = 1112f, PageHeight = 1272f, Head = 86f, Unit = DrawerWide / PageWidth, Side = 40f, RowsAt = 430f;

        private sealed class Subject {
            public string name, note;
            public Glyph glyph;
            public (string name, string note)[] subs;
        }

        private const int Ready = 0, Pose = 1, Face = 2, Shot = 3, Back = 4, Light = 5, Colors = 6, Icons = 7;
        private static readonly Subject[] Subjects = {
            new Subject { name = "Presets", glyph = Glyph.Stack, note = "Fotos inteiras num clique, prontas ou por palavras", subs = new[] { ("Presets", "Pose, rosto, câmera, fundo e moldura num clique"), ("Palavras", "Marque palavras como fofo, gótico ou cyber, e o Forge monta a foto"), ("Do avatar", "A foto no tom da roupa que ele está usando") } },
            new Subject { name = "Pose", glyph = Glyph.Person, note = "Pose, mãos, olhar, lugar, elenco e selo", subs = Array.Empty<(string, string)>() },
            new Subject { name = "Rosto", glyph = Glyph.Face, note = "Expressões, gestos e formas do rosto", subs = Array.Empty<(string, string)>() },
            new Subject { name = "Câmera", glyph = Glyph.Camera, note = "Girar, subir, aproximar, ir para o lado, lente e ângulos prontos", subs = new[] { ("Ajuste", "Sete barras, e o tamanho da foto"), ("Ângulos prontos", "De baixo, de cima, inclinado, de perto e outros") } },
            new Subject { name = "Fundos", glyph = Glyph.Picture, note = "Visuais, cenários e céus em volta do avatar", subs = new[] { ("Visuais", "Fundo, cor e luz"), ("Cenários", "Lugares em volta da plataforma, para fotos"), ("Céus", "Imagens que cercam e iluminam o avatar"), ("Ajustes", "Cores, fundo, peças de luz, partículas e giro"), ("Simples", "Fundo chapado, com formas ou traços") } },
            new Subject { name = "Luz", glyph = Glyph.Sun, note = "Luzes prontas, cada luz por si, céu e clima", subs = new[] { ("Prontas", "Luzes prontas, sem mudar o fundo"), ("Uma a uma", "Cor e força da principal, do preenchimento e do recorte"), ("Céu e clima", "O mesmo painel do Exterior: luzes vistas de cima, clima e combinações") } },
            new Subject { name = "Filtros", glyph = Glyph.Filter, note = "Cor da foto, desfoque, brilho, efeitos, contorno e filtros que somam", subs = new[] { ("Filtros", "Cor da foto inteira"), ("Desfoque", "Fundo macio, miniatura, zoom e movimento"), ("Brilho", "Véu, estrelas, risco de cinema e claridade"), ("Efeitos", "Vários ao mesmo tempo, cada um com a sua força"), ("Contorno", "Linha em volta de quem posa"), ("Somar", "Textura, desfoque e cor, um em cima do outro, na foto toda, no fundo ou no personagem") } },
            new Subject { name = "Ícones", glyph = Glyph.Sticker, note = "Ícones, molduras, textos e selos por cima da foto", subs = new[] { ("Ícones", "Adesivos, marcas, formas e selos"), ("Moldura", "Uma por vez"), ("Thumbnail", "Modelos, faixas, textos e selos"), ("Camadas", "A ordem, as cores e os ajustes da peça escolhida"), ("No rosto", "Blush, lágrimas, orelhas e as suas imagens, presos no rosto") } }
        };
        private static readonly string[] Tabs = { "Fundo", "Cores", "Efeitos", "Imagem", "Luzes", "Foto" };
        private static readonly string[] LightTabs = { "Principal", "Preench.", "Recorte" };

        private readonly WallPage _page;
        private readonly GameObject _stand, _rail, _head;
        private readonly Material _dark;
        private readonly Label _status, _spin, _turn, _three;
        private readonly VisualElement[] _tools = new VisualElement[Tabs.Length];
        private readonly WallRow[] _rows = new WallRow[5];
        private readonly VisualElement[] _samples = new VisualElement[Studio.TintNames.Length];
        private readonly VisualElement[] _shelves = new VisualElement[3];
        private readonly VisualElement _easy, _full, _looks, _adjust, _fine;
        private readonly VisualElement[] _heads = new VisualElement[Subjects.Length];
        private readonly int[] _subs = new int[Subjects.Length];
        private readonly PhotoDesk _desk;
        private readonly CameraPage _camera;
        private readonly WalkMode _walk;
        private readonly ThumbPage _thumb;
        private readonly MixPage _mixes;
        private readonly WordPage _words;
        private readonly ModelPage _model;
        private readonly PhotoStage _photo;
        private readonly GameObject _sky;
        private int _tab, _tint, _light, _subject = Pose;
        // Uma luz por vez pede as opções todas, sem mudar a escolha de quem usa o modo simples.
        private bool _wasFull, _deep, _shut, _aside;
        private bool Full => Studio.Full || _deep;
        private bool Model => _subject == Pose || _subject == Face;
        private bool Clouds => _subject == Light && _subs[Light] == 2;

        public bool Holding => _page.Holding || _photo.Page.Holding || _model.Wall.Holding;
        /// <summary>As telas daqui. Nenhuma sai nas fotos nem no espelho.</summary>
        internal IEnumerable<GameObject> Stands => new[] { _stand, _rail, _head, _sky, _photo.Stand, _model.Stand };
        /// <summary>O meio das telas.</summary>
        internal Vector3 Middle => (_rail.transform.position + _stand.transform.position) * 0.5f;
        /// <summary>Daqui, para onde olhar para ver a barra, a foto e a gaveta juntas.</summary>
        internal float Facing(Vector3 at) {
            float To(Vector3 p) => Mathf.Atan2(p.x - at.x, p.z - at.z) * Mathf.Rad2Deg;
            var from = To(_rail.transform.TransformPoint(-RailWide * 0.5f, 0f, 0f));
            return from + Mathf.DeltaAngle(from, To(_stand.transform.TransformPoint(DrawerWide * 0.5f, 0f, 0f))) * 0.5f;
        }
        /// <summary>E a que altura, para a foto caber inteira com olhos nesta altura do chão.</summary>
        internal float Raise(Vector3 at, float eye) {
            var to = Middle - at;
            var far = new Vector2(to.x, to.z).magnitude;
            float Up(float high) => Mathf.Atan2(high - eye, far) * Mathf.Rad2Deg;
            return -(Up(Top) + Up(Top - PhotoStage.Tall)) * 0.5f;
        }
        internal void OpenThumb() => Go(Icons, 2);
        internal void OpenMixes() => Go(Ready, 0);
        internal void OpenWords() => Go(Ready, 1);
        /// <summary>Abre um assunto da edição, pelo nome dele no menu.</summary>
        internal void OpenEdit(string topic) {
            for (var s = 0; s < Subjects.Length; s++)
                for (var i = 0; i < Subjects[s].subs.Length; i++) if (TopicOf(s, i) == topic) { Go(s, i); return; }
        }
        internal void Restart() {
            Array.Clear(_subs, 0, _subs.Length);
            Go(Pose);
            _photo.Restart();
        }
        /// <summary>Alguém está vendo a foto ao vivo.</summary>
        internal bool Seen(Camera eye) => _photo.Seen(eye);

        /// <param name="sky">O painel de céu, clima e luz do laboratório, que divide o lugar com este.</param>
        public StudioStage(WalkMode walk, Transform avatar, Transform parent, Transform room, GameObject sky) {
            _sky = sky;
            _walk = walk;
            _page = new WallPage(parent, "Gaveta do estúdio", PageWidth + Rail, PageHeight) { Viewer = avatar };
            _dark = new Material(Shader.Find("Standard")) { color = new Color(0.05f, 0.05f, 0.06f) };
            _dark.SetFloat("_Glossiness", 0.1f);
            const float tall = PageHeight * Unit, head = Head * Unit;
            _stand = Board(room, "Gaveta", DrawerAt + Vector3.up * (Top - tall * 0.5f), DrawerTurn, new Vector2(DrawerWide, tall), _dark);
            _page.Show(_stand.transform, "Página", new Rect(0f, 0f, PageWidth, PageHeight), Vector3.zero, new Vector2(DrawerWide, tall), true);
            // A barra acaba junto com a foto e começa mais embaixo: os atalhos do canto da tela não a tapam.
            const float low = Short * Unit;
            _rail = Board(room, "Barra de assuntos", new Vector3(-2.277f, Top - tall + low * 0.5f, Far), 0f, new Vector2(RailWide, low), _dark);
            _page.Show(_rail.transform, "Página", new Rect(PageWidth, 0f, Rail, Short), Vector3.zero, new Vector2(RailWide, low), true);
            // O painel do céu é o mesmo do laboratório: só as abas da gaveta ficam em cima dele.
            _head = Board(room, "Abas da gaveta", DrawerAt + Vector3.up * (Top - head * 0.5f), DrawerTurn, new Vector2(DrawerWide, head), _dark);
            _page.Show(_head.transform, "Página", new Rect(0f, 0f, PageWidth, Head), Vector3.zero, new Vector2(DrawerWide, head), true);

            WallPage.Area(_page.Root, 0f, 0f, PageWidth, PageHeight, WallPage.Back);
            var bar = WallPage.Area(_page.Root, PageWidth, 0f, Rail, PageHeight, WallPage.Back);
            for (var i = 0; i < Subjects.Length; i++) {
                var k = i;
                var s = Subjects[i];
                Entry(bar, i, s.name, s.glyph, s.note + ". Clique de novo para fechar", () => Click(k), () => _subject == k && !_shut);
                _heads[i] = WallPage.Area(_page.Root, 0f, 0f, PageWidth, Head, Color.clear);
                var n = s.subs.Length;
                var left = Side;
                for (var u = 0; u < n; u++) {
                    var j = u;
                    _page.Button(_heads[i], ref left, s.subs[u].name, s.subs[u].note, () => Go(k, j), 12f, (900f - 12f * (n - 1)) / n, 66f, n > 5 ? 26f : 30f, () => _subs[k] == j);
                    _page.Tab();
                    left -= 8f;
                }
            }
            Entry(bar, Subjects.Length, "Espelho", Glyph.Mirror, "Põe o espelho no lugar da foto. Clique de novo para a foto voltar", walk.ToggleRoomMirror, () => walk.RoomMirrorOn);
            // Longe do resto, para ninguém sair sem querer.
            WallPage.Area(bar, 24f, Short - 98f - 14f, Rail - 48f, 2f, new Color(1f, 1f, 1f, 0.18f));
            Entry(bar, Subjects.Length + 1, "Sair", Glyph.Home, "Sair do estúdio, de volta ao centro do mapa", () => walk.GoTo(0), null);

            var body = WallPage.Area(_page.Root, 0f, Head, PageWidth, PageHeight - Head, Color.clear);
            var root = _looks = WallPage.Area(body, 0f, 0f, PageWidth, PageHeight - Head, WallPage.Back);
            for (var i = 0; i < _shelves.Length; i++) _shelves[i] = WallPage.Area(root, 0f, 20f, 970f, 850f, Color.clear);
            _status = WallPage.Line(root, "", 26f, 30f, 1070f, 900f, 60f);
            _status.style.color = WallPage.Dim;

            for (var i = 0; i < Studio.Presets.Length; i++) {
                var k = i;
                var p = Studio.Presets[i];
                // Os cenários são poucos e ganham botões mais altos.
                var on = p.scene ? 1 : 0;
                var slot = p.scene ? i - Studio.Looks : i;
                float x = 30f + slot % 3 * 306f, y = slot / 3 * (p.scene ? 236f : 196f);
                var label = _page.Button(_shelves[on], ref x, p.name, p.note, () => Studio.Use(k), y, 290f, p.scene ? 220f : 180f, 30f, () => Studio.Using(k));
                label.style.top = p.scene ? 152f : 112f;
                label.style.height = 60f;
                // As três cores de cada uma, para escolher pelo olho.
                var sample = new StudioLook();
                p.build(sample);
                for (var c = 0; c < 3; c++) {
                    var tint = c == 0 ? sample.a : c == 1 ? sample.b : p.scene ? sample.sceneTint : sample.c;
                    var chip = WallPage.Area(label.parent, 20f + c * 84f, 18f, 82f, p.scene ? 124f : 88f, tint.Rgb);
                    if (c == 0) chip.style.borderTopLeftRadius = chip.style.borderBottomLeftRadius = 14f;
                    if (c == 2) chip.style.borderTopRightRadius = chip.style.borderBottomRightRadius = 14f;
                }
            }
            WallPage.Line(_shelves[1], "O lugar também combina com os Visuais: em Ajustes, Avançado, Efeitos.", 30f, 30f, 500f, 900f, 60f).style.color = WallPage.Dim;
            SkyWall.Fill(_page, _shelves[2], 30f, 0f, 290f, 200f, 16f);
            {
                var x = 30f;
                Choice(_shelves[2], ref x, 664f, "Tirar o céu", "Volta ao fundo de cores do visual", () => Skies.Use(null), null, 220f);
                Choice(_shelves[2], ref x, 664f, "Desfocar", "Alterna o céu entre nítido e desfocado. O avatar continua nítido", () => Studio.Look.blur = Studio.Look.blur > 0.3f ? 0f : 0.6f, () => Studio.Look.blur > 0.3f, 200f);
                _page.Switch();
                Choice(_shelves[2], ref x, 664f, "Girar 30°", "Vira o céu e a luz dele em volta do avatar", () => Studio.Look.imageTurn = Mathf.Repeat(Studio.Look.imageTurn + 210f, 360f) - 180f, null, 200f);
            }
            {
                var x = 30f;
                Choice(root, ref x, 972f, "Aleatório", "Sorteia fundo, cores, lugar, efeitos e luzes. Cada clique faz outro", Studio.Shuffle, null, 240f, 34f);
                Choice(root, ref x, 972f, "Voltar ao anterior", "Desfaz o último sorteio ou a última troca de visual", Studio.Back, null, 250f);
                Choice(root, ref x, 972f, "Reagir à música", "Partículas, brilhos e cenário seguem a música, pelo AudioLink", walk.ToggleReact, () => Studio.React, 206f, 23f);
                _page.Switch();
                Choice(root, ref x, 972f, "Leve", "Mais fps para andar aqui: menos sombra e luz na tela. A foto ao vivo e a foto salva não mudam", () => Studio.Lean = !Studio.Lean, () => Studio.Lean, 160f);
                _page.Switch();
            }
            {
                var x = 30f;
                Choice(root, ref x, 884f, "Restaurar", "Volta a predefinição ao que era, sem os ajustes", () => Studio.Use(Studio.Look.preset), null, 200f);
                for (var i = 0; i < 2; i++) {
                    var slot = i;
                    var letter = i == 0 ? "A" : "B";
                    Choice(root, ref x, 884f, "Guardar " + letter, "Guardar o estúdio como está em " + letter, () => Lab.Save(slot), null, 170f);
                    Choice(root, ref x, 884f, "Ver " + letter, "Trocar para " + letter + " sem mexer na câmera nem na pose", () => Lab.Show(slot), () => Lab.Showing(slot), 130f);
                    _page.Last.why = () => Lab.Has(slot) ? null : "Guarde " + letter + " primeiro";
                }
            }

            root = _adjust = WallPage.Area(body, 0f, 0f, PageWidth, PageHeight - Head, WallPage.Back);
            _easy = WallPage.Area(root, Side, 0f, WallRow.Width, 370f, Color.clear);
            _full = WallPage.Area(root, 0f, 0f, 1f, 1f, Color.clear);
            {
                var x = 700f;
                Choice(_easy, ref x, 24f, "Avançado", "Mostra todas as opções", () => Studio.Full = true, null, 186f);
                WallPage.Line(_easy, "Edição simples", 46f, 0f, 24f, 600f, 80f, FontStyle.Bold);
                x = 0f;
                foreach (var (name, hue) in Studio.Paints) {
                    var h = hue;
                    var chip = Choice(_easy, ref x, 130f, "", "Pintar tudo de " + name.ToLowerInvariant(), () => Studio.PaintAll(h), null, 86f);
                    ScreenUi.Round(WallPage.Area(chip, 9f, 9f, 68f, 62f, h == null ? new Color(0.6f, 0.6f, 0.6f) : Color.HSVToRGB(h.Value, 0.72f, 0.95f)), 9f);
                }
                x = 0f;
                _turn = _page.Button(_easy, ref x, "", "A plataforma leva o avatar. Em terceira pessoa a câmera fica parada", Studio.ToggleSpin, 240f, 170f, 80f, 28f, () => Studio.Spinning);
                x -= 6f;
                Choice(_easy, ref x, 240f, "Câmera na mão", "A câmera de fotos que você leva pelo mapa, já no seu rosto", () => walk.FramePhoto(PhotoFrame.Bust), null, 240f);
            }
            {
                var x = Side + 752f;
                Choice(_full, ref x, 24f, "Simples", "Mostra só os controles principais", () => Studio.Full = _deep = false, null, 140f, 26f);
                x = Side;
                for (var i = 0; i < Tabs.Length; i++) {
                    var k = i;
                    Choice(_full, ref x, 24f, Tabs[i], "Abrir " + Tabs[i], () => Open(k), () => _tab == k, 110f, 25f);
                    _tools[i] = WallPage.Area(root, Side, 130f, WallRow.Width, i == 5 ? 600f : 240f, Color.clear);
                }
            }

            var at = 0f;
            for (var i = 0; i < Studio.BackNames.Length; i++) {
                var b = (StudioBack)i;
                Choice(_tools[0], ref at, 0f, Studio.BackNames[i], Studio.BackNotes[i], () => Studio.SetBack(b), () => Studio.Look.back == b, 142f, 24f);
            }
            at = 0f;
            Choice(_tools[0], ref at, 110f, "Outro céu", "Passa para o próximo céu: os do Forge e depois os do seu projeto", Skies.Next, null, 200f);

            at = 0f;
            for (var i = 0; i < Studio.TintNames.Length; i++) {
                var k = i;
                var x = at;
                Choice(_tools[1], ref at, 0f, Studio.TintNames[i], Studio.TintNotes[i], () => { _tint = k; Open(1); }, () => _tint == k, 98f, 23f);
                _samples[i] = WallPage.Area(_tools[1], x, 86f, 98f, 36f, Color.clear);
            }
            at = 0f;
            _three = _page.Button(_tools[1], ref at, "", "Com duas cores, a do meio é a mistura das outras", () => Studio.Look.three = !Studio.Look.three, 140f, 260f, 80f, 28f, () => Studio.Look.three);

            at = 0f;
            for (var i = 0; i < Studio.PropNames.Length; i++) {
                if (i == 4) at = 0f;
                var p = (StudioProp)i;
                Choice(_tools[2], ref at, i < 4 ? 0f : 82f, Studio.PropNames[i], "Peça de luz atrás do avatar", () => Studio.Look.prop = p, () => Studio.Look.prop == p, 206f, 28f, 74f);
            }
            at = 0f;
            for (var i = 0; i < Studio.SceneNames.Length; i++) {
                var p = (StudioScene)i;
                Choice(_tools[2], ref at, 164f, Studio.SceneNames[i], "Lugar em volta da plataforma", () => Studio.SetScene(p), () => Studio.Look.scene == p, 114f, 21f, 74f);
            }

            WallPage.Line(_tools[3], "Vale para a tela e para a foto. O espelho mostra sem estes efeitos.", 30f, 0f, 0f, 880f, 60f).style.color = WallPage.Dim;
            at = 0f;
            Choice(_tools[3], ref at, 90f, "Esconder painéis (H)", "Some com os painéis e o espelho. A tecla H traz de volta", walk.HidePanels, null, 340f);

            at = 0f;
            for (var i = 0; i < Studio.LightSets.Length; i++) {
                var k = i;
                Choice(_tools[4], ref at, 0f, Studio.LightSets[i].name, Studio.LightSets[i].note, () => Studio.UseLights(k), null, 134f, 24f);
            }
            at = 0f;
            for (var i = 0; i < 3; i++) {
                var k = i;
                Choice(_tools[4], ref at, 110f, LightTabs[i], "Cor e força: " + Lab.LightNames[i], () => { _light = k; Open(4); }, () => _light == k, 180f);
            }
            Choice(_tools[4], ref at, 110f, "Ligada", "Ligar ou desligar esta luz", () => Lab.Light(_light).on = !Lab.Light(_light).on, () => Lab.Light(_light).on, 134f);
            _page.Switch();
            Choice(_tools[4], ref at, 110f, "Sombra", "Esta luz faz sombra", () => Lab.Light(_light).shadow = !Lab.Light(_light).shadow, () => Lab.Light(_light).shadow, 134f);
            _page.Switch();

            at = 0f;
            _spin = _page.Button(_tools[5], ref at, "", "A plataforma leva o avatar. Em terceira pessoa a câmera fica parada", Studio.ToggleSpin, 0f, 260f, 100f, 34f, () => Studio.Spinning);
            WallPage.Line(_tools[5], "Câmera na mão: escolha o enquadramento", 34f, 0f, 250f, 800f, 50f, FontStyle.Bold);
            at = 0f;
            for (var i = 0; i < PhotoCamera.FrameNames.Length; i++) {
                var f = (PhotoFrame)i;
                Choice(_tools[5], ref at, 320f, PhotoCamera.FrameNames[i], "Abre a câmera de fotos já enquadrada", () => walk.FramePhoto(f), () => walk.CameraOn && walk.Framed == f, 230f);
            }
            at = 0f;
            _page.Button(_tools[5], ref at, "Tirar foto", "Enquadra, conta um segundo e salva em Imagens > GodArtz Forge", walk.TakePhoto, 430f, 400f, 120f, 44f);
            _page.Main();

            _fine = WallPage.Titled(root, "Ajuste fino", 20f, RowsAt - 50f, PageWidth - 40f, 62f + _rows.Length * WallRow.Tall);
            for (var i = 0; i < _rows.Length; i++) _rows[i] = new WallRow(_page, root, Side, RowsAt + i * WallRow.Tall);
            Open(0);
            _photo = new PhotoStage(walk, avatar, parent, room, _dark);
            _thumb = new ThumbPage(_page, body);
            _mixes = new MixPage(_page, body, walk.Model);
            _words = new WordPage(_page, body, walk.Model);
            _camera = new CameraPage(_page, body, walk.Model);
            _desk = new PhotoDesk(walk.Model, _page, body);
            _model = new ModelPage(walk.Model, avatar, parent, room, _dark);
            Put(false);
            Apply();
            Clean(true, false);
        }

        /// <summary>Uma tela em pé no estúdio, com fundo sólido. Medida do centro do chão dele.</summary>
        internal static GameObject Board(Transform room, string name, Vector3 at, float turn, Vector2 size, Material dark) {
            var stand = new GameObject(name);
            stand.AddComponent<StudioKeep>();
            stand.transform.SetParent(room, false);
            stand.transform.localPosition = TestRoom.StudioFloor + at;
            stand.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.name = "Fundo";
            back.transform.SetParent(stand.transform, false);
            back.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            back.transform.localScale = new Vector3(size.x + 0.08f, size.y + 0.08f, 0.08f);
            back.GetComponent<Renderer>().sharedMaterial = dark;
            return stand;
        }

        // Barra e gaveta ----------------------------------------------------------------

        private void Entry(VisualElement parent, int i, string name, Glyph icon, string hint, Action click, Func<bool> on) {
            var x = 10f;
            const float step = 98f;
            _page.Tagged(parent, ref x, icon, name, hint, click, i > Subjects.Length ? Short - step + 4f : 8f + i * step, Rail - 20f, step - 14f, 28f, on);
        }

        private void Click(int subject) {
            // O mesmo assunto de novo: só a foto fica à vista.
            if (_subject == subject && !_shut) { _shut = true; Apply(); }
            else Go(subject);
        }

        /// <summary>O assunto da edição que esta aba mostra, ou null.</summary>
        private static string TopicOf(int subject, int sub) => subject switch {
            Ready => sub == 2 ? "Do avatar" : null,
            Shot => sub == 1 ? "Câmera" : null,
            Light => sub == 0 ? "Luz" : null,
            Colors => Subjects[Colors].subs[sub].name,
            Back => sub == 4 ? "Simples" : null,
            Icons => sub < 2 || sub == 4 ? Subjects[Icons].subs[sub].name : null,
            _ => null
        };

        /// <param name="sub">A aba. Sem ela, a última usada.</param>
        private void Go(int subject, int sub = -1) {
            if (subject == Pose && _model.OnFace) _model.Show(0);
            if (subject == Face) _model.Show(1);
            if (sub >= 0) _subs[subject] = sub;
            _subject = subject;
            _shut = false;
            // Só pose e rosto se acertam pelo espelho; o resto precisa da foto.
            if (!Model && Studio.Inside && _walk.RoomMirrorOn) _walk.ToggleRoomMirror();
            Apply();
        }

        /// <summary>Uma página por vez, e só ela gasta.</summary>
        private void Apply() {
            int s = _shut ? -1 : _subject, u = _subs[_subject];
            for (var i = 0; i < _heads.Length; i++) WallPage.Show(_heads[i], i == s);
            var shelf = s == Back && u < 3;
            WallPage.Show(_looks, shelf);
            for (var i = 0; i < _shelves.Length; i++) WallPage.Show(_shelves[i], i == u);
            var lamps = s == Light && u == 1;
            WallPage.Show(_adjust, lamps || s == Back && u == 3);
            _deep = lamps;
            Open(lamps ? 4 : _tab);
            _mixes.Show(s == Ready && u == 0);
            var words = s == Ready && u == 1;
            _words.Show(words);
            if (!words) Words.Erase();
            _camera.Show(s == Shot && u == 0);
            _thumb.Show(s != Icons ? 0 : u == 2 ? 1 : u == 3 ? 2 : 0);
            _desk.OpenTopic(s < 0 ? null : TopicOf(s, u));
            _photo.Pieces = s == Icons;
        }

        /// <summary>O lugar da gaveta: ao lado da foto, ou ao lado do espelho.</summary>
        private void Put(bool aside) {
            _aside = aside;
            var at = TestRoom.StudioFloor + (aside ? AsideAt : DrawerAt);
            var turn = Quaternion.Euler(0f, aside ? AsideTurn : DrawerTurn, 0f);
            foreach (var part in new[] { _stand, _head, _model.Stand }) part.transform.SetLocalPositionAndRotation(new Vector3(at.x, part.transform.localPosition.y, at.z), turn);
            // Mais largo que a gaveta: a beirada junto da foto é a mesma.
            var y = Top - Head * Unit - 0.1f - Width * 1060f / 1920f * 0.5f;
            _sky.transform.SetLocalPositionAndRotation(at + turn * new Vector3((Width - DrawerWide) * 0.5f, 0f, 0f) + Vector3.up * y, turn);
        }

        private VisualElement Choice(VisualElement parent, ref float x, float y, string text, string hint, Action click, Func<bool> on, float width = 133f, float size = 28f, float height = 80f) {
            var b = _page.Button(parent, ref x, text, hint, click, y, width, height, size, on).parent;
            // Mais juntos que no painel do clima, para caberem seis numa linha.
            x -= 6f;
            return b;
        }

        private void Open(int tab) {
            _tab = tab;
            _wasFull = Full;
            WallPage.Show(_easy, !_wasFull);
            WallPage.Show(_full, _wasFull);
            for (var i = 0; i < _tools.Length; i++) WallPage.Show(_tools[i], _wasFull && i == tab);
            Knob[] all;
            switch (_wasFull ? tab : -1) {
                case -1: all = Studio.EasyKnobs; break;
                case 0: all = Studio.BackKnobs; break;
                case 1: all = Studio.TintKnobs[_tint]; break;
                case 2: all = Studio.AirKnobs; break;
                case 3: all = Studio.PictureKnobs; break;
                case 4: {
                    var l = Lab.Lights[_light];
                    all = new[] { l[0], l[5], l[6], Studio.Sun, Studio.Ambient };
                    break;
                }
                default: all = new[] { Studio.Speed }; break;
            }
            // Na foto a única barra fica junto do botão de girar.
            for (var i = 0; i < _rows.Length; i++) _rows[i].Use(i < all.Length ? all[i] : null);
            _fine.style.height = 62f + Mathf.Min(all.Length, _rows.Length) * WallRow.Tall;
            _rows[0].At(_wasFull && tab == 5 ? 244f : RowsAt);
            WallPage.Show(_fine, !_wasFull || tab != 5);
        }

        /// <summary>As telas somem para a vista ficar limpa, e fora do estúdio.</summary>
        /// <param name="mirror">O espelho está no lugar da foto.</param>
        public void Clean(bool on, bool mirror) {
            if (_aside != mirror) {
                Put(mirror);
                if (mirror && !Model) Go(Pose);
            }
            var open = !on && !_shut;
            Turn(_rail, !on);
            Turn(_photo.Stand, !on && !mirror);
            Turn(_stand, open && !Model && !Clouds);
            Turn(_model.Stand, open && Model);
            Turn(_sky, open && Clouds);
            Turn(_head, open && Clouds);
            if (on || mirror || _shut) _desk.Unwatch();
            _page.Rest(on);
            _photo.Page.Rest(on || mirror);
            _model.Wall.Rest(!_model.Stand.activeSelf);
        }

        private static void Turn(GameObject part, bool on) { if (part.activeSelf != on) part.SetActive(on); }

        public string Aim(Ray ray, bool use, bool hold, ref float wheel) {
            // Quem está sendo arrastado responde sozinho.
            foreach (var p in new[] { _page, _photo.Page, _model.Wall })
                if (p.Holding) return p.Aim(ray, use, hold, ref wheel);
            var hint = _page.Aim(ray, use, hold, ref wheel) ?? _photo.Page.Aim(ray, use, hold, ref wheel) ?? _model.Wall.Aim(ray, use, hold, ref wheel);
            return hint == "" ? "Estúdio" : hint;
        }

        public void Tick() {
            _photo.Tick();
            _model.Tick();
            if (!_page.Tick() || !_stand.activeSelf) return;
            var u = _subs[_subject];
            if (_photo.Stand.activeSelf) _desk.Tick();
            if (_subject == Ready) { if (u == 0) _mixes.Paint(); else if (u == 1) _words.Paint(); return; }
            if (_subject == Shot) { if (u == 0) _camera.Paint(); return; }
            if (_subject == Icons) { if (u == 2 || u == 3) _thumb.Paint(); return; }
            if (_subject != Back && (_subject != Light || u != 1)) return;
            // A janela do editor também troca o modo.
            if (_wasFull != Full) Open(_tab);
            WallPage.Set(_status, Studio.Name + (Studio.Look.mix == 0 && Studio.Changed ? " (ajustado)" : ""));
            WallPage.Set(_spin, Studio.Spinning ? "Parar" : "Girar");
            WallPage.Set(_turn, _spin.text);
            WallPage.Set(_three, Studio.Look.three ? "Três cores" : "Duas cores");
            foreach (var r in _rows) r.Paint();
            if (_tab != 1 || !_wasFull) return;
            for (var i = 0; i < _samples.Length; i++) _samples[i].style.backgroundColor = Studio.TintOf(Studio.Look, i).Rgb;
        }

        public void Dispose() {
            _desk.Dispose();
            _page.Dispose();
            _photo.Dispose();
            _model.Dispose();
            Object.Destroy(_dark);
        }
    }
}
