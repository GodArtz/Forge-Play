using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    public enum SoundState { NoPackage, NoMedia, NoSignal, NoAnswer, Weak, Signal, Off }

    /// <summary>
    /// Leva a mídia ao AudioLink oficial e lê de volta o que ele publica para os materiais.
    /// Nada é imitado: sem o pacote, ou sem sinal, as bandas ficam em zero.
    /// </summary>
    public sealed class SoundLink : IDisposable {
        public const string Install = "Instale o AudioLink pelo Creator Companion: Manage Project, AudioLink, botão +. O player funciona sem ele.";
        public static readonly string[] BandNames = { "Graves", "Médios-graves", "Médios-agudos", "Agudos" };
        /// <summary>O prefab AudioLinkAvatar do pacote. Quem acha arquivos do projeto é o editor.</summary>
        public static Func<GameObject> Prefab;

        private const float Floor = 0.0005f, Patience = 1f, Hold = 0.4f;
        private static readonly int AudioTexture = Shader.PropertyToID("_AudioTexture");

        private readonly float[] _bands = new float[4], _wave = new float[512];
        private bool _reading, _disposed;
        private float _flatFor, _quietFor;

        public SoundState State { get; private set; } = SoundState.NoMedia;
        /// <summary>O que o avatar recebe agora em cada banda, dos graves aos agudos.</summary>
        public IReadOnlyList<float> Bands => _bands;
        /// <summary>Volume médio da faixa, antes do volume de escuta.</summary>
        public float Loudness { get; private set; }
        /// <summary>Já havia um AudioLink na cena, e é ele que está em uso.</summary>
        public bool Shared { get; private set; }
        /// <summary>A fonte AudioLinkInput do prefab oficial, ou null.</summary>
        internal AudioSource Input { get; private set; }

#if FORGE_AUDIOLINK
        public static bool Installed => true;
        private readonly global::AudioLink.AudioLink _link;
        private readonly GameObject _made;
        // Uma cópia só para todos os testes: o par interno desta textura o Unity nunca apaga, e cada teste deixaria mais um.
        // O prefab fica guardado pelo mesmo motivo: carregar de novo criaria outro par.
        private static GameObject _prefab;
        private static Material _material;
        private static CustomRenderTexture _texture;
        private AudioSource _theirs;
        private bool _using, _theirMute, _theirState;
        private float _theirGain;

        internal SoundLink(Transform parent) {
            _link = Object.FindObjectsByType<global::AudioLink.AudioLink>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(l => l.enabled);
            if (_link != null) {
                Shared = true;
                return;
            }
            if (_prefab == null) _prefab = Prefab?.Invoke();
            if (_prefab == null) return;
            // Nasce desligado, para ser preparado antes de o AudioLink acordar.
            _made = new GameObject("AudioLink");
            _made.SetActive(false);
            _made.transform.SetParent(parent, false);
            _link = Object.Instantiate(_prefab, _made.transform).GetComponentInChildren<global::AudioLink.AudioLink>(true);
            // O tocador de YouTube do prefab começaria sozinho.
            foreach (var v in _link.GetComponentsInChildren<UnityEngine.Video.VideoPlayer>(true)) Object.DestroyImmediate(v.gameObject);
            // Cópias: o AudioLink escreve nos próprios arquivos do pacote enquanto roda.
            if (_material == null || _texture == null) {
                _material = new Material(_link.audioMaterial) { hideFlags = HideFlags.DontSave };
                _texture = Object.Instantiate(_link.audioRenderTexture);
                _texture.hideFlags = HideFlags.DontSave;
                _texture.material = _material;
            }
            _link.audioMaterial = _material;
            _link.audioRenderTexture = _texture;
            _link.autoSetMediaState = false;
            Input = _link.audioSource;
            if (Input != null) Input.playOnAwake = false;
            _made.SetActive(true);
        }

        /// <summary>Com um AudioLink que já era da cena: passa a analisar a fonte do Forge, e com null devolve tudo.</summary>
        internal void Use(AudioSource source) {
            if (_link == null) return;
            if (!Shared) {
                if (source != null) _link.audioSource = source;
                return;
            }
            if (_using && source != null) {
                _link.audioSource = source;
                return;
            }
            if (_using == (source != null)) return;
            _using = source != null;
            if (_using) {
                _theirs = _link.audioSource;
                _theirState = _link.autoSetMediaState;
                _theirGain = _link.gain;
                if (_theirs != null) {
                    // Dois sons ao mesmo tempo confundiriam quem testa.
                    _theirMute = _theirs.mute;
                    _theirs.mute = true;
                }
                _link.audioSource = source;
                _link.autoSetMediaState = false;
                return;
            }
            _link.audioSource = _theirs;
            if (_theirs != null) _theirs.mute = _theirMute;
            _link.autoSetMediaState = _theirState;
            _link.gain = _theirGain;
        }

        private void Tell(MediaPlayer p) {
            if (p.Item == null) return;
            _link.gain = MediaQueue.Gain;
            _link.SetMediaVolume(MediaQueue.Muted ? 0f : MediaQueue.Volume);
            _link.SetMediaTime(p.Length > 0f ? p.Time / p.Length : 0f);
            _link.SetMediaPlaying(p.State == MediaState.Playing ? global::AudioLink.MediaPlaying.Playing
                : p.State == MediaState.Paused ? global::AudioLink.MediaPlaying.Paused
                : p.State == MediaState.Loading ? global::AudioLink.MediaPlaying.Loading
                : p.State == MediaState.Failed ? global::AudioLink.MediaPlaying.Error : global::AudioLink.MediaPlaying.Stopped);
            _link.SetMediaLoop(MediaQueue.Repeat == MediaRepeat.One ? global::AudioLink.MediaLoop.LoopOne
                : MediaQueue.Repeat == MediaRepeat.All ? global::AudioLink.MediaLoop.Loop : global::AudioLink.MediaLoop.None);
        }

        private void Sleep(bool on) { if (_made != null) _made.SetActive(!on); }
        private bool Ready => _link != null;
        private bool Running => _link.isActiveAndEnabled;

        private void Release() {
            if (Shared) {
                Use(null);
                return;
            }
            if (_made == null) return;
            // Desligar já tira a textura dos materiais; destruir só age no fim do quadro.
            _made.SetActive(false);
            Object.Destroy(_made);
        }

        /// <summary>
        /// Apaga a cópia guardada. Se ela ainda existir quando o Unity 6 fecha, o editor cai na limpeza final;
        /// e depois de recompilar ninguém mais a acharia para apagar.
        /// </summary>
        public static void Unload() {
            if (_texture != null) {
                _texture.Release();
                Object.DestroyImmediate(_texture);
            }
            if (_material != null) Object.DestroyImmediate(_material);
            _texture = null;
            _material = null;
            _prefab = null;
        }
#else
        public static void Unload() { }
        public static bool Installed => false;
        internal SoundLink(Transform parent) { }
        internal void Use(AudioSource source) { }
        private void Tell(MediaPlayer p) { }
        private void Sleep(bool on) { }
        private bool Ready => false;
        private bool Running => false;
        private void Release() { }
#endif

        private bool _rest;
        /// <summary>Com o player desligado o AudioLink também para, e os materiais deixam de receber sinal. O de uma cena não é mexido.</summary>
        internal void Rest(bool on) {
            _rest = on;
            Sleep(on);
            Loudness = 0f;
            Array.Clear(_bands, 0, 4);
            if (on) State = SoundState.Off;
        }

        internal void Tick(MediaPlayer p, float dt) {
            Measure(p.Source);
            if (!Ready) {
                State = SoundState.NoPackage;
                return;
            }
            Tell(p);
            Read();
            // Entre duas batidas há silêncio de verdade; só conta o que dura.
            _quietFor = Loudness < Floor ? _quietFor + dt : 0f;
            _flatFor = _bands.Max() > 0.001f ? 0f : _flatFor + dt;
            if (p.State == MediaState.Empty || p.State == MediaState.Failed) State = SoundState.NoMedia;
            else if (!Running) State = SoundState.NoAnswer;
            else if (p.State != MediaState.Playing || _quietFor > Hold) State = SoundState.NoSignal;
            else State = _flatFor > Patience ? SoundState.Weak : SoundState.Signal;
        }

        private void Measure(AudioSource s) {
            s.GetOutputData(_wave, 0);
            var sum = 0f;
            foreach (var v in _wave) sum += v * v;
            Loudness = s.isPlaying ? Mathf.Sqrt(sum / _wave.Length) / Mathf.Max(0.0001f, s.volume) : 0f;
        }

        private void Read() {
            var t = Shader.GetGlobalTexture(AudioTexture);
            if (t == null) { Array.Clear(_bands, 0, 4); return; }
            if (_reading) return;
            _reading = true;
            AsyncGPUReadback.Request(t, 0, 0, 1, 0, 4, 0, 1, TextureFormat.RGBAFloat, r => {
                _reading = false;
                if (r.hasError || _disposed || _rest) return;
                var d = r.GetData<Color>();
                for (var i = 0; i < 4; i++) _bands[i] = float.IsNaN(d[i].r) ? 0f : Mathf.Clamp01(d[i].r);
            });
        }

        /// <summary>Estado em uma frase, com o que fazer.</summary>
        public string Describe() {
            switch (State) {
                case SoundState.NoPackage: return "Sem pacote AudioLink. " + Install;
                case SoundState.Off: return "Player desligado: o AudioLink descansa.";
                case SoundState.NoMedia: return "Sem mídia: escolha uma faixa.";
                case SoundState.NoSignal: return "Sem sinal: pausado, parado ou em silêncio.";
                case SoundState.NoAnswer: return "Há som, mas o AudioLink da cena está desligado.";
                case SoundState.Weak: return "O som entra, mas fraco demais para acender as bandas. Veja o ganho da análise.";
                default: return Shared ? "Sinal chegando aos materiais, pelo AudioLink que já estava na cena." : "Sinal chegando aos materiais.";
            }
        }

        /// <summary>Quais materiais do avatar usam o AudioLink. Só lê.</summary>
        public static string Materials(GameObject avatar) {
            var on = new SortedSet<string>();
            var off = new SortedSet<string>();
            foreach (var r in avatar.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials) {
                    if (m == null || m.shader == null) continue;
                    var name = m.name.Replace(" (Instance)", "");
                    if (Switch(m, "_EnableAudioLink") || Switch(m, "_UseAudioLink")) on.Add(name);
                    else if (m.HasProperty("_EnableAudioLink") || m.HasProperty("_UseAudioLink")) off.Add(name);
                    else if (Mentions(m.shader)) on.Add(name);
                }
            off.ExceptWith(on);
            if (on.Count > 0) return "Com AudioLink ligado: " + List(on) + ". Se nada mudar neles com sinal, o efeito está sem força ou fora de vista no material.";
            return off.Count > 0 ? $"Material sem resposta: nenhum está com o AudioLink ligado. {off.Count} aceitam e estão desligados: {List(off)}. O Forge não muda materiais; ligue no shader."
                : "Material sem resposta: nenhum do avatar aceita AudioLink.";
        }

        private static bool Switch(Material m, string name) => m.HasProperty(name) && m.GetFloat(name) > 0.5f;

        private static bool Mentions(Shader s) {
            for (var i = 0; i < s.GetPropertyCount(); i++) {
                var n = s.GetPropertyName(i);
                if (n == "_AudioTexture" || n.IndexOf("AudioLink", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private static string List(ICollection<string> all) => string.Join(", ", all.Take(6)) + (all.Count > 6 ? $" e mais {all.Count - 6}" : "");

        public void Dispose() {
            if (_disposed) return;
            _disposed = true;
            Release();
        }
    }
}
