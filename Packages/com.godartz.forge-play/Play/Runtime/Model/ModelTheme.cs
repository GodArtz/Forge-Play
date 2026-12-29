using UnityEngine;

namespace GodArtz.Forge.Play {
    public sealed partial class StudioModel {
        /// <summary>Quem a foto mostra: a cópia escolhida, ou você.</summary>
        internal GameObject Dressed => Present ? Copy.Avatar.gameObject : _session.Avatar.gameObject;

        /// <summary>A foto inteira no tom da roupa de agora. Quem chama guarda o Desfazer.</summary>
        internal bool Match(int mix) {
            Theme.Follow(Dressed);
            if (Theme.Colors == null) { Say("Não achei cores neste avatar"); return false; }
            Theme.Paint(mix, Studio.Look, Finish.Now);
            Thumb.Recolor(all => Theme.Paint(mix, all));
            return true;
        }
    }
}
