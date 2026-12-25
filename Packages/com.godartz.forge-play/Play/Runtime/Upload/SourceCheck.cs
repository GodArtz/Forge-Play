using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using VRC.Core;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDKBase;
using CType = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.ControlType;

namespace GodArtz.Forge.Play {
    public enum CheckLevel { Error, Warning, Ok, Untested }

    [Serializable]
    public struct CheckItem {
        public CheckLevel level;
        public string title, detail;
        public CheckItem(CheckLevel level, string title, string detail) { this.level = level; this.title = title; this.detail = detail; }
    }

    /// <summary>
    /// O que o painel do SDK confere no avatar antes de liberar o upload. É lido na cena, fora do Play: o SDK olha o
    /// avatar original, e não o montado. Só lê; nada é corrigido aqui.
    /// Regras: VRCSdkControlPanelAvatarBuilder.cs, do SDK instalado.
    /// </summary>
    public static class SourceCheck {
        [Serializable] private sealed class Saved { public string path, time; public List<CheckItem> items; public List<string> parts; }
        [Serializable] private sealed class Book { public List<Saved> all = new List<Saved>(); }
        private const string Key = "GodArtz.Forge.Play.SourceCheck";
        private const int IconSize = 256, TextureSize = 8192;

        /// <summary>Componentes do avatar fora de objetos EditorOnly, que o SDK remove.</summary>
        internal static IEnumerable<T> Live<T>(GameObject root) where T : Component =>
            root.GetComponentsInChildren<T>(true).Where(c => !Stripped(c.transform, root.transform));

        private static bool Stripped(Transform t, Transform root) {
            for (; t != null; t = t.parent) {
                if (t.CompareTag("EditorOnly")) return true;
                if (t == root) return false;
            }
            return false;
        }

        public static string PathOf(Transform t) =>
            t.gameObject.scene.name + "|" + (t.parent == null ? "" : PathOf(t.parent) + "/") + t.GetSiblingIndex() + ":" + t.name;

        /// <summary>Confere e guarda, para o relatório ter isto durante o Play.</summary>
        public static void Remember(IEnumerable<VRCAvatarDescriptor> avatars) {
            var book = new Book();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (var a in avatars) {
                if (a == null) continue;
                // Uma cena cheia de avatares não pode atrasar o Play.
                if (book.all.Count > 0 && watch.ElapsedMilliseconds > 700) break;
                try {
                    book.all.Add(new Saved { path = PathOf(a.transform), time = DateTime.Now.ToString("HH:mm"), items = Run(a), parts = a.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c != null).Select(c => c.GetType().Name).Distinct().ToList() });
                } catch (Exception e) {
                    Debug.LogWarning("[GodArtz Forge] Não deu para conferir " + a.name + " antes do Play: " + e.Message);
                }
            }
            SessionState.SetString(Key, JsonUtility.ToJson(book));
        }

        /// <summary>O que foi conferido antes deste Play, ou null.</summary>
        public static List<CheckItem> Recall(VRCAvatarDescriptor avatar, out string time) {
            time = null;
            var json = SessionState.GetString(Key, "");
            if (json == "") return null;
            var path = PathOf(avatar.transform);
            var saved = JsonUtility.FromJson<Book>(json).all.Find(s => s.path == path);
            time = saved?.time;
            return saved?.items;
        }

        /// <summary>Os componentes que o avatar tinha antes do Play. Alguns somem quando ele é montado.</summary>
        internal static IReadOnlyList<string> Parts(VRCAvatarDescriptor avatar) {
            var json = SessionState.GetString(Key, "");
            var path = PathOf(avatar.transform);
            return (json == "" ? null : JsonUtility.FromJson<Book>(json).all.Find(s => s.path == path)?.parts) ?? new List<string>();
        }

