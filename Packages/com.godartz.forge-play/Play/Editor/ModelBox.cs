using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Laboratório > Posicionar: a cópia que posa no estúdio, com os clipes do projeto, as formas do rosto por nome e a foto 4:3.</summary>
    internal sealed class ModelBox : ForgePlayTab {
        private const int MaxShapes = 30;

        private readonly List<(Button button, Func<bool> on)> _states = new List<(Button, Func<bool>)>();
        private readonly List<KnobRow> _bars = new List<KnobRow>();
        private readonly VisualElement _all, _own, _added, _cards, _shapes, _photo;
        private readonly Label _hint, _status, _note, _folder;
        private readonly Button _put;
        private readonly TextField _search, _find;
        private readonly VisualElement _words;
        private int _wordsOf = -1;
        private readonly List<KnobRow> _shapeBars = new List<KnobRow>();
        private readonly List<(Button button, Func<bool> on)> _lists = new List<(Button, Func<bool>)>();
        private StudioModel _of;
        private int _version = -1;

        private static WalkMode Walk => PlaySession.Current?.Walk;
        private static StudioModel Model => Walk?.Model;

        public ModelBox() {
            style.flexGrow = 0f;
            Add(ForgeTheme.Text("Posicionar", "forge-section"));
            Add(_hint = ForgeTheme.Text("", "forge-hint"));
            var top = Wrap(this, null);
            top.Add(_put = ForgeTheme.Button("Posicionar", () => { if (Model == null) return; if (Model.Present) Model.RemoveAll(); else Model.Pose(); }, true));
            _put.tooltip = Tx.T("Uma cópia do seu avatar fica no estúdio posando, e você continua andando. Com elenco, tira todas");
            Add(_all = new VisualElement());
            _all.Add(_status = ForgeTheme.Text("", "forge-card-title"));
            _all.Add(_photo = new VisualElement());
            _photo.style.height = 240f;
            _photo.style.width = 320f;
            _photo.style.marginBottom = 6f;
            var say = Fold("Fundo por palavras", true);
            say.Add(_find = new TextField(Tx.T("Buscar palavra")) { tooltip = Tx.T("Fofo, gótico, cyber, praia…") });
            _find.RegisterValueChangedCallback(_ => Found());
            _words = Wrap(say, null);
            var act = Wrap(say, null);
            act.Add(ForgeTheme.Button("Gerar outro", () => Model?.Generate()));
            act.Add(ForgeTheme.Button("Surpresa", () => Model?.Surprise()));
            act.Add(ForgeTheme.Button("Tirar palavras", Words.Clear));
            act.Add(ForgeTheme.Button("Voltar como estava", () => Model?.BackFromMix()));
            var hold = Wrap(say, "Travar o que gostou");
            foreach (var (part, name, note) in StudioModel.Locks) State(hold, name, note, () => (Model.Locked & part) != 0, () => Model.ToggleLock(part));

            var mixes = Fold("Fotos prontas", true);
            foreach (var (name, _, list) in PhotoMix.Groups) {
                var ready = Wrap(mixes, name);
                foreach (var m in list) State(ready, m.name, m.note + ". Troca pose, rosto, câmera, fundo e moldura", () => Model.Mix == m, () => Model.Use(m));
            }
            var roll = Wrap(mixes, null);
            var other = ForgeTheme.Button("Gerar outro", () => Model?.Reroll());
            other.tooltip = Tx.T("Outra versão do preset em uso: pose, ângulo, luz, cores e moldura mudam, e o tema fica");
            roll.Add(other);
            roll.Add(ForgeTheme.Button("Desfazer", () => Model?.Edit.Undo()));
            var parts = Wrap(mixes, "O preset muda");
            foreach (var (part, name, note) in StudioModel.Parts) State(parts, name, note + ". Desligado, fica o que você já tem", () => StudioModel.Changes(part), () => StudioModel.ToggleChange(part));
            parts.Add(ForgeTheme.Button("Voltar como estava", () => Model?.BackFromMix()));

            var shots = Wrap(_all, null);
            for (var i = 0; i < PhotoCamera.FrameNames.Length; i++) {
                var f = (PhotoFrame)i;
                State(shots, PhotoCamera.FrameNames[i], "Enquadra a cópia e zera os ajustes da câmera", () => Model.Camera.Frame == f, () => Model.Camera.Fit(f));
            }
            foreach (var s in CameraShot.All) State(shots, s.name, s.note, () => Model.Camera.Shot == s, () => Model.Camera.Use(s));
            shots.Add(ForgeTheme.Button("Salvar no projeto", () => Model?.Camera.Save(), true));
            _all.Add(_note = ForgeTheme.Text("", "forge-hint"));

            var cast = Fold("Elenco", true);
            var who = Wrap(cast, null);
            for (var i = 1; i <= StudioModel.MaxCast; i++) {
                var n = i;
                State(who, "Cópia " + n, "Os controles e o menu R passam para ela. Lugar vago: traz mais uma, com a sua roupa de agora", () => Model.Number == n, () => Model.Pick(n));
            }
            var line = Wrap(cast, null);
            for (var i = 0; i < StudioModel.Lineups.Length; i++) {
                var k = i;
                State(line, StudioModel.Lineups[i], StudioModel.LineupNotes[i] + ". Traz as que faltarem", () => Model.Count > 1 && Model.Lineup == k, () => Model.Arrange(k));
            }
            foreach (var (name, teams) in StudioModel.Together) {
                var some = Wrap(cast, "Poses de grupo: " + name.ToLowerInvariant());
                foreach (var t in teams) State(some, t.name, t.note + ". Traz as que faltarem", () => Model.Team == t, () => Model.Group(t));
            }
            var more = Wrap(cast, null);
            more.Add(ForgeTheme.Button("Vestir como eu", () => Model?.Dress()));
            State(more, "Todas na foto", "A câmera abre para caber todas. Desligado, enquadra só a escolhida", () => Model.Camera.Everyone, () => Model.Camera.Everyone = !Model.Camera.Everyone);
            more.Add(ForgeTheme.Button("Tirar esta", () => Model?.Remove()));
            Bars(cast, () => new[] { Model.Space });

            var pose = Fold("Pose e animação", true);
            var from = 0;
            foreach (var (name, count) in StudioModel.Shelves) {
                var moves = Wrap(pose, name);
                foreach (var m in StudioModel.Poses.Skip(from).Take(count)) State(moves, m.name, m.Moves ? "Animação do Forge" : "Pose do Forge, respirando", () => Model.Move == m, () => Model.Show(m));
                from += count;
            }
            var vary = Wrap(pose, "Variar");
            Button Vary(string text, string tip, Action click) {
                var b = ForgeTheme.Button(text, click);
                b.tooltip = Tx.T(tip);
                vary.Add(b);
                return b;
            }
            Vary("Variar pose", "A mesma pose de outro jeito. Em dupla e trio, todas", () => Model?.VaryPose());
            Vary("Variar ângulo", "Outro ângulo, escolhido olhando a pose: mostra o rosto e não corta mãos nem orelhas", () => Model?.VaryAngle());
            Vary("Sem variação", "A pose volta a ser como foi feita", () => Model?.Unvary());
            var keep = Wrap(pose, "Guardar na próxima variação");
            foreach (var (part, name, note) in StudioModel.VaryParts) State(keep, name, note, () => (Model.Kept & part) != 0, () => Model.ToggleKept(part));
            Bars(pose, () => new[] { Model.VaryKnob });
            var time = Wrap(pose, null);
            State(time, "Espelhar a pose", "O que o braço direito fazia passa para o esquerdo", () => Model.Flipped, () => Model.Flipped = !Model.Flipped);
            State(time, "Pausar", "Para a animação neste quadro", () => Model.Paused, () => Model.Paused = !Model.Paused);
            time.Add(ForgeTheme.Button("‹ Quadro", () => Model?.Nudge(-1)));
            time.Add(ForgeTheme.Button("Quadro ›", () => Model?.Nudge(1)));
            Bars(pose, () => Model.Time);
            pose.Add(ForgeTheme.Text("Clipes do seu projeto", "forge-card-title"));
            var file = new ObjectField(Tx.T("Adicionar clipe")) { objectType = typeof(AnimationClip), allowSceneObjects = false, tooltip = Tx.T("Entra na lista e a cópia já o faz. O arquivo não é alterado") };
            file.RegisterValueChangedCallback(e => {
                if (!(e.newValue is AnimationClip c)) return;
                Model?.Add(c);
                file.SetValueWithoutNotify(null);
            });
            pose.Add(file);
            var many = Wrap(pose, null);
            var picked = ForgeTheme.Button("Adicionar os selecionados no Project", () => { foreach (var c in Selection.objects.OfType<AnimationClip>()) Model?.Add(c); });
            many.Add(picked);
            pose.Add(_added = new VisualElement());
            pose.Add(ForgeTheme.Text("Do seu avatar", "forge-card-title"));
            _own = Wrap(pose, null);

            var seal = Fold("Selo na mão", false);
            var held = Wrap(seal, "Poses");
            foreach (var m in StudioModel.SealPoses) State(held, m.name, m.Moves ? "Animação, com o selo" : "A mão encaixa no selo, na medida do seu avatar", () => Model.Move == m, () => Model.TakeSeal(m));
            var both = Wrap(seal, "Em dupla e em trio");
            foreach (var t in StudioModel.SealTeams) State(both, t.name, t.note + ". Traz as que faltarem", () => Model.Team == t, () => Model.Group(t));
            var form = Wrap(seal, "Formato");
            for (var i = 0; i < SealLook.Forms.Length; i++) {
                var k = i;
                State(form, SealLook.Forms[i].name, SealLook.Forms[i].note, () => Model.Sealed && Model.Seal.form == k, () => Model.SetSealForm(k));
            }
            var which = Wrap(seal, "Desenho");
            State(which, "Nome", "O nome do seu avatar", () => Model.Sealed && Model.Seal.id == SealLook.OfName, () => Model.SetSealId(SealLook.OfName));
            foreach (var (id, name) in AvatarTraits.All) State(which, name, "Põe este selo na mão dela", () => Model.Sealed && Model.Seal.id == id, () => Model.SetSealId(id));
            var said = new TextField(Tx.T("Texto livre")) { maxLength = 24, isDelayed = true, tooltip = Tx.T("Até 24 letras. Enter põe no selo") };
            said.RegisterValueChangedCallback(e => { if (e.newValue.Trim() != "") Model?.SetSealText(e.newValue.Trim()); });
            seal.Add(said);
            var paint = Wrap(seal, "Cor");
            for (var i = 0; i < SealLook.Colors.Length; i++) {
                var k = i;
                State(paint, SealLook.Colors[i].name, "A cor do selo", () => Model.Sealed && Model.Seal.color == k, () => Model.SetSealColor(k));
            }
            Bars(seal, () => new[] { Model.SealSize });
            Wrap(seal, null).Add(ForgeTheme.Button("Largar o selo", () => Model?.DropSeal()));

            var face = Fold("Rosto", false);
            _cards = Wrap(face, null);
            Bars(face, () => new[] { Model.FaceAmount });
            foreach (var left in new[] { true, false }) {
                var side = Wrap(face, left ? "Gesto do avatar, mão esquerda" : "Gesto do avatar, mão direita");
                for (var i = 0; i < StudioModel.GestureNames.Length; i++) {
                    var k = i;
                    State(side, StudioModel.GestureNames[i], "O que o seu avatar mostra com este gesto. Os dedos continuam os de Mãos", () => Model.GestureOf(left) == k, () => Model.SetGesture(left, k));
                }
            }
            face.Add(_search = new TextField(Tx.T("Formas do rosto")) { tooltip = Tx.T("Parte do nome da blendshape") });
            _search.RegisterValueChangedCallback(_ => Shapes());
            var clear = Wrap(face, null);
            clear.Add(ForgeTheme.Button("Limpar rosto", () => { Model?.ClearFace(); Shapes(); }));
            face.Add(_shapes = new VisualElement());

            var hands = Fold("Mãos", false);
            foreach (var left in new[] { true, false }) {
                var side = Wrap(hands, left ? "Mão esquerda" : "Mão direita");
                State(side, "Da pose", "A mão que combina com a pose escolhida", () => Model.HandOf(left) == -1, () => Model.SetHand(left, -1));
                for (var i = 0; i < HandShape.All.Length; i++) {
                    var k = i;
                    State(side, HandShape.All[i].name, "Fica assim em qualquer pose", () => Model.HandOf(left) == k, () => Model.SetHand(left, k));
                }
                State(side, "Da animação", "Os dedos do próprio clipe", () => Model.HandOf(left) == -2, () => Model.SetHand(left, -2));
                State(side, "Do gesto", "Os dedos do gesto escolhido em Rosto, como no jogo", () => Model.HandOf(left) == -3, () => Model.SetHand(left, -3));
            }
            Bars(hands, () => Model.Hands);

            var gaze = Fold("Olhar", false);
            var kinds = Wrap(gaze, null);
            for (var i = 0; i < StudioModel.GazeNames.Length; i++) {
                var g = (ModelGaze)i;
                State(kinds, StudioModel.GazeNames[i], StudioModel.GazeNotes[i], () => Model.Gaze == g, () => Model.Gaze = g);
            }
            State(kinds, "Piscar", "Na hora da foto os olhos ficam abertos", () => Model.Blinks, () => Model.Blinks = !Model.Blinks);
            Bars(gaze, () => Model.GazeKnobs);

            var place = Fold("Lugar e luz", false);
            var spots = Wrap(place, null);
            spots.Add(ForgeTheme.Button("No centro", () => Model?.Center()));
            spots.Add(ForgeTheme.Button("Trazer até mim", () => Model?.Bring()));
            spots.Add(ForgeTheme.Button("Virar para mim", () => Model?.FaceYou()));
            spots.Add(ForgeTheme.Button("Virar para a câmera", () => Model?.FaceCamera()));
            spots.Add(ForgeTheme.Button("Ajustar ossos", () => Model?.Bones()));
            State(spots, "Menu nela", "O menu R muda as roupas e cores da cópia", () => Model.HasMenu, () => Model.Menu());
            State(spots, "Luz na cópia", "As luzes do estúdio iluminam a cópia. Desligado, acompanham você", () => Model.Lit, () => Model.Lit = !Model.Lit);
            Bars(place, () => Model.Place);

            var lens = Fold("Câmera e arquivo", false);
            Bars(lens, () => Model.Camera.Knobs);
            var file2 = Wrap(lens, "Arquivo");
            for (var i = 0; i < ModelCamera.Sizes.Length; i++) {
                var k = i;
                State(file2, $"{ModelCamera.Sizes[i].x} × {ModelCamera.Sizes[i].y}", i == 0 ? "O tamanho exato que o SDK envia" : "Maior que o do SDK, que reduz sozinho", () => ModelCamera.Size == k, () => ModelCamera.Size = k);
            }
            State(file2, "Você na foto", "O seu avatar também aparece, se estiver no quadro", () => Model.Camera.ShowsYou, () => Model.Camera.ShowsYou = !Model.Camera.ShowsYou);
            file2.Add(ForgeTheme.Button("Pasta…", AskFolder));
            file2.Add(ForgeTheme.Button("Mostrar no Project", ShowFolder));
            lens.Add(_folder = ForgeTheme.Text("", "forge-hint"));
            lens.Add(ForgeTheme.Text("Para usar como thumbnail: no painel do SDK, em Thumbnail, escolha a imagem e aponte o arquivo salvo.", "forge-hint"));
        }

        // As barras são de um modelo que só existe no Play: nascem quando ele aparece.
        private readonly List<(VisualElement at, Func<Knob[]> knobs)> _later = new List<(VisualElement, Func<Knob[]>)>();
        private void Bars(VisualElement parent, Func<Knob[]> knobs) {
            var at = new VisualElement();
            parent.Add(at);
            _later.Add((at, knobs));
        }

        [InitializeOnLoadMethod]
        private static void Hook() {
            ModelCamera.AskFolder = AskFolder;
            StudioModel.AskClip = AskClip;
        }

        private static void AskFolder() {
            var start = AssetDatabase.IsValidFolder(ModelCamera.Folder) ? ModelCamera.Folder : "Assets";
            var to = EditorUtility.OpenFolderPanel(Tx.T("Pasta das fotos, dentro de Assets"), start, "");
            if (string.IsNullOrEmpty(to)) return;
            to = FileUtil.GetProjectRelativePath(to.Replace('\\', '/'));
            if (ModelCamera.Inside(to)) ModelCamera.Folder = to;
            else EditorUtility.DisplayDialog(Tx.T("Forge Play"), Tx.T("Escolha uma pasta dentro de Assets, para a foto aparecer no projeto."), Tx.T("OK"));
        }

        private static void AskClip() {
            var file = EditorUtility.OpenFilePanel(Tx.T("Escolha uma animação do projeto"), "Assets", "anim");
            if (string.IsNullOrEmpty(file)) return;
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(FileUtil.GetProjectRelativePath(file.Replace('\\', '/')));
            if (clip != null) Model?.Add(clip);
            else EditorUtility.DisplayDialog(Tx.T("Forge Play"), Tx.T("O arquivo precisa estar dentro de Assets deste projeto."), Tx.T("OK"));
        }

        private static void ShowFolder() {
            var o = AssetDatabase.LoadMainAssetAtPath(Model?.Camera.Last ?? ModelCamera.Folder);
            if (o == null) return;
            EditorUtility.FocusProjectWindow();
            EditorGUIUtility.PingObject(o);
        }

        private Foldout Fold(string title, bool open) {
            var key = "GodArtz.Forge.Play.Model." + title;
            var f = new Foldout { text = Tx.T(title), value = SessionState.GetBool(key, open) };
            f.RegisterValueChangedCallback(e => { if (e.target == f) SessionState.SetBool(key, e.newValue); });
            _all.Add(f);
            return f;
        }

        private void State(VisualElement parent, string text, string tip, Func<bool> on, Action click) => _states.Add((Mark(parent, text, tip, click), on));

        private static Button Mark(VisualElement parent, string text, string tip, Action click) {
            var b = ForgeTheme.Button(text, () => { if (Model != null) click(); });
            b.tooltip = Tx.T(tip);
            parent.Add(b);
            return b;
        }

        private void Fill() {
            _version = _of.Version;
            _lists.Clear();
            _own.Clear();
            foreach (var m in _of.Own) _lists.Add((Mark(_own, m.name, "Põe a cópia neste clipe", () => Model.Show(m)), () => Model.Move == m));
            if (_of.Own.Length == 0) _own.Add(ForgeTheme.Text("Este avatar não traz danças nem emotes próprios.", "forge-hint"));
            _added.Clear();
            foreach (var m in _of.Added) {
                var row = new VisualElement();
                row.AddToClassList("forge-row");
                _lists.Add((Mark(row, m.name, "Põe a cópia neste clipe", () => Model.Show(m)), () => Model.Move == m));
                row.Add(ForgeTheme.Button("Tirar da lista", () => Model?.Forget(m)));
                _added.Add(row);
            }
            _cards.Clear();
            foreach (var c in _of.Cards) _lists.Add((Mark(_cards, c.title, "Expressão pelo Face Tracking. De novo, solta", () => Model.Express(c)), () => Model.Card == c));
            if (_of.Cards.Count == 0) _cards.Add(ForgeTheme.Text("Este avatar não tem Face Tracking: use os gestos dele ou as formas do rosto.", "forge-hint"));
            Shapes();
        }

        /// <summary>As palavras achadas. Sem busca, as marcadas e as primeiras de cada estante.</summary>
        private void Found() {
            const int most = 48;
            _wordsOf = Words.Version;
            _words.Clear();
            var found = _find.value.Trim() == "" ? Words.Marked.Concat(Words.Shelves.SelectMany(s => s.words.Take(6))).Distinct().ToList() : Words.Search(_find.value);
            foreach (var w in found.Take(most)) {
                var b = ForgeTheme.Button(w.name, () => Words.Toggle(w), Words.Has(w));
                _words.Add(b);
            }
            _words.Add(ForgeTheme.Text(found.Count == 0 ? "Nenhuma palavra parecida." : _find.value.Trim() == "" ? $"{Words.Every.Length} palavras. Escreva para achar as outras." : "", "forge-hint"));
        }

        private void Shapes() {
            _shapes.Clear();
            _shapeBars.Clear();
            if (_of == null || !_of.Present) return;
            var word = _search.value.Trim();
            var found = _of.Shapes.Where(s => word == "" ? s.on : s.name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            foreach (var s in found.Take(MaxShapes)) {
                var row = new KnobRow(StudioModel.KnobOf(s));
                _shapes.Add(row);
                _shapeBars.Add(row);
            }
            _shapes.Add(ForgeTheme.Text(found.Count > MaxShapes ? $"Mais {found.Count - MaxShapes}: escreva mais do nome." : word == "" ? $"{_of.Shapes.Count} formas. Escreva parte do nome para procurar." : found.Count == 0 ? "Nenhuma com esse nome." : "", "forge-hint"));
        }

        public override void Tick(PlaySession s) {
            var m = s.Walk?.Model;
            var here = m != null && m.Present;
            if (_wordsOf != Words.Version) Found();
            _hint.text = Tx.T(s.Walk?.UsesRoom != true ? "Precisa da sala do Forge e do modo Andar." : here ? "" : Studio.Inside ? "" : "Entre no estúdio para posicionar a cópia.");
            _hint.style.display = _hint.text == "" ? DisplayStyle.None : DisplayStyle.Flex;
            _put.text = Tx.T(here ? "Tirar do cenário" : "Posicionar");
            _put.SetEnabled(here || m != null && Studio.Inside);
            _all.style.display = here ? DisplayStyle.Flex : DisplayStyle.None;
            if (m != null) m.Watched = here && panel != null && worldBound.width > 0f;
            if (!here) { _of = null; return; }
            if (_of != m) {
                _of = m;
                _version = -1;
                _bars.Clear();
                foreach (var (at, knobs) in _later) {
                    at.Clear();
                    foreach (var k in knobs()) {
                        var row = new KnobRow(k);
                        at.Add(row);
                        _bars.Add(row);
                    }
                }
                _photo.style.backgroundImage = Background.FromRenderTexture(m.Camera.Preview);
            }
            if (_version != m.Version) Fill();
            _photo.MarkDirtyRepaint();
            _status.text = Tx.T(m.Count > 1 ? $"Cópia {m.Number} de {m.Count}: {m.MoveName}" : m.MoveName);
            _note.text = Tx.T(m.Note ?? m.Camera.Note ?? "");
            _note.style.display = _note.text == "" ? DisplayStyle.None : DisplayStyle.Flex;
            _folder.text = Tx.T("As fotos vão para " + ModelCamera.Folder);
            foreach (var (button, on) in _states) button.EnableInClassList("forge-on", on());
            foreach (var (button, on) in _lists) button.EnableInClassList("forge-on", on());
            foreach (var b in _bars) b.Tick();
            foreach (var b in _shapeBars) b.Tick();
        }
    }
}
