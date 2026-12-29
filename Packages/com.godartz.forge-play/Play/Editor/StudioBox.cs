using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Laboratório > Estúdio: os mesmos ajustes do painel de dentro dele, com as cores no seletor do Unity.</summary>
    internal sealed class StudioBox : ForgePlayTab {
        private readonly List<(Button button, Func<bool> on)> _states = new List<(Button, Func<bool>)>();
        private readonly List<KnobRow> _bars = new List<KnobRow>();
        private readonly List<Action> _live = new List<Action>();
        private readonly VisualElement _all, _edit;
        private readonly List<(Button button, Func<bool> on)> _choices = new List<(Button, Func<bool>)>();
        private readonly List<KnobRow> _forces = new List<KnobRow>();
        private readonly VisualElement _force = new VisualElement();
        private EditTopic _topic;
        private PhotoEdit _of;
        private Knob[] _knobs = Array.Empty<Knob>();
        private Button _back;
        private readonly Label _status, _hint;

        private static WalkMode Walk => PlaySession.Current?.Walk;

        public StudioBox() {
            style.flexGrow = 0f;
            Add(ForgeTheme.Text("Estúdio", "forge-section"));
            Add(_hint = ForgeTheme.Text("", "forge-hint"));
            var go = Wrap(this, null);
            go.Add(ForgeTheme.Button("Ir ao estúdio", () => Walk?.OpenStudio(), true));
            Add(_all = new VisualElement());
            _all.Add(_status = ForgeTheme.Text("", "forge-card-title"));
            var presets = Wrap(_all, null);
            var mix = Wrap(_all, null);
            mix.Add(ForgeTheme.Button("Aleatório", Studio.Shuffle));
            var past = ForgeTheme.Button("Voltar ao anterior", Studio.Back);
            past.tooltip = Tx.T("Desfaz o último sorteio ou a última troca de visual");
            mix.Add(past);
            _live.Add(() => past.SetEnabled(Studio.HasPast));
            State(mix, "Reagir à música", "Partículas, brilhos e cenário seguem a música, pelo AudioLink", () => Studio.React, () => Walk?.ToggleReact());
            State(mix, "Leve", "Mais fps para andar no estúdio: menos sombra e luz na tela. A foto ao vivo e a foto salva não mudam", () => Studio.Lean, () => Studio.Lean = !Studio.Lean);
            State(mix, "Edição simples", "Poucas barras que mexem em muita coisa", () => !Studio.Full, () => Studio.Full = false);
            State(mix, "Avançada", "Todas as opções", () => Studio.Full, () => Studio.Full = true);
            var easy = new VisualElement();
            var paints = Wrap(easy, null);
            foreach (var (name, hue) in Studio.Paints) paints.Add(ForgeTheme.Button(name, () => Studio.PaintAll(hue)));
            foreach (var k in Studio.EasyKnobs) Bar(easy, k);
            VisualElement places = null;
            for (var i = 0; i < Studio.Presets.Length; i++) {
                var k = i;
                if (i == Studio.Looks) places = Wrap(_all, "Cenários");
                State(places ?? presets, Studio.Presets[i].name, Studio.Presets[i].note, () => Studio.Using(k), () => Studio.Use(k));
            }

            _all.Add(easy);
            _live.Add(() => easy.style.display = Studio.Full ? DisplayStyle.None : DisplayStyle.Flex);

            _edit = Wrap(_all, "Editar a foto");
            var turn = Wrap(_all, "Plataforma e foto");
            State(turn, "Girar", "A plataforma leva o avatar. Em terceira pessoa a câmera fica parada", () => Studio.Spinning, Studio.ToggleSpin);
            for (var i = 0; i < PhotoCamera.FrameNames.Length; i++) {
                var f = (PhotoFrame)i;
                State(turn, PhotoCamera.FrameNames[i], "Abre a câmera de fotos já enquadrada", () => Walk?.Framed == f, () => Walk?.FramePhoto(f));
            }
            turn.Add(ForgeTheme.Button("Tirar foto", () => Walk?.TakePhoto(), true));
            Bar(_all, Studio.Speed);

            var back = Fold("Fundo e cores");
            var kinds = Wrap(back, null);
            for (var i = 0; i < Studio.BackNames.Length; i++) {
                var b = (StudioBack)i;
                State(kinds, Studio.BackNames[i], Studio.BackNotes[i], () => Studio.Look.back == b, () => Studio.SetBack(b));
            }
            State(kinds, "Três cores", "Com duas cores, a do meio é a mistura das outras", () => Studio.Look.three, () => Studio.Look.three = !Studio.Look.three);
            for (var i = 0; i < Studio.TintNames.Length; i++) {
                var k = i;
                Color(back, Studio.TintNames[i], Studio.TintNotes[i], () => Studio.TintOf(Studio.Look, k).Rgb, c => Studio.TintOf(Studio.Look, k).Rgb = c);
            }
            foreach (var k in Studio.BackKnobs) Bar(back, k);

            var air = Fold("Efeitos");
            var pieces = Wrap(air, null);
            for (var i = 0; i < Studio.PropNames.Length; i++) {
                var p = (StudioProp)i;
                State(pieces, Studio.PropNames[i], "Peça de luz atrás do avatar", () => Studio.Look.prop == p, () => Studio.Look.prop = p);
            }
            var around = Wrap(air, null);
            for (var i = 0; i < Studio.SceneNames.Length; i++) {
                var p = (StudioScene)i;
                State(around, Studio.SceneNames[i], "Lugar em volta da plataforma", () => Studio.Look.scene == p, () => Studio.SetScene(p));
            }
            foreach (var k in Studio.AirKnobs) Bar(air, k);
            foreach (var k in Studio.PictureKnobs) Bar(air, k);

            var lights = Fold("Luzes prontas");
            var sets = Wrap(lights, null);
            for (var i = 0; i < Studio.LightSets.Length; i++) {
                var k = i;
                var b = ForgeTheme.Button(Studio.LightSets[i].name, () => Studio.UseLights(k));
                b.tooltip = Tx.T(Studio.LightSets[i].note);
                sets.Add(b);
            }
            Bar(lights, Studio.Sun);
            Bar(lights, Studio.Ambient);
            lights.Add(ForgeTheme.Text("Cada luz se ajusta em Bancada de luz, mais abaixo. Dentro do estúdio a bancada é a dele.", "forge-hint"));
        }

        /// <summary>Os mesmos assuntos dos botões em volta da foto, com as barras do que está aberto.</summary>
        private void Topics(StudioModel m) {
            _of = m.Edit;
            _topic = null;
            _edit.Clear();
            _choices.Clear();
            _force.Clear();
            _forces.Clear();
            _knobs = Array.Empty<Knob>();
            _edit.style.flexDirection = FlexDirection.Column;
            Button Add(VisualElement to, string text, string tip, Func<bool> on, Action click) {
                var b = ForgeTheme.Button(text, click);
                b.tooltip = Tx.T(tip);
                to.Add(b);
                if (on != null) _choices.Add((b, on));
                return b;
            }
            var tools = Wrap(_edit, null);
            Add(tools, "Antes e depois", "À esquerda da foto, sem o acabamento. A foto salva sai inteira", () => Finish.Compare, m.Edit.ToggleCompare);
            Add(tools, "Desfazer", "Volta a última mudança da edição da foto", null, m.Edit.Undo);
            Add(tools, "Refazer", "Refaz o que foi desfeito", null, m.Edit.Redo);
            Add(tools, "Desfazer tudo", "Volta ao último Confirmar, ao último preset ou à entrada no estúdio", null, m.UndoAll);
            Add(tools, "Confirmar", "Guarda o que está na foto. Aceso: há edição sem confirmar", () => m.Pending, m.Confirm);
            Add(tools, "Tirar filtro e efeitos", "Pose, câmera, luz e moldura ficam", null, m.Edit.Clean);
            Add(tools, "Câmera original", "Volta ao enquadramento pronto", null, m.Edit.OriginalCamera);
            Add(tools, "Pose original", "A cópia escolhida em pé, sem ajuste à mão", null, m.Edit.OriginalPose);
            _back = Add(tools, "Recuperar a última montagem", "", null, m.Recover);
            var names = Wrap(_edit, null);
            var lists = new Dictionary<EditTopic, VisualElement>();
            foreach (var t in m.Edit.Topics) Add(names, t.name, t.note, () => _topic == t, () => {
                _topic = _topic == t ? null : t;
                foreach (var l in lists) l.Value.style.display = l.Key == _topic ? DisplayStyle.Flex : DisplayStyle.None;
            });
            foreach (var t in m.Edit.Topics) {
                var list = lists[t] = Wrap(_edit, null);
                list.style.display = DisplayStyle.None;
                foreach (var c in t.choices) Add(list, c.name, c.note, c.on, () => m.Edit.Pick(t, c));
            }
            _edit.Add(_force);
        }

        private void TickTopics(StudioModel m) {
            if (m == null) return;
            if (_of != m.Edit) Topics(m);
            foreach (var (button, on) in _choices) button.EnableInClassList("forge-on", on());
            _back.style.display = StudioModel.HasMontage ? DisplayStyle.Flex : DisplayStyle.None;
            _back.tooltip = Tx.T(StudioModel.MontageTitle);
            var knobs = _topic?.knobs() ?? Array.Empty<Knob>();
            if (!knobs.SequenceEqual(_knobs)) {
                _knobs = knobs;
                _force.Clear();
                _forces.Clear();
                foreach (var k in knobs) {
                    var row = new KnobRow(k);
                    _force.Add(row);
                    _forces.Add(row);
                }
            }
            foreach (var f in _forces) f.Tick();
        }

        /// <summary>Panoramas e cubos do projeto. As imagens de céu costumam ser .hdr ou .exr.</summary>
        public static Texture[] FindImages() => AssetDatabase.FindAssets("t:Texture", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct()
            .Where(p => p.EndsWith(".hdr", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".exr", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".cubemap", StringComparison.OrdinalIgnoreCase) || p.StartsWith(Skies.Folder + "/"))
            .Select(AssetDatabase.LoadAssetAtPath<Texture>).Where(t => t is Cubemap || t is Texture2D && t.width >= t.height * 2).ToArray();

        private Foldout Fold(string title) {
            var f = new Foldout { text = Tx.T(title), value = SessionState.GetBool("GodArtz.Forge.Play.Fold." + title, false) };
            f.RegisterValueChangedCallback(e => { if (e.target == f) SessionState.SetBool("GodArtz.Forge.Play.Fold." + title, e.newValue); });
            _all.Add(f);
            _live.Add(() => f.style.display = Studio.Full ? DisplayStyle.Flex : DisplayStyle.None);
            return f;
        }

        private void State(VisualElement parent, string text, string tip, Func<bool> on, Action click) {
            var b = ForgeTheme.Button(text, click);
            b.tooltip = Tx.T(tip);
            parent.Add(b);
            _states.Add((b, on));
        }

        private void Bar(VisualElement parent, Knob k) {
            var row = new KnobRow(k);
            parent.Add(row);
            _bars.Add(row);
        }

        private void Color(VisualElement parent, string name, string tip, Func<Color> get, Action<Color> set) {
            var f = new ColorField(Tx.T(name)) { showAlpha = false, tooltip = Tx.T(tip) };
            f.RegisterValueChangedCallback(e => set(e.newValue));
            _live.Add(() => f.SetValueWithoutNotify(get()));
            parent.Add(f);
        }

        public override void Tick(PlaySession s) {
            var w = s.Walk;
            var room = w != null && w.UsesRoom;
            _hint.text = Tx.T(room ? "" : "O estúdio fica na sala do Forge. Com chão próprio na cena, ligue o Laboratório temporário.");
            _hint.style.display = room ? DisplayStyle.None : DisplayStyle.Flex;
            _all.SetEnabled(Studio.Inside);
            _status.text = Tx.T(Studio.Describe());
            foreach (var (button, on) in _states) button.EnableInClassList("forge-on", on());
            foreach (var b in _bars) b.Tick();
            TickTopics(w?.Model);
            foreach (var l in _live) l();
        }
    }
}
