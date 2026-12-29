using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDKBase;
using PType = UnityEngine.AnimatorControllerParameterType;

namespace GodArtz.Forge.Play {
    internal sealed class GesturesTab : ForgePlayTab {
        private sealed class Hand { public bool left; public Label title; public Button[] buttons; public Slider weight; public Button locked; }
        private readonly List<Hand> _hands = new List<Hand>();
        private readonly Button _mirror;
        private readonly ExplainBox _why = new ExplainBox("O que o gesto muda no avatar");

        /// <param name="library">Abre os movimentos de teste.</param>
        public GesturesTab(Action library) {
            var row = new VisualElement();
            row.AddToClassList("forge-hands");
            Add(row);
            row.Add(Build(true));
            row.Add(Build(false));
            var both = Wrap(this, null);
            both.Add(_mirror = ForgeTheme.Button("Espelhar mãos", () => { var b = PlaySession.Current?.Body; if (b != null) b.MirrorHands = !b.MirrorHands; }));
            _mirror.tooltip = Tx.T("A outra mão repete o próximo gesto");
            var zero = ForgeTheme.Button("Zerar as duas mãos", () => PlaySession.Current?.Body.ResetHands());
            zero.tooltip = Tx.T("Neutro, sem força, solta e sem espelho");
            both.Add(zero);
            var test = ForgeTheme.Button("TESTE / Test Animations", library);
            test.AddToClassList("forge-test--on");
            test.tooltip = Tx.T("Movimentos de teste. Apenas no Forge");
            both.Add(test);
            Add(ForgeTheme.Text("Força é o quanto o gatilho está apertado. Animações do punho costumam usar.", "forge-hint"));
            Add(_why);
        }

        private VisualElement Build(bool left) {
            var box = new VisualElement();
            box.AddToClassList("forge-hand");
            var hand = new Hand { left = left, buttons = new Button[BodyStates.GestureNames.Length] };
            box.Add(hand.title = ForgeTheme.Text("", "forge-section"));
            var grid = new VisualElement();
            grid.AddToClassList("forge-wrap");
            box.Add(grid);
            for (var i = 0; i < hand.buttons.Length; i++) {
                var g = i;
                var cell = new VisualElement();
                cell.AddToClassList("forge-half");
                cell.Add(hand.buttons[i] = ForgeTheme.Button("", () => PlaySession.Current?.Body.SetGesture(left, g)));
                hand.buttons[i].tooltip = Tx.T($"Shift {(left ? "esquerdo" : "direito")} + F{i + 1}, andando");
                grid.Add(cell);
            }
            hand.weight = new Slider(Tx.T("Força"), 0f, 1f) { showInputField = true };
            hand.weight.AddToClassList("forge-short");
            hand.weight.RegisterValueChangedCallback(e => PlaySession.Current?.Body.SetGestureWeight(left, e.newValue));
            box.Add(hand.weight);
            box.Add(hand.locked = ForgeTheme.Button("", () => { var b = PlaySession.Current?.Body; b?.Lock(left, !b.IsLocked(left)); }));
            hand.locked.tooltip = Tx.T("A mão fica como está, mesmo com o teclado");
            _hands.Add(hand);
            return box;
        }

        private static string Describe(PlaySession s, bool left) =>
            $"{(left ? "Esquerda" : "Direita")}: {BodyStates.GestureNames[Mathf.Clamp(s.Body.Gesture(left), 0, BodyStates.GestureNames.Length - 1)]} {s.Body.GestureWeight(left) * 100f:0}%";

        public override void Tick(PlaySession s) {
            foreach (var h in _hands) {
                var now = s.Body.Gesture(h.left);
                var locked = s.Body.IsLocked(h.left);
                h.title.text = Tx.T(Describe(s, h.left));
                for (var i = 0; i < h.buttons.Length; i++) {
                    h.buttons[i].text = Tx.T((i == now ? "✓ " : "") + BodyStates.GestureNames[i]);
                    h.buttons[i].EnableInClassList("forge-on", i == now);
                    h.buttons[i].SetEnabled(!locked);
                }
                h.weight.SetValueWithoutNotify(s.Body.GestureWeight(h.left));
                h.weight.SetEnabled(!locked);
                h.locked.text = Tx.T(locked ? "✓ Mão travada" : "Travar mão");
                h.locked.EnableInClassList("forge-on", locked);
            }
            _mirror.EnableInClassList("forge-on", s.Body.MirrorHands);
            _mirror.text = Tx.T((s.Body.MirrorHands ? "✓ " : "") + "Espelhar mãos");
            _why.Show(s, "GestureLeft", "GestureRight");
        }
    }

