using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Os adesivos de rosto, as imagens da própria pessoa e o que prende uma peça na cabeça.</summary>
    internal sealed partial class ThumbBox {
        private const string StickTip = "Aceso: a peça acompanha o rosto quando a pose, a câmera ou o avatar muda. Vale para adesivos, imagens, formas e textos. Clique para prender ou soltar";
        private VisualElement _stick, _pictures;
        private Label _stickWhy;
        private bool _kindIsOwn;
        private float _own;
        private string _ownSeen;

        /// <summary>O desenho sozinho, do tamanho do quadro.</summary>
        internal static ThumbPiece Sample(int style) {
            var p = Thumb.New(ThumbKind.Face, style);
            var s = ThumbArt.SizeOf(p);
            (p.x, p.y, p.turn, p.over, p.size) = (ThumbArt.Wide * 0.5f, ThumbArt.High * 0.5f, 0f, 0, Mathf.Min(1200f / s.x, 880f / s.y));
            return p;
        }

        private void FaceShelf(VisualElement grid) {
            grid.style.flexDirection = FlexDirection.Column;
            grid.style.flexWrap = UnityEngine.UIElements.Wrap.NoWrap;
            grid.Add(ForgeTheme.Text("Cada um já nasce no lugar certo do rosto de quem está escolhido. Arraste para mudar.", "forge-hint"));
            for (var s = 0; s < ThumbFaces.Shelves.Length; s++) {
                var row = Wrap(grid, ThumbFaces.Shelves[s].name);
                for (var i = 0; i < ThumbFaces.All.Length; i++) {
                    if (ThumbFaces.All[i].shelf != s) continue;
                    var k = i;
                    Tile(row, ThumbFaces.All[i].name, ThumbFaces.All[i].note + ". Clique de novo para tirar", () => Thumb.HasFace(k), () => Thumb.AddFace(k), e => {
                        e.style.backgroundColor = new Color(0.42f, 0.44f, 0.52f);
                        ThumbView.Mini(e, new[] { Sample(k) }, TileWide);
                    });
                }
            }
        }

        private void PictureShelf(VisualElement grid) {
            _pictures = grid;
            grid.style.flexDirection = FlexDirection.Column;
            grid.style.flexWrap = UnityEngine.UIElements.Wrap.NoWrap;
            var pick = Wrap(grid, null);
            var b = ForgeTheme.Button("Escolher imagem…", OwnPicture.Choose, true);
            b.tooltip = Tx.T("PNG com fundo transparente fica melhor. O arquivo é copiado para " + ThumbPictures.Folder);
            pick.Add(b);
            grid.Add(ForgeTheme.Text("Também dá para arrastar um arquivo do Windows ou da aba Project para cima da foto.", "forge-hint"));
            grid.Add(new VisualElement { name = "imagens" });
        }

        /// <summary>As imagens da pasta. Só monta de novo quando a lista muda.</summary>
        private void FillPictures() {
            _own = Time.realtimeSinceStartup;
            var all = ThumbPictures.All;
            var seen = string.Join("|", all);
            if (seen == _ownSeen) return;
            _ownSeen = seen;
            var box = _pictures.Q("imagens");
            box.Clear();
            if (all.Length == 0) return;
            var row = Wrap(box, "Já no projeto");
            foreach (var path in all.Take(40)) {
                var file = path;
                var tile = StillWindow.Picture(ThumbPictures.NameOf(path), "Põe na foto. Depois arraste, ou prenda no rosto", () => Thumb.AddPicture(file), out var art);
                tile.Q<Label>().text = ThumbPictures.NameOf(path);
                art.style.backgroundColor = new Color(0.42f, 0.44f, 0.52f);
                if (ThumbPictures.Of(path) is { } t) {
                    art.style.backgroundImage = Background.FromTexture2D(t);
                    art.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    art.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
                    art.style.backgroundPositionX = art.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
                }
                row.Add(tile);
            }
        }

        private void StickPart() {
            State(_stick = Wrap(_piece, null), "Prender no rosto", StickTip, () => Thumb.AllStuck, Thumb.StickChosen);
            _piece.Add(_stickWhy = ForgeTheme.Text("O rosto está virado ou fora da foto: a peça volta quando ele aparecer.", "forge-hint"));
        }

        private void FillStick() {
            _stick.style.display = Thumb.Chosen.Any(p => !p.locked && Thumb.Sticks(p)) ? DisplayStyle.Flex : DisplayStyle.None;
            _stickWhy.style.display = Thumb.Selected is { } s && s.face > 0 && s.away > 0.9f ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
