using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Camadas do modo andar, para cada câmera escolher o que vê: avatar, cópia remota e painéis. O resto é cenário.
    /// São as camadas que o próprio VRChat usa para o jogador local e para os outros. Ao parar, tudo volta para onde estava.
    /// </summary>
    internal sealed class MirrorGroups : IDisposable {
        private const int PlayerLocal = 10, Player = 9;
        private readonly LayerSwap _self = new LayerSwap(PlayerLocal), _others = new LayerSwap(Player), _ui = new LayerSwap(LayerSwap.Unused(5));
        private readonly PlaySession _session;
        private RemoteCopy _copy;
        private int _copies = -1;

        public int Self => _self.Mask;
        public int Others => _others.Mask;
        public int Ui => _ui.Mask;

        public MirrorGroups(PlaySession session) {
            _session = session;
            Refresh();
        }

        public void Panels(IEnumerable<GameObject> panels) => Keep(_ui, panels.ToArray());

        public void Tick() {
            if (_copy == _session.Others && _copies == FixedCopies.Version) return;
            _copy = _session.Others;
            _copies = FixedCopies.Version;
            Keep(_others, FixedCopies.Roots(_copy));
        }

        /// <summary>O avatar pode ter ganho uma peça nova desde a última vez.</summary>
        public void Refresh() => Keep(_self, _session.Avatar.gameObject);

        private static void Keep(LayerSwap group, params GameObject[] roots) {
            group.Collect(roots);
            group.Move(true);
        }

        public void Dispose() {
            _self.Restore();
            _others.Restore();
            _ui.Restore();
        }
    }

    /// <summary>
    /// Espelho plano. Uma câmera atrás dele, no lugar refletido dos olhos, olha para a sala pela "janela" do espelho.
    /// O avatar aparece inteiro, com a cabeça, e os shaders recebem os mesmos avisos de espelho do VRChat:
    /// creators.vrchat.com/worlds/udon/vrc-graphics/vrchat-shader-globals
    /// </summary>
    internal sealed class MirrorView : IDisposable {
        private const float MaxDistance = 15f;
        private const int MaxSide = 4096;
        // Pontos da imagem para cada ponto da tela. Acima de 1 a redução ainda suaviza as bordas.
        private const float Finest = 2f, Near = 0.75f, Middle = 0.55f, Far = 0.35f, Light = 0.4f;
        // Numa tela grande cada opção para neste tanto de pontos: maior que isso só encheria a memória de vídeo, e as opções ficariam iguais.
        private const float MostFinest = 3840f * 2176f, MostFull = 2560f * 1440f, MostAuto = 1920f * 1088f, MostLight = 1280f * 720f;
        // O tamanho automático só muda com folga e de tempos em tempos: cada troca monta as imagens de novo.
        private const float Slack = 0.07f, Calm = 1f;
        // De longe a imagem é muito maior que o vidro na tela: as cópias reduzidas suavizam. O desvio mantém a cópia inteira de perto.
        private const float Crisp = -0.6f;
        // Folga em volta do pedaço visível, para a borda da imagem nunca aparecer.
        private const float Spare = 0.02f;
        private static readonly int Mode = Shader.PropertyToID("_VRChatMirrorMode"), CameraPos = Shader.PropertyToID("_VRChatMirrorCameraPos");
        private static readonly Color Plain = new Color(0.16f, 0.16f, 0.18f);
        /// <summary>Câmeras de todos os espelhos: dentro de um reflexo os outros vidros aparecem apagados, sem reflexo de reflexo.</summary>
        private static readonly HashSet<Camera> Eyes = new HashSet<Camera>();

        /// <summary>O reflexo muda conforme quem olha, então cada observador tem a própria câmera e a própria imagem.</summary>
        private sealed class Reflection {
            public Camera viewer, eye, white;
            /// <summary>A imagem mostrada; no recorte ela nasce de duas fotos, sobre preto e sobre branco.</summary>
            public RenderTexture image, onBlack, onWhite;
            /// <summary>Onde o pedaço desenhado fica na imagem, para quem olha o vidro inteiro.</summary>
            public Vector2 scale = new Vector2(-1f, 1f), offset = new Vector2(1f, 0f);
            public Vector2Int asked;
            public float less = 1f;
            /// <summary>Quanto o automático pede agora, e quando ele pode mudar de novo.</summary>
            public float auto, next;
        }

        /// <summary>É a câmera de um reflexo.</summary>
        internal static bool IsEye(Camera c) => Eyes.Contains(c);

        private readonly MirrorGroups _groups;
        private readonly GameObject _root, _back;
        private readonly GameObject[] _edges = new GameObject[4];
        private readonly Transform _glass;
        private readonly Renderer _glassRenderer;
        private readonly Reflection _player, _photo;
        private readonly Material _surface, _paint, _cut;
        private readonly Plane[] _planes = new Plane[6];
        private ShadowQuality _shadows;
        private bool _shadowless;

        public float Width { get; }
        public float Height { get; }
        public bool Visible => _root.activeSelf;
        public Transform Glass => _glass;
        public Transform Root => _root.transform;

        // O que este espelho mostra. Vale a partir do próximo quadro.
        public bool World { get; set; } = true;
        public bool Others { get; set; } = true;
        public bool Ui { get; set; } = true;
        /// <summary>Sem cenário, o fundo é transparente em vez de liso.</summary>
        public bool Clear { get; set; }
        /// <summary>Sem sombras e com menos suavização.</summary>
        public bool Cheap { get; set; }
        /// <summary>Espelho do mapa. Null segue a opção do espelho pessoal.</summary>
        public MirrorSize? Size { get; set; }
        /// <summary>Faltou memória de vídeo para o tamanho pedido e a imagem saiu menor.</summary>
        public bool Short { get; private set; }
        public bool Border { get; set; }
        /// <summary>No estúdio a sombra da moldura riscaria o chão.</summary>
        public bool CastsShadow {
            set {
                foreach (var r in _root.GetComponentsInChildren<Renderer>(true))
                    if (r != _glassRenderer) r.shadowCastingMode = value ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        public float Opacity { get; set; } = 1f;

        /// <summary>Tamanho real da imagem refletida.</summary>
        public Vector2Int Pixels => _player.image != null ? new Vector2Int(_player.image.width, _player.image.height) : Vector2Int.zero;
        private bool Cut => !World && Clear;

        /// <param name="solid">Espelho da sala, com fundo e moldura de verdade; sem isso é só a imagem no ar, como o pessoal.</param>
        /// <param name="photo">Câmera de fotos que também vê este espelho. Sem ela o espelho não sai nas fotos.</param>
        public MirrorView(MirrorGroups groups, Transform parent, Camera viewer, float width, float height, bool solid, Camera photo) {
            _groups = groups;
            Width = width;
            Height = height;
            _root = new GameObject("Espelho");
            _root.transform.SetParent(parent, false);
            _player = Make(viewer);
            if (photo != null) _photo = Make(photo);
            // Vista de trás do vidro, a imagem sai com os lados trocados: a escala -1 desfaz.
            _surface = new Material(Shader.Find("Hidden/GodArtz/Forge/Mirror"));
            _cut = new Material(Shader.Find("Hidden/GodArtz/Forge/Cutout"));
            _cut.SetFloat("_Mirror", 0f);
            _paint = new Material(Shader.Find(solid ? "Standard" : "Unlit/Color")) { color = new Color(0.9f, 0.22f, 0.21f) };

            _glass = WallPage.Quad(_root.transform, "Vidro", new Vector3(0f, Height * 0.5f + 0.05f, 0f), new Vector2(Width, Height), _surface);
            _glassRenderer = _glass.GetComponent<Renderer>();

            var thick = solid ? 0.04f : Height * 0.012f;
            float x = (Width + thick) * 0.5f, y = (Height + thick) * 0.5f;
            _edges[0] = Bar(new Vector3(-x, 0f, 0f), new Vector3(thick, Height + 2f * thick, thick));
            _edges[1] = Bar(new Vector3(x, 0f, 0f), new Vector3(thick, Height + 2f * thick, thick));
            _edges[2] = Bar(new Vector3(0f, -y, 0f), new Vector3(Width, thick, thick));
            _edges[3] = Bar(new Vector3(0f, y, 0f), new Vector3(Width, thick, thick));
            if (solid) {
                _back = Bar(Vector3.forward * 0.035f, new Vector3(Width + 0.08f, Height + 0.08f, 0.06f));
                var body = _root.AddComponent<BoxCollider>();
                body.center = _back.transform.localPosition;
                body.size = _back.transform.localScale;
            }
            if (photo == null) foreach (var t in _root.GetComponentsInChildren<Transform>()) t.gameObject.layer = PhotoCamera.HiddenLayer;

            Camera.onPreCull += Choose;
            Camera.onPreRender += Before;
            Camera.onPostRender += After;
        }

        private GameObject Bar(Vector3 at, Vector3 size) {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = "Moldura";
            Object.DestroyImmediate(b.GetComponent<Collider>());
            b.transform.SetParent(_root.transform, false);
            b.transform.localPosition = _glass.localPosition + at;
            b.transform.localScale = size;
            b.GetComponent<Renderer>().sharedMaterial = _paint;
            return b;
        }

        private Reflection Make(Camera viewer) => new Reflection { viewer = viewer, eye = Eye("Reflexo", viewer.depth - 1f), white = Eye("Reflexo (branco)", viewer.depth - 0.9f) };

        private Camera Eye(string name, float depth) {
            var c = new GameObject(name).AddComponent<Camera>();
            c.transform.SetParent(_root.transform, false);
            c.depth = depth;
            c.enabled = false;
            Eyes.Add(c);
            return c;
        }

        /// <param name="yaw">Para onde olha quem está de frente para o espelho.</param>
        public void Place(Vector3 floor, float yaw) => _root.transform.SetPositionAndRotation(floor, Quaternion.Euler(0f, yaw, 0f));

        /// <summary>Pelo centro do vidro, em qualquer ângulo.</summary>
        public void Pose(Vector3 center, Quaternion turn) => _root.transform.SetPositionAndRotation(center - turn * _glass.localPosition, turn);

        public void Show() {
            _groups.Refresh();
            _root.SetActive(true);
        }

        /// <summary>Some e devolve a memória das imagens.</summary>
        public void Hide() {
            _root.SetActive(false);
            Free(_player);
            Free(_photo);
            _player.auto = 0f;
            // Se faltou memória, tenta o tamanho inteiro de novo na próxima vez.
            _player.asked = Vector2Int.zero;
            if (_photo != null) _photo.asked = Vector2Int.zero;
        }

        /// <summary>A mira encontra o vidro pela frente.</summary>
        public bool Hit(Ray ray, out float far) {
            far = 0f;
            if (!Visible || Vector3.Dot(ray.direction, _glass.forward) <= 0f || !new Plane(_glass.forward, _glass.position).Raycast(ray, out far)) return false;
            var p = _glass.InverseTransformPoint(ray.GetPoint(far));
            return Mathf.Abs(p.x) <= 0.5f && Mathf.Abs(p.y) <= 0.5f;
        }

        /// <summary>Onde, no vidro, quem olha vê o reflexo deste ponto.</summary>
        public Vector3 Seen(Vector3 point) {
            var n = _glass.forward;
            var eye = _player.viewer.transform.position;
            float a = Vector3.Dot(_glass.position - eye, n), b = Vector3.Dot(_glass.position - point, n);
            var mirrored = point + 2f * b * n;
            return Vector3.Lerp(eye, mirrored, a + b > 0.0001f ? a / (a + b) : 0f);
        }

        /// <summary>Depois que as câmeras já estão no lugar deste quadro.</summary>
        public void LateTick() {
            if (!Visible) return;
            foreach (var e in _edges) if (e.activeSelf != Border) e.SetActive(Border);
            if (_back != null && _back.activeSelf == Cut) _back.SetActive(!Cut);
            var solid = !Cut && Opacity >= 0.999f;
            _surface.SetFloat("_Opacity", Opacity);
            _surface.SetFloat("_Solid", Cut ? 0f : 1f);
            _surface.SetFloat("_Z", solid ? 1f : 0f);
            _surface.renderQueue = solid ? 2000 : 3100;
            Reflect(_player);
            if (_photo != null) Reflect(_photo);
        }

        private void Reflect(Reflection r) {
            var normal = -_glass.forward;
            var at = r.viewer.transform.position;
            var away = Vector3.Dot(at - _glass.position, normal);
            var on = r.viewer.enabled && Opacity > 0.001f && away > 0.02f && (away < MaxDistance || r.image == null);
            // Longe demais fica a última imagem. Sem nenhuma, desenha uma vez, para o vidro não ficar preto.
            if (on) {
                // Fora da tela o espelho não trabalha.
                GeometryUtility.CalculateFrustumPlanes(r.viewer, _planes);
                on = GeometryUtility.TestPlanesAABB(_planes, _glassRenderer.bounds);
            }
            // Só o pedaço do vidro que aparece na tela é desenhado, sempre na imagem inteira: a qualidade não muda com a distância.
            on = on && Part(out _part);
            // Trocar a imagem desliga as câmeras, por isso vem antes de ligar.
            if (on) Fit(r);
            r.eye.enabled = on;
            r.white.enabled = on && Cut;
            if (!on) return;

            var eyes = _player.viewer;
            var all = eyes.cullingMask & ~(1 << PhotoCamera.HiddenLayer);
            var mask = World ? all & ~(_groups.Others | _groups.Ui) : _groups.Self;
            if (Others) mask |= _groups.Others;
            if (Ui) mask |= _groups.Ui;
            var part = _part;
            // Vista de trás do vidro, a imagem sai com os lados trocados: a escala negativa desfaz.
            r.scale = new Vector2(-Width / part.width, Height / part.height);
            r.offset = new Vector2((part.xMax + Width * 0.5f) / part.width, (-Height * 0.5f - part.yMin) / part.height);
            Aim(r.eye, Cut ? Color.black : Plain);
            if (Cut) Aim(r.white, Color.white);

            void Aim(Camera c, Color empty) {
                c.clearFlags = World ? eyes.clearFlags : CameraClearFlags.SolidColor;
                c.backgroundColor = World ? eyes.backgroundColor : empty;
                // A imagem do espelho guarda cores comuns: desenhar antes numa imagem HDR só gastaria outra do mesmo tamanho.
                c.allowHDR = false;
                c.cullingMask = mask;
                c.transform.SetPositionAndRotation(at - 2f * away * normal, Quaternion.LookRotation(normal, _glass.up));
                var middle = c.transform.InverseTransformPoint(_glass.position);
                c.nearClipPlane = away;
                c.farClipPlane = away + 100f;
                c.projectionMatrix = Matrix4x4.Frustum(middle.x - part.xMax, middle.x - part.xMin, middle.y + part.yMin, middle.y + part.yMax, away, away + 100f);
            }
        }

        private Rect _part;
        private readonly Vector3[] _cutA = new Vector3[12], _cutB = new Vector3[12];

        /// <summary>O pedaço do vidro que esta câmera vê, em metros a partir do centro.</summary>
        private bool Part(out Rect part) {
            Vector3 x = _glass.right * (Width * 0.5f), y = _glass.up * (Height * 0.5f), o = _glass.position;
            Vector3[] from = _cutA, to = _cutB;
            from[0] = o - x - y;
            from[1] = o + x - y;
            from[2] = o + x + y;
            from[3] = o - x + y;
            var n = 4;
            // Recorta o vidro pelos lados e pelo plano de perto da visão, um de cada vez.
            for (var p = 0; p < 5 && n > 0; p++) {
                var m = 0;
                for (var i = 0; i < n; i++) {
                    Vector3 a = from[i], b = from[(i + 1) % n];
                    float da = _planes[p].GetDistanceToPoint(a), db = _planes[p].GetDistanceToPoint(b);
                    if (da >= 0f) to[m++] = a;
                    if (da >= 0f != db >= 0f) to[m++] = Vector3.Lerp(a, b, da / (da - db));
                }
                (from, to, n) = (to, from, m);
            }
            part = default;
            if (n < 3) return false;
            Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
            for (var i = 0; i < n; i++) {
                var d = from[i] - o;
                var at = new Vector2(Vector3.Dot(d, _glass.right), Vector3.Dot(d, _glass.up));
                low = Vector2.Min(low, at);
                high = Vector2.Max(high, at);
            }
            var half = new Vector2(Width, Height) * 0.5f;
            var pad = (high - low) * Spare + Vector2.one * 0.002f;
            low = Vector2.Max(low - pad, -half);
            high = Vector2.Min(high + pad, half);
            part = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
            return part.width > 0.0001f && part.height > 0.0001f;
        }

        // Imagens -------------------------------------------------------------------

        /// <summary>Pontos da imagem para cada ponto da tela.</summary>
        private float Finesse(Reflection r) {
            var (want, most) = Size switch {
                MirrorSize.Light => (Light, MostLight),
                MirrorSize.Auto => (Auto(r), MostAuto * r.auto * r.auto / (Near * Near)),
                MirrorSize.Max => (Finest, MostFinest),
                _ => Mirrors.Detail switch { MirrorDetail.Quarter => (0.25f, MostFull), MirrorDetail.Half => (0.5f, MostFull), MirrorDetail.Full => (1f, MostFull), _ => (Finest, MostFinest) }
            };
            return Mathf.Min(want, Mathf.Sqrt(most / Mathf.Max(1f, (float)r.viewer.pixelWidth * r.viewer.pixelHeight)));
        }

        /// <summary>De longe o vidro ocupa pouco da tela, e uma imagem menor dá a mesma nitidez.</summary>
        private float Auto(Reflection r) {
            var view = r.viewer;
            var away = Vector3.Dot(_glass.TransformPoint(_part.center.x / Width, _part.center.y / Height, 0f) - view.transform.position, view.transform.forward);
            var tall = 2f * Mathf.Max(0.05f, away) * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var share = Mathf.Max(_part.height / tall, _part.width / (tall * view.aspect));
            float For(float s) => s > 0.72f ? Near : s > 0.46f ? Middle : Far;
            var now = r.auto;
            if (now <= 0f) now = For(share);
            else if (Time.unscaledTime >= r.next) {
                float up = For(share - Slack), down = For(share + Slack);
                now = up > now ? up : down < now ? down : now;
            }
            if (now != r.auto) r.next = Time.unscaledTime + Calm;
            return r.auto = now;
        }

        /// <summary>Uma imagem na medida da tela, que não muda ao andar. Mudar o tamanho desenhado a cada quadro faria o Unity criar outro jogo de imagens internas por quadro, até encher a memória de vídeo.</summary>
        private void Fit(Reflection r) {
            var fine = Finesse(r);
            var limit = Mathf.Min(MaxSide, SystemInfo.maxTextureSize);
            int Side(int screen) => Mathf.Clamp(Mathf.CeilToInt(screen * fine / 64f) * 64, 64, limit);
            var asked = new Vector2Int(Side(r.viewer.pixelWidth), Side(r.viewer.pixelHeight));
            if (r.asked != asked) {
                r.asked = asked;
                r.less = 1f;
                if (r == _player) Short = false;
            }
            int w = Mathf.Max(64, (int)(asked.x * r.less)), h = Mathf.Max(64, (int)(asked.y * r.less));
            // Com mais de um ponto da imagem por ponto da tela a redução já suaviza; 4 amostras só encheriam a memória de vídeo.
            var samples = Cheap || fine > 1f ? 2 : 4;
            if (r.image == null || r.image.width != w || r.image.height != h || r.onBlack != null != Cut || (Cut ? r.onBlack : r.image).antiAliasing != samples) {
                Free(r);
                RenderTexture New(string name, int depth, int aa) => new RenderTexture(w, h, depth) { antiAliasing = aa, name = name, wrapMode = TextureWrapMode.Clamp };
                r.image = New("Forge espelho", Cut ? 0 : 24, Cut ? 1 : samples);
                r.image.useMipMap = r.image.autoGenerateMips = true;
                r.image.filterMode = FilterMode.Trilinear;
                r.image.anisoLevel = 4;
                r.image.mipMapBias = Crisp;
                if (Cut) {
                    r.eye.targetTexture = r.onBlack = New("Forge espelho preto", 24, samples);
                    r.white.targetTexture = r.onWhite = New("Forge espelho branco", 24, samples);
                } else r.eye.targetTexture = r.image;
                // Sem memória o Unity desenharia só o céu: melhor uma imagem menor.
                if ((!r.image.Create() || Cut && (!r.onBlack.Create() || !r.onWhite.Create())) && h > 512) {
                    r.less *= 0.6f;
                    if (r == _player) Short = true;
                    Free(r);
                    Fit(r);
                    return;
                }
            }
        }

        private static void Free(Reflection r) {
            if (r == null) return;
            if (r.eye != null) { r.eye.enabled = false; r.eye.targetTexture = null; }
            if (r.white != null) { r.white.enabled = false; r.white.targetTexture = null; }
            foreach (var t in new[] { r.image, r.onBlack, r.onWhite }) {
                if (t == null) continue;
                t.Release();
                Object.Destroy(t);
            }
            r.image = r.onBlack = r.onWhite = null;
        }

        // Em volta de cada câmera ---------------------------------------------------

        private Reflection Of(Camera c) => c == _player.eye || c == _player.white ? _player : _photo != null && (c == _photo.eye || c == _photo.white) ? _photo : null;

        private void Choose(Camera c) {
            if (!Visible) return;
            if (Of(c) != null) {
                ShadowReach.Enter();
                NoShadows();
                return;
            }
            if (Eyes.Contains(c)) {
                _surface.mainTexture = Cut ? Texture2D.blackTexture : Texture2D.grayTexture;
                return;
            }
            var r = c == _player.viewer ? _player : _photo != null && c == _photo.viewer ? _photo : null;
            if (r == null || r.image == null) return;
            if (r.onBlack != null && r.eye.enabled) {
                // As duas fotos já estão prontas: quem olha é sempre a última câmera.
                var active = RenderTexture.active;
                _cut.SetTexture("_White", r.onWhite);
                Graphics.Blit(r.onBlack, r.image, _cut);
                RenderTexture.active = active;
            }
            _surface.mainTexture = r.image;
            _surface.mainTextureScale = r.scale;
            _surface.mainTextureOffset = r.offset;
        }

        private void NoShadows() {
            if (!Cheap || _shadowless) return;
            _shadowless = true;
            _shadows = QualitySettings.shadows;
            QualitySettings.shadows = ShadowQuality.Disable;
        }

        private void GiveShadows() {
            if (!_shadowless) return;
            _shadowless = false;
            QualitySettings.shadows = _shadows;
        }

        private void Before(Camera c) {
            var r = Of(c);
            if (r == null) return;
            Shader.SetGlobalFloat(Mode, 2f); // 2 = espelho visto no computador
            Shader.SetGlobalVector(CameraPos, r.viewer.transform.position);
        }

        private void After(Camera c) {
            if (Of(c) == null) return;
            Shader.SetGlobalFloat(Mode, 0f);
            GiveShadows();
            ShadowReach.Leave();
        }

        public void Dispose() {
            Camera.onPreCull -= Choose;
            Camera.onPreRender -= Before;
            Camera.onPostRender -= After;
            GiveShadows();
            foreach (var r in new[] { _player, _photo }) {
                if (r == null) continue;
                Free(r);
                Eyes.Remove(r.eye);
                Eyes.Remove(r.white);
            }
            if (_root != null) Object.Destroy(_root);
            foreach (var o in new Object[] { _surface, _paint, _cut }) Object.Destroy(o);
        }
    }
}
