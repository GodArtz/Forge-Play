using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// As fotos prontas, na gaveta. Cada quadro começa como desenho e vira foto do seu avatar depois de usado.
    /// Os desenhos nascem um por quadro de tela, para abrir sem tranco.
    /// </summary>
    internal sealed class MixPage {
        private const int Columns = 3, Rows = 3;
        private const float Side = 40f, Top = 88f, Card = 291f, Tall = 268f, Gap = 13.5f;

        private readonly StudioModel _model;
        private readonly VisualElement _root;
        private readonly VisualElement[] _shots;
        private readonly VisualElement[] _tabs = new VisualElement[PhotoMix.Groups.Length];
        private readonly int[] _first = new int[PhotoMix.Groups.Length];
        private readonly Label _status;
        private int _tab, _pictures = -1;
        private readonly bool[] _drawn;

        public MixPage(WallPage page, VisualElement parent, StudioModel model) {
            _model = model;
            _root = WallPage.Area(parent, 0f, 0f, 980f, 1180f, WallPage.Back);
            var x = Side;
            for (var i = 0; i < _tabs.Length; i++) {
                var k = i;
                page.Button(_root, ref x, PhotoMix.Groups[i].name, PhotoMix.Groups[i].note, () => Open(k), 8f, (900f - 12f * (_tabs.Length - 1)) / _tabs.Length, 66f, 24f, () => _tab == k);
                x -= 8f;
                _tabs[i] = WallPage.Area(_root, 0f, 0f, 980f, Top + Rows * (Tall + Gap), Color.clear);
            }
            _shots = new VisualElement[PhotoMix.All.Length];
            _drawn = new bool[_shots.Length];
            for (int n = 0, g = 0, i = 0; n < _shots.Length; n++, i++) {
                if (i == PhotoMix.Groups[g].mixes.Length) (g, i) = (g + 1, 0);
                var m = PhotoMix.All[n];
                _shots[n] = page.Card(_tabs[g], Side + i % Columns * (Card + Gap), Top, Card, Tall, m.name, null, m.note + (m.People > 1 ? $". Usa {m.People} cópias" : ""), () => model.Use(m), () => model.Mix == m, null);
                page.Last.wheel = way => Slide(way > 0f ? -1 : 1);
                // Nome comprido fica menor, para caber em uma linha.
                _shots[n].parent.Q<Label>().style.fontSize = Mathf.Min(30f, (Card - 14f) / (m.name.Length * 0.56f));
                if (m.People > 1) {
                    var tag = WallPage.Line(_shots[n].parent, m.People == 2 ? "Dupla" : "Trio", 21f, 18f, 18f, 72f, 32f, FontStyle.Bold);
                    tag.style.backgroundColor = new Color(0f, 0f, 0f, 0.6f);
                    tag.style.unityTextAlign = TextAnchor.MiddleCenter;
                    ScreenUi.Round(tag, 8f);
                }
            }
            const float under = Top + Rows * (Tall + Gap) + 2f;
            x = Side;
            page.Button(_root, ref x, "Gerar outro", "Outra versão do preset em uso: pose, ângulo, luz, cores e moldura mudam, e o tema fica. Desfazer volta à anterior", model.Reroll, under, 200f, 70f, 28f);
            page.Last.why = () => model.Mix != null ? null : "Escolha um preset primeiro";
            x -= 8f;
            page.Button(_root, ref x, "Me surpreenda", "Sorteia uma foto inteira. As peças que você travou ou arrastou ficam, e o que está desligado em O preset muda também. Desfazer volta à anterior", model.Lucky, under, 248f, 70f, 28f);
            page.Last.why = () => model.Human ? null : "As poses são para avatar humanoide";
            x -= 8f;
            page.Button(_root, ref x, "Voltar como estava", "Desfaz o preset: pose, rosto, câmera, fundo e moldura de antes dele", model.BackFromMix, under, 278f, 70f, 26f);
            page.Last.why = () => model.HasBefore ? null : "Nenhum preset em uso";
            x = 796f;
            page.Button(_root, ref x, "▲", "Presets de cima. A roda também rola", () => Slide(-1), under, 66f, 70f, 28f);
            x = 874f;
            page.Button(_root, ref x, "▼", "Mais presets. A roda também rola", () => Slide(1), under, 66f, 70f, 28f);
            WallPage.Line(_root, "O preset muda", 26f, Side, under + 78f, 300f, 38f, FontStyle.Bold);
            x = Side;
            foreach (var (part, name, note) in StudioModel.Parts) {
                page.Button(_root, ref x, name, note + ". Desligado, fica o que você já tem", () => StudioModel.ToggleChange(part), under + 118f, 170f, 58f, 25f, () => StudioModel.Changes(part));
                x -= 7.5f;
            }
            _status = WallPage.Line(_root, "", 23f, Side, under + 180f, 900f, 48f);
            _status.style.color = WallPage.Dim;
            Open(0);
        }

        private void Open(int tab) {
            _tab = tab;
            for (var i = 0; i < _tabs.Length; i++) WallPage.Show(_tabs[i], i == tab);
            Slide(0);
        }

        private int From => PhotoMix.Groups.Take(_tab).Sum(g => g.mixes.Length);

        private void Slide(int by) {
            var n = PhotoMix.Groups[_tab].mixes.Length;
            var first = _first[_tab] = Mathf.Clamp(_first[_tab] + by, 0, Mathf.Max(0, (n + Columns - 1) / Columns - Rows));
            var from = From;
            for (var i = 0; i < n; i++) {
                var row = i / Columns - first;
                var box = _shots[from + i].parent;
                WallPage.Show(box, row >= 0 && row < Rows);
                box.style.top = Top + row * (Tall + Gap);
            }
        }

        public void Show(bool on) => WallPage.Show(_root, on);

        public void Paint() {
            WallPage.Set(_status, _model.Mix != null ? _model.Mix.name + ": " + _model.Mix.note.ToLowerInvariant() : "Um clique monta a foto. Gerar outro não sai do tema");
            // Só os da aba aberta, um por quadro de tela.
            var next = _model.Human ? System.Array.IndexOf(_drawn, false, From, PhotoMix.Groups[_tab].mixes.Length) : -1;
            if (next >= 0) {
                PoseSketch.Fill(_shots[next], PhotoMix.All[next], _model.Sculptor);
                var frame = ThumbPops.Build(PhotoMix.All[next].thumb);
                foreach (var p in frame) if (p.id == "nome") p.text = AvatarTraits.Name;
                ThumbView.Mini(_shots[next], frame.FindAll(p => p.kind != ThumbKind.Badge), Card - 20f);
                _drawn[next] = true;
                _pictures = -1;
            }
            if (_pictures == _model.PictureVersion) return;
            _pictures = _model.PictureVersion;
            for (var i = 0; i < _shots.Length; i++) {
                if (!_drawn[i]) continue;
                var photo = _model.PictureOf(PhotoMix.All[i]);
                if (photo == null) continue;
                _shots[i].Clear();
                _shots[i].style.backgroundImage = Background.FromRenderTexture(photo);
            }
        }
    }
}
