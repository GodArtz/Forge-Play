using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O que todo lugar de dormir tem: malhas próprias, luz por conta do shader, painel, tela no teto, sons, camas e objetos de clicar.
    /// É montado quando alguém entra e apagado inteiro quando sai: fora dele não há malha, imagem nem som.
    /// </summary>
    internal abstract partial class RestRoom : RestPlace {
        /// <summary>As forças deste quadro, já com o apagar e o respirar das luzes. Cada lugar as gasta do seu jeito.</summary>
        protected struct Mood {
            public float ease, breath, lamp, living, porch, fairy, flash, mark;
            public Vector3 here;
            /// <summary>A luz que entra de fora, e o pouco que vem de todos os lados.</summary>
            public Color sky, fill;
        }

        /// <summary>Um botão que só este quarto tem, para o painel de atalho.</summary>
        internal sealed class Act {
            public string name, hint;
            public Func<bool> on;
            public Action use;
        }

        /// <summary>Os botões próprios do quarto, na ordem em que aparecem.</summary>
        public List<Act> Acts { get; } = new List<Act>();
        // As luzinhas têm cor própria no material, que o jeito do quarto também muda.
        private Material _string;
        private Color _stringHue, _cast = Color.white, _paint = Color.white, _stringNow;
        private Color _coat = Color.white;
        private float _all;
        private float _tint, _breath = 1f, _hue;
        protected float _bright = 1f;

        private static readonly int Coat = Shader.PropertyToID("_FrPaint"), Idle = Shader.PropertyToID("_Idle");

        private readonly Vector4[] _body = new Vector4[2];
        private readonly float[] _cover = new float[2];
        /// <summary>A pessoa está na passarela, fora da cúpula. Telas e painéis de dentro descansam.</summary>
        protected bool Away { get => _away; set { _away = value; Sounds.Away = value; } }
        private bool _away;
        protected RestPanel _panel;
        private Material _screen;
        private GameObject _ceiling;
        private Renderer _ceilingSeen;
        protected float _light, _fairyNow, _lampNow, _living, _porch, _time;
        private float _screenNow;
        /// <summary>Quanto ainda chove.</summary>
        protected float _rain = 1f;
        /// <summary>A cor que o chão e as paredes devolvem, já com a força.</summary>
        private static readonly Color Floor = new Color(0.24f, 0.26f, 0.36f), Wall = new Color(0.30f, 0.32f, 0.42f);
        private const float LieStill = 60f, Dusk = 240f;
        private float _still, _drift;

        public RestVoice Voice { get; protected set; }
        public RestSounds Sounds { get; private set; }

        protected RestRoom(PlaySession session, Transform parent, Vector3 origin, Quaternion north, IEnumerable<Transform> scenery) : base("Quarto", session, parent, origin, north, scenery) { }

        /// <summary>O que falta depois que o lugar montou as suas peças: tela, sons, luzes e o primeiro quadro.</summary>
        protected void Ready(Vector3 screen, Vector4 room, Vector4 porch, Vector4[] feet) {
            _screen = Lit(3, Color.white);
            // Virada para o travesseiro.
            var ceiling = WallPage.Quad(_root, "Tela no teto", screen, new Vector2(2.9f, 1.63f), _screen);
            ceiling.localRotation = Quaternion.Euler(-68f, 0f, 0f);
            _ceiling = ceiling.gameObject;
            _ceilingSeen = ceiling.GetComponent<Renderer>();
            Sounds = new RestSounds(_root, Voice);
            Frame(room, porch, feet, Floor, Wall, new float[8]);
            Acts.Add(new Act { name = "Tela no teto", hint = "O vídeo do player em cima da cama. Sem vídeo, um céu estrelado", on = () => Rest.Look.screen && !Rest.Asleep, use = () => { if (Rest.Asleep) Rest.Wake(); else Rest.Set(l => l.screen = !l.screen); } });
            Rest.Inside = true;
            Tick(0f, null, _root.TransformPoint(Arrive));
        }

        // Peças ------------------------------------------------------------------------

        protected Material Lit(int kind, Color color) {
            var m = Mat("Ember");
            m.SetFloat("_Kind", kind);
            m.color = color;
            if (kind == 0) (_string, _stringHue, _stringNow) = (m, color, color);
            return m;
        }

        protected void Shine(Light l, Color color, float power) {
            color = Dress(color.linear).gamma;
            power *= _bright;
            l.enabled = power > 0.01f;
            l.color = color;
            l.intensity = power;
        }

        /// <param name="head">Onde a cabeça descansa, já em cima do colchão.</param>
        /// <param name="side">De lado, com a cabeça para a esquerda; se não, de costas, meio recostado.</param>
        protected Chair Lie(string name, Vector3 head, float turn, bool side, Vector3 exit, Vector3 block, Vector3 size) {
            return new Chair { Root = Block(name, block, size), Seat = _root.TransformPoint(head), Exit = _root.TransformPoint(exit + Vector3.up * 0.02f), Yaw = _root.eulerAngles.y + turn, Lies = true, OnSide = side };
        }

        /// <summary>Os dois lados da cama de sempre, a esta altura do chão.</summary>
        protected void Beds(float top) {
            foreach (var s in new[] { -1f, 1f })
                Spots.Add(Lie(s < 0f ? "Cama, lado esquerdo" : "Cama, lado direito", new Vector3(s * 0.52f, top, -2.5f), 0f, false, new Vector3(s * 1.7f, 0f, s < 0f ? -0.9f : -0.45f), new Vector3(s * 0.55f, top * 0.5f, -1.95f), new Vector3(1.1f, top, 2.25f)));
        }

        protected void Switch(Vector3 at, Vector3 size, Func<RestLook, bool> on, Action<RestLook> turn, string name) => Add(() => new Bounds(at, size), () => (Rest.Asleep || !on(Rest.Look) ? "Clique para acender: " : "Clique para apagar: ") + name, () => {
            if (Rest.Asleep) Rest.Wake(); else Rest.Set(turn, true);
        });

        // Uso --------------------------------------------------------------------------

        /// <summary>Os pés chegaram à porta, para sair.</summary>
        public abstract bool AtDoor(Vector3 feet);

        public string Aim(Ray ray, bool use, bool hold, ref float wheel) => _away ? null : _panel.Aim(ray, use, hold, ref wheel);

        // O jeito do quarto --------------------------------------------------------------

        /// <summary>O jeito escolhido chega aos poucos, como as luzes.</summary>
        private void Style(float ease) {
            var s = Rest.Style;
            var v = s.Vibe;
            // O meio da barra já precisa ser da cor escolhida, mesmo sobre uma luz bem dourada.
            var tint = 1f - (1f - s.tint) * (1f - s.tint);
            var hue = s.hue;
            // Sem cor escolhida, a vibe traz a dela.
            if (tint <= 0f) (tint, hue) = (v.tint, v.hue);
            if (v.drift > 0f) {
                // A hora da sala, para todos verem a mesma cor ao mesmo tempo. Uma volta inteira corre para um lado só.
                var turn = (float)(Time.realtimeSinceStartupAsDouble / v.seconds % 1.0);
                hue += v.drift >= 0.5f ? turn : v.drift * Mathf.Sin(turn * Mathf.PI * 2f);
            }
            _tint = Mathf.Lerp(_tint, tint, ease);
            _bright = Mathf.Lerp(_bright, s.bright * v.bright, ease);
            _breath = Mathf.Lerp(_breath, v.breath, ease);
            _cast = Color.Lerp(_cast, v.cast, ease);
            _hue = Mathf.Repeat(hue, 1f);
            var pure = Color.HSVToRGB(_hue, 0.82f, 1f).linear;
            // O azul parece bem mais escuro que o amarelo com a mesma força.
            var seen = pure.r * 0.2126f + pure.g * 0.7152f + pure.b * 0.0722f;
            _paint = Color.Lerp(_paint, pure * Mathf.Clamp(0.55f / Mathf.Sqrt(seen), 0.85f, 1.6f), ease);
            // A cor em tudo chega mais devagar que a das luzes.
            _all = Mathf.Lerp(_all, s.all ? 1f : 0f, ease >= 1f ? 1f : ease * 0.6f);
            _coat = Color.Lerp(_coat, Color.HSVToRGB(_hue, 0.88f, 1f).linear, ease);
            Shader.SetGlobalVector(Coat, new Vector4(_coat.r, _coat.g, _coat.b, _tint * (_all < 0.002f ? 0f : _all)));
        }

        protected Color Dress(Color c) {
            c = new Color(c.r * _cast.r, c.g * _cast.g, c.b * _cast.b, c.a);
            var most = Mathf.Max(c.r, c.g, c.b);
            return new Color(Mathf.Lerp(c.r, _paint.r * most, _tint), Mathf.Lerp(c.g, _paint.g * most, _tint), Mathf.Lerp(c.b, _paint.b * most, _tint), c.a);
        }

        /// <summary>Uma luz de fora das oito, com o mesmo jeito e a mesma noite das outras.</summary>
        protected Vector4 Tuned(Color c) {
            c = Dress(c) * _bright;
            var late = Mathf.Max(Rest.Night, Rest.Asleep ? 1f : 0f);
            return new Vector4(c.r, c.g * Mathf.Lerp(1f, 0.74f, late), c.b * Mathf.Lerp(1f, 0.46f, late), 1f);
        }

        // Cada quadro --------------------------------------------------------------------

        /// <summary>O que se mexe. Devolve quanto do ar de fora chega sem parede, quanto a cortina tapa e quanto se está ao ar livre.</summary>
        protected abstract (float air, float outdoors) Live(float dt, Vector3 here, float ease);
        internal readonly Breeze Wind = new Breeze();
        /// <summary>O espaço em volta deste ponto, para o reverb.</summary>
        protected abstract Hollow Space(Vector3 here);
        public Hollow SpaceAt(Vector3 feet) => Space(_root.InverseTransformPoint(feet));

        /// <summary>As luzes: preenche _ink, o céu e o que mais brilha.</summary>
        protected abstract void Paint(RestLook look, ref Mood m);

        /// <param name="lying">O lugar em que alguém está deitado ou sentado, ou null.</param>
        /// <param name="feet">Onde a pessoa está, para a luz de verdade ficar perto dela.</param>
        public void Tick(float dt, Chair lying, Vector3 feet) {
            var look = Rest.Look;
            _time += dt;
            Rest.Tick(dt);
            // Tudo chega e vai embora devagar; quem dorme não leva susto.
            var ease = dt <= 0f ? 1f : 1f - Mathf.Exp(-dt / 0.6f);
            var here = _root.InverseTransformPoint(feet);
            Voice.breeze = Wind;
            Voice.ear = here + Vector3.up * _session.Body.EyeHeight;
            var (air, outdoors) = Live(dt, here, ease);
            TickScreens(dt, ease);
            Voice.rain = Mathf.Min(1f, _rain);
            Sounds.Tick(look, dt, air, outdoors);

            // Quem se deita e fica quieto escurece o quarto sozinho, se quiser. Ao levantar, a luz volta em poucos segundos.
            _still = lying != null && lying.Lies && look.dusk ? _still + dt : 0f;
            _drift = Mathf.MoveTowards(_drift, _still > LieStill ? 0.9f : 0f, dt * (_still > 0f ? 0.9f / Dusk : 0.2f));
            Rest.Sleep = Mathf.Lerp(Rest.Sleep, look.sleep ? 0.12f + 0.88f * look.sleepy : 0f, dt <= 0f ? 1f : 1f - Mathf.Exp(-dt / 0.9f));
            Rest.Night = Mathf.Lerp(Rest.Night, Mathf.Max(look.dark, _drift, 0.35f * Mathf.Min(1f, Rest.Sleep * 8f) + 0.55f * Rest.Sleep), ease);

            _light = Mathf.Lerp(_light, look.light, ease);
            _lampNow = Mathf.Lerp(_lampNow, look.lamps ? Rest.LampLeft * Rest.LampNight : 0f, ease);
            _living = Mathf.Lerp(_living, look.living ? Rest.LampLeft * Rest.LivingNight : 0f, ease);
            _porch = Mathf.Lerp(_porch, look.porch ? Rest.LampLeft * Rest.PorchNight : 0f, ease);
            _fairyNow = Mathf.Lerp(_fairyNow, look.fairy ? Rest.FairyLeft * Rest.FairyNight : 0f, ease);
            _screenNow = Mathf.Lerp(_screenNow, look.screen ? Rest.ScreenLeft * Rest.ScreenNight : 0f, ease);
            Style(ease);
            // No ritmo de quem respira dormindo.
            var m = new Mood { ease = ease, here = here, flash = Sounds.Flash * (1f - 0.9f * Mathf.Min(1f, Rest.Sleep * 3f)), breath = 1f + 0.13f * _breath * Mathf.Sin(_time * Mathf.PI * 2f / 7.5f) };
            var all = _light * m.breath * 1.7f;
            m.lamp = _lampNow * all;
            m.living = _living * all;
            m.porch = _porch * all;
            m.fairy = _fairyNow * _light * (0.9f + 0.1f * m.breath);
            m.mark = Mathf.Max(_fairyNow, _lampNow) * (0.35f + 0.65f * _light) * (0.55f + 0.45f * m.breath);
            Paint(look, ref m);
            for (var i = 0; i < _ink.Length; i++) {
                var ink = Dress((Color)_ink[i]) * _bright;
                _ink[i] = new Vector4(ink.r, ink.g, ink.b, _ink[i].w);
            }
            m.fill = Color.Lerp(m.fill, Dress(m.fill), 0.7f) * Mathf.Lerp(1f, _bright, 0.7f);
            var string_ = Dress(_stringHue.linear).gamma;
            if (_string != null && string_ != _stringNow) _string.color = _stringNow = string_;
            // A paisagem fica como está; o que dela entra no quarto diminui.
            var in_ = Mathf.Lerp(1f, 0.32f, Rest.Night);
            _open = new Color(_open.r * in_, _open.g * in_, _open.b * in_, _open.a);
            m.sky *= in_;
            m.fill *= in_;
            // Quanto mais escuro, mais quente a luz que sobra; e um fio dela no pé dos móveis, para achar o caminho.
            var late = Mathf.Max(Rest.Night, Rest.Asleep ? 1f : 0f);
            var warm = new Vector4(1f, Mathf.Lerp(1f, 0.74f, late), Mathf.Lerp(1f, 0.46f, late), 1f);
            for (var i = 0; i < _ink.Length; i++) _ink[i] = Vector4.Scale(_ink[i], warm);
            Shader.SetGlobalVector(Guide, (Vector4)Ember.linear * (Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.9f, late)) * (Rest.Asleep ? 0.16f : 0.34f)));
            Cast();
            // A tela no teto também clareia a cama, bem pouco.
            m.fill += new Color(0.02f, 0.024f, 0.04f) * _screenNow * 0.6f;
            Send(m.sky, m.fill);
            var pour = _rain * (look.rain == RestRain.Drizzle ? 0.15f : look.rain == RestRain.Calm ? 0.5f : 1f);
            // O vento vem em rajadas, e mais forte com a chuva forte. O som usa o mesmo.
            Wind.Tick(dt, pour, Rest.Sleep);
            Shader.SetGlobalVector(Now, new Vector4(_time, pour, m.flash, Wind.Now));

            // A coberta abre lugar para quem se deitou e sobe com o peito.
            var eye = _session.Body.EyeHeight;
            for (var i = 0; i < 2; i++) {
                _cover[i] = Mathf.MoveTowards(_cover[i], lying != null && lying == Spots[i] ? 1f : 0f, dt / 1.1f);
                _body[i] = new Vector4(i == 0 ? -0.52f : 0.52f, -2.5f + eye * 1.12f, Mathf.SmoothStep(0f, 1f, _cover[i]), eye * (0.17f + 0.006f * Mathf.Sin(_time * 1.6f)));
            }
            Shader.SetGlobalVectorArray(Body, _body);

            Turn(_ceiling, _screen, _away ? 0f : _screenNow * 0.85f);
            if (_ceiling.activeSelf && !_away) Project();
            Tint(here, m.fill, m.sky);
            if (!_away) _panel.Tick(Mathf.Clamp(0.12f + 0.5f * _light * Mathf.Max(_lampNow, _fairyNow), 0.06f, 0.6f), lying != null);
        }

        /// <summary>A mesma imagem do player, inteira e sem esticar. Sem vídeo, um céu estrelado.</summary>
        private void Project() {
            var media = _session.Media;
            var picture = media?.Picture;
            _screen.SetFloat(Idle, picture == null ? 1f : 0f);
            var size = new Vector2(2.9f, 1.63f);
            if (picture != null) {
                if (_ceilingSeen.isVisible) media.Seen();
                var crop = media.Crop;
                _screen.mainTexture = picture;
                _screen.mainTextureScale = crop.size;
                _screen.mainTextureOffset = crop.position;
                float wide = picture.width * crop.width, tall = picture.height * crop.height, fit = Mathf.Min(size.x / wide, size.y / tall);
                size = new Vector2(wide * fit, tall * fit);
            }
            _ceiling.transform.localScale = new Vector3(size.x, size.y, 1f);
        }

        public override void Dispose() {
            Rest.Inside = false;
            Rest.Wake();
            Shader.SetGlobalVector(Coat, Vector4.zero);
            TakeScreens();
            Sounds?.Dispose();
            _panel?.Dispose();
            base.Dispose();
        }
    }
}
