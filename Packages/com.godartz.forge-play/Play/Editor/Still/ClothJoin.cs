using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Junta a roupa ao corpo numa cópia do avatar, para ela seguir a pose sem montar o avatar inteiro.
    /// Lê o que o VRCFury e o Modular Avatar já dizem na cena e só troca o pai dos ossos. Nada é gravado em arquivo.
    /// </summary>
    internal static class ClothJoin {
        internal const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public sealed class Report {
            public int links, bones;
            /// <summary>Ligações que não foram entendidas, com o motivo.</summary>
            public readonly List<string> missed = new List<string>();
        }

        private struct Pair {
            public Transform from, to;
            public bool place, turn;
            /// <summary>Tamanho em relação ao osso novo. Zero: fica como está.</summary>
            public float size;
        }

        /// <param name="bones">Os ossos do corpo, achados antes de qualquer mudança.</param>
        public static Report Join(Transform root, IReadOnlyDictionary<HumanBodyBones, Transform> bones) {
            var report = new Report();
            var pairs = new List<Pair>();
            foreach (var c in root.GetComponentsInChildren<MonoBehaviour>(true)) {
                if (c == null) continue;
                var kind = c.GetType().FullName;
                try {
                    var before = pairs.Count;
                    if (kind == "VF.Model.VRCFury") Fury(c, root, bones, pairs);
                    else if (kind == "nadena.dev.modular_avatar.core.ModularAvatarMergeArmature") Merge(c, pairs);
                    else if (kind == "nadena.dev.modular_avatar.core.ModularAvatarBoneProxy") Proxy(c, pairs);
                    if (pairs.Count > before) report.links++;
                } catch (Exception e) when (e is MissingMemberException || e is InvalidCastException || e is NullReferenceException || e is TargetInvocationException || e is ArgumentException) {
                    // Outra versão da ferramenta: a peça fica onde está, e a janela avisa.
                    report.missed.Add(c.name + ": " + (e.InnerException ?? e).Message);
                }
            }
            foreach (var p in pairs) {
                // Um osso não pode virar filho de si mesmo nem de um filho dele.
                if (p.from == null || p.to == null || p.from == p.to || p.to.IsChildOf(p.from)) continue;
                p.from.SetParent(p.to, true);
                if (p.place) p.from.localPosition = Vector3.zero;
                if (p.turn) p.from.localRotation = Quaternion.identity;
                if (p.size > 0f) p.from.localScale = Vector3.one * p.size;
                report.bones++;
            }
            return report;
        }

        internal static object Get(object of, string name) {
            var t = of.GetType();
            var f = t.GetField(name, Any);
            if (f != null) return f.GetValue(of);
            var p = t.GetProperty(name, Any) ?? throw new MissingFieldException(t.Name, name);
            return p.GetValue(of);
        }

        // VRCFury --------------------------------------------------------------------------

        private static void Fury(MonoBehaviour c, Transform root, IReadOnlyDictionary<HumanBodyBones, Transform> bones, List<Pair> pairs) {
            var all = c.GetType().GetMethod("GetAllFeatures", Any) ?? throw new MissingMethodException("GetAllFeatures");
            foreach (var link in (IEnumerable)all.Invoke(c, null)) {
                if (link == null || link.GetType().Name != "ArmatureLink") continue;
                var prop = Get(link, "propBone") as GameObject;
                if (prop == null) continue;
                Transform to = null;
                foreach (var way in (IEnumerable)Get(link, "linkTo")) if ((to = Resolve(way, root, bones)) != null) break;
                if (to == null) throw new ArgumentException("osso de destino não encontrado");
                bool recursive = (bool)Get(link, "recursive"), place = (bool)Get(link, "alignPosition"), turn = (bool)Get(link, "alignRotation"), size = (bool)Get(link, "alignScale");
                var cut = Get(link, "removeBoneSuffix") as string;
                if (string.IsNullOrWhiteSpace(cut)) cut = prop.name != to.name && prop.name.Contains(to.name) ? prop.name.Replace(to.name, "") : "";
                Walk(prop.transform, to, n => cut == "" ? n : n.Replace(cut, ""), recursive, place, turn, size ? Scale(link, prop.transform, to, recursive) : 0f, pairs);
            }
        }

        /// <summary>Roupa feita em centímetros num corpo em metros: a diferença é uma potência de dez.</summary>
        private static float Scale(object link, Transform prop, Transform to, bool recursive) {
            if (!(bool)Get(link, "autoScaleFactor")) return (float)Get(link, "skinRewriteScalingFactor");
            if (!recursive) return 1f;
            var ratio = Mathf.Abs(prop.lossyScale.x / Mathf.Max(0.000001f, Mathf.Abs(to.lossyScale.x)));
            if (!(bool)Get(link, "scalingFactorPowersOf10Only")) return ratio;
            var log = Mathf.Log10(ratio);
            var part = Mathf.Repeat(log, 1f);
            return Mathf.Pow(10f, part > 0.75f ? Mathf.Ceil(log) : Mathf.Floor(log));
        }

        private static Transform Resolve(object way, Transform root, IReadOnlyDictionary<HumanBodyBones, Transform> bones) {
            Transform at;
            if ((bool)Get(way, "useBone")) { if (!bones.TryGetValue((HumanBodyBones)Get(way, "bone"), out at)) return null; }
            else if ((bool)Get(way, "useObj")) at = Get(way, "obj") is GameObject g && g != null ? g.transform : null;
            else at = root;
            var offset = Get(way, "offset") as string;
            return at == null || string.IsNullOrWhiteSpace(offset) ? at : at.Find(offset);
        }

        /// <summary>O osso da peça vai para o do corpo; os filhos com o mesmo nome vão junto, cada um para o seu.</summary>
        private static void Walk(Transform from, Transform to, Func<string, string> name, bool recursive, bool place, bool turn, float size, List<Pair> pairs) {
            pairs.Add(new Pair { from = from, to = to, place = place, turn = turn, size = size });
            if (!recursive) return;
            foreach (Transform child in from) {
                var clean = name(child.name);
                var match = string.IsNullOrEmpty(clean) ? null : to.Cast<Transform>().FirstOrDefault(t => t.name == clean && t != from);
                if (match != null) Walk(child, match, name, true, place, turn, size, pairs);
            }
        }

        // Modular Avatar -------------------------------------------------------------------

        private static void Merge(MonoBehaviour c, List<Pair> pairs) {
            var to = Get(c, "mergeTargetObject") as GameObject;
            if (to == null) throw new ArgumentException("destino não encontrado");
            string prefix = Get(c, "prefix") as string ?? "", suffix = Get(c, "suffix") as string ?? "";
            string Name(string n) => n.Length > prefix.Length + suffix.Length && n.StartsWith(prefix, StringComparison.Ordinal) && n.EndsWith(suffix, StringComparison.Ordinal)
                ? n.Substring(prefix.Length, n.Length - prefix.Length - suffix.Length) : "";
            // O objeto da peça vai inteiro: o que não tem par no corpo continua filho dele.
            Walk(c.transform, to.transform, Name, true, false, false, 0f, pairs);
        }

        private static void Proxy(MonoBehaviour c, List<Pair> pairs) {
            var to = Get(c, "target") as Transform;
            if (to == null) throw new ArgumentException("osso de destino não encontrado");
            var mode = Get(c, "attachmentMode").ToString();
            var root = mode == "AsChildAtRoot";
            pairs.Add(new Pair { from = c.transform, to = to, place = root || mode == "AsChildKeepRotation", turn = root || mode == "AsChildKeepPosition" });
        }
    }
}
