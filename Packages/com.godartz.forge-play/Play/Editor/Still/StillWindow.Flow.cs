using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>As peças que seguem a pose, e a foto sorteada.</summary>
    public sealed partial class StillWindow {
        /// <summary>Quanto a foto fica parada antes de as peças se ajeitarem.</summary>
        private const double Calm = 0.35;
        private double _flowAt, _flowWhen, _flowDrawn;
        private int _flowSeen, _flowPast;
        private bool _owed, _flowClean;

        private PopSpots[] Bodies() => _stage.Spots(_shot);

        /// <summary>Com a foto parada, as peças deslizam para o espaço livre. Não conta como um passo de Desfazer.</summary>
        private void Flow() {
            var now = EditorApplication.timeSinceStartup;
            if (Thumb.Glide((float)(now - _flowAt))) {
                Quiet();
                if (!Thumb.Gliding) { Rebase(); Paint(); }
            }
            _flowAt = now;
            if (Thumb.Gliding) return;
            if (_dirty || _drawnAt != _flowDrawn || _seen != _flowSeen || Peeking || _rig.Dragging || _flying || Holding || Thumb.Writing || !Thumb.On) {
                (_flowDrawn, _flowSeen, _flowWhen, _owed) = (_drawnAt, _seen, now + Calm, true);
                return;
            }
            if (!_owed || now < _flowWhen) return;
            _owed = false;
            if (!Thumb.Pieces.Any(p => p.auto)) return;
            var who = Bodies();
            if (!Thumb.Stale(who, 30f)) return;
            (_flowClean, _flowPast) = (!Pending, _past.Count);
            Thumb.Arrange(who, false);
        }

        /// <summary>As peças já no lugar, sem esperar: antes de salvar.</summary>
        private void Rest() {
            if (!Thumb.On || !Thumb.Pieces.Any(p => p.auto)) return;
            if (!Thumb.Gliding) (_flowClean, _flowPast) = (!Pending, _past.Count);
            if (!Thumb.Arrange(Bodies(), true)) return;
            Quiet();
            Rebase();
            Paint();
        }

        private void Quiet() {
            _seen = Thumb.Version;
            _shot.thumb = Thumb.Snapshot();
            _lay = true;
        }

        /// <summary>O que o Forge ajeitou sozinho não é uma edição sua por confirmar.</summary>
        private void Rebase() {
            if (!_flowClean || _past.Count != _flowPast) return;
            var now = JsonUtility.ToJson(_shot);
            if (_base == "") _first = now; else _base = now;
        }

        /// <summary>Uma foto sorteada inteira. O que está travado, arrastado ou desligado em "O que a foto pronta troca" fica.</summary>
        internal void Surprise() {
            if (_stage == null) return;
            Sync();
            Take(_rolled = PhotoMix.Lucky(_shot.Count), null, true);
        }
    }
}
