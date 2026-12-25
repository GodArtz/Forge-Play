using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

namespace GodArtz.Forge.Play {
    /// <summary>Modo foto: fotografa uma cópia do avatar sem entrar no Play. A foto fica sempre à vista, com os ajustes ao lado.</summary>
    public sealed class StillWindow : ForgeWindow {
        private const int MaxShapes = 30, MaxPast = 60;
        private const string TabKey = "GodArtz.Forge.Play.StillTab";
        private const int FramePage = 7;
        private static readonly string[] Tabs = { "Prontas", "Pose", "Rosto", "Câmera", "Fundo", "Luz", "Filtros", "Moldura", "Peças" };
        private static readonly string[] TabNotes = {
            "Fotos prontas, fotos por palavras e a montagem do Estúdio", "Poses, dupla, trio, selo, mãos e olhar", "Expressões e formas do rosto", "Enquadramento, ângulos e tamanho do arquivo", "Visuais, lugares, céus, efeitos e cores", "Luzes prontas e cada luz por si",
            "Cor, desfoque, brilho e efeitos", "Ícones, moldura, selos e textos por cima da foto", "Ligar e desligar peças, trocar material e textura"
        };

        [SerializeField] private VRCAvatarDescriptor _avatar;
        [SerializeField] private StillShot _shot;
        [SerializeField] private List<string> _past = new List<string>(), _next = new List<string>();
        // O Play recria a cena: o avatar é achado de novo pelo lugar dele.
        [SerializeField] private string _openPiece = "", _path = "";

        private StillStage _stage;
        private RenderTexture _picture;
        /// <summary>A foto inteira mudou; e só as peças da moldura mudaram.</summary>
        private bool _dirty, _lay, _failed;
        private int _again, _seen;
        /// <summary>Para onde Desfazer tudo volta, e o filtro que as fotos prontas mantêm. Vazio: como ao abrir.</summary>
        [SerializeField] private string _base = "", _kept = "";
        private PhotoMix _rolled;
        private readonly List<WordPhoto> _said = new List<WordPhoto>();
        private readonly List<Word> _words = new List<Word>();
        private bool _piece;
        private int _sealOf;
        private string _last, _note = "";
        private double _when;
        private int _tab;

        private readonly List<(Button button, Func<bool> on)> _states = new List<(Button, Func<bool>)>();
        private readonly List<(KnobRow row, Func<bool> shown)> _bars = new List<(KnobRow, Func<bool>)>();
        private readonly List<Action> _paints = new List<Action>();
        private readonly VisualElement[] _pages = new VisualElement[Tabs.Length];
        private ThumbBox _thumbs;
        private VisualElement _frame, _main, _side, _shapes, _pieces, _cards;
        private Image _view;
        private Label _status, _empty;
        private DropdownField _who;
        private Button _undo, _redo, _save, _confirm, _all;
        private TextField _shapeFind, _pieceFind;
        private VRCAvatarDescriptor[] _avatars = Array.Empty<VRCAvatarDescriptor>();

        protected override string Title => "Forge Modo foto";
        protected override string Subtitle => "Fotografe o avatar sem entrar no Play. A cena e o avatar não mudam";

        [MenuItem("GodArtz/Forge Play/Modo foto (sem Play)", priority = 21)]
        public static void Open() => Open(null);

        /// <param name="avatar">Quem é fotografado. Null: o primeiro da cena.</param>
        public static void Open(VRCAvatarDescriptor avatar) {
            var w = GetWindow<StillWindow>();
            if (avatar == null || avatar == w._avatar) return;
            w._avatar = avatar;
            w.Restart();
        }

        protected override void OnEnable() {
            base.OnEnable();
            minSize = new Vector2(360f, 520f);
            _tab = Mathf.Clamp(SessionState.GetInt(TabKey, 0), 0, Tabs.Length - 1);
            EditorApplication.playModeStateChanged += OnPlay;
        }

        private void OnDisable() {
            EditorApplication.playModeStateChanged -= OnPlay;
            Close_();
            if (_picture != null) DestroyImmediate(_picture);
        }

        private void OnPlay(PlayModeStateChange s) {
            // No Play quem fotografa é o Estúdio: a cópia daqui não fica gastando. Na volta nasce outra, com a cena já de pé.
            Close_();
            _failed = false;
            _dirty = true;
        }

        private void Close_() {
            _stage?.Dispose();
            _stage = null;
            Thumb.GiveBack();
        }

        /// <summary>Outra cópia do avatar, como ele está agora na cena. Os ajustes da foto ficam.</summary>
        internal void Restart() {
            Close_();
            _failed = false;
            _dirty = true;
        }

        private void Update() {
            if (_view == null) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Say("Pare o Play para usar o Modo foto. No Play, use o Estúdio."); return; }
            Sync();
            if (Thumb.Lent) Thumb.Editing = _tab == FramePage;
            if (_stage != null && !_stage.Alive) Close_();
            if (_stage == null && !_failed) Begin();
            if (_stage == null || !_dirty && !_lay) return;
            var wide = Mathf.Clamp(Mathf.RoundToInt(_view.layout.width * EditorGUIUtility.pixelsPerPoint), 0, 1440);
            // A janela ainda não tem tamanho.
            if (wide < 40) return;
            wide = Mathf.Max(320, wide / 4 * 4);
            if (_picture == null || _picture.width != wide) {
                if (_picture != null) DestroyImmediate(_picture);
                _picture = new RenderTexture(wide, wide * 3 / 4, 0, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            }
            try {
                // Arrastar um ícone não desenha o avatar de novo.
                if (_dirty || !_stage.Again(_shot, _picture)) {
                    // As partículas de uma cópia nova só aparecem alguns quadros depois.
                    _dirty = _again-- > 0;
                    _stage.Draw(_shot, _picture);
                }
                _lay = false;
                if (!_stage.Laid) _status.text = "Este Unity não desenhou a moldura fora do Play. No Estúdio, no Play, ela aparece.";
            } catch (Exception e) {
                Debug.LogException(e);
                Fail("A foto não pôde ser desenhada: " + e.Message);
                return;
            }
            _view.image = _picture;
            _view.MarkDirtyRepaint();
        }

        private void Begin() {
            _avatars = ForgePlayLauncher.Avatars();
            if (_avatar == null) _avatar = _avatars.FirstOrDefault(a => SourceCheck.PathOf(a.transform) == _path) ?? _avatars.FirstOrDefault();
            if (_avatar == null) { Fail("Nenhum avatar ativo na cena."); return; }
            if (_shot == null || !_shot.made) _shot = StillShot.Fresh();
            _path = SourceCheck.PathOf(_avatar.transform);
            try {
                _stage = new StillStage(_avatar);
                AvatarTraits.Look(_avatar);
                var lost = _stage.Joined.missed;
                _note = lost.Count > 0
                    ? "Estas peças podem não seguir a pose: " + string.Join("; ", lost) + ". Se acontecer, use o Estúdio no Play."
                    : _stage.Human ? "" : "Este avatar não é humanoide: as poses não valem para ele, o resto sim.";
            } catch (Exception e) {
                Debug.LogException(e);
                Fail("A cópia não pôde ser feita: " + e.Message);
                return;
            }
            Lend();
            _dirty = true;
            _again = 3;
            Say(_note);
            Fill();
            Paint();
        }

        private void Fail(string why) {
            Close_();
            _failed = true;
            Say(why);
        }

