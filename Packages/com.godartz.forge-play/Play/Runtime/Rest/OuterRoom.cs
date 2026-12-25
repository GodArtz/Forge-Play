using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>As peças grandes da cúpula: a cama, a coberta, o vidro, o portal e a entrada.</summary>
    internal abstract class OuterRoom : RestRoom {
        protected const float BedTop = 0.56f;

        protected OuterRoom(PlaySession session, Transform parent, Vector3 origin, Quaternion north, IEnumerable<Transform> scenery) : base(session, parent, origin, north, scenery) { }

        /// <summary>Colchão e travesseiros no lugar de sempre. drop: o quanto a cama é mais baixa que o normal.</summary>
        protected static void Bed(RoomMesh m, Color sheet, Color second, Color cushion, float drop) {
            var d = Vector3.down * drop;
            m.Of(sheet, Stuff.Fabric).Round(new Vector3(0f, 0.41f, -1.95f) + d, new Vector3(2.2f, 0.3f, 2.22f), 0.09f, null, 4);
            foreach (var s in new[] { -1f, 1f }) {
                m.Of(sheet, Stuff.Fabric).Pillow(new Vector3(s * 0.53f, 0.67f, -2.72f) + d, new Vector3(0.82f, 0.24f, 0.52f), Quaternion.Euler(-14f, s * 3f, 0f));
                m.Of(second, Stuff.Fabric).Pillow(new Vector3(s * 0.54f, 0.9f, -2.94f) + d, new Vector3(0.8f, 0.24f, 0.54f), Quaternion.Euler(-62f, s * -3f, s * 2f));
                m.Of(cushion, Stuff.Fabric).Pillow(new Vector3(s * 0.98f, 0.74f, -2.62f) + d, new Vector3(0.4f, 0.17f, 0.4f), Quaternion.Euler(-48f, s * -28f, s * 9f));
            }
        }

        protected void Covers(Color duvet, Color fold, Color throw_, float drop) => Show("Coberta", Quilt(duvet, fold, throw_), _room).localPosition = Vector3.down * drop;

        /// <summary>Uma cúpula de vidro com gomos de metal e a mureta em volta. O vidro é uma malha à parte.</summary>
        /// <param name="way">O lado direito fica aberto, para um caminho que sai dali.</param>
        /// <param name="middle">Onde ela fica, e virada para onde.</param>
        protected Material Bubble(RoomMesh m, float r, float high, Color metal, Color wall, float wet, bool way = false, Vector3 middle = default, Quaternion? turn = null) {
            var q = turn ?? Quaternion.identity;
            m.From(middle, q);
            Vector3 On(float a, float b, float k = 1f) => new Vector3(Mathf.Sin(a) * Mathf.Cos(b) * r * k, Mathf.Sin(b) * high * k, Mathf.Cos(a) * Mathf.Cos(b) * r * k);
            const int ribs = 12, bends = 14;
            m.Of(metal, Stuff.Plain, 0.7f);
            for (var i = 0; i < ribs; i++) {
                var line = new Vector3[bends + 1];
                for (var k = 0; k <= bends; k++) line[k] = On((i + 0.5f) * Mathf.PI * 2f / ribs, Mathf.PI * 0.46f * k / bends);
                m.Tube(6, 0.04f, 0.022f, line);
            }
            foreach (var (b, thick) in new[] { (0.46f * Mathf.PI, 0.03f), (0.30f * Mathf.PI, 0.02f) }) {
                var ring = new Vector3[49];
                for (var i = 0; i < 49; i++) ring[i] = On(i * Mathf.PI * 2f / 48f, b);
                m.Tube(6, thick, thick, ring);
            }
            Around(m.Of(wall, Stuff.Plain, 0.3f), way ? Mathf.Asin(0.64f / r) : 0f, new Vector2(r + 0.1f, -0.4f), new Vector2(r + 0.1f, 0.40f), new Vector2(r + 0.08f, 0.44f), new Vector2(r - 0.16f, 0.44f), new Vector2(r - 0.18f, 0.40f), new Vector2(r - 0.18f, 0f));
            var glass = Outer(Air.Glass);
            glass.SetVector("_Round", new Vector4(r, high, 0f, 0f));
            glass.SetFloat("_Wet", wet);
            if (way) glass.SetVector("_Gap", new Vector4(1f, 0f, 0.62f, WayTop));
            Show("Vidro da cúpula", new RoomMesh().Sheet((u, v) => On(u * Mathf.PI * 2f, v * Mathf.PI * 0.499f, 1.005f), 72, 20, Vector2.one).Make("Vidro da cúpula"), glass).SetLocalPositionAndRotation(middle, q);
            m.From(Vector3.zero, Quaternion.identity);
            // O corpo não passa do vidro.
            for (var i = 0; i < 24; i++) {
                if (way && i == 6) continue;
                var a = i * Mathf.PI / 12f;
                Block("Mureta", middle + q * new Vector3(Mathf.Sin(a) * (r + 0.02f), 1.5f, Mathf.Cos(a) * (r + 0.02f)), new Vector3(1.2f, 3f, 0.4f)).localRotation = q * Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
            }
            return glass;
        }

        /// <summary>A altura do vão que sai da cúpula.</summary>
        protected const float WayTop = 2.24f;

        /// <summary>O mesmo que Turned, com um vão do lado direito. gap: metade dele, em radianos.</summary>
        protected static RoomMesh Around(RoomMesh m, float gap, params Vector2[] line) => m.Sheet((u, v) => {
            var s = v * (line.Length - 1);
            var k = Mathf.Min(line.Length - 2, Mathf.FloorToInt(s));
            var p = Vector2.Lerp(line[k], line[k + 1], s - k);
            var a = Mathf.Lerp(gap, Mathf.PI * 2f - gap, u);
            return new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x);
        }, 72, line.Length - 1, new Vector2(line[0].x * 6f, line[line.Length - 1].y));

        /// <summary>O portal do vão: dois lados e um arco, com o miolo livre.</summary>
        protected void Portal(RoomMesh m, float from, float to, Color wall, Color metal) {
            const float half = 0.60f, thick = 0.13f, spring = WayTop - half;
            // O contorno de dentro e o de fora, de um pé ao outro.
            Vector2 In(float u) => u < 0.25f ? new Vector2(-half, spring * u * 4f) : u > 0.75f ? new Vector2(half, spring * (1f - u) * 4f) : new Vector2(-half * Mathf.Cos((u - 0.25f) * 2f * Mathf.PI), spring + half * Mathf.Sin((u - 0.25f) * 2f * Mathf.PI));
            Vector2 Out(float u) => u < 0.25f ? new Vector2(-half - thick, spring * u * 4f) : u > 0.75f ? new Vector2(half + thick, spring * (1f - u) * 4f) : new Vector2(-(half + thick) * Mathf.Cos((u - 0.25f) * 2f * Mathf.PI), spring + (half + thick) * Mathf.Sin((u - 0.25f) * 2f * Mathf.PI));
            m.Of(wall, Stuff.Plain, 0.3f);
            foreach (var shape in new Func<float, Vector2>[] { In, Out }) m.Sheet((u, v) => { var p = shape(u); return new Vector3(Mathf.Lerp(from, to, v), p.y, p.x); }, 40, 1, new Vector2(5f, to - from));
            foreach (var x in new[] { from, to }) {
                m.Of(wall, Stuff.Plain, 0.3f).Sheet((u, v) => { var p = Vector2.Lerp(In(u), Out(u), v); return new Vector3(x, p.y, p.x); }, 40, 1, new Vector2(5f, thick));
                var line = new Vector3[41];
                for (var i = 0; i <= 40; i++) { var p = Vector2.Lerp(In(i / 40f), Out(i / 40f), 0.5f); line[i] = new Vector3(x, p.y, p.x); }
                m.Of(metal, Stuff.Plain, 0.9f).Tube(6, 0.022f, 0.022f, line);
            }
            foreach (var s in new[] { -1f, 1f }) Block("Portal", new Vector3((from + to) * 0.5f, 1.5f, s * (half + thick * 0.5f)), new Vector3(to - from, 3f, thick));
            Block("Portal", new Vector3((from + to) * 0.5f, WayTop + 0.3f, 0f), new Vector3(to - from, 0.6f, 1.4f));
        }

        /// <summary>A entrada da cúpula: um vão com a porta, do lado esquerdo.</summary>
        protected void Hatch(RoomMesh m, float r, float z, Color wall, Color door, Color metal) {
            var x = -r + 1f;
            m.Of(wall, Stuff.Plain, 0.3f).Round(new Vector3(x - 0.75f, 1.12f, z), new Vector3(1.5f, 2.26f, 1.36f), 0.12f, null, 4);
            m.Of(door, Stuff.Plain, 0.35f).Round(new Vector3(x + 0.01f, 1.02f, z), new Vector3(0.05f, 2.02f, 0.92f), 0.02f);
            m.Of(metal, Stuff.Plain, 0.9f).Ball(new Vector3(x + 0.045f, 1.45f, z), new Vector3(0.02f, 0.19f, 0.19f), 0f, 0, 22);
            m.Of(new Color(0.9f, 0.86f, 0.74f), Stuff.Paper).Ball(new Vector3(x + 0.055f, 1.45f, z), new Vector3(0.018f, 0.155f, 0.155f), 0f, 0, 22);
            m.Of(metal, Stuff.Plain, 0.9f).Round(new Vector3(x + 0.07f, 1f, z - 0.36f), new Vector3(0.05f, 0.18f, 0.035f), 0.016f);
            Block("Entrada", new Vector3(x - 0.5f, 1.2f, z), new Vector3(1f, 2.4f, 1.3f));
        }

        /// <summary>A coberta de gomos, que cai pelos lados e pelos pés, e a manta por cima.</summary>
        private static Mesh Quilt(Color cream, Color linen, Color wine) {
            var m = new RoomMesh();
            Vector3 Lay(float s, float w, float lift) {
                // s: de um lado ao outro. w: do peito aos pés. O que passa da beirada desce.
                const float edge = 1.09f, foot = 1.33f;
                float over = Mathf.Max(0f, Mathf.Abs(s) - edge), past = Mathf.Max(0f, w - foot), drop = Mathf.Sqrt(over * over + past * past);
                var round = Mathf.Min(drop, 0.1f);
                var puff = 0.045f * Mathf.Pow(Mathf.Abs(Mathf.Sin(s * Mathf.PI / 0.36f) * Mathf.Sin((w + 0.05f) * Mathf.PI / 0.36f)), 0.4f);
                var wave = 0.02f * Mathf.Sin(s * 4.1f + w * 2.3f) + 0.014f * Mathf.Sin(s * 9f - w * 5f);
                float hang = Mathf.Max(0f, drop - 0.06f), side = drop > 0f ? over / drop : 0f, end = drop > 0f ? past / drop : 0f;
                var out_ = round * 0.75f + lift + (drop > 0.05f ? 0.022f * Mathf.Sin(w * 11f + s * 9f) * Mathf.Min(1f, hang * 4f) + puff * 0.6f : 0f);
                var up = 0.60f + lift + (drop > 0.05f ? 0f : puff + wave) - hang;
                return new Vector3(Mathf.Sign(s) * (Mathf.Min(Mathf.Abs(s), edge) + side * out_), up, -2.17f + Mathf.Min(w, foot) + end * out_);
            }
            m.Of(cream, Stuff.Duvet).Sheet((u, v) => Lay(Mathf.Lerp(-1.45f, 1.45f, u), v * 1.7f, 0f), 96, 62, new Vector2(2.9f, 1.7f));
            // A dobra virada para fora, da cor do lençol.
            m.Of(linen, Stuff.Duvet).Sheet((u, v) => {
                var a = v * Mathf.PI * 1.15f;
                var p = Lay(Mathf.Lerp(-1.44f, 1.44f, u), 0.12f, 0f);
                return p + new Vector3(0f, 0.045f * (1f - Mathf.Cos(a)) * 0.55f - 0.012f, -0.12f - 0.05f * Mathf.Sin(a) + 0.24f * Mathf.Max(0f, v - 0.45f));
            }, 72, 12, new Vector2(2.9f, 0.3f));
            m.Of(wine, Stuff.Duvet).Sheet((u, v) => Lay(Mathf.Lerp(-1.5f, 1.5f, u), 0.9f + v * 0.45f + 0.03f * Mathf.Sin(u * 6f), 0.022f + 0.008f * Mathf.Sin(v * 24f)), 96, 20, new Vector2(3f, 0.42f));
            return m.Make("Coberta");
        }
    }
}
