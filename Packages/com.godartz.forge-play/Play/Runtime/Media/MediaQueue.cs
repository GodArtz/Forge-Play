using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// A janela do editor e os testes veem o player por dentro.
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("GodArtz.Forge.Play.Editor")]

namespace GodArtz.Forge.Play {
    public enum MediaRepeat { Off, All, One }
    internal enum MediaKind { Unknown, Sound, Movie, Unsupported }

    /// <summary>Um link de vídeo ou música, ou um arquivo do computador.</summary>
    [Serializable]
    public sealed class MediaItem {
        public string at;
        // Só se sabem depois de perguntar ao site.
        public string title, channel, thumb;
        public float seconds;
        // O endereço é lido uma vez só: a tela e o painel perguntam isto o tempo todo.
        [NonSerialized] private string _read, _id, _name;
        private void Read() {
            if (_read == at) return;
            _read = at;
            _id = YouTube.IdOf(at);
            _name = IsLink ? WebSites.NameOf(at) : null;
        }
        /// <summary>O código do vídeo no YouTube, ou null.</summary>
        public string Id { get { Read(); return _id; } }
        /// <summary>Toca pelo player oficial de um site. O resto é um arquivo, daqui ou da internet.</summary>
        public bool OnSite { get { Read(); return _name != null; } }
        /// <summary>De onde é e a duração.</summary>
        public string About {
            get {
                var who = !string.IsNullOrEmpty(channel) ? channel : IsLink ? WebSites.Of(at) : "Arquivo deste computador";
                return seconds > 0f ? who + " · " + MediaPlayer.Format(seconds) : who;
            }
        }
        public bool IsLink => at.IndexOf("://", StringComparison.Ordinal) > 0;

        public string Name {
            get {
                if (!string.IsNullOrEmpty(title)) return title;
                if (!IsLink) return Path.GetFileName(at);
                Read();
                if (_name != null) return _name;
                // Sem a parte depois do "?": ela pode ter chaves de acesso e aparece na tela.
                if (!Uri.TryCreate(at, UriKind.Absolute, out var u)) return at;
                var file = Uri.UnescapeDataString(Path.GetFileName(u.AbsolutePath));
                return file == "" ? u.Host : file;
            }
        }

        /// <summary>Extensão com o ponto, em minúsculas.</summary>
        internal string Extension {
            get {
                var path = IsLink && Uri.TryCreate(at, UriKind.Absolute, out var u) ? u.AbsolutePath : at;
                var dot = path.LastIndexOf('.');
                return dot > path.LastIndexOfAny(new[] { '/', '\\' }) ? path.Substring(dot).ToLowerInvariant() : "";
            }
        }

        internal MediaKind Kind => MediaQueue.KindOf(Extension);
    }

    /// <summary>A fila do player e os ajustes dele. Ficam neste computador, fora do projeto, e valem antes e durante o teste.</summary>
    public static class MediaQueue {
        public const string Accepts = "YouTube, Vimeo, Twitch, SoundCloud, ou um link https que termina em MP4, WEBM, MOV, MP3, OGG ou WAV";
        private const string Prefix = "GodArtz.Forge.Play.Media.", Key = "Links";

        [Serializable] private sealed class Saved { public List<MediaItem> items = new List<MediaItem>(); public int index; }

        private static Saved _saved;
        /// <summary>A lista ou o item escolhido mudou.</summary>
        public static event Action Changed;
        /// <summary>Abre a janela de arquivos. Quem tem a janela é o editor.</summary>
        public static Action Ask;

        private static Saved Data {
            get {
                if (_saved != null) return _saved;
                var s = PlayerPrefs.HasKey(Prefix + Key) ? Load(Key) : Before();
                s.items.RemoveAll(i => string.IsNullOrEmpty(i?.at));
                return _saved = s;
            }
        }

        private static Saved Load(string key) => PlayerPrefs.GetString(Prefix + key, "") is { Length: > 0 } json ? JsonUtility.FromJson<Saved>(json) ?? new Saved() : new Saved();

