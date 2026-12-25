using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O som da cúpula: a chuva gravada ouvida através do vidro, as gotas nele, o vento, o trovão, a noite e as estrelas.
    /// Cada um segue a própria barra, e a soma nunca passa do limite. Só existe enquanto alguém está lá dentro.
    /// </summary>
    internal sealed class RestSounds : IDisposable {
        private sealed class Layer {
            public AudioSource source;
            public AudioLowPassFilter wall;
            public string clip;
            public float now, want, turn;
            /// <summary>O mesmo som, começado em outro ponto e um pouco mais lento: os dois juntos demoram horas para se repetir.</summary>
            public Layer twin;
        }

        /// <summary>O mais alto que um som sozinho pode ficar, e o mais alto que todos juntos podem somar.</summary>
        public const float Most = 0.85f, Together = 1.9f;

        // O grosso da chuva, sem os agudos que o vidro segura, e as gotas nele.
        private readonly Layer _far, _glass, _stars, _wind, _night, _once;
        // Dois trovões, e o eco de cada um: o mesmo som, do lado oposto, mais tarde e mais surdo.
        private const int Bolts = 2;
        private readonly Layer[] _claps = new Layer[Bolts * 2];
        private readonly float[] _force = new float[Bolts * 2], _dull = new float[Bolts * 2];
        private readonly Layer _door;
        private float _side;
        /// <summary>A porta aberta, já em curva: abre e fecha sem degrau.</summary>
        private float Gap => Mathf.SmoothStep(0f, 1f, _voice.gap);
        private readonly RoomTunes _tunes = new RoomTunes();
        private readonly Transform _root;
        private readonly RestVoice _voice;
        private float _next = 8f, _due = -1f, _near, _held = 1f, _air;
        private int _turn;
        private string _waiting;
        private float _waited;

        /// <summary>A luz do relâmpago agora.</summary>
        public float Flash { get; private set; }
        private float _flashAt = -10f, _flashForce;

        private static float Of(Layer l) => l.source.isPlaying ? l.twin != null ? l.now : l.source.volume : 0f;

        /// <summary>O volume de cada camada agora: chuva ao fundo, gotas no vidro, estrelas e trovão.</summary>
        public Vector4 Levels => new Vector4(Of(_far), Of(_glass), Of(_stars), Mathf.Max(Of(_claps[0]), Of(_claps[1])));

        public float Level(RestSound s) => s switch {
            RestSound.Rain => Of(_far), RestSound.Drops => Of(_glass), RestSound.Wind => Of(_wind), RestSound.Thunder => Levels.w,
            RestSound.Place => Of(_night), _ => Mathf.Max(Of(_stars), Of(_once))
        };

        /// <summary>A pessoa está na passarela: as estrelas e as gotas no vidro se calam.</summary>
        public bool Away;
        // O que soa num ponto da passarela, e o que toca uma vez.
        private readonly List<(Layer layer, string clip, RestSound bar, float loud)> _around = new List<(Layer, string, RestSound, float)>();
        private readonly List<(Layer layer, string clip, float loud, float left, RestSound bar, float pitch)> _taps = new List<(Layer, string, float, float, RestSound, float)>();
        private float _home;

        private Layer Point(string name, Vector3 at, bool loop, float reach) {
            var l = Make(name, at, 12000f, loop, 1f);
            l.source.maxDistance = reach;
            return l;
        }

        /// <summary>Um som que não para, num ponto do lugar. A barra dele no painel é a de bar.</summary>
        public void Place(string clip, Vector3 at, RestSound bar, float reach, float loud) => _around.Add((Point(clip, at, true, reach), clip, bar, loud));

        /// <summary>Tudo o que era da passarela some junto.</summary>
        public void Leave() {
            foreach (var a in _around) if (a.layer.source != null) Object.Destroy(a.layer.source.gameObject);
            _around.Clear();
        }

        /// <summary>Um som curto num ponto, sem cortar os outros.</summary>
        /// <param name="bar">Que barra do painel manda nele.</param>
        public void Tap(string clip, Vector3 at, float loud, RestSound bar = RestSound.Home, float pitch = 1f, float reach = 16f) {
            var free = _taps.FindIndex(t => t.clip == null && !t.layer.source.isPlaying);
            if (free < 0) {
                if (_taps.Count >= 6) return;
                _taps.Add((Point("Toque", at, false, 16f), null, 0f, 0f, bar, 1f));
                free = _taps.Count - 1;
            }
            _taps[free].layer.source.transform.localPosition = at;
            _taps[free].layer.source.maxDistance = reach;
            _taps[free] = (_taps[free].layer, clip, loud, 1.5f, bar, pitch);
            _tunes.Get(clip);
        }

        private float Outside(Func<RestSound, float> mix, float dt) {
            var sum = 0f;
            foreach (var a in _around) {
                Follow(a.layer, a.clip, true, mix(a.bar) * a.loud, dt, 0.8f);
                sum += a.layer.want * 0.3f;
            }
            for (var i = 0; i < _taps.Count; i++) {
                var t = _taps[i];
                if (t.clip == null) continue;
                t.left -= dt;
                if (_tunes.Get(t.clip) is { } ready) {
                    t.layer.source.clip = ready;
                    t.layer.source.volume = Mathf.Min(t.loud * (t.bar == RestSound.Home ? _home : mix(t.bar) * Rest.RainLeft), Most) * _held;
                    t.layer.source.pitch = t.pitch;
                    t.layer.source.Play();
                    t.clip = null;
                } else if (t.left < 0f) t.clip = null;
                _taps[i] = t;
            }
            return sum;
        }

        public RestSounds(Transform room, RestVoice voice) {
            _voice = voice;
            var window = voice.window;
            _root = new GameObject("Sons do quarto").transform;
            _root.SetParent(room, false);
            _far = Make("Chuva ao fundo", Vector3.zero, 900f, true, 0f);
            _glass = Make("Gotas no vidro", window, 4200f, true, 0.7f);
            foreach (var l in new[] { _far, _glass }) l.twin = Make(l.source.name + ", de novo", l.source.transform.localPosition, l.wall.cutoffFrequency, true, l.source.spatialBlend);
            _door = Make("Chuva pela porta", voice.gate, 900f, true, 0.9f);
            _door.source.maxDistance = 11f;
            _stars = Make("Estrelas", voice.stars, 6000f, true, 0.9f);
            _wind = Make("Vento", window, 900f, true, 0f);
            _night = Make("Noite", window, 600f, true, 0f);
            _once = Make("Cortina e telescópio", window, 9000f, false, 0.8f);
            for (var i = 0; i < _claps.Length; i++) {
                _claps[i] = Make(i < Bolts ? "Trovão" : "Eco do trovão", window, 300f, false, 0.8f);
                _claps[i].source.minDistance = 12f;
                _claps[i].source.maxDistance = 40f;
            }
        }

        private Layer Make(string name, Vector3 at, float cut, bool loop, float place) {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.localPosition = at;
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.volume = 0f;
            s.spatialBlend = place;
            s.minDistance = 1.6f;
            s.maxDistance = 14f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.dopplerLevel = 0f;
            s.bypassReverbZones = false;
            s.priority = 190;
            var wall = go.AddComponent<AudioLowPassFilter>();
            wall.cutoffFrequency = cut;
            wall.lowpassResonanceQ = 0.8f;
            return new Layer { source = s, wall = wall };
        }

        // Os arquivos lidos por este quarto. A memória deles volta quando se sai.
        private readonly HashSet<AudioClip> _read = new HashSet<AudioClip>();

        private AudioClip Load(string name) {
            var clip = WeatherSounds.Find?.Invoke(name);
            if (clip != null) _read.Add(clip);
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            return clip;
        }

        private void Follow(Layer l, string clip, bool made, float want, float dt, float settle) {
            l.want = Mathf.Min(want, Most);
            want = l.want * _held;
            // Trocar de som: o de antes se cala e o outro sobe.
            if (clip != null && l.clip != clip) {
                if (l.source.isPlaying && l.now > 0.02f) want = 0f;
                else {
                    if (l.want <= 0f) return;
                    var got = made ? _tunes.Get(clip) : Load(clip);
                    if (got == null) return;
                    l.clip = clip;
                    l.source.Stop();
                    l.source.clip = got;
                    // Não começa sempre pela mesma gota.
                    l.source.time = UnityEngine.Random.value * got.length * 0.9f;
                }
            }
            if (l.source.clip == null || clip != null && l.source.clip.loadState != AudioDataLoadState.Loaded) return;
            l.now = Mathf.Lerp(l.now, want, 1f - Mathf.Exp(-dt / (want < l.now ? Mathf.Min(settle, 0.5f) : settle)));
            if (want <= 0f && l.now < 0.002f) {
                l.now = 0f;
                if (l.source.isPlaying) l.source.Stop();
            } else if (!l.source.isPlaying) l.source.Play();
            l.source.volume = l.now;
            if (l.twin == null) return;
            var two = l.twin.source;
            if (l.now <= 0f) { if (two.isPlaying) two.Stop(); return; }
            if (two.clip != l.source.clip || !two.isPlaying) {
                two.clip = l.source.clip;
                two.pitch = 0.965f;
                two.time = Mathf.Repeat(l.source.time + two.clip.length * 0.43f, two.clip.length * 0.98f);
                two.Play();
            }
            // Uma cresce enquanto a outra descansa. A soma das forças é sempre a mesma.
            l.turn += dt * 0.09f;
            var k = 0.5f + 0.3f * Mathf.Sin(l.turn);
            l.source.volume = l.now * Mathf.Sqrt(k);
            two.volume = l.now * Mathf.Sqrt(1f - k);
            l.twin.wall.cutoffFrequency = l.wall.cutoffFrequency;
        }

        /// <param name="air">Quanto do lado de fora chega sem parede: 0 fechado, 1 na passarela.</param>
        /// <param name="outdoors">1 na passarela, longe das gotas do vidro.</param>
        public void Tick(RestLook look, float dt, float air, float outdoors) {
            _air = Mathf.Lerp(_air, air, dt <= 0f ? 1f : 1f - Mathf.Exp(-dt / 0.55f));
            float blow = _voice.breeze?.Now ?? 0.5f, gap = Gap;
            float Mix(RestSound s) => look.volume * look.mix[(int)s] * Rest.Quiet(s);
            var drizzle = look.rain == RestRain.Drizzle;
            var heavy = look.rain == RestRain.Heavy;
            var rain = Mix(RestSound.Rain) * Rest.RainLeft * _voice.rain;
            var light = WeatherSounds.FileNames[(int)WeatherSound.LightRain];
            // Aberto, o som vem com os agudos que a parede segurava.
            float Wall(float shut, float open) => shut * Mathf.Pow(open / shut, _air);
            var pour = rain * (drizzle ? 0.7f : heavy ? 1.2f : 0.9f);
            // Na rajada a chuva bate um pouco mais.
            var beat = Mathf.Clamp(0.93f + 0.14f * blow, 0.9f, 1.12f);
            pour *= beat;
            Follow(_far, !heavy ? light : WeatherSounds.FileNames[(int)WeatherSound.HeavyRain], false, rain * beat * (drizzle ? 0.7f : heavy ? 1.2f : 0.75f) * Mathf.Lerp(0.9f, 1.15f, _air), dt, 0.9f);
            _far.wall.cutoffFrequency = Wall(drizzle ? 1300f : heavy ? 1000f : 760f, 7500f);
            Follow(_glass, RoomTunes.Glass, true, (Away ? 0f : 1.3f) * Mix(RestSound.Drops) * Rest.RainLeft * _voice.rain * (drizzle ? 0.2f : heavy ? 0.7f : 0.4f) * (1f - 0.6f * outdoors), dt, 0.9f);
            // Pela porta: um ponto só, que clareia conforme ela abre e se abafa conforme fecha.
            _door.source.transform.localPosition = _voice.gate;
            Follow(_door, !heavy ? light : WeatherSounds.FileNames[(int)WeatherSound.HeavyRain], false, gap <= 0.001f ? 0f : pour * 0.85f * gap * (1f - 0.7f * outdoors), dt, 0.18f);
            _door.wall.cutoffFrequency = 700f * Mathf.Pow(15f, gap);
            var gale = Mathf.Clamp01(blow / 1.25f);
            Follow(_wind, RoomTunes.Wind, true, Mix(RestSound.Wind) * Rest.RainLeft * (heavy ? 1f : 0.7f) * Mathf.Lerp(0.55f, 1.1f, Mathf.Max(_air, gap * 0.7f)) * Mathf.Lerp(0.45f, 1.35f, gale), dt, 0.45f);
            _wind.source.pitch = Mathf.Lerp(0.93f, 1.09f, gale);
            _wind.wall.cutoffFrequency = Mathf.Min(20000f, Wall(700f, 6000f) * Mathf.Lerp(0.75f, 1.5f, gale) * (1f + gap));
            Follow(_night, RoomTunes.Night, true, Mix(RestSound.Place) * Rest.RainLeft * Mathf.Lerp(0.55f, 1.1f, _air), dt, 1.2f);
            _night.wall.cutoffFrequency = Wall(560f, 8000f);
            _home = Mix(RestSound.Home);
            Follow(_stars, RoomTunes.Stars, true, Away ? 0f : _home * 0.55f * Rest.RainLeft, dt, 0.7f);
            var more = Outside(Mix, dt);
            if (_waiting != null && (_waited -= dt) > 0f && _tunes.Get(_waiting) is { } ready) {
                _waiting = null;
                _once.source.clip = ready;
                _once.source.Play();
            }
            _once.source.volume = Mathf.Min(_home * 0.9f, Most) * _held;
            Storm(look, Mix(RestSound.Thunder), dt);
            // Todos juntos têm um teto: quando passa dele, todos descem na mesma medida.
            var sum = more + _far.want + _door.want + _glass.want + _wind.want + _night.want + _stars.want + Of(_once) + Of(_claps[0]) + Of(_claps[1]);
            // Desce depressa e volta sem pressa: ninguém ouve o volume bombear.
            var held = Mathf.Min(1f, Together / Mathf.Max(0.01f, sum));
            _held = Mathf.MoveTowards(_held, held, dt * (held < _held ? 2f : 0.25f));
        }

        /// <summary>Um som que toca uma vez, no lugar em que acontece.</summary>
        public void Once(string name, Vector3 at) {
            _once.source.transform.localPosition = at;
            _waiting = name;
            _waited = 1.5f;
        }

        private void Storm(RestLook look, float loud, float dt) {
            var left = Rest.ThunderLeft;
            var on = look.thunder != RestThunder.None && left > 0.02f;
            if (on && _due < 0f && (_next -= dt) <= 0f) Strike(look.thunder == RestThunder.Near ? UnityEngine.Random.Range(0.45f, 0.95f) : UnityEngine.Random.Range(0.05f, 0.4f));
            if (_due >= 0f && (_due -= dt) < 0f) {
                _next = look.thunder == RestThunder.Near ? UnityEngine.Random.Range(14f, 34f) : UnityEngine.Random.Range(24f, 60f);
                if (on) Clap(loud);
            }
            for (var i = 0; i < _claps.Length; i++) {
                if (!_claps[i].source.isPlaying) continue;
                // De noite ele cresce devagar: ninguém acorda num susto.
                _claps[i].source.volume = Mathf.MoveTowards(_claps[i].source.volume, on ? Mathf.Min(_force[i] * loud * 1.4f * left, Most) * _held : 0f, dt * Mathf.Lerp(3f, 0.25f, Mathf.Clamp01(Rest.Sleep * 2f)));
                _claps[i].wall.cutoffFrequency = _dull[i] * Mathf.Lerp(1f, 3f, _air) * (1f + 1.8f * Gap);
            }
            // Dois ou três clarões seguidos, que se apagam depressa.
            var t = Time.time - _flashAt;
            var light = 0f;
            if (t < 1.4f) light = Mathf.Exp(-t * 9f) + 0.7f * Mathf.Exp(-Mathf.Abs(t - 0.22f) * 16f) + 0.35f * Mathf.Exp(-Mathf.Abs(t - 0.5f) * 10f);
            Flash = light < 0.01f ? 0f : light * _flashForce;
        }

        /// <summary>Um raio agora. O som chega depois, conforme a distância.</summary>
        /// <param name="near">1: ao lado. 0: bem longe.</param>
        internal void Strike(float near) {
            // Quem dorme só ouve os de longe.
            if (Rest.Sleep > 0.05f) near = Mathf.Min(near, 0.12f);
            _near = near;
            _side = UnityEngine.Random.Range(0f, 360f);
            _due = Mathf.Lerp(5f, 0.9f, near);
            _flashAt = Time.time;
            _flashForce = Mathf.Lerp(0.12f, 0.6f, near) * Rest.ThunderLeft;
        }

        private void Clap(float loud) {
            _turn = 1 - _turn;
            var pick = Mathf.Clamp(Mathf.FloorToInt((1f - _near) * WeatherSounds.Thunders), 0, WeatherSounds.Thunders - 1);
            AudioClip clip = null;
            for (var i = 0; i < WeatherSounds.Thunders && clip == null; i++) clip = Load(WeatherSounds.Thunder + " " + ((pick + i) % WeatherSounds.Thunders + 1));
            if (clip == null) return;
            var pitch = UnityEngine.Random.Range(0.82f, 0.98f);
            for (var e = 0; e < 2; e++) {
                var i = _turn + e * Bolts;
                var c = _claps[i].source;
                c.Stop();
                c.clip = clip;
                c.volume = 0f;
                c.pitch = pitch * (e == 0 ? 1f : 0.94f);
                var way = Quaternion.Euler(0f, _side + e * UnityEngine.Random.Range(130f, 230f), 0f) * Vector3.forward;
                c.transform.localPosition = _voice.ear + way * 5f + Vector3.up * 2.5f;
                _dull[i] = Mathf.Lerp(240f, 700f, _near) * (e == 0 ? 1f : 0.55f);
                // O eco dos morros é o que sobra nos de longe.
                _force[i] = Mathf.Lerp(0.5f, 0.85f, _near) * (e == 0 ? 1f : Mathf.Lerp(0.45f, 0.25f, _near));
                if (e == 0) c.Play(); else c.PlayDelayed(Mathf.Lerp(1.3f, 0.5f, _near));
            }
        }

        public void Dispose() {
            if (_root != null) {
                // Cala agora: o Unity só apaga o objeto no fim do quadro.
                _root.gameObject.SetActive(false);
                Object.Destroy(_root.gameObject);
            }
            _tunes.Dispose();
            foreach (var clip in _read) if (clip != null) clip.UnloadAudioData();
            _read.Clear();
        }
    }
}