        public static List<CheckItem> Run(VRCAvatarDescriptor avatar) {
            var list = new List<CheckItem>();
            var root = avatar.gameObject;

            void Found(CheckLevel bad, string title, IEnumerable<string> names, string why, string fine = "") {
                var all = names.Distinct().ToList();
                list.Add(all.Count == 0 ? new CheckItem(CheckLevel.Ok, title, fine) : new CheckItem(bad, title, $"{why} {Names(all)}"));
            }

            // Malhas
            var meshes = Live<SkinnedMeshRenderer>(root).Select(r => r.sharedMesh).Concat(Live<MeshFilter>(root).Select(f => f.sharedMesh)).Where(m => m != null).Distinct().ToList();
            var models = meshes.Select(m => (mesh: m, importer: AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(m)) as ModelImporter)).Where(m => m.importer != null).ToList();
            Found(CheckLevel.Error, "Mesh Read/Write", models.Where(m => !m.importer.isReadable).Select(m => m.mesh.name), "Desligado na importação do modelo; o SDK não deixa enviar:", $"{models.Count} malhas de modelo conferidas.");
            var legacy = typeof(ModelImporter).GetProperty("legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (legacy != null) Found(CheckLevel.Error, "Normais dos blendshapes", models.Where(m => m.importer.importBlendShapeNormals == ModelImporterNormals.Calculate && !(bool)legacy.GetValue(m.importer)).Select(m => m.mesh.name), "Em \"Calculate\" sem \"Legacy Blendshape Normals\"; o SDK não deixa enviar:");

