using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.ScriptableObjects;
using CType = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.ControlType;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O que o avatar tem, para os selos da thumbnail. Só entra o que dá para provar lendo o avatar; o resto você liga à mão.
    /// Os desenhos dos selos são genéricos: nenhum usa o logotipo de quem fez o sistema.
    /// </summary>
    public static class AvatarTraits {
        public static readonly (string id, string name)[] All = {
            ("face", "Face Tracking"), ("loco", "GoGo Loco"), ("sps", "SPS"), ("bones", "PhysBones"), ("touch", "Contatos"), ("quest", "Quest"), ("audio", "AudioLink"),
            ("toggle", "Toggles"), ("clothes", "Roupas"), ("color", "Cores"), ("dance", "Danças"), ("body", "Full Body"), ("pc", "PC"), ("new", "Novo")
        };

        private static readonly Dictionary<string, string> Why = new Dictionary<string, string>();
        private static PlaySession _of;

        public static string Name { get; private set; } = "Avatar";
        public static bool Has(string id) => Why.ContainsKey(id);
        /// <summary>De onde veio a conclusão, ou por que não veio.</summary>
        public static string Reason(string id) => Why.TryGetValue(id, out var w) ? w :
            id == "quest" ? "Não achei sinal. Ligue se você envia a versão Quest" : id == "body" || id == "new" ? "Não dá para saber pelo avatar. Ligue se quiser" : "Não achei no avatar. Ligue se eu errei";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() { Why.Clear(); _of = null; Name = "Avatar"; }

        /// <summary>Lê uma vez por teste. Responde se leu agora.</summary>
        public static bool Look(PlaySession s) {
            if (s == null || _of == s) return false;
            _of = s;
            Why.Clear();
            Name = Nice(s.Avatar.name);
            Read(s.Avatar, s.Params.All.Select(p => MenuAudit.Nice(p.name)).ToList(), SourceCheck.Parts(s.Avatar), s.PhysBones, s.Avatar.customExpressions ? new[] { (s.Avatar.expressionsMenu, "") } : new (VRCExpressionsMenu, string)[0], new (string, bool)[0]);
            return true;
        }

        /// <summary>Fora do Play o avatar ainda não foi montado: lê tudo o que os objetos dele apontam, também pelo VRCFury e pelo Modular Avatar.</summary>
        internal static void Look(VRC.SDK3.Avatars.Components.VRCAvatarDescriptor a) {
            _of = null;
            Why.Clear();
            Name = Nice(a.name);
            var all = EditorUtility.CollectDependencies(new Object[] { a.gameObject });
            var names = all.OfType<VRCExpressionParameters>().Where(p => p.parameters != null).SelectMany(p => p.parameters).Where(p => p != null).Select(p => p.name)
                .Concat(all.OfType<UnityEditor.Animations.AnimatorController>().SelectMany(c => c.parameters).Select(p => p.name)).Where(n => !string.IsNullOrEmpty(n)).Select(MenuAudit.Nice).Distinct().ToList();
            var menus = all.OfType<VRCExpressionsMenu>().ToList();
            // Só os de cima: os outros são abertos por eles.
            var under = new HashSet<VRCExpressionsMenu>(menus.Where(m => m.controls != null).SelectMany(m => m.controls).Where(c => c != null && c.subMenu != null).Select(c => c.subMenu));
            // O caminho no menu decide o selo, e quem o dá é cada peça do VRCFury ou do Modular Avatar.
            var place = new Dictionary<VRCExpressionsMenu, string>();
            var items = new List<(string path, bool toggle)>();
            foreach (var c in a.GetComponentsInChildren<MonoBehaviour>(true)) {
                if (c == null) continue;
                var type = c.GetType().Name;
                if (type == "VRCFury") {
                    using var saved = new SerializedObject(c);
                    var it = saved.FindProperty("content");
                    if (it == null) continue;
                    var kind = it.managedReferenceFullTypename;
                    if (kind.EndsWith(".Toggle")) items.Add((it.FindPropertyRelative("name")?.stringValue ?? "", true));
                    var list = kind.EndsWith(".FullController") ? it.FindPropertyRelative("menus") : null;
                    for (var i = 0; list != null && i < list.arraySize; i++) {
                        var one = list.GetArrayElementAtIndex(i);
                        if (one.FindPropertyRelative("menu.objRef")?.objectReferenceValue is VRCExpressionsMenu m) place[m] = one.FindPropertyRelative("prefix")?.stringValue ?? "";
                    }
                } else if (type == "ModularAvatarMenuItem") {
                    using var saved = new SerializedObject(c);
                    var kind = saved.FindProperty("Control.type");
                    // O nome do item é o do objeto, dentro dos objetos que são submenu.
                    if (kind != null && kind.intValue != (int)CType.SubMenu) items.Add((c.transform.parent != null ? c.transform.parent.name + "/" + c.name : c.name, kind.intValue == (int)CType.Toggle));
                }
            }
            Read(a, names, a.GetComponentsInChildren<Component>(true).Where(c => c != null).Select(c => c.GetType().Name).Distinct().ToList(), a.GetComponentsInChildren<VRCPhysBoneBase>(true).Length, menus.Where(m => !under.Contains(m) || place.ContainsKey(m)).Select(m => (m, place.TryGetValue(m, out var at) ? at : "")), items);
        }

        private static void Read(VRC.SDK3.Avatars.Components.VRCAvatarDescriptor avatar, List<string> names, IReadOnlyList<string> parts, int bones, IEnumerable<(VRCExpressionsMenu menu, string at)> menus, IEnumerable<(string path, bool toggle)> items) {
            var face = names.Count(n => n.StartsWith("v2/") || n.StartsWith("FT/v2/"));
            if (face > 0) Why["face"] = $"{face} parâmetros de rosto";
            var go = names.Count(n => n.StartsWith("Go/"));
            if (go > 0) Why["loco"] = $"{go} parâmetros Go/";

            var contacts = avatar.GetComponentsInChildren<ContactBase>(true);
            var sps = contacts.Count(c => c.collisionTags != null && c.collisionTags.Any(t => t != null && (t.StartsWith("TPS_") || t.StartsWith("SPS"))));
            if (sps > 0) Why["sps"] = $"{sps} contatos de SPS";
            else if (parts.Any(p => p.StartsWith("VRCFuryHaptic"))) Why["sps"] = "Peça de SPS do VRCFury";
            var touch = contacts.OfType<ContactReceiver>().Count(c => c.collisionTags == null || !c.collisionTags.Any(t => t != null && (t.StartsWith("TPS_") || t.StartsWith("SPS"))));
            if (touch > 0) Why["touch"] = touch == 1 ? "1 contato que reage a toque" : $"{touch} contatos que reagem a toque";
            if (bones > 0) Why["bones"] = $"{bones} PhysBones";

            var paints = avatar.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToList();
            var audio = paints.Count(Hears);
            if (audio > 0) Why["audio"] = audio == 1 ? "1 material com AudioLink ligado" : $"{audio} materiais com AudioLink ligado";
            if (paints.Count > 0 && paints.All(m => m.shader != null && m.shader.name.StartsWith("VRChat/Mobile"))) Why["quest"] = "Todos os materiais são de celular";
            else if (parts.Any(p => p == "AvatarConverterSettings" || p == "PlatformTargetSettings")) Why["quest"] = "Tem o conversor do VRCQuestTools";
            else if (avatar.GetComponentsInChildren<Renderer>(true).Length > 0 && EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android) Why["quest"] = "O projeto está em Android";
            else Why["pc"] = "Projeto em Windows, com shaders de PC";

            int toggles = 0, clothes = 0, colors = 0, dances = 0;
            void Walk(VRCExpressionsMenu menu, string at, List<VRCExpressionsMenu> above) {
                if (menu == null || menu.controls == null || above.Contains(menu)) return;
                above.Add(menu);
                foreach (var c in menu.controls) {
                    var path = at + "/" + MenuNavigator.Clean(c.name).ToLowerInvariant();
                    if (c.type == CType.SubMenu) { Walk(c.subMenu, path, above); continue; }
                    Count(path, c.type == CType.Toggle);
                }
                above.RemoveAt(above.Count - 1);
            }
            void Count(string path, bool toggle) {
                // Os itens de outros sistemas têm o selo deles.
                if (Any(path, "face tracking", "facetracking", "gogo", "sps")) return;
                if (toggle) toggles++;
                if (Any(path, "cloth", "roupa", "outfit", "wardrobe", "vest")) clothes++;
                if (Any(path, "color", "colour", "cores", "hue", "/cor")) colors++;
                if (Any(path, "dance", "dança", "emote")) dances++;
            }
            foreach (var (path, toggle) in items) Count("/" + path.ToLowerInvariant(), toggle);
            foreach (var (m, at) in menus) Walk(m, at == "" ? "" : "/" + at.ToLowerInvariant(), new List<VRCExpressionsMenu>());
            if (toggles > 0) Why["toggle"] = $"{toggles} no menu, fora os de rosto";
            if (clothes > 1) Why["clothes"] = $"{clothes} itens de roupa no menu";
            if (colors > 0) Why["color"] = colors == 1 ? "1 item de cor no menu" : $"{colors} itens de cor no menu";
            if (dances > 0) Why["dance"] = dances == 1 ? "1 item de dança no menu" : $"{dances} itens de dança no menu";
        }

        private static bool Any(string text, params string[] words) => words.Any(text.Contains);

        /// <summary>Poiyomi, lilToon e outros guardam o AudioLink ligado num número do material, mesmo com o shader travado.</summary>
        private static bool Hears(Material m) {
            if (m.shader != null && m.shader.name.Contains("AudioLink")) return true;
            using var saved = new SerializedObject(m);
            var floats = saved.FindProperty("m_SavedProperties.m_Floats");
            var count = floats != null ? floats.arraySize : 0;
            if (count == 0) return false;
            // Um passo de cada vez: pedir cada número pela posição recomeçaria a lista do início, e um material tem milhares.
            var at = floats.GetArrayElementAtIndex(0);
            for (var i = 0; i < count; i++) {
                at.Next(true);
                var name = at.stringValue;
                at.Next(false);
                if ((name == "_EnableAudioLink" || name == "_UseAudioLink" || name == "_AudioLinkEnable") && at.floatValue > 0.5f) return true;
                at.Next(false);
            }
            return false;
        }

        /// <summary>O nome do objeto sem versão nem sobras de prefab.</summary>
        private static string Nice(string name) {
            name = System.Text.RegularExpressions.Regex.Replace(name, @"\(Clone\)|\[.*?\]|\(.*?\)|[_ ]*[vV]?\d+(\.\d+)+", "");
            // "Azu_V1.0.1 Azu_V1.0.1 [ Prefab ]" vira "Azu".
            name = string.Join(" ", name.Replace('_', ' ').Split(' ').Where(w => w != "").Distinct());
            return name == "" ? "Avatar" : name;
        }
    }
}
