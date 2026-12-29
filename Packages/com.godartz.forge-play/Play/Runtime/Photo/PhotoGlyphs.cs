using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Ícones da câmera de fotos, também desenhados por código.</summary>
    internal sealed partial class MenuGlyph {
        private void DrawPhoto(Color w, Color hole) {
            switch (_kind) {
                case Glyph.Photo:
                    Fill(w, 0.02f, 0.3f, 0.08f, 0.24f, 0.3f, 0.24f, 0.36f, 0.12f, 0.64f, 0.12f, 0.7f, 0.24f, 0.92f, 0.24f, 0.98f, 0.3f, 0.98f, 0.82f, 0.92f, 0.88f, 0.08f, 0.88f, 0.02f, 0.82f);
                    Dot(0.5f, 0.55f, 0.23f, hole);
                    Dot(0.5f, 0.55f, 0.14f, w);
                    break;
                case Glyph.Portrait:
                    Fill(w, 0.42f, 0.12f, 0.86f, 0.6f, 0.6f, 0.88f, 0.16f, 0.4f);
                    Line(0.07f, false, 0.66f, 0.1f, 0.92f, 0.1f, 0.92f, 0.34f);
                    Line(0.07f, false, 0.34f, 0.9f, 0.08f, 0.9f, 0.08f, 0.66f);
                    break;
                case Glyph.Flip:
                    Dot(0.5f, 0.5f, 0.11f, w);
                    Arc(0.5f, 0.5f, 0.36f, 0.08f, 190f, 330f);
                    Arc(0.5f, 0.5f, 0.36f, 0.08f, 10f, 150f);
                    Line(0.08f, false, 0.08f, 0.2f, 0.12f, 0.44f, 0.34f, 0.4f);
                    Line(0.08f, false, 0.92f, 0.8f, 0.88f, 0.56f, 0.66f, 0.6f);
                    break;
                case Glyph.Drop:
                    Fill(w, 0.5f, 0.02f, 0.76f, 0.44f, 0.24f, 0.44f);
                    Dot(0.5f, 0.64f, 0.32f, w);
                    _color = hole;
                    Arc(0.5f, 0.64f, 0.19f, 0.07f, 80f, 170f);
                    _color = w;
                    break;
                case Glyph.Shine:
                    Fill(w, 0.42f, 0.06f, 0.52f, 0.44f, 0.88f, 0.55f, 0.52f, 0.66f, 0.42f, 0.98f, 0.32f, 0.66f, 0f, 0.55f, 0.32f, 0.44f);
                    Fill(w, 0.8f, 0.02f, 0.85f, 0.16f, 0.99f, 0.21f, 0.85f, 0.26f, 0.8f, 0.4f, 0.75f, 0.26f, 0.61f, 0.21f, 0.75f, 0.16f);
                    break;
                case Glyph.Sun:
                    Dot(0.5f, 0.5f, 0.22f, w);
                    for (var i = 0; i < 8; i++) {
                        float a = i * Mathf.PI / 4f, x = Mathf.Cos(a), y = Mathf.Sin(a);
                        Line(0.08f, false, 0.5f + x * 0.34f, 0.5f + y * 0.34f, 0.5f + x * 0.46f, 0.5f + y * 0.46f);
                    }
                    break;
                case Glyph.Magic:
                    Line(0.13f, false, 0.1f, 0.9f, 0.6f, 0.4f);
                    Fill(w, 0.74f, 0.02f, 0.79f, 0.2f, 0.98f, 0.26f, 0.79f, 0.32f, 0.74f, 0.5f, 0.69f, 0.32f, 0.5f, 0.26f, 0.69f, 0.2f);
                    Dot(0.3f, 0.2f, 0.06f, w);
                    Dot(0.86f, 0.72f, 0.06f, w);
                    break;
                case Glyph.Undo:
                    Arc(0.5f, 0.54f, 0.36f, 0.11f, -60f, 200f);
                    Fill(w, 0.1f, 0.2f, 0.54f, 0.02f, 0.5f, 0.42f);
                    break;
                case Glyph.Plus:
                case Glyph.Minus:
                    Line(0.16f, false, 0.12f, 0.5f, 0.88f, 0.5f);
                    if (_kind == Glyph.Plus) Line(0.16f, false, 0.5f, 0.12f, 0.5f, 0.88f);
                    break;
                case Glyph.Left:
                    Line(0.12f, false, 0.62f, 0.12f, 0.38f, 0.5f, 0.62f, 0.88f);
                    break;
                case Glyph.Right:
                    Line(0.12f, false, 0.38f, 0.12f, 0.62f, 0.5f, 0.38f, 0.88f);
                    break;
                case Glyph.Up:
                    Line(0.13f, false, 0.1f, 0.64f, 0.5f, 0.38f, 0.9f, 0.64f);
                    break;
                case Glyph.Check:
                    Line(0.12f, false, 0.12f, 0.54f, 0.38f, 0.8f, 0.88f, 0.22f);
                    break;
                case Glyph.Info:
                    Dot(0.5f, 0.5f, 0.48f, w);
                    Dot(0.5f, 0.27f, 0.07f, hole);
                    _color = hole;
                    Line(0.12f, false, 0.5f, 0.46f, 0.5f, 0.74f);
                    _color = w;
                    break;
                case Glyph.MouseLeft:
                case Glyph.MouseRight:
                case Glyph.MouseMiddle:
                    Line(0.5f, false, 0.5f, 0.34f, 0.5f, 0.68f);
                    if (_kind == Glyph.MouseRight) Fill(Red, 0.53f, 0.09f, 0.66f, 0.13f, 0.75f, 0.26f, 0.75f, 0.44f, 0.53f, 0.44f);
                    if (_kind == Glyph.MouseLeft) Fill(Red, 0.47f, 0.09f, 0.34f, 0.13f, 0.25f, 0.26f, 0.25f, 0.44f, 0.47f, 0.44f);
                    _color = hole;
                    Line(0.035f, false, 0.27f, 0.46f, 0.73f, 0.46f);
                    Line(0.035f, false, 0.5f, 0.12f, 0.5f, 0.46f);
                    _color = Red;
                    if (_kind == Glyph.MouseMiddle) Line(0.16f, false, 0.5f, 0.2f, 0.5f, 0.36f);
                    _color = w;
                    break;
                case Glyph.Timer:
                    // Meia volta cheia e o resto em pontos: o tempo que falta.
                    Arc(0.5f, 0.5f, 0.44f, 0.07f, 95f, 268f);
                    for (var a = -70f; a <= 75f; a += 24f) Dot(0.5f + 0.44f * Mathf.Cos(a * Mathf.Deg2Rad), 0.5f + 0.44f * Mathf.Sin(a * Mathf.Deg2Rad), 0.04f, w);
                    break;
                case Glyph.Globe:
                    Arc(0.5f, 0.5f, 0.43f, 0.08f, 0f, 360f);
                    Fill(w, 0.24f, 0.22f, 0.5f, 0.12f, 0.58f, 0.26f, 0.46f, 0.36f, 0.44f, 0.5f, 0.3f, 0.5f, 0.2f, 0.38f);
                    Fill(w, 0.42f, 0.56f, 0.6f, 0.6f, 0.62f, 0.72f, 0.5f, 0.86f, 0.42f, 0.74f);
                    Fill(w, 0.7f, 0.3f, 0.86f, 0.4f, 0.86f, 0.58f, 0.74f, 0.62f, 0.66f, 0.46f);
                    break;
                case Glyph.Behave:
                    Fill(w, 0.36f, 0.36f, 0.64f, 0.36f, 0.64f, 0.64f, 0.36f, 0.64f);
                    for (var i = 0; i < 4; i++) {
                        float dx = i == 0 ? 1f : i == 1 ? -1f : 0f, dy = i == 2 ? 1f : i == 3 ? -1f : 0f;
                        Line(0.07f, false, 0.5f + dx * 0.22f, 0.5f + dy * 0.22f, 0.5f + dx * 0.36f, 0.5f + dy * 0.36f);
                        Fill(w, 0.5f + dx * 0.5f, 0.5f + dy * 0.5f, 0.5f + dx * 0.34f + dy * 0.12f, 0.5f + dy * 0.34f + dx * 0.12f, 0.5f + dx * 0.34f - dy * 0.12f, 0.5f + dy * 0.34f - dx * 0.12f);
                    }
                    break;
                case Glyph.Aperture:
                    Dot(0.5f, 0.5f, 0.47f, w);
                    _color = hole;
                    var ring = new float[12];
                    for (var i = 0; i < 6; i++) {
                        float a = i * 60f * Mathf.Deg2Rad, b = a + 1.15f;
                        ring[i * 2] = 0.5f + 0.19f * Mathf.Cos(a);
                        ring[i * 2 + 1] = 0.5f + 0.19f * Mathf.Sin(a);
                        Line(0.05f, false, ring[i * 2], ring[i * 2 + 1], 0.5f + 0.43f * Mathf.Cos(b), 0.5f + 0.43f * Mathf.Sin(b));
                    }
                    _color = w;
                    Fill(hole, ring);
                    break;
                case Glyph.Pin:
                    Dot(0.5f, 0.4f, 0.38f, w);
                    Fill(w, 0.2f, 0.62f, 0.8f, 0.62f, 0.5f, 1f);
                    Fill(hole, 0.28f, 0.3f, 0.4f, 0.3f, 0.44f, 0.22f, 0.56f, 0.22f, 0.6f, 0.3f, 0.72f, 0.3f, 0.72f, 0.56f, 0.28f, 0.56f);
                    Dot(0.5f, 0.42f, 0.09f, w);
                    break;
                case Glyph.Mask:
                    Fill(w, 0.06f, 0.06f, 0.62f, 0.06f, 0.62f, 0.4f, 0.4f, 0.4f, 0.4f, 0.62f, 0.06f, 0.62f);
                    for (var i = 0; i < 4; i++) Line(0.04f, false, 0.46f + i * 0.04f, 0.62f - i * 0.0f, 0.62f, 0.46f + i * 0.04f);
                    for (var i = 0; i < 5; i++) {
                        var at = 0.44f + i * 0.125f;
                        Dot(at, 0.94f, 0.035f, w);
                        Dot(0.94f, at, 0.035f, w);
                    }
                    break;
                case Glyph.Dolly:
                    Line(0.08f, false, 0.16f, 0.84f, 0.16f, 0.62f, 0.36f, 0.5f, 0.5f, 0.64f, 0.7f, 0.6f, 0.6f, 0.36f, 0.84f, 0.18f);
                    foreach (var p in new[] { new Vector2(0.16f, 0.84f), new Vector2(0.5f, 0.6f), new Vector2(0.84f, 0.16f) }) {
                        Dot(p.x, p.y, 0.14f, w);
                        Dot(p.x, p.y, 0.06f, hole);
                    }
                    break;
                case Glyph.Lens:
                    Dot(0.5f, 0.5f, 0.47f, w);
                    Dot(0.5f, 0.5f, 0.29f, hole);
                    Dot(0.5f, 0.5f, 0.19f, w);
                    Dot(0.58f, 0.43f, 0.07f, hole);
                    break;
                case Glyph.Filter:
                    Arc(0.36f, 0.5f, 0.28f, 0.07f, 0f, 360f);
                    Dot(0.66f, 0.5f, 0.31f, w);
                    break;
                case Glyph.Stack:
                    Fill(w, 0.02f, 0.06f, 0.66f, 0.06f, 0.66f, 0.76f, 0.02f, 0.76f);
                    Line(0.06f, false, 0.78f, 0.16f, 0.78f, 0.87f, 0.14f, 0.87f);
                    Line(0.06f, false, 0.93f, 0.27f, 0.93f, 0.98f, 0.28f, 0.98f);
                    Dot(0.34f, 0.28f, 0.1f, hole);
                    Fill(hole, 0.16f, 0.68f, 0.2f, 0.46f, 0.48f, 0.46f, 0.52f, 0.68f);
                    break;
                case Glyph.Video:
                    Dot(0.22f, 0.22f, 0.17f, w);
                    Dot(0.54f, 0.2f, 0.2f, w);
                    Fill(w, 0.04f, 0.42f, 0.7f, 0.42f, 0.7f, 0.92f, 0.04f, 0.92f);
                    Fill(w, 0.74f, 0.6f, 0.98f, 0.46f, 0.98f, 0.88f, 0.74f, 0.74f);
                    Dot(0.37f, 0.67f, 0.17f, hole);
                    Fill(w, 0.32f, 0.57f, 0.32f, 0.77f, 0.48f, 0.67f);
                    break;
                case Glyph.Picture:
                    Line(0.06f, false, 0.06f, 0.3f, 0.06f, 0.92f, 0.82f, 0.92f);
                    Line(0.07f, true, 0.2f, 0.12f, 0.95f, 0.12f, 0.95f, 0.76f, 0.2f, 0.76f);
                    Fill(w, 0.24f, 0.72f, 0.44f, 0.4f, 0.56f, 0.56f, 0.68f, 0.44f, 0.91f, 0.72f);
                    Dot(0.74f, 0.28f, 0.06f, w);
                    break;
                case Glyph.Profile:
                    Arc(0.5f, 0.5f, 0.44f, 0.08f, 0f, 360f);
                    Dot(0.5f, 0.38f, 0.16f, w);
                    Fill(w, 0.2f, 0.76f, 0.28f, 0.62f, 0.4f, 0.57f, 0.6f, 0.57f, 0.72f, 0.62f, 0.8f, 0.76f, 0.64f, 0.88f, 0.36f, 0.88f);
                    break;
                case Glyph.Sticker:
                    Fill(w, 0.12f, 0.04f, 0.6f, 0.04f, 0.97f, 0.4f, 0.97f, 0.88f, 0.88f, 0.97f, 0.12f, 0.97f, 0.03f, 0.88f, 0.03f, 0.12f);
                    Fill(hole, 0.6f, 0.04f, 0.97f, 0.4f, 0.7f, 0.4f, 0.6f, 0.3f);
                    Dot(0.33f, 0.5f, 0.05f, hole);
                    Dot(0.6f, 0.5f, 0.05f, hole);
                    _color = hole;
                    Arc(0.465f, 0.58f, 0.16f, 0.06f, 20f, 160f);
                    _color = w;
                    break;
                case Glyph.Print:
                    Fill(w, 0.08f, 0.04f, 0.92f, 0.04f, 0.92f, 0.96f, 0.08f, 0.96f);
                    Fill(hole, 0.18f, 0.14f, 0.82f, 0.14f, 0.82f, 0.74f, 0.18f, 0.74f);
                    Dot(0.5f, 0.32f, 0.1f, w);
                    Fill(w, 0.32f, 0.7f, 0.36f, 0.48f, 0.64f, 0.48f, 0.68f, 0.7f);
                    break;
                case Glyph.Trash:
                    Line(0.09f, false, 0.12f, 0.2f, 0.88f, 0.2f);
                    Line(0.07f, false, 0.38f, 0.18f, 0.4f, 0.07f, 0.6f, 0.07f, 0.62f, 0.18f);
                    Fill(w, 0.18f, 0.31f, 0.82f, 0.31f, 0.78f, 0.97f, 0.22f, 0.97f);
                    _color = hole;
                    for (var i = 0; i < 3; i++) Line(0.06f, false, 0.36f + i * 0.14f, 0.43f, 0.36f + i * 0.14f, 0.85f);
                    _color = w;
                    break;
                case Glyph.SideFlip:
                    for (var i = 0; i < 5; i++) Line(0.04f, false, 0.5f, 0.02f + i * 0.21f, 0.5f, 0.12f + i * 0.21f);
                    Line(0.13f, false, 0.14f, 0.5f, 0.42f, 0.5f);
                    Line(0.13f, false, 0.58f, 0.5f, 0.86f, 0.5f);
                    Fill(w, -0.08f, 0.5f, 0.2f, 0.24f, 0.2f, 0.76f);
                    Fill(w, 1.08f, 0.5f, 0.8f, 0.24f, 0.8f, 0.76f);
                    break;
                case Glyph.Follow:
                    Person(0.28f, 1f);
                    Fill(w, 0.62f, 0.14f, 0.7f, 0.18f, 0.7f, 0.32f, 0.62f, 0.36f);
                    Fill(w, 0.74f, 0.16f, 0.98f, 0.12f, 0.98f, 0.36f, 0.74f, 0.32f);
                    break;
                case Glyph.Corners:
                    foreach (var sx in new[] { -1f, 1f })
                        foreach (var sy in new[] { -1f, 1f })
                            Line(0.08f, false, 0.5f + sx * 0.18f, 0.5f + sy * 0.42f, 0.5f + sx * 0.42f, 0.5f + sy * 0.42f, 0.5f + sx * 0.42f, 0.5f + sy * 0.18f);
                    break;
                case Glyph.Ghost:
                    Dot(0.5f, 0.5f, 0.47f, w);
                    Dot(0.5f, 0.5f, 0.29f, hole);
                    Dot(0.5f, 0.5f, 0.19f, w);
                    _color = hole;
                    for (var i = 0; i < 4; i++) Line(0.05f, false, 0.5f + i * 0.13f, 1f - i * 0.02f, 1f, 0.5f + i * 0.13f);
                    _color = w;
                    break;
                // Modo foto
                case Glyph.Shirt:
                    Fill(w, 0.3f, 0.1f, 0.42f, 0.2f, 0.58f, 0.2f, 0.7f, 0.1f, 0.98f, 0.3f, 0.84f, 0.5f, 0.74f, 0.44f, 0.74f, 0.92f, 0.26f, 0.92f, 0.26f, 0.44f, 0.16f, 0.5f, 0.02f, 0.3f);
                    break;
                case Glyph.Letters:
                    Line(0.13f, false, 0.14f, 0.3f, 0.14f, 0.13f, 0.86f, 0.13f, 0.86f, 0.3f);
                    Line(0.13f, false, 0.5f, 0.13f, 0.5f, 0.88f);
                    Line(0.13f, false, 0.34f, 0.88f, 0.66f, 0.88f);
                    break;
                case Glyph.Palette:
                    Dot(0.5f, 0.5f, 0.47f, w);
                    Dot(0.74f, 0.74f, 0.17f, hole);
                    foreach (var (x, y) in new[] { (0.26f, 0.52f), (0.38f, 0.26f), (0.66f, 0.26f), (0.4f, 0.76f) }) Dot(x, y, 0.09f, hole);
                    break;
                case Glyph.Outline:
                    // Uma estrela com a linha em volta dela.
                    float[] Star(float big, float less) {
                        var xy = new float[20];
                        for (var i = 0; i < 10; i++) {
                            float a = (i * 36f - 90f) * Mathf.Deg2Rad, d = i % 2 == 0 ? big : less;
                            (xy[i * 2], xy[i * 2 + 1]) = (0.5f + Mathf.Cos(a) * d, 0.53f + Mathf.Sin(a) * d);
                        }
                        return xy;
                    }
                    Fill(w, Star(0.27f, 0.12f));
                    Line(0.07f, true, Star(0.5f, 0.27f));
                    break;
                case Glyph.Eye:
                    _p.BeginPath();
                    _p.fillColor = w;
                    _p.MoveTo(At(0.02f, 0.5f));
                    _p.BezierCurveTo(At(0.24f, 0.1f), At(0.76f, 0.1f), At(0.98f, 0.5f));
                    _p.BezierCurveTo(At(0.76f, 0.9f), At(0.24f, 0.9f), At(0.02f, 0.5f));
                    _p.ClosePath();
                    _p.Fill();
                    Dot(0.5f, 0.5f, 0.2f, hole);
                    Dot(0.5f, 0.5f, 0.1f, w);
                    break;
                case Glyph.Lock:
                case Glyph.Unlock:
                    Fill(w, 0.16f, 0.46f, 0.84f, 0.46f, 0.84f, 0.94f, 0.16f, 0.94f);
                    if (_kind == Glyph.Lock) Line(0.1f, false, 0.3f, 0.46f, 0.3f, 0.24f, 0.4f, 0.11f, 0.6f, 0.11f, 0.7f, 0.24f, 0.7f, 0.46f);
                    else Line(0.1f, false, 0.3f, 0.46f, 0.3f, 0.24f, 0.4f, 0.11f, 0.6f, 0.11f, 0.7f, 0.24f);
                    Dot(0.5f, 0.69f, 0.09f, hole);
                    break;
                case Glyph.Grip:
                    for (var i = 0; i < 6; i++) Dot(i % 2 == 0 ? 0.36f : 0.64f, 0.2f + i / 2 * 0.3f, 0.08f, w);
                    break;
                case Glyph.Down:
                    Line(0.13f, false, 0.1f, 0.36f, 0.5f, 0.62f, 0.9f, 0.36f);
                    break;
                case Glyph.Resize:
                    Line(0.08f, true, 0.4f, 0.4f, 0.92f, 0.4f, 0.92f, 0.92f, 0.4f, 0.92f);
                    Line(0.07f, false, 0.46f, 0.14f, 0.86f, 0.14f);
                    Line(0.07f, false, 0.14f, 0.46f, 0.14f, 0.86f);
                    Fill(w, 0.34f, 0.14f, 0.5f, 0.02f, 0.5f, 0.26f);
                    Fill(w, 0.98f, 0.14f, 0.82f, 0.02f, 0.82f, 0.26f);
                    Fill(w, 0.14f, 0.34f, 0.02f, 0.5f, 0.26f, 0.5f);
                    Fill(w, 0.14f, 0.98f, 0.02f, 0.82f, 0.26f, 0.82f);
                    break;
            }
        }
    }
}
