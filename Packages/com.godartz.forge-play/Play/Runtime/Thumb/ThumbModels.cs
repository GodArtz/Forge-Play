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
            new ThumbPiece { kind = ThumbKind.Text, id = "nome", text = "NOME", style = font, x = x, y = y, size = size, a = a, rim = rim, edge = edge, shade = shade, turn = turn };

        private static ThumbPiece Line(int font, float x, float y, float size, Color a, float wide = 1f, float turn = 0f) =>
            new ThumbPiece { kind = ThumbKind.Text, id = "linha", text = "Avatar para VRChat", style = font, x = x, y = y, size = size, a = a, wide = wide, shade = 0.4f, turn = turn };

        /// <summary>Um só: quem usa o modelo troca pelos selos do avatar, na mesma borda.</summary>
        private static ThumbPiece Seal(int style, int row, Color a, Color b, Color rim, float edge = 0f, float size = 0.9f) =>
            new ThumbPiece { kind = ThumbKind.Badge, id = "face", text = "Face Tracking", style = style, x = row == 2 ? 200f : row == 3 ? 1400f : 800f, y = row == 0 ? 1050f : row == 1 ? 150f : 600f, a = a, b = b, rim = rim, edge = edge, shade = 0.35f, size = size };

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
    }
}
