using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Um trecho do texto com cor, letra ou tamanho só dele.</summary>
    [Serializable]
    public sealed class ThumbSpan {
        public int from, count;
        public bool inked;
        public Color ink = Color.white;
        /// <summary>-1: a letra do texto todo.</summary>
        public int font = -1;
        /// <summary>Em relação ao resto do texto.</summary>
        public float size = 1f;

        internal bool Plain => !inked && font < 0 && Mathf.Abs(size - 1f) < 1e-3f;
        internal bool Same(ThumbSpan o) => inked == o.inked && (!inked || ink == o.ink) && font == o.font && Mathf.Abs(size - o.size) < 1e-3f;
        internal ThumbSpan Copy() => (ThumbSpan)MemberwiseClone();
    }

    /// <summary>A escrita: mudar o texto sem perder as cores dos trechos, e mudar só um trecho.</summary>
    public static partial class Thumb {
        public const int MaxText = 300;
        public static readonly string[] Aligns = { "Ao centro", "À esquerda", "À direita" };

        public static bool Worded(ThumbPiece p) => p != null && (p.kind == ThumbKind.Text || p.kind == ThumbKind.Badge);

        /// <summary>O jeito de cada letra.</summary>
        internal static ThumbSpan[] Spread(ThumbPiece p) {
            var plain = new ThumbSpan();
            var all = Enumerable.Repeat(plain, p.text.Length).ToArray();
            foreach (var s in p.spans) for (var i = Mathf.Max(0, s.from); i < s.from + s.count && i < all.Length; i++) all[i] = s;
            return all;
        }

        private static List<ThumbSpan> Gather(ThumbSpan[] all) {
            var made = new List<ThumbSpan>();
            for (var i = 0; i < all.Length; i++) {
                if (all[i].Plain) continue;
                var last = made.Count > 0 ? made[made.Count - 1] : null;
                if (last != null && last.from + last.count == i && last.Same(all[i])) { last.count++; continue; }
                var s = all[i].Copy();
                (s.from, s.count) = (i, 1);
                made.Add(s);
            }
            return made;
        }

        /// <summary>O texto novo. O que não mudou guarda o seu jeito, e o que entrou no meio segue a letra de antes.</summary>
        public static void Say(string text) {
            if (_selected == null) return;
            text = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
            if (_selected.kind == ThumbKind.Badge) text = text.Replace('\n', ' ');
            if (text.Length > MaxText) text = text.Substring(0, MaxText);
            Edit("texto", p => {
                if (p.spans.Count > 0) {
                    var old = Spread(p);
                    int head = 0, tail = 0, most = Mathf.Min(old.Length, text.Length);
                    while (head < most && p.text[head] == text[head]) head++;
                    while (tail < most - head && p.text[old.Length - 1 - tail] == text[text.Length - 1 - tail]) tail++;
                    var plain = new ThumbSpan();
                    // Trocar um trecho inteiro por outra palavra mantém a cor dele.
                    var mid = head < old.Length - tail ? old[head] : head > 0 ? old[head - 1] : plain;
                    p.spans = Gather(Enumerable.Range(0, text.Length).Select(i => i < head ? old[i] : i >= text.Length - tail ? old[old.Length - (text.Length - i)] : mid).ToArray());
                }
                p.text = text;
            }, true, _selected);
        }

        /// <summary>Muda só as letras de from até to, sem contar a última.</summary>
        public static void Mark(int from, int to, string what, Action<ThumbSpan> change) {
            var p = _selected;
            if (!Worded(p)) return;
            (from, to) = (Mathf.Clamp(from, 0, p.text.Length), Mathf.Clamp(to, 0, p.text.Length));
            if (from >= to) return;
            Edit("trecho " + what, q => {
                var all = Spread(q);
                for (var i = from; i < to; i++) { all[i] = all[i].Copy(); change(all[i]); }
                q.spans = Gather(all);
            }, true, p);
        }

        /// <summary>O jeito da primeira letra do trecho.</summary>
        public static ThumbSpan SpanAt(int from) => _selected != null && from >= 0 && from < _selected.text.Length ? Spread(_selected)[from] : new ThumbSpan();

        /// <summary>A cor que as letras têm: nos selos é a segunda, a mesma do ícone.</summary>
        internal static int LetterInk(ThumbPiece p) => p.kind == ThumbKind.Badge ? 1 : 0;
        public static Color ColorAt(int from) => SpanAt(from) is { inked: true } s ? s.ink : InkOf(_selected, LetterInk(_selected));
        internal static int FontOf(ThumbPiece p) => p.kind == ThumbKind.Badge ? p.font < 0 ? 2 : p.font : p.style;

        /// <summary>O texto todo volta a ter um jeito só.</summary>
        private static void Even(ThumbPiece p, Action<ThumbSpan> change) {
            if (p.spans.Count == 0) return;
            foreach (var s in p.spans) change(s);
            p.spans = Gather(Spread(p));
        }

        public static void Font(int k) => Edit(null, p => {
            if (p.kind == ThumbKind.Text) p.style = k; else if (p.kind == ThumbKind.Badge) p.font = k; else return;
            Even(p, s => s.font = -1);
        });

        public static void AlignText(int k) => Edit(null, p => { if (p.kind == ThumbKind.Text) p.align = k; });

        /// <summary>Onde começa e acaba cada palavra.</summary>
        internal static List<(int from, int to)> Words(string text) {
            var all = new List<(int, int)>();
            for (var i = 0; i < text.Length;) {
                if (char.IsWhiteSpace(text[i])) { i++; continue; }
                var from = i;
                while (i < text.Length && !char.IsWhiteSpace(text[i])) i++;
                all.Add((from, i));
            }
            return all;
        }
    }
}
