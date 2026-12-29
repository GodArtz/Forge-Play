using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>O que fica dos lados do visor: barras verdes de ajuste, opções avançadas do Dolly e a galeria em disco.</summary>
    internal sealed partial class PhotoView {
        private const float ColumnWidth = 73f, ColumnStep = 82f, ColumnTall = 485f, ColumnGap = 26f, ResetDeep = 47f;
        // Em pé, começa abaixo dos atalhos do canto esquerdo.
        private const float ColumnDrop = 66f;
        private const float PanelWidth = 504f, RowStep = 68.5f;
        private const int PerPage = 6;

        /// <summary>Barra verde com o nome por cima, o valor e o próprio botão de redefinir.</summary>
        private sealed class Column {
            public VisualElement e, track, fill, reset;
            public Label name, value;
            public Func<bool> on;
            public Func<float> get;
            public Func<string> show;
        }

        private readonly List<Column> _columns = new List<Column>();
        private VisualElement _side, _dolly, _gallery;
        private List<string> _files;
        private int _page;
        private readonly Image[] _shots = new Image[PerPage];
        private readonly Label[] _shotNames = new Label[PerPage];
        private readonly Texture2D[] _loaded = new Texture2D[PerPage];
        private readonly string[] _loadedPath = new string[PerPage];
        private Label _pageText;

        // Barras --------------------------------------------------------------------------

        private void Bar(string name, string tip, Func<bool> on, Func<float> get, Action<float> set, Func<string> show, Action reset) {
            var c = new Column { on = on, get = get, show = show, e = Box(_side, 0f, 0f, 0f, 0f), reset = Box(_side, 0f, 0f, 0f, 0f) };
            Paint(c.e, new Color(0.11f, 0.13f, 0.12f, 0.95f), Line, 12f);
            c.track = Box(c.e, 0f, 0f, 0f, 0f);
            c.track.style.backgroundColor = Well;
            c.track.style.overflow = Overflow.Hidden;
            ScreenUi.Round(c.track, 8f);
            c.fill = Box(c.track, 0f, 0f, 0f, 0f);
            c.fill.style.backgroundColor = Fill;
            c.name = Words(c.track, name, name.Length > 22 ? 25f : 28f, 0f, 0f, 0f, 0f);
            c.name.style.whiteSpace = WhiteSpace.NoWrap;
            c.value = Words(c.e, "", 24f, 0f, 0f, 0f, 0f);
            Paint(c.reset, new Color(0.11f, 0.13f, 0.12f, 0.95f), Line, 10f);
            Art(c.reset, Glyph.Undo, 0f, 0f, 24f);
            _columns.Add(c);
            _spots.Add(new Spot { e = c.track, drag = set, vertical = () => !_portrait, tip = () => tip });
            Click(c.reset, reset, () => "Redefine: " + name.ToLowerInvariant() + ".");
        }

        /// <summary>Barra de um intervalo comum.</summary>
        private void Bar(string name, string tip, Func<bool> on, float min, float max, float normal, Func<float> get, Action<float> set, Func<float, string> show, float snap = 0f, float curve = 1f) =>
            Bar(name, tip, on, () => Mathf.Pow(Mathf.InverseLerp(min, max, get()), 1f / curve), v => set(Snap(Mathf.Lerp(min, max, Mathf.Pow(v, curve)), normal, snap)), () => show(get()), () => set(normal));

        private void Columns() {
            _side = Box(_root, 0f, 0f, 0f, 0f);
            Bar("Força de Suavização", "Determina o grau de suavização aplicado ao movimento da câmera.", () => Shot.smooth, 0.1f, 10f, 5f, () => Shot.smoothing, v => Shot.smoothing = v, v => v.ToString("0.0"), 0.15f);
            Func<bool> flies = () => Shot.anchor != PhotoAnchor.User;
            Bar("Velocidade de Voo", "Determina a velocidade da câmera no modo de voo, em metros por segundo. Shift dobra.", flies, 0.1f, 15f, 3f, () => Options.fly, v => Options.fly = v, v => v.ToString("0.0"), 0.1f, 2f);
            Bar("Velocidade de Rotação", "Determina o quão rápido a câmera rotaciona no modo de voo.", flies, 0.1f, 5f, 1f, () => Options.turn, v => Options.turn = v, v => v.ToString("0.0"), 0.05f, 1.4f);
            Func<bool> aims = () => Shot.lookAtMe && _openCard == 4;
            Bar("Deslocamento Horizontal", "Leva o rosto para os lados da imagem, em graus.", aims, -25f, 25f, 0f, () => Shot.offset.x, v => Shot.offset.x = v, v => v.ToString("0"), 1f);
            Bar("Deslocamento Vertical", "Leva o rosto para cima ou para baixo da imagem, em graus.", aims, -25f, 25f, 0f, () => Shot.offset.y, v => Shot.offset.y = v, v => v.ToString("0"), 1f);
            Bar("Distância Focal", "A que distância a imagem fica nítida, em metros.", () => Shot.focus == PhotoFocus.Manual, PhotoShot.MinFocus, PhotoShot.MaxFocus, 1.5f,
                () => Shot.distance, v => Shot.distance = v, v => v.ToString(v < 1f ? "0.00" : "0.0"), 0f, 2f);
            // Número menor desfoca mais, como numa lente de verdade.
            float low = Mathf.Log(PhotoShot.MinAperture), high = Mathf.Log(PhotoShot.MaxAperture);
            Bar("Abertura", "Número menor separa mais o avatar do fundo. Número maior deixa tudo nítido.", () => Shot.focus == PhotoFocus.Semi || Shot.focus == PhotoFocus.Manual,
                () => Mathf.InverseLerp(low, high, Mathf.Log(Shot.aperture)), v => Shot.aperture = Mathf.Exp(Mathf.Lerp(low, high, v)), () => Shot.aperture.ToString("0.0"), () => Shot.aperture = 4f);
            Bar("Duração", "Segundos para percorrer o trajeto inteiro.", () => _openCard == 8 && _photo.Dolly.Control == DollyControl.Time, PhotoDolly.MinDuration, PhotoDolly.MaxDuration, PhotoDolly.NormalDuration,
                () => _photo.Dolly.Duration, v => _photo.Dolly.Duration = Mathf.Round(v * 2f) * 0.5f, v => v.ToString("0.0"), 0f, 2f);
            Bar("Velocidade do Trajeto", "Metros por segundo ao longo do trajeto.", () => _openCard == 8 && _photo.Dolly.Control == DollyControl.Speed, PhotoDolly.MinSpeed, PhotoDolly.MaxSpeed, PhotoDolly.NormalSpeed,
                () => _photo.Dolly.Speed, v => _photo.Dolly.Speed = v, v => v.ToString("0.0"), 0f, 2f);
            Func<bool> green = () => _openCard == 7 && Shot.green;
            Bar("Matiz", "A cor da tela verde.", green, 0f, 360f, 120f, () => Shot.hue * 360f, v => Shot.hue = v / 360f, v => v.ToString("0") + "°", 2f);
            Bar("Saturação", "O quanto a cor da tela verde é viva.", green, 0f, 1f, 1f, () => Shot.saturation, v => Shot.saturation = v, v => v.ToString("0%"));
            Bar("Luminosidade", "O quanto a cor da tela verde é clara.", green, 0f, 1f, 0.5f, () => Shot.lightness, v => Shot.lightness = v, v => v.ToString("0%"), 0.02f);
            void Side(string name, int card, Func<bool> custom, float normal, Func<int> get, Action<int> set) =>
                Bar(name, "Pixels, de 8 em 8.", () => _openCard == card && custom(), PhotoOptions.MinSide, PhotoOptions.MaxSide, normal, () => get(), v => set(Mathf.RoundToInt(v / 8f) * 8), v => v.ToString("0"), 0f, 1.5f);
            Side("Largura", 11, () => Options.photoHeight == 0, 1920f, () => Options.photoWidth, v => Options.photoWidth = v);
            Side("Altura", 11, () => Options.photoHeight == 0, 1080f, () => Options.photoCustom, v => Options.photoCustom = v);
            Side("Largura", 12, () => Options.streamHeight == 0, 1920f, () => Options.streamWidth, v => Options.streamWidth = Mathf.Min(v, 3840));
            Side("Altura", 12, () => Options.streamHeight == 0, 1080f, () => Options.streamCustom, v => Options.streamCustom = Mathf.Min(v, 3840));
        }

        private void PlaceColumns(ref float left, ref float right) {
            var n = 0;
            foreach (var c in _columns) {
                var on = c.on();
                Show(c.e, on);
                Show(c.reset, on);
                if (!on) continue;
                var full = Mathf.Clamp01(c.get()) * 100f;
                c.value.text = Tx.T(c.show());
                if (_portrait) {
                    // Em pé, deitadas à esquerda do visor, com o valor na ponta.
                    float x = MidX - FrameShort * 0.5f - ColumnGap - ColumnTall, y = MidY - FrameLong * 0.5f + ColumnDrop + n * ColumnStep;
                    Put(c.e, x, y, ColumnTall, ColumnWidth);
                    Put(c.value, 4f, 0f, 78f, ColumnWidth - 4f);
                    Put(c.track, 86f, 11f, ColumnTall - 102f, ColumnWidth - 26f);
                    Put(c.fill, 0f, 0f, 0f, ColumnWidth - 26f);
                    c.fill.style.width = new Length(full, LengthUnit.Percent);
                    Put(c.name, 0f, 0f, ColumnTall - 102f, ColumnWidth - 26f);
                    c.name.style.rotate = new Rotate(0f);
                    Put(c.reset, x - ResetDeep - 11f, y, ResetDeep, ColumnWidth);
                    Put(c.reset[0], 9f, 22f, 24f, 24f);
                } else {
                    float x = MidX + FrameLong * 0.5f + ColumnGap + n * ColumnStep, y = MidY - FrameShort * 0.5f + 5f;
                    Put(c.e, x, y, ColumnWidth, ColumnTall);
                    Put(c.value, 0f, ColumnTall - 50f, ColumnWidth - 4f, 44f);
                    Put(c.track, 11f, 12f, ColumnWidth - 26f, ColumnTall - 66f);
                    c.fill.style.left = 0f;
                    c.fill.style.width = ColumnWidth - 26f;
                    c.fill.style.top = StyleKeyword.Auto;
                    c.fill.style.bottom = 0f;
                    c.fill.style.height = new Length(full, LengthUnit.Percent);
                    // O nome é escrito deitado e girado em volta do próprio meio.
                    float w = ColumnTall - 66f, h = ColumnWidth - 26f;
                    Put(c.name, (h - w) * 0.5f, (w - h) * 0.5f, w, h);
                    c.name.style.rotate = new Rotate(-90f);
                    Put(c.reset, x, y + ColumnTall + 11f, ColumnWidth, ResetDeep);
                    Put(c.reset[0], 22f, 9f, 24f, 24f);
                }
                n++;
            }
            if (n == 0) return;
            if (_portrait) left = Mathf.Max(left, FrameShort * 0.5f + ColumnGap + ColumnTall + 11f + ResetDeep);
            else right = Mathf.Max(right, FrameLong * 0.5f + ColumnGap + n * ColumnStep);
        }

        // Painéis da esquerda ----------------------------------------------------------------

        private VisualElement Panel() {
            var e = Box(_root, 0f, 0f, PanelWidth, 0f);
            e.style.backgroundColor = new Color(0.05f, 0.06f, 0.07f, 0.94f);
            ScreenUi.Round(e, 14f);
            return e;
        }

        private VisualElement Key(VisualElement parent, float x, float y, float w, Glyph g, string text, Action run, string tip) {
            var e = Box(parent, x, y, w, 56f);
            Paint(e, Ready, ReadyLine, 9f);
            if (g != Glyph.None) Art(e, g, 14f, 12f, 28f).Tint = ScreenHud.Active;
            if (text != null) Words(e, text, 20f, 0f, 0f, w - 4f, 52f);
            Click(e, run, () => tip);
            return e;
        }

        private void Row(int i, string name, Func<string> value, Action<int> move, string tip) {
            var y = 14f + i * RowStep;
            Words(_dolly, name, 22f, 28f, y, 190f, 56f, TextAnchor.MiddleLeft);
            Key(_dolly, 222f, y, 56f, Glyph.Left, null, () => move(-1), tip);
            var well = Box(_dolly, 283f, y, 152f, 56f);
            well.style.backgroundColor = Color.black;
            ScreenUi.Round(well, 9f);
            var l = Words(well, "", 20f, 0f, 0f, 152f, 56f);
            Key(_dolly, 440f, y, 56f, Glyph.Right, null, () => move(1), tip);
            _live.Add(() => l.text = Tx.T(value()));
        }

        private static int Turn(int v, int by, int count) => (v + by + count) % count;

        private void DollyPanel() {
            _dolly = Panel();
            PhotoDolly D() => _photo.Dolly;
            Row(0, "Trajeto", () => (_photo.DollyIndex + 1).ToString(), by => _photo.DollyIndex += by, "Três trajetos, cada um com seus pontos e ajustes.");
            Row(1, "Controle de\nMovimento", () => D().Control == DollyControl.Time ? "Tempo" : "Velocidade", by => D().Control = (DollyControl)Turn((int)D().Control, by, 2), "Escolhe entre duração fixa e metros por segundo.");
            Row(2, "Suavização", () => D().Ease == DollyEase.Ends ? "Nas pontas" : "Nenhum", by => D().Ease = (DollyEase)Turn((int)D().Ease, by, 2), "Sai e chega devagar.");
            Row(3, "Tipo de Caminho", () => D().Shape == DollyShape.Smooth ? "Ajustado" : "Reto", by => D().Shape = (DollyShape)Turn((int)D().Shape, by, 2), "Ajustado faz uma curva que passa por todos os pontos.");
            Row(4, "Ciclo", () => new[] { "Nenhum", "Repetir", "Ida e volta" }[(int)D().Cycle], by => D().Cycle = (DollyCycle)Turn((int)D().Cycle, by, 3), "Repetir fecha o caminho do último ponto ao primeiro.");
            Row(5, "Capturar", () => _photo.DollyShoots ? "Em cada ponto" : "Nenhum", _ => _photo.DollyShoots = !_photo.DollyShoots, "Tira uma foto ao passar por cada ponto.");
            Row(6, "Transmissão", () => _photo.DollyStreams ? "Ao tocar" : "Nenhum", _ => _photo.DollyStreams = !_photo.DollyStreams, "Liga a transmissão local enquanto o trajeto toca.");
            Row(7, "Ver Caminho", () => _photo.ShowPath ? "Sim" : "Não", _ => _photo.ShowPath = !_photo.ShowPath, "A linha aparece só para você, nunca na foto.");
            var y = 14f + 8 * RowStep;
            Key(_dolly, 28f, y, 228f, Glyph.None, "Importar", () => _photo.ImportDolly(PhotoFiles.Ask?.Invoke(PhotoFiles.Paths)), "Abre um trajeto salvo neste computador.");
            Key(_dolly, 268f, y, 228f, Glyph.None, "Exportar", () => _photo.ExportDolly(), "Salva o trajeto em Imagens, GodArtz Forge, Percursos.");
            _dolly.style.height = y + 70f;
        }

        private void GalleryPanel() {
            _gallery = Panel();
            Words(_gallery, "Galeria em disco", 22f, 20f, 10f, 300f, 40f, TextAnchor.MiddleLeft);
            for (var i = 0; i < PerPage; i++) {
                var n = i;
                var e = Box(_gallery, 18f + i % 2 * 238f, 56f + i / 2 * 166f, 230f, 158f);
                Paint(e, Dark, Line, 10f);
                _shots[i] = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
                _shots[i].style.position = Position.Absolute;
                Put(_shots[i], 4f, 4f, 218f, 120f);
                e.Add(_shots[i]);
                _shotNames[i] = Words(e, "", 14f, 2f, 126f, 222f, 26f);
                Click(e, () => { if (FileAt(n) is string f) Application.OpenURL(new Uri(f).AbsoluteUri); }, () => FileAt(n) is string f ? "Abre no Windows: " + Path.GetFileName(f) : null);
            }
            const float y = 56f + 3 * 166f;
            Key(_gallery, 18f, y, 56f, Glyph.Left, null, () => Page(-1), "Fotos mais novas.");
            _pageText = Words(_gallery, "", 18f, 78f, y, 120f, 56f);
            Key(_gallery, 202f, y, 56f, Glyph.Right, null, () => Page(1), "Fotos mais antigas.");
            Key(_gallery, 272f, y, 214f, Glyph.None, "Abrir pasta", () => {
                Directory.CreateDirectory(PhotoFiles.Folder);
                Application.OpenURL(new Uri(PhotoFiles.Folder).AbsoluteUri);
            }, "Abre a pasta das fotos no Windows.");
            _gallery.style.height = y + 70f;
            _live.Add(TickGallery);
        }

        private bool GalleryOpen => !_folded && _openCard == 2 && Options.mode == PhotoMode.Gallery;
        private string FileAt(int i) => _files != null && _page * PerPage + i < _files.Count ? _files[_page * PerPage + i] : null;
        private int Pages => Mathf.Max(1, ((_files?.Count ?? 0) + PerPage - 1) / PerPage);
        private void Page(int by) => _page = Mathf.Clamp(_page + by, 0, Pages - 1);

        private void TickGallery() {
            if (!GalleryOpen) {
                for (var i = 0; i < PerPage; i++) Unload(i);
                return;
            }
            if (_files == null && _photo.Saving == 0) {
                try { _files = PhotoFiles.Saved(); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _files = new List<string>(); }
                _page = Mathf.Min(_page, Pages - 1);
            }
            _pageText.text = Tx.T(_files == null ? "Salvando" : _files.Count == 0 ? "Vazia" : $"{_page + 1} de {Pages}");
            var busy = false;
            for (var i = 0; i < PerPage; i++) {
                var f = FileAt(i);
                if (f != _loadedPath[i]) {
                    Unload(i);
                    // Uma por quadro: abrir a página inteira de uma vez travaria o jogo.
                    if (f == null || busy) continue;
                    busy = true;
                    _loadedPath[i] = f;
                    _loaded[i] = Thumbnail(f);
                    _shotNames[i].text = Tx.T(_loaded[i] == null ? "Grande demais para a miniatura" : Path.GetFileName(f));
                }
                _shots[i].image = _loaded[i];
            }
        }

        private static Texture2D Thumbnail(string file) {
            try {
                if (new FileInfo(file).Length > 24L << 20) return null;
                var full = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!full.LoadImage(File.ReadAllBytes(file))) { UnityEngine.Object.Destroy(full); return null; }
                var k = Mathf.Min(1f, 360f / Mathf.Max(full.width, full.height));
                int w = Mathf.Max(1, Mathf.RoundToInt(full.width * k)), h = Mathf.Max(1, Mathf.RoundToInt(full.height * k));
                var small = RenderTexture.GetTemporary(w, h, 0);
                var active = RenderTexture.active;
                Graphics.Blit(full, small);
                RenderTexture.active = small;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                t.Apply();
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(small);
                UnityEngine.Object.Destroy(full);
                return t;
            } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
        }

        private void Unload(int i) {
            if (_loaded[i] != null) UnityEngine.Object.Destroy(_loaded[i]);
            _loaded[i] = null;
            _loadedPath[i] = null;
            _shots[i].image = null;
            _shotNames[i].text = "";
        }

        private void PlacePanels(ref float left, ref float right) {
            var dolly = !_folded && _openCard == 8 && _advanced;
            Show(_dolly, dolly);
            Show(_gallery, GalleryOpen);
            if (!dolly && !GalleryOpen) return;
            var half = _portrait ? FrameShort * 0.5f : FrameLong * 0.5f;
            var rows = 0;
            if (_portrait) foreach (var c in _columns) if (c.on()) rows++;
            var y = _portrait ? MidY - FrameLong * 0.5f + ColumnDrop + 10f + rows * ColumnStep : MidY - FrameShort * 0.5f + 5f;
            // Com muitas barras não sobra altura embaixo delas: o painel vai para o lado.
            if (_portrait && y + (dolly ? _dolly : _gallery).style.height.value.value > Tall - 10f) {
                half += ColumnGap + ColumnTall + 11f + ResetDeep;
                y = MidY - FrameLong * 0.5f + ColumnDrop;
            }
            foreach (var p in new[] { _dolly, _gallery }) {
                p.style.left = MidX - half - 15f - PanelWidth;
                p.style.top = Mathf.Min(y, Tall - p.style.height.value.value - 10f);
            }
            left = Mathf.Max(left, half + 15f + PanelWidth);
        }

        /// <summary>Devolve a memória das miniaturas.</summary>
        public void Dispose() {
            for (var i = 0; i < PerPage; i++) Unload(i);
        }
    }
}
