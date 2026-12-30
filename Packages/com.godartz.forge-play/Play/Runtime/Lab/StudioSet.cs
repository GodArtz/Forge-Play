using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O cenário do estúdio: chão sem fim, plataforma giratória, orbes, partículas, névoa e a peça de luz.
    /// Só existe à vista enquanto o avatar está lá dentro; nesse tempo o resto do mapa não é desenhado.
    /// </summary>
    internal sealed class StudioSet : IDisposable {
        public const float DiscRadius = 1.15f, DiscTall = 0.04f;
        private const int MostOrbs = 160, MostDust = 400, MostMist = 36;
        /// <summary>Entra pela sala; sai um pouco depois, para não ficar trocando na beirada.</summary>
        private const float InsideX = 3.8f, InsideZ = 3.4f, Leave = 5.3f;

        private struct Speck { public Vector3 at; public float size, phase, speed, mix, power; }

        private readonly Transform _room, _root, _disc, _rim, _marks, _props;
        private readonly GameObject _building;
        private readonly Vector3 _center;
        private readonly Material _floor, _top, _orb, _dust, _mist, _glow, _second, _tube, _beam;
        private readonly ParticleSystem _orbs, _dusts, _mists;
        private readonly Speck[] _orbAt = new Speck[MostOrbs], _dustAt = new Speck[MostDust], _mistAt = new Speck[MostMist];
        private readonly ParticleSystem.Particle[] _buffer = new ParticleSystem.Particle[MostDust];
        private readonly GameObject[] _pieces = new GameObject[7];
        private readonly List<Object> _made = new List<Object>();
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private readonly Func<IEnumerable<Transform>> _scenery;
        private readonly List<Thing> _things;
        private readonly StudioScenery _places;
        private readonly StudioExtras _extras;
        private readonly Func<SoundLink> _sound;
        /// <summary>A música agora, dos graves aos agudos, já amaciada.</summary>
        private Vector4 _beat, _peak = Vector4.one * QuietPeak;
        private const float QuietPeak = 0.12f;
        private float _travel, _before;
        private bool _moved;
        private long? _painted;

        public bool On => _root.gameObject.activeSelf;
        public Vector3 Center => _room.TransformPoint(_center);

        /// <param name="scenery">O que deixa de ser desenhado enquanto o estúdio está à vista.</param>
        /// <param name="scale">Tamanho do avatar perto de um adulto: as peças acompanham.</param>
        public StudioSet(TestRoom room, float scale, Func<IEnumerable<Transform>> scenery, Func<SoundLink> sound) : this(room.Root, room.StudioBuilding, room.Things, TestRoom.StudioFloor, scale, scenery, sound) { }

        /// <summary>O tamanho do estúdio para um avatar com esta altura de olhos.</summary>
        internal static float ScaleOf(float eye) => Mathf.Clamp(eye / 1.4f, 0.5f, 2f);

        /// <summary>Só o cenário, sem mapa em volta, para a foto fora do Play. A plataforma fica rente ao chão de quem posa.</summary>
        internal static StudioSet Alone(Transform parent, float scale) {
            var set = new StudioSet(parent, null, new List<Thing>(), Vector3.down * DiscTall, scale, null, null);
            set._root.gameObject.SetActive(true);
            return set;
        }

        /// <summary>O visual dado, parado num momento.</summary>
        internal void Still(StudioLook s) {
            Shader.SetGlobalVector("_FsBeat", Vector4.zero);
            Repaint(s);
            Fly(s, 12f);
            // Fora do Play as partículas só aparecem depois de um passo da simulação.
            foreach (var p in new[] { _orbs, _dusts, _mists }) p.Simulate(0f, false, false);
        }

        private StudioSet(Transform room, GameObject building, List<Thing> things, Vector3 center, float scale, Func<IEnumerable<Transform>> scenery, Func<SoundLink> sound) {
            _sound = sound;
            _room = room;
            _building = building;
            _things = things;
            _center = center;
            _scenery = scenery;
            _root = new GameObject("Cenário do estúdio").transform;
            _root.SetParent(_room, false);
            _root.localPosition = _center;

            _floor = Mat("StudioFloor");
            _top = Mat("StudioFloor");
            _top.SetFloat("_Lift", 0.12f);
            _top.SetFloat("_Edge", 0f);
            var ground = Quad(_root, new Vector3(0f, 0.001f, 0f), 160f, _floor);
            ground.localRotation = Quaternion.Euler(90f, 0f, 0f);

            _disc = new GameObject("Plataforma giratória").transform;
            _disc.SetParent(_root, false);
            Add(_disc, "Disco", Disc(DiscRadius, DiscTall), _top).gameObject.AddComponent<MeshCollider>().convex = true;
            _glow = Paint();
            _second = Paint();
            _rim = Add(_disc, "Aro", Torus(DiscRadius, 0.012f, true), _glow);
            _rim.localPosition = Vector3.up * (DiscTall * 0.6f);
            // Oito traços na beirada: sem eles não se vê a plataforma girar.
            _marks = new GameObject("Marcas").transform;
            _marks.SetParent(_disc, false);
            for (var i = 0; i < 8; i++) {
                var turn = Quaternion.Euler(0f, i * 45f, 0f);
                var m = Quad(_marks, turn * new Vector3(0f, DiscTall + 0.002f, DiscRadius - 0.09f), 1f, _glow);
                m.localRotation = turn * Quaternion.Euler(90f, 0f, 0f);
                m.localScale = new Vector3(0.012f, i % 2 == 0 ? 0.1f : 0.05f, 1f);
            }

            _orb = Mat("Glow");
            _orb.SetFloat("_Ring", 1f);
            _dust = Mat("Glow");
            _mist = Mat("Glow");
            _mist.SetFloat("_Soft", 1f);
            _orbs = Air("Orbes", _orb, MostOrbs);
            _dusts = Air("Partículas", _dust, MostDust);
            _mists = Air("Névoa", _mist, MostMist);
            var dice = new Random(7);
            float Roll(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            for (var i = 0; i < MostOrbs; i++) {
                float away = 3f + 10f * Mathf.Sqrt(Roll(0f, 1f)), around = Roll(0f, 360f);
                var size = Mathf.Lerp(0.1f, 0.62f, Mathf.Pow(Roll(0f, 1f), 1.6f)) * (0.6f + away * 0.09f);
                _orbAt[i] = new Speck { at = Quaternion.Euler(0f, around, 0f) * new Vector3(0f, Roll(0.45f, 1f) * away * 0.42f, away), size = size, phase = Roll(0f, 6.28f), speed = Roll(0.15f, 0.45f), mix = Roll(0f, 1f), power = Roll(0.35f, 1f) };
            }
            for (var i = 0; i < MostDust; i++) {
                float away = 0.5f + 5.5f * Mathf.Sqrt(Roll(0f, 1f)), around = Roll(0f, 360f);
                _dustAt[i] = new Speck { at = Quaternion.Euler(0f, around, 0f) * new Vector3(0f, Roll(0f, 4f), away), size = Roll(0.006f, 0.022f), phase = Roll(0f, 6.28f), speed = Roll(0.02f, 0.09f), mix = Roll(0f, 1f), power = Roll(0.3f, 1f) };
            }
            for (var i = 0; i < MostMist; i++) {
                float away = 2.6f + 8f * Mathf.Sqrt(Roll(0f, 1f)), around = Roll(0f, 360f);
                _mistAt[i] = new Speck { at = Quaternion.Euler(0f, around, 0f) * new Vector3(0f, Roll(0.05f, 0.45f), away), size = Roll(2.6f, 5f), phase = Roll(0f, 6.28f), speed = Roll(0.05f, 0.12f), power = Roll(0.4f, 1f) };
            }

            _props = new GameObject("Peças de luz").transform;
            _props.SetParent(_root, false);
            _props.localScale = Vector3.one * scale;
            _places = new StudioScenery(_props);
            _extras = new StudioExtras(_root);
            _tube = Mat("Glow");
            _tube.SetFloat("_Beam", 1f);
            _beam = Mat("Glow");
            _beam.SetFloat("_Beam", 2f);
            // Atrás de quem está de frente para o espelho, que é o fundo das fotos.
            var neon = Piece(StudioProp.Neon);
            Add(neon, "Anel", Torus(1.25f, 0.022f, false), _glow).localPosition = new Vector3(0f, 1.35f, -2.1f);
            Add(neon, "Anel de fora", Torus(1.5f, 0.012f, false), _second).localPosition = new Vector3(0f, 1.35f, -2.25f);
            for (var i = 0; i < 6; i++) {
                float side = i % 2 == 0 ? -1f : 1f, step = i / 2;
                Tall(neon, new Vector3(side * (2.1f + step * 0.55f), 1.3f + step * 0.25f, -2f + step * 0.35f), 2.6f + step * 0.5f, i / 2 % 2 == 0 ? _second : _glow);
            }
            var capsule = Piece(StudioProp.Capsule);
            Add(capsule, "Luz", Pipe(1.08f, 1.08f, 3.2f), _tube);
            foreach (var y in new[] { 0.06f, 3.2f }) Add(capsule, "Anel", Torus(1.08f, 0.018f, true), _glow).localPosition = Vector3.up * y;
            var beams = Piece(StudioProp.Beams);
            for (var i = 0; i < 5; i++) {
                var x = (i - 2) * 1.25f;
                Vector3 from = new Vector3(x, 4.6f, -2.6f), to = new Vector3(x * 0.4f, 0f, -0.9f);
                var b = Add(beams, "Feixe", Pipe(0.05f, 0.62f, (to - from).magnitude), _beam);
                b.localPosition = from;
                b.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
                Add(beams, "Boca", Torus(0.07f, 0.02f, true), _glow).SetLocalPositionAndRotation(from, b.localRotation);
            }
            foreach (var r in _root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            _root.gameObject.SetActive(false);
        }

        // Peças -----------------------------------------------------------------------

        private Material Mat(string shader) {
            var m = new Material(Shader.Find("Hidden/GodArtz/Forge/" + shader));
            _made.Add(Gone.Hold(m));
            return m;
        }

        private Material Paint() {
            var m = new Material(Shader.Find("Unlit/Color"));
            _made.Add(Gone.Hold(m));
            return m;
        }

        private Transform Piece(StudioProp p) {
            var go = new GameObject(p.ToString());
            go.transform.SetParent(_props, false);
            _pieces[(int)p] = go;
            return go.transform;
        }

        private static Transform Quad(Transform parent, Vector3 at, float size, Material paint) => WallPage.Quad(parent, "Placa", at, new Vector2(size, size), paint);

        private static void Tall(Transform parent, Vector3 at, float height, Material paint) {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Tubo";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = new Vector3(0.035f, height * 0.5f, 0.035f);
            go.GetComponent<Renderer>().sharedMaterial = paint;
        }

        private Transform Add(Transform parent, string name, Mesh mesh, Material paint) {
            _made.Add(Gone.Hold(mesh));
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = paint;
            r.receiveShadows = true;
            return go.transform;
        }

        private static Mesh Build(List<Vector3> at, List<Vector3> normals, List<Vector2> uv, List<int> faces) {
            var m = new Mesh();
            m.SetVertices(at);
            m.SetNormals(normals);
            if (uv != null) m.SetUVs(0, uv);
            m.SetTriangles(faces, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Cilindro baixo com tampa em cima.</summary>
        private static Mesh Disc(float radius, float tall) {
            const int n = 72;
            var at = new List<Vector3> { Vector3.up * tall };
            var normals = new List<Vector3> { Vector3.up };
            var faces = new List<int>();
            for (var i = 0; i <= n; i++) {
                var a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                at.Add(d * radius + Vector3.up * tall);
                normals.Add(Vector3.up);
                at.Add(d * radius + Vector3.up * tall);
                normals.Add(d);
                at.Add(d * radius);
                normals.Add(d);
                if (i == 0) continue;
                int b = i * 3 + 1, p = b - 3;
                faces.AddRange(new[] { 0, p, b, p + 1, p + 2, b + 1, b + 1, p + 2, b + 2 });
            }
            return Build(at, normals, null, faces);
        }

        /// <summary>Aro. Deitado fica no plano do chão; em pé, de frente para a sala.</summary>
        private static Mesh Torus(float radius, float thick, bool flat) {
            const int n = 96, k = 8;
            var at = new List<Vector3>();
            var normals = new List<Vector3>();
            var faces = new List<int>();
            for (var i = 0; i <= n; i++) {
                var a = i * Mathf.PI * 2f / n;
                var d = flat ? new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) : new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var up = flat ? Vector3.up : Vector3.forward;
                for (var j = 0; j <= k; j++) {
                    var b = j * Mathf.PI * 2f / k;
                    var o = d * Mathf.Cos(b) + up * Mathf.Sin(b);
                    at.Add(d * radius + o * thick);
                    normals.Add(o);
                    if (i == 0 || j == 0) continue;
                    int c = i * (k + 1) + j, p = c - k - 1;
                    faces.AddRange(new[] { p - 1, c, c - 1, p - 1, p, c, p - 1, c - 1, c, p - 1, c, p });
                }
            }
            return Build(at, normals, null, faces);
        }

        /// <summary>Tubo aberto que começa na origem e sobe; o V conta de 0 a 1 ao longo dele.</summary>
        private static Mesh Pipe(float from, float to, float tall) {
            const int n = 48;
            var at = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new List<int>();
            for (var i = 0; i <= n; i++) {
                var a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (var j = 0; j < 2; j++) {
                    at.Add(d * (j == 0 ? from : to) + Vector3.up * (tall * j));
                    normals.Add(d);
                    uv.Add(new Vector2(i / (float)n, j));
                }
                if (i == 0) continue;
                var c = i * 2;
                faces.AddRange(new[] { c - 2, c - 1, c, c, c - 1, c + 1 });
            }
            return Build(at, normals, uv, faces);
        }

        private ParticleSystem Air(string name, Material paint, int most) {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var p = go.AddComponent<ParticleSystem>();
            p.Stop();
            var main = p.main;
            main.playOnAwake = false;
            main.maxParticles = most;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = p.emission;
            emission.enabled = false;
            var shape = p.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = paint;
            // Sem isto um orbe grande e perto encolheria para caber em meia tela.
            r.maxParticleSize = 4f;
            r.receiveShadows = false;
            return p;
        }

        // Entrar e sair -----------------------------------------------------------------

        /// <summary>Está dentro da sala do estúdio, ou ainda não se afastou dela.</summary>
        public bool Holds(Vector3 feet) {
            var p = _room.InverseTransformPoint(feet) - _center;
            return On ? new Vector2(p.x, p.z).magnitude < Leave && p.y > -2f : Mathf.Abs(p.x) < InsideX && p.z > -InsideZ && p.z < InsideZ;
        }

        public void Switch(bool on) {
            if (On == on) return;
            Skies.Cross();
            _root.gameObject.SetActive(on);
            _building.SetActive(!on);
            Studio.Inside = on;
            _painted = null;
            if (on) {
                foreach (var t in _scenery())
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                        if (!r.forceRenderingOff && !r.transform.IsChildOf(_root) && r.GetComponentInParent<StudioKeep>(true) == null) _hidden.Add(r);
            } else Studio.Spinning = false;
            foreach (var r in _hidden) if (r != null) r.forceRenderingOff = on;
            if (!on) _hidden.Clear();
            Physics.SyncTransforms();
        }

        /// <summary>Mostra ou esconde uma parte do mapa com o estúdio aberto.</summary>
        public void Reveal(Transform part, bool on) {
            if (!On) return;
            foreach (var r in part.GetComponentsInChildren<Renderer>(true)) {
                r.forceRenderingOff = !on;
                if (!on && !_hidden.Contains(r)) _hidden.Add(r);
            }
        }

        /// <summary>Os pés estão na plataforma.</summary>
        public bool OnDisc(Vector3 at) {
            var p = _root.InverseTransformPoint(at);
            return On && new Vector2(p.x, p.z).magnitude < DiscRadius && p.y > -0.05f && p.y < 0.3f;
        }

        /// <summary>O móvel que fica na frente de quem posa, ou null.</summary>
        internal GameObject Front => _extras.Table;
        /// <summary>O cenário inteiro, com o chão.</summary>
        internal GameObject All => _root.gameObject;

        public void Spin(float degrees) => _disc.Rotate(0f, degrees, 0f, Space.Self);

        // Quadro ------------------------------------------------------------------------

        public void Tick() {
            if (!On) return;
            // O que veio na mão continua à vista; o que ficou na mesa, não.
            foreach (var t in _things) {
                var r = t.Root.GetComponent<Renderer>();
                r.forceRenderingOff = Vector3.Distance(t.Root.position, Center) > 6f;
            }
            var s = Studio.Look;
            Listen(s);
            var now = s.Mark();
            StudioLook.Add(ref now, (int)Lab.Quality);
            StudioLook.Add(ref now, (int)Lab.Look.mode);
            StudioLook.Add(ref now, Studio.Image != null ? Studio.Image.GetInstanceID() : 0);
            if (now != _painted) { _painted = now; Repaint(s); }
            var time = Time.time;
            // Os agudos apressam as partículas: o caminho delas soma, para não darem saltos.
            _travel += Mathf.Clamp(time - _before, 0f, 0.1f) * (1f + 2.5f * _beat.w + 1.5f * _beat.z);
            _before = time;
            Fly(s, time);
        }

        private void Fly(StudioLook s, float time) {
            var snows = s.scene == StudioScene.Peaks;
            var clean = s.back == StudioBack.Green;
            Fill(_orbs, _orbAt, clean ? 0 : Mathf.RoundToInt(s.orbs), s.orbTint.Rgb, Color.Lerp(s.orbTint.Rgb, s.c.Rgb, 0.6f), s.orbPower * (1f + 0.7f * _beat.y), s.orbSize * (0.7f + 0.6f * s.blur) * (1f + 0.35f * _beat.x), time, 0.16f, 0f);
            Fill(_dusts, _dustAt, clean ? 0 : Mathf.RoundToInt(s.dust * Share), s.dustTint.Rgb, s.dustTint.Rgb, 1f, (0.8f + 0.7f * s.blur) * (1f + 1.1f * _beat.w), _travel, snows ? 0.2f : 0.05f, 4f, snows ? -9f : 1f);
            Fill(_mists, _mistAt, clean || s.fog <= 0.01f ? 0 : Mathf.RoundToInt(MostMist * Share), s.b.Rgb, s.a.Rgb, s.fog * 0.35f, 1f, time, 0.5f, 0f);
        }

        /// <summary>
        /// Lê o que o AudioLink publica. Sobe depressa e desce devagar: pulsa com a música, mas não pisca.
        /// Sem música, ou com a reação desligada, o visual é exatamente o normal.
        /// </summary>
        private void Listen(StudioLook s) {
            var link = Studio.React && s.back != StudioBack.Green ? _sound() : null;
            var live = link != null && link.State == SoundState.Signal;
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (var i = 0; i < 4; i++) {
                // Cada banda se mede contra o próprio pico recente: uma faixa baixa ou sem graves também mexe o estúdio.
                var band = live ? link.Bands[i] : 0f;
                _peak[i] = Mathf.Max(QuietPeak, band, _peak[i] * Mathf.Exp(-dt * 0.12f));
                var to = band / _peak[i];
                _beat[i] = Mathf.Lerp(_beat[i], to, 1f - Mathf.Exp(-dt * (to > _beat[i] ? 16f : 4.5f)));
                if (_beat[i] < 0.003f && !live) _beat[i] = 0f;
            }
            var moves = _beat != Vector4.zero;
            if (!moves && !_moved) return;
            _moved = moves;
            Shader.SetGlobalVector("_FsBeat", _beat);
            LabLens.ForPhoto?.Push(0.55f * _beat.x);
            Glow(s);
        }

        /// <summary>O que brilha de verdade passa do branco: é o que o bloom pega.</summary>
        private void Glow(StudioLook s) {
            var green = s.back == StudioBack.Green;
            float shine = 1f + 0.8f * s.propPower, low = 1f + 0.9f * _beat.x, middle = 1f + 0.9f * _beat.y;
            _glow.color = green ? s.a.Rgb : Bright(s.propTint.Rgb, shine * low);
            _second.color = green ? s.a.Rgb : Bright(s.prop == StudioProp.Neon ? s.orbTint.Rgb : s.propTint.Rgb, shine * middle);
            _tube.SetFloat("_Power", s.propPower * 0.9f * low);
            _beam.SetFloat("_Power", s.propPower * 0.42f * (1f + 1.2f * _beat.z));
        }

        private static float Share => Lab.Quality == LabQuality.High ? 1f : Lab.Quality == LabQuality.Balanced ? 0.6f : 0.35f;

        /// <param name="climb">Altura em que a partícula que sobe volta para o chão. Zero: não sobe.</param>
        /// <param name="rush">Quantas vezes mais depressa ela sobe; negativo desce, como a neve.</param>
        private void Fill(ParticleSystem p, Speck[] all, int count, Color one, Color two, float power, float size, float time, float sway, float climb, float rush = 1f) {
            count = Mathf.Min(count, all.Length);
            for (var i = 0; i < count; i++) {
                var s = all[i];
                var at = s.at + new Vector3(Mathf.Sin(time * s.speed + s.phase), Mathf.Sin(time * s.speed * 1.3f + s.phase * 2f), Mathf.Cos(time * s.speed * 0.8f + s.phase)) * sway;
                if (climb > 0f) at.y = Mathf.Repeat(at.y + time * s.speed * rush, climb);
                var c = Color.Lerp(one, two, s.mix);
                c.a = Mathf.Clamp01(power * s.power * (0.8f + 0.2f * Mathf.Sin(time * (0.5f + s.speed) + s.phase)));
                // Sem isto a que sobe sumiria de repente no alto.
                if (climb > 0f) c.a *= Mathf.Clamp01(Mathf.Min(at.y, climb - at.y) * 3f);
                _buffer[i] = new ParticleSystem.Particle { position = at, startSize = s.size * size, startColor = c, startLifetime = 1000f, remainingLifetime = 1000f };
            }
            p.SetParticles(_buffer, count);
        }

        private static void Send(string name, Color c, float w = 1f) {
            c = c.linear;
            Shader.SetGlobalVector(name, new Vector4(c.r, c.g, c.b, w));
        }

        /// <summary>As cores e formas vão para os shaders do fundo e do chão.</summary>
        private void Repaint(StudioLook s) {
            bool art = s.back == StudioBack.Art, green = s.back == StudioBack.Green, one = green || s.back == StudioBack.Solid, sky = s.back == StudioBack.Sky;
            Color a = s.a.Rgb, c = one ? a : s.c.Rgb, b = one ? a : s.three || art ? s.b.Rgb : Color.Lerp(a, c, 0.5f);
            Send("_FsA", a);
            Send("_FsB", b);
            Send("_FsC", c);
            Send("_FsProp", s.propTint.Rgb);
            var image = s.back == StudioBack.Image && Studio.Image != null;
            Shader.SetGlobalVector("_FsShape", new Vector4(s.spread, s.slant, art ? 3f : sky ? 2f : image ? 1f : 0f, 1f));
            Shader.SetGlobalVector("_FsArt", StudioArt.Pack(s.art, s.artSize, s.artTurn, s.artWide));
            Shader.SetGlobalVector("_FsArtAt", new Vector4(s.artX, s.artY, s.artShade, 0f));
            var cube = image && Studio.Image is Cubemap;
            if (image) Shader.SetGlobalTexture(cube ? "_FsCube" : "_FsMap", Studio.Image);
            var hdr = new Vector4(1f, 1f, 0f, 0f);
            Shader.SetGlobalVector("_FsCube_HDR", hdr);
            Shader.SetGlobalVector("_FsMap_HDR", hdr);
            Shader.SetGlobalVector("_FsImage", new Vector4((s.imageTurn + _room.eulerAngles.y) * Mathf.Deg2Rad, s.blur * Mathf.Max(0f, image ? Studio.Image.mipmapCount - 3 : 0f) * 0.85f, cube ? 1f : 0f, Skies.Light.gain));
            float Has(StudioProp p) => s.prop == p && !green && !sky ? s.propPower : 0f;
            Shader.SetGlobalVector("_FsExtra", new Vector4(Has(StudioProp.Aurora), Has(StudioProp.Sun), Has(StudioProp.Stars), 0f));
            var face = s.said != "" && s.face != StudioLook.Free ? Quaternion.Euler(0f, s.face, 0f) : _root.rotation;
            foreach (var p in new[] { StudioProp.Neon, StudioProp.Beams }) _pieces[(int)p].transform.rotation = face;
            Shader.SetGlobalVector("_FsFront", face * Vector3.forward);
            Send("_FsFloor", green || art ? a : s.floor.Rgb, green || art ? 1f : 0f);
            Shader.SetGlobalVector("_FsRange", new Vector4(Mathf.Lerp(2.2f, 1.2f, s.fog), Mathf.Lerp(12f, 5f, s.fog), Mathf.Clamp01(s.sun * 1.4f) * 0.5f, sky ? 0f : s.gloss));
            Shader.SetGlobalVector("_FsCenter", Center);

            _orb.SetFloat("_Soft", Mathf.Lerp(0.06f, 0.75f, s.blur));
            _dust.SetFloat("_Soft", Mathf.Lerp(0.3f, 1f, s.blur));
            _tube.color = _beam.color = s.propTint.Rgb;
            Glow(s);
            _places.Show(s, !green);
            _extras.Show(s, !green, face);
            _marks.gameObject.SetActive(!green && !art);
            _rim.gameObject.SetActive(!art);
            for (var i = 0; i < _pieces.Length; i++) if (_pieces[i] != null) _pieces[i].SetActive(!green && (int)s.prop == i);
        }

        private static Color Bright(Color c, float by) {
            c = c.linear * by;
            c.a = 1f;
            return c.gamma;
        }

        /// <summary>A luz que vem de todos os lados, com um pouco das cores do fundo para o avatar pertencer ao lugar.</summary>
        public static void Ambient(StudioLook s, out Color up, out Color side, out Color down) {
            Color Of(Color c, float gray) => Color.Lerp(new Color(gray, gray, gray), c, 0.4f) * s.ambient;
            var green = s.back == StudioBack.Green;
            var none = new Color(0.62f, 0.62f, 0.62f);
            up = Of(green ? none : s.c.Rgb, 0.66f);
            side = Of(green ? none : s.b.Rgb, 0.6f);
            down = Of(green ? none : s.floor.Rgb, 0.42f) * 0.85f;
        }

        public void Dispose() {
            if (_building != null) Switch(false);
            Studio.Inside = Studio.Spinning = false;
            Shader.SetGlobalVector("_FsBeat", Vector4.zero);
            _places.Dispose();
            _extras.Dispose();
            foreach (var o in _made) Gone.Drop(o);
            _made.Clear();
        }
    }

    /// <summary>Apaga o que foi criado por código. Fora do Play o Unity só aceita na hora.</summary>
    internal static class Gone {
        /// <summary>Fora do Play, abrir uma cena apagaria o que foi criado por código. Isto segura até o Drop.</summary>
        public static Object Hold(Object o) {
            if (!Application.isPlaying) o.hideFlags = HideFlags.HideAndDontSave;
            return o;
        }

        public static void Drop(Object o) {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }
    }

    /// <summary>Continua à vista dentro do estúdio: os painéis e o espelho dele.</summary>
    [AddComponentMenu("")]
    internal sealed class StudioKeep : MonoBehaviour { }
}
