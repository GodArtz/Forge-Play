using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Procura espaço livre em volta do corpo. O que foi desenhado junto anda junto: o nome leva a faixa e o fumê dele.
    /// Primeiro tenta o lugar do modelo, depois o mesmo conjunto espelhado, e só então um desvio pequeno ou menor.
    /// </summary>
    internal static class ThumbSpace {
        private const float W = ThumbArt.Wide, H = ThumbArt.High, Edge = 90f;
        /// <summary>Até aqui a peça pode ficar em cima do corpo: as pernas, e um pedaço do tronco.</summary>
        private const float Fine = 0.45f;

        private sealed class Block {
            public List<ThumbPiece> all = new List<ThumbPiece>();
            /// <summary>Enche a foto de lado a lado: só sobe e desce.</summary>
            public bool broad;
            public bool still, moved;
            public Rect box;
            public List<(ThumbPiece piece, Rect box)> now = new List<(ThumbPiece, Rect)>();
        }

        private static bool Fade(ThumbPiece p) => p.kind == ThumbKind.Band && p.style >= 3 && p.style <= 6;
        private static bool Says(ThumbPiece p) => p.kind == ThumbKind.Text || p.kind == ThumbKind.Badge;
        private static bool Holds(ThumbPiece p) => p.kind == ThumbKind.Band && !Fade(p) || p.kind == ThumbKind.Shape || p.kind == ThumbKind.Mark && p.style != 9;
        private static bool Whole(ThumbPiece p) => p.kind == ThumbKind.Frame || p.kind == ThumbKind.Mark && p.style == 9;

        /// <summary>Um desenho que sai pela beirada da foto, como as nuvens do rodapé, é cenário: fica, e pode ter coisa em cima.</summary>
        private static bool Scenery(ThumbPiece p) {
            if (p.kind != ThumbKind.Sticker && p.kind != ThumbKind.Shape && p.kind != ThumbKind.Mark) return false;
            var r = Around(p);
            return r.xMin < -10f || r.yMin < -10f || r.xMax > W + 10f || r.yMax > H + 10f;
        }

        /// <summary>O tamanho antes de a peça existir na página.</summary>
        internal static Vector2 SizeOf(ThumbPiece p) {
            if (p.kind == ThumbKind.Badge) return Thumb.BadgeSize(p);
            if (p.kind != ThumbKind.Text) return Vector2.Scale(ThumbArt.SizeOf(p) * p.size, new Vector2(p.wide, p.tall));
            ThumbView.Caps(p, out var top, out var foot);
            return new Vector2(ThumbView.Wide(p), (foot - top) * 1.15f + p.text.Count(c => c == '\n') * ThumbView.FontSize * p.size * p.line * 1.2f);
        }

        private static Rect Around(ThumbPiece p) {
            var s = SizeOf(p);
            float a = p.turn * Mathf.Deg2Rad, c = Mathf.Abs(Mathf.Cos(a)), d = Mathf.Abs(Mathf.Sin(a));
            var box = new Vector2(s.x * c + s.y * d, s.x * d + s.y * c);
            return new Rect(new Vector2(p.x, p.y) - box * 0.5f, box);
        }

        private static Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f);
        private static Rect Join(IEnumerable<Rect> all) { var l = all.ToList(); return Rect.MinMaxRect(l.Min(r => r.xMin), l.Min(r => r.yMin), l.Max(r => r.xMax), l.Max(r => r.yMax)); }
        private static float Shared(Rect a, Rect b) => Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));

        /// <summary>Para onde vai cada peça que segue a pose. Sem ninguém na foto, para o lugar do modelo.</summary>
        public static List<(ThumbPiece piece, ThumbHome goal)> Solve(IReadOnlyList<ThumbPiece> pieces, PopSpots[] who) {
            var free = pieces.Where(p => p.auto && !p.locked && !p.hidden).ToList();
            var at = free.ToDictionary(p => p, p => { var q = p.Copy(); p.home.Give(q); return q; });
            if (who.Length > 0) {
                Pops(free, at, who);
                Around(pieces, free.Where(p => p.pop == "" && !Whole(p) && !Scenery(at[p])).ToList(), at, who);
            }
            return free.Select(p => (p, ThumbHome.Of(at[p]))).ToList();
        }

        /// <summary>As molduras do 3D interativo vão de novo até a mão, a cabeça e os pés.</summary>
        private static void Pops(List<ThumbPiece> free, Dictionary<ThumbPiece, ThumbPiece> at, PopSpots[] who) {
            foreach (var g in free.Where(p => p.pop != "").GroupBy(p => p.pop.Split(':')[0])) {
                if (!(ThumbPops.Named(g.Key) is { } pop)) continue;
                var parts = pop.build().ToArray();
                foreach (var p in g) if (int.TryParse(p.pop.Split(':')[1], out var i) && i < parts.Length) parts[i] = at[p];
                pop.Fit(parts, who);
            }
        }

        private static void Around(IReadOnlyList<ThumbPiece> pieces, List<ThumbPiece> free, Dictionary<ThumbPiece, ThumbPiece> at, PopSpots[] who) {
            if (free.Count == 0) return;
            var frame = pieces.FirstOrDefault(p => p.kind == ThumbKind.Frame && !p.hidden);
            // A borda larga da Instantânea é onde o nome dela mora.
            var low = frame != null && frame.style == 4 ? H - 50f * 3.4f * frame.thick : H;
            var blocks = Blocks(free.Select(p => at[p]).ToList(), low);
            var fixedOnes = pieces.Where(p => !p.hidden && p.face <= 0 && !free.Contains(p) && !Whole(p) && !Fade(p) && !Scenery(at.TryGetValue(p, out var k) ? k : p)).Select(p => Around(at.TryGetValue(p, out var q) ? q : p)).ToList();
            var body = who.SelectMany(s => s.limbs).ToArray();
            foreach (var b in blocks.OrderBy(b => b.still ? 0 : 1).ThenBy(b => b.all.Any(p => p.id == "nome") ? 0 : b.all.Any(p => p.kind == ThumbKind.Text) ? 1 : b.all.Any(p => p.kind == ThumbKind.Badge) ? 2 : 3)) {
                b.now = Solid(b.all);
                if (!b.still) Place(b, blocks, fixedOnes, body, low);
            }
        }

        private static List<(ThumbPiece, Rect)> Solid(IEnumerable<ThumbPiece> all) => all.Where(p => !Fade(p)).Select(p => (p, Around(p))).ToList();

        /// <summary>O que foi desenhado junto.</summary>
        private static List<Block> Blocks(List<ThumbPiece> all, float low) {
            var of = Enumerable.Range(0, all.Count).ToArray();
            int Root(int i) { while (of[i] != i) i = of[i]; return i; }
            var box = all.Select(Around).ToArray();
            bool Together(ThumbPiece a, Rect ra, ThumbPiece b, Rect rb) {
                var at = new Vector2(b.x, b.y);
                if (a.kind == ThumbKind.Badge && b.kind == ThumbKind.Badge) return true;
                if (Fade(a)) return Says(b) && (a.style == 3 ? b.y > 700f : a.style == 4 ? b.y < 480f : a.style == 5 ? b.x < 560f : b.x > 1040f);
                if (Holds(a) && !Fade(b)) return Grow(ra, 20f).Contains(at) || Says(b) && Grow(rb, 70f).Contains(new Vector2(a.x, a.y));
                return a.kind == ThumbKind.Text && b.kind == ThumbKind.Text && Grow(ra, 30f).Overlaps(rb);
            }
            for (var i = 0; i < all.Count; i++) for (var j = 0; j < all.Count; j++) if (i != j && Root(i) != Root(j) && Together(all[i], box[i], all[j], box[j])) of[Root(j)] = Root(i);
            return Enumerable.Range(0, all.Count).GroupBy(Root).Select(g => {
                var b = new Block { all = g.Select(i => all[i]).ToList() };
                var solid = g.Where(i => !Fade(all[i])).Select(i => box[i]).ToList();
                b.box = solid.Count > 0 ? Join(solid) : default;
                b.broad = b.box.width > 1420f;
                b.still = solid.Count == 0 || b.box.height > 1000f || b.all.Any(p => Says(p) && p.y > low);
                return b;
            }).ToList();
        }

        // Um lugar ------------------------------------------------------------------------------

        private readonly struct Way { public readonly bool across, over; public readonly float x, y, size; public Way(bool across, bool over, float x, float y, float size) => (this.across, this.over, this.x, this.y, this.size) = (across, over, x, y, size); }

        private static readonly float[] Aside = { 0f, 90f, -90f, 180f, -180f, 280f, -280f, 400f, -400f, 520f, -520f }, Up = { 0f, 80f, -80f, 170f, -170f, 280f, -280f }, Less = { 1f, 0.86f, 0.74f };

        private static void Place(Block b, List<Block> blocks, List<Rect> put, PopLimb[] body, float low) {
            var home = b.all.Select(p => p.Copy()).ToList();
            float Cost(List<ThumbPiece> at, bool moved) {
                var boxes = Solid(at);
                var most = 0f;
                foreach (var (p, r) in boxes) most = Mathf.Max(most, Cover(p, body) * (Says(p) ? 1f : b.all.Any(Says) ? 0.5f : 0.8f) * (p.over != 0 ? 0.5f : 1f));
                var on = 0f;
                foreach (var (p, r) in boxes) {
                    var area = Mathf.Max(1f, r.width * r.height);
                    foreach (var q in put) on += Shared(r, q) / Mathf.Min(area, Mathf.Max(1f, q.width * q.height));
                    // O que o modelo já desenhou um em cima do outro continua valendo no lugar de origem.
                    foreach (var o in blocks) if (o != b && (moved || o.moved)) foreach (var (_, q) in o.now) on += Shared(r, q) / Mathf.Min(area, Mathf.Max(1f, q.width * q.height));
                }
                return most + on * 2f;
            }
            // Quem estava no meio fica no meio ou vai mesmo para um lado.
            var centered = Mathf.Abs(b.box.center.x - W * 0.5f) < 40f;
            var best = Cost(home, false);
            if (best <= Fine) return;
            List<ThumbPiece> pick = null;
            foreach (var across in b.broad ? new[] { false } : new[] { false, true })
                foreach (var over in new[] { false, true })
                    foreach (var size in Less)
                        foreach (var y in Up)
                            foreach (var x in b.broad ? new[] { 0f } : Aside) {
                                var w = new Way(across, over, x, y, size);
                                var pay = (across ? 0.06f : 0f) + (over ? 0.06f : 0f) + (1f - size) * 0.6f + (centered && x != 0f && Mathf.Abs(x) < 250f ? 0.08f : 0f) + (x != 0f || y != 0f ? 0.04f + new Vector2(x, y).magnitude / W * 0.9f : 0f);
                                if (pay >= best) continue;
                                var at = Go(home, b.box.center, w);
                                var box = Join(Solid(at).Select(s => s.Item2));
                                if (!b.broad && (box.xMin < Mathf.Min(Edge, b.box.xMin) || box.xMax > Mathf.Max(W - Edge, b.box.xMax))) continue;
                                if (box.yMin < Mathf.Min(Edge, H - b.box.yMax) - 1f && box.yMin < Mathf.Min(Edge, b.box.yMin) - 1f || box.yMax > Mathf.Max(low - Edge, over ? H - b.box.yMin : b.box.yMax) + 1f) continue;
                                var cost = Cost(at, true) + pay;
                                if (cost < best - 0.02f) (best, pick) = (cost, at);
                            }
            if (pick == null) return;
            for (var i = 0; i < pick.Count; i++) ThumbHome.Of(pick[i]).Give(b.all[i]);
            b.moved = true;
            b.now = Solid(b.all);
        }

        /// <summary>O conjunto espelhado, desviado e encolhido em volta do meio dele. O fumê só troca de lado.</summary>
        private static List<ThumbPiece> Go(List<ThumbPiece> home, Vector2 mid, Way w) {
            var to = new Vector2(w.across ? W - mid.x : mid.x, w.over ? H - mid.y : mid.y) + new Vector2(w.x, w.y);
            return home.Select(h => {
                var p = h.Copy();
                if (Fade(p)) {
                    if (w.over && p.style <= 4) (p.style, p.y) = (7 - p.style, H - p.y);
                    if (w.across && p.style >= 5) (p.style, p.x) = (11 - p.style, W - p.x);
                    return p;
                }
                var off = new Vector2(p.x, p.y) - mid;
                // De cima para baixo a ordem das linhas fica: o nome continua por cima da linha dele.
                if (w.across) off.x = -off.x;
                if (w.over && !home.Any(Says)) off.y = -off.y;
                (p.x, p.y) = (to.x + off.x * w.size, to.y + off.y * w.size);
                p.size = Mathf.Max(Thumb.MinSize, p.size * w.size);
                if (w.across != w.over) p.turn = -p.turn;
                if (w.across && !Says(p)) p.flip = !p.flip;
                return p;
            }).ToList();
        }

        /// <summary>Quanto do corpo há debaixo da peça: 0 é nada; o rosto pesa mais que a mão, e ela mais que as pernas.</summary>
        private static float Cover(ThumbPiece p, PopLimb[] body) {
            const int across = 14, down = 4;
            var s = SizeOf(p);
            var turn = Quaternion.Euler(0f, 0f, p.turn);
            var sum = 0f;
            for (var i = 0; i < across; i++) for (var j = 0; j < down; j++) {
                var at = new Vector2(p.x, p.y) + (Vector2)(turn * new Vector3(((i + 0.5f) / across - 0.5f) * s.x, ((j + 0.5f) / down - 0.5f) * s.y));
                var most = 0f;
                foreach (var l in body) if (l.weight > most && l.Has(at)) most = l.weight;
                sum += most;
            }
            return sum / (across * down);
        }
    }

    /// <summary>Uma parte do corpo na foto: um traço grosso de um ponto a outro.</summary>
    internal readonly struct PopLimb {
        public readonly Vector2 a, b;
        public readonly float round, weight;
        public PopLimb(Vector2 a, Vector2 b, float round, float weight) => (this.a, this.b, this.round, this.weight) = (a, b, round, weight);
        public bool Has(Vector2 p) {
            var way = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, way) / Mathf.Max(1f, way.sqrMagnitude));
            return (p - a - way * t).sqrMagnitude < round * round;
        }
    }
}
