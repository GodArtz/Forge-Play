using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Os relâmpagos: quando, onde e com que força. A luz pisca no máximo duas vezes por raio, e nunca a tela inteira em branco.
    /// </summary>
    internal sealed class LabStorm {
        /// <summary>Segundos entre a luz e o som, do raio mais perto ao mais longe.</summary>
        private const float Soonest = 0.35f, Latest = 2.4f;
        private const float Lasts = 1.1f;

        /// <summary>O trovão, de 0 (longe) a 1 (perto), na hora de soar.</summary>
        public Action<float> Thunder;
        /// <summary>A força da luz agora, de 0 a 1.</summary>
        public float Light { get; private set; }
        /// <summary>Para onde está o raio, em graus, e o desenho dele.</summary>
        public float Around { get; private set; }
        public float Shape { get; private set; }
        public int Count { get; private set; }

        private bool _on;
        private float _next, _age = Lasts, _sound = -1f, _near, _again;

        /// <param name="yaw">Para onde se olha: a maioria dos raios cai à vista.</param>
        public void Tick(bool on, float amount, float yaw, float dt) {
            if (on != _on) {
                _on = on;
                // O primeiro não demora: quem escolheu este clima quer ver.
                _next = 1.5f;
                _sound = -1f;
                if (!on) { _age = Lasts; Light = 0f; }
            }
            if (!on) return;
            if ((_next -= dt) <= 0f) {
                _next = Mathf.Lerp(18f, 8f, amount) * UnityEngine.Random.Range(0.7f, 1.4f);
                _near = Mathf.Clamp01(UnityEngine.Random.value * Mathf.Lerp(0.7f, 1.15f, amount));
                _sound = Mathf.Lerp(Latest, Soonest, _near);
                _again = UnityEngine.Random.Range(0.35f, 0.5f);
                Around = yaw + UnityEngine.Random.Range(-32f, 32f);
                Shape = UnityEngine.Random.Range(0f, 100f);
                _age = 0f;
                Count++;
            }
            if (_sound >= 0f && (_sound -= dt) < 0f) Thunder?.Invoke(_near);
            if (_age >= Lasts) { Light = 0f; return; }
            Light = (Pulse(_age, 0.16f) + 0.6f * Pulse(_age - _again, 0.22f)) * Mathf.Lerp(0.45f, 1f, _near);
            _age += dt;
        }

        /// <summary>Acende num instante e apaga devagar.</summary>
        private static float Pulse(float t, float fall) => t < 0f ? 0f : Mathf.Min(1f, (t + 0.02f) / 0.05f) * Mathf.Exp(-t / fall);
    }
}
