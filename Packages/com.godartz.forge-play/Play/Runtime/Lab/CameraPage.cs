using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A câmera da foto na gaveta: os sete ajustes de uma vez, em barras, por assunto, e o tamanho da foto.</summary>
    internal sealed class CameraPage {
        private const float Side = 40f, Third = 288f;
        private const int Near = 4;
        private const float Second = 66f + Near * WallRow.Tall;
        private readonly VisualElement _root;
        private readonly WallRow[] _rows;
        private readonly Label _folder;

        public CameraPage(WallPage page, VisualElement parent, StudioModel model) {
            _root = WallPage.Area(parent, 0f, 0f, 980f, 1180f, WallPage.Back);
            // As mesmas barras da edição: arrastar também volta com Desfazer.
            var bars = model.Edit.Topics.First(t => t.name == "Câmera").knobs();
            _rows = new WallRow[bars.Length];
            for (var i = 0; i < bars.Length; i++) {
                // Onde a câmera está, e depois como ela olha.
                if (i == 0) WallPage.Titled(_root, "Posição", 20f, 0f, 940f, 60f + Near * WallRow.Tall);
                if (i == Near) WallPage.Titled(_root, "Ângulo e lente", 20f, Second, 940f, 60f + (bars.Length - Near) * WallRow.Tall);
                _rows[i] = new WallRow(page, _root, Side, i < Near ? 52f + i * WallRow.Tall : Second + 52f + (i - Near) * WallRow.Tall);
                _rows[i].Use(bars[i]);
            }
            var y = Second + 74f + (bars.Length - Near) * WallRow.Tall;
            var x = Side;
            void Put(string text, string hint, System.Action click, System.Func<bool> on) {
                page.Button(_root, ref x, text, hint, click, y, Third, 72f, 28f, on);
                x -= 2f;
            }
            Put("Câmera original", "Volta ao enquadramento pronto, sem ajuste nenhum", model.Edit.OriginalCamera, null);
            Put("Variar ângulo", "Outro ângulo, escolhido olhando a pose: mostra o rosto e não corta mãos nem orelhas", model.VaryAngle, null);
            Put("Você na foto", "O seu avatar também aparece, se estiver no quadro", () => model.Camera.ShowsYou = !model.Camera.ShowsYou, () => model.Camera.ShowsYou);
            page.Switch();
            y += 86f;
            WallPage.Titled(_root, "Tamanho da foto", 20f, y, 940f, 212f);
            y += 50f;
            x = Side;
            for (var i = 0; i < ModelCamera.Sizes.Length; i++) {
                var k = i;
                Put($"{ModelCamera.Sizes[i].x} × {ModelCamera.Sizes[i].y}", i == 0 ? "O tamanho exato que o SDK envia" : "Maior que o do SDK, que reduz sozinho", () => ModelCamera.Size = k, () => ModelCamera.Size == k);
            }
            y += 80f;
            x = Side;
            Put("Pasta…", "Escolhe a pasta do projeto em que as fotos ficam", () => ModelCamera.AskFolder?.Invoke(), null);
            _folder = WallPage.Line(_root, "", 26f, x + 4f, y, 596f, 72f);
            _folder.style.color = WallPage.Dim;
        }

        public void Show(bool on) => WallPage.Show(_root, on);

        public void Paint() {
            foreach (var r in _rows) r.Paint();
            WallPage.Set(_folder, ModelCamera.Folder);
        }
    }
}
