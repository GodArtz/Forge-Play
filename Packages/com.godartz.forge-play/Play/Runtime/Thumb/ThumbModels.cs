using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Thumbnails prontas do Forge. O nome vem do avatar, e os selos, do que foi achado nele.</summary>
    internal static class ThumbModels {
        private static readonly Color White = Color.white, Black = new Color(0.04f, 0.04f, 0.05f), Red = new Color(0.9f, 0.16f, 0.17f), Gold = new Color(1f, 0.8f, 0.2f),
            Cyan = new Color(0.15f, 0.9f, 0.95f), Pink = new Color(1f, 0.4f, 0.7f), Pale = new Color(1f, 0.86f, 0.93f), Violet = new Color(0.55f, 0.28f, 0.95f), Navy = new Color(0.05f, 0.06f, 0.16f);

        private static ThumbPiece P(ThumbKind kind, int style, float x, float y, Color a, Color b, float size = 1f, float turn = 0f, float wide = 1f, float tall = 1f, float alpha = 1f) =>
            new ThumbPiece { kind = kind, style = style, x = x, y = y, a = a, b = b, size = size, turn = turn, wide = wide, tall = tall, alpha = alpha };

        private static ThumbPiece Name(int font, float x, float y, float size, Color a, Color rim, float edge = 0.5f, float shade = 0.5f, float turn = 0f) =>
            new ThumbPiece { kind = ThumbKind.Text, id = "nome", text = Tx.T("NOME"), style = font, x = x, y = y, size = size, a = a, rim = rim, edge = edge, shade = shade, turn = turn };

        private static ThumbPiece Line(int font, float x, float y, float size, Color a, float wide = 1f, float turn = 0f) =>
            new ThumbPiece { kind = ThumbKind.Text, id = "linha", text = Tx.T("Avatar para VRChat"), style = font, x = x, y = y, size = size, a = a, wide = wide, shade = 0.4f, turn = turn };

        /// <summary>Um só: quem usa o modelo troca pelos selos do avatar, na mesma borda.</summary>
        private static ThumbPiece Seal(int style, int row, Color a, Color b, Color rim, float edge = 0f, float size = 0.9f) =>
            new ThumbPiece { kind = ThumbKind.Badge, id = "face", text = "Face Tracking", style = style, x = row == 2 ? 200f : row == 3 ? 1400f : 800f, y = row == 0 ? 1050f : row == 1 ? 150f : 600f, a = a, b = b, rim = rim, edge = edge, shade = 0.35f, size = size };

        /// <summary>O primeiro de cada estilo. As fotos prontas usam estes, pelo nome.</summary>
        public static readonly (string name, string note, Func<List<ThumbPiece>> build)[] All = {
            ("Impacto", "Nome grande embaixo, moldura vermelha", () => new List<ThumbPiece> { P(ThumbKind.Band, 3, 800f, 900f, Black, Red, 1f, 0f, 1f, 1.15f, 0.95f), P(ThumbKind.Frame, 1, 800f, 600f, Red, White), Name(0, 800f, 880f, 1.7f, White, Black, 0.6f, 0.6f), Seal(0, 0, Red, White, White) }),
            ("Faixa", "Faixa inclinada com o nome", () => new List<ThumbPiece> { P(ThumbKind.Frame, 0, 800f, 600f, White, Red), P(ThumbKind.Band, 1, 800f, 850f, Red, Black, 1.2f, -4f, 1.12f), Name(1, 790f, 848f, 1.05f, White, Black, 0f, 0.5f, -4f), Seal(0, 0, Black, White, Red) }),
            ("Cyber", "Cantos cortados, ciano no escuro", () => new List<ThumbPiece> { P(ThumbKind.Band, 5, 320f, 600f, Navy, Cyan, 1f, 0f, 1.1f, 1f, 0.95f), P(ThumbKind.Frame, 5, 800f, 600f, Cyan, Pink), Name(2, 800f, 190f, 1.25f, White, Cyan, 0.25f, 0.6f), Seal(3, 2, Navy, Cyan, Cyan, 0.4f) }),
            ("Neon", "Moldura acesa, violeta e rosa", () => new List<ThumbPiece> { P(ThumbKind.Band, 3, 800f, 940f, Navy, Violet, 1f, 0f, 1f, 1f, 0.9f), P(ThumbKind.Frame, 6, 800f, 600f, Violet, White), Name(7, 800f, 890f, 1.35f, White, Violet, 0.5f, 0.6f), Seal(1, 0, Navy, White, Pink, 0.4f) }),
            ("Fofa", "Bolinhas, corações e brilhos", () => new List<ThumbPiece> { P(ThumbKind.Frame, 8, 800f, 600f, Pink, White), P(ThumbKind.Sticker, 2, 230f, 250f, Pink, Red, 1f, -14f), P(ThumbKind.Sticker, 1, 1380f, 250f, Gold, White), Name(5, 800f, 880f, 1.35f, White, Pink, 0.8f, 0.4f), Seal(0, 0, Pale, Red, Pink, 0.4f) }),
            ("Revista", "Título em cima, como uma capa", () => new List<ThumbPiece> { P(ThumbKind.Band, 4, 800f, 260f, Black, Red, 1f, 0f, 1f, 1f, 0.85f), P(ThumbKind.Frame, 0, 800f, 600f, White, Red, 1f), Name(4, 800f, 200f, 1.75f, White, Black, 0f, 0.5f), Line(3, 800f, 325f, 0.45f, Gold, 1.8f), Seal(2, 3, Black, White, Gold, 0.3f, 0.8f) }),
            ("Instantânea", "Borda branca com o nome escrito à mão", () => new List<ThumbPiece> { P(ThumbKind.Frame, 4, 800f, 600f, White, Red), P(ThumbKind.Sticker, 0, 1400f, 180f, Gold, White, 0.9f, 12f), Name(6, 800f, 1090f, 0.95f, Black, White, 0f, 0f), Seal(1, 3, Red, White, White, 0.4f) }),
            ("Diagonal", "Cantos cheios e selos ao lado", () => new List<ThumbPiece> { P(ThumbKind.Frame, 9, 800f, 600f, Red, Black), P(ThumbKind.Band, 0, 800f, 1010f, Black, Red, 1f, 0f, 1.7f, 1f, 0.85f), Name(0, 800f, 1010f, 1.1f, White, Red, 0f, 0.5f), Seal(0, 2, Black, White, Red, 0.4f, 0.85f) })
        };

        public const int Types = 5;
        private static readonly string[] First = { "Clássico", "Inclinada", "Cantos", "Violeta", "Bolinhas", "Capa", "Branca", "Vermelha" };

        /// <summary>Os cinco tipos de um estilo. O primeiro é o de sempre.</summary>
        public static (string name, string note, Func<List<ThumbPiece>> build) Type(int family, int type) =>
            type == 0 ? (First[family], All[family].note, All[family].build) : More[family][type - 1];

        private static readonly Color Lime = new Color(0.35f, 1f, 0.45f), Sky = new Color(0.55f, 0.8f, 1f), Mint = new Color(0.62f, 0.95f, 0.8f), Lilac = new Color(0.8f, 0.7f, 1f), Cream = new Color(1f, 0.96f, 0.86f),
            Orange = new Color(1f, 0.5f, 0.1f), Blue = new Color(0.16f, 0.4f, 0.98f), Night = new Color(0.03f, 0.05f, 0.13f), Wine = new Color(0.4f, 0.05f, 0.12f), Brown = new Color(0.32f, 0.2f, 0.14f);

        private static readonly (string name, string note, Func<List<ThumbPiece>> build)[][] More = {
            // Impacto
            new (string, string, Func<List<ThumbPiece>>)[] {
                ("Manchete", "Nome no alto, com pincelada atrás", () => new List<ThumbPiece> { P(ThumbKind.Band, 4, 800f, 260f, Black, Red, 1f, 0f, 1f, 1f, 0.9f), P(ThumbKind.Band, 10, 800f, 205f, Red, White, 1.35f, -2f, 1.05f), P(ThumbKind.Frame, 0, 800f, 600f, White, Red, 1f), Name(9, 800f, 200f, 1.75f, White, Black, 0f, 0.6f, -2f), Seal(0, 0, Black, White, Red, 0.4f) }),
                ("Quadrinhos", "Linhas de ação e letra dourada", () => new List<ThumbPiece> { P(ThumbKind.Mark, 9, 800f, 600f, Black, Red), P(ThumbKind.Shape, 6, 1390f, 240f, Red, White, 0.9f, 14f), P(ThumbKind.Shape, 8, 1390f, 245f, Gold, White, 0.45f, 8f), Name(14, 800f, 895f, 1.8f, Gold, Black, 0.9f, 0.6f, -5f), Seal(0, 0, White, Black, Black, 0.5f) }),
                ("Lateral", "Nome em pé, do lado esquerdo", () => new List<ThumbPiece> { P(ThumbKind.Band, 5, 320f, 600f, Black, Red, 1f, 0f, 1f, 1f, 0.95f), P(ThumbKind.Shape, 11, 292f, 600f, Red, White, 1.3f, 90f), Name(9, 175f, 600f, 1.9f, White, Black, 0f, 0.5f, -90f), P(ThumbKind.Frame, 2, 800f, 600f, White, Red, 1f), Seal(0, 3, Red, White, White) }),
                ("Gelo", "Azul frio, com o nome numa placa", () => new List<ThumbPiece> { P(ThumbKind.Band, 3, 800f, 940f, Night, Blue, 1f, 0f, 1f, 1f, 0.95f), P(ThumbKind.Frame, 1, 800f, 600f, White, Blue), P(ThumbKind.Band, 0, 800f, 880f, Blue, White, 1.15f, 0f, 1f, 1.05f), Name(12, 800f, 880f, 1.1f, White, Night, 0f, 0.5f), Seal(3, 0, Night, White, Sky, 0.4f) })
            },
            // Faixa
            new (string, string, Func<List<ThumbPiece>>)[] {
                ("Fita", "Fita dobrada nas pontas", () => new List<ThumbPiece> { P(ThumbKind.Frame, 3, 800f, 600f, White, Violet), P(ThumbKind.Band, 2, 800f, 890f, Violet, Navy, 1.15f), Name(20, 800f, 872f, 1.05f, White, Navy, 0f, 0.4f), Seal(1, 0, White, Violet, Violet, 0.4f) }),
                ("Rasgada", "Papel rasgado com letra de marcador", () => new List<ThumbPiece> { P(ThumbKind.Band, 8, 800f, 905f, Black, Black, 1.42f, 3f, 1.1f, 1.05f), P(ThumbKind.Band, 8, 800f, 885f, Cream, Black, 1.36f, 2f, 1.08f), Name(22, 800f, 885f, 1.35f, Black, White, 0f, 0f, 2f), P(ThumbKind.Mark, 3, 800f, 990f, Red, Red, 0.8f, 2f), Seal(0, 1, Black, White, White) }),
                ("Dupla", "Duas faixas cruzadas, como fita de isolamento", () => new List<ThumbPiece> { P(ThumbKind.Band, 0, 800f, 930f, Black, Gold, 1.1f, 6f, 1.7f, 0.8f), P(ThumbKind.Band, 0, 800f, 880f, Gold, Black, 1.1f, -5f, 1.7f), Name(11, 800f, 880f, 0.95f, Black, White, 0f, 0f, -5f), P(ThumbKind.Frame, 2, 800f, 600f, Gold, Black), Seal(0, 1, Black, Gold, Gold, 0.3f) }),
                ("Etiqueta", "Etiqueta no canto, sem tapar o avatar", () => new List<ThumbPiece> { P(ThumbKind.Frame, 0, 800f, 600f, White, Orange, 1f), P(ThumbKind.Band, 11, 470f, 190f, Orange, White, 0.98f, -4f), Name(2, 500f, 188f, 0.95f, White, Black, 0f, 0.3f, -4f), Seal(2, 3, White, Black, Orange, 0.5f, 0.85f) })
            },
            // Cyber
            new (string, string, Func<List<ThumbPiece>>)[] {
                ("Terminal", "Verde no preto, como tela antiga", () => new List<ThumbPiece> { P(ThumbKind.Band, 3, 800f, 940f, Black, Lime, 1f, 0f, 1f, 1f, 0.95f), P(ThumbKind.Frame, 0, 800f, 600f, Lime, White, 1f), Name(29, 800f, 880f, 2f, Lime, Black, 0.3f, 0.6f), Line(29, 800f, 985f, 0.6f, White, 1.1f), Seal(3, 1, Black, Lime, Lime, 0.4f) }),
                ("Alerta", "Amarelo e preto, com setas", () => new List<ThumbPiece> { P(ThumbKind.Band, 0, 800f, 80f, Black, Gold, 1f, 0f, 1.7f, 0.75f), P(ThumbKind.Band, 9, 800f, 80f, Gold, Orange, 2.2f, 0f, 1.3f, 0.32f), P(ThumbKind.Band, 0, 800f, 1010f, Black, Gold, 1f, 0f, 1.7f, 1.5f, 0.92f), Name(30, 800f, 965f, 1f, Gold, Black, 0f, 0.4f), P(ThumbKind.Shape, 3, 1400f, 270f, Gold, Black, 0.75f), P(ThumbKind.Shape, 11, 1400f, 275f, Black, Black, 0.13f, 90f, 1f, 7f), P(ThumbKind.Shape, 0, 1400f, 345f, Black, Black, 0.09f), Seal(3, 0, Black, Gold, Gold, 0.3f, 0.75f) }),
                ("Pixel", "Cantos em degrau, como jogo antigo", () => new List<ThumbPiece> { P(ThumbKind.Band, 3, 800f, 940f, Navy, Cyan, 1f, 0f, 1f, 1f, 0.9f), P(ThumbKind.Frame, 10, 800f, 600f, Cyan, Pink), Name(28, 800f, 900f, 1.05f, White, Violet, 0.6f, 0.5f), P(ThumbKind.Shape, 7, 1400f, 180f, Pink, White, 0.42f), P(ThumbKind.Shape, 7, 1260f, 180f, Pink, White, 0.42f), P(ThumbKind.Shape, 7, 1120f, 180f, Pink, White, 0.42f, 0f, 1f, 1f, 0.35f), Seal(1, 0, Navy, Cyan, Pink, 0.4f) }),
                ("Mira", "Mira no canto e nome na lateral", () => new List<ThumbPiece> { P(ThumbKind.Band, 6, 1280f, 600f, Navy, Pink, 1f, 0f, 1f, 1f, 0.95f), P(ThumbKind.Mark, 6, 215f, 215f, Pink, White, 0.8f), P(ThumbKind.Frame, 2, 800f, 600f, Cyan, Pink, 1f), Name(27, 1425f, 600f, 1.15f, White, Pink, 0.3f, 0.6f, 90f), Seal(3, 2, Navy, Cyan, Cyan, 0.4f) })
            },
            // Neon
            new (string, string, Func<List<ThumbPiece>>)[] {
                ("Letreiro", "Nome aceso no alto, ciano e rosa", () => new List<ThumbPiece> { P(ThumbKind.Band, 4, 800f, 260f, Night, Cyan, 1f, 0f, 1f, 1f, 0.92f), P(ThumbKind.Frame, 6, 800f, 600f, Cyan, White), Name(26, 800f, 215f, 1.4f, White, Pink, 0.55f, 0.6f, -4f), P(ThumbKind.Mark, 3, 800f, 330f, Pink, Cyan, 1f, -4f), Seal(3, 0, Night, White, Cyan, 0.4f) }),
                ("Coração", "Corações acesos dos dois lados", () => new List<ThumbPiece> { P(ThumbKind.Band, 3, 800f, 940f, Wine, Pink, 1f, 0f, 1f, 1f, 0.92f), P(ThumbKind.Frame, 6, 800f, 600f, Pink, White), P(ThumbKind.Shape, 7, 230f, 240f, Pink, White, 0.75f, -12f), P(ThumbKind.Shape, 7, 1370f, 240f, Pink, White, 0.75f, 12f), Name(19, 800f, 885f, 1.3f, White, Pink, 0.55f, 0.6f), Seal(0, 0, Wine, White, Pink, 0.4f) }),
                ("Meia-noite", "Azul-escuro, lua e brilhos", () => new List<ThumbPiece> { P(ThumbKind.Band, 3, 800f, 940f, Night, Blue, 1f, 0f, 1f, 1.05f, 0.95f), P(ThumbKind.Frame, 6, 800f, 600f, Blue, White), P(ThumbKind.Shape, 9, 1380f, 250f, Cream, White, 0.85f, -18f), P(ThumbKind.Sticker, 1, 220f, 250f, Sky, White, 0.9f), Name(33, 800f, 890f, 1.7f, White, Blue, 0.5f, 0.6f), Seal(3, 0, Night, White, Sky, 0.3f) }),
                ("Fliperama", "Moldura dupla, dourado e rosa", () => new List<ThumbPiece> { P(ThumbKind.Band, 5, 320f, 600f, Night, Gold, 1f, 0f, 1f, 1f, 0.9f), P(ThumbKind.Frame, 6, 800f, 600f, Pink, White), P(ThumbKind.Frame, 3, 800f, 600f, Night, Gold, 1f), Name(13, 800f, 205f, 1.15f, Gold, Pink, 0.55f, 0.6f), P(ThumbKind.Shape, 8, 1330f, 1010f, Gold, White, 0.7f, 10f), Seal(1, 2, Night, Gold, Pink, 0.5f) })
            },
            // Fofa
            new (string, string, Func<List<ThumbPiece>>)[] {
                ("Nuvens", "Céu claro com nuvens embaixo", () => new List<ThumbPiece> { P(ThumbKind.Frame, 3, 800f, 600f, Sky, White), P(ThumbKind.Sticker, 5, 240f, 1010f, White, White, 2.2f), P(ThumbKind.Sticker, 5, 1370f, 1020f, White, White, 2.3f), P(ThumbKind.Sticker, 5, 800f, 1060f, White, White, 2.5f, 0f, 1.5f), P(ThumbKind.Sticker, 1, 1360f, 260f, Gold, White, 0.9f), Name(16, 800f, 900f, 1.6f, White, Blue, 0.75f, 0.2f), Seal(0, 1, White, Blue, Sky, 0.4f) }),
                ("Patinhas", "Pegadas e tom de caramelo", () => new List<ThumbPiece> { P(ThumbKind.Frame, 8, 800f, 600f, Cream, Orange), P(ThumbKind.Sticker, 3, 200f, 930f, Brown, Pink, 0.9f, -24f), P(ThumbKind.Sticker, 3, 360f, 760f, Brown, Pink, 0.6f, 12f), P(ThumbKind.Sticker, 3, 1390f, 250f, Brown, Pink, 0.9f, 20f), Name(17, 850f, 890f, 1.05f, Cream, Brown, 0.8f, 0.3f), Seal(0, 0, Brown, White, Cream, 0.4f) }),
                ("Flores", "Jardim em verde-água e rosa", () => new List<ThumbPiece> { P(ThumbKind.Frame, 11, 800f, 600f, Mint, White), P(ThumbKind.Sticker, 8, 190f, 200f, Pink, Gold, 1.15f, 10f), P(ThumbKind.Sticker, 8, 350f, 130f, Pale, Gold, 0.7f), P(ThumbKind.Sticker, 8, 1410f, 200f, Pink, Gold, 1.15f, -10f), P(ThumbKind.Sticker, 8, 1250f, 130f, Pale, Gold, 0.7f), Name(18, 800f, 900f, 1.8f, White, Pink, 0.8f, 0.3f), Seal(0, 0, White, Pink, Mint, 0.5f) }),
                ("Balão", "O nome dentro de um balão de fala", () => new List<ThumbPiece> { P(ThumbKind.Frame, 3, 800f, 600f, Lilac, White), P(ThumbKind.Band, 7, 430f, 215f, White, Lilac, 0.95f, -3f), P(ThumbKind.Shape, 3, 560f, 365f, White, White, 0.3f, 165f), Name(15, 430f, 213f, 1.05f, Violet, White, 0f, 0f, -3f), P(ThumbKind.Sticker, 2, 1390f, 950f, Pink, Violet, 0.95f, 10f), Seal(0, 0, White, Violet, Lilac, 0.5f) })
            },
            // Revista
            new (string, string, Func<List<ThumbPiece>>)[] {
                ("Fina", "Linha fina e letra espaçada, bem limpa", () => { var n = Name(25, 800f, 935f, 1.05f, White, Black, 0f, 0.4f); n.wide = 1.4f; return new List<ThumbPiece> { P(ThumbKind.Band, 3, 800f, 940f, Black, White, 1f, 0f, 1f, 1f, 0.7f), P(ThumbKind.Frame, 0, 800f, 600f, White, White, 1f, 0f, 1f, 1f, 0.9f), n, P(ThumbKind.Shape, 11, 800f, 845f, White, White, 0.35f), Seal(1, 0, Black, White, White, 0.2f, 0.75f) }; }),
                ("Gala", "Dourado no preto, letra clássica", () => new List<ThumbPiece> { P(ThumbKind.Band, 3, 800f, 940f, Black, Gold, 1f, 0f, 1f, 1.1f, 0.95f), P(ThumbKind.Frame, 1, 800f, 600f, Gold, Gold, 1f), P(ThumbKind.Sticker, 4, 800f, 740f, Gold, Wine, 0.55f), Name(24, 800f, 880f, 1.25f, Gold, Black, 0f, 0.6f), Seal(3, 0, Black, Gold, Gold, 0.2f, 0.85f) }),
                ("Coluna", "Tudo numa coluna escura à direita", () => new List<ThumbPiece> { P(ThumbKind.Shape, 2, 1400f, 600f, Black, White, 1f, 0f, 1.34f, 4f, 0.86f), P(ThumbKind.Shape, 11, 1190f, 600f, Red, White, 1.72f, 90f), Name(4, 1400f, 200f, 0.95f, White, Black, 0f, 0.3f), Line(3, 1400f, 290f, 0.3f, Gold, 1.1f), Seal(0, 3, White, Black, White, 0f, 0.78f) }),
                ("Edição especial", "Título grande e lacre no canto", () => new List<ThumbPiece> { P(ThumbKind.Band, 4, 800f, 260f, Wine, Gold, 1f, 0f, 1f, 1f, 0.92f), P(ThumbKind.Frame, 0, 800f, 600f, Cream, Gold, 1f), Name(23, 800f, 215f, 1.85f, Cream, Wine, 0f, 0.5f), P(ThumbKind.Sticker, 10, 1330f, 900f, Gold, Wine, 1.5f, 12f), P(ThumbKind.Shape, 6, 1330f, 900f, Wine, Wine, 0.45f, 12f), Seal(0, 2, Cream, Wine, Gold, 0.4f, 0.85f) })
            },
            // Instantânea
            new (string, string, Func<List<ThumbPiece>>)[] {
                ("Preta", "Borda preta com letra dourada", () => new List<ThumbPiece> { P(ThumbKind.Frame, 4, 800f, 600f, Black, Gold), Name(21, 800f, 1088f, 1.35f, Gold, Black, 0f, 0f), P(ThumbKind.Sticker, 1, 1400f, 190f, Gold, White, 0.85f), Seal(1, 3, Black, Gold, Gold, 0.4f) }),
                ("Com fita", "Presa por fita adesiva nos cantos", () => new List<ThumbPiece> { P(ThumbKind.Frame, 4, 800f, 600f, Cream, Red), P(ThumbKind.Shape, 2, 130f, 110f, Gold, White, 1f, -38f, 1.3f, 0.32f, 0.8f), P(ThumbKind.Shape, 2, 1470f, 110f, Pink, White, 1f, 38f, 1.3f, 0.32f, 0.8f), Name(18, 760f, 1088f, 1.25f, Brown, White, 0f, 0f, -2f), P(ThumbKind.Shape, 7, 1495f, 1085f, Red, White, 0.3f, 10f), Seal(0, 2, White, Brown, Brown, 0.2f, 0.8f) }),
                ("Filme", "Tira de filme com o nome embaixo", () => new List<ThumbPiece> { P(ThumbKind.Frame, 7, 800f, 600f, Black, Orange), P(ThumbKind.Band, 7, 800f, 965f, Black, Orange, 0.85f), Name(32, 800f, 965f, 0.85f, White, Black, 0f, 0f), Seal(1, 3, Black, Orange, White, 0.3f) }),
                ("Caderno", "Setas e círculos feitos à mão", () => new List<ThumbPiece> { P(ThumbKind.Frame, 3, 800f, 600f, White, Blue), P(ThumbKind.Mark, 7, 420f, 195f, Gold, White, 1.05f, -3f), Name(6, 420f, 195f, 0.95f, Black, White, 0.3f, 0f, -3f), P(ThumbKind.Mark, 1, 560f, 370f, Red, Red, 0.55f, 60f), Seal(0, 0, White, Blue, Blue, 0.4f, 0.85f) })
            },
            // Diagonal
            new (string, string, Func<List<ThumbPiece>>)[] {
                ("Corrida", "Setas e nome inclinado", () => new List<ThumbPiece> { P(ThumbKind.Band, 1, 800f, 965f, Black, Orange, 1.5f, -6f, 1.25f), P(ThumbKind.Band, 9, 1290f, 780f, Orange, Gold, 0.95f, -6f), P(ThumbKind.Frame, 9, 800f, 600f, Orange, Black, 1f), Name(10, 760f, 965f, 1.15f, White, Black, 0f, 0.5f, -6f), Seal(0, 2, Orange, Black, Black, 0.3f, 0.85f) }),
                ("Noite", "Cantos azuis e nome no alto", () => new List<ThumbPiece> { P(ThumbKind.Frame, 9, 800f, 600f, Blue, Night), P(ThumbKind.Band, 1, 1010f, 185f, Night, Blue, 1.15f, 0f, 0.95f), Name(12, 990f, 183f, 1f, White, Night, 0f, 0.4f), Seal(3, 0, Night, White, Sky, 0.4f) }),
                ("Corte", "Meia foto em cor, cortada na diagonal", () => new List<ThumbPiece> { P(ThumbKind.Band, 0, 120f, 760f, Violet, Pink, 1f, 62f, 1.7f, 3.4f, 0.92f), Name(11, 420f, 960f, 1.15f, White, Navy, 0.5f, 0.4f, -8f), Line(3, 400f, 1078f, 0.3f, Pale, 1.1f, -8f), Seal(0, 3, Violet, White, Pink, 0.4f, 0.85f) }),
                ("Relâmpago", "Raios dourados nos cantos escuros", () => new List<ThumbPiece> { P(ThumbKind.Frame, 9, 800f, 600f, Black, Gold), P(ThumbKind.Shape, 8, 150f, 130f, Gold, White, 0.65f, -8f), P(ThumbKind.Shape, 8, 1450f, 1070f, Gold, White, 0.65f, -8f), P(ThumbKind.Band, 10, 760f, 955f, Black, Gold, 1.3f, -4f, 1f, 1.1f), Name(14, 760f, 955f, 1.5f, Gold, Black, 0f, 0.4f, -4f), Seal(0, 1, Gold, Black, Black, 0.3f, 0.85f) })
            }
        };
    }
}
