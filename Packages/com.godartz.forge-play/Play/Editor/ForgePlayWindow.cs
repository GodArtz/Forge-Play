using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    public sealed class ForgePlayWindow : ForgeWindow {
        [MenuItem("GodArtz/Forge Play/Open window", priority = 20)]
        public static void Open() => GetWindow<ForgePlayWindow>();

        protected override string Title => "Forge Play";
        protected override string Subtitle => "Teste o avatar no Unity como se estivesse no VRChat";

        protected override void Build(VisualElement body) => body.Add(new ForgePlayPanel(false));
    }

    /// <summary>O mesmo painel da janela, no Inspector do objeto da cena.</summary>
    [CustomEditor(typeof(ForgePlayer))]
    internal sealed class ForgePlayerEditor : Editor {
        public override bool UseDefaultMargins() => false;

        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            ForgeTheme.ApplyTo(root);
            root.style.paddingLeft = root.style.paddingRight = root.style.paddingTop = 8;
            root.Add(new ForgePlayPanel(true, (ForgePlayer)target));
            return root;
        }
    }

    /// <summary>Só o menu radial, para deixar ao lado da aba Game.</summary>
    public sealed class ForgeRadialWindow : EditorWindow {
        private RadialView _radial;
        private Label _empty;

        [MenuItem("GodArtz/Forge Play/Detached radial menu", priority = 22)]
        public static void Open() => GetWindow<ForgeRadialWindow>();

        private void OnEnable() {
            titleContent = new GUIContent(Tx.T("Menu radial"), ForgeTheme.Logo);
            minSize = new Vector2(220, 240);
            PlaySession.StateChanged += Refresh;
        }

        private void OnDisable() => PlaySession.StateChanged -= Refresh;

        private void CreateGUI() {
            ForgeTheme.ApplyTo(rootVisualElement);
            _empty = ForgeTheme.Text("O menu aparece aqui durante o teste.", "forge-hint");
            _empty.style.paddingLeft = _empty.style.paddingTop = 10;
            rootVisualElement.Add(_empty);
            _radial = new RadialView();
            _radial.style.flexGrow = 1;
            _radial.Pinned += c => { if (PlaySession.Current != null) ForgePlayMemory.ToggleFavorite(PlaySession.Current.Avatar, c); };
            rootVisualElement.Add(_radial);
            Refresh();
        }

        private void Refresh() {
            if (_radial == null) return;
            var s = PlaySession.Current;
            _radial.Bind(s?.Menu);
            _radial.style.display = s != null ? DisplayStyle.Flex : DisplayStyle.None;
            _empty.style.display = s == null ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
