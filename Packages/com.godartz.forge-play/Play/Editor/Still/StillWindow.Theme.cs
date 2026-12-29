using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A página Cores: a foto inteira no tom do avatar.</summary>
    public sealed partial class StillWindow {
        /// <summary>De quem as cores são lidas: o personagem escolhido, com a roupa desta foto.</summary>
        private GameObject Worn => _stage == null ? null : _stage.Sitters[Mathf.Clamp(Who, 0, _stage.People - 1)].Body.gameObject;

        /// <summary>Uma combinação, num passo só do Desfazer.</summary>
        internal void Match(int mix) {
            if (_stage == null) return;
            Theme.Follow(Worn);
            if (Theme.Colors == null) { _status.text = Tx.T("Não achei cores neste avatar"); return; }
            Change(null, _ => Tune(mix));
            Paint();
            var (name, look) = (Theme.All[mix].name, _shot.look);
            _status.text = Tx.T(name + ": foto nas cores do avatar" + ((Theme.Use & Theme.Part.Back) != 0 && Theme.Fixed(look) ? ". Este fundo é " + Studio.BackNames[(int)look.back] + " e não muda de cor" : "") + ". Desfazer volta");
        }

        /// <summary>Muda as cores desta foto, sem criar passo.</summary>
        private void Tune(int mix) {
            Theme.Follow(Worn);
            if (Theme.Colors == null) return;
            Theme.Paint(mix, _shot.look, _shot.finish);
            Thumb.Recolor(all => Theme.Paint(mix, all));
            (_shot.thumb, _seen) = (Thumb.Snapshot(), Thumb.Version);
        }

        private void ThemePage(VisualElement page) {
            page.Add(ForgeTheme.Text("O Forge lê as cores da roupa e do corpo como estão nesta foto. Só as cores mudam: pose, desenho do fundo e posição dos textos ficam.", "forge-hint"));
            var mixes = Wrap(page, "Combinações");
            for (var i = 0; i < Theme.All.Length; i++) {
                var k = i;
                Tile(mixes, Theme.All[i].name, Theme.All[i].note, () => Theme.On(k, _shot.look), null, e => {
                    Theme.Sketch(e, k);
                    var seen = -1;
                    _paints.Add(() => { if (seen == Theme.Version) return; seen = Theme.Version; foreach (var c in e.Children()) c.MarkDirtyRepaint(); });
                }, () => Match(k));
            }
            var found = Wrap(page, "Cores do avatar");
            var auto = Press("A mais viva", "O Forge escolhe a cor que dá o tom", () => Pick(-1));
            _states.Add((auto, () => !Theme.Chosen));
            found.Add(auto);
            for (var i = 0; i < 6; i++) {
                var k = i;
                var b = Press("", "", () => Pick(k));
                b.style.width = 44f;
                b.style.height = 30f;
                _paints.Add(() => {
                    var c = Theme.Colors;
                    var on = c != null && k < c.all.Count;
                    b.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                    if (!on) return;
                    var (shade, share) = c.all[k];
                    b.style.backgroundColor = shade.Rgb;
                    b.tooltip = Tx.T($"{AvatarColors.Name(shade)}, {Mathf.Max(1, Mathf.RoundToInt(share * 100f))}% do que se vê. Clique para esta cor dar o tom");
                    var edge = c.mainAt == k ? Color.white : new Color(0f, 0f, 0f, 0.35f);
                    b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = edge;
                    b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = c.mainAt == k ? 3f : 1f;
                });
                found.Add(b);
            }
            var plain = ForgeTheme.Text("Este avatar quase não tem cor: o vermelho é uma sugestão do Forge.", "forge-hint");
            _paints.Add(() => plain.style.display = Theme.Colors?.plain == true ? DisplayStyle.Flex : DisplayStyle.None);
            page.Add(plain);
            var parts = Wrap(page, "O que muda de cor");
            foreach (var (part, name, note) in Theme.Parts.Append((Theme.Part.Always, "Combinar sempre", Theme.AlwaysNote))) {
                var b = Press(name, note + ". A mesma escolha vale no Estúdio", () => { Theme.Use ^= part; Paint(); });
                _states.Add((b, () => (Theme.Use & part) != 0));
                parts.Add(b);
            }
        }

        private void Pick(int at) {
            Theme.Lead(at);
            Match(Theme.Last);
        }
    }
}
