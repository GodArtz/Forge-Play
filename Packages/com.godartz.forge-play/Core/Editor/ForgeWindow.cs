using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge {
    /// <summary>Base das janelas do conjunto: cabeçalho com logo e 3 larguras (estreita, média, larga).</summary>
    public abstract class ForgeWindow : EditorWindow {
        private const float Narrow = 700f, Wide = 1100f;

        protected abstract string Title { get; }
        protected abstract string Subtitle { get; }
        protected abstract void Build(VisualElement body);

        protected virtual void OnEnable() {
            minSize = new Vector2(320, 480);
            titleContent = new GUIContent(ForgeTheme.Say(Title), ForgeTheme.Logo);
        }

        private void CreateGUI() {
            var root = rootVisualElement;
            root.Clear();
            ForgeTheme.ApplyTo(root);
            root.RegisterCallback<GeometryChangedEvent>(e => Resize(e.newRect.width));
            Resize(position.width);

            var header = new VisualElement();
            header.AddToClassList("forge-header");
            var logo = new Image { image = ForgeTheme.Logo, scaleMode = ScaleMode.ScaleToFit };
            logo.AddToClassList("forge-logo");
            header.Add(logo);
            var titles = new VisualElement();
            titles.AddToClassList("forge-grow");
            titles.Add(ForgeTheme.Text(Title, "forge-title"));
            titles.Add(ForgeTheme.Text(Subtitle, "forge-subtitle"));
            header.Add(titles);
            ForgeTheme.Header?.Invoke(header);
            root.Add(header);

            var body = new VisualElement();
            body.AddToClassList("forge-body");
            root.Add(body);
            Build(body);
        }

        private void Resize(float width) {
            rootVisualElement.EnableInClassList("forge--narrow", width < Narrow);
            rootVisualElement.EnableInClassList("forge--wide", width >= Wide);
        }
    }
}
