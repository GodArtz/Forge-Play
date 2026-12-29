using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using Control = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control;
using CType = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.ControlType;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O menu de expressões em uso: onde estamos e o que cada item faz com os parâmetros.
    /// É um só por teste, então a janela, o objeto na cena e a tela do jogo mostram sempre a mesma página.
    /// Regras: creators.vrchat.com/avatars/expression-menu-and-controls
    /// </summary>
    public sealed class MenuNavigator {
        private sealed class Page { public IReadOnlyList<Control> controls; public Control from; public string title; public Func<IReadOnlyList<Control>> build; public bool local; }
        private sealed class Press { public Control control; public float left; }

        internal const string Source = "Menu";
        /// <summary>Um botão não fica preso: o jogo o solta sozinho depois de cerca de 1 s.</summary>
        private const float ButtonSeconds = 1f;

        private readonly PlaySession _session;
        private readonly List<Page> _pages = new List<Page>();
        private readonly List<Press> _presses = new List<Press>();
        public MenuSounds Sounds { get; internal set; }

        /// <summary>Puppet aberto, ou null quando a página é um menu.</summary>
        public Control Puppet { get; private set; }
        /// <summary>A página mudou.</summary>
        public event Action Changed;

        internal MenuNavigator(PlaySession session) {
            _session = session;
            TestLibrary.Changed += Reload;
            var system = new SystemMenu(session, this);
            var test = new TestMenu(session);
            Func<IReadOnlyList<Control>> root = () => system.Root(() => {
                var all = new List<Control> { system.QuickActions() };
                all.AddRange(UsingDefault ? DefaultEmotes() : ControlsOf(Menu));
                // Depois dos itens do avatar, que ficam na ordem deles.
                all.Add(test.Entry());
                return all;
            });
            _pages.Add(new Page { title = "Action Menu", controls = root(), build = root });
        }

        internal void Dispose() => TestLibrary.Changed -= Reload;

        /// <summary>A página aberta é do Forge, e não do avatar.</summary>
        public bool IsLocal => Puppet is SystemItem p && p.local || Puppet == null && _pages[_pages.Count - 1].local;

        /// <summary>Refaz as páginas do Forge: a pasta dos movimentos mudou.</summary>
        private void Reload() {
            foreach (var p in _pages) if (p.local && p.build != null) p.controls = p.build();
            Changed?.Invoke();
        }

        // O menu mexe no avatar em teste ou, se houver uma escolhida, numa cópia.
        private ParamStore Params => FixedCopies.Selected?.Params ?? _session.Params;
        private VRCExpressionsMenu Menu {
            get {
                var who = FixedCopies.Selected?.Avatar ?? _session.Avatar;
                return who != null && who.customExpressions ? who.expressionsMenu : null;
            }
        }

        /// <summary>Vai trocar de quem o menu controla: o que está apertado solta em quem estava.</summary>
        internal void Leave() {
            if (Puppet != null && !(Puppet is SystemItem) || _pages.Exists(p => p.from != null && !(p.from is SystemItem))) Home();
            foreach (var p in _presses) Write(p.control, false);
            _presses.Clear();
        }

        internal void Arrive() {
            foreach (var p in _pages) if (p.build != null) p.controls = p.build();
            Changed?.Invoke();
        }

        /// <summary>O avatar não tem menu próprio; mostra os emotes padrão, como no jogo.</summary>
        // O Modular Avatar troca "sem menu" por uma cópia vazia do menu de exemplo do SDK.
        public bool UsingDefault => Menu == null || ControlsOf(Menu).Count == 0;
        /// <summary>Na primeira página não há para onde voltar, mesmo com um controle aberto nela.</summary>
        internal bool OnFirstPage => _pages.Count == 1;
        public bool AtRoot => _pages.Count == 1 && Puppet == null;
        /// <summary>Voltar daqui chega à raiz: o jogo troca a seta por uma casa.</summary>
        public bool BackIsHome => _pages.Count == 2 && Puppet == null;
        internal void Play(MenuSound s, float loud = 1f) => Sounds?.Play(s, loud);

        /// <summary>Fecha o menu da tela; na janela, que não fecha, volta à raiz.</summary>
        internal void Close() {
            if (_session.Walk != null && _session.Walk.MenuOpen) { _session.Walk.ToggleMenu(); return; }
            Play(MenuSound.Close);
            Home();
        }
        public string Title {
            get {
                if (Puppet != null) return Puppet is SystemItem ? Tx.T(Clean(Puppet.name)) : Clean(Puppet.name);
                var p = _pages[_pages.Count - 1];
                return p.from == null || p.from is SystemItem ? Tx.T(p.title) : p.title;
            }
        }
        public IReadOnlyList<Control> Controls => _pages[_pages.Count - 1].controls;

        private static IReadOnlyList<Control> ControlsOf(VRCExpressionsMenu menu) =>
            menu.controls != null ? menu.controls : (IReadOnlyList<Control>)Array.Empty<Control>();

        // O menu de exemplo do SDK vem vazio, então os emotes do controller padrão são montados aqui.
        private static IReadOnlyList<Control> DefaultEmotes() {
            var all = new List<Control>();
            // Os que se repetem são toggles; os que tocam uma vez só, botões.
            string[] names = { "Wave", "Clap", "Point", "Cheer", "Dance", "Backflip", "Sadness", "Die" };
            bool[] stays = { false, true, false, true, true, false, false, true };
            for (var i = 0; i < names.Length; i++)
                all.Add(new Control { name = names[i], type = stays[i] ? CType.Toggle : CType.Button, value = i + 1, parameter = new Control.Parameter { name = "VRCEmote" } });
            return all;
        }

        /// <summary>Nome sem as marcações de cor e tamanho, para títulos e listas.</summary>
        public static string Clean(string name) =>
            string.IsNullOrEmpty(name) ? "(sem nome)" : System.Text.RegularExpressions.Regex.Replace(name, "<.*?>", "").Trim();

        private static string NameOf(Control.Parameter p) => p == null ? "" : p.name ?? "";

        private ForgeParam ParamOf(Control c) => Params.Find(NameOf(c.parameter));

        private void Write(Control c, bool on) {
            var p = ParamOf(c);
            if (p == null || p.builtin) return;
            Params.Set(p, on ? ValueOf(c, p) : 0f, Source);
        }

        internal static float ValueOf(Control c, ForgeParam p) =>
            p.type == AnimatorControllerParameterType.Bool ? 1f : c.value;

        /// <summary>O item está ligado: o parâmetro tem agora o valor que ele escreve.</summary>
        public bool IsOn(Control c) {
            if (c is SystemItem s) return s.on != null && s.on();
            if (c.type != CType.Button && c.type != CType.Toggle) return false;
            var p = ParamOf(c);
            return p != null && Mathf.Approximately(p.Value, ValueOf(c, p));
        }

        /// <summary>Item que só mostra um texto: não tem parâmetro para mudar.</summary>
        public static bool IsTextOnly(Control c) => !(c is SystemItem) && (c.type == CType.Button || c.type == CType.Toggle) && NameOf(c.parameter) == "";

        /// <summary>Por que o item não funciona, ou null.</summary>
        public string Problem(Control c) {
            if (c is SystemItem s) return s.why?.Invoke();
            if (c.type == CType.SubMenu && c.subMenu == null) return "Submenu vazio";
            foreach (var n in Names(c)) if (Params.Find(n) == null) return $"O parâmetro \"{n}\" não existe no avatar";
            return null;
        }

        internal static IEnumerable<string> Names(Control c) {
            if (NameOf(c.parameter) != "") yield return c.parameter.name;
            if (c.subParameters == null || c.type < CType.TwoAxisPuppet) yield break;
            foreach (var s in c.subParameters) if (NameOf(s) != "") yield return s.name;
        }

        public void Activate(Control c) {
            if (c is SystemItem s) {
                if (Problem(s) != null) return;
                // Fechar tem o som dele.
                if (s.glyph != Glyph.Close) Play(MenuSound.Select);
                if (s.run != null) { s.run(); return; }
                if (s.page != null) _pages.Add(new Page { controls = s.page(), from = s, title = Clean(s.name), build = s.page, local = s.local });
                else Puppet = s;
                Changed?.Invoke();
                return;
            }
            if (!IsTextOnly(c) && (c.type != CType.SubMenu || c.subMenu != null)) Play(MenuSound.Select);
            switch (c.type) {
                case CType.Button:
                    Write(c, true);
                    _presses.RemoveAll(x => x.control == c);
                    _presses.Add(new Press { control = c, left = ButtonSeconds });
                    break;
                case CType.Toggle:
                    Write(c, !IsOn(c));
                    break;
                case CType.SubMenu:
                    if (c.subMenu == null) return;
                    Write(c, true);
                    _pages.Add(new Page { controls = ControlsOf(c.subMenu), from = c, title = Clean(c.name) });
                    Changed?.Invoke();
                    break;
                default:
                    Write(c, true);
                    Puppet = c;
                    Changed?.Invoke();
                    break;
            }
        }

        public void Back() {
            if (AtRoot) return;
            Play(MenuSound.Back);
            GoBack();
        }

        private void GoBack() {
            if (Puppet != null) {
                // Só o parâmetro que avisa "puppet aberto" volta a zero; os eixos guardam o último valor.
                Write(Puppet, false);
                Puppet = null;
            } else if (_pages.Count > 1) {
                Write(_pages[_pages.Count - 1].from, false);
                _pages.RemoveAt(_pages.Count - 1);
            } else return;
            Changed?.Invoke();
        }

        public void Home() { while (!AtRoot) GoBack(); }

        /// <summary>Solta botões e fecha submenus, para não sobrar valor temporário.</summary>
        internal void Release() {
            Home();
            foreach (var p in _presses) Write(p.control, false);
            _presses.Clear();
        }

        // Puppets --------------------------------------------------------------

        private ForgeParam Sub(int i) =>
            Puppet?.subParameters != null && i < Puppet.subParameters.Length ? Params.Find(NameOf(Puppet.subParameters[i])) : null;

        private void WriteSub(int i, float v) {
            var p = Sub(i);
            if (p != null && !p.builtin) Params.Set(p, v, Source);
        }

        /// <summary>Valor escrito sobre um item de girar, ou null nos outros tipos.</summary>
        public string TurnText(Control c) {
            if (c == null || c.type != CType.RadialPuppet) return null;
            if (c is SystemItem s) return s.text != null ? Tx.T(s.text(s.get())) : Mathf.RoundToInt(s.get() * 100f) + "%";
            var p = c.subParameters != null && c.subParameters.Length > 0 ? Params.Find(NameOf(c.subParameters[0])) : null;
            return Mathf.RoundToInt(Mathf.Clamp01(p?.Value ?? 0f) * 100f) + "%";
        }

        /// <summary>Posição do puppet: eixos de -1 a 1, ou o radial de 0 a 1 em x.</summary>
        public Vector2 PuppetValue {
            get {
                if (Puppet == null) return Vector2.zero;
                if (Puppet is SystemItem s) return new Vector2(Mathf.Clamp01(s.get()), 0f);
                float V(int i) => Sub(i)?.Value ?? 0f;
                switch (Puppet.type) {
                    case CType.RadialPuppet: return new Vector2(Mathf.Clamp01(V(0)), 0f);
                    case CType.TwoAxisPuppet: return new Vector2(V(0), V(1));
                    default: return new Vector2(V(1) - V(3), V(0) - V(2));
                }
            }
            set {
                if (Puppet == null) return;
                if (Puppet is SystemItem s) { s.set(Mathf.Clamp01(value.x)); return; }
                switch (Puppet.type) {
                    case CType.RadialPuppet:
                        WriteSub(0, Mathf.Clamp01(value.x));
                        break;
                    case CType.TwoAxisPuppet:
                        WriteSub(0, Mathf.Clamp(value.x, -1f, 1f));
                        WriteSub(1, Mathf.Clamp(value.y, -1f, 1f));
                        break;
                    default: // cima, direita, baixo, esquerda
                        WriteSub(0, Mathf.Clamp01(value.y));
                        WriteSub(1, Mathf.Clamp01(value.x));
                        WriteSub(2, Mathf.Clamp01(-value.y));
                        WriteSub(3, Mathf.Clamp01(-value.x));
                        break;
                }
            }
        }

        internal void Tick(float dt) {
            for (var i = _presses.Count - 1; i >= 0; i--) {
                _presses[i].left -= dt;
                if (_presses[i].left > 0f) continue;
                Write(_presses[i].control, false);
                _presses.RemoveAt(i);
            }
            // Se algo mudou o parâmetro que mantém um submenu aberto, o jogo fecha esse submenu.
            for (var i = 1; i < _pages.Count; i++) {
                var p = ParamOf(_pages[i].from);
                if (p == null || p.builtin || Mathf.Approximately(p.Value, ValueOf(_pages[i].from, p))) continue;
                if (Puppet != null) { Write(Puppet, false); Puppet = null; }
                for (var k = _pages.Count - 1; k > i; k--) Write(_pages[k].from, false);
                _pages.RemoveRange(i, _pages.Count - i);
                Changed?.Invoke();
                break;
            }
        }
    }
}
