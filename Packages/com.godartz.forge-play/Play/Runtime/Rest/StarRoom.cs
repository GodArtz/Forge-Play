using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Cúpula das Estrelas: um teto de vidro acima das nuvens, com chuva leve que para quando o céu se abre.</summary>
    internal sealed partial class StarRoom : OuterRoom {
        private const float Reach = 4.6f, High = 4.1f, DoorZ = 0.3f, Turning = 260f, Watch = 100f;
        private static readonly Vector3 LampLeft = new Vector3(-1.62f, 0.70f, -2.8f), LampRight = new Vector3(1.62f, 0.70f, -2.8f), Moon = new Vector3(-2.75f, 0.34f, -1.35f), Scope = new Vector3(2.55f, 1.15f, 2.2f);
        private readonly Material _fairy, _glass;
        private readonly GameObject _string;
        private readonly Light _near;
        private float _watch;

        public override Vector3 Arrive => new Vector3(-2.6f, 0f, DoorZ);
        public override float ArriveYaw => 58f;

        public StarRoom(PlaySession session, Transform parent, Vector3 origin, Quaternion north, IEnumerable<Transform> scenery, Action rise) : base(session, parent, origin, north, scenery) {
            Voice = new RestVoice { window = new Vector3(0f, 3f, 0.5f), stars = new Vector3(0f, 3f, 1.5f) };
            var m = new RoomMesh();
            Furnish(m);
            _glass = Bubble(m, Reach, High, new Color(0.30f, 0.32f, 0.38f), new Color(0.20f, 0.22f, 0.30f), 1f, true);
            Portal(m, 3.66f, 5.25f, new Color(0.20f, 0.22f, 0.30f), new Color(0.62f, 0.52f, 0.34f));
            Study(m);
            Hatch(m, Reach, DoorZ, new Color(0.20f, 0.22f, 0.30f), new Color(0.12f, 0.14f, 0.22f), new Color(0.62f, 0.52f, 0.34f));
            Show("Observatório", m.Make("Observatório"), _room);
            Covers(new Color(0.20f, 0.23f, 0.36f), new Color(0.62f, 0.65f, 0.76f), new Color(0.44f, 0.40f, 0.58f), 0f);
            Dome(Air.Stars);
            var rain = new RoomRain { at = new Vector3(0f, -2.6f, 0f), size = new Vector3(22f, 10f, 22f), many = 3200, bright = 1.8f, follow = true, roofs = new[] { (new Vector4(3.7f, 5.25f, -0.7f, 0.7f), 2.4f), (new Vector4(Nest.x - 2.5f, Nest.x + 2.5f, Nest.z - 0.1f, Nest.z + 2.8f), 2.9f) }, round = new Vector4(Reach + 0.05f, High + 0.05f, 0f, 0f) };
            foreach (var r in new[] { 11f, 19f, 32f }) rain.Around(new Vector3(0f, -6f, 0f), r, 6f + r * 0.7f);
            _pour = Rain(rain);
            _pour.SetFloat("_Veil", 1f);
            Skyway();
            _fairy = Lit(0, new Color(0.78f, 0.84f, 1f));
            var bulbs = new List<Vector3>();
            for (var i = 0; i < 12; i++)
                for (var k = 0; k < 6; k++) {
                    float a = (i + 0.5f) * Mathf.PI / 6f, b = Mathf.PI * (0.10f + 0.055f * k), flat_ = Mathf.Cos(b) * (Reach - 0.07f);
                    bulbs.Add(new Vector3(Mathf.Sin(a) * flat_, Mathf.Sin(b) * (High - 0.07f), Mathf.Cos(a) * flat_));
                }
            _string = Show("Luzinhas", new RoomMesh().Sparks(bulbs, 0.10f).Make("Luzinhas"), _fairy).gameObject;

            _panel = new RestPanel(session, this, rise);
            _panel.Stand(new Vector3(1.68f, 1.1f, -1.92f), 62f);
            _near = Lamp("Luz de perto", new Vector3(0f, 1.7f, -2.4f), 6f);

            // Sobe de um móvel encostado na mureta, no lugar em que ficava o telescópio.
            Theatre(new Vector3(0f, 1.80f, 3.42f), 2.3f, 0.46f, new Color(0.12f, 0.14f, 0.23f), new Color(0.66f, 0.52f, 0.30f), 2);
            Block("Chão", new Vector3(0f, -0.25f, 0f), new Vector3(11f, 0.5f, 11f));
            foreach (var s in new[] { -1f, 1f }) Block("Criado-mudo", new Vector3(s * 1.62f, 0.25f, -2.8f), new Vector3(0.44f, 0.5f, 0.44f));
            Block("Telescópio", new Vector3(Scope.x, 0.6f, Scope.z), new Vector3(0.5f, 1.2f, 0.5f));
            Block("Lua", new Vector3(Moon.x, 0.35f, Moon.z), new Vector3(0.6f, 0.7f, 0.6f));
            Beds(BedTop);
            foreach (var x in new[] { -1.5f, 1.5f })
                Spots.Add(Lie(x < 0f ? "Espreguiçadeira da esquerda" : "Espreguiçadeira da direita", new Vector3(x, 0.37f, 1.2f), 0f, false, new Vector3(x * 0.35f, 0f, 1.4f), new Vector3(x, 0.19f, 1.85f), new Vector3(0.74f, 0.38f, 1.85f)));

            foreach (var p in new[] { LampLeft, LampRight }) Switch(p, Vector3.one * 0.38f, l => l.lamps, l => l.lamps = !l.lamps, "luas da cabeceira");
            Switch(Moon, Vector3.one * 0.68f, l => l.living, l => l.living = !l.living, "lua do chão");
            Switch(new Vector3(-Reach + 1.05f, 2.38f, DoorZ), new Vector3(0.3f, 0.24f, 1.1f), l => l.porch, l => l.porch = !l.porch, "luz da mureta");
            Add(() => new Bounds(Scope, new Vector3(0.5f, 0.9f, 0.9f)), () => _watch > 0f ? "Clique para deixar as nuvens voltarem" : "Clique para abrir as nuvens", Part);
            Acts.Add(new Act { name = "Abrir nuvens", hint = "O telescópio abre as nuvens por um tempo", on = () => _watch > 0f, use = Part });

            _at[0] = Spot(LampLeft, 5f);
            _at[1] = Spot(LampRight, 5f);
            _at[3] = Spot(new Vector3(0f, 3f, 0f), 6f);
            _at[4] = Spot(Moon, 5f);
            _at[5] = Spot(new Vector3(-2.6f, 0.5f, 2.6f), 5f);
            _at[6] = Spot(new Vector3(2.6f, 0.5f, 2.6f), 5f);
            _at[7] = Spot(new Vector3(2.9f, 0.5f, -1.6f), 4f);
            _clear = Rest.Look.rain == RestRain.Drizzle ? 1f : 0f;
            Ready(new Vector3(0f, 2.9f, -0.845f), new Vector4(-60f, 60f, -100f, 200f), new Vector4(-60f, 260f, 60f, 0f), new[] {
                new Vector4(0f, -1.95f, 1.12f, 1.12f), new Vector4(-1.62f, -2.8f, 0.2f, 0.2f), new Vector4(1.62f, -2.8f, 0.2f, 0.2f), new Vector4(-1.5f, 1.85f, 0.34f, 0.9f), new Vector4(1.5f, 1.85f, 0.34f, 0.9f),
                new Vector4(Scope.x, Scope.z, 0.12f, 0.12f), new Vector4(Moon.x, Moon.z, 0.12f, 0.12f), new Vector4(-Reach + 0.45f, DoorZ, 0.55f, 0.68f),
                new Vector4(Orrery.x, Orrery.z, 0.2f, 0.2f), new Vector4(-2.93f, -2.93f, 0.4f, 0.4f), new Vector4(2.93f, -2.93f, 0.4f, 0.4f)
            });
        }

        private static void Furnish(RoomMesh m) {
            Color navy = new Color(0.12f, 0.14f, 0.23f), blue = new Color(0.22f, 0.26f, 0.40f), pale = new Color(0.66f, 0.69f, 0.80f), brass = new Color(0.66f, 0.52f, 0.30f), lilac = new Color(0.44f, 0.40f, 0.58f), glow = new Color(0.94f, 0.95f, 1f) * 2.3f, black = new Color(0.05f, 0.05f, 0.07f);
            m.Of(new Color(0.23f, 0.20f, 0.24f), Stuff.Planks, 0.55f).Disc(Vector3.zero, Reach - 0.1f, Reach - 0.1f, 0f);
            // Uma rosa dos ventos no tapete redondo.
            m.Of(blue, Stuff.Fur).Disc(new Vector3(0f, 0f, 1.25f), 1.95f, 1.95f, 0.026f);
            // Cada ponta nasce num gomo de 45 graus só dela, então nenhuma passa por cima da outra. Metade clara, metade na sombra.
            const float bend = 0.46f, open = 0.4142f;
            for (var i = 0; i < 8; i++) {
                float a = i * Mathf.PI / 4f, far = i % 2 == 0 ? 1.62f : 1.12f;
                Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), s = new Vector3(d.z, 0f, -d.x), at = new Vector3(0f, 0.034f, 1.25f);
                foreach (var side in new[] { -1f, 1f }) {
                    var half = side;
                    m.Of((i % 2 == 0 ? pale * 0.8f : lilac) * (half < 0f ? 1f : 0.66f), Stuff.Fur).Sheet((u, v) => {
                        float along = v <= 0.5f ? bend * v * 2f : Mathf.Lerp(bend, far, v * 2f - 1f), wide = v <= 0.5f ? along * open : bend * open * (2f - v * 2f);
                        return at + d * along + s * ((half < 0f ? u - 1f : u) * wide);
                    }, 2, 8, new Vector2(0.4f, far));
                }
            }
            m.Of(brass, Stuff.Plain, 0.8f).Disc(new Vector3(0f, 0.034f, 1.25f), 0.085f, 0.085f, 0.006f);
            m.Of(navy, Stuff.Plain, 0.2f).Turned(new Vector3(0f, 0f, -1.95f), 56, new Vector2(1.5f, 0f), new Vector2(1.52f, 0.04f), new Vector2(1.52f, 0.2f), new Vector2(1.48f, 0.24f), new Vector2(0.001f, 0.24f));
            m.Of(brass, Stuff.Plain, 1f).Turned(new Vector3(0f, 0.12f, -1.95f), 56, new Vector2(1.522f, 0f), new Vector2(1.53f, 0.008f), new Vector2(1.522f, 0.016f));
            // Cabeceira baixa e curva: o céu fica livre.
            m.Of(blue, Stuff.Fabric);
            for (var i = -4; i <= 4; i++) { var a = i * 9.4f; var q = Quaternion.Euler(0f, a, 0f); m.Round(new Vector3(0f, 0.62f, -1.3f) + q * Vector3.back * 1.95f, new Vector3(0.335f, 0.82f, 0.17f), 0.075f, q, 4); }
            Bed(m, pale, pale * 0.9f, lilac, 0f);
            foreach (var p in new[] { LampLeft, LampRight }) {
                m.Of(navy * 1.3f, Stuff.Plain, 0.4f).Turned(new Vector3(p.x, 0f, p.z), 28, new Vector2(0.2f, 0f), new Vector2(0.2f, 0.47f), new Vector2(0.19f, 0.49f), new Vector2(0.001f, 0.49f));
                m.Of(brass, Stuff.Plain, 1f).Turned(new Vector3(p.x, 0.49f, p.z), 18, new Vector2(0.07f, 0f), new Vector2(0.06f, 0.02f), new Vector2(0.03f, 0.05f), new Vector2(0.05f, 0.08f));
                Glowing(p, 0.145f, p.x < 0f ? 0f : 1f);
            }
            m.Of(brass, Stuff.Plain, 1f).Turned(new Vector3(Moon.x, 0f, Moon.z), 26, new Vector2(0.17f, 0f), new Vector2(0.16f, 0.03f), new Vector2(0.1f, 0.07f));
            Glowing(Moon, 0.29f, 4f);
            // Lua com manchas: a cor de cada ponto vai na malha.
            void Glowing(Vector3 at, float r, float ink) => m.Of(glow, Stuff.Glow, ink).Sheet((u, v) => {
                float a = u * Mathf.PI * 2f, b = (v - 0.5f) * Mathf.PI;
                return at + new Vector3(Mathf.Cos(b) * Mathf.Cos(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Sin(a)) * r;
            }, 40, 26, Vector2.one, (u, v) => {
                float a = u * Mathf.PI * 2f, b = (v - 0.5f) * Mathf.PI;
                var n = Mathf.PerlinNoise(Mathf.Cos(b) * Mathf.Cos(a) * 1.7f + 9f, Mathf.Sin(b) * 1.7f + Mathf.Cos(b) * Mathf.Sin(a) * 1.3f + 9f);
                var c = glow * Mathf.Lerp(0.72f, 1.05f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.6f, n)));
                c.a = 1f;
                return c;
            });
            m.Of(navy * 1.4f, Stuff.Plain, 0.5f).Round(new Vector3(1.62f, 0.54f, -2.62f), new Vector3(0.18f, 0.1f, 0.07f), 0.02f);

            foreach (var x in new[] { -1.5f, 1.5f }) {
                m.Of(brass * 0.8f, Stuff.Plain, 0.7f).Round(new Vector3(x, 0.17f, 1.85f), new Vector3(0.74f, 0.07f, 1.85f), 0.03f);
                foreach (var a in new[] { -0.3f, 0.3f }) foreach (var z in new[] { 1.1f, 2.6f }) m.Box(new Vector3(x + a, 0.07f, z), new Vector3(0.035f, 0.14f, 0.035f));
                m.Of(blue, Stuff.Fabric).Round(new Vector3(x, 0.29f, 1.97f), new Vector3(0.7f, 0.15f, 1.6f), 0.065f, null, 4).Round(new Vector3(x, 0.47f, 1.07f), new Vector3(0.7f, 0.14f, 0.66f), 0.06f, Quaternion.Euler(48f, 0f, 0f), 4);
                m.Of(pale, Stuff.Fabric).Pillow(new Vector3(x, 0.56f, 1.07f), new Vector3(0.5f, 0.14f, 0.34f), Quaternion.Euler(46f, 0f, 0f));
                m.Of(lilac, Stuff.Fabric).Sheet((u, v) => {
                    float s = (v - 0.5f) * 1.25f, over = Mathf.Max(0f, Mathf.Abs(s) - 0.36f), fold = 0.011f * Mathf.Sin(u * 26f + v * 3f);
                    return new Vector3(x + Mathf.Clamp(s, -0.36f, 0.36f) + Mathf.Sign(s) * (over > 0f ? 0.012f + fold : 0f), 0.378f - over + (over > 0f ? 0f : fold * 0.4f), 2.4f + (u - 0.5f) * 0.6f);
                }, 28, 24, new Vector2(0.6f, 1.25f));
            }
            // Telescópio de latão apontado para o alto.
            var foot = new Vector3(Scope.x, 0f, Scope.z);
            for (var i = 0; i < 3; i++) { var a = (i * 120f + 30f) * Mathf.Deg2Rad; m.Of(new Color(0.24f, 0.13f, 0.08f), Stuff.Plain, 0.5f).Tube(7, 0.02f, 0.016f, foot + new Vector3(0f, 1f, 0f), foot + new Vector3(Mathf.Cos(a) * 0.3f, 0f, Mathf.Sin(a) * 0.3f)); }
            m.Of(brass, Stuff.Plain, 1f).Ball(foot + Vector3.up * 1.03f, Vector3.one * 0.055f, 0f, 0, 14);
            Vector3 aim = new Vector3(0.12f, 0.62f, 0.72f).normalized, on = foot + Vector3.up * 1.12f;
            m.Tube(18, 0.055f, 0.055f, on - aim * 0.36f, on + aim * 0.14f);
            m.Of(navy * 1.5f, Stuff.Plain, 0.8f).Tube(18, 0.068f, 0.075f, on + aim * 0.1f, on + aim * 0.6f);
            m.Of(brass, Stuff.Plain, 1f).Tube(18, 0.08f, 0.08f, on + aim * 0.56f, on + aim * 0.62f).Tube(12, 0.026f, 0.03f, on - aim * 0.36f, on - aim * 0.47f);
            m.Of(black, Stuff.Plain, 0.6f).Tube(12, 0.034f, 0.034f, on - aim * 0.46f, on - aim * 0.5f);
            // A linha de luz que corre na mureta.
            Around(m.Of(new Color(0.75f, 0.82f, 1f) * 1.6f, Stuff.Glow, 5f), 0.17f, new Vector2(Reach - 0.185f, 0.36f), new Vector2(Reach - 0.2f, 0.372f), new Vector2(Reach - 0.185f, 0.384f));
            m.Of(new Color(0.75f, 0.82f, 1f) * 1.6f, Stuff.Glow, 5f).Round(new Vector3(-Reach + 1.05f, 2.31f, DoorZ), new Vector3(0.05f, 0.04f, 0.9f), 0.018f);
        }

        /// <summary>O gabinete de quem estuda o céu: estantes baixas em arco, globo, cartas enroladas, o pé do planetário, o trilho da fenda no vidro e o anel de latão no chão.</summary>
        private void Study(RoomMesh m) {
            Color wood = new Color(0.24f, 0.14f, 0.10f), brass = bronze;
            var dice = new System.Random(27);
            float N() => (float)dice.NextDouble();
            foreach (var side in new[] { -1f, 1f }) {
                for (var i = 0; i < 5; i++) {
                    var q = Quaternion.Euler(0f, side * (117f + i * 7f), 0f);
                    Vector3 At(float x, float y, float z) => q * new Vector3(x, y, z);
                    const float wide = 0.52f, back = 4.37f, deep = 0.30f;
                    m.Of(wood, Stuff.Log, 0.25f);
                    foreach (var y in new[] { 0.05f, 0.40f, 0.775f }) m.Round(At(0f, y, back - deep * 0.5f), new Vector3(wide + (y > 0.7f ? 0.05f : 0f), 0.035f, deep + (y > 0.7f ? 0.04f : 0f)), 0.01f, q, 2);
                    m.Box(At(0f, 0.40f, back), new Vector3(wide, 0.76f, 0.02f), q);
                    if (i == 0) m.Box(At(-side * wide * 0.5f, 0.40f, back - deep * 0.5f), new Vector3(0.03f, 0.76f, deep), q);
                    if (i == 4 || i % 2 == 1) m.Box(At(side * wide * 0.5f, 0.40f, back - deep * 0.5f), new Vector3(0.03f, 0.76f, deep), q);
                    foreach (var y in new[] { 0.07f, 0.42f }) {
                        if (i == 2 && y < 0.1f) {
                            // Cartas do céu, enroladas.
                            for (var k = 0; k < 7; k++) m.Of(new Color(0.72f, 0.66f, 0.52f) * (0.8f + 0.3f * N()), Stuff.Plaster).Tube(9, 0.032f, 0.032f, At(-0.18f + (k % 4) * 0.09f + (k > 3 ? 0.045f : 0f), y + 0.035f + (k > 3 ? 0.062f : 0f), back - 0.28f), At(-0.18f + (k % 4) * 0.09f + (k > 3 ? 0.045f : 0f), y + 0.035f + (k > 3 ? 0.062f : 0f), back - 0.04f));
                            continue;
                        }
                        for (var x = -wide * 0.5f + 0.03f; x < wide * 0.5f - 0.05f;) {
                            float w = 0.022f + 0.026f * N(), h = 0.19f + 0.10f * N();
                            if (N() < 0.1f) { x += 0.07f; continue; }
                            var tint = new[] { new Color(0.22f, 0.26f, 0.44f), new Color(0.38f, 0.16f, 0.16f), new Color(0.44f, 0.38f, 0.26f), new Color(0.16f, 0.28f, 0.28f), new Color(0.36f, 0.30f, 0.46f) }[dice.Next(5)];
                            m.Of(tint * (0.8f + 0.4f * N()), Stuff.Plain, 0.15f).Box(At(x + w * 0.5f, y + h * 0.5f, back - 0.14f), new Vector3(w * 0.94f, h, 0.18f), q);
                            if (N() < 0.5f) m.Of(brass, Stuff.Plain, 0.9f).Box(At(x + w * 0.5f, y + h * 0.78f, back - 0.2305f), new Vector3(w * 0.94f, 0.008f, 0.002f), q);
                            x += w;
                        }
                    }
                }
                for (var i = 0; i < 3; i++) { var q = Quaternion.Euler(0f, side * (119f + i * 12f), 0f); Block("Estante", q * new Vector3(0f, 0.4f, 4.22f), new Vector3(0.95f, 0.8f, 0.34f)).localRotation = q; }
            }
            // O globo do céu, em cima da estante da direita.
            var globe = new Vector3(2.93f, 1.04f, -2.93f);
            m.Of(brass, Stuff.Plain, 0.9f).Turned(new Vector3(globe.x, 0.795f, globe.z), 20, new Vector2(0.10f, 0f), new Vector2(0.09f, 0.02f), new Vector2(0.02f, 0.04f), new Vector2(0.018f, 0.09f));
            m.Of(new Color(0.12f, 0.18f, 0.36f), Stuff.Plain, 0.7f).Ball(globe, Vector3.one * 0.15f, 0f, 0, 26);
            var ring = new Vector3[25];
            for (var i = 0; i < 25; i++) { var a = i * Mathf.PI / 12f; ring[i] = globe + Quaternion.Euler(0f, 45f, 23f) * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.17f; }
            m.Of(brass, Stuff.Plain, 0.9f).Tube(6, 0.008f, 0.008f, ring);
            for (var i = 0; i < 26; i++) { var d = new Vector3(N() - 0.5f, N() - 0.5f, N() - 0.5f).normalized; m.Of(brass * 1.3f, Stuff.Plain, 1f).Ball(globe + d * 0.150f, Vector3.one * (0.003f + 0.004f * N()), 0f, 0, 6); }
            foreach (var s in new[] { -1f, 1f }) m.Of(new Color(0.40f, 0.16f, 0.16f), Stuff.Plain, 0.2f).Round(new Vector3(2.35f, 0.815f + (s > 0f ? 0.035f : 0f), -3.42f), new Vector3(0.20f, 0.034f, 0.28f), 0.006f, Quaternion.Euler(0f, 145f + s * 9f, 0f), 1);
            // Uma almofada para o gato.
            m.Of(mauve, Stuff.Fabric).Pillow(new Vector3(-2.93f, 0.815f, -2.93f), new Vector3(0.46f, 0.07f, 0.40f), Quaternion.Euler(0f, 45f, 0f));
            // O pé do planetário e o sol dele.
            m.Of(wood, Stuff.Log, 0.3f).Turned(new Vector3(Orrery.x, 0f, Orrery.z), 28, new Vector2(0.30f, 0f), new Vector2(0.30f, 0.05f), new Vector2(0.10f, 0.12f), new Vector2(0.07f, 0.50f), new Vector2(0.12f, 0.72f), new Vector2(0.36f, 0.76f), new Vector2(0.36f, 0.80f), new Vector2(0.001f, 0.80f));
            m.Of(brass, Stuff.Plain, 0.9f).Turned(new Vector3(Orrery.x, 0.80f, Orrery.z), 28, new Vector2(0.34f, 0f), new Vector2(0.33f, 0.012f), new Vector2(0.05f, 0.02f), new Vector2(0.02f, 0.06f), new Vector2(0.014f, 0.18f));
            m.Of(new Color(1f, 0.80f, 0.46f) * 2.2f, Stuff.Glow, 4f).Ball(Orrery + Vector3.up * 0.045f, Vector3.one * 0.075f, 0f, 0, 20);
            Block("Planetário", new Vector3(Orrery.x, 0.45f, Orrery.z), new Vector3(0.62f, 0.9f, 0.62f));
            // Os dois trilhos da fenda, de uma ponta à outra do vidro.
            foreach (var x in new[] { -0.62f, 0.62f }) {
                var line = new Vector3[41];
                var k = Mathf.Sqrt(1f - x * x / (Reach * Reach));
                for (var i = 0; i < 41; i++) { var b = Mathf.Lerp(7f, 173f, i / 40f) * Mathf.Deg2Rad; line[i] = new Vector3(x, Mathf.Sin(b) * High * k, Mathf.Cos(b) * Reach * k); }
                m.Of(brass * 0.85f, Stuff.Plain, 0.9f).Tube(6, 0.030f, 0.030f, line);
            }
            // O anel do chão, com as marcas das horas.
            foreach (var r in new[] { 3.62f, 3.80f }) m.Of(brass, Stuff.Plain, 0.9f).Turned(Vector3.zero, 72, new Vector2(r - 0.012f, 0.0035f), new Vector2(r + 0.012f, 0.0035f));
            for (var i = 0; i < 48; i++) { var q = Quaternion.Euler(0f, i * 7.5f, 0f); m.Of(brass, Stuff.Plain, 0.9f).Box(q * new Vector3(0f, 0.002f, 3.71f), new Vector3(i % 4 == 0 ? 0.03f : 0.010f, 0.003f, i % 4 == 0 ? 0.13f : 0.07f), q); }
        }

        public override bool AtDoor(Vector3 feet) {
            var p = _root.InverseTransformPoint(feet);
            return p.x < -Reach + 1.5f && Mathf.Abs(p.z - DoorZ) < 0.42f;
        }

        protected override Hollow Space(Vector3 here) => new Vector2(here.x, here.z).magnitude < Reach + 0.3f ? new Hollow("Cúpula de vidro", 9.2f, 9.2f, 4.1f, 0.11f) : new Hollow("Observatório ao ar livre", 24f, 24f, 8f, 0.20f, 0.66f);

        protected override (float air, float outdoors) Live(float dt, Vector3 here, float ease) {
            _watch = Mathf.MoveTowards(_watch, 0f, dt);
            var t = Mathf.Repeat(_time, Turning);
            // Cada volta tem as suas partes: chuva mansa, pancada, chuva com lua, céu aberto e um chuvisco. Garoa: quase sempre aberto. Forte: pancadas, e a lua espia entre elas.
            var (sky, force) = Rest.Look.rain switch {
                RestRain.Heavy => t < 90f ? (0f, 1f) : t < 150f ? (0f, 1.35f) : t < 200f ? (0.40f, 0.8f) : (0f, 1f),
                RestRain.Drizzle => t < Turning - 90f ? (1f, 0.6f) : t < Turning - 35f ? (0.46f, 0.9f) : (0.2f, 0.7f),
                _ => t < 30f ? (0f, 0.8f) : t < 62f ? (0f, 1.6f) : t < 112f ? (0.44f, 0.9f) : t < 208f ? (1f, 0.6f) : t < 236f ? (0.5f, 0.6f) : (0f, 0.7f)
            };
            var want = _watch > 0f ? 1f : sky;
            _clear = Mathf.MoveTowards(_clear, want, dt / (_watch > 0f ? 9f : 22f));
            _force = Mathf.MoveTowards(_force, force, dt / 9f);
            // A chuva some antes de o céu abrir de todo.
            _rain = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.75f, _clear))) * _force;
            // O vento muda de lado e deita mais a chuva na pancada.
            float gust = 0.10f + 0.30f * Mathf.Max(0f, _force - 0.6f), turn = _time * 0.021f;
            _pour.SetVector("_Lean", new Vector4(Mathf.Cos(turn) * gust, Mathf.Sin(turn) * gust, 0f, 0f));
            Shader.SetGlobalFloat(Bow, Mathf.Clamp01(_rain * 2.6f) * Mathf.Clamp01((_clear - 0.24f) * 5f));
            Wander(dt, here);
            Voice.gate = new Vector3(GateX, 1.2f, 0f);
            Voice.gap = _outside ? 0f : _gap;
            return _outside ? (1f, 1f) : (0.30f + 0.4f * _gap, 0f);
        }

        private static readonly int Bow = Shader.PropertyToID("_FwBow");
        private float _force = 0.8f;

        public override void Dispose() {
            Shader.SetGlobalFloat(Bow, 0f);
            base.Dispose();
        }

        /// <summary>O telescópio: as nuvens se abrem, ou voltam.</summary>
        private void Part() {
            _watch = _watch > 0f ? 0f : Watch;
            Sounds.Once(RoomTunes.Touch, Scope);
        }

        protected override void Paint(RestLook look, ref Mood m) {
            var bolt = new Color(0.42f, 0.5f, 0.72f) * m.flash;
            var night = Color.Lerp(new Color(0.055f, 0.066f, 0.10f), new Color(0.085f, 0.105f, 0.185f), _clear) * Mathf.Lerp(0.45f, 1f, Rest.LampLeft);
            _glass.SetFloat("_Wet", _rain);
            _fog = new Color(0.052f, 0.064f, 0.100f, 0.008f);
            _sea = new Vector2(0f, 6f);
            _open = night * 1.9f + bolt * 0.8f;
            _open.a = 1f;
            _roof = new Vector4(900f, 901f, 900f, 901f);
            Shader.SetGlobalFloat("_FwGlow", 1f);
            Color moon = new Color(0.80f, 0.86f, 1f).linear, pearl = new Color(1f, 0.88f, 0.76f).linear;
            _ink[0] = _ink[1] = (Vector4)pearl * (m.lamp * 0.42f);
            _ink[3] = (Vector4)moon * (m.fairy * 0.30f);
            _ink[4] = (Vector4)moon * (m.living * 0.46f);
            _ink[5] = _ink[6] = (Vector4)moon * (m.porch * 0.20f);
            _ink[7] = _ink[5];
            m.sky = night + bolt;
            m.fill = pearl * (0.03f * m.lamp) + moon * (0.025f * m.living + 0.025f * m.porch + 0.025f * m.fairy) + night * 0.12f;
            Turn(_string, _fairy, m.fairy * 0.6f);
            var there = Mathf.InverseLerp(-1f, 0.6f, m.here.z);
            _near.transform.localPosition = Vector3.Lerp(new Vector3(0f, 1.7f, -2.4f), new Vector3(0f, 2f, 0.6f), there);
            Shine(_near, Color.Lerp(new Color(1f, 0.90f, 0.80f), new Color(0.75f, 0.83f, 1f), there), Mathf.Lerp(m.lamp, Mathf.Max(m.living, m.porch), there) * 0.45f);
            Lights(ref m);
        }
    }
}
