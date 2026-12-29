using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Scene não toca em nada da cena; Neutral é a referência cinza; Sky usa hora e clima; Image usa um céu em imagem.</summary>
    public enum LabMode { Scene, Neutral, Sky, Image }
    public enum Weather { Clear, Cloudy, Rain, Storm, Snow, Fog, Heat }

    /// <summary>Quantidade de partículas e sombras do laboratório.</summary>
    public enum LabQuality { Light, Balanced, High }

    /// <summary>Uma luz da bancada.</summary>
    [Serializable]
    public sealed class LabLight {
        public bool on, shadow;
        public float power, kelvin, around, height, range;
        /// <summary>Cor por cima da temperatura: matiz e força, de 0 a 1.</summary>
        public float hue, tint;
        /// <summary>Metros do avatar até a luz, no chão. A móvel não usa.</summary>
        public float away = Away;
        internal const float Away = 2.2f, Near = 0.5f, Far = 5f;

        private const float Plain = 6500f;

        /// <summary>A cor da luz, com a temperatura e o matiz já juntos e no brilho mais alto: quem diz a força é a força. Escolher uma cor muda os três.</summary>
        internal Color Shade {
            get {
                var c = Raw;
                var top = Mathf.Max(0.0001f, c.maxColorComponent);
                return new Color(c.r / top, c.g / top, c.b / top);
            }
            set {
                var white = Mathf.CorrelatedColorTemperatureToRGB(Plain);
                Color.RGBToHSV(new Color(value.r / white.r, value.g / white.g, value.b / white.b), out hue, out tint, out _);
                kelvin = Plain;
            }
        }

        internal Color Raw => Mathf.CorrelatedColorTemperatureToRGB(kelvin) * Color.HSVToRGB(Mathf.Repeat(hue, 1f), Mathf.Clamp01(tint), 1f);
    }

    /// <summary>Tudo o que define a aparência do laboratório. É isto que as posições A e B guardam.</summary>
    [Serializable]
    public sealed class LabLook {
        public LabMode mode = LabMode.Scene;
        public float hour = 13f;
        /// <summary>A hora segue o relógio do computador.</summary>
        public bool sync;
        public Weather weather = Weather.Clear;
        public float amount = 0.6f, wind = 2f, fog;
        /// <summary>O céu em imagem: giro em graus, força da luz dele e quanto do sol vira luz com sombra.</summary>
        public float skyTurn, skyPower = 1f, skySun = 1f;
        public bool shimmer = true;
        public LabLight key = new LabLight { shadow = true, power = 2f, kelvin = 5600f, around = 35f, height = 2.2f, range = 8f };
        public LabLight fill = new LabLight { power = 0.8f, kelvin = 6500f, around = -50f, height = 1.4f, range = 8f };
        public LabLight rim = new LabLight { power = 2.5f, kelvin = 7500f, around = 165f, height = 2.4f, range = 8f };
        public LabLight lamp = new LabLight { power = 1.5f, kelvin = 4000f, range = 3f };
        public bool useExposure, useContrast, useSaturation, useBloom;
        public float exposure, contrast = 1f, saturation = 1f, bloom = 0.4f;

        internal bool HasLens => useExposure || useContrast || useSaturation || useBloom || Shimmers;
        internal bool Shimmers => mode == LabMode.Sky && weather == Weather.Heat && shimmer;
    }

    /// <summary>Um ajuste com nome, medida e limites. O painel do mapa e o do editor desenham a mesma lista.</summary>
    public sealed class Knob {
        public string name, unit = "", tip;
        public float min, max, normal, step;
        public Func<float> get;
        public Action<float> set;
        /// <summary>Liga e desliga, nos ajustes que têm isso. Null: sempre vale.</summary>
        public Func<bool> on;
        public Action<bool> turn;
        /// <summary>Quando o padrão depende do que está em uso, como a predefinição do estúdio.</summary>
        public Func<float> home;
        public Func<float, string> text;

        public float Part { get => Mathf.InverseLerp(min, max, get()); set => set(Mathf.Lerp(min, max, value)); }
        public string Say(float v) => text != null ? text(v) : v.ToString(step >= 1f ? "0" : step >= 0.1f ? "0.0" : "0.00", CultureInfo.GetCultureInfo("pt-BR")) + (unit == "" ? "" : " " + unit);
        public void Nudge(float way) => set(Mathf.Clamp(Mathf.Round((get() + way * step) / step) * step, min, max));
        public void Reset() => set(home != null ? home() : normal);
        /// <summary>Está fora do padrão.</summary>
        public bool Changed => Mathf.Abs(get() - (home != null ? home() : normal)) > Mathf.Max(1e-4f, step * 0.1f);
    }

    /// <summary>O estado do laboratório. Vale até sair do Play; nada vai para a cena nem para o avatar.</summary>
    public static class Lab {
        public static readonly string[] WeatherNames = { "Céu limpo", "Nublado", "Chuva", "Chuva com trovão", "Neve", "Neblina", "Calor" };
        public static readonly string[] QualityNames = { "Leve", "Equilibrado", "Alto" };
        private static readonly LabLook Normal = new LabLook();
        private static readonly string[] Saved = new string[2];
        private static readonly Skies.Mark[] SavedSky = new Skies.Mark[2];

        public static LabLook Look { get; private set; } = new LabLook();
        /// <summary>Usar a sala do Forge mesmo quando a cena tem chão próprio.</summary>
        public static bool ForceRoom { get; set; }
        public static LabQuality Quality { get; set; } = LabQuality.High;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() {
            Look = new LabLook();
            Saved[0] = Saved[1] = null;
            ForceRoom = false;
            Quality = LabQuality.High;
        }

        /// <summary>Referência neutra: luz branca, sem clima, sem bancada e sem lente.</summary>
        public static void Neutral() {
            if (Studio.Inside) { Studio.Use(Studio.NeutralPreset); return; }
            Look = new LabLook { mode = LabMode.Neutral };
        }
        /// <summary>A iluminação que a cena já tinha.</summary>
        public static void Scene() {
            Outdoors();
            if (Studio.Inside) Look.mode = LabMode.Scene; else Look = new LabLook();
        }

        /// <summary>Quem mexe na hora ou no clima dentro do estúdio quer vê-los no fundo.</summary>
        private static void Outdoors() { if (Studio.Inside) Studio.Look.back = StudioBack.Sky; }

        /// <summary>Este ambiente é o que está à vista agora.</summary>
        public static bool Shows(LabMode mode) => mode == LabMode.Neutral && Studio.Inside ? Studio.Painting && Studio.Using(Studio.NeutralPreset) : !Studio.Painting && Look.mode == mode;

        /// <summary>Desliga os efeitos da lente e guarda os valores deles.</summary>
        public static void ClearLens() => Look.useExposure = Look.useContrast = Look.useSaturation = Look.useBloom = Look.shimmer = false;

        /// <summary>Escolher a hora com a mão sempre sai do relógio do computador.</summary>
        public static void SetHour(float hour) {
            Outdoors();
            Look.mode = LabMode.Sky;
            Look.sync = false;
            Look.hour = Mathf.Clamp(hour, 0f, 23.99f);
        }

        public static void Sync(bool on) {
            if (on) { Look.mode = LabMode.Sky; Outdoors(); }
            Look.sync = on;
        }

        /// <summary>Muda só o clima: a hora continua a mesma.</summary>
        public static void SetWeather(Weather w) {
            Outdoors();
            Look.mode = LabMode.Sky;
            Look.weather = w;
        }

        /// <summary>Troca o ambiente inteiro.</summary>
        internal static void Put(LabLook look) => Look = look;

        /// <summary>Mexer no clima fora dele o traz: sem isso a barra andaria sem mudar nada.</summary>
        private static void Weathered() { if (!Studio.Painting) Look.mode = LabMode.Sky; }

        public static bool Has(int slot) => Studio.Inside ? Studio.Has(slot) : Saved[slot] != null;

        /// <summary>No estúdio, A e B guardam o estúdio.</summary>
        public static void Save(int slot) {
            if (Studio.Inside) { Studio.Save(slot); return; }
            var copy = JsonUtility.FromJson<LabLook>(JsonUtility.ToJson(Look));
            // O relógio andaria depois de guardado e a comparação deixaria de ser a mesma.
            copy.sync = false;
            Saved[slot] = JsonUtility.ToJson(copy);
            SavedSky[slot] = Skies.Now;
        }

        public static void Show(int slot) {
            if (Studio.Inside) Studio.Show(slot);
            else if (Has(slot)) {
                Look = JsonUtility.FromJson<LabLook>(Saved[slot]);
                if (Look.mode == LabMode.Image) Skies.Recall(SavedSky[slot]);
            }
        }

        public static bool Showing(int slot) => Studio.Inside ? Studio.Showing(slot) : Has(slot) && JsonUtility.ToJson(Look) == Saved[slot];

        public static string HourText(float h) => $"{(int)h:00}:{(int)(h * 60f) % 60:00}";

        /// <summary>O ambiente ativo, em uma linha.</summary>
        public static string Describe() {
            if (Studio.Painting) return Studio.Describe();
            if (Look.mode == LabMode.Scene) return "Luz da cena, sem mudanças";
            if (Look.mode == LabMode.Neutral) return "Estúdio neutro";
            if (Look.mode == LabMode.Image) return "Céu: " + (Skies.Name ?? "nenhum");
            return HourText(Look.hour) + (Look.sync ? " (relógio do PC)" : "") + " · " + WeatherNames[(int)Look.weather];
        }

        // Os ajustes leem Look na hora: trocar de A para B troca o objeto inteiro.
        public static readonly Knob[] Sky = {
            new Knob { name = "Hora", max = 23.99f, normal = Normal.hour, step = 0.25f, get = () => Look.hour, set = SetHour, text = HourText, tip = "Move o sol e a lua. Mexer aqui sai do relógio do PC" },
            new Knob { name = "Intensidade do clima", unit = "%", max = 100f, normal = Normal.amount * 100f, step = 5f, get = () => Look.amount * 100f, set = v => { Look.amount = v / 100f; Weathered(); }, tip = "Quanto há de nuvens, gotas, flocos ou neblina" },
            new Knob { name = "Vento", unit = "m/s", max = 15f, normal = Normal.wind, step = 0.5f, get = () => Look.wind, set = v => { Look.wind = v; Weathered(); }, tip = "Só inclina a chuva, a neve e as nuvens. Nenhuma força age no avatar" },
            new Knob { name = "Neblina extra", unit = "%", max = 100f, step = 5f, get = () => (Studio.Painting ? Studio.Look.fog : Look.fog) * 100f, set = v => {
                if (Studio.Painting) { Studio.Look.fog = v / 100f; return; }
                Look.fog = v / 100f;
                if (Look.mode == LabMode.Scene) Look.mode = LabMode.Sky;
            }, tip = "Esconde o que está longe. Soma à do clima" }
        };

        /// <summary>No lugar dos ajustes de hora e clima, enquanto o céu é uma imagem.</summary>
        public static readonly Knob[] Image = {
            new Knob { name = "Giro do céu", unit = "°", min = -180f, max = 180f, step = 5f, get = () => Look.skyTurn, set = v => Look.skyTurn = v, tip = "Vira a imagem e a luz dela em volta do mapa" },
            new Knob { name = "Força do céu", unit = "%", min = 10f, max = 300f, normal = 100f, step = 5f, get = () => Look.skyPower * 100f, set = v => Look.skyPower = v / 100f, tip = "Clareia ou escurece o céu e tudo o que ele ilumina" },
            new Knob { name = "Luz do sol dele", unit = "%", max = 200f, normal = 100f, step = 5f, get = () => Look.skySun * 100f, set = v => Look.skySun = v / 100f, tip = "A parte mais clara da imagem vira uma luz com sombra. Num céu nublado não há nenhuma" },
            new Knob { name = "Neblina extra", unit = "%", max = 100f, step = 5f, get = () => Look.fog * 100f, set = v => Look.fog = v / 100f, tip = "Esconde aos poucos o que está longe" }
        };

        public static readonly Knob[] Lens = {
            new Knob { name = "Exposição", unit = "EV", min = -3f, max = 3f, step = 0.1f, get = () => Look.exposure, set = v => { Look.exposure = v; Look.useExposure = true; }, on = () => Look.useExposure, turn = v => Look.useExposure = v, tip = "Clareia ou escurece a tela inteira" },
            new Knob { name = "Contraste", unit = "%", min = 50f, max = 150f, normal = 100f, step = 1f, get = () => Look.contrast * 100f, set = v => { Look.contrast = v / 100f; Look.useContrast = true; }, on = () => Look.useContrast, turn = v => Look.useContrast = v, tip = "Separa mais o claro do escuro" },
            new Knob { name = "Saturação", unit = "%", max = 200f, normal = 100f, step = 5f, get = () => Look.saturation * 100f, set = v => { Look.saturation = v / 100f; Look.useSaturation = true; }, on = () => Look.useSaturation, turn = v => Look.useSaturation = v, tip = "Cores mais vivas; em 0% fica preto e branco" },
            new Knob { name = "Bloom", unit = "%", max = 200f, normal = 40f, step = 5f, get = () => Look.bloom * 100f, set = v => { Look.bloom = v / 100f; Look.useBloom = true; }, on = () => Look.useBloom, turn = v => Look.useBloom = v, tip = "Brilho em volta do que passa do branco, como a emissão" }
        };

        public static readonly string[] LightNames = { "Principal", "Preenchimento", "Recorte", "Luz móvel" };
        public static readonly Knob[][] Lights = { Bench(0), Bench(1), Bench(2), Bench(3, true) };
        /// <summary>O estúdio tem as luzes dele: mexer lá dentro não muda as do mapa.</summary>
        public static LabLight Light(int i) => Studio.Inside ? Studio.Look.Light(i) : Of(Look, i);
        private static LabLight Of(LabLook Look, int i) => i == 0 ? Look.key : i == 1 ? Look.fill : i == 2 ? Look.rim : Look.lamp;

        private static Knob[] Bench(int index, bool loose = false) {
            var n = Of(Normal, index);
            LabLight L() => Light(index);
            var all = new List<Knob> {
                new Knob { name = "Intensidade", max = 8f, normal = n.power, step = 0.1f, get = () => L().power, set = v => L().power = v, tip = "Quanto esta luz clareia o avatar" },
                new Knob { name = "Temperatura", unit = "K", min = 1500f, max = 12000f, normal = n.kelvin, step = 100f, get = () => L().kelvin, set = v => L().kelvin = v, tip = "Baixa é quente e laranja; alta é fria e azul" },
                new Knob { name = "Alcance", unit = "m", min = 0.5f, max = 15f, normal = n.range, step = 0.1f, get = () => L().range, set = v => L().range = v, tip = "Até onde a luz chega antes de sumir" }
            };
            // A móvel fica onde é solta: direção e altura são a mão do usuário.
            if (!loose) {
                all.Add(new Knob { name = "Direção", unit = "°", min = -180f, max = 180f, normal = n.around, step = 5f, get = () => L().around, set = v => L().around = v, tip = "0 é de frente para o estúdio; 180 é por trás" });
                all.Add(new Knob { name = "Altura", unit = "m", min = 0.1f, max = 4f, normal = n.height, step = 0.1f, get = () => L().height, set = v => L().height = v, tip = "Alta marca a sombra embaixo; baixa ilumina de baixo para cima" });
            }
            all.Add(new Knob { name = "Cor", unit = "°", max = 360f, step = 5f, get = () => L().hue * 360f, set = v => { L().hue = v / 360f; if (L().tint <= 0f) L().tint = 0.7f; }, tip = "0 vermelho, 120 verde, 240 azul" });
            all.Add(new Knob { name = "Força da cor", unit = "%", max = 100f, step = 5f, get = () => L().tint * 100f, set = v => L().tint = v / 100f, tip = "Em 0% vale só a temperatura" });
            var part = new Func<LabLight, float>[] { l => l.power, l => l.kelvin, l => l.range, l => l.around, l => l.height };
            var painted = all.Count;
            // No fim: o painel do estúdio pega as outras pela posição na lista.
            if (!loose) all.Add(new Knob { name = "Distância", unit = "m", min = LabLight.Near, max = LabLight.Far, normal = LabLight.Away, step = 0.1f, get = () => L().away, set = v => L().away = v, tip = "Perto é forte e macia; longe é fraca e igual no corpo todo" });
            for (var i = 0; i < all.Count; i++) {
                var k = all[i];
                // Na luz móvel, depois do alcance já vêm as duas de cor.
                var from = i == painted ? l => l.away : i >= painted - 2 ? i == painted - 2 ? (Func<LabLight, float>)(l => l.hue * 360f) : l => l.tint * 100f : part[i];
                k.home = () => Studio.Inside && !loose ? from(Studio.Base.Light(index)) : k.normal;
            }
            return all.ToArray();
        }
    }
}
