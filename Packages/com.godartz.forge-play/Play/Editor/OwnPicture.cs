using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>A imagem que a pessoa escolheu para pôr na foto. Nada entra no projeto sem ela escolher.</summary>
    internal static class OwnPicture {
        private static readonly string[] Ends = { ".png", ".jpg", ".jpeg", ".tga", ".psd" };
        internal static bool Reads(string file) => Ends.Contains(Path.GetExtension(file).ToLowerInvariant());

        /// <summary>As que já estão na pasta, da mais nova para a mais antiga.</summary>
        internal static string[] Files() => !Directory.Exists(ThumbPictures.Folder) ? Array.Empty<string>()
            : new DirectoryInfo(ThumbPictures.Folder).GetFiles().Where(f => Reads(f.Name)).OrderByDescending(f => f.CreationTimeUtc).Select(f => ThumbPictures.Folder + "/" + f.Name).ToArray();

        internal static void Choose() {
            var from = EditorUtility.OpenFilePanelWithFilters(Tx.T("Escolha a imagem"), "", new[] { "PNG, JPG", "png,jpg,jpeg,tga,psd" });
            if (!string.IsNullOrEmpty(from)) Add(from);
        }

        /// <summary>Põe na foto. A que já é do projeto é usada onde está; a de fora ganha uma cópia na pasta dos adesivos.</summary>
        internal static void Add(string from) {
            var path = Import(from);
            if (path != null) Thumb.AddPicture(path);
        }

        internal static string Import(string from) {
            from = from.Replace('\\', '/');
            var root = Path.GetFullPath("Assets").Replace('\\', '/') + "/";
            if (from.StartsWith("Assets/", StringComparison.Ordinal) || from.StartsWith("Packages/", StringComparison.Ordinal)) return ThumbPictures.Of(from) != null ? from : null;
            if (from.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return Import("Assets/" + from.Substring(root.Length));
            if (!File.Exists(from) || !Reads(from)) return null;
            Directory.CreateDirectory(ThumbPictures.Folder);
            var to = AssetDatabase.GenerateUniqueAssetPath(ThumbPictures.Folder + "/" + Path.GetFileName(from));
            File.Copy(from, to);
            AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(to) is TextureImporter i) {
                i.maxTextureSize = 2048;
                i.npotScale = TextureImporterNPOTScale.None;
                i.wrapMode = TextureWrapMode.Clamp;
                i.alphaIsTransparency = true;
                i.mipmapEnabled = true;
                i.textureCompression = TextureImporterCompression.CompressedHQ;
                i.SaveAndReimport();
            }
            return ThumbPictures.Of(to) != null ? to : null;
        }

        /// <summary>O que está sendo arrastado, do Windows ou da aba Project, e que serve de imagem.</summary>
        internal static string[] Dragged() => (DragAndDrop.paths ?? Array.Empty<string>()).Where(p => Reads(p)).ToArray();
    }
}
