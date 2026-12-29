using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A barra com as 15 opções e a fileira de submenu debaixo dela.</summary>
    internal sealed partial class PhotoView {
        private const float CardWidth = 131f, CardHeight = 129f, CardStep = 138.5f, StripLong = 823.5f, StripDeep = 137f, Small = 0.845f;
        private const float StripGap = 7f, SubGap = 147f, SubSliver = 20f, TypeWidth = 116f, MiniWidth = 92f, MiniStep = 99f;
        private const int Cards = 15, Visible = 6, SubVisible = 6, SubMost = 8, Leap = 3;
        private const float Slide = 0.19f, SubIn = 0.16f;

        private static readonly string[] ModeStatus = { "FOTO", "MULTICAMADA", "TRANSMISSÃO", "GALERIA", "ÍCONE", "ADESIVO", "IMPRESSÃO", "EMOJI" };
        private static string FilterName(PhotoFilter f) {
            switch (f) {
                case PhotoFilter.Film: return "B&W Film";
                case PhotoFilter.Blueprint: return "Blueprint";
                case PhotoFilter.Glitch: return "Glitch";
                case PhotoFilter.Speed: return "Velocidade";
                case PhotoFilter.Hypno: return "Hipnótico";
                case PhotoFilter.Pixel: return "Pixelizar";
                case PhotoFilter.Sketch: return "Rascunho";
                case PhotoFilter.Sparkle: return "Brilho";
                case PhotoFilter.Trippy: return "Psicodélico";
                case PhotoFilter.Old: return "Antigo";
                default: return "Nenhum";
            }
        }

        /// <summary>Um cartão, da barra ou do submenu.</summary>
        private sealed class Item {
            public string name, big, inside, tip;
            public Glyph art;
            public Action run;
            /// <summary>Liga e desliga, com a chave desenhada.</summary>
            public Func<bool> flag;
            /// <summary>É a escolha em uso.</summary>
            public Func<bool> on;
            /// <summary>Por que não dá para usar agora, ou null.</summary>
            public Func<string> why;
            public Func<string> text;
            public Func<Texture> image;
            public float width = CardWidth, step = CardStep;
            /// <summary>Só um rótulo.</summary>
            public bool still;
            public VisualElement e;
        }

        private readonly List<Spot> _options = new List<Spot>();
        private readonly List<Action> _liveOptions = new List<Action>();
        private readonly List<Item> _items = new List<Item>();
        private readonly VisualElement[] _cards = new VisualElement[Cards];
        private readonly float[] _cardSize = new float[Cards];
        private VisualElement _strip, _sub, _group, _left, _right;
        private MenuGlyph _leftArt, _rightArt;
        private int _first, _openCard = -1, _subFirst;
        private float _from, _slide = 1f, _subFrom, _subSlide = 1f, _subShown;
        private bool _sure, _advanced;

        private void Tray() {
            _strip = Box(_root, 0f, 0f, 0f, 0f);
            _strip.style.overflow = Overflow.Hidden;
            for (var i = 0; i < Cards; i++) {
                _cardSize[i] = 1f;
                _cards[i] = Card(i);
            }
            _left = Arrow(Glyph.Left, -1, out _leftArt);
            _right = Arrow(Glyph.Right, 1, out _rightArt);
            _sub = Box(_root, 0f, 0f, 0f, 0f);
            _sub.style.overflow = Overflow.Hidden;
        }

        private VisualElement Arrow(Glyph g, int way, out MenuGlyph art) {
            var e = Box(_root, 0f, 0f, 84f, 84f);
            art = Art(e, g, 12f, 12f, 60f);
            Click(e, () => Scroll(way * Leap), () => way > 0 ? "Mostra as opções seguintes." : "Mostra as opções anteriores.");
            return e;
        }

        private VisualElement Card(int i) {
            var it = new Item();
            switch (i) {
                case 0: it.art = Glyph.Photo; it.name = "Tirar Foto"; it.tip = "Salva o que está no visor."; it.run = _photo.Shoot; break;
                case 1: it.art = Glyph.Timer; it.name = "Temporizador\n(5s)"; it.run = _photo.ToggleTimer; break;
                case 2: it.art = Glyph.Photo; it.name = "Modo de\nCâmera"; it.tip = "Determina como a câmera se comporta ao tirar fotos ou transmitir."; break;
                case 3: it.art = Glyph.Globe; it.name = "Âncora"; it.tip = "Escolhe o que a câmera acompanha."; break;
                case 4: it.art = Glyph.Behave; it.name = "Comportamento"; it.tip = "Suavização, mira no avatar e nivelamento."; break;
                case 5: it.art = Glyph.Aperture; it.name = "Foco"; it.tip = "Desfoca o que está fora da distância escolhida. Limite: partes transparentes do avatar usam a distância do que está atrás delas."; break;
                case 6: it.art = Glyph.Pin; it.name = "Posições"; it.tip = "Três enquadramentos, cada um com seu zoom, foco, máscara e filtro."; break;
                case 7: it.art = Glyph.Mask; it.name = "Máscara"; it.tip = "Escolhe o que aparece na foto. Sem o mundo, o arquivo sai com fundo transparente."; break;
                case 8: it.art = Glyph.Dolly; it.name = "Dolly"; it.tip = "Cria e reproduz animações da câmera."; break;
                case 9: it.art = Glyph.Lens; it.name = "Visibilidade da\nLente"; it.tip = "Como a câmera aparece para você na cena."; break;
                case 10: it.art = Glyph.Filter; it.name = "Filtros"; it.tip = "Um efeito por vez, igual na prévia e na foto. Não muda o avatar nem a luz."; break;
                case 11: it.art = Glyph.Resize; it.name = "Resolução da\nFoto"; it.tip = "Define a resolução das fotos capturadas."; break;
                case 12: it.art = Glyph.Resize; it.name = "Resolução da\nTransmissão"; it.tip = "Define a resolução da saída de vídeo local."; break;
                case 13: it.name = "Grade"; it.tip = "Mostra linhas de terços no visor. Não saem na foto."; it.run = () => Options.grid = !Options.grid; it.flag = () => Options.grid; break;
                default: it.name = "Salvar\nMetadados"; it.tip = "Escreve avatar, lente, foco e filtro dentro do arquivo. Nada de conta ou pastas."; it.run = () => Options.metadata = !Options.metadata; it.flag = () => Options.metadata; break;
            }
            var e = Box(_strip, 0f, 0f, CardWidth, CardHeight);
            var ready = i < 2;
            Paint(e, ready ? Ready : Dark, ready ? ReadyLine : Line, 14f);
            MenuGlyph art = null, back = null;
            Label label;
            if (it.flag != null) Knob(e, it.flag, CardWidth, _live);
            else art = Art(e, it.art, 36f, i == 1 ? 12f : 14f, i == 1 ? 56f : 54f);
            label = Words(e, it.name, it.name.Length > 12 && !it.name.Contains("\n") ? 15.5f : 17f, 0f, CardHeight - 52f, CardWidth - 4f, 44f);
            if (i == 1) {
                var five = Words(e, "5", 26f, 36f, 12f, 56f, 56f);
                var cancel = Art(e, Glyph.Close, 48f, 22f, 34f);
                _live.Add(() => {
                    var on = _photo.Countdown > 0f;
                    Show(art, !on);
                    Show(five, !on);
                    Show(cancel, on);
                    label.text = Tx.T(on ? "Cancelar" : "Temporizador\n(5s)");
                });
            }
            MenuGlyph reset = null;
            if (i == 3) {
                reset = Art(e, Glyph.Undo, 84f, 8f, 26f);
                _live.Add(() => Show(reset, Shot.anchor != PhotoAnchor.User));
            }
            if (it.run == null) back = Art(e, Glyph.Back, 40f, 8f, 52f);
            var over = false;
            _spots.Add(new Spot {
                e = e, clip = _strip, paint = on => over = on,
                tip = () => i == 1 ? _photo.Countdown > 0f ? "Cancela a contagem." : "Tira uma foto com um atraso de 5 segundos." : it.tip,
                click = it.run ?? (() => { if (_openCard == i) { OpenCard(-1); return; } OpenCard(i); Reveal(i); })
            });
            _live.Add(() => {
                var open = _openCard == i;
                e.style.backgroundColor = open ? Ready : over ? Over : ready ? Ready : Dark;
                var busy = i == 1 && _photo.Countdown > 0f;
                Edge(e, open ? Color.white : busy ? ScreenHud.Active : ready ? ReadyLine : Line, open ? 4f : 2f);
                if (back == null) return;
                // Aberto, o cartão vira o botão de voltar, com o próprio ícone pequeno.
                Show(back, open);
                if (open) Put(art, 47f, 46f, 34f, 34f); else Put(art, 36f, 14f, 54f, 54f);
            });
            return e;
        }

        /// <summary>Chave de liga e desliga: verde à direita, vermelha à esquerda.</summary>
        private static void Knob(VisualElement e, Func<bool> flag, float width, List<Action> live) {
            var well = Box(e, 6f, 6f, width - 16f, 70f);
            well.style.backgroundColor = Well;
            ScreenUi.Round(well, 10f);
            var knob = Box(well, 0f, 0f, 56f, 70f);
            ScreenUi.Round(knob, 10f);
            var cross = Art(knob, Glyph.Close, 18f, 25f, 20f);
            var check = Art(knob, Glyph.Check, 14f, 21f, 28f);
            var at = flag() ? 1f : 0f;
            live.Add(() => {
                var on = flag();
                at = Mathf.MoveTowards(at, on ? 1f : 0f, Time.unscaledDeltaTime * 9f);
                knob.style.left = at * (width - 16f - 56f);
                knob.style.backgroundColor = on ? Yes : No;
                Show(cross, !on);
                Show(check, on);
            });
        }

        // Rolagem ------------------------------------------------------------------------

        private void Scroll(int by) {
            var to = Mathf.Clamp(_first + by, 0, Cards - Visible);
            if (to == _first) return;
            _from = At;
            _first = to;
            _slide = 0f;
        }

        /// <summary>Um cartão aberto na beirada é trazido para dentro.</summary>
        private void Reveal(int i) {
            if (i < _first) Scroll(i - _first);
            else if (i > _first + Visible - 1) Scroll(i - _first - Visible + 1);
        }

        private bool SubScrolls => _items.Count > SubMost && _items[_items.Count - 1].step == CardStep;

        private void ScrollSub(int by) {
            if (!SubScrolls) { Scroll(by); return; }
            var to = Mathf.Clamp(_subFirst + by, 0, _items.Count - SubVisible);
            if (to == _subFirst) return;
            _subFrom = SubAt;
            _subFirst = to;
            _subSlide = 0f;
        }

        // Desacelera até parar, sem passar do ponto.
        private static float Ease(float t) => 1f - (1f - t) * (1f - t) * (1f - t);
        private float At => Mathf.Lerp(_from, _first, Ease(_slide));
        private float SubAt => Mathf.Lerp(_subFrom, _subFirst, Ease(_subSlide));

        private void OpenCard(int i) {
            if (i != _openCard) _subShown = 0f;
            _openCard = i;
            _sure = false;
            _subFirst = 0;
            _subSlide = 1f;
            Refill();
            if (i == 10) {
                // O filtro em uso já aparece.
                var at = Array.IndexOf(PhotoCamera.FilterOrder, Shot.filter);
                if (at >= SubVisible) { _subFrom = _subFirst = Mathf.Min(at, _items.Count - SubVisible); }
            }
        }

        /// <summary>Fecha o submenu aberto. Devolve false se não havia nenhum.</summary>
        public bool ClosePanel() {
            if (_openCard < 0) return false;
            OpenCard(-1);
            return true;
        }

        // Submenus -----------------------------------------------------------------------

        private Item Add(string name, Glyph art, Action run, Func<bool> on = null, string tip = null) {
            var it = new Item { name = name, art = art, run = run, on = on, tip = tip };
            _items.Add(it);
            return it;
        }

        private Item Toggle(string name, Func<bool> flag, Action run, string tip) {
            var it = new Item { name = name, flag = flag, run = run, tip = tip };
            _items.Add(it);
            return it;
        }

        private void Mode(string name, Glyph art, PhotoMode mode, string tip) => Add(name, art, () => {
            Options.mode = mode;
            _files = null;
            Refill();
            if (mode == PhotoMode.Stream) PhotoCamera.StreamWanted?.Invoke();
        }, () => Options.mode == mode, tip);

        private void Refill() {
            _items.Clear();
            _options.Clear();
            _liveOptions.Clear();
            _sub.Clear();
            _group = null;
            _hover = null;
            _photo.WantThumbs = _openCard == 10;
            switch (_openCard) {
                case 2:
                    Mode("Foto Local", Glyph.Folder, PhotoMode.Photo, "Salva a foto em Imagens, GodArtz Forge.");
                    Mode("Multicamada", Glyph.Stack, PhotoMode.Layers, "Salva a foto e também ambiente, avatares, itens e interface em arquivos separados. Ocupa mais espaço.");
                    Mode("Transmissão", Glyph.Video, PhotoMode.Stream, "Abre uma janela com a imagem limpa, para capturar no OBS. A saída direta por Spout precisa do KlakSpout, que não está no projeto.");
                    Mode("Galeria de\nFotos", Glyph.Picture, PhotoMode.Gallery, "Salva na pasta Galeria e mostra o que já foi tirado. Versão local: no VRChat ela envia para a sua conta.");
                    Mode("Ícone de Perfil", Glyph.Profile, PhotoMode.Icon, "Recorte quadrado de 1024 px. Versão local: no VRChat ele vai para a sua conta.");
                    Mode("Adesivo", Glyph.Sticker, PhotoMode.Sticker, "Recorte quadrado de 1024 px, sempre com fundo transparente. Versão local: no VRChat ele vai para o inventário.");
                    Mode("Impressão", Glyph.Print, PhotoMode.Print, "Salva a foto com papel e a solta na sala por 2 minutos. Versão local: no VRChat ela vira um item seu.");
                    if (Options.mode != PhotoMode.Emoji) Mode("Emojis", Glyph.Emoji, PhotoMode.Emoji, "Imagem quadrada ou animação de 4 ou 16 quadros. Versão local: no VRChat ele vai para o inventário.");
                    else {
                        var type = Add("Tipo:", Glyph.Emoji, null);
                        type.still = true;
                        type.width = TypeWidth;
                        type.step = TypeWidth + 7f;
                        foreach (var n in new[] { 1, 4, 16 }) {
                            var frames = n;
                            var it = Add(n == 1 ? "Emoji" : "Animado", Glyph.Corners, () => Options.emojiFrames = frames, () => Options.emojiFrames == frames,
                                n == 1 ? "Uma imagem de 1024 px." : $"{n} quadros em sequência, numa folha de 1024 px e em arquivos separados.");
                            it.inside = n.ToString();
                            it.width = MiniWidth;
                            it.step = MiniStep;
                        }
                    }
                    break;
                case 3:
                    Add("Padrão", Glyph.Photo, () => _photo.SetAnchor(PhotoAnchor.User), () => Shot.anchor == PhotoAnchor.User, "A câmera acompanha você e para onde você olha.");
                    Add("Local", Glyph.Follow, () => _photo.SetAnchor(PhotoAnchor.Local), () => Shot.anchor == PhotoAnchor.Local, "A câmera acompanha seus passos, sem copiar os giros da cabeça.");
                    Add("Mundo", Glyph.Globe, () => _photo.SetAnchor(PhotoAnchor.World), () => Shot.anchor == PhotoAnchor.World, "A lente da câmera está ancorada no mundo.");
                    break;
                case 4:
                    Toggle("Suavizar", () => Shot.smooth, () => Shot.smooth = !Shot.smooth, "Tira os trancos do movimento da câmera.");
                    Toggle("Olhe-Para-\nMim", () => Shot.lookAtMe, () => _photo.SetLookAtMe(!Shot.lookAtMe), "A lente segue o seu rosto. Os deslocamentos levam o rosto para o lado que você quiser.");
                    Toggle("Inclinação de\nNível Automático", () => Shot.level, () => Shot.level = !Shot.level, "Mantém a lente nivelada com o horizonte. Olhe-Para-Mim tem prioridade.");
                    break;
                case 5:
                    var names = new[] { "Inativo", "Automático", "Semiautomático", "Manual" };
                    var tips = new[] { "Sem desfoque.", "Ajusta distância e abertura. Clique na imagem para escolher o ponto; clique aqui para voltar ao rosto.",
                        "Distância automática, abertura sua. Clique na imagem para escolher o ponto; clique aqui para voltar ao rosto.", "Distância e abertura suas. Clicar na imagem mede a distância daquele ponto." };
                    for (var i = 0; i < 4; i++) {
                        var f = (PhotoFocus)i;
                        Add(names[i], Glyph.Corners, () => {
                            if (f == PhotoFocus.Manual) Shot.distance = Mathf.Clamp(_photo.FocusAt, PhotoShot.MinFocus, PhotoShot.MaxFocus);
                            Shot.focus = f;
                            Shot.pointed = false;
                        }, () => Shot.focus == f, tips[i]).inside = new[] { "X", "A", "SA", "M" }[i];
                    }
                    Toggle("Mostrar", () => _photo.ShowFocus, () => _photo.ShowFocus = !_photo.ShowFocus, "Listras sobre o que está nítido. Só na prévia.");
                    break;
                case 6:
                    for (var i = 0; i < 3; i++) {
                        var n = i;
                        Add($"Posição {n + 1}", Glyph.Pin, () => _photo.UseSlot(n), () => Options.slot == n,
                            Options.slots[n].saved || Options.slot == n ? "Vai para esta posição. A atual fica guardada como está, nada se perde." : "Vazia. Começa do enquadramento de agora.");
                    }
                    var clear = Add("Redefinir", Glyph.Undo, null, null, "Volta a posição ativa ao começo. Pede confirmação.");
                    clear.text = () => _sure ? "Confirmar?" : "Redefinir";
                    clear.run = () => { if (_sure) _photo.ResetSlot(); _sure = !_sure; };
                    break;
                case 7:
                    Toggle("Usuário Local", () => Shot.avatar, () => Shot.avatar = !Shot.avatar, "Quando ativado, você fica visível para a câmera.");
                    Toggle("Usuário\nRemoto", () => Shot.copy, () => Shot.copy = !Shot.copy, "Quando ativado, as cópias ficam visíveis para a câmera.").why =
                        () => _photo.HasRemote ? null : "Não há cópias. Crie com a tecla O.";
                    Toggle("Mundo", () => _photo.ShowsWorld, () => Shot.world = !Shot.world, "Quando ativado, o mundo fica visível para a câmera. Sem ele, o fundo do arquivo é transparente.").why =
                        () => Options.mode == PhotoMode.Sticker ? "O adesivo sai sempre com fundo transparente." : null;
                    Toggle("Tela Verde", () => Shot.green, () => { Shot.green = !Shot.green; }, "Troca o mundo por uma cor lisa.").why =
                        () => Options.mode == PhotoMode.Sticker ? "O adesivo sai sempre com fundo transparente." : null;
                    Toggle("IU", () => Shot.ui, () => Shot.ui = !Shot.ui, "Painéis e menu radial da tela. O visor nunca aparece.");
                    Toggle("Itens", () => Shot.items, () => Shot.items = !Shot.items, "A cadeira da sala e as fotos impressas.").why =
                        () => _photo.HasItems ? null : "Não há itens de teste nesta cena. Uma impressão conta como item.";
                    break;
                case 8:
                    Func<string> few = () => _photo.Dolly.Points.Count < 2 ? "O trajeto precisa de pelo menos dois pontos." : null, none = () => _photo.Dolly.Points.Count == 0 ? "O trajeto está vazio." : null;
                    Add("Adicionar", Glyph.Plus, _photo.AddPoint, null, "Marca o lugar, o zoom e o foco de agora.");
                    var play = Add("", Glyph.Play, _photo.PlayDolly, () => _photo.Dolly.Playing, "Percorre os pontos. Clicar de novo para.");
                    play.why = few;
                    play.text = () => _photo.Dolly.Playing ? "Parar" : $"Reproduzir ({(_photo.Dolly.Points.Count < 2 ? _photo.Dolly.Duration : _photo.Dolly.Total):0.#}s)";
                    Add("Limpar Última", Glyph.Trash, () => _photo.Dolly.RemoveLast(), null, "Tira o último ponto.").why = none;
                    var all = Add("", Glyph.Trash, () => { if (_sure) _photo.Dolly.Clear(); _sure = !_sure; }, null, "Apaga o trajeto inteiro. Pede confirmação.");
                    all.why = none;
                    all.text = () => _sure ? "Confirmar?" : "Deletar Tudo";
                    Add("Avançado", Glyph.Gear, () => _advanced = !_advanced, () => _advanced, "Trajetos, movimento, ciclo, captura, importar e exportar.");
                    break;
                case 9:
                    Add("Inativo", Glyph.Close, () => Options.lens = PhotoLens.Off, () => Options.lens == PhotoLens.Off, "A câmera não aparece na cena.");
                    Add("Fantasma", Glyph.Ghost, () => Options.lens = PhotoLens.Ghost, () => Options.lens == PhotoLens.Ghost, "A câmera aparece azul e transparente.");
                    Add("Sólido", Glyph.Lens, () => Options.lens = PhotoLens.Solid, () => Options.lens == PhotoLens.Solid, "A câmera aparece como um objeto. Nunca sai na foto nem nos espelhos dela.");
                    break;
                case 10:
                    for (var i = 0; i < PhotoCamera.FilterOrder.Length; i++) {
                        int n = i;
                        var f = PhotoCamera.FilterOrder[i];
                        Add(FilterName(f), Glyph.None, () => Shot.filter = f, () => Shot.filter == f, f == PhotoFilter.None ? "Sem efeito e sem processamento." : "Aplica este filtro à imagem da câmera. Role para ver mais.").image = () => _photo.Thumb(n);
                    }
                    break;
                case 11: Sizes(PhotoOptions.PhotoHeights, () => Options.photoHeight, v => Options.photoHeight = v); break;
                case 12: Sizes(PhotoOptions.StreamHeights, () => Options.streamHeight, v => Options.streamHeight = v); break;
            }
            // A moldura dos tipos de emoji vem antes, para ficar por baixo deles.
            if (_openCard == 2 && Options.mode == PhotoMode.Emoji) {
                _group = Box(_sub, 0f, 0f, 0f, 0f);
                Paint(_group, Well, Color.white, 14f);
                Edge(_group, Color.white, 4f);
            }
            foreach (var it in _items) it.e = Face(it);
        }

        private void Sizes(int[] heights, Func<int> get, Action<int> set) {
            foreach (var n in heights) {
                var h = n;
                var it = Add(n == 0 ? "Configurado" : n + "p", n == 0 ? Glyph.Resize : Glyph.None, () => set(h), () => get() == h,
                    n == 0 ? "Largura e altura à sua escolha, nas barras da direita." : $"{n * 16 / 9} × {n}, ou o contrário em pé.");
                if (n == 0) continue;
                it.big = n == 720 ? "HD" : n == 1080 ? "FHD" : n == 1440 ? "QHD" : n == 2160 ? "4K" : "8K";
                it.why = () => h * 16 / 9 > SystemInfo.maxTextureSize ? $"A placa de vídeo só aceita até {SystemInfo.maxTextureSize} px." : null;
            }
        }

        private VisualElement Face(Item it) {
            var mini = it.width < CardWidth && !it.still;
            float w = it.width, h = mini ? 105f : CardHeight;
            var e = Box(_sub, 0f, 0f, w, h);
            if (!it.still) Paint(e, Dark, Line, 14f);
            MenuGlyph art = null;
            Image image = null;
            if (it.flag != null) Knob(e, it.flag, w, _liveOptions);
            else if (it.image != null) {
                image = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleAndCrop };
                image.style.position = Position.Absolute;
                Put(image, 0f, 0f, w - 4f, 86f);
                ScreenUi.Round(image, 11f, 11f, 0f, 0f);
                image.style.overflow = Overflow.Hidden;
                e.Add(image);
            } else if (it.big != null) Words(e, it.big, 42f, 0f, 14f, w - 4f, 60f).style.unityFontStyleAndWeight = FontStyle.Bold;
            else {
                var size = mini ? 50f : 60f;
                var x = (w - size) * 0.5f - (it.still ? 0f : 2f);
                art = Art(e, it.art, x, mini ? 10f : 14f, size);
                if (it.inside != null) Words(e, it.inside, mini ? 21f : it.inside.Length > 1 ? 25f : 29f, x, mini ? 10f : 14f, size, size).style.unityFontStyleAndWeight = FontStyle.Bold;
            }
            var longest = 0;
            foreach (var part in it.name.Split('\n')) longest = Mathf.Max(longest, part.Length);
            var label = Words(e, it.name, longest > 15 ? 14f : longest > 11 ? 16f : 19f, 0f, it.image != null ? 84f : mini ? 62f : 76f, w - 4f, it.image != null ? 40f : mini ? 36f : 46f);
            var over = false;
            if (!it.still) _options.Add(new Spot {
                e = e, clip = _sub, paint = on => over = on,
                tip = () => it.why?.Invoke() ?? it.tip,
                click = () => {
                    var why = it.why?.Invoke();
                    if (why != null) { _photo.Say(why); return; }
                    // Uma confirmação pendente vale só para o clique seguinte no mesmo cartão.
                    if (it.text == null) _sure = false;
                    it.run();
                    if (SubScrolls) {
                        var at = _items.IndexOf(it);
                        if (at >= 0 && at >= _subFirst + SubVisible) ScrollSub(at - _subFirst - SubVisible + 1);
                    }
                }
            });
            _liveOptions.Add(() => {
                if (it.text != null) label.text = Tx.T(it.text());
                if (image != null) {
                    image.image = it.image();
                    image.MarkDirtyRepaint();
                }
                var off = it.still || it.why?.Invoke() != null;
                foreach (var c in e.Children()) c.style.opacity = off ? 0.45f : 1f;
                if (it.still) return;
                var on = it.on != null && it.on();
                e.style.backgroundColor = over && !off ? Over : Dark;
                Edge(e, on ? Color.white : Line, on ? 4f : 2f);
            });
            return e;
        }

        // A cada quadro ------------------------------------------------------------------

        private void TickTray(float dt) {
            if (_slide < 1f) _slide = Mathf.Min(1f, _slide + dt / Slide);
            if (_subSlide < 1f) _subSlide = Mathf.Min(1f, _subSlide + dt / Slide);
            _subShown = Mathf.Min(1f, _subShown + dt / SubIn);
            var k = 1f - Mathf.Exp(-dt * 20f);
            for (var i = 0; i < Cards; i++) _cardSize[i] = Mathf.Lerp(_cardSize[i], _openCard < 0 || _openCard == i ? 1f : Small, k);
            foreach (var a in _liveOptions) a();
        }

        private void PlaceTray(ref float left, ref float right) {
            Show(_strip, !_folded);
            Show(_left, !_folded && _first > 0);
            Show(_right, !_folded && _first < Cards - Visible);
            Show(_sub, !_folded && _openCard >= 0);
            var deep = FrameShort * 0.5f + StripGap;
            if (_portrait) {
                Put(_strip, MidX + deep, MidY - StripLong * 0.5f, StripDeep, StripLong);
                Put(_right, MidX + deep + 26f, MidY - StripLong * 0.5f - 88f, 84f, 84f);
                Put(_left, MidX + deep + 26f, MidY + StripLong * 0.5f + 4f, 84f, 84f);
                right = Mathf.Max(right, _folded ? 0f : deep + StripDeep + (_openCard >= 0 ? SubGap : 0f));
            } else {
                Put(_strip, MidX - StripLong * 0.5f, MidY + deep, StripLong, StripDeep);
                Put(_left, MidX - StripLong * 0.5f - 127f, MidY + deep + 22f, 84f, 84f);
                Put(_right, MidX + StripLong * 0.5f + 43f, MidY + deep + 22f, 84f, 84f);
            }
            // Em pé as setas apontam para cima e para baixo.
            _leftArt.style.rotate = _rightArt.style.rotate = new Rotate(_portrait ? -90f : 0f);
            var at = At;
            for (var i = 0; i < Cards; i++) {
                var along = CardWidth * 0.5f + (i - at) * CardStep;
                _cards[i].style.left = (_portrait ? StripDeep * 0.5f : along) - CardWidth * 0.5f;
                _cards[i].style.top = (_portrait ? StripLong - along : StripDeep * 0.5f) - CardHeight * 0.5f;
                _cards[i].style.scale = new Scale(Vector2.one * _cardSize[i]);
            }
            if (_openCard < 0 || _items.Count == 0) return;

            var scroll = SubScrolls;
            var total = 0f;
            foreach (var it in _items) total += it.step;
            total += 10f;
            var view = scroll ? StripLong + SubSliver : total;
            if (_portrait) Put(_sub, MidX + deep + SubGap - 4f, MidY - view * 0.5f, CardWidth + 8f, view);
            else {
                Put(_sub, MidX - view * 0.5f, MidY + deep + SubGap - 4f, view, CardHeight + 8f);
                if (!_folded) { left = Mathf.Max(left, view * 0.5f); right = Mathf.Max(right, view * 0.5f); }
            }
            // Em pé, a coluna com os tipos de emoji é mais alta que a tela: encolhe para caber.
            _sub.style.scale = new Scale(Vector2.one * (_portrait ? Mathf.Min(1f, (Tall - 16f) / view) : 1f));
            var s = Mathf.Lerp(0.75f, 1f, Ease(_subShown));
            var x = 8f - (scroll ? SubAt * CardStep : 0f);
            var start = -1f;
            foreach (var it in _items) {
                float w = it.e.style.width.value.value, h = it.e.style.height.value.value, mid = x + it.width * 0.5f;
                if (it.still) start = x;
                it.e.style.left = (_portrait ? (CardWidth + 8f) * 0.5f : mid) - w * 0.5f;
                it.e.style.top = (_portrait ? view - mid : (CardHeight + 8f) * 0.5f) - h * 0.5f;
                it.e.style.scale = new Scale(Vector2.one * s);
                x += it.step;
            }
            if (_group == null || start < 0f) return;
            var size = x - start;
            if (_portrait) Put(_group, 4f, view - start - size + 2f, CardWidth, size);
            else Put(_group, start - 2f, 4f, size, CardHeight);
        }
    }
}
