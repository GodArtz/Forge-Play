using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Pinta as peças numa imagem transparente, que fica por cima da foto ao vivo e entra na foto gravada no tamanho dela.
    /// Só trabalha quando algo muda: parada, a imagem pronta não custa nada.
    /// </summary>
    internal sealed class ThumbSheet : IDisposable {
        // Fora do Play a página é desenhada na hora: não há quadros a esperar.
        private static int Settle => Application.isPlaying ? 4 : 3;
        private const float Safe = 0.06f, Snap = 14f;
        public enum Grip { None, Body, Size, Turn, Erase }

        private readonly ScreenUi _ui;
        private readonly RenderTexture _shown;
        /// <summary>Um pedaço para cada grupo de peças que o corpo cobre do mesmo jeito, um embaixo do outro. Quase sempre é um só.</summary>
        private RenderTexture _sheet;
        /// <summary>A folha como ficou pronta, com mais de um grupo: no Play a outra é limpa a cada quadro. Vazia quando há um só.</summary>
        private RenderTexture _saved;
        private const int Wide = 1200, High = 900, MostRuns = 4;
        private readonly List<(int want, VisualElement layer)> _runs = new List<(int, VisualElement)>();
        private BodyOver _masks;
        private readonly Material _over;
        private readonly VisualElement _aids, _guides, _box, _middleX, _middleY;
        private readonly Dictionary<ThumbPiece, (VisualElement view, int stamp)> _views = new Dictionary<ThumbPiece, (VisualElement, int)>();
        private RenderTexture _big;
        private int _version = -1, _fresh, _calm;
        private ThumbPiece _held;
        /// <summary>Uma peça está sendo arrastada.</summary>
        internal bool Holding => _held != null;
        private Grip _grip;
        private Vector2 _from, _was;
        /// <summary>Como estava cada uma das escolhidas quando o arrasto começou.</summary>
        private readonly List<(ThumbPiece piece, Vector2 at, float size, float turn)> _start = new List<(ThumbPiece, Vector2, float, float)>();
        private readonly List<VisualElement> _marks = new List<VisualElement>();
        private int _take;
        private bool _moved;

        /// <summary>A imagem pronta, com a cor multiplicada pela transparência.</summary>
        public Texture Image => _shown;
        /// <summary>Quantas vezes a imagem foi refeita. Serve para conferir que parada ela não trabalha.</summary>
        internal int Drawn { get; private set; }

        public ThumbSheet(Transform parent) {
            _sheet = Paper(1);
            _shown = new RenderTexture(Wide, High, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Forge thumbnail", useMipMap = true, autoGenerateMips = true };
            _over = new Material(Shader.Find("Hidden/GodArtz/Forge/ThumbLay"));
            foreach (var o in new Object[] { _shown, _over }) Gone.Hold(o);
            _ui = new ScreenUi(parent, 0, ThumbArt.High, ThumbArt.Wide);
            _ui.Root.visible = false;
            _runs.Add((0, Layer(0)));
            _aids = WallPage.Area(_ui.Root, 0f, 0f, ThumbArt.Wide, ThumbArt.High, Color.clear);
            _guides = WallPage.Area(_aids, 0f, 0f, ThumbArt.Wide, ThumbArt.High, Color.clear);
            _guides.generateVisualContent += Lines;
            // Cada linha diz o que é, sem ninguém precisar adivinhar.
            WallPage.Line(_guides, "Margem segura para o texto", 26f, ThumbArt.Wide * Safe + 10f, ThumbArt.High * (1f - Safe) - 42f, 420f, 34f).style.color = Green;
            WallPage.Line(_guides, "Corte quadrado", 26f, (ThumbArt.Wide - ThumbArt.High) * 0.5f + 10f, 10f, 420f, 34f).style.color = Yellow;
            _middleX = WallPage.Area(_aids, 799f, 0f, 2f, ThumbArt.High, WallPage.Red);
            _middleY = WallPage.Area(_aids, 0f, 599f, ThumbArt.Wide, 2f, WallPage.Red);
            _box = WallPage.Area(_aids, 0f, 0f, 10f, 10f, Color.clear);
            _box.generateVisualContent += Handles;
        }

        private static void Free(RenderTexture t) {
            if (t == null) return;
            t.Release();
            Gone.Drop(t);
        }

        private static RenderTexture Paper(int runs, int depth = 24) {
            var t = new RenderTexture(Wide, High * runs, depth, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Forge thumbnail (página)" };
            Gone.Hold(t);
            return t;
        }

        private VisualElement Layer(int at) {
            var e = WallPage.Area(_ui.Root, 0f, at * ThumbArt.High, ThumbArt.Wide, ThumbArt.High, Color.clear);
            // Uma peça que sai da folha não pode aparecer no pedaço de baixo.
            e.style.overflow = Overflow.Hidden;
            return e;
        }

        /// <summary>As peças em grupos seguidos, da de trás para a da frente. O último é sempre o que fica por cima de tudo.</summary>
        private static List<(int want, List<ThumbPiece> pieces)> Split() {
            var all = new List<(int want, List<ThumbPiece> pieces)>();
            foreach (var p in Thumb.Pieces) {
                var want = p.hidden && all.Count > 0 ? all[all.Count - 1].want : p.over;
                var at = all.Count > 0 && all[all.Count - 1].want == want ? all.Count - 1 : -1;
                // Muitas trocas seguidas: entra no grupo igual que já existe, ou no de cima.
                if (at < 0 && all.Count >= MostRuns - 1) at = want == 0 && all.Count < MostRuns ? -1 : Mathf.Max(all.FindLastIndex(r => r.want == want), 0);
                if (at < 0) { all.Add((want, new List<ThumbPiece>())); at = all.Count - 1; }
                all[at].pieces.Add(p);
            }
            if (all.Count == 0 || all[all.Count - 1].want != 0) all.Add((0, new List<ThumbPiece>()));
            return all;
        }

        /// <summary>O que a foto precisa medir do corpo para estas peças.</summary>
        public static IEnumerable<int> Wants => Thumb.On ? Thumb.Pieces.Where(p => p.over != 0 && !p.hidden).Select(p => p.over).Distinct() : Enumerable.Empty<int>();

        /// <summary>As imagens só ocupam memória depois que alguém usa o editor.</summary>
        public bool Awake { get; private set; }

        private static void Clear(RenderTexture to) {
            var active = RenderTexture.active;
            RenderTexture.active = to;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = active;
        }

        private static readonly Color Green = new Color(0.3f, 1f, 0.45f, 0.9f), Yellow = new Color(1f, 0.85f, 0.2f, 0.75f);

        private static void Lines(MeshGenerationContext to) {
            var p = to.painter2D;
            void Dashes(Rect r, Color c) {
                p.strokeColor = c;
                p.lineWidth = 3f;
                var corners = new[] { r.min, new Vector2(r.xMax, r.yMin), r.max, new Vector2(r.xMin, r.yMax), r.min };
                p.BeginPath();
                for (var i = 0; i < 4; i++) {
                    Vector2 a = corners[i], way = (corners[i + 1] - a).normalized;
                    for (var d = 0f; d < (corners[i + 1] - a).magnitude; d += 34f) { p.MoveTo(a + way * d); p.LineTo(a + way * Mathf.Min(d + 20f, (corners[i + 1] - a).magnitude)); }
                }
                p.Stroke();
            }
            Dashes(new Rect(ThumbArt.Wide * Safe, ThumbArt.High * Safe, ThumbArt.Wide * (1f - Safe * 2f), ThumbArt.High * (1f - Safe * 2f)), Green);
            // Onde a imagem é mostrada quadrada, só o meio dela aparece.
            Dashes(new Rect((ThumbArt.Wide - ThumbArt.High) * 0.5f, 3f, ThumbArt.High, ThumbArt.High - 6f), Yellow);
        }

        private void Handles(MeshGenerationContext to) {
            var p = to.painter2D;
            var r = _box.contentRect;
            p.strokeColor = WallPage.Red;
            p.lineWidth = 5f;
            p.BeginPath();
            p.MoveTo(r.min); p.LineTo(new Vector2(r.xMax, r.yMin)); p.LineTo(r.max); p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Stroke();
            var x = EraseAt(r);
            p.fillColor = WallPage.Red;
            p.BeginPath();
            p.Arc(x, 30f, 0f, 360f);
            p.Fill();
            p.strokeColor = Color.white;
            p.lineWidth = 7f;
            foreach (var way in new[] { new Vector2(12f, 12f), new Vector2(12f, -12f) }) { p.BeginPath(); p.MoveTo(x - way); p.LineTo(x + way); p.Stroke(); }
            p.strokeColor = WallPage.Red;
            p.lineWidth = 5f;
            foreach (var at in new[] { SizeAt(r), TurnAt(r) }) {
                p.fillColor = Color.white;
                p.BeginPath();
                p.Arc(at, 20f, 0f, 360f);
                p.Fill();
                p.BeginPath();
                p.Arc(at, 20f, 0f, 360f);
                p.Stroke();
            }
        }

        private static Vector2 SizeAt(Rect r) => new Vector2(Mathf.Min(r.xMax, 1540f), Mathf.Min(r.yMax, 1140f));
        /// <summary>O quadro com as bolinhas: a peça escolhida com o giro dela, ou o que cerca o grupo, reto.</summary>
        private (Vector2 at, Vector2 size, float turn) Hold() {
            if (!Thumb.Grouped) { var p = Thumb.Selected; return (new Vector2(p.x, p.y), SizeOf(p), p.turn); }
            var r = Thumb.Around(Thumb.Chosen);
            return (r.center, r.size, 0f);
        }

        /// <summary>Acima da peça; na que encosta no alto da foto, dentro dela.</summary>
        private Vector2 TurnAt(Rect r) => new Vector2(r.center.x, Thumb.Selected != null && Hold().at.y - r.height * 0.5f < 80f ? r.yMin + 60f : r.yMin - 56f);

        private static readonly Vector2 Sheet = new Vector2(ThumbArt.Wide, ThumbArt.High);
        /// <summary>O X fica fora do canto de cima. Se ali já não é foto, passa para outro canto ou para a beirada.</summary>
        private Vector2 EraseAt(Rect r) {
            if (Thumb.Selected == null) return r.min;
            var (o, _, turn) = Hold();
            foreach (var q in new[] { new Vector2(r.xMax + 30f, r.yMin - 30f), new Vector2(r.xMin - 30f, r.yMin - 30f), new Vector2(r.xMin - 30f, r.yMax + 30f) }) {
                Vector2 at = o + (Vector2)(Quaternion.Euler(0f, 0f, turn) * (q - r.center));
                if (at.x > 34f && at.y > 34f && at.x < Sheet.x - 34f && at.y < Sheet.y - 34f) return q;
            }
            // Num canto da foto nenhum dos três aparece: vai para a beirada mais perto do primeiro.
            var to = o + (Vector2)(Quaternion.Euler(0f, 0f, turn) * (new Vector2(r.xMax, r.yMin) - r.center));
            to = new Vector2(Mathf.Clamp(to.x, 40f, Sheet.x - 40f), Mathf.Clamp(to.y, 40f, Sheet.y - 40f));
            return (Vector2)(Quaternion.Euler(0f, 0f, -turn) * (to - o)) + r.center;
        }

        // Quadro ---------------------------------------------------------------------------

        public void Tick() {
            if (!Awake) {
                Awake = true;
                Thumb.Measure = SizeOf;
                _ui.Target = _sheet;
                Clear(_shown);
            }
            // Mudar a escala leva alguns quadros: cada ajuste conta de novo.
            var width = _ui.Width;
            _ui.Tick();
            var fits = _ui.Ready && Mathf.Abs(width - ThumbArt.Wide) < 8f;
            if (_version != Thumb.Sight) {
                _version = Thumb.Sight;
                Build();
                _fresh = Settle;
                _calm = 0;
            }
            if (!fits) { _fresh = Mathf.Max(_fresh, Settle); _calm = 0; }
            else _calm++;
            if (_big != null) return;
            if (_fresh > 0) {
                _ui.Root.visible = true;
                Aids();
                if (!fits) return;
                Keep();
                Drawn++;
                if (--_fresh == 0) {
                    _ui.Root.visible = false;
                    if (_held == null && !Thumb.Writing) Thumb.Store();
                }
            }
        }

        /// <summary>A foto mediu o corpo de novo: a imagem da tela do estúdio acompanha.</summary>
        public void Cover(BodyOver masks) {
            _masks = masks;
            if (Awake && _big == null && _fresh == 0 && _runs.Count > 1) Flat();
        }

        /// <summary>A folha foi desenhada: guarda e mostra.</summary>
        private void Keep() {
            if (_runs.Count == 1) { Graphics.Blit(_sheet, _shown); return; }
            Graphics.Blit(_sheet, _saved);
            Flat();
        }

        /// <summary>Todos os grupos numa imagem só, cada um com o corpo por cima.</summary>
        private void Flat() {
            Clear(_shown);
            for (var i = 0; i < _runs.Count; i++) {
                var t = Tile(_saved, i, false);
                _over.SetTexture(MaskTex, _masks?.Of(_runs[i].want) is { } m ? m : (Texture)Texture2D.blackTexture);
                Graphics.Blit(t, _shown, _over, 2);
                RenderTexture.ReleaseTemporary(t);
            }
        }

        private static readonly int MaskTex = Shader.PropertyToID("_Mask"), PhotoTex = Shader.PropertyToID("_Photo"), TileAt = Shader.PropertyToID("_Tile");

        /// <summary>O pedaço de um grupo, do tamanho da folha.</summary>
        private RenderTexture Tile(RenderTexture from, int at, bool mips) {
            var n = _runs.Count;
            var t = RenderTexture.GetTemporary(new RenderTextureDescriptor(from.width, from.height / n, RenderTextureFormat.ARGB32, 0) { sRGB = true, useMipMap = mips, autoGenerateMips = mips });
            _over.SetVector(TileAt, new Vector4(1f, 1f / n, 0f, 1f - (at + 1f) / n));
            Graphics.Blit(from, t, _over, 1);
            return t;
        }

        private void Build() {
            var all = Thumb.Pieces;
            var runs = Split();
            if (runs.Count != _runs.Count) {
                while (_runs.Count > runs.Count) { _runs[_runs.Count - 1].layer.RemoveFromHierarchy(); _runs.RemoveAt(_runs.Count - 1); }
                while (_runs.Count < runs.Count) _runs.Add((0, Layer(_runs.Count)));
                var old = _sheet;
                _sheet = Paper(runs.Count);
                if (_big == null) _ui.Target = _sheet;
                Free(old);
                Free(_saved);
                _saved = null;
                if (runs.Count > 1) Clear(_saved = Paper(runs.Count, 0));
                // As linhas e as bolinhas ficam no pedaço da frente.
                _aids.style.top = (runs.Count - 1) * ThumbArt.High;
                _aids.BringToFront();
            }
            for (var i = 0; i < runs.Count; i++) _runs[i] = (runs[i].want, _runs[i].layer);
            foreach (var gone in _views.Keys.Where(k => !all.Contains(k)).ToList()) {
                _views[gone].view.RemoveFromHierarchy();
                _views.Remove(gone);
            }
            for (var n = 0; n < runs.Count; n++) for (var i = 0; i < runs[n].pieces.Count; i++) {
                var p = runs[n].pieces[i];
                var layer = _runs[n].layer;
                if (!_views.TryGetValue(p, out var v) || v.stamp != p.stamp) {
                    v.view?.RemoveFromHierarchy();
                    v = (ThumbView.Make(p), p.stamp);
                    _views[p] = v;
                    layer.Insert(Mathf.Min(i, layer.childCount), v.view);
                } else {
                    ThumbView.Place(v.view, p);
                    if (layer.IndexOf(v.view) != i) { v.view.RemoveFromHierarchy(); layer.Insert(Mathf.Min(i, layer.childCount), v.view); }
                }
            }
        }

        private void Aids() {
            var p = Thumb.Selected;
            var on = Thumb.Editing && _big == null;
            WallPage.Show(_aids, on);
            if (!on) return;
            WallPage.Show(_guides, Thumb.Guides && (!Thumb.Lent || Thumb.Ruled));
            var here = p != null && !p.hidden && p.away < 0.9f && _views.TryGetValue(p, out _);
            var (o, size, turn) = here ? Hold() : default;
            WallPage.Show(_middleX, here && _held != null && _grip == Grip.Body && Mathf.Abs(o.x - 800f) < 0.5f);
            WallPage.Show(_middleY, here && _held != null && _grip == Grip.Body && Mathf.Abs(o.y - 600f) < 0.5f);
            WallPage.Show(_box, here && !p.locked);
            // Num grupo, uma linha fina diz quem está nele.
            var all = here && (Thumb.Grouped || p.locked) ? Thumb.Chosen : Array.Empty<ThumbPiece>();
            while (_marks.Count < all.Count) {
                var m = WallPage.Area(_aids, 0f, 0f, 10f, 10f, Color.clear);
                m.style.borderLeftWidth = m.style.borderRightWidth = m.style.borderTopWidth = m.style.borderBottomWidth = 4f;
                _marks.Add(m);
            }
            for (var i = 0; i < _marks.Count; i++) {
                WallPage.Show(_marks[i], i < all.Count);
                if (i >= all.Count) continue;
                var c = all[i] == p ? WallPage.Red : new Color(1f, 1f, 1f, 0.85f);
                _marks[i].style.borderLeftColor = _marks[i].style.borderRightColor = _marks[i].style.borderTopColor = _marks[i].style.borderBottomColor = c;
                Fit(_marks[i], new Vector2(all[i].x, all[i].y), SizeOf(all[i]), all[i].turn);
            }
            if (!here || size == Vector2.zero) return;
            Fit(_box, o, size, turn);
            _box.MarkDirtyRepaint();
        }

        private static void Fit(VisualElement e, Vector2 at, Vector2 size, float turn) {
            e.style.width = size.x;
            e.style.height = size.y;
            e.style.left = at.x - size.x * 0.5f;
            e.style.top = at.y - size.y * 0.5f;
            e.style.rotate = new Rotate(turn);
        }

        // Mouse em cima da foto ------------------------------------------------------------

        /// <summary>Do ponto da folha para dentro da peça, com o meio dela em zero.</summary>
        private static Vector2 Inside(ThumbPiece p, Vector2 at) => Quaternion.Euler(0f, 0f, -p.turn) * (at - new Vector2(p.x, p.y));

        private Vector2 SizeOf(ThumbPiece p) {
            if (!_views.TryGetValue(p, out var v)) return Vector2.zero;
            var r = v.view.layout;
            return float.IsNaN(r.width) ? Vector2.zero : r.size;
        }

        /// <summary>A peça da frente nesse ponto. O miolo de uma moldura é da foto, e não dela.</summary>
        internal ThumbPiece At(Vector2 at) {
            for (var i = Thumb.Pieces.Count - 1; i >= 0; i--) {
                var p = Thumb.Pieces[i];
                if (p.hidden || p.locked || p.away > 0.9f) continue;
                Vector2 q = Inside(p, at), half = SizeOf(p) * 0.5f;
                var slack = Mathf.Max(0f, 28f - Mathf.Min(half.x, half.y));
                // As molduras com vão enchem tudo em volta dele, até fora do tamanho delas.
                if (p.kind == ThumbKind.Frame && ThumbArt.Hole(p.style, half.x * 2f, half.y * 2f, p.thick) is { } hole) {
                    if (hole.Contains(q + half) || p.style == 14 && (Mathf.Abs(q.x) > half.x || Mathf.Abs(q.y) > half.y)) continue;
                    return p;
                }
                if (Mathf.Abs(q.x) > half.x + slack || Mathf.Abs(q.y) > half.y + slack) continue;
                if (p.kind == ThumbKind.Frame && half.x - Mathf.Abs(q.x) > 100f && half.y - Mathf.Abs(q.y) > 100f) continue;
                if (p.kind == ThumbKind.Mark && p.style == 9 && new Vector2(q.x / half.x, q.y / half.y).magnitude < 0.85f) continue;
                // Do degradê, só a parte escura.
                if (p.kind == ThumbKind.Band && (p.style == 3 && q.y < 0f || p.style == 4 && q.y > 0f || p.style == 5 && q.x > 0f || p.style == 6 && q.x < 0f)) continue;
                return p;
            }
            return null;
        }

        /// <summary>O último clique foi no X da peça escolhida.</summary>
        public bool Erasing => _grip == Grip.Erase;

        /// <summary>Um clique na foto. Falso quando não pegou peça nenhuma e a câmera pode girar.</summary>
        /// <param name="at">De 0 a 1, com a origem em cima.</param>
        /// <param name="join">Junta a peça às já escolhidas, ou tira dela.</param>
        public bool Press(Vector2 at, bool join = false) {
            at = new Vector2(at.x * ThumbArt.Wide, at.y * ThumbArt.High);
            _held = null;
            _grip = Grip.None;
            _moved = false;
            var p = Thumb.Selected;
            if (join) {
                p = At(at);
                if (p == null) return false;
                Thumb.Join(p);
                return true;
            }
            var (o, s, turn) = p != null ? Hold() : default;
            if (p != null && !p.hidden && !p.locked && p.away < 0.9f) {
                var q = (Vector2)(Quaternion.Euler(0f, 0f, -turn) * (at - o)) + s * 0.5f;
                var r = new Rect(Vector2.zero, s);
                // Numa peça pequena as bolinhas ficam juntas: vale a mais perto.
                var near = 40f;
                foreach (var (grip, spot) in new[] { (Grip.Size, SizeAt(r)), (Grip.Turn, TurnAt(r)), (Grip.Erase, EraseAt(r)) }) if ((q - spot).magnitude < near) { near = (q - spot).magnitude; _grip = grip; }
                if (_grip == Grip.Erase) return true;
            }
            if (_grip == Grip.None) {
                p = At(at);
                if (p == null) { Thumb.Select(null); return false; }
                // Uma do grupo leva todas; só o clique parado fica com ela.
                if (!Thumb.IsChosen(p)) Thumb.Select(p);
                _grip = Grip.Body;
            }
            _held = p;
            _from = at;
            _was = Hold().at;
            _take++;
            _start.Clear();
            foreach (var c in Thumb.Chosen) if (!c.locked) _start.Add((c, new Vector2(c.x, c.y), Thumb.Scaled(c), Thumb.Turned(c)));
            return true;
        }

        public void Drag(Vector2 at) {
            if (_held == null) return;
            at = new Vector2(at.x * ThumbArt.Wide, at.y * ThumbArt.High);
            Vector2 a = _from - _was, b = at - _was;
            if (!_moved && (b - a).magnitude < 6f) return;
            _moved = true;
            // Cada arrasto se desfaz sozinho, por mais que demore.
            var key = " " + _take;
            void All(string what, bool redraw, Action<ThumbPiece, Vector2, float, float> change) => Thumb.Edit(what + key, p => {
                var i = _start.FindIndex(s => s.piece == p);
                if (i >= 0) change(p, _start[i].at, _start[i].size, _start[i].turn);
            }, redraw);
            var many = _start.Count > 1;
            void To(ThumbPiece p, Vector2 to) { p.x = Mathf.Clamp(to.x, 0f, ThumbArt.Wide); p.y = Mathf.Clamp(to.y, 0f, ThumbArt.High); }
            if (_grip == Grip.Body) {
                var to = _was + at - _from;
                // Perto do meio ela gruda nele.
                if (Mathf.Abs(to.x - 800f) < Snap) to.x = 800f;
                if (Mathf.Abs(to.y - 600f) < Snap) to.y = 600f;
                // O grupo para inteiro quando a primeira chega na beirada.
                var by = to - _was;
                by = new Vector2(Mathf.Clamp(by.x, -_start.Min(s => s.at.x), ThumbArt.Wide - _start.Max(s => s.at.x)), Mathf.Clamp(by.y, -_start.Min(s => s.at.y), ThumbArt.High - _start.Max(s => s.at.y)));
                All("mover", false, (p, w, _, __) => To(p, w + by));
            } else if (_grip == Grip.Size) {
                var by = Thumb.Limit(b.magnitude / Mathf.Max(20f, a.magnitude), _start.Select(s => s.size));
                All("Tamanho", true, (p, w, size, _) => { p.size = Mathf.Clamp(size * by, Thumb.MinSize, Thumb.MaxSize); if (many) To(p, _was + (w - _was) * by); });
            } else {
                var turn0 = many ? 0f : _start[0].turn;
                var turn = Mathf.Repeat(turn0 + Vector2.SignedAngle(a, b) + 180f, 360f) - 180f;
                // Reta de novo sem precisar acertar o grau.
                if (Mathf.Abs(turn - Mathf.Round(turn / 45f) * 45f) < 3f) turn = Mathf.Round(turn / 45f) * 45f;
                var by = turn - turn0;
                All("Giro", false, (p, w, _, old) => { p.turn = Mathf.Repeat(old + by + 180f, 360f) - 180f; if (many) To(p, _was + (Vector2)(Quaternion.Euler(0f, 0f, by) * (w - _was))); });
            }
        }

        public void Drop() {
            if (_held == null) return;
            if (!_moved && _grip == Grip.Body && Thumb.Grouped) Thumb.Select(_held);
            _held = null;
            _grip = Grip.None;
            Thumb.Store();
            // As linhas do meio somem quando se solta.
            _fresh = Settle;
        }

        /// <summary>As peças que este retângulo toca, de 0 a 1. A moldura só entra se o clique for nela.</summary>
        internal List<ThumbPiece> Within(Rect part) {
            var r = new Rect(part.x * ThumbArt.Wide, part.y * ThumbArt.High, part.width * ThumbArt.Wide, part.height * ThumbArt.High);
            // Uma faixa ou um fumê que atravessa a foto só entra quando o meio dele está dentro.
            return Thumb.Pieces.Where(p => !p.hidden && !p.locked && p.away < 0.9f && p.kind != ThumbKind.Frame && (p.kind == ThumbKind.Band ? r.Contains(new Vector2(p.x, p.y)) : r.Overlaps(Thumb.Around(p)))).ToList();
        }

        // Foto gravada ---------------------------------------------------------------------

        /// <summary>Pede a imagem no tamanho da foto, sem linhas nem seleção.</summary>
        public void Prepare(int width, int height) {
            Release();
            // Quantos pedaços há precisa estar certo antes de escolher o tamanho.
            if (_version != Thumb.Sight) { _version = Thumb.Sight; Build(); }
            _big = RenderTexture.GetTemporary(width, height * _runs.Count, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            WallPage.Show(_aids, false);
            _ui.Root.visible = true;
            _ui.Target = _big;
            _calm = -2;
        }

        public bool Prepared => _big != null && _calm >= Settle;

        public void Release() {
            if (_big == null) return;
            _ui.Target = _sheet;
            RenderTexture.ReleaseTemporary(_big);
            _big = null;
            _fresh = Settle;
        }

        /// <summary>Fora do Play: deixa a imagem pronta agora mesmo. Falso se o Unity não deixou.</summary>
        /// <param name="width">Tamanho da foto que vai ser gravada. Zero: a imagem da tela, com a seleção.</param>
        public bool Now(int width = 0, int height = 0) {
            if (width > 0) Prepare(width, height);
            for (var i = 0; i < 40; i++) {
                Tick();
                if (width > 0 ? Prepared : _fresh == 0) return true;
                if (!ScreenUi.Now()) break;
            }
            if (width > 0) Release();
            return false;
        }

        /// <summary>Põe as peças por cima de uma foto pronta, e o corpo por cima das que ficam atrás dele.</summary>
        public void Lay(RenderTexture photo, BodyOver masks = null) {
            if (_runs.Count == 1) { Graphics.Blit(_big != null ? _big : _shown, photo, _over, 0); return; }
            for (var i = 0; i < _runs.Count; i++) {
                var t = Tile(_big != null ? _big : _saved, i, _big == null);
                if (masks?.Of(_runs[i].want) is { } m) {
                    var under = RenderTexture.GetTemporary(photo.descriptor);
                    Graphics.CopyTexture(photo, under);
                    _over.SetTexture(MaskTex, m);
                    _over.SetTexture(PhotoTex, under);
                    Graphics.Blit(t, photo, _over, 3);
                    RenderTexture.ReleaseTemporary(under);
                } else Graphics.Blit(t, photo, _over, 0);
                RenderTexture.ReleaseTemporary(t);
            }
        }

        public void Dispose() {
            if (Thumb.Measure == SizeOf) Thumb.Measure = null;
            Release();
            _ui.Target = null;
            _ui.Dispose();
            foreach (var t in new[] { _sheet, _shown, _saved }) Free(t);
            Gone.Drop(_over);
        }
    }
}
