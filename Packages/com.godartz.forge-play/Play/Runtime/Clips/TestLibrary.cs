using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Um movimento do pacote Test Animations, ou um clipe do projeto do usuário.</summary>
    public sealed class TestClip {
        public readonly string name, watch;
        internal readonly string file, icon;
        internal string path;
        private AnimationClip _clip;

        internal TestClip(string name, string file, string icon, string watch) { this.name = name; this.file = file; this.icon = icon; this.watch = watch; }

        /// <summary>Um clipe do projeto, tocado como está.</summary>
        public static TestClip Of(AnimationClip asset) => new TestClip(asset.name, asset.name, null, null) { _clip = asset, Own = true };

        public bool Own { get; private set; }
        public bool Found => Own ? _clip != null : path != null;

        /// <summary>Lido na primeira vez que é usado: os maiores levam mais de um segundo.</summary>
        internal AnimationClip Load() {
            if (_clip != null || path == null) return _clip;
            foreach (var o in InternalEditorUtility.LoadSerializedFileAndForget(path)) {
                if (_clip == null && o is AnimationClip c) _clip = c;
                else Object.DestroyImmediate(o);
            }
            if (_clip != null) _clip.hideFlags = HideFlags.HideAndDontSave;
            return _clip;
        }

        internal void Unload() {
            if (_clip != null) Object.DestroyImmediate(_clip);
            _clip = null;
        }
    }

    /// <summary>
    /// A cópia do pacote Test Animations que já é do usuário. Os arquivos são lidos da pasta dele, dentro ou fora do projeto:
    /// nada é copiado, importado nem distribuído com o Forge, como os autores pedem.
    /// </summary>
    public static class TestLibrary {
        private const string FolderKey = "GodArtz.Forge.Play.TestFolder";
        private const int Depth = 4, MaxFolders = 3000;
        /// <summary>Página dos autores, citada nos créditos do pacote.</summary>
        public const string Site = "http://kudalyn.com";

        public static readonly IReadOnlyList<TestClip> Clips = new[] {
            new TestClip("Cat Walk", "cat_walkr.anim", "radialanim4.png", "Passada e movimento da roupa."),
            new TestClip("Rig Test 1", "Kuda_Pose_Test.anim", "radialanim3.png", "Ombros, quadril, mangas e acessórios."),
            new TestClip("Rig Test 2", "Kuda_Rig_Test_2.anim", "radialanim2.png", "Ombros, quadril, mangas e acessórios."),
            new TestClip("Sway Idle", "Kuda_Sway_Idle.anim", "radialanim1.png", "Vibração, colisões e tremores em movimentos discretos.")
        };

        /// <summary>Abrir a escolha de pasta é trabalho do editor.</summary>
        public static Action Ask;
        public static event Action Changed;
        /// <summary>O que deu errado na última escolha, ou null.</summary>
        public static string Error { get; private set; }

        private static readonly Dictionary<string, Texture2D> _icons = new Dictionary<string, Texture2D>();
        private static Dictionary<string, string> _files;

        public static bool Found { get { Look(); return Clips.Any(c => c.Found); } }
        public static string Folder { get; private set; }

        /// <summary>Procura os clipes em uma pasta e nas de dentro. Se achar, passa a usar essa.</summary>
        public static bool Use(string folder) {
            var files = Scan(folder);
            if (!Clips.Any(c => files.ContainsKey(c.file))) {
                Error = "Nenhum dos quatro movimentos está nessa pasta. Se o pacote ainda é um .rar, extraia antes.";
                Changed?.Invoke();
                return false;
            }
            EditorPrefs.SetString(FolderKey, folder);
            Take(folder, files);
            Changed?.Invoke();
            return true;
        }

        private static void Look() {
            // A pasta pode ter sido apagada ou movida desde a última vez.
            if (_files != null && Clips.All(c => c.path == null || File.Exists(c.path))) return;
            var saved = EditorPrefs.GetString(FolderKey, "");
            var files = Scan(saved);
            if (files.Count == 0)
                foreach (var id in AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(Clips[0].file) + " t:AnimationClip")) {
                    saved = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(AssetDatabase.GUIDToAssetPath(id))));
                    files = Scan(saved);
                    if (files.Count > 0) break;
                }
            Take(saved, files);
        }

        private static void Take(string folder, Dictionary<string, string> files) {
            Unload();
            _files = files;
            Folder = folder;
            Error = null;
            foreach (var c in Clips) c.path = files.TryGetValue(c.file, out var p) ? p : null;
        }

        private static Dictionary<string, string> Scan(string folder) {
            var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return found;
            var queue = new Queue<(string path, int depth)>();
            queue.Enqueue((folder, 0));
            for (var n = 0; queue.Count > 0 && n < MaxFolders; n++) {
                var (path, depth) = queue.Dequeue();
                try {
                    foreach (var f in Directory.EnumerateFiles(path)) {
                        var name = Path.GetFileName(f);
                        if ((name.EndsWith(".anim") || name.EndsWith(".png")) && !found.ContainsKey(name)) found[name] = f;
                    }
                    if (depth < Depth) foreach (var d in Directory.EnumerateDirectories(path)) queue.Enqueue((d, depth + 1));
                } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
            // Uma pasta qualquer com imagens não é o pacote.
            return Clips.Any(c => found.ContainsKey(c.file)) ? found : new Dictionary<string, string>();
        }

        /// <summary>Ícone do pacote, ou null.</summary>
        internal static Texture2D Icon(string file) {
            if (_icons.TryGetValue(file, out var t) && t != null) return t;
            if (_files == null || !_files.TryGetValue(file, out var path)) return null;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            try {
                t.LoadImage(File.ReadAllBytes(path), true);
            } catch (IOException) {
                Object.DestroyImmediate(t);
                return null;
            }
            return _icons[file] = t;
        }

        /// <summary>Solta a memória. Chamado ao sair do Play e antes de recompilar.</summary>
        public static void Unload() {
            foreach (var c in Clips) c.Unload();
            foreach (var t in _icons.Values) if (t != null) Object.DestroyImmediate(t);
            _icons.Clear();
        }
    }
}
