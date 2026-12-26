using System;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    public enum MediaState { Empty, Loading, Ready, Playing, Paused, Failed }

    /// <summary>
    /// Toca o item escolhido da fila: um arquivo pelo Unity, um link de site pelo player oficial dele.
    /// Todas as telas e o painel mandam no mesmo, por isso mostram sempre o mesmo.
    /// </summary>
    public sealed class MediaPlayer : IDisposable {
        // O AudioLink desfaz o volume da fonte até este limite. Abaixo do que se ouve (-60 dB), mas ainda analisável.
        private const float Whisper = 0.001f;
        private const float OpenLimit = 25f, KeepFor = 3f;
        private const int ProbeLimit = 12, MaxRevivals = 20;

        private readonly AudioSource _source;
        private readonly GameObject _go;
        private VideoPlayer _video;
        private UnityWebRequest _probe, _request;
        private AudioClip _clip;
        private bool _play;
        private float _opened, _last;
        private double _seek = -1;
        private int _revived;

        // Trocar de avatar ou voltar ao padrão recomeça a sessão; a música segue de onde estava.
        private struct Kept { public MediaItem item; public float time, at; public bool playing; }
        private static Kept _kept;

        // Um pulo pedido ao site, até a leitura mostrar que chegou lá.
        private double _aimAt, _aimTo = -1;
        // Leituras de antes da pausa ainda dizem que toca.
        private double _stillUntil;
        // O site só é aberto quando alguém manda tocar.
        private bool _waiting;

        // Sites: o player oficial num navegador à parte. O som sai direto do Windows; aqui passa só uma cópia, para a análise.
        private const float Lead = 0.06f, MaxLead = 0.3f, ArriveLimit = 20f, ColdLimit = 45f;
        private WebTube _web;
        private readonly float[] _heard = new float[WebSound.Rate];
#if !UNITY_6000_0_OR_NEWER
        private float[] _part;
#endif
        private int _head = -1, _seen;
        // O anel por onde passa a cópia do som.
        private AudioClip _ring;
        private string _wanted, _list;
        private bool _ended, _cold;
        private float _jump;
        // O item já tocou desde que abriu.
        private bool _begun;
        private float _hold;
        // Há quanto tempo a página de um vídeo está sem vídeo.
        private float _blank;
        /// <summary>O nome do que está na tela.</summary>
        public string Title => Item?.Name ?? "";

        // Abertura ---------------------------------------------------------------------

        private const string TookName = "GodArtz.Forge.Play.Media.Took";
        private string TookKey => TookName + (_cold ? _web is { Extended: true } ? "Block" : "Cold" : "Warm");
        /// <summary>Quanto esta abertura costuma levar neste computador.</summary>
        private float Usual => PlayerPrefs.GetFloat(TookKey, _cold ? _web is { Extended: true } ? 22f : 6f : 3f);
        private float Waited => UnityEngine.Time.realtimeSinceStartup - _opened;
        /// <summary>Um site está abrindo e ainda não há o que ver ou ouvir.</summary>
        public bool Opening => _web != null && !_waiting && State != MediaState.Failed && (State == MediaState.Loading && !_begun || !_web.Fresh);
        /// <summary>De 0 a 1, pelo tempo que esta abertura costuma levar. Só chega ao fim quando abre.</summary>
        public float Progress => !Opening ? 0f : Mathf.Min(0.95f, Waited / Mathf.Max(1f, Usual));
        /// <summary>Passou bem do tempo normal.</summary>
        public bool Slow => Opening && Waited > Usual * 1.4f + 4f;

        private string Waiting() {
            var what = _web.Step == 0 ? "Ligando o navegador" : _web.Step == 1 ? "Carregando a página" : "Esperando o vídeo";
            var left = Usual - Waited;
            return Slow ? $"{what}. Está demorando mais que o normal ({Waited:0} s)" : left > 1.5f ? $"{what} · faltam uns {left:0} s" : what + "…";
        }

        /// <summary>O site do item, aberto, ou null.</summary>
        public WebTube Web => _web;
        private float _seenAt;
        /// <summary>Alguém está vendo a imagem neste quadro.</summary>
        public void Seen() => _seenAt = UnityEngine.Time.unscaledTime;
        private WebTube.PageInfo Site => _web?.Page;
        /// <summary>A parte da imagem que se mostra, na medida das texturas.</summary>
        public Rect Crop => _web != null ? _web.Crop : new Rect(0f, 0f, 1f, 1f);

        public MediaState State { get; private set; }
        public MediaItem Item { get; private set; }
        /// <summary>O que deu errado, para a tela, ou null.</summary>
        public string Problem { get; private set; }
        /// <summary>Aviso que não impede de tocar, ou null.</summary>
        public string Note { get; private set; }
        /// <summary>Análise do som.</summary>
        public SoundLink Link { get; }
        public bool IsMovie => _video != null && _video.isPrepared;
        /// <summary>O quadro atual do vídeo, ou null.</summary>
        public Texture Picture => _web != null ? _web.Fresh && !_waiting ? _web.Picture : null : IsMovie && _video.width > 0 ? _video.texture : null;
        public AudioSource Source => _source;

        internal MediaPlayer(Transform parent) {
            _go = new GameObject("Mídia");
            _go.transform.SetParent(parent, false);
            Link = new SoundLink(_go.transform);
            _source = Link.Input != null ? Link.Input : _go.AddComponent<AudioSource>();
            _source.playOnAwake = _source.loop = false;
            _source.Stop();
            _source.clip = null;
            _source.spatialBlend = 0f;
            _source.priority = 0;
            _source.bypassReverbZones = true;
            ApplyVolume();
            var k = _kept;
            _kept = default;
            var keep = k.item != null && k.item == MediaQueue.Current && UnityEngine.Time.realtimeSinceStartup - k.at < KeepFor;
            On = MediaQueue.Local;
            if (!On) Link.Rest(true);
            Open(keep && k.playing, keep ? k.time : 0f);
        }

        /// <summary>Ligado neste computador. Desligado, nada dele roda: nem navegador, nem vídeo, nem som, nem AudioLink.</summary>
        public bool On { get; private set; }
        // Tocava quando foi desligado: ao ligar, segue dali.
        private bool _resume;

        /// <summary>Liga ou desliga o player. A escolha fica salva neste computador; a fila e o ponto do vídeo não se perdem.</summary>
        public void Power(bool on) {
            if (on == On) return;
            MediaQueue.Local = on;
            var at = Time;
            if (on) {
                On = true;
                Link.Rest(false);
                Open(_resume, at);
                return;
            }
            _resume = State == MediaState.Playing || State == MediaState.Loading && _play;
            Unload();
            CloseWeb();
            Link.Use(null);
            Link.Rest(true);
            _last = at;
            On = false;
        }

        public float Length => _clip != null ? _clip.length : IsMovie ? (float)_video.length : _waiting ? Item.seconds : Site?.len ?? 0f;
        public bool CanSeek => Length > 0f && (_waiting || _clip != null || IsMovie && _video.canSetTime || Site is { ad: false, live: false, video: true });

        public float Time {
            get {
                // O vídeo leva alguns quadros para chegar; até lá vale o lugar pedido.
                if (_seek >= 0) return (float)_seek;
                if (_web != null && _aimTo >= 0) return (float)Aim(WebTube.Now);
                return _clip != null ? State == MediaState.Playing ? _source.time : _last : IsMovie ? (float)_video.time : _waiting || Site == null ? _last : Site.t;
            }
        }

        /// <summary>O que está acontecendo, em uma ou duas palavras.</summary>
        public string Status {
            get {
                switch (State) {
                    case MediaState.Empty: return On ? "Sem mídia" : "Desligado";
                    case MediaState.Loading: return _web != null ? Opening ? Waiting() : "Carregando…" : _request != null && Item.IsLink ? $"Baixando {_request.downloadProgress * 100f:0}%" : "Abrindo…";
                    case MediaState.Ready: return Opening ? Waiting() : "Pronto, parado";
                    case MediaState.Playing: return Site is { ad: true } ? "Propaganda do YouTube" : Site is { live: true } ? "Ao vivo" : "Tocando";
                    case MediaState.Paused: return "Pausado";
                    default: return "Não abriu";
                }
            }
        }

        /// <summary>Tempo decorrido e total.</summary>
        public string Clock => Format(Time) + " / " + Format(Length);

        internal static string Format(float seconds) {
            var s = Mathf.Max(0, (int)seconds);
            return s < 3600 ? $"{s / 60}:{s % 60:00}" : $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}";
        }

        /// <summary>Abre o item escolhido da fila, parado ou já tocando.</summary>
        public void Open(bool play) => Open(play, 0f);

        private void Open(bool play, float from) {
            // Mandar tocar liga o player.
            if (play) Wake();
            Unload();
            Item = MediaQueue.Current;
            _play = play;
            if (!On) {
                _last = from;
                _resume = false;
                return;
            }
            Link.Use(Item != null ? _source : null);
            // O navegador é o que mais pesa: só fica aberto enquanto há um link de site para tocar.
            if (Item == null || !Item.OnSite) CloseWeb();
            if (Item == null) return;
            if (Item.OnSite && !play) {
                _waiting = true;
                _last = from;
                State = MediaState.Ready;
                return;
            }
            Load(from);
        }

        private void Wake() {
            if (On) return;
            MediaQueue.Local = On = true;
            Link.Rest(false);
        }

        private void Load(float from) {
            _waiting = false;
            var why = MediaQueue.WhyNot(Item);
            if (why != null) { Fail(why); return; }
            State = MediaState.Loading;
            if (from > 0f) _seek = from;
            if (Item.OnSite) {
                _wanted = Item.Id;
                _jump = Item.Id == null ? from : 0f;
                if (from <= 0f && Item.Id != null) from = WebTube.Start(Item.at);
                Visit(Item.Id == null ? Item.at : YouTube.Page(Item.Id) + (from > 1f ? "&t=" + (int)from + "s" : ""));
                return;
            }
            if (!Item.IsLink) {
                if (Item.Kind == MediaKind.Sound) OpenSound(new Uri(Item.at).AbsoluteUri, TypeOf(Item.Extension), true);
                else if (Item.Kind == MediaKind.Movie) OpenMovie(Item.at);
                else Fail(Item.Extension == "" ? "O arquivo não tem extensão, então não dá para saber o que ele é." : $"O Forge não abre arquivos {Item.Extension}.");
                return;
            }
            // Pergunta só o tipo, antes de baixar: uma página da web responde do mesmo jeito que um arquivo.
            _probe = UnityWebRequest.Head(Item.at);
            _probe.timeout = ProbeLimit;
            Send(_probe);
        }

        private const int MaxFromList = 100;
        /// <summary>Uma playlist do YouTube: o player diz quais são os vídeos, eles entram na fila e o primeiro toca.</summary>
        internal void OpenList(string id) {
            Wake();
            Unload();
            Item = null;
            if (YouTube.WhyNot() is { } why) { Fail(why); return; }
            _list = id;
            _play = true;
            State = MediaState.Loading;
            Link.Use(_source);
            Visit(WebTube.ListMark + id);
        }

        private void ReadList(WebTube.PageInfo p, bool late) {
            if (string.IsNullOrEmpty(p.list)) {
                if (p.refused > 0 || late) Fail("A playlist não abriu: ela é privada, foi apagada ou não pode tocar fora do site.");
                return;
            }
            _list = null;
            var all = p.list.Split(' ');
            var pages = new System.Collections.Generic.List<string>();
            for (var i = 0; i < all.Length && i < MaxFromList; i++) pages.Add(YouTube.Page(all[i]));
            MediaQueue.Add(pages);
            Note = all.Length > MaxFromList ? $"Playlist com {all.Length} vídeos: os primeiros {MaxFromList} entraram na fila." : $"Playlist: {all.Length} {(all.Length == 1 ? "vídeo" : "vídeos")} na fila.";
            _hold = 8f;
        }

        private float _pace = 1f;
        /// <summary>A velocidade pedida.</summary>
        public float Pace { get => _pace; set => _pace = Mathf.Clamp(value, 0.25f, 2f); }
        /// <summary>A velocidade em que o vídeo está. Só o player do YouTube muda a dele.</summary>
        private float Rate => Site is { light: true, live: false } s ? s.rate : 1f;

        /// <summary>Legendas e velocidade escolhidas chegam ao player. Falso quando ele vai nascer de novo.</summary>
        private bool Tune(WebTube.PageInfo p) {
            if (!p.up || p.ad) return true;
            if (Mathf.Abs(p.pace - _pace) > 0.01f) _web.Pace(_pace);
            var cc = MediaQueue.CaptionList[MediaQueue.Captions].code;
            if ((p.cc ?? "") == cc) return true;
            var at = p.live ? 0f : (float)Exact;
            _play = State == MediaState.Playing || State == MediaState.Loading && _play;
            State = MediaState.Loading;
            _seek = at;
            _aimTo = -1;
            _web.Caption(cc, at);
            return false;
        }

        private void Visit(string url) {
            _blank = 0f;
            // Uma extensão só entra quando o navegador nasce.
            if (_web?.Problem != null || _web is { Extended: false } && WebTube.Extra(url) != null) CloseWeb();
            if (_web != null) {
                // Ainda ligando: a espera conta desde que ele começou.
                if (_web.Page != null) { _cold = false; _opened = UnityEngine.Time.realtimeSinceStartup; }
                _web.Go(url);
                return;
            }
            _cold = true;
            _opened = UnityEngine.Time.realtimeSinceStartup;
            _web = new WebTube(url);
            _web.Watch(true);
            _seen = 0;
        }

        private void CloseWeb() {
            _web?.Dispose();
            _web = null;
            _head = -1;
        }

        /// <summary>O que o player do site mostra manda no estado.</summary>
        private void TickWeb() {
            // Sem ninguém olhando a tela a imagem não é pedida: o som segue e o computador descansa.
            _web.Watch(!_web.Fresh || UnityEngine.Time.unscaledTime - _seenAt < 1f);
            _web.Tick();
            if (_web.Problem is string broken) {
                CloseWeb();
                Fail(broken);
                return;
            }
            _blank = Site is { video: false } ? _blank + UnityEngine.Time.unscaledDeltaTime : 0f;
            Hear();
            // Com a fila esvaziada ou um erro na tela a página antiga ainda responde, mas já não conta.
            if (_waiting || State == MediaState.Failed || Item == null && _list == null || _seen == _web.Stamp) return;
            _seen = _web.Stamp;
            var p = Site;
            var late = Waited > (_cold ? ColdLimit : ArriveLimit);
            var from = _list != null ? "YouTube" : WebSites.Of(Item.at);
            // Sem internet o Edge mostra uma página dele.
            if (!_web.Arrived || p.url.StartsWith("chrome-error:")) {
                if (late && State == MediaState.Loading) Fail($"Sem resposta: {from}. Confira a internet ou tente de novo.");
                return;
            }
            if (_list != null) { ReadList(p, late); return; }
            var id = YouTube.IdOf(p.url);
            if (Item.Id == null) { Watch(p); return; }
            if (_wanted != null) {
                if (p.host == "accounts.google.com" || p.host.StartsWith("www.google.")) { Fail("O YouTube só mostra este vídeo com uma conta, e o Forge não usa contas."); return; }
                if (id != _wanted || !p.light && !WebTube.SiteOnly(id)) { if (late) Fail("O YouTube demorou demais para abrir o vídeo."); return; }
                _wanted = null;
            }
            // A página do YouTube passou sozinha para outro vídeo: quem escolhe o próximo é a fila.
            if (id != Item.Id) {
                _web.Pause();
                _waiting = true;
                _last = 0f;
                State = MediaState.Ready;
                Finish();
                return;
            }
            if (p.light && (p.refused == 101 || p.refused == 150 || p.refused == 153)) {
                _wanted = id;
                _cold = false;
                _opened = UnityEngine.Time.realtimeSinceStartup;
                State = MediaState.Loading;
                Note = "O dono deste vídeo só deixa tocar na página dele. Abrindo lá…";
                _web.UseSite(id);
                return;
            }
            if (!p.ad && p.title != "" && p.title != "YouTube") MediaQueue.Learn(Item, p.title, p.who, p.len);
            if (p.light && !Tune(p)) return;
            Watch(p);
        }

        /// <summary>O estado que a página mostra vira o estado do player.</summary>
        private void Watch(WebTube.PageInfo p) {
            if (Item.Id == null && p.title != "" && p.video)
                MediaQueue.Learn(Item, string.IsNullOrEmpty(Item.title) ? p.title : Item.title, !string.IsNullOrEmpty(Item.channel) ? Item.channel : p.who != "" ? p.who : WebSites.Of(Item.at), p.live ? 0f : p.len, string.IsNullOrEmpty(p.thumb) ? null : p.thumb);
            if (!p.video && p.error != "") { Fail("O site respondeu: " + p.error.Replace("\n", " ")); return; }
            if (_blank > ArriveLimit) { Fail("O site não começou este vídeo. Pode ter saído do ar, ou só tocar no site dele."); return; }
            if (p.wall) Note = "O YouTube pediu para desligar o bloqueador de anúncios.";
            else if (_web.SoundProblem != null) Note = "O vídeo toca, mas o AudioLink não recebe o som (" + _web.SoundProblem + ").";
            else if (_hold <= 0f) Note = null;
            Problem = null;
            if (!p.video) { State = MediaState.Loading; return; }
            if (!p.ad) _seek = -1;
            if (_aimTo >= 0 && p.at > _aimAt + 0.1 && (p.ready && Math.Abs(p.t - Aim(p.at)) < 1.5 || p.at > _aimAt + AimLimit)) _aimTo = -1;
            if (_jump > 1f && p.ready && p.len > _jump) _web.Seek(_jump);
            if (p.ready) _jump = 0f;
            var loud = Loud;
            if (Mathf.Abs(p.vol - loud) > loud * 0.02f) _web.Volume(loud);
            // Pedido de tocar ou pausar feito enquanto o vídeo abria.
            if (State == MediaState.Loading && p.ready) {
                if (!_play && !p.paused) _web.Pause();
                else if (_play && p.paused && !p.ended) _web.Play();
            }
            State = p.ended ? MediaState.Ready : !p.paused && p.ready && p.at < _stillUntil ? MediaState.Paused : !p.paused && p.ready ? MediaState.Playing : p.ready ? MediaState.Paused : MediaState.Loading;
            if (State == MediaState.Loading) _play = !p.paused || _play;
            if (p.ended && !p.ad && !_ended) {
                _ended = true;
                Finish();
            }
            else if (!p.ended) _ended = false;
        }

        /// <summary>A cópia do som vai para uma fonte que não se ouve, na altura original: baixar o volume não muda a análise.</summary>
        private void Hear() {
            if (_ring == null) {
                _source.clip = _ring = AudioClip.Create("Som do site", WebSound.Rate, 2, WebSound.Rate, false);
                _source.loop = true;
                _head = -1;
            }
            if (!_source.isPlaying) { _source.Play(); _head = -1; }
            var n = _web.Sound(_heard);
            if (n == 0) return;
            var up = 1f / Mathf.Max(Whisper, Site?.vol ?? 1f);
            for (var i = 0; i < n; i++) _heard[i] = Mathf.Clamp(_heard[i] * up, -1f, 1f);
            var at = _source.timeSamples;
            var ahead = _head < 0 ? 0 : (_head - at + WebSound.Rate) % WebSound.Rate;
            if (ahead < WebSound.Rate / 100 || ahead > MaxLead * WebSound.Rate) _head = (at + (int)(Lead * WebSound.Rate)) % WebSound.Rate;
#if UNITY_6000_0_OR_NEWER
            _ring.SetData(new ReadOnlySpan<float>(_heard, 0, n), _head);
#else
            // No 2022 o pedaço tem de vir numa lista do tamanho exato.
            if (_part == null || _part.Length != n) _part = new float[n];
            Array.Copy(_heard, _part, n);
            _ring.SetData(_part, _head);
#endif
            _head = (_head + n / 2) % WebSound.Rate;
        }

        private float Loud => MediaQueue.Muted ? Whisper : Mathf.Max(Whisper, MediaQueue.Volume * Rest.MediaLeft);

        private void Send(UnityWebRequest r) {
            try {
                r.SendWebRequest();
            } catch (InvalidOperationException e) {
                Fail("O Unity recusou o endereço: " + e.Message);
            }
        }

        private void OpenSound(string uri, AudioType type, bool local) {
            _request = UnityWebRequestMultimedia.GetAudioClip(uri, type);
            // Do disco ele lê aos poucos; da rede baixa tudo antes, senão não dá para pular no tempo.
            ((DownloadHandlerAudioClip)_request.downloadHandler).streamAudio = local;
            Send(_request);
        }

        private void OpenMovie(string url) {
            _opened = UnityEngine.Time.realtimeSinceStartup;
            _video = _go.AddComponent<VideoPlayer>();
            _video.playOnAwake = false;
            _video.source = VideoSource.Url;
            _video.url = url;
            _video.renderMode = VideoRenderMode.APIOnly;
            _video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            _video.controlledAudioTrackCount = 1;
            _video.EnableAudioTrack(0, true);
            _video.SetTargetAudioSource(0, _source);
            _video.errorReceived += OnMovieError;
            _video.loopPointReached += OnMovieEnd;
            _video.seekCompleted += OnSought;
            _video.Prepare();
        }

        private void OnMovieError(VideoPlayer v, string message) {
            if (v != _video) return;
            Fail(Item.IsLink ? "O vídeo não abriu: formato sem codec no Windows ou conexão interrompida." : "O vídeo não abriu: arquivo danificado ou sem codec no Windows.");
        }

        private void OnMovieEnd(VideoPlayer v) { if (v == _video && State == MediaState.Playing) Finish(); }
        private void OnSought(VideoPlayer v) { if (v == _video) _seek = -1; }

        private static AudioType TypeOf(string extension) {
            switch (extension) {
                case ".wav": return AudioType.WAV;
                case ".ogg": return AudioType.OGGVORBIS;
                case ".aif": case ".aiff": return AudioType.AIFF;
                default: return AudioType.MPEG;
            }
        }

        private void Probed() {
            var r = _probe;
            _probe = null;
            var code = r.responseCode;
            var type = (r.GetResponseHeader("Content-Type") ?? "").Split(';')[0].Trim().ToLowerInvariant();
            var result = r.result;
            var error = r.error;
            r.Dispose();
            var kind = Item.Kind;
            if (result == UnityWebRequest.Result.ConnectionError) { Fail("Sem resposta do endereço. Confira a internet e o link. (" + error + ")"); return; }
            if (result != UnityWebRequest.Result.Success) {
                // Há servidores que só recusam a pergunta, não o arquivo.
                if (code != 403 && code != 405 && code != 501 || kind == MediaKind.Unknown) {
                    Fail(code == 404 || code == 410 ? $"O servidor não tem esse arquivo (erro {code})." : $"O servidor recusou o link (erro {code}).");
                    return;
                }
                type = "";
            }
            if (type == "text/html" || type == "application/xhtml+xml") { Fail("Este link é de uma página, não de um vídeo. Copie o endereço do próprio vídeo."); return; }
            var audio = TypeOf(Item.Extension);
            if (type.StartsWith("video/")) kind = MediaKind.Movie;
            else if (type.StartsWith("audio/")) {
                kind = MediaKind.Sound;
                if (type.Contains("wav")) audio = AudioType.WAV;
                else if (type.Contains("ogg")) audio = AudioType.OGGVORBIS;
                else if (type.Contains("aif")) audio = AudioType.AIFF;
                else if (type == "audio/mpeg" || type == "audio/mp3") audio = AudioType.MPEG;
                else { Fail($"O Unity não abre este tipo de áudio no Windows ({type})."); return; }
            }
            if (kind == MediaKind.Sound) OpenSound(Item.at, audio, false);
            else if (kind == MediaKind.Movie) OpenMovie(Item.at);
            else Fail("O link não aponta para áudio ou vídeo conhecido" + (type == "" ? "." : $" ({type})."));
        }

        private void Fail(string why) {
            Unload();
            State = MediaState.Failed;
            Problem = why;
        }

        /// <summary>Abre de novo, com um navegador novo se for um site.</summary>
        public void Retry() { CloseWeb(); Open(true); }

        private void Unload() {
            // O site continua aberto para o próximo vídeo; só para de tocar.
            if (_web != null && State == MediaState.Playing) _web.Pause();
            _source.Stop();
            _source.clip = null;
            _source.loop = false;
            if (_ring != null) Object.Destroy(_ring);
            _ring = null;
            if (_video != null) {
                _video.errorReceived -= OnMovieError;
                _video.loopPointReached -= OnMovieEnd;
                _video.seekCompleted -= OnSought;
                _video.Stop();
                Object.Destroy(_video);
            }
            _video = null;
            if (_clip != null) Object.Destroy(_clip);
            _clip = null;
            _probe?.Dispose();
            _request?.Dispose();
            _probe = _request = null;
            _waiting = false;
            _wanted = _list = null;
            _jump = 0f;
            _begun = false;
            _seek = _aimTo = -1;
            _ended = false;
            _stillUntil = 0;
            _last = 0f;
            _revived = 0;
            Problem = Note = null;
            State = MediaState.Empty;
        }

        public void Play() {
            if (!On) {
                _resume = true;
                Power(true);
                return;
            }
            if (State == MediaState.Loading) { _play = true; return; }
            if (State == MediaState.Failed) { Retry(); return; }
            if (State != MediaState.Ready && State != MediaState.Paused) return;
            if (_waiting) {
                _play = true;
                Load(_last);
                return;
            }
            if (_web != null) {
                _stillUntil = 0;
                if (Site is { video: true }) _web.Play();
                else { _play = true; Load(0f); }
                return;
            }
            _ended = false;
            if (_clip != null) StartSound(); else _video.Play();
            State = MediaState.Playing;
        }

        private void StartSound() {
            _source.Play();
            _source.time = _last;
        }

        public void Pause() {
            if (State == MediaState.Loading) _play = false;
            if (State != MediaState.Playing) return;
            if (_web != null) {
                _web.Pause();
                _stillUntil = WebTube.Now + 0.6;
                State = MediaState.Paused;
                return;
            }
            if (_clip != null) {
                _last = _source.time;
                _source.Pause();
            }
            else _video.Pause();
            State = MediaState.Paused;
        }

        public void Toggle() { if (State == MediaState.Playing || State == MediaState.Loading && _play) Pause(); else Play(); }

        /// <summary>Volta ao começo e fica parado.</summary>
        public void Stop() {
            if (State == MediaState.Loading) _play = false;
            if (State != MediaState.Playing && State != MediaState.Paused) return;
            if (_web != null) _web.Pause(); else if (_clip != null) _source.Stop(); else _video.Pause();
            State = MediaState.Ready;
            Seek(0f);
        }

        public void Seek(float to) {
            if (!CanSeek) return;
            to = Mathf.Clamp(to, 0f, Mathf.Max(0f, Length - 0.05f));
            _last = to;
            if (_waiting) return;
            if (_web != null) {
                _seek = to;
                _aimTo = to;
                _aimAt = WebTube.Now;
                _web.Seek(to);
            }
            else if (_clip != null) {
                if (State == MediaState.Playing) _source.time = to;
            }
            else {
                _seek = to;
                _video.time = to;
            }
        }

        public void Skip(float seconds) => Seek(Time + seconds);

        // Ponto exato ---------------------------------------------------------

        private const double AimLimit = 4.0;
        private double Aim(double now) => _aimTo + (State == MediaState.Playing || State == MediaState.Loading && _play ? (now - _aimAt) * Rate : 0.0);
        /// <summary>O ponto do vídeo agora. A leitura do site tem até um quarto de segundo; aqui ela é completada pelo relógio.</summary>
        private double Exact {
            get {
                if (_web == null || _waiting || Site == null) return Time;
                if (_aimTo >= 0) return Aim(WebTube.Now);
                if (State == MediaState.Loading && _seek >= 0) return _seek;
                return Site.t + (State == MediaState.Playing && Site.at > 0 ? Math.Min(1.0, WebTube.Now - Site.at) * Rate : 0.0);
            }
        }

        public void Next() => Step(1, State == MediaState.Playing || State == MediaState.Failed);
        /// <summary>Depois de 3 segundos volta ao começo; antes, vai para a anterior.</summary>
        public void Previous() { if (On && Time > 3f) Seek(0f); else Step(-1, State == MediaState.Playing); }

        private void Step(int by, bool play) {
            var n = MediaQueue.Items.Count;
            if (n == 0) return;
            if (n == 1) { Seek(0f); return; }
            MediaQueue.Choose(((MediaQueue.Index + by) % n + n) % n, play);
        }

        private void Finish() {
            var last = MediaQueue.Index >= MediaQueue.Items.Count - 1;
            if (MediaQueue.Repeat == MediaRepeat.One || MediaQueue.Repeat == MediaRepeat.All && MediaQueue.Items.Count == 1) {
                Seek(0f);
                if (_waiting) Play();
                else if (_web != null) { _web.Play(); _ended = false; }
                else if (_clip != null) StartSound(); else _video.Play();
            }
            else if (!last || MediaQueue.Repeat == MediaRepeat.All) Step(1, true);
            // Voltar ao começo faria o player do site tocar de novo: ele fica no fim, e Tocar recomeça.
            else if (_web == null) Stop();
        }

        private void Opened() {
            State = MediaState.Ready;
            var to = _seek;
            _seek = -1;
            // Um vídeo parado mostra o primeiro quadro, não uma tela preta.
            if (_video != null && !_play) _video.Pause();
            if (to > 0) Seek((float)to);
            if (_play) Play();
        }

        private void ApplyVolume() => _source.volume = _web != null ? Whisper : Loud;

        internal void Tick(float dt) {
            YouTube.Tick();
            if (!On) return;
            ApplyVolume();
            _hold -= dt;
            if (_web != null) TickWeb();
            else if (State == MediaState.Loading) {
                if (_probe != null) { if (_probe.isDone) Probed(); }
                else if (_request != null) { if (_request.isDone) Downloaded(); }
                else if (_video != null) {
                    if (_video.isPrepared) {
                        if (_video.audioTrackCount == 0) Note = "Este vídeo não tem som: não há o que analisar.";
                        Opened();
                    }
                    else if (UnityEngine.Time.realtimeSinceStartup - _opened > OpenLimit) {
                        Fail("O vídeo demorou demais para abrir.");
                    }
                }
            }
            else if (State == MediaState.Playing && _clip != null) {
                if (_source.isPlaying) _last = _source.time;
                else if (_last >= Length - 0.4f) Finish();
                // Trocar o fone ou a placa de som para todas as fontes do Unity; a faixa continua de onde estava.
                else if (_revived++ < MaxRevivals) StartSound();
                else Fail("O Windows parou o som. Confira a saída de áudio.");
            }
            if (State == MediaState.Playing && !_begun && Site is not { ad: true }) {
                _begun = true;
                if (_web != null && Waited < 60f) PlayerPrefs.SetFloat(TookKey, Mathf.Lerp(Usual, Waited, 0.5f));
            }
            Link.Tick(this, dt);
        }

        private void Downloaded() {
            if (_request.result != UnityWebRequest.Result.Success) {
                Fail(_request.responseCode >= 400 ? $"O servidor recusou o arquivo (erro {_request.responseCode})." : $"O arquivo não pôde ser lido. ({_request.error})");
                return;
            }
            AudioClip clip = null;
            try { clip = DownloadHandlerAudioClip.GetContent(_request); } catch (InvalidOperationException) { }
            if (clip == null || clip.length <= 0f) {
                if (clip != null) Object.Destroy(clip);
                Fail("O arquivo não é um áudio que o Unity reconheça, ou está danificado.");
                return;
            }
            _clip = clip;
            _clip.name = Item.Name;
            _source.clip = _clip;
            Opened();
        }

        /// <summary>Guarda o ponto da música para a próxima sessão, se ela começar logo em seguida.</summary>
        internal void Keep() {
            if (Item == null) return;
            _kept = new Kept { item = Item, time = Time, playing = State == MediaState.Playing, at = UnityEngine.Time.realtimeSinceStartup };
        }

        public void Dispose() {
            if (_source != null) Unload();
            CloseWeb();
            Link.Dispose();
            if (_go != null) Object.Destroy(_go);
        }
    }
}
