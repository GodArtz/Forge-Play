using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Os céus em imagem num painel: oito quadros para escolher pelo olho e um para as imagens do projeto.</summary>
    internal static class SkyWall {
        public const string OwnHint = "Passa pelas imagens .hdr e .exr do seu projeto. Para adicionar: janela do Forge, Laboratório, Céus";

        /// <param name="wide">Largura de cada quadro.</param>
        public static void Fill(WallPage page, VisualElement parent, float x, float y, float wide, float tall, float gap) {
            for (var i = 0; i <= Skies.Count; i++) {
                var k = i;
                float at = x + i % 3 * (wide + gap), top = y + i / 3 * (tall + gap);
                var own = i < Skies.Count;
                var shot = own
                    ? page.Card(parent, at, top, wide, tall, Skies.NameOf(i), null, Skies.NoteOf(i), () => Skies.Use(k), () => Skies.Shows(k), Skies.Preview(i))
                    : page.Card(parent, at, top, wide, tall, "Meus arquivos", null, OwnHint, NextFile, () => Skies.Index < 0 && Skies.Shows(Skies.Image), null);
                if (!own) WallPage.Put(shot, ScreenUi.Text("+", 70f, FontStyle.Bold), 0f, 0f, wide - 20f, tall - 62f);
            }
        }

        internal static void NextFile() {
            Skies.Refresh();
            if (Skies.User.Count == 0) {
                PlaySession.Current?.Walk?.Tell("Nenhum .hdr ou .exr no projeto. Adicione em Laboratório > Céus, na janela do Forge");
                return;
            }
            var at = -1;
            for (var i = 0; i < Skies.User.Count; i++) if (Skies.User[i] == Skies.Image) at = i;
            Skies.Use(Skies.User[(at + 1) % Skies.User.Count]);
        }
    }
}
