using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Onde o avatar pode sentar.</summary>
    internal sealed class Chair {
        public Transform Root;
        /// <summary>Meio do assento, e o chão à frente dele para onde se levanta.</summary>
        public Vector3 Seat, Exit;
        public float Yaw;
        /// <summary>É para deitar: o lugar é o da cabeça. De lado, ou de costas e meio recostado.</summary>
        public bool Lies, OnSide;
    }

    /// <summary>Um destino do mapa.</summary>
    internal sealed class Place {
        public string name, note;
        /// <summary>Onde os pés ficam e para onde se olha, no espaço da sala.</summary>
        public Vector3 at;
        public float yaw;
    }

    /// <summary>
    /// O laboratório: entrada no meio, estúdio coberto, área de movimento, palco, exterior e provador.
    /// Feito por código e apagado ao sair.
    /// </summary>
    internal sealed class TestRoom : IDisposable {
        /// <summary>Do meio até a borda, em metros.</summary>
        public const float Half = 15f;
        /// <summary>Onde fica a tela de mídia.</summary>
        public static readonly Vector3 Stage = new Vector3(-14f, 0f, -8f);
        private static readonly Vector3 Studio = new Vector3(-9.5f, 0f, 9.5f), Moves = new Vector3(9f, 0f, 8f);
        /// <summary>Meio da plataforma do estúdio.</summary>
        public static Vector3 StudioFloor => Studio + new Vector3(0f, 0f, 0.3f);
        public const int StudioPlace = 1, RestPlace = 5, FitPlace = 6;
        /// <summary>O provador: onde fica o boneco, até onde ele corre e o meio do painel.</summary>
        public static readonly Vector3 Doll = new Vector3(12.2f, 0f, 1.4f), DollEnd = new Vector3(12.2f, 0f, -5.1f), FitPanel = new Vector3(14.3f, 1.62f, -1.9f);
        /// <summary>As portas da entrada do provador, em metros de altura, e os assentos de medida comum.</summary>
        public static readonly float[] Doors = { 1.6f, 1.8f, 2f, 2.2f }, Seats = { 0.45f, 0.75f };
        /// <summary>O chão do quarto de dormir: em cima do mapa, longe da vista. E a porta dele aqui embaixo.</summary>
        public static readonly Vector3 RestFloor = new Vector3(0f, 40f, 0f), RestDoor = new Vector3(0f, 0f, -13.9f);
        private const float StudioHalfX = 4f, StudioHalfZ = 3.5f, Roof = 3.4f;

        public static readonly Place[] Places = {
            new Place { name = "Entrada", note = "Espelho e mapa" },
            new Place { name = "Estúdio", note = "Visuais, poses e fotos", at = Studio + new Vector3(0f, 0f, 0.3f) },
            new Place { name = "Movimento", note = "Rampa, objetos e assentos", at = new Vector3(6.5f, 0f, 5.85f), yaw = 35f },
            new Place { name = "Palco", note = "Player e AudioLink", at = new Vector3(Stage.x + 7.8f, 0f, Stage.z), yaw = -90f },
            new Place { name = "Exterior", note = "Céus, clima e luz", at = new Vector3(7.3f, 0f, -9.3f), yaw = 180f },
            new Place { name = "Quarto", note = "Cúpula das Estrelas", at = RestFloor },
            new Place { name = "Provador", note = "Seis testes do seu avatar", at = new Vector3(8.6f, 0f, -1.7f), yaw = 90f }
        };

        private readonly GameObject _root;
        private readonly Transform _props;
        private readonly List<Object> _made = new List<Object>();
        private readonly Material _glow, _warm;
        private Material _ink;

        /// <summary>Já existe um chão da cena debaixo do avatar.</summary>
        public static bool HasFloor(Transform avatar) {
            foreach (var h in Physics.RaycastAll(avatar.position + Vector3.up * 0.5f, Vector3.down, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!h.transform.IsChildOf(avatar)) return true;
            return false;
        }

        public List<Chair> Chairs { get; } = new List<Chair>();
        public List<Thing> Things { get; } = new List<Thing>();
        public Transform Root => _root.transform;
        /// <summary>Paredes, teto e luzes do estúdio, que somem quando ele abre.</summary>
        public GameObject StudioBuilding { get; }
        /// <summary>Assentos e objetos soltos, que não fazem parte do cenário.</summary>
        public GameObject Props => _props.gameObject;
        /// <summary>Lugares de espelho. Só o mais perto do avatar funciona: dois ao mesmo tempo custariam o dobro.</summary>
        public Vector3[] MirrorSpots { get; }
        /// <summary>As placas escuras que ficam no lugar de cada espelho.</summary>
        public GameObject[] Boards { get; }

        public TestRoom(Transform parent, Vector3 origin, float yaw, float seat, float eye) {
            _root = new GameObject("Sala de teste");
            _root.transform.SetParent(parent, false);
            _root.transform.SetPositionAndRotation(origin, Quaternion.Euler(0f, yaw, 0f));
            _props = new GameObject("Assentos e objetos").transform;
            _props.SetParent(_root.transform, false);

            var lit = Object.FindFirstObjectByType<Light>() != null;
            var floor = Ground();
            var props = Paint(new Color(0.3f, 0.3f, 0.33f));
            var red = Paint(WallPage.Red);
            var gray = Paint(new Color(0.46f, 0.46f, 0.46f));
            var dark = Paint(new Color(0.05f, 0.05f, 0.06f));
            _glow = Shine(WallPage.Red);
            _warm = Shine(new Color(1f, 0.86f, 0.68f));

            Box("Chão", new Vector3(0f, -0.25f, 0f), new Vector3(Half * 2f, 0.5f, Half * 2f), floor);
            for (var i = 0; i < 4; i++) {
                var side = Quaternion.Euler(0f, i * 90f, 0f);
                Box("Borda", side * new Vector3(0f, 0.25f, Half), new Vector3(Half * 2f, 0.5f, 0.2f), dark, side);
                Trim("Fio da borda", side * new Vector3(0f, 0.515f, Half - 0.04f), new Vector3(Half * 2f, 0.03f, 0.06f), _glow, side);
                // Um poste em cada canto e dois por lado, com a ponta acesa.
                foreach (var x in new[] { -Half, -5f, 5f }) {
                    Trim("Poste", side * new Vector3(x, 0.55f, Half), new Vector3(0.26f, 1.1f, 0.26f), dark, side, true);
                    Trim("Luz do poste", side * new Vector3(x, 1.13f, Half), new Vector3(0.2f, 0.06f, 0.2f), _warm, side);
                }
            }

            // Estúdio: cinza médio por dentro, para a cor do avatar não mudar, e aberto para o meio do mapa.
            StudioBuilding = new GameObject("Prédio do estúdio");
            StudioBuilding.transform.SetParent(_root.transform, false);
            var back = Studio.z + StudioHalfZ;
            Wall("Fundo do estúdio", new Vector3(Studio.x, Roof * 0.5f, back), new Vector3(StudioHalfX * 2f, Roof, 0.2f), gray);
            Wall("Lado do estúdio", new Vector3(Studio.x - StudioHalfX, Roof * 0.5f, Studio.z), new Vector3(0.2f, Roof, StudioHalfZ * 2f), gray);
            Wall("Teto do estúdio", new Vector3(Studio.x, Roof + 0.1f, Studio.z), new Vector3(StudioHalfX * 2f + 0.6f, 0.2f, StudioHalfZ * 2f + 0.6f), gray);
            Wall("Coluna", new Vector3(Studio.x + StudioHalfX, Roof * 0.5f, Studio.z - StudioHalfZ), new Vector3(0.22f, Roof, 0.22f), dark);
            Wall("Coluna", new Vector3(Studio.x + StudioHalfX, Roof * 0.5f, back), new Vector3(0.22f, Roof, 0.22f), dark);
            // Um fio de luz no beiral, do lado de fora: por dentro o cinza continua limpo.
            float eave = Studio.x + StudioHalfX + 0.31f, brow = Studio.z - StudioHalfZ - 0.31f;
            Trim("Beiral", new Vector3(Studio.x, Roof + 0.1f, brow), new Vector3(StudioHalfX * 2f + 0.62f, 0.05f, 0.03f), _glow, null, false, StudioBuilding.transform);
            Trim("Beiral", new Vector3(eave, Roof + 0.1f, Studio.z), new Vector3(0.03f, 0.05f, StudioHalfZ * 2f + 0.62f), _glow, null, false, StudioBuilding.transform);
            Trim("Letreiro", new Vector3(Studio.x, Roof + 0.42f, brow + 0.1f), new Vector3(2.6f, 0.46f, 0.08f), dark, null, true, StudioBuilding.transform);
            Letters("ESTÚDIO", new Vector3(Studio.x, Roof + 0.42f, brow + 0.05f), 0f, 0.032f, Color.white, StudioBuilding.transform);
            foreach (var x in new[] { -1.6f, 1.6f }) {
                var lamp = new GameObject("Luz do estúdio", typeof(LabOwn)).AddComponent<Light>();
                lamp.transform.SetParent(StudioBuilding.transform, false);
                lamp.transform.localPosition = Studio + new Vector3(x, Roof - 0.2f, -0.2f);
                lamp.type = LightType.Spot;
                lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(-x * 0.35f, -1f, 0.35f));
                lamp.spotAngle = 105f;
                lamp.innerSpotAngle = 60f;
                lamp.range = 12f;
                lamp.intensity = 2.2f;
            }

            MirrorSpots = new[] { _root.transform.TransformPoint(0f, 0f, 4.5f), _root.transform.TransformPoint(Studio.x, 0f, back - 0.25f) };
            Boards = System.Array.ConvertAll(MirrorSpots, spot => Box("Espelho parado", _root.transform.InverseTransformPoint(spot) + new Vector3(0f, 1.25f, 0.1f), new Vector3(2.6f, 2.4f, 0.04f), dark).gameObject);

            // Rampa de 20 graus até uma plataforma de 1 m, que também se alcança pela escada.
            const float top = 1f, angle = 20f;
            var length = top / Mathf.Sin(angle * Mathf.Deg2Rad);
            var tilt = Quaternion.Euler(-angle, 0f, 0f);
            Box("Rampa", Moves + new Vector3(0f, top * 0.5f, 0f) - tilt * Vector3.up * 0.1f, new Vector3(1.6f, 0.2f, length), props, tilt);
            var run = top / Mathf.Tan(angle * Mathf.Deg2Rad);
            Box("Plataforma", Moves + new Vector3(1f, top * 0.5f, run * 0.5f + 1f), new Vector3(3.6f, top, 2f), props);
            const int steps = 7;
            for (var i = 0; i < steps; i++) {
                var h = top * (i + 1) / steps;
                Box("Degrau", Moves + new Vector3(2f, h * 0.5f, run * 0.5f - (steps - i - 0.5f) * 0.28f), new Vector3(1.4f, h, 0.28f), props);
                Trim("Fio do degrau", Moves + new Vector3(2f, h - 0.012f, run * 0.5f - (steps - i) * 0.28f - 0.004f), new Vector3(1.4f, 0.024f, 0.012f), _glow);
            }
            foreach (var x in new[] { -0.79f, 0.79f }) Trim("Fio da rampa", Moves + new Vector3(x, top * 0.5f + 0.004f, 0f), new Vector3(0.025f, 0.02f, length), _glow, tilt);
            // Meio-fios de 10 e 20 cm e uma passagem um pouco mais larga que o corpo.
            Box("Meio-fio 10 cm", new Vector3(8.4f, 0.05f, 2.8f), new Vector3(1.2f, 0.1f, 1.6f), props);
            Box("Meio-fio 20 cm", new Vector3(9.6f, 0.1f, 2.8f), new Vector3(1.2f, 0.2f, 1.6f), red);
            foreach (var x in new[] { -0.4f, 0.4f }) Box("Passagem estreita", new Vector3(12.8f + x, 1.1f, 5f), new Vector3(0.15f, 2.2f, 3f), props);

            // Assentos medidos pela perna do avatar: o alto deixa os pés no ar, o sofá dobra mais o joelho.
            // Num canto livre da entrada, fora de todos os caminhos.
            MakeChair("Cadeira", new Vector3(-3.6f, 0f, -0.7f), 80f, seat, seat * 1.3f, seat * 1.3f, props, red);
            MakeChair("Cadeira alta", new Vector3(4.2f, 0f, 8.3f), 90f, seat * 1.7f, seat * 1.1f, seat * 1.2f, props, red);
            MakeChair("Banco", new Vector3(4.2f, 0f, 10.1f), 90f, seat, seat * 4f, seat * 1.1f, props, null);
            MakeChair("Sofá baixo", new Vector3(4.2f, 0f, 12.4f), 90f, seat * 0.85f, seat * 4f, seat * 2.1f, red, props);
            // A plateia do palco, com o corredor livre no meio.
            foreach (var row in new[] { 6f, 4.2f })
                foreach (var side in new[] { -1f, 1f }) MakeChair("Banco do palco", Stage + new Vector3(row, 0f, side * (0.45f + seat * 2f)), -90f, seat, seat * 4f, seat * 1.1f, props, null);

            // Mesa na altura da mão.
            var table = Mathf.Max(0.3f, eye * 0.5f);
            Box("Mesa", new Vector3(6.4f, table * 0.5f, 8.5f), new Vector3(1.8f, table, 0.7f), props);
            MakeThing("Bola", PrimitiveType.Sphere, new Vector3(5.8f, table + 0.11f, 8.5f), Vector3.one * 0.2f, red);
            MakeThing("Cubo", PrimitiveType.Cube, new Vector3(6.4f, table + 0.1f, 8.5f), Vector3.one * 0.18f, gray);
            MakeThing("Garrafa", PrimitiveType.Capsule, new Vector3(7f, table + 0.14f, 8.5f), new Vector3(0.09f, 0.13f, 0.09f), Paint(new Color(0.15f, 0.4f, 0.75f)));

            // Referências ao ar livre: branco fosco, cinza médio e metal polido.
            var metal = Paint(new Color(0.8f, 0.8f, 0.8f));
            metal.SetFloat("_Metallic", 1f);
            metal.SetFloat("_Glossiness", 0.95f);
            var balls = new[] { Paint(new Color(0.9f, 0.9f, 0.9f)), gray, metal };
            for (var i = 0; i < 3; i++) {
                // Em arco ao lado dos céus: tudo do exterior se vê do mesmo lugar.
                var at = Places[4].at + Quaternion.Euler(0f, 122f - i * 12f, 0f) * Vector3.forward * 5.3f;
                Box("Base", at + new Vector3(0f, 0.45f, 0f), new Vector3(0.4f, 0.9f, 0.4f), dark);
                Shape("Referência", PrimitiveType.Sphere, _root.transform, at + new Vector3(0f, 1.2f, 0f), Vector3.one * 0.6f, balls[i]);
            }

            Entrances(dark);
            Names();
            Fitting(props, dark, red);
            Door(red, dark);
            Join();

            if (lit) return;
            var light = new GameObject("Luz").AddComponent<Light>();
            light.transform.SetParent(_root.transform, false);
            light.transform.localRotation = Quaternion.Euler(50f, -30f, 0f);
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
        }

        // Entradas e provador -----------------------------------------------------------

        /// <summary>Um pórtico no caminho de cada área, com o nome dela.</summary>
        private void Entrances(Material dark) {
            void Gate(string name, Vector3 at) {
                var turn = Quaternion.LookRotation(at);
                foreach (var x in new[] { -1.8f, 1.8f }) {
                    Box("Pórtico", at + turn * new Vector3(x, 1.4f, 0f), new Vector3(0.16f, 2.8f, 0.24f), dark, turn);
                    Trim("Fio do pórtico", at + turn * new Vector3(x * 0.953f, 1.35f, 0f), new Vector3(0.012f, 2.7f, 0.04f), _glow, turn);
                }
                Box("Pórtico", at + turn * new Vector3(0f, 2.96f, 0f), new Vector3(3.76f, 0.44f, 0.24f), dark, turn);
                Trim("Fio do pórtico", at + turn * new Vector3(0f, 2.734f, 0f), new Vector3(3.44f, 0.012f, 0.04f), _glow, turn);
                foreach (var back in new[] { 0f, 180f }) {
                    var face = turn * Quaternion.Euler(0f, back, 0f);
                    Letters(name, at + Vector3.up * 2.96f + face * new Vector3(0f, 0f, -0.125f), face.eulerAngles.y, 0.03f, Color.white);
                }
            }
            // Longe da parede do provador: dá para passar pelos dois lados.
            Gate("PALCO", Places[3].at * 0.62f);
            Gate("EXTERIOR", new Vector3(5.2f, 0f, -6.75f));
            Gate("MOVIMENTO", new Vector3(5f, 0f, 4.5f));
        }

        /// <summary>Para que lado fica cada área, em volta do círculo de partida.</summary>
        internal static readonly Vector2[] Ways = { default, new Vector2(-7.3f, 5.6f), new Vector2(5.9f, 5.31f), new Vector2(-5.6f, -7.2f), new Vector2(6.3f, -8.1f), new Vector2(0f, -13.2f), new Vector2(5.7f, -1.2f) };

        /// <summary>O número e o nome de cada área escritos no chão, lidos por quem está no meio.</summary>
        private void Names() {
            for (var i = 1; i < Places.Length; i++) {
                var way = new Vector3(Ways[i].x, 0f, Ways[i].y).normalized;
                var face = Quaternion.LookRotation(Vector3.down, way);
                Letters(i.ToString(), way * 2.75f + Vector3.up * 0.012f, 0f, 0.05f, WallPage.Red, null, face);
                Letters(Places[i].name.ToUpperInvariant(), way * 2.2f + Vector3.up * 0.012f, 0f, 0.024f, Color.white, null, face);
            }
        }

        /// <summary>O provador: entra-se por portas de alturas conhecidas; lá dentro ficam a régua, a pista do boneco e dois assentos comuns.</summary>
        private void Fitting(Material props, Material dark, Material red) {
            const float wide = 0.9f, gap = 1.4f, wall = 2.5f;
            for (var i = 0; i < Doors.Length; i++) {
                var at = new Vector3(6f, 0f, 0.9f - i * gap);
                var h = Doors[i];
                Box("Verga", at + new Vector3(0f, (h + wall) * 0.5f, 0f), new Vector3(0.14f, wall - h, wide), dark);
                Trim("Fio da porta", at + new Vector3(-0.075f, h + 0.012f, 0f), new Vector3(0.012f, 0.024f, wide), _glow);
                Letters(Metres(h), at + new Vector3(-0.076f, h + 0.16f, 0f), 90f, 0.02f, Color.white);
            }
            for (var i = 0; i <= Doors.Length; i++) Box("Parede das portas", new Vector3(6f, wall * 0.5f, 0.9f + gap * 0.5f - i * gap), new Vector3(0.14f, wall, gap - wide), dark);
            Trim("Fio da entrada", new Vector3(5.92f, wall - 0.03f, 0.9f - gap * 1.5f), new Vector3(0.012f, 0.03f, gap * Doors.Length + gap - wide), _glow);
            Letters("PROVADOR", new Vector3(5.92f, wall - 0.17f, 0.9f - gap * 1.5f), 90f, 0.02f, WallPage.Red);

            // A pista, e a régua atrás do boneco, com um traço a cada 10 cm.
            foreach (var x in new[] { -0.5f, 0.5f }) Trim("Pista", (Doll + DollEnd) * 0.5f + new Vector3(x, 0.004f, 0f), new Vector3(0.03f, 0.008f, Doll.z - DollEnd.z + 1f), _glow);
            var rule = Doll + new Vector3(0.75f, 0f, 0.75f);
            Box("Régua", rule + new Vector3(0.05f, 1.25f, 0f), new Vector3(0.05f, 2.5f, 0.3f), dark);
            for (var i = 1; i < 25; i++) {
                var whole = i % 5 == 0;
                Trim("Traço", rule + new Vector3(0.022f, i * 0.1f, 0.15f - (whole ? 0.07f : 0.035f)), new Vector3(0.008f, whole ? 0.014f : 0.007f, whole ? 0.14f : 0.07f), whole ? _glow : _warm);
                if (whole) Letters((i * 0.1f).ToString("0.0").Replace('.', ','), rule + new Vector3(0.022f, i * 0.1f, -0.075f), 90f, 0.008f, Color.white);
            }
            for (var i = 0; i < Seats.Length; i++) {
                var at = new Vector3(8.4f + i * 1.5f, 0f, -5.6f);
                MakeChair("Assento de " + Mathf.RoundToInt(Seats[i] * 100f) + " cm", at, 0f, Seats[i], 0.46f, 0.44f, props, i == 0 ? red : null);
                Letters(Mathf.RoundToInt(Seats[i] * 100f) + " cm", at + new Vector3(0f, Seats[i] * 0.5f, 0.225f), 180f, 0.012f, Color.white);
            }
        }

        internal static string Metres(float m) => m.ToString("0.00").Replace('.', ',') + " m";

        /// <summary>A porta do quarto, com a luz quente que escapa por baixo.</summary>
        private void Door(Material frame, Material dark) {
            var glow = Shine(new Color(1f, 0.62f, 0.3f));
            var wood = Paint(new Color(0.3f, 0.17f, 0.1f));
            Box("Parede da porta", RestDoor + new Vector3(0f, 1.35f, -0.16f), new Vector3(2.4f, 2.7f, 0.2f), dark);
            Box("Batente", RestDoor + new Vector3(0f, 2.15f, 0f), new Vector3(1.24f, 0.1f, 0.14f), frame);
            foreach (var x in new[] { -0.57f, 0.57f }) Box("Batente", RestDoor + new Vector3(x, 1.05f, 0f), new Vector3(0.1f, 2.1f, 0.14f), frame);
            Box("Porta", RestDoor + new Vector3(0f, 1.07f, -0.03f), new Vector3(1.02f, 2.04f, 0.06f), wood);
            Box("Fresta", RestDoor + new Vector3(0f, 0.025f, -0.02f), new Vector3(1.02f, 0.05f, 0.05f), glow);
            foreach (var x in new[] { -0.9f, 0.9f }) Trim("Luz da porta", RestDoor + new Vector3(x, 1.6f, -0.03f), new Vector3(0.07f, 0.5f, 0.06f), glow);
            Box("Marquise", RestDoor + new Vector3(0f, 2.76f, 0.14f), new Vector3(2.7f, 0.1f, 0.8f), dark);
            Trim("Fio da marquise", RestDoor + new Vector3(0f, 2.76f, 0.545f), new Vector3(2.7f, 0.03f, 0.012f), glow);
            Letters("QUARTO", RestDoor + new Vector3(0f, 2.42f, -0.055f), 180f, 0.022f, glow.color);
        }

        /// <summary>Junta num desenho só as peças que nunca saem do lugar. Cada uma continua podendo sumir sozinha.</summary>
        private void Join() {
            var still = new List<GameObject>();
            foreach (var r in _root.GetComponentsInChildren<MeshRenderer>(true))
                if (r.TryGetComponent<MeshFilter>(out _) && !Things.Exists(t => r.transform.IsChildOf(t.Root))) still.Add(r.gameObject);
            StaticBatchingUtility.Combine(still.ToArray(), _root);
            foreach (var go in still) if (go.GetComponent<MeshFilter>().sharedMesh is Mesh m && !_made.Contains(m) && m.name.StartsWith("Combined")) _made.Add(m);
        }

        /// <summary>Os pés chegaram à porta do quarto.</summary>
        public bool AtRest(Vector3 feet) {
            var p = _root.transform.InverseTransformPoint(feet) - RestDoor;
            return Mathf.Abs(p.x) < 0.5f && p.z < 0.62f && p.z > -0.5f && Mathf.Abs(p.y) < 1f;
        }

        private void MakeChair(string name, Vector3 at, float turn, float height, float width, float depth, Material paint, Material back) {
            var chair = new GameObject(name).transform;
            chair.SetParent(_props, false);
            chair.localPosition = at;
            chair.localRotation = Quaternion.Euler(0f, turn, 0f);
            width = Mathf.Max(0.3f, width);
            depth = Mathf.Max(0.3f, depth);
            Shape("Assento", PrimitiveType.Cube, chair, new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth), paint);
            if (back != null) Shape("Encosto", PrimitiveType.Cube, chair, new Vector3(0f, height + depth * 0.5f, -depth * 0.5f - 0.04f), new Vector3(width, depth, 0.08f), back);
            // Num assento fundo a pessoa senta na metade da frente, para o joelho passar da borda.
            var front = Mathf.Max(0f, depth * 0.5f - height * 0.65f);
            Chairs.Add(new Chair {
                Root = chair, Yaw = chair.eulerAngles.y,
                Seat = chair.TransformPoint(0f, height, Mathf.Min(front, depth * 0.2f)), Exit = chair.TransformPoint(0f, 0.02f, depth * 0.5f + 0.35f)
            });
        }

        private void MakeThing(string name, PrimitiveType type, Vector3 at, Vector3 size, Material paint) =>
            Things.Add(new Thing(Shape(name, type, _props, at, size, paint), true));

        private Transform Box(string name, Vector3 at, Vector3 size, Material paint, Quaternion? turn = null) => Shape(name, PrimitiveType.Cube, _root.transform, at, size, paint, turn);

        /// <summary>Um enfeite: não se esbarra nele e, sendo luz, não faz sombra.</summary>
        private void Trim(string name, Vector3 at, Vector3 size, Material paint, Quaternion? turn = null, bool shadow = false, Transform parent = null) {
            var t = Shape(name, PrimitiveType.Cube, parent != null ? parent : _root.transform, at, size, paint, turn);
            Object.DestroyImmediate(t.GetComponent<Collider>());
            if (!shadow) t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Letras de placa, lidas por quem olha na direção do giro. Todas usam o mesmo material.</summary>
        private void Letters(string text, Vector3 at, float turn, float size, Color color, Transform parent = null, Quaternion? flat = null) {
            var sign = new GameObject("Letras").AddComponent<TextMesh>();
            sign.transform.SetParent(parent != null ? parent : _root.transform, false);
            sign.transform.localPosition = at;
            sign.transform.localRotation = flat ?? Quaternion.Euler(0f, turn, 0f);
            sign.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            sign.text = Tx.T(text);
            sign.fontSize = 90;
            sign.characterSize = size;
            sign.anchor = TextAnchor.MiddleCenter;
            sign.color = color;
            if (_ink == null) _made.Add(_ink = new Material(Shader.Find("Hidden/GodArtz/Forge/Sign")) { mainTexture = sign.font.material.mainTexture });
            var r = sign.GetComponent<Renderer>();
            r.sharedMaterial = _ink;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Wall(string name, Vector3 at, Vector3 size, Material paint) => Shape(name, PrimitiveType.Cube, StudioBuilding.transform, at, size, paint);

        private static Transform Shape(string name, PrimitiveType type, Transform parent, Vector3 at, Vector3 size, Material paint, Quaternion? turn = null) {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = turn ?? Quaternion.identity;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = paint;
            return go.transform;
        }

        private Material Paint(Color color) {
            var m = new Material(Shader.Find("Standard")) { color = color };
            m.SetFloat("_Glossiness", 0.15f);
            _made.Add(m);
            return m;
        }

        /// <summary>Uma peça acesa. Não ilumina nada em volta, por isso não pesa.</summary>
        private Material Shine(Color color) {
            var m = new Material(Shader.Find("Unlit/Color")) { color = color };
            _made.Add(m);
            return m;
        }

        /// <summary>O piso, com o anel de cada lugar e o caminho até ele.</summary>
        private Material Ground() {
            var m = new Material(Shader.Find("Hidden/GodArtz/Forge/Floor"));
            m.SetMatrix("_FfRoom", _root.transform.worldToLocalMatrix);
            m.SetFloat("_FfHalf", Half);
            Vector4 At(float x, float z, float r = 0f) => new Vector4(x, z, r);
            Vector4 Ring(int place, float r) => At(Places[place].at.x, Places[place].at.z, r);
            Vector4 Way(int place) => Ways[place];
            // O estúdio fica sem anel: lá o chão não pode pintar o avatar.
            m.SetVectorArray("_FfRings", new[] { At(0f, 0f, 1.5f), Ring(2, 0.9f), Ring(3, 1f), Ring(4, 1.2f), Ring(FitPlace, 1f), At(Doll.x, Doll.z, 0.7f), At(0f, 0f) });
            m.SetVectorArray("_FfPaths", new[] { Way(1), Way(2), Way(3), Way(4), Way(5), Way(6), At(0f, 0f) });
            _made.Add(m);
            return m;
        }

        public void Dispose() {
            if (_root != null) Object.Destroy(_root);
            foreach (var o in _made) if (o != null) Object.Destroy(o);
            _made.Clear();
        }
    }
}
