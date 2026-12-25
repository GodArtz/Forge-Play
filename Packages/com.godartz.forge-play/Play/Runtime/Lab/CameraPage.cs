using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A câmera da foto na gaveta: os sete ajustes de uma vez, em barras, e o tamanho da foto.</summary>
    internal sealed class CameraPage {
        private const float Side = 40f, Step = 126f, Third = 288f;
        private readonly VisualElement _root;
        private readonly WallRow[] _rows;
        private readonly Label _folder;

        public CameraPage(WallPage page, VisualElement parent, StudioModel model) {
            _root = WallPage.Area(parent, 0f, 0f, 980f, 1180f, WallPage.Back);
            // As mesmas barras da edição: arrastar também volta com Desfazer.
            var bars = model.Edit.Topics.First(t => t.name == "Câmera").knobs();
            _rows = new WallRow[bars.Length];
            for (var i = 0; i < bars.Length; i++) {
                _rows[i] = new WallRow(page, _root, Side, 8f + i * Step);
                _rows[i].Use(bars[i]);
            }
            var y = 16f + bars.Length * Step;
            var x = Side;
            void Put(string text, string hint, System.Action click, System.Func<bool> on) {
                page.Button(_root, ref x, text, hint, click, y, Third, 72f, 28f, on);
                x -= 2f;
            }
            Put("Câmera original", "Volta ao enquadramento pronto, sem ajuste nenhum", model.Edit.OriginalCamera, null);
            Put("Variar ângulo", "Outro ângulo, escolhido olhando a pose: mostra o rosto e não corta mãos nem orelhas", model.VaryAngle, null);
            Put("Você na foto", "O seu avatar também aparece, se estiver no quadro", () => model.Camera.ShowsYou = !model.Camera.ShowsYou, () => model.Camera.ShowsYou);
            y += 86f;
            x = Side;
            for (var i = 0; i < ModelCamera.Sizes.Length; i++) {
                var k = i;
                Put($"{ModelCamera.Sizes[i].x} × {ModelCamera.Sizes[i].y}", i == 0 ? "O tamanho exato que o SDK envia" : "Maior que o do SDK, que reduz sozinho", () => ModelCamera.Size = k, () => ModelCamera.Size == k);
            }
            y += 86f;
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
