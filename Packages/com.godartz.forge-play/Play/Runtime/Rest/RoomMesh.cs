using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>O que cada superfície do quarto é. O número vai na malha e o shader sabe o desenho dela.</summary>
    internal enum Stuff { Plain, Planks, Fabric, Plaster, Stone, Glow, Fur, Duvet = 9, Paper = 14, Snowy = 17, Log = 18 }

    /// <summary>
    /// Junta móveis e paredes numa malha só, para a placa de vídeo desenhar o quarto quase todo de uma vez.
    /// Cor, desenho e brilho de cada parte vão nos vértices. As medidas são metros.
    /// </summary>
    internal sealed class RoomMesh {
        private readonly List<Vector3> _at = new List<Vector3>(), _out = new List<Vector3>();
        private readonly List<Color> _ink = new List<Color>();
        private readonly List<Vector2> _uv = new List<Vector2>(), _kind = new List<Vector2>();
        private readonly List<int> _faces = new List<int>();
        private readonly List<Vector4> _lit = new List<Vector4>();
        private Vector4 _tag;
        private bool _tagged;
        private Color _color = Color.white;
        private Vector2 _stuff;

        /// <summary>De que é feito o que vem a seguir.</summary>
        /// <param name="gloss">Brilho. No que acende, o número da luz que o acende.</param>
        public RoomMesh Of(Color color, Stuff stuff, float gloss = 0f) {
            // A cor do vértice chega ao shader como está; o resto da conta é em espaço linear.
            _color = color.linear;
            _color.a = color.a;
            _stuff = new Vector2((float)stuff, gloss);
            return this;
        }

        /// <summary>Quatro números que vão juntos do que vem a seguir: de que peça que se mexe ele é, ou o tamanho de uma vitrine.</summary>
        public RoomMesh Tag(float x, float y = 0f, float z = 0f, float w = 0f) {
            (_tag, _tagged) = (new Vector4(x, y, z, w), true);
            return this;
        }

        /// <summary>Soma a luz de cada ponto uma vez só e a guarda na malha. A vitrine não recebe: ela já leva o próprio tamanho.</summary>
        public RoomMesh Bake(Func<Vector3, Vector3, Vector4> light) {
            _tagged = true;
            for (var i = 0; i < _at.Count; i++) _lit[i] = light(_at[i], _out[i]);
            return this;
        }

        /// <summary>Uma face só, em pé, virada para z. O desenho conta os metros a partir do canto de baixo.</summary>
        public RoomMesh Face(Vector3 corner, float wide, float high) {
            Tag(wide, high, _tag.z, _tag.w);
            Face(Add(corner, Vector3.forward, Vector2.zero), Add(corner + Vector3.right * wide, Vector3.forward, new Vector2(wide, 0f)),
                Add(corner + new Vector3(wide, high, 0f), Vector3.forward, new Vector2(wide, high)), Add(corner + Vector3.up * high, Vector3.forward, new Vector2(0f, high)));
            return this;
        }

        private Vector3 _shift;
        private Quaternion _turn = Quaternion.identity;
        /// <summary>Onde fica o que vem a seguir: as medidas dele passam a contar daqui.</summary>
        public RoomMesh From(Vector3 at, Quaternion turn) {
            (_shift, _turn) = (at, turn);
            return this;
        }

        private int Add(Vector3 at, Vector3 way, Vector2 uv) {
            _at.Add(_shift + _turn * at);
            _out.Add(_turn * way);
            _uv.Add(uv);
            _ink.Add(_color);
            _kind.Add(_stuff);
            _lit.Add(_tag);
            return _at.Count - 1;
        }

        private void Face(int a, int b, int c, int d) => _faces.AddRange(new[] { a, b, c, a, c, d });

        /// <summary>Caixa de cantos vivos. O desenho corre nas medidas de verdade, sem esticar.</summary>
        public RoomMesh Box(Vector3 middle, Vector3 size, Quaternion? turn = null) {
            var q = turn ?? Quaternion.identity;
            for (var axis = 0; axis < 3; axis++)
                foreach (var side in new[] { -1f, 1f }) {
                    Vector3 way = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                    way[axis] = side;
                    // Em pé o desenho sobe com a parede; deitado ele corre para o fundo.
                    if (axis == 0) { u.z = 1f; v.y = 1f; } else if (axis == 1) { u.x = 1f; v.z = 1f; } else { u.x = 1f; v.y = 1f; }
                    var half = size * 0.5f;
                    int Corner(float s, float t) {
                        var p = Vector3.Scale(way + u * s + v * t, half);
                        var whole = middle + p;
                        return Add(middle + q * p, q * way, new Vector2(Vector3.Dot(whole, u), Vector3.Dot(whole, v)));
                    }
                    Face(Corner(-1f, -1f), Corner(1f, -1f), Corner(1f, 1f), Corner(-1f, 1f));
                }
            return this;
        }

        /// <summary>Caixa de cantos redondos: colchão, almofada dura, pés de móvel.</summary>
        public RoomMesh Round(Vector3 middle, Vector3 size, float radius, Quaternion? turn = null, int steps = 3) {
            var q = turn ?? Quaternion.identity;
            var half = size * 0.5f;
            radius = Mathf.Min(radius, Mathf.Min(half.x, Mathf.Min(half.y, half.z)));
            var inner = half - Vector3.one * radius;
            for (var axis = 0; axis < 3; axis++)
                foreach (var side in new[] { -1f, 1f }) {
                    int a = (axis + 1) % 3, b = (axis + 2) % 3, n = steps * 2 + 2;
                    var first = _at.Count;
                    float Along(int i, int k) => i <= steps ? -half[k] + radius * i / steps : half[k] - radius * (n - 1 - i) / steps;
                    for (var i = 0; i < n; i++)
                        for (var j = 0; j < n; j++) {
                            var p = Vector3.zero;
                            p[axis] = side * half[axis];
                            p[a] = Along(i, a);
                            p[b] = Along(j, b);
                            var core = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                            var way = (p - core).normalized;
                            Add(middle + q * (core + way * radius), q * way, new Vector2(p[a] + middle[a], p[b] + middle[b]));
                        }
                    for (var i = 0; i < n - 1; i++)
                        for (var j = 0; j < n - 1; j++) Face(first + i * n + j, first + (i + 1) * n + j, first + (i + 1) * n + j + 1, first + i * n + j + 1);
                }
            return this;
        }

        /// <summary>Um pano ou qualquer superfície macia, dada pela conta de cada ponto. A luz segue as dobras.</summary>
        public RoomMesh Sheet(Func<float, float, Vector3> shape, int across, int along, Vector2 size, Func<float, float, Color> paint = null) {
            var first = _at.Count;
            for (var j = 0; j <= along; j++)
                for (var i = 0; i <= across; i++) {
                    float u = i / (float)across, v = j / (float)along;
                    var k = Add(shape(u, v), Vector3.zero, new Vector2(u * size.x, v * size.y));
                    if (paint == null) continue;
                    var c = paint(u, v);
                    _ink[k] = c.linear;
                }
            var from = _faces.Count;
            for (var j = 0; j < along; j++)
                for (var i = 0; i < across; i++) {
                    var a = first + j * (across + 1) + i;
                    Face(a, a + across + 1, a + across + 2, a + 1);
                }
            for (var f = from; f < _faces.Count; f += 3) {
                int a = _faces[f], b = _faces[f + 1], c = _faces[f + 2];
                var way = Vector3.Cross(_at[b] - _at[a], _at[c] - _at[a]);
                _out[a] += way;
                _out[b] += way;
                _out[c] += way;
            }
            for (var i = first; i < _out.Count; i++) _out[i] = _out[i].sqrMagnitude > 0f ? _out[i].normalized : Vector3.up;
            return this;
        }

        /// <summary>Almofada: cheia no meio, fina na costura, com os cantos puxados.</summary>
        public RoomMesh Pillow(Vector3 middle, Vector3 size, Quaternion turn) {
            foreach (var side in new[] { 1f, -1f })
                Sheet((u, v) => {
                    float x = u * 2f - 1f, z = v * 2f - 1f;
                    var full = Mathf.Pow(Mathf.Max(0f, (1f - x * x * x * x) * (1f - z * z * z * z)), 0.42f);
                    var pull = 1f - 0.07f * (1f - Mathf.Min(x * x, z * z)) * Mathf.Max(x * x, z * z);
                    var dent = 1f - 0.16f * Mathf.Exp(-(x * x + z * z) * 3f) * Mathf.Max(0f, side);
                    return middle + turn * new Vector3(x * pull * size.x * 0.5f, side * full * dent * size.y * 0.5f, z * pull * size.z * 0.5f);
                }, 16, 12, new Vector2(size.x, size.z));
            return this;
        }

        /// <summary>Peça torneada em volta do eixo de pé. Cada ponto é raio e altura.</summary>
        public RoomMesh Turned(Vector3 foot, int sides, params Vector2[] line) =>
            Sheet((u, v) => {
                var s = v * (line.Length - 1);
                var k = Mathf.Min(line.Length - 2, Mathf.FloorToInt(s));
                var p = Vector2.Lerp(line[k], line[k + 1], s - k);
                var a = u * Mathf.PI * 2f;
                return foot + new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x);
            }, sides, line.Length - 1, new Vector2(line[0].x * 6f, line[line.Length - 1].y));

        /// <summary>Um disco deitado: tapete ou chão redondo. O desenho corre reto, sem se juntar no meio.</summary>
        /// <param name="wave">Quanto a beirada foge do círculo.</param>
        public RoomMesh Disc(Vector3 middle, float x, float z, float thick, float wave = 0f) {
            var first = _at.Count;
            Sheet((u, v) => {
                float a = u * Mathf.PI * 2f, r = v < 0.99f ? 1f - 0.012f * v : 0f, k = 1f + wave * (Mathf.PerlinNoise(Mathf.Cos(a) * 1.3f + 7f, Mathf.Sin(a) * 1.3f + 7f) - 0.5f) * 2f;
                return middle + new Vector3(Mathf.Cos(a) * x * r * k, v > 0f ? thick : 0f, Mathf.Sin(a) * z * r * k);
            }, 64, 2, Vector2.one);
            for (var i = first; i < _at.Count; i++) _uv[i] = new Vector2(_at[i].x, _at[i].z);
            return this;
        }

        /// <summary>Um tronco, um galho, uma alça: um tubo que passa pelos pontos e afina de um raio ao outro.</summary>
        public RoomMesh Tube(int sides, float from, float to, params Vector3[] line) => Tube(sides, from, v => Mathf.Lerp(from, to, v), line);

        /// <param name="thick">A grossura em cada ponto, de 0 a 1 ao longo do caminho.</param>
        public RoomMesh Tube(int sides, float from, Func<float, float> thick, params Vector3[] line) {
            // Um tubo que ora sobe, ora vai de lado torceria ao trocar de referência: nele vale uma só, a que menos coincide com o caminho.
            Vector3? hold = null;
            bool steep = false, flat = false;
            var most = Vector3.zero;
            for (var i = 1; i < line.Length; i++) {
                var d = (line[i] - line[i - 1]).normalized;
                if (Mathf.Abs(d.y) > 0.9f) steep = true; else flat = true;
                most = Vector3.Max(most, new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z)));
            }
            if (steep && flat) hold = most.x <= most.z ? Vector3.right : Vector3.forward;
            return Sheet((u, v) => {
                var s = v * (line.Length - 1);
                var k = Mathf.Min(line.Length - 2, Mathf.FloorToInt(s));
                var way = (line[Mathf.Min(k + 1, line.Length - 1)] - line[k]).normalized;
                if (s - k < 0.001f && k > 0) way = (line[k + 1] - line[k - 1]).normalized;
                var side = Vector3.Cross(way, hold ?? (Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up)).normalized;
                var a = u * Mathf.PI * 2f;
                return Vector3.Lerp(line[k], line[k + 1], s - k) + (side * Mathf.Cos(a) + Vector3.Cross(way, side) * Mathf.Sin(a)) * thick(v);
            }, sides, line.Length - 1, new Vector2(from * 6f, 1f));
        }

        /// <summary>Tira os pedaços em que os três cantos estão nesse lugar: o buraco por onde o reflexo aparece.</summary>
        public RoomMesh Open(Func<Vector3, bool> hole) {
            var kept = 0;
            for (var f = 0; f < _faces.Count; f += 3) {
                if (hole(_at[_faces[f]]) && hole(_at[_faces[f + 1]]) && hole(_at[_faces[f + 2]])) continue;
                for (var k = 0; k < 3; k++) _faces[kept++] = _faces[f + k];
            }
            _faces.RemoveRange(kept, _faces.Count - kept);
            return this;
        }

        /// <summary>Uma bola, uma pedra: cada raio e o quanto a superfície se amassa.</summary>
        public RoomMesh Ball(Vector3 middle, Vector3 half, float rough, int seed, int fine = 14) =>
            Sheet((u, v) => {
                float a = u * Mathf.PI * 2f, b = (v - 0.5f) * Mathf.PI;
                var d = new Vector3(Mathf.Cos(b) * Mathf.Cos(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Sin(a));
                var k = rough <= 0f ? 1f : 1f + rough * (Mathf.PerlinNoise(d.x * 1.4f + seed * 3.7f + 20f, d.y * 1.4f + d.z * 1.1f + seed + 20f) - 0.5f) * 2f;
                return middle + Vector3.Scale(d, half) * k;
            }, fine, fine * 2 / 3, new Vector2(half.x * 6f, half.y * 3f));

        /// <summary>Pontos de luz: quatro cantos no mesmo lugar, que o shader abre virados para quem olha.</summary>
        public RoomMesh Sparks(IEnumerable<Vector3> spots, float size) {
            var n = 0;
            foreach (var p in spots) {
                _stuff = new Vector2(Mathf.Repeat(n++ * 0.618f, 1f), size);
                Face(Add(p, Vector3.up, Vector2.zero), Add(p, Vector3.up, Vector2.right), Add(p, Vector3.up, Vector2.one), Add(p, Vector3.up, Vector2.up));
            }
            return this;
        }

        public Mesh Make(string name) {
            var m = new Mesh { name = name, indexFormat = _at.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(_at);
            m.SetNormals(_out);
            m.SetColors(_ink);
            m.SetUVs(0, _uv);
            m.SetUVs(1, _kind);
            if (_tagged) m.SetUVs(2, _lit);
            m.SetTriangles(_faces, 0);
            m.RecalculateBounds();
            // Vai para a placa de vídeo e sai da memória comum.
            m.UploadMeshData(true);
            return m;
        }
    }
}
