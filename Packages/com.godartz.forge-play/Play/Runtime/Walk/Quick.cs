using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Como a pessoa gosta do painel de atalho. Fica salvo neste computador.</summary>
    [Serializable]
    internal sealed class QuickLook {
        public string key = "T";
        /// <summary>À direita da visão. Vem à esquerda, porque o menu radial abre à direita.</summary>
        public bool right;
        public float size = 1f;
        /// <summary>Nos óculos: duas vezes para baixo, e não para cima.</summary>
        public bool down;
        /// <summary>A última parte aberta.</summary>
        public int part;
        /// <summary>A pessoa já viu a parte dos assentos: a cama não precisa mais explicar.</summary>
        public bool taught;
    }

    internal static class Quick {
        private const string Key = "GodArtz.Forge.Play.Quick";
        /// <summary>A tecla que sempre abre o painel, com um toque. A letra escolhida faz o mesmo.</summary>
        public const string Main = "TAB";
        /// <summary>Até quanto dura um toque. Passou disso, o Tab está segurado e é do cursor.</summary>
        public const float Tap = 0.22f;
        /// <summary>As letras que nada mais usa.</summary>
        public static readonly string[] Letters = { "T", "F", "I", "J", "K", "L", "U", "X" };
        public const float Least = 0.8f, Most = 1.25f;
        private static QuickLook _look;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => _look = null;

        public static QuickLook Look {
            get {
                if (_look != null) return _look;
                _look = new QuickLook();
                var said = PlayerPrefs.GetString(Key, "");
                if (said != "") try { JsonUtility.FromJsonOverwrite(said, _look); } catch (ArgumentException) { }
                if (Array.IndexOf(Letters, _look.key) < 0) _look.key = Letters[0];
                _look.size = Mathf.Clamp(_look.size, Least, Most);
                return _look;
            }
        }

        public static KeyCode Code => KeyCode.A + (Look.key[0] - 'A');

        public static void Set(Action<QuickLook> change) {
            change(Look);
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Look));
        }
    }

    /// <summary>O analógico empurrado duas vezes seguidas para o mesmo lado, sem segurar.</summary>
    internal sealed class StickTwice {
        private const float Far = 0.75f, Home = 0.35f, Hold = 0.35f, Between = 0.45f;
        private float _out, _since = 10f;
        private bool _pushed, _once;

        /// <param name="stick">De -1 a 1 em cada eixo.</param>
        /// <returns>Verdadeiro só no quadro do segundo toque.</returns>
        public bool Tick(Vector2 stick, bool down, float dt) {
            var y = down ? -stick.y : stick.y;
            _since += dt;
            if (_pushed) {
                _out += dt;
                if (Mathf.Abs(stick.y) > Home) return false;
                _pushed = false;
                // Empurrar e segurar é andar ou girar, não é um toque.
                _once = _out <= Hold;
                _since = 0f;
                return false;
            }
            // De lado também não conta, e outro sentido no meio desfaz.
            if (stick.y != 0f && y < -Far || Mathf.Abs(stick.x) > Far) _once = false;
            if (y < Far || Mathf.Abs(stick.x) > Mathf.Abs(stick.y)) return false;
            var twice = _once && _since <= Between;
            _pushed = true;
            _out = 0f;
            // O terceiro toque começa a conta de novo: não abre e fecha sem querer.
            _once = false;
            if (twice) _out = Hold + 1f;
            return twice;
        }
    }
}
