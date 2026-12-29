using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDKBase.Validation.Performance;

namespace GodArtz.Forge.Play {
    /// <summary>Aba "Upload": o que dá para saber do avatar antes de enviar, e o teste de todos os itens do menu.</summary>
    internal sealed class UploadTab : ForgePlayTab {
        private const string OpenKey = "GodArtz.Forge.Play.Upload.";
        private const int FewTextures = 12, FewBits = 12;
        private static readonly Color Green = new Color32(0x66, 0xBB, 0x6A, 0xFF), Amber = new Color32(0xFF, 0xB7, 0x4D, 0xFF), Grey = new Color32(0x9A, 0x9A, 0xA3, 0xFF);

        private readonly Button _test;
        private readonly Label _status, _saved, _pc, _mobile, _bits, _vram;
        private readonly VisualElement _progress, _fill, _bitsFill, _checks, _rank, _bitRows, _textures, _menu, _results;
        private readonly Foldout _rankMore;
        private UploadDesk _desk;
        private int _version = -1;
        private string _file;

        public UploadTab() {
            var run = Wrap(this, null);
            run.style.alignItems = Align.Center;
            run.Add(_test = ForgeTheme.Button("Testar tudo", () => PlaySession.Current?.Upload.ToggleTest(), true));
            _test.tooltip = Tx.T("Aciona cada item do menu e cada gesto, um por vez, mede o que mudou no avatar e devolve tudo ao estado de agora");
            var save = ForgeTheme.Button("Salvar relatório", Save);
            save.tooltip = Tx.T("Grava um arquivo de texto na pasta \"" + UploadDesk.Folder + "\" do projeto");
            run.Add(save);
            var copy = ForgeTheme.Button("Copiar relatório", () => {
                if (PlaySession.Current == null) return;
                EditorGUIUtility.systemCopyBuffer = PlaySession.Current.Upload.Report();
                Note("Relatório copiado.", null);
            });
            run.Add(copy);
            Add(_status = ForgeTheme.Text("", "forge-hint"));
            Add(_progress = Bar(out _fill));
            Add(_saved = ForgeTheme.Text("", "forge-hint"));
            _saved.RegisterCallback<ClickEvent>(_ => { if (_file != null) EditorUtility.RevealInFinder(_file); });

            _checks = Section("Lista de conferência", "checks", true);
            _results = Section("Teste automático", "test", true);

            var rank = Section("Performance Rank", "rank", true);
            var notes = new VisualElement();
            notes.AddToClassList("forge-wrap");
            notes.Add(_pc = ForgeTheme.Text("", "forge-state"));
            notes.Add(_mobile = ForgeTheme.Text("", "forge-state"));
            _pc.style.marginRight = 6f;
            rank.Add(notes);
            rank.Add(ForgeTheme.Text("A conta é a do próprio SDK, feita no avatar já montado. A nota do mobile é a deste mesmo avatar, sem versão própria para Android.", "forge-hint"));
            rank.Add(_rank = new VisualElement());
            _rankMore = Fold(rank, "No limite bom", "rankmore", false);

            var bits = Section("Bits de parâmetros", "bits", true);
            bits.Add(_bits = ForgeTheme.Text(""));
            bits.Add(Bar(out _bitsFill));
            bits.Add(_bitRows = new VisualElement());

            var vram = Section("VRAM de texturas", "vram", true);
            vram.Add(_vram = ForgeTheme.Text(""));
            vram.Add(_textures = new VisualElement());

            _menu = Section("Menu e Animator", "menu", true);
        }

        private Foldout Section(string title, string key, bool open) => Fold(this, title, key, open);

        private static Foldout Fold(VisualElement parent, string title, string key, bool open) {
            var f = new Foldout { text = Tx.T(title), value = SessionState.GetBool(OpenKey + key, open) };
            f.style.marginTop = 8f;
            f.style.flexShrink = 0f;
            f.RegisterValueChangedCallback(e => { if (e.target == f) SessionState.SetBool(OpenKey + key, e.newValue); });
            parent.Add(f);
            return f;
        }

        private static VisualElement Bar(out VisualElement fill) {
            var back = new VisualElement();
            back.style.height = 6f;
            back.style.marginTop = back.style.marginBottom = 4f;
            back.style.flexShrink = 0f;
            back.style.backgroundColor = (Color)new Color32(0x31, 0x31, 0x37, 0xFF);
            back.style.borderTopLeftRadius = back.style.borderTopRightRadius = back.style.borderBottomLeftRadius = back.style.borderBottomRightRadius = 3f;
            back.style.overflow = Overflow.Hidden;
            fill = new VisualElement();
            fill.style.height = 6f;
            fill.style.backgroundColor = ForgeTheme.Red;
            back.Add(fill);
            return back;
        }

