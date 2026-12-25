using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O gato, os planetas e quem cuida do telescópio, numa malha só. Cada peça tem um número e um lugar por quadro, e o shader do quarto a leva até ele:
    /// a luz é contada onde ela está, e o mesmo desenho serve para o reflexo na água.
    /// </summary>
    internal sealed class Critters {
        public const int Most = 40;
        private static readonly int Parts = Shader.PropertyToID("_FwParts");
        public readonly Matrix4x4[] parts = new Matrix4x4[Most];
        public readonly RoomMesh mesh = new RoomMesh();

        public Critters() { for (var i = 0; i < Most; i++) parts[i] = Matrix4x4.identity; }

        public Mesh Make(string name) {
            var m = mesh.Make(name);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 700f);
            return m;
        }

        public void Send(Material paint) => paint.SetMatrixArray(Parts, parts);

        public static float Yaw(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        public static float Ease(float dt, float time) => 1f - Mathf.Exp(-dt / time);
    }

    /// <summary>Os passos de quem anda: um pé de cada vez, a cada passada.</summary>
    internal sealed class Steps {
        private int _foot;
        private float _walked;
        private Vector3 _was;
        private bool _start = true;

        /// <summary>Verdadeiro quando um pé acabou de tocar o chão; where é o lugar dele.</summary>
        public bool Walk(Vector3 here, bool on, out Vector3 where) {
            var go = _start ? Vector3.zero : here - _was;
            (_was, _start) = (here, false);
            go.y = 0f;
            where = here;
            if (!on || go.magnitude > 1f) { _walked = 0.5f; return false; }
            _walked += go.magnitude;
            if (_walked < 0.68f) return false;
            _walked = 0f;
            _foot = 1 - _foot;
            where += Vector3.Cross(Vector3.up, go.normalized) * (_foot == 0 ? 0.09f : -0.09f);
            return true;
        }
    }
}
