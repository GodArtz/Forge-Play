using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Os botões com desenho: cada um mostra o que faz, com o avatar desta foto. Parar o mouse mostra na foto grande.</summary>
    public sealed partial class StillWindow {
        private const int MostMinis = 220;
        private const string PartKey = "GodArtz.Forge.Play.Still.";
        /// <summary>Quanto o mouse para num botão antes de a foto grande mostrar a escolha. Milissegundos.</summary>
        private const long PeekWait = 260;

        private sealed class Mini {
            public int page, age = -1;
            public VisualElement art;
            public Image image;
            /// <summary>A foto pequena e quem aparece nela, ou -1.</summary>
            public Func<(StillShot shot, int only)> make;
            /// <summary>Um desenho que só depende do avatar.</summary>
            public Action<VisualElement> sketch;
            public StillStage of;
            public Hash128 key;
            /// <summary>A moldura do 3D interativo, montada em camadas com o corpo no meio. Vazio: só a foto.</summary>
            public string pop = "";
            public VisualElement layers;
        }

        private sealed class Kept { public RenderTexture image, cut; public int used; public PopSpots[] who; }

        private readonly List<Mini> _live = new List<Mini>();
        private readonly Dictionary<Hash128, Kept> _minis = new Dictionary<Hash128, Kept>();
        private readonly Dictionary<string, int> _open = new Dictionary<string, int>();
        /// <summary>Quantas vezes a foto grande mudou, e quando foi a última.</summary>
        private int _age, _used, _building;
        private double _drawnAt;
        private (string name, StillShot shot) _peek;
        private IVisualElementScheduledItem _soon;

        internal bool Peeking => _peek.shot != null;
        internal int MinisLeft => _live.Count(l => l.page == _tab && l.age != _age && InView(l.art));

        private static T Copy<T>(T of) => JsonUtility.FromJson<T>(JsonUtility.ToJson(of));

        // Quadros --------------------------------------------------------------------------

        /// <summary>Um botão com desenho em cima e nome embaixo.</summary>
        private Button Pick(VisualElement parent, string name, string note, Func<bool> on, Action click, Action<VisualElement> draw = null) {
            var b = Picture(name, note, click, out var art);
            if (on != null) _states.Add((b, on));
            draw?.Invoke(art);
            parent.Add(b);
            return b;
        }

        internal static Button Picture(string name, string note, Action click, out VisualElement art) {
            var b = Press("", note, click);
            b.AddToClassList("forge-pick");
            b.Add(art = new VisualElement { pickingMode = PickingMode.Ignore });
            art.AddToClassList("forge-pick-art");
            var l = ForgeTheme.Text(name, "forge-pick-name");
            l.pickingMode = PickingMode.Ignore;
            b.Add(l);
            return b;
        }

        /// <summary>A foto de agora, com esta escolha.</summary>
        private Button Shot(VisualElement parent, string name, string note, Func<bool> on, Action<StillShot> what, Action click = null) {
            var b = Pick(parent, name, note, on, click ?? (() => Change(null, what)));
            var off = LayerOf(_building) is { } l ? ~(int)l : ~0;
            StillShot With() {
                var s = Copy(_shot);
                s.locks = 0;
                s.off &= off;
                what(s);
                return s;
            }
            Watch(b, () => { var s = With(); (s.thumb, s.thumbOn) = ("", false); return (s, -1); });
            Hover(b, name, With);
            return b;
        }

        /// <summary>Só quem está escolhido, de frente, num fundo liso: não muda com a câmera nem com a luz da foto.</summary>
        private Button Solo(VisualElement parent, string name, string note, Func<bool> on, PhotoFrame frame, Action<StillShot, int> what, Action click) {
            var b = Pick(parent, name, note, on, click);
            Watch(b, () => { var s = Alone(frame, out var who); what(s, who); return (s, who); });
            Hover(b, name, () => {
                // Num grupo, mudar uma pessoa solta as outras: isso só com o clique.
                if (_shot.team != "") return null;
                var s = Copy(_shot);
                foreach (var i in Whom(s).ToList()) what(s, i);
                return s;
            });
            return b;
        }

        private StillShot Alone(PhotoFrame frame, out int who) {
            var s = Copy(_shot);
            if (s.team != "") s.Only();
            who = Mathf.Clamp(Who, 0, s.Count - 1);
            for (var i = 0; i < s.Count; i++) (s.One(i).hidden, s.One(i).held) = (i != who, false);
            var o = s.One(who);
            if (o.Teamed) o.pose = "Relaxado";
            (o.place, o.turn, o.twist, o.flip, o.left, o.right, o.at) = (Vector3.zero, 0f, "", false, -1, -1, 0.25f);
            (o.looks, o.mate, o.head, o.eyes) = (true, false, 0.35f, 1f);
            s.Unbend(who);
            s.Dress(0);
            s.look.Bare();
            (s.finish, s.sky, s.skyFile, s.off, s.locks, s.thumb, s.thumbOn, s.mix) = (new PhotoFinish(), -1, null, 0, 0, "", false, "");
            s.Frame(frame);
            return s;
        }

        private void Watch(Button b, Func<(StillShot, int)> make, string pop = "") {
            var art = b.Q(null, "forge-pick-art");
            var image = new Image { scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
            image.style.flexGrow = 1f;
            art.Add(image);
            _live.Add(new Mini { page = _building, art = art, image = image, make = make, pop = ThumbPops.Named(pop) != null ? pop : "" });
        }

        /// <summary>Um desenho com o corpo do avatar, feito quando aparece.</summary>
        private void Later(Button b, Action<VisualElement> sketch) => _live.Add(new Mini { page = _building, art = b.Q(null, "forge-pick-art"), sketch = sketch });

        /// <summary>Uma cor para clicar. O nome está na dica.</summary>
        private Button Swatch(VisualElement parent, string tip, Color color, Func<bool> on, Action click) {
            var b = Press("", tip, click);
            b.AddToClassList("forge-swatch");
            b.style.backgroundColor = color;
            if (on != null) _paints.Add(() => b.EnableInClassList("forge-swatch--on", _shot != null && on()));
            parent.Add(b);
            return b;
        }

        // Divisões -------------------------------------------------------------------------

        /// <summary>Uma linha de abas e, embaixo, só o que é da aba aberta.</summary>
        private VisualElement[] Parts(VisualElement parent, string key, bool main, params (string name, string tip)[] all) {
            _open[key] = Mathf.Clamp(SessionState.GetInt(PartKey + key, 0), 0, all.Length - 1);
            var row = new VisualElement();
            row.AddToClassList(main ? "forge-parts" : "forge-shelves");
            parent.Add(row);
            var boxes = new VisualElement[all.Length];
            for (var i = 0; i < all.Length; i++) {
                var k = i;
                var b = Lit(Press(all[i].name, all[i].tip, () => Part(key, k)), () => _open[key] == k);
                row.Add(b);
                parent.Add(boxes[i] = new VisualElement());
                When(boxes[i], () => _open[key] == k);
            }
            return boxes;
        }

        internal void Part(string key, int at) {
            _open[key] = at;
            SessionState.SetInt(PartKey + key, at);
            Paint();
        }

        // Mostrar na foto grande -----------------------------------------------------------

        private void Hover(Button b, string name, Func<StillShot> with) {
            b.RegisterCallback<PointerEnterEvent>(e => {
                if (e.pressedButtons != 0) return;
                _soon?.Pause();
                _soon = b.schedule.Execute(() => Peek(name, with));
                _soon.ExecuteLater(PeekWait);
            });
            b.RegisterCallback<PointerLeaveEvent>(e => { _soon?.Pause(); Unpeek(); });
            b.RegisterCallback<DetachFromPanelEvent>(e => Unpeek());
        }

        internal void Peek(string name, Func<StillShot> with) {
            if (_stage == null || _shot == null || Holding || _flying || !_pages[_tab].enabledSelf) return;
            var s = with();
            // Quem ainda não existe demoraria: a foto espera o clique.
            if (s == null || s.Count > _stage.Ready) return;
            _peek = (name, s);
            _dirty = true;
            Paint();
        }

        internal void Unpeek() {
            if (!Peeking) return;
            _peek = default;
            _dirty = true;
            Paint();
        }

        // Desenhar -------------------------------------------------------------------------

        private bool InView(VisualElement e) {
            var r = e.worldBound;
            if (!(r.width > 4f) || !(r.height > 4f) || !_options.contentViewport.worldBound.Overlaps(r)) return false;
            for (var p = e; p != null && p != _options; p = p.parent) if (p.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        /// <summary>As pequenas que estão à vista, uma ou duas por vez, com a grande já pronta.</summary>
        private void Minis() {
            if (_stage == null || _shot == null || Holding || _flying) return;
            var start = EditorApplication.timeSinceStartup;
            if (start - _drawnAt < 0.15) return;
            bool drew = false, any = false;
            try {
                foreach (var l in _live) {
                    if (l.page != _tab || l.age == _age || !InView(l.art)) continue;
                    l.age = _age;
                    if (l.sketch != null) {
                        if (l.of == _stage) continue;
                        l.of = _stage;
                        l.art.Clear();
                        l.sketch(l.art);
                        drew = any = true;
                    } else {
                        var (shot, only) = l.make();
                        var key = Hash128.Compute(l.pop + only + JsonUtility.ToJson(shot));
                        if (!_minis.TryGetValue(key, out var kept) || kept.image == null) {
                            _minis[key] = kept = new Kept { image = Room() };
                            if (l.pop == "") _stage.Miniature(shot, kept.image, only);
                            else kept.who = _stage.Miniature(shot, kept.image, kept.cut = Blank(), ThumbPops.Build(l.pop).First(p => p.over != 0).over);
                            drew = true;
                        }
                        kept.used = ++_used;
                        (l.key, l.image.image) = (key, kept.image);
                        l.image.MarkDirtyRepaint();
                        if (l.pop != "") Layers(l, kept, shot.look);
                        any = true;
                    }
                    if (EditorApplication.timeSinceStartup - start > 0.025) break;
                }
            } catch (Exception e) {
                // Uma pequena que falha não pode levar a foto junto.
                Debug.LogException(e);
            }
            // Com o mouse parado num quadro, a foto grande é a da prévia.
            if (drew) _stage.Settle(Peeking ? _peek.shot : _shot);
            if (any) Repaint();
        }

        /// <summary>Um quadro novo, ou o que ninguém vê há mais tempo.</summary>
        private RenderTexture Room() {
            if (_minis.Count >= MostMinis) {
                var old = _minis.OrderBy(m => m.Value.used).First();
                _minis.Remove(old.Key);
                if (old.Value.cut != null) DestroyImmediate(old.Value.cut);
                foreach (var l in _live) if (l.image != null && l.key == old.Key) {
                    (l.image.image, l.age, l.key) = (null, -1, default);
                    l.layers?.RemoveFromHierarchy();
                }
                if (old.Value.image != null) return old.Value.image;
            }
            return Blank();
        }

        /// <summary>O que fica atrás do corpo, o corpo recortado e o que fica na frente dele, por cima da foto pequena.</summary>
        private static void Layers(Mini l, Kept kept, StudioLook look) {
            l.layers?.RemoveFromHierarchy();
            l.layers = new VisualElement { pickingMode = PickingMode.Ignore };
            l.layers.StretchToParentSize();
            l.layers.style.overflow = Overflow.Hidden;
            l.art.Add(l.layers);
            var parts = StudioModel.Frame(l.pop, look).ToArray();
            foreach (var p in parts) if (p.id == "nome") p.text = AvatarTraits.Name;
            ThumbPops.Named(l.pop).Fit(parts, kept.who);
            // A foto enche o quadro e sobra em cima e embaixo, ou dos lados: as camadas sobram igual.
            var r = l.art.contentRect;
            var wide = Mathf.Max(r.width, r.height * 4f / 3f);
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            (box.style.width, box.style.height, box.style.left, box.style.top) = (wide, wide * 0.75f, (r.width - wide) * 0.5f, (r.height - wide * 0.75f) * 0.5f);
            l.layers.Add(box);
            ThumbView.Mini(box, parts.Where(p => p.over != 0), wide);
            var body = new Image { image = kept.cut, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            body.StretchToParentSize();
            box.Add(body);
            ThumbView.Mini(box, parts.Where(p => p.over == 0), wide);
        }

        private static RenderTexture Blank() {
            return new RenderTexture(StillStage.SmallWide, StillStage.SmallHigh, 0, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave, name = "Forge miniatura" };
        }

        private void Unmini() {
            _peek = default;
            foreach (var m in _minis.Values) {
                if (m.image != null) DestroyImmediate(m.image);
                if (m.cut != null) DestroyImmediate(m.cut);
            }
            _minis.Clear();
            foreach (var l in _live) {
                (l.age, l.of, l.key) = (-1, null, default);
                if (l.image != null) l.image.image = null;
            }
        }

        // Desenhos simples -----------------------------------------------------------------

        /// <summary>Quem posa, em desenho. Sem esqueleto humano não há pose para desenhar: fica só o símbolo.</summary>
        private void People(VisualElement e, PhotoMix m) {
            var first = _stage.Sitters[0];
            if (first.Human) PoseSketch.Fill(e, m, first.Sculptor); else Sign(Glyph.Person)(e);
            if (ThumbPops.Named(m.thumb) == null) return;
            var frame = ThumbPops.Build(m.thumb);
            foreach (var p in frame) if (p.id == "nome") p.text = AvatarTraits.Name;
            ThumbView.Mini(e, frame, e.contentRect.width);
        }

        private static Action<VisualElement> Sign(Glyph glyph) => e => {
            var g = new MenuGlyph(glyph);
            g.AddToClassList("forge-pick-glyph");
            e.Add(g);
        };

        /// <summary>O formato do selo, com um ícone e uma linha no lugar do que ele diz.</summary>
        private static void SealSketch(VisualElement e, int form) {
            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.AddToClassList("forge-seal");
            var (wide, tall, round) = form == 1 ? (32f, 46f, 5f) : form == 2 ? (48f, 38f, 16f) : form == 3 ? (68f, 28f, 3f) : (58f, 28f, 6f);
            (plate.style.width, plate.style.height) = (wide, tall);
            plate.style.borderTopLeftRadius = plate.style.borderTopRightRadius = plate.style.borderBottomLeftRadius = plate.style.borderBottomRightRadius = round;
            plate.style.borderLeftWidth = plate.style.borderRightWidth = plate.style.borderTopWidth = plate.style.borderBottomWidth = form == 3 ? 3f : 1.5f;
            var heart = new MenuGlyph(Glyph.Heart);
            heart.style.width = heart.style.height = 14f;
            plate.style.flexDirection = form == 0 || form == 3 ? FlexDirection.Row : FlexDirection.Column;
            plate.Add(heart);
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.AddToClassList("forge-seal-line");
            plate.Add(line);
            e.Add(plate);
        }

        /// <summary>Uma mão de frente, com os dedos como a forma os deixa.</summary>
        private static void Hand(VisualElement e, HandShape shape, Func<bool> left) {
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.style.flexGrow = 1f;
            e.Add(art);
            art.generateVisualContent += to => {
                var r = to.visualElement.contentRect;
                if (float.IsNaN(r.width) || r.width < 8f) return;
                var p = to.painter2D;
                p.lineCap = LineCap.Round;
                var u = r.height / 63f;
                var side = left() ? -1f : 1f;
                var ink = new Color(0.88f, 0.88f, 0.9f);
                var line = new Color(0.13f, 0.13f, 0.15f);
                var wrist = new Vector2(r.center.x, r.yMax - 4f * u);
                float Open(int f, int j) => Mathf.InverseLerp(-0.95f, 0.8f, shape.Curl(f, j));
                void Stroke(Vector2 a, Vector2 b, float wide) {
                    foreach (var (c, more) in new[] { (line, 2.4f * u), (ink, 0f) }) {
                        p.strokeColor = c;
                        p.lineWidth = wide + more;
                        p.BeginPath();
                        p.MoveTo(a);
                        p.LineTo(b);
                        p.Stroke();
                    }
                }
                Vector2 Way(float degrees) => new Vector2(Mathf.Sin(degrees * Mathf.Deg2Rad) * side, -Mathf.Cos(degrees * Mathf.Deg2Rad));
                // A palma é um traço largo; os dedos fechados ficam por cima dela.
                Stroke(wrist + Vector2.down * 8f * u, wrist + Vector2.down * 15f * u, 21f * u);
                var longs = new[] { 0f, 23f, 26f, 24f, 18f };
                for (var f = 4; f > 0; f--) {
                    var root = wrist + new Vector2((f - 2.5f) * 5.6f * side * u, -22f * u);
                    float near = Open(f, 0), far = Open(f, 1), turn = (f - 2.4f) * 5f + shape.spread[f] * 11f;
                    var knee = root + Way(turn) * (longs[f] * 0.5f * Mathf.Lerp(0.16f, 1f, near) * u);
                    var tip = knee + (near < 0.35f ? Vector2.up * 5f * u : Way(turn) * (longs[f] * 0.5f * Mathf.Lerp(-0.25f, 1f, far) * u));
                    Stroke(root, knee, 5.2f * u);
                    Stroke(knee, tip, 5f * u);
                }
                var thumb = wrist + new Vector2(-9f * side * u, -10f * u);
                var up = Open(0, 0);
                var bend = Mathf.Lerp(38f, -46f, up) - shape.spread[0] * 14f;
                Stroke(thumb, thumb + Way(bend) * 17f * u, 5.6f * u);
            };
        }
    }
}
