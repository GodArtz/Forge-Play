using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    internal enum Glyph {
        None, Back, Home, Options, Expressions, Emoji, Items, Tools, Gear, Person, Height, Reset, Release, Chat, Mic, Mirror, Face,
        Close, Osc, Nameplate, Wheel, Volume, Hand, Size, Opacity, Afk, Camera, Play, Turn, Move,
        Looks, Bars, Ring, Cursor, Bubble, FaceScan, View, Mouse, Wave, Arrow,
        Portrait, Flip, Undo, Plus, Minus, Left, Right, Up, Check, Info, MouseRight, MouseMiddle, MouseLeft,
        Timer, Globe, Behave, Aperture, Pin, Mask, Dolly, Lens, Filter, Resize, Photo,
        Stack, Video, Picture, Profile, Sticker, Print, Trash, SideFlip, Follow, Corners, Ghost, Down,
        Clip, Pause, Stop, Loop, Folder, Bone,
        Drop, Shine, Sun, Magic, Heart,
        Shirt, Letters, Palette, Outline, Eye, Lock, Unlock, Grip, Sway
    }

    /// <summary>Ícones do sistema, desenhados por código. Nenhuma imagem do jogo é copiada.</summary>
    internal sealed partial class MenuGlyph : VisualElement {
        private readonly Glyph _kind;
        private static readonly Color Red = new Color32(0xF0, 0x4A, 0x46, 0xFF);
        private Color _color = Color.white;
        private bool _slash;
        private Painter2D _p;
        private Rect _r;

        public MenuGlyph(Glyph kind) {
            _kind = kind;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public Color Tint { get => _color; set { if (_color == value) return; _color = value; MarkDirtyRepaint(); } }

        private Color _accent = Color.white;
        /// <summary>Segunda cor, nos ícones que têm uma.</summary>
        public Color Accent { set { if (_accent == value) return; _accent = value; MarkDirtyRepaint(); } }

        /// <summary>Riscado de vermelho: existe, mas está desligado.</summary>
        public bool Slash { set { if (_slash == value) return; _slash = value; MarkDirtyRepaint(); } }

        // Coordenadas de 0 a 1 dentro do quadro, y para baixo.
        private Vector2 At(float x, float y) => new Vector2(_r.x + x * _r.width, _r.y + y * _r.height);

        private void Line(float width, bool closed, params float[] xy) {
            _p.BeginPath();
            _p.strokeColor = _color;
            _p.lineWidth = width * _r.width;
            _p.lineCap = LineCap.Round;
            _p.lineJoin = LineJoin.Round;
            _p.MoveTo(At(xy[0], xy[1]));
            for (var i = 2; i < xy.Length; i += 2) _p.LineTo(At(xy[i], xy[i + 1]));
            if (closed) _p.ClosePath();
            _p.Stroke();
        }

        private void Fill(Color c, params float[] xy) {
            _p.BeginPath();
            _p.fillColor = c;
            _p.MoveTo(At(xy[0], xy[1]));
            for (var i = 2; i < xy.Length; i += 2) _p.LineTo(At(xy[i], xy[i + 1]));
            _p.ClosePath();
            _p.Fill();
        }

        /// <summary>Metade de um corpo arredondado: começa no lado reto em y e passa pelos dois cantos.</summary>
        private void Shape(Color c, float round, float y, float ax, float ay, float bx, float by) {
            _p.BeginPath();
            _p.fillColor = c;
            _p.MoveTo(At(ax, y));
            _p.ArcTo(At(ax, ay), At((ax + bx) * 0.5f, ay), round * _r.width);
            _p.ArcTo(At(bx, by), At(bx, y), round * _r.width);
            _p.LineTo(At(bx, y));
            _p.ClosePath();
            _p.Fill();
        }

        private void Dot(float x, float y, float r, Color c) {
            _p.BeginPath();
            _p.fillColor = c;
            _p.Arc(At(x, y), r * _r.width, 0f, 360f);
            _p.Fill();
        }

        private void Arc(float x, float y, float r, float width, float from, float to) {
            _p.BeginPath();
            _p.strokeColor = _color;
            _p.lineWidth = width * _r.width;
            _p.lineCap = LineCap.Round;
            _p.Arc(At(x, y), r * _r.width, from, to);
            _p.Stroke();
        }

        private void Person(float x, float scale) {
            float X(float v) => x + (v - 0.5f) * scale;
            float Y(float v) => 0.5f + (v - 0.5f) * scale;
            Dot(X(0.5f), Y(0.13f), 0.1f * scale, _color);
            Fill(_color, X(0.36f), Y(0.27f), X(0.64f), Y(0.27f), X(0.64f), Y(0.62f), X(0.36f), Y(0.62f));
            Line(0.085f * scale, false, X(0.33f), Y(0.31f), X(0.28f), Y(0.58f));
            Line(0.085f * scale, false, X(0.67f), Y(0.31f), X(0.72f), Y(0.58f));
            Line(0.12f * scale, false, X(0.42f), Y(0.6f), X(0.42f), Y(0.92f));
            Line(0.12f * scale, false, X(0.58f), Y(0.6f), X(0.58f), Y(0.92f));
        }

        private void ArrowBack(float x, float y, float s, Color c) {
            Fill(c, x, y, x + 0.4f * s, y - 0.32f * s, x + 0.4f * s, y + 0.32f * s);
            // Haste curva, da ponta para a direita e para baixo.
            _p.BeginPath();
            _p.strokeColor = c;
            _p.lineWidth = 0.22f * s * _r.width;
            _p.lineCap = LineCap.Butt;
            _p.MoveTo(At(x + 0.36f * s, y));
            _p.BezierCurveTo(At(x + 0.72f * s, y), At(x + 0.86f * s, y + 0.22f * s), At(x + 0.86f * s, y + 0.6f * s));
            _p.Stroke();
        }

        private void Draw(MeshGenerationContext ctx) {
            _r = contentRect;
            if (_kind == Glyph.None || !(_r.width > 1f)) return;
            _p = ctx.painter2D;
            var w = _color;
            // O recorte contrasta com o desenho: escuro no ícone claro, claro no ícone escuro de um botão escolhido.
            var hole = w.grayscale < 0.4f ? new Color(0.93f, 0.93f, 0.94f, w.a) : new Color(0.09f, 0.09f, 0.09f, w.a);
            switch (_kind) {
                case Glyph.Back:
                    ArrowBack(0.04f, 0.36f, 1.02f, w);
                    break;
                case Glyph.Home:
                    Fill(w, 0.5f, 0.04f, 0.98f, 0.48f, 0.86f, 0.48f, 0.86f, 0.95f, 0.14f, 0.95f, 0.14f, 0.48f, 0.02f, 0.48f);
                    Fill(w, 0.72f, 0.1f, 0.84f, 0.1f, 0.84f, 0.4f, 0.72f, 0.3f);
                    ArrowBack(0.23f, 0.52f, 0.58f, hole);
                    break;
                case Glyph.Options:
                    for (var i = 0; i < 3; i++) {
                        var y = 0.2f + i * 0.3f;
                        Dot(0.12f, y, 0.085f, w);
                        Line(0.15f, false, 0.34f, y, 0.92f, y);
                    }
                    break;
                case Glyph.Expressions:
                    Dot(0.46f, 0.15f, 0.12f, w);
                    Line(0.17f, false, 0.47f, 0.36f, 0.52f, 0.58f);
                    Line(0.1f, false, 0.44f, 0.34f, 0.22f, 0.46f, 0.1f, 0.28f);
                    Line(0.1f, false, 0.5f, 0.33f, 0.74f, 0.3f, 0.9f, 0.12f);
                    Line(0.11f, false, 0.5f, 0.6f, 0.3f, 0.72f, 0.34f, 0.94f);
                    Line(0.11f, false, 0.54f, 0.6f, 0.72f, 0.76f, 0.9f, 0.88f);
                    break;
                case Glyph.Emoji:
                    Dot(0.33f, 0.33f, 0.28f, w);
                    Dot(0.24f, 0.27f, 0.045f, Color.black);
                    Dot(0.42f, 0.27f, 0.045f, Color.black);
                    _color = Color.black;
                    Arc(0.33f, 0.35f, 0.14f, 0.045f, 15f, 165f);
                    _color = w;
                    var red = new Color(0.93f, 0.28f, 0.25f, w.a);
                    Dot(0.64f, 0.66f, 0.125f, red);
                    Dot(0.84f, 0.66f, 0.125f, red);
                    Fill(red, 0.53f, 0.71f, 0.95f, 0.71f, 0.74f, 0.96f);
                    break;
                case Glyph.Items:
                    Arc(0.5f, 0.2f, 0.13f, 0.07f, 180f, 360f);
                    Line(0.16f, true, 0.32f, 0.32f, 0.68f, 0.32f, 0.72f, 0.84f, 0.28f, 0.84f);
                    Fill(w, 0.3f, 0.3f, 0.7f, 0.3f, 0.74f, 0.88f, 0.26f, 0.88f);
                    Line(0.12f, false, 0.1f, 0.58f, 0.1f, 0.82f);
                    Line(0.12f, false, 0.9f, 0.58f, 0.9f, 0.82f);
                    _color = hole;
                    Line(0.04f, true, 0.34f, 0.58f, 0.66f, 0.58f, 0.66f, 0.8f, 0.34f, 0.8f);
                    Line(0.04f, false, 0.34f, 0.4f, 0.66f, 0.4f);
                    _color = w;
                    break;
                case Glyph.Tools:
                    Line(0.13f, false, 0.3f, 0.3f, 0.82f, 0.84f);
                    Arc(0.2f, 0.2f, 0.13f, 0.09f, -20f, 250f);
                    Line(0.13f, false, 0.2f, 0.84f, 0.66f, 0.36f);
                    Line(0.2f, false, 0.56f, 0.2f, 0.8f, 0.42f);
                    break;
                case Glyph.Gear:
                    for (var i = 0; i < 8; i++) {
                        float a = i * 45f * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a);
                        Line(0.16f, false, 0.5f + s * 0.32f, 0.5f + c * 0.32f, 0.5f + s * 0.4f, 0.5f + c * 0.4f);
                    }
                    Arc(0.5f, 0.5f, 0.25f, 0.17f, 0f, 360f);
                    break;
                case Glyph.Bone:
                    Line(0.16f, false, 0.3f, 0.7f, 0.7f, 0.3f);
                    foreach (var (x, y) in new[] { (0.18f, 0.7f), (0.3f, 0.83f), (0.7f, 0.17f), (0.83f, 0.3f) }) Line(0.26f, false, x, y, x + 0.001f, y);
                    break;
                case Glyph.Sway:
                    // Uma mecha presa em cima, balançando, com o rastro dela.
                    Line(0.17f, false, 0.3f, 0.12f, 0.31f, 0.34f, 0.42f, 0.55f, 0.6f, 0.72f, 0.82f, 0.82f);
                    Line(0.27f, false, 0.3f, 0.13f, 0.301f, 0.13f);
                    Line(0.08f, false, 0.27f, 0.5f, 0.34f, 0.72f, 0.46f, 0.88f);
                    Line(0.08f, false, 0.12f, 0.45f, 0.17f, 0.68f, 0.26f, 0.86f);
                    break;
                case Glyph.Person:
                    Person(0.5f, 1f);
                    break;
                case Glyph.Height:
                    Person(0.34f, 0.95f);
                    Line(0.07f, false, 0.84f, 0.16f, 0.84f, 0.84f);
                    Fill(w, 0.84f, 0.02f, 0.97f, 0.22f, 0.71f, 0.22f);
                    Fill(w, 0.84f, 0.98f, 0.97f, 0.78f, 0.71f, 0.78f);
                    break;
                case Glyph.Reset:
                    Person(0.5f, 0.55f);
                    Arc(0.5f, 0.5f, 0.41f, 0.08f, -40f, 250f);
                    Fill(w, 0.2f, 0.02f, 0.48f, 0.1f, 0.28f, 0.3f);
                    break;
                case Glyph.Release:
                    Line(0.09f, false, 0.12f, 0.14f, 0.3f, 0.32f, 0.3f, 0.6f, 0.46f, 0.88f);
                    Dot(0.12f, 0.14f, 0.09f, w);
                    Dot(0.3f, 0.46f, 0.08f, w);
                    Dot(0.46f, 0.88f, 0.09f, w);
                    Line(0.07f, false, 0.58f, 0.3f, 0.82f, 0.14f);
                    Line(0.07f, false, 0.62f, 0.5f, 0.92f, 0.5f);
                    Line(0.07f, false, 0.62f, 0.7f, 0.84f, 0.84f);
                    break;
                case Glyph.Chat:
                    Line(0.08f, true, 0.06f, 0.18f, 0.94f, 0.18f, 0.94f, 0.7f, 0.46f, 0.7f, 0.28f, 0.9f, 0.28f, 0.7f, 0.06f, 0.7f);
                    for (var i = 0; i < 3; i++) Dot(0.29f + i * 0.21f, 0.44f, 0.06f, w);
                    break;
                case Glyph.Mic:
                    Line(0.26f, false, 0.5f, 0.2f, 0.5f, 0.46f);
                    Arc(0.5f, 0.46f, 0.27f, 0.07f, 0f, 180f);
                    Line(0.07f, false, 0.5f, 0.74f, 0.5f, 0.94f);
                    Line(0.07f, false, 0.32f, 0.94f, 0.68f, 0.94f);
                    break;
                case Glyph.Mirror:
                    Line(0.08f, true, 0.16f, 0.06f, 0.84f, 0.06f, 0.84f, 0.94f, 0.16f, 0.94f);
                    Line(0.07f, false, 0.34f, 0.46f, 0.6f, 0.2f);
                    Line(0.07f, false, 0.34f, 0.74f, 0.68f, 0.4f);
                    break;
                case Glyph.Face:
                    Line(0.08f, true, 0.06f, 0.06f, 0.94f, 0.06f, 0.94f, 0.94f, 0.06f, 0.94f);
                    Dot(0.5f, 0.4f, 0.17f, w);
                    Fill(w, 0.2f, 0.9f, 0.32f, 0.66f, 0.68f, 0.66f, 0.8f, 0.9f);
                    break;
                case Glyph.Close:
                    Line(0.16f, false, 0.14f, 0.14f, 0.86f, 0.86f);
                    Line(0.16f, false, 0.86f, 0.14f, 0.14f, 0.86f);
                    break;
                case Glyph.Osc:
                    Line(0.07f, true, 0.03f, 0.16f, 0.97f, 0.16f, 0.97f, 0.84f, 0.03f, 0.84f);
                    Line(0.07f, true, 0.15f, 0.36f, 0.33f, 0.36f, 0.33f, 0.64f, 0.15f, 0.64f);
                    Line(0.07f, false, 0.59f, 0.36f, 0.43f, 0.36f, 0.43f, 0.5f, 0.59f, 0.5f, 0.59f, 0.64f, 0.43f, 0.64f);
                    Line(0.07f, false, 0.85f, 0.36f, 0.69f, 0.36f, 0.69f, 0.64f, 0.85f, 0.64f);
                    break;
                case Glyph.Nameplate:
                    Line(0.07f, true, 0.06f, 0.1f, 0.94f, 0.1f, 0.94f, 0.34f, 0.06f, 0.34f);
                    Line(0.06f, false, 0.26f, 0.22f, 0.74f, 0.22f);
                    Dot(0.5f, 0.58f, 0.13f, w);
                    Fill(w, 0.22f, 0.96f, 0.34f, 0.76f, 0.66f, 0.76f, 0.78f, 0.96f);
                    break;
                case Glyph.Wheel:
                    Arc(0.5f, 0.5f, 0.33f, 0.24f, 0f, 360f);
                    _color = hole;
                    for (var i = 0; i < 4; i++) {
                        float a = (45f + i * 90f) * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a);
                        Line(0.05f, false, 0.5f + s * 0.2f, 0.5f + c * 0.2f, 0.5f + s * 0.46f, 0.5f + c * 0.46f);
                    }
                    _color = w;
                    Dot(0.5f, 0.5f, 0.1f, w);
                    break;
                case Glyph.Volume:
                    Fill(w, 0.06f, 0.36f, 0.24f, 0.36f, 0.48f, 0.14f, 0.48f, 0.86f, 0.24f, 0.64f, 0.06f, 0.64f);
                    Arc(0.5f, 0.5f, 0.17f, 0.07f, -50f, 50f);
                    Arc(0.5f, 0.5f, 0.36f, 0.07f, -50f, 50f);
                    break;
                case Glyph.Heart:
                    _p.BeginPath();
                    _p.fillColor = w;
                    _p.MoveTo(At(0.5f, 0.9f));
                    _p.BezierCurveTo(At(0.2f, 0.68f), At(0.04f, 0.5f), At(0.04f, 0.32f));
                    _p.BezierCurveTo(At(0.04f, 0.04f), At(0.38f, 0.02f), At(0.5f, 0.26f));
                    _p.BezierCurveTo(At(0.62f, 0.02f), At(0.96f, 0.04f), At(0.96f, 0.32f));
                    _p.BezierCurveTo(At(0.96f, 0.5f), At(0.8f, 0.68f), At(0.5f, 0.9f));
                    _p.ClosePath();
                    _p.Fill();
                    break;
                case Glyph.Hand:
                    Line(0.3f, false, 0.46f, 0.62f, 0.54f, 0.72f);
                    for (var i = 0; i < 4; i++) Line(0.1f, false, 0.3f + i * 0.13f, 0.56f, 0.26f + i * 0.155f, 0.16f + Mathf.Abs(i - 1.4f) * 0.06f);
                    Line(0.11f, false, 0.66f, 0.72f, 0.88f, 0.5f);
                    break;
                case Glyph.Size:
                    Line(0.08f, false, 0.28f, 0.28f, 0.72f, 0.72f);
                    Fill(w, 0.08f, 0.08f, 0.42f, 0.12f, 0.12f, 0.42f);
                    Fill(w, 0.92f, 0.92f, 0.58f, 0.88f, 0.88f, 0.58f);
                    break;
                case Glyph.Opacity:
                    Arc(0.5f, 0.5f, 0.4f, 0.07f, 0f, 360f);
                    _p.BeginPath();
                    _p.fillColor = w;
                    _p.Arc(At(0.5f, 0.5f), 0.4f * _r.width, -90f, 90f);
                    _p.ClosePath();
                    _p.Fill();
                    break;
                case Glyph.Afk:
                    Line(0.08f, true, 0.04f, 0.2f, 0.96f, 0.2f, 0.96f, 0.8f, 0.04f, 0.8f);
                    Line(0.08f, false, 0.36f, 0.36f, 0.64f, 0.64f);
                    Line(0.08f, false, 0.64f, 0.36f, 0.36f, 0.64f);
                    break;
                case Glyph.Camera:
                    Line(0.08f, true, 0.06f, 0.28f, 0.94f, 0.28f, 0.94f, 0.84f, 0.06f, 0.84f);
                    Fill(w, 0.34f, 0.28f, 0.4f, 0.14f, 0.6f, 0.14f, 0.66f, 0.28f);
                    Arc(0.5f, 0.56f, 0.16f, 0.08f, 0f, 360f);
                    break;
                case Glyph.Looks:
                    Line(0.08f, false, 0.4f, 0.24f, 0.42f, 0.12f, 0.54f, 0.1f, 0.6f, 0.2f, 0.52f, 0.3f, 0.5f, 0.42f);
                    Line(0.09f, true, 0.5f, 0.44f, 0.95f, 0.76f, 0.9f, 0.86f, 0.1f, 0.86f, 0.05f, 0.76f);
                    break;
                // Painéis da tela
                case Glyph.Bars:
                    for (var i = 0; i < 3; i++) Line(0.1f, false, 0.12f, 0.2f + i * 0.3f, 0.88f, 0.2f + i * 0.3f);
                    break;
                case Glyph.Ring:
                    Dot(0.5f, 0.5f, 0.44f, w);
                    _color = hole;
                    Arc(0.5f, 0.5f, 0.15f, 0.08f, 0f, 360f);
                    _color = w;
                    break;
                case Glyph.Cursor:
                    Fill(w, 0.12f, 0.06f, 0.94f, 0.42f, 0.56f, 0.54f, 0.4f, 0.92f);
                    break;
                case Glyph.Bubble:
                    Fill(w, 0.06f, 0.12f, 0.94f, 0.12f, 0.94f, 0.72f, 0.46f, 0.72f, 0.28f, 0.94f, 0.28f, 0.72f, 0.06f, 0.72f);
                    _color = hole;
                    Line(0.07f, false, 0.22f, 0.32f, 0.78f, 0.32f);
                    Line(0.07f, false, 0.22f, 0.52f, 0.62f, 0.52f);
                    _color = w;
                    break;
                case Glyph.FaceScan:
                    for (var i = 0; i < 4; i++) {
                        float x = i % 2 == 0 ? 0.08f : 0.92f, y = i < 2 ? 0.08f : 0.92f, dx = x < 0.5f ? 0.2f : -0.2f, dy = y < 0.5f ? 0.2f : -0.2f;
                        Line(0.075f, false, x, y + dy, x, y, x + dx, y);
                    }
                    Arc(0.5f, 0.5f, 0.3f, 0.075f, 0f, 360f);
                    Dot(0.4f, 0.44f, 0.045f, w);
                    Dot(0.6f, 0.44f, 0.045f, w);
                    Arc(0.5f, 0.52f, 0.14f, 0.06f, 25f, 155f);
                    break;
                case Glyph.View:
                    Dot(0.5f, 0.14f, 0.11f, w);
                    Line(0.16f, false, 0.5f, 0.36f, 0.5f, 0.66f);
                    Line(0.08f, false, 0.12f, 0.8f, 0.3f, 0.92f, 0.7f, 0.92f, 0.88f, 0.8f);
                    break;
                case Glyph.Mouse:
                    // Corpo em duas peças, com a roda na segunda cor.
                    var dark = new Color(0.12f, 0.13f, 0.18f);
                    Shape(w, 0.2f, 0.42f, 0.17f, 0.04f, 0.83f, 0.04f);
                    Shape(new Color(w.r * 0.82f, w.g * 0.82f, w.b * 0.82f, w.a), 0.28f, 0.46f, 0.83f, 0.97f, 0.17f, 0.97f);
                    _color = dark;
                    Line(0.04f, false, 0.5f, 0.05f, 0.5f, 0.42f);
                    Line(0.2f, false, 0.5f, 0.18f, 0.5f, 0.29f);
                    _color = _accent;
                    Line(0.13f, false, 0.5f, 0.18f, 0.5f, 0.29f);
                    _color = w;
                    break;
                case Glyph.Wave:
                    // Mão direita acenando; a esquerda é esta espelhada.
                    Line(0.26f, true, 0.3f, 0.7f, 0.42f, 0.58f, 0.5f, 0.66f, 0.38f, 0.8f);
                    Line(0.16f, false, 0.3f, 0.9f, 0.4f, 0.8f);
                    Line(0.1f, false, 0.33f, 0.5f, 0.575f, 0.255f);
                    Line(0.1f, false, 0.41f, 0.56f, 0.69f, 0.28f);
                    Line(0.1f, false, 0.49f, 0.63f, 0.765f, 0.355f);
                    Line(0.1f, false, 0.55f, 0.71f, 0.775f, 0.485f);
                    Line(0.1f, false, 0.25f, 0.66f, 0.15f, 0.54f, 0.07f, 0.55f);
                    Arc(0.7f, 0.5f, 0.4f, 0.04f, 222f, 264f);
                    Arc(0.7f, 0.5f, 0.48f, 0.04f, 222f, 264f);
                    Arc(0.5f, 0.42f, 0.4f, 0.04f, 4f, 46f);
                    Arc(0.5f, 0.42f, 0.48f, 0.04f, 4f, 46f);
                    break;
                case Glyph.Arrow:
                    Fill(w, 0f, 0.3f, 0.48f, 0.3f, 0.48f, 0.02f, 1f, 0.5f, 0.48f, 0.98f, 0.48f, 0.7f, 0f, 0.7f);
                    break;
                // Selos dos itens
                case Glyph.Play:
                    Line(0.16f, true, 0.24f, 0.14f, 0.84f, 0.5f, 0.24f, 0.86f);
                    break;
                case Glyph.Turn:
                    Arc(0.5f, 0.52f, 0.34f, 0.13f, -20f, 250f);
                    Fill(w, 0.62f, 0.4f, 1f, 0.4f, 0.86f, 0.06f);
                    break;
                case Glyph.Move:
                    Line(0.1f, false, 0.5f, 0.2f, 0.5f, 0.8f);
                    Line(0.1f, false, 0.2f, 0.5f, 0.8f, 0.5f);
                    Fill(w, 0.5f, 0f, 0.68f, 0.24f, 0.32f, 0.24f);
                    Fill(w, 0.5f, 1f, 0.68f, 0.76f, 0.32f, 0.76f);
                    Fill(w, 0f, 0.5f, 0.24f, 0.32f, 0.24f, 0.68f);
                    Fill(w, 1f, 0.5f, 0.76f, 0.32f, 0.76f, 0.68f);
                    break;
                case Glyph.Clip:
                    Line(0.07f, true, 0.08f, 0.16f, 0.92f, 0.16f, 0.92f, 0.84f, 0.08f, 0.84f);
                    for (var i = 0; i < 4; i++) {
                        Dot(0.2f + i * 0.2f, 0.29f, 0.04f, w);
                        Dot(0.2f + i * 0.2f, 0.71f, 0.04f, w);
                    }
                    Fill(w, 0.41f, 0.37f, 0.41f, 0.63f, 0.63f, 0.5f);
                    break;
                case Glyph.Pause:
                    Fill(w, 0.2f, 0.12f, 0.42f, 0.12f, 0.42f, 0.88f, 0.2f, 0.88f);
                    Fill(w, 0.58f, 0.12f, 0.8f, 0.12f, 0.8f, 0.88f, 0.58f, 0.88f);
                    break;
                case Glyph.Stop:
                    Fill(w, 0.17f, 0.17f, 0.83f, 0.17f, 0.83f, 0.83f, 0.17f, 0.83f);
                    break;
                case Glyph.Loop:
                    Arc(0.5f, 0.5f, 0.34f, 0.11f, 200f, 330f);
                    Arc(0.5f, 0.5f, 0.34f, 0.11f, 20f, 150f);
                    Fill(w, 0.72f, 0.46f, 1f, 0.42f, 0.88f, 0.18f);
                    Fill(w, 0.28f, 0.54f, 0f, 0.58f, 0.12f, 0.82f);
                    break;
                case Glyph.Folder:
                    Fill(w, 0.06f, 0.18f, 0.4f, 0.18f, 0.5f, 0.3f, 0.94f, 0.3f, 0.94f, 0.4f, 0.06f, 0.4f);
                    Fill(w, 0.06f, 0.46f, 0.94f, 0.46f, 0.94f, 0.86f, 0.06f, 0.86f);
                    break;
                default:
                    DrawPhoto(w, hole);
                    break;
            }
            if (!_slash) return;
            _color = hole;
            Line(0.14f, false, 0.08f, 0.94f, 0.92f, 0.06f);
            _color = Red;
            Line(0.07f, false, 0.08f, 0.94f, 0.92f, 0.06f);
            _color = w;
        }
    }
}