        private void Save() {
            if (PlaySession.Current == null) return;
            try {
                var file = PlaySession.Current.Upload.Save();
                Note("Salvo em " + UploadDesk.Folder + "/" + Path.GetFileName(file) + " (clique para abrir a pasta).", file);
            } catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException) {
                Note("Não deu para salvar: " + e.Message, null);
            }
        }

        private void Note(string text, string file) { _saved.text = Tx.T(text); _file = file; }

        public override void Bind(PlaySession s) {
            _version = -1;
            if (s?.Upload != _desk) Note("", null);
            _desk = s?.Upload;
        }

        public override void Tick(PlaySession s) {
            if (resolvedStyle.display == DisplayStyle.None) return;
            var d = s.Upload;
            d.Refresh();
            _test.text = Tx.T(d.Testing ? "Parar teste" : "Testar tudo");
            _status.text = Tx.T(d.Status);
            _progress.style.display = d.Testing ? DisplayStyle.Flex : DisplayStyle.None;
            _fill.style.width = Length.Percent(d.Total == 0 ? 0f : 100f * d.Done / d.Total);
            if (_version == d.Version) return;
            _version = d.Version;
            Checks(d);
            Results(d);
            // Durante o teste só a lista dele cresce.
            if (d.Testing) return;
            Ranks(d);
            Bits(d);
            Textures(d);
            Menus(d);
        }

        // Linhas ------------------------------------------------------------------------

        private static Color ColorOf(CheckLevel l) => l == CheckLevel.Ok ? Green : l == CheckLevel.Warning ? Amber : l == CheckLevel.Error ? ForgeTheme.Red : Grey;
        private static Color ColorOf(PerformanceRating r) => r >= PerformanceRating.VeryPoor ? ForgeTheme.Red : r >= PerformanceRating.Poor ? Amber : r == PerformanceRating.None ? Grey : Green;

        private static void Line(VisualElement parent, Color color, string mark, string title, string detail) {
            var row = new VisualElement();
            row.style.flexShrink = 0f;
            row.style.marginTop = 3f;
            row.style.paddingLeft = 8f;
            row.style.borderLeftWidth = 3f;
            row.style.borderLeftColor = color;
            var head = new VisualElement();
            head.AddToClassList("forge-row");
            if (mark != null) {
                var m = ForgeTheme.Text(mark);
                m.style.color = color;
                m.style.fontSize = 11f;
                m.style.unityFontStyleAndWeight = FontStyle.Bold;
                m.style.flexShrink = 0f;
                m.style.marginRight = 4f;
                head.Add(m);
            }
            head.Add(ForgeTheme.Text(title, "forge-grow"));
            row.Add(head);
            if (!string.IsNullOrEmpty(detail)) row.Add(ForgeTheme.Text(detail, "forge-hint"));
            parent.Add(row);
        }

        /// <summary>Nome à esquerda, número à direita.</summary>
        private static void Pair(VisualElement parent, string name, string value, string detail, Color? mark = null) {
            var row = new VisualElement();
            row.AddToClassList("forge-row");
            row.style.marginTop = 2f;
            row.style.paddingLeft = 8f;
            row.style.borderLeftWidth = 3f;
            row.style.borderLeftColor = mark ?? (Color)new Color32(0x3C, 0x3C, 0x44, 0xFF);
            var left = new VisualElement();
            left.AddToClassList("forge-grow");
            left.Add(ForgeTheme.Text(name));
            if (!string.IsNullOrEmpty(detail)) left.Add(ForgeTheme.Text(detail, "forge-hint"));
            row.Add(left);
            var v = ForgeTheme.Text(value);
            v.style.flexShrink = 0f;
            v.style.unityFontStyleAndWeight = FontStyle.Bold;
            v.style.marginLeft = 8f;
            row.Add(v);
            parent.Add(row);
        }

        private void Checks(UploadDesk d) {
            _checks.Clear();
            var all = d.Checks();
            int Of(CheckLevel l) => all.Count(c => c.level == l);
            _checks.Add(ForgeTheme.Text($"{Of(CheckLevel.Error)} erros, {Of(CheckLevel.Warning)} atenções, {Of(CheckLevel.Ok)} OK, {Of(CheckLevel.Untested)} não medidos." + (d.SourceTime != null ? $" Cena conferida às {d.SourceTime}, antes do Play." : ""), "forge-hint"));
            foreach (var c in all.Where(c => c.level != CheckLevel.Ok).OrderBy(c => c.level)) Line(_checks, ColorOf(c.level), UploadDesk.Word(c.level), c.title, c.detail);
            var fine = Fold(_checks, $"OK ({Of(CheckLevel.Ok)})", "checksok", false);
            foreach (var c in all.Where(c => c.level == CheckLevel.Ok)) Line(fine, Green, "OK", c.title, c.detail);
        }

