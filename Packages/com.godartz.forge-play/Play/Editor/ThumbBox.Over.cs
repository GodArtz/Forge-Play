using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A peça na frente do personagem, atrás dele, ou só com uma parte do corpo por cima.</summary>
    internal sealed partial class ThumbBox {
        private readonly Button[] _overs = new Button[Thumb.Overs.Length];
        private Label _overWhy;
        private GameObject _bodyOf;
        private bool _human, _tail;

        /// <summary>Quem posa na foto. É ele que diz se há mãos e cauda.</summary>
        internal Func<GameObject> Body = () => PlaySession.Current?.Avatar != null ? PlaySession.Current.Avatar.gameObject : null;

        private void OverPart() {
            var all = Wrap(_piece, "O que passa por cima desta peça");
            for (var i = 0; i < _overs.Length; i++) {
                var (name, note, part) = Thumb.Overs[i];
                var had = all.childCount;
                State(all, name, note, () => Thumb.IsOver(part), () => Thumb.Over(part));
                _overs[i] = (Button)all[had];
            }
            _piece.Add(_overWhy = ForgeTheme.Text("Este avatar não é humanoide: não dá para separar as partes. O corpo inteiro funciona.", "forge-hint"));
        }

        private void FillOver() {
            var body = Body?.Invoke();
            if (_bodyOf != body || body == null) {
                _bodyOf = body;
                _human = body != null && BodyOver.Read(body, new Dictionary<Transform, Vector4>());
                _tail = _human && BodyOver.HasTail(body);
            }
            for (var i = 0; i < _overs.Length; i++) {
                var part = Thumb.Overs[i].part;
                var single = part != 0 && part != BodyOver.All;
                _overs[i].SetEnabled(!single || _human);
                if (part == BodyOver.Tail) _overs[i].style.display = _tail || Thumb.IsOver(part) ? DisplayStyle.Flex : DisplayStyle.None;
            }
            _overWhy.style.display = body != null && !_human ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
