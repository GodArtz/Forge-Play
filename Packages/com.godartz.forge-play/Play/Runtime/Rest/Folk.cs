using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Gente simples que mora nos cenários: casaco, cabeça lisa, sem rosto e sem dedos. Três peças que se mexem: o corpo, a cabeça e o braço direito.
    /// Olham quem chega perto e cumprimentam. Nada aqui fala nem atrapalha o caminho.
    /// </summary>
    internal sealed class Folk {
        public const int Pieces = 3;
        private static readonly Vector3 Arm = new Vector3(0.165f, 1.345f, 0f), Neck = new Vector3(0f, 1.47f, 0f);
        private readonly Matrix4x4[] _parts;
        private readonly int _first;
        private readonly bool _sits;
        private readonly float _own;
        private float _look, _nod, _seen, _wave;

        public Vector3 at;
        public float yaw;
        /// <summary>O que a mão direita faz quando nada acontece: graus para a frente, e o quanto ela se mexe.</summary>
        public float rest, busy;
        /// <summary>O quanto a cabeça fica baixa, de quem lê.</summary>
        public float reads;

        internal struct Dress { public Color coat, skin, hair, hat, apron, legs; }

        public Folk(Critters c, int first, Vector3 at, float yaw, bool sits, Dress d, Action<RoomMesh> hand = null) {
            (_parts, _first, this.at, this.yaw, _sits, _own) = (c.parts, first, at, yaw, sits, first * 1.7f);
            var m = c.mesh;
            var line = new[] { new Vector2(0.225f, 0.40f), new Vector2(0.205f, 0.66f), new Vector2(0.168f, 0.98f), new Vector2(0.185f, 1.22f), new Vector2(0.180f, 1.33f), new Vector2(0.125f, 1.42f), new Vector2(0.074f, 1.46f), new Vector2(0.072f, 1.51f) };
            var from = sits ? 1.55f / 7f : 0f;
            Vector3 Coat(float u, float v) {
                float a = u * Mathf.PI * 2f, s = Mathf.Lerp(from, 1f, v) * (line.Length - 1);
                var i = Mathf.Min(line.Length - 2, (int)s);
                Vector2 p0 = line[Mathf.Max(0, i - 1)], p1 = line[i], p2 = line[i + 1], p3 = line[Mathf.Min(line.Length - 1, i + 2)];
                var k = s - i;
                var p = 0.5f * (2f * p1 + (p2 - p0) * k + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (k * k) + (3f * p1 - p0 - 3f * p2 + p3) * (k * k * k));
                return new Vector3(Mathf.Cos(a) * p.x * 1.06f, p.y, Mathf.Sin(a) * p.x * Mathf.Lerp(0.80f, 1f, Mathf.InverseLerp(1.38f, 1.48f, p.y)));
            }
            m.Tag(first).Of(d.coat, Stuff.Fabric).Sheet(Coat, 22, 20, Vector2.one);
            var legs = d.legs == default ? new Color(0.05f, 0.05f, 0.065f) : d.legs;
            if (sits) {
                // O colo do casaco e as pernas dobradas. O assento fica 0,80 acima do chão do corpo.
                m.Round(new Vector3(0f, 0.86f, 0.14f), new Vector3(0.40f, 0.17f, 0.52f), 0.08f, null, 4);
                foreach (var s in new[] { -0.095f, 0.095f }) m.Of(legs, Stuff.Fabric).Tube(9, 0.066f, 0.048f, new Vector3(s, 0.84f, 0.32f), new Vector3(s, 0.80f, 0.42f), new Vector3(s, 0.42f, 0.44f)).Ball(new Vector3(s, 0.405f, 0.49f), new Vector3(0.050f, 0.045f, 0.115f), 0f, 0, 10);
            } else foreach (var s in new[] { -0.080f, 0.080f }) m.Of(legs, Stuff.Fabric).Tube(9, 0.066f, 0.046f, new Vector3(s, 0.86f, 0f), new Vector3(s, 0.45f, 0f), new Vector3(s, 0.07f, 0f)).Ball(new Vector3(s, 0.045f, 0.045f), new Vector3(0.050f, 0.045f, 0.115f), 0f, 0, 10);
            m.Of(d.coat * 0.94f, Stuff.Fabric);
            if (sits) m.Tube(10, 0.058f, 0.046f, new Vector3(-0.150f, 1.345f, 0f), new Vector3(-0.215f, 1.13f, 0.02f), new Vector3(-0.10f, 1.02f, 0.25f)).Of(d.skin, Stuff.Fabric).Ball(new Vector3(-0.075f, 1.02f, 0.28f), new Vector3(0.036f, 0.034f, 0.042f), 0f, 0, 12);
            else m.Tube(10, 0.060f, 0.052f, new Vector3(-0.150f, 1.345f, 0f), new Vector3(-0.215f, 1.13f, -0.015f), new Vector3(-0.185f, 0.90f, 0.075f));
            if (d.apron != default) m.Of(d.apron, Stuff.Fabric).Sheet((u, v) => { var p = Coat(0.09f + u * 0.32f, 0.08f + v * 0.50f); return new Vector3(p.x * 1.03f, p.y, p.z * 1.05f + 0.004f); }, 12, 10, Vector2.one);
            m.Tag(first + 1).Of(d.skin, Stuff.Fabric).Ball(new Vector3(0f, 1.605f, 0.018f), new Vector3(0.090f, 0.118f, 0.098f), 0f, 0, 18);
            m.Of(d.hair, Stuff.Fabric).Ball(new Vector3(0f, 1.650f, -0.016f), new Vector3(0.106f, 0.100f, 0.112f), 0f, 0, 18);
            // Um quepe: copa baixa e a aba na frente.
            if (d.hat != default) m.Of(d.hat, Stuff.Fabric).Turned(new Vector3(0f, 1.665f, -0.005f), 22, new Vector2(0.108f, 0f), new Vector2(0.112f, 0.045f), new Vector2(0.128f, 0.075f), new Vector2(0.115f, 0.10f), new Vector2(0.001f, 0.105f)).Of(d.hat * 0.5f, Stuff.Plain, 0.8f).Ball(new Vector3(0f, 1.672f, 0.105f), new Vector3(0.082f, 0.010f, 0.055f), 0f, 0, 14);
            m.Tag(first + 2).Of(d.coat * 0.94f, Stuff.Fabric).Tube(10, 0.060f, 0.044f, new Vector3(0.150f, 1.345f, 0f), new Vector3(0.215f, 1.13f, 0f), new Vector3(0.205f, 0.90f, 0.03f)).Of(d.skin, Stuff.Fabric).Ball(new Vector3(0.203f, 0.845f, 0.034f), new Vector3(0.034f, 0.052f, 0.034f), 0f, 0, 12);
            hand?.Invoke(m);
        }

        /// <summary>Acena agora.</summary>
        public void Greet() { _wave = 1.8f; _nod = 1f; }

        public void Tick(float dt, float time, Vector3 here, float eye) {
            var to = here - at;
            var far = new Vector2(to.x, to.z).magnitude;
            // Quem acaba de chegar ganha um aceno de cabeça; quem fica, não a cada passo.
            if (far < 3.2f && Mathf.Abs(to.y) < 1.5f) { if (_seen <= 0f) _nod = 1f; _seen = 25f; }
            _seen = Mathf.Max(0f, _seen - dt);
            _nod = Mathf.Max(0f, _nod - dt / 1.1f);
            _wave = Mathf.Max(0f, _wave - dt);
            // Sentado, o corpo desce para o assento de 0,44.
            var root = Matrix4x4.TRS(at + (_sits ? Vector3.down * 0.36f : Vector3.zero), Quaternion.Euler(0f, yaw + 1.5f * Mathf.Sin(time * 0.31f + _own), 0f), new Vector3(1f, 1f + 0.004f * Mathf.Sin(time * 1.5f + _own), 1f));
            _parts[_first] = root;
            var see = Quaternion.Euler(0f, -yaw, 0f) * to;
            var near = far < 5.5f && see.z > -0.25f * far && Mathf.Abs(to.y) < 2f;
            _look = Mathf.Lerp(_look, near ? Mathf.Clamp(Critters.Yaw(see), -62f, 62f) : reads > 0f ? 0f : 16f * Mathf.Sin(time * 0.23f + _own), Critters.Ease(dt, 0.45f));
            var down = (near ? 0f : reads) + 20f * Mathf.Sin(_nod * Mathf.PI);
            _parts[_first + 1] = root * Matrix4x4.Translate(Neck) * Matrix4x4.Rotate(Quaternion.Euler(down, _look, 0f)) * Matrix4x4.Translate(-Neck);
            var up = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, Mathf.Min(_wave, 1.8f - _wave) * 3.5f)) * (_wave > 0f ? 1f : 0f);
            var turn = Quaternion.Slerp(Quaternion.Euler(-rest + busy * Mathf.Sin(time * 3.1f + _own), 0f, -busy * 0.6f * Mathf.Cos(time * 3.1f + _own)), Quaternion.Euler(-150f, 0f, -18f + 16f * Mathf.Sin(time * 8f)), up);
            _parts[_first + 2] = root * Matrix4x4.Translate(Arm) * Matrix4x4.Rotate(turn) * Matrix4x4.Translate(-Arm);
        }
    }

    /// <summary>Um gato sentado. Vira a cabeça para quem chega e ronrona com carinho.</summary>
    internal sealed class Cat {
        public const int Pieces = 3;
        private readonly Matrix4x4[] _parts;
        private readonly int _first;
        private readonly Vector3 _at;
        private readonly float _yaw;
        private float _head, _up, _tail;
        /// <summary>Quanto ainda dura o carinho, em segundos.</summary>
        public float Purr { get; private set; }

        public Cat(Critters c, int first, Vector3 at, float yaw, Color coat, Color belly) {
            (_parts, _first, _at, _yaw) = (c.parts, first, at, yaw);
            var dark = new Color(0.08f, 0.07f, 0.07f);
            var m = c.mesh;
            m.Tag(first).Of(coat, Stuff.Fur).Ball(new Vector3(0f, 0.10f, -0.05f), new Vector3(0.11f, 0.11f, 0.13f), 0.05f, 3, 16).Ball(new Vector3(0f, 0.18f, 0.02f), new Vector3(0.08f, 0.15f, 0.085f), 0.04f, 5, 16);
            m.Of(belly, Stuff.Fur).Ball(new Vector3(0f, 0.18f, 0.055f), new Vector3(0.055f, 0.12f, 0.06f), 0f, 0);
            foreach (var x in new[] { -0.035f, 0.035f }) m.Of(coat, Stuff.Fur).Round(new Vector3(x, 0.08f, 0.09f), new Vector3(0.042f, 0.17f, 0.045f), 0.02f).Of(belly, Stuff.Fur).Ball(new Vector3(x, 0.012f, 0.105f), new Vector3(0.024f, 0.018f, 0.035f), 0f, 0, 8);
            m.Tag(first + 1).Of(coat, Stuff.Fur).Ball(new Vector3(0f, 0.36f, 0.06f), new Vector3(0.08f, 0.07f, 0.078f), 0f, 0, 16).Of(belly, Stuff.Fur).Ball(new Vector3(0f, 0.338f, 0.118f), new Vector3(0.036f, 0.026f, 0.034f), 0f, 0, 10);
            foreach (var x in new[] { -1f, 1f }) {
                m.Of(coat, Stuff.Fur).Turned(new Vector3(x * 0.045f, 0.405f, 0.055f), 5, new Vector2(0.032f, 0f), new Vector2(0.001f, 0.062f));
                m.Of(new Color(0.55f, 0.75f, 0.25f), Stuff.Plain, 0.9f).Ball(new Vector3(x * 0.032f, 0.372f, 0.124f), new Vector3(0.014f, 0.014f, 0.012f), 0f, 0, 8).Of(dark, Stuff.Plain, 0.8f).Ball(new Vector3(x * 0.032f, 0.372f, 0.134f), new Vector3(0.004f, 0.012f, 0.004f), 0f, 0, 6);
            }
            m.Of(new Color(0.6f, 0.3f, 0.3f), Stuff.Plain).Ball(new Vector3(0f, 0.352f, 0.15f), new Vector3(0.009f, 0.006f, 0.006f), 0f, 0, 6);
            m.Tag(first + 2).Of(coat, Stuff.Fur).Tube(8, 0.028f, 0.012f, new Vector3(0f, 0.05f, -0.15f), new Vector3(0.05f, 0.03f, -0.23f), new Vector3(0.12f, 0.02f, -0.22f), new Vector3(0.18f, 0.03f, -0.14f));
        }

        public Bounds Box => new Bounds(_at + new Vector3(0f, 0.22f, 0f), new Vector3(0.42f, 0.55f, 0.42f));
        public Vector3 At => _at;
        public void Pet() => Purr = 6f;

        public void Tick(float dt, float time, Vector3 here, float eye) {
            Purr = Mathf.Max(0f, Purr - dt);
            var root = Matrix4x4.TRS(_at, Quaternion.Euler(0f, _yaw, 0f), new Vector3(1f, 1f + 0.012f * Mathf.Sin(time * (Purr > 0f ? 5f : 1.8f)), 1f));
            _parts[_first] = root;
            var neck = new Vector3(0f, 0.31f, 0.04f);
            var see = Quaternion.Euler(0f, -_yaw, 0f) * (here + Vector3.up * eye - _at) - neck;
            var seen = see.magnitude < 5f && see.z > -0.4f;
            _head = Mathf.Lerp(_head, seen ? Mathf.Clamp(Critters.Yaw(see), -80f, 80f) : 24f * Mathf.Sin(time * 0.17f), Critters.Ease(dt, 0.25f));
            _up = Mathf.Lerp(_up, seen ? Mathf.Clamp(Mathf.Atan2(see.y, new Vector2(see.x, see.z).magnitude) * Mathf.Rad2Deg, -25f, 42f) : 5f * Mathf.Sin(time * 0.3f), Critters.Ease(dt, 0.25f));
            _parts[_first + 1] = root * Matrix4x4.Translate(neck) * Matrix4x4.Rotate(Quaternion.Euler(-_up, _head, Purr > 0f ? 8f * Mathf.Sin(time * 2.4f) : 0f)) * Matrix4x4.Translate(-neck);
            _tail += dt * (Purr > 0f ? 4.2f : 1.3f);
            var hip = new Vector3(0f, 0.05f, -0.14f);
            _parts[_first + 2] = root * Matrix4x4.Translate(hip) * Matrix4x4.Rotate(Quaternion.Euler(0f, 16f * Mathf.Sin(_tail), 0f)) * Matrix4x4.Translate(-hip);
        }
    }
}