        private void Results(UploadDesk d) {
            _results.Clear();
            if (d.Lines == null) {
                _results.Add(ForgeTheme.Text("Clique em \"Testar tudo\". O modo Andar é desligado e, no fim, o avatar volta ao estado de agora.", "forge-hint"));
                return;
            }
            foreach (var g in d.Lines.GroupBy(l => l.result).OrderBy(g => g.Key)) {
                var color = g.Key == TestResult.Error ? ForgeTheme.Red : g.Key == TestResult.Worked || g.Key == TestResult.Hidden ? Green : g.Key == TestResult.Skipped ? Grey : Amber;
                var f = Fold(_results, $"{UploadDesk.Word(g.Key)} ({g.Count()})", "test" + g.Key, g.Key == TestResult.Error);
                // Fechado, o grupo não precisa das linhas; durante o teste ele se refaz a cada item.
                void Fill() {
                    if (!f.value || f.childCount > 0) return;
                    if (UploadDesk.About(g.Key) != null) f.Add(ForgeTheme.Text(UploadDesk.About(g.Key), "forge-hint"));
                    foreach (var l in g) Line(f, color, null, l.name, l.detail);
                }
                Fill();
                f.RegisterValueChangedCallback(e => { if (e.target == f) Fill(); });
            }
        }

        private void Ranks(UploadDesk d) {
            void Chip(Label l, string where, PerformanceRating r) {
                l.text = Tx.T($"{where}: {AvatarRank.NameOf(r)}");
                l.style.color = ColorOf(r);
                l.style.fontSize = 13f;
                l.style.unityFontStyleAndWeight = FontStyle.Bold;
            }
            Chip(_pc, "PC", d.Rank.Pc);
            Chip(_mobile, "Mobile", d.Rank.Mobile);
            _rank.Clear();
            _rankMore.Clear();
            foreach (var r in d.Rank.Rows) {
                var fine = r.pc <= PerformanceRating.Good;
                Pair(fine ? _rankMore : _rank, r.name, r.value, $"PC {AvatarRank.NameOf(r.pc)} · mobile {AvatarRank.NameOf(r.mobile)}{(r.next == "" ? "" : " · " + r.next)}", ColorOf(r.pc));
            }
            _rankMore.text = Tx.T($"Good ou melhor no PC ({_rankMore.childCount})");
        }

        private void Bits(UploadDesk d) {
            _bits.text = Tx.T($"{d.Bits} de {UploadDesk.MaxBits} bits · {d.Menu.BoolCount} liga/desliga de 1 bit · {d.Menu.NumberCount} números de 8 bits");
            _bitsFill.style.width = Length.Percent(Mathf.Clamp(100f * d.Bits / UploadDesk.MaxBits, 0f, 100f));
            _bitsFill.style.backgroundColor = d.Bits > UploadDesk.MaxBits ? ForgeTheme.Red : d.Bits > UploadDesk.MaxBits * 0.9f ? Amber : Green;
            _bitRows.Clear();
            foreach (var g in d.Menu.Bits.Take(FewBits)) Pair(_bitRows, g.name, g.bits == 1 ? "1 bit" : g.bits + " bits", g.count > 1 ? $"{g.count} parâmetros" : null);
            if (d.Menu.Bits.Count > FewBits) _bitRows.Add(ForgeTheme.Text($"e mais {d.Menu.Bits.Count - FewBits}, que somam {d.Menu.Bits.Skip(FewBits).Sum(g => g.bits)} bits. O relatório traz todos.", "forge-hint"));
        }

        private void Textures(UploadDesk d) {
            var t = d.Textures;
            _vram.text = Tx.T($"{UploadDesk.Mb(d.Rank.TextureMb)} MB vestido agora · {UploadDesk.Mb(t.AllMb)} MB contando as trocas de material ({t.SwapMaterials} materiais só de troca)");
            _textures.Clear();
            foreach (var x in t.Textures.Take(FewTextures)) Pair(_textures, x.texture != null ? x.texture.name : "(removida)", UploadDesk.Mb(x.mb) + " MB", x.format + (x.swapOnly ? " · só em troca" : ""));
            if (t.Textures.Count > FewTextures) _textures.Add(ForgeTheme.Text($"e mais {t.Textures.Count - FewTextures} texturas menores.", "forge-hint"));
        }

        private void Menus(UploadDesk d) {
            _menu.Clear();
            if (d.Menu.Alerts.Count == 0) Line(_menu, Green, "OK", $"{d.Menu.Count} itens do menu têm resposta no Animator", null);
            foreach (var a in d.Menu.Alerts.OrderBy(a => a.level)) Line(_menu, ColorOf(a.level), UploadDesk.Word(a.level), a.title, a.detail);
            if (d.Menu.NoMenu.Count == 0) return;
            var f = Fold(_menu, $"Respondem no Animator, mas sem item no menu ({d.Menu.NoMenu.Count})", "nomenu", false);
            f.Add(ForgeTheme.Text("Face Tracking e OSC são assim de propósito. " + string.Join(", ", d.Menu.NoMenu), "forge-hint"));
        }
    }
}