    internal sealed class BodyTab : ForgePlayTab {
        private const string Source = "Janela";
        private readonly List<(Button button, Func<PlaySession, bool> on)> _states = new List<(Button, Func<PlaySession, bool>)>();
        private readonly Slider _upright, _height;
        private readonly Label _noEmotes;
        private readonly VisualElement _emotes, _move, _posture;
        private readonly Button _eyes;
        private readonly MirrorBox _mirrors = new MirrorBox();

        public BodyTab() {
            var now = Wrap(this, "Estado");
            State(now, "AFK", s => s.Body.Afk, (s, v) => s.Body.Afk = v);
            State(now, "Sentado", s => s.Body.Seated, (s, v) => s.Body.Seated = v);
            Param(now, "No chão", BuiltinParams.Grounded);
            Param(now, "Mudo", BuiltinParams.MuteSelf);
            Param(now, "Abafador", BuiltinParams.Earmuffs);
            Param(now, "VR", BuiltinParams.VRMode);
            Param(now, "Sou eu (local)", BuiltinParams.IsLocal);
            State(now, "Pose T", s => s.Body.TPose, (s, v) => s.Body.TPose = v);
            State(now, "Pose IK", s => s.Body.IKPose, (s, v) => s.Body.IKPose = v);

            var mirrors = Wrap(this, "Espelhos e câmera (só andando)");
            State(mirrors, "Pessoal", s => s.Walk?.PersonalMirrorOn ?? false, (s, _) => s.Walk?.TogglePersonalMirror()).tooltip = Tx.T("À sua frente, acompanha você (M)");
            State(mirrors, "Facial", s => s.Walk?.FaceMirrorOn ?? false, (s, _) => s.Walk?.ToggleFaceMirror()).tooltip = Tx.T("Seu rosto na tela (N liga, F4 troca o tamanho)");
            State(mirrors, "Da sala", s => s.Walk?.RoomMirrorOn ?? false, (s, _) => s.Walk?.ToggleRoomMirror()).tooltip = Tx.T("O espelho da parede da sala de teste");

            State(mirrors, "Câmera", s => s.Walk?.CameraOn ?? false, (s, _) => s.Walk?.ToggleCamera()).tooltip = Tx.T("Câmera de fotos (menu R, Tools, Camera)");

            Add(_mirrors);

            var move = Wrap(this, "Movimento (parado no lugar)");
            Speed(move, "Parado", 0f, 0f);
            Speed(move, "Andar", 0f, 2f);
            Speed(move, "Correr", 0f, 4f);
            Speed(move, "Para trás", 0f, -2f);
            Speed(move, "Esquerda", -2f, 0f);
            Speed(move, "Direita", 2f, 0f);
            _move = move;
            var posture = _posture = Wrap(this, null);
            Posture(posture, "Em pé", 1f);
            Posture(posture, "Agachado", BodyStates.CrouchUpright);
            Posture(posture, "Deitado", BodyStates.ProneUpright);
            Add(_upright = new Slider(Tx.T("Postura"), 0f, 1f) { showInputField = true, tooltip = Tx.T("Parâmetro Upright") });
            _upright.AddToClassList("forge-short");
            _upright.RegisterValueChangedCallback(e => PlaySession.Current?.Params.Set(BuiltinParams.Upright, e.newValue, Source));

            var size = Wrap(this, "Altura dos olhos (m)");
            size.Add(_height = new Slider(BodyStates.MinHeight, BodyStates.MaxHeight) { showInputField = true });
            _height.AddToClassList("forge-grow");
            _height.style.minWidth = 160;
            _height.RegisterValueChangedCallback(e => PlaySession.Current?.Body.SetEyeHeight(e.newValue));
            size.Add(ForgeTheme.Button("Altura original", () => { var b = PlaySession.Current?.Body; b?.SetEyeHeight(b.DefaultEyeHeight); }));

            var eyes = Wrap(this, "Olhos");
            _eyes = State(eyes, "Olhar e piscar sozinho", s => s.Eyes.Enabled && s.Eyes.Available, (s, v) => s.Eyes.Enabled = v);

            var mouth = Wrap(this, "Boca");
            State(mouth, "Falar sozinho", s => s.Mouth.Talking, (s, v) => s.Mouth.Talking = v);
            for (var i = 0; i < MouthSimulator.Names.Length; i++) {
                var v = i;
                State(mouth, i == 0 ? "silêncio" : MouthSimulator.Names[i], s => !s.Mouth.Talking && s.Mouth.Held == v, (s, _) => s.Mouth.Hold(v));
            }

            _emotes = Wrap(this, "Emotes (VRCEmote)");
            for (var i = 1; i <= BodyStates.EmoteNames.Length; i++) {
                var v = i;
                var b = State(_emotes, i.ToString(), s => Mathf.Approximately(s.Params.Get("VRCEmote"), v), (s, on) => s.Params.Set("VRCEmote", on ? v : 0, Source));
                b.tooltip = Tx.T("No avatar padrão: " + BodyStates.EmoteNames[i - 1]);
            }
            Add(_noEmotes = ForgeTheme.Text("", "forge-hint"));
        }