        /// <summary>As duas filas de antes da 0.30, juntas numa só. Elas são lidas e ficam como estavam; páginas comuns não tocam mais e não vêm.</summary>
        private static Saved Before() {
            Saved files = Load("Queue"), sites = Load("YouTube"), all = new Saved();
            var first = PlayerPrefs.GetFloat(Prefix + "Source", 0f) > 0f ? sites : files;
            var chosen = first.items.Count > 0 ? first.items[Mathf.Clamp(first.index, 0, first.items.Count - 1)] : null;
            foreach (var i in files.items) if (!string.IsNullOrEmpty(i?.at)) all.items.Add(i);
            foreach (var i in sites.items) if (!string.IsNullOrEmpty(i?.at) && i.OnSite) all.items.Add(i);
            all.index = Mathf.Max(0, all.items.IndexOf(chosen));
            return all;
        }

        public static IReadOnlyList<MediaItem> Items => Data.items;
        public static int Index => Mathf.Clamp(Data.index, 0, Mathf.Max(0, Data.items.Count - 1));
        public static MediaItem Current => Data.items.Count == 0 ? null : Data.items[Index];

        private static void Save() {
            PlayerPrefs.SetString(Prefix + Key, JsonUtility.ToJson(Data));
            Changed?.Invoke();
        }

        /// <summary>Nome, canal, duração e miniatura que só se sabem depois de abrir um link.</summary>
        internal static void Learn(MediaItem item, string title, string channel, float seconds, string thumb = null) {
            if (thumb == null || !thumb.StartsWith("https://")) thumb = item.thumb;
            // Numa transmissão a duração cresce sem parar: só a primeira conta.
            if (item.title == title && item.channel == channel && (seconds <= 0f || item.seconds > 0f) && (item.thumb ?? "") == (thumb ?? "")) return;
            item.title = title;
            item.channel = channel;
            item.thumb = thumb;
            if (seconds > 0f) item.seconds = seconds;
            Save();
        }

        /// <summary>Um texto colado ou escrito: o link que há nele vai para a fila.</summary>
        /// <param name="play">Toca já. Falso só põe no fim da fila.</param>
        /// <returns>Por que não deu, ou null.</returns>
        public static string Paste(string text, bool play) {
            text = (text ?? "").Trim().Trim('"');
            if (text == "") return "Não há link copiado";
            var link = WebSites.Link(text);
            if (link == null) {
                if (text.Length > 260 || !File.Exists(text)) return "Isto não é um link. Copie o endereço do vídeo e cole aqui";
                link = text;
            }
            if (YouTube.ListOf(link) is { } list) {
                if (PlaySession.Current?.Media is not { } media) return "Uma playlist só abre durante o teste";
                media.OpenList(list);
                return null;
            }
            var item = new MediaItem { at = link };
            if (WhyNot(item) is { } why) return why;
            if (!item.OnSite && item.IsLink && WebSites.IsSite(link)) return $"Este link do {WebSites.Of(link)} não é de um vídeo. Abra o vídeo e copie o endereço dele";
            var at = Put(item);
            if (play) Choose(at, true); else { Save(); if (Data.items.Count == 1) PlaySession.Current?.Media?.Open(false); }
            return null;
        }

        /// <summary>Esvazia a fila. Nenhum arquivo é apagado.</summary>
        public static void Clear() {
            Data.items.Clear();
            Data.index = 0;
            Save();
            PlaySession.Current?.Media?.Open(false);
        }

        /// <summary>Entra no fim da fila, se ainda não está nela.</summary>
        private static int Put(MediaItem item) {
            var all = Data.items;
            var at = all.FindIndex(i => item.Id != null ? i.Id == item.Id : i.at == item.at);
            if (at >= 0) return at;
            all.Add(item);
            WebSites.Ask(item);
            return all.Count - 1;
        }

        /// <summary>Põe no fim da fila e escolhe o primeiro dos novos. Durante o teste ele já toca.</summary>
        public static void Add(IEnumerable<string> all) {
            var first = -1;
            foreach (var one in all) {
                if (string.IsNullOrWhiteSpace(one)) continue;
                var here = Put(new MediaItem { at = one.Trim() });
                if (first < 0) first = here;
            }
            if (first >= 0) Choose(first, true);
        }

        public static void Choose(int index, bool play) {
            if (index < 0 || index >= Data.items.Count) return;
            Data.index = index;
            Save();
            PlaySession.Current?.Media?.Open(play);
        }

        public static void Remove(int index) {
            if (index < 0 || index >= Data.items.Count) return;
            var current = Current;
            Data.items.RemoveAt(index);
            if (index < Data.index) Data.index--;
            Save();
            if (Current != current) PlaySession.Current?.Media?.Open(false);
        }

