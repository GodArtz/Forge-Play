using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Laboratório > Céus: os do Forge, os do projeto e o botão que traz um arquivo novo.</summary>
    internal sealed class SkyBox : ForgePlayTab {
        private readonly List<(Button button, Func<bool> on)> _states = new List<(Button, Func<bool>)>();
        private readonly List<KnobRow> _bars = new List<KnobRow>();
        private readonly ObjectField _file;
        private readonly Label _where;
        private readonly VisualElement _map;
        private static string _note;

        public SkyBox() {
            style.flexGrow = 0f;
            Add(ForgeTheme.Text("Céus", "forge-section"));
            Add(_where = ForgeTheme.Text("", "forge-hint"));
            var own = Wrap(this, null);
            for (var i = 0; i < Skies.Count; i++) {
                var k = i;
                var b = ForgeTheme.Button(Skies.NameOf(i), () => Skies.Use(k));
                b.tooltip = Tx.T(Skies.NoteOf(i));
                own.Add(b);
                _states.Add((b, () => Skies.Shows(k)));
            }
            var tools = Wrap(this, null);
            var add = ForgeTheme.Button("Adicionar arquivo…", AddFile);
            add.tooltip = Tx.T("Copia o seu .hdr, .exr, .png ou .jpg para " + Skies.Folder + " e já usa");
            tools.Add(add);
            tools.Add(ForgeTheme.Button("Próximo", Skies.Next));
            tools.Add(ForgeTheme.Button("Tirar o céu", () => Skies.Use(null)));
            Add(_file = new ObjectField(Tx.T("Imagem do projeto")) { objectType = typeof(Texture), allowSceneObjects = false, tooltip = Tx.T("Panorama duas vezes mais largo que alto, ou um Cubemap" )});
            _file.RegisterValueChangedCallback(e => Skies.Use(e.newValue as Texture));
            Add(_map = new VisualElement());
            foreach (var k in Lab.Image) {
                var row = new KnobRow(k);
                _map.Add(row);
                _bars.Add(row);
            }
        }

        /// <summary>O arquivo é copiado para o projeto só porque o usuário o escolheu; nada mais é gravado.</summary>
        private static void AddFile() {
            var from = EditorUtility.OpenFilePanelWithFilters(Tx.T("Escolha a imagem do céu"), "", new[] { "Imagens de céu", "hdr,exr,png,jpg,jpeg" });
            if (string.IsNullOrEmpty(from)) return;
            var t = Import(from);
            if (t != null) Skies.Use(t);
        }

        internal static Texture Import(string from) {
            Directory.CreateDirectory(Skies.Folder);
            var to = AssetDatabase.GenerateUniqueAssetPath(Skies.Folder + "/" + Path.GetFileName(from));
            File.Copy(from, to);
            AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(to) is TextureImporter i) {
                i.maxTextureSize = 4096;
                i.npotScale = TextureImporterNPOTScale.None;
                i.wrapModeU = TextureWrapMode.Repeat;
                i.wrapModeV = TextureWrapMode.Clamp;
                i.SaveAndReimport();
            }
            var t = AssetDatabase.LoadAssetAtPath<Texture>(to);
            if (t == null) _note = "O Unity não conseguiu abrir " + Path.GetFileName(from) + ".";
            else if (t.width < t.height * 1.9f) _note = "Esta imagem não parece um panorama: o céu vai sair esticado.";
            else _note = "Copiado para " + to + ".";
            return t;
        }

        public override void Tick(PlaySession s) {
            _where.text = Tx.T((_note != null ? _note + " " : "") + (Studio.Inside ? "Você está no estúdio: o céu escolhido vale só aqui dentro." : "O céu escolhido ilumina o mapa. As esferas do Exterior mostram a mudança."));
            foreach (var (button, on) in _states) button.EnableInClassList("forge-on", on());
            _file.SetValueWithoutNotify(Skies.Index < 0 ? Skies.Image : null);
            // No estúdio o giro e o desfoque estão em Fundo e cores.
            _map.style.display = Lab.Shows(LabMode.Image) ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var b in _bars) b.Tick();
        }
    }
}
