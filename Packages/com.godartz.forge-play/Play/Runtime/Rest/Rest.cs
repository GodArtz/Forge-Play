using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    internal enum RestRain { Drizzle, Calm, Heavy }
    internal enum RestThunder { None, Far, Near }

    /// <summary>Os sons que têm barra própria.</summary>
    internal enum RestSound { Rain, Drops, Wind, Thunder, Place, Home }

    /// <summary>Uma mistura pronta: o volume de cada som, a chuva e o trovão que combinam com ela.</summary>
    internal sealed class RestMix {
        public string name, hint;
        public RestRain rain;
        public RestThunder thunder;
        public float[] mix;
    }

    /// <summary>As escolhas do quarto. Ficam salvas neste computador.</summary>
    [Serializable]
    internal sealed class RestLook {
        public RestRain rain = RestRain.Calm;
        public RestThunder thunder = RestThunder.Far;
        public float volume = 0.7f, light = 0.6f;
        public bool lamps = true, fairy = true, screen;
        /// <summary>A lua do chão e as luzes da mureta.</summary>
        public bool living = true, porch = true;
        /// <summary>O volume de cada som, na ordem de RestSound, e o último que a pessoa ajeitou na mão.</summary>
        public float[] mix = { 0.8f, 0.6f, 0.4f, 0.7f, 0.5f, 0.8f }, mine;
        /// <summary>No fim do tempo a chuva também se cala.</summary>
        public bool hush;
        /// <summary>Quanto o lugar está escurecido.</summary>
        public float dark;
        /// <summary>A tela do player aberta.</summary>
        public bool tele;
        public RestTone image;
        /// <summary>Escurece sozinho quando alguém se deita e fica quieto.</summary>
        public bool dusk;
        /// <summary>O Modo dormir: tudo mais escuro, quente e quieto, e a força dele. Não se lembra dele ligado: ninguém começa no escuro sem querer.</summary>
        [NonSerialized] public bool sleep;
        public float sleepy = 0.5f;
        /// <summary>A vista borrada atrás dos vidros, e quanto.</summary>
        public bool glass = true;
        public float blur = 0.25f;
        /// <summary>Cadeiras e camas atendem à mira. Desligado, os modelos ficam e o clique não senta ninguém.</summary>
        public bool seats = true;
        /// <summary>A cama deixa deitar. Vem desligado.</summary>
        public bool lying;
        /// <summary>Quem mora perto das camas fica em cena. Desligado, some: há quem se assuste com um vulto ao acordar.</summary>
        public bool folk = true;
        /// <summary>A cor, o brilho e a vibe, num número só. Zero é o quarto original.</summary>
        public int paint;
    }

    /// <summary>O quarto agora: o que está ligado, quanto falta para apagar e quanto de cada coisa ainda se vê e se ouve.</summary>
    internal static class Rest {
        // O registro de antes, com nove quartos, só é lido: o volume, a chuva e as luzes de lá valem aqui.
        private const string Key = "GodArtz.Forge.Play.Room", Before = "GodArtz.Forge.Play.Rest";
        public static readonly string[] RainNames = { "Garoa", "Calma", "Forte" }, ThunderNames = { "Sem", "Longe", "Perto" };
        /// <summary>O quarto do Forge Play, como ele aparece na escolha.</summary>
        public static readonly RestWorld World = new RestWorld { name = "Cúpula das Estrelas", title = "CÚPULA DAS ESTRELAS", note = "O céu que se abre", light = new Color(0.55f, 0.65f, 1f), hello = "A porta em arco dá para a passarela: mirante, telescópio grande e o ninho da lua, com outra cama. O telescópio de dentro abre as nuvens" };
        /// <summary>Acha a imagem de um lugar pelo nome. O editor preenche.</summary>
        public static Func<string, Texture2D> Picture;
        public static readonly string[] SoundNames = { "Chuva", "No vidro", "Vento", "Trovão", "Noite", "Estrelas" };
        public static readonly RestMix[] Mixes = {
            new RestMix { name = "Dormir", hint = "Tudo baixo e macio, com trovão raro", rain = RestRain.Calm, thunder = RestThunder.Far, mix = new[] { 0.65f, 0.35f, 0.25f, 0.3f, 0.15f, 0.4f } },
            new RestMix { name = "Só chuva", hint = "A chuva e as gotas, mais nada", rain = RestRain.Calm, thunder = RestThunder.None, mix = new[] { 0.9f, 0.65f, 0f, 0f, 0f, 0f } },
            new RestMix { name = "Tempestade", hint = "Chuva forte, vento e trovão perto", rain = RestRain.Heavy, thunder = RestThunder.Near, mix = new[] { 1f, 0.8f, 0.85f, 0.95f, 0.2f, 0.5f } },
            new RestMix { name = "Noite", hint = "Garoa, e a noite na frente", rain = RestRain.Drizzle, thunder = RestThunder.None, mix = new[] { 0.35f, 0.25f, 0.25f, 0f, 0.95f, 0.4f } }
        };
        public static readonly int[] Times = { 15, 30, 60 };

        private static RestLook _look;
        public static RestLook Look => _look ??= Load();

        /// <summary>A luz ambiente do quarto: de cima, dos lados e de baixo.</summary>
        public static Color Up, Side, Down;
        /// <summary>A pessoa está num quarto.</summary>
        public static bool Inside { get; internal set; }
        /// <summary>Minutos até apagar, ou zero.</summary>
        public static int Minutes { get; private set; }
        /// <summary>O tempo acabou: tudo apagado até alguém acender.</summary>
        public static bool Asleep { get; private set; }
        /// <summary>Do começo, 0, ao fim, 1, do tempo de apagar.</summary>
        public static float Part { get; private set; }
        private static float _passed;

        /// <summary>A lente do quarto: só o brilho em volta das luzes.</summary>
        public static readonly LabLook Lens = new LabLook { useBloom = true, bloom = 0.35f };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Restart() {
            _look = null;
            Inside = false;
            Sleep = 0f;
            Wake();
        }

        private static RestLook Load() {
            var look = new RestLook();
            var said = PlayerPrefs.GetString(Key, PlayerPrefs.GetString(Before, ""));
            if (said != "") try { JsonUtility.FromJsonOverwrite(said, look); } catch (ArgumentException) { }
            // Um registro antigo tinha mais sons; os que ficaram estão no começo.
            float[] Fit(float[] all) { if (all == null || all.Length < SoundNames.Length) return null; Array.Resize(ref all, SoundNames.Length); return all; }
            look.mix = Fit(look.mix) ?? new RestLook().mix;
            look.mine = Fit(look.mine);
            if (!said.Contains("\"image\"") || look.image == null) look.image = RestTone.Home.Copy();
            return look;
        }

        /// <summary>Uma barra mexida na mão vira a mistura da pessoa.</summary>
        public static void Turn(RestSound s, float to) => Set(l => {
            l.mix[(int)s] = Mathf.Clamp01(to);
            l.mine = (float[])l.mix.Clone();
        });

        public static void Use(RestMix m) => Set(l => {
            l.mix = (float[])m.mix.Clone();
            l.rain = m.rain;
            l.thunder = m.thunder;
        });

        public static void UseMine() => Set(l => { if (l.mine != null) l.mix = (float[])l.mine.Clone(); });

        public static bool Same(float[] a, float[] b) {
            if (a == null || b == null) return false;
            for (var i = 0; i < a.Length; i++) if (Mathf.Abs(a[i] - b[i]) > 0.004f) return false;
            return true;
        }

        public static void Save() => PlayerPrefs.SetString(Key, JsonUtility.ToJson(Look));

        /// <summary>Muda uma escolha. Mexer numa luz depois de tudo apagado acende de novo.</summary>
        public static void Set(Action<RestLook> change, bool light = false) {
            change(Look);
            if (light && Asleep) Wake();
            Save();
        }

        /// <summary>Começa a apagar aos poucos. O mesmo tempo outra vez desiste.</summary>
        public static void Fade(int minutes) {
            var stop = Minutes == minutes;
            Wake();
            if (!stop) Minutes = minutes;
        }

        public static void Wake() {
            Minutes = 0;
            Part = _passed = 0f;
            Asleep = false;
        }

        /// <summary>A imagem do quarto.</summary>
        public static RestTone Tone => Look.image;
        public static void Use(RestTone t) => Set(l => l.image = t.Copy());

        /// <summary>A cor, o brilho e a vibe do quarto.</summary>
        public static RoomStyle Style => RoomStyle.Of(Look.paint);
        internal delegate void Restyle(ref RoomStyle s);
        public static void Dress(Restyle change) {
            var s = Style;
            change(ref s);
            Look.paint = s.Pack();
            Save();
        }

        /// <summary>O quanto o lugar está escurecido agora, já macio. O quarto escreve aqui a cada quadro.</summary>
        public static float Night { get; internal set; }
        /// <summary>A cor da névoa do filtro, tirada da luz do lugar.</summary>
        public static Color Haze { get; internal set; }

        /// <summary>O quanto o Modo dormir pesa agora, já macio: zero é desligado.</summary>
        public static float Sleep { get; internal set; }
        /// <summary>Quanto da imagem ainda passa no Modo dormir, com a vista de fora junto.</summary>
        public static float Veil => Inside ? Mathf.Pow(2f, -2.2f * Sleep) : 1f;
        // A chuva embala; o trovão quase some. As barras da pessoa ficam onde estão.
        private static readonly float[] Lull = { 0.85f, 0.6f, 0.6f, 0.2f, 0.35f, 0.75f };
        public static float Quiet(RestSound s) => Mathf.Lerp(1f, Lull[(int)s], Mathf.Clamp01(Sleep * 2f));

        // Na barra de escurecer as luzes também saem em ordem: a sala, a varanda, os abajures e as luzinhas.
        private static float Dim(float from, float to, float rest = 0f) => 1f - (1f - rest) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, Night));
        public static float LivingNight => Dim(0f, 0.35f);
        public static float PorchNight => Dim(0.15f, 0.55f);
        public static float LampNight => Dim(0.30f, 0.85f);
        public static float FairyNight => Dim(0.55f, 1f, 0.12f);
        public static float ScreenNight => Dim(0f, 1f, 0.35f);

        internal static void Tick(float dt) {
            if (Minutes == 0) return;
            _passed += dt;
            Part = Mathf.Clamp01(_passed / (Minutes * 60f));
            if (Part < 1f) return;
            Minutes = 0;
            Asleep = true;
        }

        // Cada coisa se despede na sua hora: primeiro a tela e as luzinhas e depois as luas.
        private static float Left(float from, float to) => Asleep ? 0f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, Part));
        public static float ScreenLeft => Left(0f, 0.6f);
        public static float FairyLeft => Left(0.1f, 0.75f);
        public static float LampLeft => Left(0f, 0.92f);
        public static float RainLeft => Look.hush ? Left(0.55f, 1f) : Mathf.Lerp(0.6f, 1f, Left(0.4f, 1f));
        /// <summary>Um trovão alto acordaria quem já dormiu.</summary>
        public static float ThunderLeft => Left(0.2f, 0.95f);

        /// <summary>Quanto do som do player ainda se ouve. Fora do quarto, sempre todo.</summary>
        public static float MediaLeft => Inside ? ScreenLeft : 1f;

        public static string Say() {
            if (Asleep) return "Apagado. Boa noite";
            if (Minutes == 0) return "Chuva lá fora";
            var left = Mathf.Max(0f, Minutes * 60f * (1f - Part));
            return left >= 60f ? $"Apaga em {Mathf.CeilToInt(left / 60f)} min" : $"Apaga em {Mathf.CeilToInt(left)} s";
        }
    }
}
