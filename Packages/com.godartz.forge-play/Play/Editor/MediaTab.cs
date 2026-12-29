using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A fila do player: colar link, escolher ou arrastar um arquivo. A mesma antes e durante o teste.</summary>
    internal sealed partial class MediaQueueView : VisualElement {
        private readonly VisualElement _list;
        private readonly TextField _link;
        private readonly Label _said, _queued;

        // Botões de uma cópia particular, se ela tiver algum.
        partial void LocalButtons(VisualElement row);
        partial void LocalFill();

        private static VisualElement Wrap(VisualElement parent) {
            var w = new VisualElement();
            w.AddToClassList("forge-wrap");
            parent.Add(w);
            return w;
        }

        public MediaQueueView() {
            var add = Wrap(this);
            add.Add(_link = new TextField { tooltip = Tx.T("Enter toca, ou deixa escolhido antes do teste") });
            _link.AddToClassList("forge-quick");
            ForgeTheme.Hint(_link, "Colar o link de um vídeo");
            _link.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) Use(true); }, TrickleDown.TrickleDown);
            add.Add(ForgeTheme.Button("Tocar", () => Use(true)));
            add.Add(ForgeTheme.Button("Pôr na fila", () => Use(false)));
            Add(_said = ForgeTheme.Text(MediaQueue.Accepts + ".", "forge-hint"));
            var more = Wrap(this);
            var pick = ForgeTheme.Button("Arquivo do PC", () => MediaQueue.Ask?.Invoke());
            pick.tooltip = Tx.T("Para testar o AudioLink sem internet. O arquivo toca de onde está; nada é copiado. Também dá para arrastar até aqui");
            more.Add(pick);
            LocalButtons(more);
            Add(_queued = ForgeTheme.Text("Na fila", "forge-section"));
            Add(_list = new VisualElement());

            RegisterCallback<DragUpdatedEvent>(_ => { if (Dragged().Any()) DragAndDrop.visualMode = DragAndDropVisualMode.Copy; });
            RegisterCallback<DragPerformEvent>(_ => {
                var files = Dragged().ToArray();
                if (files.Length == 0) return;
                DragAndDrop.AcceptDrag();
                MediaQueue.Add(files);
            });
            RegisterCallback<AttachToPanelEvent>(_ => { MediaQueue.Changed += Fill; Fill(); });
            RegisterCallback<DetachFromPanelEvent>(_ => MediaQueue.Changed -= Fill);
            // Antes do teste não há sessão para recolher o nome dos links.
            schedule.Execute(() => { if (PlaySession.Current == null) YouTube.Tick(); }).Every(500);
        }

        private static IEnumerable<string> Dragged() => (DragAndDrop.paths ?? Array.Empty<string>()).Where(System.IO.File.Exists).Select(System.IO.Path.GetFullPath);

        private void Use(bool play) {
            var why = MediaQueue.Paste(_link.value, play);
            if (why == null) _link.value = "";
            _said.text = Tx.T(why ?? MediaQueue.Accepts + ".");
            _said.EnableInClassList("forge-warning", why != null);
        }

        private void Fill() {
            LocalFill();
            _list.Clear();
            for (var i = 0; i < MediaQueue.Items.Count; i++) {
                var k = i;
                var row = new VisualElement();
                row.AddToClassList("forge-row");
                var item = MediaQueue.Items[i];
                var b = ForgeTheme.Button($"{i + 1}. {item.Name}", () => MediaQueue.Choose(k, true));
                b.AddToClassList("forge-grow");
                b.AddToClassList("forge-clip-text");
                b.EnableInClassList("forge-on", i == MediaQueue.Index);
                // Antes do teste nada toca: só fica escolhido.
                b.tooltip = Tx.T(MediaQueue.WhyNot(item) ?? (PlaySession.Current == null ? "Usar esta no teste. Começa pausada." : "Tocar esta"));
                row.Add(b);
                var off = ForgeTheme.Button("✕", () => MediaQueue.Remove(k));
                off.style.alignSelf = Align.Stretch;
                off.tooltip = Tx.T("Tira da fila. Nenhum arquivo é apagado");
                row.Add(off);
                _list.Add(row);
            }
            _queued.style.display = MediaQueue.Items.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }

    /// <summary>Aba "Mídia": o mesmo player da tela do mapa, a fila e o diagnóstico do AudioLink.</summary>
    internal sealed class MediaTab : ForgePlayTab {
        private readonly Label _name, _state, _time, _link, _materials;
        private readonly Button _play, _repeat, _mute, _retry, _lights, _near, _local;
        private readonly Slider _at, _volume, _gain, _glow, _smooth, _limit;
        private readonly ProgressBar[] _bands = new ProgressBar[4];
        private readonly VisualElement _light;

        public MediaTab() {
            var power = Wrap(this, null);
            power.Add(_local = Act("Local", m => m.Power(!m.On)));
            _local.tooltip = Tx.T("Liga ou desliga o player neste computador. Desligado, nada dele roda em segundo plano, nem o AudioLink. Ligar volta ao mesmo ponto");
            Add(_name = ForgeTheme.Text("", "forge-card-title"));
            Add(_state = ForgeTheme.Text("", "forge-hint"));
            var fix = Wrap(this, null);
            fix.Add(_retry = ForgeTheme.Button("Tentar novamente", () => Media?.Retry(), true));
            var play = Wrap(this, null);
            play.Add(Act("Anterior", m => m.Previous()));
            play.Add(Act("−10 s", m => m.Skip(-10f)));
            play.Add(_play = Act("Tocar", m => m.Toggle()));
            play.Add(Act("Parar", m => m.Stop()));
            play.Add(Act("+10 s", m => m.Skip(10f)));
            play.Add(Act("Próxima", m => m.Next()));
            play.Add(_repeat = ForgeTheme.Button("", () => MediaQueue.Repeat = (MediaRepeat)(((int)MediaQueue.Repeat + 1) % 3)));
            Add(_at = Bar("Tempo", 1f, null, v => { if (Media != null) Media.Seek(v * Media.Length); }));
            Add(_time = ForgeTheme.Text("", "forge-hint"));
            Add(_volume = Bar("Volume", 1f, "O que você ouve. A análise do AudioLink não muda.", v => MediaQueue.Volume = v));
            var sound = Wrap(this, null);
            sound.Add(_mute = ForgeTheme.Button("Mudo", () => MediaQueue.Muted = !MediaQueue.Muted));
            sound.Add(ForgeTheme.Text("O mudo silencia só a escuta: a análise continua. Para zerar a análise, pause.", "forge-hint", "forge-grow"));

            Add(ForgeTheme.Text("Fila", "forge-section"));
            Add(new MediaQueueView());

            Add(ForgeTheme.Text("AudioLink", "forge-section"));
            Add(_link = ForgeTheme.Text("", "forge-hint"));
            for (var i = 0; i < 4; i++) {
                Add(_bands[i] = new ProgressBar { lowValue = 0f, highValue = 1f });
                _bands[i].tooltip = Tx.T("Lido da textura que os materiais do avatar recebem");
            }
            Add(_gain = Bar("Ganho da análise", 2f, "Aumenta ou reduz o que os materiais recebem. 1 é o normal.", v => MediaQueue.Gain = v));
            Add(_materials = ForgeTheme.Text("", "forge-hint"));
            var check = Wrap(this, null);
            check.Add(ForgeTheme.Button("Conferir materiais de novo", () => CheckMaterials(PlaySession.Current)));

            var map = Wrap(this, "Mapa");
            map.Add(_near = ForgeTheme.Button("", () => PlaySession.Current?.Walk?.BringScreen()));
            map.Add(_lights = ForgeTheme.Button("Luzes da música", () => MediaQueue.MapLights = !MediaQueue.MapLights));
            _lights.tooltip = Tx.T("Só as luzes do mapa. O avatar continua recebendo o AudioLink.");
            Add(_light = new VisualElement());
            _light.Add(_glow = Bar("Intensidade", 2f, null, v => MediaQueue.Glow = v));
            _light.Add(_smooth = Bar("Suavização", 1f, "Mais alto: as luzes mudam mais devagar", v => MediaQueue.Smooth = v));
            _light.Add(_limit = Bar("Brilho máximo", 1f, null, v => MediaQueue.Limit = v));
        }

        private static MediaPlayer Media => PlaySession.Current?.Media;

        private static Button Act(string text, Action<MediaPlayer> act) => ForgeTheme.Button(text, () => { if (Media != null) act(Media); });

        private static Slider Bar(string name, float max, string tip, Action<float> set) {
            var s = new Slider(Tx.T(name), 0f, max) { tooltip = Tx.T(tip) };
            s.AddToClassList("forge-short");
            // Aqui as barras ficam uma embaixo da outra: a largura mínima do estilo viraria altura.
            s.style.flexBasis = StyleKeyword.Auto;
            s.style.flexGrow = 0f;
            s.RegisterValueChangedCallback(e => set(e.newValue));
            return s;
        }

        public override void Bind(PlaySession s) => CheckMaterials(s);

        private void CheckMaterials(PlaySession s) => _materials.text = Tx.T(s == null ? "" : SoundLink.Materials(s.Avatar.gameObject));

        private static void Text(TextElement e, string text) { Tx.Put(e, text); }

        public override void Tick(PlaySession s) {
            var m = s.Media;
            _local.EnableInClassList("forge-on", m.On);
            Text(_name, m.Item != null ? m.Item.Name : "Nenhuma mídia escolhida");
            var failed = m.State == MediaState.Failed;
            Text(_state, m.Problem ?? (m.Note == null ? m.Status : m.Status + ". " + m.Note));
            _state.EnableInClassList("forge-warning", failed || m.Note != null);
            _retry.style.display = failed ? DisplayStyle.Flex : DisplayStyle.None;
            Text(_play, m.State == MediaState.Playing ? "Pausar" : "Tocar");
            Text(_repeat, MediaQueue.Repeat == MediaRepeat.Off ? "Repetir: não" : MediaQueue.Repeat == MediaRepeat.All ? "Repetir: fila" : "Repetir: esta");
            _repeat.EnableInClassList("forge-on", MediaQueue.Repeat != MediaRepeat.Off);
            _at.SetEnabled(m.CanSeek);
            _at.SetValueWithoutNotify(m.Length > 0f ? m.Time / m.Length : 0f);
            Text(_time, m.Length <= 0f ? "" : m.CanSeek ? m.Clock : m.Clock + " · esta fonte não permite mudar o tempo");
            _volume.SetValueWithoutNotify(MediaQueue.Volume);
            _mute.EnableInClassList("forge-on", MediaQueue.Muted);

            Text(_link, m.Link.Describe());
            _link.EnableInClassList("forge-warning", m.Link.State == SoundState.NoPackage || m.Link.State == SoundState.NoAnswer || m.Link.State == SoundState.Weak);
            for (var i = 0; i < 4; i++) {
                _bands[i].style.display = SoundLink.Installed ? DisplayStyle.Flex : DisplayStyle.None;
                _bands[i].value = m.Link.Bands[i];
                _bands[i].title = $"{SoundLink.BandNames[i]} {m.Link.Bands[i] * 100f:0}%";
            }
            _gain.SetValueWithoutNotify(MediaQueue.Gain);
            _gain.SetEnabled(SoundLink.Installed);

            _near.SetEnabled(s.Walk != null);
            Text(_near, s.Walk == null ? "Tela: só no modo Andar" : s.Walk.ScreenNear ? "Devolver a tela" : "Trazer a tela para a frente");
            _lights.EnableInClassList("forge-on", MediaQueue.MapLights);
            _light.SetEnabled(MediaQueue.MapLights && SoundLink.Installed);
            _glow.SetValueWithoutNotify(MediaQueue.Glow);
            _smooth.SetValueWithoutNotify(MediaQueue.Smooth);
            _limit.SetValueWithoutNotify(MediaQueue.Limit);
        }
    }
}
