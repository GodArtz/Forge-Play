using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace GodArtz.Forge.Play {
    /// <summary>O lado de fora da Cúpula das Estrelas: a torre, a passarela sobre as nuvens, o mirante do telescópio e o ninho da lua, com a outra cama.</summary>
    internal sealed partial class StarRoom {
        private const float DeckR = 2.7f, NestR = 3.1f, Half = 0.78f, Shell = 2.75f, ShellHigh = 2.95f, Mist = -4.7f;
        private static readonly Vector3 Deck = new Vector3(12.5f, 0f, 3f), Nest = new Vector3(21f, 0f, -2f), Great = Deck + new Vector3(0.35f, 0f, 1.15f);
        /// <summary>A lua, a mesma de FwMoon em ForgeWorld.cginc.</summary>
        private static readonly Vector3 MoonWay = new Vector3(0.252f, 0.225f, -0.941f);
        private static readonly Vector3[][] Ways = {
            new[] { new Vector3(5.2f, 0f, 0f), new Vector3(7.2f, 0f, 0f), new Vector3(8.2f, 0f, 2.5f), Deck + new Vector3(-2.55f, 0f, -0.3f) },
            new[] { Deck + new Vector3(2.45f, 0f, -1.15f), new Vector3(16.65f, 0f, 1.05f), new Vector3(16.65f, 0f, -3.98f), Nest + new Vector3(-2.75f, 0f, -1.25f) }
        };
        private static readonly Color stone = new Color(0.30f, 0.32f, 0.40f), rock = new Color(0.17f, 0.18f, 0.23f), plank = new Color(0.36f, 0.26f, 0.22f), bronze = new Color(0.66f, 0.52f, 0.30f), night = new Color(0.12f, 0.14f, 0.23f), milk = new Color(0.70f, 0.72f, 0.82f), mauve = new Color(0.44f, 0.40f, 0.58f), honey = new Color(1f, 0.80f, 0.52f);
        private readonly List<Vector3> _lamps = new List<Vector3>();
        private Material _yard, _splash, _pour, _nestSparks;

        /// <summary>Um ponto da passarela: sobe um pouco no meio, como ponte.</summary>
        private static Vector3 Way(int k, float t) {
            var w = Ways[k];
            var s = 1f - t;
            return w[0] * (s * s * s) + w[1] * (3f * s * s * t) + w[2] * (3f * s * t * t) + w[3] * (t * t * t) + Vector3.up * (0.24f * Mathf.Sin(Mathf.PI * t) * Mathf.Sin(Mathf.PI * t));
        }
        private static Vector3 Side(int k, float t) {
            var d = Way(k, Mathf.Min(1f, t + 0.01f)) - Way(k, Mathf.Max(0f, t - 0.01f));
            d.y = 0f;
            return Vector3.Cross(Vector3.up, d.normalized);
        }
        private static Vector3 Ring(Vector3 middle, float r, float yaw) => middle + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * r;

        private void Skyway() {
            _yard = Mat("Room");
            var m = new RoomMesh();
            Tower(m);
            foreach (var k in new[] { 0, 1 }) {
                const int many = 30;
                for (var i = 0; i < many; i++) {
                    // Cada tábua é cortada na medida da curva: nenhuma monta na outra nem abre um vão.
                    float t0 = i / (float)many, t1 = (i + 0.93f) / many;
                    m.Of(plank * (0.82f + 0.30f * Mathf.PerlinNoise(i * 1.7f, k * 5f)), Stuff.Log, 0.22f);
                    foreach (var low in new[] { 0f, 0.055f }) m.Sheet((u, v) => { var t = Mathf.Lerp(t0, t1, v); return Way(k, t) + Side(k, t) * ((u * 2f - 1f) * (Half + 0.04f)) + Vector3.down * low; }, 1, 1, new Vector2(1.6f, 0.18f));
                    foreach (var t in new[] { t0, t1 }) m.Sheet((u, v) => Way(k, t) + Side(k, t) * ((u * 2f - 1f) * (Half + 0.04f)) + Vector3.down * (0.055f * v), 1, 1, new Vector2(1.6f, 0.05f));
                    foreach (var s in new[] { -1f, 1f }) m.Sheet((u, v) => { var t = Mathf.Lerp(t0, t1, u); return Way(k, t) + Side(k, t) * (s * (Half + 0.04f)) + Vector3.down * (0.055f * v); }, 1, 1, new Vector2(0.18f, 0.05f));
                }
                foreach (var s in new[] { -1f, 1f }) {
                    var beam = new Vector3[13];
                    for (var i = 0; i < 13; i++) beam[i] = Way(k, i / 12f) + Side(k, i / 12f) * (s * (Half - 0.12f)) + Vector3.down * 0.13f;
                    m.Of(bronze * 0.6f, Stuff.Plain, 0.6f).Tube(8, 0.055f, 0.055f, beam);
                    var line = new List<Vector3>();
                    for (var i = 0; i <= 5; i++) line.Add(Way(k, i / 5f) + Side(k, i / 5f) * (s * Half));
                    Rail(m, line, s > 0f ? 1 : 0);
                }
                for (var i = 0; i < 10; i++) {
                    Vector3 a = Way(k, i / 10f), b = Way(k, (i + 1) / 10f);
                    Block("Passarela", (a + b) * 0.5f + Vector3.down * 0.2f, new Vector3(Half * 2f + 0.2f, 0.4f, (b - a).magnitude + 0.12f)).localRotation = Quaternion.LookRotation(b - a);
                }
            }
            // O mirante e o piso do ninho: tábuas em volta de uma rosa de latão.
            foreach (var (at, r) in new[] { (Deck, DeckR), (Nest, NestR) }) {
                m.Of(plank * 0.92f, Stuff.Planks, 0.35f).Disc(at + Vector3.down * 0.02f, r, r, 0.02f);
                m.Of(stone * 0.8f, Stuff.Plain, 0.3f).Turned(at, 64, new Vector2(r - 0.02f, 0.004f), new Vector2(r + 0.10f, 0f), new Vector2(r + 0.12f, -0.10f), new Vector2(r + 0.02f, -0.18f), new Vector2(r * 0.80f, -0.62f));
                foreach (var ring in new[] { r - 0.30f, r - 0.36f }) m.Of(bronze, Stuff.Plain, 0.9f).Turned(at, 64, new Vector2(ring - 0.012f, 0.005f), new Vector2(ring + 0.012f, 0.005f));
                Spire(m, at + Vector3.down * 0.5f, r * 0.84f, r * 1.75f, r > 3f ? 3 : 8);
                Block("Piso", at + Vector3.down * 0.25f, new Vector3(r * 2f, 0.5f, r * 2f));
            }
            Arc(m, Deck, DeckR - 0.10f, 134f, 244.5f, 5, 1);
            Arc(m, Deck, DeckR - 0.10f, 282f, 456f, 8, 0);
            Arc(m, Nest, NestR - 0.10f, 97f, 230f, 7, 1);
            Lookout(m);
            Cradle(m);
            foreach (var p in _lamps) Star(m, p, 0.105f, 4f);
            m.Bake((p, n) => {
                var sum = 0f;
                foreach (var l in _lamps) {
                    var to = l - p;
                    float d2 = to.sqrMagnitude, fall = Mathf.Clamp01(1f - Mathf.Sqrt(d2) / 4.2f);
                    sum += fall * fall / (0.22f + d2) * Mathf.Clamp01(Vector3.Dot(n, to.normalized) * 0.8f + 0.2f);
                }
                var in_ = p - Nest;
                var under = in_.z > -0.3f && in_.y > -0.2f && new Vector2(in_.x, in_.z).magnitude < Shell - 0.03f ? 0.8f : 0f;
                return new Vector4(sum, sum, sum, under);
            });
            Show("Passarela", m.Make("Passarela"), _yard);
            Clouds();
            Flock();

            var hits = new List<Vector3>();
            var dice = new Random(41);
            float N() => (float)dice.NextDouble();
            for (var i = 0; i < 260; i++) { var k = i % 2; var t = N(); hits.Add(Way(k, t) + Side(k, t) * ((N() * 2f - 1f) * Half) + Vector3.up * 0.012f); }
            for (var i = 0; i < 300; i++) {
                var p = Ring(i % 2 == 0 ? Deck : Nest, Mathf.Sqrt(N()) * 2.75f, N() * 360f) + Vector3.up * 0.012f;
                if (i % 2 == 0 ? (p - Deck).magnitude < 2.6f : p.z < Nest.z - 0.1f) hits.Add(p);
            }
            for (var i = 0; i < 150; i++) hits.Add(Ring(Vector3.zero, Reach + 0.2f + 0.7f * N(), N() * 360f) + Vector3.up * 0.02f);
            _splash = Rain(new RoomRain { at = new Vector3(9f, -1f, 0f), size = new Vector3(34f, 4f, 16f), many = 0, hits = hits });

            var stars = new List<Vector3>();
            for (var i = 0; i < 150; i++) stars.Add(Canopy(N(), 0.12f + 0.86f * Mathf.Sqrt(N()), Shell - 0.05f, ShellHigh - 0.05f));
            _nestSparks = Lit(0, new Color(1f, 0.90f, 0.72f));
            Show("Estrelas do ninho", new RoomMesh().Sparks(stars, 0.085f).Make("Estrelas do ninho"), _nestSparks);
            Signs();
            Dwellers();
        }

        // Peças de fora ---------------------------------------------------------------------------

        /// <summary>Uma grade: balaústres de latão, corrimão de madeira, dois cabos e uma estrela acesa num poste sim, outro não.</summary>
        private void Rail(RoomMesh m, List<Vector3> line, int odd) {
            for (var i = 0; i < line.Count; i++) {
                m.Of(bronze * 0.8f, Stuff.Plain, 0.8f).Turned(line[i], 10, new Vector2(0.045f, 0f), new Vector2(0.040f, 0.03f), new Vector2(0.020f, 0.06f), new Vector2(0.018f, 0.92f), new Vector2(0.030f, 0.95f), new Vector2(0.030f, 1.0f));
                if (i % 2 != odd || i == 0 || i == line.Count - 1) continue;
                m.Of(bronze * 0.8f, Stuff.Plain, 0.8f).Tube(6, 0.013f, 0.013f, line[i] + Vector3.up * 1f, line[i] + Vector3.up * 1.30f);
                _lamps.Add(line[i] + Vector3.up * 1.42f);
            }
            var top = new Vector3[(line.Count - 1) * 4 + 1];
            foreach (var (high, sag, thick, color) in new[] { (1.02f, 0f, 0.036f, plank * 0.9f), (0.70f, 0.05f, 0.011f, milk * 0.7f), (0.38f, 0.05f, 0.011f, milk * 0.7f) }) {
                for (var i = 0; i < top.Length; i++) {
                    int a = Mathf.Min(i / 4, line.Count - 2);
                    var t = (i - a * 4) / 4f;
                    top[i] = Vector3.Lerp(line[a], line[a + 1], t) + Vector3.up * (high - sag * 4f * t * (1f - t));
                }
                m.Of(color, high > 1f ? Stuff.Log : Stuff.Plain, 0.25f).Tube(high > 1f ? 9 : 5, thick, thick, top);
            }
            for (var i = 1; i < line.Count; i++) {
                Vector3 a = line[i - 1], b = line[i], way = b - a;
                way.y = 0f;
                var t = Block("Grade", (a + b) * 0.5f + Vector3.up * 3f, new Vector3(0.08f, 7f, way.magnitude + 0.06f));
                t.localRotation = Quaternion.LookRotation(way);
                t.gameObject.layer = 2;
            }
        }

        private void Arc(RoomMesh m, Vector3 middle, float r, float from, float to, int parts, int odd) {
            var line = new List<Vector3>();
            for (var i = 0; i <= parts; i++) line.Add(Ring(middle, r, Mathf.Lerp(from, to, i / (float)parts)));
            Rail(m, line, odd);
        }

        /// <summary>Uma estrela de cinco pontas com volume, que acende.</summary>
        private static void Star(RoomMesh m, Vector3 at, float r, float ink) => m.Of(honey * 1.9f, Stuff.Glow, ink).Sheet((u, v) => {
            float a = u * Mathf.PI * 2f, saw = Mathf.Abs(Mathf.Repeat(u * 5f, 1f) * 2f - 1f), far = r * Mathf.Lerp(0.44f, 1f, saw * saw * 0.6f + saw * 0.4f) * Mathf.Sin(v * Mathf.PI);
            return at + new Vector3(Mathf.Sin(a + Mathf.PI) * far, Mathf.Cos(a + Mathf.PI) * -far, (v - 0.5f) * r * 0.62f);
        }, 30, 6, Vector2.one);

        /// <summary>Um pico de pedra que sobe das nuvens e segura o que está em cima.</summary>
        private static void Spire(RoomMesh m, Vector3 top, float r, float wide, int seed) => m.Of(rock, Stuff.Snowy).Sheet((u, v) => {
            float a = u * Mathf.PI * 2f, x = Mathf.Cos(a), z = Mathf.Sin(a), y = v * 9f;
            var bump = Mathf.PerlinNoise(x * 1.6f + seed, z * 1.6f + y * 0.42f + seed) - 0.5f;
            var far = Mathf.Lerp(r, wide, v * v * 0.6f + v * 0.4f) * (1f + bump * 0.85f * Mathf.Min(1f, v * 4f)) + 0.22f * Mathf.Abs(Mathf.Sin(a * 5f + y * 0.7f + seed)) * Mathf.Min(1f, v * 5f);
            return top + new Vector3(x * far, -y, z * far);
        }, 42, 22, Vector2.one);

        /// <summary>A cúpula por fora: galeria, cornija, janelas acesas, a torre de pedra e o anel que gira no alto.</summary>
        private static void Tower(RoomMesh m) {
            m.Of(stone, Stuff.Plain, 0.3f).Turned(Vector3.zero, 72, new Vector2(Reach + 0.06f, 0.02f), new Vector2(Reach + 0.98f, 0f), new Vector2(Reach + 1.02f, -0.06f), new Vector2(Reach + 0.98f, -0.16f), new Vector2(Reach + 0.62f, -0.22f), new Vector2(Reach + 0.50f, -0.46f), new Vector2(Reach + 0.22f, -0.55f));
            m.Of(bronze, Stuff.Plain, 0.9f).Turned(Vector3.zero, 72, new Vector2(Reach + 1.035f, -0.05f), new Vector2(Reach + 1.05f, -0.08f), new Vector2(Reach + 1.035f, -0.11f));
            m.Of(stone * 0.85f, Stuff.Stone, 0.1f).Sheet((u, v) => {
                float a = u * Mathf.PI * 2f, r = Reach + 0.22f + 0.45f * v * v;
                return new Vector3(Mathf.Cos(a) * r, -0.55f - v * 2.7f, Mathf.Sin(a) * r);
            }, 72, 4, new Vector2(30f, 2.7f));
            for (var i = 0; i < 16; i++) {
                var q = Quaternion.Euler(0f, i * 22.5f + 11.25f, 0f);
                // As mísulas que seguram a galeria, e entre elas uma janela de topo redondo.
                m.Of(stone, Stuff.Plain, 0.2f).Round(q * new Vector3(0f, -0.52f, Reach + 0.55f), new Vector3(0.16f, 0.62f, 0.62f), 0.05f, q * Quaternion.Euler(24f, 0f, 0f), 2);
                var w = Quaternion.Euler(0f, i * 22.5f, 0f);
                m.Of(bronze * 0.7f, Stuff.Plain, 0.5f).Round(w * new Vector3(0f, -1.72f, Reach + 0.28f), new Vector3(0.56f, 1.02f, 0.12f), 0.05f, w, 2);
                m.Of(honey * 0.95f, Stuff.Glow, 5f).Round(w * new Vector3(0f, -1.72f, Reach + 0.325f), new Vector3(0.44f, 0.90f, 0.05f), 0.02f, w, 1);
                m.Of(bronze * 0.7f, Stuff.Plain, 0.5f).Box(w * new Vector3(0f, -1.72f, Reach + 0.355f), new Vector3(0.03f, 0.90f, 0.02f), w).Box(w * new Vector3(0f, -1.60f, Reach + 0.355f), new Vector3(0.44f, 0.03f, 0.02f), w);
            }
            Spire(m, new Vector3(0f, -3f, 0f), Reach + 0.7f, 8.5f, 5);
            // O remate no alto do vidro.
            m.Of(bronze, Stuff.Plain, 0.9f).Turned(new Vector3(0f, High * 0.985f, 0f), 24, new Vector2(0.62f, 0f), new Vector2(0.50f, 0.10f), new Vector2(0.16f, 0.16f), new Vector2(0.07f, 0.30f), new Vector2(0.05f, 0.55f), new Vector2(0.001f, 0.56f));
        }

        private void Lookout(RoomMesh m) {
            // O pilar do telescópio grande; o tubo é uma peça que se mexe.
            m.Of(stone, Stuff.Plain, 0.35f).Turned(new Vector3(Great.x, 0f, Great.z), 28, new Vector2(0.46f, 0f), new Vector2(0.46f, 0.10f), new Vector2(0.30f, 0.16f), new Vector2(0.24f, 0.60f), new Vector2(0.20f, 1.05f), new Vector2(0.27f, 1.12f), new Vector2(0.27f, 1.20f), new Vector2(0.001f, 1.20f));
            m.Of(bronze, Stuff.Plain, 0.9f).Turned(new Vector3(Great.x, 1.12f, Great.z), 28, new Vector2(0.285f, 0f), new Vector2(0.29f, 0.03f), new Vector2(0.285f, 0.06f));
            // Um banco que olha para o telescópio.
            var b = Deck + new Vector3(-0.15f, 0f, -2.02f);
            m.Of(plank * 1.05f, Stuff.Log, 0.2f);
            foreach (var z in new[] { -0.13f, 0.02f, 0.17f }) m.Round(b + new Vector3(0f, 0.43f, z), new Vector3(1.5f, 0.045f, 0.13f), 0.015f, null, 2);
            foreach (var y in new[] { 0.62f, 0.78f }) m.Round(b + new Vector3(0f, y, -0.25f - (y - 0.6f) * 0.2f), new Vector3(1.5f, 0.12f, 0.035f), 0.014f, Quaternion.Euler(-10f, 0f, 0f), 2);
            foreach (var x in new[] { -0.62f, 0.62f }) m.Of(bronze * 0.7f, Stuff.Plain, 0.6f).Tube(7, 0.02f, 0.02f, b + new Vector3(x, 0f, 0.16f), b + new Vector3(x, 0.40f, 0.14f), b + new Vector3(x, 0.40f, -0.19f), b + new Vector3(x, 0.88f, -0.31f)).Tube(7, 0.02f, 0.02f, b + new Vector3(x, 0.40f, -0.17f), b + new Vector3(x, 0f, -0.22f));
            m.Of(mauve, Stuff.Fabric).Pillow(b + new Vector3(0.52f, 0.62f, -0.14f), new Vector3(0.36f, 0.14f, 0.36f), Quaternion.Euler(-66f, 0f, 6f));
            // A caixa das lanternas de papel.
            var c = Box_;
            m.Of(plank * 0.7f, Stuff.Log, 0.1f).Round(c + Vector3.up * 0.17f, new Vector3(0.62f, 0.34f, 0.42f), 0.02f, Quaternion.Euler(0f, 62f, 0f), 2);
            for (var i = 0; i < 3; i++) Paper(m, c + Quaternion.Euler(0f, 62f, 0f) * new Vector3((i - 1) * 0.19f, 0.32f + 0.02f * (i % 2), 0.02f * i), 0.62f, 6f);
        }
        private static readonly Vector3 Box_ = Deck + new Vector3(1.95f, 0f, 0.95f);

        /// <summary>Uma lanterna de papel, dessas que sobem.</summary>
        private static void Paper(RoomMesh m, Vector3 at, float size, float ink) {
            m.Of(new Color(1f, 0.66f, 0.34f) * 1.5f, Stuff.Glow, ink).Turned(at, 14, new Vector2(0.105f, 0f) * size, new Vector2(0.135f, 0.12f) * size, new Vector2(0.150f, 0.26f) * size, new Vector2(0.125f, 0.37f) * size, new Vector2(0.001f, 0.41f) * size);
            m.Of(bronze * 0.5f, Stuff.Plain).Turned(at, 14, new Vector2(0.108f, 0.01f) * size, new Vector2(0.108f, -0.012f) * size, new Vector2(0.098f, -0.012f) * size);
        }

        private static Vector3 Canopy(float u, float v, float r, float high) {
            float a = Mathf.Lerp(-97f, 97f, u) * Mathf.Deg2Rad, b = v * Mathf.PI * 0.5f;
            return Nest + new Vector3(Mathf.Sin(a) * Mathf.Cos(b) * r, Mathf.Sin(b) * high, Mathf.Cos(a) * Mathf.Cos(b) * r);
        }

        /// <summary>O ninho da lua: meia concha de cobre com o céu furado nela, e uma cama em lua crescente que olha para a lua de verdade.</summary>
        private void Cradle(RoomMesh m) {
            Color copper = new Color(0.40f, 0.26f, 0.20f), deep = new Color(0.10f, 0.12f, 0.24f);
            m.Of(copper, Stuff.Plain, 0.55f).Sheet((u, v) => Canopy(u, v, Shell, ShellHigh), 48, 18, new Vector2(8f, 4f));
            m.Of(deep, Stuff.Plaster).Sheet((u, v) => Canopy(u, v, Shell - 0.045f, ShellHigh - 0.045f), 48, 18, new Vector2(8f, 4f));
            for (var i = 0; i <= 8; i++) {
                var line = new Vector3[13];
                for (var k = 0; k <= 12; k++) line[k] = Canopy(i / 8f, k / 12f * 0.98f, Shell + 0.01f, ShellHigh + 0.01f);
                var edge = i is 0 or 8;
                m.Of(edge ? bronze : copper * 0.75f, Stuff.Plain, 0.8f).Tube(6, edge ? 0.05f : 0.022f, edge ? 0.05f : 0.014f, line);
            }
            m.Of(bronze, Stuff.Plain, 0.9f).Turned(Nest + Vector3.up * (ShellHigh - 0.02f), 18, new Vector2(0.16f, 0f), new Vector2(0.09f, 0.07f), new Vector2(0.03f, 0.12f), new Vector2(0.025f, 0.34f), new Vector2(0.001f, 0.36f));
            // Uma lua no alto do remate.
            Crescent(m, Nest + new Vector3(0f, ShellHigh + 0.55f, 0f), 0.24f, 0f);

            // A cama: o casco é a lua, a cabeceira é a ponta dela.
            Vector3 At(float x, float y, float z) => Nest + new Vector3(-x, y, -z);
            const float R = 2.0f;
            Vector3 Curve(float t, float r) { var a = Mathf.Lerp(-84f, 39f, t) * Mathf.Deg2Rad; return new Vector3(0f, 2.12f - Mathf.Cos(a) * r, Mathf.Sin(a) * r); }
            float Thick(float t) => 0.30f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(t * 0.93f + 0.035f, 0f, 1f)), 0.7f);
            m.Of(milk * 1.05f, Stuff.Plain, 0.45f);
            // O contorno do casco, por cima, por baixo e dos lados.
            m.Sheet((u, v) => {
                float a = u * Mathf.PI * 2f, c = Mathf.Cos(a), s = Mathf.Sin(a), x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.35f) * 0.96f, up = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.6f) * 0.5f + 0.5f;
                var p = Curve(v, R - Thick(v) * up);
                return At(x, p.y, p.z);
            }, 32, 40, new Vector2(4f, 4f));
            foreach (var s in new[] { -1f, 1f }) {
                var line = new Vector3[25];
                for (var i = 0; i < 25; i++) { var p = Curve(i / 24f, R - Thick(i / 24f) * 0.5f); line[i] = At(s * 0.972f, p.y, p.z); }
                m.Of(honey * 1.2f, Stuff.Glow, 0f).Tube(6, 0.014f, 0.014f, line);
            }
            foreach (var z in new[] { -0.75f, 0.55f }) m.Of(bronze * 0.8f, Stuff.Plain, 0.7f).Round(At(0f, 0.09f, z), new Vector3(1.5f, 0.18f, 0.12f), 0.04f, null, 2);
            m.Of(milk, Stuff.Fabric).Round(At(0f, 0.375f, -0.02f), new Vector3(1.80f, 0.20f, 2.28f), 0.08f, null, 4);
            foreach (var s in new[] { -1f, 1f }) {
                m.Of(milk * 1.05f, Stuff.Fabric).Pillow(At(s * 0.43f, 0.57f, -0.86f), new Vector3(0.72f, 0.20f, 0.46f), Quaternion.Euler(14f, s * 3f, 0f));
                m.Of(night * 2.1f, Stuff.Fabric).Pillow(At(s * 0.46f, 0.76f, -1.10f), new Vector3(0.62f, 0.20f, 0.46f), Quaternion.Euler(58f, s * -4f, 0f));
            }
            m.Of(bronze * 1.1f, Stuff.Fabric).Pillow(At(0f, 0.66f, -0.72f), new Vector3(0.42f, 0.15f, 0.30f), Quaternion.Euler(30f, 0f, 0f));
            m.Of(night * 1.9f, Stuff.Fabric).Sheet((u, v) => {
                float x = (u - 0.5f) * 2.16f, over = Mathf.Max(0f, Mathf.Abs(x) - 0.89f), z = -0.38f + v * 1.50f;
                float fold = 0.018f * Mathf.Sin(z * 9f + x * 2.2f) + 0.012f * Mathf.Sin(x * 11f + z * 4f);
                return At(Mathf.Clamp(x, -0.92f, 0.92f) + Mathf.Sign(x) * over * 0.12f, 0.515f + fold - over * 1.1f + 0.03f * Mathf.Exp(-(v - 0.02f) * (v - 0.02f) * 700f), z);
            }, 44, 30, new Vector2(2.2f, 1.5f));
            m.Of(mauve, Stuff.Fur).Sheet((u, v) => {
                float x = (u - 0.5f) * 2.2f, over = Mathf.Max(0f, Mathf.Abs(x) - 0.90f);
                return At(Mathf.Clamp(x, -0.94f, 0.94f) + Mathf.Sign(x) * over * 0.12f, 0.548f - over + 0.012f * Mathf.Sin(x * 14f + v * 5f), 0.46f + v * 0.56f);
            }, 36, 8, new Vector2(2.2f, 0.56f));
            // Tapete, mesinha com a lua que acende e uma pilha de livros.
            m.Of(deep * 1.7f, Stuff.Fur).Disc(Nest + new Vector3(0f, 0.004f, -0.5f), 2.1f, 1.75f, 0.022f, 0.05f);
            m.Of(milk * 0.55f, Stuff.Fur).Disc(Nest + new Vector3(0f, 0.010f, -0.5f), 1.92f, 1.58f, 0.022f, 0.05f);
            m.Of(deep * 1.7f, Stuff.Fur).Disc(Nest + new Vector3(0f, 0.016f, -0.5f), 1.84f, 1.50f, 0.022f, 0.05f);
            var t_ = Stand;
            m.Of(plank, Stuff.Log, 0.3f).Turned(new Vector3(t_.x, 0f, t_.z), 24, new Vector2(0.17f, 0f), new Vector2(0.15f, 0.03f), new Vector2(0.03f, 0.06f), new Vector2(0.03f, 0.40f), new Vector2(0.23f, 0.43f), new Vector2(0.23f, 0.46f), new Vector2(0.001f, 0.46f));
            Crescent(m, t_ + new Vector3(0f, 0.19f, 0f), 0.15f, 0f);
            m.Of(bronze, Stuff.Plain, 0.9f).Turned(t_, 16, new Vector2(0.07f, 0f), new Vector2(0.06f, 0.015f), new Vector2(0.012f, 0.03f), new Vector2(0.010f, 0.07f));
            for (var i = 0; i < 4; i++) m.Of(new[] { mauve, night * 2f, copper, milk * 0.7f }[i], Stuff.Plain, 0.2f).Round(Nest + new Vector3(-1.42f, 0.03f + i * 0.045f, 1.15f), new Vector3(0.20f, 0.04f, 0.27f), 0.008f, Quaternion.Euler(0f, 20f + i * 17f, 0f), 2);
            // Estrelas de papel penduradas na beirada da concha.
            for (var i = 0; i < 7; i++) {
                Vector3 top = Canopy(i % 2 == 0 ? 0.02f : 0.98f, 0.42f + 0.075f * i, Shell - 0.06f, ShellHigh - 0.06f), low = top + Vector3.down * (0.25f + 0.10f * (i * 3 % 4));
                m.Of(milk * 0.5f, Stuff.Plain).Tube(4, 0.0025f, 0.0025f, top, low);
                Star(m, low + Vector3.down * 0.05f, 0.055f, 0f);
            }
        }
        private static readonly Vector3 Stand = Nest + new Vector3(1.38f, 0.46f, 0.98f);

        private static void Crescent(RoomMesh m, Vector3 at, float r, float ink) => m.Of(new Color(1f, 0.93f, 0.78f) * 2f, Stuff.Glow, ink).Sheet((u, v) => {
            float a = u * Mathf.PI * 2f, b = Mathf.Lerp(-140f, 140f, v) * Mathf.Deg2Rad, fat = r * 0.24f * Mathf.Cos(b * 0.64f);
            var mid = new Vector3(-Mathf.Cos(b), Mathf.Sin(b), 0f);
            return at + mid * r * 0.76f + (mid * Mathf.Cos(a) + Vector3.forward * Mathf.Sin(a)) * fat;
        }, 10, 26, Vector2.one);

        // O céu de perto --------------------------------------------------------------------------

        /// <summary>O mar de nuvens embaixo de tudo. As ondas dele são do shader.</summary>
        private void Clouds() {
            const int around = 112, rings = 64;
            var spots = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new List<int>();
            for (var j = 0; j <= rings; j++)
                for (var i = 0; i <= around; i++) {
                    float a = i * Mathf.PI * 2f / around, r = 1.5f + 400f * Mathf.Pow(j / (float)rings, 2.5f);
                    spots.Add(new Vector3(10f + Mathf.Sin(a) * r, Mist, Mathf.Cos(a) * r));
                    uv.Add(new Vector2(1f + 1.2f * Mathf.InverseLerp(20f, 70f, r) * Mathf.InverseLerp(330f, 120f, r), 0f));
                    if (i == 0 || j == 0) continue;
                    int b = j * (around + 1) + i, c = b - around - 1;
                    faces.AddRange(new[] { b, b - 1, c - 1, b, c - 1, c });
                }
            var m = new Mesh { name = "Mar de nuvens" };
            m.SetVertices(spots);
            m.SetUVs(0, uv);
            m.SetTriangles(faces, 0);
            m.bounds = new Bounds(new Vector3(0f, Mist, 0f), new Vector3(840f, 16f, 840f));
            m.UploadMeshData(true);
            Show("Mar de nuvens", m, Outer(Air.Clouds));
        }

        /// <summary>Um bando que passa longe, em V.</summary>
        private void Flock() {
            var spots = new List<Vector3>();
            var uv = new List<Vector2>();
            var who = new List<Vector2>();
            var faces = new List<int>();
            for (var k = 0; k < 11; k++) {
                void Part(params (float x, float y, float z, float lit)[] at) {
                    var first = spots.Count;
                    foreach (var p in at) { spots.Add(new Vector3(p.x, p.y, p.z)); uv.Add(new Vector2(Mathf.Abs(p.x), p.lit)); who.Add(new Vector2(k, 0f)); }
                    for (var i = 2; i < at.Length; i++) faces.AddRange(new[] { first, first + i - 1, first + i });
                }
                Part((0f, 0f, 0.62f, 0.6f), (0.07f, 0.03f, 0.1f, 1f), (0f, 0f, -0.5f, 0.6f), (-0.07f, 0.03f, 0.1f, 1f));
                foreach (var s in new[] { -1f, 1f }) {
                    Part((s * 0.05f, 0.02f, 0.18f, 1f), (s * 0.48f, 0.05f, 0.22f, 1f), (s * 0.48f, 0.03f, -0.06f, 0.5f), (s * 0.05f, 0f, -0.14f, 0.5f));
                    Part((s * 0.48f, 0.05f, 0.22f, 1f), (s * 1.02f, 0f, -0.04f, 0.8f), (s * 0.48f, 0.03f, -0.06f, 0.5f));
                }
            }
            var m = new Mesh { name = "Bando" };
            m.SetVertices(spots);
            m.SetUVs(0, uv);
            m.SetUVs(1, who);
            m.SetTriangles(faces, 0);
            m.bounds = new Bounds(Vector3.zero, new Vector3(160f, 20f, 160f));
            m.UploadMeshData(true);
            Show("Bando", m, Outer(Air.Flock));
        }
    }
}
