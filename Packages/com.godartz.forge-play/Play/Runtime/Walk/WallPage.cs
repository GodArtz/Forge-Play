using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Uma página com botões e barras desenhada em superfícies do mapa. Quem mira nela clica, arrasta e usa a roda.
    /// Cada superfície mostra um pedaço da página, e o mesmo pedaço pode aparecer em vários lugares.
    /// </summary>
    internal sealed class WallPage : IDisposable {
        /// <summary>Vermelho: só a ação principal de cada tela. Branco com letra escura: o que está escolhido.</summary>
        public static readonly Color Red = new Color(0.9f, 0.22f, 0.21f), Chosen = new Color(0.93f, 0.93f, 0.94f), Ink = new Color(0.08f, 0.08f, 0.09f), Block = new Color(1f, 1f, 1f, 0.045f), Dim = new Color(1f, 1f, 1f, 0.55f), Back = new Color(0.075f, 0.07f, 0.08f);
        private static readonly Color Cell = new Color(1f, 1f, 1f, 0.09f), Over = new Color(1f, 1f, 1f, 0.24f);
        private const float Reach = 25f;

        internal sealed class Spot {
            public VisualElement element;
            public string hint;
            public Action click;
            /// <summary>De 0 a 1 ao longo do controle; o segundo valor avisa que o botão foi solto.</summary>
            public Action<float, bool> drag;
            /// <summary>Arrastar nos dois sentidos. O ponto vai de 0 a 1 com a origem em cima e pode passar da borda; o segundo valor avisa que o botão acabou de ser apertado.</summary>
            public Action<Vector2, bool> move;
            /// <summary>O botão foi solto depois de mover.</summary>
            public Action drop;
            /// <summary>Roda do mouse em cima do controle.</summary>
            public Action<float> wheel;
            /// <summary>Cor de repouso quando não é a comum.</summary>
            public Func<Color> rest;
            /// <summary>Ligado ou escolhido: fundo branco com letra escura.</summary>
            public Func<bool> on;
            /// <summary>A ação principal da tela, em vermelho.</summary>
            public bool main;
            /// <summary>Uma chave de ligar, no lugar da cor. Uma aba, só com o traço embaixo.</summary>
            internal VisualElement track, knob;
            internal bool tab, told;
            /// <summary>Como desfazer a letra escura.</summary>
            internal List<Action> dyed;
            /// <summary>Por que não dá para usar agora, ou null. Apagado, o clique só explica.</summary>
            public Func<string> why;
            /// <summary>O traço da aba aberta.</summary>
            internal VisualElement mark;
            /// <summary>O quanto a mira já acendeu o botão, e o clarão do clique que se apaga.</summary>
            internal float warm, flash;
            internal bool lit, off;
            internal Color paint = Color.clear;
            internal float size = 1f;
            /// <summary>Quando o controle não é um retângulo: diz se este ponto, de 0 a 1, é dele.</summary>
            public Func<Vector2, bool> reach;
            /// <summary>Quem criou cuida das cores.</summary>
            public bool bare;
        }

        private readonly float _width, _height;
        private readonly ScreenUi _ui;
        private readonly RenderTexture _image;
        private readonly List<Object> _made = new List<Object>();
        private readonly List<Spot> _spots = new List<Spot>();
        private readonly List<Material> _papers = new List<Material>();
        private readonly List<Renderer> _drawn = new List<Renderer>();
        private readonly VisualElement _cursor;
        private Spot _held, _over;
        private float _heldAt;
        private bool _aimed, _busy;
        private Spot _heard;
        private int _step;

        /// <summary>Toca os sons dos botões. Quem anda pelo mapa liga e desliga.</summary>
        internal static Action<MenuSound, float> Sound;
        /// <summary>O último quadro com algo de clicar na mira, e a hora do último clique.</summary>
        internal static int HotFrame = -10;
        internal static float TapAt = -10f;
        /// <summary>Altura dos sons desta página.</summary>
        public float Loud { get; set; } = 1f;
        private static float _heardAt;
        private void Play(MenuSound s, float loud) => Sound?.Invoke(s, loud * Loud);
        private readonly List<(Transform at, Rect part)> _surfaces = new List<(Transform, Rect)>();
        private (Transform at, Rect part) _last;

        public VisualElement Root => _ui.Root;
        /// <summary>A página desenhada.</summary>
        internal Texture Image => _image;
        /// <summary>Todas as superfícies desta página no mapa.</summary>
        public List<GameObject> Parts { get; } = new List<GameObject>();
        /// <summary>Um controle está sendo arrastado.</summary>
        public bool Holding => _held != null;
        /// <summary>O avatar, que não tapa a mira de quem olha de dentro dele.</summary>
        public Transform Viewer { get; set; }

        /// <param name="density">Pixels por unidade da página.</param>
        public WallPage(Transform parent, string name, float width, float height, float density = 1f) {
            _width = width;
            _height = height;
            // Sem o buffer de 24 bits o recorte dos textos longos sai branco.
            _image = new RenderTexture(Mathf.RoundToInt(width * density), Mathf.RoundToInt(height * density), 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = name, useMipMap = true, autoGenerateMips = true, anisoLevel = 8 };
            _made.Add(_image);
            _ui = new ScreenUi(parent, 0, height, width) { Target = _image };
            _cursor = Area(Root, 0f, 0f, 18f, 18f, Color.white);
            ScreenUi.Round(_cursor, 9f);
        }

        /// <summary>Um retângulo da página no mapa. Medidas da página, com a origem em cima.</summary>
        /// <param name="touch">Esta superfície recebe cliques.</param>
        public Transform Show(Transform parent, string name, Rect part, Vector3 at, Vector2 size, bool touch) {
            var m = new Material(Shader.Find("Unlit/Texture")) {
                mainTexture = _image, mainTextureScale = new Vector2(part.width / _width, part.height / _height), mainTextureOffset = new Vector2(part.x / _width, 1f - part.yMax / _height)
            };
            _made.Add(m);
            _papers.Add(m);
            var quad = Quad(parent, name, at, size, m);
            Parts.Add(quad.gameObject);
            _drawn.Add(quad.GetComponent<Renderer>());
            if (touch) _surfaces.Add((quad, part));
            return quad;
        }

        /// <summary>Esta superfície deixou de existir. A página continua nas outras.</summary>
        public void Drop(Transform quad) {
            _surfaces.RemoveAll(s => s.at == quad);
            if (_last.at == quad) (_held, _last) = (null, default);
            if (quad == null) return;
            Parts.Remove(quad.gameObject);
            var drawn = quad.GetComponent<Renderer>();
            _drawn.Remove(drawn);
            var paint = drawn.sharedMaterial;
            _papers.Remove(paint);
            if (_made.Remove(paint)) Object.Destroy(paint);
        }

        public static Transform Quad(Transform parent, string name, Vector3 at, Vector2 size, Material paint) {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = paint;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        public static T Put<T>(VisualElement parent, T e, float x, float y, float width, float height) where T : VisualElement {
            e.pickingMode = PickingMode.Ignore;
            e.style.position = Position.Absolute;
            e.style.left = x;
            e.style.top = y;
            e.style.width = width;
            e.style.height = height;
            parent.Add(e);
            return e;
        }

        public static VisualElement Area(VisualElement parent, float x, float y, float width, float height, Color color) {
            var e = Put(parent, new VisualElement(), x, y, width, height);
            e.style.backgroundColor = color;
            return e;
        }

        /// <summary>Texto à esquerda, numa linha só, com reticências se não couber.</summary>
        public static Label Line(VisualElement parent, string text, float size, float x, float y, float width, float height, FontStyle weight = FontStyle.Normal) {
            var l = Put(parent, ScreenUi.Text(text, size, weight), x, y, width, height);
            l.style.unityTextAlign = TextAnchor.MiddleLeft;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            return l;
        }

        public static void Fill(VisualElement parent, MenuGlyph g) => Put(parent, g, 27f, 21f, 56f, 56f);

        public Spot Add(VisualElement e, string hint, Action click) {
            var s = new Spot { element = e, hint = hint, click = click };
            _spots.Add(s);
            return s;
        }

        private VisualElement Frame(VisualElement parent, ref float x, string hint, Action click, float y, float width, float height, Func<Color> rest) {
            var b = Area(parent, x, y, width, height, Cell);
            ScreenUi.Round(b, 12f);
            x += width + 20f;
            Add(b, hint, click).rest = rest;
            return b;
        }

        public MenuGlyph Button(VisualElement parent, ref float x, Glyph icon, string hint, Action click, float y, Func<Color> rest = null) {
            var g = new MenuGlyph(icon);
            Fill(Frame(parent, ref x, hint, click, y, 110f, 98f, rest), g);
            return g;
        }

        /// <param name="on">Pintado de branco quando verdadeiro.</param>
        public Label Button(VisualElement parent, ref float x, string text, string hint, Action click, float y, float width = 110f, float height = 98f, float size = 38f, Func<bool> on = null) =>
            Put(Lit(Frame(parent, ref x, hint, click, y, width, height, null), on), ScreenUi.Text(text, size, FontStyle.Bold), 0f, 0f, width, height);

        private VisualElement Lit(VisualElement b, Func<bool> on) {
            Last.on = on;
            return b;
        }

        /// <summary>Ícone à esquerda e nome ao lado: a mesma peça na barra do estúdio e nas abas do laboratório.</summary>
        public VisualElement Tagged(VisualElement parent, ref float x, Glyph icon, string text, string hint, Action click, float y, float width, float height, float size, Func<bool> on = null) {
            var b = Lit(Frame(parent, ref x, hint, click, y, width, height, null), on);
            var side = Mathf.Min(60f, height - 28f);
            Put(b, new MenuGlyph(icon), 16f, (height - side) * 0.5f, side, side);
            Line(b, text, size, side + 30f, 0f, width - side - 36f, height, FontStyle.Bold);
            return b;
        }

        /// <summary>O último botão é a ação principal da tela.</summary>
        public void Main() => Last.main = true;

        /// <summary>O último botão é uma aba: texto com um traço embaixo quando aberta.</summary>
        public void Tab() {
            Last.tab = true;
            Last.rest = () => Color.clear;
        }

        /// <summary>O último botão liga e desliga: ganha uma chave ao lado do nome, ou embaixo dele quando é estreito.</summary>
        public void Switch() {
            var s = Last;
            var e = s.element;
            float w = e.style.width.value.value, h = e.style.height.value.value;
            Label name = null;
            foreach (var c in e.Children()) if (c is Label l) name = l;
            var under = w < 172f && h >= 70f;
            float wide = under || w < 210f ? 44f : 54f, tall = wide * 0.56f, side = w < 210f ? 10f : 18f;
            s.track = Area(e, under ? (w - wide) * 0.5f : w - wide - side, under ? h - tall - 9f : (h - tall) * 0.5f, wide, tall, Over);
            ScreenUi.Round(s.track, tall * 0.5f);
            s.knob = Area(s.track, 3f, 3f, tall - 6f, tall - 6f, Dim);
            ScreenUi.Round(s.knob, tall * 0.5f - 3f);
            if (name == null) return;
            if (under) { name.style.height = h - tall - 12f; return; }
            var left = Mathf.Max(name.style.left.value.value, side);
            name.style.left = left;
            name.style.width = w - left - wide - side - 8f;
            name.style.unityTextAlign = TextAnchor.MiddleLeft;
            name.style.whiteSpace = WhiteSpace.Normal;
        }

        /// <summary>Um bloco com título, para juntar o que é do mesmo assunto.</summary>
        public static VisualElement Titled(VisualElement parent, string title, float x, float y, float width, float height) {
            var b = Area(parent, x, y, width, height, Block);
            ScreenUi.Round(b, 14f);
            if (title != null) Line(b, title, 27f, 20f, 10f, width - 40f, 40f, FontStyle.Bold).style.color = Dim;
            return b;
        }

        /// <summary>Barra de arrastar. Devolve a parte preenchida; quem a criou ajusta a largura.</summary>
        public VisualElement Slide(VisualElement parent, float x, float y, float width, string hint, Action<float, bool> drag, Action<float> wheel = null) {
            // A área do clique é mais alta que o traço, para acertar de longe.
            var area = Area(parent, x, y, width, 52f, Color.clear);
            var track = Area(area, 0f, 22f, width, 8f, Over);
            ScreenUi.Round(track, 4f);
            var fill = Area(track, 0f, 0f, 0f, 8f, Chosen);
            ScreenUi.Round(fill, 4f);
            var grip = Area(fill, 0f, -8f, 24f, 24f, Color.white);
            grip.style.left = StyleKeyword.Auto;
            grip.style.right = -12f;
            ScreenUi.Round(grip, 12f);
            _spots.Add(new Spot { element = area, hint = hint, drag = drag, wheel = wheel });
            return fill;
        }

        /// <summary>Um botão com imagem em cima e nome embaixo; branco quando em uso. Devolve o quadro da imagem.</summary>
        public VisualElement Card(VisualElement parent, float x, float y, float width, float height, string name, string note, string hint, Action click, Func<bool> on, RenderTexture image) {
            const float edge = 10f;
            var foot = note == null ? 48f : 92f;
            // Um nome comprido fica numa linha só, com a letra menor.
            var label = Button(parent, ref x, name, hint, click, y, width, height, note != null && Tx.T(name).Length > 15 ? 23f : width < 220f ? 22f : 30f, on);
            label.style.top = height - foot;
            label.style.height = 42f;
            var shot = Area(label.parent, edge, edge, width - edge * 2f, height - foot - edge - 4f, Back);
            ScreenUi.Round(shot, 8f);
            shot.style.overflow = Overflow.Hidden;
            if (image != null) {
                shot.style.backgroundImage = Background.FromRenderTexture(image);
                shot.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                shot.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                shot.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            }
            if (note != null) {
                var small = Put(label.parent, ScreenUi.Text(note, 23f), 8f, height - foot + 38f, width - 16f, 48f);
                small.style.color = new Color(1f, 1f, 1f, 0.72f);
            }
            return shot;
        }

        /// <summary>A barra que está sendo arrastada é esta, e onde.</summary>
        public bool Dragging(VisualElement fill, out float at) {
            at = _heldAt;
            return _held != null && fill.parent.parent == _held.element;
        }

        /// <summary>O último controle criado.</summary>
        public Spot Last => _spots[_spots.Count - 1];

        public bool Hovering(VisualElement e) => _over?.element == e;

        /// <summary>Mira na página. Devolve a dica do que está na mira, "" se não há nada ali, ou null se a mira está fora.</summary>
        /// <param name="use">O botão foi apertado neste quadro.</param>
        /// <param name="wheel">A roda; volta a zero quando a página a usou.</param>
        public string Aim(Ray ray, bool use, bool hold, ref float wheel) {
            var inside = Where(ray, out var at);
            _aimed = inside;
            _cursor.style.left = at.x - 9f;
            _cursor.style.top = at.y - 9f;
            if (_held != null) {
                // Escapar da página com o botão apertado não larga o controle.
                if (inside || at != Vector2.zero) _heldAt = Along(_held, at);
                HotFrame = Time.frameCount;
                if (_held.move == null && Mathf.FloorToInt(_heldAt * 20f) is var step && step != _step) {
                    _step = step;
                    Play(MenuSound.Turn, 0.6f);
                }
                var done = !hold;
                if (_held.move == null) _held.drag(_heldAt, done);
                else if (inside || at != Vector2.zero) _held.move(Within(_held, at), false);
                var hint = _held.hint;
                if (done) {
                    _held.drop?.Invoke();
                    _held = null;
                }
                return hint;
            }
            _over = null;
            if (!inside) return null;
            foreach (var s in _spots) if (Shown(s.element) && s.element.worldBound.Contains(at) && (s.reach == null || s.reach(Within(s, at)))) _over = s;
            if (_over == null) {
                _heard = null;
                return "";
            }
            HotFrame = Time.frameCount;
            if (_heard != _over) {
                _heard = _over;
                // Passar depressa por muitos botões não vira uma rajada, e a tela inteira do vídeo não conta.
                if (Time.unscaledTime - _heardAt > 0.05f && _over.element.resolvedStyle.height < Big) {
                    _heardAt = Time.unscaledTime;
                    Play(MenuSound.Hover, 0.4f);
                }
            }
            if (wheel != 0f && _over.wheel != null) {
                _over.wheel(Mathf.Sign(wheel));
                Play(MenuSound.Turn, 0.6f);
                wheel = 0f;
            }
            var no = _over.why?.Invoke();
            if (!use) return no ?? _over.hint;
            TapAt = Time.unscaledTime;
            if (no != null) {
                Play(MenuSound.Deny, 0.8f);
                return no;
            }
            // O clique pode desmontar a página; a dica vale mesmo assim.
            var said = _over.hint;
            _over.flash = 1f;
            if (_over.click != null) {
                var on = _over.on;
                _over.click();
                Play(on == null || on() ? MenuSound.Select : MenuSound.Back, 0.8f);
            }
            else {
                _held = _over;
                _heldAt = Along(_held, at);
                _step = Mathf.FloorToInt(_heldAt * 20f);
                if (_held.move == null) Play(MenuSound.Turn, 0.8f);
                if (_held.move != null) _held.move(Within(_held, at), true);
                else _held.drag(_heldAt, false);
            }
            return said;
        }

        private static Vector2 Within(Spot s, Vector2 at) {
            var r = s.element.worldBound;
            return new Vector2((at.x - r.x) / Mathf.Max(1f, r.width), (at.y - r.y) / Mathf.Max(1f, r.height));
        }

        private static float Along(Spot s, Vector2 at) {
            var r = s.element.worldBound;
            return Mathf.Clamp01((at.x - r.x) / Mathf.Max(1f, r.width));
        }

        private bool Shown(VisualElement e) {
            for (; e != null && e != Root; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        /// <summary>Ponto da página para onde o raio aponta. Fora dela o ponto ainda serve para arrastar.</summary>
        private bool Where(Ray ray, out Vector2 at) {
            at = Vector2.zero;
            if (!_ui.Ready) return false;
            // Quem arrasta continua na superfície onde começou, mesmo saindo dela.
            if (_held != null) return _last.at != null && Meet(ray, _last, out at, out _);
            var near = Reach;
            var found = false;
            foreach (var s in _surfaces) {
                if (!Meet(ray, s, out var p, out var far) || far > near || Covered(ray, far)) continue;
                near = far;
                at = p;
                _last = s;
                found = true;
            }
            return found;
        }

        private bool Meet(Ray ray, (Transform at, Rect part) s, out Vector2 at, out float far) {
            at = Vector2.zero;
            far = 0f;
            // Pelas costas não se aperta nada.
            if (s.at == null || !s.at.gameObject.activeInHierarchy || Vector3.Dot(ray.direction, s.at.forward) <= 0f) return false;
            if (!new Plane(s.at.forward, s.at.position).Raycast(ray, out far) || far > Reach) return false;
            var p = s.at.InverseTransformPoint(ray.GetPoint(far));
            at = new Vector2((s.part.x + (p.x + 0.5f) * s.part.width) / _width * _ui.Width, (s.part.y + (0.5f - p.y) * s.part.height) / _height * _ui.Height);
            return Mathf.Abs(p.x) <= 0.5f && Mathf.Abs(p.y) <= 0.5f;
        }

        /// <summary>Mira numa superfície que não é desta página, com as mesmas regras. O ponto vai de 0 a 1, com a origem em cima.</summary>
        public bool Meets(Ray ray, Transform quad, out Vector2 at) {
            at = Vector2.zero;
            if (Vector3.Dot(ray.direction, quad.forward) <= 0f || !new Plane(quad.forward, quad.position).Raycast(ray, out var far) || far > Reach || Covered(ray, far)) return false;
            var p = quad.InverseTransformPoint(ray.GetPoint(far));
            at = new Vector2(p.x + 0.5f, 0.5f - p.y);
            return Mathf.Abs(p.x) <= 0.5f && Mathf.Abs(p.y) <= 0.5f;
        }

        /// <summary>Uma parede entre quem mira e a página. O fundo da própria página fica logo atrás dela e não conta.</summary>
        private bool Covered(Ray ray, float far) =>
            Physics.Raycast(ray, out var hit, far - 0.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && (Viewer == null || !hit.transform.IsChildOf(Viewer));

        // Ninguém nota um texto que chega um décimo de segundo depois, e refazer a página a cada quadro pesa.
        private const float Pause = 0.1f;
        private float _next;

        /// <returns>Falso quando o texto pode ficar como está neste quadro. Com a mira na página ela responde sempre na hora.</returns>
        public bool Tick() {
            _ui.Tick();
            var due = _aimed || _busy || _over != null || Holding || Time.unscaledTime >= _next;
            if (!due) return false;
            _next = Time.unscaledTime + Pause;
            Show(_cursor, _aimed);
            if (_cursor.parent.IndexOf(_cursor) != _cursor.parent.childCount - 1) _cursor.BringToFront();
            if (!_aimed) _over = _heard = null;
            _aimed = false;
            _busy = false;
            // Depois de um tempo parada a página não dá um salto.
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            foreach (var s in _spots) if (s.click != null && !s.bare) Paint(s, dt);
            return true;
        }

        /// <summary>Um controle deste tamanho é uma tela: não cresce nem faz som ao mirar.</summary>
        private const float Big = 420f;

        private void Paint(Spot s, float dt) {
            var e = s.element;
            var lit = s.on != null && s.on();
            var off = s.why != null && s.why() != null;
            var aim = s == _over && !off ? 1f : 0f;
            s.warm = Mathf.MoveTowards(s.warm, aim, dt * 9f);
            s.flash = Mathf.MoveTowards(s.flash, 0f, dt * 5f);
            if (s.warm != aim || s.flash > 0f) _busy = true;
            var full = lit && !s.main && !s.tab && s.track == null;
            var c = s.main ? Red : full ? Chosen : s.rest != null ? s.rest() : Cell;
            // O que já é claro escurece um pouco na mira; o resto clareia.
            if (s.warm > 0f) c = Color.Lerp(c, full ? new Color(0.76f, 0.76f, 0.78f) : c.a > 0.5f ? Color.Lerp(c, new Color(1f, 1f, 1f, c.a), 0.22f) : Over, s.warm);
            if (s.flash > 0f) c = Color.Lerp(c, full ? new Color(0.6f, 0.6f, 0.62f) : new Color(1f, 1f, 1f, Mathf.Max(0.6f, c.a)), s.flash * 0.5f);
            // Só o que mudou é escrito: são centenas de controles por página.
            if (c != s.paint) e.style.backgroundColor = s.paint = c;
            if (off != s.off) {
                s.off = off;
                e.style.opacity = off ? 0.38f : 1f;
            }
            var size = 1f;
            if (s.warm > 0f && e.resolvedStyle.height < Big) {
                // Poucos pixels para cada lado, menos que o vão entre os botões. O clique afunda até o tamanho normal.
                var wide = Mathf.Max(e.resolvedStyle.width, e.resolvedStyle.height, 1f);
                size = 1f + Mathf.Min(0.05f, 9f / wide) * s.warm * (1f - s.flash);
            }
            if (size != s.size) {
                s.size = size;
                e.style.scale = new Scale(new Vector3(size, size, 1f));
            }
            if (full != (s.dyed != null)) Dye(s, full);
            if (lit == s.lit && (s.track == null || s.told)) return;
            s.lit = lit;
            s.told = true;
            if (s.track != null) {
                s.track.style.backgroundColor = lit ? Chosen : Over;
                s.knob.style.backgroundColor = lit ? Ink : Dim;
                s.knob.style.left = lit ? s.track.style.width.value.value - s.knob.style.width.value.value - 3f : 3f;
                return;
            }
            if (!s.tab) return;
            if (s.mark == null) {
                var wide = e.resolvedStyle.width * 0.5f;
                // Escondido ele ainda não tem medida: fica para a próxima passada, sem apressar a página.
                if (float.IsNaN(wide) || wide <= 0f) { s.lit = !lit; return; }
                s.mark = Area(e, 0f, 0f, wide, 5f, Color.white);
                s.mark.style.top = StyleKeyword.Auto;
                s.mark.style.bottom = 4f;
                s.mark.style.left = new Length(50f, LengthUnit.Percent);
                s.mark.style.marginLeft = wide * -0.5f;
                ScreenUi.Round(s.mark, 2.5f);
            }
            Show(s.mark, lit);
        }

        /// <summary>Sobre o branco, letras e ícones ficam escuros; ao sair, cada um volta à cor que tinha.</summary>
        private static void Dye(Spot s, bool on) {
            if (on) Dye(s.element, s.dyed = new List<Action>());
            else {
                foreach (var back in s.dyed) back();
                s.dyed = null;
            }
        }

        private static void Dye(VisualElement e, List<Action> undo) {
            foreach (var c in e.Children()) {
                if (c is MenuGlyph g) {
                    var tint = g.Tint;
                    g.Tint = Ink;
                    undo.Add(() => g.Tint = tint);
                    continue;
                }
                // Uma imagem ou um quadro com fundo próprio não está sobre o branco.
                var back = c.style.backgroundColor;
                if (back.keyword == StyleKeyword.Undefined && back.value.a > 0.5f) continue;
                if (c is Label l) {
                    var was = l.style.color;
                    var soft = was.keyword == StyleKeyword.Undefined && was.value.a < 0.95f;
                    l.style.color = soft ? new Color(Ink.r, Ink.g, Ink.b, 0.72f) : Ink;
                    undo.Add(() => l.style.color = was);
                }
                Dye(c, undo);
            }
        }

        /// <summary>Tempo sem ser vista até a memória da imagem ser devolvida: olhar para o lado e voltar não refaz nada.</summary>
        private const float Patience = 2f;
        private RenderTexture _blank;
        private float _hidden;

        /// <summary>Fora de vista a página não é desenhada; as medidas dela continuam prontas. Depois de um tempo ela também devolve a memória da imagem.</summary>
        public void Rest(bool on) {
            if (Root.visible == on) {
                Root.visible = !on;
                _hidden = Time.unscaledTime;
            }
            if (!on) {
                if (_blank != null) Sleep(false);
            } else if (_blank == null && (!_image.IsCreated() || Time.unscaledTime - _hidden > Patience)) Sleep(true);
        }

        /// <summary>Dormindo, a página aponta para uma imagem do mesmo tamanho e bem mais leve: outro tamanho faria o Unity refazer todas as medidas.</summary>
        private void Sleep(bool on) {
            if (on) {
                _blank = new RenderTexture(_image.width, _image.height, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear) { name = _image.name + " (dormindo)" };
                _ui.Target = _blank;
                _image.Release();
            } else {
                _ui.Target = _image;
                _blank.Release();
                Object.Destroy(_blank);
                _blank = null;
            }
            foreach (var m in _papers) m.mainTexture = on ? Texture2D.blackTexture : _image;
        }

        /// <summary>Alguma câmera ou espelho mostra a página, ou quem olha está quase virado para ela.</summary>
        public bool InView(Transform eye) {
            for (var i = 0; i < Parts.Count; i++) {
                if (Parts[i] == null || !Parts[i].activeInHierarchy) continue;
                if (_drawn[i].isVisible) return true;
                var at = Parts[i].transform;
                var to = at.position - eye.position;
                if (Vector3.Dot(to, at.forward) > 0f && Vector3.Dot(to.normalized, eye.forward) > 0.2f) return true;
            }
            return false;
        }

        public static void Set(Label l, string text) => Tx.Put(l, text);
        public static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        public static void Wide(VisualElement fill, float v) => fill.style.width = new Length(Mathf.Clamp01(v) * 100f, LengthUnit.Percent);

        public void Dispose() {
            _ui.Target = null;
            _ui.Dispose();
            _image.Release();
            if (_blank != null) {
                _blank.Release();
                Object.Destroy(_blank);
            }
            foreach (var o in _made) if (o != null) Object.Destroy(o);
            _made.Clear();
        }
    }
}

namespace GodArtz.Forge.Play {
    /// <summary>Uma barra com nome, valor, limites e volta ao padrão. O ajuste que ela mexe pode trocar.</summary>
    internal sealed class WallRow {
        public const float Width = 900f, Tall = 98f, Told = 138f;
        private readonly VisualElement _box, _fill, _on, _area;
        private readonly MenuGlyph _reset;
        private readonly Label _name, _value, _tip;
        private Knob _knob;

        /// <param name="told">Escreve embaixo o que a barra faz, no lugar dos limites.</param>
        public WallRow(WallPage page, VisualElement parent, float x, float y, bool told = false) {
            _box = WallPage.Area(parent, x, y, Width, told ? Told : Tall, Color.clear);
            _name = WallPage.Line(_box, "", 31f, 0f, 2f, 480f, 42f, FontStyle.Bold);
            _value = WallPage.Line(_box, "", 31f, 480f, 2f, 0f, 42f);
            _value.style.unityTextAlign = TextAnchor.MiddleRight;
            // Uma linha que acabou de trocar de ajuste ainda recebe cliques por um quadro, com o desenho antigo.
            _fill = page.Slide(_box, 0f, 40f, 0f, "Arraste, clique ou gire a roda para o ajuste fino", (v, _) => { if (_knob != null) _knob.Part = v; }, way => _knob?.Nudge(way));
            _area = _fill.parent.parent;
            if (told) {
                _tip = WallPage.Line(_box, "", 26f, 0f, 88f, 880f, 36f);
                _tip.style.color = new Color(1f, 1f, 1f, 0.7f);
            }
            var at = Width - 68f;
            _reset = page.Button(_box, ref at, Glyph.Reset, "Voltar ao padrão", () => _knob?.Reset(), 12f);
            _reset.parent.style.width = _reset.parent.style.height = 64f;
            _reset.style.left = _reset.style.top = 14f;
            _reset.style.width = _reset.style.height = 36f;
            // Só acende quando há o que voltar.
            page.Last.why = () => _knob == null || _knob.Changed ? null : "Já está no padrão";
            at = Width - 158f;
            _on = page.Button(_box, ref at, "", "Ligar ou desligar só este efeito", () => { if (_knob?.on != null) _knob.turn(!_knob.on()); }, 12f, 78f, 64f, 20f, () => _knob?.on != null && _knob.on()).parent;
            page.Switch();
            // Sem ajuste nenhum, a linha nasce escondida: o primeiro assunto aberto pode não ter barras.
            WallPage.Show(_box, false);
        }

        public void Use(Knob k) {
            _knob = k;
            WallPage.Show(_box, k != null);
            if (k == null) return;
            _name.text = Tx.T(k.name);
            var wide = Width - (k.on != null ? 186f : 96f);
            _value.style.width = wide - 480f;
            _area.style.width = _fill.parent.style.width = wide;
            if (_tip != null) _tip.text = Tx.T(k.tip ?? "");
            _fill.style.backgroundColor = WallPage.Chosen;
            WallPage.Show(_on, k.on != null);
        }

        public void At(float y) => _box.style.top = y;

        public void Paint() {
            if (_knob == null) return;
            WallPage.Wide(_fill, _knob.Part);
            WallPage.Set(_value, _knob.Say(_knob.get()));
            if (_knob.on == null) return;
            _fill.style.backgroundColor = _knob.on() ? WallPage.Chosen : WallPage.Dim;
        }
    }
}
