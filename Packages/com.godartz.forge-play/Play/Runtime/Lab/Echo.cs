using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Um espaço como o som o encontra: o tamanho, o quanto as paredes seguram e o quanto ele é aberto.</summary>
    internal readonly struct Hollow {
        public readonly string name;
        public readonly float wide, deep, high, soft, open;

        /// <param name="soft">Quanto do som a parede engole: pedra 0,05; madeira 0,15; pano e cama 0,4.</param>
        /// <param name="open">Que parte das paredes não existe: 0 fechado, 1 ao ar livre.</param>
        public Hollow(string name, float wide, float deep, float high, float soft, float open = 0f) => (this.name, this.wide, this.deep, this.high, this.soft, this.open) = (name, wide, deep, high, soft, open);

        private float Volume => wide * deep * high;
        private float Skin => 2f * (wide * deep + wide * high + deep * high);
        /// <summary>Quanto o som se perde em cada batida.</summary>
        private float Lost => Mathf.Clamp(soft * (1f - open) + open, 0.02f, 0.97f);
        /// <summary>Em quantos segundos o som some: a conta de Eyring, um pouco mais longa que a real. Um quarto de pano de verdade quase não devolve nada, e aqui se quer ouvir o suave.</summary>
        public float Seconds => Mathf.Clamp(0.161f * 1.4f * Volume / (-Skin * Mathf.Log(1f - Lost)), 0.32f, 6f);
        /// <summary>O caminho médio até a primeira batida, em segundos.</summary>
        public float First => Mathf.Clamp(4f * Volume / Skin / 343f, 0.002f, 0.09f);
        /// <summary>A força da volta perto do som direto, em decibéis. Pano engole; pedra devolve.</summary>
        public float Level => Mathf.Clamp(10f * Mathf.Log10(4f * (1f - Lost) / (Skin * Lost)) + 4f, -40f, 0f);
    }

    /// <summary>
    /// O reverb do lugar em que se está. Uma zona só acompanha os ouvidos e muda de tamanho junto com o espaço.
    /// Pega chuva, passos, portas, pessoas e o som do avatar. Player, lofi e menus passam por fora.
    /// </summary>
    internal sealed class Echo : IDisposable {
        private const string Key = "GodArtz.Forge.Play.Echo";
        private static float _force = -1f;

        /// <summary>De 0 a 1. Vale só para quem mexe, e fica salvo neste computador.</summary>
        public static float Force {
            get => _force < 0f ? _force = Mathf.Clamp01(PlayerPrefs.GetFloat(Key, 0.5f)) : _force;
            set { _force = Mathf.Clamp01(value); PlayerPrefs.SetFloat(Key, _force); }
        }

        public static Hollow Now { get; private set; }

        private readonly AudioReverbZone _zone;
        private float _seconds = 0.4f, _first = 0.01f, _level = -40f, _dull = 0.6f;
        private bool _begun;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => (_force, Now) = (-1f, default);

        public Echo(Transform parent) {
            var go = new GameObject("Reverb do lugar");
            go.transform.SetParent(parent, false);
            _zone = go.AddComponent<AudioReverbZone>();
            _zone.minDistance = 400f;
            _zone.maxDistance = 500f;
            _zone.reverbPreset = AudioReverbPreset.User;
            _zone.LFReference = 250f;
            _zone.HFReference = 5000f;
            _zone.roomLF = 0;
            _zone.diffusion = 100f;
            _zone.density = 100f;
            _zone.enabled = false;
        }

        /// <summary>O tamanho muda aos poucos: passar de um canto a outro não dá salto.</summary>
        public void Tick(in Hollow at, Vector3 ear, float dt) {
            Now = at;
            var on = Force > 0.004f;
            if (_zone.enabled != on) _zone.enabled = on;
            if (!on) { _begun = false; return; }
            _zone.transform.position = ear;
            var k = _begun ? 1f - Mathf.Exp(-dt / 0.45f) : 1f;
            _begun = true;
            _seconds = Mathf.Lerp(_seconds, at.Seconds, k);
            _first = Mathf.Lerp(_first, at.First, k);
            _level = Mathf.Lerp(_level, at.Level, k);
            _dull = Mathf.Lerp(_dull, Mathf.Lerp(0.85f, 0.4f, Mathf.InverseLerp(0.05f, 0.45f, at.soft)), k);
            // A barra anda em decibéis: metade dela é o suave, o fim é o máximo que ainda soa natural.
            var room = _level + Mathf.Lerp(-26f, 6f, Mathf.Sqrt(Force));
            _zone.decayTime = _seconds;
            _zone.decayHFRatio = _dull;
            _zone.room = Mathf.RoundToInt(Mathf.Clamp(room * 100f, -10000f, -100f));
            _zone.roomHF = Mathf.RoundToInt(Mathf.Lerp(-3200f, -500f, _dull));
            _zone.reflections = -300;
            _zone.reflectionsDelay = _first;
            _zone.reverb = 200;
            _zone.reverbDelay = Mathf.Min(0.08f, _first * 1.4f);
        }

        internal AudioReverbZone Zone => _zone;

        public static string Say() => Now.name == null || Force <= 0.004f ? "Desligado" : $"{Now.name} · o som some em {Now.Seconds:0.0} s";

        public void Dispose() { if (_zone != null) Object.Destroy(_zone.gameObject); }
    }
}
