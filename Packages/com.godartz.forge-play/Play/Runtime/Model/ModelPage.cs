using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Pose, rosto, mãos, olhar, lugar, elenco e selo, no lugar da gaveta.</summary>
    internal sealed class ModelPage : IDisposable {
        private const float PageWidth = 980f, PageHeight = 1272f, Side = 40f, Top = 244f, Width = StudioStage.DrawerWide, Tall = 64f, Gap = 14f, Wide = WallRow.Width;
        private const int Picks = 8, ShapeRows = 2;
        private static readonly string[] Tabs = { "Pose", "Rosto", "Mãos", "Olhar", "Lugar", "Elenco", "Selo" };
        private const int CastTab = 5, SealTab = 6;

        private readonly WallPage _page;
        private readonly StudioModel _model;
        private readonly VisualElement _root, _empty;
        private readonly VisualElement[] _tabs = new VisualElement[Tabs.Length];
        private readonly Label[] _who = new Label[StudioModel.MaxCast];
        private readonly WallRow[] _rows = new WallRow[7];
        private readonly GameObject _stand;
        private readonly Label[] _picks = new Label[Picks];
        private readonly Button4[] _cards = new Button4[20];
        private readonly Label _status, _pickAt, _shapeAt, _noFace;
        private int _tab, _pick, _shape, _version = -1;
        private bool _project, _right;

        /// <summary>Um botão que muda de nome e pode sumir.</summary>
        private struct Button4 {
            public Label text;
            public VisualElement Box => text.parent;
        }

        public WallPage Wall => _page;
        public GameObject Stand => _stand;

        public ModelPage(StudioModel model, Transform avatar, Transform parent, Transform room, Material dark) {
            _page = new WallPage(parent, "Pose, rosto e lugar", PageWidth, PageHeight) { Viewer = avatar };
            _model = model;
            const float high = Width * PageHeight / PageWidth;
            _stand = StudioStage.Board(room, "Tela de pose", new Vector3(StudioStage.DrawerAt.x, StudioStage.Top - high * 0.5f, StudioStage.DrawerAt.z), StudioStage.DrawerTurn, new Vector2(Width, high), dark);
            _page.Show(_stand.transform, "Página", new Rect(0f, 0f, PageWidth, PageHeight), Vector3.zero, new Vector2(Width, high), true);
            _root = WallPage.Area(_page.Root, 0f, 0f, PageWidth, PageHeight, WallPage.Back);
            WallPage.Line(_root, "Pose, rosto e lugar", 38f, Side, 8f, 400f, 60f, FontStyle.Bold);
            _status = WallPage.Line(_root, "", 28f, Side + 410f, 10f, Wide - 410f, 60f);
            _status.style.color = WallPage.Dim;
            _status.style.unityTextAlign = TextAnchor.MiddleRight;
            for (var i = 0; i < _who.Length; i++) {
                var n = i + 1;
                _who[i] = Cell(_root, i, 4, 76f, "", "Os controles e o menu R passam para esta cópia. Lugar vago: traz mais uma, com a sua roupa de agora", () => model.Pick(n), () => model.Present && model.Number == n, 24f);
                _who[i].parent.style.left = Side + _who[i].parent.style.left.value.value;
            }
            var x = Side;
            for (var i = 0; i < Tabs.Length; i++) {
                var k = i;
                Put(_root, ref x, 160f, Tabs[i], "Abrir " + Tabs[i], () => Show(k), () => _tab == k, 116.5f, 70f, 25f);
                _page.Tab();
                _tabs[i] = WallPage.Area(_root, Side, Top, Wide, PageHeight - Top, Color.clear);
            }

            // Pose
            x = 0f;
            var from = 0;
            _poses = new VisualElement[StudioModel.Shelves.Length];
            for (var s = 0; s < _poses.Length; s++) {
                var k = s;
                var (name, count) = StudioModel.Shelves[s];
                Put(_tabs[0], ref x, 0f, name, "Abrir as poses: " + name.ToLowerInvariant(), () => Shelf(k), () => _shelf == k, 116f, 60f, 21f);
                _poses[s] = WallPage.Area(_tabs[0], 0f, 74f, Wide, 344f, Color.clear);
                for (var i = 0; i < count; i++) {
                    var m = StudioModel.Poses[from + i];
                    const float card = (Wide - Gap * 4f) / 5f;
                    x = i % 5 * (card + Gap);
                    var name5 = _page.Button(_poses[s], ref x, m.name, m.Moves ? "Animação do Forge" : "Pose do Forge, respirando", () => model.Start(m), i / 5 * 116f, card, 108f, m.name.Length > 13 ? 18f : 21f, () => model.Present && model.Move == m);
                    name5.style.top = 74f;
                    name5.style.height = 32f;
                    // O bonequinho nasce depois, um por quadro de tela.
                    var shot = WallPage.Area(name5.parent, 8f, 8f, card - 16f, 66f, new Color(0.13f, 0.13f, 0.15f));
                    ScreenUi.Round(shot, 9f);
                    _sketches.Add((s, shot, m));
                }
                x = (s + 1) * 130f;
                from += count;
            }
            Shelf(0);
            x = 0f;
            Put(_tabs[0], ref x, 420f, "Variar pose", "A mesma pose de outro jeito: peso, tronco, cabeça, braços, pernas e olhar. Em dupla e trio, todas", model.VaryPose, () => model.Varied, 300f, 60f);
            Put(_tabs[0], ref x, 420f, "Sem variação", "A pose volta a ser como foi feita", model.Unvary, null, 300f, 60f);
            _page.Last.why = () => model.Varied ? null : "Esta pose não foi variada";
            Put(_tabs[0], ref x, 420f, "Espelhar", "Troca o lado: o que o braço direito fazia passa para o esquerdo", () => model.Flipped = !model.Flipped, () => model.Present && model.Flipped, 272f, 60f);
            _page.Switch();
            var keep = Text(_tabs[0], 0f, 486f, 126f, 54f);
            keep.text = Tx.T("Guardar:");
            x = 126f;
            foreach (var (part, name, note) in StudioModel.VaryParts) Put(_tabs[0], ref x, 486f, name, note + ": aceso, fica como está na próxima variação", () => model.ToggleKept(part), () => (model.Kept & part) != 0, 121f, 54f, 23f);
            x = 0f;
            Put(_tabs[0], ref x, 640f, "Dupla e trio…", "Poses em que duas ou três cópias se encaixam", () => Show(CastTab), null, 250f, 56f);
            Put(_tabs[0], ref x, 640f, "Fotos prontas…", "Pose, rosto, câmera, fundo e moldura num clique", () => StudioModel.OpenMixes?.Invoke(), null, 290f, 56f);
            Put(_tabs[0], ref x, 640f, "Pose original", "Em pé, sem ajuste de osso, dedo, rosto e olhar. Desfazer traz de volta", model.Edit.OriginalPose, null, 300f, 56f);
            x = 0f;
            Put(_tabs[0], ref x, 704f, "Do avatar", "Danças, emotes e poses que o seu avatar traz", () => { _project = false; _pick = 0; }, () => !_project, 160f);
            Put(_tabs[0], ref x, 704f, "Do projeto", "Os clipes que você apontou", () => { _project = true; _pick = 0; }, () => _project, 160f);
            Put(_tabs[0], ref x, 704f, "Apontar…", "Escolhe um arquivo .anim do seu projeto. Outros tipos: Laboratório, Posicionar, na janela do Forge", () => StudioModel.AskClip?.Invoke(), null, 200f);
            Put(_tabs[0], ref x, 704f, "‹", "Anteriores", () => _pick -= Picks, null, 70f);
            _pickAt = Text(_tabs[0], x, 704f, 120f);
            x += 134f;
            Put(_tabs[0], ref x, 704f, "›", "Próximos", () => _pick += Picks, null, 70f);
            for (var i = 0; i < Picks; i++) {
                var k = i;
                _picks[i] = Cell(_tabs[0], i, 4, 776f, "", "Põe a cópia neste clipe", () => { if (At(k) is ModelMove m) model.Start(m); }, () => At(k) != null && model.Present && model.Move == At(k));
            }

            // Rosto
            for (var i = 0; i < _cards.Length; i++) {
                var k = i;
                _cards[i].text = Cell(_tabs[1], i, 5, 0f, "", "Expressão pelo Face Tracking do avatar. De novo, solta", () => { if (k < model.Cards.Count) model.Express(model.Cards[k]); }, () => k < model.Cards.Count && model.Card == model.Cards[k]);
            }
            _noFace = Text(_tabs[1], 0f, 0f, Wide);
            _noFace.text = Tx.T("Este avatar não tem Face Tracking: use o gesto dele ou as formas do rosto, abaixo.");
            _noFace.style.unityTextAlign = TextAnchor.MiddleLeft;
            WallPage.Line(_tabs[1], "Expressão do gesto do avatar", 28f, 0f, 432f, 460f, 56f, FontStyle.Bold);
            x = 472f;
            Put(_tabs[1], ref x, 430f, "Esquerda", "Escolhe o gesto da mão esquerda", () => _right = false, () => !_right, 130f, 56f, 24f);
            Put(_tabs[1], ref x, 430f, "Direita", "Escolhe o gesto da mão direita", () => _right = true, () => _right, 130f, 56f, 24f);
            for (var i = 0; i < StudioModel.GestureNames.Length; i++) {
                var k = i;
                Cell(_tabs[1], i, 8, 500f, StudioModel.GestureNames[i], "O que o seu avatar mostra com este gesto. Os dedos continuam os da aba Mãos", () => model.SetGesture(!_right, k), () => model.GestureOf(!_right) == k, 18f);
            }
            WallPage.Line(_tabs[1], "Formas do rosto", 28f, 0f, 582f, 240f, 56f, FontStyle.Bold);
            x = 246f;
            Put(_tabs[1], ref x, 580f, "‹", "Anteriores", () => Page(-1), null, 70f, 56f);
            _shapeAt = Text(_tabs[1], x, 580f, 130f, 56f);
            x += 144f;
            Put(_tabs[1], ref x, 580f, "›", "Próximas", () => Page(1), null, 70f, 56f);
            Put(_tabs[1], ref x, 580f, "Mexidas", "Mostra só as formas que você mudou", () => { _touched = !_touched; _shape = 0; Rows(); }, () => _touched, 140f, 56f, 24f);
            Put(_tabs[1], ref x, 580f, "Limpar rosto", "Tira expressão, gestos e formas mexidas", () => { model.ClearFace(); Rows(); }, null, 200f, 56f, 24f);

            // Mãos
            for (var s = 0; s < 2; s++) {
                var left = s == 0;
                var y = s * 440f;
                WallPage.Line(_tabs[2], left ? "Mão esquerda" : "Mão direita", 28f, 0f, y, 500f, 44f, FontStyle.Bold);
                Cell(_tabs[2], 0, 5, y + 50f, "Da pose", "A mão que combina com a pose escolhida", () => model.SetHand(left, -1), () => model.HandOf(left) == -1);
                for (var i = 0; i < HandShape.All.Length; i++) {
                    var k = i;
                    Cell(_tabs[2], i + 1, 5, y + 50f, HandShape.All[i].name, "Fica assim em qualquer pose", () => model.SetHand(left, k), () => model.HandOf(left) == k);
                }
                Cell(_tabs[2], 12, 5, y + 50f, "Da animação", "Os dedos do próprio clipe", () => model.SetHand(left, -2), () => model.HandOf(left) == -2);
                Cell(_tabs[2], 13, 5, y + 50f, "Do gesto", "Os dedos do gesto escolhido na aba Rosto, como no jogo", () => model.SetHand(left, -3), () => model.HandOf(left) == -3);
            }

            // Olhar
            for (var i = 0; i < StudioModel.GazeNames.Length; i++) {
                var g = (ModelGaze)i;
                Cell(_tabs[3], i, 4, 0f, StudioModel.GazeNames[i], StudioModel.GazeNotes[i], () => model.Gaze = g, () => model.Gaze == g, 24f);
            }
            Cell(_tabs[3], 1, 4, 74f, "Piscar", "Pisca sozinho. Na hora da foto os olhos ficam abertos", () => model.Blinks = !model.Blinks, () => model.Blinks, 24f);
            _page.Switch();

            // Lugar
            Cell(_tabs[4], 0, 4, 0f, "No centro", "Volta ao meio do estúdio, de frente", model.Center, null, 24f);
            Cell(_tabs[4], 1, 4, 0f, "Trazer até mim", "Vem para onde você está, e você passa para o lado", model.Bring, null, 24f);
            Cell(_tabs[4], 2, 4, 0f, "Virar para mim", "Gira a cópia para você", model.FaceYou, null, 24f);
            Cell(_tabs[4], 3, 4, 0f, "Virar p/ câmera", "Gira a cópia para a câmera da foto", model.FaceCamera, null, 24f);
            Cell(_tabs[4], 0, 4, 78f, "Ajustar ossos", "Abre os ossos da cópia, os mesmos da tecla B. Andar fecha e o ajuste fica", model.Bones, null, 24f);
            Cell(_tabs[4], 1, 4, 78f, "Menu nela", "O menu R muda as roupas e cores da cópia. De novo, volta para você", model.Menu, () => model.HasMenu, 24f);
            _page.Switch();
            Cell(_tabs[4], 2, 4, 78f, "Girar o piso", "A plataforma leva a cópia", Studio.ToggleSpin, () => Studio.Spinning, 24f);
            _page.Switch();

            Cell(_tabs[4], 3, 4, 78f, "Luz na cópia", "As luzes do estúdio iluminam a cópia. Desligado, acompanham você", () => model.Lit = !model.Lit, () => model.Lit, 24f);
            _page.Switch();

            // Elenco
            for (var i = 0; i < StudioModel.Lineups.Length; i++) {
                var k = i;
                Cell(_tabs[CastTab], i, 5, 0f, StudioModel.Lineups[i], StudioModel.LineupNotes[i] + ". Traz as que faltarem", () => model.Arrange(k), () => model.Count > 1 && model.Lineup == k);
            }
            Cell(_tabs[CastTab], 0, 4, 78f, "Vestir como eu", "A escolhida fica com a roupa, as cores e os ajustes de menu que você usa agora", model.Dress, null, 24f);
            Cell(_tabs[CastTab], 1, 4, 78f, "Todas na foto", "A câmera abre para caber todas. Desligado, enquadra só a escolhida", () => model.Camera.Everyone = !model.Camera.Everyone, () => model.Camera.Everyone, 24f);
            _page.Switch();
            Cell(_tabs[CastTab], 2, 4, 78f, "Tirar esta", "Tira só a escolhida", model.Remove, null, 24f);
            Cell(_tabs[CastTab], 3, 4, 78f, "Tirar todas", "Tira o elenco inteiro", model.RemoveAll, null, 24f);
            var about = WallPage.Put(_tabs[CastTab], ScreenUi.Text("Cada cópia guarda a própria roupa, pose, rosto e lugar. Clique numa delas, aqui em cima, na foto ou no estúdio, e só ela muda, também pelo menu R. As outras ficam paradas.", 28f), 0f, 322f, Wide, 116f);
            about.style.color = WallPage.Dim;
            about.style.unityTextAlign = TextAnchor.UpperLeft;

            WallPage.Line(_tabs[CastTab], "Poses de grupo", 28f, 0f, 440f, 600f, 50f, FontStyle.Bold);
            x = 0f;
            _groups = new VisualElement[StudioModel.Together.Length];
            for (var g = 0; g < _groups.Length; g++) {
                var k = g;
                var (name, teams) = StudioModel.Together[g];
                Put(_tabs[CastTab], ref x, 496f, name, "Abrir as poses: " + name.ToLowerInvariant(), () => Grouped(k), () => _group == k, 212f, 60f);
                _groups[g] = WallPage.Area(_tabs[CastTab], 0f, 574f, Wide, 300f, Color.clear);
                for (var i = 0; i < teams.Length; i++) Together(_groups[g], teams[i], i);
            }
            Grouped(0);

            // Selo
            var seal = _tabs[SealTab];
            WallPage.Line(seal, "Com o selo na mão", 28f, 0f, 0f, 560f, 44f, FontStyle.Bold);
            x = 660f;
            Put(seal, ref x, -6f, "Largar o selo", "Volta para uma pose sem selo", model.DropSeal, null, 240f, 50f, 23f);
            for (var i = 0; i < StudioModel.SealPoses.Length; i++) {
                var m = StudioModel.SealPoses[i];
                Cell(seal, i, 4, 48f, m.name, m.Moves ? "Animação, com o selo" : "A mão encaixa no selo, na medida do seu avatar", () => model.TakeSeal(m), () => model.Present && model.Move == m, 23f);
            }
            WallPage.Line(seal, "Em dupla e em trio", 28f, 0f, 202f, 560f, 44f, FontStyle.Bold);
            for (var i = 0; i < StudioModel.SealTeams.Length; i++) {
                var t = StudioModel.SealTeams[i];
                Cell(seal, i, 4, 250f, t.name, t.note + ". Traz as cópias que faltarem", () => model.Group(t), () => model.Team == t, 23f);
            }
            WallPage.Line(seal, "Formato, desenho e cor", 28f, 0f, 404f, 560f, 44f, FontStyle.Bold);
            for (var i = 0; i < SealLook.Forms.Length; i++) {
                var k = i;
                Cell(seal, i, 4, 452f, SealLook.Forms[i].name, SealLook.Forms[i].note, () => model.SetSealForm(k), () => model.Sealed && model.Seal.form == k, 24f);
            }
            Cell(seal, 0, 5, 530f, "Nome", "O nome do seu avatar", () => model.SetSealId(SealLook.OfName), () => model.Sealed && model.Seal.id == SealLook.OfName);
            for (var i = 0; i < AvatarTraits.All.Length; i++) {
                var (id, name) = AvatarTraits.All[i];
                Cell(seal, i + 1, 5, 530f, name, "Põe este selo na mão dela", () => model.SetSealId(id), () => model.Sealed && model.Seal.id == id);
            }
            for (var i = 0; i < SealLook.Colors.Length; i++) {
                var k = i;
                Cell(seal, i, 8, 758f, SealLook.Colors[i].name, "A cor do selo", () => model.SetSealColor(k), () => model.Sealed && model.Seal.color == k, 18f);
            }

            for (var i = 0; i < _rows.Length; i++) _rows[i] = new WallRow(_page, _root, Side, 0f);

            // Sem a cópia, estas abas não têm em quem mexer.
            _empty = WallPage.Area(_root, 0f, Top, PageWidth, PageHeight - Top, WallPage.Back);
            WallPage.Put(_empty, ScreenUi.Text("Isto muda a cópia que posa para a foto", 40f, FontStyle.Bold), Side, 260f, Wide, 60f);
            var why = WallPage.Put(_empty, ScreenUi.Text("Ela fica no centro do estúdio, e você continua livre para andar e arrumar o resto.", 30f), Side + 80f, 326f, Wide - 160f, 90f);
            why.style.color = WallPage.Dim;
            x = Side + 200f;
            Put(_empty, ref x, 450f, "Posicionar cópia", "Uma cópia do seu avatar fica aqui posando", model.Pose, null, 500f, 120f, 44f);
            _page.Main();
            Show(0);
        }

        private readonly List<(int shelf, VisualElement shot, ModelMove move)> _sketches = new List<(int, VisualElement, ModelMove)>();
        private bool _touched;
        private int _shelf;
        private readonly VisualElement[] _poses;

        private void Grouped(int k) {
            _group = k;
            for (var i = 0; i < _groups.Length; i++) WallPage.Show(_groups[i], i == k);
        }

        private VisualElement[] _groups;
        private int _group;
        private void Together(VisualElement to, PoseTeam team, int i) => Cell(to, i, 5, 0f, team.name, team.note + ". Traz as cópias que faltarem", () => _model.Group(team), () => _model.Team == team);

        private void Shelf(int k) {
            _shelf = k;
            for (var i = 0; i < _poses.Length; i++) WallPage.Show(_poses[i], i == k);
        }

        private Label Put(VisualElement parent, ref float x, float y, string text, string hint, Action click, Func<bool> on, float width, float height = Tall, float size = 26f) {
            var b = _page.Button(parent, ref x, text, hint, click, y, width, height, size, on);
            x += Gap - 20f;
            return b;
        }

        private Label Cell(VisualElement parent, int i, int columns, float y, string text, string hint, Action click, Func<bool> on, float size = 21f) {
            var width = (Wide - Gap * (columns - 1)) / columns;
            var x = i % columns * (width + Gap);
            var b = _page.Button(parent, ref x, text, hint, click, y + i / columns * (Tall + 10f), width, Tall, size, on);
            b.style.whiteSpace = WhiteSpace.Normal;
            return b;
        }

        private static Label Text(VisualElement parent, float x, float y, float width, float height = Tall) {
            var l = WallPage.Line(parent, "", 24f, x, y, width, height);
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.color = WallPage.Dim;
            return l;
        }

        /// <summary>O rosto está aberto, e não a pose.</summary>
        internal bool OnFace => _tab == 1;

        internal void Show(int tab) {
            _tab = tab;
            for (var i = 0; i < _tabs.Length; i++) WallPage.Show(_tabs[i], i == tab);
            Rows();
        }

        // O que muda com a cópia ----------------------------------------------------------------

        private IReadOnlyList<ModelMove> List => _project ? _model.Added : _model.Own;
        private ModelMove At(int i) => _pick + i < List.Count ? List[_pick + i] : null;

        private StudioModel.Shape[] Shapes => _model.Shapes.Where(s => !_touched || s.on).ToArray();

        private void Page(int by) {
            var n = Shapes.Length;
            _shape = n == 0 ? 0 : ((_shape / ShapeRows + by + (n + 1) / ShapeRows) % ((n + 1) / ShapeRows)) * ShapeRows;
            Rows();
        }

        private void Rows() {
            Knob[] all;
            var at = 300f;
            var step = WallRow.Tall;
            switch (_tab) {
                case 0: all = new[] { _model.VaryKnob, _model.Time[1] }; at = 642f; step = 376f; break;
                case 1: {
                    var shapes = Shapes;
                    if (_shape >= shapes.Length) _shape = 0;
                    all = new[] { _model.HasFace ? _model.FaceAmount : null }.Concat(shapes.Skip(_shape).Take(ShapeRows).Select(StudioModel.KnobOf)).ToArray();
                    at = 402f;
                    break;
                }
                case 2: all = _model.Hands; at = 380f; step = 440f; break;
                case 3: all = _model.GazeKnobs; break;
                case 4: all = _model.Place; break;
                case CastTab: all = new[] { _model.Space }; at = 268f; break;
                case SealTab: all = new[] { _model.SealSize }; at = 930f; break;
                default: all = Array.Empty<Knob>(); break;
            }
            for (var i = 0; i < _rows.Length; i++) {
                _rows[i].Use(i < all.Length ? all[i] : null);
                _rows[i].At(Top - 100f + (_tab == 1 && i > 0 ? 760f + (i - 1) * step : at + i * step));
            }
        }

        public void Tick() {
            if (!_page.Tick()) return;
            var here = _model.Present;
            if (_version != _model.Version) {
                _version = _model.Version;
                Rows();
            }
            WallPage.Show(_empty, !here && _tab > 0 && _tab < 5);
            WallPage.Set(_status, _model.Note ?? (here ? _model.MoveName + (_model.Varied ? " · variação" : "") : "Escolha uma pose para começar"));
            for (var i = 0; i < _who.Length; i++) WallPage.Set(_who[i], _model.Has(i + 1) ? i + 1 + " · " + _model.NameOf(i + 1) : "+ Cópia");
            foreach (var r in _rows) r.Paint();
            if (_tab == 0) {
                // Só os da estante aberta, um por quadro de tela, para abrir sem tranco.
                var next = _model.Human ? _sketches.FindIndex(s => s.shelf == _shelf) : -1;
                if (next >= 0) {
                    if (_sketches[next].move.recipe is { } pose) PoseSketch.Figure(_sketches[next].shot, pose, _model.Sculptor);
                    _sketches.RemoveAt(next);
                }
                var n = List.Count;
                if (_pick >= n) _pick = 0;
                if (_pick < 0) _pick = Mathf.Max(0, (n - 1) / Picks * Picks);
                WallPage.Set(_pickAt, n == 0 ? "nenhum" : $"{_pick / Picks + 1} de {(n - 1) / Picks + 1}");
                for (var i = 0; i < Picks; i++) {
                    var m = At(i);
                    WallPage.Show(_picks[i].parent, m != null);
                    if (m != null) WallPage.Set(_picks[i], m.name.Length > 34 ? m.name.Substring(0, 33) + "…" : m.name);
                }
            } else if (_tab == 1) {
                var cards = _model.Cards;
                WallPage.Show(_noFace, here && cards.Count == 0);
                for (var i = 0; i < _cards.Length; i++) {
                    WallPage.Show(_cards[i].Box, i < cards.Count);
                    if (i < cards.Count) WallPage.Set(_cards[i].text, cards[i].title);
                }
                var n = Shapes.Length;
                WallPage.Set(_shapeAt, n == 0 ? "nenhuma" : $"{_shape + 1} de {n}");
            }
        }

        public void Dispose() => _page.Dispose();
    }
}
