using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>O menu radial dentro da tela do jogo. É o mesmo da janela, na mesma página.</summary>
    internal sealed class ScreenMenu : IDisposable {
        // Medidos numa captura do jogo: 400 px de diâmetro em 1152 de altura. O resto é a folga do desenho.
        private const float Size = 408f, Margin = 10f;
        /// <summary>Tempo para o menu crescer de 0 a 1 ao abrir; ao fechar faz o mesmo ao contrário.</summary>
        private const float Grow = 0.5f;

        private readonly MenuNavigator _menu;
        private readonly RadialView _radial;
        private readonly ScreenUi _ui;
        private readonly VisualElement _frame;
        private readonly MenuMover _mover;
        private float _shown;

        public bool Open { get; private set; }
        /// <summary>O usuário está escolhendo onde o menu fica: nenhuma fatia responde.</summary>
        public bool Moving => _mover.Active;

        public ScreenMenu(MenuNavigator menu, ScreenUi ui) {
            _menu = menu;
            _ui = ui;
            ui.Root.Add(_frame = new VisualElement { pickingMode = PickingMode.Ignore });
            _frame.style.position = Position.Absolute;
            _frame.style.width = _frame.style.height = Size;
            _frame.style.display = DisplayStyle.None;
            _frame.Add(_radial = new RadialView { pickingMode = PickingMode.Ignore });
            _radial.style.width = _radial.style.height = Size;
            _mover = new MenuMover(ui);
        }

        public void Move() {
            if (!Open) Toggle();
            _radial.Recenter();
            _mover.Begin();
        }

        public void EndMove(bool keep) {
            if (!Moving) return;
            _mover.End(keep);
            _radial.Recenter();
        }

        /// <summary>Um quadro do ajuste de posição.</summary>
        public void Edit(PlayInput input) {
            if (input.menu) { EndMove(false); return; }
            if (_mover.Tick(input)) _radial.Recenter();
        }

        public void Toggle() {
            EndMove(false);
            Open = !Open;
            // Ao fechar, o conteúdo fica até o menu terminar de encolher.
            if (Open) _radial.Bind(_menu);
            _frame.style.display = DisplayStyle.Flex;
            Draw();
            _menu.Play(Open ? MenuSound.Open : MenuSound.Close);
        }

        public void Steer(PlayInput input) { if (Open && !Moving) _radial.Steer(input.cursor, input.click, input.back); }

        public void Tick(float dt) {
            if (!Open && _shown <= 0f) return;
            var shown = Mathf.Clamp01(_shown + (Open ? dt : -dt) / Grow);
            if (shown != _shown) {
                _shown = shown;
                Draw();
                if (shown <= 0f) {
                    _radial.Bind(null);
                    _frame.style.display = DisplayStyle.None;
                    return;
                }
            }
            if (!_ui.Ready) return;
            // Cresce a partir do centro e nunca sai da tela.
            var size = Mathf.Min(MenuSettings.Size, (Mathf.Min(_ui.Width, _ui.Height) - 2f * Margin) / Size);
            var half = Size * size * 0.5f + Margin;
            var at = _mover.Fit(Moving ? _mover.At : MenuSettings.At, half);
            _frame.style.left = at.x - Size * 0.5f;
            _frame.style.top = at.y - Size * 0.5f;
            _mover.Draw(at, half);
            _frame.style.scale = new Scale(Vector3.one * size);
            _frame.style.opacity = MenuSettings.Opacity;
        }

        private void Draw() {
            // Rápido no começo e suave no fim. Fechar percorre a mesma curva de volta.
            var left = 1f - _shown;
            _radial.style.scale = new Scale(Vector3.one * (1f - left * left * left));
        }

        public void Dispose() => _radial.Bind(null);
    }
}
