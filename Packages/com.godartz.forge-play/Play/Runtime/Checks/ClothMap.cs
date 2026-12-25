using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// A pele do corpo como superfície, para saber de que lado dela está cada ponto da roupa.
    /// Só faz conta com listas, então trabalha fora do fio principal e o jogo não trava enquanto isso.
    /// </summary>
    internal sealed class ClothMap {
        /// <summary>O que uma pose fez com uma peça.</summary>
        internal struct Sunk {
            public int near;
            public float deep;
            public List<Vector3> spots;
            public float Part => near > 0 ? spots.Count / (float)near : 0f;
        }

        private readonly Vector3[] _rest;
        private readonly int[] _tris, _weld, _first, _faces;
        private readonly float _size;

        /// <param name="size">1 num avatar de altura comum; os menores pedem medidas menores.</param>
        public ClothMap(Vector3[] rest, int[] tris, float size) {
            _rest = rest;
            _tris = tris;
            _size = size;
            // Na costura da textura o mesmo ponto existe duas vezes: aqui ele volta a ser um só.
            var known = new Dictionary<Vector3Int, int>(rest.Length);
            _weld = new int[rest.Length];
            for (var i = 0; i < rest.Length; i++) {
                var key = Vector3Int.RoundToInt(rest[i] * 20000f);
                if (!known.TryGetValue(key, out var at)) known[key] = at = i;
                _weld[i] = at;
            }
            _first = new int[rest.Length + 1];
            foreach (var v in tris) _first[_weld[v] + 1]++;
            for (var i = 0; i < rest.Length; i++) _first[i + 1] += _first[i];
            _faces = new int[tris.Length];
            var fill = new int[rest.Length];
            for (var i = 0; i < tris.Length; i++) {
                var v = _weld[tris[i]];
                _faces[_first[v] + fill[v]++] = i / 3;
            }
        }

        /// <summary>O corpo numa pose: os pontos, para onde a pele aponta e uma grade para achar os vizinhos.</summary>
        internal sealed class Skin {
            public Vector3[] at, normal;
            public Dictionary<long, int> cells;
            public int[] next;
            public float cell;
        }

        private static long Key(int x, int y, int z) => ((long)(x & 0x1FFFFF) << 42) | ((long)(y & 0x1FFFFF) << 21) | (long)(z & 0x1FFFFF);

        public Skin Of(Vector3[] at) {
            var s = new Skin { at = at, normal = new Vector3[at.Length], next = new int[at.Length], cells = new Dictionary<long, int>(at.Length), cell = 0.025f * _size };
            for (var i = 0; i < _tris.Length; i += 3) {
                int a = _weld[_tris[i]], b = _weld[_tris[i + 1]], c = _weld[_tris[i + 2]];
                var n = Vector3.Cross(at[b] - at[a], at[c] - at[a]);
                s.normal[a] += n;
                s.normal[b] += n;
                s.normal[c] += n;
            }
            for (var i = 0; i < at.Length; i++) {
                // Só os pontos que têm face entram na busca.
                if (_weld[i] != i || _first[i + 1] == _first[i]) continue;
                s.normal[i] = s.normal[i].normalized;
                var p = at[i] / s.cell;
                var key = Key(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
                s.next[i] = s.cells.TryGetValue(key, out var head) ? head : -1;
                s.cells[key] = i;
            }
            return s;
        }

        /// <param name="tie">Só vale pele que, no corpo parado, fica perto deste ponto: a do outro braço não conta. -1 aceita qualquer uma.</param>
        private int Nearest(Skin s, Vector3 p, float reach, int tie) {
            var best = reach * reach;
            var found = -1;
            var home = tie >= 0 ? _rest[tie] : Vector3.zero;
            var far = 0.12f * _size;
            int span = Mathf.CeilToInt(reach / s.cell), x = Mathf.FloorToInt(p.x / s.cell), y = Mathf.FloorToInt(p.y / s.cell), z = Mathf.FloorToInt(p.z / s.cell);
            for (var i = -span; i <= span; i++)
                for (var j = -span; j <= span; j++)
                    for (var k = -span; k <= span; k++) {
                        if (!s.cells.TryGetValue(Key(x + i, y + j, z + k), out var v)) continue;
                        for (; v >= 0; v = s.next[v]) {
                            var d = (s.at[v] - p).sqrMagnitude;
                            if (d >= best || tie >= 0 && (_rest[v] - home).sqrMagnitude > far * far) continue;
                            best = d;
                            found = v;
                        }
                    }
            return found;
        }

        /// <summary>Distância até a pele em volta deste ponto dela; negativa é por dentro. NaN quando a pele acaba ali e não há lado de dentro.</summary>
        private float Side(Skin s, Vector3 p, int v) {
            var best = float.MaxValue;
            var side = float.NaN;
            for (var f = _first[v]; f < _first[v + 1]; f++) {
                var t = _faces[f] * 3;
                int a = _weld[_tris[t]], b = _weld[_tris[t + 1]], c = _weld[_tris[t + 2]];
                var q = Closest(p, s.at[a], s.at[b], s.at[c], out var w);
                var to = p - q;
                var d = to.sqrMagnitude;
                if (d >= best) continue;
                best = d;
                var n = (s.normal[a] * w.x + s.normal[b] * w.y + s.normal[c] * w.z).normalized;
                var up = Vector3.Dot(to, n);
                var len = Mathf.Sqrt(d);
                side = len < 1e-5f ? 0f : Mathf.Abs(up) < len * 0.6f ? float.NaN : up > 0f ? len : -len;
            }
            return side;
        }

        private static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out Vector3 w) {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) { w = new Vector3(1f, 0f, 0f); return a; }
            var bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) { w = new Vector3(0f, 1f, 0f); return b; }
            var vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) { var v = d1 / (d1 - d3); w = new Vector3(1f - v, v, 0f); return a + ab * v; }
            var cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) { w = new Vector3(0f, 0f, 1f); return c; }
            var vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) { var v = d2 / (d2 - d6); w = new Vector3(1f - v, 0f, v); return a + ac * v; }
            var va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) { var v = (d4 - d3) / (d4 - d3 + (d5 - d6)); w = new Vector3(0f, 1f - v, v); return b + (c - b) * v; }
            var sum = va + vb + vc;
            if (Mathf.Abs(sum) < 1e-20f) { w = new Vector3(1f, 0f, 0f); return a; }
            w = new Vector3(va / sum, vb / sum, vc / sum);
            return a + ab * w.y + ac * w.z;
        }

        /// <summary>Prende cada ponto da roupa ao pedaço de pele que ele cobre. -1 quando está longe dela ou já por dentro.</summary>
        public int[] Tie(Skin rest, Vector3[] cloth) {
            var ties = new int[cloth.Length];
            Parallel.For(0, cloth.Length, i => {
                ties[i] = -1;
                var v = Nearest(rest, cloth[i], 0.04f * _size, -1);
                if (v >= 0 && Side(rest, cloth[i], v) > -0.0005f * _size) ties[i] = v;
            });
            return ties;
        }

        /// <summary>Quantos dos pontos que cobriam a pele foram parar dentro dela.</summary>
        public Sunk Sinks(Skin pose, Vector3[] cloth, int[] ties) {
            var deep = new float[cloth.Length];
            Parallel.For(0, cloth.Length, i => {
                if (ties[i] < 0) return;
                var v = Nearest(pose, cloth[i], 0.05f * _size, ties[i]);
                if (v < 0) return;
                var side = Side(pose, cloth[i], v);
                if (side < 0f) deep[i] = -side;
            });
            var r = new Sunk { spots = new List<Vector3>() };
            for (var i = 0; i < cloth.Length; i++) {
                if (ties[i] < 0) continue;
                r.near++;
                if (deep[i] < 0.003f * _size) continue;
                r.spots.Add(cloth[i]);
                r.deep = Mathf.Max(r.deep, deep[i]);
            }
            return r;
        }
    }
}
