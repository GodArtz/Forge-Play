using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Combinações prontas de céu, clima e luz: um clique troca os três.</summary>
    internal static class LabMixes {
        internal sealed class Mix {
            public string name, note;
            /// <summary>O céu em imagem, ou -1 para hora e clima.</summary>
            public int sky = -1;
            public Action<LabLook> set;
        }

        private static void Lamp(LabLight l, float power, float kelvin, float around, float height, float hue = 0f, float tint = 0f, float away = 2.2f) {
            l.on = true;
            l.power = power;
            l.kelvin = kelvin;
            l.around = around;
            l.height = height;
            l.hue = hue;
            l.tint = tint;
            l.away = away;
        }

        public static readonly Mix[] All = {
            new Mix { name = "Dia de sol", note = "Céu azul e luz natural", set = l => l.hour = 11f },
            new Mix { name = "Fim de tarde", note = "Sol baixo e contorno dourado", set = l => { l.hour = 17.2f; l.amount = 0.8f; Lamp(l.rim, 3f, 2600f, 165f, 1.8f); } },
            new Mix { name = "Amanhecer", note = "Rosa e lilás, luz macia", sky = 2, set = l => Lamp(l.fill, 0.7f, 5000f, -45f, 1.5f, 0.93f, 0.35f) },
            new Mix { name = "Noite de lua", note = "Azul frio e estrelas", sky = 4, set = l => { Lamp(l.key, 0.9f, 7500f, 40f, 2.2f); Lamp(l.rim, 2.2f, 9000f, 170f, 2.3f, 0.6f, 0.4f); } },
            new Mix { name = "Chuva neon", note = "Noite molhada, magenta e ciano", set = l => { l.hour = 21f; l.weather = Weather.Rain; l.amount = 0.6f; Lamp(l.key, 2.6f, 6500f, 60f, 1.8f, 0.88f, 0.8f); Lamp(l.rim, 3.2f, 6500f, -120f, 2f, 0.51f, 0.85f); } },
            new Mix { name = "Tempestade", note = "Raios, vento e luz dura", set = l => { l.hour = 17f; l.weather = Weather.Storm; l.amount = 0.8f; l.wind = 9f; Lamp(l.rim, 3f, 9500f, 160f, 2.4f); } },
            new Mix { name = "Neve calma", note = "Flocos lentos e luz clara", set = l => { l.hour = 14f; l.weather = Weather.Snow; l.amount = 0.6f; l.wind = 1f; Lamp(l.fill, 0.5f, 7500f, -30f, 1.6f); } },
            new Mix { name = "Mistério", note = "Neblina com luz por trás", set = l => { l.hour = 17.4f; l.weather = Weather.Fog; l.amount = 0.35f; Lamp(l.rim, 5f, 8500f, 175f, 2f, 0.55f, 0.35f); Lamp(l.key, 0.6f, 5000f, 50f, 1.8f); } },
            new Mix { name = "Deserto", note = "Calor forte e ar tremendo", set = l => { l.hour = 15f; l.weather = Weather.Heat; l.amount = 0.8f; } },
            new Mix { name = "Retrato", note = "Três luzes de estúdio de fotos", sky = 6, set = l => { Lamp(l.key, 2f, 5600f, 38f, 2.1f); Lamp(l.fill, 0.8f, 6500f, -50f, 1.5f); Lamp(l.rim, 2.6f, 7200f, 165f, 2.4f); } },
            new Mix { name = "Neon", note = "Escuro com brilho nas bordas", sky = 7, set = l => { Lamp(l.key, 1.8f, 6500f, 65f, 1.7f, 0.87f, 0.85f); Lamp(l.fill, 1.4f, 6500f, -65f, 1.7f, 0.52f, 0.85f); Lamp(l.rim, 3f, 6500f, 180f, 2.2f, 0.73f, 0.8f); l.useBloom = true; l.bloom = 0.6f; } },
            new Mix { name = "Palco", note = "Um foco no avatar, o resto escuro", set = l => { l.hour = 0f; l.amount = 0f; Lamp(l.key, 5f, 4800f, 20f, 3.4f); Lamp(l.rim, 4f, 6500f, 165f, 3.2f, 0.98f, 0.75f); } }
        };

        internal static LabLook Make(int i) {
            var l = new LabLook { mode = All[i].sky < 0 ? LabMode.Sky : LabMode.Image };
            All[i].set(l);
            return l;
        }

        public static void Use(int i) {
            LabPast.Mixed(i);
            var next = Make(i);
            if (Studio.Inside) {
                // O mapa lá fora fica como estava: aqui só mudam o fundo e as luzes do estúdio, e a hora quando o fundo é ela.
                Studio.Look.key = next.key;
                Studio.Look.fill = next.fill;
                Studio.Look.rim = next.rim;
                if (All[i].sky < 0) {
                    next.lamp = Lab.Look.lamp;
                    next.key = Lab.Look.key;
                    next.fill = Lab.Look.fill;
                    next.rim = Lab.Look.rim;
                    Lab.Put(next);
                    Studio.Look.back = StudioBack.Sky;
                }
            }
            else {
                next.lamp = Lab.Look.lamp;
                Lab.Put(next);
            }
            if (All[i].sky >= 0) Skies.Use(All[i].sky);
            PlaySession.Current?.Walk?.Tell("Combinação: " + All[i].name);
        }
    }
}
