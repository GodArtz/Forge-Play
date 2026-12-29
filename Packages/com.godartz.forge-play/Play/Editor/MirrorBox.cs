using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Barra com nome, valor, liga/desliga e volta ao padrão de um ajuste.</summary>
    internal sealed class KnobRow : VisualElement {
        private readonly Knob _knob;
        private readonly Slider _bar;
        private readonly Label _value;
        private readonly Button _on, _reset;

        public KnobRow(Knob k, string name = null) {
            _knob = k;
            AddToClassList("forge-row");
            _bar = new Slider(Tx.T(name ?? k.name), k.min, k.max) { tooltip = Tx.T((k.tip != null ? k.tip + ". " : "") + $"De {k.Say(k.min)} a {k.Say(k.max)}" )};
            _bar.AddToClassList("forge-grow");
            _bar.RegisterValueChangedCallback(e => k.set(e.newValue));
            Add(_bar);
            _value = ForgeTheme.Text("", "forge-hint");
            _value.style.minWidth = 64f;
            _value.style.unityTextAlign = TextAnchor.MiddleRight;
            Add(_value);
            if (k.on != null) Add(_on = ForgeTheme.Button("Ligado", () => k.turn(!k.on())));
            _reset = ForgeTheme.Button("↺", k.Reset);
            _reset.tooltip = Tx.T("Voltar ao padrão");
            Add(_reset);
        }

        public void Tick() {
            _bar.SetValueWithoutNotify(_knob.get());
            var text = _knob.Say(_knob.get());
            Tx.Put(_value, text);
            _on?.EnableInClassList("forge-on", _knob.on());
            // Aceso só quando há o que voltar.
            _reset.SetEnabled(_knob.Changed);
        }
    }

    /// <summary>Corpo > Espelhos: os mesmos ajustes do menu R, Options, mais o espelho da sala e o lugar do menu radial.</summary>
    internal sealed class MirrorBox : ForgePlayTab {
        private readonly List<(Button button, Func<bool> on)> _states = new List<(Button, Func<bool>)>();
        private readonly List<KnobRow> _bars = new List<KnobRow>();
        private readonly List<Button> _walking = new List<Button>();
        private readonly Label _copy, _personal, _face, _room, _menu;

        private static WalkMode Walk => PlaySession.Current?.Walk;

        public MirrorBox() {
            style.flexGrow = 0f;
            var personal = Fold("Espelho pessoal");
            var row = Wrap(personal, null);
            Live(State(row, "Ligado (M)", "Aparece à sua frente", () => Walk?.PersonalMirrorOn ?? false, () => Walk?.TogglePersonalMirror()));
            foreach (var f in new[] { Mirrors.Grabbable, Mirrors.Immersive, Mirrors.Snap, Mirrors.Border, Mirrors.Others, Mirrors.World, Mirrors.Ui }) Switch(row, f);
            Live(State(row, "Travar no mundo", "Prende o espelho no ponto em que está. Mirar nele também mostra este botão", () => Walk?.MirrorLocked ?? false, () => Walk?.ToggleMirrorLock()));
            Live(State(row, "Calibration Mirror (simulação)", "Pose IK com os pontos dos rastreadores marcados no vidro. Não calibra rastreadores de verdade.", () => Walk?.Calibrating ?? false, () => Walk?.ToggleCalibration()));
            var track = Wrap(personal, "Tracking");
            for (var i = 0; i < Mirrors.TrackingNames.Length; i++) {
                var t = (MirrorTracking)i;
                State(track, Mirrors.TrackingNames[i], Mirrors.TrackingNotes[i], () => Mirrors.Tracking == t, () => Mirrors.Tracking = t);
            }
            Bar(personal, Mirrors.PersonalOpacity);
            personal.Add(_personal = ForgeTheme.Text("", "forge-hint"));
            personal.Add(_copy = ForgeTheme.Text("Sem cópia remota ativa: Show Other Players não tem o que mostrar.", "forge-hint"));
            personal.Add(ForgeTheme.Button("Reset Personal Mirror", () => { if (Walk != null) Walk.ResetPersonalMirror(); else Mirrors.ResetPersonal(); }));

            var face = Fold("Espelho facial");
            var modes = Wrap(face, null);
            for (var i = 0; i < Mirrors.FaceNames.Length; i++) {
                var m = (FaceMode)i;
                Live(State(modes, Mirrors.FaceNames[i], "F4 passa por todos, N liga e desliga", () => (Walk?.Face ?? FaceMode.Off) == m, () => Walk?.SetFace(m)));
            }
            Switch(modes, Mirrors.FaceBack);
            Bar(face, Mirrors.FaceOpacity);
            Bar(face, Mirrors.FaceSize);
            Bar(face, Mirrors.FaceZoom);
            var stream = Wrap(face, "Transmissão");
            Live(State(stream, "Transmitir em janela", "Janela só com o rosto, para capturar no OBS. Continua com o espelho escondido.", () => Mirrors.Streaming, () => Walk?.ToggleFaceStream()));
            State(stream, "Fundo verde", "Para recortar o rosto no OBS", Mirrors.FaceGreen.get, Mirrors.FaceGreen.Flip);
            face.Add(_face = ForgeTheme.Text("", "forge-hint"));
            face.Add(ForgeTheme.Text("A saída direta por Spout precisa do pacote KlakSpout, que não está no projeto. A janela faz o mesmo papel no OBS.", "forge-hint"));
            face.Add(ForgeTheme.Button("Reset Face Mirror", () => { if (Walk != null) Walk.ResetFaceMirror(); else Mirrors.ResetFace(); }));

            var room = Fold("Espelhos do mapa");
            var kinds = Wrap(room, null);
            for (var i = 0; i < Mirrors.RoomNames.Length; i++) {
                var k = (RoomMirrorKind)i;
                State(kinds, Mirrors.RoomNames[i], Mirrors.RoomNotes[i], () => Mirrors.Room == k, () => Mirrors.Room = k);
            }
            var sizes = Wrap(room, "Resolução");
            for (var i = 0; i < Mirrors.SizeNames.Length; i++) {
                var size = (MirrorSize)i;
                State(sizes, Mirrors.SizeNames[i], Mirrors.SizeNotes[i], () => Mirrors.Size == size, () => Mirrors.Size = size);
            }
            room.Add(_room = ForgeTheme.Text("", "forge-hint"));
            var details = Wrap(personal, "Resolução");
            for (var i = 0; i < Mirrors.DetailNames.Length; i++) {
                var d = (MirrorDetail)i;
                State(details, Mirrors.DetailNames[i], "Só do espelho pessoal. Full já é nítido de perto; Unlimited deixa as bordas mais lisas e pesa mais; Half e Quarter são para computadores fracos.", () => Mirrors.Detail == d, () => Mirrors.Detail = d);
            }

            var menu = Fold("Lugar do menu radial na tela");
            var where = Wrap(menu, null);
            Live(State(where, "Mover na tela do jogo", "O mesmo que R > Options > Action Menu > Menu Position", () => Walk?.MovingMenu ?? false, () => Walk?.MoveMenu()));
            where.Add(ForgeTheme.Button("Restaurar padrão", () => MenuSettings.At = MenuSettings.NormalAt));
            menu.Add(_menu = ForgeTheme.Text("", "forge-hint"));
        }

        private Foldout Fold(string title) {
            var f = new Foldout { text = Tx.T(title), value = SessionState.GetBool("GodArtz.Forge.Play.Fold." + title, false) };
            f.RegisterValueChangedCallback(e => { if (e.target == f) SessionState.SetBool("GodArtz.Forge.Play.Fold." + title, e.newValue); });
            Add(f);
            return f;
        }

        private Button State(VisualElement parent, string text, string tip, Func<bool> on, Action click) {
            var b = ForgeTheme.Button(text, click);
            b.tooltip = Tx.T(tip);
            parent.Add(b);
            _states.Add((b, on));
            return b;
        }

        private void Switch(VisualElement parent, Flag f) => State(parent, f.name.Replace("\n", " "), f.tip, f.get, f.Flip);

        /// <summary>Só funciona andando.</summary>
        private void Live(Button b) => _walking.Add(b);

        private void Bar(VisualElement parent, Knob k) {
            var row = new KnobRow(k);
            parent.Add(row);
            _bars.Add(row);
        }

        private static string Size(Vector2Int p) => p == Vector2Int.zero ? "desligado ou fora da tela" : $"{p.x} × {p.y} px";

        public override void Tick(PlaySession s) {
            var w = s.Walk;
            foreach (var (button, on) in _states) button.EnableInClassList("forge-on", on());
            foreach (var b in _bars) b.Tick();
            foreach (var b in _walking) b.SetEnabled(w != null);
            _copy.style.display = s.Others == null ? DisplayStyle.Flex : DisplayStyle.None;
            _personal.text = Tx.T(w == null ? "Só no modo Andar" : "Reflexo: " + Size(w.PersonalPixels));
            _face.text = Tx.T(w == null ? "Só no modo Andar" : (Mirrors.Streaming ? "Transmitindo · " : "") + (w.FacePixels == 0 ? "Rosto: desligado, sem custo" : $"Rosto: {w.FacePixels} × {w.FacePixels} px"));
            _room.text = Tx.T($"Vale para o mais perto de você: {Mirrors.SpotNames[Mirrors.Spot].ToLowerInvariant()}. Reflexo: {(w == null ? "só no modo Andar" : Size(w.RoomPixels))}. Os mesmos botões ficam ao lado de cada espelho.");
            var at = MenuSettings.At;
            _menu.text = Tx.T($"X {at.x * 100f:0.0}% · Y {at.y * 100f:0.0}%. Fica neste computador, para qualquer avatar.");
        }
    }

    /// <summary>Saída de vídeo local do rosto, para o OBS capturar a janela. Nada sai do computador por aqui.</summary>
    internal sealed class ForgeFaceWindow : EditorWindow {
        public static void Open() {
            var isNew = !HasOpenInstances<ForgeFaceWindow>();
            var w = GetWindow<ForgeFaceWindow>(true, "Forge Rosto");
            w.minSize = new Vector2(200, 200);
            if (isNew) w.position = new Rect(140, 140, 600, 600);
            w.Show();
            // O jogo continua com o teclado e o mouse.
            var game = Type.GetType("UnityEditor.GameView,UnityEditor");
            if (game != null) FocusWindowIfItsOpen(game);
        }

        private void OnEnable() => EditorApplication.update += Tick;

        private void OnDisable() {
            EditorApplication.update -= Tick;
            // Fechar a janela encerra a transmissão.
            Mirrors.Streaming = false;
        }

        private void Tick() {
            if (Mirrors.Streaming) Repaint(); else Close();
        }

        private void OnGUI() {
            // No Play o Unity escurece as janelas do editor; aqui a cor tem que sair exata.
            GUI.color = Color.white;
            var all = new Rect(0, 0, position.width, position.height);
            EditorGUI.DrawRect(all, Mirrors.Face.green ? Color.green : Color.black);
            if (Mirrors.FaceImage != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(all, Mirrors.FaceImage, ScaleMode.ScaleToFit, true);
        }
    }
}
