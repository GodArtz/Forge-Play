using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Os sites que tocam além do YouTube, cada um no player oficial dele.
    /// Nome, canal e miniatura vêm do oEmbed, o serviço público que cada site oferece para isso (oembed.com).
    /// </summary>
    public static class WebSites {
        internal const string Vimeo = "Vimeo", Twitch = "Twitch", SoundCloud = "SoundCloud";
        private static readonly Regex VimeoAt = new Regex(@"^/(?:video/|(?:channels|groups)/[^/]+/(?:videos/)?)?(\d+)(?:/([0-9a-f]+))?/?$");
        private static readonly Regex Channel = new Regex(@"^/([A-Za-z0-9_]{3,25})/?$");
        private static readonly Regex Broadcast = new Regex(@"^/videos/(\d+)/?$");
        private static readonly Regex Track = new Regex(@"^/[^/]+/(?:sets/[^/]+|(?!sets/?$)[^/]+)/?$");
        // Primeiras partes do endereço que são páginas do site, não canais nem músicas.
        private static readonly HashSet<string> TwitchOwn = new HashSet<string> { "directory", "downloads", "search", "settings", "login", "signup", "jobs", "turbo", "store", "subscriptions", "wallet", "videos" };
        private static readonly HashSet<string> SoundOwn = new HashSet<string> { "discover", "search", "you", "charts", "stream", "upload", "pages", "settings", "signin", "tags" };

        private static readonly HashSet<string> SoundTabs = new HashSet<string> { "likes", "tracks", "albums", "reposts", "popular-tracks", "followers", "following", "comments" };

        internal struct Found {
            public string site, id, more;
        }

        private static bool On(Uri u, string host) => u.Host == host || u.Host.EndsWith("." + host);

        /// <summary>O endereço é de um vídeo, transmissão ou música que se sabe tocar.</summary>
        internal static bool Find(string at, out Found f) {
            f = default;
            if (!Uri.TryCreate(at, UriKind.Absolute, out var u)) return false;
            Match m;
            if (On(u, "vimeo.com") && (m = VimeoAt.Match(u.AbsolutePath)).Success) {
                var key = Regex.Match(u.Query, @"[?&]h=([0-9a-f]+)");
                f = new Found { site = Vimeo, id = m.Groups[1].Value, more = m.Groups[2].Success ? m.Groups[2].Value : key.Success ? key.Groups[1].Value : "" };
            }
            else if (On(u, "twitch.tv") && (m = Broadcast.Match(u.AbsolutePath)).Success) f = new Found { site = Twitch, id = m.Groups[1].Value, more = "video" };
            else if (On(u, "twitch.tv") && u.Host != "clips.twitch.tv" && (m = Channel.Match(u.AbsolutePath)).Success && !TwitchOwn.Contains(m.Groups[1].Value.ToLowerInvariant())) f = new Found { site = Twitch, id = m.Groups[1].Value, more = "channel" };
            else if (On(u, "soundcloud.com") && Track.IsMatch(u.AbsolutePath) && !SoundOwn.Contains(u.AbsolutePath.Split('/')[1]) && !SoundTabs.Contains(u.AbsolutePath.Split('/')[2])) f = new Found { site = SoundCloud, id = "https://soundcloud.com" + u.AbsolutePath };
            return f.site != null;
        }

        /// <summary>O nome para mostrar no lugar de um título que ainda não se sabe.</summary>
        internal static string NameOf(string at) {
            if (YouTube.IdOf(at) != null) return "Vídeo do YouTube";
            if (Find(at, out var f)) return f.site == Twitch && f.more == "channel" ? f.id + " · Twitch" : (f.site == SoundCloud ? "Música do " : "Vídeo do ") + f.site;
            return null;
        }

        /// <summary>De onde é, em uma palavra.</summary>
        internal static string Of(string at) => YouTube.IsPage(at) ? "YouTube" : Find(at, out var f) ? f.site : Uri.TryCreate(at, UriKind.Absolute, out var u) ? u.Host.StartsWith("www.") ? u.Host.Substring(4) : u.Host : "";

        /// <summary>Um dos sites que tocam, mesmo que o endereço não seja de um vídeo.</summary>
        internal static bool IsSite(string at) => YouTube.IsPage(at) || Uri.TryCreate(at, UriKind.Absolute, out var u) && (On(u, "vimeo.com") || On(u, "twitch.tv") || On(u, "soundcloud.com"));

        private static readonly Regex Written = new Regex(@"^(?:[\w-]+\.)+[a-z]{2,}(?::\d+)?/\S*$", RegexOptions.IgnoreCase), InText = new Regex(@"https?://[^\s<>""']+", RegexOptions.IgnoreCase);
        /// <summary>O link que há no texto, mesmo no meio de uma frase ou sem o começo https, ou null.</summary>
        internal static string Link(string text) {
            var m = InText.Match(text);
            var at = YouTube.Pick(text) is { } tube ? tube : m.Success ? m.Value.TrimEnd('.', ',', ')', '!', ';') : Written.IsMatch(text) ? "https://" + text : null;
            if (at == null || !Uri.TryCreate(at, UriKind.Absolute, out var u)) return null;
            return u.Scheme == "http" && !u.IsLoopback ? "https" + at.Substring(4) : at;
        }

        // Nome e miniatura -------------------------------------------------------------

#pragma warning disable 0649
        [Serializable] private sealed class Card { public string title, author_name, thumbnail_url; public float duration; }
#pragma warning restore 0649

        private static readonly List<(UnityWebRequest ask, MediaItem item)> _asked = new List<(UnityWebRequest, MediaItem)>();

        private static string CardOf(MediaItem item) {
            var at = Uri.EscapeDataString(item.at);
            if (item.Id != null) return "https://www.youtube.com/oembed?format=json&url=" + Uri.EscapeDataString(YouTube.Page(item.Id));
            if (!Find(item.at, out var f)) return null;
            switch (f.site) {
                case Vimeo: return "https://vimeo.com/api/oembed.json?url=" + at;
                case SoundCloud: return "https://soundcloud.com/oembed?format=json&url=" + at;
                default: return null;
            }
        }

        /// <summary>Pergunta ao site o nome de um link colado.</summary>
        internal static void Ask(MediaItem item) {
            if (_asked.Exists(a => a.item == item)) return;
            var at = CardOf(item);
            if (at == null) return;
            var r = UnityWebRequest.Get(at);
            r.timeout = 10;
            r.SendWebRequest();
            _asked.Add((r, item));
        }

        internal static void Tick() {
            for (var i = _asked.Count - 1; i >= 0; i--) {
                var (r, item) = _asked[i];
                if (!r.isDone) continue;
                _asked.RemoveAt(i);
                Card c = null;
                if (r.result == UnityWebRequest.Result.Success) try { c = JsonUtility.FromJson<Card>(r.downloadHandler.text); } catch (ArgumentException) { }
                r.Dispose();
                if (!string.IsNullOrEmpty(c?.title)) MediaQueue.Learn(item, c.title, c.author_name ?? "", c.duration, c.thumbnail_url);
            }
        }

        internal static void Unload() {
            foreach (var (r, _) in _asked) r.Dispose();
            _asked.Clear();
        }
    }
}
