using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace GodArtz.Forge.Play {
    /// <summary>O que se mexe e responde na Cúpula das Estrelas: o planetário, o gato, quem cuida do telescópio, as lanternas que sobem e as constelações.</summary>
    internal sealed partial class StarRoom {
        private const int Planets = 5, Lights_ = 4, Top = Planets, Tube_ = Top + 1, FirstPaper = Tube_ + 1, FirstFolk = FirstPaper + Lights_, FirstCat = FirstFolk + Folk.Pieces;
        private static readonly Vector3 Orrery = new Vector3(-2.75f, 0.98f, 2.35f), Pillow_ = new Vector3(-2.93f, 0.80f, -2.93f);
        private static readonly (string name, float yaw, float high, Vector2[] stars, int[] lines)[] Figures = {
            ("Raposa", 8f, 40f, new[] { new Vector2(-6f, 1f), new Vector2(-3f, 2f), new Vector2(1f, 1.6f), new Vector2(3f, 2.6f), new Vector2(3.6f, 4.4f), new Vector2(4.6f, 3.2f), new Vector2(6f, 2f), new Vector2(4f, 1f), new Vector2(2.4f, -2f), new Vector2(-2.4f, -2f), new Vector2(-8f, 3.4f) }, new[] { 10, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 2, 2, 8, 1, 9 }),
            ("Baleia", -46f, 38f, new[] { new Vector2(-7f, 0f), new Vector2(-4f, 2.4f), new Vector2(0f, 3f), new Vector2(3.6f, 1.4f), new Vector2(6f, 1.6f), new Vector2(8f, 3.6f), new Vector2(8.4f, 0.6f), new Vector2(2f, -1.2f), new Vector2(-3f, -1.8f), new Vector2(-1f, -3.6f) }, new[] { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 4, 6, 4, 7, 7, 8, 8, 0, 8, 9 }),
            ("Trem", 58f, 34f, new[] { new Vector2(-8f, 0f), new Vector2(-8f, 2.6f), new Vector2(-3f, 2.6f), new Vector2(-3f, 0f), new Vector2(-1.6f, 0f), new Vector2(-1.6f, 2.6f), new Vector2(3f, 2.6f), new Vector2(3f, 4.2f), new Vector2(4.4f, 4.2f), new Vector2(4.4f, 2.2f), new Vector2(7f, 0f) }, new[] { 0, 1, 1, 2, 2, 3, 3, 0, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 4 }),
            ("Gato", 112f, 44f, new[] { new Vector2(-3f, 5f), new Vector2(-2f, 3f), new Vector2(0f, 3f), new Vector2(1f, 5f), new Vector2(1.4f, 1.4f), new Vector2(-1f, 0f), new Vector2(-3.4f, 1.4f), new Vector2(2.6f, -4f), new Vector2(-2f, -4f), new Vector2(5f, -3.4f), new Vector2(6f, -0.6f) }, new[] { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 0, 5, 7, 7, 8, 8, 5, 7, 9, 9, 10 }),
            ("Chaleira", -98f, 40f, new[] { new Vector2(-3f, 2f), new Vector2(3f, 2f), new Vector2(4f, -2f), new Vector2(-4f, -2f), new Vector2(6.4f, 2.6f), new Vector2(0f, 3.4f), new Vector2(-6.4f, 1.4f), new Vector2(-6.2f, -1f) }, new[] { 0, 1, 1, 2, 2, 3, 3, 0, 1, 4, 4, 2, 0, 5, 5, 1, 0, 6, 6, 7, 7, 3 })
        };
        private readonly Critters _life = new Critters();
        private readonly Steps _steps = new Steps();
        private readonly Vector4[] _yardAt = new Vector4[8], _yardInk = new Vector4[8];
        private readonly Transform[] _leaves = new Transform[2];
        private readonly GameObject[] _signs = new GameObject[5];
        private readonly (Vector3 at, float age, float own)[] _papers = new (Vector3, float, float)[Lights_];
        private BoxCollider _shut;
        private Material _lifePaint, _signPaint;
        private Folk _keeper;
        private Cat _cat;
        private float _gap, _whirl, _turned, _seen, _aimYaw = 20f, _aimUp = 38f, _swing;
        private int _figure = -1, _next, _paper;
        private bool _begun, _outside;

        /// <summary>As constelações deste céu: figuras próprias, feitas de estrelas e de um pontilhado entre elas.</summary>
        private void Signs() {
            _signPaint = Lit(0, new Color(0.72f, 0.82f, 1f));
            for (var k = 0; k < Figures.Length; k++) {
                var f = Figures[k];
                var turn = Quaternion.Euler(-f.high, f.yaw, 0f);
                Vector3 On(Vector2 p) => turn * new Vector3(p.x * 0.028f, (p.y - 0.5f) * 0.028f, 1f).normalized * 380f;
                List<Vector3> big = new List<Vector3>(), dots = new List<Vector3>();
                foreach (var s in f.stars) big.Add(On(s));
                for (var i = 0; i < f.lines.Length; i += 2) {
                    Vector2 a = f.stars[f.lines[i]], b = f.stars[f.lines[i + 1]];
                    var many = Mathf.RoundToInt((b - a).magnitude * 2.6f);
                    for (var j = 1; j < many; j++) dots.Add(On(Vector2.Lerp(a, b, j / (float)many)));
                }
                _signs[k] = Show("Constelação", new RoomMesh().Sparks(big, 21f).Sparks(dots, 7f).Make("Constelação"), _signPaint).gameObject;
                _signs[k].SetActive(false);
            }
        }

        private void Dwellers() {
            var m = _life.mesh;
            // O planetário de latão: cada planeta tem o seu braço.
            var tints = new[] { new Color(0.62f, 0.52f, 0.44f), new Color(0.85f, 0.62f, 0.34f), new Color(0.20f, 0.42f, 0.66f), new Color(0.70f, 0.28f, 0.18f), new Color(0.78f, 0.66f, 0.46f) };
            for (var i = 0; i < Planets; i++) {
                float r = 0.20f + 0.095f * i, up = 0.05f + 0.035f * (i % 3), big = new[] { 0.022f, 0.030f, 0.034f, 0.027f, 0.046f }[i];
                m.Tag(i).Of(bronze, Stuff.Plain, 0.9f).Tube(6, 0.007f, 0.006f, new Vector3(0f, -0.10f + i * 0.014f, 0f), new Vector3(0f, -0.10f + i * 0.014f, r - 0.02f), new Vector3(0f, -0.08f + i * 0.014f, r), new Vector3(0f, up, r));
                m.Of(tints[i], Stuff.Plain, 0.5f).Ball(new Vector3(0f, up + big, r), Vector3.one * big, 0f, 0, 16);
                if (i == 2) m.Of(milk, Stuff.Plain, 0.4f).Ball(new Vector3(0.05f, up + big + 0.02f, r), Vector3.one * 0.010f, 0f, 0, 8);
                if (i == 4) m.Of(bronze * 1.2f, Stuff.Plain, 0.9f).Sheet((u, v) => { var a = u * Mathf.PI * 2f; var p = new Vector3(Mathf.Cos(a), 0.32f * Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Lerp(0.062f, 0.085f, v); return new Vector3(p.x, up + big + p.y, r + p.z); }, 28, 1, Vector2.one);
            }
            // Os anéis no alto da cúpula.
            m.Tag(Top).Of(bronze, Stuff.Plain, 0.9f);
            foreach (var q in new[] { Quaternion.identity, Quaternion.Euler(90f, 0f, 0f), Quaternion.Euler(66f, 40f, 0f) }) {
                var ring = new Vector3[33];
                for (var i = 0; i < 33; i++) ring[i] = q * new Vector3(Mathf.Cos(i * Mathf.PI / 16f), Mathf.Sin(i * Mathf.PI / 16f), 0f) * 0.44f;
                m.Tube(7, 0.016f, 0.016f, ring);
            }
            m.Of(honey * 1.6f, Stuff.Glow, 5f).Ball(Vector3.zero, Vector3.one * 0.10f, 0f, 0, 14);
            // O tubo do telescópio grande, apontado para z.
            m.Tag(Tube_).Of(night * 1.7f, Stuff.Plain, 0.8f).Tube(26, 0.145f, 0.155f, new Vector3(0f, 0f, -0.55f), new Vector3(0f, 0f, 1.35f));
            foreach (var (z, r, w) in new[] { (-0.56f, 0.156f, 0.05f), (0.02f, 0.158f, 0.10f), (0.75f, 0.160f, 0.04f), (1.32f, 0.176f, 0.12f) }) m.Of(bronze, Stuff.Plain, 0.95f).Tube(26, r, r, new Vector3(0f, 0f, z - w * 0.5f), new Vector3(0f, 0f, z + w * 0.5f));
            m.Tube(18, 0.075f, 0.060f, new Vector3(0f, 0f, -0.55f), new Vector3(0f, 0f, -0.86f)).Tube(14, 0.040f, 0.046f, new Vector3(0f, 0f, -0.86f), new Vector3(0f, 0f, -0.98f)).Tube(10, 0.026f, 0.026f, new Vector3(0.18f, 0.10f, -0.42f), new Vector3(0.18f, 0.10f, 0.30f));
            m.Of(new Color(0.10f, 0.16f, 0.30f), Stuff.Plain, 1f).Ball(new Vector3(0f, 0f, 1.33f), new Vector3(0.150f, 0.150f, 0.03f), 0f, 0, 22);
            for (var i = 0; i < Lights_; i++) { m.Tag(FirstPaper + i); Paper(m, Vector3.zero, 1f, 6f); _papers[i].age = -1f; }
            _keeper = new Folk(_life, FirstFolk, Great + new Vector3(-1.10f, 0f, -0.15f), 118f, false, new Folk.Dress { coat = new Color(0.20f, 0.17f, 0.34f), skin = new Color(0.62f, 0.44f, 0.34f), hair = new Color(0.62f, 0.62f, 0.66f), legs = new Color(0.07f, 0.07f, 0.10f) }) { rest = 12f, busy = 3f };
            _cat = new Cat(_life, FirstCat, Pillow_, 45f, new Color(0.62f, 0.60f, 0.60f), new Color(0.90f, 0.88f, 0.84f));
            _lifePaint = Mat("Room");
            _lifePaint.SetFloat("_FwMoves", 1f);
            Show("Quem mora na cúpula", _life.Make("Quem mora na cúpula"), _lifePaint);

            // A porta de duas folhas, com o arco do portal.
            for (var i = 0; i < 2; i++) {
                float s = i * 2f - 1f;
                var leaf = new RoomMesh();
                Vector3 Leaf(float u, float v, float x) { var z = 0.012f + u * 0.575f; return new Vector3(GateX + x, 0.02f + v * (WayTop - 0.63f + Mathf.Sqrt(Mathf.Max(0f, 0.355f - z * z))), s * z); }
                foreach (var x in new[] { -0.022f, 0.022f }) leaf.Of(night * 1.25f, Stuff.Plain, 0.4f).Sheet((u, v) => Leaf(u, v, x), 14, 1, Vector2.one);
                foreach (var x in new[] { -0.026f, 0.026f }) {
                    var edge = new Vector3[17];
                    for (var k = 0; k < 17; k++) edge[k] = Vector3.Lerp(Leaf(k / 16f * 0.94f + 0.03f, 1f, x), Leaf(k / 16f * 0.94f + 0.03f, 0f, x), 0.022f);
                    leaf.Of(bronze, Stuff.Plain, 0.9f).Tube(5, 0.012f, 0.012f, edge);
                    // Meia lua de cada lado, que juntas fazem uma.
                    leaf.Of(new Color(0.95f, 0.88f, 0.70f), Stuff.Paper).Sheet((u, v) => { var a = Mathf.Lerp(-90f, 90f, u) * Mathf.Deg2Rad; return new Vector3(GateX + x * 1.1f, 1.38f + Mathf.Sin(a) * 0.20f * v, s * (0.014f + Mathf.Cos(a) * 0.20f * v)); }, 18, 1, Vector2.one);
                    leaf.Of(bronze, Stuff.Plain, 0.9f).Round(new Vector3(GateX + x * 1.8f, 0.98f, s * 0.075f), new Vector3(0.03f, 0.22f, 0.022f), 0.01f);
                }
                _leaves[i] = Show("Porta da passarela", leaf.Make("Porta da passarela"), _room);
            }
            _shut = Block("Porta da passarela", new Vector3(GateX, 1.1f, 0f), new Vector3(0.12f, 2.2f, 1.2f)).GetComponent<BoxCollider>();

            // O que segura os pés e o que se usa.
            Block("Telescópio grande", Great + Vector3.up * 0.6f, new Vector3(0.6f, 1.3f, 0.6f));
            var keeps = Dwell("Quem cuida do telescópio", _life, FirstFolk, Folk.Pieces, () => _keeper.at, Block("Quem cuida do telescópio", _keeper.at + Vector3.up * 0.8f, new Vector3(0.4f, 1.6f, 0.4f)));
            Block("Caixa de lanternas", Box_ + Vector3.up * 0.18f, new Vector3(0.50f, 0.36f, 0.62f));
            for (var i = 0; i < 9; i++) {
                float a = Mathf.Lerp(-92f, 92f, i / 8f);
                Block("Concha do ninho", Ring(Nest, Shell - 0.05f, a) + Vector3.up * 1.5f, new Vector3(1.15f, 3f, 0.14f)).localRotation = Quaternion.Euler(0f, a, 0f);
            }
            Block("Mesinha", new Vector3(Stand.x, 0.24f, Stand.z), new Vector3(0.40f, 0.48f, 0.40f));
            Block("Cabeceira", Nest + new Vector3(0f, 0.7f, 1.62f), new Vector3(1.9f, 1.4f, 0.7f));
            foreach (var x in new[] { -0.44f, 0.44f })
                Spots.Add(Lie(x < 0f ? "Cama da lua, lado da passarela" : "Cama da lua, lado de fora", Nest + new Vector3(x, 0.50f, 0.52f), 180f, false, Nest + new Vector3(x < 0f ? -1.35f : 1.35f, 0f, -0.75f), Nest + new Vector3(x, 0.26f, 0.05f), new Vector3(0.88f, 0.52f, 2.3f)));
            foreach (var x in new[] { -0.36f, 0.36f })
                Spots.Add(Sit("Banco do mirante", Deck + new Vector3(-0.15f + x, 0.46f, -1.98f), Deck + new Vector3(-0.15f + x, 0f, -1.25f), Deck + new Vector3(-0.15f + x, 0.24f, -2.0f), new Vector3(0.70f, 0.46f, 0.5f)));

            Add(() => new Bounds(Great + new Vector3(0f, 1.42f, 0f), new Vector3(0.8f, 0.8f, 0.9f)), () => "Clique para procurar uma constelação", Seek);
            Add(() => new Bounds(Box_ + Vector3.up * 0.32f, new Vector3(0.62f, 0.50f, 0.66f)), () => "Clique para soltar uma lanterna", Release);
            Add(() => new Bounds(_keeper.at + Vector3.up * 1.2f, new Vector3(0.6f, 1f, 0.6f)), () => "Clique para cumprimentar", () => _keeper.Greet(), () => keeps.Here);
            Add(() => _cat.Box, () => "Clique para fazer carinho no gato", () => { Sounds.Tap(_cat.Purr > 0f ? RoomTunes.Purr : RoomTunes.Meow, _cat.At, 0.6f); _cat.Pet(); });
            Add(() => new Bounds(Orrery, new Vector3(1.1f, 0.5f, 1.1f)), () => "Clique para girar os planetas", () => { _whirl = 1f; Sounds.Tap(RoomTunes.Gears, Orrery, 0.55f); });
            Switch(Stand + Vector3.up * 0.18f, new Vector3(0.42f, 0.46f, 0.42f), l => l.lamps, l => l.lamps = !l.lamps, "luzes do ninho");
            foreach (var i in new[] { 0, _lamps.Count / 2, _lamps.Count - 1 }) Switch(_lamps[i], Vector3.one * 0.34f, l => l.porch, l => l.porch = !l.porch, "estrelas da passarela");
            var light = Rest.World.light;
            Acts.Add(new Act { name = "Constelação", hint = "O telescópio acha uma figura no céu, e as nuvens se abrem para ela", use = Seek });
            Acts.Add(new Act { name = "Lanterna", hint = "Solta uma lanterna de papel no mirante. Ela sobe e some entre as estrelas", use = Release });
            Acts.Add(new Act { name = "Mirante", hint = "Leva ao telescópio grande, no meio da passarela", use = () => _session.Walk.Hop("MIRANTE DAS NUVENS", "O telescópio está apontado", light, () => (Way(0, 0.93f) + Vector3.up * 0.05f, 80f)) });
            Acts.Add(new Act { name = "Ninho da lua", hint = "Leva à outra cama, no fim da passarela", use = () => _session.Walk.Hop("NINHO DA LUA", "Uma cama de frente para a lua", light, () => (Nest + new Vector3(-1.35f, 0.03f, -1.0f), 165f)) });
            Acts.Add(new Act { name = "Voltar", hint = "Traz de volta para dentro da cúpula", use = () => _session.Walk.Hop("CÚPULA DAS ESTRELAS", "De volta ao teto de vidro", light, () => (Arrive, ArriveYaw)) });

            for (var k = 0; k < 8; k++) _yardAt[k] = Spot(new Vector3(0f, -90f, 0f), 0.01f);
            _yardAt[0] = Spot(Nest + new Vector3(0.5f, 1.75f, 0.35f), 5.5f);
            _yardAt[1] = Spot(Stand + Vector3.up * 0.3f, 3f);
            _yardAt[3] = Spot(new Vector3(-2.3f, 1.6f, -0.6f), 6f);
            _yardAt[6] = Spot(Box_ + Vector3.up * 0.75f, 3.2f);
            _yardAt[7] = Spot(new Vector3(5.7f, 1.7f, 0f), 4f);
            var none = new Vector4[12];
            for (var k = 0; k < 12; k++) none[k] = new Vector4(0f, -900f, 0.1f, 0.1f);
            foreach (var paint in new[] { _yard, _lifePaint }) { paint.SetVectorArray("_FaAt", _yardAt); paint.SetVectorArray("_FaFeet", none); }
        }
        private const float GateX = 4.62f;

        /// <summary>O telescópio acha a próxima figura, e o céu se abre para ela.</summary>
        private void Seek() {
            _next = (_next + 1) % Figures.Length;
            _seen = 48f;
            _watch = Mathf.Max(_watch, 52f);
            _keeper.Greet();
            Sounds.Tap(RoomTunes.Gears, Great + Vector3.up * 1.3f, 0.6f);
            _session.Walk?.Tell("Constelação: " + Figures[_next].name + (_clear < 0.6f ? ". Espere as nuvens abrirem" : ""));
        }

        private void Release() {
            var i = _paper = (_paper + 1) % Lights_;
            _papers[i] = (Box_ + new Vector3(0f, 0.42f, 0.17f * (i % 3 - 1)), 0f, _time + i * 1.7f);
            Sounds.Tap(RoomTunes.Lantern, Box_ + Vector3.up * 0.5f, 0.6f);
        }

        // Cada quadro -----------------------------------------------------------------------------

        private void Wander(float dt, Vector3 here) {
            var chair = _session.Walk?.Body.Chair;
            if (!_begun) {
                _begun = true;
                Sounds.Place(RoomTunes.Bells, Nest + new Vector3(-1.9f, 2f, -0.4f), RestSound.Home, 8f, 0.42f);
                Sounds.Place(RoomTunes.Ropes, Way(1, 0.5f) + Vector3.up * 0.5f, RestSound.Wind, 11f, 0.55f);
            }
            _outside = here.x > GateX + 0.1f;
            Away = _outside;
            var want = Mathf.Abs(here.x - GateX) < 1.5f && Mathf.Abs(here.z) < 1.2f && chair == null ? 1f : 0f;
            if (want != _gap && _gap is 0f or 1f && want != Mathf.Round(_gap)) Sounds.Tap(RoomTunes.Sliding, new Vector3(GateX, 1.2f, 0f), 0.45f);
            _gap = Mathf.MoveTowards(_gap, want, dt / 0.7f);
            _shut.enabled = _gap < 0.45f;
            for (var i = 0; i < 2; i++) { var s = i * 2f - 1f; Swing(_leaves[i], new Vector3(GateX + 0.02f, 0f, s * 0.575f), Quaternion.Euler(0f, s * 88f * Mathf.SmoothStep(0f, 1f, _gap), 0f)); }
            if (_steps.Walk(here, chair == null, out var foot) && _outside) Sounds.Tap(RoomTunes.Plank, foot, 0.26f);
            _pour.SetVector("_BoxAt", new Vector4(here.x, 0f, here.z, -2.6f));

            // O planetário anda sempre; um clique o põe para correr, e ele volta ao passo aos poucos.
            _whirl = Mathf.MoveTowards(_whirl, 0f, dt / 7f);
            _turned += dt * (6f + 210f * _whirl * _whirl);
            for (var i = 0; i < Planets; i++) _life.parts[i] = Matrix4x4.TRS(Orrery, Quaternion.Euler(0f, _turned * new[] { 2.1f, 1.45f, 1f, 0.62f, 0.31f }[i] + i * 71f, 0f), Vector3.one);
            _life.parts[Top] = Matrix4x4.TRS(new Vector3(0f, High + 1.02f, 0f), Quaternion.Euler(12f, _time * 7f, 8f), Vector3.one);

            // O tubo procura a figura; sem nenhuma, passeia pelo céu.
            _seen = Mathf.Max(0f, _seen - dt);
            var f = Figures[_next];
            float yaw = _seen > 0f ? f.yaw : 20f + 34f * Mathf.Sin(_time * 0.05f), up = _seen > 0f ? f.high : 40f + 9f * Mathf.Sin(_time * 0.037f);
            _aimYaw = Mathf.MoveTowardsAngle(_aimYaw, yaw, dt * 26f);
            _aimUp = Mathf.MoveTowards(_aimUp, up, dt * 12f);
            _life.parts[Tube_] = Matrix4x4.TRS(Great + Vector3.up * 1.42f, Quaternion.Euler(-_aimUp, _aimYaw, 0f), Vector3.one);
            for (var i = 0; i < Lights_; i++) {
                ref var p = ref _papers[i];
                if (p.age >= 0f) {
                    p.age += dt;
                    var wind = new Vector3(0.30f + 0.14f * Mathf.Sin(p.age * 0.31f + p.own), 0f, 0.16f + 0.2f * Mathf.Sin(p.age * 0.23f + p.own * 2f)) * Mathf.Min(1f, p.age * 0.12f);
                    // Cada uma abre para um lado: soltas em seguida, não sobem empilhadas.
                    wind += new Vector3(Mathf.Sin(i * 2.4f), 0f, Mathf.Cos(i * 2.4f)) * (0.16f * Mathf.Min(1f, p.age * 0.8f));
                    p.at += (Vector3.up * Mathf.Min(0.62f, 0.10f + p.age * 0.06f) + wind) * dt;
                    if (p.age > 95f) p.age = -1f;
                }
                var size = p.age < 0f ? 0f : Mathf.SmoothStep(0f, 1f, p.age * 1.4f) * Mathf.Clamp01((95f - p.age) * 0.1f);
                _life.parts[FirstPaper + i] = Matrix4x4.TRS(p.at, Quaternion.Euler(4f * Mathf.Sin(_time * 0.9f + i), _time * 9f, 4f * Mathf.Cos(_time * 0.8f + i)), Vector3.one * Mathf.Max(size, 0.0001f));
            }
            var eye = _session.Body.EyeHeight;
            _keeper.Tick(dt, _time, here, eye);
            _cat.Tick(dt, _time, here, eye);
            Settle(_life, dt);
            _life.Send(_lifePaint);
        }

        private void Lights(ref Mood m) {
            var glare = Dress(honey.linear) * (m.porch * 0.95f);
            // A lua clareia a passarela quando o céu se abre.
            var air = _open * Mathf.Lerp(1.5f, 2.2f, _clear);
            var pearl = new Color(1f, 0.84f, 0.62f).linear;
            foreach (var paint in new[] { _yard, _lifePaint }) { paint.SetVector("_Glare", new Vector4(glare.r, glare.g, glare.b, 1f)); paint.SetVector("_FaOpen", new Vector4(air.r, air.g, air.b, 1f)); }
            _yardInk[0] = Tuned(pearl * (m.lamp * 0.50f));
            _yardInk[1] = Tuned(pearl * (m.lamp * 0.22f));
            _yardInk[3] = Tuned(pearl * (0.22f * m.lamp + 0.30f * m.living));
            _yardInk[4] = Tuned(honey.linear * (m.porch * 0.62f));
            _yardInk[5] = Tuned(honey.linear * (0.50f * Mathf.Max(m.lamp, m.porch) + 0.02f));
            _yardInk[6] = Tuned(honey.linear * (0.14f + 0.34f * m.porch));
            _yardInk[7] = Tuned(pearl * (0.30f * m.lamp * _gap + 0.18f * m.porch));
            foreach (var paint in new[] { _yard, _lifePaint }) paint.SetVectorArray("_FaInk", _yardInk);
            _nestSparks.SetFloat(Power, Mathf.Clamp01(m.lamp * 0.30f + m.fairy * 0.4f));

            // Só uma figura por vez: a de antes some, a outra nasce.
            var target = _seen > 0f && _figure == _next ? Mathf.Clamp01((_clear - 0.45f) * 2.5f) : 0f;
            _swing = Mathf.MoveTowards(_swing, target, Time.deltaTime * 0.5f);
            if (_swing <= 0f && _figure != _next && _seen > 0f) {
                if (_figure >= 0) _signs[_figure].SetActive(false);
                _figure = _next;
            }
            if (_figure >= 0) Turn(_signs[_figure], _signPaint, _swing * 1.15f);
            if (!_outside) return;
            var one = Nest + new Vector3(0f, 1.7f, -0.6f);
            var power = m.lamp * 0.5f;
            foreach (var at in _lamps) if ((at - m.here).sqrMagnitude < (one - m.here).sqrMagnitude) (one, power) = (at, m.porch * 0.55f);
            _near.transform.localPosition = one;
            Shine(_near, honey, power);
        }
    }
}
