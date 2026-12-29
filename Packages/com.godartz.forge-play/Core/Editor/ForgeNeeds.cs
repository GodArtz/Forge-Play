#if !FORGE_VRC_AVATARS
using UnityEditor;
using UnityEngine;

namespace GodArtz.Forge {
    /// <summary>Com um SDK antigo o Forge Play fica desligado, para não dar erro no projeto. Aqui ele diz o que falta.</summary>
    [InitializeOnLoad]
    internal static class ForgeNeeds {
        private const string Said = "GodArtz Forge Play needs the VRChat Avatars SDK 3.10.6 or newer. Update VRChat SDK - Avatars in the VCC, under Manage Project.\n\nPrecisa do SDK de avatares do VRChat 3.10.6 ou mais novo. Atualize o VRChat SDK - Avatars pelo VCC, em Manage Project.";

        static ForgeNeeds() {
            if (SessionState.GetBool("GodArtz.Forge.Needs", false)) return;
            SessionState.SetBool("GodArtz.Forge.Needs", true);
            Debug.LogWarning(Said);
        }

        [MenuItem("GodArtz/Forge Play/Update the SDK to use it")]
        private static void Tell() => EditorUtility.DisplayDialog("Forge Play", Said, "OK");
    }
}
#endif
