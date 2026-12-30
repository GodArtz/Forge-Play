using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Puxa PhysBones pela mira ou, no modo mão, pelo cursor. O ajudante do SDK só conhece o cursor, então fica desligado enquanto se anda.
    /// Durante o puxão o mouse move a "mão" em vez da câmera: senão o corpo giraria junto e nada esticaria.
    /// </summary>
    internal sealed class BoneGrabber : IDisposable {
        private const float Pull = 0.025f, MaxReach = 1.5f;

        private readonly Camera _camera;
        private readonly List<PhysBoneGrabHelper> _paused = new List<PhysBoneGrabHelper>();
        private PhysBoneManager.Grab _grab;
        private Vector3 _hand, _start;

        public bool Holding => _grab != null;
        /// <summary>O PhysBone na mão, ou null.</summary>
        public VRCPhysBoneBase Chain => Holding && PhysBoneManager.Inst != null ? PhysBoneManager.Inst.FindPhysBone(_grab.chainId) : null;

        public BoneGrabber(Camera camera) {
            _camera = camera;
            foreach (var h in Object.FindObjectsByType<PhysBoneGrabHelper>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                if (!h.enabled) continue;
                h.enabled = false;
                _paused.Add(h);
            }
        }

        /// <param name="limit">Só vale o que estiver antes desta distância.</param>
        public bool TryGrab(Ray ray, float limit = float.PositiveInfinity) {
            if (PhysBoneManager.Inst == null || Holding) return Holding;
            _grab = PhysBoneManager.Inst.AttemptGrab(-1, ray, out var origin);
            if (_grab == null) return false;
            if (Vector3.Dot(origin - ray.origin, ray.direction) > limit) { Release(false); return false; }
            _start = _camera.transform.InverseTransformPoint(origin);
            // Na altura do osso, para o primeiro movimento não dar um salto.
            _hand = _start = OnRay(ray, _start.z);
            return true;
        }

        private Vector3 OnRay(Ray ray, float depth) {
            var d = _camera.transform.InverseTransformDirection(ray.direction);
            return d.z > 0.001f ? d * (depth / d.z) : _start;
        }

        /// <summary>Leva a mão até o cursor; a roda aproxima e afasta.</summary>
        public void Follow(Ray ray, float zoom) {
            if (Holding) _hand = OnRay(ray, Mathf.Max(0.1f, _hand.z + zoom * Pull * 2f * Mathf.Max(0.1f, _start.z)));
        }

        /// <summary>Move a mão com o mouse; a roda aproxima e afasta.</summary>
        public void Move(Vector2 look, float zoom) {
            if (!Holding) return;
            var depth = Mathf.Max(0.1f, _start.z);
            _hand += new Vector3(look.x, look.y, zoom * 2f) * (Pull * depth);
            _hand = _start + Vector3.ClampMagnitude(_hand - _start, MaxReach * Mathf.Max(0.5f, depth));
        }

        public void LateTick() {
            if (Holding) _grab.GlobalPosition = _camera.transform.TransformPoint(_hand) + _grab.LocalOffset;
        }

        /// <param name="pose">Deixa o osso parado onde está, se o PhysBone permitir.</param>
        public void Release(bool pose) {
            if (!Holding) return;
            if (PhysBoneManager.Inst != null) PhysBoneManager.Inst.ReleaseGrab(_grab, pose);
            _grab = null;
        }

        public void Dispose() {
            Release(false);
            foreach (var h in _paused) if (h != null) h.enabled = true;
        }
    }
}
