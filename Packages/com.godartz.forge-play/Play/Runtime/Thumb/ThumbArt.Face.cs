using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Os adesivos de rosto. Os macios somem na beirada, e por isso assentam em qualquer cor de pele.</summary>
    internal static partial class ThumbArt {
        /// <summary>Cheio no meio e nada na beirada.</summary>
        private static ThumbInk Glow(int paint, float alpha, Vector2[] line) => new ThumbInk { lines = new List<Vector2[]> { line }, paint = paint, alpha = alpha, fade = 5 };
        private static ThumbInk Thin(ThumbInk ink, float alpha) { ink.alpha = alpha; return ink; }

        private static Vector2[] Bend(Vector2 a, Vector2 b, Vector2 c, int n = 14) => Curve(n, t => Vector2.Lerp(Vector2.Lerp(a, b, t), Vector2.Lerp(b, c, t), t), false);

        /// <summary>Uma gota com a ponta para cima.</summary>
        private static Vector2[] Drop(float x, float y, float rx, float ry) => Curve(48, t => {
            var a = t * Tau;
            return new Vector2(x + rx * Mathf.Sin(a) * Mathf.Pow(Mathf.Sin(a * 0.5f), 1.4f) * 1.18f, y - ry * Mathf.Cos(a));
        });

        private static List<ThumbInk> Face(int style, float w, float h) {
            var all = new List<ThumbInk>();
            float s = Mathf.Min(w, h), x = w * 0.5f, y = h * 0.5f;
            Vector2 V(float u, float v) => new Vector2(u * w, v * h);
            Vector2[] O(float cx, float cy, float rx, float ry) => Oval(cx * w, cy * h, rx * w, ry * h, 36);
            Vector2[] L(params float[] xy) => P(w, h, xy);
            switch (style) {
                case 0: all.Add(Glow(0, 0.85f, O(0.5f, 0.5f, 0.5f, 0.5f))); break;
                case 1:
                    all.Add(Glow(0, 0.75f, O(0.5f, 0.5f, 0.5f, 0.5f)));
                    all.Add(Thin(Path(1, s * 0.075f, L(0.36f, 0.3f, 0.26f, 0.68f), L(0.55f, 0.3f, 0.45f, 0.68f), L(0.74f, 0.3f, 0.64f, 0.68f)), 0.8f));
                    break;
                case 2:
                    all.Add(Glow(0, 1f, Heart(x, y, x, y * 0.95f)));
                    all.Add(Thin(Fill(0, Heart(x, y, x * 0.62f, y * 0.58f)), 0.45f));
                    all.Add(Thin(Fill(1, O(0.34f, 0.36f, 0.06f, 0.05f)), 0.7f));
                    break;
                case 3:
                    all.Add(Glow(0, 0.8f, O(0.5f, 0.5f, 0.5f, 0.5f)));
                    all.Add(Thin(Path(1, s * 0.055f, L(0.24f, 0.34f, 0.205f, 0.68f), L(0.32f, 0.34f, 0.285f, 0.68f), L(0.72f, 0.34f, 0.685f, 0.68f), L(0.8f, 0.34f, 0.765f, 0.68f)), 0.7f));
                    break;
                case 4: {
                    var dots = new[] { (0.12f, 0.5f, 1f), (0.28f, 0.24f, 0.8f), (0.34f, 0.7f, 1.1f), (0.52f, 0.42f, 0.9f), (0.62f, 0.8f, 0.75f), (0.74f, 0.26f, 1f), (0.88f, 0.58f, 0.85f) };
                    all.Add(Thin(Fill(0, dots.Select(d => Oval(d.Item1 * w, d.Item2 * h, s * 0.075f * d.Item3, s * 0.07f * d.Item3, 16)).ToArray()), 0.62f));
                    break;
                }
                case 5:
                    all.Add(Thin(Fill(0, O(0.5f, 0.5f, 0.48f, 0.48f)), 0.78f));
                    all.Add(Thin(Fill(1, O(0.34f, 0.3f, 0.11f, 0.08f)), 0.75f));
                    break;
                case 6:
                    all.Add(Thin(Fill(0, Drop(x, y, x * 0.92f, y)), 0.72f));
                    all.Add(Thin(Line(0, s * 0.07f, Drop(x, y, x * 0.9f, y * 0.96f)), 0.9f));
                    all.Add(Thin(Fill(1, O(0.36f, 0.68f, 0.09f, 0.1f)), 0.95f));
                    break;
                case 7: {
                    var fall = Bend(V(0.3f, 0f), V(0.12f, 0.5f), V(0.06f, 0.86f)).Concat(Bend(V(0.06f, 0.86f), V(0.2f, 1.06f), V(0.38f, 0.92f), 8)).Concat(Bend(V(0.38f, 0.92f), V(0.54f, 1.08f), V(0.68f, 0.9f), 8)).Concat(Bend(V(0.68f, 0.9f), V(0.9f, 1.02f), V(0.94f, 0.82f), 8)).Concat(Bend(V(0.94f, 0.82f), V(0.86f, 0.45f), V(0.7f, 0f))).ToArray();
                    all.Add(Thin(Fill(0, fall), 0.6f));
                    all.Add(Thin(Path(1, s * 0.1f, Bend(V(0.42f, 0.06f), V(0.28f, 0.45f), V(0.26f, 0.76f)), Bend(V(0.62f, 0.2f), V(0.66f, 0.45f), V(0.7f, 0.66f))), 0.75f));
                    break;
                }
                case 8:
                    all.Add(Glow(0, 0.6f, O(0.4f, 0.42f, 0.4f, 0.42f)));
                    all.Add(Fill(0, Spark(w * 0.4f, h * 0.42f, w * 0.4f, h * 0.42f)));
                    all.Add(Fill(1, Spark(w * 0.8f, h * 0.8f, w * 0.18f, h * 0.18f)));
                    break;
                case 9:
                    all.Add(Fill(1, Heart(x, y, x, y * 0.95f)));
                    all.Add(Fill(0, Heart(x, y, x * 0.86f, y * 0.81f)));
                    all.Add(Thin(Fill(3, Oval(w * 0.32f, h * 0.32f, w * 0.1f, h * 0.075f, 20)), 0.9f));
                    break;
                case 10:
                    all.Add(Fill(1, Star(x, y * 1.05f, x, y, 5, 0.52f)));
                    all.Add(Fill(0, Star(x, y * 1.05f, x * 0.82f, y * 0.82f, 5, 0.52f)));
                    all.Add(Thin(Fill(3, Oval(w * 0.41f, h * 0.4f, w * 0.06f, h * 0.06f, 20)), 0.9f));
                    break;
                case 11:
                    all.Add(Fill(1, O(0.5f, 0.5f, 0.48f, 0.48f)));
                    all.Add(Path(0, s * 0.085f, Curve(80, t => new Vector2(x + Mathf.Cos(t * Tau * 2.6f) * x * 0.86f * t, y + Mathf.Sin(t * Tau * 2.6f) * y * 0.86f * t), false)));
                    break;
                case 12:
                    all.Add(Path(1, s * 0.3f, L(0.16f, 0.16f, 0.84f, 0.84f), L(0.84f, 0.16f, 0.16f, 0.84f)));
                    all.Add(Path(0, s * 0.17f, L(0.16f, 0.16f, 0.84f, 0.84f), L(0.84f, 0.16f, 0.16f, 0.84f)));
                    break;
                case 13:
                    all.Add(Fill(1, Drop(x, y, x, y)));
                    all.Add(Fill(0, Drop(x, y * 1.05f, x * 0.8f, y * 0.86f)));
                    all.Add(Thin(Path(3, s * 0.09f, Bend(V(0.3f, 0.6f), V(0.27f, 0.76f), V(0.42f, 0.84f))), 0.95f));
                    break;
                case 14: {
                    var veins = new Vector2[4][];
                    for (var i = 0; i < 4; i++) {
                        float a = i < 2 ? 1f : -1f, b = i % 2 == 0 ? 1f : -1f;
                        veins[i] = Bend(V(0.5f + a * 0.1f, 0.5f + b * 0.45f), V(0.5f + a * 0.12f, 0.5f + b * 0.12f), V(0.5f + a * 0.45f, 0.5f + b * 0.1f));
                    }
                    all.Add(Path(1, s * 0.22f, veins));
                    all.Add(Path(0, s * 0.13f, veins));
                    break;
                }
                case 15: {
                    all.Add(Glow(0, 0.75f, Curve(48, t => new Vector2(x + Mathf.Cos(t * Tau) * x, h * 0.3f + Mathf.Sin(t * Tau) * h * (Mathf.Sin(t * Tau) < 0f ? 0.3f : 0.7f)))));
                    var bars = Enumerable.Range(0, 9).Select(i => { var u = 0.14f + i * 0.09f; return L(u, 0.1f + 0.05f * (i % 2), u, 0.5f + 0.24f * Mathf.Abs(Mathf.Sin(i * 2.3f))); }).ToArray();
                    all.Add(Thin(Path(1, s * 0.035f, bars), 0.7f));
                    break;
                }
                case 16:
                    foreach (var (paint, grow) in new[] { (1, 0.16f), (0, 0f) }) {
                        var body = L(0.2f, 0.04f, 0.8f, 0.04f, 0.64f, 0.64f, 0.36f, 0.64f);
                        var dot = Oval(x, h * 0.85f, s * 0.2f, s * 0.2f, 24);
                        all.Add(Fill(paint, body, dot));
                        if (grow > 0f) all.Add(Line(paint, s * grow, body, dot));
                    }
                    break;
                case 17: {
                    var hook = Curve(24, t => { var a = (0.55f + t * 0.62f) * Tau; return new Vector2(x + Mathf.Cos(a) * w * 0.3f, h * 0.3f + Mathf.Sin(a) * h * 0.21f); }, false).Concat(L(0.5f, 0.52f, 0.5f, 0.66f)).ToArray();
                    var dot = Oval(x, h * 0.87f, s * 0.13f, s * 0.13f, 24);
                    all.Add(Path(1, s * 0.38f, hook)); all.Add(Fill(1, Oval(x, h * 0.87f, s * 0.2f, s * 0.2f, 24)));
                    all.Add(Path(0, s * 0.23f, hook)); all.Add(Fill(0, dot));
                    break;
                }
                case 18: {
                    Vector2[] Z(float cx, float cy, float r) => L(cx - r, cy - r, cx + r, cy - r, cx - r, cy + r, cx + r, cy + r);
                    foreach (var (paint, grow) in new[] { (1, 0.06f), (0, 0f) }) {
                        all.Add(Path(paint, s * (0.05f + grow), Z(0.16f, 0.86f, 0.08f)));
                        all.Add(Path(paint, s * (0.065f + grow), Z(0.42f, 0.6f, 0.12f)));
                        all.Add(Path(paint, s * (0.085f + grow), Z(0.76f, 0.24f, 0.17f)));
                    }
                    break;
                }
                case 19:
                    foreach (var (cx, cy, r, paint) in new[] { (0.2f, 0.84f, 0.12f, 1), (0.46f, 0.55f, 0.18f, 0), (0.72f, 0.22f, 0.25f, 0), (0.86f, 0.62f, 0.1f, 1) }) {
                        all.Add(Fill(paint, Heart(cx * w, cy * h, r * w, r * w * 0.93f)));
                        all.Add(Thin(Fill(3, Oval((cx - r * 0.4f) * w, cy * h - r * w * 0.35f, r * w * 0.16f, r * w * 0.13f, 14)), 0.85f));
                    }
                    break;
                case 20:
                    all.Add(Thin(Line(1, s * 0.05f, O(0.5f, 0.5f, 0.44f, 0.34f)), 0.6f));
                    foreach (var (t, r) in new[] { (0.04f, 0.26f), (0.24f, 0.34f), (0.46f, 0.28f), (0.62f, 0.2f), (0.85f, 0.2f) }) all.Add(Fill(0, Star(x + Mathf.Cos(t * Tau) * w * 0.44f, y + Mathf.Sin(t * Tau) * h * 0.34f, s * r, s * r, 5, 0.48f)));
                    break;
                case 21:
                    foreach (var (paint, grow) in new[] { (1, 0.05f), (0, 0f) }) all.Add(Fill(paint, O(0.18f, 0.6f, 0.12f + grow, 0.16f + grow), O(0.44f, 0.5f, 0.2f + grow, 0.28f + grow), O(0.74f, 0.42f, 0.2f + grow, 0.32f + grow), O(0.66f, 0.72f, 0.15f + grow, 0.18f + grow)));
                    break;
                case 22:
                    foreach (var (paint, grow) in new[] { (1, 0.07f), (0, 0f) }) all.Add(Path(paint, s * (0.1f + grow), L(0.08f, 0.62f, 0.2f, 0.12f), L(0.3f, 0.72f, 0.72f, 0.26f), L(0.4f, 0.92f, 0.92f, 0.8f)));
                    break;
                case 23: all.Add(Path(0, s * 0.055f, Bend(V(0.04f, 0.34f), V(0.5f, 0.12f), V(0.98f, 0.06f)), Bend(V(0.02f, 0.54f), V(0.5f, 0.5f), V(1f, 0.5f)), Bend(V(0.04f, 0.74f), V(0.5f, 0.88f), V(0.98f, 0.96f)))); break;
                case 24:
                    all.Add(Path(1, s * 0.08f, Bend(V(0.08f, 0.6f), V(0.2f, 1.06f), V(0.5f, 0.68f)), Bend(V(0.5f, 0.68f), V(0.8f, 1.06f), V(0.92f, 0.6f)), L(0.5f, 0.4f, 0.5f, 0.68f)));
                    all.Add(Fill(0, Bend(V(0.28f, 0.1f), V(0.5f, -0.02f), V(0.72f, 0.1f)).Concat(Bend(V(0.72f, 0.1f), V(0.68f, 0.4f), V(0.5f, 0.48f))).Concat(Bend(V(0.5f, 0.48f), V(0.32f, 0.4f), V(0.28f, 0.1f))).ToArray()));
                    all.Add(Thin(Fill(3, O(0.4f, 0.17f, 0.06f, 0.05f)), 0.8f));
                    break;
                case 25:
                    foreach (var k in new[] { 1f, -1f }) {
                        Vector2 E(float u, float v) => new Vector2(x + k * u * w, v * h);
                        all.Add(Fill(0, Bend(E(0.16f, 0.72f), E(0.27f, 0.2f), E(0.45f, 0f)).Concat(Bend(E(0.45f, 0f), E(0.52f, 0.5f), E(0.5f, 1f))).ToArray()));
                        all.Add(Fill(1, Bend(E(0.26f, 0.74f), E(0.33f, 0.36f), E(0.43f, 0.22f)).Concat(Bend(E(0.43f, 0.22f), E(0.47f, 0.55f), E(0.45f, 0.88f))).ToArray()));
                    }
                    break;
                case 26:
                    foreach (var k in new[] { 1f, -1f }) {
                        Vector2[] Ear(float rx, float ry, float low) => Curve(40, t => { float a = t * Tau, u = Mathf.Cos(a) * rx * w * (1f - 0.25f * Mathf.Sin(a)), v = Mathf.Sin(a) * ry * h; return new Vector2(x + k * (0.25f * w + u - v * 0.18f), (0.5f + low) * h + v); });
                        all.Add(Fill(0, Ear(0.15f, 0.5f, 0f)));
                        all.Add(Fill(1, Ear(0.08f, 0.38f, 0.02f)));
                    }
                    break;
                case 27:
                    foreach (var k in new[] { 1f, -1f }) {
                        Vector2 E(float u, float v) => new Vector2(x + k * u * w, v * h);
                        all.Add(Fill(0, Bend(E(0.24f, 0.94f), E(0.26f, 0.42f), E(0.47f, 0f)).Concat(Bend(E(0.47f, 0f), E(0.54f, 0.6f), E(0.42f, 1f))).ToArray()));
                        all.Add(Thin(Path(1, s * 0.05f, Bend(E(0.26f, 0.72f), E(0.35f, 0.8f), E(0.46f, 0.74f), 8), Bend(E(0.3f, 0.5f), E(0.38f, 0.56f), E(0.48f, 0.5f), 8)), 0.8f));
                    }
                    break;
                case 28:
                    for (var i = 3; i > 0; i--) all.Add(Thin(Line(0, s * (0.16f + i * 0.13f), O(0.5f, 0.5f, 0.42f, 0.32f)), 0.14f));
                    all.Add(Line(0, s * 0.17f, O(0.5f, 0.5f, 0.42f, 0.32f)));
                    all.Add(Line(1, s * 0.06f, O(0.5f, 0.48f, 0.42f, 0.32f)));
                    break;
                case 29:
                    all.Add(Fill(0, Soft(0f, 0f, w, h, h * 0.45f)));
                    all.Add(Thin(Fill(1, Soft(w * 0.33f, h * 0.1f, w * 0.34f, h * 0.8f, h * 0.12f)), 0.75f));
                    all.Add(Thin(Fill(2, new[] { (0.12f, 0.35f), (0.12f, 0.65f), (0.22f, 0.5f), (0.78f, 0.5f), (0.88f, 0.35f), (0.88f, 0.65f) }.Select(d => Oval(d.Item1 * w, d.Item2 * h, s * 0.045f, s * 0.045f, 12)).ToArray()), 0.3f));
                    break;
                case 30:
                    foreach (var (cx, cy, r, paint) in new[] { (0.18f, 0.36f, 0.15f, 0), (0.46f, 0.7f, 0.2f, 1), (0.6f, 0.2f, 0.12f, 1), (0.84f, 0.5f, 0.17f, 0), (0.3f, 0.88f, 0.08f, 0), (0.78f, 0.9f, 0.08f, 1) }) all.Add(Fill(paint, Spark(cx * w, cy * h, s * r * 1.25f, s * r * 1.5f)));
                    break;
                case 31: {
                    var up = Bend(V(0f, 0.42f), V(0.2f, 0.02f), V(0.38f, 0.06f)).Concat(Bend(V(0.38f, 0.06f), V(0.46f, 0.1f), V(0.5f, 0.2f), 6)).Concat(Bend(V(0.5f, 0.2f), V(0.54f, 0.1f), V(0.62f, 0.06f), 6)).Concat(Bend(V(0.62f, 0.06f), V(0.8f, 0.02f), V(1f, 0.42f))).Concat(Bend(V(1f, 0.42f), V(0.72f, 0.4f), V(0.5f, 0.46f))).Concat(Bend(V(0.5f, 0.46f), V(0.28f, 0.4f), V(0f, 0.42f))).ToArray();
                    var low = Bend(V(0.05f, 0.52f), V(0.3f, 0.5f), V(0.5f, 0.58f)).Concat(Bend(V(0.5f, 0.58f), V(0.7f, 0.5f), V(0.95f, 0.52f))).Concat(Bend(V(0.95f, 0.52f), V(0.8f, 1f), V(0.5f, 0.98f))).Concat(Bend(V(0.5f, 0.98f), V(0.2f, 1f), V(0.05f, 0.52f))).ToArray();
                    all.Add(Thin(Fill(0, up, low), 0.86f));
                    all.Add(Thin(Path(1, s * 0.035f, L(0.24f, 0.2f, 0.22f, 0.34f), L(0.38f, 0.16f, 0.37f, 0.32f), L(0.62f, 0.16f, 0.63f, 0.32f), L(0.76f, 0.2f, 0.78f, 0.34f), L(0.32f, 0.64f, 0.34f, 0.84f), L(0.5f, 0.68f, 0.5f, 0.88f), L(0.68f, 0.64f, 0.66f, 0.84f)), 0.55f));
                    break;
                }
                case 32: {
                    foreach (var cx in new[] { 0.25f, 0.75f }) all.Add(Thin(Fill(0, Soft((cx - 0.21f) * w, h * 0.12f, w * 0.42f, h * 0.8f, h * 0.34f)), 0.94f));
                    all.Add(Path(0, s * 0.14f, Bend(V(0.42f, 0.34f), V(0.5f, 0.2f), V(0.58f, 0.34f), 8), L(0.02f, 0.2f, 0.98f, 0.2f)));
                    all.Add(Thin(Path(1, s * 0.09f, L(0.16f, 0.62f, 0.28f, 0.34f), L(0.66f, 0.62f, 0.78f, 0.34f)), 0.5f));
                    break;
                }
                case 33:
                    foreach (var cx in new[] { 0.25f, 0.75f }) {
                        all.Add(Thin(Fill(1, Oval(cx * w, y, w * 0.21f, h * 0.45f)), 0.28f));
                        all.Add(Line(0, s * 0.085f, Oval(cx * w, y, w * 0.21f, h * 0.45f)));
                    }
                    all.Add(Path(0, s * 0.085f, Bend(V(0.46f, 0.44f), V(0.5f, 0.32f), V(0.54f, 0.44f), 8)));
                    all.Add(Thin(Path(3, s * 0.05f, L(0.15f, 0.62f, 0.25f, 0.28f), L(0.65f, 0.62f, 0.75f, 0.28f)), 0.6f));
                    break;
                case 34:
                    foreach (var cx in new[] { 0.25f, 0.75f }) {
                        all.Add(Fill(1, Heart(cx * w, y, w * 0.245f, h * 0.48f)));
                        all.Add(Thin(Fill(0, Heart(cx * w, y, w * 0.205f, h * 0.4f)), 0.92f));
                        all.Add(Thin(Fill(3, Oval((cx - 0.09f) * w, h * 0.32f, w * 0.03f, h * 0.05f, 14)), 0.85f));
                    }
                    all.Add(Path(1, s * 0.09f, L(0.46f, 0.38f, 0.54f, 0.38f)));
                    break;
                case 35:
                    foreach (var k in new[] { 1f, -1f }) {
                        Vector2 E(float u, float v) => new Vector2(x + k * u * w, v * h);
                        var top = Bend(E(0.03f, 0.52f), E(0.12f, 0.02f), E(0.4f, 0.02f)).Concat(Bend(E(0.4f, 0.02f), E(0.56f, 0.1f), E(0.42f, 0.5f))).Concat(Bend(E(0.42f, 0.5f), E(0.2f, 0.66f), E(0.03f, 0.52f))).ToArray();
                        var tail = Bend(E(0.03f, 0.54f), E(0.24f, 0.56f), E(0.36f, 0.62f)).Concat(Bend(E(0.36f, 0.62f), E(0.4f, 0.96f), E(0.22f, 0.98f))).Concat(Bend(E(0.22f, 0.98f), E(0.06f, 0.86f), E(0.03f, 0.54f))).ToArray();
                        foreach (var wing in new[] { top, tail }) { all.Add(Fill(0, wing)); all.Add(Line(1, s * 0.045f, wing)); }
                        all.Add(Thin(Fill(3, new[] { Oval(x + k * 0.34f * w, h * 0.2f, w * 0.05f, h * 0.07f, 16), Oval(x + k * 0.25f * w, h * 0.78f, w * 0.035f, h * 0.05f, 16) }), 0.75f));
                        all.Add(Path(1, s * 0.035f, Bend(E(0.01f, 0.3f), E(0.03f, 0.1f), E(0.12f, 0.02f), 8)));
                    }
                    all.Add(Fill(1, O(0.5f, 0.56f, 0.035f, 0.3f)));
                    break;
                default:
                    for (var i = 0; i < 5; i++) { var a = (i / 5f - 0.25f) * Tau; all.Add(Fill(0, Oval(x + Mathf.Cos(a) * w * 0.27f, y + Mathf.Sin(a) * h * 0.27f, s * 0.22f, s * 0.22f, 28))); }
                    for (var i = 0; i < 5; i++) { var a = (i / 5f - 0.25f) * Tau; all.Add(Thin(Path(2, s * 0.02f, new[] { new Vector2(x + Mathf.Cos(a) * w * 0.17f, y + Mathf.Sin(a) * h * 0.17f), new Vector2(x + Mathf.Cos(a) * w * 0.33f, y + Mathf.Sin(a) * h * 0.33f) }), 0.18f)); }
                    all.Add(Fill(1, O(0.5f, 0.5f, 0.13f, 0.13f)));
                    break;
            }
            return all;
        }
    }
}
