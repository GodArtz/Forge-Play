using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine.UIElements;

namespace GodArtz.Forge {
    /// <summary>Um asset do conjunto. Cada um se registra sozinho quando está instalado.</summary>
    public sealed class ForgeModule {
        public string name, description, version;
        public Action open;
    }

    /// <summary>Janela inicial: mostra os assets GodArtz Forge instalados neste projeto.</summary>
    public sealed class ForgeHub : ForgeWindow {
        private static readonly List<ForgeModule> Modules = new List<ForgeModule>();

        public static void Register(ForgeModule module) {
            Modules.RemoveAll(m => m.name == module.name);
            Modules.Add(module);
            Modules.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }

        [MenuItem("GodArtz/Forge Hub", priority = 0)]
        public static void Open() => GetWindow<ForgeHub>();

        protected override string Title => "GodArtz Forge";
        protected override string Subtitle => "Ferramentas para avatares de VRChat";

        protected override void Build(VisualElement body) {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            body.Add(scroll);
            foreach (var m in Modules) {
                var card = ForgeTheme.Card(m.name);
                card.Add(ForgeTheme.Text(m.description));
                var row = new VisualElement();
                row.AddToClassList("forge-row");
                var version = ForgeTheme.Text("Versão " + m.version, "forge-hint", "forge-grow");
                row.Add(version);
                row.Add(ForgeTheme.Button("Abrir", m.open));
                card.Add(row);
                scroll.Add(card);
            }
            if (Modules.Count == 0) scroll.Add(ForgeTheme.Text("Nenhum asset do conjunto instalado ainda.", "forge-hint"));
        }
    }
}
