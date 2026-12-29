using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Aba "Laboratório": os mesmos ajustes do painel do mapa, mais os destinos e o laboratório temporário.</summary>
    internal sealed class LabTab : ForgePlayTab {
        private readonly List<(Button button, Func<bool> on)> _states = new List<(Button, Func<bool>)>();
        private readonly List<Action> _bars = new List<Action>();
        private readonly Label _status, _arrival, _hint;
        private readonly VisualElement _all;
        private readonly StudioBox _studio;
        private readonly SkyBox _skies;
        private readonly ModelBox _model;
        private readonly ThumbBox _thumb;
        private readonly Button _room, _panel, _undo, _redo;
        private readonly List<Button> _places = new List<Button>();

        private static WalkMode Walk => PlaySession.Current?.Walk;

        public LabTab() {
            Add(_hint = ForgeTheme.Text("O laboratório funciona no modo Andar.", "forge-hint"));
            Add(_all = new VisualElement());
            var go = Wrap(_all, "Mapa");
            for (var i = 0; i < WalkMode.Places.Count; i++) {
                var k = i;
                var b = ForgeTheme.Button(i == 0 ? "Respawn" : WalkMode.Places[i].name, () => Walk?.GoTo(k), i == 0);
                b.tooltip = Tx.T(WalkMode.Places[i].note);
                go.Add(b);
                _places.Add(b);
            }
            _all.Add(_arrival = ForgeTheme.Text("", "forge-hint"));
            var tools = Wrap(_all, null);
            tools.Add(_room = State("Laboratório temporário", () => Lab.ForceRoom, ToggleRoom));
            _room.tooltip = Tx.T("Testa na sala do Forge sem trocar a cena. Só vale até sair do Play.");
            tools.Add(_panel = ForgeTheme.Button("Painel de luz", () => Walk?.BringPanel()));
            tools.Add(ForgeTheme.Button("Repor objetos", () => Walk?.RestoreThings()));

            _all.Add(_studio = new StudioBox());
            _all.Add(_model = new ModelBox());
            _all.Add(_thumb = new ThumbBox());
            _all.Add(_skies = new SkyBox());

            _all.Add(ForgeTheme.Text("Ambiente", "forge-section"));
            _all.Add(_status = ForgeTheme.Text("", "forge-card-title"));
            var steps = Wrap(_all, null);
            steps.Add(_undo = ForgeTheme.Button("Desfazer", LabPast.Undo));
            steps.Add(_redo = ForgeTheme.Button("Refazer", LabPast.Redo));
            var mixes = Wrap(_all, "Combinações prontas");
            for (var i = 0; i < LabMixes.All.Length; i++) {
                var k = i;
                var b = State(LabMixes.All[i].name, () => LabPast.Mix == k, () => LabMixes.Use(k));
                b.tooltip = Tx.T(LabMixes.All[i].note);
                mixes.Add(b);
            }
            var look = Wrap(_all, null);
            look.Add(State("Luz da cena", () => Lab.Shows(LabMode.Scene), Lab.Scene));
            look.Add(State("Estúdio neutro", () => Lab.Shows(LabMode.Neutral), Lab.Neutral));
            foreach (var (name, hour) in new[] { ("Dia", 13f), ("Tarde", 17.25f), ("Noite", 22f) })
                look.Add(State(name, () => Lab.Shows(LabMode.Sky) && !Lab.Look.sync && Mathf.Approximately(Lab.Look.hour, hour), () => Lab.SetHour(hour)));
            look.Add(State("Relógio do PC", () => Lab.Shows(LabMode.Sky) && Lab.Look.sync, () => Lab.Sync(!Lab.Look.sync)));
            var sky = Wrap(_all, null);
            for (var i = 0; i < Lab.WeatherNames.Length; i++) {
                var w = (Weather)i;
                sky.Add(State(Lab.WeatherNames[i], () => Lab.Shows(LabMode.Sky) && Lab.Look.weather == w, () => Lab.SetWeather(w)));
            }
            foreach (var k in Lab.Sky) Bar(_all, k);
            var sound = Wrap(_all, null);
            var mute = State("Som do clima", () => !WeatherSounds.Muted, () => WeatherSounds.Muted = !WeatherSounds.Muted);
            mute.tooltip = Tx.T("Liga ou cala só o clima. Têm som: chuva, chuva com trovão e neve. Fica salvo neste computador.");
            sound.Add(mute);
            sound.Add(ForgeTheme.Text("Para usar sons seus, ponha arquivos em " + WeatherSounds.Folder + " com os nomes: " + string.Join(", ", WeatherSounds.FileNames) + " e " + WeatherSounds.Thunder + " 1 a " + WeatherSounds.Thunders + " (1 é o mais perto).", "forge-hint"));

            var ab = Wrap(_all, "Comparar");
            for (var i = 0; i < 2; i++) {
                var slot = i;
                var letter = i == 0 ? "A" : "B";
                ab.Add(ForgeTheme.Button("Guardar " + letter, () => Lab.Save(slot)));
                var show = State("Ver " + letter, () => Lab.Showing(slot), () => Lab.Show(slot));
                show.tooltip = Tx.T("Troca luz, clima e lente. A câmera e a pose ficam como estão.");
                ab.Add(show);
            }

            _all.Add(ForgeTheme.Text("Bancada de luz", "forge-section"));
            _all.Add(ForgeTheme.Text("As três primeiras acompanham o avatar. A móvel fica onde for solta.", "forge-hint"));
            for (var i = 0; i < Lab.LightNames.Length; i++) {
                var k = i;
                var fold = new Foldout { text = Tx.T(Lab.LightNames[i]), value = false };
                var row = Wrap(fold, null);
                row.Add(State("Ligada", () => Lab.Light(k).on, () => Lab.Light(k).on = !Lab.Light(k).on));
                row.Add(State("Sombra", () => Lab.Light(k).shadow, () => Lab.Light(k).shadow = !Lab.Light(k).shadow));
                if (i == 3) row.Add(ForgeTheme.Button("Trazer para o avatar", () => Walk?.BringLamp()));
                foreach (var knob in Lab.Lights[i]) Bar(fold, knob);
                _all.Add(fold);
            }

            var lens = Wrap(_all, "Lente");
            lens.Add(State("Tremor do calor", () => Lab.Look.shimmer, () => Lab.Look.shimmer = !Lab.Look.shimmer));
            lens.Add(ForgeTheme.Button("Desligar efeitos", Lab.ClearLens));
            foreach (var k in Lab.Lens) Bar(_all, k);
            _all.Add(ForgeTheme.Text("Muda só a imagem de quem anda. Espelho, câmera de fotos e materiais do avatar não mudam. No estúdio a foto também sai com o brilho, a vinheta e as barras dele.", "forge-hint"));

            var quality = Wrap(_all, "Qualidade");
            for (var i = 0; i < Lab.QualityNames.Length; i++) {
                var q = (LabQuality)i;
                quality.Add(State(Lab.QualityNames[i], () => Lab.Quality == q, () => Lab.Quality = q));
            }
        }

        private static void ToggleRoom() {
            var s = PlaySession.Current;
            Lab.ForceRoom = !Lab.ForceRoom;
            if (s?.Walk == null) return;
            s.SetWalking(false);
            s.SetWalking(true);
        }

        private Button State(string text, Func<bool> on, Action click) {
            var b = ForgeTheme.Button(text, click);
            _states.Add((b, on));
            return b;
        }

        private void Bar(VisualElement parent, Knob k) {
            var row = new KnobRow(k);
            parent.Add(row);
            _bars.Add(row.Tick);
        }

        public override void Tick(PlaySession s) {
            var w = s.Walk;
            _hint.style.display = w == null ? DisplayStyle.Flex : DisplayStyle.None;
            _all.SetEnabled(w != null);
            foreach (var (button, on) in _states) button.EnableInClassList("forge-on", on());
            foreach (var b in _bars) b();
            _studio.Tick(s);
            _model.Tick(s);
            _thumb.Tick(s);
            _skies.Tick(s);
            _status.text = Tx.T(Lab.Describe());
            _undo.SetEnabled(LabPast.CanUndo);
            _redo.SetEnabled(LabPast.CanRedo);
            _arrival.text = Tx.T(w?.Arrival ?? "");
            for (var i = 1; i < _places.Count; i++) _places[i].style.display = w == null || w.UsesRoom ? DisplayStyle.Flex : DisplayStyle.None;
            _room.style.display = w != null && w.UsesRoom && !Lab.ForceRoom ? DisplayStyle.None : DisplayStyle.Flex;
            _panel.text = Tx.T(w != null && w.PanelNear ? "Guardar o painel" : "Trazer o painel de luz");
        }
    }
}
