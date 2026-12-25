using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Os lugares em volta da plataforma: cidade, templo, mundo retrô, floresta, montanhas e cristais.
    /// Cada um é montado por código na primeira vez que aparece, e o lado do espelho fica livre.
    /// </summary>
    internal sealed class StudioScenery : IDisposable {
        /// <summary>Junta muitas peças numa malha só: um lugar inteiro custa uma ou duas chamadas de desenho.</summary>
        internal sealed class Heap {
            public readonly List<Vector3> at = new List<Vector3>(), normals = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> faces = new List<int>();

            public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 from, Vector2 size) {
                var n = Vector3.Cross(b - a, d - a).normalized;
                var i = at.Count;
                at.AddRange(new[] { a, b, c, d });
                normals.AddRange(new[] { n, n, n, n });
                uv.AddRange(new[] { from, from + new Vector2(0f, size.y), from + size, from + new Vector2(size.x, 0f) });
                faces.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            /// <summary>Caixa apoiada no ponto dado. O UV sai em metros, para as janelas terem sempre o mesmo tamanho.</summary>
            public void Box(Vector3 foot, float turn, Vector3 size, float shift = 0f) {
                var q = Quaternion.Euler(0f, turn, 0f);
                Vector3 P(float x, float y, float z) => foot + q * new Vector3(x * size.x * 0.5f, y * size.y, z * size.z * 0.5f);
                for (var k = 0; k < 4; k++) {
                    var r = Quaternion.Euler(0f, k * 90f, 0f);
                    Vector3 l = r * new Vector3(-1f, 0f, -1f), g = r * new Vector3(1f, 0f, -1f);
                    Face(P(l.x, 0f, l.z), P(l.x, 1f, l.z), P(g.x, 1f, g.z), P(g.x, 0f, g.z), new Vector2(shift + k * 40f, 0f), new Vector2(k % 2 == 0 ? size.x : size.z, size.y));
                }
                Face(P(-1f, 1f, -1f), P(-1f, 1f, 1f), P(1f, 1f, 1f), P(1f, 1f, -1f), Vector2.zero, Vector2.one);
                Face(P(-1f, 0f, 1f), P(-1f, 0f, -1f), P(1f, 0f, -1f), P(1f, 0f, 1f), Vector2.zero, Vector2.one);
            }

            /// <summary>Peça torneada: raio e altura de cada anel, de baixo para cima.</summary>
            /// <param name="flute">Fundura dos sulcos da coluna.</param>
            public void Lathe(Vector3 foot, Quaternion turn, int sides, float flute, params Vector2[] rings) {
                var i = at.Count;
                var tall = Mathf.Max(0.001f, rings[rings.Length - 1].y);
                for (var j = 0; j < rings.Length; j++) {
                    Vector2 low = rings[Mathf.Max(0, j - 1)], high = rings[Mathf.Min(rings.Length - 1, j + 1)];
                    var lean = high - low;
                    for (var k = 0; k <= sides; k++) {
                        var a = k * Mathf.PI * 2f / sides;
                        var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        at.Add(foot + turn * (d * (rings[j].x * (k % 2 == 0 ? 1f : 1f - flute)) + Vector3.up * rings[j].y));
                        normals.Add(turn * (d * Mathf.Max(0.01f, lean.y) + Vector3.up * -lean.x).normalized);
                        uv.Add(new Vector2(k / (float)sides, rings[j].y / tall));
                        if (j == 0 || k == 0) continue;
                        int c = i + j * (sides + 1) + k, p = c - sides - 1;
                        faces.AddRange(new[] { p - 1, c - 1, c, p - 1, c, p });
                    }
                }
            }

            /// <summary>Bola irregular, para copas e pedras.</summary>
            public void Blob(Vector3 middle, Vector3 size, Random dice, float rough) {
                const int n = 10, m = 7;
                var i = at.Count;
                var shift = (float)dice.NextDouble() * 50f;
                for (var y = 0; y <= m; y++)
                    for (var x = 0; x <= n; x++) {
                        float a = x % n * Mathf.PI * 2f / n, h = (y / (float)m - 0.5f) * Mathf.PI;
                        var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(h), Mathf.Sin(h), Mathf.Sin(a) * Mathf.Cos(h));
                        var bump = 1f + rough * (Mathf.PerlinNoise(shift + d.x * 1.7f + d.y, shift + d.z * 1.7f - d.y) * 2f - 1f);
                        at.Add(middle + Vector3.Scale(d, size) * bump);
                        normals.Add(new Vector3(d.x / size.x, d.y / size.y, d.z / size.z).normalized);
                        uv.Add(new Vector2(x / (float)n, y / (float)m));
                        if (x == 0 || y == 0) continue;
                        int c = i + y * (n + 1) + x, p = c - n - 1;
                        faces.AddRange(new[] { p - 1, c - 1, c, p - 1, c, p });
                    }
            }

            /// <summary>Relevo em anel, com a altura dada por quem chama.</summary>
            public void Land(float from, float to, int rings, int sides, Func<float, float, float> height, bool sharp) {
                Vector3 P(int j, int k) {
                    float r = Mathf.Lerp(from, to, j / (float)rings), a = k % sides * Mathf.PI * 2f / sides;
                    return new Vector3(Mathf.Sin(a) * r, height(r, a), Mathf.Cos(a) * r);
                }
                if (sharp) {
                    for (var j = 0; j < rings; j++)
                        for (var k = 0; k < sides; k++) {
                            Vector3 a = P(j, k), b = P(j + 1, k), c = P(j + 1, k + 1), d = P(j, k + 1);
                            // Quadrados inteiros de UV: cada casa ganha a linha na beirada
                            var i = at.Count;
                            at.AddRange(new[] { a, b, c, d });
                            var n = Vector3.Cross(b - a, d - a).normalized;
                            if (n.y < 0f) n = -n;
                            normals.AddRange(new[] { n, n, n, n });
                            uv.AddRange(new[] { new Vector2(k, j), new Vector2(k, j + 1), new Vector2(k + 1, j + 1), new Vector2(k + 1, j) });
                            faces.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                        }
                    return;
                }
                var start = at.Count;
                for (var j = 0; j <= rings; j++)
                    for (var k = 0; k <= sides; k++) {
                        at.Add(P(j, k));
                        Vector3 across = P(j, (k + 1) % sides) - P(j, (k + sides - 1) % sides), along = P(Mathf.Min(rings, j + 1), k) - P(Mathf.Max(0, j - 1), k);
                        var n = Vector3.Cross(along, across).normalized;
                        normals.Add(n.y < 0f ? -n : n);
                        uv.Add(new Vector2(k, j));
                        if (j == 0 || k == 0) continue;
                        int c = start + j * (sides + 1) + k, p = c - sides - 1;
                        faces.AddRange(new[] { p - 1, c - 1, c, p - 1, c, p });
                    }
            }

            public Mesh Make(string name) {
                var m = new Mesh { name = name, indexFormat = at.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(at);
                m.SetNormals(normals);
                m.SetUVs(0, uv);
                m.SetTriangles(faces, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        private const int Smooth = 0, Windows = 1, Lines = 2, Leaves = 3, Snow = 4, Crystal = 5;

        private readonly Transform _root;
        private readonly GameObject[] _places = new GameObject[Studio.SceneNames.Length];
        private readonly List<Object> _made = new List<Object>();
        /// <summary>Cada material e qual cor do visual ele veste.</summary>
        private readonly List<(StudioScene scene, Material paint, Action<Material, StudioLook> dress)> _paints = new List<(StudioScene, Material, Action<Material, StudioLook>)>();

        public StudioScenery(Transform parent) {
            _root = new GameObject("Lugar").transform;
            _root.SetParent(parent, false);
        }

        /// <summary>Mostra o lugar do visual, com as cores dele.</summary>
        public void Show(StudioLook s, bool on) {
            var want = on ? s.scene : StudioScene.None;
            if (want != StudioScene.None && _places[(int)want] == null) Build(want);
            for (var i = 0; i < _places.Length; i++) if (_places[i] != null) _places[i].SetActive(i == (int)want);
            // No telhado a cidade fica lá embaixo.
            if (want == StudioScene.City) _places[(int)want].transform.localPosition = Vector3.down * (s.extra == StudioExtra.Roof ? 3.6f : 0f);
            foreach (var p in _paints) if (p.scene == want) p.dress(p.paint, s);
        }

        private void Add(StudioScene scene, string name, Heap heap, int kind, float haze, Action<Material, StudioLook> dress) {
            var mesh = heap.Make(name);
            var paint = new Material(Shader.Find("Hidden/GodArtz/Forge/Scenery"));
            paint.SetFloat("_Kind", kind);
            // As peças crescem com o avatar, e a distância em que somem também.
            paint.SetFloat("_Haze", haze / Mathf.Max(0.01f, _root.lossyScale.x));
            _made.Add(Gone.Hold(mesh));
            _made.Add(Gone.Hold(paint));
            var go = new GameObject(name);
            go.transform.SetParent(_places[(int)scene].transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = paint;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            _paints.Add((scene, paint, dress));
        }

        private static Color Dark(Color c, float by) => new Color(c.r * by, c.g * by, c.b * by, 1f);
        private static Color Pale(Color c, float by) => Color.Lerp(c, Color.white, by);
        /// <summary>Quanto o ponto está do lado do espelho, de onde saem as fotos: 0 atrás, 1 bem na frente.</summary>
        private static float Front(float around) => Mathf.Clamp01(1f - Mathf.Abs(Mathf.DeltaAngle(around, 0f)) / 55f);

        private void Build(StudioScene scene) {
            var place = _places[(int)scene] = new GameObject(Studio.SceneNames[(int)scene]);
            place.transform.SetParent(_root, false);
            var dice = new Random(41 + (int)scene);
            float Roll(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            Vector3 At(float around, float away) => Quaternion.Euler(0f, around, 0f) * new Vector3(0f, 0f, away);
            switch (scene) {
                case StudioScene.City: {
                    var walls = new Heap();
                    var signs = new Heap();
                    for (var ring = 0; ring < 4; ring++) {
                        var count = 13 + ring * 7;
                        for (var i = 0; i < count; i++) {
                            var around = i * 360f / count + ring * 9f + Roll(-3f, 3f);
                            var away = 8.5f + ring * 6.5f + Roll(-0.8f, 0.8f);
                            if (Front(around) > 0.35f && ring == 0) continue;
                            float wide = Roll(2f, 3.4f) + ring * 0.6f, tall = Roll(3.5f, 7f) + ring * Roll(2.5f, 5f);
                            var at = At(around, away);
                            walls.Box(at, around, new Vector3(wide, tall, wide * Roll(0.8f, 1.2f)), i * 13 + ring * 301);
                            if (Roll(0f, 1f) > 0.55f) walls.Box(at + Vector3.up * tall, around, new Vector3(wide * 0.5f, Roll(0.6f, 1.6f), wide * 0.5f), 7f);
                            // Letreiro em pé na parede que olha para a plataforma
                            if (ring < 2 && Roll(0f, 1f) > 0.45f) signs.Box(At(around, away - wide * 0.62f) + Quaternion.Euler(0f, around, 0f) * Vector3.right * Roll(-0.7f, 0.7f) + Vector3.up * Roll(0.9f, 2.2f), around, new Vector3(Roll(0.12f, 0.4f), Roll(0.8f, 2.2f), 0.08f));
                        }
                    }
                    Add(scene, "Prédios", walls, Windows, 0.026f, (m, s) => {
                        m.color = Dark(s.sceneTint.Rgb, 1f);
                        m.SetColor("_Light", s.propTint.Rgb);
                        m.SetColor("_Other", s.orbTint.Rgb);
                        m.SetFloat("_Power", 0.45f + 0.75f * s.propPower);
                    });
                    Add(scene, "Letreiros", signs, Crystal, 0.02f, (m, s) => {
                        m.color = Dark(s.propTint.Rgb, 0.4f);
                        m.SetColor("_Light", s.propTint.Rgb);
                        m.SetColor("_Other", s.orbTint.Rgb);
                        m.SetFloat("_Power", 1.2f + 1.6f * s.propPower);
                    });
                    break;
                }
                case StudioScene.Temple: {
                    var stone = new Heap();
                    for (var ring = 0; ring < 2; ring++) {
                        var count = ring == 0 ? 14 : 22;
                        float away = ring == 0 ? 5.4f : 9.6f, tall = ring == 0 ? 3.6f : 5f, thick = ring == 0 ? 0.26f : 0.36f;
                        for (var i = 0; i < count; i++) {
                            float next = 360f / count, around = (i + 0.5f) * next;
                            if (ring == 0 && Front(around) > 0.1f) continue;
                            var at = At(around, away);
                            stone.Box(at, around, new Vector3(thick * 3.2f, 0.16f, thick * 3.2f));
                            stone.Lathe(at + Vector3.up * 0.16f, Quaternion.identity, 32, 0.07f, new Vector2(thick * 1.35f, 0f), new Vector2(thick * 1.35f, 0.1f), new Vector2(thick * 1.02f, 0.2f), new Vector2(thick * 1.04f, tall * 0.4f), new Vector2(thick * 0.86f, tall - 0.25f), new Vector2(thick * 1.3f, tall - 0.08f), new Vector2(thick * 1.3f, tall));
                            stone.Box(at + Vector3.up * (tall + 0.16f), around, new Vector3(thick * 3.2f, 0.16f, thick * 3.2f));
                            // A viga até a próxima coluna; falta um pedaço aqui e ali, como numa ruína
                            if (ring == 0 && Front(around + next) > 0.1f || Roll(0f, 1f) > 0.85f) continue;
                            stone.Box(At(around + next * 0.5f, away * Mathf.Cos(next * 0.5f * Mathf.Deg2Rad)) + Vector3.up * (tall + 0.32f), around + next * 0.5f, new Vector3(2f * away * Mathf.Sin(next * 0.5f * Mathf.Deg2Rad) + 0.1f, 0.42f, thick * 2.4f));
                        }
                    }
                    for (var i = 0; i < 26; i++) {
                        var around = Roll(60f, 300f);
                        stone.Box(At(around, Roll(3.4f, 8.6f)), Roll(0f, 90f), new Vector3(Roll(0.15f, 0.5f), Roll(0.08f, 0.3f), Roll(0.15f, 0.45f)));
                    }
                    Add(scene, "Pedra", stone, Smooth, 0.045f, (m, s) => m.color = s.sceneTint.Rgb);
                    break;
                }
                case StudioScene.Retro: {
                    var floor = new Heap();
                    for (var x = -30; x < 30; x++) {
                        // Uma faixa por vez deixa a malha simples e o UV exato
                        floor.Face(new Vector3(x, 0.004f, -30f), new Vector3(x, 0.004f, 30f), new Vector3(x + 1f, 0.004f, 30f), new Vector3(x + 1f, 0.004f, -30f), new Vector2(x, 0f), new Vector2(1f, 60f));
                    }
                    var hills = new Heap();
                    hills.Land(12f, 34f, 9, 64, (r, a) => {
                        var up = Mathf.InverseLerp(12f, 26f, r);
                        var n = Mathf.PerlinNoise(50f + Mathf.Sin(a) * r * 0.23f, 50f + Mathf.Cos(a) * r * 0.23f);
                        // Atrás há um vale, para o sol aparecer entre as montanhas
                        var gap = Mathf.SmoothStep(0.12f, 1f, Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 180f)) / 38f);
                        return up * (1.2f + n * 9f) * gap;
                    }, true);
                    void Dress(Material m, StudioLook s) {
                        m.color = Dark(s.sceneTint.Rgb, 0.35f);
                        m.SetColor("_Light", s.orbTint.Rgb);
                        m.SetFloat("_Power", 0.5f + 0.9f * s.propPower);
                    }
                    Add(scene, "Grade", floor, Lines, 0.05f, Dress);
                    Add(scene, "Montanhas", hills, Lines, 0.026f, Dress);
                    break;
                }
                case StudioScene.Forest: {
                    var wood = new Heap();
                    var leaves = new Heap();
                    for (var i = 0; i < 74; i++) {
                        var around = i * 137.5f + Roll(-8f, 8f);
                        var away = Mathf.Lerp(4.6f, 20f, Mathf.Pow(i / 74f, 0.8f));
                        if (Front(around) > 0.05f && away < 9.5f) continue;
                        var at = At(around, away);
                        float tall = Roll(2.6f, 4.8f), thick = Roll(0.09f, 0.2f);
                        var lean = Quaternion.Euler(Roll(-5f, 5f), 0f, Roll(-5f, 5f));
                        wood.Lathe(at, lean, 9, 0.12f, new Vector2(thick * 2.1f, 0f), new Vector2(thick * 1.2f, 0.25f), new Vector2(thick, tall * 0.5f), new Vector2(thick * 0.5f, tall));
                        for (var k = 0; k < 4; k++) {
                            var size = Roll(0.7f, 1.25f) * (1f - k * 0.12f);
                            leaves.Blob(at + lean * new Vector3(Roll(-0.6f, 0.6f), tall * (0.82f + k * 0.16f), Roll(-0.6f, 0.6f)), new Vector3(size, size * 0.72f, size), dice, 0.35f);
                        }
                    }
                    // Moitas e pedras no chão
                    for (var i = 0; i < 60; i++) {
                        var around = Roll(50f, 310f);
                        var size = Roll(0.14f, 0.42f);
                        (i % 4 == 0 ? wood : leaves).Blob(At(around, Roll(3.2f, 11f)) + Vector3.up * size * 0.25f, new Vector3(size, size * 0.7f, size), dice, 0.4f);
                    }
                    Add(scene, "Troncos", wood, Smooth, 0.062f, (m, s) => m.color = Color.Lerp(Dark(s.sceneTint.Rgb, 0.3f), new Color(0.22f, 0.15f, 0.12f), 0.6f));
                    Add(scene, "Folhas", leaves, Leaves, 0.062f, (m, s) => {
                        m.color = Dark(s.sceneTint.Rgb, 0.62f);
                        m.SetColor("_Light", Pale(s.sceneTint.Rgb, 0.22f));
                    });
                    break;
                }
                case StudioScene.Peaks: {
                    var land = new Heap();
                    land.Land(4.5f, 46f, 34, 150, (r, a) => {
                        float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r, n = 0f, size = 1f, step = 0.075f;
                        for (var k = 0; k < 4; k++) {
                            n += (1f - Mathf.Abs(Mathf.PerlinNoise(70f + x * step, 70f + z * step) * 2f - 1f)) * size;
                            size *= 0.45f;
                            step *= 2.1f;
                        }
                        var up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6.5f, 30f, r));
                        var front = 1f - 0.7f * Front(a * Mathf.Rad2Deg);
                        return -0.05f + up * (n * 8.5f - 3f) * front + 0.12f * n * Mathf.InverseLerp(4.5f, 7f, r);
                    }, false);
                    var trees = new Heap();
                    for (var i = 0; i < 70; i++) {
                        var around = Roll(48f, 312f);
                        var tall = Roll(0.9f, 2.4f);
                        var at = At(around, Mathf.Lerp(4.8f, 11f, Mathf.Sqrt(Roll(0f, 1f))));
                        for (var k = 0; k < 4; k++) {
                            float low = tall * (0.12f + k * 0.2f), wide = tall * (0.3f - k * 0.062f);
                            trees.Lathe(at + Vector3.up * low, Quaternion.Euler(0f, k * 20f, 0f), 12, 0.22f, new Vector2(wide, 0f), new Vector2(wide * 0.45f, tall * 0.17f), new Vector2(0.004f, tall * 0.34f));
                        }
                    }
                    Add(scene, "Montanhas", land, Snow, 0.022f, (m, s) => {
                        m.color = s.sceneTint.Rgb;
                        m.SetColor("_Light", Color.Lerp(new Color(0.88f, 0.92f, 0.97f), s.b.Rgb, 0.12f));
                    });
                    Add(scene, "Pinheiros", trees, Snow, 0.03f, (m, s) => {
                        m.color = Dark(Color.Lerp(s.sceneTint.Rgb, new Color(0.12f, 0.3f, 0.26f), 0.7f), 0.8f);
                        m.SetColor("_Light", Color.white);
                    });
                    break;
                }
                case StudioScene.Crystals: {
                    var glass = new Heap();
                    for (var i = 0; i < 64; i++) {
                        var around = i * 137.5f;
                        var away = Mathf.Lerp(3.3f, 13f, Mathf.Pow(i / 64f, 0.85f));
                        if (Front(around) > 0.05f && away < 9.5f) continue;
                        var many = dice.Next(3, 7);
                        for (var k = 0; k < many; k++) {
                            float tall = Roll(0.5f, 1.9f) * (k == 0 ? 1.35f : 0.75f) * (0.7f + away * 0.09f), thick = tall * Roll(0.09f, 0.15f);
                            var lean = Quaternion.Euler(0f, Roll(0f, 360f), 0f) * Quaternion.Euler(k == 0 ? Roll(0f, 8f) : Roll(14f, 38f), 0f, 0f);
                            glass.Lathe(At(around, away) + lean * Vector3.up * -0.1f, lean, 6, 0f, new Vector2(thick * 0.8f, 0f), new Vector2(thick, tall * 0.74f), new Vector2(0.003f, tall));
                        }
                    }
                    Add(scene, "Cristais", glass, Crystal, 0.055f, (m, s) => {
                        m.color = s.sceneTint.Rgb;
                        m.SetColor("_Light", s.propTint.Rgb);
                        m.SetColor("_Other", s.orbTint.Rgb);
                        m.SetFloat("_Power", 0.35f + 0.75f * s.propPower);
                    });
                    break;
                }
            }
        }

        public void Dispose() {
            foreach (var o in _made) Gone.Drop(o);
            _made.Clear();
        }
    }
}
