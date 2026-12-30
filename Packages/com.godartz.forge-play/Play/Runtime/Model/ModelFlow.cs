using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    public sealed partial class PhotoMix {
        private static readonly List<PhotoMix> Drawn = new List<PhotoMix>();
        private const int Remembered = 10;

        /// <summary>Uma foto pronta sorteada, já variada. As últimas não voltam logo.</summary>
        /// <param name="people">Quantos estão na foto: um grupo ganha foto de grupo, quando há uma do tamanho dele.</param>
        internal static PhotoMix Lucky(int people) {
            var size = All.Any(m => m.People == people) ? people : 1;
            // Primeiro o tema, depois a foto: um tema com muitas não sai mais que os outros.
            var groups = Groups.Select(g => g.mixes.Where(m => m.People == size).ToArray()).Where(g => g.Length > 0).ToList();
            var fresh = groups.Select(g => g.Where(m => !Drawn.Contains(m)).ToArray()).Where(g => g.Length > 0).ToList();
            if (fresh.Count == 0) { var last = Drawn.LastOrDefault(); fresh = groups.Select(g => g.Where(m => m != last).ToArray()).Where(g => g.Length > 0).ToList(); }
            if (fresh.Count == 0) fresh = groups;
            T One<T>(IReadOnlyList<T> of) => of[Mathf.Min(of.Count - 1, (int)Studio.Roll(0f, of.Count))];
            var got = One(One(fresh));
            Drawn.Remove(got);
            Drawn.Add(got);
            if (Drawn.Count > Remembered) Drawn.RemoveAt(0);
            return got.Another(null);
        }
    }

    public sealed partial class StudioModel {
        private Vector2[] _calm;
        private float _calmFor, _flowIn;
        private Point _flowBase;
        /// <summary>As peças de uma foto intocada estão deslizando sozinhas.</summary>
        private bool Drifting => _flowBase != null && _flowBase == _base && Thumb.Gliding;
        private bool _lucky;

        /// <summary>Quando a pose e a câmera param, as peças deslizam para o espaço livre. Numa dança elas ficam quietas.</summary>
        private void Flow(float dt) {
            if (Thumb.Glide(dt)) {
                if (!Thumb.Gliding) Rebase();
                return;
            }
            if (!Studio.Inside || !Present || !Thumb.On || Thumb.Writing || Camera.Thumbs.Holding || _popped != null || !Thumb.Pieces.Any(p => p.auto)) { _calm = null; return; }
            if ((_flowIn -= dt) > 0f) return;
            _flowIn = 0.15f;
            var who = Camera.Posing.Select(c => Camera.Spots(c)).Where(s => s != null).ToArray();
            if (who.Length == 0) return;
            var at = Thumb.Points(who);
            if (Thumb.Apart(at, _calm) > 14f) { (_calm, _calmFor) = (at, 0f); return; }
            if ((_calmFor += 0.15f) < 0.3f || !Thumb.Stale(who, 36f)) return;
            _flowBase = _base != null && _base.SameSheet ? _base : null;
            // Numa foto que ainda está se montando elas já chegam no lugar.
            if (Thumb.Arrange(who, _develop >= 0f) && !Thumb.Gliding) Rebase();
        }

        /// <summary>O que o Forge ajeitou sozinho não é uma edição sua por confirmar.</summary>
        private void Rebase() {
            if (_flowBase != null && _flowBase == _base) _base.Settle();
            _flowBase = null;
        }

        /// <summary>Uma foto sorteada inteira. As peças travadas ou arrastadas e as partes desligadas ficam.</summary>
        public void Lucky() {
            if (!Studio.Inside) { _walk.Tell("Entre no estúdio para gerar a foto"); return; }
            if (!Human) { _walk.Tell("As poses são para avatar humanoide"); return; }
            Edit.Mark(EditPart.Mix);
            var next = PhotoMix.Lucky(Team != null ? Team.Count : 1);
            _lucky = true;
            try { if (Use(next, true)) _rolled = next; } finally { _lucky = false; }
        }
    }
}
