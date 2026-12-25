using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Um jeito pronto para as luzes de um quarto.</summary>
    internal sealed class RestVibe {
        public string name, hint;
        /// <summary>A cor que se soma às luzes, a força delas e o quanto elas respiram.</summary>
        public Color cast = Color.white;
        public float bright = 1f, breath = 1f;
        /// <summary>A cor passeia: a força dela quando ninguém escolheu uma, onde fica, o quanto anda para cada lado e em quantos segundos.</summary>
        public float tint, hue, drift, seconds = 40f;

        public static readonly RestVibe[] All = {
            new RestVibe { name = "Original", hint = "As luzes como o quarto foi feito" },
            new RestVibe { name = "Aconchego", hint = "Luz dourada e baixa, que respira devagar", cast = new Color(1f, 0.78f, 0.52f), bright = 0.82f, breath = 1.8f },
            new RestVibe { name = "Luar", hint = "Azul, fria e quieta", cast = new Color(0.55f, 0.72f, 1f), bright = 0.75f, breath = 0.6f },
            new RestVibe { name = "Sonho", hint = "Rosa e lilás que trocam bem devagar", tint = 0.55f, hue = 0.86f, drift = 0.09f, seconds = 36f },
            new RestVibe { name = "Festa", hint = "Todas as cores, uma volta a cada 24 segundos. Não pisca", tint = 0.8f, drift = 0.5f, seconds = 24f, bright = 1.12f },
            new RestVibe { name = "Foco", hint = "Branca, clara e parada", cast = new Color(0.94f, 1f, 1.16f), bright = 1.25f, breath = 0f }
        };
    }

    /// <summary>A cor, o brilho e a vibe de um quarto. Cabe inteiro num número.</summary>
    internal struct RoomStyle : IEquatable<RoomStyle> {
        public const float Dimmest = 0.3f, Brightest = 1.7f;
        private const int Even = 50;
        /// <summary>A cor, de 0 a 1 em volta do círculo, e o quanto dela entra na luz.</summary>
        public float hue, tint, bright;
        public int vibe;
        /// <summary>A cor pinta também os móveis, as paredes e a vista, e não só as luzes.</summary>
        public bool all;

        public static readonly RoomStyle Normal = new RoomStyle { bright = 1f };
        public RestVibe Vibe => RestVibe.All[vibe];

        /// <summary>Zero é o quarto original.</summary>
        public int Pack() => Mathf.RoundToInt(Mathf.Repeat(hue, 1f) * 255f) | Mathf.RoundToInt(Mathf.Clamp01(tint) * 100f) << 8
            | (Mathf.RoundToInt(Mathf.Clamp(bright, Dimmest, Brightest) * Even) ^ Even) << 15 | Mathf.Clamp(vibe, 0, RestVibe.All.Length - 1) << 22 | (all ? 1 << 26 : 0);

        /// <summary>Um número estragado vira o quarto mais parecido, nunca um erro.</summary>
        public static RoomStyle Of(int data) => new RoomStyle {
            hue = (data & 255) / 255f, tint = Mathf.Min(100, data >> 8 & 127) / 100f,
            bright = Mathf.Clamp(((data >> 15 & 127) ^ Even) / (float)Even, Dimmest, Brightest), vibe = Mathf.Clamp(data >> 22 & 15, 0, RestVibe.All.Length - 1), all = (data >> 26 & 1) == 1
        };

        public bool Equals(RoomStyle o) => Pack() == o.Pack();
    }
}
