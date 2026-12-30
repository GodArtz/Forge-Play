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
    public sealed partial class StillWindow : ForgeWindow {
        private const int MaxShapes = 30, MaxPast = 60;
        private const string TabKey = "GodArtz.Forge.Play.StillTab";
        private const int FramePage = 7, ThemePageAt = 10;
        private const string FlatKey = "GodArtz.Forge.Play.StillFlat";
        private static readonly string[] Tabs = { "Prontas", "Pose", "Rosto", "Câmera", "Fundo", "Luz", "Filtros", "Textos", "Roupas", "Contorno", "Cores" };
        private static readonly string[] TabNotes = {
            "Fotos prontas, fotos por palavras e a montagem do Estúdio", "Poses, dupla, trio, selo, mãos e olhar", "Expressões e formas do rosto", "Enquadramento, ângulos e tamanho do arquivo", "Visuais, lugares, céus, efeitos e cores", "Luzes prontas e cada luz por si",
            "Cor, desfoque, brilho e efeitos", "Ícones, moldura, selos e textos por cima da foto", "Clicar na roupa para tirar, mover e trocar a textura, e os botões do menu do avatar",
            "Linha em volta de quem posa: branca, preta, de duas cores ou com brilho",
            "A foto inteira no tom do avatar e da roupa: fundo, luz, contorno, textos e selos"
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
        /// <summary>Modo 2D: a foto responde aos textos, selos e molduras. Fora dele, ao personagem e à câmera.</summary>
        private bool _flat;
        private int _lastSolid = 1, _lastFlat = FramePage;
        private Label _mode, _how;

        internal bool FlatMode => _flat;
        internal int Page => _tab;

        private readonly List<(Button button, Func<bool> on)> _states = new List<(Button, Func<bool>)>();
        private readonly List<(KnobRow row, Func<bool> shown)> _bars = new List<(KnobRow, Func<bool>)>();
        private readonly List<Action> _paints = new List<Action>();
        private readonly VisualElement[] _pages = new VisualElement[Tabs.Length];
        private ThumbBox _thumbs;
        private VisualElement _frame, _main, _side, _shapes, _cards;
        private Image _view;
        private Label _status, _empty;
        private DropdownField _who;
        private Button _undo, _redo, _save, _confirm, _all;
        private TextField _shapeFind;
        private VRCAvatarDescriptor[] _avatars = Array.Empty<VRCAvatarDescriptor>();

        protected override string Title => "Forge Modo foto";
        protected override string Subtitle => "Fotografe o avatar sem entrar no Play. A cena e o avatar não mudam";

        [MenuItem("GodArtz/Forge Play/Photo mode (no Play)", priority = 21)]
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
            _flat = _tab == 0 ? SessionState.GetBool(FlatKey, false) : IsFlat(_tab);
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
            Unmini();
            _stage?.Dispose();
            _stage = null;
            Unthumb();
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
            if (Thumb.Lent) (Thumb.Editing, Thumb.Ruled, Thumb.Person) = (_flat && !_clean, _tab == FramePage, Who + 1);
            FlyStep();
            if (_stage != null && _stage.Alive && _shot != null && Thumb.Lent) Flow();
            if (_stage != null && !_stage.Alive) Close_();
            if (_stage == null && !_failed) Begin();
            if (_stage != null && !_dirty && !_lay) { Dress(); Minis(); }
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
                var shot = Peeking ? _peek.shot : _shot;
                if (_dirty || !_stage.Again(shot, _picture)) {
                    // As partículas de uma cópia nova só aparecem alguns quadros depois.
                    _dirty = _again-- > 0;
                    _stage.Still = _rig.Dragging || _flying;
                    _stage.Draw(shot, _picture);
                    _rig.Redraw();
                    if (Lighting) _pins.Redraw();
                    // Espiar uma escolha não muda a foto: as pequenas continuam valendo.
                    if (!Peeking) _age++;
                    _drawnAt = EditorApplication.timeSinceStartup;
                    _stage.Moved();
                    _stale = true;
                }
                _lay = false;
                if (!_stage.Laid) _status.text = Tx.T("Este Unity não desenhou a moldura fora do Play. No Estúdio, no Play, ela aparece.");
            } catch (Exception e) {
                Debug.LogException(e);
                Fail("A foto não pôde ser desenhada: " + e.Message);
                return;
            }
            _view.image = _picture;
            _view.MarkDirtyRepaint();
            // A roupa pode ter mudado: as cores mostradas são as dela.
            if (_tab == ThemePageAt && !_rig.Dragging && Theme.Follow(Worn)) Paint();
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
            _thumbs.Redraw();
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
            Tx.Put(_empty, text);
            _empty.EnableInClassList("forge-warning", text != "");
            _empty.style.display = text == "" ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // Mudar e voltar -------------------------------------------------------------------

        private static readonly StillLayer[] LayerKinds = { StillLayer.Filters, StillLayer.Line, StillLayer.Lights, StillLayer.Back };

        /// <param name="key">O que muda aos poucos, como uma barra, volta de uma vez só.</param>
        internal void Change(string key, Action<StillShot> what) {
            if (_stage == null) return;
            _soon?.Pause();
            Unpeek();
            Sync();
            var now = EditorApplication.timeSinceStartup;
            if (key == null || key != _last || now - _when > 0.9 && _rig?.Dragging != true && !Holding) {
                _past.Add(JsonUtility.ToJson(_shot));
                if (_past.Count > MaxPast) _past.RemoveAt(0);
                _next.Clear();
            }
            (_last, _when) = (key, now);
            var team = _shot.team;
            var off = _shot.off;
            // Uma camada escondida em que se mexeu volta a aparecer: senão a mudança não seria vista.
            var seen = off == 0 ? null : LayerKinds.Select(l => (off & (int)l) != 0 ? StillLayers.Mark(_shot, l) : null).ToArray();
            StillLayers.Guard(_shot, () => what(_shot));
            for (var i = 0; seen != null && i < seen.Length; i++) if (seen[i] != null && seen[i] != StillLayers.Mark(_shot, LayerKinds[i])) _shot.off &= ~(int)LayerKinds[i];
            // Um grupo novo começa com rosto e roupa iguais para todos.
            if (_shot.team != "" && _shot.team != team) _every = true;
            else if (_shot.Count < 2) _every = false;
            // O que foi corrigido deixa de valer quando a pose muda.
            Unfix();
            _dirty = true;
            Paint();
        }

        /// <summary>As peças da moldura passam a ser as desta foto.</summary>
        private void Lend() {
            Thumb.Lend(_shot.thumb, _shot.thumbOn);
            Thumb.Ask = () => _stage?.Faces(_shot) ?? Array.Empty<FaceSpot>();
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
            if (_shot.Count < 2) _every = false;
            // Os clones que voltaram precisam existir antes de alguém escolher um.
            _stage?.Pose(_shot);
            _rig.Settle();
            FillOne();
            Paint();
        }

        private static StillShot Read(string json) => string.IsNullOrEmpty(json) ? StillShot.Fresh() : JsonUtility.FromJson<StillShot>(json);
        /// <summary>Há edição que ainda não foi confirmada.</summary>
        internal bool Pending => _shot != null && JsonUtility.ToJson(_shot) != (_base == "" ? _first : _base);
        [SerializeField] private string _first = "";

        /// <summary>Volta ao último Confirmar, à última foto pronta ou ao começo. Desfazer traz a edição de volta.</summary>
        internal void UndoAll() {
            Swap(Read(_base));
            _status.text = Tx.T("Tudo desfeito. Desfazer traz a edição de volta");
        }

        /// <summary>O que se vê agora vira o ponto de volta. O filtro e os ícones confirmados continuam ao trocar de foto pronta.</summary>
        internal void Confirm() {
            if (_stage == null) return;
            Sync();
            Thumb.KeepMine();
            _shot.thumb = Thumb.Snapshot();
            _kept = JsonUtility.ToJson(_shot.finish);
            _base = JsonUtility.ToJson(_shot);
            _status.text = Tx.T("Confirmado. Desfazer tudo volta para cá, e as fotos prontas mantêm o seu filtro e os seus ícones");
            Paint();
        }

        /// <summary>Uma foto pronta, como no Estúdio.</summary>
        /// <param name="dress">O visual, quando ela foi feita por palavras.</param>
        /// <param name="lucky">Sorteada: variada como Gerar outra, mas é uma foto nova.</param>
        internal void Take(PhotoMix m, WordPhoto dress = null, bool lucky = false) {
            if (_stage == null) return;
            var parts = StudioModel.Parts.Where(p => StudioModel.Changes(p.part)).Aggregate((MixPart)0, (a, p) => a | p.part);
            // Quem está travado não troca de pose, de rosto nem de lugar.
            var held = _shot.Everyone.Any(o => o.held);
            if (held) parts &= ~(MixPart.Pose | MixPart.Face);
            var another = m.root != null && !lucky;
            // Outra versão da mesma foto mantém os ajustes; uma foto nova só leva o que foi confirmado.
            Change(null, s => {
                s.Use(m, parts, _stage.Eye, m.root != null, dress);
                if (m.root != null && (parts & MixPart.Pose) != 0) s.twist = _stage.Vary(s, 0, 0.5f);
                if (!another) s.finish = _kept == "" ? new PhotoFinish() : JsonUtility.FromJson<PhotoFinish>(_kept);
                // O que a foto pronta trouxe aparece, menos o que está travado.
                s.off &= s.locks | (another ? (int)(StillLayer.Filters | StillLayer.Line) : 0) | ((parts & MixPart.Look) == 0 ? (int)(StillLayer.Lights | StillLayer.Back) : 0);
            });
            if ((parts & MixPart.Thumb) != 0) {
                var own = Thumb.Own(another || lucky);
                var frame = m.said ? StudioModel.Frame(m.thumb, _shot.look) : StudioModel.FrameOf(m, m.root != null, _shot.look);
                var made = frame.ToArray();
                Thumb.Use(frame, true, lucky);
                Thumb.PutBack(own);
                if (ThumbPops.Named(m.thumb) is { } pop) {
                    pop.Fit(made, _stage.Spots(_shot));
                    Thumb.Popped(m.thumb, made);
                    Thumb.Settled(made);
                }
                Thumb.Arrange(Bodies(), true);
                (_shot.thumb, _shot.thumbOn) = (Thumb.Snapshot(), Thumb.On);
            }
            if ((Theme.Use & Theme.Part.Always) != 0) StillLayers.Guard(_shot, () => Tune(Theme.Last));
            Renew();
            _base = JsonUtility.ToJson(_shot);
            _status.text = Tx.T(m.name + (lucky ? ": foto sorteada. Desfazer volta à anterior" : another ? ": outra versão. Desfazer volta à anterior" : held ? ". Quem está travado ficou como estava" : ". Mude o que quiser com as ferramentas"));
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
            if (_words.Count == 0) { _status.text = Tx.T("Marque pelo menos uma palavra"); return; }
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
            _status.text = Tx.T("Montagem do Estúdio: " + m.title + ". A roupa e as cores do menu dela só valem no Play");
            Paint();
        }

        internal void Undo() => Step(_past, _next);
        internal void Redo() => Step(_next, _past);

        private void Unfix() {
            _fixing = Fixing.No;
            if (_fixed != null) _fixed.text = "";
        }

        private void Step(List<string> from, List<string> to) {
            Sync();
            if (from.Count == 0) return;
            Unfix();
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
            if (!ModelCamera.Inside(folder)) { _status.text = Tx.T("A pasta precisa ficar dentro de Assets."); return null; }
            try {
                Sync();
                Rest();
                var size = ModelCamera.Sizes[ModelCamera.Size];
                var path = _stage.Save(_shot, folder, size);
                _status.text = Tx.T($"Salva: {Path.GetFileName(path)} ({size.x} × {size.y})");
                EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));
                _dirty = true;
                return path;
            } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) {
                _status.text = Tx.T("A foto não foi salva: " + e.Message);
                return null;
            }
        }

        // Mouse e teclado na foto ----------------------------------------------------------

        /// <summary>Dois cliques: em cima de um texto ou selo abre o 2D com ele escolhido; fora deles, volta ao 3D.</summary>
        internal void Twice(Vector2 at) {
            if (_stage == null) return;
            var p = _shot.thumbOn ? _stage.Sheet.At(new Vector2(at.x * ThumbArt.Wide, at.y * ThumbArt.High)) : null;
            if (p != null && _flat) {
                // Dois cliques num texto que já está no 2D: escrever nele.
                if (!Thumb.Worded(p)) return;
                Go(FramePage);
                Thumb.Select(p);
                Sync();
                _thumbs.Refresh();
                _thumbs.Write();
                return;
            }
            if (p == null && !_flat) return;
            _flat = p != null;
            Go(_flat ? FramePage : _lastSolid);
            if (_flat) Thumb.Select(p);
        }

        private void Drags() {
            var hold = -1;
            Vector2 At(Vector2 p) => new Vector2(p.x / Mathf.Max(1f, _view.layout.width), p.y / Mathf.Max(1f, _view.layout.height));
            _view.RegisterCallback<PointerDownEvent>(e => {
                if (_stage == null || hold >= 0) return;
                _view.Focus();
                if (e.button == 0 && e.clickCount == 2 && !Dressing) {
                    var was = _flat;
                    Twice(At(e.localPosition));
                    if (was != _flat) { e.StopPropagation(); return; }
                    // Dois cliques no corpo, de qualquer página do 3D: a pose, com aquela parte escolhida.
                    if (!_flat && _tab != 1 && _stage.Human && _rig.Pick(e.localPosition)) { RigOn = true; Go(1); e.StopPropagation(); return; }
                }
                Unpeek();
                hold = e.button;
                // Cada arrasto é um passo só para desfazer, e não se junta com o de antes.
                _last = null;
                _moved = 0f;
                if (hold == 1 && !_flat) FlyStart();
                var lamp = hold == 0 && !e.shiftKey && !e.altKey && SeizeLamp(e.localPosition);
                _bone = !lamp && hold == 0 && !e.shiftKey && !e.altKey && Rigging && _rig.Press(e.localPosition);
                var join = e.shiftKey || e.ctrlKey || e.commandKey;
                // A moldura cerca a foto: um arrasto que começa nela é para escolher as de dentro.
                _edge = hold == 0 && !_clean && !join && OnFrame(At(e.localPosition));
                _piece = hold == 0 && !_edge && Grab(At(e.localPosition), join);
                if (_edge) Thumb.Select(null);
                if (hold == 0 && !_piece && _flat && !_clean) Lasso(At(e.localPosition), join);
                if (hold == 0 && !_bone && !e.altKey && Dressing) Seize(At(e.localPosition));
                Holding = true;
                _view.CapturePointer(e.pointerId);
                e.StopPropagation();
            });
            _view.RegisterCallback<PointerMoveEvent>(e => {
                if (hold < 0 && Rigging) _rig.Hover(e.localPosition);
                if (hold < 0 && Dressing) Over(At(e.localPosition), e.localPosition);
                if (hold < 0 || !_view.HasPointerCapture(e.pointerId)) return;
                if (_bone) { _rig.Pull(e.localPosition); return; }
                if (_lampHeld) { HaulLamp(new Vector2(e.deltaPosition.x, e.deltaPosition.y)); return; }
                _moved += e.deltaPosition.magnitude;
                if (_flying) { FlyLook(new Vector2(e.deltaPosition.x, e.deltaPosition.y)); return; }
                if (_carried) { if (_moved >= 4f) Haul(At(e.localPosition)); return; }
                if (_piece) { _stage?.Sheet.Drag(At(e.localPosition)); return; }
                if (_roped) { if (_moved >= 4f) Rope(At(e.localPosition)); return; }
                var by = new Vector2(e.deltaPosition.x / Mathf.Max(1f, _view.layout.width), e.deltaPosition.y / Mathf.Max(1f, _view.layout.height));
                Pull(by, hold != 0 || e.shiftKey);
            });
            _view.RegisterCallback<PointerUpEvent>(e => {
                if (hold != e.button) return;
                // Um clique fora do corpo larga o osso; um arrasto é só a câmera.
                if (hold == 0 && Dressing && !_bone && _moved < 4f) Click(At(e.localPosition));
                else if (hold == 0 && Rigging && !_bone && !_piece && _moved < 4f) {
                    var on = Crowded ? _rig.PersonAt(e.localPosition) : -1;
                    if (on >= 0) Choose(on); else _rig.Select(Who, HumanBodyBones.LastBone);
                }
                if (_edge && _moved < 4f && Grab(At(e.localPosition))) Release();
                hold = -1;
                _view.ReleasePointer(e.pointerId);
            });
            _view.RegisterCallback<PointerCaptureOutEvent>(e => {
                hold = -1;
                FlyEnd();
                Holding = _carried = _lampHeld = false;
                Unrope();
                if (_piece) Release();
                if (_bone) { _bone = false; _rig.Drop(); }
            });
            _view.RegisterCallback<PointerLeaveEvent>(e => { _rig.Leave(); Off(); });
            _view.RegisterCallback<KeyDownEvent>(e => {
                if (Dressing && _openPiece != "" && (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace || e.keyCode == KeyCode.Escape)) {
                    if (e.keyCode == KeyCode.Escape) Open("");
                    else if (Them.Find(_openPiece) is { } gone) Show(gone, false);
                    e.StopPropagation();
                    return;
                }
                if (Rigging && _rig.Selected != HumanBodyBones.LastBone && !_rig.Dragging) {
                    if (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace) _rig.Release(_rig.Selected);
                    else if (e.keyCode == KeyCode.Escape) _rig.Select(Who, HumanBodyBones.LastBone);
                    else return;
                    e.StopPropagation();
                    return;
                }
                if (_flat && Press2(e)) e.StopPropagation();
            });
            // O Unity transforma Ctrl+A e Ctrl+D em ordens para a janela que está na frente.
            _view.RegisterCallback<ValidateCommandEvent>(e => { if (_flat && (e.commandName == "SelectAll" || e.commandName == "Duplicate" || e.commandName == "Delete" || e.commandName == "SoftDelete")) e.StopPropagation(); });
            // Uma imagem solta em cima da foto vira uma peça dela, no lugar em que caiu.
            _view.RegisterCallback<DragUpdatedEvent>(e => { if (_stage != null && OwnPicture.Dragged().Length > 0) { DragAndDrop.visualMode = DragAndDropVisualMode.Copy; e.StopPropagation(); } });
            _view.RegisterCallback<DragPerformEvent>(e => {
                var all = OwnPicture.Dragged();
                if (_stage == null || all.Length == 0) return;
                DragAndDrop.AcceptDrag();
                Go(FramePage);
                var at = new Vector2(e.localMousePosition.x / _view.layout.width * ThumbArt.Wide, e.localMousePosition.y / _view.layout.height * ThumbArt.High);
                foreach (var f in all) if (OwnPicture.Import(f) is { } path) Thumb.AddPicture(path, at);
                e.StopPropagation();
            });
            _view.RegisterCallback<ExecuteCommandEvent>(e => { if (_flat && Order(e.commandName)) e.StopPropagation(); });
            _view.RegisterCallback<WheelEvent>(e => {
                if (FlyWheel(-Mathf.Sign(e.delta.y))) { e.StopPropagation(); return; }
                if (_carried) { Grow(-Mathf.Sign(e.delta.y)); e.StopPropagation(); return; }
                if (_lampHeld || Lighting && _pins.At(e.localMousePosition) == _lamp) { LampWheel(-Mathf.Sign(e.delta.y)); e.StopPropagation(); return; }
                if (_bone && _rig.Wheel(-Mathf.Sign(e.delta.y)) || Resize(-Mathf.Sign(e.delta.y)) || _flat) { e.StopPropagation(); return; }
                Change("roda", s => s.distance = Mathf.Clamp(s.distance * Mathf.Pow(1.06f, Mathf.Sign(e.delta.y)), Mathf.Min(0.3f, s.distance), Mathf.Max(3f, s.distance)));
                e.StopPropagation();
            });
        }

        /// <summary>Um clique na foto, de 0 a 1 com a origem em cima. Verdadeiro se pegou uma peça da moldura.</summary>
        internal bool Grab(Vector2 at, bool join = false) {
            if (_stage == null || !_flat || _clean || !_shot.thumbOn) return false;
            if (!_stage.Sheet.Press(at, join)) return false;
            // Quem clicou numa peça vai querer os ajustes dela.
            if (_tab != FramePage) Go(FramePage);
            if (!_stage.Sheet.Erasing) return true;
            Thumb.Erase();
            return true;
        }

        internal void Release() {
            _piece = false;
            _stage?.Sheet.Drop();
            _lay = true;
        }

        /// <summary>A roda, com uma peça escolhida, muda o tamanho dela.</summary>
        internal bool Resize(float way) {
            if (!_flat || !_shot.thumbOn || Thumb.Selected == null) return false;
            Thumb.Knobs.First(k => k.name == "Tamanho").Nudge(way);
            return true;
        }

        /// <param name="by">Quanto o ponteiro andou, em partes da foto.</param>
        internal void Pull(Vector2 by, bool slide) {
            // No 2D a câmera fica travada: arrastar fora de uma peça não estraga o enquadramento.
            if (_flat) return;
            if (slide) {
                // O avatar anda junto com o ponteiro.
                var room = _stage.Eye * _shot.distance;
                // A câmera livre pode ter ido mais longe do que as barras vão: daqui ela não pula de volta.
                float Within(float now, float next) => Mathf.Clamp(next, Mathf.Min(-_stage.Eye * 1.5f, now), Mathf.Max(_stage.Eye * 1.5f, now));
                Change("levar", s => {
                    s.slide = Within(s.slide, s.slide - by.x * room * 1.4f);
                    s.lift = Within(s.lift, s.lift + by.y * room);
                });
            } else Change("girar", s => {
                s.orbit = Mathf.Repeat(s.orbit + by.x * 200f + 180f, 360f) - 180f;
                s.pitch = Mathf.Clamp(s.pitch + by.y * 90f, Mathf.Min(-40f, s.pitch), Mathf.Max(80f, s.pitch));
            });
        }

        private void Paint() {
            if (_view == null) return;
            foreach (var p in _paints) p();
            _mode.text = Tx.T(Peeking ? "Prévia: " + _peek.name + ". Clique para usar" : _flat ? "Textos e imagens" : "Personagem e câmera");
            _mode.style.display = _clean ? DisplayStyle.None : DisplayStyle.Flex;
            _mode.EnableInClassList("forge-mode-tag--flat", _flat);
            _rig.style.display = Rigging && !Peeking ? DisplayStyle.Flex : DisplayStyle.None;
            _rig.Redraw();
            _how.text = Tx.T(_clean ? "Só a foto, como ela vai ser salva. Tecla H: os controles voltam." : Dressing ? "Clique numa roupa para escolher. Arraste a escolhida para levar; a roda, enquanto arrasta, muda o tamanho. Delete: tira. Fora dela: gira a câmera." + (Crowded ? " Número: leva o personagem." : "")
                : Rigging && !Boning ? "Clique num personagem para escolher. Arraste o número dele para levar pelo chão e a bolinha para girar. Fora deles: gira a câmera."
                : Rigging ? "Clique numa parte do corpo. Quadrado do meio e setas: levam. Aros: giram. Fora do corpo: gira a câmera. Botão direito + WASD: anda. Delete: solta o osso." + (Crowded ? " Número: leva o personagem pelo chão. Bolinha: gira." : "")
                : Lighting ? "Arraste uma luz: dos lados gira em volta do avatar, para cima e para baixo muda a altura. Roda em cima dela: distância. Fora delas: gira a câmera."
                : !_flat ? "Arraste: gira em volta. Botão direito + WASD: anda, como na Scene. Botão do meio ou Shift: leva para os lados. Roda: aproxima. Dois cliques no corpo: muda a pose; num texto ou selo: mexe nele."
                : _shot != null && !_shot.thumbOn ? "Os textos e selos não estão na foto. Ligue o olho de Textos e selos, em Camadas, ou escolha um modelo."
                : _tab == 6 && Thumb.Selected == null ? "Pare o mouse num filtro para ver a foto com ele e clique para usar. Os textos e selos ainda podem ser clicados e arrastados aqui."
                : Thumb.Grouped ? Thumb.Chosen.Count + " escolhidas: arraste uma e todas vão. Bolinha do canto ou roda: tamanho de todas. Setas: ajuste fino. Delete: apaga. Esc: solta."
                : "Clique num texto, selo ou imagem para mexer nele. Shift, ou um arrasto no vazio, escolhe vários. Dois cliques num texto: escreve. Dois cliques fora deles: volta ao personagem.");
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
            b.tooltip = Tx.T(tip);
            return b;
        }

        private Button Lit(Button b, Func<bool> on) {
            _states.Add((b, on));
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
            page.Add(ForgeTheme.Text("Clique numa foto pronta e depois mude o que quiser com as ferramentas.", "forge-hint"));
            var act = Wrap(page);
            act.Add(Press("Me surpreenda", "Sorteia uma foto inteira: pose, rosto, câmera, fundo, luz e moldura. O que você travou ou arrastou fica, e o que está desligado aqui embaixo também. Desfazer volta à anterior", Surprise));
            act.Add(Press("Gerar outra", "A mesma ideia com outra pose, ângulo, luz e moldura. Desfazer volta à anterior", Another));
            var last = Press("Montagem do Estúdio", "", FromStudio);
            act.Add(last);
            act.Add(Press("Combinar com o avatar", "Põe a foto nas cores do avatar e da roupa. Cada clique mostra outra combinação. Tudo fica na ferramenta Cores", () => {
                var next = Theme.On(Theme.Last, _shot.look) ? (Theme.Last + 1) % Theme.All.Length : Theme.Last;
                Match(next);
            }));
            _paints.Add(() => {
                last.SetEnabled(StudioModel.HasMontage);
                last.tooltip = Tx.T(StudioModel.HasMontage ? "Traz o que você deixou no Estúdio: " + StudioModel.MontageTitle : "Ainda não há nenhuma: ela é guardada quando você sai do Estúdio, no Play");
            });
            var which = new Foldout { text = Tx.T("O que a foto pronta troca"), value = false };
            page.Add(which);
            var parts = Wrap(which);
            foreach (var (part, name, note) in StudioModel.Parts) {
                var b = Press(name, note + ". A mesma escolha vale no Estúdio", () => { StudioModel.ToggleChange(part); Paint(); });
                _states.Add((b, () => StudioModel.Changes(part)));
                parts.Add(b);
            }
            page.Add(ForgeTheme.Text("Escolha uma foto", "forge-section"));
            var shelves = Parts(page, "prontas", false, PhotoMix.Groups.Select(g => (g.name, g.note)).Append(("Por palavras", "Você marca palavras e o Forge monta a foto")).ToArray());
            for (var g = 0; g < PhotoMix.Groups.Length; g++) {
                var shelf = Wrap(shelves[g]);
                foreach (var m in PhotoMix.Groups[g].mixes) {
                    var b = Pick(shelf, m.name, m.note + (m.People > 1 ? $". Para {m.People}" : ""), () => _shot.mix == m.name, () => { _rolled = null; Take(m); });
                    if (m.People > 1) Later(b, e => People(e, m));
                    else Watch(b, () => (Ready(m), -1), m.thumb);
                    Hover(b, m.name, () => m.People > 1 ? null : Ready(m));
                }
            }
            page = shelves[PhotoMix.Groups.Length];
            page.Add(ForgeTheme.Text($"Marque até {Words.Most} e a foto nasce do que elas têm em comum. As palavras do Estúdio não mudam.", "forge-hint"));
            var speak = Wrap(page);
            var make = ForgeTheme.Button("Fazer a foto", Speak, true);
            make.tooltip = Tx.T("Monta pose, câmera, fundo, luz e moldura com as palavras marcadas");
            speak.Add(make);
            _paints.Add(() => make.SetEnabled(_words.Count > 0));
            var none = Press("Limpar", "Desmarca todas", () => { _words.Clear(); Paint(); });
            speak.Add(none);
            _paints.Add(() => none.SetEnabled(_words.Count > 0));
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

        /// <summary>Uma foto pronta com o avatar e a roupa de agora, sem os textos.</summary>
        private StillShot Ready(PhotoMix m) {
            var s = Copy(_shot);
            (s.finish, s.off, s.locks, s.held, s.thumb, s.thumbOn, s.at, s.seals) = (new PhotoFinish(), 0, 0, false, "", false, 0.25f, new List<SealLook>());
            s.Use(m, MixPart.Pose | MixPart.Face | MixPart.Camera | MixPart.Look, _stage.Eye, false);
            return s;
        }

        private IEnumerable<PoseRecipe> Now => _shot == null ? Enumerable.Empty<PoseRecipe>() : _shot.Team is { } t ? t.seats.Select(p => p.pose) : Whom(_shot).Select(i => _shot.One(i).Recipe).Where(p => p != null);

        private SealLook Seal => _shot.team != "" ? _shot.SealOf(_sealOf) : One.seal;
        private void Reseal(string key, Action<SealLook> what) => Change(key, s => {
            if (s.team == "") {
                var ones = Whom(s).Select(s.One).ToList();
                // Um selo que várias seguram é um só.
                if (ones.Any(o => o.Recipe is { shares: true })) ones = ones.Union(s.Everyone.Where(o => o.Recipe is { shares: true })).ToList();
                foreach (var o in ones) o.seal = o.seal.With(what);
                return;
            }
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
            for (var i = 0; i < SealLook.Forms.Length; i++) {
                var k = i;
                var b = Pick(forms, SealLook.Forms[i].name, SealLook.Forms[i].note, () => Seal.form == k, () => Reseal(null, l => l.form = k), e => SealSketch(e, k));
            }
            var colors = Wrap(box);
            for (var i = 0; i < SealLook.Colors.Length; i++) { var k = i; Swatch(colors, SealLook.Colors[i].name + ": a cor do selo", SealLook.Colors[i].ground, () => Seal.color == k, () => Reseal(null, l => l.color = k)); }
            var ids = new[] { SealLook.OfName, SealLook.OfText }.Concat(AvatarTraits.All.Select(t => t.id)).ToList();
            var pick = Tx.Drop(new DropdownField(Tx.T("O que diz"), new[] { "Nome do avatar", "Texto livre" }.Concat(AvatarTraits.All.Select(t => t.name)).ToList(), 0));
            pick.RegisterValueChangedCallback(_ => { if (pick.index >= 0) Reseal(null, l => l.id = ids[pick.index]); });
            box.Add(pick);
            var text = new TextField(Tx.T("Texto do selo")) { maxLength = 24 };
            text.RegisterValueChangedCallback(e => Reseal("texto do selo", l => { l.id = SealLook.OfText; l.text = e.newValue; }));
            box.Add(text);
            _paints.Add(() => {
                if (_shot == null) return;
                pick.SetValueWithoutNotify(pick.choices[Mathf.Max(0, ids.IndexOf(Seal.id))]);
                // Escrever por cima do nome ou de um selo pronto já o torna um texto livre.
                if (text.value != Seal.Said) text.SetValueWithoutNotify(Seal.Said ?? "");
            });
            var size = new KnobRow(new Knob { name = "Tamanho do selo", unit = "×", min = SealLook.MinScale, max = SealLook.MaxScale, normal = 1f, step = 0.05f, tip = "As mãos se ajeitam para o tamanho novo", get = () => _shot == null ? 1f : Seal.size, set = v => Reseal("tamanho do selo", l => l.size = v) });
            _bars.Add((size, null));
            box.Add(size);
            var item = Wrap(page, "Cor do guarda-chuva ou da flor");
            When(item, () => Now.Any(r => r.item == PoseItem.Umbrella || r.item == PoseItem.Rose));
            When(page[page.IndexOf(item) - 1], () => Now.Any(r => r.item == PoseItem.Umbrella || r.item == PoseItem.Rose));
            for (var i = 0; i < PoseProp.Paints.Length; i++) { var k = i; Swatch(item, SealLook.Colors[i % SealLook.Colors.Length].name + ": a cor do objeto da pose", PoseProp.Paints[i].ground, () => One.item == k, () => Each(null, (s, w) => s.One(w).item = k, false)); }
        }

        private void Bar(VisualElement parent, string name, float min, float max, float normal, float step, string unit, Func<StillShot, float> get, Action<StillShot, float> set, string tip = null, Func<bool> shown = null, float show = 1f) {
            var key = name + parent.GetHashCode();
            var row = new KnobRow(new Knob { name = name, min = min * show, max = max * show, normal = normal * show, step = step, unit = unit, tip = tip, get = () => _shot == null ? 0f : get(_shot) * show, set = v => Change(key, s => set(s, v / show)) });
            _bars.Add((row, shown));
            parent.Add(row);
        }

        private void Percent(VisualElement parent, string name, float normal, Func<StillShot, float> get, Action<StillShot, float> set, string tip = null, Func<bool> shown = null, float max = 1f, float min = 0f) =>
            Bar(parent, name, min, max, normal, 1f, "%", get, set, tip, shown, 100f);

        /// <summary>Quem está escolhido tem corpo de gente, que é o que as poses mexem.</summary>
        private bool Posable => _stage == null || Them.Human;

        /// <summary>Num avatar sem corpo de gente, diz por que as poses estão apagadas e o que ainda vale.</summary>
        private void Stiff(VisualElement to) {
            var why = ForgeTheme.Text("Este avatar não é humanoide: as poses e as mãos não valem para ele. Roupas, câmera, fundo, luz, textos e filtros funcionam.", "forge-hint");
            to.Insert(0, why);
            When(why, () => !Posable);
        }

        private void PosePage(VisualElement page) {
            var part = Parts(page, "pose", true, ("Poses", "Escolher uma pose pronta, para um, dois ou três"), ("Ajustar", "Mexer no corpo, corrigir a pose e o lugar de cada um"), ("Mãos", "A forma de cada mão e os dedos"), ("Olhar", "Para onde vão a cabeça e os olhos"));
            PlacePart(part[1]);
            RigPart(part[1]);
            foreach (var p in part) Stiff(p);
            page = part[0];
            var any = Wrap(page);
            StateOf(any, "Como está na cena", "O corpo do jeito que está na sua cena", () => One.pose == "" && _shot.team == "", (s, i) => s.Pose(i, ""));
            var mirror = StateOf(any, "Espelhar", "O que o braço direito fazia passa para o esquerdo, com o que você mudou nela", () => One.flip && _shot.team == "", (s, i) => s.Flip(i));
            var vary = StateOf(any, "Variar a pose", "Outra versão da mesma pose, que cabe no corpo do seu avatar. Não vale para pose de dupla nem de trio", () => One.twist != "", (s, i) => { var t = _stage.Vary(s, i, 0.5f); if (t != "") s.One(i).twist = t; });
            var plain = StateOf(any, "Pose original", "Tira a variação", () => false, (s, i) => s.One(i).twist = "", false);
            _paints.Add(() => {
                mirror.SetEnabled(Posable);
                vary.SetEnabled(Posable && _shot != null && _shot.team == "" && !One.Teamed);
                plain.SetEnabled(_shot != null && One.twist != "");
            });
            PercentOf(page, "Momento", 0.25f, s => s.at, (s, v) => s.at = v, "Em que ponto do movimento a foto para", () => Now.Any(r => r.moves));
            SealPart(page);
            var groups = new[] { ("Duplas", StudioModel.Duos), ("Trios", StudioModel.Trios), ("Com selo, em grupo", StudioModel.SealTeams), ("Românticas", StudioModel.Loves), ("De filme", StudioModel.Films) };
            page.Add(ForgeTheme.Text("Que tipo de pose", "forge-section"));
            var shelves = Parts(page, "poses", false, StillSitter.Shelves.Select(s => (s.name, "Para uma pessoa")).Concat(groups.Select(g => (g.Item1, "Para mais de uma pessoa"))).Append(("Minhas", "As que você guardou")).ToArray());
            var at = 0;
            foreach (var (_, poses) in StillSitter.Shelves) {
                var shelf = Wrap(shelves[at++]);
                _paints.Add(() => shelf.SetEnabled(Posable));
                foreach (var p in poses) Solo(shelf, p.name, p.moves ? "Movimento: escolha o momento na barra de cima" : "Pose do Forge", () => _shot.team == "" && One.pose == p.name, PhotoFrame.Body, (s, i) => s.Pose(i, p.name), () => Each(null, (s, i) => s.Pose(i, p.name), true));
            }
            foreach (var (_, teams) in groups) {
                var shelf = Wrap(shelves[at++]);
                // Um grupo troca a pose e o lugar de todos: com alguém travado, não dá.
                _paints.Add(() => shelf.SetEnabled(_shot != null && !_shot.Everyone.Any(o => o.held)));
                foreach (var t in teams) {
                    var b = Pick(shelf, t.name, t.note + $". Para {t.Count}", () => _shot.team == t.name, () => Change(null, s => { s.Group(t); s.Frame(s.frame); }));
                    Later(b, e => People(e, new PhotoMix { team = t.name, shot = "Três quartos", look = "Editorial claro" }));
                }
            }
            MinePart(shelves[at]);
            HandPart(part[2]);
            page = part[3];
            var gaze = Wrap(page);
            gaze.Add(Lit(Press("Para a câmera", "A cabeça e os olhos seguem a câmera", () => { var on = !One.looks || One.mate; Each(null, (s, i) => (s.One(i).looks, s.One(i).mate) = (on, false), _shot.Team is { Close: true }); }), () => One.looks && !One.mate));
            var mate = Lit(Press("Para quem está perto", "A cabeça e os olhos vão para o personagem mais próximo", () => { var on = !One.mate; Each(null, (s, i) => s.One(i).mate = on, true); }), () => One.mate);
            gaze.Add(mate);
            When(mate, () => _shot.Count > 1);
            PercentOf(page, "Cabeça", 0.35f, s => s.head, (s, v) => s.head = v, "Quanto a cabeça vira", () => One.looks || One.mate);
            PercentOf(page, "Olhos", 1f, s => s.eyes, (s, v) => s.eyes = v, "Quanto os olhos viram", () => One.looks || One.mate);
        }

        private void FacePage(VisualElement page) {
            _cards = Wrap(page, "Expressões do seu avatar");
            PercentOf(page, "Força", 1f, s => s.cardPower, (s, v) => s.cardPower = v, "Quanto da expressão aparece", () => One.card != "");
            page.Add(ForgeTheme.Text("Formas do rosto", "forge-section"));
            page.Add(_shapeFind = new TextField(Tx.T("Buscar")) { tooltip = Tx.T("Parte do nome da forma") });
            _shapeFind.RegisterValueChangedCallback(_ => Shapes());
            var none = Press("Limpar formas", "As formas mexidas à mão voltam ao que eram", () => { Each(null, (s, i) => s.One(i).shapes.Clear(), false); Shapes(); });
            Wrap(page).Add(none);
            _paints.Add(() => none.SetEnabled(_shot != null && One.shapes.Count > 0));
            page.Add(_shapes = new VisualElement());
        }

        private void CameraPage(VisualElement page) {
            var part = Parts(page, "câmera", true, ("Ângulos", "Um clique põe a câmera no lugar"), ("Ajustar", "Cada movimento da câmera numa barra"), ("Arquivo", "O tamanho da foto salva"));
            var angles = Wrap(part[0]);
            foreach (var a in CameraShot.All) {
                var b = Shot(angles, a.name, a.note, () => _shot.angle == a.name, s => s.Angle(a, _stage.Eye));
                // Por cima do ombro precisa de dupla.
                if (a.shoulder) _paints.Add(() => b.SetEnabled(_shot != null && _shot.Count > 1));
            }
            page = part[1];
            Bar(page, "Girar em volta", -180f, 180f, 0f, 1f, "°", s => s.orbit, (s, v) => s.orbit = v, "Ou arraste a foto");
            Bar(page, "De cima", -40f, 80f, 3f, 1f, "°", s => s.pitch, (s, v) => s.pitch = v, "Negativo olha de baixo");
            Percent(page, "Distância", 1f, s => s.distance, (s, v) => s.distance = v, "Ou use a roda do mouse sobre a foto", null, 3f, 0.3f);
            Bar(page, "Para os lados", -1.5f, 1.5f, 0f, 0.01f, "m", s => s.slide, (s, v) => s.slide = v, "Ou arraste a foto com o botão direito");
            Bar(page, "Altura", -1.5f, 1.5f, 0f, 0.01f, "m", s => s.lift, (s, v) => s.lift = v);
            Bar(page, "Inclinar", -45f, 45f, 0f, 1f, "°", s => s.roll, (s, v) => s.roll = v);
            Bar(page, "Lente", 10f, 90f, 28f, 1f, "°", s => s.fov, (s, v) => s.fov = v, "Maior: lente aberta, que aumenta o que está perto");
            page = part[2];
            var file = Wrap(page);
            for (var i = 0; i < ModelCamera.Sizes.Length; i++) {
                var k = i;
                var b = Press($"{ModelCamera.Sizes[i].x} × {ModelCamera.Sizes[i].y}", i == 0 ? "O tamanho exato que o SDK envia" : "Maior que o do SDK, que reduz sozinho", () => { ModelCamera.Size = k; Paint(); });
                _states.Add((b, () => ModelCamera.Size == k));
                file.Add(b);
            }
            page.Add(ForgeTheme.Text("O tamanho e a pasta são os mesmos do Estúdio.", "forge-hint"));
        }

        /// <summary>Um botão com o desenho do que ele faz.</summary>
        private void Tile(VisualElement parent, string name, string note, Func<bool> on, Action<StillShot> click, Action<VisualElement> draw, Action own = null) {
            var b = Pick(parent, name, note, on, own ?? (() => Change(null, click)), draw);
            if (own == null) Hover(b, name, () => { var s = Copy(_shot); click(s); return s; });
        }

        private void Paint(VisualElement page, string name, string tip, Func<StillShot, Tint> of, Func<bool> shown = null) {
            var c = new ColorField(Tx.T(name)) { showAlpha = false, tooltip = Tx.T(tip) };
            c.RegisterValueChangedCallback(e => Change("cor " + name, s => of(s).Rgb = e.newValue));
            _paints.Add(() => { if (_shot?.look != null) c.SetValueWithoutNotify(of(_shot).Rgb); });
            page.Add(c);
            if (shown != null) When(c, shown);
        }

        private void LinePage(VisualElement page) {
            page.Add(ForgeTheme.Text("A linha segue o corpo, o cabelo, a roupa e o que está na mão. Com vários personagens, ela passa em volta do grupo.", "forge-hint"));
            var all = Wrap(page, "Contornos prontos");
            foreach (var l in LineStyle.All) Tile(all, l.name, l.note, () => l.On(_shot.finish), s => l.Set(s.finish), l.Sketch);
            var kinds = Wrap(page, "Como é a linha");
            foreach (var (k, name, note) in new[] { (LineKind.One, "Uma cor", "Uma linha só"), (LineKind.Two, "Duas cores", "Uma linha dentro da outra"), (LineKind.Glow, "Brilho", "A segunda cor vai sumindo para fora") })
                Shot(kinds, name, note, () => _shot.finish.line == (int)k, s => { s.finish.line = (int)k; if (k == LineKind.Glow && s.finish.lineMore < 0.015f) s.finish.lineMore = 0.03f; });
            bool On() => _shot.finish.line > 0;
            bool Two() => _shot.finish.line > (int)LineKind.One;
            var bars = new VisualElement();
            page.Add(bars);
            Paint(bars, "Cor da linha", "A que encosta no personagem", s => s.finish.lineA, On);
            Bar(bars, "Grossura", 0f, 0.05f, 0.01f, 0.1f, "%", s => s.finish.lineWide, (s, v) => s.finish.lineWide = v, "Em partes da altura da foto: a prévia e a foto salva saem iguais", On, 100f);
            Paint(bars, "Segunda cor", "A de fora, ou a do brilho", s => s.finish.lineB, Two);
            Bar(bars, "Grossura da segunda", 0f, 0.08f, 0.006f, 0.1f, "%", s => s.finish.lineMore, (s, v) => s.finish.lineMore = v, "A linha de fora, ou até onde o brilho vai", Two, 100f);
        }

        /// <summary>Fundos chapados prontos e, com um deles em uso, o desenho, as cores e as barras.</summary>
        private void ArtPart(VisualElement page) {
            var all = Wrap(page);
            for (var i = 0; i < StudioArt.All.Length; i++) {
                var k = i;
                var a = StudioArt.All[i];
                Tile(all, a.name, a.note, () => a.On(_shot.look), s => a.Set(s.look), e => {
                    e.style.backgroundImage = Background.FromTexture2D(StudioArt.Picture(k));
                    e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                });
            }
            bool On() => _shot.look.back == StudioBack.Art;
            var more = new VisualElement();
            page.Add(more);
            When(more, On);
            var kinds = Wrap(more, "Desenho");
            for (var i = 0; i < StudioArt.Kinds.Length; i++) { var k = i + 1; Shot(kinds, StudioArt.Kinds[i], "Troca só o desenho: as cores ficam", () => _shot.look.art == k, s => s.look.art = k); }
            Paint(more, "Cor do fundo", null, s => s.look.a);
            Paint(more, "Cor do desenho", null, s => s.look.b);
            Paint(more, "Segunda cor do desenho", "Igual à primeira, o desenho fica de uma cor só", s => s.look.c);
            for (var i = 0; i < Studio.ArtKnobs.Length; i++) { var k = i; Same(more, Studio.ArtKnobs[i], () => On() && (k == 1 ? StudioArt.Thick(_shot.look.art) : k < 4 || StudioArt.Centered(_shot.look.art))); }
        }

        private void BackPage(VisualElement page) {
            var part = Parts(page, "fundo", true, ("Prontos", "Um clique troca o fundo inteiro"), ("Montar", "Fundo, lugar e peças, um por vez"), ("Cores", "A cor de cada parte"), ("Ajustar", "Névoa, partículas, chão e brilho"));
            var ready = Parts(part[0], "fundos", false, ("Simples", "Cor e desenho atrás do avatar"), ("Visuais", "Estúdios com cor, luz e efeitos"), ("Cenários", "Lugares com coisas em volta"), ("Céus", "Uma imagem em volta de tudo"));
            ArtPart(ready[0]);
            VisualElement looks = Wrap(ready[1]), scenes = Wrap(ready[2]);
            for (var i = 0; i < Studio.Presets.Length; i++) {
                var k = i;
                Shot(Studio.Presets[i].scene ? scenes : looks, Studio.Presets[i].name, Studio.Presets[i].note, () => _shot.look.preset == k && _shot.look.mix == 0 && _shot.look.back != StudioBack.Art, s => s.Dress(k));
            }
            page = part[0];
            var luck = Wrap(page, "Pintar tudo de uma cor");
            luck.Add(Press("Aleatório", "Sorteia fundo, cores, lugar, efeitos e luzes. Cada clique faz outro", () => Change(null, s => (s.look, s.sky, s.skyFile) = (Studio.With(s.look, Studio.Shuffle), -1, null))));
            foreach (var (name, hue) in Studio.Paints) Swatch(luck, name + ": pinta o visual inteiro nesta cor", hue is { } h ? Color.HSVToRGB(h, 0.8f, 0.9f) : new Color(0.62f, 0.62f, 0.64f), null, () => Change(null, s => Studio.With(s.look, () => Studio.PaintAll(hue))));
            var easy = new VisualElement();
            page.Add(easy);
            foreach (var k in Studio.EasyKnobs.Take(2)) Same(easy, k);
            page = part[1];
            var backs = Wrap(page, "Fundo");
            for (var i = 0; i < 3; i++) { var k = (StudioBack)i; Shot(backs, Studio.BackNames[i], Studio.BackNotes[i], () => _shot.look.back == k, s => s.look.back = k); }
            var skies = Wrap(ready[3]);
            for (var i = 0; i < Skies.Count; i++) {
                var k = i;
                var b = Pick(skies, Skies.NameOf(i), Skies.NoteOf(i), () => _shot.look.back == StudioBack.Image && _shot.sky == k, () => Change(null, s => (s.look.back, s.sky, s.skyFile) = (StudioBack.Image, k, null)));
                Later(b, e => e.Add(new Image { image = Skies.Preview(k), scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore, style = { flexGrow = 1f } }));
            }
            var file = new ObjectField(Tx.T("Imagem do projeto")) { objectType = typeof(Texture), allowSceneObjects = false, tooltip = Tx.T("Uma imagem em volta de tudo, como um HDRI. O arquivo não muda") };
            file.RegisterValueChangedCallback(e => Change(null, s => {
                s.skyFile = e.newValue as Texture;
                s.sky = -1;
                s.look.back = s.skyFile != null ? StudioBack.Image : StudioBack.Gradient;
            }));
            _paints.Add(() => { if (_shot != null) file.SetValueWithoutNotify(_shot.skyFile); });
            ready[3].Add(file);
            var places = Wrap(page, "Lugar em volta");
            for (var i = 0; i < Studio.SceneNames.Length; i++) { var k = (StudioScene)i; Shot(places, Studio.SceneNames[i], "O que fica em volta da plataforma", () => _shot.look.scene == k, s => s.look.scene = k); }
            var props = Wrap(page, "Peça de luz");
            for (var i = 0; i < Studio.PropNames.Length; i++) { var k = (StudioProp)i; Shot(props, Studio.PropNames[i], "Atrás de quem posa", () => _shot.look.prop == k, s => s.look.prop = k); }
            var extra = Wrap(page, "Móvel");
            foreach (var (name, k) in new[] { ("Nada a mais", StudioExtra.None), ("Mesa", StudioExtra.Table), ("Telhado", StudioExtra.Roof) }) Shot(extra, name, "Móvel ou parede das cenas prontas", () => _shot.look.extra == k, s => s.look.extra = k);
            var scene = new VisualElement();
            page.Add(scene);
            Same(scene, Studio.Rain);
            Percent(scene, "Explosão de luz", 0f, s => s.look.burst, (s, v) => s.look.burst = v, "Atrás de quem posa, como em cartaz de filme");
            page.Add(ForgeTheme.Text("Trocar aqui não muda o visual guardado no Estúdio.", "forge-hint"));
            page = part[2];
            State(Wrap(page), "Três cores no fundo", "Desligado, a cor do meio é calculada", () => _shot.look.three, s => s.look.three = !s.look.three);
            var tints = new (string name, Func<StudioLook, Tint> of)[] { ("Fundo, embaixo", s => s.a), ("Fundo, meio", s => s.b), ("Fundo, alto", s => s.c), ("Chão", s => s.floor), ("Orbes", s => s.orbTint), ("Partículas", s => s.dustTint), ("Peça de luz", s => s.propTint), ("Lugar", s => s.sceneTint) };
            foreach (var (name, of) in tints) {
                var c = new ColorField(Tx.T(name)) { showAlpha = false };
                c.RegisterValueChangedCallback(e => Change("cor " + name, s => of(s.look).Rgb = e.newValue));
                _paints.Add(() => { if (_shot?.look != null) c.SetValueWithoutNotify(of(_shot.look).Rgb); });
                page.Add(c);
            }
            page = part[3];
            foreach (var k in Studio.BackKnobs.Take(3)) Same(page, k);
            Same(page, Studio.BackKnobs[4], () => _shot.look.back == StudioBack.Image);
            foreach (var k in Studio.AirKnobs.Skip(1).Take(2)) Same(page, k, () => _shot.look.orbs > 0f);
            Percent(page, "Névoa", 0f, s => s.look.fog, (s, v) => s.look.fog = v);
            Percent(page, "Reflexo do chão", 0.35f, s => s.look.gloss, (s, v) => s.look.gloss = v);
            Bar(page, "Orbes", 0f, 160f, 0f, 1f, "", s => s.look.orbs, (s, v) => s.look.orbs = v);
            Bar(page, "Partículas", 0f, 400f, 0f, 1f, "", s => s.look.dust, (s, v) => s.look.dust = v);
            Percent(page, "Peça de luz", 1f, s => s.look.propPower, (s, v) => s.look.propPower = v, null, () => _shot.look.prop != StudioProp.None || _shot.look.scene != StudioScene.None, 2f);
            Percent(page, "Cantos escuros", 0.25f, s => s.look.vignette, (s, v) => s.look.vignette = v);
            Percent(page, "Barras de cinema", 0f, s => s.look.bars, (s, v) => s.look.bars = v);
        }

        private void FinishPage(VisualElement page) {
            var top = Wrap(page);
            static PhotoFinish LineOnly(PhotoFinish was) => new PhotoFinish { line = was.line, lineWide = was.lineWide, lineMore = was.lineMore, lineA = was.lineA, lineB = was.lineB };
            var none = Press("Tirar tudo", "Sem filtro, desfoque, brilho, efeitos nem os somados. O contorno fica", () => Change(null, s => s.finish = LineOnly(s.finish)));
            top.Add(none);
            _paints.Add(() => none.SetEnabled(_shot != null && JsonUtility.ToJson(_shot.finish) != JsonUtility.ToJson(LineOnly(_shot.finish))));
            var part = Parts(page, "filtros", true, ("Cor", "O tom da foto inteira"), ("Desfoque", "O que fica fora de foco"), ("Brilho", "Luz que se espalha"), ("Efeitos", "Vários ao mesmo tempo"), ("Somar", "Textura, desfoque e cor, um em cima do outro, na foto toda, no fundo ou no personagem"));
            StackPart(part[4]);
            // A força fica em cima: quem escolhe um quadro logo quer mais ou menos dele.
            var tone = new VisualElement();
            Percent(part[0], "Força do filtro", 1f, s => s.finish.filterPower, (s, v) => s.finish.filterPower = v, null, () => _shot.finish.filter > 0);
            var filters = Wrap(part[0]);
            for (var i = 0; i < Finish.Filters.Length; i++) { var k = i; Shot(filters, Finish.Filters[i].name, Finish.Filters[i].note, () => _shot.finish.filter == k, s => s.finish.filter = k); }
            part[0].Add(ForgeTheme.Text("Ajuste da cor", "forge-section"));
            part[0].Add(tone);
            Percent(tone, "Mais cor", 0f, s => s.finish.color, (s, v) => s.finish.color = v, "Negativo tira a cor", null, 1f, -1f);
            Percent(tone, "Contraste", 0f, s => s.finish.contrast, (s, v) => s.finish.contrast = v, null, null, 1f, -1f);
            Percent(tone, "Quente", 0f, s => s.finish.warm, (s, v) => s.finish.warm = v, "Negativo deixa frio", null, 1f, -1f);
            Percent(part[1], "Força do desfoque", 0.5f, s => s.finish.blurPower, (s, v) => s.finish.blurPower = v, null, () => _shot.finish.blur > 0);
            var blurs = Wrap(part[1]);
            for (var i = 0; i < Finish.Blurs.Length; i++) { var k = i; Shot(blurs, Finish.Blurs[i].name, Finish.Blurs[i].note, () => _shot.finish.blur == k, s => s.finish.blur = k); }
            Percent(part[2], "Força do brilho", 0.5f, s => s.finish.glowPower, (s, v) => s.finish.glowPower = v, null, () => _shot.finish.glow > 0);
            var glows = Wrap(part[2]);
            for (var i = 0; i < Finish.Glows.Length; i++) { var k = i; Shot(glows, Finish.Glows[i].name, Finish.Glows[i].note, () => _shot.finish.glow == k, s => s.finish.glow = k); }
            for (var i = 0; i < Finish.Effects.Length; i++) { var k = i; Percent(part[3], Finish.Effects[i].name, 0.5f, s => s.finish.power[k], (s, v) => s.finish.power[k] = v, null, () => _shot.finish.Has(k)); }
            var fx = Wrap(part[3]);
            for (var i = 0; i < Finish.Effects.Length; i++) { var k = i; Shot(fx, Finish.Effects[i].name, Finish.Effects[i].note + ". Clique de novo para tirar", () => _shot.finish.Has(k), s => s.finish.fx |= 1 << k, () => Change(null, s => s.finish.fx ^= 1 << k)); }
        }

        // O que depende do avatar ----------------------------------------------------------

        private void Fill() {
            _avatars = ForgePlayLauncher.Avatars();
            _who.choices = _avatars.Select((a, i) => (i + 1) + ". " + a.name).ToList();
            _who.SetValueWithoutNotify(Array.IndexOf(_avatars, _avatar) is var at && at >= 0 ? _who.choices[at] : _avatar.name);
            // Uma cópia nova nasce só com a principal: os clones da foto vêm agora.
            _stage.Pose(_shot);
            _rig.Settle();
            FillOne();
        }

        private void Shapes() {
            if (_shapes == null || _stage == null) return;
            _shapes.Clear();
            _bars.RemoveAll(b => b.row.panel == null && b.row.parent == null || b.row.userData as string == "forma");
            var find = _shapeFind.value.Trim();
            var all = Them.pieces.Where(p => p.renderer is SkinnedMeshRenderer s && s.sharedMesh != null).SelectMany(p => Enumerable.Range(0, ((SkinnedMeshRenderer)p.renderer).sharedMesh.blendShapeCount)
                .Select(i => (piece: p, index: i, name: ((SkinnedMeshRenderer)p.renderer).sharedMesh.GetBlendShapeName(i)))).Where(x => x.name.Any(char.IsLetter));
            bool Touched((StillSitter.Piece piece, int index, string name) x) => One.shapes.Any(h => h.piece == x.piece.id && h.name == x.name);
            var show = all.Where(x => Touched(x) || find != "" && x.name.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0).OrderByDescending(Touched).ToArray();
            foreach (var x in show.Take(MaxShapes)) {
                var (piece, index, name) = x;
                var mesh = (SkinnedMeshRenderer)piece.renderer;
                var normal = Them.Natural(mesh, index);
                StillShot.Shape Mine(StillOne s) => s.shapes.Find(h => h.piece == piece.id && h.name == name);
                PercentOf(_shapes, name, normal, s => Mine(s)?.value ?? normal, (s, v) => {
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
    }
}
