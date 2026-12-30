using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Um adesivo de rosto: onde ele mora, em distâncias entre os olhos, e o tamanho em centésimos dela.</summary>
    internal sealed class ThumbFaces {
        public string name, note;
        /// <summary>A prateleira: bochechas, olhos, humor e enfeites.</summary>
        public int shelf;
        public ThumbWay way;
        /// <summary>De onde a altura conta: 0 dos olhos, 1 em partes do caminho até a boca, 2 do alto da cabeça.</summary>
        public int from;
        public float u, v, deep, turn, wide, tall;
        /// <summary>Um de cada lado, espelhados.</summary>
        public bool pair;
        public Color a, b;

        public static readonly (string name, string note)[] Shelves = {
            ("Bochechas", "Blush, sardas e bolinhas"), ("Olhos", "Lágrimas, brilho e olhos de desenho"), ("Humor", "Suor, raiva, susto e outros sinais em volta da cabeça"), ("Enfeites", "Orelhas, bigodes, óculos e outros")
        };

        private static Color C(int rgb) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);

        private static ThumbFaces Cheek(string name, string note, float wide, float tall, int a, int b, float u = 0.74f, float v = 0.62f) => new ThumbFaces { name = name, note = note, shelf = 0, from = 1, u = u, v = v, wide = wide, tall = tall, pair = u > 0f, a = C(a), b = C(b) };
        private static ThumbFaces Eye(string name, string note, float wide, float tall, int a, int b, float u = 0.5f, float v = 0f) => new ThumbFaces { name = name, note = note, shelf = 1, u = u, v = v, wide = wide, tall = tall, pair = true, a = C(a), b = C(b) };
        private static ThumbFaces Mood(string name, string note, float u, float v, float wide, float tall, int a, int b, ThumbWay way = ThumbWay.Beside, float deep = 0.5f, bool pair = false, int from = 0, float turn = 0f) =>
            new ThumbFaces { name = name, note = note, shelf = 2, way = way, from = from, u = u, v = v, deep = deep, wide = wide, tall = tall, pair = pair, turn = turn, a = C(a), b = C(b) };
        private static ThumbFaces Wear(string name, string note, ThumbWay way, int from, float u, float v, float wide, float tall, int a, int b, bool pair = false, float turn = 0f, float deep = 1f) =>
            new ThumbFaces { name = name, note = note, shelf = 3, way = way, from = from, u = u, v = v, deep = deep, wide = wide, tall = tall, pair = pair, turn = turn, a = C(a), b = C(b) };

        // A ordem é a que fica guardada: um adesivo novo entra no fim.
        public static readonly ThumbFaces[] All = {
            Cheek("Blush macio", "Corado suave", 92f, 62f, 0xFF5F7E, 0xFFFFFF),
            Cheek("Blush riscado", "Corado com três riscos", 88f, 56f, 0xFF7088, 0xD8344F),
            Cheek("Blush coração", "Corado em forma de coração", 76f, 68f, 0xFF5C8A, 0xFFFFFF),
            Cheek("Blush no nariz", "Uma faixa de bochecha a bochecha", 250f, 66f, 0xFF6478, 0xD8344F, 0f, 0.5f),
            Cheek("Sardas", "Pontinhos nas bochechas", 78f, 40f, 0x9A4B2B, 0xFFFFFF, 0.66f, 0.5f),
            Cheek("Bolinhas rosa", "Duas bolinhas de boneca", 52f, 52f, 0xFF7FA0, 0xFFFFFF, 0.8f, 0.7f),
            Eye("Lágrima", "Uma gota em cada olho", 26f, 44f, 0x6FC8FF, 0xFFFFFF, 0.56f, 0.46f),
            Eye("Choro", "Lágrimas correndo", 44f, 130f, 0x7CCBFF, 0xFFFFFF, 0.55f, 0.86f),
            Eye("Brilho no olhar", "Estrelinhas de luz nos olhos", 52f, 52f, 0xFFFFFF, 0xFFF3B0, 0.5f, -0.04f),
            Eye("Olhos de coração", "Apaixonado", 78f, 72f, 0xFF2F62, 0x9C0F35),
            Eye("Olhos de estrela", "Encantado", 84f, 84f, 0xFFD33D, 0xC07A00),
            Eye("Olhos em espiral", "Tonto", 78f, 78f, 0x22222A, 0xFFFFFF),
            Eye("Olhos em X", "Nocauteado", 66f, 66f, 0x22222A, 0xFFFFFF),
            Mood("Gota de suor", "Sem graça", 1.55f, -0.95f, 56f, 88f, 0x8FD8FF, 0x2F7FC0, turn: 8f),
            Mood("Veia de raiva", "Bravo", 1.05f, -1.35f, 78f, 78f, 0xF02C36, 0xFFFFFF, turn: 10f),
            Mood("Sombra na testa", "Assustado ou decepcionado", 0f, -0.72f, 210f, 96f, 0x2A2F6B, 0x1B1E45, ThumbWay.Skin),
            Mood("Exclamação", "Surpresa", 1.75f, -1.5f, 50f, 110f, 0xFFD02E, 0x22222A, turn: 14f),
            Mood("Interrogação", "Dúvida", 1.75f, -1.45f, 76f, 112f, 0x5FB4FF, 0x22222A, turn: 12f),
            Mood("Zzz", "Com sono", 1.75f, -1.55f, 140f, 140f, 0x9FC4FF, 0x22222A),
            Mood("Corações subindo", "Carinho em volta da cabeça", 1.8f, -1.3f, 140f, 160f, 0xFF4F86, 0xFFB3CB),
            Mood("Estrelas girando", "Zonzo, em volta da cabeça", 0f, -0.12f, 250f, 78f, 0xFFD445, 0xFFFFFF, ThumbWay.Head, 1f, false, 2),
            Mood("Bufando", "Fumacinha dos dois lados", 1.85f, -0.2f, 90f, 66f, 0xFFFFFF, 0xB9C2D0, pair: true),
            Mood("Riscos de susto", "Três riscos ao lado da cabeça", 1.5f, -1.35f, 96f, 96f, 0xFFFFFF, 0x22222A, pair: true),
            Wear("Bigodes", "Três fios de cada lado", ThumbWay.Skin, 1, 0.98f, 0.78f, 92f, 58f, 0x22222A, 0xFFFFFF, true),
            Wear("Focinho", "Nariz e boca de gatinho", ThumbWay.Skin, 1, 0f, 0.82f, 58f, 44f, 0xE86A86, 0x3A2A30),
            Wear("Orelhas de gato", "Em cima da cabeça", ThumbWay.Head, 2, 0f, -0.18f, 260f, 118f, 0x2B2B33, 0xFF9DB8),
            Wear("Orelhas de coelho", "Compridas, em cima da cabeça", ThumbWay.Head, 2, 0f, -0.95f, 190f, 240f, 0xFFFFFF, 0xFFB3C7),
            Wear("Chifrinhos", "Dois, pequenos", ThumbWay.Head, 2, 0f, -0.1f, 210f, 84f, 0xD6202E, 0x7C0C18),
            Wear("Auréola", "Flutua acima da cabeça", ThumbWay.Head, 2, 0f, -0.6f, 190f, 54f, 0xFFDC5E, 0xFFFBE0),
            Wear("Curativo", "No nariz. Arraste para outro lugar", ThumbWay.Skin, 1, 0f, 0.45f, 86f, 32f, 0xF2C39B, 0xD79A6C, false, -8f),
            Wear("Brilhinhos", "Glitter nas bochechas", ThumbWay.Skin, 1, 0.78f, 0.5f, 86f, 62f, 0xFFFFFF, 0xFFE27A, true),
            Wear("Beijo", "Marca de batom na bochecha", ThumbWay.Skin, 1, 0.78f, 0.66f, 62f, 42f, 0xE01E4B, 0xFFFFFF, false, -16f),
            Wear("Óculos escuros", "Na frente dos olhos", ThumbWay.Skin, 0, 0f, 0.02f, 196f, 70f, 0x16161B, 0xFFFFFF),
            Wear("Óculos redondos", "Só o aro", ThumbWay.Skin, 0, 0f, 0.04f, 200f, 92f, 0x2A2A31, 0xBFE4FF),
            Wear("Óculos de coração", "Lentes em coração", ThumbWay.Skin, 0, 0f, 0.04f, 208f, 92f, 0xF0457E, 0x9C0F45),
            Wear("Borboleta", "Pousada no cabelo", ThumbWay.Head, 2, 0.85f, 0.45f, 96f, 80f, 0x6EA8FF, 0x22305C, false, 14f),
            Wear("Flor no cabelo", "De um lado da cabeça", ThumbWay.Head, 2, 0.95f, 0.75f, 84f, 84f, 0xFF7FAE, 0xFFD445)
        };

        public static readonly string[] Names = All.Select(f => f.name).ToArray();
        public static ThumbFaces Of(int style) => All[Mathf.Clamp(style, 0, All.Length - 1)];
    }
}
