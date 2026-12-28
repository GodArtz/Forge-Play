using System;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>O painel ao lado da cama. Fica apagado e só clareia quando alguém olha para ele.</summary>
    internal sealed class RestPanel : IDisposable {
        private const float Wide = 900f, Tall = 1010f, Pad = 30f, Inner = Wide - Pad * 2f, Seal = 640f;

        private readonly WallPage _page;
        private readonly Transform _root;
        private readonly Material _paint, _case;
        private readonly PlaySession _session;
        private readonly Label _status, _volumeText, _lightText, _nightText, _nightTold, _rise;
        private readonly VisualElement _volume, _light, _night, _dark, _room, _look, _table;
        private readonly VisualElement[] _bars = new VisualElement[Rest.SoundNames.Length];
        private readonly Label[] _barTexts = new Label[Rest.SoundNames.Length];
        private readonly VisualElement[] _dials = new VisualElement[RestTone.Dials.Length];
        private readonly Label[] _dialTexts = new Label[RestTone.Dials.Length];
        private readonly VisualElement _blur;
        private readonly Label _blurText;
        private int _open;
        private readonly Mesh _back;
        private float _aimed = -10f, _bright = 0.3f;
        private bool _paused;

        public bool Holding => _page.Holding;

        public RestPanel(PlaySession session, RestRoom room, Action rise) {
            _session = session;
            var root = _root = room.Root;
            _page = new WallPage(root, "Painel do quarto", Wide + Seal, Tall) { Viewer = session.Avatar.transform, Loud = 0.4f };
            _paint = new Material(Shader.Find("Hidden/GodArtz/Forge/Paper"));
            _case = new Material(Shader.Find("Hidden/GodArtz/Forge/Room"));
            _back = new RoomMesh().Of(new Color(0.09f, 0.07f, 0.07f), Stuff.Plain, 0.2f).Round(new Vector3(0f, 0f, 0.025f), new Vector3(0.64f, 0.71f, 0.035f), 0.017f).Make("Fundo do painel");
            var box = WallPage.Area(_page.Root, 0f, 0f, Wide, Tall, WallPage.Back);
            var tab = Pad;
            foreach (var (name, hint, k) in new[] { ("Quarto", "Chuva, luzes e hora de apagar", 0), ("Imagem", "Modo noturno, sombra nos cantos e filtros", 3), ("Sons", "O volume de cada som e as misturas prontas", 1) })
                _page.Button(box, ref tab, name, hint, () => Page(k), 12f, 190f, 68f, 32f, () => _open == k);
                _page.Tab();
            _status = WallPage.Line(box, "", 26f, 706f, 14f, Wide - Pad - 706f, 64f);
            _status.style.color = WallPage.Dim;
            _status.style.unityTextAlign = TextAnchor.MiddleRight;

            var whole = box;
            box = _room = WallPage.Area(whole, 0f, 90f, Wide, Tall - 90f, Color.clear);
            Pick(box, "Chuva", 6f, Rest.RainNames, i => "Tipo de chuva: " + Rest.RainNames[i], i => Rest.Set(l => l.rain = (RestRain)i), i => Rest.Look.rain == (RestRain)i);
            Pick(box, "Trovão", 104f, Rest.ThunderNames, i => i == 0 ? "Sem trovão nem relâmpago" : i == 1 ? "Trovão longe, de vez em quando" : "Trovão mais perto e mais seguido", i => Rest.Set(l => l.thunder = (RestThunder)i), i => Rest.Look.thunder == (RestThunder)i);
            _volume = Bar(box, "Volume", 212f, out _volumeText, v => Rest.Set(l => l.volume = v), way => Rest.Set(l => l.volume = Mathf.Clamp01(l.volume + way * 0.05f)));
            _light = Bar(box, "Luz", 284f, out _lightText, v => Rest.Set(l => l.light = v, true), way => Rest.Set(l => l.light = Mathf.Clamp01(l.light + way * 0.05f), true));
            _night = Night(box, 356f, out _nightText);
            var x = Pad;
            void Switch(string name, string hint, Action<RestLook> turn, Func<RestLook, bool> on) {
                _page.Button(box, ref x, name, hint, () => Rest.Set(l => { if (!Rest.Asleep) turn(l); }, true), 446f, 266f, 92f, 32f, () => !Rest.Asleep && on(Rest.Look));
                _page.Switch();
            }
            void Awake() => _page.Last.why = () => Rest.Asleep ? "O quarto está dormindo: use Acender de novo" : null;
            Switch("Luzes", "Todas as luzes do lugar de uma vez. Cada uma também se clica no lugar dela", l => l.lamps = l.living = l.porch = !(l.lamps || l.living || l.porch), l => l.lamps || l.living || l.porch); Awake();
            Switch("Luzinhas", "O cordão de luzinhas", l => l.fairy = !l.fairy, l => l.fairy); Awake();
            Switch("Tela no teto", "O vídeo do player em cima da cama. Sem vídeo, um céu estrelado", l => l.screen = !l.screen, l => l.screen); Awake();
            WallPage.Line(box, "Apagar em", 36f, Pad, 580f, Inner, 48f, FontStyle.Bold);
            x = Pad;
            foreach (var minutes in Rest.Times) _page.Button(box, ref x, minutes + " min", $"Tela e luzes se apagam aos poucos em {minutes} minutos. De novo para desistir", () => Rest.Fade(minutes), 640f, 195f, 92f, 38f, () => Rest.Minutes == minutes);
            _page.Button(box, ref x, "Chuva junto", "No fim do tempo a chuva também se cala. Desligado, ela segue baixinha", () => Rest.Set(l => l.hush = !l.hush), 640f, 195f, 92f, 28f, () => Rest.Look.hush);
            _page.Switch();
            x = Pad;
            _rise = _page.Button(box, ref x, "", "Levantar da cama, ou acender o quarto de novo", () => { if (Rest.Asleep) Rest.Wake(); else rise(); }, 776f, Inner - 240f, 110f, 30f);
            _page.Button(box, ref x, "Vidro borrado", "A vista atrás dos vidros fica macia. Desligado, fica nítida", () => Rest.Set(l => l.glass = !l.glass), 776f, 220f, 110f, 27f, () => Rest.Look.glass);
            _page.Switch();

            box = _look = WallPage.Area(whole, 0f, 90f, Wide, Tall - 90f, Color.clear);
            _dark = Night(box, 4f, out _nightTold);
            x = Pad;
            _page.Button(box, ref x, "Escurecer quando eu deitar", "Deitado e quieto por um minuto, o quarto escurece aos poucos. Ao levantar, a luz volta", () => Rest.Set(l => l.dusk = !l.dusk), 66f, 520f, 74f, 32f, () => Rest.Look.dusk);
            _page.Switch();
            _page.Button(box, ref x, "Acender tudo", "Tira o escuro deste lugar", () => Rest.Set(l => l.dark = 0f, true), 66f, 300f, 74f, 32f);
            for (var i = 0; i < _dials.Length; i++) {
                var d = RestTone.Dials[i];
                _dials[i] = Bar(box, d.name, 158f + i * 57f, out _dialTexts[i], v => Rest.Set(l => d.set(l.image, Mathf.Lerp(d.min, d.max, v))),
                    way => Rest.Set(l => d.set(l.image, Mathf.Clamp(d.get(l.image) + way * 0.05f * (d.max - d.min), d.min, d.max))), d.hint);
            }
            _blur = Bar(box, "Vidros", 158f + _dials.Length * 57f, out _blurText, v => Rest.Set(l => { l.blur = v; l.glass = v > 0.004f; }), way => Rest.Set(l => { l.blur = Mathf.Clamp01(l.blur + way * 0.05f); l.glass = l.blur > 0.004f; }), "O quanto a vista atrás do vidro fica borrada");
            x = Pad;
            _page.Button(box, ref x, "Do lugar", "A imagem pronta deste lugar", () => Rest.Use(RestTone.Home), 686f, 266f, 84f, 32f, () => Rest.Tone.Same(RestTone.Home));
            var line = 686f;
            for (var i = 0; i < RestTone.All.Length; i++) {
                var (name, hint, tone) = RestTone.All[i];
                if (i == 2) { x = Pad; line += 98f; }
                _page.Button(box, ref x, name, hint, () => Rest.Use(tone), line, 266f, 84f, 32f, () => Rest.Tone.Same(tone));
            }
            _page.Button(box, ref x, "Desligar tudo", "Tira a sombra dos cantos, os filtros e o borrado dos vidros", () => { Rest.Use(new RestTone()); Rest.Set(l => l.glass = false); }, line, 266f, 84f, 32f, () => Rest.Tone.Same(new RestTone()) && !Rest.Look.glass);

            box = _table = WallPage.Area(whole, 0f, 90f, Wide, Tall - 90f, Color.clear);
            for (var i = 0; i < _bars.Length; i++) {
                var s = (RestSound)i;
                _bars[i] = Bar(box, Rest.SoundNames[i], 4f + i * 78f, out _barTexts[i], v => Rest.Turn(s, v), way => Rest.Turn(s, Rest.Look.mix[(int)s] + way * 0.05f));
            }
            WallPage.Line(box, "Misturas prontas", 36f, Pad, 516f, Inner, 48f, FontStyle.Bold);
            x = Pad;
            var row = 570f;
            for (var i = 0; i < Rest.Mixes.Length; i++) {
                var m = Rest.Mixes[i];
                if (i == 3) { x = Pad; row += 98f; }
                _page.Button(box, ref x, m.name, m.hint, () => Rest.Use(m), row, 266f, 82f, 34f, () => Rest.Same(Rest.Look.mix, m.mix));
            }
            _page.Button(box, ref x, "Minha", "A última mistura que você ajeitou nas barras", Rest.UseMine, row, 266f, 82f, 34f, () => Rest.Same(Rest.Look.mix, Rest.Look.mine));
            _page.Last.why = () => Rest.Look.mine == null ? "Mexa em uma barra e ela fica guardada aqui" : null;
            Page(0);

            // O símbolo da parede mora na mesma imagem, com folga em volta para o brilho dele.
            var seal = WallPage.Area(_page.Root, Wide, 0f, Seal, Tall, Color.black);
            WallPage.Put(seal, new LogoView(340f), 150f, 150f, 340f, 340f);
        }

        /// <summary>Abre uma página: o quarto, a mesa de sons ou a imagem.</summary>
        internal void Page(int which) {
            _open = which;
            WallPage.Show(_room, which == 0);
            WallPage.Show(_table, which == 1);
            WallPage.Show(_look, which == 3);
        }

        /// <summary>A barra que escurece este lugar.</summary>
        private VisualElement Night(VisualElement box, float y, out Label said) => Bar(box, "Escuro", y, out said, v => Rest.Set(l => l.dark = v, true),
            way => Rest.Set(l => l.dark = Mathf.Clamp01(l.dark + way * 0.05f), true), "As luzes se apagam em ordem e esquentam. A vista de fora fica");

        private void Pick(VisualElement box, string name, float y, string[] all, Func<int, string> hint, Action<int> use, Func<int, bool> on, Func<string> why = null) {
            WallPage.Line(box, name, 36f, Pad, y, 170f, 84f, FontStyle.Bold);
            var x = 205f;
            var wide = (Wide - Pad - x - 20f * (all.Length - 1)) / all.Length;
            for (var i = 0; i < all.Length; i++) {
                var k = i;
                _page.Button(box, ref x, all[i], hint(i), () => use(k), y, wide, 84f, 38f, () => on(k));
                _page.Last.why = why;
            }
        }

        private VisualElement Bar(VisualElement box, string name, float y, out Label said, Action<float> to, Action<float> nudge, string hint = null) {
            WallPage.Line(box, name, 36f, Pad, y, 170f, 56f, FontStyle.Bold);
            said = WallPage.Line(box, "", 34f, Wide - 140f, y, 110f, 56f);
            said.style.unityTextAlign = TextAnchor.MiddleRight;
            return _page.Slide(box, 205f, y + 2f, 535f, hint ?? name + ": arraste ou gire a roda", (v, _) => to(v), nudge);
        }

        public void Stand(Vector3 at, float turn) {
            var t = new GameObject("Painel do quarto").transform;
            t.SetParent(_root, false);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(4f, turn, 0f);
            _page.Show(t, "Página", new Rect(0f, 0f, Wide, Tall), Vector3.zero, new Vector2(0.62f, 0.62f * Tall / Wide), true).GetComponent<Renderer>().sharedMaterial = _paint;
            _paint.mainTexture = _page.Image;
            _paint.mainTextureScale = new Vector2(Wide / (Wide + Seal), 1f);
            var back = new GameObject("Fundo", typeof(MeshFilter), typeof(MeshRenderer));
            back.transform.SetParent(t, false);
            back.GetComponent<MeshFilter>().sharedMesh = _back;
            var r = back.GetComponent<MeshRenderer>();
            r.sharedMaterial = _case;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>O símbolo GodArtz aceso na parede.</summary>
        public void Mark(Vector3 at, float size, Material glow) {
            var part = new Rect(Wide, 0f, Seal, Seal);
            var q = WallPage.Quad(_root, "Símbolo", at, new Vector2(size, size), glow);
            q.localRotation = Quaternion.Euler(0f, 180f, 0f);
            glow.mainTexture = _page.Image;
            glow.mainTextureScale = new Vector2(part.width / (Wide + Seal), part.height / Tall);
            glow.mainTextureOffset = new Vector2(part.x / (Wide + Seal), 1f - part.yMax / Tall);
        }

        public string Aim(Ray ray, bool use, bool hold, ref float wheel) {
            var hint = _page.Aim(ray, use, hold, ref wheel);
            if (hint != null) _aimed = Time.unscaledTime;
            return hint == "" ? "Painel do quarto" : hint;
        }

        /// <param name="rest">O brilho do painel quando ninguém olha para ele.</param>
        public void Tick(float rest, bool lying) {
            var near = Time.unscaledTime - _aimed < 0.4f;
            _bright = Mathf.Lerp(_bright, near ? 0.95f : rest, 1f - Mathf.Exp(-Time.unscaledDeltaTime * (near ? 9f : 2.5f)));
            _paint.SetFloat("_Power", _bright);
            // A tela já escureceu: o vídeo não precisa continuar.
            if (Rest.Asleep && !_paused) {
                _paused = true;
                if (_session.Media is { State: MediaState.Playing } m) m.Pause();
            } else if (!Rest.Asleep) _paused = false;
            if (!_page.Tick()) return;
            var look = Rest.Look;
            WallPage.Set(_status, Rest.Say());
            WallPage.Wide(_volume, look.volume);
            WallPage.Wide(_light, look.light);
            var night = look.dark;
            WallPage.Wide(_night, night);
            WallPage.Wide(_dark, night);
            WallPage.Set(_nightText, Mathf.RoundToInt(night * 100f) + "%");
            WallPage.Set(_nightTold, Mathf.RoundToInt(night * 100f) + "%");
            for (var i = 0; i < _dials.Length; i++) {
                var d = RestTone.Dials[i];
                WallPage.Wide(_dials[i], d.Part(Rest.Tone));
                WallPage.Set(_dialTexts[i], Mathf.RoundToInt(d.get(Rest.Tone) * 100f) + "%");
            }
            WallPage.Wide(_blur, look.glass ? look.blur : 0f);
            WallPage.Set(_blurText, look.glass ? Mathf.RoundToInt(look.blur * 100f) + "%" : "0%");
            for (var i = 0; i < _bars.Length; i++) {
                WallPage.Wide(_bars[i], look.mix[i]);
                WallPage.Set(_barTexts[i], Mathf.RoundToInt(look.mix[i] * 100f) + "%");
            }
            WallPage.Set(_volumeText, Mathf.RoundToInt(look.volume * 100f) + "%");
            WallPage.Set(_lightText, Mathf.RoundToInt(look.light * 100f) + "%");
            WallPage.Set(_rise, Rest.Asleep ? "Acender de novo" : lying ? "Levantar" : "Clique na cama ou na espreguiçadeira para descansar");
        }

        public void Dispose() {
            _page.Dispose();
            Object.Destroy(_paint);
            Object.Destroy(_case);
            Object.Destroy(_back);
        }
    }
}
