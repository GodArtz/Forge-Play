using System;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Os sons da cúpula e das passagens. O vento e a noite são gravados; os outros são conta própria, feita fora do quadro na primeira vez que se ouve.
    /// Um arquivo com o mesmo nome toma o lugar deles. Nada fica na memória depois de sair.
    /// </summary>
    internal sealed class RoomTunes : IDisposable {
        public const string Wind = "vento", Night = "noite", Glass = "gotas na cúpula", Stars = "estrelas", Curtain = "cortina", Bells = "sinos", Touch = "toque de sinos",
            Gears = "engrenagem de latão", Lantern = "lanterna que sobe", Ropes = "cabos no vento", Meow = "miado", Purr = "ronrom", Sliding = "porta que corre", Plank = "passo na madeira";
        /// <summary>O começo do nome dos sons de passagem. Depois dele vem o lugar.</summary>
        public const string Pass = "passagem ";
        public static readonly string[] Passes = { "cúpula", "mapa", "estúdio" };
        private const int Rate = 22050;

        private sealed class Tune { public string name; public Task<float[]> work; public AudioClip clip; public bool own; }
        private readonly System.Collections.Generic.List<Tune> _all = new System.Collections.Generic.List<Tune>();

        /// <summary>O som, ou null enquanto ainda está sendo feito.</summary>
        public AudioClip Get(string name) {
            var t = _all.Find(x => x.name == name);
            if (t == null) {
                _all.Add(t = new Tune { name = name, clip = WeatherSounds.Find?.Invoke(name) });
                if (t.clip == null) t.work = Task.Run(() => Write(name));
                else if (t.clip.loadState == AudioDataLoadState.Unloaded) t.clip.LoadAudioData();
            }
            if (t.clip == null && t.work is { IsCompleted: true }) {
                if (t.work.IsFaulted || t.work.Result == null) return null;
                t.clip = AudioClip.Create(name, t.work.Result.Length, 1, Rate, false);
                t.clip.SetData(t.work.Result, 0);
                t.own = true;
                t.work = null;
            }
            return t.clip != null && t.clip.loadState == AudioDataLoadState.Loaded ? t.clip : null;
        }

        private static float[] Write(string name) => name.StartsWith(Pass) ? Passing(name.Substring(Pass.Length)) : name switch {
            Glass => Taps(), Stars => Sky(), Curtain => Cloth(), Bells => Chimes(), Touch => Ring(), Gears => Cogs(), Lantern => Lift_(), Ropes => Rig(), Meow => Mew(), Purr => Purring(), Sliding => Runner(), Plank => Board_(), _ => null
        };

        /// <summary>O fim entra por baixo do começo, e a volta não se ouve.</summary>
        private static float[] Loop(float[] wave, int blend) {
            var out_ = new float[wave.Length - blend];
            for (var i = 0; i < out_.Length; i++) {
                var k = Math.Min(1f, i / (float)blend);
                out_[i] = i < blend ? wave[i] * (float)Math.Sqrt(k) + wave[out_.Length + i] * (float)Math.Sqrt(1f - k) : wave[i];
            }
            return out_;
        }

        /// <summary>Todos saem com o mesmo pico, para a barra de cada um valer igual.</summary>
        private static float[] Even(float[] wave, float peak) {
            var top = 0.0001f;
            foreach (var v in wave) top = Math.Max(top, Math.Abs(v));
            for (var i = 0; i < wave.Length; i++) wave[i] *= peak / top;
            return wave;
        }

        /// <summary>Um filtro que deixa passar só em volta de um tom.</summary>
        private struct Band {
            private float _low, _mid;
            public float Pass(float x, float tone, float wide) {
                var f = 2f * (float)Math.Sin(Math.PI * tone / Rate);
                _low += f * _mid;
                var high = x - _low - wide * _mid;
                _mid += f * high;
                return _mid;
            }
        }

        private static float Bell(float t, float at, float wide) { t = (t - at) / wide; return (float)Math.Exp(-t * t); }

        /// <summary>Uma gota na água: um tom curto que sobe quando a bolha se fecha.</summary>
        /// <summary>Um toque de metal: tons que não se encaixam, os agudos morrendo antes.</summary>
        private static void Bell(float[] wave, float at, float tone, float force, float fall) {
            var parts = new[] { (1f, 1f, 1f), (2.76f, 0.4f, 0.45f), (5.4f, 0.16f, 0.2f) };
            for (int i = 0, from = (int)(at * Rate); i < fall * 5 * Rate && from + i < wave.Length; i++) {
                var t = i / (double)Rate;
                double s = 0;
                foreach (var (up, loud, last) in parts) s += Math.Sin(t * 2 * Math.PI * tone * up) * loud * Math.Exp(-t / (fall * last));
                wave[from + i] += (float)s * force * Math.Min(1f, i / 30f);
            }
        }

        // A chuva leve no vidro da cúpula: toques finos, cada um num ponto do vidro.
        private static float[] Taps() {
            const int blend = Rate, length = Rate * 21 + blend;
            var dice = new System.Random(32);
            var wave = new float[length];
            for (var k = 0; k < 1100; k++) {
                float at = (float)dice.NextDouble() * 21.8f, tone = 1300f + 2300f * (float)dice.NextDouble(), force = 0.015f + 0.16f * (float)Math.Pow(dice.NextDouble(), 4);
                for (int i = 0, from = (int)(at * Rate); i < Rate / 40 && from + i < length; i++) {
                    var t = i / (double)Rate;
                    wave[from + i] += (float)((Math.Sin(t * 2 * Math.PI * tone) * Math.Exp(-t * 330) + 0.5 * Math.Sin(t * 2 * Math.PI * tone * 0.37) * Math.Exp(-t * 260)) * force * Math.Min(1, i / 8.0));
                }
            }
            return Even(Loop(wave, blend), 0.7f);
        }

        // Notas compridas de vidro, uma por estrela, sobre um acorde que respira.
        private static float[] Sky() {
            const int blend = Rate * 5, length = Rate * 54 + blend;
            var dice = new System.Random(34);
            var wave = new float[length];
            var scale = new[] { 69, 73, 76, 78, 80, 83, 85 };
            double Tone(int note) => 440 * Math.Pow(2, (note - 69) / 12.0);
            for (var i = 0; i < length; i++) {
                double t = i / (double)Rate;
                wave[i] = (float)((Math.Sin(t * 2 * Math.PI * 110) * (0.6 + 0.4 * Math.Sin(t * 0.31)) + 0.7 * Math.Sin(t * 2 * Math.PI * 164.8) * (0.5 + 0.5 * Math.Sin(t * 0.23 + 2)) + 0.4 * Math.Sin(t * 2 * Math.PI * 277.2) * (0.5 + 0.5 * Math.Sin(t * 0.17 + 4))) * 0.05);
            }
            for (float t = 1f; t < 55f; t += 1.7f + 2.8f * (float)dice.NextDouble()) Bell(wave, t, (float)Tone(scale[dice.Next(scale.Length)]), 0.07f + 0.05f * (float)dice.NextDouble(), 1.9f);
            return Even(Loop(wave, blend), 0.6f);
        }

        private static float[] Cloth() {
            var length = (int)(Rate * 1.5f);
            var dice = new System.Random(7);
            var wave = new float[length];
            var band = new Band();
            for (var i = 0; i < length; i++) {
                var t = i / (float)Rate;
                wave[i] = band.Pass((float)dice.NextDouble() * 2f - 1f, 1500f + 700f * (float)Math.Sin(t * 9f), 0.9f) * (float)Math.Pow(Math.Sin(Math.PI * t / 1.5f), 1.5) * 0.2f;
            }
            // As argolas no varão.
            for (var ring = 0; ring < 9; ring++)
                for (int i = 0, at = (int)(Rate * (0.12f + ring * 0.12f + 0.03f * (float)dice.NextDouble())); i < Rate / 12 && at + i < length; i++)
                    wave[at + i] += (float)(Math.Sin(i * 2 * Math.PI * (2300 + ring * 90) / Rate) * Math.Exp(-i / (Rate * 0.008))) * 0.035f;
            return Even(wave, 0.5f);
        }

        private static float[] Chimes() {
            const int blend = Rate * 4, length = Rate * 48 + blend;
            var dice = new System.Random(23);
            var wave = new float[length];
            var scale = new[] { 72, 74, 76, 79, 81, 84, 86 };
            for (float t = 2f; t < 49f; t += 2.6f + 5f * (float)dice.NextDouble())
                for (int k = 0, n = 1 + dice.Next(3); k < n; k++)
                    Bell(wave, t + k * (0.35f + 0.5f * (float)dice.NextDouble()), 440f * (float)Math.Pow(2, (scale[dice.Next(scale.Length)] - 69) / 12.0), 0.10f + 0.10f * (float)dice.NextDouble(), 1.5f);
            return Even(Loop(wave, blend), 0.6f);
        }

        private static float[] Ring() {
            var wave = new float[Rate * 5];
            var notes = new[] { 84, 79, 86, 81, 76, 88 };
            for (var k = 0; k < notes.Length; k++) Bell(wave, k * 0.13f, 440f * (float)Math.Pow(2, (notes[k] - 69) / 12.0), 0.16f - k * 0.015f, 0.9f);
            return Even(wave, 0.6f);
        }

        private static float Tone(int note) => 440f * (float)Math.Pow(2, (note - 69) / 12.0);

        /// <summary>Uma nota macia: sobe em up segundos e some em fall. warm soma as notas de cima, que dão corpo.</summary>
        private static void Note(float[] wave, float at, float tone, float force, float up, float fall, float warm, float bend = 0f) {
            double turn = 0;
            for (int i = Math.Max(0, (int)(at * Rate)), n = 0; i < wave.Length; i++, n++) {
                var t = n / (float)Rate;
                var shape = Math.Min(1f, t / up) * (float)Math.Exp(-Math.Max(0f, t - up) / fall);
                if (t > up && shape < 0.001f) break;
                turn += tone * (1f + bend * t) / Rate * 2 * Math.PI;
                wave[i] += (float)(Math.Sin(turn) + warm * 0.5 * Math.Sin(turn * 2) + warm * 0.25 * Math.Sin(turn * 3) + warm * 0.12 * Math.Sin(turn * 4)) * shape * force;
            }
        }

        /// <summary>Um golpe seco em madeira.</summary>
        private static void Thud(float[] wave, float at, float tone, float force, System.Random dice) {
            var band = new Band();
            for (int i = (int)(at * Rate), n = 0; i < wave.Length && n < Rate / 3; i++, n++) {
                var t = n / (float)Rate;
                wave[i] += ((float)Math.Sin(t * 2 * Math.PI * tone * (1f + 0.6f * Math.Exp(-t * 90f))) * (float)Math.Exp(-t * 26f) + band.Pass((float)dice.NextDouble() * 2f - 1f, tone * 4.2f, 0.7f) * (float)Math.Exp(-t * 60f) * 0.7f) * force;
            }
        }

        /// <summary>Um tom de madeira, redondo, que morre logo.</summary>
        private static void Bar_(float[] wave, float at, float tone, float force, float fall) {
            for (int i = 0, from = (int)(at * Rate); from + i < wave.Length && i < fall * 6 * Rate; i++) {
                var t = i / (double)Rate;
                wave[from + i] += (float)((Math.Sin(t * 2 * Math.PI * tone) * Math.Exp(-t / fall) + 0.16 * Math.Sin(t * 2 * Math.PI * tone * 3.93) * Math.Exp(-t / (fall * 0.18))) * force * Math.Min(1, i / 60.0));
            }
        }

        /// <summary>Dentes pequenos que correm e param, com um sino mínimo no fim.</summary>
        private static float[] Cogs() {
            var wave = new float[(int)(Rate * 2.6f)];
            var dice = new System.Random(141);
            float at = 0.02f, gap = 0.045f;
            while (at < 1.75f) {
                Bar_(wave, at, 1150f + 240f * (float)dice.NextDouble(), 0.10f + 0.05f * (float)dice.NextDouble(), 0.006f);
                Thud(wave, at, 300f, 0.05f, dice);
                at += gap;
                gap *= 1.035f;
            }
            Bar_(wave, 1.80f, 1318.5f, 0.17f, 0.22f);
            Bar_(wave, 1.92f, 1975.5f, 0.08f, 0.18f);
            return Even(wave, 0.36f);
        }

        /// <summary>Papel que se abre, a chama que pega e três notas que sobem.</summary>
        private static float[] Lift_() {
            var wave = new float[(int)(Rate * 3.4f)];
            var dice = new System.Random(142);
            Band paper = new Band(), fire = new Band();
            for (var i = 0; i < wave.Length; i++) {
                float t = i / (float)Rate, n = (float)dice.NextDouble() * 2f - 1f;
                wave[i] = paper.Pass(n, 1500f, 0.9f) * 0.16f * (float)Math.Exp(-(t - 0.16f) * (t - 0.16f) * 60f) * (0.6f + 0.4f * (float)Math.Sin(t * 170f)) + fire.Pass(n, 210f + 60f * t, 0.6f) * 0.55f * (float)Math.Exp(-(t - 0.75f) * (t - 0.75f) * 4.5f);
            }
            foreach (var (at, tone) in new[] { (0.75f, 440f), (1.12f, 554.4f), (1.52f, 659.3f) }) Bar_(wave, at, tone, 0.22f, 0.42f);
            return Even(wave, 0.38f);
        }

        /// <summary>Cabos esticados que assobiam baixinho e rangem de vez em quando.</summary>
        private static float[] Rig() {
            const int blend = Rate * 2, length = Rate * 26 + blend;
            var dice = new System.Random(143);
            var wave = new float[length];
            Band low = new Band(), high = new Band();
            for (var i = 0; i < length; i++) {
                float t = i / (float)Rate, n = (float)dice.NextDouble() * 2f - 1f, gust = 0.5f + 0.5f * (float)Math.Sin(t * 0.61f + Math.Sin(t * 0.23f) * 2f);
                wave[i] = low.Pass(n, 170f + 50f * gust, 0.6f) * 0.20f * (0.4f + gust) + high.Pass(n, 520f + 130f * gust, 0.07f) * 0.035f * gust * gust;
            }
            for (var k = 0; k < 7; k++) {
                float at = 1f + 3.4f * k + 1.6f * (float)dice.NextDouble(), tone = 150f + 70f * (float)dice.NextDouble(), long_ = 0.5f + 0.5f * (float)dice.NextDouble();
                double turn = 0;
                for (int i = 0, from = (int)(at * Rate); i < long_ * Rate && from + i < length; i++) {
                    float s = i / (long_ * Rate);
                    turn += (tone * (1f + 0.22f * s)) / Rate;
                    wave[from + i] += (float)(Math.Sin(turn * 2 * Math.PI) + 0.4 * Math.Sin(turn * 6 * Math.PI)) * 0.045f * (float)Math.Sin(Math.PI * s) * (0.55f + 0.45f * (float)Math.Sin(i * 0.011f));
                }
            }
            return Even(Loop(wave, blend), 0.55f);
        }

        /// <summary>Rodinhas num trilho e um encosto macio.</summary>
        private static float[] Runner() {
            var wave = new float[(int)(Rate * 0.95f)];
            var dice = new System.Random(124);
            Band roll = new Band(), body = new Band();
            for (var i = 0; i < wave.Length; i++) {
                float t = i / (float)Rate, n = (float)dice.NextDouble() * 2f - 1f, env = (float)Math.Pow(Math.Max(0, Math.Sin(Math.PI * Math.Min(1, t / 0.62))), 0.7);
                wave[i] = (roll.Pass(n, 760f + 260f * t, 0.5f) * 0.26f + body.Pass(n, 170f, 0.6f) * 0.42f) * env * (0.8f + 0.2f * (float)Math.Sin(t * 150));
            }
            Thud(wave, 0.56f, 96f, 0.45f, dice);
            return Even(wave, 0.42f);
        }

        private static float[] Mew() {
            var wave = new float[(int)(Rate * 0.85f)];
            var dice = new System.Random(75);
            Band a = new Band(), b = new Band();
            var turn = 0.0;
            for (var i = 0; i < wave.Length; i++) {
                float t = i / (float)Rate / 0.8f, up = (float)Math.Sin(Math.Min(1, t) * Math.PI);
                turn += 2 * Math.PI * (480 + 230 * up - 90 * t + 6 * Math.Sin(t * 60)) / Rate;
                // Uma serra macia passa pela boca, que abre e fecha.
                var raw = (float)(Math.Sin(turn) + 0.5 * Math.Sin(turn * 2) + 0.33 * Math.Sin(turn * 3) + 0.25 * Math.Sin(turn * 4) + 0.16 * Math.Sin(turn * 5)) + 0.05f * ((float)dice.NextDouble() * 2f - 1f);
                wave[i] = (a.Pass(raw, 750f + 750f * up, 0.35f) + 0.5f * b.Pass(raw, 2300f + 500f * up, 0.4f)) * (float)Math.Pow(up, 0.7) * (t < 1f ? 1f : 0f);
            }
            return Even(wave, 0.45f);
        }

        private static float[] Purring() {
            var wave = new float[Rate * 5];
            var dice = new System.Random(76);
            var band = new Band();
            for (var i = 0; i < wave.Length; i++) {
                float t = i / (float)Rate, breath = 0.55f + 0.45f * (float)Math.Sin(t * 2 * Math.PI / 1.7f), beat = (float)Math.Pow(0.5 + 0.5 * Math.Sin(t * 2 * Math.PI * (breath > 0.55f ? 25 : 22)), 3);
                wave[i] = band.Pass((float)dice.NextDouble() * 2f - 1f, 210f, 0.6f) * beat * breath * Math.Min(1f, Math.Min(t * 2f, (5f - t) * 1.2f));
            }
            return Even(wave, 0.5f);
        }

        private static float[] Board_() {
            var wave = new float[(int)(Rate * 0.32f)];
            Thud(wave, 0f, 118f, 1f, new System.Random(100));
            for (var i = 0; i < wave.Length; i++) { var t = i / (double)Rate; wave[i] += (float)(Math.Sin(t * 2 * Math.PI * 236) * Math.Exp(-t * 34) * 0.4 * Math.Min(1, i / 20.0)); }
            return Even(wave, 0.42f);
        }

        /// <summary>A tela fecha em 0,55 s e abre depois de mais 0,4 s: o sopro faz o mesmo caminho.</summary>
        private static float[] Passing(string to) {
            var dice = new System.Random(40);
            var wave = new float[(int)(Rate * 3.4f)];
            var back = to == Passes[1];
            Band low = new Band(), high = new Band();
            for (var i = 0; i < wave.Length; i++) {
                float t = i / (float)Rate, n = (float)dice.NextDouble() * 2f - 1f;
                var shut = Math.Min(1f, t / 0.5f) * (float)Math.Exp(-Math.Max(0f, t - 0.5f) * 5f);
                var open = Bell(t, 1.15f, 0.32f);
                wave[i] = low.Pass(n, 180f + 340f * (back ? 1f - Math.Min(1f, t / 0.6f) : Math.Min(1f, t / 0.6f)), 0.8f) * shut * 0.30f + high.Pass(n, 700f + 500f * t, 0.9f) * open * 0.07f;
            }
            // A frase começa quando a tela fecha e fica no ar enquanto o lugar novo aparece.
            const float at = 0.52f;
            void Chord(float from, float force, float up, float fall, float warm, params int[] notes) { foreach (var n in notes) Note(wave, from, Tone(n), force, up, fall, warm); }
            if (back) {
                Chord(at, 0.10f, 0.06f, 0.7f, 0.4f, 64, 60);
                Chord(at + 0.28f, 0.10f, 0.08f, 0.9f, 0.4f, 55, 48);
            } else if (to == Passes[2]) {
                foreach (var click in new[] { 0.50f, 0.58f }) for (var i = 0; i < Rate / 20; i++) wave[(int)(click * Rate) + i] += ((float)dice.NextDouble() * 2f - 1f) * 0.16f * (float)Math.Exp(-i / 160f);
                Chord(at + 0.16f, 0.07f, 0.03f, 0.8f, 0.6f, 62, 66, 69, 76);
            } else {
                var stars = new[] { 72, 79, 84, 86, 91, 96 };
                for (var i = 0; i < stars.Length; i++) Note(wave, at + i * 0.11f, Tone(stars[i]), 0.055f, 0.02f, 0.7f, 0f);
                Chord(at, 0.045f, 0.6f, 1f, 0.1f, 48, 60);
            }
            for (var i = 0; i < wave.Length; i++) wave[i] *= Math.Min(1f, (wave.Length - i) / (Rate * 0.5f));
            return Even(wave, 0.6f);
        }

        public void Dispose() {
            foreach (var t in _all) {
                if (t.clip == null) continue;
                if (t.own) Object.Destroy(t.clip);
                else t.clip.UnloadAudioData();
            }
            _all.Clear();
        }
    }
}