        private void Say(string text) {
            if (_empty.text != text) _empty.text = text;
            _empty.EnableInClassList("forge-warning", text != "");
            _empty.style.display = text == "" ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // Mudar e voltar -------------------------------------------------------------------

        /// <param name="key">O que muda aos poucos, como uma barra, volta de uma vez só.</param>
        internal void Change(string key, Action<StillShot> what) {
            if (_stage == null) return;
            Sync();
            var now = EditorApplication.timeSinceStartup;
            if (key == null || key != _last || now - _when > 0.9) {
                _past.Add(JsonUtility.ToJson(_shot));
                if (_past.Count > MaxPast) _past.RemoveAt(0);
                _next.Clear();
            }
            (_last, _when) = (key, now);
            what(_shot);
            _dirty = true;
            Paint();
        }

        /// <summary>As peças da moldura passam a ser as desta foto.</summary>
        private void Lend() {
            Thumb.Lend(_shot.thumb, _shot.thumbOn);
            _shot.thumb = Thumb.Snapshot();
            _seen = Thumb.Version;
            _lay = true;
        }

        /// <summary>O que mudou nas peças entra na foto, com um passo para desfazer.</summary>
        internal void Sync() {
            if (!Thumb.Lent || _shot == null || Thumb.Version == _seen) return;
            _seen = Thumb.Version;
            _lay = true;
            var text = Thumb.Snapshot();
            if (text == _shot.thumb && Thumb.On == _shot.thumbOn) { Paint(); return; }
            var whole = _dirty;
            Change(Thumb.Doing == null ? null : "peça " + Thumb.Doing, s => (s.thumb, s.thumbOn) = (text, Thumb.On));
            _dirty = whole;
        }

        /// <summary>Uma foto inteira no lugar desta, num passo só.</summary>
        private void Swap(StillShot s) {
            Change(null, _ => { });
            _shot = s;
            Renew();
        }

        private void Renew() {
            _last = null;
            _dirty = true;
            Lend();
            Shapes();
            Pieces();
            Paint();
        }

        private static StillShot Read(string json) => string.IsNullOrEmpty(json) ? StillShot.Fresh() : JsonUtility.FromJson<StillShot>(json);
        /// <summary>Há edição que ainda não foi confirmada.</summary>
        internal bool Pending => _shot != null && JsonUtility.ToJson(_shot) != (_base == "" ? _first : _base);
        [SerializeField] private string _first = "";

        /// <summary>Volta ao último Confirmar, à última foto pronta ou ao começo. Desfazer traz a edição de volta.</summary>
        internal void UndoAll() {
            Swap(Read(_base));
            _status.text = "Tudo desfeito. Desfazer traz a edição de volta";
        }

        /// <summary>O que se vê agora vira o ponto de volta. O filtro e os ícones confirmados continuam ao trocar de foto pronta.</summary>
        internal void Confirm() {
            if (_stage == null) return;
            Sync();
            Thumb.KeepMine();
            _shot.thumb = Thumb.Snapshot();
            _kept = JsonUtility.ToJson(_shot.finish);
            _base = JsonUtility.ToJson(_shot);
            _status.text = "Confirmado. Desfazer tudo volta para cá, e as fotos prontas mantêm o seu filtro e os seus ícones";
            Paint();
        }

        /// <summary>Uma foto pronta, como no Estúdio.</summary>
        /// <param name="dress">O visual, quando ela foi feita por palavras.</param>
        internal void Take(PhotoMix m, WordPhoto dress = null) {
            if (_stage == null) return;
            var parts = StudioModel.Parts.Where(p => StudioModel.Changes(p.part)).Aggregate((MixPart)0, (a, p) => a | p.part);
            var another = m.root != null;
            // Outra versão da mesma foto mantém os ajustes; uma foto nova só leva o que foi confirmado.
            Change(null, s => {
                s.Use(m, parts, _stage.Eye, another, dress);
                if (another && (parts & MixPart.Pose) != 0) s.twist = _stage.Vary(s, 0.5f);
                if (!another) s.finish = _kept == "" ? new PhotoFinish() : JsonUtility.FromJson<PhotoFinish>(_kept);
            });
            if ((parts & MixPart.Thumb) != 0) {
                var own = Thumb.Own(another);
                Thumb.Use(m.said ? StudioModel.Frame(m.thumb, _shot.look) : StudioModel.FrameOf(m, another, _shot.look), true);
                Thumb.PutBack(own);
                (_shot.thumb, _shot.thumbOn) = (Thumb.Snapshot(), Thumb.On);
            }
            Renew();
            _base = JsonUtility.ToJson(_shot);
            _status.text = m.name + (another ? ": outra versão. Desfazer volta à anterior" : ". Tudo nela pode ser mudado nas outras abas");
            Paint();
        }

        /// <summary>A mesma ideia, com outra pose, ângulo, luz e moldura.</summary>
        internal void Another() {
            if (_shot.mix == "" ) return;
            var root = PhotoMix.All.FirstOrDefault(m => m.name == _shot.mix);
            if (root == null) { if (_words.Count > 0) Speak(); return; }
            Take(_rolled = root.Another(_rolled?.root == root ? _rolled : null));
        }

        /// <summary>Uma foto feita pelas palavras marcadas.</summary>
        internal void Speak() {
            if (_words.Count == 0) { _status.text = "Marque pelo menos uma palavra"; return; }
            WordPhoto made = null;
            Studio.With(JsonUtility.FromJson<StudioLook>(JsonUtility.ToJson(_shot.look)), () => made = StudioModel.Compose(_words, WordLock.None, _said, null));
            made.mix.name = string.Join(" + ", _words.Select(w => w.name));
            _said.Insert(0, made);
            if (_said.Count > StudioModel.WordsKept) _said.RemoveAt(_said.Count - 1);
            Take(made.mix, made);
        }

        /// <summary>Traz o que ficou no Estúdio da última vez, no Play.</summary>
        internal void FromStudio() {
            var m = StudioModel.Reread();
            if (_stage == null || m == null || m.look == "") return;
            Change(null, s => s.Load(m, _stage.pieces));
            Renew();
            _base = JsonUtility.ToJson(_shot);
            _status.text = "Montagem do Estúdio: " + m.title + ". A roupa e as cores do menu dela só valem no Play";
            Paint();
        }

        internal void Undo() => Step(_past, _next);
        internal void Redo() => Step(_next, _past);

        private void Step(List<string> from, List<string> to) {
            Sync();
            if (from.Count == 0) return;
            to.Add(JsonUtility.ToJson(_shot));
            _shot = JsonUtility.FromJson<StillShot>(from[from.Count - 1]);
            from.RemoveAt(from.Count - 1);
            Renew();
        }

        /// <summary>A foto como quem acaba de abrir. Desfazer traz de volta.</summary>
        internal void Fresh() {
            Swap(StillShot.Fresh());
            _base = _kept = "";
        }

        internal string Save(string folder) {
            if (_stage == null) return null;
            if (!ModelCamera.Inside(folder)) { _status.text = "A pasta precisa ficar dentro de Assets."; return null; }
            try {
                Sync();
                var size = ModelCamera.Sizes[ModelCamera.Size];
                var path = _stage.Save(_shot, folder, size);
                _status.text = $"Salva: {Path.GetFileName(path)} ({size.x} × {size.y})";
                EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));
                _dirty = true;
                return path;
            } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) {
                _status.text = "A foto não foi salva: " + e.Message;
                return null;
            }
        }

        // Montar a janela ------------------------------------------------------------------

        protected override void Build(VisualElement body) {
            _states.Clear();
            _bars.Clear();
            _paints.Clear();
            var top = new VisualElement();
            top.AddToClassList("forge-row");
            top.AddToClassList("forge-actions");
            body.Add(top);
            _who = new DropdownField { tooltip = "Avatar que vai ser fotografado" };
            _who.AddToClassList("forge-avatar");
            _who.RegisterValueChangedCallback(_ => {
                if (_who.index < 0 || _who.index >= _avatars.Length || _avatars[_who.index] == _avatar) return;
                _avatar = _avatars[_who.index];
                // Peças e formas são do avatar anterior.
                if (_shot != null) { _shot.on.Clear(); _shot.off.Clear(); _shot.swaps.Clear(); _shot.shapes.Clear(); }
                _base = _first = "";
                _past.Clear();
                _next.Clear();
                Restart();
            });
            top.Add(_who);
            top.Add(Press("Atualizar", "Faz outra cópia, com o avatar como está agora na cena. A foto fica como está", Restart));
            top.Add(Press("Estúdio no Play", "Entra no Play já dentro do Estúdio, para o que precisa dele: cabelo e roupa com física, menu do avatar, gestos do FX, elenco livre e plataforma girando", () => { if (_avatar != null) ForgePlayLauncher.StartStudio(_avatar); }));

            _main = new VisualElement();
            _main.style.flexGrow = 1f;
            _main.style.minHeight = 0f;
            _main.style.marginTop = 6f;
            body.Add(_main);
            var left = new VisualElement();
            left.style.flexGrow = 1f;
            left.style.flexShrink = 1f;
            left.style.minWidth = 0f;
            _main.Add(left);
            left.Add(_empty = ForgeTheme.Text("", "forge-hint"));
            _frame = new VisualElement();
            _frame.style.flexGrow = 1f;
            _frame.style.flexShrink = 1f;
            _frame.style.minHeight = 120f;
            _frame.style.alignItems = Align.Center;
            _frame.style.justifyContent = Justify.Center;
            _frame.style.backgroundColor = new Color(0.08f, 0.08f, 0.09f);
            left.Add(_frame);
            _frame.Add(_view = new Image { scaleMode = ScaleMode.StretchToFill, tooltip = "Arraste para girar em volta. Botão direito ou Shift: levar para os lados. Roda: aproximar. Na aba Moldura, a peça vem primeiro" });
            _view.focusable = true;
            _frame.RegisterCallback<GeometryChangedEvent>(e => Fit());
            Drags();

            var act = new VisualElement();
            act.AddToClassList("forge-wrap");
            act.style.marginTop = 6f;
            left.Add(act);
            act.Add(_undo = Press("Desfazer", "Volta a última mudança", Undo));
            act.Add(_redo = Press("Refazer", "Faz de novo o que foi desfeito", Redo));
            act.Add(_all = Press("Desfazer tudo", "Volta ao último Confirmar, à última foto pronta ou ao começo. Desfazer traz a edição de volta", UndoAll));
            act.Add(_confirm = Press("Confirmar", "O que se vê agora vira o ponto de volta. O filtro e os ícones confirmados continuam ao trocar de foto pronta. Aceso: há edição nova", Confirm));
            act.Add(Press("Tudo do início", "A foto como quem acaba de abrir, sem nada confirmado. Desfazer traz de volta", Fresh));
            for (var i = 0; i < PhotoCamera.FrameNames.Length; i++) {
                var f = (PhotoFrame)i;
                State(act, PhotoCamera.FrameNames[i], "Enquadra e zera os ajustes da câmera", () => _shot.frame == f && _shot.angle == "", s => s.Frame(f));
            }
            act.Add(_save = ForgeTheme.Button("Salvar foto", () => Save(ModelCamera.Folder), true));
            _save.tooltip = "Grava em " + ModelCamera.Folder;
            left.Add(_status = ForgeTheme.Text("", "forge-hint"));

            _side = new VisualElement();
            _side.style.flexShrink = 0f;
            _side.style.minHeight = 0f;
            _main.Add(_side);
            var tabs = new VisualElement();
            tabs.AddToClassList("forge-wrap");
            _side.Add(tabs);
            for (var i = 0; i < Tabs.Length; i++) {
                var k = i;
                var b = Press(Tabs[i], TabNotes[i], () => Go(k));
                tabs.Add(b);
                _paints.Add(() => b.EnableInClassList("forge-tab--on", _tab == k));
            }
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1f;
            _side.Add(scroll);
            for (var i = 0; i < Tabs.Length; i++) scroll.Add(_pages[i] = new VisualElement());
            MixPages(_pages[0]);
            PosePage(_pages[1]);
            FacePage(_pages[2]);
            CameraPage(_pages[3]);
            BackPage(_pages[4]);
            LightPage(_pages[5]);
            FinishPage(_pages[6]);
            _pages[FramePage].Add(_thumbs = new ThumbBox(true));
            PiecePage(_pages[8]);
            Go(_tab);
            body.RegisterCallback<GeometryChangedEvent>(e => Arrange(e.newRect.width, e.newRect.height));
            _failed = false;
            if (_stage != null) { Fill(); Paint(); }
            _dirty = true;
        }

        /// <summary>Larga: a foto ao lado dos ajustes. Estreita: a foto em cima, sempre à vista.</summary>
        private void Arrange(float wide, float tall) {
            var row = wide >= 640f;
            _main.style.flexDirection = row ? FlexDirection.Row : FlexDirection.Column;
            var left = _main[0];
            left.style.flexBasis = row ? new StyleLength(0f) : new StyleLength(StyleKeyword.Auto);
            left.style.flexGrow = row ? 1f : 0f;
            _frame.style.flexGrow = row ? 1f : 0f;
            _frame.style.height = row ? new StyleLength(StyleKeyword.Auto) : new StyleLength(Mathf.Min(wide * 0.75f, tall * 0.42f));
            _side.style.width = row ? new StyleLength(Mathf.Clamp(wide * 0.38f, 300f, 460f)) : new StyleLength(StyleKeyword.Auto);
            _side.style.marginLeft = row ? 10f : 0f;
            _side.style.flexGrow = row ? 0f : 1f;
            _side.style.flexShrink = row ? 0f : 1f;
            _side.style.flexBasis = row ? new StyleLength(StyleKeyword.Auto) : new StyleLength(0f);
            Fit();
        }

        /// <summary>A foto inteira, sempre em 4:3.</summary>
        private void Fit() {
            float w = _frame.layout.width, h = _frame.layout.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w < 10f || h < 10f) return;
            var wide = Mathf.Floor(Mathf.Min(w, h * 4f / 3f));
            if (Mathf.Abs(_view.layout.width - wide) < 0.5f) return;
            _view.style.width = wide;
            _view.style.height = wide * 0.75f;
            _dirty = true;
        }

        private void Drags() {
            var hold = -1;
            Vector2 At(Vector2 p) => new Vector2(p.x / Mathf.Max(1f, _view.layout.width), p.y / Mathf.Max(1f, _view.layout.height));
            _view.RegisterCallback<PointerDownEvent>(e => {
                if (_stage == null || hold >= 0) return;
                hold = e.button;
                _view.Focus();
                _piece = hold == 0 && Grab(At(e.localPosition));
                _view.CapturePointer(e.pointerId);
                e.StopPropagation();
            });
            _view.RegisterCallback<PointerMoveEvent>(e => {
                if (hold < 0 || !_view.HasPointerCapture(e.pointerId)) return;
                if (_piece) { _stage?.Sheet.Drag(At(e.localPosition)); return; }
                var by = new Vector2(e.deltaPosition.x / Mathf.Max(1f, _view.layout.width), e.deltaPosition.y / Mathf.Max(1f, _view.layout.height));
                Pull(by, hold != 0 || e.shiftKey);
            });
            _view.RegisterCallback<PointerUpEvent>(e => {
                if (hold != e.button) return;
                hold = -1;
                _view.ReleasePointer(e.pointerId);
            });
            _view.RegisterCallback<PointerCaptureOutEvent>(e => {
                hold = -1;
                if (_piece) Release();
            });
            _view.RegisterCallback<KeyDownEvent>(e => {
                if (_tab != FramePage || Thumb.Selected == null || e.keyCode != KeyCode.Delete && e.keyCode != KeyCode.Backspace) return;
                Thumb.Remove(Thumb.Selected);
                e.StopPropagation();
            });
            _view.RegisterCallback<WheelEvent>(e => {
                if (Resize(-Mathf.Sign(e.delta.y))) { e.StopPropagation(); return; }
                Change("roda", s => s.distance = Mathf.Clamp(s.distance * Mathf.Pow(1.06f, Mathf.Sign(e.delta.y)), 0.3f, 3f));
                e.StopPropagation();
            });
        }

        /// <summary>Um clique na foto, de 0 a 1 com a origem em cima. Verdadeiro se pegou uma peça da moldura.</summary>
        internal bool Grab(Vector2 at) {
            if (_stage == null || _tab != FramePage || !_shot.thumbOn) return false;
            if (!_stage.Sheet.Press(at)) return false;
            if (!_stage.Sheet.Erasing) return true;
            Thumb.Remove(Thumb.Selected);
            return true;
        }

        internal void Release() {
            _piece = false;
            _stage?.Sheet.Drop();
            _lay = true;
        }

        /// <summary>A roda, com uma peça escolhida, muda o tamanho dela.</summary>
        internal bool Resize(float way) {
            if (_tab != FramePage || !_shot.thumbOn || Thumb.Selected == null) return false;
            Thumb.Knobs.First(k => k.name == "Tamanho").Nudge(way);
            return true;
        }

        /// <param name="by">Quanto o ponteiro andou, em partes da foto.</param>
        internal void Pull(Vector2 by, bool slide) {
            if (slide) {
                // O avatar anda junto com o ponteiro.
                var room = _stage.Eye * _shot.distance;
                Change("levar", s => {
                    s.slide = Mathf.Clamp(s.slide - by.x * room * 1.4f, -_stage.Eye * 1.5f, _stage.Eye * 1.5f);
                    s.lift = Mathf.Clamp(s.lift + by.y * room, -_stage.Eye * 1.5f, _stage.Eye * 1.5f);
                });
            } else Change("girar", s => {
                s.orbit = Mathf.Repeat(s.orbit + by.x * 200f + 180f, 360f) - 180f;
                s.pitch = Mathf.Clamp(s.pitch + by.y * 90f, -40f, 80f);
            });
        }

        internal void Go(int tab) {
            _tab = tab;
            SessionState.SetInt(TabKey, tab);
            for (var i = 0; i < _pages.Length; i++) _pages[i].style.display = i == tab ? DisplayStyle.Flex : DisplayStyle.None;
            Paint();
        }

        private void Paint() {
            if (_view == null) return;
            foreach (var p in _paints) p();
            if (_shot == null) return;
            foreach (var (b, on) in _states) b.EnableInClassList("forge-on", on());
            foreach (var (row, shown) in _bars) {
                var show = shown == null || shown();
                row.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (show) row.Tick();
            }
            _undo.SetEnabled(_past.Count > 0);
            _redo.SetEnabled(_next.Count > 0);
            if (_first == "" && _base == "" && _past.Count == 0) _first = JsonUtility.ToJson(_shot);
            var pending = Pending;
            _confirm.EnableInClassList("forge-on", pending);
            _all.SetEnabled(pending);
            if (Thumb.Lent) _thumbs.Refresh();
            _save.SetEnabled(_stage != null);
        }

        // Peças da janela ------------------------------------------------------------------

        private static Button Press(string text, string tip, Action click) {
            var b = ForgeTheme.Button(text, click);
            b.tooltip = tip;
            return b;
        }

        private static VisualElement Wrap(VisualElement parent, string title = null) {
            if (title != null) parent.Add(ForgeTheme.Text(title, "forge-section"));
            var w = new VisualElement();
            w.AddToClassList("forge-wrap");
            parent.Add(w);
            return w;
        }

        private Button State(VisualElement parent, string text, string tip, Func<bool> on, Action<StillShot> click) {
            var b = Press(text, tip, () => Change(null, click));
            _states.Add((b, on));
            parent.Add(b);
            return b;
        }

        /// <summary>Uma barra do Estúdio, com as mesmas contas, no visual desta foto.</summary>
        private void Same(VisualElement parent, Knob k, Func<bool> shown = null) {
            float Of(Func<float> get) { var v = k.normal; if (_shot != null) Studio.With(_shot.look, () => v = get()); return v; }
            var row = new KnobRow(new Knob { name = k.name, min = k.min, max = k.max, normal = k.normal, step = k.step, unit = k.unit, tip = k.tip, text = k.text, get = () => Of(k.get), home = () => Of(k.home), set = v => Change("estúdio " + k.name, s => Studio.With(s.look, () => k.set(v))) });
            _bars.Add((row, shown));
            parent.Add(row);
        }

        private void When(VisualElement e, Func<bool> shown) => _paints.Add(() => e.style.display = _shot != null && shown() ? DisplayStyle.Flex : DisplayStyle.None);

        private void MixPages(VisualElement page) {
            page.Add(ForgeTheme.Text("Tudo do Estúdio vale aqui, menos o que precisa do Play: física do cabelo e da roupa, menu do avatar, gestos do FX, elenco livre, ossos girados à mão e plataforma girando. Para isso, use Estúdio no Play, no alto.", "forge-hint"));
            var act = Wrap(page);
            act.Add(Press("Gerar outra", "A mesma ideia com outra pose, ângulo, luz e moldura. Desfazer volta à anterior", Another));
            var last = Press("Montagem do Estúdio", "", FromStudio);
            act.Add(last);
            _paints.Add(() => {
                last.SetEnabled(StudioModel.HasMontage);
                last.tooltip = StudioModel.HasMontage ? "Traz o que você deixou no Estúdio: " + StudioModel.MontageTitle : "Ainda não há nenhuma: ela é guardada quando você sai do Estúdio, no Play";
            });
            var parts = Wrap(page, "O que a foto pronta troca");
            foreach (var (part, name, note) in StudioModel.Parts) {
                var b = Press(name, note + ". A mesma escolha vale no Estúdio", () => { StudioModel.ToggleChange(part); Paint(); });
                _states.Add((b, () => StudioModel.Changes(part)));
                parts.Add(b);
            }
            foreach (var (name, note, mixes) in PhotoMix.Groups) {
                var shelf = Wrap(page, name);
                foreach (var m in mixes) {
                    var b = Press(m.name, m.note + (m.People > 1 ? $". Para {m.People}" : ""), () => { _rolled = null; Take(m); });
                    _states.Add((b, () => _shot.mix == m.name));
                    shelf.Add(b);
                }
            }
            page.Add(ForgeTheme.Text("Por palavras", "forge-section"));
            page.Add(ForgeTheme.Text($"Marque até {Words.Most} e a foto nasce do que elas têm em comum. As palavras do Estúdio não mudam.", "forge-hint"));
            var speak = Wrap(page);
            speak.Add(ForgeTheme.Button("Fazer a foto", Speak, true));
            speak.Add(Press("Limpar", "Desmarca todas", () => { _words.Clear(); Paint(); }));
            foreach (var (name, words) in Words.Shelves) {
                var shelf = Wrap(page, name);
                foreach (var w in words) {
                    var b = Press(w.name, "Marcar ou desmarcar", () => {
                        if (!_words.Remove(w)) { if (_words.Count >= Words.Most) _words.RemoveAt(0); _words.Add(w); }
                        Paint();
                    });
                    _states.Add((b, () => _words.Contains(w)));
                    shelf.Add(b);
                }
            }
        }

        private IEnumerable<PoseRecipe> Now => _shot == null ? Enumerable.Empty<PoseRecipe>() : _shot.Team is { } t ? t.seats.Select(p => p.pose) : StillSitter.Poses.Where(p => p.name == _shot.pose).Take(1);

        private SealLook Seal => _shot.SealOf(_sealOf);
        private void Reseal(string key, Action<SealLook> what) => Change(key, s => {
            var at = Mathf.Clamp(_sealOf, 0, Mathf.Max(0, s.seals.Count - 1));
            var next = s.SealOf(at).With(what);
            if (at == 0 || s.SealOf(at) == s.seal) s.seal = next;
            if (at < s.seals.Count) s.seals[at] = next;
        });

        private void SealPart(VisualElement page) {
            var box = new VisualElement();
            page.Add(box);
            When(box, () => Now.Any(r => r.seal));
            var who = Wrap(box, "Selo na mão");
            for (var i = 0; i < 3; i++) {
                var k = i;
                var b = Press("Selo " + (k + 1), "O selo que os botões abaixo mudam", () => { _sealOf = k; Paint(); });
                _states.Add((b, () => _sealOf == k));
                who.Add(b);
                When(b, () => _shot.Team is { } t && t.Count > k && t.seats[k].pose.seal && t.seats.Count(p => p.pose.seal && !p.pose.shares) > 1);
            }
            _paints.Add(() => { if (_shot != null && (_shot.Team is not { } t || _sealOf >= t.Count || !t.seats[_sealOf].pose.seal)) _sealOf = 0; });
            var forms = Wrap(box);
            for (var i = 0; i < SealLook.Forms.Length; i++) { var k = i; var b = Press(SealLook.Forms[i].name, SealLook.Forms[i].note, () => Reseal(null, l => l.form = k)); _states.Add((b, () => Seal.form == k)); forms.Add(b); }
            var colors = Wrap(box);
            for (var i = 0; i < SealLook.Colors.Length; i++) { var k = i; var b = Press(SealLook.Colors[i].name, "A cor do selo", () => Reseal(null, l => l.color = k)); _states.Add((b, () => Seal.color == k)); colors.Add(b); }
            var ids = new[] { SealLook.OfName, SealLook.OfText }.Concat(AvatarTraits.All.Select(t => t.id)).ToList();
            var pick = new DropdownField("O que diz", new[] { "Nome do avatar", "Texto livre" }.Concat(AvatarTraits.All.Select(t => t.name)).ToList(), 0);
            pick.RegisterValueChangedCallback(_ => { if (pick.index >= 0) Reseal(null, l => l.id = ids[pick.index]); });
            box.Add(pick);
            var text = new TextField("Texto do selo") { maxLength = 24 };
            text.RegisterValueChangedCallback(e => Reseal("texto do selo", l => { l.id = SealLook.OfText; l.text = e.newValue; }));
            box.Add(text);
            _paints.Add(() => {
                if (_shot == null) return;
                pick.SetValueWithoutNotify(pick.choices[Mathf.Max(0, ids.IndexOf(Seal.id))]);
                text.style.display = Seal.id == SealLook.OfText ? DisplayStyle.Flex : DisplayStyle.None;
                if (text.value != Seal.text) text.SetValueWithoutNotify(Seal.text ?? "");
            });
            var size = new KnobRow(new Knob { name = "Tamanho do selo", unit = "×", min = SealLook.MinScale, max = SealLook.MaxScale, normal = 1f, step = 0.05f, tip = "As mãos se ajeitam para o tamanho novo", get = () => _shot == null ? 1f : Seal.size, set = v => Reseal("tamanho do selo", l => l.size = v) });
            _bars.Add((size, null));
            box.Add(size);
            var item = Wrap(page, "Cor do guarda-chuva ou da flor");
            When(item, () => Now.Any(r => r.item == PoseItem.Umbrella || r.item == PoseItem.Rose));
            When(page[page.IndexOf(item) - 1], () => Now.Any(r => r.item == PoseItem.Umbrella || r.item == PoseItem.Rose));
            for (var i = 0; i < PoseProp.Paints.Length; i++) { var k = i; State(item, SealLook.Colors[i % SealLook.Colors.Length].name, "A cor do objeto da pose", () => _shot.item == k, s => s.item = k); }
        }

        private void Bar(VisualElement parent, string name, float min, float max, float normal, float step, string unit, Func<StillShot, float> get, Action<StillShot, float> set, string tip = null, Func<bool> shown = null, float show = 1f) {
            var key = name + parent.GetHashCode();
            var row = new KnobRow(new Knob { name = name, min = min * show, max = max * show, normal = normal * show, step = step, unit = unit, tip = tip, get = () => _shot == null ? 0f : get(_shot) * show, set = v => Change(key, s => set(s, v / show)) });
            _bars.Add((row, shown));
            parent.Add(row);
        }

        private void Percent(VisualElement parent, string name, float normal, Func<StillShot, float> get, Action<StillShot, float> set, string tip = null, Func<bool> shown = null, float max = 1f, float min = 0f) =>
            Bar(parent, name, min, max, normal, 1f, "%", get, set, tip, shown, 100f);

        private void PosePage(VisualElement page) {
            var any = Wrap(page);
            State(any, "Como está na cena", "O corpo do jeito que está na sua cena", () => _shot.pose == "" && _shot.team == "", s => s.Pose(""));
            State(any, "Espelhar", "O que o braço direito fazia passa para o esquerdo. Não vale em dupla nem em trio", () => _shot.flip, s => { if (s.team == "") s.flip = !s.flip; });
            State(any, "Variar a pose", "Outra versão da mesma pose, que cabe no corpo do seu avatar. Não vale em dupla nem em trio", () => _shot.twist != "", s => s.twist = _stage.Vary(s, 0.5f));
            State(any, "Pose original", "Tira a variação", () => false, s => s.twist = "");
            Percent(page, "Momento", 0.25f, s => s.at, (s, v) => s.at = v, "Em que ponto do movimento a foto para", () => Now.Any(r => r.moves));
            SealPart(page);
            foreach (var (name, teams) in new[] { ("Duplas", StudioModel.Duos), ("Trios", StudioModel.Trios), ("Dupla e trio com selo", StudioModel.SealTeams), ("Românticas", StudioModel.Loves), ("De filme", StudioModel.Films) }) {
                var shelf = Wrap(page, name);
                foreach (var t in teams) State(shelf, t.name, t.note + $". Para {t.Count}", () => _shot.team == t.name, s => { s.Group(t); s.Frame(s.frame); });
            }
            foreach (var (name, poses) in StillSitter.Shelves) {
                var shelf = Wrap(page, name);
                foreach (var p in poses) State(shelf, p.name, p.moves ? "Movimento: escolha o momento na barra de cima" : "Pose do Forge", () => _shot.team == "" && _shot.pose == p.name, s => s.Pose(p.name));
            }
            foreach (var left in new[] { true, false }) {
                var hand = Wrap(page, left ? "Mão esquerda" : "Mão direita");
                State(hand, "Da pose", "A mão que combina com a pose", () => (left ? _shot.left : _shot.right) < 0, s => { if (left) s.left = -1; else s.right = -1; });
                for (var i = 0; i < HandShape.All.Length; i++) {
                    var k = i;
                    State(hand, HandShape.All[i].name, "Fica assim em qualquer pose", () => (left ? _shot.left : _shot.right) == k, s => { if (left) s.left = k; else s.right = k; });
                }
            }
            var gaze = Wrap(page, "Olhar");
            State(gaze, "Para a câmera", "A cabeça e os olhos seguem a câmera", () => _shot.looks, s => s.looks = !s.looks);
            Percent(page, "Cabeça", 0.35f, s => s.head, (s, v) => s.head = v, "Quanto a cabeça vira para a câmera", () => _shot.looks);
            Percent(page, "Olhos", 1f, s => s.eyes, (s, v) => s.eyes = v, "Quanto os olhos viram para a câmera", () => _shot.looks);
        }

        private void FacePage(VisualElement page) {
            _cards = Wrap(page, "Expressões");
            Percent(page, "Força", 1f, s => s.cardPower, (s, v) => s.cardPower = v, "Quanto da expressão aparece", () => _shot.card != "");
            page.Add(ForgeTheme.Text("Formas do rosto", "forge-section"));
            page.Add(_shapeFind = new TextField("Buscar") { tooltip = "Parte do nome da forma" });
            _shapeFind.RegisterValueChangedCallback(_ => Shapes());
            Wrap(page).Add(Press("Limpar formas", "As formas mexidas à mão voltam ao que eram", () => { Change(null, s => s.shapes.Clear()); Shapes(); }));
            page.Add(_shapes = new VisualElement());
        }

        private void CameraPage(VisualElement page) {
            Bar(page, "Girar em volta", -180f, 180f, 0f, 1f, "°", s => s.orbit, (s, v) => s.orbit = v, "Ou arraste a foto");
            Bar(page, "De cima", -40f, 80f, 3f, 1f, "°", s => s.pitch, (s, v) => s.pitch = v, "Negativo olha de baixo");
            Percent(page, "Distância", 1f, s => s.distance, (s, v) => s.distance = v, "Ou use a roda do mouse sobre a foto", null, 3f, 0.3f);
            Bar(page, "Para os lados", -1.5f, 1.5f, 0f, 0.01f, "m", s => s.slide, (s, v) => s.slide = v, "Ou arraste a foto com o botão direito");
            Bar(page, "Altura", -1.5f, 1.5f, 0f, 0.01f, "m", s => s.lift, (s, v) => s.lift = v);
            Bar(page, "Inclinar", -45f, 45f, 0f, 1f, "°", s => s.roll, (s, v) => s.roll = v);
            Bar(page, "Lente", 10f, 90f, 28f, 1f, "°", s => s.fov, (s, v) => s.fov = v, "Maior: lente aberta, que aumenta o que está perto");
            var angles = Wrap(page, "Ângulos prontos");
            foreach (var a in CameraShot.All) {
                var b = State(angles, a.name, a.note, () => _shot.angle == a.name, s => s.Angle(a, _stage.Eye));
                // Por cima do ombro precisa de dupla.
                if (a.shoulder) _paints.Add(() => b.SetEnabled(_shot != null && _shot.team != ""));
            }
            var file = Wrap(page, "Arquivo");
            for (var i = 0; i < ModelCamera.Sizes.Length; i++) {
                var k = i;
                var b = Press($"{ModelCamera.Sizes[i].x} × {ModelCamera.Sizes[i].y}", i == 0 ? "O tamanho exato que o SDK envia" : "Maior que o do SDK, que reduz sozinho", () => { ModelCamera.Size = k; Paint(); });
                _states.Add((b, () => ModelCamera.Size == k));
                file.Add(b);
            }
            page.Add(ForgeTheme.Text("O tamanho e a pasta são os mesmos do Estúdio.", "forge-hint"));
        }

        private void BackPage(VisualElement page) {
            VisualElement looks = Wrap(page, "Visuais"), scenes = Wrap(page, "Cenários");
            for (var i = 0; i < Studio.Presets.Length; i++) {
                var k = i;
                State(Studio.Presets[i].scene ? scenes : looks, Studio.Presets[i].name, Studio.Presets[i].note, () => _shot.look.preset == k && _shot.look.mix == 0, s => s.Dress(k));
            }
            var luck = Wrap(page);
            luck.Add(Press("Aleatório", "Sorteia fundo, cores, lugar, efeitos e luzes. Cada clique faz outro", () => Change(null, s => (s.look, s.sky, s.skyFile) = (Studio.With(s.look, Studio.Shuffle), -1, null))));
            foreach (var (name, hue) in Studio.Paints) luck.Add(Press(name, "Pinta o visual inteiro nesta cor", () => Change(null, s => Studio.With(s.look, () => Studio.PaintAll(hue)))));
            var easy = new VisualElement();
            page.Add(easy);
            foreach (var k in Studio.EasyKnobs.Take(2)) Same(easy, k);
            var backs = Wrap(page, "Fundo");
            for (var i = 0; i < 3; i++) { var k = (StudioBack)i; State(backs, Studio.BackNames[i], Studio.BackNotes[i], () => _shot.look.back == k, s => s.look.back = k); }
            State(backs, "Três cores", "Desligado, a cor do meio é calculada", () => _shot.look.three, s => s.look.three = !s.look.three);
            var skies = Wrap(page, "Céu em imagem");
            for (var i = 0; i < Skies.Count; i++) { var k = i; State(skies, Skies.NameOf(i), Skies.NoteOf(i), () => _shot.look.back == StudioBack.Image && _shot.sky == k, s => (s.look.back, s.sky, s.skyFile) = (StudioBack.Image, k, null)); }
            var file = new ObjectField("Imagem do projeto") { objectType = typeof(Texture), allowSceneObjects = false, tooltip = "Uma imagem em volta de tudo, como um HDRI. O arquivo não muda" };
            file.RegisterValueChangedCallback(e => Change(null, s => {
                s.skyFile = e.newValue as Texture;
                s.sky = -1;
                s.look.back = s.skyFile != null ? StudioBack.Image : StudioBack.Gradient;
            }));
            _paints.Add(() => { if (_shot != null) file.SetValueWithoutNotify(_shot.skyFile); });
            page.Add(file);
            var places = Wrap(page, "Lugar em volta");
            for (var i = 0; i < Studio.SceneNames.Length; i++) { var k = (StudioScene)i; State(places, Studio.SceneNames[i], "O que fica em volta da plataforma", () => _shot.look.scene == k, s => s.look.scene = k); }
            var props = Wrap(page, "Peça de luz");
            for (var i = 0; i < Studio.PropNames.Length; i++) { var k = (StudioProp)i; State(props, Studio.PropNames[i], "Atrás de quem posa", () => _shot.look.prop == k, s => s.look.prop = k); }
            var extra = Wrap(page, "Cena");
            foreach (var (name, k) in new[] { ("Nada a mais", StudioExtra.None), ("Mesa", StudioExtra.Table), ("Telhado", StudioExtra.Roof) }) State(extra, name, "Móvel ou parede das cenas prontas", () => _shot.look.extra == k, s => s.look.extra = k);
            var scene = new VisualElement();
            page.Add(scene);
            Same(scene, Studio.Rain);
            Percent(scene, "Explosão de luz", 0f, s => s.look.burst, (s, v) => s.look.burst = v, "Atrás de quem posa, como em cartaz de filme");
            page.Add(ForgeTheme.Text("Trocar aqui não muda o visual guardado no Estúdio.", "forge-hint"));
            page.Add(ForgeTheme.Text("Cores", "forge-section"));
            var tints = new (string name, Func<StudioLook, Tint> of)[] { ("Fundo, embaixo", s => s.a), ("Fundo, meio", s => s.b), ("Fundo, alto", s => s.c), ("Chão", s => s.floor), ("Orbes", s => s.orbTint), ("Partículas", s => s.dustTint), ("Peça de luz", s => s.propTint), ("Lugar", s => s.sceneTint) };
            foreach (var (name, of) in tints) {
                var c = new ColorField(name) { showAlpha = false };
                c.RegisterValueChangedCallback(e => Change("cor " + name, s => of(s.look).Rgb = e.newValue));
                _paints.Add(() => { if (_shot?.look != null) c.SetValueWithoutNotify(of(_shot.look).Rgb); });
                page.Add(c);
            }
            page.Add(ForgeTheme.Text("Ajustes", "forge-section"));
            foreach (var k in Studio.BackKnobs.Take(3)) Same(page, k);
            Same(page, Studio.BackKnobs[4], () => _shot.look.back == StudioBack.Image);
            foreach (var k in Studio.AirKnobs.Skip(1).Take(2)) Same(page, k, () => _shot.look.orbs > 0f);
            Percent(page, "Névoa", 0f, s => s.look.fog, (s, v) => s.look.fog = v);
            Percent(page, "Reflexo do chão", 0.35f, s => s.look.gloss, (s, v) => s.look.gloss = v);
            Bar(page, "Orbes", 0f, 160f, 0f, 1f, "", s => s.look.orbs, (s, v) => s.look.orbs = v);
            Bar(page, "Partículas", 0f, 400f, 0f, 1f, "", s => s.look.dust, (s, v) => s.look.dust = v);
            Percent(page, "Peça de luz", 1f, s => s.look.propPower, (s, v) => s.look.propPower = v, null, () => _shot.look.prop != StudioProp.None || _shot.look.scene != StudioScene.None, 2f);
            Percent(page, "Brilho em volta das luzes", 0.3f, s => s.look.bloom, (s, v) => s.look.bloom = v, null, null, 2f);
            Percent(page, "Cantos escuros", 0.25f, s => s.look.vignette, (s, v) => s.look.vignette = v);
            Percent(page, "Barras de cinema", 0f, s => s.look.bars, (s, v) => s.look.bars = v);
            Bar(page, "Exposição", -2f, 2f, 0f, 0.1f, "", s => s.look.bright, (s, v) => s.look.bright = v);
        }

        private void LightPage(VisualElement page) {
            var sets = Wrap(page, "Luzes prontas");
            foreach (var set in Studio.LightSets.Concat(Studio.MoreLights)) State(sets, set.name, set.note, () => false, s => set.set(s.look));
            page.Add(ForgeTheme.Text("Luz geral", "forge-section"));
            Percent(page, "De frente", 0.6f, s => s.look.sun, (s, v) => s.look.sun = v, null, null, 2f);
            Percent(page, "De todos os lados", 0.8f, s => s.look.ambient, (s, v) => s.look.ambient = v, null, null, 2f);
            for (var i = 0; i < 3; i++) {
                var k = i;
                var one = Wrap(page, Lab.LightNames[i]);
                State(one, "Ligada", "Ligar ou desligar esta luz", () => _shot.look.Light(k).on, s => s.look.Light(k).on = !s.look.Light(k).on);
                State(one, "Sombra", "Esta luz faz sombra", () => _shot.look.Light(k).shadow, s => s.look.Light(k).shadow = !s.look.Light(k).shadow);
                bool On() => _shot.look.Light(k).on;
                var box = new VisualElement();
                page.Add(box);
                Bar(box, "Força", 0f, 10f, 1f, 0.1f, "", s => s.look.Light(k).power, (s, v) => s.look.Light(k).power = v, null, On);
                Bar(box, "Temperatura", 1500f, 12000f, 6500f, 100f, "K", s => s.look.Light(k).kelvin, (s, v) => s.look.Light(k).kelvin = v, "Baixa é quente, alta é azulada", On);
                Bar(box, "Em volta", -180f, 180f, 0f, 1f, "°", s => Mathf.DeltaAngle(0f, s.look.Light(k).around), (s, v) => s.look.Light(k).around = v, "0 é de frente, 180 é de trás", On);
                Bar(box, "Altura", 0f, 4f, 2f, 0.1f, "m", s => s.look.Light(k).height, (s, v) => s.look.Light(k).height = v, null, On);
                Percent(box, "Cor", 0f, s => s.look.Light(k).tint, (s, v) => s.look.Light(k).tint = v, "Quanto a luz é colorida", On);
                Bar(box, "Matiz", 0f, 360f, 0f, 1f, "°", s => s.look.Light(k).hue * 360f, (s, v) => s.look.Light(k).hue = v / 360f, "0 vermelho, 120 verde, 240 azul", () => On() && _shot.look.Light(k).tint > 0f);
            }
        }

        private void FinishPage(VisualElement page) {
            Wrap(page).Add(Press("Tirar tudo", "Sem filtro, desfoque, brilho nem efeitos", () => Change(null, s => s.finish = new PhotoFinish())));
            var filters = Wrap(page, "Cor");
            for (var i = 0; i < Finish.Filters.Length; i++) { var k = i; State(filters, Finish.Filters[i].name, Finish.Filters[i].note, () => _shot.finish.filter == k, s => s.finish.filter = k); }
            var tone = new VisualElement();
            page.Add(tone);
            Percent(tone, "Força do filtro", 1f, s => s.finish.filterPower, (s, v) => s.finish.filterPower = v, null, () => _shot.finish.filter > 0);
            Percent(tone, "Mais cor", 0f, s => s.finish.color, (s, v) => s.finish.color = v, null, null, 1f, -1f);
            Percent(tone, "Contraste", 0f, s => s.finish.contrast, (s, v) => s.finish.contrast = v, null, null, 1f, -1f);
            Percent(tone, "Quente", 0f, s => s.finish.warm, (s, v) => s.finish.warm = v, "Negativo deixa frio", null, 1f, -1f);
            var blurs = Wrap(page, "Desfoque");
            for (var i = 0; i < Finish.Blurs.Length; i++) { var k = i; State(blurs, Finish.Blurs[i].name, Finish.Blurs[i].note, () => _shot.finish.blur == k, s => s.finish.blur = k); }
            Percent(page, "Força do desfoque", 0.5f, s => s.finish.blurPower, (s, v) => s.finish.blurPower = v, null, () => _shot.finish.blur > 0);
            var glows = Wrap(page, "Brilho");
            for (var i = 0; i < Finish.Glows.Length; i++) { var k = i; State(glows, Finish.Glows[i].name, Finish.Glows[i].note, () => _shot.finish.glow == k, s => s.finish.glow = k); }
            Percent(page, "Força do brilho", 0.5f, s => s.finish.glowPower, (s, v) => s.finish.glowPower = v, null, () => _shot.finish.glow > 0);
            var fx = Wrap(page, "Efeitos");
            for (var i = 0; i < Finish.Effects.Length; i++) { var k = i; State(fx, Finish.Effects[i].name, Finish.Effects[i].note, () => _shot.finish.Has(k), s => s.finish.fx ^= 1 << k); }
            for (var i = 0; i < Finish.Effects.Length; i++) { var k = i; Percent(page, Finish.Effects[i].name, 0.5f, s => s.finish.power[k], (s, v) => s.finish.power[k] = v, null, () => _shot.finish.Has(k)); }
        }

        private void PiecePage(VisualElement page) {
            page.Add(ForgeTheme.Text("Vale só na foto. O avatar e os materiais dele não mudam.", "forge-hint"));
            page.Add(_pieceFind = new TextField("Buscar") { tooltip = "Parte do nome da peça" });
            _pieceFind.RegisterValueChangedCallback(_ => Pieces());
            Wrap(page).Add(Press("Peças como na cena", "Volta a mostrar o que está à vista na cena, com os materiais dele", () => { Change(null, s => { s.on.Clear(); s.off.Clear(); s.swaps.Clear(); }); Pieces(); }));
            page.Add(_pieces = new VisualElement());
        }

        // O que depende do avatar ----------------------------------------------------------

        private void Fill() {
            _avatars = ForgePlayLauncher.Avatars();
            _who.choices = _avatars.Select((a, i) => (i + 1) + ". " + a.name).ToList();
            _who.SetValueWithoutNotify(Array.IndexOf(_avatars, _avatar) is var at && at >= 0 ? _who.choices[at] : _avatar.name);
            // As expressões são as que este avatar consegue fazer.
            _states.RemoveAll(s => _cards.Contains(s.button));
            _cards.Clear();
            State(_cards, "Como na cena", "Sem expressão do Forge", () => _shot.card == "", s => s.card = "");
            foreach (var c in _stage.cards) State(_cards, c.title, "Expressão pronta, com as formas do seu avatar", () => _shot.card == c.title, s => s.card = c.title);
            if (_stage.cards.Count == 0) _cards.Add(ForgeTheme.Text("O avatar não tem formas de Face Tracking que o Forge conheça. Use as formas por nome, abaixo.", "forge-hint"));
            Shapes();
            Pieces();
        }

        private void Shapes() {
            if (_shapes == null || _stage == null) return;
            _shapes.Clear();
            _bars.RemoveAll(b => b.row.panel == null && b.row.parent == null || b.row.userData as string == "forma");
            var find = _shapeFind.value.Trim();
            var all = _stage.pieces.Where(p => p.renderer is SkinnedMeshRenderer s && s.sharedMesh != null).SelectMany(p => Enumerable.Range(0, ((SkinnedMeshRenderer)p.renderer).sharedMesh.blendShapeCount)
                .Select(i => (piece: p, index: i, name: ((SkinnedMeshRenderer)p.renderer).sharedMesh.GetBlendShapeName(i)))).Where(x => x.name.Any(char.IsLetter));
            bool Touched((StillSitter.Piece piece, int index, string name) x) => _shot.shapes.Any(h => h.piece == x.piece.id && h.name == x.name);
            var show = all.Where(x => Touched(x) || find != "" && x.name.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0).OrderByDescending(Touched).ToArray();
            foreach (var x in show.Take(MaxShapes)) {
                var (piece, index, name) = x;
                var mesh = (SkinnedMeshRenderer)piece.renderer;
                var normal = _stage.Natural(mesh, index);
                StillShot.Shape Mine(StillShot s) => s.shapes.Find(h => h.piece == piece.id && h.name == name);
                Percent(_shapes, name, normal, s => Mine(s)?.value ?? normal, (s, v) => {
                    var had = Mine(s);
                    if (had == null) s.shapes.Add(had = new StillShot.Shape { piece = piece.id, name = name });
                    had.value = v;
                }, "Peça: " + piece.name);
                _bars[_bars.Count - 1].row.userData = "forma";
                _bars[_bars.Count - 1].row.Tick();
            }
            if (show.Length > MaxShapes) _shapes.Add(ForgeTheme.Text($"Mais {show.Length - MaxShapes}. Escreva mais do nome.", "forge-hint"));
            else if (show.Length == 0) _shapes.Add(ForgeTheme.Text(find == "" ? "Escreva parte do nome para ver as barras." : "Nenhuma forma com esse nome.", "forge-hint"));
        }

        private bool Shown(StillSitter.Piece p) => p.shown ? !_shot.off.Contains(p.id) : _shot.on.Contains(p.id);

        internal void Toggle(StillSitter.Piece p) {
            Change(null, s => {
                var list = p.shown ? s.off : s.on;
                if (!list.Remove(p.id)) list.Add(p.id);
            });
            Pieces();
        }

        private void Pieces() {
            if (_pieces == null || _stage == null) return;
            _pieces.Clear();
            var find = _pieceFind.value.Trim();
            foreach (var p in _stage.pieces) {
                if (find != "" && p.name.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0 && p.home.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var row = new VisualElement();
                row.AddToClassList("forge-row");
                var on = Shown(p);
                var eye = Press(on ? "À vista" : "Escondida", on ? "Esconder na foto" : "Mostrar na foto", () => Toggle(p));
                eye.style.width = 88f;
                eye.EnableInClassList("forge-on", on);
                row.Add(eye);
                var name = ForgeTheme.Text(p.name, "forge-param-name");
                name.tooltip = p.id;
                row.Add(name);
                var open = _openPiece == p.id;
                row.Add(Press(open ? "Fechar" : "Materiais", "Trocar material ou textura desta peça, só na foto", () => { _openPiece = open ? "" : p.id; Pieces(); }));
                _pieces.Add(row);
                if (!open) continue;
                for (var i = 0; i < p.materials.Length; i++) {
                    var k = i;
                    var box = ForgeTheme.Card(p.materials[i] != null ? p.materials[i].name : "Sem material");
                    var had = _shot.SwapOf(p.id, i);
                    var skin = new ObjectField("Material") { objectType = typeof(Material), allowSceneObjects = false, value = had?.material != null ? had.material : p.materials[i] };
                    skin.RegisterValueChangedCallback(e => { Change(null, s => s.SwapOf(p.id, k, true).material = e.newValue == p.materials[k] ? null : e.newValue as Material); Pieces(); });
                    box.Add(skin);
                    var worn = had?.material != null ? had.material : p.materials[i];
                    if (StillSitter.Paints(worn)) {
                        var image = new ObjectField("Textura principal") { objectType = typeof(Texture), allowSceneObjects = false, value = had?.texture != null ? had.texture : worn.mainTexture };
                        image.RegisterValueChangedCallback(e => { Change(null, s => s.SwapOf(p.id, k, true).texture = e.newValue == worn.mainTexture ? null : e.newValue as Texture); Pieces(); });
                        box.Add(image);
                    }
                    box.Add(Press("Voltar ao do avatar", "Tira a troca deste material", () => { Change(null, s => s.swaps.RemoveAll(w => w.piece == p.id && w.slot == k)); Pieces(); }));
                    _pieces.Add(box);
                }
            }
            if (_pieces.childCount == 0) _pieces.Add(ForgeTheme.Text("Nenhuma peça com esse nome.", "forge-hint"));
        }
    }
}
