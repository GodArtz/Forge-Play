using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>O painel Camadas: tudo o que há na foto, da frente para trás. Esconder, travar, mudar a ordem e escolher.</summary>
    public sealed partial class StillWindow {
        private const string FoldKey = "GodArtz.Forge.Play.StillLayers";

        private sealed class Layer {
            public string name, tip;
            public Glyph icon;
            public bool shown = true, held, on, inside, person;
            /// <summary>O verdadeiro junta às já escolhidas.</summary>
            public Action<bool> pick;
            public Action hide, hold, fold;
            public ThumbPiece piece;
            public int mark;
        }

        private VisualElement _panel, _tools, _line, _personRow;
        private ScrollView _list;
        private Label _fold;
        private string _drawn = "";
        private ThumbPiece _shownPiece;
        /// <summary>O grupo dos textos aberto ou dobrado à mão. Sem escolha, abre com as ferramentas de texto.</summary>
        private bool? _texts;
        private bool _textsOf, _short;
        internal bool TextsOpen => _texts ?? _tab == FramePage;
        private readonly List<(VisualElement row, ThumbPiece piece)> _rows = new List<(VisualElement, ThumbPiece)>();

        internal IReadOnlyList<(VisualElement row, ThumbPiece piece)> LayerRows => _rows;
        /// <summary>Aberto por padrão quando há lugar. Depois vale o que foi escolhido.</summary>
        internal bool LayersOpen => SessionState.GetInt(FoldKey, 0) is var f && f == 0 ? _row != false && !_short : f == 1;

        private void LayerPanel(VisualElement parent) {
            _drawn = "";
            parent.Add(_panel = new VisualElement());
            _panel.AddToClassList("forge-layers");
            var head = Press("", "Abre e fecha a lista de camadas", () => {
                SessionState.SetInt(FoldKey, LayersOpen ? 2 : 1);
                FoldLayers();
            });
            head.AddToClassList("forge-layers-head");
            head.Add(_fold = ForgeTheme.Text("", "forge-layers-title"));
            _fold.pickingMode = PickingMode.Ignore;
            _panel.Add(head);
            _panel.Add(_list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            _list.AddToClassList("forge-layers-list");
            _line = new VisualElement { pickingMode = PickingMode.Ignore };
            _line.AddToClassList("forge-layers-line");
            _panel.Add(_tools = new VisualElement());
            _tools.AddToClassList("forge-layers-tools");
            _tools.Add(Tool(Glyph.Plus, "Texto", "Um texto novo por cima da foto, já pronto para escrever", NewText));
            var clone = Tool(Glyph.Plus, "Clone", "Mais um na foto, igual a quem está escolhido. No clone dá para trocar o avatar", () => { if (!OfPerson(_tab)) Go(1); AddClone(); });
            _tools.Add(clone);
            var room = new VisualElement();
            room.style.flexGrow = 1f;
            _tools.Add(room);
            var up = Tool(Glyph.Up, "", "Traz o texto ou selo escolhido para a frente. Tecla Page Up. Ou arraste a camada", () => Thumb.Raise(1));
            var down = Tool(Glyph.Down, "", "Manda o texto ou selo escolhido para trás. Tecla Page Down", () => Thumb.Raise(-1));
            var twice = Tool(Glyph.Stack, "", "Duplica o que está escolhido. Ctrl D, nos textos e selos", () => { if (_tab == FramePage) Thumb.Double(); else AddClone(); });
            var bin = Tool(Glyph.Trash, "", "Apaga o que está escolhido. Desfazer traz de volta", () => { if (_tab == FramePage) Thumb.Erase(); else RemoveClone(); });
            foreach (var b in new[] { up, down, twice, bin }) _tools.Add(b);
            _paints.Add(() => {
                if (_shot == null) return;
                var chosen = _tab == FramePage && Thumb.Lent ? Thumb.Chosen : Array.Empty<ThumbPiece>();
                var person = OfPerson(_tab) && !_every && _stage != null;
                var free = chosen.Any(p => !p.locked);
                clone.SetEnabled(_stage != null && _shot.Count <= StillShot.MostClones);
                up.SetEnabled(chosen.Count > 0 && Thumb.Pieces.Count > chosen.Count);
                down.SetEnabled(chosen.Count > 0 && Thumb.Pieces.Count > chosen.Count);
                twice.SetEnabled(chosen.Count > 0 || person && _shot.Count <= StillShot.MostClones);
                bin.SetEnabled(free || person && Who > 0 && !One.held);
                Layers();
            });
            FoldLayers();
        }

        private void FoldLayers() {
            if (_panel == null) return;
            var open = LayersOpen;
            _fold.text = Tx.T((open ? "▼  " : "▶  ") + "Camadas");
            _list.style.display = _tools.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            _panel.EnableInClassList("forge-layers--open", open);
            if (open) { _drawn = ""; Layers(); }
        }

        internal void NewText() {
            if (_stage == null) return;
            Go(FramePage);
            var had = Thumb.Pieces.Count;
            Thumb.AddText();
            if (Thumb.Pieces.Count == had) { _status.text = Tx.T($"Cabem até {Thumb.MaxPieces} peças. Apague uma para pôr outra"); return; }
            Thumb.Write(false);
            Sync();
            _thumbs.Refresh();
            _thumbs.Write();
        }

        // O que há na foto -------------------------------------------------------------------

        private static Glyph IconOf(ThumbPiece p) => p.kind == ThumbKind.Text ? Glyph.Letters : p.kind == ThumbKind.Badge ? Glyph.Nameplate : p.kind == ThumbKind.Frame ? Glyph.Corners : p.kind == ThumbKind.Band ? Glyph.Bars : p.kind == ThumbKind.Sticker ? Glyph.Sticker : p.kind == ThumbKind.Face ? Glyph.Face : p.kind == ThumbKind.Picture ? Glyph.Picture : Glyph.Shine;

        private string FilterName() {
            var f = _shot.finish;
            var all = new List<string>();
            if (f.filter > 0) all.Add(Finish.Filters[Mathf.Min(f.filter, Finish.Filters.Length - 1)].name);
            if (f.color != 0f || f.contrast != 0f || f.warm != 0f) all.Add("ajuste de cor");
            if (f.blur > 0) all.Add("desfoque");
            if (f.glow > 0) all.Add("brilho");
            var n = Enumerable.Range(0, Finish.Effects.Length).Count(f.Has);
            if (n > 0) all.Add(n == 1 ? "1 efeito" : n + " efeitos");
            if (f.layers.Count > 0) all.Add(f.layers.Count == 1 ? "1 somado" : f.layers.Count + " somados");
            return all.Count == 0 ? "nenhum" : string.Join(", ", all);
        }

        private string BackName() {
            var l = _shot.look;
            if (l.back == StudioBack.Art) return StudioArt.All.FirstOrDefault(a => a.On(l))?.name ?? "desenho";
            if (l.back == StudioBack.Image) return _shot.skyFile != null ? _shot.skyFile.name : _shot.sky >= 0 && _shot.sky < Skies.Count ? Skies.NameOf(_shot.sky) : "imagem";
            return l.said != "" || l.mix != 0 ? "sorteado" : l.preset >= 0 && l.preset < Studio.Presets.Length ? Studio.Presets[l.preset].name : Studio.BackNames[(int)l.back];
        }

        private IEnumerable<Layer> Seen() {
            var pieces = Thumb.Lent ? Thumb.Pieces : Array.Empty<ThumbPiece>();
            // Muitos selos não podem empurrar quem posa, a luz e o fundo para fora da lista.
            if (_textsOf != (_tab == FramePage)) (_texts, _textsOf) = (null, _tab == FramePage);
            var open = TextsOpen;
            yield return new Layer {
                name = "Textos e selos: " + (pieces.Count == 0 ? "nenhum" : pieces.Count.ToString()), icon = Glyph.Letters, tip = "Textos, selos, adesivos e moldura, por cima da foto. O olho tira ou põe todos",
                shown = Thumb.On, on = _tab == FramePage && Thumb.Selected == null, pick = _ => { Go(FramePage); Thumb.Select(null); }, hide = () => Thumb.On = !Thumb.On,
                fold = pieces.Count == 0 ? null : (Action)(() => { _texts = !TextsOpen; Paint(); })
            };
            Layer Piece(ThumbPiece p) => new Layer {
                    name = p.Title, icon = IconOf(p), tip = p.Title + ". Clique: escolhe. Shift: escolhe várias. Arraste: muda a ordem. Abaixo do personagem, fica atrás dele" + (p.kind == ThumbKind.Text ? ". Dois cliques: escreve" : ""), inside = true, piece = p, mark = RuntimeHelpers.GetHashCode(p),
                    shown = !p.hidden, held = p.locked, on = _tab == FramePage && Thumb.IsChosen(p),
                    pick = join => { if (_tab != FramePage) Go(FramePage); if (join) Thumb.Join(p); else Thumb.Select(p); }, hide = () => Thumb.Hide(p), hold = () => Thumb.Lock(p)
            };
            for (var i = open ? pieces.Count - 1 : -1; i >= 0; i--) if (!Thumb.Behind(pieces[i])) yield return Piece(pieces[i]);
            Layer Part(StillLayer l, string name, Glyph icon, int page, string tip) => new Layer {
                name = name, icon = icon, tip = tip, shown = !_shot.Off(l), held = _shot.Locked(l), on = _tab == page, pick = _ => Go(page), hide = () => LayerHide(l), hold = () => LayerLock(l)
            };
            var line = _shot.finish.line == 0 ? "nenhum" : LineStyle.All.FirstOrDefault(s => s.On(_shot.finish))?.name ?? "do seu jeito";
            yield return Part(StillLayer.Filters, "Filtros: " + FilterName(), Glyph.Filter, 6, "Cor, desfoque, brilho e efeitos da foto inteira");
            yield return Part(StillLayer.Line, "Contorno: " + line, Glyph.Outline, 9, "A linha em volta de quem posa");
            if (_shot.team != "") yield return Person(0, _shot.team);
            else for (var i = 0; i < _shot.Count; i++) {
                var one = _shot.One(i);
                var name = one.avatar == "" ? _avatar != null ? _avatar.name : "Avatar" : one.avatar.Split('/').Last();
                yield return Person(i, _shot.Count == 1 ? name : i + 1 + "  " + name);
            }
            // A lista diz o que se vê: a peça que o corpo cobre fica embaixo de quem posa.
            for (var i = open ? pieces.Count - 1 : -1; i >= 0; i--) if (Thumb.Behind(pieces[i])) yield return Piece(pieces[i]);
            var lamps = new[] { _shot.look.key, _shot.look.fill, _shot.look.rim }.Count(k => k.on);
            yield return Part(StillLayer.Lights, "Luzes: " + (lamps == 0 ? "só a geral" : lamps == 1 ? "1 ligada" : lamps + " ligadas"), Glyph.Sun, 5, "As luzes da foto. Escondidas, fica uma luz igual de todos os lados");
            yield return Part(StillLayer.Back, "Fundo: " + BackName(), Glyph.Picture, 4, "O que fica atrás de quem posa. Escondido, fica um cinza liso");
        }

        private Layer Person(int who, string name) {
            var one = _shot.One(who);
            return new Layer {
                person = true, name = name, icon = Glyph.Person, tip = "Quem posa. Clique: escolhe, para mudar pose, rosto e roupa", shown = !one.hidden, held = one.held, on = OfPerson(_tab) && (_every || _shot.team != "" || Who == who),
                pick = _ => { if (!OfPerson(_tab)) Go(1); if (_shot.team == "") Choose(who); }, hide = () => PersonHide(who), hold = () => PersonLock(who)
            };
        }

        internal void LayerHide(StillLayer l) => Change(null, s => s.off ^= (int)l);
        internal void LayerLock(StillLayer l) => Change(null, s => s.locks ^= (int)l);
        internal void PersonHide(int who) => Change(null, s => { var o = s.One(who); o.hidden = !o.hidden; });
        internal void PersonLock(int who) => Change(null, s => { var o = s.One(who); o.held = !o.held; });

        // A lista ----------------------------------------------------------------------------

        /// <summary>Só monta de novo quando algo que se vê nela mudou.</summary>
        private void Layers() {
            if (_list == null || _shot == null || !LayersOpen && _drawn != "") return;
            var all = Seen().ToList();
            var now = string.Join("\n", all.Select(l => $"{l.mark} {l.name} {l.shown} {l.held} {l.on} {l.piece?.over}")) + Thumb.On + TextsOpen;
            if (now == _drawn) return;
            _drawn = now;
            var at = _list.scrollOffset;
            _list.Clear();
            _rows.Clear();
            _personRow = null;
            VisualElement near = null;
            foreach (var l in all) {
                var row = Row(l);
                _list.Add(row);
                _rows.Add((row, l.piece));
                if (l.person) _personRow = row;
                if (l.piece != null && l.piece == Thumb.Selected && l.on && l.piece != _shownPiece) near = row;
            }
            _shownPiece = Thumb.Selected;
            _list.schedule.Execute(() => { if (near != null && near.panel != null) _list.ScrollTo(near); else _list.scrollOffset = at; });
        }

        private VisualElement Row(Layer l) {
            var row = new VisualElement { tooltip = Tx.T(l.tip) };
            row.AddToClassList("forge-layer");
            row.EnableInClassList("forge-layer--on", l.on);
            row.EnableInClassList("forge-layer--off", !l.shown || l.inside && !Thumb.On);
            Button Small(Glyph g, string tip, Action click, bool faint) {
                var b = new Button(click) { tooltip = Tx.T(tip) };
                b.AddToClassList("forge-layer-button");
                b.EnableInClassList("forge-layer-button--faint", faint);
                if (click == null) { b.style.visibility = Visibility.Hidden; return b; }
                b.Add(new MenuGlyph(g) { Tint = l.on ? Dark : Color.white, Slash = g == Glyph.Eye && !l.shown });
                return b;
            }
            row.Add(Small(Glyph.Eye, l.shown ? "Esconder" : "Mostrar", l.hide, false));
            var art = new MenuGlyph(l.icon) { Tint = l.on ? Dark : Color.white };
            art.AddToClassList("forge-layer-icon");
            if (l.inside) art.style.marginLeft = 12f;
            row.Add(art);
            var name = ForgeTheme.Text(l.name, "forge-layer-name");
            name.pickingMode = PickingMode.Ignore;
            row.Add(name);
            if (l.piece != null && l.piece.over != 0 && !Thumb.Behind(l.piece)) {
                var part = new MenuGlyph(Glyph.Person) { Tint = l.on ? Dark : Color.white, tooltip = Tx.T("Passa por cima: " + OverName(l.piece)), pickingMode = PickingMode.Position };
                part.AddToClassList("forge-layer-icon");
                row.Add(part);
            }
            if (l.fold != null) row.Add(Small(TextsOpen ? Glyph.Down : Glyph.Right, TextsOpen ? "Dobrar a lista de textos e selos" : "Mostrar cada texto e selo", l.fold, false));
            else row.Add(Small(l.held ? Glyph.Lock : Glyph.Unlock, l.held ? "Destravar" : l.piece != null ? "Travar: não se escolhe na foto, não muda e fica quando o modelo troca" : "Travar: não muda por engano, nem quando você escolhe uma foto pronta", l.hold, !l.held));
            Carry(row, l);
            return row;
        }

        private static string OverName(ThumbPiece p) => string.Join(", ", Thumb.Overs.Where(o => o.part != 0 && o.part != BodyOver.All && (p.over & o.part) != 0).Select(o => Tx.T(o.name)));

        /// <summary>Esta altura é abaixo de quem posa: a peça vai para trás.</summary>
        private bool Under(float y) => _personRow != null && y > _personRow.worldBound.center.y;

        /// <summary>Um clique escolhe; arrastar um texto ou selo muda a ordem dele.</summary>
        private void Carry(VisualElement row, Layer l) {
            var (from, held, moving, to, under) = (Vector2.zero, false, false, 0, false);
            row.RegisterCallback<PointerDownEvent>(e => {
                if (e.button != 0) return;
                (from, held, moving) = (e.position, true, false);
                row.CapturePointer(e.pointerId);
                e.StopPropagation();
            });
            row.RegisterCallback<PointerMoveEvent>(e => {
                if (!held || l.piece == null) return;
                if (!moving && Mathf.Abs(e.position.y - from.y) < 6f) return;
                moving = true;
                (to, under) = (SlotAt(e.position.y), Under(e.position.y));
                var side = _rows.Where(r => r.piece != null && Thumb.Behind(r.piece) == under).Select(r => r.row).ToList();
                var slot = to - (under ? _rows.Count(r => r.piece != null && !Thumb.Behind(r.piece)) : 0);
                if (_line.parent == null) _list.Add(_line);
                // Sem nenhuma peça desse lado, a linha fica logo abaixo do personagem ou do título.
                _line.style.top = slot < side.Count ? side[Mathf.Max(0, slot)].layout.yMin - 1f : (side.Count > 0 ? side[side.Count - 1] : under ? _personRow : _rows[0].row).layout.yMax - 1f;
                row.AddToClassList("forge-layer--carried");
            });
            row.RegisterCallback<PointerUpEvent>(e => {
                if (!held) return;
                held = false;
                row.ReleasePointer(e.pointerId);
                if (moving) { Drop(l.piece, to, under); return; }
                l.pick(e.shiftKey || e.ctrlKey || e.commandKey);
                Sync();
                if (e.clickCount == 2 && l.piece is { } p && !p.locked && Thumb.Worded(p)) { _thumbs.Refresh(); _thumbs.Write(); }
                Paint();
            });
            row.RegisterCallback<PointerCaptureOutEvent>(e => {
                held = false;
                _line.RemoveFromHierarchy();
                row.RemoveFromClassList("forge-layer--carried");
            });
        }

        /// <summary>Entre quais camadas de texto está esta altura. 0 é na frente de todas.</summary>
        private int SlotAt(float y) => _rows.Count(r => r.piece != null && r.row.worldBound.center.y < y);

        /// <param name="slot">Na ordem da lista: da frente para trás.</param>
        /// <param name="under">Atrás do personagem. Vazio: do lado em que já está.</param>
        internal void Drop(ThumbPiece p, int slot, bool? under = null) {
            var shown = Thumb.Pieces.Reverse().ToList();
            var at = shown.IndexOf(p);
            if (at < 0) return;
            if (slot > at) slot--;
            if (_tab != FramePage) Go(FramePage);
            Thumb.Select(p);
            Thumb.Send(p, shown.Count - 1 - slot, under ?? Thumb.Behind(p));
            Sync();
            Paint();
        }
    }
}
