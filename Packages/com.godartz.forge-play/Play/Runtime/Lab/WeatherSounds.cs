using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    public enum WeatherSound { LightRain, HeavyRain, Snow }

    /// <summary>
    /// O som da chuva, da chuva com trovão e da neve, com gravações reais. Os outros climas são mudos.
    /// Quem quiser outros sons põe os próprios arquivos na pasta <see cref="Folder"/>.
    /// Sai de fontes próprias: o player, o AudioLink e o microfone simulado não passam por aqui.
    /// </summary>
    public sealed class WeatherSounds : IDisposable {
        public const string Folder = "Assets/GodArtz/Sons do clima";
        public const string Thunder = "trovão";
        /// <summary>Quantos trovões diferentes cabem na pasta: "trovão 1" é o mais perto e o último o mais longe.</summary>
        public const int Thunders = 6;
        private const string MuteKey = "GodArtz.Forge.Play.WeatherMuted";
        private const float Settle = 0.7f, Hush = 0.2f;

        /// <summary>Nome do arquivo que troca cada som, na ordem de <see cref="WeatherSound"/>.</summary>
        public static readonly string[] FileNames = { "chuva fraca", "chuva forte", "neve" };
        /// <summary>Entrega o som com esse nome: o do usuário, se houver, ou o do Forge. Quem conhece as pastas é o editor.</summary>
        public static Func<string, AudioClip> Find;

        /// <summary>Cala só o clima. Fica salvo neste computador.</summary>
        public static bool Muted { get => PlayerPrefs.GetInt(MuteKey, 0) != 0; set => PlayerPrefs.SetInt(MuteKey, value ? 1 : 0); }

        private readonly GameObject _go;
        private readonly AudioSource[] _layers = new AudioSource[FileNames.Length];
        private readonly AudioClip[] _thunders = new AudioClip[Thunders];
        // Dois: um trovão longo ainda soa quando o próximo começa.
        private readonly AudioSource[] _claps = new AudioSource[2];
        private readonly float[] _force = new float[2];
        private float _open;
        private bool _ready;
        private int _turn;

        internal WeatherSounds(Transform parent) {
            _go = new GameObject("Sons do clima");
            _go.transform.SetParent(parent, false);
        }

        private static bool Silent => Muted || Rest.Inside || Studio.Painting || Lab.Look.mode != LabMode.Sky;

        /// <summary>O volume que cada som deve ter com este céu.</summary>
        public static float Wanted(WeatherSound s, LabLook look) {
            if (Silent) return 0f;
            var amount = look.amount;
            var present = Mathf.Clamp01(amount * 5f);
            if (s == WeatherSound.Snow) return look.weather == Weather.Snow ? present * Mathf.Lerp(0.12f, 0.25f, amount) : 0f;
            // Com trovão a chuva é sempre a forte.
            if (look.weather == Weather.Storm) return s == WeatherSound.HeavyRain ? Mathf.Lerp(0.3f, 0.55f, amount) : 0f;
            if (look.weather != Weather.Rain) return 0f;
            // A partir de metade da intensidade a chuva forte cobre a fraca.
            var heavy = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.95f, amount));
            return s == WeatherSound.HeavyRain ? 0.5f * heavy : present * Mathf.Lerp(0.25f, 0.45f, amount) * (1f - 0.8f * heavy);
        }

        internal void Tick(LabLook look, float dt) {
            var ease = 1f - Mathf.Exp(-dt / (Muted ? Hush : Settle));
            for (var i = 0; i < _layers.Length; i++) {
                var want = Wanted((WeatherSound)i, look);
                if (_layers[i] == null) {
                    if (want <= 0f) continue;
                    _layers[i] = Source(true);
                    _layers[i].clip = Load(FileNames[i]);
                }
                var l = _layers[i];
                // A memória do som volta quando ele se cala, ou quando se sai do quarto.
                if (want > 0f && l.clip != null && l.clip.loadState == AudioDataLoadState.Unloaded) l.clip.LoadAudioData();
                // Enquanto o arquivo é lido a imagem não para.
                if (l.clip == null || l.clip.loadState != AudioDataLoadState.Loaded) continue;
                var now = Mathf.Lerp(l.volume, want, ease);
                if (want <= 0f && now < 0.003f) {
                    l.volume = 0f;
                    if (l.isPlaying) {
                        l.Stop();
                        if (!Rest.Inside) l.clip.UnloadAudioData();
                    }
                    continue;
                }
                l.volume = now;
                if (!l.isPlaying) l.Play();
            }
            if (!_ready && look.weather == Weather.Storm && !Silent) { _ready = true; Gather(); }
            // O trovão que já começou some junto com o clima ou com o botão.
            _open = Mathf.Lerp(_open, Silent || look.weather != Weather.Storm ? 0f : 1f, ease);
            for (var i = 0; i < _claps.Length; i++) {
                if (_claps[i] == null || !_claps[i].isPlaying) continue;
                _claps[i].volume = _force[i] * _open;
                if (_open < 0.003f) _claps[i].Stop();
            }
            // Passada a tempestade, os trovões devolvem a memória. No quarto quem cuida deles é ele.
            if (!_ready || _open >= 0.003f || Rest.Inside || !Silent && look.weather == Weather.Storm) return;
            _ready = false;
            foreach (var c in _claps) if (c != null) c.clip = null;
            foreach (var t in _thunders) if (t != null) t.UnloadAudioData();
        }

        /// <summary>Os trovões são lidos antes do primeiro raio.</summary>
        private void Gather() {
            for (var i = 0; i < Thunders; i++)
                if (_thunders[i] == null) _thunders[i] = Load(Thunder + " " + (i + 1));
                else if (_thunders[i].loadState == AudioDataLoadState.Unloaded) _thunders[i].LoadAudioData();
        }

        /// <summary>Um trovão. A demora entre a luz e o som já passou.</summary>
        /// <param name="near">1: em cima da cabeça. 0: bem longe.</param>
        /// <param name="side">De que lado caiu: -1 esquerda, 1 direita.</param>
        internal void Clap(float near, float side = 0f) {
            if (Silent) return;
            _ready = true;
            Gather();
            var pick = Mathf.Clamp(Mathf.FloorToInt((1f - near) * Thunders), 0, Thunders - 1);
            // Quem trocou só alguns arquivos ouve os que existem.
            for (var i = 0; i < Thunders && _thunders[pick] == null; i++) pick = (pick + 1) % Thunders;
            if (_thunders[pick] == null) return;
            _turn = 1 - _turn;
            var c = _claps[_turn] = _claps[_turn] != null ? _claps[_turn] : Source(false);
            _force[_turn] = Mathf.Lerp(0.35f, 0.8f, near);
            c.clip = _thunders[pick];
            // O mesmo arquivo nunca soa duas vezes igual.
            c.panStereo = side;
            c.pitch = UnityEngine.Random.Range(0.92f, 1.06f);
            _open = Mathf.Max(_open, 0.9f);
            c.volume = _force[_turn] * _open;
            c.Play();
        }

        private static AudioClip Load(string name) {
            var clip = Find?.Invoke(name);
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            return clip;
        }

        private AudioSource Source(bool loop) {
            var s = _go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.volume = 0f;
            s.spatialBlend = 0f;
            s.bypassReverbZones = false;
            // Se faltarem vozes, some o clima antes da música.
            s.priority = 200;
            return s;
        }

        public void Dispose() {
            if (_go != null) Object.Destroy(_go);
        }
    }
}
