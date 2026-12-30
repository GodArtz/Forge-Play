using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Laboratório > Thumbnail: as mesmas peças do painel do estúdio, com teclado de verdade, seletor de cor e lista completa.</summary>
    internal sealed partial class ThumbBox : ForgePlayTab {
        private readonly List<(Button button, Func<bool> on)> _states = new List<(Button, Func<bool>)>();
        private readonly List<KnobRow> _bars = new List<KnobRow>();
        private readonly List<(string id, Button button)> _badges = new List<(string, Button)>();
        private readonly VisualElement _all, _photo, _list, _piece, _bars0, _mine;
        private readonly Label _hint, _title;
        private readonly ColorField[] _inks = new ColorField[4];
        private readonly Button _undo, _redo;
        private int _version = -1, _kept = -1;
        private ThumbPiece _of;
        private VisualElement _follow;
        private Knob[] _knobs;
        private StudioModel _seen;

        private static WalkMode Walk => PlaySession.Current?.Walk;

        /// <param name="still">No Modo foto: a foto, o Desfazer e o Salvar são os da janela.</param>
        public ThumbBox(bool still = false) {
            style.flexGrow = 0f;
            if (!still) Add(ForgeTheme.Text("Thumbnail", "forge-section"));
            Add(_hint = ForgeTheme.Text("", "forge-hint"));
            Add(_all = new VisualElement());
            _all.Add(_photo = new VisualElement());
            _photo.style.width = 320f;
            _photo.style.height = 240f;
            _photo.style.marginBottom = 6f;
            var top = Wrap(_all, null);
            top.Add(ForgeTheme.Button("Abrir no estúdio", () => Walk?.OpenThumb(), true));
            State(top, "Mostrar na foto", "Os textos, selos e molduras saem na foto. Desligado, a foto sai limpa e nada se perde", () => Thumb.On, () => Thumb.On = !Thumb.On);
            State(top, "Seguir a pose", ThumbPage.FollowTip, () => Thumb.Follow, () => Thumb.Follow = !Thumb.Follow);
            top.Add(_undo = ForgeTheme.Button("Desfazer", Thumb.Undo));
            top.Add(_redo = ForgeTheme.Button("Refazer", Thumb.Redo));
            top.Add(ForgeTheme.Button("Salvar foto", () => Walk?.Model?.Camera.Save()));

            var models = Wrap(_all, "Modelos prontos: escolha um estilo");
            for (var i = 0; i < ThumbModels.All.Length; i++) {
                var k = i;
                var m = ThumbModels.All[i];
                Tile(models, m.name, m.note + ". Os tipos dele aparecem embaixo. O nome e os selos vêm do seu avatar", () => _family == k, () => { OpenFamily(k); Thumb.Use(m.build(), true); }, e => ThumbView.Mini(e, m.build(), TileWide));
            }
            _all.Add(_familyName = ForgeTheme.Text("", "forge-section"));
            _all.Add(_types = new VisualElement());
            OpenFamily(SessionState.GetInt(FamilyKey, 0));
            _all.Add(_mine = new VisualElement());
            if (still) {
                State(top, "Linhas guia", "Verde: margem segura para o texto. Amarelo: o que aparece onde a imagem é mostrada quadrada. Não saem na foto", () => Thumb.Guides, () => Thumb.Guides = !Thumb.Guides);
                foreach (var e in top.Children().Where((_, i) => i != 1 && i != 2 && i != 6).Append(_photo)) e.style.display = DisplayStyle.None;
                _hint.text = Tx.T("Arraste na foto. A bolinha do canto muda o tamanho, a de cima gira e o X apaga. Shift ou Ctrl, ou um arrasto no vazio, escolhe várias.");
            }

            var words = Wrap(_all, "Pôr um texto");
            var name0 = ForgeTheme.Button("+ Nome do avatar", () => Thumb.AddText("nome", AvatarTraits.Name));
            name0.tooltip = Tx.T("Um texto com o nome do seu avatar");
            words.Add(name0);
            var free = ForgeTheme.Button("+ Texto livre", () => { Thumb.AddText(); Thumb.Write(false); Refresh(); Write(); });
            free.tooltip = Tx.T("Um texto para você escrever");
            words.Add(free);

            _all.Add(ForgeTheme.Text("Pôr um desenho", "forge-section"));
            var shelves = new VisualElement();
            shelves.AddToClassList("forge-shelves");
            _all.Add(shelves);
            var kinds0 = new[] { ("Molduras", ThumbKind.Frame, "Uma por vez, em volta da foto. Clique de novo para tirar"), ("Faixas", ThumbKind.Band, "Atrás do nome ou na borda"), ("Formas", ThumbKind.Shape, "Círculo, estrela, raio e outras"),
                ("Adesivos", ThumbKind.Sticker, "Coroa, pata, brilho e outros"), ("No rosto", ThumbKind.Face, "Blush, lágrimas, orelhas e outros, já presos no rosto. Clique de novo para tirar"),
                ("Minhas imagens", ThumbKind.Picture, "PNG ou JPG seu, com fundo transparente ou não"), ("Marcas", ThumbKind.Mark, "Seta, círculo à mão e outras, para apontar") };
            _kind = Mathf.Clamp(SessionState.GetInt(KindKey, 0), 0, kinds0.Length - 1);
            for (var n = 0; n < kinds0.Length; n++) {
                var at = n;
                var (name, kind, tip) = kinds0[n];
                State(shelves, name, tip, () => _kind == at, () => OpenKind(at));
                var grid = Wrap(_all, null);
                _grids.Add(grid);
                if (kind == ThumbKind.Face) { FaceShelf(grid); continue; }
                if (kind == ThumbKind.Picture) { PictureShelf(grid); continue; }
                for (var i = 0; i < ThumbArt.Names(kind).Length; i++) {
                    var k = i;
                    var piece = Thumb.New(kind, i);
                    // Um adesivo enche o quadro; a moldura e a faixa ficam no lugar em que caem na foto.
                    if (kind != ThumbKind.Frame && kind != ThumbKind.Band) {
                        var s = ThumbArt.SizeOf(kind, i);
                        (piece.x, piece.y, piece.size) = (ThumbArt.Wide * 0.5f, ThumbArt.High * 0.5f, Mathf.Min(1200f / s.x, 900f / s.y));
                    }
                    Tile(grid, ThumbArt.Names(kind)[i], tip, kind == ThumbKind.Frame ? () => Thumb.On && Thumb.Pieces.Any(p => p.kind == ThumbKind.Frame && p.style == k) : (Func<bool>)null, () => Thumb.Add(kind, k), e => {
                        e.style.backgroundColor = new Color(0.33f, 0.35f, 0.42f);
                        ThumbView.Mini(e, new[] { piece }, TileWide);
                    });
                }
            }
            OpenKind(_kind);

            var badges = Wrap(_all, "Selos do que o avatar tem");
            foreach (var (id, name) in AvatarTraits.All) {
                var b = ForgeTheme.Button("", () => Thumb.Badge(id));
                b.AddToClassList("forge-badge");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("forge-badge-icon");
                var inks = ThumbArt.Icon(id, 16f);
                icon.generateVisualContent += to => { var c = Thumb.HasBadge(id) ? new Color(0.09f, 0.09f, 0.1f) : Color.white; ThumbArt.Paint(to, inks, c, c); };
                b.Add(icon);
                var said = ForgeTheme.Text(name, "forge-tool-name");
                said.pickingMode = PickingMode.Ignore;
                b.Add(said);
                badges.Add(b);
                _badges.Add((id, b));
            }
            var found = ForgeTheme.Button("Pôr os achados", Thumb.FoundOnly);
            found.tooltip = Tx.T("Só os selos do que o Forge achou no seu avatar");
            Wrap(_all, null).Add(found);
            var styles = Wrap(_all, "Jeito dos selos");
            for (var i = 0; i < Thumb.BadgeStyles.Length; i++) {
                var k = i;
                Tile(styles, Thumb.BadgeStyles[i], "O jeito de todos os selos", () => Thumb.BadgeStyle == k, () => Thumb.StyleBadges(k), e => {
                    e.style.backgroundColor = new Color(0.33f, 0.35f, 0.42f);
                    var p = Thumb.New(ThumbKind.Badge, k);
                    (p.id, p.text, p.x, p.y) = ("face", "Face Tracking", ThumbArt.Wide * 0.5f, ThumbArt.High * 0.5f);
                    p.size = Mathf.Min(1400f / Thumb.BadgeSize(p).x, 700f / Thumb.BadgeSize(p).y);
                    ThumbView.Mini(e, new[] { p }, TileWide);
                });
            }
            var looks = Wrap(_all, "Onde eles ficam");
            for (var i = 0; i < Thumb.Rows.Length; i++) { var k = i; State(looks, Thumb.Rows[i], "Enfileira os selos nesta borda", () => Thumb.Row == k, () => Thumb.LineUp(k)); }

            _all.Add(ForgeTheme.Text(still ? "Escolher várias de uma vez" : "Camadas, da frente para trás", "forge-card-title"));
            var pick0 = Wrap(_all, null);
            foreach (var (name, tip, kinds) in new[] {
                ("Escolher todas", "Tudo o que está à vista, menos a moldura", new ThumbKind[0]), ("Só textos", "Todos os textos", new[] { ThumbKind.Text }), ("Só selos", "Todos os selos", new[] { ThumbKind.Badge }),
                ("Só ícones", "Adesivos, imagens, marcas e formas", new[] { ThumbKind.Sticker, ThumbKind.Mark, ThumbKind.Shape, ThumbKind.Face, ThumbKind.Picture })
            }) {
                var b = ForgeTheme.Button(name, () => Thumb.ChooseAll(kinds));
                b.tooltip = Tx.T(tip);
                pick0.Add(b);
            }
            _all.Add(_list = new VisualElement());
            // No Modo foto a lista é a do painel Camadas.
            if (still) _list.style.display = DisplayStyle.None;

            _piece = new VisualElement();
            // No Modo foto, o que foi clicado aparece logo no alto.
            if (still) _all.Insert(0, _piece); else _all.Add(_piece);
            _piece.Add(_title = ForgeTheme.Text("Peça escolhida", "forge-card-title"));
            GroupPart();
            State(_follow = Wrap(_piece, null), "Esta peça segue a pose", "Aceso: ela sai da frente do rosto e das mãos sozinha. Arrastar, girar ou mudar o tamanho apaga. Clique para ela voltar a seguir, a partir de onde está", () => Thumb.Follows, Thumb.FollowChosen);
            StickPart();
            OverPart();
            WordPart();
            for (var i = 0; i < _inks.Length; i++) {
                var k = i;
                _piece.Add(_inks[i] = new ColorField(Tx.T(Thumb.Inks[i])) { showAlpha = false });
                _inks[i].RegisterValueChangedCallback(e => Thumb.Paint(e.newValue, k));
            }
            _piece.Add(_bars0 = new VisualElement());
            AlignPart();
            var act = Wrap(_piece, null);
            act.Add(ForgeTheme.Button("Duplicar", Thumb.Double));
            act.Add(ForgeTheme.Button("Frente", () => Thumb.Raise(1)));
            act.Add(ForgeTheme.Button("Trás", () => Thumb.Raise(-1)));
            act.Add(ForgeTheme.Button("No meio", Thumb.Middle));
            act.Add(ForgeTheme.Button("Espelhar", Thumb.Flip));
            act.Add(ForgeTheme.Button("Apagar", Thumb.Erase));
            act.Add(ForgeTheme.Button("Soltar", () => Thumb.Select(null)));
        }

        private const string KindKey = "GodArtz.Forge.Play.ThumbKind";
        /// <summary>A largura do desenho num botão, a mesma do estilo.</summary>
        private const float TileWide = 82f;
        private readonly List<VisualElement> _grids = new List<VisualElement>();
        private readonly List<(VisualElement art, Action<VisualElement> draw)> _arts = new List<(VisualElement, Action<VisualElement>)>();
        private int _kind, _drawn;

        private void Tile(VisualElement parent, string name, string tip, Func<bool> on, Action click, Action<VisualElement> draw) {
            var b = StillWindow.Picture(name, tip, click, out var art);
            if (on != null) _states.Add((b, on));
            _arts.Add((art, draw));
            parent.Add(b);
        }

        private const string FamilyKey = "GodArtz.Forge.Play.ThumbFamily";
        private VisualElement _types;
        private Label _familyName;
        private int _family;

        /// <summary>Os cinco tipos de um estilo. Os desenhos nascem quando o estilo abre.</summary>
        internal void OpenFamily(int at) {
            _family = Mathf.Clamp(at, 0, ThumbModels.All.Length - 1);
            SessionState.SetInt(FamilyKey, _family);
            _familyName.text = Tx.T("Tipos de " + ThumbModels.All[_family].name);
            _types.Clear();
            var grid = Wrap(_types, null);
            for (var i = 0; i < ThumbModels.Types; i++) {
                var t = ThumbModels.Type(_family, i);
                grid.Add(StillWindow.Picture(t.name, t.note + ". O nome e os selos vêm do seu avatar", () => Thumb.Use(t.build(), true), out var art));
                ThumbView.Mini(art, t.build(), TileWide);
            }
        }

        internal void OpenKind(int at) {
            _kind = at;
            _kindIsOwn = _grids[at] == _pictures;
            if (_kindIsOwn) FillPictures();
            SessionState.SetInt(KindKey, at);
            for (var i = 0; i < _grids.Count; i++) _grids[i].style.display = i == at ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var (button, on) in _states) button.EnableInClassList("forge-on", on());
        }

        /// <summary>Outro avatar: o nome e os selos dos desenhos são dele.</summary>
        internal void Redraw() { _drawn = 0; _kept = _version = -1; }

        /// <summary>Os desenhos nascem aos poucos, para a janela não parar ao abrir.</summary>
        private void Draws() {
            for (var n = 0; n < 6 && _drawn < _arts.Count; n++, _drawn++) {
                var (art, draw) = _arts[_drawn];
                art.Clear();
                draw(art);
            }
            if (_drawn < _arts.Count) schedule.Execute(Draws).ExecuteLater(30);
        }

        /// <summary>A peça escolhida está travada: os ajustes dela não respondem.</summary>
        internal void Hold(bool held) => _piece.SetEnabled(!held);

        private void State(VisualElement parent, string text, string tip, Func<bool> on, Action click) {
            var b = ForgeTheme.Button(text, click);
            b.tooltip = Tx.T(tip);
            parent.Add(b);
            _states.Add((b, on));
        }

        private void Fill() {
            _version = Thumb.Version;
            _list.Clear();
            foreach (var p in Thumb.Pieces.Reverse()) {
                var row = new VisualElement();
                row.AddToClassList("forge-row");
                var also = new Toggle { value = Thumb.IsChosen(p), tooltip = Tx.T("Junta às escolhidas, para mudar várias de uma vez" )};
                also.RegisterValueChangedCallback(_ => Thumb.Join(p));
                row.Add(also);
                var name = ForgeTheme.Button(p.Title, () => Thumb.Select(p));
                name.EnableInClassList("forge-on", Thumb.IsChosen(p));
                name.AddToClassList("forge-grow");
                row.Add(name);
                row.Add(ForgeTheme.Button(p.hidden ? "Mostrar" : "Esconder", () => Thumb.Hide(p)));
                row.Add(ForgeTheme.Button("Apagar", () => Thumb.Remove(p)));
                _list.Add(row);
            }
            if (Thumb.Pieces.Count == 0) _list.Add(ForgeTheme.Text("Nenhuma peça. Comece por um modelo.", "forge-hint"));
            var s = Thumb.Selected;
            _piece.style.display = s == null ? DisplayStyle.None : DisplayStyle.Flex;
            // A moldura que enche a foto não tem para onde ir.
            _follow.style.display = Thumb.Follow && Thumb.Chosen.Any(p => !p.locked && Thumb.Able(p)) ? DisplayStyle.Flex : DisplayStyle.None;
            var many = Thumb.Chosen.Count;
            _title.text = Tx.T(many > 1 ? many + " peças escolhidas" : "Peça escolhida");
            if (_of != s || _knobs != Thumb.Knobs) {
                _of = s;
                _knobs = Thumb.Knobs;
                _bars0.Clear();
                _bars.Clear();
                foreach (var k in Thumb.Knobs) { var row = new KnobRow(k); _bars0.Add(row); _bars.Add(row); }
            }
            FillGroup();
            FillStick();
            FillOver();
            FillWords();
            if (s == null) return;
            // Um texto e uma imagem só têm uma cor, além do contorno e da sombra.
            var only = Thumb.Chosen.All(p => p.kind == ThumbKind.Text);
            _inks[0].label = Tx.T(only ? "Cor do texto" : Thumb.Chosen.All(p => p.kind == ThumbKind.Picture) ? "Tom da imagem" : Thumb.Inks[0]);
            _inks[1].style.display = Thumb.OneInk ? DisplayStyle.None : DisplayStyle.Flex;
            for (var i = 0; i < _inks.Length; i++) _inks[i].SetValueWithoutNotify(Thumb.InkOf(s, i));
        }

        private void Mine() {
            _kept = Thumb.KeptVersion;
            _mine.Clear();
            var name = new TextField(Tx.T("Meus modelos")) { tooltip = Tx.T("Nome do modelo novo" )};
            var row = new VisualElement();
            row.AddToClassList("forge-row");
            name.AddToClassList("forge-grow");
            row.Add(name);
            row.Add(ForgeTheme.Button("Guardar", () => Thumb.Keep(name.value.Trim())));
            _mine.Add(row);
            var grid = Wrap(_mine, null);
            for (var i = 0; i < Thumb.Mine.Count; i++) {
                var k = i;
                var b = StillWindow.Picture(Thumb.Mine[i].name, "Usar este modelo seu", () => Thumb.UseMine(k), out var art);
                ThumbView.Mini(art, Thumb.Read(Thumb.Mine[i].json), TileWide);
                var gone = ForgeTheme.Button("Apagar", () => Thumb.Forget(k));
                gone.tooltip = Tx.T("Apaga este modelo guardado");
                gone.AddToClassList("forge-tile-button");
                b.Add(gone);
                grid.Add(b);
            }
        }

        public override void Tick(PlaySession s) {
            var m = s.Walk?.Model;
            var here = m != null && Studio.Inside;
            _hint.text = Tx.T(s.Walk?.UsesRoom != true ? "Precisa da sala do Forge e do modo Andar." : here ? "Moldura, nome e selos por cima da foto do estúdio. Para arrastar as peças, use a foto dentro dele." : "Entre no estúdio para montar a thumbnail.");
            _all.style.display = here ? DisplayStyle.Flex : DisplayStyle.None;
            // A prévia acabada pesa um pouco mais: só enquanto esta parte está à vista.
            if (m != null && here && panel != null && worldBound.width > 0f) m.Watched = true;
            if (!here) return;
            if (_seen != m) { Redraw(); _seen = m; _version = _kept = -1; _of = null; _photo.style.backgroundImage = Background.FromRenderTexture(m.Camera.Preview); }
            _photo.MarkDirtyRepaint();
            Refresh();
        }

        /// <summary>As listas, os botões e as barras como as peças estão agora.</summary>
        internal void Refresh() {
            if (_version != Thumb.Version) Fill();
            if (_kept != Thumb.KeptVersion) Mine();
            if (_kindIsOwn && Time.realtimeSinceStartup - _own > 2f) FillPictures();
            if (_drawn == 0) Draws();
            _undo.SetEnabled(Thumb.CanUndo);
            _redo.SetEnabled(Thumb.CanRedo);
            foreach (var (button, on) in _states) button.EnableInClassList("forge-on", on());
            foreach (var (id, button) in _badges) {
                button.EnableInClassList("forge-on", Thumb.HasBadge(id));
                button[0].MarkDirtyRepaint();
                button.tooltip = Tx.T(AvatarTraits.Reason(id));
            }
            foreach (var b in _bars) b.Tick();
        }
    }
}