        private Button State(VisualElement parent, string text, Func<PlaySession, bool> get, Action<PlaySession, bool> set) {
            var b = ForgeTheme.Button(text, () => { var s = PlaySession.Current; if (s != null) set(s, !get(s)); });
            parent.Add(b);
            _states.Add((b, get));
            return b;
        }

        private void Param(VisualElement parent, string text, string name) =>
            State(parent, text, s => s.Params.Get(name) != 0f, (s, v) => s.Params.Set(name, v ? 1f : 0f, Source)).tooltip = Tx.T("Parâmetro " + name);

        private void Speed(VisualElement parent, string text, float x, float z) =>
            State(parent, text, s => Mathf.Approximately(s.Params.Get(BuiltinParams.VelocityX), x) && Mathf.Approximately(s.Params.Get(BuiltinParams.VelocityZ), z),
                (s, _) => s.Body.SetVelocity(x, z));

        private void Posture(VisualElement parent, string text, float upright) =>
            State(parent, text, s => Mathf.Approximately(s.Params.Get(BuiltinParams.Upright), upright), (s, _) => s.Params.Set(BuiltinParams.Upright, upright, Source));

        public override void Bind(PlaySession s) {
            if (s == null) return;
            _eyes.SetEnabled(s.Eyes.Available);
            _eyes.tooltip = Tx.T(s.Eyes.Available ? "Usa o Eye Look do avatar" : "O Eye Look está desligado no avatar");
            var has = s.Params.Find("VRCEmote") != null;
            _emotes.SetEnabled(has);
            _noEmotes.text = Tx.T(has
                ? "Os emotes padrão do SDK são só uma pose parada no Unity; no jogo eles se mexem."
                : "Este avatar não tem o parâmetro VRCEmote.");
        }

        public override void Tick(PlaySession s) {
            foreach (var (button, on) in _states) button.EnableInClassList("forge-on", on(s));
            _mirrors.Tick(s);
            // Andando, quem manda nestes valores é o corpo.
            _move.SetEnabled(s.Walk == null);
            _posture.SetEnabled(s.Walk == null);
            _upright.SetEnabled(s.Walk == null);
            _upright.SetValueWithoutNotify(s.Params.Get(BuiltinParams.Upright));
            _height.SetValueWithoutNotify(s.Body.EyeHeight);
        }
    }

    internal sealed class ParamsTab : ForgePlayTab {
        private static readonly string[] Filters = { "Do avatar", "Do VRChat", "Mudados", "Todos" };
        private readonly List<ForgeParam> _shown = new List<ForgeParam>();
        private readonly ListView _list;
        private readonly Label _count;
        private int _filter, _known;
        private string _search = "";
        private PlaySession _session;

        public ParamsTab() {
            var bar = new VisualElement();
            bar.AddToClassList("forge-row");
            var search = new ToolbarSearchField();
            search.AddToClassList("forge-grow");
            search.style.width = StyleKeyword.Auto;
            search.RegisterValueChangedCallback(e => { _search = e.newValue ?? ""; Filter(); });
            bar.Add(search);
            var filter = Tx.Drop(new DropdownField(Filters.ToList(), 0));
            filter.RegisterValueChangedCallback(_ => { _filter = filter.index; Filter(); });
            bar.Add(filter);
            Add(bar);
            Add(_count = ForgeTheme.Text("", "forge-hint"));
            _list = new ListView(_shown, 26, () => new ParamRow(), (e, i) => ((ParamRow)e).Show(_shown[i])) { selectionType = SelectionType.None };
            _list.style.flexGrow = 1;
            _list.style.flexBasis = 0;
            _list.style.minHeight = 300;
            Add(_list);
        }

