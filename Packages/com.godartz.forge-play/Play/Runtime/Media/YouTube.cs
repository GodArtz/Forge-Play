using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Links do YouTube, as miniaturas e o que falta para tocar. Quem mostra o vídeo é o <see cref="WebTube"/>.</summary>
    public static class YouTube {
        public const string Home = "https://www.youtube.com/";
        private static readonly Regex Id = new Regex(@"^[A-Za-z0-9_-]{11}$");

        public static bool IsPage(string at) => Uri.TryCreate(at, UriKind.Absolute, out var u) && Host(u);
        private static bool Host(Uri u) => u.Host == "youtu.be" || u.Host == "youtube.com" || u.Host.EndsWith(".youtube.com") || u.Host == "youtube-nocookie.com" || u.Host.EndsWith(".youtube-nocookie.com");

        /// <summary>O código de 11 letras do vídeo, ou null.</summary>
        public static string IdOf(string at) {
            if (!Uri.TryCreate(at, UriKind.Absolute, out var u) || !Host(u)) return null;
            var parts = u.AbsolutePath.Trim('/').Split('/');
            string id = null;
            if (parts[0] == "embed" && parts.Length > 1 && parts[1] == "videoseries") return null;
            if (u.Host == "youtu.be") id = parts[0];
            else if (parts.Length > 1 && (parts[0] == "shorts" || parts[0] == "embed" || parts[0] == "live" || parts[0] == "v")) id = parts[1];
            else foreach (var q in u.Query.TrimStart('?').Split('&')) if (q.StartsWith("v=")) id = q.Substring(2);
            return id != null && Id.IsMatch(id) ? id : null;
        }

        public static string Page(string id) => Home + "watch?v=" + id;

        private static readonly Regex InList = new Regex(@"[?&]list=([A-Za-z0-9_-]{12,64})(?:&|$)");
        /// <summary>O código de uma playlist, ou null. Um vídeo aberto de dentro de uma playlist conta como vídeo.</summary>
        internal static string ListOf(string at) => Uri.TryCreate(at, UriKind.Absolute, out var u) && Host(u) && IdOf(at) == null && InList.Match(u.Query) is { Success: true } m ? m.Groups[1].Value : null;

        private static readonly Regex InText = new Regex(@"(?:https?://)?(?:[\w-]+\.)*(?:youtube\.com|youtu\.be)/[^\s<>""']+", RegexOptions.IgnoreCase);
        /// <summary>O link do YouTube que há no texto, mesmo no meio de uma frase, ou null.</summary>
        internal static string Pick(string text) {
            var m = InText.Match(text ?? "");
            if (!m.Success) return null;
            var at = m.Value.TrimEnd('.', ',', ')', '!', ';');
            if (!at.Contains("://")) at = "https://" + at;
            return at;
        }

        private static string _edge;

        /// <summary>O Microsoft Edge deste computador, ou null.</summary>
        public static string Edge {
            get {
                if (_edge != null && File.Exists(_edge)) return _edge;
                foreach (var f in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData }) {
                    var at = Path.Combine(Environment.GetFolderPath(f), "Microsoft", "Edge", "Application", "msedge.exe");
                    if (File.Exists(at)) return _edge = at;
                }
                return null;
            }
        }

        /// <summary>Recolhe o que chegou. Pode ser chamado de vários lugares no mesmo quadro.</summary>
        public static void Tick() {
            WebSites.Tick();
            foreach (var kv in _loading) {
                if (!kv.Value.isDone) continue;
                var t = kv.Value.result == UnityWebRequest.Result.Success ? DownloadHandlerTexture.GetContent(kv.Value) : null;
                if (t != null) t.hideFlags = HideFlags.DontSave;
                _thumbs[kv.Key] = t;
                kv.Value.Dispose();
                _loading.Remove(kv.Key);
                break;
            }
        }

        // Miniaturas -----------------------------------------------------------------

        private const int MaxThumbs = 60;
        private static readonly Dictionary<string, Texture2D> _thumbs = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, UnityWebRequest> _loading = new Dictionary<string, UnityWebRequest>();

        /// <summary>A miniatura do vídeo, ou null enquanto ela não chega.</summary>
        public static Texture2D Thumb(MediaItem item) => item.Id != null ? Fetch("https://i.ytimg.com/vi/" + item.Id + "/mqdefault.jpg") : string.IsNullOrEmpty(item.thumb) ? null : Fetch(item.thumb);

        private static Texture2D Fetch(string id) {
            if (_thumbs.TryGetValue(id, out var t)) return t;
            if (_loading.ContainsKey(id) || _loading.Count >= 6) return null;
            if (_thumbs.Count >= MaxThumbs) Forget();
            var r = UnityWebRequestTexture.GetTexture(id, true);
            r.timeout = 12;
            r.SendWebRequest();
            _loading[id] = r;
            return null;
        }

        private static void Forget() {
            foreach (var t in _thumbs.Values) if (t != null) Object.DestroyImmediate(t);
            _thumbs.Clear();
        }

        /// <summary>Solta miniaturas e pedidos. A fila fica.</summary>
        public static void Unload() {
            WebSites.Unload();
            foreach (var r in _loading.Values) r.Dispose();
            _loading.Clear();
            Forget();
        }

        /// <summary>O que falta para o YouTube funcionar, ou null.</summary>
        public static string WhyNot() => Edge == null ? "Este link precisa do Microsoft Edge, que não está neste computador. Links diretos de arquivo funcionam sem ele." : null;
    }
}