            // Texturas
            var textures = TextureBudget.Worn(root).SelectMany(m => m.GetTexturePropertyNameIDs().Select(m.GetTexture)).Where(t => t != null).Distinct()
                .Select(t => (texture: t, importer: AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) as TextureImporter)).Where(t => t.importer != null).ToList();
            Found(CheckLevel.Error, "Streaming Mip Maps", textures.Where(t => t.importer.mipmapEnabled && !t.importer.streamingMipmaps).Select(t => t.texture.name), "Desligado em texturas com mipmap; o SDK não deixa enviar:", $"{textures.Count} texturas conferidas.");
            Found(CheckLevel.Error, "Tamanho das texturas", textures.Where(t => t.importer.maxTextureSize > TextureSize).Select(t => t.texture.name), $"Tamanho máximo acima de {TextureSize}; o SDK não deixa enviar:");

            Menu(avatar, Found);
            Body(avatar, list, Found);

            // Som
            var sounds = Live<AudioSource>(root).Select(a => a.clip).Concat(Controllers(avatar).SelectMany(c => c.GetBehaviours<VRC_AnimatorPlayAudio>()).Where(b => b.Clips != null).SelectMany(b => b.Clips));
            Found(CheckLevel.Error, "Áudio em segundo plano", sounds.Where(c => c != null && c.loadType == AudioClipLoadType.DecompressOnLoad && !c.loadInBackground).Select(c => c.name), "\"Decompress On Load\" sem \"Load In Background\"; o SDK não deixa enviar:");

            // Componentes
            Found(CheckLevel.Error, "Componentes proibidos", VRC.SDK3.Validation.AvatarValidation.FindIllegalComponents(root).Where(c => c != null && c.GetType().Name != "PipelineSaver" && c.GetType().Name != "ParentChangeDetector").Select(c => c.GetType().Name), "O jogo os remove, e o SDK pede para tirar antes de enviar:");
            Found(CheckLevel.Warning, "Scripts perdidos", root.GetComponentsInChildren<Transform>(true).Where(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0).Select(t => t.name), "Há componente sem script em:");
            var global = root.GetComponentsInChildren<VRCPhysBoneColliderBase>(true).Where(c => c.globalCollision != VRCPhysBoneBase.AdvancedBool.False).Select(c => c.name).ToList();
            var max = VRC.SDKBase.Validation.AvatarValidation.MAX_AVD_GLOBAL_COLLIDERS_PER_AVATAR;
            list.Add(new CheckItem(global.Count > max ? CheckLevel.Error : CheckLevel.Ok, "Colisores globais de PhysBone", $"{global.Count} de {max}."));
            Found(CheckLevel.Warning, "Constraints do Unity", root.GetComponentsInChildren<IConstraint>(true).OfType<Component>().Select(c => c.name), "O SDK recomenda trocar pelas do VRChat (no mobile é obrigatório):");
            var particles = root.GetComponentsInChildren<ParticleSystem>(true);
            Found(CheckLevel.Error, "Partículas e rastros", particles.Where(p => p.main.stopAction == ParticleSystemStopAction.Destroy || p.main.stopAction == ParticleSystemStopAction.Disable && p.gameObject == root).Select(p => p.name)
                .Concat(root.GetComponentsInChildren<TrailRenderer>(true).Where(t => t.autodestruct).Select(t => t.name)), "Configurados para se destruir ou desligar a raiz ao parar; o SDK não aceita:");

            Defaults(avatar, list);
            // Ids do SDK
            var ids = root.GetComponentsInChildren<PipelineManager>(true);
            list.Add(ids.Length == 1 && ids[0].gameObject == root ? new CheckItem(CheckLevel.Ok, "Pipeline Manager", "") :
                new CheckItem(CheckLevel.Error, "Pipeline Manager", ids.Length == 0 ? "Falta o componente na raiz do avatar." : ids.Length == 1 ? "Está fora da raiz do avatar." : $"São {ids.Length}; só pode haver um, na raiz."));
            return list;
        }

        private static IEnumerable<AnimatorController> Controllers(VRCAvatarDescriptor avatar) =>
            !avatar.customizeAnimationLayers || avatar.baseAnimationLayers == null ? Enumerable.Empty<AnimatorController>() : avatar.baseAnimationLayers.Select(l => l.animatorController as AnimatorController).Where(c => c != null).Distinct();

        private delegate void Finder(CheckLevel bad, string title, IEnumerable<string> names, string why, string fine = "");

        private static void Menu(VRCAvatarDescriptor avatar, Finder found) {
            VRCExpressionsMenu menu = avatar.expressionsMenu;
            var list = avatar.expressionParameters;
            var missing = new List<string>();
            if (menu != null != (list != null)) missing.Add(menu == null ? "Expressions Menu" : "Expression Parameters");
            found(CheckLevel.Error, "Menu e parâmetros no descritor", missing, "Um está preenchido e o outro não; o SDK não deixa enviar. Falta:");
            var menus = new List<VRCExpressionsMenu>();
            Walk(menu, menus);
            var controls = menus.Where(m => m.controls != null).SelectMany(m => m.controls).ToList();
            var icons = controls.Select(c => c.icon).Concat(controls.Where(c => c.labels != null).SelectMany(c => c.labels.Select(l => l.icon))).Where(i => i != null).Distinct();
            found(CheckLevel.Error, "Ícones do menu", icons.Where(BadIcon).Select(i => i.name), $"Acima de {IconSize} px ou sem compressão; o SDK não deixa enviar:");
            if (menu == null || list == null) return;
            var names = controls.Select(c => c.parameter).Concat(controls.Where(c => c.subParameters != null).SelectMany(c => c.subParameters)).Where(p => p != null && !string.IsNullOrEmpty(p.name)).Select(p => p.name);
            found(CheckLevel.Error, "Parâmetros usados no menu original", names.Where(n => list.FindParameter(n) == null), "O menu usa, mas não estão em Expression Parameters; o SDK não deixa enviar:");
            var flat = controls.Where(c => c.type >= CType.TwoAxisPuppet && c.subParameters != null).Where(c => c.subParameters.Any(p => p != null && !string.IsNullOrEmpty(p.name) && list.FindParameter(p.name)?.valueType == VRCExpressionParameters.ValueType.Bool));
            found(CheckLevel.Error, "Puppets com o tipo certo", flat.Select(c => MenuNavigator.Clean(c.name)), "Girar ou arrastar pede Float, mas o parâmetro é Bool:");
        }

        internal static void Walk(VRCExpressionsMenu menu, List<VRCExpressionsMenu> seen) {
            if (menu == null || seen.Contains(menu)) return;
            seen.Add(menu);
            if (menu.controls == null) return;
            foreach (var c in menu.controls) if (c.type == CType.SubMenu) Walk(c.subMenu, seen);
        }

        private static bool BadIcon(Texture2D t) {
            if (!(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) is TextureImporter i)) return false;
            var s = i.GetDefaultPlatformTextureSettings();
            return (t.width > IconSize || t.height > IconSize) && s.maxTextureSize > IconSize || s.textureCompression == TextureImporterCompression.Uncompressed;
        }

        private static void Body(VRCAvatarDescriptor avatar, List<CheckItem> list, Finder found) {
            found(CheckLevel.Error, "Malha dos visemas", avatar.lipSync == VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShape && avatar.VisemeSkinnedMesh == null ? new[] { "Face Mesh" } : new string[0], "O descritor usa visemas, mas falta escolher:");
            var a = avatar.GetComponent<Animator>();
            if (a == null) { list.Add(new CheckItem(CheckLevel.Error, "Animator", "O avatar não tem Animator.")); return; }
            if (!a.isHuman) { list.Add(new CheckItem(CheckLevel.Warning, "Esqueleto", "Não é humanoide: as animações padrão do VRChat não tocam.")); return; }
            // Com o avatar desligado, ou um prefab fora da cena, o Animator não entrega os ossos.
            var needed = new[] {
                (HumanBodyBones.Head, "cabeça"), (HumanBodyBones.Neck, "pescoço"), (HumanBodyBones.Chest, "peito"), (HumanBodyBones.Spine, "coluna"), (HumanBodyBones.Hips, "quadril"),
                (HumanBodyBones.LeftShoulder, "ombro esquerdo"), (HumanBodyBones.RightShoulder, "ombro direito"), (HumanBodyBones.LeftUpperArm, "braço esquerdo"), (HumanBodyBones.RightUpperArm, "braço direito"),
                (HumanBodyBones.LeftHand, "mão esquerda"), (HumanBodyBones.RightHand, "mão direita"), (HumanBodyBones.LeftFoot, "pé esquerdo"), (HumanBodyBones.RightFoot, "pé direito"),
            };
            found(CheckLevel.Error, "Ossos obrigatórios", needed.Where(n => a.GetBoneTransform(n.Item1) == null).Select(n => n.Item2), "Sem mapeamento no humanoide:");
            var arm = a.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            if (arm == null) return;
            var h = arm.position.y - avatar.transform.position.y;
            list.Add(new CheckItem(h < 0.2f ? CheckLevel.Error : h > 5f ? CheckLevel.Warning : CheckLevel.Ok, "Altura", $"Ombros a {h.ToString("0.00", AvatarRank.Culture)} m; o SDK pede de 0,20 a 5 m."));
        }

        /// <summary>Mistura de Write Defaults no mesmo controller, com as exceções do SDK: camada aditiva e Direct Blend Tree.</summary>
        private static void Defaults(VRCAvatarDescriptor avatar, List<CheckItem> list) {
            var mixed = new List<string>();
            foreach (var c in Controllers(avatar)) {
                int on = 0, off = 0;
                foreach (var l in c.layers) if (l.blendingMode != AnimatorLayerBlendingMode.Additive && l.stateMachine != null) Count(l.stateMachine, ref on, ref off);
                if (on > 0 && off > 0) mixed.Add($"{c.name} ({on} ligados, {off} desligados)");
            }
            list.Add(mixed.Count == 0 ? new CheckItem(CheckLevel.Ok, "Write Defaults", "Sem mistura.") : new CheckItem(CheckLevel.Warning, "Write Defaults", "Misturado no mesmo controller: " + Names(mixed) + " O VRCFury pode corrigir isto na montagem."));
        }

        private static void Count(AnimatorStateMachine m, ref int on, ref int off) {
            foreach (var s in m.states) {
                if (s.state == null || s.state.motion is BlendTree t && t.blendType == BlendTreeType.Direct) continue;
                if (s.state.writeDefaultValues) on++; else off++;
            }
            foreach (var c in m.stateMachines) if (c.stateMachine != null) Count(c.stateMachine, ref on, ref off);
        }

        internal static string Names(IReadOnlyList<string> all, int most = 6) =>
            string.Join(", ", all.Take(most)) + (all.Count > most ? $" e mais {all.Count - most}." : ".");
    }
}
