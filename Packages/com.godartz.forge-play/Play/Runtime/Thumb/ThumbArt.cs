using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Um pedaço de desenho: contornos fechados cheios, ou traços, numa das duas cores da peça.</summary>
    internal struct ThumbInk {
        public List<Vector2[]> lines;
        /// <summary>0 é a cor principal, 1 a segunda, 2 preto e 3 branco.</summary>
        public int paint;
        /// <summary>Largura do traço; 0 é cheio.</summary>
        public float width;
        public float alpha;
        /// <summary>O traço não volta ao começo.</summary>
        public bool open;
        /// <summary>Some aos poucos: 1 para cima, 2 para a direita, 3 para a esquerda, 4 para baixo.</summary>
        public int fade;
    }

    /// <summary>
    /// Os desenhos do editor de thumbnail, todos feitos por conta: nenhuma imagem de fora, e nítidos em qualquer tamanho.
    /// </summary>
    internal static partial class ThumbArt {
        public const float Wide = 1600f, High = 1200f;

        public static readonly string[] Frames = { "Linha", "Dupla", "Cantos", "Arredondada", "Instantânea", "Cyber", "Neon", "Filme", "Fofa", "Diagonal", "Pixel", "Arco", "Janela", "Barras pretas", "Porta-retrato", "Quadrinho" };
        /// <summary>Nas molduras de Janela em diante, quanto da largura e da altura fica fora do vão; e o pé do Porta-retrato.</summary>
        internal const float Sill = 0.125f, HeldFoot = 150f;

        /// <summary>O vão da moldura, onde se clica na foto e não nela. Null: as que são só uma linha na beirada.</summary>
        internal static Rect? Hole(int style, float w, float h, float s) =>
            style == 14 ? new Rect(46f * s, 46f * s, w - 92f * s, h - (46f + HeldFoot) * s) : style == 13 ? new Rect(-w, h * Sill, w * 3f, h * (1f - Sill * 2f)) : style == 12 || style == 15 ? new Rect(w * Sill, h * Sill, w * (1f - Sill * 2f), h * (1f - Sill * 2f)) : (Rect?)null;
        public static readonly string[] Bands = { "Faixa", "Inclinada", "Fita", "Fumê baixo", "Fumê alto", "Fumê esq.", "Fumê dir.", "Caixa", "Rasgada", "Setas", "Pincel", "Etiqueta" };
        public static readonly string[] Shapes = { "Círculo", "Anel", "Quadrado", "Triângulo", "Losango", "Hexágono", "Estrela", "Coração", "Raio", "Lua", "Cruz", "Linha" };
        public static readonly string[] Stickers = { "Brilho", "Brilhos", "Corações", "Pata", "Coroa", "Nuvem", "Fogo", "Nota", "Flor", "Balão", "Lacre", "Caveira" };
        public static readonly string[] Marks = { "Seta", "Seta curva", "Círculo à mão", "Sublinhado", "Errado", "Certo", "Mira", "Marca-texto", "Colchetes", "Ação" };

        public static string[] Names(ThumbKind kind) => kind == ThumbKind.Frame ? Frames : kind == ThumbKind.Band ? Bands : kind == ThumbKind.Shape ? Shapes : kind == ThumbKind.Sticker ? Stickers : kind == ThumbKind.Face ? ThumbFaces.Names : kind == ThumbKind.Picture ? Pictures : Marks;
        private static readonly string[] Pictures = { "Imagem" };

        /// <summary>O tamanho de uma peça nova, em unidades da foto de 1600 × 1200.</summary>
        public static Vector2 SizeOf(ThumbPiece p) => p.kind == ThumbKind.Picture ? ThumbPictures.SizeOf(p.id) : SizeOf(p.kind, p.style);

        public static Vector2 SizeOf(ThumbKind kind, int style) {
            switch (kind) {
                case ThumbKind.Face: return new Vector2(ThumbFaces.Of(style).wide, ThumbFaces.Of(style).tall);
                case ThumbKind.Frame: return new Vector2(Wide, High);
                case ThumbKind.Band: return style == 3 || style == 4 ? new Vector2(Wide, 520f) : style == 5 || style == 6 ? new Vector2(640f, High) : style == 7 ? new Vector2(720f, 260f) : style == 9 ? new Vector2(520f, 120f) : style == 11 ? new Vector2(760f, 200f) : new Vector2(1000f, 170f);
                case ThumbKind.Shape: return style == 11 ? new Vector2(700f, 24f) : new Vector2(300f, 300f);
                case ThumbKind.Sticker: return new Vector2(240f, 240f);
                case ThumbKind.Mark: return style == 0 ? new Vector2(420f, 170f) : style == 3 ? new Vector2(620f, 70f) : style == 7 ? new Vector2(620f, 130f) : style == 9 ? new Vector2(Wide, High) : new Vector2(320f, 320f);
                default: return new Vector2(300f, 100f);
            }
        }

        // Peças para desenhar -----------------------------------------------------------------

        private const float Tau = Mathf.PI * 2f;

        private static Vector2[] P(float w, float h, params float[] xy) {
            var all = new Vector2[xy.Length / 2];
            for (var i = 0; i < all.Length; i++) all[i] = new Vector2(xy[i * 2] * w, xy[i * 2 + 1] * h);
            return all;
        }

        private static Vector2[] Curve(int n, Func<float, Vector2> at, bool closed = true) => Enumerable.Range(0, closed ? n : n + 1).Select(i => at(i / (float)n)).ToArray();
        private static Vector2[] Oval(float x, float y, float rx, float ry, int n = 48) => Curve(n, t => new Vector2(x + Mathf.Cos(t * Tau) * rx, y + Mathf.Sin(t * Tau) * ry));
        private static Vector2[] Box(float x, float y, float w, float h) => new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) };

        private static Vector2[] Soft(float x, float y, float w, float h, float r) {
            r = Mathf.Min(r, Mathf.Min(w, h) * 0.5f);
            var all = new List<Vector2>();
            for (var c = 0; c < 4; c++) {
                var o = new Vector2(c == 0 || c == 3 ? x + w - r : x + r, c < 2 ? y + h - r : y + r);
                for (var i = 0; i <= 8; i++) { var a = (c + i / 8f) * Mathf.PI * 0.5f; all.Add(o + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
            }
            return all.ToArray();
        }

        /// <summary>Pontas em volta de um centro, alternando dois raios.</summary>
        private static Vector2[] Star(float x, float y, float rx, float ry, int points, float inner, float turn = -0.25f) =>
            Curve(points * 2, t => { var r = Mathf.RoundToInt(t * points * 2) % 2 == 0 ? 1f : inner; return new Vector2(x + Mathf.Cos((t + turn) * Tau) * rx * r, y + Mathf.Sin((t + turn) * Tau) * ry * r); });

        private static Vector2[] Heart(float x, float y, float rx, float ry) => Curve(56, t => {
            var a = t * Tau;
            return new Vector2(x + rx * Mathf.Pow(Mathf.Sin(a), 3f), y - ry * (13f * Mathf.Cos(a) - 5f * Mathf.Cos(2f * a) - 2f * Mathf.Cos(3f * a) - Mathf.Cos(4f * a) + 2.5f) / 15f);
        });

        /// <summary>Quatro pontas de lados curvos.</summary>
        private static Vector2[] Spark(float x, float y, float rx, float ry) => Curve(64, t => {
            float a = t * Tau, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(x + rx * c * c * c, y + ry * s * s * s);
        });

        private static ThumbInk Fill(int paint, params Vector2[][] lines) => new ThumbInk { lines = lines.ToList(), paint = paint, alpha = 1f };
        private static ThumbInk Line(int paint, float width, params Vector2[][] lines) => new ThumbInk { lines = lines.ToList(), paint = paint, width = width, alpha = 1f };
        private static ThumbInk Path(int paint, float width, params Vector2[][] lines) => new ThumbInk { lines = lines.ToList(), paint = paint, width = width, alpha = 1f, open = true };

        // Catálogo ----------------------------------------------------------------------------

        /// <param name="thick">Só as molduras usam: a grossura delas.</param>
        public static List<ThumbInk> Make(ThumbKind kind, int style, float w, float h, float thick) {
            switch (kind) {
                case ThumbKind.Frame: return Frame(style, w, h, thick);
                case ThumbKind.Band: return Band(style, w, h);
                case ThumbKind.Shape: return Shape(style, w, h);
                case ThumbKind.Sticker: return Sticker(style, w, h);
                case ThumbKind.Face: return Face(style, w, h);
                case ThumbKind.Picture: return new List<ThumbInk>();
                default: return Mark(style, w, h);
            }
        }

        private static List<ThumbInk> Frame(int style, float w, float h, float s) {
            var all = new List<ThumbInk>();
            var outer = Box(0f, 0f, w, h);
            switch (style) {
                case 0: all.Add(Line(0, 14f * s, Box(44f, 44f, w - 88f, h - 88f))); break;
                case 1:
                    all.Add(Line(0, 16f * s, Box(34f, 34f, w - 68f, h - 68f)));
                    all.Add(Line(1, 5f * s, Box(62f + 8f * s, 62f + 8f * s, w - 124f - 16f * s, h - 124f - 16f * s)));
                    break;
                case 2: {
                    float m = 50f, a = 190f;
                    all.Add(Path(0, 18f * s, new[] { new Vector2(m, m + a), new Vector2(m, m), new Vector2(m + a, m) }, new[] { new Vector2(w - m - a, m), new Vector2(w - m, m), new Vector2(w - m, m + a) },
                        new[] { new Vector2(w - m, h - m - a), new Vector2(w - m, h - m), new Vector2(w - m - a, h - m) }, new[] { new Vector2(m + a, h - m), new Vector2(m, h - m), new Vector2(m, h - m - a) }));
                    all.Add(Path(1, 5f * s, new[] { new Vector2(m + a + 40f, m), new Vector2(w - m - a - 40f, m) }, new[] { new Vector2(m + a + 40f, h - m), new Vector2(w - m - a - 40f, h - m) }));
                    break;
                }
                case 3: {
                    var t = 46f * s;
                    all.Add(Fill(0, outer, Soft(t, t, w - t * 2f, h - t * 2f, 90f)));
                    all.Add(Line(1, 6f * s, Soft(t, t, w - t * 2f, h - t * 2f, 90f)));
                    break;
                }
                case 4: {
                    var t = 50f * s;
                    all.Add(Fill(0, outer, Box(t, t, w - t * 2f, h - t * 4.4f)));
                    break;
                }
                case 5: {
                    float m = 40f, c = 120f;
                    var cut = new[] { new Vector2(m + c, m), new Vector2(w - m, m), new Vector2(w - m, h - m - c), new Vector2(w - m - c, h - m), new Vector2(m, h - m), new Vector2(m, m + c) };
                    all.Add(Line(0, 12f * s, cut));
                    all.Add(Fill(1, new[] { new Vector2(m, m), new Vector2(m + c * 0.7f, m), new Vector2(m, m + c * 0.7f) }, new[] { new Vector2(w - m, h - m), new Vector2(w - m - c * 0.7f, h - m), new Vector2(w - m, h - m - c * 0.7f) }));
                    for (var i = 0; i < 6; i++) all.Add(Fill(1, new[] { new Vector2(w - m - 60f - i * 44f, m + 20f), new Vector2(w - m - 34f - i * 44f, m + 20f), new Vector2(w - m - 50f - i * 44f, m + 44f), new Vector2(w - m - 76f - i * 44f, m + 44f) }));
                    all.Add(Path(1, 5f * s, new[] { new Vector2(m + 40f, h - m - 30f), new Vector2(m + 380f, h - m - 30f) }));
                    break;
                }
                case 6: {
                    var line = Soft(58f, 58f, w - 116f, h - 116f, 60f);
                    for (var i = 5; i > 0; i--) { var g = Line(0, (10f + i * 13f) * s, line); g.alpha = 0.1f; all.Add(g); }
                    all.Add(Line(0, 12f * s, line));
                    all.Add(Line(3, 4f * s, line));
                    break;
                }
                case 7: {
                    var t = 104f * s;
                    var film = new List<Vector2[]> { Box(0f, 0f, w, t), Box(0f, h - t, w, t) };
                    for (var i = 0; i < 16; i++) foreach (var y in new[] { t * 0.27f, h - t * 0.73f }) film.Add(Soft(26f + i * 100f, y, 52f, t * 0.46f, 10f));
                    all.Add(Fill(0, film.ToArray()));
                    all.Add(Path(1, 5f * s, new[] { new Vector2(0f, t), new Vector2(w, t) }, new[] { new Vector2(0f, h - t), new Vector2(w, h - t) }));
                    break;
                }
                case 8: {
                    var r = 40f * s;
                    foreach (var (paint, size, inset) in new[] { (0, 1.5f, 0f), (1, 0.62f, 0f) }) {
                        for (var i = 0; i <= 16; i++) all.Add(Fill(paint, Oval(i * w / 16f, inset, r * size, r * size, 24), Oval(i * w / 16f, h - inset, r * size, r * size, 24)));
                        for (var i = 1; i < 12; i++) all.Add(Fill(paint, Oval(inset, i * h / 12f, r * size, r * size, 24), Oval(w - inset, i * h / 12f, r * size, r * size, 24)));
                    }
                    break;
                }
                case 10: {
                    const float m = 36f, c = 34f;
                    // Cada canto desce em três degraus, virados para dentro.
                    var line = new List<Vector2>();
                    for (var k = 0; k < 4; k++) {
                        bool right = k == 1 || k == 2, low = k >= 2;
                        Vector2 At(float x, float y) => new Vector2(right ? w - m - x : m + x, low ? h - m - y : m + y);
                        var steps = new[] { At(0f, c * 3f), At(c, c * 3f), At(c, c * 2f), At(c * 2f, c * 2f), At(c * 2f, c), At(c * 3f, c), At(c * 3f, 0f) };
                        line.AddRange(k % 2 == 0 ? steps : steps.Reverse());
                        all.Add(Fill(1, new[] { At(0f, 0f), At(c, 0f), At(c, c), At(0f, c) }));
                    }
                    all.Add(Line(0, 16f * s, line.ToArray()));
                    break;
                }
                case 11: {
                    var t = 54f * s;
                    var arch = new[] { new Vector2(t, h - t) }.Concat(Curve(48, u => new Vector2(w * 0.5f - Mathf.Cos(u * Mathf.PI) * (w * 0.5f - t), h * 0.42f - Mathf.Sin(u * Mathf.PI) * (h * 0.42f - t)), false)).Concat(new[] { new Vector2(w - t, h - t) }).ToArray();
                    all.Add(Fill(0, outer, arch));
                    all.Add(Line(1, 7f * s, arch));
                    break;
                }
                case 12:
                case 13: {
                    // O preto vai além da folha: o vão pode mudar de lugar e de tamanho sem aparecer a beirada.
                    var o = Hole(style, w, h, s).Value;
                    all.Add(Fill(0, Box(-w * 2f, -h * 2f, w * 5f, h * 5f), Box(o.x, o.y, o.width, o.height)));
                    all.Add(Line(1, 7f * s, Box(o.x, o.y, o.width, o.height)));
                    break;
                }
                case 14: {
                    var o = Hole(style, w, h, s).Value;
                    all.Add(Fill(0, Soft(0f, 0f, w, h, 18f * s), Box(o.x, o.y, o.width, o.height)));
                    all.Add(Line(1, 5f * s, Box(o.x, o.y, o.width, o.height)));
                    break;
                }
                case 15: {
                    var o = Hole(style, w, h, s).Value;
                    float x = o.width * 0.035f, y = o.height * 0.03f;
                    var cut = new[] { new Vector2(o.xMin + x, o.yMin), new Vector2(o.xMax, o.yMin + y), new Vector2(o.xMax - x, o.yMax), new Vector2(o.xMin, o.yMax - y) };
                    all.Add(Fill(0, Box(-w * 2f, -h * 2f, w * 5f, h * 5f), cut));
                    all.Add(Line(1, 16f * s, cut));
                    break;
                }
                default: {
                    float a = 420f * s, b = 330f * s;
                    all.Add(Fill(1, new[] { Vector2.zero, new Vector2(a + 50f, 0f), new Vector2(0f, b + 40f) }, new[] { new Vector2(w, h), new Vector2(w - a - 50f, h), new Vector2(w, h - b - 40f) }));
                    all.Add(Fill(0, new[] { Vector2.zero, new Vector2(a, 0f), new Vector2(0f, b) }, new[] { new Vector2(w, h), new Vector2(w - a, h), new Vector2(w, h - b) }));
                    break;
                }
            }
            return all;
        }

        private static List<ThumbInk> Band(int style, float w, float h) {
            var all = new List<ThumbInk>();
            switch (style) {
                case 0: all.Add(Fill(0, Box(0f, 0f, w, h))); all.Add(Fill(1, Box(0f, 0f, w, h * 0.05f), Box(0f, h * 0.95f, w, h * 0.05f))); break;
                case 1: {
                    var k = h * 0.35f;
                    all.Add(Fill(1, new[] { new Vector2(k * 1.4f, 0f), new Vector2(w, 0f), new Vector2(w - k, h), new Vector2(k * 0.4f, h) }));
                    all.Add(Fill(0, new[] { new Vector2(k, 0f), new Vector2(w - k * 0.6f, 0f), new Vector2(w - k * 1.6f, h), new Vector2(0f, h) }));
                    break;
                }
                case 2: {
                    float e = h * 0.75f, d = h * 0.22f;
                    all.Add(Fill(1, new[] { new Vector2(0f, d), new Vector2(e * 1.4f, d), new Vector2(e * 1.4f, h), new Vector2(0f, h), new Vector2(e * 0.4f, (h + d) * 0.5f) },
                        new[] { new Vector2(w, d), new Vector2(w - e * 1.4f, d), new Vector2(w - e * 1.4f, h), new Vector2(w, h), new Vector2(w - e * 0.4f, (h + d) * 0.5f) }));
                    var fold = Fill(2, new[] { new Vector2(e, h - d), new Vector2(e * 1.4f, h - d), new Vector2(e * 1.4f, h) }, new[] { new Vector2(w - e, h - d), new Vector2(w - e * 1.4f, h - d), new Vector2(w - e * 1.4f, h) });
                    fold.alpha = 0.45f;
                    all.Add(fold);
                    all.Add(Fill(0, Box(e, 0f, w - e * 2f, h - d)));
                    break;
                }
                case 3: case 4: case 5: case 6: { var f = Fill(0, Box(0f, 0f, w, h)); f.fade = style == 3 ? 1 : style == 4 ? 4 : style == 5 ? 2 : 3; all.Add(f); break; }
                case 7: all.Add(Fill(0, Soft(0f, 0f, w, h, h * 0.22f))); all.Add(Line(1, h * 0.03f, Soft(h * 0.06f, h * 0.06f, w - h * 0.12f, h * 0.88f, h * 0.17f))); break;
                case 8: {
                    const int n = 26;
                    float Bite(int i) => h * (0.03f + 0.13f * Mathf.Abs(Mathf.Sin(i * 12.9898f) * 43758.5453f % 1f));
                    all.Add(Fill(0, Enumerable.Range(0, n + 1).Select(i => new Vector2(i * w / n, Bite(i))).Concat(Enumerable.Range(0, n + 1).Select(i => new Vector2((n - i) * w / n, h - Bite(i + 40)))).ToArray()));
                    break;
                }
                case 10: {
                    // Pontas de cerdas, cada uma de um tamanho, e falhas de tinta por dentro.
                    const int n = 9;
                    float Hair(int i) => w * (0.015f + 0.075f * Mathf.Abs(Mathf.Sin(i * 78.233f) * 43758.5453f % 1f));
                    var line = new List<Vector2>();
                    for (var i = 0; i <= n; i++) line.Add(new Vector2(w - Hair(i), h * (0.04f + 0.92f * i / n)));
                    for (var i = n; i >= 0; i--) line.Add(new Vector2(Hair(i + 30), h * (0.04f + 0.92f * i / n)));
                    all.Add(Fill(0, line.ToArray()));
                    var dry = Path(1, h * 0.018f, P(w, h, 0.62f, 0.2f, 0.93f, 0.17f), P(w, h, 0.07f, 0.8f, 0.4f, 0.84f), P(w, h, 0.72f, 0.74f, 0.95f, 0.72f));
                    dry.alpha = 0.3f;
                    all.Add(dry);
                    break;
                }
                case 11: {
                    float e = h * 0.5f, m = h * 0.09f;
                    all.Add(Fill(0, new[] { new Vector2(e, 0f), new Vector2(w, 0f), new Vector2(w, h), new Vector2(e, h), new Vector2(0f, h * 0.5f) }, Oval(e * 0.86f, h * 0.5f, h * 0.09f, h * 0.09f, 24)));
                    all.Add(Path(1, h * 0.03f, new[] { new Vector2(e * 1.3f, m), new Vector2(w - m, m), new Vector2(w - m, h - m), new Vector2(e * 1.3f, h - m) }));
                    break;
                }
                default:
                    for (var i = 0; i < 5; i++) {
                        float x = i * w / 5.6f, a = w / 9f, d = h * 0.5f;
                        all.Add(Fill(i % 2, new[] { new Vector2(x, 0f), new Vector2(x + a, 0f), new Vector2(x + a + d, h * 0.5f), new Vector2(x + a, h), new Vector2(x, h), new Vector2(x + d, h * 0.5f) }));
                    }
                    break;
            }
            return all;
        }

        private static List<ThumbInk> Shape(int style, float w, float h) {
            float x = w * 0.5f, y = h * 0.5f;
            switch (style) {
                case 0: return new List<ThumbInk> { Fill(0, Oval(x, y, x, y, 72)) };
                case 1: return new List<ThumbInk> { Line(0, h * 0.09f, Oval(x, y, x * 0.9f, y * 0.9f, 72)) };
                case 2: return new List<ThumbInk> { Fill(0, Soft(0f, 0f, w, h, h * 0.06f)) };
                case 3: return new List<ThumbInk> { Fill(0, P(w, h, 0.5f, 0.06f, 1f, 0.94f, 0f, 0.94f)) };
                case 4: return new List<ThumbInk> { Fill(0, P(w, h, 0.5f, 0f, 1f, 0.5f, 0.5f, 1f, 0f, 0.5f)) };
                case 5: return new List<ThumbInk> { Fill(0, P(w, h, 0.25f, 0.067f, 0.75f, 0.067f, 1f, 0.5f, 0.75f, 0.933f, 0.25f, 0.933f, 0f, 0.5f)) };
                case 6: return new List<ThumbInk> { Fill(0, Star(x, y * 1.06f, x, y, 5, 0.45f)) };
                case 7: return new List<ThumbInk> { Fill(0, Heart(x, y, x * 0.95f, y * 0.9f)) };
                case 8: return new List<ThumbInk> { Fill(0, P(w, h, 0.62f, 0f, 0.14f, 0.58f, 0.46f, 0.58f, 0.34f, 1f, 0.88f, 0.38f, 0.54f, 0.38f)) };
                case 9: return new List<ThumbInk> { Fill(0, Curve(40, t => new Vector2(x + Mathf.Cos((0.12f + t * 0.76f) * Tau) * x * 0.95f, y + Mathf.Sin((0.12f + t * 0.76f) * Tau) * y * 0.95f), false).Concat(Curve(30, t => new Vector2(x * 1.36f + Mathf.Cos((0.8f - t * 0.6f) * Tau) * x * 0.76f, y + Mathf.Sin((0.8f - t * 0.6f) * Tau) * y * 0.76f), false)).ToArray()) };
                case 10: return new List<ThumbInk> { Fill(0, P(w, h, 0.34f, 0f, 0.66f, 0f, 0.66f, 0.34f, 1f, 0.34f, 1f, 0.66f, 0.66f, 0.66f, 0.66f, 1f, 0.34f, 1f, 0.34f, 0.66f, 0f, 0.66f, 0f, 0.34f, 0.34f, 0.34f)) };
                default: return new List<ThumbInk> { Fill(0, Soft(0f, 0f, w, h, h * 0.5f)) };
            }
        }

        private static List<ThumbInk> Sticker(int style, float w, float h) {
            var all = new List<ThumbInk>();
            float x = w * 0.5f, y = h * 0.5f;
            Vector2[] O(float cx, float cy, float rx, float ry) => Oval(cx * w, cy * h, rx * w, ry * h);
            switch (style) {
                case 0: all.Add(Fill(0, Spark(x, y, x, y))); all.Add(Fill(1, Spark(x, y, x * 0.42f, y * 0.42f))); break;
                case 1: all.Add(Fill(0, Spark(w * 0.38f, h * 0.58f, w * 0.38f, h * 0.42f))); all.Add(Fill(1, Spark(w * 0.8f, h * 0.24f, w * 0.2f, h * 0.24f), Spark(w * 0.84f, h * 0.8f, w * 0.13f, h * 0.15f))); break;
                case 2: all.Add(Fill(1, Heart(w * 0.7f, h * 0.36f, w * 0.29f, h * 0.29f))); all.Add(Fill(0, Heart(w * 0.38f, h * 0.6f, w * 0.38f, h * 0.38f))); break;
                case 3:
                    all.Add(Fill(0, Curve(48, t => { var a = t * Tau; var r = 1f + 0.12f * Mathf.Cos(a * 3f - Mathf.PI * 0.5f); return new Vector2(x + Mathf.Cos(a) * w * 0.28f * r, h * 0.68f + Mathf.Sin(a) * h * 0.24f * r); }), O(0.14f, 0.45f, 0.11f, 0.15f), O(0.36f, 0.2f, 0.115f, 0.17f), O(0.64f, 0.2f, 0.115f, 0.17f), O(0.86f, 0.45f, 0.11f, 0.15f)));
                    all.Add(Fill(1, O(0.5f, 0.71f, 0.15f, 0.12f)));
                    break;
                case 4:
                    all.Add(Fill(0, P(w, h, 0.06f, 0.24f, 0.3f, 0.52f, 0.5f, 0.1f, 0.7f, 0.52f, 0.94f, 0.24f, 0.86f, 0.86f, 0.14f, 0.86f), O(0.06f, 0.22f, 0.06f, 0.06f), O(0.5f, 0.09f, 0.065f, 0.065f), O(0.94f, 0.22f, 0.06f, 0.06f)));
                    all.Add(Fill(1, O(0.5f, 0.67f, 0.07f, 0.08f), O(0.28f, 0.7f, 0.045f, 0.05f), O(0.72f, 0.7f, 0.045f, 0.05f)));
                    break;
                case 5: all.Add(Fill(0, O(0.25f, 0.62f, 0.24f, 0.2f), O(0.5f, 0.46f, 0.28f, 0.27f), O(0.76f, 0.6f, 0.23f, 0.21f), Soft(w * 0.12f, h * 0.55f, w * 0.76f, h * 0.27f, h * 0.13f))); break;
                case 6:
                    all.Add(Fill(0, Flame(w, h, 1f, 0f)));
                    all.Add(Fill(1, Flame(w, h, 0.52f, 0.46f)));
                    break;
                case 7:
                    all.Add(Fill(0, O(0.24f, 0.8f, 0.18f, 0.14f), O(0.76f, 0.7f, 0.18f, 0.14f), P(w, h, 0.34f, 0.8f, 0.34f, 0.2f, 0.94f, 0.08f, 0.94f, 0.7f, 0.86f, 0.7f, 0.86f, 0.3f, 0.42f, 0.39f, 0.42f, 0.8f)));
                    break;
                case 8:
                    for (var i = 0; i < 6; i++) { var a = i * Tau / 6f; all.Add(Fill(0, Oval(x + Mathf.Cos(a) * w * 0.29f, y + Mathf.Sin(a) * h * 0.29f, w * 0.2f, h * 0.2f))); }
                    all.Add(Fill(1, O(0.5f, 0.5f, 0.17f, 0.17f)));
                    break;
                case 9: all.Add(Fill(0, Soft(0f, h * 0.08f, w, h * 0.66f, h * 0.24f), P(w, h, 0.2f, 0.62f, 0.48f, 0.68f, 0.16f, 0.98f))); all.Add(Fill(1, O(0.27f, 0.41f, 0.07f, 0.07f), O(0.5f, 0.41f, 0.07f, 0.07f), O(0.73f, 0.41f, 0.07f, 0.07f))); break;
                case 10: all.Add(Fill(0, Star(x, y, x, y, 14, 0.86f))); all.Add(Line(1, h * 0.025f, O(0.5f, 0.5f, 0.36f, 0.36f))); break;
                default:
                    all.Add(Fill(0, O(0.5f, 0.4f, 0.42f, 0.38f), Soft(w * 0.27f, h * 0.6f, w * 0.46f, h * 0.36f, h * 0.08f)));
                    all.Add(Fill(1, O(0.32f, 0.44f, 0.12f, 0.13f), O(0.68f, 0.44f, 0.12f, 0.13f), P(w, h, 0.5f, 0.56f, 0.56f, 0.67f, 0.44f, 0.67f), Box(w * 0.4f, h * 0.8f, w * 0.035f, h * 0.16f), Box(w * 0.565f, h * 0.8f, w * 0.035f, h * 0.16f)));
                    break;
            }
            return all;
        }

        private static Vector2[] Flame(float w, float h, float size, float drop) {
            var line = new[] { 0.52f, 0f, 0.62f, 0.2f, 0.84f, 0.42f, 0.9f, 0.68f, 0.76f, 0.92f, 0.5f, 1f, 0.24f, 0.92f, 0.1f, 0.68f, 0.18f, 0.44f, 0.3f, 0.3f, 0.36f, 0.46f, 0.48f, 0.28f };
            var n = line.Length / 2;
            Vector2 K(int i) => new Vector2(line[(i % n + n) % n * 2], line[(i % n + n) % n * 2 + 1]);
            return Curve(n * 6, t => {
                var f = t * n;
                var i = Mathf.FloorToInt(f);
                var u = f - i;
                Vector2 a = K(i - 1), b = K(i), c = K(i + 1), d = K(i + 2);
                var p = 0.5f * (2f * b + (c - a) * u + (2f * a - 5f * b + 4f * c - d) * u * u + (3f * b - a - 3f * c + d) * u * u * u);
                return new Vector2((0.5f + (p.x - 0.5f) * size) * w, (drop + p.y * (1f - drop) * 0.98f) * h);
            });
        }

        private static List<ThumbInk> Mark(int style, float w, float h) {
            var all = new List<ThumbInk>();
            float x = w * 0.5f, y = h * 0.5f;
            switch (style) {
                case 0: all.Add(Fill(0, P(w, h, 0f, 0.32f, 0.6f, 0.32f, 0.6f, 0f, 1f, 0.5f, 0.6f, 1f, 0.6f, 0.68f, 0f, 0.68f))); break;
                case 1:
                    all.Add(Path(0, h * 0.07f, Curve(24, t => new Vector2(w * (0.06f + 0.76f * t), h * (0.9f - 0.72f * Mathf.Sin(t * Mathf.PI * 0.5f))), false)));
                    all.Add(Path(0, h * 0.07f, P(w, h, 0.62f, 0.04f, 0.86f, 0.18f, 0.66f, 0.38f)));
                    break;
                case 2: all.Add(Path(0, h * 0.035f, Curve(80, t => { var a = (t * 2.12f - 0.3f) * Tau; var r = 0.9f + 0.06f * Mathf.Sin(a * 1.7f) - t * 0.05f; return new Vector2(x + Mathf.Cos(a) * x * r, y + Mathf.Sin(a) * y * r); }, false))); break;
                case 3: all.Add(Path(0, h * 0.24f, Curve(30, t => new Vector2(w * (0.02f + 0.96f * t), h * (0.34f + 0.12f * Mathf.Sin(t * 5f))), false))); all.Add(Path(1, h * 0.12f, Curve(30, t => new Vector2(w * (0.1f + 0.74f * t), h * (0.84f + 0.06f * Mathf.Sin(t * 4f + 1f))), false))); break;
                case 4: all.Add(Path(0, h * 0.16f, P(w, h, 0.12f, 0.12f, 0.88f, 0.88f), P(w, h, 0.88f, 0.12f, 0.12f, 0.88f))); break;
                case 5: all.Add(Path(0, h * 0.16f, P(w, h, 0.1f, 0.56f, 0.38f, 0.84f, 0.9f, 0.18f))); break;
                case 6:
                    all.Add(Line(0, h * 0.045f, Oval(x, y, x * 0.72f, y * 0.72f, 60)));
                    all.Add(Path(0, h * 0.045f, P(w, h, 0.5f, 0f, 0.5f, 0.3f), P(w, h, 0.5f, 0.7f, 0.5f, 1f), P(w, h, 0f, 0.5f, 0.3f, 0.5f), P(w, h, 0.7f, 0.5f, 1f, 0.5f)));
                    all.Add(Fill(1, Oval(x, y, w * 0.045f, h * 0.045f, 20)));
                    break;
                case 7: { var f = Fill(0, P(w, h, 0.02f, 0.12f, 0.97f, 0f, 1f, 0.86f, 0f, 1f)); f.alpha = 0.55f; all.Add(f); break; }
                case 8: all.Add(Path(0, h * 0.06f, P(w, h, 0.22f, 0.03f, 0.03f, 0.03f, 0.03f, 0.97f, 0.22f, 0.97f), P(w, h, 0.78f, 0.03f, 0.97f, 0.03f, 0.97f, 0.97f, 0.78f, 0.97f))); break;
                default:
                    for (var i = 0; i < 44; i++) {
                        float a = (i + 0.35f * Mathf.Sin(i * 7f)) * Tau / 44f, d = 0.012f + 0.01f * Mathf.Abs(Mathf.Sin(i * 3.1f)), near = 0.78f + 0.14f * Mathf.Abs(Mathf.Sin(i * 5.3f));
                        Vector2 At(float an, float r) => new Vector2(x + Mathf.Cos(an) * x * r, y + Mathf.Sin(an) * y * r);
                        all.Add(Fill(i % 5 == 0 ? 1 : 0, new[] { At(a, near), At(a - d * Tau, 1.5f), At(a + d * Tau, 1.5f) }));
                    }
                    break;
            }
            return all;
        }

        // Selos: todos genéricos, nenhum é o logotipo de outro criador ----------------------------

        public static List<ThumbInk> Icon(string id, float s) {
            var all = new List<ThumbInk>();
            Vector2[] O(float x, float y, float rx, float ry) => Oval(x * s, y * s, rx * s, ry * s, 36);
            Vector2[] L(params float[] xy) => P(s, s, xy);
            Vector2[] Arc(float x, float y, float r, float from, float to) => Curve(20, t => new Vector2((x + Mathf.Cos((from + (to - from) * t) * Tau) * r) * s, (y + Mathf.Sin((from + (to - from) * t) * Tau) * r) * s), false);
            var line = s * 0.085f;
            switch (id) {
                case "face":
                    all.Add(Path(0, line, L(0.08f, 0.28f, 0.08f, 0.08f, 0.28f, 0.08f), L(0.72f, 0.08f, 0.92f, 0.08f, 0.92f, 0.28f), L(0.92f, 0.72f, 0.92f, 0.92f, 0.72f, 0.92f), L(0.28f, 0.92f, 0.08f, 0.92f, 0.08f, 0.72f), Arc(0.5f, 0.52f, 0.22f, 0.06f, 0.44f)));
                    all.Add(Fill(0, O(0.35f, 0.38f, 0.06f, 0.08f), O(0.65f, 0.38f, 0.06f, 0.08f)));
                    break;
                case "loco": all.Add(Fill(0, O(0.58f, 0.13f, 0.11f, 0.11f))); all.Add(Path(0, line * 1.15f, L(0.52f, 0.32f, 0.44f, 0.6f, 0.62f, 0.74f, 0.58f, 0.95f), L(0.44f, 0.6f, 0.34f, 0.78f, 0.14f, 0.86f), L(0.22f, 0.52f, 0.32f, 0.36f, 0.52f, 0.32f, 0.66f, 0.48f, 0.84f, 0.46f))); break;
                case "sps": all.Add(Line(0, line, O(0.35f, 0.5f, 0.25f, 0.25f), O(0.65f, 0.5f, 0.25f, 0.25f))); break;
                case "bones": all.Add(Path(0, line, Curve(24, t => new Vector2((0.5f + 0.2f * Mathf.Sin(t * 7f) * (0.3f + t)) * s, (0.24f + 0.62f * t) * s), false))); all.Add(Fill(0, O(0.5f, 0.15f, 0.11f, 0.11f), O(0.62f, 0.87f, 0.09f, 0.09f))); break;
                case "quest": all.Add(Line(0, line, Soft(0.06f * s, 0.3f * s, 0.88f * s, 0.44f * s, 0.18f * s))); all.Add(Path(0, line, Arc(0.5f, 0.42f, 0.36f, 0.58f, 0.92f))); all.Add(Fill(0, O(0.33f, 0.51f, 0.07f, 0.07f), O(0.67f, 0.51f, 0.07f, 0.07f))); break;
                case "audio": for (var i = 0; i < 5; i++) { var tall = new[] { 0.34f, 0.7f, 0.96f, 0.58f, 0.3f }[i]; all.Add(Fill(0, Soft((0.06f + i * 0.19f) * s, (0.5f - tall * 0.5f) * s, 0.12f * s, tall * s, 0.06f * s))); } break;
                case "toggle": all.Add(Line(0, line, Soft(0.06f * s, 0.12f * s, 0.88f * s, 0.32f * s, 0.16f * s), Soft(0.06f * s, 0.58f * s, 0.88f * s, 0.32f * s, 0.16f * s))); all.Add(Fill(0, O(0.76f, 0.28f, 0.1f, 0.1f), O(0.24f, 0.74f, 0.1f, 0.1f))); break;
                case "touch": all.Add(Fill(0, O(0.5f, 0.5f, 0.13f, 0.13f))); all.Add(Path(0, line, Arc(0.5f, 0.5f, 0.27f, 0.6f, 0.9f), Arc(0.5f, 0.5f, 0.43f, 0.6f, 0.9f), Arc(0.5f, 0.5f, 0.27f, 0.1f, 0.4f), Arc(0.5f, 0.5f, 0.43f, 0.1f, 0.4f))); break;
                case "color": all.Add(Fill(0, O(0.5f, 0.28f, 0.22f, 0.22f), O(0.28f, 0.68f, 0.22f, 0.22f), O(0.72f, 0.68f, 0.22f, 0.22f))); break;
                case "dance": all.Add(Fill(0, O(0.27f, 0.8f, 0.15f, 0.12f), O(0.76f, 0.7f, 0.15f, 0.12f), L(0.34f, 0.8f, 0.34f, 0.16f, 0.91f, 0.06f, 0.91f, 0.7f, 0.82f, 0.7f, 0.82f, 0.28f, 0.43f, 0.35f, 0.43f, 0.8f))); break;
                case "body": all.Add(Fill(0, O(0.5f, 0.12f, 0.1f, 0.1f), O(0.5f, 0.56f, 0.07f, 0.07f), O(0.12f, 0.36f, 0.07f, 0.07f), O(0.88f, 0.36f, 0.07f, 0.07f), O(0.28f, 0.92f, 0.07f, 0.07f), O(0.72f, 0.92f, 0.07f, 0.07f))); all.Add(Path(0, line * 0.8f, L(0.12f, 0.36f, 0.5f, 0.3f, 0.88f, 0.36f), L(0.5f, 0.2f, 0.5f, 0.56f, 0.28f, 0.92f), L(0.5f, 0.56f, 0.72f, 0.92f))); break;
                case "clothes": all.Add(Line(0, line, L(0.34f, 0.1f, 0.5f, 0.2f, 0.66f, 0.1f, 0.95f, 0.3f, 0.82f, 0.5f, 0.72f, 0.42f, 0.72f, 0.9f, 0.28f, 0.9f, 0.28f, 0.42f, 0.18f, 0.5f, 0.05f, 0.3f))); break;
                case "pc": all.Add(Line(0, line, Soft(0.06f * s, 0.12f * s, 0.88f * s, 0.56f * s, 0.06f * s))); all.Add(Path(0, line, L(0.5f, 0.68f, 0.5f, 0.88f), L(0.28f, 0.9f, 0.72f, 0.9f))); break;
                default: all.Add(Fill(0, Star(0.5f * s, 0.54f * s, 0.48f * s, 0.48f * s, 5, 0.45f))); break;
            }
            return all;
        }

        // Pintar ------------------------------------------------------------------------------

        /// <summary>Todas as tintas de uma peça. Com cor única, serve de sombra ou de contorno, alargada para os lados.</summary>
        public static void Paint(MeshGenerationContext to, List<ThumbInk> inks, Color a, Color b, Color? only = null, float grow = 0f, Vector2 by = default) {
            var p = to.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            foreach (var ink in inks) {
                var color = only ?? (ink.paint == 0 ? a : ink.paint == 1 ? b : ink.paint == 2 ? Color.black : Color.white);
                color.a *= ink.alpha;
                if (ink.fade != 0) {
                    // Um degradê não tem borda: nem sombra nem contorno.
                    if (only == null) Fade(to, ink, color);
                    continue;
                }
                var holes = Holes(ink);
                // Contornos que se cruzam, cheios de uma vez só, deixam frestas. Transparente é junto mesmo, para não escurecer onde se cruzam.
                if (ink.width == 0f && !holes && ink.lines.Count > 1 && color.a > 0.99f) {
                    p.fillColor = p.strokeColor = color;
                    p.lineWidth = grow * 2f;
                    foreach (var line in ink.lines) {
                        p.BeginPath();
                        p.MoveTo(line[0] + by);
                        for (var i = 1; i < line.Length; i++) p.LineTo(line[i] + by);
                        p.ClosePath();
                        p.Fill();
                        if (grow > 0f) p.Stroke();
                    }
                    continue;
                }
                p.BeginPath();
                foreach (var line in ink.lines) {
                    p.MoveTo(line[0] + by);
                    for (var i = 1; i < line.Length; i++) p.LineTo(line[i] + by);
                    if (!ink.open) p.ClosePath();
                }
                if (ink.width == 0f) {
                    p.fillColor = color;
                    p.Fill(holes ? FillRule.OddEven : FillRule.NonZero);
                }
                if (ink.width == 0f && grow <= 0f) continue;
                p.strokeColor = color;
                p.lineWidth = ink.width + grow * 2f;
                p.Stroke();
            }
        }

        /// <summary>O primeiro contorno cerca os outros: eles são furos.</summary>
        private static bool Holes(ThumbInk ink) {
            if (ink.lines.Count < 2) return false;
            var r = Bounds(ink.lines[0]);
            return ink.lines.Skip(1).Any(l => { var o = Bounds(l); return o.xMin > r.xMin && o.xMax < r.xMax && o.yMin > r.yMin && o.yMax < r.yMax; });
        }

        private static Rect Bounds(Vector2[] line) => Rect.MinMaxRect(line.Min(v => v.x), line.Min(v => v.y), line.Max(v => v.x), line.Max(v => v.y));

        /// <summary>Do meio para a beirada, no formato do contorno: cheio até um terço, e some sem linha.</summary>
        private static void Glow(MeshGenerationContext to, Vector2[] line, Vector2 middle, Color color) {
            const int rings = 14;
            var n = line.Length;
            var mesh = to.Allocate(n * rings + 1, n * 3 + n * (rings - 1) * 6);
            mesh.SetNextVertex(new Vertex { position = new Vector3(middle.x, middle.y, Vertex.nearZ), tint = color });
            for (var k = 1; k <= rings; k++) {
                var t = k / (float)rings;
                var c = color;
                c.a *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1f, t));
                foreach (var v in line) { var p = Vector2.Lerp(middle, v, t); mesh.SetNextVertex(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = c }); }
            }
            // O Unity só mostra o lado em que os pontos giram com o relógio.
            var area = 0f;
            for (var i = 0; i < n; i++) { Vector2 a = line[i], b = line[(i + 1) % n]; area += a.x * b.y - b.x * a.y; }
            void Tri(int a, int b, int c) { mesh.SetNextIndex((ushort)a); mesh.SetNextIndex((ushort)(area > 0f ? b : c)); mesh.SetNextIndex((ushort)(area > 0f ? c : b)); }
            for (var i = 0; i < n; i++) {
                var j = (i + 1) % n;
                Tri(0, 1 + i, 1 + j);
                for (var k = 0; k < rings - 1; k++) { int a = 1 + k * n; Tri(a + i, a + n + i, a + j); Tri(a + j, a + n + i, a + n + j); }
            }
        }

        private static void Fade(MeshGenerationContext to, ThumbInk ink, Color color) {
            var r = Bounds(ink.lines[0]);
            if (ink.fade == 5) { Glow(to, ink.lines[0], r.center, color); return; }
            const int steps = 48;
            var mesh = to.Allocate((steps + 1) * 2, steps * 6);
            for (var i = 0; i <= steps; i++) {
                var t = i / (float)steps;
                var c = color;
                // Curva suave: a borda do degradê não aparece.
                c.a *= Mathf.SmoothStep(1f, 0f, t);
                Vector2 q, z;
                if (ink.fade == 1 || ink.fade == 4) {
                    var y = ink.fade == 1 ? Mathf.Lerp(r.yMax, r.yMin, t) : Mathf.Lerp(r.yMin, r.yMax, t);
                    q = new Vector2(ink.fade == 1 ? r.xMin : r.xMax, y);
                    z = new Vector2(ink.fade == 1 ? r.xMax : r.xMin, y);
                } else {
                    var x = ink.fade == 2 ? Mathf.Lerp(r.xMin, r.xMax, t) : Mathf.Lerp(r.xMax, r.xMin, t);
                    q = new Vector2(x, ink.fade == 2 ? r.yMin : r.yMax);
                    z = new Vector2(x, ink.fade == 2 ? r.yMax : r.yMin);
                }
                mesh.SetNextVertex(new Vertex { position = new Vector3(q.x, q.y, Vertex.nearZ), tint = c });
                mesh.SetNextVertex(new Vertex { position = new Vector3(z.x, z.y, Vertex.nearZ), tint = c });
            }
            for (var i = 0; i < steps; i++) {
                var k = i * 2;
                foreach (var n in new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }) mesh.SetNextIndex((ushort)n);
            }
        }
    }
}
