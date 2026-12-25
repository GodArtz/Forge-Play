using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Sombra só até onde a sala vai. A sombra é refeita para cada câmera, então o alcance do projeto custa em dobro com um espelho ligado.
    /// Vale só durante o desenho de uma câmera; em seguida o projeto volta ao que era. Nunca aumenta nada.
    /// </summary>
    internal static class ShadowReach {
        // Um nível só até 26 m tem os mesmos pontos por metro que o primeiro de dois até 40, e desenha cada peça uma vez, não duas.
        private const float Far = 26f;
        private const int Steps = 1;
        private static bool _on;
        private static float _distance;
        private static int _cascades;

        /// <param name="far">Alcance, para quem enquadra uma área menor.</param>
        public static void Enter(float far = Far) {
            if (_on) return;
            _on = true;
            _distance = QualitySettings.shadowDistance;
            _cascades = QualitySettings.shadowCascades;
            QualitySettings.shadowDistance = Mathf.Min(_distance, far);
            QualitySettings.shadowCascades = Mathf.Min(_cascades, Steps);
        }

        public static void Leave() {
            if (!_on) return;
            _on = false;
            QualitySettings.shadowDistance = _distance;
            QualitySettings.shadowCascades = _cascades;
        }
    }
}