        public override void Bind(PlaySession s) {
            _session = s;
            Filter();
        }

        private bool Wanted(ForgeParam p) {
            switch (_filter) {
                case 0: return !p.builtin;
                case 1: return p.builtin;
                case 2: return !Mathf.Approximately(p.Value, p.defaultValue);
                default: return true;
            }
        }

        private void Filter() {
            _shown.Clear();
            if (_session != null) {
                _known = _session.Params.All.Count;
                _shown.AddRange(_session.Params.All
                    .Where(p => Wanted(p) && (_search == "" || p.name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0))
                    .OrderBy(p => !p.UsedByAnimator));
                _count.text = Tx.T($"{_shown.Count} de {_known} · {_session.Params.SyncedBits}/256 bits sincronizados");
            }
            _list.RefreshItems();
        }

        public override void Tick(PlaySession s) {
            if (s.Params.All.Count != _known) Filter();
            _list.Query<ParamRow>().ForEach(r => r.Pull());
        }

        /// <summary>Uma linha: nome, quem mudou por último e o controle do valor.</summary>
        private sealed class ParamRow : VisualElement {
            private readonly Label _name, _who;
            private readonly Toggle _bool;
            private readonly IntegerField _int;
            private readonly Slider _float;
            private ForgeParam _param;

            public ParamRow() {
                AddToClassList("forge-param");
                Add(_name = ForgeTheme.Text("", "forge-param-name"));
                _name.name = Tx.Own;
                Add(_who = ForgeTheme.Text("", "forge-param-who"));
                var box = new VisualElement();
                box.AddToClassList("forge-param-value");
                Add(box);
                box.Add(_bool = new Toggle());
                box.Add(_int = new IntegerField { isDelayed = true });
                box.Add(_float = new Slider(-1f, 1f) { showInputField = true });
                _bool.RegisterValueChangedCallback(e => Write(e.newValue ? 1f : 0f));
                _int.RegisterValueChangedCallback(e => Write(e.newValue));
                _float.RegisterValueChangedCallback(e => Write(e.newValue));
            }

            private void Write(float v) {
                if (_param != null) PlaySession.Current?.Params.Set(_param, v, "Janela");
            }

            public void Show(ForgeParam p) {
                _param = p;
                _name.text = p.name;
                _name.tooltip = Tx.T(p.name
                    + (p.builtin ? "\nControlado pelo VRChat" : p.synced ? "\nSincronizado" : p.declared ? "\nSó local" : "\nInterno do Animator (fora da lista do avatar)")
                    + (p.UsedByAnimator ? "" : "\nNenhuma camada usa"));
                _name.style.opacity = p.UsedByAnimator ? 1f : 0.55f;
                _bool.style.display = p.type == PType.Bool || p.type == PType.Trigger ? DisplayStyle.Flex : DisplayStyle.None;
                _int.style.display = p.type == PType.Int ? DisplayStyle.Flex : DisplayStyle.None;
                _float.style.display = p.type == PType.Float ? DisplayStyle.Flex : DisplayStyle.None;
                // As linhas são reaproveitadas; sem isto a faixa larga de um parâmetro passaria para outro.
                // SetValueWithoutNotify antes: encolher a faixa com um valor fora dela dispararia uma escrita.
                _float.SetValueWithoutNotify(0f);
                _float.lowValue = -1f;
                _float.highValue = 1f;
                Pull();
            }

            public void Pull() {
                if (_param == null) return;
                var v = _param.Value;
                _bool.SetValueWithoutNotify(v != 0f);
                if (_int.focusController?.focusedElement != _int) _int.SetValueWithoutNotify(Mathf.RoundToInt(v));
                // Valores fora de -1 a 1 (velocidade, altura) alargam a barra em vez de serem cortados.
                if (v < _float.lowValue) _float.lowValue = v;
                if (v > _float.highValue) _float.highValue = v;
                _float.SetValueWithoutNotify(v);
                _who.text = Tx.T(_param.DrivenByAnimation ? "Animação" : _param.lastSource);
            }
        }
    }

    internal sealed class DetailsTab : ForgePlayTab {
        private readonly Label _summary, _events, _history;
        private readonly VisualElement _layers, _tracking;
        private readonly Button _suspend;
        private readonly ShapeFinder _shapes = new ShapeFinder();

