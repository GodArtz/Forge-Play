using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>As fotos pequenas dos botões: o avatar de verdade, com a escolha já aplicada, sem mexer na foto grande.</summary>
    internal sealed partial class StillStage {
        public const int SmallWide = 176, SmallHigh = 132;

        /// <summary>Outro cenário, só das pequenas: o da foto grande não perde as partículas nem o lugar em que está.</summary>
        private StudioSet _spare;
        private readonly List<Transform> _setRoots = new List<Transform>(), _spareRoots = new List<Transform>();
        private bool _small;
        /// <summary>Só esta pessoa no quadro, ou -1: todas.</summary>
        private int _only = -1;

        private StudioSet Set => _small ? _spare : _set;

        private StudioSet Scenery(List<Transform> roots) {
            var was = _holder.childCount;
            var made = StudioSet.Alone(_holder, StudioSet.ScaleOf(_eye));
            for (var i = was; i < _holder.childCount; i++) roots.Add(_holder.GetChild(i));
            return made;
        }

        private static void Veil(List<Transform> roots, bool on) {
            foreach (var t in roots) if (t != null) foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = on;
        }

        /// <summary>Desenha outra foto num quadro pequeno. Depois da última é preciso Settle.</summary>
        /// <param name="only">Quem aparece no quadro, ou -1 para todos.</param>
        public void Miniature(StillShot s, RenderTexture to, int only = -1) {
            if (!Alive) return;
            if (_spare == null) {
                _spare = Scenery(_spareRoots);
                foreach (var t in _spareRoots) foreach (var c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }
            var still = Still;
            (Still, _small, _only) = (false, true, only);
            Veil(_setRoots, true);
            Veil(_spareRoots, false);
            try { Picture(s, to); } finally {
                Veil(_setRoots, false);
                Veil(_spareRoots, true);
                (Still, _small, _only) = (still, false, -1);
            }
        }

        private Material _cutter;
        private IEnumerable<int> _asked;

        /// <summary>O mesmo, e o recorte do que passa por cima de uma peça, para montar o quadro em camadas.</summary>
        internal PopSpots[] Miniature(StillShot s, RenderTexture to, RenderTexture cut, int want) {
            if (!Alive) return new PopSpots[0];
            if (_cutter == null) _cutter = new Material(Shader.Find("Hidden/GodArtz/Forge/ThumbLay")) { hideFlags = HideFlags.HideAndDontSave };
            var over = new BodyOver();
            try {
                (_covers, _asked) = (over, new[] { want });
                Miniature(s, to);
                _cutter.SetTexture("_Mask", over.Of(want) is { } m ? m : (Texture)Texture2D.blackTexture);
                Graphics.Blit(to, cut, _cutter, 4);
            } finally {
                (_covers, _asked) = (null, null);
                over.Dispose();
            }
            return Spots(s);
        }

        /// <summary>Todos e a câmera de volta ao que a foto grande mostra.</summary>
        public void Settle(StillShot s) {
            if (!Alive) return;
            Seat(s);
            Aim(s);
            Look(s);
            Aim(s);
            // As luzes e as cores globais são as da pequena: o próximo desenho da grande as põe de novo.
            _dressed = null;
            Moved();
        }

        /// <summary>Quantas pessoas já existem aqui. Uma pequena não cria mais ninguém.</summary>
        public int Ready => _sitters.Count;

        /// <summary>O avatar da câmera, no ponto para onde as luzes apontam, de 0 a 1 com a origem em cima.</summary>
        public Vector2 LampAim() {
            var v = _camera.WorldToViewportPoint(Vector3.up * _eye * 0.7f);
            return v.z > 0f ? new Vector2(v.x, 1f - v.y) : new Vector2(0.5f, 0.5f);
        }
    }
}
