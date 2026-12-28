using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Os painéis do laboratório no mapa: luz e clima no estúdio e no exterior, e a planta do mapa em cada área.
    /// Todos mostram pedaços da mesma página.
    /// </summary>
    internal sealed class LabStage : IDisposable {
        private const float PageWidth = 1920f, PanelHeight = 1060f, MapWidth = 1000f, MapHeight = 920f, PageHeight = PanelHeight + MapHeight;
        private const float PlanWide = 600f;
        private static readonly Rect Panel = new Rect(0f, 0f, PageWidth, PanelHeight), Map = new Rect(0f, PanelHeight, MapWidth, MapHeight), Sky = new Rect(1040f, PanelHeight + 40f, 850f, 840f);
        private const float Body = 204f, PlanSize = 720f;
        private static readonly string[] Steps = { "Prontos", "Céu", "Clima", "Luz", "Lente e mais" };
        private static readonly Glyph[] StepIcons = { Glyph.Magic, Glyph.Globe, Glyph.Drop, Glyph.Sun, Glyph.Aperture };
        private static readonly string[] StepNotes = { "Céu, clima e luz combinados num clique", "Escolha o céu e a hora", "Chuva, neve, neblina ou calor", "Arraste as luzes em volta do avatar", "Efeitos na tela, comparar e qualidade" };
        private static readonly (string name, float kelvin, float hue, float tint)[] Paints = {
            ("Quente", 2900f, 0f, 0f), ("Neutra", 5600f, 0f, 0f), ("Fria", 9500f, 0f, 0f), ("Vermelha", 6500f, 0f, 0.85f), ("Rosa", 6500f, 0.9f, 0.7f), ("Roxa", 6500f, 0.76f, 0.75f), ("Azul", 6500f, 0.62f, 0.8f), ("Verde", 6500f, 0.36f, 0.75f)
        };

        private readonly WalkMode _walk;
        private readonly WallPage _page;
        private readonly Transform _room;
        private readonly GameObject _near;
        private readonly Material _dark;
        private readonly WallRow[] _sky, _air, _side = new WallRow[4], _lens;
        private readonly Label _status, _where, _chosen, _step, _goName, _goNote, _go;
        private Label _clock;
        private readonly VisualElement _bring;
        private readonly FloorPlan _floor;
        private int _place = 1;
        private readonly VisualElement[] _pages = new VisualElement[Steps.Length];
        private readonly LightPlan _plan;
        private readonly LightPlan.Dot[] _dots = new LightPlan.Dot[4];
        private readonly Transform _avatar;
        private readonly Quaternion _north;
        private Knob[] _bars = Lab.Sky;
        private int _tab, _light;
        private bool _fine, _pulling;
        private Vector3 _feet;

        public bool Holding => _page.Holding;
        /// <summary>O painel foi trazido para perto.</summary>
        public bool Near => _near.activeSelf;
        /// <summary>O painel de luz e clima de dentro do estúdio.</summary>
        public GameObject InStudio { get; }
        /// <summary>Os painéis no mapa, que os espelhos podem esconder.</summary>
        internal List<GameObject> Panels => _page.Parts;

        /// <param name="room">A sala de teste, ou null na cena do usuário: aí o painel só aparece quando é chamado.</param>
        public LabStage(WalkMode walk, Transform avatar, Transform parent, Transform room) {
            _walk = walk;
            _room = room;
            _avatar = avatar;
            _north = Quaternion.Euler(0f, avatar.eulerAngles.y, 0f);
            _page = new WallPage(parent, "Painel do laboratório", PageWidth, PageHeight) { Viewer = avatar };
            _dark = new Material(Shader.Find("Standard")) { color = new Color(0.05f, 0.05f, 0.06f) };
            _dark.SetFloat("_Glossiness", 0.1f);

            const float tall = PanelHeight / PageWidth;
            // A planta é tirada antes de os painéis entrarem na sala.
            _floor = new FloorPlan(room, PlanWide);
            if (room != null) {
                Stand(room, Panel, new Vector3(7.3f, 0.25f + 2.5f * tall, -13.8f), 180f, 5f, true);
                // No estúdio ele divide o lado esquerdo com o painel dos visuais, que o põe no lugar.
                InStudio = Stand(room, Panel, TestRoom.StudioFloor, StudioStage.LeftTurn, StudioStage.Width, false).gameObject;
                InStudio.AddComponent<StudioKeep>();
                // O grande na entrada, e um menor em cada área, ao lado de quem chega: dele se vai a qualquer lugar.
                Stand(room, Map, new Vector3(2.25f, 1.45f, 4.2f), 26f, 1.7f, true);
                foreach (var (at, turn, width) in new[] { (new Vector3(4.3f, 1.4f, 6.9f), -62f, 1.2f), (new Vector3(-8.6f, 1.4f, -4.7f), -36f, 1.3f), (new Vector3(3.6f, 1.4f, -11.3f), 241f, 1.3f), (new Vector3(8.9f, 1.4f, 1.3f), 5f, 1.1f) }) Stand(room, Map, at, turn, width, true);
                // Entre o painel e as três esferas, que mostram na hora o céu escolhido.
                Stand(room, Sky, new Vector3(10.9f, 1.25f, -13.1f), 137f, 1.7f, true);
            }
            _near = new GameObject("Painel perto");
            _near.transform.SetParent(parent, false);
            Stand(_near.transform, Panel, new Vector3(0f, 0.2f + 1.2f * tall, 0f), 0f, 2.4f, false);
            _near.SetActive(false);

            var root = _page.Root;
            var left = WallPage.Area(root, 0f, 0f, PageWidth, PanelHeight, WallPage.Back);
            WallPage.Line(left, "Ambiente", 46f, 30f, 14f, 240f, 64f, FontStyle.Bold);
            _status = WallPage.Line(left, "", 34f, 280f, 14f, 980f, 64f);
            _status.style.color = WallPage.Dim;
            var x = 1290f;
            _page.Button(left, ref x, "Desfazer", "Volta a última mudança de céu, clima, luz ou lente", LabPast.Undo, 14f, 280f, 68f, 32f);
            _page.Last.why = () => LabPast.CanUndo ? null : "Nada a desfazer";
            _page.Button(left, ref x, "Refazer", "Repõe o que foi desfeito", LabPast.Redo, 14f, 280f, 68f, 32f);
            _page.Last.why = () => LabPast.CanRedo ? null : "Nada a refazer";
            x = 30f;
            for (var i = 0; i < Steps.Length; i++) {
                var k = i;
                _page.Tagged(left, ref x, StepIcons[i], Steps[i], StepNotes[i], () => Open(k), 100f, 356f, 84f, 34f, () => _tab == k);
                _pages[i] = WallPage.Area(left, 0f, Body, PageWidth, PanelHeight - Body, Color.clear);
            }

            Ready(_pages[0]);
            _sky = Air(_pages[1]);
            _air = Fall(_pages[2]);
            _plan = Lights(_pages[3], out _chosen, out _step, out _bring);
            _lens = More(_pages[4]);
            Open(0);
            Pick(0);

            var map = WallPage.Area(root, Map.x, Map.y, Map.width, Map.height, WallPage.Back);
            WallPage.Line(map, "Mapa", 46f, 28f, 10f, 200f, 70f, FontStyle.Bold);
            _where = WallPage.Line(map, "", 28f, 190f, 14f, MapWidth - 218f, 66f);
            _where.style.color = WallPage.Dim;
            _where.style.unityTextAlign = TextAnchor.MiddleRight;
            var plan = WallPage.Titled(map, null, 24f, 92f, PlanWide, PlanWide);
            WallPage.Put(plan, _floor, 0f, 0f, PlanWide, PlanWide);
            const float row = PlanWide / 7f;
            for (var i = 0; i < TestRoom.Places.Length; i++) {
                var k = i;
                var p = TestRoom.Places[i];
                // O número na planta: o quarto fica na porta dele, e a entrada no meio.
                var at = _floor.At(i == TestRoom.RestPlace ? TestRoom.RestDoor.x : p.at.x, i == TestRoom.RestPlace ? TestRoom.RestDoor.z + 1.2f : p.at.z);
                x = Mathf.Clamp(at.x - 23f, 4f, PlanWide - 50f);
                var dot = _page.Button(plan, ref x, i.ToString(), "Escolher: " + p.name, () => _place = k, Mathf.Clamp(at.y - 23f, 4f, PlanWide - 50f), 46f, 46f, 27f, () => _place == k);
                ScreenUi.Round(dot.parent, 23f);
                _page.Last.rest = () => new Color(0.2f, 0.2f, 0.22f, 0.92f);
                x = 644f;
                var item = _page.Button(map, ref x, "", "Escolher: " + p.name + ". Depois, Ir para", () => _place = k, 92f + i * row, 332f, row - 8f, 20f, () => _place == k).parent;
                WallPage.Line(item, i + "  " + p.name, 28f, 16f, 6f, 300f, 38f, FontStyle.Bold);
                WallPage.Line(item, p.note, 21f, 16f, 40f, 306f, 30f).style.color = WallPage.Dim;
            }
            _goName = WallPage.Line(map, "", 38f, 28f, 708f, 940f, 52f, FontStyle.Bold);
            _goNote = WallPage.Line(map, "", 26f, 28f, 758f, 940f, 38f);
            _goNote.style.color = WallPage.Dim;
            x = 24f;
            _go = _page.Button(map, ref x, "", "Leva você até lá", () => walk.GoTo(_place), 810f, 600f, 88f, 36f);
            _page.Main();
            _page.Button(map, ref x, "Repor objetos", "Devolve bola, cubo e garrafa à mesa", walk.RestoreThings, 810f, 332f, 88f, 30f);

            var skies = WallPage.Area(root, Sky.x, Sky.y, Sky.width, Sky.height, WallPage.Back);
            WallPage.Line(skies, "Céus", 46f, 24f, 10f, 200f, 66f, FontStyle.Bold);
            x = 230f;
            Choice(skies, ref x, 8f, "Dia e clima", "Volta à hora e ao clima do laboratório", () => Skies.Use(null), () => Lab.Shows(LabMode.Sky), 250f);
            Choice(skies, ref x, 8f, "Girar 30°", "Vira o céu e a luz dele em volta do mapa", () => Lab.Look.skyTurn = Mathf.Repeat(Lab.Look.skyTurn + 210f, 360f) - 180f, null, 200f);
            SkyWall.Fill(_page, skies, 24f, 104f, 256f, 228f, 16f);
        }

        private LabLight Light => Lab.Light(_light);

        private static LabLook At(float hour, Weather weather = Weather.Clear) => new LabLook { mode = LabMode.Sky, hour = hour, weather = weather, amount = weather == Weather.Fog ? 0.4f : 0.7f };

        private void Ready(VisualElement p) {
            const float wide = 296f, tall = 400f, gap = 16f;
            for (var i = 0; i < LabMixes.All.Length; i++) {
                var k = i;
                var m = LabMixes.All[i];
                _page.Card(p, 30f + i % 6 * (wide + gap), i / 6 * (tall + gap), wide, tall, m.name, m.note, m.note + ". Desfazer volta ao que estava", () => LabMixes.Use(k), () => LabPast.Mix == k, LabShots.Ask(() => LabMixes.Make(k), m.sky));
            }
        }

        private WallRow[] Air(VisualElement p) {
            const float wide = 219f, tall = 214f, gap = 15.4f;
            var n = 0;
            VisualElement Put(string name, string hint, Action click, Func<bool> on, RenderTexture image) {
                var shot = _page.Card(p, 30f + n % 8 * (wide + gap), n / 8 * (tall + gap), wide, tall, name, null, hint, click, on, image);
                n++;
                return shot;
            }
            void Hour(string name, float hour) => Put(name, Lab.HourText(hour) + ". O clima não muda", () => Lab.SetHour(hour), () => Lab.Shows(LabMode.Sky) && !Lab.Look.sync && Mathf.Approximately(Lab.Look.hour, hour), LabShots.Ask(() => At(hour)));
            Hour("Manhã", 7f);
            Hour("Dia", 13f);
            Hour("Tarde", 17.25f);
            Hour("Noite", 22f);
            var clock = Put("Relógio do PC", "Acompanhar a hora do computador", () => Lab.Sync(!Lab.Look.sync), () => Lab.Shows(LabMode.Sky) && Lab.Look.sync, null);
            _clock = WallPage.Put(clock, ScreenUi.Text("", 56f, FontStyle.Bold), 0f, 0f, wide - 20f, tall - 62f);
            Put("Neutro", "Referência neutra: luz branca, sem clima e sem efeitos", Lab.Neutral, () => Lab.Shows(LabMode.Neutral), LabShots.Ask(() => new LabLook { mode = LabMode.Neutral }));
            Put("Da cena", "A luz que a sua cena já tinha", Lab.Scene, () => Lab.Shows(LabMode.Scene), LabShots.Ask(() => new LabLook()));
            var own = Put("Meus céus", SkyWall.OwnHint, SkyWall.NextFile, () => Skies.Index < 0 && Skies.Shows(Skies.Image), null);
            WallPage.Put(own, ScreenUi.Text("+", 90f, FontStyle.Bold), 0f, 0f, wide - 20f, tall - 70f);
            for (var i = 0; i < Skies.Count; i++) {
                var k = i;
                Put(Skies.NameOf(i), Skies.NoteOf(i), () => Skies.Use(k), () => Skies.Shows(k), Skies.Preview(i));
            }
            return Rows(p, Lab.Sky, 486f);
        }

        private WallRow[] Fall(VisualElement p) {
            const float wide = 252f, tall = 330f, gap = 16f;
            for (var i = 0; i < Lab.WeatherNames.Length; i++) {
                var w = (Weather)i;
                var shot = _page.Card(p, 30f + i * (wide + gap), 0f, wide, tall, w == Weather.Storm ? "Trovão" : Lab.WeatherNames[i], null, Lab.WeatherNames[i] + ". A hora não muda", () => Lab.SetWeather(w), () => Lab.Shows(LabMode.Sky) && Lab.Look.weather == w, LabShots.Ask(() => At(14f, w)));
                WallPage.Put(shot, new WeatherArt(w), 0f, 0f, wide - 20f, tall - 62f);
            }
            var rows = Rows(p, new[] { Lab.Sky[1], Lab.Sky[2], Lab.Sky[3] }, 380f);
            var x = 990f;
            Sound(p, ref x, 574f, 330f);
            return rows;
        }

        private LightPlan Lights(VisualElement p, out Label chosen, out Label step, out VisualElement bring) {
            var plan = WallPage.Put(p, new LightPlan(PlanSize), 40f, 0f, PlanSize, PlanSize);
            var spot = _page.Add(plan, "Arraste uma luz: ela gira em volta do avatar, chega perto ou se afasta. A roda muda a altura", null);
            spot.move = Pull;
            spot.wheel = way => { if (_light < 3) Lab.Lights[_light][4].Nudge(way); };
            var note = WallPage.Put(p, ScreenUi.Text("Visto de cima. A ponta vermelha é o rosto do avatar. Cada círculo é 1 metro. Na borda, de onde vem o sol ou a lua.", 27f), 40f, PlanSize + 14f, PlanSize, 80f);
            note.style.color = WallPage.Dim;

            var x = 830f;
            for (var i = 0; i < 4; i++) {
                var k = i;
                Choice(p, ref x, 0f, Lab.LightNames[i], "Escolher: " + Lab.LightNames[i], () => Pick(k), () => _light == k, 245f);
            }
            chosen = WallPage.Line(p, "", 30f, 830f, 92f, 1060f, 44f);
            chosen.style.color = new Color(1f, 1f, 1f, 0.8f);
            x = 830f;
            Choice(p, ref x, 146f, "Ligada", "Ligar ou desligar esta luz", () => Light.on = !Light.on, () => Light.on, 170f);
            _page.Switch();
            Choice(p, ref x, 146f, "Sombra", "Esta luz faz sombra", () => Light.shadow = !Light.shadow, () => Light.shadow, 170f);
            _page.Switch();
            Choice(p, ref x, 146f, "Apagar todas", "Desliga as quatro luzes. O céu continua a iluminar", () => { for (var i = 0; i < 4; i++) Lab.Light(i).on = false; }, null, 240f);
            step = _page.Button(p, ref x, "", "Troca as barras de lugar e força pelas de cor", () => { _fine = !_fine; Pick(_light); }, 146f, 240f, 80f, 28f, () => _fine);
            bring = Choice(p, ref x, 146f, "Trazer", "Põe a luz móvel à sua frente. Clique nela para levar", _walk.BringLamp, null, 150f);
            for (var i = 0; i < Paints.Length; i++) {
                var c = Paints[i];
                var at = 830f + i * 132f;
                var b = _page.Button(p, ref at, c.name, "Cor desta luz: " + c.name.ToLowerInvariant(), () => { Light.kelvin = c.kelvin; Light.hue = c.hue; Light.tint = c.tint; Light.on = true; },
                    244f, 120f, 92f, 22f, () => Mathf.Approximately(Light.kelvin, c.kelvin) && Mathf.Approximately(Light.hue, c.hue) && Mathf.Approximately(Light.tint, c.tint));
                b.style.top = 56f;
                b.style.height = 34f;
                var dot = WallPage.Area(b.parent, 40f, 10f, 40f, 40f, Shine(c.kelvin, c.hue, c.tint));
                ScreenUi.Round(dot, 20f);
            }
            for (var i = 0; i < _side.Length; i++) _side[i] = new WallRow(_page, p, 830f, 356f + i * 124f, true);
            return plan;
        }

        private WallRow[] More(VisualElement p) {
            var rows = Rows(p, Lab.Lens, 0f);
            var x = 30f;
            Choice(p, ref x, 370f, "Tremor do calor", "Distorção ao longe, só no clima Calor", () => Lab.Look.shimmer = !Lab.Look.shimmer, () => Lab.Look.shimmer, 300f);
            _page.Switch();
            Choice(p, ref x, 370f, "Desligar efeitos", "Desliga todos os efeitos da lente", Lab.ClearLens, null, 300f);
            Choice(p, ref x, 370f, "Vidro borrado", "No quarto, a vista atrás do vidro fica macia", () => Rest.Set(l => l.glass = !l.glass), () => Rest.Look.glass, 300f);
            _page.Switch();
            WallPage.Line(p, "Comparar", 32f, 30f, 490f, 180f, 80f, FontStyle.Bold);
            x = 210f;
            for (var i = 0; i < 2; i++) {
                var slot = i;
                var letter = i == 0 ? "A" : "B";
                Choice(p, ref x, 490f, "Guardar " + letter, "Guardar a luz, o clima e a lente de agora em " + letter, () => Lab.Save(slot), null, 190f);
                Choice(p, ref x, 490f, "Ver " + letter, "Trocar para " + letter + " sem mexer na câmera nem na pose", () => Lab.Show(slot), () => Lab.Showing(slot), 150f);
                _page.Last.why = () => Lab.Has(slot) ? null : "Guarde " + letter + " primeiro";
            }
            WallPage.Line(p, "Qualidade", 32f, 30f, 610f, 180f, 80f, FontStyle.Bold);
            x = 210f;
            for (var i = 0; i < Lab.QualityNames.Length; i++) {
                var q = (LabQuality)i;
                Choice(p, ref x, 610f, Lab.QualityNames[i], "Menos partículas e sombras nos níveis mais baixos. No Leve, o quarto fica sem sombra de cantos, névoa e borrados, e a água com reflexo simples", () => Lab.Quality = q, () => Lab.Quality == q, 210f);
            }
            var note = WallPage.Line(p, "A lente muda só a imagem da sua tela. O material do avatar não muda.", 28f, 30f, 710f, 1700f, 50f);
            note.style.color = WallPage.Dim;
            return rows;
        }

        /// <summary>Barras em duas colunas, cada uma com a frase do que faz.</summary>
        private WallRow[] Rows(VisualElement p, Knob[] all, float y) {
            var rows = new WallRow[all.Length];
            for (var i = 0; i < rows.Length; i++) {
                rows[i] = new WallRow(_page, p, i % 2 == 0 ? 30f : 990f, y + i / 2 * (WallRow.Told + 10f), true);
                rows[i].Use(all[i]);
            }
            return rows;
        }

        private static Color Shine(float kelvin, float hue, float tint) {
            var c = Mathf.CorrelatedColorTemperatureToRGB(kelvin) * Color.HSVToRGB(Mathf.Repeat(hue, 1f), Mathf.Clamp01(tint), 1f);
            c /= Mathf.Max(0.01f, c.maxColorComponent);
            c.a = 1f;
            return c;
        }

        private void Pick(int light) {
            _light = light;
            var k = Lab.Lights[light];
            // A móvel só tem força, temperatura, alcance e as duas de cor.
            var loose = light == 3;
            var all = _fine ? loose ? new[] { k[1], k[3], k[4] } : new[] { k[1], k[5], k[6], k[3] } : loose ? new[] { k[0], k[2] } : new[] { k[0], k[4], k[7], k[2] };
            for (var i = 0; i < _side.Length; i++) _side[i].Use(i < all.Length ? all[i] : null);
            WallPage.Show(_bring, loose);
        }

        /// <summary>Puxa uma luz na planta. Uma apagada acende ao ser puxada.</summary>
        private void Pull(Vector2 part, bool start) {
            if (start) {
                var hit = _plan.Under(part);
                _pulling = hit >= 0;
                if (!_pulling) return;
                Pick(hit);
                if (hit == 3) LabPast.Grab();
                Light.on = true;
                _grip = _dots[hit].at - _plan.Metres(part);
                return;
            }
            if (!_pulling) return;
            var at = _plan.Metres(part) + _grip;
            var far = Mathf.Clamp(at.magnitude, LabLight.Near, LabLight.Far);
            if (_light < 3) {
                // Parada na mão, a luz não muda nem um pouco: um clique simples não vira passo para desfazer.
                if ((at - _dots[_light].at).sqrMagnitude < 0.0004f) return;
                Light.around = Mathf.Round(Mathf.Atan2(at.x, at.y) * Mathf.Rad2Deg);
                Light.away = Mathf.Round(far * 20f) / 20f;
                return;
            }
            if (LabPast.Lamp == null || (at - _dots[3].at).sqrMagnitude < 0.0004f) return;
            at = at.normalized * far;
            var to = _feet + _north * new Vector3(at.x, 0f, at.y);
            to.y = LabPast.Lamp.position.y;
            LabPast.Move(to);
        }

        private Vector2 _grip;

        private void PaintPlan() {
            for (var i = 0; i < 4; i++) {
                var l = Lab.Light(i);
                Vector2 at;
                if (i < 3) at = new Vector2(Mathf.Sin(l.around * Mathf.Deg2Rad), Mathf.Cos(l.around * Mathf.Deg2Rad)) * l.away;
                else if (l.on && LabPast.Lamp != null) {
                    var v = Quaternion.Inverse(_north) * (LabPast.Lamp.position - _feet);
                    at = Vector2.ClampMagnitude(new Vector2(v.x, v.z), LightPlan.Reach);
                }
                else at = new Vector2(3.4f, -3.4f);
                _dots[i] = new LightPlan.Dot { at = at, on = l.on, color = Shine(l.kelvin, l.hue, l.tint) };
            }
            var sun = RenderSettings.sun;
            var from = Vector2.zero;
            if (sun != null && sun.enabled && sun.intensity > 0.02f) {
                var v = Quaternion.Inverse(_north) * -sun.transform.forward;
                from = new Vector2(v.x, v.z);
            }
            var face = Studio.Inside && _walk.Model?.Stand != null ? _walk.Model.Facing : _avatar.eulerAngles.y;
            _plan.Paint(_dots, _light, Mathf.DeltaAngle(_north.eulerAngles.y, face), from, sun != null && sun.color.b > sun.color.r ? new Color(0.72f, 0.82f, 1f) : new Color(1f, 0.82f, 0.35f));
            var now = Lab.Light(_light);
            WallPage.Set(_chosen, _light == 3 ? now.on ? "Fica onde for solta no mapa" : "Desligada. Clique nela para acender" : (now.on ? "" : "Desligada · ")
                + $"{Side(_north.eulerAngles.y + now.around - face)} · {now.away:0.0} m do avatar · {now.height:0.0} m de altura");
            WallPage.Set(_step, _fine ? "Voltar" : "Cor exata");
        }

        /// <summary>De que lado do avatar a luz vem, em graus a partir do rosto dele.</summary>
        private static string Side(float around) {
            var a = Mathf.DeltaAngle(0f, around);
            var side = Mathf.Abs(a);
            var hand = a > 0f ? "direita" : "esquerda";
            return side < 20f ? "De frente" : side > 160f ? "Por trás" : side < 70f ? "Pela frente, à " + hand + " dele" : side > 110f ? "Por trás, à " + hand + " dele" : "Do lado, à " + hand + " dele";
        }

        /// <summary>Uma superfície com fundo sólido e, no chão, um pé.</summary>
        private Transform Stand(Transform parent, Rect part, Vector3 at, float turn, float width, bool foot) {
            var t = new GameObject("Painel").transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0f, turn, 0f);
            if (part == Panel) _stands.Add(t);
            var height = width * part.height / part.width;
            _page.Show(t, "Página", part, Vector3.zero, new Vector2(width, height), true);
            Box(t, new Vector3(0f, 0f, 0.05f), new Vector3(width + 0.08f, height + 0.08f, 0.08f));
            if (foot) Box(t, new Vector3(0f, -at.y * 0.5f, 0.1f), new Vector3(0.12f, at.y, 0.06f));
            return t;
        }

        private void Box(Transform parent, Vector3 at, Vector3 size) {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Fundo";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = _dark;
        }

        private VisualElement Choice(VisualElement parent, ref float x, float y, string text, string hint, Action click, Func<bool> on, float width = 133f) =>
            _page.Button(parent, ref x, text, hint, click, y, width, 80f, 28f, on).parent;

        private void Sound(VisualElement parent, ref float x, float y, float width) {
            Choice(parent, ref x, y, "Som do clima", "Chuva, chuva com trovão e neve têm som. A música e o menu não mudam", () => WeatherSounds.Muted = !WeatherSounds.Muted, () => !WeatherSounds.Muted, width);
            _page.Switch();
        }

        private void Open(int tab) {
            _tab = tab;
            for (var i = 0; i < _pages.Length; i++) WallPage.Show(_pages[i], i == tab);
        }

        /// <summary>Traz o painel de luz para a frente de quem anda, ou o guarda.</summary>
        public void Bring(Vector3 feet, float yaw, float eye) {
            if (Near) { _near.SetActive(false); return; }
            // Um pouco para o lado, para o avatar e o espelho continuarem à vista.
            var turn = Quaternion.Euler(0f, yaw + 22f, 0f);
            _near.transform.SetPositionAndRotation(feet + turn * Vector3.forward * 2f + Vector3.up * Mathf.Max(0f, eye - 1.1f), turn);
            _near.SetActive(true);
        }

        public string Aim(Ray ray, bool use, bool hold, ref float wheel) {
            var hint = _page.Aim(ray, use, hold, ref wheel);
            return hint == "" ? "Laboratório" : hint;
        }

        /// <summary>Alguém está perto de um painel deste e virado para ele.</summary>
        private bool Seen(Vector3 feet) {
            if (Near) return true;
            var eye = _walk.View.Camera.transform;
            foreach (var s in _stands) {
                if (!s.gameObject.activeInHierarchy) continue;
                var to = s.position - eye.position;
                if (to.sqrMagnitude < 196f && Vector3.Dot(to.normalized, eye.forward) > 0.5f && Vector3.Dot(to, s.forward) > 0f) return true;
            }
            return false;
        }

        private readonly List<Transform> _stands = new List<Transform>();

        /// <param name="feet">Quem é iluminado: o avatar, ou a cópia que posa no estúdio.</param>
        public void Tick(Vector3 feet, Vector3 lit) {
            _feet = lit;
            if (LabShots.Left > 0) LabShots.Wanted = Seen(feet);
            // No estúdio o resto do mapa não é desenhado, nem as páginas dele.
            var away = !Near && !Holding && (Rest.Inside || Studio.Inside && !InStudio.activeSelf || !_page.InView(_walk.View.Camera.transform));
            _page.Rest(away);
            if (away || !_page.Tick()) return;
            WallPage.Set(_status, Lab.Describe());
            // Com o céu em imagem, hora e clima não valem: as barras passam a ser as dele.
            var bars = Lab.Shows(LabMode.Image) ? Lab.Image : Lab.Sky;
            if (_bars != bars) {
                _bars = bars;
                for (var i = 0; i < _sky.Length; i++) _sky[i].Use(bars[i]);
            }
            // Só o passo aberto trabalha.
            foreach (var r in _tab == 1 ? _sky : _tab == 2 ? _air : _tab == 3 ? _side : _tab == 4 ? _lens : Array.Empty<WallRow>()) r.Paint();
            if (_tab == 1) WallPage.Set(_clock, DateTime.Now.ToString("HH:mm"));
            if (_tab == 3) PaintPlan();
            if (_room == null) return;
            var p = _room.InverseTransformPoint(feet);
            _floor.Paint(p, Mathf.DeltaAngle(_room.eulerAngles.y, _walk.View.Camera.transform.eulerAngles.y), !Rest.Inside, _place);
            var goal = TestRoom.Places[_place];
            WallPage.Set(_goName, _place + "  " + goal.name);
            WallPage.Set(_goNote, goal.note);
            WallPage.Set(_go, _place == 0 ? "Voltar à entrada" : "Ir para " + goal.name);
            WallPage.Set(_where, _walk.Arrival ?? "Escolha um lugar");
        }

        public void Dispose() {
            _page.Dispose();
            Object.Destroy(_dark);
        }
    }
}
