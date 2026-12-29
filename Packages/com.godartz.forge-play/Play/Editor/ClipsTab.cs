using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Aba "Animações": os movimentos do Test Animations, com os mesmos controles e a mesma posição do menu radial.</summary>
    internal sealed class ClipsTab : ForgePlayTab {
        private readonly Label _installed, _folder, _watch, _time, _note;
        private readonly VisualElement _library, _player;
        private readonly Label _report;
        private readonly ObjectField _file;
        private readonly Button _playOwn;
        private readonly Button[] _look = new Button[2];
        private TestClip _own;
        private bool _refused;
        private readonly List<(Button button, TestClip clip)> _clips = new List<(Button, TestClip)>();
        private readonly Button _pause, _stop, _back, _ahead, _loop;
        private readonly Slider _at, _speed;

        public ClipsTab() {
            var head = new VisualElement();
            head.AddToClassList("forge-row");
            Add(head);
            head.Add(ForgeTheme.Text("TESTE", "forge-test"));
            head.Add(ForgeTheme.Text("Apenas no Forge. Nada disto entra no avatar.", "forge-grow"));
            Add(_installed = ForgeTheme.Text("O avatar já tem o Test Animations instalado. Este aqui é separado e não mexe nele; use um de cada vez.", "forge-hint", "forge-warning"));

            Add(ForgeTheme.Text("Um clipe do seu projeto", "forge-section"));
            Add(_file = new ObjectField { objectType = typeof(AnimationClip), allowSceneObjects = false, tooltip = Tx.T("Escolha ou arraste uma animação até aqui" )});
            _file.RegisterValueChangedCallback(e => Choose(e.newValue as AnimationClip));
            var own = Wrap(this, null);
            own.Add(_playOwn = ForgeTheme.Button("Tocar", () => { if (_own != null) PlaySession.Current?.Clips.Toggle(_own); }));
            Add(_report = ForgeTheme.Text("", "forge-hint"));

            Add(_library = new VisualElement());
            var moves = Wrap(_library, "Movimentos");
            foreach (var clip in TestLibrary.Clips) {
                var c = clip;
                var b = ForgeTheme.Button(c.name, () => PlaySession.Current?.Clips.Toggle(c));
                b.tooltip = Tx.T("O que observar: " + c.watch);
                moves.Add(b);
                _clips.Add((b, c));
            }
            _library.Add(_watch = ForgeTheme.Text("", "forge-hint"));

            Add(_player = new VisualElement());
            var play = Wrap(_player, "Reprodução");
            play.Add(_back = Act("Quadro −", "Volta um quadro e pausa", c => c.Step(-1)));
            play.Add(_pause = Act("Pausar", "Segura a pose; a roupa continua assentando", c => c.SetPaused(!c.Paused)));
            play.Add(_ahead = Act("Quadro +", "Avança um quadro e pausa", c => c.Step(1)));
            play.Add(_stop = Act("Parar", "Devolve o corpo ao avatar", c => c.Stop()));
            play.Add(_loop = Act("Repetir", "Recomeça ao chegar no fim", c => c.Loop = !c.Loop));
            _player.Add(_at = new Slider(Tx.T("Tempo"), 0f, 1f));
            _at.AddToClassList("forge-short");
            _at.RegisterValueChangedCallback(e => PlaySession.Current?.Clips.Seek(e.newValue));
            _player.Add(_time = ForgeTheme.Text("", "forge-hint"));
            _player.Add(_speed = new Slider(Tx.T("Velocidade"), -ClipPreview.MaxSpeed, ClipPreview.MaxSpeed) { showInputField = true, tooltip = Tx.T("Esquerda volta no tempo, meio pausa, direita avança" )});
            _speed.AddToClassList("forge-short");
            _speed.RegisterValueChangedCallback(e => PlaySession.Current?.Clips.SetSpeed(Mathf.Abs(e.newValue) < 0.05f ? 0f : e.newValue));
            var speeds = Wrap(_player, null);
            foreach (var v in new[] { -1f, 0.25f, 0.5f, 1f, 2f }) {
                var speed = v;
                speeds.Add(Act(v < 0f ? "Reverso" : v.ToString("0.##", CultureInfo.InvariantCulture) + "×", null, c => c.SetSpeed(speed)));
            }
            speeds.Add(Act("Reiniciar física", "Roupa, cabelo e rabo voltam ao repouso. O movimento não muda.", c => c.ResetPhysics()));

            var looks = Wrap(_player, "Comparar roupas no mesmo quadro");
            for (var i = 0; i < 2; i++) {
                var k = i;
                var letter = i == 0 ? "A" : "B";
                var save = ForgeTheme.Button("Guardar " + letter, () => PlaySession.Current?.Looks.Save(k));
                save.tooltip = Tx.T("Guarda roupas, cores e acessórios de agora");
                looks.Add(save);
                looks.Add(_look[i] = ForgeTheme.Button("Ver " + letter, () => PlaySession.Current?.Looks.Show(k)));
            }

            Add(_note = ForgeTheme.Text("", "forge-hint", "forge-warning"));
            var files = Wrap(this, "Pacote");
            files.Add(ForgeTheme.Button("Localizar pasta", () => TestLibrary.Ask?.Invoke()));
            var site = ForgeTheme.Button("Página dos autores", () => Application.OpenURL(TestLibrary.Site));
            site.tooltip = Tx.T("O pacote é distribuído pelos autores, no Jinxxy de Kudalyn's Creations. O Forge não o inclui.");
            files.Add(site);
            Add(_folder = ForgeTheme.Text("", "forge-hint"));
            Add(ForgeTheme.Text("Captura de movimento e ícones: Kudalyn's Creations. Controlador: Fara McCaw. Cat Walk: Mixamo.", "forge-hint"));
        }

        private void Choose(AnimationClip clip) {
            var s = PlaySession.Current;
            if (s != null && _own != null && s.Clips.Current == _own) s.Clips.Stop();
            _own = clip != null ? TestClip.Of(clip) : null;
            Explain(s);
        }

        private void Explain(PlaySession s) {
            var r = _own != null && s != null ? ClipReport.Of((AnimationClip)_file.value, s.Rig.animator) : null;
            _refused = r?.refuse != null;
            _report.text = Tx.T(r == null ? "Toca por cima do avatar, só no teste. Nada é gravado." : _refused ? "Não dá para tocar. " + r.refuse : string.Join("\n", r.notes));
            _report.EnableInClassList("forge-warning", _refused);
        }

        public override void Bind(PlaySession s) => Explain(s);

        private static Button Act(string text, string tip, Action<ClipPreview> run) {
            var b = ForgeTheme.Button(text, () => { var s = PlaySession.Current; if (s != null) run(s.Clips); });
            b.tooltip = Tx.T(tip);
            return b;
        }

        private static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        public override void Tick(PlaySession s) {
            var c = s.Clips;
            var found = TestLibrary.Found;
            Show(_library, found);
            Show(_installed, c.AlreadyInAvatar);
            _folder.text = Tx.T(found ? TestLibrary.Folder : "Escolha a pasta do pacote já extraído. Os arquivos ficam onde estão.");
            var note = TestLibrary.Error ?? c.Note;
            Show(_note, note != null);
            _note.text = Tx.T(note ?? "");
            var mine = _own != null && c.Current == _own;
            _playOwn.SetEnabled(_own != null && !_refused);
            _playOwn.text = Tx.T(mine ? "Parar" : "Tocar");
            _playOwn.EnableInClassList("forge-test--on", mine);
            for (var i = 0; i < 2; i++) {
                _look[i].SetEnabled(s.Looks.Has(i));
                _look[i].EnableInClassList("forge-on", s.Looks.Shown == i);
            }
            Show(_player, found || _own != null || c.Active);
            foreach (var (button, clip) in _clips) {
                button.EnableInClassList("forge-test--on", c.Current == clip);
                button.SetEnabled(c.WhyNot(clip) == null);
            }
            Show(_watch, c.Active && c.Current.watch != null);
            if (c.Active) _watch.text = Tx.T("O que observar: " + c.Current.watch);
            foreach (var b in new[] { _back, _pause, _ahead, _stop }) b.SetEnabled(c.Active);
            _at.SetEnabled(c.Active);
            _pause.text = Tx.T(c.Paused ? "Retomar" : "Pausar");
            _loop.EnableInClassList("forge-on", c.Loop);
            _at.highValue = Mathf.Max(0.01f, c.Length);
            _at.SetValueWithoutNotify(c.Time);
            _speed.SetValueWithoutNotify(c.Speed);
            var total = Mathf.RoundToInt(c.Length * c.FrameRate);
            _time.text = c.Active ? string.Format(CultureInfo.InvariantCulture, "{0:0.00} de {1:0.00} s · quadro {2} de {3} · {4:0.##} fps", c.Time, c.Length, c.Frame, total, c.FrameRate) : "Nada tocando.";
        }
    }
}
