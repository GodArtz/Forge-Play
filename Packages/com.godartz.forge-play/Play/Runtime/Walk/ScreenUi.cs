using System;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// A página da tela do jogo, onde ficam o menu, os painéis e o espelho facial.
    /// As medidas são as de uma captura do VRChat em 2048 × 1152; em outra resolução tudo muda junto.
    /// </summary>
    internal sealed class ScreenUi : IDisposable {
        private const float RefHeight = 1152f, MinWidth = 820f;

        private const string LettersName = "Forge letras";
        private static PanelTextSettings _letters;
        private readonly float _height, _width;
        private readonly PanelSettings _settings;
        private readonly ThemeStyleSheet _theme;
        private readonly GameObject _go;

        public VisualElement Root { get; }
        public float Width => Root.resolvedStyle.width;
        public float Height => Root.resolvedStyle.height;
        /// <summary>O painel já tem tamanho.</summary>
        public bool Ready => Width > 0f && Height > 0f;
        /// <summary>Pixels da tela por unidade da página.</summary>
        public float Pixels => Ready ? Screen.height / Height : 1f;

        /// <summary>Onde a página é desenhada. Null é a própria tela.</summary>
        public RenderTexture Target {
            set {
                if (_settings.targetTexture == value) return;
                _settings.targetTexture = value;
                // A imagem começa vazia a cada quadro; na tela, limpar apagaria o jogo.
                _settings.clearColor = value != null;
            }
        }

        /// <param name="order">Página de número maior fica por cima.</param>
        /// <param name="height">Altura da página nas medidas dela.</param>
        /// <param name="width">Largura mínima que precisa caber.</param>
        public ScreenUi(Transform parent, int order, float height = RefHeight, float width = MinWidth) {
            _height = height;
            _width = width;
            // Tema vazio: as cores e letras vêm dos próprios elementos.
            // No 2022 a folha recém-criada vem sem as tabelas internas e o painel falha ao desenhar; a cópia dela vem completa.
            var blank = ScriptableObject.CreateInstance<ThemeStyleSheet>();
            _theme = Object.Instantiate(blank);
            Object.DestroyImmediate(blank);
            // O Unity reclama da falta de tema já na criação, antes de dar tempo de entregar um.
            var log = Debug.unityLogger.logEnabled;
            Debug.unityLogger.logEnabled = false;
            try { _settings = ScriptableObject.CreateInstance<PanelSettings>(); } finally { Debug.unityLogger.logEnabled = log; }
            Gone.Hold(_theme);
            Gone.Hold(_settings);
            _settings.themeStyleSheet = _theme;
            // Um só para todas as páginas e todos os Plays: sem ele o Unity refazia a lista de letras do Windows a cada Play.
            // Ele sobrevive a uma recompilação; quem o esquece é só esta classe.
            if (_letters == null) _letters = System.Array.Find(Resources.FindObjectsOfTypeAll<PanelTextSettings>(), t => t.name == LettersName);
            if (_letters == null) {
                _letters = ScriptableObject.CreateInstance<PanelTextSettings>();
                _letters.name = LettersName;
                _letters.hideFlags = HideFlags.HideAndDontSave;
            }
            _settings.textSettings = _letters;
            _settings.sortingOrder = order;
            _settings.colorClearValue = Color.clear;
            _go = new GameObject("Tela");
            _go.SetActive(false);
            _go.transform.SetParent(parent, false);
            var document = _go.AddComponent<UIDocument>();
            document.panelSettings = _settings;
            _go.SetActive(true);

            Root = document.rootVisualElement;
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = Root.style.top = Root.style.bottom = 0f;
            Root.style.unityFontDefinition = FontDefinition.FromFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            Root.style.color = Color.white;
            Root.pickingMode = PickingMode.Ignore;
        }

        public void Tick() {
            if (!Ready) return;
            // Medido no próprio painel, porque ele ainda aplica o zoom do Windows por cima da escala. Em aba estreita a largura limita.
            var fit = Mathf.Min(Height / _height, Width / _width);
            if (Mathf.Abs(fit - 1f) > 0.004f) _settings.scale = Mathf.Clamp(_settings.scale * fit, 0.05f, 20f);
        }

        private static System.Reflection.MethodInfo[] _steps;

        /// <summary>
        /// Desenha a página agora. Fora do Play o Unity não atualiza as páginas sozinho, e quem as desenha são passos internos dele: dois no 2022, três no 6.
        /// Falso quando este Unity não os tem.
        /// </summary>
        public static bool Now() {
            if (Application.isPlaying) return false;
            if (_steps == null) {
                var all = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility");
                const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
#if UNITY_6000_0_OR_NEWER
                var names = new[] { "UpdatePanels", "RepaintPanels", "RenderOffscreenPanels" };
#else
                var names = new[] { "UpdateRuntimePanels", "RepaintOffscreenPanels" };
#endif
                _steps = Array.ConvertAll(names, n => all?.GetMethod(n, any));
            }
            if (Array.Exists(_steps, s => s == null)) return false;
            foreach (var s in _steps) s.Invoke(null, s.GetParameters().Length == 0 ? null : new object[] { true });
            return true;
        }

        /// <summary>De pixels da tela (origem embaixo) para a página (origem em cima).</summary>
        public Vector2 FromScreen(Vector2 at) => new Vector2(at.x / Screen.width * Width, (1f - at.y / Screen.height) * Height);

        /// <summary>Uma tela do Forge, e não do avatar ou do mapa de alguém.</summary>
        internal static bool Mine(UIDocument d) => _letters != null && d.panelSettings.textSettings == _letters;

        public static Label Text(string text, float size, FontStyle weight = FontStyle.Normal) {
            var l = new Label(Tx.T(text)) { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size;
            l.style.unityFontStyleAndWeight = weight;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0f;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0f;
            return l;
        }

        public static void Round(VisualElement e, float r) => Round(e, r, r, r, r);

        public static void Round(VisualElement e, float topLeft, float topRight, float bottomRight, float bottomLeft) {
            e.style.borderTopLeftRadius = topLeft;
            e.style.borderTopRightRadius = topRight;
            e.style.borderBottomRightRadius = bottomRight;
            e.style.borderBottomLeftRadius = bottomLeft;
        }

        public void Dispose() {
            if (_go != null) Gone.Drop(_go);
            Gone.Drop(_settings);
            Gone.Drop(_theme);
        }
    }
}
