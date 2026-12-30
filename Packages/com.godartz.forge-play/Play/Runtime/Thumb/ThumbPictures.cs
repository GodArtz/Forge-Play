using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// As imagens da própria pessoa que viram peças da foto. Só entram aqui as que ela escolheu; se uma for apagada do projeto,
    /// a peça continua na lista e avisa o que falta.
    /// </summary>
    internal static class ThumbPictures {
        public const string Folder = "Assets/GodArtz/Adesivos";
        /// <summary>O lado maior de uma peça nova.</summary>
        private const float Side = 420f;

        /// <summary>Quem abre um arquivo do projeto e quem lista a pasta. Só o editor sabe.</summary>
        internal static Func<string, Texture2D> Load;
        internal static Func<string[]> List;

        private static readonly Dictionary<string, Texture2D> Known = new Dictionary<string, Texture2D>(), Shapes = new Dictionary<string, Texture2D>();

        internal static string[] All => List?.Invoke() ?? Array.Empty<string>();

        public static Texture2D Of(string path) {
            if (string.IsNullOrEmpty(path)) return null;
            if (Known.TryGetValue(path, out var t) && t != null) return t;
            t = Load?.Invoke(path);
            if (t != null) Known[path] = t;
            return t;
        }

        public static string NameOf(string path) => string.IsNullOrEmpty(path) ? "Imagem" : System.IO.Path.GetFileNameWithoutExtension(path);

        public static Vector2 SizeOf(string path) {
            var t = Of(path);
            if (t == null) return new Vector2(Side, Side) * 0.7f;
            return new Vector2(t.width, t.height) * (Side / Mathf.Max(1, Mathf.Max(t.width, t.height)));
        }

        /// <summary>Só a silhueta, em branco: dela saem o contorno e a sombra de qualquer cor.</summary>
        public static Texture2D ShapeOf(string path) {
            if (Shapes.TryGetValue(path, out var s) && s != null) return s;
            var t = Of(path);
            if (t == null) return null;
            var by = Mathf.Min(1f, 512f / Mathf.Max(t.width, t.height));
            int w = Mathf.Max(1, Mathf.RoundToInt(t.width * by)), h = Mathf.Max(1, Mathf.RoundToInt(t.height * by));
            var small = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var active = RenderTexture.active;
            Graphics.Blit(t, small);
            RenderTexture.active = small;
            s = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Forge silhueta", wrapMode = TextureWrapMode.Clamp };
            s.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(small);
            s.SetPixels32(s.GetPixels32().Select(c => new Color32(255, 255, 255, c.a)).ToArray());
            s.Apply(false);
            Gone.Hold(s);
            return Shapes[path] = s;
        }

        /// <summary>Uma imagem trocada no projeto é lida de novo.</summary>
        internal static void Forget() {
            foreach (var s in Shapes.Values) Gone.Drop(s);
            Shapes.Clear();
            Known.Clear();
        }
    }
}
