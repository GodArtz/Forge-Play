using System.IO;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge {
    /// <summary>Cores, estilo e logo comuns a todos os assets do conjunto.</summary>
    public static class ForgeTheme {
        public static readonly Color Red = new Color32(0xE5, 0x39, 0x35, 0xFF);

        private static string _root;

        /// <summary>Pasta do Forge Core, onde quer que tenha sido colocada.</summary>
        public static string Root {
            get {
                if (!string.IsNullOrEmpty(_root) && AssetDatabase.IsValidFolder(_root)) return _root;
                var asmdef = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName("GodArtz.Forge.Core");
                return _root = Path.GetDirectoryName(Path.GetDirectoryName(asmdef))?.Replace('\\', '/');
            }
        }

        public static Texture2D Logo => AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/UI/GodArtzLogo.png");

        /// <summary>Texto apagado dentro de um campo vazio. O Unity 2022 não tem isso pronto.</summary>
        public static void Hint(TextField field, string text) {
#if UNITY_6000_0_OR_NEWER
            field.textEdition.placeholder = text;
#else
            var hint = new Label(Say(text)) { pickingMode = PickingMode.Ignore };
            hint.style.position = Position.Absolute;
            hint.style.left = 6;
            hint.style.top = hint.style.bottom = 0;
            hint.style.unityTextAlign = TextAnchor.MiddleLeft;
            hint.style.opacity = 0.5f;
            field.Add(hint);
            void Refresh(string value) => hint.style.display = string.IsNullOrEmpty(value) ? DisplayStyle.Flex : DisplayStyle.None;
            field.RegisterValueChangedCallback(e => Refresh(e.newValue));
            Refresh(field.value);
#endif
        }

        /// <summary>A troca de idioma. Quem traduz é o Forge Play.</summary>
        public static System.Func<string, string> Say = s => s;
        /// <summary>O que vai no cabeçalho de todas as janelas, à direita.</summary>
        public static System.Action<VisualElement> Header;

        public static void ApplyTo(VisualElement e) {
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(Root + "/UI/Forge.uss");
            if (sheet != null) e.styleSheets.Add(sheet);
            e.AddToClassList("forge");
        }

        public static VisualElement Card(string title) {
            var card = new VisualElement();
            card.AddToClassList("forge-card");
            if (!string.IsNullOrEmpty(title)) card.Add(Text(title, "forge-card-title"));
            return card;
        }

        public static Label Text(string text, params string[] classes) {
            var l = new Label(Say(text));
            foreach (var c in classes) l.AddToClassList(c);
            return l;
        }

        public static Button Button(string text, System.Action click, bool main = false) {
            var b = new Button(click) { text = Say(text) };
            b.AddToClassList("forge-button");
            if (main) b.AddToClassList("forge-button--main");
            return b;
        }
    }
}
