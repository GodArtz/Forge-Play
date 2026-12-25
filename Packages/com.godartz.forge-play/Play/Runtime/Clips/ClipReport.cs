using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>O que um clipe do projeto faz neste avatar: se serve, o que ignora e o que pode esconder.</summary>
    public sealed class ClipReport {
        /// <summary>Por que não dá para tocar, ou null.</summary>
        public string refuse;
        public readonly List<string> notes = new List<string>();

        public static ClipReport Of(AnimationClip clip, Animator animator) {
            var r = new ClipReport();
            if (clip.legacy) { r.refuse = "É uma animação Legacy, que o Animator não toca."; return r; }
            var root = animator.gameObject;
            var body = new HashSet<Transform>();
            if (animator.isHuman)
                for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++) if (animator.GetBoneTransform(b) is Transform t && t != null) body.Add(t);

            var all = AnimationUtility.GetCurveBindings(clip);
            var missing = new HashSet<string>();
            var ignored = new HashSet<string>();
            var hides = new List<string>();
            var works = AnimationUtility.GetObjectReferenceCurveBindings(clip).Count(b => Found(root, b, missing));
            foreach (var b in all) {
                if (b.type == typeof(Animator)) continue; // músculos e parâmetros
                if (!Found(root, b, missing)) continue;
                var t = root.transform.Find(b.path);
                if (b.path == "") t = root.transform;
                if (b.type == typeof(Transform) && body.Contains(t)) { ignored.Add(t.name); continue; }
                works++;
                if (Hides(clip, b) && !hides.Contains(t.name)) hides.Add(t.name);
            }
            if (clip.humanMotion && !animator.isHuman) r.refuse = "É uma animação de humanoide, e este avatar é Genérico.";
            else if (!clip.humanMotion && works == 0)
                r.refuse = ignored.Count > 0 ? "É uma animação Genérica, que gira os ossos direto, e este avatar é Humanoide. No arquivo de origem, mude Rig para Humanoid."
                    : missing.Count > 0 ? $"Foi feita para outro rig: nada do que ela mexe existe neste avatar (por exemplo, \"{missing.First()}\")."
                    : "O clipe está vazio.";
            if (r.refuse != null) return r;
            r.notes.Add(clip.humanMotion ? "Humanoide: move o corpo." + (works > 0 ? $" Também muda {works} propriedades do avatar." : "") : $"Não move o corpo: muda {works} propriedades (rosto, objetos ou materiais).");
            if (hides.Count > 0) r.notes.Add("Pode esconder: " + Some(hides) + ".");
            if (missing.Count > 0) r.notes.Add($"{missing.Count} objetos não existem neste avatar e serão ignorados: " + Some(missing) + ".");
            if (ignored.Count > 0) r.notes.Add("Ignora o giro direto destes ossos, que no Humanoide são dos músculos: " + Some(ignored) + ".");
            return r;
        }

        private static string Some(ICollection<string> names) => string.Join(", ", names.Take(4)) + (names.Count > 4 ? $" e mais {names.Count - 4}" : "");

        private static bool Found(GameObject root, EditorCurveBinding b, HashSet<string> missing) {
            if (AnimationUtility.GetAnimatedObject(root, b) != null) return true;
            missing.Add(b.path == "" ? b.propertyName : b.path);
            return false;
        }

        private static bool Hides(AnimationClip clip, EditorCurveBinding b) {
            var off = b.propertyName == "m_IsActive" || b.propertyName == "m_Enabled" && typeof(Renderer).IsAssignableFrom(b.type);
            if (!off && !b.propertyName.StartsWith("m_LocalScale")) return false;
            var curve = AnimationUtility.GetEditorCurve(clip, b);
            return curve != null && curve.keys.Any(k => off ? k.value < 0.5f : Mathf.Abs(k.value) < 0.01f);
        }
    }

    /// <summary>Guarda dois visuais (roupas, cores, acessórios) e troca entre eles com o movimento no mesmo quadro.</summary>
    public sealed class LookCompare {
        private const string Source = "Comparar";
        private readonly PlaySession _session;
        private readonly Dictionary<ForgeParam, float>[] _looks = new Dictionary<ForgeParam, float>[2];

        public int Shown { get; private set; } = -1;
        public bool Has(int i) => _looks[i] != null;

        internal LookCompare(PlaySession session) => _session = session;

        public void Save(int i) {
            var look = new Dictionary<ForgeParam, float>();
            // Parâmetros de pose ficam de fora: trocar a roupa não pode mexer no corpo.
            foreach (var p in _session.Params.All)
                if (p.declared && !p.builtin && p.UsedByAnimator && !p.DrivenByAnimation && !_session.Rig.UsedByBody(p)) look[p] = p.Value;
            _looks[i] = look;
            Shown = i;
        }

        public void Show(int i) {
            if (!Has(i)) return;
            foreach (var l in _looks[i]) _session.Params.Set(l.Key, l.Value, Source);
            Shown = i;
        }
    }
}
