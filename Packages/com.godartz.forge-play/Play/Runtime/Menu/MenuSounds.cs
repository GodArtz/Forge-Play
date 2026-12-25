using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    public enum MenuSound { Hover, Select, Back, Open, Close, Turn, Shutter, Deny }

    /// <summary>
    /// Sons do menu radial, criados por código: os do VRChat têm dono e não podem ir junto no asset.
    /// Quem quiser outros põe os próprios arquivos na pasta <see cref="Folder"/>.
    /// </summary>
    public sealed class MenuSounds : IDisposable {
        public const string Folder = "Assets/GodArtz/Sons do menu";
        private const int Rate = 44100;

        /// <summary>Nome do arquivo que troca cada som, na ordem de <see cref="MenuSound"/>.</summary>
        public static readonly string[] FileNames = { "passar", "clicar", "voltar", "abrir", "fechar", "girar", "foto", "recusar" };
        /// <summary>Entrega o arquivo do usuário com esse nome, ou null. Quem conhece a pasta é o editor.</summary>
        public static Func<string, AudioClip> Custom;

        private readonly AudioSource _source;
        private readonly AudioClip[] _clips = new AudioClip[FileNames.Length];
        private readonly List<AudioClip> _made = new List<AudioClip>();

        /// <summary>Último som tocado e quantos já tocaram.</summary>
        public MenuSound Last { get; private set; }
        public int Count { get; private set; }

        internal MenuSounds(GameObject on) {
            _source = on.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.bypassReverbZones = true;
            for (var i = 0; i < _clips.Length; i++) {
                var own = Custom?.Invoke(FileNames[i]);
                _clips[i] = own != null ? own : Make((MenuSound)i);
            }
        }

        internal void Play(MenuSound s, float loud = 1f) {
            if (_source == null || MenuSettings.Volume <= 0f) return;
            _source.PlayOneShot(_clips[(int)s], MenuSettings.Volume * loud);
            Last = s;
            Count++;
        }

        private AudioClip Make(MenuSound s) {
            float[] d;
            switch (s) {
                case MenuSound.Hover: d = Tone(0.035f, 1500f, 1150f, 0.16f, 0.15f); break;
                case MenuSound.Select: d = Tone(0.11f, 620f, 980f, 0.34f, 0.3f); break;
                case MenuSound.Back: d = Tone(0.11f, 820f, 470f, 0.32f, 0.3f); break;
                case MenuSound.Open: d = Tone(0.2f, 300f, 720f, 0.3f, 0.45f); break;
                case MenuSound.Close: d = Tone(0.18f, 640f, 260f, 0.3f, 0.45f); break;
                case MenuSound.Deny: d = Tone(0.13f, 260f, 190f, 0.34f, 0.2f); break;
                case MenuSound.Shutter: d = Clicks(); break;
                default: d = Tone(0.018f, 1900f, 1600f, 0.1f, 0.1f); break;
            }
            var c = AudioClip.Create("Forge " + s, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            _made.Add(c);
            return c;
        }

        /// <summary>Um "toc" macio: tom que desliza, um pouco da oitava e queda rápida.</summary>
        private static float[] Tone(float seconds, float from, float to, float gain, float octave) {
            var d = new float[(int)(seconds * Rate)];
            var phase = 0f;
            for (var i = 0; i < d.Length; i++) {
                var t = i / (float)d.Length;
                phase += 2f * Mathf.PI * Mathf.Lerp(from, to, 1f - (1f - t) * (1f - t)) / Rate;
                // Sobe em 2 ms e termina em zero: sem estalo nas pontas.
                var shape = Mathf.Min(1f, i / (0.002f * Rate)) * Mathf.Exp(-4.5f * t) * (1f - t);
                d[i] = (Mathf.Sin(phase) + octave * Mathf.Sin(2f * phase)) * shape * gain;
            }
            return d;
        }

        /// <summary>Dois cliques secos: o obturador abre e fecha.</summary>
        private static float[] Clicks() {
            var d = new float[(int)(0.16f * Rate)];
            var noise = new System.Random(7);
            var soft = 0f;
            for (var i = 0; i < d.Length; i++) {
                var t = i / (float)Rate;
                var second = t - 0.075f;
                var shape = Mathf.Exp(-t * 190f) + (second > 0f ? 0.8f * Mathf.Exp(-second * 130f) : 0f);
                soft += ((float)noise.NextDouble() * 2f - 1f - soft) * 0.45f;
                d[i] = soft * shape * 0.6f * Mathf.Min(1f, (d.Length - i) / 400f);
            }
            return d;
        }

        public void Dispose() {
            foreach (var c in _made) if (c != null) Object.Destroy(c);
            _made.Clear();
        }
    }

    /// <summary>Opções do menu na tela do jogo. Ficam guardadas neste computador.</summary>
    public static class MenuSettings {
        private const string Prefix = "GodArtz.Forge.Play.Menu";
        private static float Get(string key, float normal) => PlayerPrefs.GetFloat(Prefix + key, normal);
        private static void Set(string key, float v) => PlayerPrefs.SetFloat(Prefix + key, v);

        public static float Size { get => Get("Size", 1f); set => Set("Size", Mathf.Clamp(value, 0.5f, 1.5f)); }
        public static float Opacity { get => Get("Opacity", 1f); set => Set("Opacity", Mathf.Clamp(value, 0.2f, 1f)); }
        /// <summary>Centro do menu na tela do jogo, de 0 a 1 em cada direção, com a origem em cima à esquerda. O padrão foi medido numa captura do jogo.</summary>
        public static readonly Vector2 NormalAt = new Vector2(0.589f, 0.661f);
        public static Vector2 At { get => new Vector2(Get("X", NormalAt.x), Get("Y", NormalAt.y)); set { Set("X", Mathf.Clamp01(value.x)); Set("Y", Mathf.Clamp01(value.y)); } }
        public static float Volume { get => Get("Volume", 0.7f); set => Set("Volume", Mathf.Clamp01(value)); }
    }
}
