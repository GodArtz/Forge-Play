using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O painel principal: uma tecla o abre ao lado da visão, em qualquer lugar do mapa, e a mesma tecla o fecha.
    /// Fechado ele não é desenhado nem atualizado.
    /// </summary>
    internal sealed class QuickPanel : IDisposable {
        internal enum Part { Place, Room, Light, Rain, Player, Mirrors, Seats, Filters, Panel, Sound }

        private const float Wide = 1040f, Tall = 940f, Rail = 216f, Left = Rail + 22f, Inner = Wide - Left - 26f, Top = 96f, Gap = 20f;
        // Meia largura do painel e a folga entre ele e a mira, em graus.
        private const float Half = 14.5f, Clear = 6f;

        private readonly WalkMode _walk;
        private readonly PlaySession _session;
        private readonly Transform _parent;
        private WallPage _page;
        private Transform _quad;
        private Material _paint;
        private Label _title, _status;
        private readonly VisualElement[] _in = new VisualElement[10], _out = new VisualElement[10];
        private readonly List<(VisualElement box, Action paint)> _live = new List<(VisualElement, Action)>();
        private VisualElement _shown, _box;
        private int _part;
        private bool _wasInside;
        private float _open, _slide = 1f, _far, _away, _bright = 0.9f;
        private Quaternion _base, _turn;
        private Vector2 _span;
        private Vector3 _from;

        /// <summary>Aberto, ou acabando de abrir.</summary>
        public bool On { get; private set; }
        public bool Holding => _page != null && _page.Holding;
        internal WallPage Page => _page;
        internal Transform Quad => _quad;
        /// <summary>Fechado e sem animação: não custa nada.</summary>
        internal bool Resting => !On && _open <= 0f;
        internal Part Shown => (Part)_part;

        public QuickPanel(WalkMode walk, PlaySession session, Transform parent) {
            _walk = walk;
            _session = session;
            _parent = parent;
        }

        // Abrir e fechar -----------------------------------------------------------------

        public void Toggle() { if (On) Close(); else Open(); }

        public void Open() {
            if (On) return;
            if (_page == null) Build();
            On = true;
            _away = 0f;
            _from = _walk.Body.Position;
            _base = Eye.rotation;
            Aside(Quick.Look.right);
            // Com uma parede colada deste lado, abre do outro.
            if (_far < Want * 0.45f) {
                var here = _far;
                Aside(!Quick.Look.right);
                if (_far <= here) Aside(Quick.Look.right);
            }
            _page.Rest(false);
            _quad.gameObject.SetActive(true);
            Choose(_part, false);
            _session.Menu.Play(MenuSound.Open, 0.45f);
            Place(0f);
        }

        public void Close(bool sound = true) {
            if (!On) return;
            On = false;
            if (sound) _session.Menu.Play(MenuSound.Close, 0.45f);
        }

        private Transform Eye => _walk.View.Camera.transform;
        /// <summary>A distância que fica bem para este avatar, sem nada no caminho.</summary>
        private float Want {
            get {
                var eye = _session.Body.EyeHeight;
                var far = Mathf.Clamp(eye * 0.72f, 0.28f, 1.7f);
                // Em terceira pessoa ele fica entre a câmera e o avatar.
                if (_walk.View.View != ViewMode.First) far = Mathf.Min(far, Mathf.Max(0.25f, Vector3.Distance(Eye.position, _walk.Body.Position + Vector3.up * (eye * 0.7f)) * 0.65f));
                return far;
            }
        }

        /// <summary>De um lado da visão, com folga até a mira e inteiro dentro da tela, mesmo estreita.</summary>
        private void Aside(bool right) {
            var cam = _walk.View.Camera;
            var tall = cam.fieldOfView * 0.5f;
            var edge = Mathf.Atan(Mathf.Tan(tall * Mathf.Deg2Rad) * cam.aspect) * Mathf.Rad2Deg * 0.94f;
            var half = Mathf.Min(Half * Quick.Look.size, (edge - Clear) * 0.5f);
            half = Mathf.Clamp(half, 5f, tall * 0.85f * Wide / Tall);
            var side = Mathf.Min(Clear + half + 1f, Mathf.Max(edge - half, half + 2f));
            _span = Vector2.one * Mathf.Tan(half * Mathf.Deg2Rad);
            _span.y *= Tall / Wide;
            _turn = _base * Quaternion.Euler(0f, right ? side : -side, 0f);
            _far = Room();
        }

        /// <summary>Até onde o painel inteiro cabe sem entrar em nada.</summary>
        private float Room() {
            var want = Want;
            var far = want;
            for (var i = 0; i < 5; i++) {
                var way = _turn * new Vector3(i == 4 ? 0f : i % 2 == 0 ? -_span.x : _span.x, i == 4 ? 0f : i < 2 ? -_span.y : _span.y, 1f);
                var length = way.magnitude;
                if (Physics.Raycast(Eye.position, way / length, out var hit, want * length * 1.12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(_session.Avatar.transform))
                    far = Mathf.Min(far, hit.distance / length * 0.88f);
            }
            return Mathf.Max(far, 0.12f);
        }

        /// <summary>Ele acompanha os olhos e fica parado no olhar: virar a cabeça leva a mira até ele.</summary>
        private void Place(float dt) {
            var room = Room();
            // Recua na hora; volta com calma.
            _far = room < _far ? room : Mathf.Lerp(_far, room, 1f - Mathf.Exp(-dt * 6f));
            var soft = Mathf.SmoothStep(0f, 1f, _open);
            _quad.SetPositionAndRotation(Eye.position + _turn * Vector3.forward * _far, _turn);
            var size = _span * (2f * _far * Mathf.Lerp(0.94f, 1f, soft));
            _quad.localScale = new Vector3(size.x, size.y, 1f);
            _paint.SetFloat("_Open", Mathf.Max(soft, 0.004f));
        }

        public string Aim(Ray ray, bool use, bool hold, ref float wheel) {
            if (!On || _open < 0.5f) return null;
            var hint = _page.Aim(ray, use, hold, ref wheel);
            return hint == "" ? $"{Quick.Main} ou Esc fecha o painel" : hint;
        }

        /// <summary>O que está escrito. O lugar dele é decidido depois da câmera.</summary>
        public void Tick(float dt) {
            if (Resting) {
                _page?.Rest(true);
                return;
            }
            _open = Mathf.MoveTowards(_open, On ? 1f : 0f, dt / (On ? 0.26f : 0.17f));
            if (Resting) {
                _quad.gameObject.SetActive(false);
                return;
            }
            if (On) {
                // Quem deu as costas ou foi embora não precisa mais dele.
                _away = Vector3.Angle(Eye.forward, _turn * Vector3.forward) > 75f ? _away + dt : 0f;
                if (_away > 1.2f || (_walk.Body.Position - _from).magnitude > _session.Body.EyeHeight * 2.6f) Close();
            }
            if (Rest.Inside != _wasInside) Choose(_part, false);
            // A parte nova chega de lado e clareia.
            if (_slide < 1f) {
                _slide = Mathf.MoveTowards(_slide, 1f, dt / 0.2f);
                var soft = 1f - Mathf.SmoothStep(0f, 1f, _slide);
                _shown.style.left = Left + soft * 46f;
                _shown.style.opacity = 1f - soft;
            }
            var dark = Rest.Inside ? Mathf.Clamp01(Mathf.Max(Rest.Night, 1f - Rest.Look.light * 1.3f, Rest.Asleep ? 1f : 0f)) : 0f;
            // No Modo dormir a tela inteira escurece, e o painel junto: aqui ele ganha de volta o bastante para se ler.
            _bright = Mathf.Lerp(_bright, Mathf.Clamp(0.26f / Rest.Veil, Mathf.Lerp(0.92f, 0.5f, dark), 2f), 1f - Mathf.Exp(-dt * 4f));
            _paint.SetFloat("_Power", _bright);
            if (!_page.Tick() && _slide >= 1f) return;
            WallPage.Set(_title, Studio.Inside ? "Estúdio" : Rest.Inside ? Rest.World.name : "Laboratório");
            WallPage.Set(_status, Rest.Inside ? Rest.Say() : Lab.Describe());
            foreach (var (box, paint) in _live) if (box == _shown) paint();
        }

        /// <summary>Depois de a câmera andar.</summary>
        public void LateTick(float dt) { if (!Resting) Place(dt); }

        internal void Choose(int part, bool slide = true) {
            if (slide && part == _part && _shown != null) return;
            _part = part;
            _wasInside = Rest.Inside;
            var next = _wasInside || _out[part] == null ? _in[part] : _out[part];
            for (var i = 0; i < _in.Length; i++) {
                WallPage.Show(_in[i], _in[i] == next);
                if (_out[i] != null) WallPage.Show(_out[i], _out[i] == next);
            }
            _shown = next;
            _slide = slide ? 0f : 0.999f;
            if (slide) _shown.style.opacity = 0f;
            if (Quick.Look.part != part || part == (int)Part.Seats && !Quick.Look.taught) Quick.Set(l => { l.part = part; l.taught |= part == (int)Part.Seats; });
        }

        // Peças --------------------------------------------------------------------------

        private VisualElement New(VisualElement[] list, Part part) {
            _box = WallPage.Area(_page.Root, Left, Top, Inner, Tall - Top - 16f, Color.clear);
            list[(int)part] = _box;
            WallPage.Show(_box, false);
            return _box;
        }

        private void Live(Action paint) => _live.Add((_box, paint));
        private static float Share(int n, float all = Inner) => (all - Gap * (n - 1)) / n;

        private void Head(string text, float y) {
            var l = WallPage.Line(_box, text, 25f, 2f, y, Inner, 34f, FontStyle.Bold);
            l.style.color = WallPage.Dim;
            // Um traço fino separa um assunto do outro.
            if (y > 0f) WallPage.Area(_box, 0f, y - 7f, Inner, 2f, new Color(1f, 1f, 1f, 0.1f));
        }

        private Label Note(string text, float y, float height, float size = 26f) {
            var l = WallPage.Line(_box, text, size, 2f, y, Inner, height);
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.color = new Color(1f, 1f, 1f, 0.72f);
            return l;
        }

        /// <summary>O que liga e desliga ganha uma chave; o resto é escolha.</summary>
        private static readonly string[] Switches = {
            "Cor em tudo", "Painel de luz", "Tela do player", "Modo dormir", "Luas", "Lua do chão", "Mureta", "Luzinhas", "Escurecer quando eu deitar", "A chuva apaga junto", "Hora do computador",
            "Local", "Sem som", "Trazer a tela", "Tela do quarto", "Tela no teto", "Ligado", "Travar aqui", "Desativar cadeiras e camas", "Deitar nas camas", "Escurecer ao deitar", "Tirar personagens de perto das camas"
        };

        private Label Key(ref float x, float y, float width, float height, float size, string text, string hint, Action use, Func<bool> on = null, Func<string> why = null) {
            var l = _page.Button(_box, ref x, text, hint, use, y, width, height, size, on);
            _page.Last.why = why;
            if (on != null && Array.IndexOf(Switches, text) >= 0) _page.Switch();
            return l;
        }

        private void Pick(string name, float y, string[] all, Func<int, string> hint, Action<int> use, Func<int, bool> on, Func<string> why = null, float size = 28f) {
            WallPage.Line(_box, name, 29f, 2f, y, 176f, 60f, FontStyle.Bold);
            var x = 180f;
            var width = Share(all.Length, Inner - x);
            for (var i = 0; i < all.Length; i++) {
                var k = i;
                Key(ref x, y, width, 60f, size, all[i], hint(i), () => use(k), () => on(k), why);
            }
        }

        private void Grid(float y, int columns, float height, float size, IReadOnlyList<(string name, string hint, Action use, Func<bool> on, Func<string> why)> all) {
            var width = Share(columns);
            var x = 0f;
            for (var i = 0; i < all.Count; i++) {
                if (i > 0 && i % columns == 0) { x = 0f; y += height + 14f; }
                Key(ref x, y, width, height, size, all[i].name, all[i].hint, all[i].use, all[i].on, all[i].why);
            }
        }

        private void Bar(string name, float y, Func<float> get, Action<float> set, Func<string> said = null, string hint = null) {
            WallPage.Line(_box, name, 29f, 2f, y, 176f, 50f, FontStyle.Bold);
            var fill = _page.Slide(_box, 180f, y, Inner - 180f - 118f, hint ?? name + ": arraste ou gire a roda", (v, _) => set(v), way => set(Mathf.Clamp01(get() + way * 0.05f)));
            var text = WallPage.Line(_box, "", 28f, Inner - 108f, y, 106f, 50f);
            text.style.unityTextAlign = TextAnchor.MiddleRight;
            Live(() => {
                WallPage.Wide(fill, get());
                WallPage.Set(text, said != null ? said() : Mathf.RoundToInt(get() * 100f) + "%");
            });
        }

        private void Bar(Knob k, float y, string name = null) => Bar(name ?? k.name, y, () => k.Part, v => k.Part = v, () => k.on != null && !k.on() ? "Deslig." : k.Say(k.get()), k.tip);

        // As partes ----------------------------------------------------------------------

        private void Build() {
            _part = Mathf.Clamp(Quick.Look.part, 0, (int)Part.Sound);
            _page = new WallPage(_parent, "Painel de atalho", Wide, Tall) { Viewer = _session.Avatar.transform, Loud = 0.5f };
            var root = _page.Root;
            WallPage.Area(root, 0f, 0f, Wide, Tall, WallPage.Back);
            WallPage.Area(root, 0f, 0f, Rail, Tall, new Color(1f, 1f, 1f, 0.035f));
            _title = WallPage.Line(root, "", 36f, Left, 8f, Inner - 290f, 46f, FontStyle.Bold);
            _status = WallPage.Line(root, "", 23f, Left, 52f, Inner - 290f, 32f);
            _status.style.color = WallPage.Dim;
            var back = Wide - 26f - 72f - 16f - 174f;
            _page.Button(root, ref back, "Respawn", "Volta à entrada do mapa, de onde você estiver. Tecla Home", () => { Close(false); _walk.GoTo(0); }, 14f, 174f, 60f, 27f);
            var at = Wide - 26f - 72f;
            Icon(root, ref at, Glyph.Close, "Fechar", () => Close(), null);
            var tabs = new[] { ("Lugar", Glyph.Globe, "O quarto e os lugares do mapa"), ("Quarto", Glyph.Home, "Os botões do quarto, e a cor dele"), ("Luz", Glyph.Sun, "As luzes e a hora de apagar"), ("Chuva e sons", Glyph.Drop, "O tempo lá fora e o volume de cada som"),
                ("Player", Glyph.Play, "O vídeo ou a música que está tocando"), ("Espelhos", Glyph.Mirror, "Pessoal, do rosto e da sala"), ("Assentos", Glyph.Person, "Cadeiras e camas"), ("Filtros", Glyph.Filter, "A imagem do lugar"),
                ("Ajustes", Glyph.Gear, "Tecla, lado e tamanho deste painel"), ("Reverb", Glyph.Volume, "O som que volta das paredes") };
            WallPage.Line(root, "Este painel", 23f, 16f, 728f, Rail - 24f, 34f, FontStyle.Bold).style.color = WallPage.Dim;
            for (var i = 0; i < tabs.Length; i++) {
                var k = i;
                var x = 12f;
                var b = _page.Button(root, ref x, "", tabs[i].Item3, () => Choose(k), 18f + i * 88f + (i > 7 ? 42f : 0f), Rail - 24f, 80f, 20f, () => _part == k).parent;
                WallPage.Put(b, new MenuGlyph(tabs[i].Item2), 14f, 21f, 38f, 38f);
                WallPage.Line(b, tabs[i].Item1, 25f, 64f, 0f, Rail - 24f - 68f, 80f, FontStyle.Bold).style.whiteSpace = WhiteSpace.Normal;
            }
            Places();
            RoomInside();
            RoomOutside();
            LightInside();
            LightOutside();
            RainInside();
            RainOutside();
            Player();
            Glass();
            Seats();
            FiltersInside();
            FiltersOutside();
            Own();
            Sound();

            _paint = new Material(Shader.Find("Hidden/GodArtz/Forge/Quick")) { mainTexture = _page.Image };
            _paint.SetFloat("_Tall", Tall / Wide);
            _quad = _page.Show(_parent, "Painel de atalho", new Rect(0f, 0f, Wide, Tall), Vector3.zero, Vector2.one, true);
            _quad.GetComponent<Renderer>().sharedMaterial = _paint;
            // Só a sua câmera o vê: nem a foto, nem o espelho.
            _quad.gameObject.layer = PhotoCamera.HiddenLayer;
        }

        private void Icon(VisualElement root, ref float x, Glyph icon, string hint, Action use, Func<bool> on) {
            var b = _page.Button(root, ref x, "", hint, use, 12f, 72f, 66f, 20f, on).parent;
            WallPage.Put(b, new MenuGlyph(icon), 16f, 13f, 40f, 40f);
        }

        private string NoMap() => _walk.UsesRoom ? null : "Só no mapa do Forge. Esta cena tem chão próprio";

        private void Places() {
            New(_in, Part.Place);
            const float tall = 330f;
            var w = Rest.World;
            var shot = _page.Card(_box, 0f, 0f, Inner, tall, w.name, w.note, "Ir para o quarto: " + w.name, () => { Close(false); _walk.Visit(); }, () => Rest.Inside, null);
            _page.Last.why = NoMap;
            if (Rest.Picture?.Invoke(w.Picture) is { } picture) {
                shot.style.backgroundImage = new StyleBackground(picture);
                shot.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                shot.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                shot.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            }
            Head("No mapa", 362f);
            const int across = 2;
            var x = 0f;
            var at = 0;
            for (var i = 0; i < TestRoom.Places.Length; i++) {
                if (i == TestRoom.RestPlace) continue;
                var k = i;
                if (at % across == 0) x = 0f;
                Key(ref x, 402f + at++ / across * 110f, Share(across), 98f, 32f, i == 0 ? "Entrada" : TestRoom.Places[i].name, TestRoom.Places[i].note, () => { Close(false); _walk.GoTo(k); }, null, () => k == 0 ? null : NoMap());
            }
        }

        private void RoomInside() {
            New(_in, Part.Room);
            Head("Deste quarto", 0f);
            var x = 0f;
            // Até oito, quatro por linha.
            const int row = 4;
            for (var i = 0; i < row * 2; i++) {
                var k = i;
                RestRoom.Act Now() => _walk.Room is { } r && k < r.Acts.Count ? r.Acts[k] : null;
                if (i % row == 0) x = 0f;
                var l = _page.Button(_box, ref x, "", "", () => Now()?.use(), 38f + i / row * 76f, Share(row), 64f, 25f, () => Now()?.on != null && Now().on());
                var spot = _page.Last;
                Live(() => {
                    var act = Now();
                    WallPage.Show(l.parent, act != null);
                    if (act == null) return;
                    WallPage.Set(l, act.name);
                    spot.hint = act.hint;
                });
            }
            Head("Cor, brilho e vibe", 200f);
            Grid(238f, 1, 60f, 28f, new (string, string, Action, Func<bool>, Func<string>)[] {
                ("Cor em tudo", "Pinta também móveis, paredes, névoa, céu e água. O avatar e a tela ficam como são", () => Rest.Dress((ref RoomStyle s) => { s.all = !s.all; if (s.all && s.tint < 0.05f) s.tint = 0.7f; }), () => Rest.Style.all, null)
            });
            const int hues = 8;
            var side = Share(hues + 2);
            x = 0f;
            for (var i = 0; i < hues; i++) {
                var hue = i / (float)hues;
                var color = Color.HSVToRGB(hue, 0.78f, 0.95f);
                var cell = _page.Button(_box, ref x, "", "Esta cor nas luzes do quarto", () => Rest.Dress((ref RoomStyle s) => { s.hue = hue; if (s.tint < 0.05f) s.tint = 0.7f; }), 318f, side, 60f, 20f).parent;
                _page.Last.rest = () => color;
                var ring = WallPage.Area(cell, side * 0.5f - 10f, 20f, 20f, 20f, Color.white);
                ScreenUi.Round(ring, 10f);
                Live(() => WallPage.Show(ring, Rest.Style is var s && s.tint > 0f && Mathf.Abs(Mathf.DeltaAngle(s.hue * 360f, hue * 360f)) < 22f));
            }
            Key(ref x, 318f, side * 2f + Gap, 60f, 26f, "Sem cor", "Tudo na cor de sempre", () => Rest.Dress((ref RoomStyle s) => s.tint = 0f), () => Rest.Style.tint <= 0f);
            Bar("Tom", 390f, () => Rest.Style.hue, v => Rest.Dress((ref RoomStyle s) => { s.hue = Mathf.Min(v, 0.996f); if (s.tint < 0.05f) s.tint = 0.7f; }), () => Mathf.RoundToInt(Rest.Style.hue * 360f) + "°", "Escolhe a cor com mais cuidado");
            Bar("Força", 442f, () => Rest.Style.tint, v => Rest.Dress((ref RoomStyle s) => s.tint = v), null, "O quanto a cor entra na luz, ou em tudo");
            Bar("Brilho", 494f, () => Mathf.InverseLerp(RoomStyle.Dimmest, RoomStyle.Brightest, Rest.Style.bright), v => Rest.Dress((ref RoomStyle s) => s.bright = Mathf.Lerp(RoomStyle.Dimmest, RoomStyle.Brightest, v)), () => Mathf.RoundToInt(Rest.Style.bright * 100f) + "%", "A força das luzes do quarto");
            var vibes = new List<(string, string, Action, Func<bool>, Func<string>)>();
            for (var i = 0; i < RestVibe.All.Length; i++) {
                var k = i;
                vibes.Add((RestVibe.All[i].name, RestVibe.All[i].hint, () => Rest.Dress((ref RoomStyle s) => s.vibe = k), () => Rest.Style.vibe == k, null));
            }
            Grid(558f, 3, 62f, 28f, vibes);
            x = 0f;
            Key(ref x, 722f, Inner, 60f, 28f, "Quarto original", "Tira a cor, o brilho e a vibe", () => Rest.Dress((ref RoomStyle s) => s = RoomStyle.Normal), () => Rest.Style.Equals(RoomStyle.Normal));
        }

        private void RoomOutside() {
            New(_out, Part.Room);
            Note("Dentro do quarto, aqui ficam os botões dele e a cor, o brilho e a vibe das luzes.", 0f, 90f, 28f);
            Head("Trazer para perto", 110f);
            Grid(150f, 2, 84f, 30f, new (string, string, Action, Func<bool>, Func<string>)[] {
                ("Painel de luz", "O painel de luz e clima, ou o guarda", () => _walk.BringPanel(), () => _walk.PanelNear, null),
                ("Tela do player", "A tela grande, ou a devolve ao lugar", () => _walk.BringScreen(), () => _walk.ScreenNear, null),
                ("Luz móvel", "Uma luz que se pega com a mão", () => _walk.BringLamp(), null, null),
                ("Devolver objetos", "O que foi pego volta para o lugar", () => _walk.RestoreThings(), null, NoMap)
            });
        }

        private void LightInside() {
            New(_in, Part.Light);
            var x = 0f;
            Key(ref x, 0f, Inner, 76f, 36f, "Modo dormir", "Luzes fracas e quentes, a vista de fora escura e os sons mais baixos. De novo devolve tudo", () => Rest.Set(l => l.sleep = !l.sleep, true), () => Rest.Look.sleep);
            Bar("Força", 88f, () => Rest.Look.sleepy, v => Rest.Set(l => { l.sleepy = v; l.sleep = true; }), null, "O quanto o Modo dormir escurece. Mexer aqui já liga");
            Bar("Luz", 152f, () => Rest.Look.light, v => Rest.Set(l => l.light = v, true), null, "A força de todas as luzes");
            Bar("Escuro", 204f, () => Rest.Look.dark, v => Rest.Set(l => l.dark = v, true), null, "As luzes se apagam em ordem e esquentam. A vista de fora fica");
            Head("Uma por uma", 262f);
            x = 0f;
            void One(string name, Func<RestLook, bool> on, Action<RestLook> turn) => Key(ref x, 298f, Share(3), 66f, 28f, name, "Acende ou apaga", () => Flip(turn), () => !Rest.Asleep && on(Rest.Look));
            One("Luas", l => l.lamps, l => l.lamps = !l.lamps);
            One("Lua do chão", l => l.living, l => l.living = !l.living);
            One("Mureta", l => l.porch, l => l.porch = !l.porch);
            Grid(376f, 3, 66f, 28f, new (string, string, Action, Func<bool>, Func<string>)[] {
                ("Luzinhas", "O cordão de luzinhas", () => Flip(l => l.fairy = !l.fairy), () => Rest.Look.fairy && !Rest.Asleep, null),
                ("Acender tudo", "Todas as luzes, sem escuro nem Modo dormir", () => Rest.Set(l => { l.sleep = false; l.lamps = l.living = l.porch = l.fairy = true; l.dark = 0f; }, true), null, null),
                ("Apagar luzes", "Todas as luzes do quarto", () => Rest.Set(l => l.lamps = l.living = l.porch = l.fairy = false), null, null)
            });
            Head("Apagar em", 456f);
            var times = new List<(string, string, Action, Func<bool>, Func<string>)>();
            foreach (var minutes in Rest.Times) times.Add((minutes + " min", $"Tela e luzes se apagam aos poucos em {minutes} minutos. De novo para desistir", () => Rest.Fade(minutes), () => Rest.Minutes == minutes, null));
            Grid(492f, 3, 66f, 30f, times);
            Grid(570f, 2, 72f, 28f, new (string, string, Action, Func<bool>, Func<string>)[] {
                ("Escurecer quando eu deitar", "Deitado e quieto por um minuto, o quarto escurece aos poucos", () => Rest.Set(l => l.dusk = !l.dusk), () => Rest.Look.dusk, null),
                ("A chuva apaga junto", "No fim do tempo a chuva também se cala", () => Rest.Set(l => l.hush = !l.hush), () => Rest.Look.hush, null)
            });
        }

        private static void Flip(Action<RestLook> turn) => Rest.Set(l => { if (!Rest.Asleep) turn(l); }, true);

        private void LightOutside() {
            New(_out, Part.Light);
            Bar(Lab.Sky[0], 0f);
            Grid(62f, 2, 62f, 28f, new (string, string, Action, Func<bool>, Func<string>)[] {
                ("Hora do computador", "O sol acompanha o relógio", () => Lab.Sync(!Lab.Look.sync), () => Lab.Look.sync, null),
                ("Luz da cena", "A iluminação que a cena já tinha", Lab.Scene, () => Lab.Shows(LabMode.Scene), null)
            });
            Head("Combinações", 148f);
            var all = new List<(string, string, Action, Func<bool>, Func<string>)>();
            for (var i = 0; i < LabMixes.All.Length; i++) {
                var k = i;
                all.Add((LabMixes.All[i].name, LabMixes.All[i].note, () => LabMixes.Use(k), null, null));
            }
            Grid(186f, 3, 84f, 28f, all);
        }

        private void RainInside() {
            New(_in, Part.Rain);
            Pick("Chuva", 0f, Rest.RainNames, i => "Tipo de chuva: " + Rest.RainNames[i], i => Rest.Set(l => l.rain = (RestRain)i), i => Rest.Look.rain == (RestRain)i);
            Pick("Trovão", 70f, Rest.ThunderNames, i => i == 0 ? "Sem trovão nem relâmpago" : i == 1 ? "Longe, de vez em quando" : "Mais perto e mais seguido", i => Rest.Set(l => l.thunder = (RestThunder)i), i => Rest.Look.thunder == (RestThunder)i);
            Bar("Volume", 150f, () => Rest.Look.volume, v => Rest.Set(l => l.volume = v), null, "Todos os sons do quarto");
            for (var i = 0; i < Rest.SoundNames.Length; i++) {
                var s = (RestSound)i;
                Bar(Rest.SoundNames[i], 214f + i * 58f, () => Rest.Look.mix[(int)s], v => Rest.Turn(s, v), null, "O volume só deste som");
            }
            var mixes = new List<(string, string, Action, Func<bool>, Func<string>)>();
            foreach (var m in Rest.Mixes) mixes.Add((m.name, m.hint, () => Rest.Use(m), () => Rest.Same(Rest.Look.mix, m.mix), null));
            mixes.Add(("Minha", "A última mistura que você ajeitou nas barras", Rest.UseMine, () => Rest.Same(Rest.Look.mix, Rest.Look.mine), () => Rest.Look.mine == null ? "Mexa em uma barra e ela fica guardada aqui" : null));
            Grid(590f, 3, 70f, 28f, mixes);
        }

        private void RainOutside() {
            New(_out, Part.Rain);
            var all = new List<(string, string, Action, Func<bool>, Func<string>)>();
            for (var i = 0; i < Lab.WeatherNames.Length; i++) {
                var w = (Weather)i;
                all.Add((Lab.WeatherNames[i] == "Chuva com trovão" ? "Trovoada" : Lab.WeatherNames[i], "O tempo no mapa. A hora continua a mesma", () => Lab.SetWeather(w), () => Lab.Shows(LabMode.Sky) && Lab.Look.weather == w, null));
            }
            all.Add(("Sem som", "Cala o som do clima", () => WeatherSounds.Muted = !WeatherSounds.Muted, () => WeatherSounds.Muted, null));
            Grid(0f, 2, 80f, 30f, all);
            Bar(Lab.Sky[1], 396f, "Força");
            Bar(Lab.Sky[2], 456f);
            Bar(Lab.Sky[3], 516f, "Neblina");
        }

        private void Player() {
            New(_in, Part.Player);
            var name = WallPage.Line(_box, "", 34f, 2f, 0f, Inner - 170f, 50f, FontStyle.Bold);
            var state = WallPage.Line(_box, "", 26f, 2f, 48f, Inner - 170f, 40f);
            state.style.color = WallPage.Dim;
            MediaPlayer Now() => _session.Media;
            string None() => Now()?.Item == null ? "Nada na fila. Copie um link e use Colar link" : null;
            var wide = Inner - 226f;
            var time = _page.Slide(_box, 0f, 94f, wide, "Arraste até o ponto que quer e solte", (v, done) => { if (done && Now() is { } m) m.Seek(v * m.Length); });
            var clock = WallPage.Line(_box, "", 26f, wide + 10f, 94f, 216f, 52f);
            clock.style.unityTextAlign = TextAnchor.MiddleRight;
            Label play = null;
            var x = Inner - 150f;
            Key(ref x, 0f, 150f, 80f, 28f, "Local", "Liga ou desliga o player neste computador. Desligado, nada dele roda em segundo plano, nem o AudioLink. Ligar volta ao mesmo ponto", () => Now()?.Power(!Now().On), () => Now()?.On == true);
            x = 0f;
            var width = Share(5);
            Key(ref x, 160f, width, 90f, 25f, "Anterior", "O de antes, ou o começo deste", () => Now()?.Previous(), null, None);
            Key(ref x, 160f, width, 90f, 28f, "-10 s", "Volta dez segundos", () => Now()?.Skip(-10f), null, () => None() ?? (Now().CanSeek ? null : "Este não deixa escolher o ponto"));
            play = Key(ref x, 160f, width, 90f, 28f, "Tocar", "Toca ou pausa", () => Now()?.Toggle(), () => Now()?.State == MediaState.Playing, None);
            Key(ref x, 160f, width, 90f, 28f, "+10 s", "Avança dez segundos", () => Now()?.Skip(10f), null, () => None() ?? (Now().CanSeek ? null : "Este não deixa escolher o ponto"));
            Key(ref x, 160f, width, 90f, 25f, "Próximo", "O seguinte da fila", () => Now()?.Next(), null, None);
            Bar("Volume", 274f, () => MediaQueue.Volume, v => { MediaQueue.Volume = v; if (v > 0f) MediaQueue.Muted = false; }, () => MediaQueue.Muted ? "Mudo" : Mathf.RoundToInt(MediaQueue.Volume * 100f) + "%", "O volume do player, só para você");
            Grid(346f, 3, 84f, 27f, new (string, string, Action, Func<bool>, Func<string>)[] {
                ("Colar link", "Toca o link de vídeo que você copiou", () => { if (MediaQueue.Paste(GUIUtility.systemCopyBuffer, true) is { } why) _walk.Tell(why); }, null, null),
                ("Sem som", "Cala o player, só para você", () => MediaQueue.Muted = !MediaQueue.Muted, () => MediaQueue.Muted, null),
                ("Trazer a tela", "A tela grande vem para perto, com a barra de link e a fila. De novo, ela volta", () => _walk.BringScreen(), () => _walk.ScreenNear, null),
                ("Tela do quarto", "Abre ou guarda a tela do quarto. O vídeo é o mesmo em todas", () => _walk.Room?.TurnScreen(), () => _walk.Room is { HasScreen: true } && Rest.Look.tele && !Rest.Asleep, () => _walk.Room is { HasScreen: true } ? null : "Só dentro do quarto"),
                ("Tela no teto", "O vídeo em cima da cama", () => Flip(l => l.screen = !l.screen), () => Rest.Inside && Rest.Look.screen && !Rest.Asleep, () => Rest.Inside ? null : "Só dentro do quarto"),
                ("Repetir", "Repete este, a fila toda ou nada", () => MediaQueue.Repeat = (MediaRepeat)(((int)MediaQueue.Repeat + 1) % 3), () => MediaQueue.Repeat != MediaRepeat.Off, null)
            });
            var room = WallPage.Line(_box, "", 26f, 2f, 556f, Inner, 40f);
            room.style.color = WallPage.Dim;
            Live(() => {
                var m = Now();
                WallPage.Set(name, None() != null ? "Nada tocando" : m.Title);
                WallPage.Set(state, m == null || None() != null ? "Copie o link de um vídeo e use Colar link" : m.Status);
                WallPage.Wide(time, _page.Dragging(time, out var to) ? to : m != null && m.Length > 0f ? m.Time / m.Length : 0f);
                WallPage.Set(clock, m == null || None() != null ? "" : m.Clock);
                WallPage.Set(play, m?.State == MediaState.Playing ? "Pausar" : "Tocar");
                WallPage.Set(room, MediaQueue.Items.Count == 1 ? "1 na fila" : MediaQueue.Items.Count + " na fila");
            });
        }

        private void Glass() {
            New(_in, Part.Mirrors);
            Head("Pessoal", 0f);
            Grid(38f, 3, 66f, 28f, new (string, string, Action, Func<bool>, Func<string>)[] {
                ("Ligado", "O espelho à sua frente", () => _walk.TogglePersonalMirror(), () => _walk.PersonalMirrorOn, null),
                ("Travar aqui", "Fica preso neste ponto, ou volta a seguir você", () => _walk.ToggleMirrorLock(), () => _walk.MirrorLocked, null),
                ("Restaurar", "Volta aos ajustes de fábrica, à sua frente", () => _walk.ResetPersonalMirror(), null, () => _walk.PersonalMirrorOn ? null : "Ligue o espelho pessoal primeiro")
            });
            Bar(Mirrors.PersonalOpacity, 118f, "Opacidade");
            Pick("Segue", 176f, new[] { "Nada", "O corpo", "A cabeça" }, i => Mirrors.TrackingNotes[i], i => Mirrors.Tracking = (MirrorTracking)i, i => Mirrors.Tracking == (MirrorTracking)i);
            Head("Do rosto", 254f);
            var faces = new List<(string, string, Action, Func<bool>, Func<string>)>();
            for (var i = 0; i < Mirrors.FaceNames.Length; i++) {
                var mode = (FaceMode)i;
                faces.Add((Mirrors.FaceNames[i], "O quadro com o seu rosto, no canto da tela", () => _walk.SetFace(mode), () => _walk.Face == mode, null));
            }
            Grid(292f, 4, 66f, 22f, faces);
            Bar(Mirrors.FaceOpacity, 372f, "Opacidade");
            Bar(Mirrors.FaceSize, 426f, "Tamanho");
            Bar(Mirrors.FaceZoom, 480f, "Zoom");
            Head("Da sala", 550f);
            string Away() => Rest.Inside ? "O quarto não tem espelho de parede. Use o pessoal" : NoMap();
            Grid(588f, 4, 66f, 23f, new (string, string, Action, Func<bool>, Func<string>)[] {
                ("Ligado", "O espelho da parede", () => _walk.ToggleRoomMirror(), () => _walk.RoomMirrorOn, Away),
                (Mirrors.RoomNames[0], Mirrors.RoomNotes[0], () => Mirrors.Room = RoomMirrorKind.Full, () => Mirrors.Room == RoomMirrorKind.Full, Away),
                (Mirrors.RoomNames[1], Mirrors.RoomNotes[1], () => Mirrors.Room = RoomMirrorKind.Light, () => Mirrors.Room == RoomMirrorKind.Light, Away),
                (Mirrors.RoomNames[2], Mirrors.RoomNotes[2], () => Mirrors.Room = RoomMirrorKind.Clear, () => Mirrors.Room == RoomMirrorKind.Clear, Away)
            });
        }

        private void Seats() {
            New(_in, Part.Seats);
            var x = 0f;
            Key(ref x, 0f, Inner, 100f, 36f, "Desativar cadeiras e camas", "O clique não senta nem deita ninguém. Os modelos ficam no lugar", () => Rest.Set(l => l.seats = !l.seats), () => !Rest.Look.seats);
            Note("Ligado: clicar nos assentos não faz nada. Os móveis continuam no lugar.", 112f, 76f);
            x = 0f;
            Key(ref x, 212f, Inner, 100f, 36f, "Deitar nas camas", "Clicar na cama deita. Vem desligado", () => Rest.Set(l => l.lying = !l.lying), () => Rest.Look.lying && Rest.Look.seats, () => Rest.Look.seats ? null : "Os assentos estão desligados");
            Note("Vem desligado, para ninguém deitar sem querer. As espreguiçadeiras não dependem deste botão.", 324f, 76f);
            x = 0f;
            Key(ref x, 424f, Share(2), 84f, 30f, "Levantar", "Sai da cama ou da cadeira", () => _walk.Body.Rise(), null, () => _walk.Body.Chair == null ? "Você já está em pé" : null);
            Key(ref x, 424f, Share(2), 84f, 27f, "Escurecer ao deitar", "Deitado e quieto por um minuto, o quarto escurece aos poucos", () => Rest.Set(l => l.dusk = !l.dusk), () => Rest.Look.dusk);
            x = 0f;
            Key(ref x, 540f, Inner, 100f, 36f, "Tirar personagens de perto das camas", "Some quem mora perto de onde se dorme", () => Rest.Set(l => l.folk = !l.folk), () => !Rest.Look.folk);
            Note("Ligado: quem cuida do telescópio sai de perto das camas. O gato fica.", 652f, 76f);
        }

        private void FiltersInside() {
            New(_in, Part.Filters);
            for (var i = 0; i < RestTone.Dials.Length; i++) {
                var d = RestTone.Dials[i];
                Bar(d.name, i * 50f, () => d.Part(Rest.Tone), v => Rest.Set(l => d.set(l.image, Mathf.Lerp(d.min, d.max, v))), () => Mathf.RoundToInt(d.get(Rest.Tone) * 100f) + "%", d.hint);
            }
            Bar("Vidros", RestTone.Dials.Length * 50f, () => Rest.Look.glass ? Rest.Look.blur : 0f, v => Rest.Set(l => { l.blur = v; l.glass = v > 0.004f; }), null, "O quanto a vista atrás do vidro fica borrada");
            var all = new List<(string, string, Action, Func<bool>, Func<string>)> { ("Do lugar", "A imagem pronta deste lugar", () => Rest.Use(RestTone.Home), () => Rest.Tone.Same(RestTone.Home), null) };
            foreach (var (name, hint, tone) in RestTone.All) all.Add((name, hint, () => Rest.Use(tone), () => Rest.Tone.Same(tone), null));
            all.Add(("Desligar tudo", "Tira a sombra dos cantos, os filtros e o borrado dos vidros", () => { Rest.Use(new RestTone()); Rest.Set(l => l.glass = false); }, () => Rest.Tone.Same(new RestTone()) && !Rest.Look.glass, null));
            Grid(474f, 3, 70f, 28f, all);
            Detail(650f);
        }

        private void Detail(float y) => Pick("Qualidade", y, Lab.QualityNames, i => i == 0 ? "O mais rápido: sem sombra nos cantos nem borrado, e com reflexo mais simples" : i == 1 ? "O meio-termo" : "Tudo ligado", i => Lab.Quality = (LabQuality)i, i => Lab.Quality == (LabQuality)i, null, 25f);

        private void FiltersOutside() {
            New(_out, Part.Filters);
            var y = 0f;
            foreach (var k in Lab.Lens) { Bar(k, y); y += 58f; }
            var x = 0f;
            Key(ref x, y + 14f, Inner, 74f, 30f, "Desligar a lente", "Tira os efeitos e guarda os valores deles", Lab.ClearLens);
            Detail(y + 112f);
        }

        private void Own() {
            New(_in, Part.Panel);
            Head("Um toque no TAB abre e fecha. Esta letra também", 0f);
            var x = 0f;
            foreach (var letter in Quick.Letters) Key(ref x, 38f, Share(Quick.Letters.Length), 76f, 34f, letter, "Usar a tecla " + letter + ". Nenhuma destas faz outra coisa", () => Quick.Set(l => l.key = letter), () => Quick.Look.key == letter);
            Note("Esc também fecha. Ele se fecha sozinho quando você se afasta ou vira as costas.", 120f, 70f, 25f);
            Pick("Lado", 206f, new[] { "Esquerda", "Direita" }, i => "De que lado da visão ele abre", i => { Quick.Set(l => l.right = i == 1); Aside(i == 1); }, i => Quick.Look.right == (i == 1));
            Bar("Tamanho", 282f, () => Mathf.InverseLerp(Quick.Least, Quick.Most, Quick.Look.size), v => { Quick.Set(l => l.size = Mathf.Lerp(Quick.Least, Quick.Most, v)); _resized = true; }, () => Mathf.RoundToInt(Quick.Look.size * 100f) + "%", "Vale quando você soltar");
            Live(() => { if (_resized && !_page.Holding) { _resized = false; Aside(Vector3.Dot(_base * Vector3.right, _turn * Vector3.forward) > 0f); } });
            Pick("Nos óculos", 352f, new[] { "2 vezes para cima", "2 vezes para baixo" }, i => "O analógico direito, empurrado duas vezes seguidas", i => Quick.Set(l => l.down = i == 1), i => Quick.Look.down == (i == 1), null, 25f);
            Note("Os óculos só valem no mapa publicado. No Unity o teste é pelo teclado.", 424f, 70f, 25f);
        }

        private void Sound() {
            New(_in, Part.Sound);
            Bar("Reverb", 0f, () => Echo.Force, v => Echo.Force = v < 0.02f ? 0f : v, () => Echo.Force <= 0f ? "Deslig." : Mathf.RoundToInt(Echo.Force * 100f) + "%", "O som volta das paredes conforme o tamanho do lugar. Só para você");
            var place = Note("", 54f, 36f, 25f);
            Live(() => WallPage.Set(place, Echo.Say()));
        }

        private bool _resized;

        public void Dispose() {
            if (_page == null) return;
            _page.Dispose();
            Object.Destroy(_paint);
            if (_quad != null) Object.Destroy(_quad.gameObject);
        }
    }
}
