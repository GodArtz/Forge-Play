using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace GodArtz.Forge.Play {
    /// <summary>Onde chove em volta de um quarto. Medidas no espaço dele. O desenho é de ForgeDrops.shader.</summary>
    internal sealed class RoomRain {
        /// <summary>O meio da nuvem de gotas; y é onde elas somem.</summary>
        public Vector3 at, size;
        public int many;
        /// <summary>Debaixo destes tetos não chove: de x a x, de z a z, e a altura. No máximo quatro.</summary>
        public (Vector4 over, float top)[] roofs = new (Vector4, float)[0];
        /// <summary>Beiras que pingam, e a altura em que a gota bate.</summary>
        public (Vector3 from, Vector3 to, float floor)[] eaves = new (Vector3, Vector3, float)[0];
        /// <summary>Pontos em que a chuva respinga.</summary>
        public List<Vector3> hits = new List<Vector3>();
        /// <summary>Cortinas de chuva ao longe, de um canto a outro, e até que altura sobem.</summary>
        public readonly List<(Vector3 from, Vector3 to, float high)> veils = new List<(Vector3, Vector3, float)>();
        /// <summary>xy: para onde o vento deita a chuva, z: o quanto a corrida do trem a deita.</summary>
        public Vector4 lean = new Vector4(0.24f, 0.05f, 0f, 0f);
        /// <summary>Uma cúpula: raio e altura.</summary>
        public Vector4 round;
        /// <summary>A nuvem de gotas acompanha quem anda.</summary>
        public bool follow;
        /// <summary>O quanto o véu ao longe aparece.</summary>
        public float bright = 1f;

        /// <summary>Uma cortina que dá a volta.</summary>
        public void Around(Vector3 middle, float reach, float high) {
            const int parts = 16;
            Vector3 On(int i) => middle + new Vector3(Mathf.Sin(i * Mathf.PI * 2f / parts), 0f, Mathf.Cos(i * Mathf.PI * 2f / parts)) * reach;
            for (var i = 0; i < parts; i++) veils.Add((On(i), On(i + 1), high));
        }

        public Mesh Make() {
            var dice = new Random(12);
            float N() => (float)dice.NextDouble();
            var spots = new List<Vector3>();
            var more = new List<Vector4>();
            var corners = new List<Vector2>();
            var faces = new List<int>();
            var square = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            void Close() { var f = spots.Count - 4; faces.AddRange(new[] { f, f + 1, f + 2, f, f + 2, f + 3 }); }
            void Dot(Vector3 p, float kind, float extra = 0f) {
                var k = new Vector4(N(), kind, extra, 0f);
                foreach (var c in square) { spots.Add(p); more.Add(k); corners.Add(c); }
                Close();
            }
            for (var i = 0; i < many; i++) Dot(new Vector3(N(), N(), N()), 0f);
            foreach (var p in hits) Dot(p, 2f);
            foreach (var (from, to, floor) in eaves)
                for (var i = Mathf.RoundToInt((to - from).magnitude * 16f); i > 0; i--) {
                    var p = Vector3.Lerp(from, to, N());
                    Dot(p, 1f, floor);
                    // O respingo leva a mesma sorte da gota: nasce quando ela chega.
                    if (floor < -5f) continue;
                    var k = more[more.Count - 1];
                    k.y = 4f;
                    foreach (var c in square) { spots.Add(p); more.Add(k); corners.Add(c); }
                    Close();
                }
            var walked = 0f;
            foreach (var (from, to, high) in veils) {
                var wide = (to - from).magnitude;
                var way = (to - from) / wide;
                // Vizinhas da mesma volta dividem o desenho; o número só muda de uma volta para outra.
                var seed = (1 + Mathf.RoundToInt(high * 7f + wide * 3f) % 62) / 64f;
                foreach (var c in square) {
                    spots.Add(Vector3.Lerp(from, to, c.x) + Vector3.up * (c.y * (high - from.y)));
                    more.Add(new Vector4(seed + c.y, 3f, way.x, way.z));
                    corners.Add(new Vector2(walked + c.x * wide, Mathf.Lerp(from.y, high, c.y)));
                }
                walked += wide;
                Close();
            }
            var m = new Mesh { name = "Chuva", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(spots);
            m.SetUVs(0, corners);
            m.SetUVs(1, more);
            m.SetTriangles(faces, 0);
            // As gotas andam no shader: a caixa é a do lugar inteiro.
            var all = new Bounds(at + Vector3.up * size.y * 0.5f, size + Vector3.one * 4f);
            foreach (var (from, to, high) in veils) { all.Encapsulate(from); all.Encapsulate(to + Vector3.up * high); }
            m.bounds = follow ? new Bounds(Vector3.zero, Vector3.one * 900f) : all;
            m.UploadMeshData(true);
            return m;
        }

        public void Set(Material paint) {
            var over = new Vector4[4];
            var tops = Vector4.zero;
            for (var i = 0; i < 4; i++) {
                over[i] = i < roofs.Length ? roofs[i].over : new Vector4(1f, -1f, 1f, -1f);
                if (i < roofs.Length) tops[i] = roofs[i].top;
            }
            paint.SetVector("_Box", size);
            paint.SetVector("_BoxAt", new Vector4(at.x, 0f, at.z, at.y));
            paint.SetVectorArray("_Roofs", over);
            paint.SetVector("_RoofTop", tops);
            paint.SetVector("_Round", round);
            paint.SetVector("_Lean", lean);
            paint.SetFloat("_Bright", bright);
            if (follow) paint.SetFloat("_Follow", 1f);
        }
    }
}
