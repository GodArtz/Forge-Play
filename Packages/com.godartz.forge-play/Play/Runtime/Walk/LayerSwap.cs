using System.Collections.Generic;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Põe o avatar numa camada só dele enquanto uma câmera desenha, e devolve logo depois.
    /// É o que permite fotografar só o avatar, ou só o cenário. Trocar a cada foto custa caro; quem é usado sempre fica na camada o teste todo.
    /// </summary>
    internal sealed class LayerSwap {
        private readonly List<GameObject> _parts = new List<GameObject>();
        private readonly List<int> _layers = new List<int>();
        private bool _moved;

        public int Layer { get; }
        public int Mask => 1 << Layer;

        public bool Empty => _parts.Count == 0;

        public LayerSwap(int layer) => Layer = layer;

        /// <summary>Camada sem nome, que ninguém usa. Cada número dá uma diferente.</summary>
        public static int Unused(int index) {
            for (var l = 30; l > 8; l--) if (LayerMask.LayerToName(l) == "" && index-- == 0) return l;
            return 8 + index;
        }

        public void Collect(params GameObject[] roots) {
            Restore();
            _parts.Clear();
            foreach (var root in roots)
                if (root != null) foreach (var r in root.GetComponentsInChildren<Renderer>(true)) _parts.Add(r.gameObject);
        }

        /// <param name="all">Também as peças desligadas, para valer quando forem ligadas.</param>
        public void Move(bool all = false) {
            if (_moved) return;
            _moved = true;
            _layers.Clear();
            foreach (var p in _parts) {
                _layers.Add(p != null ? p.layer : 0);
                if (p != null && (all || p.activeInHierarchy)) p.layer = Layer;
            }
        }

        public void Restore() {
            if (!_moved) return;
            _moved = false;
            for (var i = 0; i < _parts.Count; i++) if (_parts[i] != null && _parts[i].layer != _layers[i]) _parts[i].layer = _layers[i];
        }
    }
}
