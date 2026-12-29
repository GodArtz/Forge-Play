using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Lista das cópias fixas, com o modo de cada uma.</summary>
    internal sealed class CopiesBox : VisualElement {
        private const string Copying = "Imitando você", Still = "Parada na pose", Active = "Loop: animação ativa", Own = "Loop: clipe do projeto";
        private const int MaxOwn = 40;

        private readonly Label _count, _note;
        private readonly Button _create, _clear, _born;
        private readonly VisualElement _list, _more;
        private readonly ObjectField _file;
        private readonly List<(FixedCopy copy, Label state)> _rows = new List<(FixedCopy, Label)>();
        private int _version = -1;
        private TestClip _own;

        public CopiesBox() {
            Add(ForgeTheme.Text("Cópias fixas", "forge-section"));
            var top = new VisualElement();
            top.AddToClassList("forge-wrap");
            Add(top);
            top.Add(_create = ForgeTheme.Button("Criar cópia", () => FixedCopies.Create()));
            _create.tooltip = Tx.T("Nasce ao seu lado e imita você. Andando: O uma vez cria, duas param, três apagam todas");
            top.Add(_born = ForgeTheme.Button("Nascer em loop", () => FixedCopies.BornLooping = !FixedCopies.BornLooping));
            _born.tooltip = Tx.T("Cópias novas já repetem a animação ativa. Desligado, nascem imitando você.");
            top.Add(_clear = ForgeTheme.Button("Apagar todas", FixedCopies.Clear));
            Add(_count = ForgeTheme.Text("", "forge-hint"));
            Add(_list = new VisualElement());
            Add(_more = new VisualElement());
            _more.Add(_file = new ObjectField(Tx.T("Clipe do projeto")) { objectType = typeof(AnimationClip), allowSceneObjects = false, tooltip = Tx.T("Aparece na lista de cada cópia" )});
            _file.AddToClassList("forge-short");
            _file.RegisterValueChangedCallback(e => {
                _own = e.newValue is AnimationClip c ? TestClip.Of(c) : null;
                _version = -1;
            });
            Add(_note = ForgeTheme.Text("", "forge-hint", "forge-warning"));
        }

        private static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        public void Tick() {
            var all = FixedCopies.All;
            _create.SetEnabled(all.Count < FixedCopies.Limit);
            _clear.SetEnabled(all.Count > 0);
            _born.EnableInClassList("forge-on", FixedCopies.BornLooping);
            Show(_more, all.Count > 0);
            _count.text = Tx.T(all.Count == 0 ? "Nenhuma. A cópia nova imita você; as outras ficam onde estão." : $"{all.Count} de {FixedCopies.Limit}. Trocar de avatar não as apaga; parar o teste apaga.");
            Show(_note, !string.IsNullOrEmpty(FixedCopies.Note));
            _note.text = Tx.T(FixedCopies.Note ?? "");
            if (_version != FixedCopies.Version) Rebuild();
            foreach (var (copy, state) in _rows) state.text = Tx.T(copy.Note ?? copy.State);
        }

        private void Rebuild() {
            _version = FixedCopies.Version;
            _list.Clear();
            _rows.Clear();
            foreach (var item in FixedCopies.All) {
                var c = item;
                var card = new VisualElement();
                card.AddToClassList("forge-card");
                _list.Add(card);
                card.Add(ForgeTheme.Text($"{c.Name} · {c.Of}"));
                var state = ForgeTheme.Text("", "forge-hint");
                card.Add(state);
                _rows.Add((c, state));

                var choices = Choices(c);
                var names = choices.Select(x => x.name).ToList();
                var now = c.Following ? 0 : !c.Looping ? 1 : c.Clip == null ? 2 : Mathf.Max(0, names.FindIndex(n => n == "Loop: " + c.Clip.name || n == Own && c.Clip == _own));
                var mode = Tx.Drop(new DropdownField(names, Mathf.Min(now, names.Count - 1)));
                mode.RegisterValueChangedCallback(e => { var i = names.IndexOf(e.newValue); if (i >= 0) choices[i].run(); });
                card.Add(mode);

                var row = new VisualElement();
                row.AddToClassList("forge-wrap");
                card.Add(row);
                var select = ForgeTheme.Button("Menu nela", () => FixedCopies.Select(FixedCopies.Selected == c ? null : c));
                select.tooltip = Tx.T("O menu radial passa a mexer nesta cópia. Clique de novo para ele voltar para você");
                select.EnableInClassList("forge-on", FixedCopies.Selected == c);
                row.Add(select);
                row.Add(ForgeTheme.Button("Apagar", () => FixedCopies.Remove(c)));
            }
        }

        private List<(string name, Action run)> Choices(FixedCopy c) {
            var list = new List<(string name, Action run)> { (Copying, () => FixedCopies.Mimic(c)), (Still, c.Freeze), (Active, c.LoopActive) };
            void Put(string name, Action run) { if (!list.Exists(x => x.name == name)) list.Add((name, run)); }
            // A barra viraria submenu.
            if (TestLibrary.Found) foreach (var t in TestLibrary.Clips.Where(t => t.Found)) { var clip = t; Put("Loop: " + clip.name, () => c.Loop(clip)); }
            foreach (var a in c.BodyClips().Take(MaxOwn)) { var clip = TestClip.Of(a); Put("Loop: " + clip.name.Replace('/', '∕'), () => c.Loop(clip)); }
            if (_own != null) Put(Own, () => c.Loop(_own));
            return list;
        }
    }
}
