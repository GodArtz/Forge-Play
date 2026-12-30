using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Os dois idiomas. O código guarda e compara tudo em português; a troca é feita só na hora de mostrar.
    /// As frases ficam em Play/Idiomas/en.txt: o português, um TAB e o inglês. {0}, {1}… são as partes que variam.
    /// </summary>
    public static class Tx {
        private const string Key = "GodArtz.Forge.Language";
        /// <summary>Nome dado a textos que são da foto ou do avatar: a troca de idioma não mexe neles.</summary>
        public const string Own = "forge-own-text";

        private sealed class Phrase {
            public string[] parts, said;
            public int[] holes;
            /// <summary>Partes que ficam como vieram, como nomes de arquivo: {0!}.</summary>
            public HashSet<int> raw;
            public string mark;
            public int weight;
        }

        private static Dictionary<string, string> _words, _lower;
        private static List<Phrase> _phrases;
        private static readonly Dictionary<string, string> Kept = new Dictionary<string, string>(), Back = new Dictionary<string, string>();
        /// <summary>Duas palavras em português podem dar a mesma em inglês: cada texto mostrado lembra de qual veio.</summary>
        private static readonly Dictionary<string, string> From = new Dictionary<string, string>(new Same());
        private static int _english = -1;

        private sealed class Same : IEqualityComparer<string> {
            public bool Equals(string a, string b) => ReferenceEquals(a, b);
            public int GetHashCode(string s) => RuntimeHelpers.GetHashCode(s);
        }

        /// <summary>Onde está a lista de frases. Quem sabe é o editor.</summary>
        public static Func<string> Table;
        /// <summary>Frases que apareceram e não estavam na lista. Só o teste liga.</summary>
        public static HashSet<string> Missed;
        public static event Action Changed;

        public static bool English {
            get => (_english < 0 ? _english = EditorPrefs.GetString(Key, "en") == "pt" ? 0 : 1 : _english) == 1;
            set {
                if (value == English) return;
                _english = value ? 1 : 0;
                EditorPrefs.SetString(Key, value ? "en" : "pt");
                Everywhere();
                Changed?.Invoke();
            }
        }

        /// <summary>A frase no idioma escolhido. O que não está na lista, como o nome do avatar, volta igual.</summary>
        public static string T(string s) {
            if (string.IsNullOrEmpty(s) || !English || From.ContainsKey(s)) return s;
            if (Kept.TryGetValue(s, out var done)) return done;
            if (_words == null && !Load()) return s;
            if (!_words.ContainsKey(s) && Back.ContainsKey(s)) return s;
            if (Kept.Count > 20000) { Kept.Clear(); Back.Clear(); From.Clear(); }
            var said = Find(s, 0) ?? s;
            if (said == s) Missed?.Add(s);
            else {
                said = new string(said.ToCharArray());
                Back[said] = s;
                From[said] = s;
            }
            return Kept[s] = said;
        }

        /// <summary>Escreve só quando muda.</summary>
        public static void Put(TextElement e, string s) {
            s = T(s);
            if (e.text != s) e.text = s;
        }

        /// <summary>Uma lista de escolhas: o valor continua em português, o que se lê muda.</summary>
        public static DropdownField Drop(DropdownField d) {
            d.formatSelectedValueCallback = T;
            d.formatListItemCallback = T;
            return d;
        }

        private static bool Load() {
            var file = Table?.Invoke();
            if (file == null || !File.Exists(file)) return false;
            _words = new Dictionary<string, string>();
            _lower = new Dictionary<string, string>();
            _phrases = new List<Phrase>();
            foreach (var line in File.ReadAllLines(file, Encoding.UTF8)) {
                var tab = line.IndexOf('\t');
                if (tab <= 0 || line[0] == '#') continue;
                string from = line.Substring(0, tab).Replace("\\n", "\n"), to = line.Substring(tab + 1).Replace("\\n", "\n");
                if (from.Contains("{0}")) {
                    _phrases.Add(Cut(from, to));
                    // "{0}. Clique para abrir": o fim também vale depois de uma frase com pontos no meio.
                    if (from.StartsWith("{0}. ", StringComparison.Ordinal) && to.StartsWith("{0}. ", StringComparison.Ordinal) && from.IndexOf('{', 1) < 0 && !_words.ContainsKey(from.Substring(5))) _words[from.Substring(5)] = to.Substring(5);
                }
                else {
                    _words[from] = to;
                    // " · balanço grande" também vale sozinho, sem o que o liga à frase.
                    foreach (var tie in new[] { " · ", ". ", ": " }) if (from.StartsWith(tie, StringComparison.Ordinal) && to.StartsWith(tie, StringComparison.Ordinal) && !_words.ContainsKey(from.Substring(tie.Length))) _words[from.Substring(tie.Length)] = to.Substring(tie.Length);
                    var small = from.ToLowerInvariant();
                    if (!_lower.ContainsKey(small)) _lower[small] = to;
                }
            }
            // A frase com mais letras certas ganha da que é quase só vaga.
            _phrases.Sort((a, b) => b.weight.CompareTo(a.weight));
            return true;
        }

        private static List<string> Split(string s, List<int> holes, HashSet<int> raw) {
            var all = new List<string>();
            var from = 0;
            for (var i = 0; i + 2 < s.Length; i++) {
                var kept = i + 3 < s.Length && s[i + 2] == '!' && s[i + 3] == '}';
                if (s[i] != '{' || !char.IsDigit(s[i + 1]) || s[i + 2] != '}' && !kept) continue;
                all.Add(s.Substring(from, i - from));
                holes.Add(s[i + 1] - '0');
                if (kept) raw.Add(s[i + 1] - '0');
                i += kept ? 3 : 2;
                from = i + 1;
            }
            all.Add(s.Substring(from));
            return all;
        }

        private static Phrase Cut(string from, string to) {
            var holes = new List<int>();
            var raw = new HashSet<int>();
            var p = new Phrase { parts = Split(from, new List<int>(), raw).ToArray(), said = Split(to, holes, raw).ToArray(), raw = raw };
            p.holes = holes.ToArray();
            p.mark = p.parts.OrderByDescending(x => x.Length).First();
            p.weight = p.parts.Sum(x => x.Count(char.IsLetter));
            return p;
        }

        private static string Find(string s, int deep) {
            if (_words.TryGetValue(s, out var said)) return said;
            var bare = s.Trim();
            if (bare.Length == 0 || !bare.Any(char.IsLetter)) return null;
            if (bare.Length != s.Length) {
                var inside = Find(bare, deep);
                if (inside == null) return null;
                var at = s.IndexOf(bare, StringComparison.Ordinal);
                return s.Substring(0, at) + inside + s.Substring(at + bare.Length);
            }
            if (deep > 5) return null;
            // Nome quebrado em linhas para caber num botão: procura inteiro e quebra de novo.
            if (s.Length < 48 && s.IndexOf('\n') > 0) {
                var line = s.Replace('\n', ' ');
                if (_words.TryGetValue(line, out said) || _lower.TryGetValue(line.ToLowerInvariant(), out said)) return Lines(said, s.Split('\n').Max(x => x.Length));
            }
            string loose = null;
            foreach (var p in _phrases) {
                if (s.IndexOf(p.mark, StringComparison.Ordinal) < 0 || !Fits(p, s, out var held)) continue;
                var b = new StringBuilder(p.said[0]);
                var sure = true;
                for (var i = 0; i < p.holes.Length; i++) {
                    var hole = p.holes[i] < held.Length ? held[p.holes[i]] : "";
                    var told = hole == "" || p.raw.Contains(p.holes[i]) ? hole : Find(hole, deep + 1);
                    // Um nome próprio pode ficar como está. Uma frase inteira presa na parte vaga é sinal de modelo errado.
                    if (told == null && hole.Any(char.IsLetter) && !(char.IsDigit(hole[0]) || hole[0] == '-' || hole.Length < 3) && p.weight < 6 && p.parts[0].Count(char.IsLetter) < 3) sure = false;
                    // Uma lista de frases ("a; b; c") não cabe num modelo curto como "{0} de {1}".
                    if (p.weight < 6 && hole.Contains("; ") && !p.raw.Contains(p.holes[i])) sure = false;
                    if (new[] { " · ", ". ", "\n" }.Any(x => hole.Contains(x) && !p.raw.Contains(p.holes[i])) && !_words.ContainsKey(hole)) sure = false;
                    b.Append(told ?? hole).Append(p.said[i + 1]);
                }
                if (sure) return b.ToString();
                if (p.weight >= 6 && loose == null) loose = b.ToString();
            }
            // Uma frase inteira da lista com outra coisa antes ou depois.
            foreach (var cut in new[] { "\n", ". ", " · ", ": " }) {
                // A parte conhecida mais comprida ganha.
                for (var at = s.LastIndexOf(cut, StringComparison.Ordinal); at > 0; at = s.LastIndexOf(cut, at - 1, StringComparison.Ordinal)) {
                    string left = s.Substring(0, at), right = s.Substring(at + cut.Length);
                    if (cut == ". " && _words.TryGetValue(left + ".", out said)) return said + " " + (Find(right, deep + 1) ?? right);
                    if (_words.TryGetValue(left, out said) && left.Contains(' ')) return said + cut + (Find(right, deep + 1) ?? right);
                }
                for (var at = s.IndexOf(cut, StringComparison.Ordinal); at > 0; at = s.IndexOf(cut, at + 1, StringComparison.Ordinal)) {
                    var right = s.Substring(at + cut.Length);
                    if (_words.TryGetValue(right, out said) && right.Contains(' ')) return (Find(s.Substring(0, at), deep + 1) ?? s.Substring(0, at)) + cut + said;
                }
            }
            // Várias frases juntas, cada uma na lista.
            foreach (var cut in new[] { "\n", ". ", "; ", " · ", ": ", ", ", "/" }) {
                if (s.IndexOf(cut, StringComparison.Ordinal) < 0) continue;
                var any = false;
                var all = s.Split(new[] { cut }, StringSplitOptions.None).Select(x => {
                    var one = Find(x, deep + 1);
                    any |= one != null;
                    return one ?? x;
                }).ToArray();
                // "Neon/Luz" é um caminho; só traduz quando tudo é conhecido.
                if (cut == "/" ? !all.SequenceEqual(s.Split('/')) && s.Split('/').All(x => Find(x, deep + 1) != null) : any) return string.Join(cut, all);
            }
            // "✓ Ligado", "(desligada)", "Pronto."
            int a = 0, z = s.Length;
            while (a < z && !char.IsLetter(s[a])) a++;
            while (z > a && !char.IsLetter(s[z - 1])) z--;
            if ((a > 0 || z < s.Length) && z > a && Find(s.Substring(a, z - a), deep + 1) is string core) return s.Substring(0, a) + core + s.Substring(z);
            if (_lower.TryGetValue(s.ToLowerInvariant(), out said)) return s == s.ToLowerInvariant() ? said.ToLowerInvariant() : s == s.ToUpperInvariant() ? said.ToUpperInvariant() : said;
            return loose;
        }

        /// <summary>Junta palavras em linhas que não passam da mais larga que já cabia.</summary>
        private static string Lines(string s, int wide) {
            var words = s.Replace('\n', ' ').Split(' ');
            wide = Math.Max(Math.Max(wide, 9), words.Max(x => x.Length));
            var b = new StringBuilder(words[0]);
            var on = words[0].Length;
            foreach (var w in words.Skip(1)) {
                var fits = on + 1 + w.Length <= wide;
                b.Append(fits ? ' ' : '\n').Append(w);
                on = fits ? on + 1 + w.Length : w.Length;
            }
            return b.ToString();
        }

        private static bool Fits(Phrase p, string s, out string[] held) {
            held = new string[p.parts.Length - 1];
            if (!s.StartsWith(p.parts[0], StringComparison.Ordinal)) return false;
            var at = p.parts[0].Length;
            for (var i = 1; i < p.parts.Length; i++) {
                var end = i == p.parts.Length - 1 ? s.EndsWith(p.parts[i], StringComparison.Ordinal) ? s.Length - p.parts[i].Length : -1 : s.IndexOf(p.parts[i], at, StringComparison.Ordinal);
                if (end < at) return false;
                held[i - 1] = s.Substring(at, end - at);
                at = end + p.parts[i].Length;
            }
            return true;
        }

        // Trocar com tudo aberto ----------------------------------------------------

        /// <summary>O que está na tela muda na hora, sem fechar janela nem parar o teste.</summary>
        private static void Everywhere() {
            Thumb.Redraw();
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>()) {
                if (w.GetType().Namespace?.StartsWith("GodArtz.Forge", StringComparison.Ordinal) != true) continue;
                Turn(w.rootVisualElement);
                w.titleContent.text = Other(w.titleContent.text);
                w.Repaint();
            }
            foreach (var d in Resources.FindObjectsOfTypeAll<UIDocument>()) if (d.panelSettings != null && d.rootVisualElement != null && ScreenUi.Mine(d)) Turn(d.rootVisualElement);
            foreach (var m in Resources.FindObjectsOfTypeAll<TextMesh>()) if (m.name == "Letras") m.text = English ? T(m.text) : Back.TryGetValue(m.text, out var was) ? was : m.text;
        }

        private static string Other(string s) => string.IsNullOrEmpty(s) ? s : English ? T(s) : From.TryGetValue(s, out var was) ? was : s;

        internal static void Turn(VisualElement e) {
            if (e == null || e.name == Own) return;
            if (!string.IsNullOrEmpty(e.tooltip)) e.tooltip = Other(e.tooltip);
            // O que a pessoa escreveu num campo é dela.
            if (e.ClassListContains(TextInputBaseField<string>.inputUssClassName) || e.ClassListContains("unity-base-text-field__input")) return;
            if (e is DropdownField d) { Turn(d.labelElement); d.SetValueWithoutNotify(d.value); return; }
            if (e is TextElement t && !string.IsNullOrEmpty(t.text)) { var said = Other(t.text); if (said != t.text) t.text = said; }
            for (var i = 0; i < e.hierarchy.childCount; i++) Turn(e.hierarchy[i]);
        }
    }
}
