using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Visor da câmera de fotos: moldura com a imagem ao vivo, exposição e zoom, barra de opções e submenus.
    /// Medidas de uma gravação do VRChat, na página de 2048 × 1152. Nada daqui vai para a foto.
    /// </summary>
    internal sealed partial class PhotoView {
        // Tudo gira em torno do meio da tela: em pé, a barra de baixo vai para a direita.
        private const float Wide = 2048f, Tall = 1152f, MidX = 1024f, MidY = 576f, Border = 14f, FrameLong = 986f, FrameShort = 558f;
        private const float SayFor = 3.5f, Turning = 0.28f, MarkFor = 1.6f, Busy = 0.5f, OpenGuard = 0.2f, HudWidth = 140f, HudTall = 350f;

        private static readonly Color Dark = new Color(0.09f, 0.1f, 0.1f, 0.94f), Line = new Color(0.27f, 0.28f, 0.27f), Round = new Color(0.1f, 0.1f, 0.14f, 0.9f);
        private static readonly Color Ready = new Color(0.07f, 0.18f, 0.17f, 0.96f), ReadyLine = new Color(0.16f, 0.38f, 0.33f), Over = new Color(0.2f, 0.23f, 0.22f, 0.98f);
        private static readonly Color Yes = new Color32(0x1A, 0xB7, 0x92, 0xFF), No = new Color32(0xBE, 0x58, 0x5C, 0xFF), Fill = new Color32(0x05, 0x8A, 0x7C, 0xFF), Well = new Color(0.04f, 0.05f, 0.05f);

        /// <summary>Tudo o que responde ao cursor.</summary>
        private sealed class Spot {
            public VisualElement e, clip;
            public Action click;
            /// <summary>Recebe de 0 a 1 enquanto o botão está segurado.</summary>
            public Action<float> drag;
            /// <summary>De baixo para cima, e não da esquerda para a direita.</summary>
            public Func<bool> vertical;
            public Func<string> tip;
            public Action<bool> paint;
        }

        /// <summary>Anel da contagem: some aos poucos, no sentido do relógio.</summary>
        private sealed class Ring : VisualElement {
            private float _fill = -1f;
            public float Full { set { if (Mathf.Abs(_fill - value) < 0.002f) return; _fill = value; MarkDirtyRepaint(); } }

            public Ring() {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += c => {
                    var r = contentRect;
                    if (!(r.width > 8f)) return;
                    var p = c.painter2D;
                    void Arc(Color color, float width, float to) {
                        p.BeginPath();
                        p.strokeColor = color;
                        p.lineWidth = width;
                        p.Arc(r.center, r.width * 0.5f - 5f, -90f, -90f + to);
                        p.Stroke();
                    }
                    p.BeginPath();
                    p.fillColor = new Color(0f, 0f, 0f, 0.5f);
                    p.Arc(r.center, r.width * 0.5f - 5f, 0f, 360f);
                    p.Fill();
                    Arc(new Color(1f, 1f, 1f, 0.25f), 4f, 360f);
                    if (_fill > 0f) Arc(Color.white, 6f, 360f * Mathf.Clamp01(_fill));
                };
            }
        }

        private readonly PhotoCamera _photo;
        private readonly ScreenUi _ui;
        private readonly VisualElement _root, _frame, _glass, _grid, _square, _mark, _flash, _over, _undo, _help, _cursor;
        private readonly VisualElement[] _gauges = new VisualElement[2], _statusRows = new VisualElement[5];
        private readonly Image _image, _under;
        private readonly Ring _ring;
        private readonly Label _tip, _count, _badge, _points;
        private readonly Label[] _status = new Label[5];
        private readonly List<VisualElement> _hints = new List<VisualElement>(), _shootHint = new List<VisualElement>();
        private readonly List<Spot> _spots = new List<Spot>();
        private readonly List<Action> _live = new List<Action>();
        private Spot _dragging, _hover;
        private float _lit, _sayUntil, _markUntil, _turned = 1f, _shade = 1f, _centerX = -1f, _opened;
        private bool _folded, _portrait, _armed;
        private Rect _shown;
        private string _said;

        private PhotoShot Shot => _photo.Shot;
        private PhotoOptions Options => _photo.Options;

        public PhotoView(PhotoCamera photo, ScreenUi ui, Action close) {
            _photo = photo;
            _ui = ui;
            _portrait = photo.Options.portrait;
            photo.Said += t => { _said = t; _sayUntil = Time.unscaledTime + SayFor; };
            photo.Flash += () => { _lit = 1f; _files = null; };

            _root = Box(ui.Root, 0f, 0f, Wide, Tall);
            _root.style.transformOrigin = new TransformOrigin(new Length(50f, LengthUnit.Percent), new Length(50f, LengthUnit.Percent));

            _frame = Box(_root, 0f, 0f, 0f, 0f);
            _frame.style.backgroundColor = Color.black;
            ScreenUi.Round(_frame, 46f);
            _glass = Box(_frame, Border, Border, 0f, 0f);
            _glass.style.overflow = Overflow.Hidden;
            ScreenUi.Round(_glass, 32f);
            _glass.Add(_image = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill });
            _image.style.position = Position.Absolute;
            _grid = Box(_glass, 0f, 0f, 0f, 0f);
            for (var i = 0; i < 4; i++) {
                var l = Box(_grid, 0f, 0f, 0f, 0f);
                var third = new Length(i % 2 == 0 ? 33.333f : 66.667f, LengthUnit.Percent);
                if (i < 2) { l.style.left = third; l.style.width = 2f; l.style.height = new Length(100f, LengthUnit.Percent); }
                else { l.style.top = third; l.style.height = 2f; l.style.width = new Length(100f, LengthUnit.Percent); }
                l.style.backgroundColor = new Color(1f, 1f, 1f, 0.45f);
            }
            // Moldura branca dos formatos quadrados: só o que está dentro vai para o arquivo.
            _square = Box(_glass, 0f, 0f, 0f, 0f);
            Edge(_square, Color.white, 8f);
            _mark = Box(_glass, 0f, 0f, 76f, 76f);
            Edge(_mark, Color.white, 4f);
            ScreenUi.Round(_mark, 38f);
            _flash = Box(_glass, 0f, 0f, 0f, 0f);
            Full(_flash);
            _flash.style.backgroundColor = Color.white;

            _ring = new Ring();
            _ring.style.position = Position.Absolute;
            _ring.style.width = _ring.style.height = 150f;
            _frame.Add(_ring);
            _count = ScreenUi.Text("", 66f);
            _count.style.position = Position.Absolute;
            Full(_count);
            _ring.Add(_count);

            _over = Box(_frame, 0f, 0f, 0f, 0f);
            Full(_over);
            Square(0, "Fecha a câmera.", close, Glyph.Close);
            Square(1, "Alterna entre paisagem e retrato.", () => Options.portrait = !Options.portrait, Glyph.Portrait);
            var flip = Square(2, "Na âncora Padrão, vira a lente para trás. Nas outras, espelha a imagem.", _photo.Flip, Glyph.Flip, Glyph.SideFlip);
            _live.Add(() => {
                Show(flip[0], Shot.anchor == PhotoAnchor.User);
                Show(flip[1], Shot.anchor != PhotoAnchor.User);
            });
            _badge = ScreenUi.Text("", 44f);
            _badge.style.position = Position.Absolute;
            _badge.style.left = 56f;
            _badge.style.top = 150f;
            _badge.style.width = _badge.style.height = 92f;
            Edge(_badge, Color.white, 3f);
            ScreenUi.Round(_badge, 46f);
            _over.Add(_badge);
            _points = ScreenUi.Text("", 25f);
            _points.style.position = Position.Absolute;
            _points.style.left = 210f;
            _points.style.height = 34f;
            Status();
            _gauges[0] = Gauge("E", () => Mathf.InverseLerp(PhotoShot.MinExposure, PhotoShot.MaxExposure, Shot.exposure),
                v => Shot.exposure = Snap(Mathf.Lerp(PhotoShot.MinExposure, PhotoShot.MaxExposure, v), 0f, 0.25f), Mathf.InverseLerp(PhotoShot.MinExposure, PhotoShot.MaxExposure, 0f),
                () => "Aumenta ou diminui a exposição: " + Shot.exposure.ToString("+0.0;-0.0;0"), 0.5f / 14f);
            _gauges[1] = Gauge("Z", () => ZoomToBar(Shot.fov), v => Shot.fov = Snap(BarToZoom(v), PhotoShot.NormalFov, 1.2f), ZoomToBar(PhotoShot.NormalFov),
                () => $"Aumenta ou diminui o zoom: campo de visão de {Shot.fov:0}°", 0.04f);
            _undo = Disc(_over, Glyph.Undo, 64f);
            Click(_undo, _photo.ResetSliders, () => "Volta a exposição e o zoom ao normal.");
            Fold();

            Tray();
            Columns();
            DollyPanel();
            GalleryPanel();

            _help = Box(_root, MidX, 0f, 0f, 50f);
            _help.style.width = StyleKeyword.Auto;
            _help.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), 0f);
            _help.style.flexDirection = FlexDirection.Row;
            _help.style.alignItems = Align.Center;
            _help.style.paddingLeft = _help.style.paddingRight = 14f;
            Paint(_help, Dark, Line, 13f);
            Hint(null, Glyph.Info, null);
            Hint(_hints, Glyph.MouseRight, "Segure para se mover");
            Hint(_hints, Glyph.MouseMiddle, "Segure para voar com a câmera");
            Hint(_shootHint, Glyph.MouseLeft, "Clique para tirar uma foto");

            _tip = ScreenUi.Text("", 21f);
            _tip.style.position = Position.Absolute;
            _tip.style.height = 68f;
            _tip.style.unityTextAlign = TextAnchor.MiddleLeft;
            _tip.style.paddingLeft = _tip.style.paddingRight = 14f;
            _tip.style.backgroundColor = new Color(0.07f, 0.07f, 0.1f, 0.94f);
            ScreenUi.Round(_tip, 10f);
            _root.Add(_tip);

            // Com a interface na foto, os painéis do jogo são desenhados à parte e voltam para a tela por aqui.
            _under = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill };
            _under.style.position = Position.Absolute;
            Full(_under);
            ui.Root.Add(_under);

            var arrow = new MenuGlyph(Glyph.Cursor) { Tint = ScreenHud.Active };
            _cursor = Box(ui.Root, 0f, 0f, 32f, 32f);
            Full(arrow);
            arrow.style.position = Position.Absolute;
            _cursor.Add(arrow);
            Layout(0f);
            Hide();
        }

        // Peças ----------------------------------------------------------------------

        private static VisualElement Box(VisualElement parent, float x, float y, float w, float h) {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            Put(e, x, y, w, h);
            parent?.Add(e);
            return e;
        }

        private static void Put(VisualElement e, float x, float y, float w, float h) {
            e.style.left = x;
            e.style.top = y;
            e.style.width = w;
            e.style.height = h;
        }

        private static void Full(VisualElement e) {
            e.style.width = e.style.height = StyleKeyword.Auto;
            e.style.left = e.style.right = e.style.top = e.style.bottom = 0f;
        }

        private static void Show(VisualElement e, bool on) {
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != d) e.style.display = d;
        }

        private static void Edge(VisualElement e, Color line, float width) {
            e.style.borderLeftColor = e.style.borderRightColor = e.style.borderTopColor = e.style.borderBottomColor = line;
            e.style.borderLeftWidth = e.style.borderRightWidth = e.style.borderTopWidth = e.style.borderBottomWidth = width;
        }

        private static void Paint(VisualElement e, Color back, Color line, float round) {
            e.style.backgroundColor = back;
            Edge(e, line, 2f);
            ScreenUi.Round(e, round);
        }

        private static MenuGlyph Art(VisualElement parent, Glyph g, float x, float y, float size) {
            var e = new MenuGlyph(g) { Tint = Color.white };
            e.style.position = Position.Absolute;
            Put(e, x, y, size, size);
            parent.Add(e);
            return e;
        }

        private static Label Words(VisualElement parent, string text, float size, float x, float y, float w, float h, TextAnchor align = TextAnchor.MiddleCenter) {
            var l = ScreenUi.Text(text, size);
            l.style.position = Position.Absolute;
            l.style.unityTextAlign = align;
            Put(l, x, y, w, h);
            parent.Add(l);
            return l;
        }

        private static VisualElement Disc(VisualElement parent, Glyph g, float size) {
            var e = Box(parent, 0f, 0f, size, size);
            e.style.backgroundColor = Round;
            ScreenUi.Round(e, size * 0.5f);
            Art(e, g, size * 0.22f, size * 0.22f, size * 0.56f);
            return e;
        }

        private Spot Click(VisualElement e, Action click, Func<string> tip) {
            var back = e.style.backgroundColor;
            var s = new Spot { e = e, click = click, tip = tip, paint = on => e.style.backgroundColor = on ? Over : back };
            _spots.Add(s);
            return s;
        }

        private MenuGlyph[] Square(int index, string tip, Action run, params Glyph[] art) {
            var e = Box(_over, 18f + index * 78f, 19f, 70f, 70f);
            e.style.backgroundColor = Round;
            ScreenUi.Round(e, 14f);
            Click(e, run, () => tip);
            return Array.ConvertAll(art, g => Art(e, g, 13f, 13f, 44f));
        }

        private void Status() {
            var art = new[] { Glyph.Photo, Glyph.Pin, Glyph.Aperture, Glyph.Filter, Glyph.Dolly };
            for (var i = 0; i < 5; i++) {
                var row = _statusRows[i] = Box(_over, 0f, 0f, 340f, 34f);
                row.style.top = StyleKeyword.Auto;
                Art(row, art[i], 0f, 0f, 34f);
                _status[i] = Words(row, "", 25f, 44f, 0f, 160f, 34f, TextAnchor.MiddleLeft);
                _status[i].style.whiteSpace = WhiteSpace.NoWrap;
            }
            _statusRows[4].Add(_points);
            _live.Add(() => {
                _status[0].text = Tx.T(Options.mode == PhotoMode.Emoji && Options.emojiFrames > 1 ? "ANIMADO" : ModeStatus[(int)Options.mode]);
                _status[1].text = Tx.T((Options.slot + 1).ToString());
                _status[2].text = Tx.T(new[] { "NENHUM", "FA", "S-FA", "FM" }[(int)Shot.focus]);
                _status[3].text = Tx.T(FilterName(Shot.filter).ToUpperInvariant());
                var d = _photo.Dolly;
                var dolly = _openCard == 8 || d.Playing;
                Show(_statusRows[4], dolly);
                if (dolly) {
                    var t = TimeSpan.FromSeconds(d.Playing ? d.Time : 0f);
                    _status[4].text = Tx.T($"{t.Minutes:00}:{t.Seconds:00}:{t.Milliseconds / 10:00}");
                    _points.text = Tx.T($"{d.Points.Count} / {PhotoDolly.MaxPoints}");
                }
                for (var i = 0; i < 5; i++) {
                    _statusRows[i].style.left = _portrait ? FrameShort - 190f : 28f;
                    _statusRows[i].style.bottom = 22f + (3 - i + (dolly ? 1 : 0)) * 44f;
                }
                // Em pé não há lugar ao lado do tempo.
                _points.style.left = _portrait ? -150f : 210f;
            });
        }

        private static float Snap(float v, float to, float near) => Mathf.Abs(v - to) < near ? to : v;

        // O zoom anda pela ampliação, não pelo ângulo: cada pedaço da barra aproxima o mesmo tanto, e 45° fica onde o jogo mostra.
        private const float BarCurve = 1.27f;
        private static float Closer(float fov) => 1f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        private static float ZoomToBar(float fov) => Mathf.Pow(Mathf.InverseLerp(Closer(PhotoShot.MaxFov), Closer(PhotoShot.MinFov), Closer(fov)), BarCurve);
        private static float BarToZoom(float v) =>
            Mathf.Clamp(2f * Mathf.Atan(1f / Mathf.Lerp(Closer(PhotoShot.MaxFov), Closer(PhotoShot.MinFov), Mathf.Pow(Mathf.Clamp01(v), 1f / BarCurve))) * Mathf.Rad2Deg, PhotoShot.MinFov, PhotoShot.MaxFov);

        /// <summary>Barra vertical com letra em cima, mais, menos, arraste e uma marca no valor normal.</summary>
        private VisualElement Gauge(string letter, Func<float> get, Action<float> set, float normal, Func<string> tip, float step) {
            var e = Box(_over, 0f, 0f, 40f, 0f);
            var l = Words(e, letter, 24f, 0f, 0f, 40f, 34f);
            l.style.unityTextOutlineColor = new Color(0f, 0f, 0f, 0.5f);
            var plus = Disc(e, Glyph.Plus, 32f);
            Put(plus, 4f, 44f, 32f, 32f);
            Click(plus, () => set(Mathf.Clamp01(get() + step)), tip);
            var minus = Disc(e, Glyph.Minus, 32f);
            minus.style.left = 4f;
            minus.style.top = StyleKeyword.Auto;
            minus.style.bottom = 0f;
            Click(minus, () => set(Mathf.Clamp01(get() - step)), tip);
            // A área que se pega é mais larga que o desenho.
            var grab = Box(e, 0f, 82f, 40f, 0f);
            grab.style.height = StyleKeyword.Auto;
            grab.style.bottom = 40f;
            var track = Box(grab, 12f, 0f, 16f, 0f);
            track.style.height = StyleKeyword.Auto;
            track.style.bottom = 0f;
            track.style.backgroundColor = new Color(0.07f, 0.07f, 0.1f, 0.92f);
            ScreenUi.Round(track, 4f);
            var fill = Box(track, 0f, 0f, 16f, 0f);
            fill.style.top = StyleKeyword.Auto;
            fill.style.bottom = 0f;
            fill.style.backgroundColor = Color.white;
            ScreenUi.Round(fill, 3f);
            var at = Box(grab, 4f, 0f, 32f, 4f);
            at.style.top = StyleKeyword.Auto;
            at.style.bottom = new Length(normal * 100f, LengthUnit.Percent);
            at.style.backgroundColor = new Color(0.75f, 0.75f, 0.78f, 0.85f);
            _live.Add(() => fill.style.height = new Length(get() * 100f, LengthUnit.Percent));
            _spots.Add(new Spot { e = grab, drag = set, vertical = () => true, tip = tip });
            return e;
        }

        private VisualElement Fold() {
            var tab = Box(_over, 0f, 0f, 168f, 46f);
            tab.style.backgroundColor = new Color(0.07f, 0.07f, 0.1f, 0.5f);
            var art = Art(tab, Glyph.Up, 64f, 3f, 40f);
            Click(tab, () => { _folded = !_folded; OpenCard(-1); }, () => _folded ? "Mostra a barra de opções." : "Recolhe a barra de opções.");
            _live.Add(() => {
                // Em pé a aba fica na lateral direita, junto da barra.
                if (_portrait) {
                    Put(tab, FrameShort - Border - 46f, FrameLong * 0.5f - 84f, 46f, 168f);
                    Put(art, 3f, 64f, 40f, 40f);
                    ScreenUi.Round(tab, 10f, 0f, 0f, 10f);
                } else {
                    Put(tab, FrameLong * 0.5f - 84f, FrameShort - Border - 46f, 168f, 46f);
                    Put(art, 64f, 3f, 40f, 40f);
                    ScreenUi.Round(tab, 10f, 10f, 0f, 0f);
                }
                art.style.rotate = new Rotate((_folded ? 180f : 0f) - (_portrait ? 90f : 0f));
            });
            return tab;
        }

        private void Hint(List<VisualElement> group, Glyph g, string text) {
            var art = new MenuGlyph(g) { Tint = Color.white };
            art.style.width = art.style.height = 32f;
            art.style.marginRight = 8f;
            _help.Add(art);
            group?.Add(art);
            if (text == null) return;
            var l = ScreenUi.Text(text, 23f);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.marginRight = 14f;
            _help.Add(l);
            group?.Add(l);
        }

        // A cada quadro ------------------------------------------------------------------

        public void Hide() {
            _root.style.display = _cursor.style.display = _under.style.display = DisplayStyle.None;
            _dragging = null;
            _armed = false;
        }

        private void Layout(float dt) {
            if (_portrait != Options.portrait) {
                _portrait = Options.portrait;
                _turned = 0f;
                _dragging = null;
            }
            float w = _portrait ? FrameShort : FrameLong, h = _portrait ? FrameLong : FrameShort, left = MidX - w * 0.5f, top = MidY - h * 0.5f;
            Put(_frame, left, top, w, h);
            float iw = w - 2f * Border, ih = h - 2f * Border;
            _glass.style.width = iw;
            _glass.style.height = ih;
            // A imagem mantém a forma do arquivo; o que sobra fica preto.
            var size = Options.Output;
            var k = Mathf.Min(iw / size.x, ih / size.y);
            float pw = size.x * k, ph = size.y * k;
            _shown = new Rect((iw - pw) * 0.5f, (ih - ph) * 0.5f, pw, ph);
            foreach (var e in new VisualElement[] { _image, _grid, _square }) Put(e, _shown.x, _shown.y, pw, ph);
            Show(_square, Options.IsSquare);
            Put(_ring, w * 0.5f - 75f, h * 0.5f - 75f, 150f, 150f);
            for (var i = 0; i < 2; i++) {
                if (_portrait) Put(_gauges[i], 36f + i * 50f, 385f, 40f, 476f);
                else Put(_gauges[i], w - (i == 0 ? 118f : 66f), 52f, 40f, h - 90f);
            }
            if (_portrait) Put(_undo, 50f, 884f, 64f, 64f); else Put(_undo, w - 194f, h * 0.5f - 32f, 64f, 64f);
            _help.style.top = Mathf.Max(6f, top - 69f);
            _tip.style.top = Mathf.Max(2f, top - 82f);
            var wide = Mathf.Max(w, 760f);
            _tip.style.left = MidX - wide * 0.5f + 6f;
            _tip.style.width = wide - 12f;

            // O quanto o conjunto ocupa para cada lado do meio: em aba estreita ele encolhe e desliza, sem cortar nada.
            float right = w * 0.5f + 10f, leftward = w * 0.5f + 10f;
            PlaceTray(ref leftward, ref right);
            PlaceColumns(ref leftward, ref right);
            PlacePanels(ref leftward, ref right);
            if (!_ui.Ready) return;
            float room = _ui.Width, scale = 0f, center = 0f;
            for (var i = 0; i < 2; i++) {
                scale = Mathf.Min(1f, room / (leftward + right + 20f));
                center = Mathf.Clamp(_ui.Width * 0.5f, leftward * scale + 10f, Mathf.Max(leftward * scale + 10f, room - right * scale - 10f));
                // Os atalhos do canto direito ficam por cima de tudo: se fossem tapar o visor, ele deixa o lugar deles.
                if (center + right * scale < _ui.Width - HudWidth || _ui.Height * 0.5f - h * 0.5f * scale > HudTall) break;
                room = _ui.Width - HudWidth;
            }
            _centerX = _centerX < 0f ? center : Mathf.Lerp(_centerX, center, 1f - Mathf.Exp(-dt * 18f));
            _root.style.left = _centerX - Wide * 0.5f;
            _root.style.top = (_ui.Height - Tall) * 0.5f;
            _root.style.scale = new Scale(Vector2.one * scale);
            // O conjunto todo gira como um celular na mão, e já chega com as letras em pé.
            _turned = Mathf.Min(1f, _turned + dt / Turning);
            var rest = 1f - _turned;
            _root.style.rotate = new Rotate((_portrait ? 90f : -90f) * rest * rest * rest);
            var pixels = _ui.Pixels * scale;
            _photo.PreviewSize = new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(pw * pixels), 16, 4096), Mathf.Clamp(Mathf.RoundToInt(ph * pixels), 16, 4096));
        }

        private static bool Shown(VisualElement e) {
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        private Spot Find(Vector2 at) {
            // O que foi criado por último fica por cima.
            for (var i = _options.Count - 1; i >= 0; i--) if (Hits(_options[i], at)) return _options[i];
            for (var i = _spots.Count - 1; i >= 0; i--) if (Hits(_spots[i], at)) return _spots[i];
            return null;
        }

        private static bool Hits(Spot s, Vector2 at) => s.e.worldBound.Contains(at) && (s.clip == null || s.clip.worldBound.Contains(at)) && Shown(s.e);
        private static bool In(VisualElement e, Vector2 at) => e.worldBound.Contains(at) && Shown(e);

        /// <summary>O ponteiro está em cima do visor ou dos controles dele.</summary>
        public bool Covers(Vector2 pointer) {
            var at = _ui.FromScreen(pointer);
            return _frame.worldBound.Contains(at) || In(_strip, at) || In(_sub, at) || In(_dolly, at) || In(_gallery, at) || Find(at) != null;
        }

        /// <summary>Clique com o cursor solto. Devolve false se não era nada daqui.</summary>
        public bool Press(Vector2 pointer) {
            // O clique que abriu a câmera, ou dado no meio do giro, não aperta nada.
            if (!_armed || _turned < 1f) return true;
            var at = _ui.FromScreen(pointer);
            var s = Find(at);
            if (s == null) {
                if (_glass.worldBound.Contains(at)) PickFocus(at);
                return Covers(pointer);
            }
            if (s.drag != null) {
                _dragging = s;
                Drag(at);
            } else s.click?.Invoke();
            return true;
        }

        private void PickFocus(Vector2 at) {
            var r = _image.worldBound;
            if (!r.Contains(at) || !_photo.PickFocus(new Vector2((at.x - r.x) / r.width, 1f - (at.y - r.y) / r.height))) return;
            _markUntil = Time.unscaledTime + MarkFor;
        }

        private void Drag(Vector2 at) {
            var r = _dragging.e.worldBound;
            _dragging.drag(Mathf.Clamp01(_dragging.vertical != null && _dragging.vertical() ? (r.yMax - at.y) / r.height : (at.x - r.x) / r.width));
        }

        /// <summary>Roda do mouse: rola a barra ou aproxima a lente. Devolve false se o ponteiro está fora.</summary>
        public bool Wheel(Vector2 pointer, float amount) {
            if (!Covers(pointer)) return false;
            var at = _ui.FromScreen(pointer);
            if (In(_strip, at)) Scroll(amount > 0f ? -1 : 1);
            else if (In(_sub, at)) ScrollSub(amount > 0f ? -1 : 1);
            else if (In(_gallery, at)) Page(amount > 0f ? -1 : 1);
            else if (!In(_dolly, at)) Shot.fov = BarToZoom(ZoomToBar(Shot.fov) + amount * 0.04f);
            return true;
        }

        /// <param name="free">O cursor é da câmera: nem andando, nem voando, nem com o menu aberto.</param>
        /// <param name="flying">Roda do mouse segurada: o botão esquerdo tira a foto.</param>
        public void Tick(Vector2 pointer, bool held, bool free, bool flying, float dt) {
            if (_root.style.display == DisplayStyle.None) _opened = Time.unscaledTime;
            _root.style.display = DisplayStyle.Flex;
            if (!held && Time.unscaledTime - _opened > OpenGuard) _armed = true;
            Layout(dt);
            _image.image = _photo.Preview;
            _image.MarkDirtyRepaint();
            var under = _photo.Interface;
            Show(_under, under != null);
            if (under != null && _under.image != under) _under.image = under;

            var at = _ui.FromScreen(pointer);
            if (!held || !free) _dragging = null;
            if (_dragging != null) Drag(at);
            var over = !free || _turned < 1f ? null : _dragging ?? Find(at);
            if (over != _hover) {
                _hover?.paint?.Invoke(false);
                _hover = over;
                _hover?.paint?.Invoke(true);
            }

            // Andando ou voando os controles não respondem, e mostram isso apagando um pouco.
            _shade = Mathf.MoveTowards(_shade, free ? 1f : Busy, dt * 5f);
            foreach (var e in new[] { _over, _strip, _left, _right, _sub, _side, _dolly, _gallery }) e.style.opacity = _shade;
            Show(_grid, Options.grid);
            _lit = Mathf.Max(0f, _lit - dt * 4f);
            _flash.style.opacity = _lit * 0.8f;
            Count();
            Mark();
            TickTray(dt);
            foreach (var a in _live) a();

            var tip = _hover?.tip?.Invoke();
            if (Time.unscaledTime < _sayUntil && (tip == null || _photo.Saving > 0)) tip = _said;
            Show(_tip, tip != null);
            if (tip != null) _tip.text = Tx.T(tip);
            Show(_help, tip == null);
            foreach (var e in _hints) Show(e, !flying);
            foreach (var e in _shootHint) Show(e, flying);

            Show(_cursor, free);
            _cursor.style.left = at.x - 4f;
            _cursor.style.top = at.y - 2f;
        }

        private void Count() {
            var left = _photo.Countdown;
            var total = Options.emojiFrames;
            var recording = _photo.Recorded > 0;
            Show(_ring, left > 0f || recording);
            if (left > 0f) {
                _count.text = Tx.T(Mathf.CeilToInt(left).ToString());
                _ring.Full = left / PhotoCamera.Seconds;
            } else if (recording) {
                _count.text = Tx.T(_photo.Recorded.ToString());
                _ring.Full = _photo.Recorded / (float)total;
            }
            var many = Options.mode == PhotoMode.Emoji && total > 1;
            Show(_badge, many);
            if (many) _badge.text = Tx.T(total.ToString());
        }

        /// <summary>Círculo no ponto em foco: com o submenu de foco aberto, e por um instante depois de cada clique.</summary>
        private void Mark() {
            var left = _markUntil - Time.unscaledTime;
            var on = Shot.focus != PhotoFocus.Off && (left > 0f || _openCard == 5 && Shot.focus != PhotoFocus.Manual);
            Show(_mark, on);
            if (!on) return;
            var at = _photo.FocusSpot;
            _mark.style.left = _shown.x + at.x * _shown.width - 38f;
            _mark.style.top = _shown.y + (1f - at.y) * _shown.height - 38f;
            // Chega maior e fecha no ponto, como uma mira.
            var fresh = Mathf.Clamp01((MarkFor - left) / 0.2f);
            _mark.style.scale = new Scale(Vector2.one * (left > 0f ? Mathf.Lerp(1.35f, 1f, fresh) : 1f));
            _mark.style.opacity = left > 0f ? Mathf.Clamp01(left * 4f + (_openCard == 5 ? 0.55f : 0f)) : 0.55f;
        }
    }
}
