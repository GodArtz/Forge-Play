using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A câmera livre, os atalhos, a lista deles e a foto sem nada por cima.</summary>
    public sealed partial class StillWindow {
        /// <summary>O que cada tecla faz, para a lista na tela.</summary>
        private static readonly (string title, (string key, string does)[] rows)[] Helps = {
            ("Sempre", new[] { ("Tab", "troca entre personagem e textos"), ("Ctrl Z", "desfaz"), ("Ctrl Y", "refaz"), ("Ctrl S", "salva a foto"), ("H", "só a foto, sem nada por cima"), ("F1", "esta lista") }),
            ("Câmera", new[] { ("Direito + W A S D", "anda, como na aba Scene"), ("Direito + Q E", "desce e sobe"), ("Direito + Shift", "anda mais rápido"), ("Direito + roda", "muda a velocidade"), ("Direito e arrastar", "olha em volta"), ("Meio e arrastar", "leva para os lados"), ("Alt + esquerdo", "gira em volta, mesmo em cima do corpo"), ("Roda", "aproxima e afasta"), ("F", "enquadra de novo"), ("1  2  3", "rosto, busto, corpo inteiro") }),
            ("Corpo", new[] { ("Clique", "escolhe uma parte"), ("Quadrado do meio", "leva para qualquer lado"), ("Setas do controle", "levam numa direção só"), ("Aros", "giram"), ("L", "olhar para a câmera: liga e desliga"), ("Delete", "solta o osso"), ("Esc", "larga o osso") }),
            ("Textos e imagens", new[] { ("Shift + clique", "escolhe vários"), ("Ctrl A", "escolhe todos"), ("Ctrl D", "duplica"), ("Setas", "ajuste fino; com Shift, maior"), ("Roda", "muda o tamanho"), ("Page Up e Page Down", "para a frente e para trás"), ("Dois cliques", "escreve no texto"), ("Delete", "apaga"), ("Esc", "larga") })
        };

        private readonly HashSet<KeyCode> _held = new HashSet<KeyCode>();
        private bool _flying, _clean;
        private int _flight;
        private double _flownAt;
        private static float _pace = 1f;
        private VisualElement _keys;

        internal bool Clean => _clean;
        internal bool KeysShown => _keys != null && _keys.style.display == DisplayStyle.Flex;

        // Câmera livre ---------------------------------------------------------------------

        internal void FlyStart() {
            _flying = true;
            _flight++;
            _held.Clear();
            _flownAt = EditorApplication.timeSinceStartup;
        }

        internal void FlyLook(Vector2 by) => Change("voar " + _flight, s => _stage.Fly(s, Vector3.zero, by * 0.18f));

        /// <summary>Um passo da câmera, com as teclas que estão apertadas.</summary>
        private void FlyStep() {
            if (!_flying) return;
            var now = EditorApplication.timeSinceStartup;
            var dt = Mathf.Min((float)(now - _flownAt), 0.1f);
            _flownAt = now;
            if (_stage != null) FlyBy(dt);
        }

        internal void FlyBy(float dt) {
            float On(KeyCode a, KeyCode b) => _held.Contains(a) || _held.Contains(b) ? 1f : 0f;
            var way = new Vector3(On(KeyCode.D, KeyCode.RightArrow) - On(KeyCode.A, KeyCode.LeftArrow), On(KeyCode.E, KeyCode.PageUp) - On(KeyCode.Q, KeyCode.PageDown), On(KeyCode.W, KeyCode.UpArrow) - On(KeyCode.S, KeyCode.DownArrow));
            if (way == Vector3.zero) return;
            var fast = _held.Contains(KeyCode.LeftShift) || _held.Contains(KeyCode.RightShift) ? 3f : 1f;
            Change("voar " + _flight, s => _stage.Fly(s, way.normalized * (_stage.Eye * 0.9f * _pace * fast * dt), Vector2.zero));
        }

        internal void FlyEnd() {
            if (!_flying) return;
            _flying = false;
            _held.Clear();
            _dirty = true;
        }

        /// <summary>Verdadeiro se a tecla é da câmera, enquanto o botão direito está apertado.</summary>
        internal bool FlyKey(KeyCode k, bool down) {
            if (!_flying) return false;
            if (down) _held.Add(k); else _held.Remove(k);
            return true;
        }

        private bool FlyWheel(float way) {
            if (!_flying) return false;
            _pace = Mathf.Clamp(_pace * Mathf.Pow(1.2f, way), 0.1f, 10f);
            _status.text = Tx.T($"Velocidade da câmera: {_pace:0.0}×");
            return true;
        }

        // Só a foto ------------------------------------------------------------------------

        internal void CleanView() {
            _clean = !_clean;
            _rig.Leave();
            Off();
            _lay = true;
            _status.text = Tx.T(_clean ? "Só a foto, como ela vai ser salva. Tecla H: os controles voltam" : "");
            Paint();
        }

        // Olhar ----------------------------------------------------------------------------

        /// <summary>A cabeça e os olhos estão indo para a câmera.</summary>
        internal bool Gazing => _shot != null && One.looks && !One.mate && One.head > 0.5f && !_shot.bends.Any(b => b.who == Who && (b.bone == (int)HumanBodyBones.Head || b.bone == (int)HumanBodyBones.Neck));

        internal void GazeSwitch() {
            if (!Gazing) { Gaze(); return; }
            Each(null, (s, i) => { var o = s.One(i); (o.looks, o.head) = (false, 0.35f); }, _shot.Team is { Close: true });
            _status.text = Tx.T("A cabeça e os olhos voltaram a ser os da pose");
        }

        // Atalhos --------------------------------------------------------------------------

        private static bool Typing(VisualElement at) {
            for (; at != null; at = at.parent) if (at is TextField || at.ClassListContains("unity-base-text-field")) return true;
            return false;
        }

        /// <summary>Uma tecla em qualquer lugar da janela. Verdadeiro se ela foi usada.</summary>
        internal bool Shortcut(KeyCode k, bool ctrl, bool shift, bool alt) {
            if (alt) return false;
            if (ctrl) {
                switch (k) {
                    case KeyCode.Z: if (shift) Redo(); else Undo(); return true;
                    case KeyCode.Y: Redo(); return true;
                    case KeyCode.S: Save(ModelCamera.Folder); return true;
                    default: return false;
                }
            }
            switch (k) {
                case KeyCode.Tab: Mode(!_flat); return true;
                case KeyCode.H: CleanView(); return true;
                case KeyCode.F1: ShowKeys(!KeysShown); return true;
                case KeyCode.Escape when KeysShown: ShowKeys(false); return true;
            }
            if (_flat || _stage == null) return false;
            switch (k) {
                case KeyCode.L: if (Them.Human) GazeSwitch(); return true;
                case KeyCode.F: Change(null, s => s.Frame(s.frame)); return true;
                case KeyCode.Alpha1: case KeyCode.Keypad1: Change(null, s => s.Frame(PhotoFrame.Face)); return true;
                case KeyCode.Alpha2: case KeyCode.Keypad2: Change(null, s => s.Frame(PhotoFrame.Bust)); return true;
                case KeyCode.Alpha3: case KeyCode.Keypad3: Change(null, s => s.Frame(PhotoFrame.Body)); return true;
                default: return false;
            }
        }

        private void Keys(VisualElement body) {
            body.focusable = true;
            void Used(KeyDownEvent e) {
                e.StopImmediatePropagation();
#if UNITY_6000_0_OR_NEWER
                body.focusController?.IgnoreEvent(e);
#else
                e.PreventDefault();
#endif
            }
            KeyCode last = KeyCode.None;
            body.RegisterCallback<KeyDownEvent>(e => {
                // Dentro de um campo de escrever, as teclas são do campo.
                if (!_flying && Typing(e.target as VisualElement)) return;
                // O Unity manda a mesma tecla duas vezes, uma com o código e outra com a letra: a segunda acompanha a primeira.
                if (e.keyCode == KeyCode.None) { if (_flying || last != KeyCode.None) Used(e); return; }
                last = KeyCode.None;
                if (FlyKey(e.keyCode, true) || Shortcut(e.keyCode, e.actionKey, e.shiftKey, e.altKey)) { last = e.keyCode; Used(e); }
            }, TrickleDown.TrickleDown);
            body.RegisterCallback<KeyUpEvent>(e => { if (FlyKey(e.keyCode, false)) e.StopPropagation(); }, TrickleDown.TrickleDown);
            // Um botão clicado ficava com o teclado, e as teclas da foto paravam de responder.
            body.RegisterCallback<PointerUpEvent>(e => body.schedule.Execute(Refocus), TrickleDown.TrickleDown);
            body.schedule.Execute(Refocus);
        }

        private void Refocus() {
            if (_view?.panel == null) return;
            var at = _view.panel.focusController.focusedElement as VisualElement;
            if (at == null || at is Button || at == _view.parent || at.ClassListContains("unity-scroll-view")) _view.Focus();
        }

        private void OnFocus() => _view?.schedule.Execute(Refocus);
        private void OnLostFocus() => FlyEnd();

        internal void ShowKeys(bool on) {
            if (_keys == null) return;
            _keys.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            Paint();
        }

        /// <summary>A lista fica por cima da foto, com o que vale no modo de agora aceso.</summary>
        private void KeyList(VisualElement frame) {
            _keys = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            _keys.AddToClassList("forge-keys");
            _keys.style.display = DisplayStyle.None;
            frame.Add(_keys);
            var close = Press("Fechar  Esc", "Volta para a foto", () => ShowKeys(false));
            close.style.alignSelf = Align.FlexEnd;
            _keys.Add(close);
            var all = new VisualElement();
            all.AddToClassList("forge-keys-all");
            _keys.Add(all);
            for (var i = 0; i < Helps.Length; i++) {
                var k = i;
                var part = new VisualElement();
                part.AddToClassList("forge-keys-part");
                all.Add(part);
                part.Add(ForgeTheme.Text(Helps[i].title, "forge-section"));
                foreach (var (key, does) in Helps[i].rows) {
                    var row = new VisualElement();
                    row.AddToClassList("forge-keys-row");
                    part.Add(row);
                    row.Add(ForgeTheme.Text(key, "forge-key"));
                    row.Add(ForgeTheme.Text(does, "forge-key-does"));
                }
                _paints.Add(() => part.style.opacity = k == 0 || k == 3 == _flat ? 1f : 0.5f);
            }
        }
    }
}