        public DetailsTab() {
            Add(_summary = ForgeTheme.Text("", "forge-hint"));
            Add(_shapes);
            var animator = Wrap(this, "Avatar fora de vista");
            animator.Add(_suspend = ForgeTheme.Button("", () => { var r = PlaySession.Current?.Rig; if (r != null) r.Suspended = !r.Suspended; }));
            _suspend.tooltip = Tx.T("O jogo para de animar quem ninguém vê. Suspenda, mude algo no menu e retome para ver se o avatar se acerta.");
            Add(ForgeTheme.Text("Camadas", "forge-section"));
            Add(_layers = new VisualElement());
            _tracking = Wrap(this, "Controle do corpo (claro = animação)");
            Add(ForgeTheme.Text("O que aconteceu", "forge-section"));
            Add(_events = ForgeTheme.Text("", "forge-hint"));
            Add(ForgeTheme.Text("Últimas mudanças de parâmetro", "forge-section"));
            Add(_history = ForgeTheme.Text("", "forge-hint"));
        }

        public override void Tick(PlaySession s) {
            _summary.text = Tx.T($"{s.PhysBones} PhysBones · {s.Receivers} contatos · {s.Raycasts} raycasts · custo do Forge {s.CostMs:0.000} ms por quadro");
            _shapes.Tick(s);
            _suspend.text = Tx.T(s.Rig.Suspended ? "✓ Suspenso: clique para retomar" : "Suspender o Animator");
            _suspend.EnableInClassList("forge-on", s.Rig.Suspended);
            while (_layers.childCount < s.Rig.layers.Count) _layers.Add(new LayerRow());
            while (_layers.childCount > s.Rig.layers.Count) _layers.RemoveAt(_layers.childCount - 1);
            for (var i = 0; i < s.Rig.layers.Count; i++) ((LayerRow)_layers[i]).Show(s.Rig.layers[i], s.Rig.GetWeight(s.Rig.layers[i].type));

            var parts = s.Behaviours.TrackingState.ToList();
            while (_tracking.childCount < parts.Count + 1) _tracking.Add(ForgeTheme.Text("", "forge-chip"));
            for (var i = 0; i < parts.Count; i++)
                Chip((Label)_tracking[i], PartName(parts[i].Key), parts[i].Value == VRC_AnimatorTrackingControl.TrackingType.Animation);
            Chip((Label)_tracking[parts.Count], s.Behaviours.LocomotionDisabled ? "Andar bloqueado" : "Andar livre", s.Behaviours.LocomotionDisabled);

            _events.text = Tx.T(Lines(s.Events.Select(e => $"{e.topic}: {e.text}" + (e.count > 1 ? $" (×{e.count})" : ""))));
            _history.text = Tx.T(Lines(s.Params.History.Select(h => $"{h.param}: {h.from:0.##} → {h.to:0.##} ({h.source})")));
        }

        private static string Lines(IEnumerable<string> all) {
            var last = all.Reverse().Take(10).ToList();
            return last.Count == 0 ? "Nada ainda." : string.Join("\n", last);
        }

        private static void Chip(Label l, string text, bool on) {
            l.text = Tx.T(text);
            l.EnableInClassList("forge-chip--on", on);
        }

        private static string PartName(BodyPart p) {
            switch (p) {
                case BodyPart.Head: return "Cabeça";
                case BodyPart.LeftHand: return "Mão E";
                case BodyPart.RightHand: return "Mão D";
                case BodyPart.Hip: return "Quadril";
                case BodyPart.LeftFoot: return "Pé E";
                case BodyPart.RightFoot: return "Pé D";
                case BodyPart.LeftFingers: return "Dedos E";
                case BodyPart.RightFingers: return "Dedos D";
                case BodyPart.Eyes: return "Olhos";
                default: return "Boca";
            }
        }

        private sealed class LayerRow : VisualElement {
            private readonly Label _name, _weight;
            public LayerRow() {
                AddToClassList("forge-row");
                Add(_name = ForgeTheme.Text("", "forge-grow"));
                Add(_weight = ForgeTheme.Text("", "forge-chip"));
            }
            public void Show(AvatarRig.Layer l, float weight) {
                _name.text = Tx.T(l.type + (l.isDefault ? " (padrão do VRChat)" : ""));
                _name.tooltip = Tx.T(l.controllerName);
                _weight.text = Tx.T(weight.ToString("0.00"));
                _weight.EnableInClassList("forge-chip--on", weight > 0f);
            }
        }
    }
}
