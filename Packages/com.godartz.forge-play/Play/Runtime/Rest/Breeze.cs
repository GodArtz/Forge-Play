using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O vento de fora, um só para tudo: a rajada que se ouve é a mesma que deita a chuva e balança as folhas.
    /// Um sopro que não para, e de vez em quando uma rajada que chega depressa e vai embora devagar.
    /// </summary>
    internal sealed class Breeze {
        private float _time, _next = 6f, _age = 99f, _rise = 1f, _fall = 3f, _force;

        /// <summary>Perto de 0,3 na calmaria e de 1,3 numa rajada forte.</summary>
        public float Now { get; private set; } = 0.3f;
        /// <summary>Só a rajada, de 0 a 1.</summary>
        public float Gust { get; private set; }

        /// <param name="pour">Quanto chove, de 0 a 1.</param>
        /// <param name="calm">Quanto do Modo dormir está ligado: as rajadas ficam mais raras e mansas.</param>
        public void Tick(float dt, float pour, float calm) {
            pour = Mathf.Clamp01(pour);
            _time += dt;
            _age += dt;
            if ((_next -= dt) <= 0f) Blow((0.45f + 0.55f * Random.value) * Mathf.Lerp(0.45f, 1f, pour) * Mathf.Lerp(1f, 0.45f, calm), pour, calm);
            var want = _age < _rise ? Mathf.SmoothStep(0f, 1f, _age / _rise) : Mathf.Exp(-(_age - _rise) / _fall);
            Gust = Mathf.Lerp(Gust, want * _force, dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * 6f));
            var air = 0.30f + 0.45f * Mathf.PerlinNoise(_time * 0.13f, 4f) + 0.20f * (Mathf.PerlinNoise(_time * 0.9f, 9f) - 0.5f) * (0.4f + Gust);
            Now = Mathf.Max(0.05f, (0.30f + 0.70f * pour) * (air + 0.85f * Gust));
        }

        /// <summary>Uma rajada agora.</summary>
        internal void Blow(float force, float pour = 1f, float calm = 0f) {
            _force = force;
            _age = 0f;
            _rise = Random.Range(0.9f, 1.9f);
            _fall = Random.Range(1.6f, 3.4f);
            _next = Random.Range(9f, 24f) * Mathf.Lerp(1.4f, 0.8f, pour) * Mathf.Lerp(1f, 1.7f, calm);
        }
    }
}
