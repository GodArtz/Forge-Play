using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Aba "Outros": cópia vista pelos outros jogadores e sons.</summary>
    internal sealed class OthersTab : ForgePlayTab {
        private const int MaxLines = 12;
        private readonly List<(Button button, Func<PlaySession, bool> on)> _states = new List<(Button, Func<PlaySession, bool>)>();
        private readonly VisualElement _others;
        private readonly Label _differences, _sounds;
        private AudioSource[] _sources = Array.Empty<AudioSource>();

        private readonly CopiesBox _copies;

        public OthersTab() {
            Add(_copies = new CopiesBox());
            var others = Wrap(this, "Como os outros veem");
            State(others, "Cópia remota", s => s.Others != null, s => s.SetOthers(s.Others == null)).tooltip = Tx.T("O avatar ao lado, recebendo só o que a rede leva (Shift + O, andando)");
            Add(_others = new VisualElement());
            var options = Wrap(_others, null);
            State(options, "Quem vê é amigo", s => s.Others?.Friend ?? false, s => s.Others.Friend = !s.Others.Friend).tooltip = Tx.T("Parâmetro IsOnFriendsList");
            State(options, "Ouvir os outros", s => s.Others?.Listen ?? false, s => s.Others.Listen = !s.Others.Listen).tooltip = Tx.T("Toca o som da cópia no lugar do seu");
            var late = ForgeTheme.Button("Alguém entrou agora", () => PlaySession.Current?.SetOthers(true));
            late.tooltip = Tx.T("Recomeça a cópia: quem entra depois só recebe os parâmetros sincronizados");
            options.Add(late);
            var nets = Wrap(_others, null);
            foreach (var n in RemoteCopy.Networks) {
                var net = n;
                State(nets, net.name, s => s.Others != null && s.Others.Quality.name == net.name, s => s.Others.Quality = net).tooltip =
                    $"Chega {net.delay:0.0} s depois; parâmetros do avatar a cada {net.period:0.0} s";
            }
            _others.Add(_differences = ForgeTheme.Text("", "forge-hint"));

            Add(ForgeTheme.Text("Sons tocando agora", "forge-section"));
            Add(_sounds = ForgeTheme.Text("", "forge-hint"));
        }

        private Button State(VisualElement parent, string text, Func<PlaySession, bool> get, Action<PlaySession> click) {
            var b = ForgeTheme.Button(text, () => { if (PlaySession.Current != null) click(PlaySession.Current); });
            parent.Add(b);
            _states.Add((b, get));
            return b;
        }

        public override void Bind(PlaySession s) {
            _others.style.display = s?.Others != null ? DisplayStyle.Flex : DisplayStyle.None;
            _sources = s != null ? s.Avatar.GetComponentsInChildren<AudioSource>(true) : Array.Empty<AudioSource>();
        }

        public override void Tick(PlaySession s) {
            _copies.Tick();
            foreach (var (button, on) in _states) button.EnableInClassList("forge-on", on(s));
            if (s.Others != null) {
                var all = s.Others.Differences();
                _differences.text = Tx.T(all.Count == 0 ? "Os outros veem o mesmo que você."
                    : "O que muda para os outros:\n" + string.Join("\n", all.Take(MaxLines)) + (all.Count > MaxLines ? $"\n… e mais {all.Count - MaxLines}" : ""));
            }
            var playing = _sources.Where(a => a != null && a.isPlaying).Select(a => $"{a.name}: {(a.clip != null ? a.clip.name : "sem clipe")} · volume {a.volume:0.##}").ToList();
            _sounds.text = Tx.T(_sources.Length == 0 ? "O avatar não tem fontes de som." : playing.Count == 0 ? $"Nenhum. Fontes de som no avatar: {_sources.Length}." : string.Join("\n", playing));
        }
    }
}
