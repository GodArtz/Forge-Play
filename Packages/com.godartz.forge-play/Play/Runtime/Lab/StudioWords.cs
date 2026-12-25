using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    public static partial class Studio {
        /// <summary>Uma escolha entre as que as palavras pedem. O que mais de uma pede pesa mais, e as das últimas fotos só voltam se não houver outra.</summary>
        /// <param name="recent">Da mais nova para a mais velha.</param>
        internal static T Vote<T>(IEnumerable<(T what, float weight)> votes, params T[] recent) {
            var all = votes.GroupBy(v => v.what).Select(g => (what: g.Key, weight: Mathf.Pow(g.Sum(v => v.weight), 1.5f))).Where(v => v.weight > 0f).ToList();
            foreach (var r in recent) if (all.Count > 1) all.RemoveAll(v => EqualityComparer<T>.Default.Equals(v.what, r));
            if (all.Count == 0) return default;
            var at = (float)Dice.NextDouble() * all.Sum(v => v.weight);
            foreach (var v in all) if ((at -= v.weight) <= 0f) return v.what;
            return all[all.Count - 1].what;
        }

        internal static float Roll(float a, float b) => a + (b - a) * (float)Dice.NextDouble();

        internal static IEnumerable<(char, float)> Letters(IReadOnlyList<Word> words, Func<Word, string> from) => words.SelectMany(w => from(w).Select(c => (c, 1f / from(w).Length)));

        /// <summary>
        /// Um visual feito das palavras. As cores saem delas, com um pouco de variação; lugar, peça de luz e luzes são votados.
        /// O que está travado vem do visual de agora.
        /// </summary>
        internal static (string look, Skies.Mark sky, string trace) Say(IReadOnlyList<Word> words, WordLock locks, string lights, IReadOnlyList<string> recent, bool down) {
            var old = Look;
            var s = new StudioLook { preset = old.preset, spin = old.spin, lamp = old.lamp, mix = ++_mixes, said = string.Join(" + ", words.Select(w => w.name)) };
            var light = Mathf.Clamp01(words.Average(w => w.light) + Roll(-0.07f, 0.07f));
            // Extremos opostos não viram cinza: manda um dos dois.
            if (words.Max(w => w.light) - words.Min(w => w.light) > 0.5f) light = Mathf.Lerp(light, words[Dice.Next(words.Count)].light, 0.6f);
            var night = light < 0.4f;

            Tint T(Color from, float sat, float v, float jitter = 0.045f) {
                Color.RGBToHSV(from, out var h, out var fs, out _);
                return new Tint { h = Mathf.Repeat(h + Roll(-jitter, jitter), 1f), s = Mathf.Clamp01(fs * sat), v = Mathf.Clamp01(v) };
            }
            float V(Color c, float dark, float bright) {
                Color.RGBToHSV(c, out _, out _, out var v);
                return Mathf.Lerp(dark, bright, light) * Mathf.Lerp(1f, v, 0.35f);
            }
            // Uma cor de cada palavra; com uma só, as dela trocam de lugar.
            var order = words.OrderBy(_ => Dice.Next()).ToList();
            var first = order[0].colors[Dice.Next(2)];
            var second = order.Count > 1 ? order[1].colors[Dice.Next(2)] : order[0].colors.OrderBy(_ => Dice.Next()).First(c => c != first);
            var shine = order[order.Count - 1].colors[2];
            var spark = order.Count > 2 ? order[2].colors[Dice.Next(3)] : Dice.Next(2) == 0 ? shine : first;
            // Claro demais perde a cor: os claros levam um pouco mais dela.
            var sat = light > 0.7f ? Roll(1.15f, 1.45f) : Roll(0.95f, 1.1f);
            // Cores opostas viram marrom no meio do caminho: uma fica no fundo e a outra nas luzes.
            Color.RGBToHSV(first, out var h1, out var s1, out _);
            Color.RGBToHSV(second, out var h2, out var s2, out _);
            if (s1 > 0.2f && s2 > 0.2f && Mathf.Abs(Mathf.DeltaAngle(h1 * 360f, h2 * 360f)) > 95f) (spark, second) = (second, first);
            // Como a cor vai do chão ao alto muda o visual inteiro com as mesmas cores.
            var way = Dice.Next(3);
            s.a = T(way == 1 ? second : first, sat, V(first, way == 2 ? 0.2f : 0.46f, 0.97f));
            s.b = T(way == 0 ? second : first, sat, V(second, 0.26f, 0.94f));
            s.c = T(way == 1 ? first : second, sat, V(second, way == 2 ? 0.36f : 0.09f, way == 0 ? 0.78f : 0.92f));
            s.floor = T(way == 1 ? second : first, sat * 0.85f, V(first, 0.15f, 0.88f));
            s.propTint = T(shine, night ? 1f : 0.7f, 1f);
            s.orbTint = T(spark, night ? 0.9f : 0.4f, 1f);
            s.dustTint = T(shine, 0.4f, 1f);
            s.three = Dice.Next(5) > 0;
            s.spread = Roll(0.55f, 1f);
            s.slant = Dice.Next(5) < 2 ? Roll(-0.5f, 0.5f) : 0f;
            s.blur = Roll(0.3f, 0.7f);
            s.fog = Roll(0.02f, 0.16f);
            s.gloss = night ? Roll(0.6f, 0.95f) : Roll(0.1f, 0.5f);
            s.bloom = night ? Roll(0.5f, 0.85f) : Roll(0.15f, 0.45f);
            s.vignette = night ? Roll(0.3f, 0.48f) : Roll(0.08f, 0.25f);

            // Lugar: um cenário, um céu em imagem ou nada em volta
            var was = old.back == StudioBack.Image && Skies.Index >= 0 ? (char)('0' + Skies.Index) : Words.PlaceKeys[(int)old.scene];
            // As duas primeiras letras de cada foto recente dizem o lugar e a peça dela.
            // Olhando para baixo, um céu em imagem só mostraria o chão dele.
            var places = Letters(words, w => w.places).ToList();
            if (down && places.Any(p => !char.IsDigit(p.Item1))) places.RemoveAll(p => char.IsDigit(p.Item1));
            var place = Vote(places, recent.Select(r => r[0]).Prepend(was).ToArray());
            var sky = new Skies.Mark { own = -1 };
            if (char.IsDigit(place)) {
                sky.own = place - '0';
                s.back = StudioBack.Image;
                s.imageTurn = Roll(-180f, 180f);
                s.blur = Dice.Next(2) == 0 ? 0f : Roll(0.35f, 0.7f);
            } else s.scene = (StudioScene)Mathf.Max(0, Words.PlaceKeys.IndexOf(place));
            if (s.scene != StudioScene.None) {
                var paint = new Tint(SceneTints[(int)s.scene]);
                if (s.scene == StudioScene.Peaks) s.floor = T(first, 0.25f, night ? 0.42f : 0.78f);
                s.sceneTint = T(second, 1f, paint.v * Roll(0.85f, 1.2f));
                s.sceneTint.s = Mathf.Clamp01(Mathf.Lerp(paint.s, s.sceneTint.s, 0.6f));
                s.sceneTint.v = Mathf.Clamp(s.sceneTint.v, 0.12f, 0.9f);
            }
            var prop = Vote(Letters(words, w => w.props), recent.Select(r => r[1]).ToArray());
            // Num cenário cheio, metade das vezes basta ele; num céu em imagem, sempre.
            if (s.back != StudioBack.Image && (s.scene == StudioScene.None || Dice.Next(2) == 0)) s.prop = (StudioProp)Mathf.Max(0, Words.PropKeys.IndexOf(prop));
            s.propPower = night ? Roll(0.7f, 1.1f) : s.prop == StudioProp.Sun ? Roll(0.22f, 0.4f) : Roll(0.35f, 0.7f);

            var air = words[Dice.Next(words.Count)].air;
            s.orbs = air == 0 ? 0f : air == 4 ? Roll(0f, 16f) : air == 1 ? Roll(0f, 30f) : air == 2 ? Roll(25f, 60f) : Roll(60f, 95f);
            s.orbSize = Roll(0.4f, 1.2f);
            s.orbPower = Roll(0.4f, 0.85f);
            s.dust = air == 0 ? Roll(0f, 40f) : air == 4 ? 320f : Roll(60f, 110f + air * 50f);

            LightSets.First(l => l.name == lights).set(s);
            // A pele e a roupa ficam da cor que são: o colorido vem de trás e dos lados.
            s.key.tint = 0f;
            foreach (var l in new[] { s.key, s.fill }) l.kelvin = Mathf.Clamp(l.kelvin, 5000f, 8000f);
            // O avatar nunca fica no escuro.
            s.sun = Mathf.Max(s.sun, night ? 0.25f : 0.5f);
            s.ambient = Mathf.Max(s.ambient, night ? 0.6f : 0.85f);
            if (lights != "Neon") {
                Tinge(s.rim, s.propTint, Roll(0.4f, 0.7f));
                if (night) Tinge(s.fill, s.orbTint, Roll(0.3f, 0.55f));
            } else {
                Tinge(s.fill, s.orbTint, 0.75f);
            }

            var from = JsonUtility.FromJson<StudioLook>(JsonUtility.ToJson(old));
            if ((locks & WordLock.Colors) != 0) {
                (s.a, s.b, s.c, s.floor, s.three, s.spread, s.slant, s.fog, s.gloss, s.bloom, s.vignette) = (from.a, from.b, from.c, from.floor, from.three, from.spread, from.slant, from.fog, from.gloss, from.bloom, from.vignette);
                (s.propTint, s.orbTint, s.dustTint, s.tone) = (from.propTint, from.orbTint, from.dustTint, from.tone);
                if (s.scene == from.scene && s.scene != StudioScene.None) s.sceneTint = from.sceneTint;
            }
            if ((locks & WordLock.Place) != 0) {
                (s.scene, s.sceneTint, s.prop, s.propPower, s.back, s.imageTurn, s.blur) = (from.scene, from.sceneTint, from.prop, from.propPower, from.back, from.imageTurn, from.blur);
                sky = Skies.Now;
            }
            if ((locks & WordLock.Light) != 0) (s.key, s.fill, s.rim, s.sun, s.ambient, s.power) = (from.key, from.fill, from.rim, from.sun, from.ambient, from.power);
            if ((locks & WordLock.Air) != 0) (s.orbs, s.orbSize, s.orbPower, s.dust) = (from.orbs, from.orbSize, from.orbPower, from.dust);
            return (JsonUtility.ToJson(s), sky, "" + (s.back == StudioBack.Image && sky.own >= 0 ? (char)('0' + sky.own) : Words.PlaceKeys[(int)s.scene]) + Words.PropKeys[(int)s.prop]);
        }

        private static void Tinge(LabLight l, Tint t, float force) {
            l.hue = t.h;
            // Cor apagada pinta pouco: branco continua branco.
            l.tint = force * Mathf.Clamp01(t.s * 2f);
        }

        /// <summary>Veste um visual já feito. Voltar ao anterior desfaz.</summary>
        internal static void Wear(string look, Skies.Mark sky) {
            Remember();
            Recall(look, sky);
        }
    }
}
