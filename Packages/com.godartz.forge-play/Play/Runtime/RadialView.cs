using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Control = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control;
using CType = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.ControlType;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O menu radial, com a aparência do Action Menu do VRChat. O mesmo elemento serve na janela, no Inspector e na tela do jogo.
    /// Na janela o mouse aponta direto; na tela do jogo ele move um cursor dentro do miolo, como no VRChat.
    /// </summary>
    public sealed class RadialView : VisualElement {
        // Medidas numa imagem do menu do jogo.
        private static readonly Color RingNear = new Color32(0x1E, 0x1E, 0x1E, 0xFF), RingFar = new Color32(0x0F, 0x0F, 0x0F, 0xFF);
        private static readonly Color HotNear = new Color32(0x18, 0x47, 0x35, 0xFF), HotFar = new Color32(0x04, 0xAB, 0x77, 0xFF);
        private static readonly Color Edge = new Color32(0x3A, 0x3A, 0x3A, 0xFF), Hole = new Color32(0x18, 0x18, 0x18, 0xFF);
        private static readonly Color Knob = new Color(0.07f, 0.4f, 0.28f, 0.28f), KnobLine = new Color32(0x17, 0x7C, 0x57, 0xFF);
        private static readonly Color Bright = new Color32(0x14, 0xCF, 0x94, 0xFF), Warning = new Color(1f, 0.72f, 0.3f);
        /// <summary>O que só existe no Forge acende em amarelo, com texto escuro.</summary>
        public static readonly Color Test = new Color32(0xFF, 0xD5, 0x4F, 0xFF);
        private static readonly Color TestNear = new Color32(0xE3, 0xB4, 0x2E, 0xFF), TestDial = new Color32(0xB9, 0x8E, 0x1E, 0xFF), TestDialNear = new Color32(0x4A, 0x3A, 0x12, 0xFF);
        private static readonly Color Ink = new Color32(0x22, 0x1C, 0x08, 0xFF);
        private const float Inner = 0.3875f, KnobSize = 0.21f, IconAt = 0.69f, AxisReach = 0.66f;
        /// <summary>O controle de girar abre pequeno, em cima do item dele: até onde vai e a que distância do meio fica.</summary>
        private const float DialSize = 0.46f, DialAt = 0.54f, DialHole = 0.44f;
        private const float DeadZone = 0.35f, CursorSpeed = 0.12f, Dimmed = 0.4f, TurnStep = 0.05f;
        /// <summary>Folga para um tremor do mouse não trocar de fatia: em graus além da divisa, e em distância do meio.</summary>
        private const float Sticky = 4f, DeadZoneOut = 0.27f;
        private const int Bands = 32;

        private sealed class Item {
            public Control control; // null = voltar
            public VisualElement box, art;
            public MenuGlyph badge;
            public Label name, number, tag;
            public Color tint = Color.white;
            public bool Local => control is SystemItem s && s.local;
        }

        private readonly List<Item> _items = new List<Item>();
        private readonly Label _center, _origin, _originText, _dialText;
        private readonly VisualElement _dial;
        private readonly List<Label> _marks = new List<Label>();
        /// <summary>A fatia de onde o controle de girar saiu, ou -1.</summary>
        private int _dialOf = -1;
        private readonly VisualElement _header;
        private MenuNavigator _menu;
        private int _hover = -1, _onMask, _dimMask;
        private bool _drag;
        private Vector2 _shownValue, _cursor;

        /// <summary>Clique direito num item: a janela usa para fixar nos favoritos.</summary>
        public event Action<Control> Pinned;

        public RadialView() {
            style.minWidth = style.minHeight = 180;
            generateVisualContent += Draw;
            _center = Text("", FontStyle.Bold);
            _center.style.position = Position.Absolute;
            Add(_center);
            Add(_dial = new VisualElement { pickingMode = PickingMode.Ignore });
            _dial.style.position = Position.Absolute;
            _dial.generateVisualContent += DrawTurn;
            _dial.Add(_dialText = Text("", FontStyle.Bold));
            _dialText.style.position = Position.Absolute;
            _dialText.style.left = _dialText.style.right = _dialText.style.top = _dialText.style.bottom = 0f;
            Add(_header = new VisualElement { pickingMode = PickingMode.Ignore });
            _header.style.position = Position.Absolute;
            _header.style.backgroundColor = Test;
            _header.style.paddingLeft = _header.style.paddingRight = 5f;
            _header.style.paddingTop = _header.style.paddingBottom = 2f;
            _header.style.borderTopLeftRadius = _header.style.borderTopRightRadius = _header.style.borderBottomLeftRadius = _header.style.borderBottomRightRadius = 4f;
            _header.Add(_origin = Text(Tx.T("TESTE"), FontStyle.Bold));
            _header.Add(_originText = Text("", FontStyle.Normal));
            _origin.style.color = _originText.style.color = Ink;
            _origin.style.textShadow = _originText.style.textShadow = default(TextShadow);
            _origin.style.whiteSpace = _originText.style.whiteSpace = WhiteSpace.NoWrap;
            RegisterCallback<GeometryChangedEvent>(_ => Arrange());
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerLeaveEvent>(_ => { if (!_drag) { SetHover(-1); SetCursor(Vector2.zero); } });
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCaptureOutEvent>(_ => _drag = false);
            RegisterCallback<DetachFromPanelEvent>(_ => Bind(null));
            schedule.Execute(Pull).Every(40);
        }

        private static Label Text(string text, FontStyle weight) {
            var l = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = true };
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.unityFontStyleAndWeight = weight;
            l.style.color = Color.white;
            l.style.marginTop = l.style.marginBottom = l.style.paddingTop = l.style.paddingBottom = 0f;
            l.style.textShadow = new TextShadow { offset = new Vector2(1f, 1f), blurRadius = 2f, color = new Color(0f, 0f, 0f, 0.75f) };
            return l;
        }

        private static Label Tag(string text) {
            var l = Text(text, FontStyle.Bold);
            var s = l.style;
            s.backgroundColor = Test;
            s.color = Ink;
            s.textShadow = default(TextShadow);
            s.whiteSpace = WhiteSpace.NoWrap;
            s.paddingLeft = s.paddingRight = 4f;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3f;
            return l;
        }

        public void Bind(MenuNavigator menu) {
            if (_menu == menu) return;
            if (_menu != null) _menu.Changed -= Rebuild;
            _menu = menu;
            if (_menu != null) _menu.Changed += Rebuild;
            Rebuild();
        }

        private void Rebuild() {
            foreach (var i in _items) i.box.RemoveFromHierarchy();
            _items.Clear();
            foreach (var m in _marks) m.RemoveFromHierarchy();
            _marks.Clear();
            _dialOf = -1;
            _hover = -1;
            _cursor = Vector2.zero;
            if (_menu != null && !Sliding) {
                if (!_menu.OnFirstPage) _items.Add(Make(null, null, null));
                foreach (var c in _menu.Controls) if (c != null) _items.Add(Make(c, c.name, c.icon));
                // Girando, a página continua atrás, apagada; só o Back segue aceso.
                if (Turning) {
                    _dialOf = _items.FindIndex(i => ReferenceEquals(i.control, _menu.Puppet));
                    if (_menu.Puppet is SystemItem dial && dial.marks != null) foreach (var m in dial.marks) _marks.Add(Mark(m));
                    _dial.BringToFront();
                }
            } else if (_menu != null && _menu.Puppet.type != CType.RadialPuppet && _menu.Puppet.labels != null) {
                // Nomes das quatro direções de um puppet de eixos: cima, direita, baixo, esquerda.
                for (var i = 0; i < 4; i++) {
                    var l = i < _menu.Puppet.labels.Length ? _menu.Puppet.labels[i] : default;
                    _items.Add(Make(new Control { type = CType.Button }, l.name, l.icon));
                }
            }
            ReadMasks();
            Arrange();
            Pull();
            MarkDirtyRepaint();
        }

        private Label Mark(string text) {
            var l = Text(Tx.T(text), FontStyle.Normal);
            l.style.position = Position.Absolute;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            // O ponteiro passa por baixo: sem fundo o número ficaria riscado.
            l.style.backgroundColor = new Color(0f, 0f, 0f, 0.8f);
            l.style.paddingLeft = l.style.paddingRight = 4f;
            l.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), new Length(-50f, LengthUnit.Percent));
            _dial.Add(l);
            return l;
        }

        private Item Make(Control c, string title, Texture2D icon) {
            var item = new Item { control = c, box = new VisualElement { pickingMode = PickingMode.Ignore } };
            item.box.style.position = Position.Absolute;
            item.box.style.alignItems = Align.Center;
            item.box.style.justifyContent = Justify.Center;
            item.box.style.transitionProperty = new List<StylePropertyName> { "scale" };
            item.box.style.transitionDuration = new List<TimeValue> { new TimeValue(90, TimeUnit.Millisecond) };

            var system = c as SystemItem;
            var glyph = c == null ? _menu.BackIsHome ? Glyph.Home : Glyph.Back : system?.glyph ?? Glyph.None;
            if (glyph != Glyph.None) item.art = new MenuGlyph(glyph) { Tint = item.tint = system?.tint ?? Color.white };
            else if (icon != null) item.art = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit, image = icon };
            if (item.art != null) {
                item.art.style.flexShrink = 0f;
                item.box.Add(item.art);
            }

            // Os menus do próprio jogo, como Quick Actions, não têm o sinal de submenu; os do avatar têm.
            var badge = c == null || system != null && (system.slash || c.type == CType.SubMenu) ? Glyph.None : BadgeOf(c.type);
            if (badge != Glyph.None) {
                item.badge = new MenuGlyph(badge);
                item.badge.style.position = Position.Absolute;
                // Num círculo escuro, como no jogo: some menos sobre ícones claros.
                item.badge.style.backgroundColor = new Color(0.19f, 0.19f, 0.22f, 0.94f);
                (item.art ?? item.box).Add(item.badge);
            }
            if (c != null && c.type == CType.RadialPuppet) {
                item.number = Text("", FontStyle.Bold);
                item.number.style.position = Position.Absolute;
                item.number.style.whiteSpace = WhiteSpace.NoWrap;
                // Fundo escuro: sobre ícone branco o número sumiria.
                var n = item.number.style;
                n.backgroundColor = new Color(0f, 0f, 0f, 0.75f);
                n.borderTopLeftRadius = n.borderTopRightRadius = n.borderBottomLeftRadius = n.borderBottomRightRadius = 4f;
                n.paddingLeft = n.paddingRight = 3f;
                n.left = new Length(50f, LengthUnit.Percent);
                n.translate = new Translate(new Length(-50f, LengthUnit.Percent), 0f);
                (item.art ?? item.box).Add(item.number);
            }

            if (system?.tag != null) {
                item.tag = Tag(Tx.T(system.tag));
                item.tag.style.position = Position.Absolute;
                item.tag.style.left = new Length(50f, LengthUnit.Percent);
                item.tag.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), 0f);
                (item.art ?? item.box).Add(item.tag);
            }

            item.name = Text(c == null ? "Back" : string.IsNullOrWhiteSpace(title) ? "" : system != null ? Tx.T(title) : title, FontStyle.Normal);
            // O nome que o dono deu ao menu do avatar nunca é traduzido.
            if (system == null) item.name.name = Tx.Own;
            if (c != null && system == null && _menu.Puppet == null && _menu.Problem(c) != null) item.name.style.color = Warning;
            item.box.Add(item.name);
            Add(item.box);
            return item;
        }

        private static Glyph BadgeOf(CType t) {
            switch (t) {
                case CType.SubMenu: return Glyph.Options;
                case CType.Toggle: return Glyph.Play;
                case CType.RadialPuppet: return Glyph.Turn;
                case CType.TwoAxisPuppet:
                case CType.FourAxisPuppet: return Glyph.Move;
                default: return Glyph.None;
            }
        }

        // Geometria -----------------------------------------------------------

        private float Radius => Mathf.Min(contentRect.width, contentRect.height) * 0.5f - 4f;
        private Vector2 Middle => contentRect.center;
        private float Step => _items.Count == 0 ? 360f : 360f / _items.Count;
        /// <summary>Ângulo do meio da fatia, em graus a partir do topo, no sentido do relógio.</summary>
        private float AngleOf(int i) => i * Step;
        private static Vector2 Dir(float deg) => new Vector2(Mathf.Sin(deg * Mathf.Deg2Rad), -Mathf.Cos(deg * Mathf.Deg2Rad));
        private static float AngleAt(Vector2 v) => (Mathf.Atan2(v.x, -v.y) * Mathf.Rad2Deg + 360f) % 360f;
        private bool Turning => _menu?.Puppet != null && _menu.Puppet.type == CType.RadialPuppet;
        private bool Sliding => _menu?.Puppet != null && _menu.Puppet.type != CType.RadialPuppet;

        private float DialRadius => Radius * DialSize;
        private Vector2 DialMiddle => _dialOf < 0 ? Middle : Middle + Dir(AngleOf(_dialOf)) * Radius * DialAt;

        private void Arrange() {
            var r = Radius;
            if (r <= 0f || float.IsNaN(r)) return;
            var chord = 2f * r * IconAt * Mathf.Sin(Mathf.Min(Step, 180f) * 0.5f * Mathf.Deg2Rad);
            var side = Mathf.Min(r * 0.58f, chord * 0.98f);
            var icon = Mathf.Min(r * 0.33f, side * 0.68f);
            var font = Mathf.Clamp(r * 0.066f, 8f, 22f);
            for (var i = 0; i < _items.Count; i++) {
                var item = _items[i];
                var at = Middle + Dir(AngleOf(i)) * r * (Sliding ? 0.82f : IconAt);
                var s = item.box.style;
                s.left = at.x - side * 0.5f; s.top = at.y - side * 0.5f; s.width = side; s.height = side;
                item.name.style.fontSize = item.art != null ? font : font * 1.15f;
                item.name.style.maxWidth = side;
                var size = Sliding ? icon * 0.6f : icon;
                if (item.art != null) item.art.style.width = item.art.style.height = size;
                if (item.badge != null) {
                    var b = item.badge.style;
                    b.width = b.height = size * 0.46f;
                    b.paddingLeft = b.paddingRight = b.paddingTop = b.paddingBottom = size * 0.11f;
                    b.borderTopLeftRadius = b.borderTopRightRadius = b.borderBottomLeftRadius = b.borderBottomRightRadius = size * 0.23f;
                    if (item.art != null) { b.right = -size * 0.2f; b.bottom = -size * 0.02f; } else { b.right = 0f; b.bottom = 0f; }
                }
                if (item.tag != null) {
                    item.tag.style.fontSize = font * 0.8f;
                    item.tag.style.top = -size * 0.28f;
                }
                if (item.number != null) {
                    var n = item.number.style;
                    n.fontSize = font * 1.05f;
                    n.top = item.art != null ? -size * 0.3f : 0f;
                }
            }
            _dial.style.display = Turning ? DisplayStyle.Flex : DisplayStyle.None;
            if (Turning) {
                float d = DialRadius;
                var on = DialMiddle;
                var box = _dial.style;
                box.left = on.x - d; box.top = on.y - d; box.width = box.height = d * 2f;
                _dialText.style.fontSize = font * 1.3f;
                for (var i = 0; i < _marks.Count; i++) {
                    var at = Vector2.one * d + Dir(360f * i / _marks.Count) * d * 0.8f;
                    _marks[i].style.left = at.x; _marks[i].style.top = at.y;
                    _marks[i].style.fontSize = font * 0.95f;
                }
            }
            var w = r * Inner * 1.7f;
            _center.style.fontSize = font * 1.25f;
            _center.style.left = Middle.x - w * 0.5f; _center.style.width = w;
            // No de girar o texto fica no miolo; no de eixos o miolo é do cursor.
            var h = r * 0.34f;
            _center.style.top = Sliding ? Middle.y + r * 0.22f : Middle.y - h * 0.5f;
            _center.style.height = h;
            // O canto de cima do quadro, que o círculo deixa vazio.
            _header.style.right = contentRect.width - Middle.x + r * 0.56f;
            _header.style.top = Middle.y - r;
            _origin.style.fontSize = _originText.style.fontSize = Mathf.Max(9f, font * 0.9f);
        }

        // Cursor do jogo --------------------------------------------------------

        /// <summary>Move o cursor com o mouse preso. Clicar escolhe; num controle aberto, volta. Com o cursor no meio de uma página, não faz nada.</summary>
        internal void Steer(Vector2 mouse, bool click, bool back) {
            if (_menu == null) return;
            if (mouse != Vector2.zero) {
                SetCursor(Vector2.ClampMagnitude(_cursor + new Vector2(mouse.x, -mouse.y) * CursorSpeed, 1f));
                var aimed = _cursor.magnitude > DeadZone;
                if (Sliding) Slide(_cursor);
                else if (Turning) { if (aimed) Turn(_cursor); }
                else SetHover(Pick());
            }
            if (back || click && _menu.Puppet != null) _menu.Back();
            else if (click && _hover >= 0) Choose(_hover);
        }

        /// <summary>O menu mudou de lugar: o cursor volta ao centro sem escolher nada.</summary>
        internal void Recenter() {
            SetHover(-1);
            SetCursor(Vector2.zero);
        }

        private int Pick() {
            if (_items.Count == 0 || _cursor.magnitude < (_hover >= 0 ? DeadZoneOut : DeadZone)) return -1;
            var angle = AngleAt(_cursor);
            if (_hover >= 0 && Mathf.Abs(Mathf.DeltaAngle(angle, AngleOf(_hover))) < Step * 0.5f + Sticky) return _hover;
            return Mathf.RoundToInt(angle / Step) % _items.Count;
        }

        private void SetCursor(Vector2 unit) {
            if (_cursor == unit) return;
            _cursor = unit;
            MarkDirtyRepaint();
            _dial.MarkDirtyRepaint();
        }

        private void Choose(int i) {
            var c = _items[i].control;
            if (c == null) _menu.Back(); else _menu.Activate(c);
        }

        // Mouse da janela --------------------------------------------------------

        private int HitTest(Vector2 p) {
            if (_items.Count == 0) return -1;
            var v = p - Middle;
            if (v.magnitude > Radius || v.magnitude < Radius * Inner) return -1;
            return Mathf.RoundToInt(AngleAt(v) / Step) % _items.Count;
        }

        private void SetHover(int i) {
            if (_hover == i) return;
            if (_hover >= 0 && _hover < _items.Count) { _items[_hover].box.style.scale = new Scale(Vector2.one); Paint(_items[_hover], false); }
            _hover = i;
            var c = i >= 0 && i < _items.Count ? _items[i].control : null;
            tooltip = c != null ? Tx.T(_menu.Problem(c)) ?? (c is SystemItem ? Tx.T(MenuNavigator.Clean(c.name)) : MenuNavigator.Clean(c.name)) + (_items[i].Local ? Tx.T("\nNão incluído no avatar") : "") + (MenuNavigator.IsTextOnly(c) ? Tx.T("\n(só texto, não muda nada)") : "") : "";
            if (i >= 0) {
                _items[i].box.style.scale = new Scale(Vector2.one * 1.15f);
                Paint(_items[i], _items[i].Local && (_dimMask & (1 << i)) == 0);
                _menu.Play(MenuSound.Hover);
            }
            Origin();
            MarkDirtyRepaint();
        }

        /// <summary>Texto e ícone escuros sobre o amarelo, ou nas cores de sempre.</summary>
        private static void Paint(Item item, bool lit) {
            if (!item.Local) return;
            item.name.style.color = lit ? Ink : Color.white;
            item.name.style.textShadow = lit ? default : new TextShadow { offset = new Vector2(1f, 1f), blurRadius = 2f, color = new Color(0f, 0f, 0f, 0.75f) };
            if (item.art is MenuGlyph g) g.Tint = lit ? Ink : item.tint;
            else if (item.art is Image i) i.tintColor = lit ? Ink : Color.white;
            if (item.tag == null) return;
            item.tag.style.backgroundColor = lit ? Ink : Test;
            item.tag.style.color = lit ? Test : Ink;
        }

        /// <summary>De onde vem o que está na tela: aparece ao apontar a entrada e em todas as páginas do Forge.</summary>
        private void Origin() {
            var pointed = _menu != null && _hover >= 0 && _hover < _items.Count && _items[_hover].Local;
            var inside = _menu != null && _menu.IsLocal;
            _header.style.display = pointed || inside ? DisplayStyle.Flex : DisplayStyle.None;
            if (!pointed && !inside) return;
            var text = inside ? "Só no Forge" : "Não incluído\nno avatar";
            Tx.Put(_originText, text);
        }

        private void OnMove(PointerMoveEvent e) {
            if (_menu == null) return;
            Vector2 p = e.localPosition;
            SetCursor(Vector2.ClampMagnitude((p - Middle) / (Radius * Inner), 1f));
            if (_drag) Drag(p);
            else if (_menu.Puppet == null) SetHover(HitTest(p));
            else if (Turning) SetHover(!OnDial(p) && HitTest(p) is var i && i >= 0 && _items[i].control == null ? i : -1);
        }

        private bool OnDial(Vector2 p) => (p - DialMiddle).magnitude <= DialRadius;

        private void OnDown(PointerDownEvent e) {
            if (_menu == null) return;
            Vector2 p = e.localPosition;
            var fromCenter = (p - Middle).magnitude;
            if (_menu.Puppet != null) {
                // Fora do círculo não é do menu. Clicar no miolo do controle de girar, fora dele, ou com o botão direito, volta.
                if (fromCenter > Radius) return;
                if (e.button == 1 || Turning && (!OnDial(p) || (p - DialMiddle).magnitude < DialRadius * DialHole)) { _menu.Back(); return; }
                _drag = true;
                this.CapturePointer(e.pointerId);
                Drag(p);
                e.StopPropagation();
                return;
            }
            var i = HitTest(p);
            if (i < 0) return;
            var c = _items[i].control;
            if (e.button == 1) { if (c != null && !(c is SystemItem)) Pinned?.Invoke(c); }
            else Choose(i);
            e.StopPropagation();
        }

        private void OnUp(PointerUpEvent e) {
            if (!_drag) return;
            _drag = false;
            this.ReleasePointer(e.pointerId);
            MarkDirtyRepaint();
        }

        private void Drag(Vector2 p) {
            if (_menu.Puppet == null) { _drag = false; return; }
            var v = p - Middle;
            if (Turning) Turn(p - DialMiddle); else Slide(Vector2.ClampMagnitude(v / (Radius * AxisReach), 1f));
        }

        private void Turn(Vector2 toward) {
            var now = AngleAt(toward) / 360f;
            if (Centered) now = (now + 0.5f) % 1f;
            var before = _menu.PuppetValue.x;
            // Passar pelo topo não pula de 100% para 0%: trava na ponta.
            if (Mathf.Abs(now - before) > 0.5f) now = before > 0.5f ? 1f : 0f;
            if ((int)(now / TurnStep) != (int)(before / TurnStep)) _menu.Play(MenuSound.Turn);
            _menu.PuppetValue = new Vector2(now, 0f);
            Pull();
        }

        private bool Centered => _menu.Puppet is SystemItem s && s.centered;

        private void Slide(Vector2 unit) {
            _menu.PuppetValue = new Vector2(unit.x, -unit.y);
            Pull();
        }

        // Estado ----------------------------------------------------------------

        private bool ReadMasks() {
            int on = 0, dim = 0;
            if (_menu != null && !Sliding)
                for (var i = 0; i < _items.Count; i++) {
                    var c = _items[i].control;
                    if (c == null) continue;
                    if (_menu.IsOn(c)) on |= 1 << i;
                    if (c is SystemItem && _menu.Problem(c) != null) dim |= 1 << i;
                }
            for (var i = 0; i < _items.Count; i++) {
                _items[i].box.style.opacity = (dim & (1 << i)) != 0 || Turning && _items[i].control != null ? Dimmed : 1f;
                if (_items[i].control is SystemItem s && s.slash && _items[i].art is MenuGlyph g) g.Slash = ((on | dim) & (1 << i)) == 0;
                if (_items[i].badge != null) _items[i].badge.Tint = (on & (1 << i)) == 0 ? Color.white : _items[i].Local ? i == _hover ? Ink : Test : Bright;
            }
            var changed = on != _onMask || dim != _dimMask;
            _onMask = on;
            _dimMask = dim;
            return changed;
        }

        private void Pull() {
            Origin();
            if (_menu == null) { _center.text = ""; return; }
            if (_menu.Puppet != null) {
                var v = _menu.PuppetValue;
                _center.text = Tx.T(Turning ? _menu.Title : _menu.Title + $"\n{v.x:0.00} / {v.y:0.00}");
                _dialText.text = Tx.T(Turning ? _menu.TurnText(_menu.Puppet) : "");
                if (v == _shownValue) return;
                _shownValue = v;
                MarkDirtyRepaint();
                _dial.MarkDirtyRepaint();
                return;
            }
            _center.text = "";
            foreach (var i in _items) if (i.number != null) i.number.text = Tx.T(_menu.TurnText(i.control));
            if (ReadMasks()) MarkDirtyRepaint();
        }

        // Desenho ---------------------------------------------------------------

        private void Draw(MeshGenerationContext ctx) {
            var r = Radius;
            if (r <= 0f || float.IsNaN(r)) return;
            var p = ctx.painter2D;
            var c = Middle;
            // Do maior para o menor: cada disco cobre o anterior e o degradê sai sem emendas.
            for (var i = 0; i < Bands; i++) Disc(p, c, Mathf.Lerp(r, r * Inner, i / (float)Bands), Color.Lerp(RingFar, RingNear, i / (Bands - 1f)));
            if (_menu != null) {
                if (!Sliding) DrawSlices(p, c, r);
            }
            Ring(p, c, r - 1f, Mathf.Max(1.5f, r * 0.012f), Edge);
            if (Sliding) { DrawAxes(p, c, r); return; }
            Disc(p, c, r * Inner, Hole);
            Ring(p, c, r * Inner, Mathf.Max(1.5f, r * 0.016f), Edge);
            if (Turning) return;
            DrawKnob(p, c + _cursor * r * (Inner - KnobSize), r * KnobSize);
        }

        private void DrawSlices(Painter2D p, Vector2 c, float r) {
            for (var i = 0; i < _items.Count; i++) {
                var from = AngleOf(i) - Step * 0.5f - 90f;
                if (i == _hover && (_dimMask & (1 << i)) == 0) { if (_items[i].Local) Glow(p, c, r, r * Inner, from, from + Step, Test, TestNear); else Glow(p, c, r, r * Inner, from, from + Step, HotFar, HotNear); }
                if ((_onMask & (1 << i)) != 0) {
                    p.BeginPath(); p.strokeColor = _items[i].Local ? Test : Bright; p.lineWidth = r * 0.03f; p.Arc(c, r * 0.97f, from + 1.5f, from + Step - 1.5f); p.Stroke();
                }
            }
            if (_items.Count < 2) return;
            var line = new Color(1f, 1f, 1f, 0.07f);
            for (var i = 0; i < _items.Count; i++) {
                var d = Dir(AngleOf(i) - Step * 0.5f);
                p.BeginPath(); p.strokeColor = line; p.lineWidth = 1f; p.MoveTo(c + d * r * Inner); p.LineTo(c + d * r); p.Stroke();
            }
        }

        private static void Glow(Painter2D p, Vector2 c, float r, float inner, float from, float to, Color far, Color near) {
            for (var i = 0; i < Bands; i++)
                Sector(p, c, inner, Mathf.Lerp(r, inner, i / (float)Bands), from, to, Color.Lerp(far, near, i / (Bands - 1f)));
        }

        private void DrawTurn(MeshGenerationContext ctx) {
            var r = DialRadius;
            if (!Turning || r <= 0f || float.IsNaN(r)) return;
            var p = ctx.painter2D;
            var c = Vector2.one * r;
            var hole = r * DialHole;
            for (var i = 0; i < Bands; i++) Disc(p, c, Mathf.Lerp(r, hole, i / (float)Bands), Color.Lerp(RingFar, RingNear, i / (Bands - 1f)));
            var v = _menu.PuppetValue.x;
            var local = _menu.IsLocal;
            // No giro de dois lados o zero fica no topo e o preenchimento sai dele para a direita ou para a esquerda.
            var turn = (Centered ? v - 0.5f : v) * 360f;
            if (Mathf.Abs(turn) > 0.4f) Glow(p, c, r, hole, -90f + Mathf.Min(0f, turn), -90f + Mathf.Max(0f, turn), local ? TestDial : HotFar, local ? TestDialNear : HotNear);
            foreach (var deg in new[] { 0f, turn }) {
                var d = Dir(deg);
                p.BeginPath(); p.strokeColor = deg == 0f ? Edge : Color.white; p.lineWidth = Mathf.Max(2f, r * 0.03f);
                p.MoveTo(c + d * hole); p.LineTo(c + d * r); p.Stroke();
            }
            Ring(p, c, r - 1f, Mathf.Max(1.5f, r * 0.025f), local ? Test : Bright);
            Disc(p, c, hole, Hole);
            Ring(p, c, hole, Mathf.Max(1.5f, r * 0.025f), Edge);
        }

        private void DrawAxes(Painter2D p, Vector2 c, float r) {
            var v = _menu.PuppetValue;
            Ring(p, c, r * AxisReach, 1.5f, Edge);
            for (var i = 0; i < 4; i++) {
                // Seta de cada direção, mais clara quanto mais o eixo está puxado para ela.
                var d = Dir(i * 90f);
                var side = new Vector2(-d.y, d.x);
                var pull = Mathf.Clamp01(d.x * v.x - d.y * v.y);
                p.BeginPath();
                p.fillColor = Color.Lerp(Edge, Bright, pull);
                p.MoveTo(c + d * r * (AxisReach - 0.03f));
                p.LineTo(c + d * r * (AxisReach - 0.11f) + side * r * 0.06f);
                p.LineTo(c + d * r * (AxisReach - 0.11f) - side * r * 0.06f);
                p.ClosePath();
                p.Fill();
            }
            DrawKnob(p, c + new Vector2(v.x, -v.y) * r * (AxisReach - KnobSize), r * KnobSize);
        }

        private static void DrawKnob(Painter2D p, Vector2 at, float r) {
            Disc(p, at, r, Knob);
            for (var i = 1; i <= 3; i++) Ring(p, at, r * i / 3f, Mathf.Max(1f, r * 0.07f), KnobLine);
        }

        private static void Disc(Painter2D p, Vector2 c, float r, Color color) {
            p.BeginPath(); p.fillColor = color; p.Arc(c, Mathf.Max(0f, r), 0f, 360f); p.Fill();
        }

        private static void Ring(Painter2D p, Vector2 c, float r, float width, Color color) {
            p.BeginPath(); p.strokeColor = color; p.lineWidth = width; p.Arc(c, Mathf.Max(0f, r), 0f, 360f); p.Stroke();
        }

        private static void Sector(Painter2D p, Vector2 c, float r0, float r1, float from, float to, Color color) {
            // Volta completa vira um anel grosso: um setor de 360° se fecharia sobre si mesmo.
            if (to - from >= 359.9f) { Ring(p, c, (r0 + r1) * 0.5f, r1 - r0, color); return; }
            p.BeginPath();
            p.fillColor = color;
            p.Arc(c, r1, from, to);
            p.Arc(c, r0, to, from, ArcDirection.CounterClockwise);
            p.ClosePath();
            p.Fill();
        }
    }
}
