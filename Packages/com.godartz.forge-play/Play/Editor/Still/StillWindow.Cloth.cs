using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A aba Roupas: clicar numa peça na foto, tirar, mover, trocar a textura, e os botões do menu do avatar.</summary>
    public sealed partial class StillWindow {
        private const int ClothPage = 8;

        private VisualElement _pieces, _chosen, _menus;
        private TextField _pieceFind;
        private Image _glow;
        private Label _tag;
        private Texture2D _rim;
        /// <summary>O contorno é de antes da última mudança.</summary>
        private bool _stale;
        /// <summary>Um botão do mouse está apertado na foto; e ele leva a peça escolhida.</summary>
        private bool _carried;
        private bool Holding { get; set; }
        private bool _skins;
        private (int who, string piece) _under = (-1, "");
        private Vector2 _took;
        private int _haul;
        private readonly Dictionary<string, Texture2D> _portraits = new Dictionary<string, Texture2D>();
        private readonly List<(string key, int who, string piece, Image to)> _wanted = new List<(string, int, string, Image)>();

        /// <summary>A foto responde às roupas.</summary>
        internal bool Dressing => !_flat && !_clean && _tab == ClothPage && _stage != null && _stage.Alive && _shot != null;
        internal string Chosen => _openPiece;

        // Na foto --------------------------------------------------------------------------

        private void Glow(VisualElement view) {
            view.Insert(0, _glow = new Image { scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore });
            _glow.style.position = Position.Absolute;
            _glow.style.left = _glow.style.right = _glow.style.top = _glow.style.bottom = 0f;
            view.Add(_tag = new Label { pickingMode = PickingMode.Ignore });
            _tag.AddToClassList("forge-bone-tag");
            _tag.style.display = DisplayStyle.None;
            _paints.Add(() => { if (!Dressing) Off(); _glow.style.display = Dressing ? DisplayStyle.Flex : DisplayStyle.None; });
        }

        /// <summary>O contorno e as miniaturas, um pouco por vez, com a foto já pronta.</summary>
        private void Dress() {
            if (!Dressing) return;
            if (_stale && !Holding) {
                _stale = false;
                Rim();
            }
            var start = EditorApplication.timeSinceStartup;
            var any = false;
            while (_wanted.Count > 0 && !Holding && EditorApplication.timeSinceStartup - start < 0.03) {
                var (key, who, piece, to) = _wanted[0];
                _wanted.RemoveAt(0);
                if (!_portraits.TryGetValue(key, out var image) && who < _stage.Sitters.Count) _portraits[key] = image = _stage.Portrait(who, piece);
                to.image = image;
                any = true;
            }
            if (any) Repaint();
        }

        private void Rim() {
            if (_openPiece == "" && _under.who < 0) { _glow.image = null; return; }
            if (_rim == null) _rim = new Texture2D(StillStage.MapWide, StillStage.MapHigh, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            _stage.Mark(_rim, (Mathf.Min(Who, _stage.People - 1), _openPiece), _under);
            _glow.image = _rim;
            _glow.MarkDirtyRepaint();
        }

        private void Unthumb() {
            foreach (var p in _portraits.Values) if (p != null) DestroyImmediate(p);
            _portraits.Clear();
            _wanted.Clear();
            if (_rim != null) DestroyImmediate(_rim);
            if (_glow != null) _glow.image = null;
            _under = (-1, "");
        }

        /// <param name="at">De 0 a 1 na foto; <paramref name="local"/> em pontos da janela.</param>
        internal void Over(Vector2 at, Vector2 local) {
            var had = _under;
            _under = _stage.PieceAt(at, out var who, out var piece) ? (who, piece) : (-1, "");
            var p = _under.who < 0 ? null : _stage.Sitters[who].Find(piece);
            _tag.style.display = p == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (p != null) {
                _tag.text = Tx.T(p.name + (who == Who && piece == _openPiece ? " · arraste para levar" : ""));
                _tag.style.left = Mathf.Min(local.x + 14f, Mathf.Max(0f, _view.layout.width - 190f));
                _tag.style.top = Mathf.Max(0f, local.y - 26f);
            }
            if (had != _under) _stale = true;
        }

        private void Off() {
            if (_tag == null) return;
            _tag.style.display = DisplayStyle.None;
            if (_under.who < 0) return;
            _under = (-1, "");
            _stale = true;
        }

        /// <summary>Apertar em cima da peça já escolhida pega nela. Em outra, o arrasto continua a ser da câmera.</summary>
        internal void Seize(Vector2 at) {
            _carried = _openPiece != "" && _stage.PieceAt(at, out var who, out var piece) && who == Who && piece == _openPiece;
            (_took, _haul) = (at, _haul + 1);
        }

        internal void Haul(Vector2 at) {
            var by = _stage.Slide(Who, _openPiece, at - _took);
            _took = at;
            _glow.image = null;
            _tag.style.display = DisplayStyle.None;
            var id = _openPiece;
            Each("levar peça " + _haul, (s, i) => {
                var m = s.One(i).MoveOf(id, true);
                m.at = Vector3.ClampMagnitude(m.at + by, 3f);
            }, false);
        }

        internal void Grow(float way) {
            var id = _openPiece;
            Each("levar peça " + _haul, (s, i) => { var m = s.One(i).MoveOf(id, true); m.size = Mathf.Clamp(m.size * Mathf.Pow(1.05f, way), 0.2f, 4f); }, false);
        }

        internal void Click(Vector2 at) {
            if (!_stage.PieceAt(at, out var who, out var piece)) { Open(""); return; }
            if (who != Who) Choose(who);
            Open(piece);
        }

        /// <summary>Escolhe uma peça. Vazio: larga.</summary>
        internal void Open(string piece) {
            if (_openPiece != piece) _skins = false;
            _openPiece = piece;
            _stale = true;
            Pieces();
        }

        // Vestir e tirar -------------------------------------------------------------------

        private bool Shown(StillSitter.Piece p) => Them.Menu.Wear(One).shown.Contains(p.id);

        internal void Toggle(StillSitter.Piece p) => Show(p, !Shown(p));

        /// <summary>Põe ou tira só esta peça. O que o menu já faria sozinho não fica anotado.</summary>
        internal void Show(StillSitter.Piece p, bool on) {
            Each(null, (s, i) => {
                var one = s.One(i);
                one.on.Remove(p.id);
                one.off.Remove(p.id);
                if (_stage.Sitters[i].Menu.Wear(one).shown.Contains(p.id) != on) (on ? one.on : one.off).Add(p.id);
            }, false);
            Pieces();
        }

        /// <summary>Aperta um botão do menu do avatar, só na foto.</summary>
        internal void Push(StillMenu.Item item, float value) {
            Each(item.slider ? "menu " + item.id : null, (s, i) => {
                var menu = _stage.Sitters[i].Menu;
                var same = menu.items.Find(k => k.id == item.id && k.name == item.name && Mathf.Approximately(k.value, item.value));
                if (same != null) menu.Set(same, s.One(i), value);
            }, false);
            if (!item.slider) Pieces();
        }

        // Página ---------------------------------------------------------------------------

        private void PiecePage(VisualElement page) {
            page.Add(ForgeTheme.Text("Clique na roupa, na foto ou aqui. Vale só na foto: o avatar e os materiais dele não mudam.", "forge-hint"));
            page.Add(_chosen = new VisualElement());
            page.Add(_menus = new VisualElement());
            page.Add(ForgeTheme.Text("Todas as peças", "forge-section"));
            page.Add(_pieceFind = new TextField(Tx.T("Buscar")) { tooltip = Tx.T("Parte do nome da peça ou do objeto em que ela está") });
            _pieceFind.RegisterValueChangedCallback(_ => Pieces());
            page.Add(_pieces = new VisualElement());
            _pieces.AddToClassList("forge-wrap");
            var none = Press("Roupa como na cena", "Desfaz o que foi mudado nesta aba: menu, peças, lugares e materiais", () => { Each(null, (s, i) => s.One(i).Redress(), false); Pieces(); });
            Wrap(page).Add(none);
            _paints.Add(() => none.SetEnabled(_shot != null && One.Redone));
        }

        private string PortraitKey(StillSitter.Piece p) => One.avatar + "|" + p.id + "|" + string.Join(",", One.swaps.Where(w => w.piece == p.id).Select(w => w.slot + ":" + (w.material != null ? w.material.GetInstanceID() : 0) + ":" + (w.texture != null ? w.texture.GetInstanceID() : 0)));

        private Image Portrait(StillSitter.Piece p, string style) {
            var image = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.AddToClassList(style);
            var key = PortraitKey(p);
            if (_portraits.TryGetValue(key, out var made)) image.image = made;
            else _wanted.Add((key, Mathf.Clamp(Who, 0, _stage.Sitters.Count - 1), p.id, image));
            return image;
        }

        private static VisualElement Tile(Image image, string name, string tip, bool on, Action click) {
            var tile = new Button(click) { tooltip = Tx.T(tip), text = "" };
            tile.AddToClassList("forge-tile");
            tile.EnableInClassList("forge-tile--on", on);
            tile.Add(image);
            var text = ForgeTheme.Text(name, "forge-tile-name");
            text.pickingMode = PickingMode.Ignore;
            tile.Add(text);
            return tile;
        }

        /// <summary>O nome de uma peça é do avatar: não entra na tradução.</summary>
        private static void Raw(Label l, string name) {
            if (l == null) return;
            l.name = Tx.Own;
            l.text = name;
        }

        private void Pieces() {
            if (_pieces == null || _stage == null) return;
            _wanted.Clear();
            _bars.RemoveAll(b => b.row.userData as string == "roupa");
            _states.RemoveAll(s => s.button.userData as string == "roupa");
            if (_openPiece != "" && Them.Find(_openPiece) == null) _openPiece = "";
            _stale = true;
            Card();
            Menus();
            _pieces.Clear();
            var find = _pieceFind.value.Trim();
            var worn = Them.Menu.Wear(One);
            // O que se vê vem primeiro.
            foreach (var p in Them.pieces.OrderByDescending(p => worn.shown.Contains(p.id))) {
                if (find != "" && p.name.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0 && p.home.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var on = worn.shown.Contains(p.id);
                var tile = Tile(Portrait(p, "forge-tile-image"), p.name, p.id + (on ? "" : ". Fora da foto"), p.id == _openPiece, () => Open(p.id == _openPiece ? "" : p.id));
                Raw(tile.Q<Label>(null, "forge-tile-name"), p.name);
                tile.EnableInClassList("forge-tile--off", !on);
                var eye = Press(on ? "Tirar" : "Pôr", on ? "Tira só esta peça da foto" : "Põe esta peça na foto", () => Toggle(p));
                eye.AddToClassList("forge-tile-button");
                tile.Add(eye);
                _pieces.Add(tile);
            }
            if (_pieces.childCount == 0) _pieces.Add(ForgeTheme.Text("Nenhuma peça com esse nome.", "forge-hint"));
            foreach (var (row, _) in _bars) if (row.userData as string == "roupa") row.Tick();
        }

        private void Bar(VisualElement to, string name, float min, float max, float normal, float step, string unit, Func<StillOne, float> get, Action<StillOne, float> set, string tip) {
            BarOf(to, name, min, max, normal, step, unit, get, set, tip, null, 1f, false);
            _bars[_bars.Count - 1].row.userData = "roupa";
        }

        /// <summary>A peça escolhida: tirar, botões do menu que mandam nela, lugar e materiais.</summary>
        private void Card() {
            _chosen.Clear();
            var p = _openPiece == "" ? null : Them.Find(_openPiece);
            if (p == null) return;
            var box = ForgeTheme.Card(p.name);
            Raw(box.Q<Label>(null, "forge-card-title"), p.name);
            _chosen.Add(box);
            var head = new VisualElement();
            head.AddToClassList("forge-row");
            box.Add(head);
            head.Add(Portrait(p, "forge-piece-image"));
            var side = new VisualElement();
            side.AddToClassList("forge-grow");
            head.Add(side);
            var on = Shown(p);
            side.Add(ForgeTheme.Text((p.home == "" ? "" : "Em " + p.home + ". ") + (on ? "Na foto." : "Fora da foto."), "forge-hint"));
            var act = Wrap(side);
            act.Add(Press(on ? "Tirar só esta" : "Pôr na foto", on ? "Tira a peça. Se um botão do menu esconde ou mostra o corpo debaixo dela, a forma do corpo acompanha. Tecla Delete" : "Mostra a peça na foto", () => Toggle(p)));
            act.Add(Lit_(Press("Materiais", "Trocar material ou textura desta peça, só na foto", () => { _skins = !_skins; Pieces(); }), _skins));
            act.Add(Press("Soltar", "Deixa de escolher a peça. Tecla Esc", () => Open("")));
            var by = Them.Menu.items.Where(i => !i.slider && i.pieces.Contains(p.id)).ToList();
            if (by.Count > 0) {
                var menu = Wrap(box, "No menu, quem manda nela");
                foreach (var i in by) menu.Add(MenuButton(i));
            }
            box.Add(ForgeTheme.Text("Lugar", "forge-section"));
            StillShot.Move Of(StillOne s) => s.MoveOf(p.id);
            StillShot.Move New(StillOne s) => s.MoveOf(p.id, true);
            Bar(box, "Para o lado", -50f, 50f, 0f, 0.5f, "%", s => (Of(s)?.at.x ?? 0f) * 100f, (s, v) => New(s).at.x = v / 100f, "Em partes da altura dos olhos. A peça continua presa ao corpo");
            Bar(box, "Altura", -50f, 50f, 0f, 0.5f, "%", s => (Of(s)?.at.y ?? 0f) * 100f, (s, v) => New(s).at.y = v / 100f, "Em partes da altura dos olhos");
            Bar(box, "Para a frente", -50f, 50f, 0f, 0.5f, "%", s => (Of(s)?.at.z ?? 0f) * 100f, (s, v) => New(s).at.z = v / 100f, "Em partes da altura dos olhos");
            Bar(box, "Girar", -180f, 180f, 0f, 1f, "°", s => Of(s)?.turn.y ?? 0f, (s, v) => New(s).turn.y = v, "Em volta dela mesma");
            Bar(box, "Inclinar", -180f, 180f, 0f, 1f, "°", s => Of(s)?.turn.z ?? 0f, (s, v) => New(s).turn.z = v, "Para um lado ou para o outro");
            Bar(box, "Tombar", -180f, 180f, 0f, 1f, "°", s => Of(s)?.turn.x ?? 0f, (s, v) => New(s).turn.x = v, "Para a frente ou para trás");
            Bar(box, "Tamanho", 20f, 400f, 100f, 1f, "%", s => (Of(s)?.size ?? 1f) * 100f, (s, v) => New(s).size = v / 100f, "Também com a roda do mouse, enquanto arrasta a peça");
            Wrap(box).Add(Press("De volta ao lugar", "A peça volta para onde o avatar a tem", () => { Each(null, (s, i) => s.One(i).moves.RemoveAll(m => m.piece == p.id), false); Pieces(); }));
            if (_skins) Skins(box, p);
        }

        private static Button Lit_(Button b, bool on) { b.EnableInClassList("forge-on", on); return b; }

        private Button MenuButton(StillMenu.Item i) {
            var on = Them.Menu.Now(i, One) > 0f;
            return Lit_(Press(i.name, (i.folder == "" ? "" : i.folder + ". ") + "Botão do " + (i.tool == "Menu" ? "menu do avatar" : i.tool) + ". Aceso: ligado, como no jogo", () => Push(i, on ? 0f : 1f)), on);
        }

        /// <summary>Os botões do menu do avatar que mudam peças, formas ou cores, nas pastas em que estão no jogo.</summary>
        private void Menus() {
            _menus.Clear();
            var menu = Them.Menu;
            if (menu.items.Count == 0) {
                _menus.Add(ForgeTheme.Text("Este avatar não tem botão de menu que mude peças. Use as peças abaixo.", "forge-hint"));
                Missed(menu);
                return;
            }
            _menus.Add(ForgeTheme.Text("Botões do menu do avatar", "forge-section"));
            foreach (var shelf in menu.items.GroupBy(i => i.folder)) {
                if (shelf.Key != "") _menus.Add(ForgeTheme.Text(shelf.Key.Replace("/", " › "), "forge-hint"));
                var tiles = new VisualElement();
                tiles.AddToClassList("forge-wrap");
                _menus.Add(tiles);
                foreach (var i in shelf) {
                    if (i.slider) {
                        var row = new KnobRow(new Knob { name = i.name, min = 0f, max = 100f, normal = i.usual * 100f, step = 1f, unit = "%", tip = "Barra do menu do avatar", get = () => _shot == null ? 0f : menu.Now(i, One) * 100f, set = v => Push(i, v / 100f) }) { userData = "roupa" };
                        _bars.Add((row, null));
                        _menus.Add(row);
                        continue;
                    }
                    var piece = i.pieces.Select(Them.Find).FirstOrDefault(p => p != null);
                    var on = menu.Now(i, One) > 0f;
                    if (i.icon == null && piece == null) { tiles.Add(MenuButton(i)); continue; }
                    Image image;
                    if (i.icon != null) { image = new Image { image = i.icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore }; image.AddToClassList("forge-tile-image"); }
                    else image = Portrait(piece, "forge-tile-image");
                    var does = i.pieces.Count > 0 ? (i.pieces.Count == 1 ? "1 peça" : i.pieces.Count + " peças") + (i.shapes ? " e a forma do corpo" : "") : i.shapes ? "a forma do corpo" : "materiais";
                    tiles.Add(Tile(image, i.name, $"Muda {does}. Botão do {(i.tool == "Menu" ? "menu do avatar" : i.tool)}. {(on ? "Ligado" : "Desligado")}, como no jogo", on, () => Push(i, on ? 0f : 1f)));
                }
            }
            Missed(menu);
        }

        private void Missed(StillMenu menu) {
            if (menu.missed.Count > 0) _menus.Add(ForgeTheme.Text("Não entendi: " + string.Join("; ", menu.missed.Take(4)) + ". Esses botões só funcionam no Play.", "forge-hint"));
        }

        private void Skins(VisualElement box, StillSitter.Piece p) {
            var worn = Them.Menu.Wear(One).materials;
            for (var i = 0; i < p.materials.Length; i++) {
                var k = i;
                var home = worn.TryGetValue((p.renderer, i), out var by) ? by : p.materials[i];
                var had = One.SwapOf(p.id, i);
                var now = had?.material != null ? had.material : home;
                var paints = StillSitter.Paints(now);
                var shows = had?.texture != null ? had.texture : paints ? now.mainTexture : null;
                box.Add(ForgeTheme.Text(p.materials.Length == 1 ? "Material" : "Material " + (i + 1), "forge-section"));
                var row = new VisualElement();
                row.AddToClassList("forge-row");
                box.Add(row);
                var image = new Image { image = shows, scaleMode = ScaleMode.ScaleToFit, tooltip = Tx.T("A textura que está na peça") };
                image.AddToClassList("forge-skin-image");
                row.Add(image);
                var side = new VisualElement();
                side.AddToClassList("forge-grow");
                row.Add(side);
                var skin = new ObjectField { objectType = typeof(Material), allowSceneObjects = false, value = now, tooltip = Tx.T("Material") };
                skin.RegisterValueChangedCallback(e => { Each(null, (s, w) => s.One(w).SwapOf(p.id, k, true).material = e.newValue == home ? null : e.newValue as Material, false); Pieces(); });
                side.Add(skin);
                if (paints) {
                    var paint = new ObjectField { objectType = typeof(Texture), allowSceneObjects = false, value = shows, tooltip = Tx.T("Textura principal") };
                    paint.RegisterValueChangedCallback(e => { Each(null, (s, w) => s.One(w).SwapOf(p.id, k, true).texture = e.newValue == now.mainTexture ? null : e.newValue as Texture, false); Pieces(); });
                    side.Add(paint);
                }
                side.Add(Press("Voltar ao do avatar", "Tira a troca deste material", () => { Each(null, (s, w) => s.One(w).swaps.RemoveAll(x => x.piece == p.id && x.slot == k), false); Pieces(); }));
            }
        }
    }
}
