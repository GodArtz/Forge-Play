using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>No 2D: escolher várias peças com um retângulo, e o teclado.</summary>
    public sealed partial class StillWindow {
        private VisualElement _rope;
        private bool _roped, _adds, _edge;
        private Vector2 _ropeFrom;

        private void Ropes(VisualElement view) {
            view.Add(_rope = new VisualElement { pickingMode = PickingMode.Ignore });
            _rope.AddToClassList("forge-rope");
            _rope.style.display = DisplayStyle.None;
        }

        /// <summary>O clique é numa moldura que ainda não foi escolhida.</summary>
        private bool OnFrame(Vector2 at) => _flat && _stage != null && _shot.thumbOn && _stage.Sheet.At(new Vector2(at.x * ThumbArt.Wide, at.y * ThumbArt.High)) is { kind: ThumbKind.Frame } p && !Thumb.IsChosen(p);

        /// <param name="adds">As que já estavam escolhidas continuam.</param>
        internal void Lasso(Vector2 at, bool adds) {
            if (!_shot.thumbOn) return;
            (_roped, _adds, _ropeFrom) = (true, adds, at);
            _kept0 = adds ? Thumb.Chosen : System.Array.Empty<ThumbPiece>();
        }

        private System.Collections.Generic.IReadOnlyList<ThumbPiece> _kept0;

        internal void Rope(Vector2 at) {
            Vector2 a = Vector2.Max(Vector2.zero, Vector2.Min(_ropeFrom, at)), b = Vector2.Min(Vector2.one, Vector2.Max(_ropeFrom, at));
            _rope.style.display = DisplayStyle.Flex;
            _rope.style.left = Length.Percent(a.x * 100f);
            _rope.style.top = Length.Percent(a.y * 100f);
            _rope.style.width = Length.Percent((b.x - a.x) * 100f);
            _rope.style.height = Length.Percent((b.y - a.y) * 100f);
            var all = _stage.Sheet.Within(Rect.MinMaxRect(a.x, a.y, b.x, b.y));
            if (_adds) all.AddRange(_kept0);
            Thumb.Choose(all);
        }

        private void Unrope() {
            if (!_roped) return;
            _roped = false;
            _rope.style.display = DisplayStyle.None;
            if (Thumb.Selected != null && _tab != FramePage) Go(FramePage);
        }

        /// <summary>Uma tecla com a foto na frente. Verdadeiro se ela foi usada.</summary>
        private bool Press2(KeyDownEvent e) {
            if (e.actionKey && e.keyCode == KeyCode.A) return Order("SelectAll");
            if (e.actionKey && e.keyCode == KeyCode.D) return Order("Duplicate");
            if (Thumb.Selected == null || !_shot.thumbOn) return false;
            var step = e.shiftKey ? 20f : 2f;
            switch (e.keyCode) {
                case KeyCode.Delete: case KeyCode.Backspace: Thumb.Erase(); return true;
                case KeyCode.Escape: Thumb.Select(null); return true;
                case KeyCode.LeftArrow: Thumb.Shift(new Vector2(-step, 0f)); return true;
                case KeyCode.RightArrow: Thumb.Shift(new Vector2(step, 0f)); return true;
                case KeyCode.UpArrow: Thumb.Shift(new Vector2(0f, -step)); return true;
                case KeyCode.DownArrow: Thumb.Shift(new Vector2(0f, step)); return true;
                case KeyCode.PageUp: Thumb.Raise(1); return true;
                case KeyCode.PageDown: Thumb.Raise(-1); return true;
                default: return false;
            }
        }

        private bool Order(string name) {
            if (_shot == null || !_shot.thumbOn) return false;
            switch (name) {
                case "SelectAll": if (_tab != FramePage) Go(FramePage); Thumb.ChooseAll(); return true;
                case "Duplicate": Thumb.Double(); return true;
                case "Delete": case "SoftDelete": if (Thumb.Selected == null) return false; Thumb.Erase(); return true;
                default: return false;
            }
        }
    }
}
