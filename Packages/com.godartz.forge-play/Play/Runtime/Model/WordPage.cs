using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O painel das palavras: busca, estantes, o que está marcado, as travas e as últimas fotos feitas.
    /// Os botões das palavras são sempre os mesmos 36; trocar de estante só troca o texto deles.
    /// </summary>
    internal sealed class WordPage {
        private const int Columns = 5, Chips = 36;
        private const float Side = 40f;

        private readonly StudioModel _model;
        private readonly VisualElement _root;
        private readonly Label _search, _tell, _none, _make;
        private readonly Label[] _chips = new Label[Chips], _marks = new Label[Words.Most], _names = new Label[StudioModel.WordsKept];
        private readonly VisualElement[] _shots = new VisualElement[StudioModel.WordsKept];
        private List<Word> _shown = new List<Word>();
        private int _shelf, _version = -1, _pictures = -1, _said = -1;
        private bool _blink;

        public WordPage(WallPage page, VisualElement parent, StudioModel model) {
            _model = model;
            _root = WallPage.Area(parent, 0f, 0f, 980f, 1180f, WallPage.Back);
            var x = Side;
            _search = page.Button(_root, ref x, "", "Clique e escreva. Enter marca a primeira que achar, Esc sai", () => Words.Write(!Words.Writing), 8f, 420f, 68f, 30f, () => Words.Writing);
            x -= 8f;
            page.Button(_root, ref x, "Limpar busca", "Volta para as estantes", Words.Erase, 8f, 200f, 68f, 26f, () => false);
            _tell = WallPage.Line(_root, "", 22f, x, 8f, 940f - x, 68f);
            _tell.style.color = WallPage.Dim;
            _tell.style.whiteSpace = WhiteSpace.Normal;
            x = Side;
            for (var i = 0; i < Words.Shelves.Length; i++) {
                var k = i;
                page.Button(_root, ref x, Words.Shelves[i].name, "Abrir as palavras de " + Words.Shelves[i].name.ToLowerInvariant(), () => { Words.Erase(); _shelf = k; _version = -1; }, 88f, 141f, 58f, 19f, () => _shelf == k && Words.Typed == "");
                x -= 9.2f;
            }
            const float step = 912f / Columns;
            for (var i = 0; i < Chips; i++) {
                var k = i;
                x = Side + i % Columns * step;
                _chips[i] = page.Button(_root, ref x, "", "Marca ou desmarca. Até 6 se misturam", () => { if (k < _shown.Count) Words.Toggle(_shown[k]); }, 158f + i / Columns * 62f, step - 12f, 54f, 24f, () => k < _shown.Count && Words.Has(_shown[k]));
            }
            _none = WallPage.Line(_root, "Nenhuma palavra parecida. Tente outra, como fofo, noite ou retrô.", 28f, Side, 170f, 900f, 80f);
            WallPage.Line(_root, "Marcadas", 26f, Side, 658f, 500f, 36f, FontStyle.Bold);
            x = Side;
            for (var i = 0; i < Words.Most; i++) {
                var k = i;
                _marks[i] = page.Button(_root, ref x, "", "Clique para tirar", () => { if (k < Words.Marked.Count) Words.Toggle(Words.Marked[k]); }, 698f, 141f, 54f, 21f, () => true);
                x -= 9.2f;
            }
            x = Side;
            _make = page.Button(_root, ref x, "Gerar", "Monta a foto com as palavras marcadas. Cada clique faz outra, combinando com elas", model.Generate, 766f, 400f, 88f, 42f);
            page.Last.why = () => Words.Marked.Count > 0 ? null : "Marque uma palavra primeiro";
            x -= 8f;
            page.Button(_root, ref x, "Surpresa", "Escolhe as palavras por você e monta", model.Surprise, 766f, 232f, 88f, 30f);
            x -= 8f;
            page.Button(_root, ref x, "Tirar palavras", "Desmarca todas. A foto fica", Words.Clear, 766f, 244f, 88f, 30f);
            WallPage.Line(_root, "Travar o que gostou", 26f, Side, 862f, 500f, 36f, FontStyle.Bold);
            for (var i = 0; i <= StudioModel.Locks.Length; i++) {
                x = Side + i % 4 * 228f;
                var y = 902f + i / 4 * 60f;
                if (i == StudioModel.Locks.Length) {
                    page.Button(_root, ref x, "Como estava", "Desfaz as fotos por palavras: volta ao que havia antes da primeira", model.BackFromMix, y, 216f, 52f, 26f);
                    page.Last.why = () => model.HasBefore && model.Mix?.said == true ? null : "Nenhuma foto por palavras em uso";
                    break;
                }
                var (part, name, note) = StudioModel.Locks[i];
                page.Button(_root, ref x, name, note + " no próximo Gerar", () => model.ToggleLock(part), y, 216f, 52f, 26f, () => (model.Locked & part) != 0);
            }
            for (var i = 0; i < _shots.Length; i++) {
                var k = i;
                _shots[i] = page.Card(_root, Side + i * 151.8f, 1026f, 141f, 148f, "", null, "Últimas feitas: volta a esta foto inteira", () => { if (k < model.Said.Count) model.Again(model.Said[k]); }, () => k < model.Said.Count && model.Mix == model.Said[k].mix, null);
                _names[i] = _shots[i].parent.Query<Label>().First();
                _names[i].style.fontSize = 17f;
            }
        }

        public void Show(bool on) => WallPage.Show(_root, on);

        public void Paint() {
            var blink = Words.Writing && Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
            if (_version != Words.Version || blink != _blink) {
                _blink = blink;
                WallPage.Set(_search, Words.Writing ? Words.Typed + (blink ? "|" : " ") : Words.Typed != "" ? Words.Typed : "Buscar palavra…");
            }
            if (_version != Words.Version) {
                _version = Words.Version;
                _shown = Words.Typed.Trim() == "" ? Words.Shelves[_shelf].words.ToList() : Words.Search(Words.Typed);
                for (var i = 0; i < Chips; i++) {
                    WallPage.Show(_chips[i].parent, i < _shown.Count);
                    if (i < _shown.Count) WallPage.Set(_chips[i], _shown[i].name);
                }
                WallPage.Show(_none, _shown.Count == 0);
                WallPage.Set(_tell, Words.Typed.Trim() == "" ? Words.Every.Length + " palavras. As marcadas se misturam" : _shown.Count == 1 ? "1 palavra achada" : _shown.Count + " palavras achadas");
                for (var i = 0; i < _marks.Length; i++) {
                    WallPage.Show(_marks[i].parent, i < Words.Marked.Count);
                    if (i < Words.Marked.Count) WallPage.Set(_marks[i], Words.Marked[i].name);
                }
            }
            WallPage.Set(_make, _model.Mix?.said == true && _model.Mix.name == Words.Title ? "Gerar outro" : "Gerar");
            if (_pictures == _model.PictureVersion && _said == _model.SaidVersion) return;
            _pictures = _model.PictureVersion;
            _said = _model.SaidVersion;
            for (var i = 0; i < _shots.Length; i++) {
                var here = i < _model.Said.Count;
                WallPage.Show(_shots[i].parent, here);
                if (!here) continue;
                WallPage.Set(_names[i], _model.Said[i].Title);
                var photo = _model.PictureOf(_model.Said[i].mix);
                _shots[i].style.backgroundImage = photo == null ? new StyleBackground(StyleKeyword.None) : new StyleBackground(Background.FromRenderTexture(photo));
            }
        }
    }
}
