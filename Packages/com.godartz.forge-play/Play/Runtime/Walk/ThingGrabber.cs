using System.Collections.Generic;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Objeto que dá para pegar, soltar e devolver ao lugar.</summary>
    internal sealed class Thing {
        public readonly Transform Root;
        public readonly Rigidbody Body;
        public readonly bool Falls;
        private readonly Vector3 _home;
        private readonly Quaternion _turn;

        /// <param name="falls">Solto ele cai; senão fica parado no ar onde foi deixado.</param>
        public Thing(Transform root, bool falls) {
            Root = root;
            Falls = falls;
            _home = root.position;
            _turn = root.rotation;
            Body = root.gameObject.AddComponent<Rigidbody>();
            Body.mass = 0.5f;
            Body.isKinematic = !falls;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        /// <summary>O Unity 6 trocou o nome da velocidade do corpo; o 2022 só conhece o antigo.</summary>
        public static void SetSpeed(Rigidbody body, Vector3 speed) {
#if UNITY_6000_0_OR_NEWER
            body.linearVelocity = speed;
#else
            body.velocity = speed;
#endif
        }

        public void Restore() {
            if (!Body.isKinematic) {
                SetSpeed(Body, Vector3.zero);
                Body.angularVelocity = Vector3.zero;
            }
            Root.SetPositionAndRotation(_home, _turn);
            Body.position = _home;
            Body.rotation = _turn;
        }
    }

    /// <summary>Pega objetos com o clique, como no jogo: ficam na mão até o botão direito soltar.</summary>
    internal sealed class ThingGrabber {
        private const float MaxThrow = 4f, Lost = 6f;
        private readonly Camera _camera;
        private readonly List<Thing> _all = new List<Thing>();
        private readonly float _floor;
        private float _far;
        private Vector3 _before, _speed;
        private Quaternion _turn;

        public Thing Held { get; private set; }

        public ThingGrabber(Camera camera, float floor) {
            _camera = camera;
            _floor = floor;
        }

        public void Add(Thing t) => _all.Add(t);

        /// <summary>O objeto na mira, ou null.</summary>
        public Thing Look(Ray ray, float reach) {
            if (!Physics.Raycast(ray, out var hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return null;
            var t = _all.Find(x => x.Root == hit.transform && x.Root.gameObject.activeInHierarchy);
            return t != null && hit.distance < reach ? t : null;
        }

        public void Take(Thing t) {
            Drop(false);
            Held = t;
            t.Body.isKinematic = true;
            t.Body.interpolation = RigidbodyInterpolation.None;
            // Na mão ele não esbarra em nada: nem no corpo, nem na mira.
            foreach (var c in t.Root.GetComponentsInChildren<Collider>()) c.enabled = false;
            _far = Mathf.Max(0.3f, _camera.transform.InverseTransformPoint(t.Root.position).z);
            _turn = Quaternion.Inverse(_camera.transform.rotation) * t.Root.rotation;
            _before = t.Root.position;
            _speed = Vector3.zero;
        }

        /// <param name="keepSpeed">Leva o impulso da mão. No teleporte ele seria um arremesso falso.</param>
        public void Drop(bool keepSpeed) {
            if (Held == null) return;
            var t = Held;
            Held = null;
            if (t.Root == null) return;
            foreach (var c in t.Root.GetComponentsInChildren<Collider>()) c.enabled = true;
            t.Body.position = t.Root.position;
            t.Body.interpolation = RigidbodyInterpolation.Interpolate;
            t.Body.isKinematic = !t.Falls;
            if (t.Falls) Thing.SetSpeed(t.Body, keepSpeed ? Vector3.ClampMagnitude(_speed, MaxThrow) : Vector3.zero);
        }

        public void Reach(float zoom) => _far = Mathf.Clamp(_far * (1f + zoom * 0.1f), 0.3f, 4f);

        public void RestoreAll() {
            Drop(false);
            foreach (var t in _all) t.Restore();
        }

        /// <summary>Depois da câmera deste quadro.</summary>
        public void LateTick(Ray ray, float dt) {
            foreach (var t in _all) if (t != Held && t.Root.position.y < _floor - Lost) t.Restore();
            if (Held == null) return;
            var forward = _camera.transform.InverseTransformDirection(ray.direction);
            var at = ray.GetPoint(_far / Mathf.Max(0.2f, forward.z));
            // Não atravessa a parede nem o chão.
            if (Physics.SphereCast(ray, 0.08f, out var hit, Vector3.Distance(ray.origin, at), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.distance > 0.3f && hit.rigidbody == null && hit.collider.GetComponentInParent<Animator>() == null) at = ray.GetPoint(hit.distance);
            Held.Root.SetPositionAndRotation(at, _camera.transform.rotation * _turn);
            if (dt > 0f) _speed = Vector3.Lerp(_speed, (at - _before) / dt, 1f - Mathf.Exp(-dt * 15f));
            _before = at;
        }
    }
}
