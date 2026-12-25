using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Objeto na cena que liga o teste sozinho quando o Play é apertado e mostra o menu no Inspector.
    /// Não faz parte do avatar e nunca vai no upload.
    /// </summary>
    [AddComponentMenu("GodArtz/Forge Play"), DisallowMultipleComponent]
    public sealed class ForgePlayer : MonoBehaviour, IEditorOnly {
        [Tooltip("Avatar a testar. Vazio: usa o primeiro avatar ativo da cena.")]
        public VRCAvatarDescriptor avatar;
        [Tooltip("Já começa em primeira pessoa, andando.")]
        public bool startWalking;
    }
}
