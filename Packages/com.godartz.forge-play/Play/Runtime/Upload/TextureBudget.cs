using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Memória de vídeo das texturas, contando também os materiais que só entram por animação (material swap).
    /// O total sai da conta do SDK, feita sobre um objeto de fora do avatar que usa todos esses materiais.
    /// </summary>
    public sealed class TextureBudget {
        public readonly struct Entry {
            public readonly Texture texture;
            public readonly string format;
            public readonly float mb;
            /// <summary>Nenhuma peça a usa no estado inicial; só entra por troca de material.</summary>
            public readonly bool swapOnly;
            public bool Raw => texture is Texture2D d && !GraphicsFormatUtility.IsCompressedFormat(d.format);
            public Entry(Texture texture, string format, float mb, bool swapOnly) { this.texture = texture; this.format = format; this.mb = mb; this.swapOnly = swapOnly; }
        }

        public IReadOnlyList<Entry> Textures { get; }
        /// <summary>Texturas do estado inicial, na conta do SDK.</summary>
        public float StartMb { get; }
        /// <summary>Estado inicial mais tudo o que as animações podem pôr no lugar.</summary>
        public float AllMb { get; }
        public int Materials { get; }
        public int SwapMaterials { get; }
        /// <summary>Animações que trocam material.</summary>
        public int SwapClips { get; }

        internal TextureBudget(ICollection<Material> start, ClipCatalog clips) {
            var swaps = new HashSet<Material>(clips.Materials);
            swaps.ExceptWith(start);
            Materials = start.Count;
            SwapMaterials = swaps.Count;
            SwapClips = clips.SwapClips;
            StartMb = Megabytes(start);
            AllMb = swaps.Count == 0 ? StartMb : Megabytes(start.Concat(swaps));
            var first = new HashSet<Texture>(start.SelectMany(TexturesOf));
            Textures = first.Concat(swaps.SelectMany(TexturesOf)).Distinct()
                .Select(t => new Entry(t, FormatOf(t), Size(t), !first.Contains(t))).OrderByDescending(e => e.mb).ToList();
        }

        /// <summary>Materiais das peças que vão no upload; o que está em EditorOnly fica de fora, como no SDK.</summary>
        internal static HashSet<Material> Worn(GameObject avatar) {
            var all = new HashSet<Material>();
            foreach (var r in SourceCheck.Live<Renderer>(avatar)) foreach (var m in r.sharedMaterials) if (m != null) all.Add(m);
            return all;
        }

        private static IEnumerable<Texture> TexturesOf(Material m) {
            foreach (var id in m.GetTexturePropertyNameIDs()) {
                var t = m.GetTexture(id);
                if (t != null) yield return t;
            }
        }

        private static float Megabytes(IEnumerable<Material> materials) {
            var go = new GameObject("[GodArtz Forge Texturas]") { hideFlags = HideFlags.HideAndDontSave };
            var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave, vertices = new Vector3[3], triangles = new[] { 0, 1, 2 } };
            try {
                go.SetActive(false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = materials.ToArray();
                return AvatarRank.Stats(go, false).textureMegabytes ?? 0f;
            } finally {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(mesh);
            }
        }

        private static float Size(Texture t) {
            if (t is RenderTexture) return 0f;
            var one = (float)GraphicsFormatUtility.ComputeMipChainSize(t.width, t.height, t.graphicsFormat, t.mipmapCount);
            var many = t is Cubemap ? 6 : t is Texture2DArray a ? a.depth : t is Texture3D v ? v.depth : 1;
            return one * many / (1024f * 1024f);
        }

        private static string FormatOf(Texture t) => $"{t.width}×{t.height} {(t is Texture2D d ? d.format.ToString() : t.GetType().Name)}";
    }

    /// <summary>Tudo o que as animações das camadas do avatar podem escrever. Lido uma vez por teste.</summary>
    internal sealed class ClipCatalog {
        public readonly HashSet<EditorCurveBinding> values = new HashSet<EditorCurveBinding>(), objects = new HashSet<EditorCurveBinding>();
        public readonly HashSet<Material> Materials = new HashSet<Material>();
        public int Clips { get; }
        public int SwapClips { get; }

        public ClipCatalog(AvatarRig rig) {
            var clips = new HashSet<AnimationClip>();
            foreach (var l in rig.layers) if (l.controller != null) foreach (var c in l.controller.animationClips) if (c != null) clips.Add(c);
            Clips = clips.Count;
            foreach (var c in clips) {
                foreach (var b in AnimationUtility.GetCurveBindings(c)) values.Add(b);
                var swaps = false;
                foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(c)) {
                    objects.Add(b);
                    foreach (var k in AnimationUtility.GetObjectReferenceCurve(c, b)) if (k.value is Material m) { Materials.Add(m); swaps = true; }
                }
                if (swaps) SwapClips++;
            }
        }
    }
}
