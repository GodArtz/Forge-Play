using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Várias peças escolhidas de uma vez: mexer numa mexe em todas.</summary>
    public static partial class Thumb {
        private static ThumbPiece _selected;
        /// <summary>As outras do grupo, além da escolhida por último.</summary>
        private static readonly List<ThumbPiece> Others = new List<ThumbPiece>();

        /// <summary>A escolhida. Num grupo, a última que entrou: as outras se igualam a ela.</summary>
        public static ThumbPiece Selected { get => _selected; private set { _selected = value; Others.Clear(); } }

        /// <summary>Todas as escolhidas, na ordem das camadas.</summary>
        public static IReadOnlyList<ThumbPiece> Chosen => _selected == null ? Array.Empty<ThumbPiece>() : Others.Count == 0 ? new[] { _selected } : (IReadOnlyList<ThumbPiece>)Pieces.Where(IsChosen).ToList();
        public static bool Grouped => Others.Count > 0;
        public static bool IsChosen(ThumbPiece p) => p != null && (p == _selected || Others.Contains(p));

        /// <summary>O tamanho de cada peça na folha, contado por quem a desenha.</summary>
        internal static Func<ThumbPiece, Vector2> Measure;

        /// <summary>Junta ao grupo, ou tira dele.</summary>
        public static void Join(ThumbPiece p) {
            if (p == null) return;
            if (_selected == null) { Select(p); return; }
            if (Others.Remove(p)) { }
            else if (p == _selected) { _selected = Others.LastOrDefault(); Others.Remove(_selected); }
            else { Others.Add(_selected); _selected = p; }
            Writing = false;
            Version++;
        }

        public static void Choose(IEnumerable<ThumbPiece> all) {
            var list = all.Where(p => p != null && !p.hidden && Pieces.Contains(p)).Distinct().ToList();
            if (list.Count == Chosen.Count && list.All(IsChosen)) return;
            // Quem já mandava no grupo continua a mandar.
            var lead = list.Contains(_selected) ? _selected : list.LastOrDefault();
            Selected = lead;
            Others.AddRange(list.Where(p => p != lead));
            Writing = false;
            Version++;
        }

        /// <summary>Tudo o que está à vista. A moldura fica fora: ela é do tamanho da foto.</summary>
        public static void ChooseAll(params ThumbKind[] kinds) => Choose(Pieces.Where(p => !p.locked && (kinds.Length == 0 ? p.kind != ThumbKind.Frame : kinds.Contains(p.kind))));

        /// <summary>Quem estava escolhido, pela ordem: serve para a mesma folha lida de novo.</summary>
        private static int[] Marked() => _selected == null ? Array.Empty<int>() : new[] { _pieces.IndexOf(_selected) }.Concat(Others.Select(p => _pieces.IndexOf(p))).ToArray();

        private static void Remark(int[] at) {
            var all = at.Where(i => i >= 0 && i < _pieces.Count).Select(i => _pieces[i]).Distinct().ToList();
            Selected = at.Length > 0 && at[0] >= 0 && at[0] < _pieces.Count ? _pieces[at[0]] : null;
            if (_selected != null) Others.AddRange(all.Where(p => p != _selected));
        }

        /// <summary>Apaga as escolhidas, num passo só.</summary>
        public static void Erase() {
            var gone = Chosen.Where(p => !p.locked).ToList();
            if (gone.Count == 0) return;
            Before(null);
            foreach (var p in gone) _pieces.Remove(p);
            Selected = null;
            Writing = false;
            Changed();
            Store();
        }

        /// <summary>Uma cópia de cada, já escolhidas no lugar das primeiras.</summary>
        public static void Double() {
            var from = Chosen.ToList();
            if (from.Count == 0) return;
            if (Pieces.Count + from.Count > MaxPieces) { PlaySession.Current?.Walk?.Tell($"Cabem até {MaxPieces} peças. Apague uma para pôr outra"); return; }
            Before(null);
            var lead = from.IndexOf(_selected);
            var made = new List<ThumbPiece>();
            foreach (var old in from) {
                var p = JsonUtility.FromJson<ThumbPiece>(JsonUtility.ToJson(old));
                p.x = Mathf.Min(p.x + 60f, 1560f);
                p.y = Mathf.Min(p.y + 60f, 1160f);
                if (p.kind == ThumbKind.Text) p.id = "";
                (p.mine, p.locked, p.auto, p.put) = (true, false, false, true);
                Moved(p);
                p.stamp = ++_count;
                _pieces.Add(p);
                made.Add(p);
            }
            Selected = made[lead];
            Others.AddRange(made.Where(p => p != _selected));
            Changed();
            Store();
        }

        /// <param name="way">1 traz para a frente, -1 manda para trás. O grupo anda junto, na mesma ordem.</param>
        public static void Raise(int way) {
            var all = Chosen.ToList();
            if (all.Count == 0) return;
            if (way > 0) all.Reverse();
            // A que já está na ponta fica, e as outras do grupo se juntam a ela.
            bool Free(ThumbPiece p) { var to = _pieces.IndexOf(p) + way; return to >= 0 && to < _pieces.Count && !IsChosen(_pieces[to]) && Behind(_pieces[to]) == Behind(p); }
            if (!all.Any(Free)) return;
            Before(null);
            foreach (var p in all) {
                if (!Free(p)) continue;
                var at = _pieces.IndexOf(p);
                _pieces.RemoveAt(at);
                _pieces.Insert(at + way, p);
            }
            Changed();
            Store();
        }

        // Tamanho ---------------------------------------------------------------------------

        public const float MinSize = 0.2f, MaxSize = 4f;

        /// <summary>Quanto todas podem crescer ou encolher sem que uma pare antes das outras.</summary>
        internal static float Limit(float by, IEnumerable<float> sizes) {
            foreach (var s in sizes) by = Mathf.Clamp(by, MinSize / s, MaxSize / s);
            return by;
        }

        /// <summary>A escolhida vai para este tamanho, e o grupo cresce na mesma proporção, cada uma no seu lugar.</summary>
        private static void Resize(float to) {
            var by = Limit(to / Mathf.Max(0.01f, Scaled(_selected)), Chosen.Select(Scaled));
            if (!Mathf.Approximately(by, 1f)) Edit("Tamanho", p => p.size = Mathf.Clamp(p.size * by, MinSize, MaxSize));
        }

        /// <summary>A altura que se compara: num texto de várias linhas, a de uma.</summary>
        private static float High(ThumbPiece p) {
            var h = Measure?.Invoke(p).y ?? 0f;
            return p.kind == ThumbKind.Text ? h / (1 + p.text.Count(c => c == '\n')) : h;
        }

        /// <summary>Todas com a altura da escolhida por último.</summary>
        public static void SameSize() {
            if (!Grouped || Measure == null) return;
            var high = High(_selected);
            var to = Chosen.Where(p => p != _selected && p.kind != ThumbKind.Frame && !p.locked).ToDictionary(p => p, High);
            if (high < 1f || to.Count == 0 || to.Values.Any(h => h < 1f)) return;
            Before(null);
            foreach (var t in to) {
                if (t.Key.face > 0) t.Key.stick.size = Mathf.Clamp(t.Key.stick.size * high / t.Value, MinSize, MaxSize);
                else t.Key.size = Mathf.Clamp(t.Key.size * high / t.Value, MinSize, MaxSize);
                Mine_(t.Key);
                t.Key.stamp = ++_count;
            }
            Changed();
            Store();
        }

        // Lugar -----------------------------------------------------------------------------

        /// <summary>O retângulo reto que cerca a peça, já girada.</summary>
        internal static Rect Around(ThumbPiece p) {
            var s = Measure?.Invoke(p) ?? Vector2.zero;
            float a = p.turn * Mathf.Deg2Rad, c = Mathf.Abs(Mathf.Cos(a)), d = Mathf.Abs(Mathf.Sin(a));
            var box = new Vector2(s.x * c + s.y * d, s.x * d + s.y * c);
            return new Rect(new Vector2(p.x, p.y) - box * 0.5f, box);
        }

        internal static Rect Around(IEnumerable<ThumbPiece> all) {
            var r = all.Select(Around).ToList();
            return r.Count == 0 ? default : Rect.MinMaxRect(r.Min(q => q.xMin), r.Min(q => q.yMin), r.Max(q => q.xMax), r.Max(q => q.yMax));
        }

        public static readonly (string name, string tip)[] Sides = {
            ("Esquerda", "Encosta as beiradas da esquerda"), ("Centro", "Uma em cima da outra, pelo meio"), ("Direita", "Encosta as beiradas da direita"),
            ("Topo", "Encosta por cima"), ("Meio", "Lado a lado, pelo meio"), ("Base", "Encosta por baixo")
        };

        /// <summary>Alinha as escolhidas entre si. Uma só se alinha com a margem segura da foto.</summary>
        public static void Align(int side) {
            var all = Chosen.Where(p => p.kind != ThumbKind.Frame && !p.locked).ToList();
            if (all.Count == 0 || Measure == null) return;
            var to = all.Count > 1 ? Around(all) : new Rect(96f, 72f, 1408f, 1056f);
            Before(null);
            foreach (var p in all) {
                var r = Around(p);
                if (side == 0) p.x += to.xMin - r.xMin;
                else if (side == 1) p.x += to.center.x - r.center.x;
                else if (side == 2) p.x += to.xMax - r.xMax;
                else if (side == 3) p.y += to.yMin - r.yMin;
                else if (side == 4) p.y += to.center.y - r.center.y;
                else p.y += to.yMax - r.yMax;
                Moved(p);
                Mine_(p);
            }
            Changed();
            Store();
        }

        /// <summary>O mesmo vão entre uma e outra. As das pontas ficam onde estão.</summary>
        public static void Spread(bool down) {
            float Low(Rect r) => down ? r.yMin : r.xMin;
            float Long(Rect r) => down ? r.height : r.width;
            var all = Chosen.Where(p => p.kind != ThumbKind.Frame && !p.locked).Select(p => (p, r: Around(p))).OrderBy(q => down ? q.r.center.y : q.r.center.x).ToList();
            if (all.Count < 3 || Measure == null) return;
            Before(null);
            var last = all[all.Count - 1].r;
            var gap = (Low(last) + Long(last) - Low(all[0].r) - all.Sum(q => Long(q.r))) / (all.Count - 1);
            var at = Low(all[0].r);
            foreach (var (p, r) in all) {
                if (down) p.y += at - Low(r); else p.x += at - Low(r);
                Moved(p);
                Mine_(p);
                at += Long(r) + gap;
            }
            Changed();
            Store();
        }

        /// <summary>Anda com todas. As setas do teclado usam isto.</summary>
        public static void Shift(Vector2 by) => Edit("setas", p => { p.x = Mathf.Clamp(p.x + by.x, 0f, 1600f); p.y = Mathf.Clamp(p.y + by.y, 0f, 1200f); }, false);

        public static void Middle() {
            if (!Grouped || Measure == null) {
                // Presa num rosto, o meio é o dele.
                Edit(null, p => { if (p.face > 0) p.stick.u = 0f; else p.x = 800f; p.turn = 0f; }, false);
                return;
            }
            var by = 800f - Around(Chosen).center.x;
            Edit(null, p => p.x += by, false);
        }
    }
}