        /// <summary>Sobe um lugar na fila. O que toca continua.</summary>
        public static void Raise(int index) {
            if (index < 1 || index >= Data.items.Count) return;
            var current = Current;
            (Data.items[index - 1], Data.items[index]) = (Data.items[index], Data.items[index - 1]);
            Data.index = Data.items.IndexOf(current);
            Save();
        }

        internal static MediaKind KindOf(string extension) {
            switch (extension) {
                case ".mp3": case ".wav": case ".ogg": case ".aif": case ".aiff": return MediaKind.Sound;
                case ".mp4": case ".m4v": case ".mov": case ".webm": case ".wmv": case ".avi": case ".asf": case ".mpg": case ".mpeg": return MediaKind.Movie;
                case ".m4a": case ".aac": case ".flac": case ".wma": case ".opus": case ".mkv": case ".m3u8": case ".mpd": return MediaKind.Unsupported;
                default: return MediaKind.Unknown;
            }
        }

        /// <summary>Por que esta entrada não serve, sem precisar abri-la, ou null.</summary>
        public static string WhyNot(MediaItem item) {
            if (item.IsLink) {
                if (!Uri.TryCreate(item.at, UriKind.Absolute, out var u)) return "O link está mal escrito.";
                if (u.Scheme != "https" && !(u.Scheme == "http" && u.IsLoopback)) return "Só links https são aceitos.";
                if (item.OnSite) return YouTube.WhyNot();
            }
            else if (!File.Exists(item.at)) return "O arquivo não está mais nesse lugar.";
            return item.Kind == MediaKind.Unsupported ? $"O Unity não abre {item.Extension} no Windows. Use MP4, WEBM ou MP3." : null;
        }

        // Lidos várias vezes por quadro: ficam na memória e só vão ao Windows quando mudam.
        private static readonly Dictionary<string, float> _set = new Dictionary<string, float>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Forget() { _set.Clear(); _saved = null; }
        private static float Get(string key, float normal) => _set.TryGetValue(key, out var v) ? v : _set[key] = PlayerPrefs.GetFloat(Prefix + key, normal);
        private static void Set(string key, float v) => PlayerPrefs.SetFloat(Prefix + key, _set[key] = v);

        public static MediaRepeat Repeat { get => (MediaRepeat)(int)Get("Repeat", 0f); set => Set("Repeat", (float)value); }
        /// <summary>O player está ligado neste computador.</summary>
        internal static bool Local { get => Get("Local", 1f) > 0f; set => Set("Local", value ? 1f : 0f); }
        /// <summary>O quanto se ouve. Não muda o que o AudioLink recebe.</summary>
        public static float Volume { get => Get("Volume", 0.35f); set => Set("Volume", Mathf.Clamp01(value)); }
        /// <summary>Silencia só a escuta: a análise continua.</summary>
        public static bool Muted { get => Get("Muted", 0f) > 0f; set => Set("Muted", value ? 1f : 0f); }
        /// <summary>Ganho da análise do AudioLink, de 0 a 2.</summary>
        public static float Gain { get => Get("Gain", 1f); set => Set("Gain", Mathf.Clamp(value, 0f, 2f)); }
        /// <summary>Linhas da imagem dos sites: 480, 720 ou 1080. Mais linhas pesam mais.</summary>
        public static int Quality { get => (int)Get("Quality", 720f); set => Set("Quality", value); }
        /// <summary>Legendas do player do YouTube. A primeira é sem legendas.</summary>
        internal static readonly (string name, string code)[] CaptionList = { ("Não", ""), ("PT", "pt"), ("EN", "en"), ("ES", "es"), ("JA", "ja") };
        public static int Captions { get => Mathf.Clamp((int)Get("Captions", 0f), 0, CaptionList.Length - 1); set => Set("Captions", value); }
        /// <summary>Luzes do mapa que seguem a música. O avatar não depende disto.</summary>
        public static bool MapLights { get => Get("MapLights", 1f) > 0f; set => Set("MapLights", value ? 1f : 0f); }
        public static float Glow { get => Get("Glow", 1f); set => Set("Glow", Mathf.Clamp(value, 0f, 2f)); }
        public static float Smooth { get => Get("Smooth", 0.3f); set => Set("Smooth", Mathf.Clamp01(value)); }
        public static float Limit { get => Get("Limit", 0.8f); set => Set("Limit", Mathf.Clamp01(value)); }
    }
}
