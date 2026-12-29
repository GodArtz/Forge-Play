using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Aba "Rosto": demonstração do Face Tracking, expressões, medidores e lista de problemas.</summary>
    internal sealed class FaceTab : ForgePlayTab {
        private readonly List<(Button button, Func<FaceDemo, bool> on)> _states = new List<(Button, Func<FaceDemo, bool>)>();
        private readonly List<(Button button, FaceStep card)> _cardButtons = new List<(Button, FaceStep)>();
        private readonly Label _method, _detail, _camera, _summary, _none;
        private readonly Button _play, _scan;
        private readonly VisualElement _cards, _targets, _problems, _all;
        private readonly KnobRow _pace;
        private readonly FaceMeters _meters;
        private FaceDemo _face;
        private object _rig;
        private IReadOnlyList<FaceProblem> _shown;
        private int _copies = -1;
        private double _last;

        private static FaceDemo Now => PlaySession.Current?.Face;

        public FaceTab() {
            var top = new VisualElement();
            top.AddToClassList("forge-row");
            top.Add(ForgeTheme.Text("Método deste avatar:", "forge-hint"));
            top.Add(_method = ForgeTheme.Text("", "forge-state"));
            _method.style.marginLeft = 6f;
            Add(top);
            Add(_detail = ForgeTheme.Text("", "forge-hint"));
            Add(_all = new VisualElement());

            var run = Wrap(_all, null);
            run.style.alignItems = Align.Center;
            run.Add(_play = ForgeTheme.Button("Demonstração", () => Now?.TogglePlay(), true));
            _play.tooltip = Tx.T("O rosto percorre sozinho todos os movimentos e expressões que o avatar tem");
            Tool(run, "‹", "Movimento anterior", f => f.Skip(-1));
            Tool(run, "›", "Próximo movimento", f => f.Skip(1));
            State(run, "Loop", "Ao chegar ao fim, começa de novo", _ => FaceDemo.Loop, _ => FaceDemo.Loop = !FaceDemo.Loop);
            State(run, "Medidores na tela", "Mostra as barras também na aba Game", _ => FaceDemo.Meters, _ => FaceDemo.Meters = !FaceDemo.Meters);
            _all.Add(_pace = new KnobRow(FaceDemo.Pace));

            var eyes = Wrap(_all, "Câmera");
            for (var i = 0; i < FaceDemo.EyeNames.Length; i++) {
                var e = (FaceEye)i;
                State(eyes, FaceDemo.EyeNames[i], FaceDemo.EyeNotes[i], _ => FaceDemo.Eye == e, _ => FaceDemo.Eye = e);
            }
            _all.Add(_camera = ForgeTheme.Text("", "forge-hint"));
            _targets = Wrap(_all, "Quem faz o rosto");

            _cards = Wrap(_all, "Expressões");

            _all.Add(ForgeTheme.Text("Medidores", "forge-section"));
            var board = new VisualElement();
            board.style.backgroundColor = (Color)new Color32(0x14, 0x14, 0x18, 0xFF);
            board.style.paddingLeft = board.style.paddingRight = 14f;
            board.style.paddingTop = 8f;
            board.style.paddingBottom = 10f;
            board.style.flexShrink = 0f;
            board.style.borderTopLeftRadius = board.style.borderTopRightRadius = board.style.borderBottomLeftRadius = board.style.borderBottomRightRadius = 8f;
            board.Add(_meters = new FaceMeters(6, 12f));
            _all.Add(board);

            _all.Add(ForgeTheme.Text("Problemas", "forge-section"));
            var find = Wrap(_all, null);
            find.style.alignItems = Align.Center;
            find.Add(_scan = ForgeTheme.Button("Procurar problemas", () => Now?.Search()));
            _scan.tooltip = Tx.T("Leva cada controle ao extremo, um por vez, e mede o que mudou no rosto");
            find.Add(_summary = ForgeTheme.Text("", "forge-hint"));
            _all.Add(_problems = new VisualElement());
            Add(_none = ForgeTheme.Text("Sem Face Tracking para demonstrar neste avatar.", "forge-hint", "forge-warning"));
            // As barras pedem mais quadros que o resto do painel, e só com a aba à vista.
            schedule.Execute(Live).Every(33);
        }

        private void State(VisualElement row, string name, string tip, Func<FaceDemo, bool> on, Action<FaceDemo> run) {
            var b = Tool(row, name, tip, run);
            _states.Add((b, on));
        }

        private static Button Tool(VisualElement row, string name, string tip, Action<FaceDemo> run) {
            var b = ForgeTheme.Button(name, () => { if (Now != null) run(Now); });
            b.tooltip = Tx.T(tip);
            row.Add(b);
            return b;
        }

        private void Live() {
            var face = Now;
            if (face == null || resolvedStyle.display == DisplayStyle.None || panel == null) return;
            var dt = Mathf.Clamp((float)(EditorApplication.timeSinceStartup - _last), 0.001f, 0.2f);
            _last = EditorApplication.timeSinceStartup;
            if (face.Any) _meters.Tick(face, dt);
        }

        private static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        public override void Tick(PlaySession s) {
            var face = s.Face;
            if (resolvedStyle.display == DisplayStyle.None) return;
            if (_face != face || _rig != face.Subject || _copies != FixedCopies.Version) Rebuild(face);
            Show(_all, face.Any);
            Show(_none, !face.Any);
            _method.text = Tx.T(face.Method);
            _method.EnableInClassList("forge-state--on", face.Any);
            _detail.text = Tx.T(face.Detail);
            _play.text = face.Run == FaceRun.Demo ? "Parar demonstração" : "Demonstração";
            _pace.Tick();
            foreach (var (b, on) in _states) b.EnableInClassList("forge-on", on(face));
            foreach (var (b, card) in _cardButtons) b.EnableInClassList("forge-on", face.Card == card);
            _camera.text = Tx.T(s.Walk == null ? "A câmera automática e os medidores na tela só funcionam no modo Andar." : FaceDemo.EyeNotes[(int)FaceDemo.Eye] + ".");
            _scan.text = Tx.T(face.Run == FaceRun.Scan ? "Parar busca" : "Procurar problemas");
            Report(face);
        }

        private void Rebuild(FaceDemo face) {
            _face = face;
            _rig = face.Subject;
            _copies = FixedCopies.Version;
            _states.RemoveAll(x => x.button.parent == _targets);
            _targets.Clear();
            State(_targets, "Você", "O avatar em teste", f => f.Target == null, f => f.Target = null);
            foreach (var c in FixedCopies.All) {
                var copy = c;
                State(_targets, copy.Name, "Só o rosto da cópia se mexe; o corpo fica como está", f => f.Target == copy, f => f.Target = copy);
            }
            _cards.Clear();
            _cardButtons.Clear();
            foreach (var c in face.Cards) {
                var card = c;
                var b = ForgeTheme.Button(card.title, () => Now?.Show(card));
                b.tooltip = Tx.T("Clique de novo para soltar");
                b.style.minWidth = 92f;
                b.style.height = 34f;
                _cards.Add(b);
                _cardButtons.Add((b, card));
            }
        }

        private void Report(FaceDemo face) {
            var found = face.Problems;
            _summary.text = Tx.T(face.Run == FaceRun.Scan ? face.Status : found == null ? "Ainda não medido." :
                $"{face.Tested} controles medidos: {found.Count(p => p.kind == FaceIssue.Error)} erros, {found.Count(p => p.kind == FaceIssue.Warning)} avisos, {found.Count(p => p.kind == FaceIssue.Note)} observações.");
            if (ReferenceEquals(found, _shown)) return;
            _shown = found;
            _problems.Clear();
            if (found == null) return;
            foreach (var p in found) {
                var row = new VisualElement();
                row.style.flexShrink = 0f;
                row.style.marginTop = 4f;
                row.style.paddingLeft = 8f;
                row.style.borderLeftWidth = 3f;
                row.style.borderLeftColor = p.kind == FaceIssue.Error ? ForgeTheme.Red : p.kind == FaceIssue.Warning ? (Color)new Color32(0xFF, 0xB7, 0x4D, 0xFF) : (Color)new Color32(0x6E, 0x6E, 0x78, 0xFF);
                row.Add(ForgeTheme.Text((p.kind == FaceIssue.Error ? "Erro: " : p.kind == FaceIssue.Warning ? "Aviso: " : "Observação: ") + p.title));
                var detail = ForgeTheme.Text(p.detail, "forge-hint");
                detail.style.whiteSpace = WhiteSpace.Normal;
                row.Add(detail);
                _problems.Add(row);
            }
        }
    }
}
