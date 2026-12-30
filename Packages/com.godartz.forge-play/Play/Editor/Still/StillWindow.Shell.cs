using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A moldura da janela: ferramentas à esquerda, a foto no meio, opções e camadas à direita.</summary>
    public sealed partial class StillWindow {
        /// <summary>As ferramentas, na ordem da coluna. Um vão separa quem posa, a cena e o que vai por cima.</summary>
        private static readonly (int page, Glyph icon)[][] Tools = {
            new[] { (0, Glyph.Magic) },
            new[] { (1, Glyph.Person), (2, Glyph.Face), (ClothPage, Glyph.Shirt) },
            new[] { (3, Glyph.Camera), (4, Glyph.Picture), (5, Glyph.Sun) },
            new[] { (FramePage, Glyph.Letters), (9, Glyph.Outline), (6, Glyph.Filter), (ThemePageAt, Glyph.Palette) }
        };
        private static readonly Color Dark = new Color(0.09f, 0.09f, 0.1f);

        private VisualElement _rail, _center, _bar, _held0;
        private VisualElement _crowd;
        private ScrollView _options;
        private Label _title, _about, _heldText;
        private Button _heldFree;
        private bool? _row;

        // Montar ---------------------------------------------------------------------------

        protected override void Build(VisualElement body) {
            _states.Clear();
            _bars.Clear();
            _paints.Clear();
            _live.Clear();
            _row = null;
            TopBar(body);
            _main = new VisualElement();
            _main.AddToClassList("forge-photo-main");
            body.Add(_main);
            Rail();
            Center();
            Side();
            Go(_tab);
            body.RegisterCallback<GeometryChangedEvent>(e => Arrange(e.newRect.width, e.newRect.height));
            Keys(body);
            _failed = false;
            if (_stage != null) { Fill(); Paint(); }
            _dirty = true;
        }

        private void TopBar(VisualElement body) {
            var top = new VisualElement();
            top.AddToClassList("forge-row");
            top.style.flexShrink = 0f;
            body.Add(top);
            _who = Tx.Drop(new DropdownField { tooltip = Tx.T("Avatar que vai ser fotografado") });
            _who.AddToClassList("forge-avatar");
            _who.RegisterValueChangedCallback(_ => {
                if (_who.index < 0 || _who.index >= _avatars.Length || _avatars[_who.index] == _avatar) return;
                _avatar = _avatars[_who.index];
                // Peças e formas são do avatar anterior.
                if (_shot != null) foreach (var one in _shot.Everyone) if (one.avatar == "") one.Undress();
                _base = _first = "";
                _past.Clear();
                _next.Clear();
                Restart();
            });
            top.Add(_who);
            top.Add(Tool(Glyph.Reset, "", "Atualizar: faz outra cópia, com o avatar como está agora na cena. A foto fica como está", Restart));
            top.Add(Tool(Glyph.Play, "Estúdio", "Entra no Play já dentro do Estúdio, para o que precisa dele: cabelo e roupa com física, menu do avatar, gestos do FX, elenco livre e plataforma girando", () => { if (_avatar != null) ForgePlayLauncher.StartStudio(_avatar); }));
            top.Add(_save = ForgeTheme.Button("Salvar foto", () => Save(ModelCamera.Folder), true));
            _save.AddToClassList("forge-tool");
            _save.tooltip = Tx.T("Grava em " + ModelCamera.Folder + ". Ctrl S");
        }

        /// <summary>Um botão com ícone, e nome quando há lugar para ele.</summary>
        /// <param name="on">Quando ele fica aceso. O ícone escurece junto.</param>
        private Button Tool(Glyph icon, string text, string tip, Action click, Func<bool> on = null) {
            var b = Press("", tip, click);
            b.AddToClassList("forge-tool");
            var art = new MenuGlyph(icon);
            art.AddToClassList("forge-tool-icon");
            b.Add(art);
            if (text != "") {
                var name = ForgeTheme.Text(text, "forge-tool-name");
                name.pickingMode = PickingMode.Ignore;
                b.Add(name);
            }
            if (on != null) _paints.Add(() => {
                var lit = _shot != null && on();
                b.EnableInClassList("forge-on", lit);
                art.Tint = lit ? Dark : Color.white;
            });
            return b;
        }

        private void Rail() {
            _main.Add(_rail = new VisualElement());
            _rail.AddToClassList("forge-rail");
            for (var g = 0; g < Tools.Length; g++) {
                if (g > 0) {
                    var gap = new VisualElement();
                    gap.AddToClassList("forge-rail-gap");
                    _rail.Add(gap);
                }
                foreach (var (page, icon) in Tools[g]) {
                    var k = page;
                    var b = Tool(icon, Tabs[k], Tabs[k] + ": " + TabNotes[k], () => Go(k), () => _tab == k);
                    b.name = "ferramenta-" + k;
                    b.AddToClassList("forge-rail-tool");
                    _rail.Add(b);
                }
            }
        }

        private void Center() {
            _main.Add(_center = new VisualElement());
            _center.AddToClassList("forge-photo-center");
            _center.Add(_bar = new VisualElement());
            _bar.AddToClassList("forge-photo-bar");
            _bar.Add(_undo = Tool(Glyph.Undo, "", "Desfazer: volta a última mudança. Ctrl Z", Undo));
            _bar.Add(_redo = Tool(Glyph.Undo, "", "Refazer: faz de novo o que foi desfeito. Ctrl Y", Redo));
            _redo.Q<MenuGlyph>().style.scale = new Scale(new Vector3(-1f, 1f, 1f));
            Gap(_bar);
            var frames = new VisualElement();
            frames.AddToClassList("forge-row");
            _bar.Add(frames);
            // Enquadrar é da câmera: nas ferramentas de texto ela está travada.
            _paints.Add(() => frames.SetEnabled(!_flat));
            for (var i = 0; i < PhotoCamera.FrameNames.Length; i++) {
                var f = (PhotoFrame)i;
                State(frames, PhotoCamera.FrameNames[i], $"Enquadra e zera os ajustes da câmera. Tecla {i + 1}", () => _shot.frame == f && _shot.angle == "", s => s.Frame(f)).AddToClassList("forge-tool");
            }
            var room = new VisualElement();
            room.style.flexGrow = 1f;
            _bar.Add(room);
            _bar.Add(Tool(Glyph.Eye, "Só a foto", "Esconde ossos, linhas e seleções, para ver como a foto vai ficar. Tecla H", CleanView, () => _clean));
            _bar.Add(Tool(Glyph.Info, "Atalhos", "Mostra o que cada tecla e cada botão do mouse faz. Tecla F1", () => ShowKeys(!KeysShown), () => KeysShown));

            _center.Add(_empty = ForgeTheme.Text("", "forge-hint"));
            _frame = new VisualElement();
            _frame.AddToClassList("forge-photo-frame");
            _center.Add(_frame);
            _frame.Add(_view = new Image { scaleMode = ScaleMode.StretchToFill, });
            _view.focusable = true;
            _view.Add(_rig = new StillRig(() => _stage, () => _shot, Change) { Picked = OnBone, Bones = () => Boning });
            Glow(_view);
            Pinned(_view);
            Ropes(_view);
            _view.Add(_mode = ForgeTheme.Text("", "forge-mode-tag"));
            _mode.pickingMode = PickingMode.Ignore;
            KeyList(_frame);
            _center.Add(_how = ForgeTheme.Text("", "forge-hint"));
            _frame.RegisterCallback<GeometryChangedEvent>(e => Fit());
            Drags();

            var done = new VisualElement();
            done.AddToClassList("forge-wrap");
            _center.Add(done);
            done.Add(_confirm = Press("Confirmar", "O que se vê agora vira o ponto de volta. O filtro e os ícones confirmados continuam ao trocar de foto pronta. Aceso: há edição nova", Confirm));
            done.Add(_all = Press("Desfazer tudo", "Volta ao último Confirmar, à última foto pronta ou ao começo. Desfazer traz a edição de volta", UndoAll));
            done.Add(Press("Tudo do início", "A foto como quem acaba de abrir, sem nada confirmado. Desfazer traz de volta", Fresh));
            foreach (var b in done.Children()) b.AddToClassList("forge-tool");
            _center.Add(_status = ForgeTheme.Text("", "forge-hint"));
        }

        private static void Gap(VisualElement to) {
            var gap = new VisualElement();
            gap.AddToClassList("forge-bar-gap");
            to.Add(gap);
        }

        private void Side() {
            _main.Add(_side = new VisualElement());
            _side.AddToClassList("forge-photo-side");
            var head = new VisualElement();
            head.AddToClassList("forge-photo-head");
            _side.Add(head);
            head.Add(_title = ForgeTheme.Text("", "forge-title"));
            head.Add(_about = ForgeTheme.Text("", "forge-hint"));
            HeldBar(_side);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = scroll.style.flexShrink = 1f;
            scroll.style.flexBasis = 0f;
            _side.Add(scroll);
            // Numa janela baixa, quem está escolhido rola com as opções.
            _crowd = CrowdBar(_side);
            _crowd.PlaceBehind(scroll);
            _options = scroll;
            for (var i = 0; i < Tabs.Length; i++) scroll.Add(_pages[i] = new VisualElement());
            foreach (var (at, build) in new (int, Action<VisualElement>)[] {
                (0, MixPages), (1, PosePage), (2, FacePage), (3, CameraPage), (4, BackPage), (LampPage, LightPage), (6, FinishPage),
                (FramePage, p => p.Add(_thumbs = new ThumbBox(true) { Body = () => _avatar != null ? _avatar.gameObject : null })), (ClothPage, PiecePage), (9, LinePage), (ThemePageAt, ThemePage)
            }) {
                _building = at;
                build(_pages[at]);
            }
            LayerPanel(_side);
        }

        // Travada ou escondida ---------------------------------------------------------------

        private static StillLayer? LayerOf(int page) => page == 6 ? StillLayer.Filters : page == 9 ? StillLayer.Line : page == 5 ? StillLayer.Lights : page == 4 ? StillLayer.Back : (StillLayer?)null;
        private static bool OfPerson(int page) => page == 1 || page == 2 || page == ClothPage;

        /// <summary>Quem mexe numa camada escondida ou travada precisa saber por que nada muda.</summary>
        private void HeldBar(VisualElement parent) {
            parent.Add(_held0 = new VisualElement());
            _held0.AddToClassList("forge-strip");
            _held0.Add(_heldText = ForgeTheme.Text("", "forge-strip-text"));
            _held0.Add(_heldFree = Press("", "", () => {
                if (LayerOf(_tab) is { } l) { if (_shot.Locked(l)) LayerLock(l); else LayerHide(l); }
                else if (OfPerson(_tab)) { if (One.held) PersonLock(Who); else PersonHide(Who); }
                else foreach (var p in Thumb.Chosen.ToList()) { if (p.locked) Thumb.Lock(p); else if (p.hidden) Thumb.Hide(p); }
            }));
            _paints.Add(() => {
                var (held, off) = (false, false);
                if (_shot != null) {
                    if (LayerOf(_tab) is { } l) (held, off) = (_shot.Locked(l), _shot.Off(l));
                    else if (OfPerson(_tab)) (held, off) = (One.held, One.hidden);
                    else if (_tab == FramePage && Thumb.Selected is { } p) (held, off) = (p.locked, p.hidden);
                }
                _held0.style.display = held || off ? DisplayStyle.Flex : DisplayStyle.None;
                _heldText.text = Tx.T(held ? "Camada travada: nada aqui muda" : "Camada escondida: ela não sai na foto");
                _heldFree.text = Tx.T(held ? "Destravar" : "Mostrar");
                for (var i = 0; i < _pages.Length; i++) if (LayerOf(i) != null || OfPerson(i)) _pages[i].SetEnabled(!held || i != _tab);
                _thumbs.Hold(_tab == FramePage && held);
            });
        }

        // Tamanho da janela ------------------------------------------------------------------

        /// <summary>Larga: três colunas. Estreita: a foto em cima, as ferramentas numa linha e as opções embaixo.</summary>
        private void Arrange(float wide, float tall) {
            var row = wide >= 700f;
            var close = tall < 680f;
            if (_row != row) {
                (_row, _short) = (row, close);
                _main.EnableInClassList("forge-photo-main--thin", !row);
                _rail.RemoveFromHierarchy();
                _main.Insert(row ? 0 : 1, _rail);
                FoldLayers();
            } else if (_short != close) { _short = close; FoldLayers(); }
            var low = !row && tall < 600f;
            if ((_crowd.parent != _side) != low) { _crowd.RemoveFromHierarchy(); if (low) _options.Insert(0, _crowd); else { _side.Add(_crowd); _crowd.PlaceBehind(_options); } }
            _status.EnableInClassList("forge-one-line", low);
            if (rootVisualElement.Q(null, "forge-subtitle") is { } sub) sub.style.display = low ? DisplayStyle.None : DisplayStyle.Flex;
            _rail.EnableInClassList("forge-rail--short", row ? tall < 620f : wide < 600f);
            _bar.EnableInClassList("forge-photo-bar--bare", !row && wide < 520f || row && wide < 900f);
            _how.style.display = row || tall >= 640f ? DisplayStyle.Flex : DisplayStyle.None;
            _about.style.display = row && tall >= 480f ? DisplayStyle.Flex : DisplayStyle.None;
            _frame.style.height = row ? new StyleLength(StyleKeyword.Auto) : new StyleLength(Mathf.Min(wide * 0.75f, tall * (low ? 0.33f : 0.38f)));
            _side.style.width = row ? new StyleLength(Mathf.Clamp(wide * 0.31f, 296f, 440f)) : new StyleLength(StyleKeyword.Auto);
            Fit();
        }

        /// <summary>A foto inteira, sempre em 4:3.</summary>
        private void Fit() {
            float w = _frame.layout.width, h = _frame.layout.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w < 10f || h < 10f) return;
            var wide = Mathf.Floor(Mathf.Min(w, h * 4f / 3f));
            if (Mathf.Abs(_view.layout.width - wide) < 0.5f) return;
            _view.style.width = wide;
            _view.style.height = wide * 0.75f;
            _dirty = true;
        }

        // Trocar de ferramenta ---------------------------------------------------------------

        private static bool IsFlat(int page) => page == FramePage || page == 6;

        /// <summary>Troca o que a foto e os ajustes mexem. Cada lado volta à ferramenta em que estava.</summary>
        internal void Mode(bool flat) {
            if (_flat == flat) return;
            _flat = flat;
            Go(_tab == 0 ? 0 : flat ? _lastFlat : _lastSolid);
        }

        internal void Go(int tab) {
            _soon?.Pause();
            Unpeek();
            _tab = tab;
            if (tab != 0) {
                _flat = IsFlat(tab);
                if (_flat) _lastFlat = tab; else _lastSolid = tab;
            }
            SessionState.SetInt(TabKey, tab);
            SessionState.SetBool(FlatKey, _flat);
            _lay = true;
            for (var i = 0; i < _pages.Length; i++) _pages[i].style.display = i == tab ? DisplayStyle.Flex : DisplayStyle.None;
            _title.text = Tx.T(tab == FramePage ? "Textos, selos e molduras" : tab == 0 ? "Fotos prontas" : Tabs[tab]);
            _about.text = Tx.T(TabNotes[tab]);
            Paint();
        }
    }
}
