using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O player oficial de um site numa janela própria do Edge, fora da vista. A imagem e uma cópia do som voltam para cá.
    /// A página do vídeo no YouTube só abre quando o dono dele não deixa incorporar, e dela só aparece o vídeo.
    /// O perfil é novo e anônimo a cada vez: nenhuma conta, nenhum cookie do usuário.
    /// O anúncio toca inteiro, e só o usuário aperta "Pular". Recusas do site ficam como são.
    /// </summary>
    public sealed partial class WebTube : IDisposable {
        public const int Width = 1280, Height = 720;
        private const int BigWidth = 1920, BigHeight = 1080;
        // Com esta altura a mais o modo teatro do site dá ao vídeo a medida inteira.
        private const int Theater = 169;
        internal static int AnswerLimit = 4000;
        private const int Tries = 3, OpenLimit = 20000, FrameEvery = 28;
        private const float PollEvery = 0.25f;
        private const string Folder = "GodArtzForgeYouTube";

        /// <summary>O que o site mostra agora.</summary>
        [Serializable]
        public sealed class PageInfo {
            public string host, url, title, who, error, thumb;
            public float t, len, vol, x, y, w, h, sx, sy;
            public bool video, paused, ended, ad, live, ready, theater, wall, light, kit;
            public int refused, tall;
            // Só no player do YouTube: já aceita ordens, legendas pedidas, velocidade pedida e a de verdade, e os vídeos da playlist.
            public bool up;
            public string cc, list;
            public float pace = 1f, rate = 1f;
            /// <summary>Quando esta página nasceu, em milissegundos desde 1970.</summary>
            public double born;
            /// <summary>Quando esta leitura chegou, em <see cref="Now"/>.</summary>
            [NonSerialized] public double at;
        }
#pragma warning disable 0649
        [Serializable] private sealed class Reply { public int id; public Outer result; }
        [Serializable] private sealed class Outer { public Inner result; public string errorText; }
        [Serializable] private sealed class Inner { public string value; }
        [Serializable] private sealed class Attached { public Found @params; public string sessionId; }
        [Serializable] private sealed class Found { public string sessionId; public Target targetInfo; }
        [Serializable] private sealed class Targets { public Target[] all; }
        [Serializable] private sealed class Target { public string id, type, url, webSocketDebuggerUrl; }
#pragma warning restore 0649

        // O vídeo que manda na página: no YouTube o do player, nos outros o maior.
        private const string Prepare = "(()=>{" +
            "window.__forgeVideo=()=>/(^|\\.)youtube\\.com$/.test(location.hostname)?document.querySelector('#movie_player video'):[...document.querySelectorAll('video')].map(e=>[e,e.getBoundingClientRect()]).filter(([e,r])=>r.width>200&&r.height>100&&(e.currentSrc||e.srcObject)).sort((a,b)=>b[1].width*b[1].height-a[1].width*a[1].height).map(x=>x[0])[0];" +
            "})()";
        private const string Look = "(()=>{const q=s=>document.querySelector(s),v=window.__forgeVideo&&__forgeVideo(),o=s=>(q('meta[property=\"og:'+s+'\"]')||{}).content||'',yt=/youtube\\.com$/.test(location.hostname),m=yt?q('#movie_player'):v,r=m?m.getBoundingClientRect():{x:0,y:0,width:0,height:0},e=q('.ytp-error-content-wrap-reason')||q('yt-player-error-message-renderer')||q('yt-playability-error-supported-renderers')," +
            "k=[...document.querySelectorAll('.ytp-skip-ad-button,.ytp-ad-skip-button-modern,.ytp-ad-skip-button')].find(b=>b.offsetParent),b=k?k.getBoundingClientRect():null,d=q('ytd-enforcement-message-view-model'),c=q('ytd-watch-metadata ytd-channel-name a'),n=x=>isFinite(x)?x:0;return JSON.stringify({host:location.host,url:location.href,title:document.title.replace(/^\\(\\d+\\) /,'').replace(/ - YouTube$/,''),who:c?c.textContent.trim():yt?'':o('site_name'),thumb:yt?'':o('image'),tall:v?v.videoHeight:0,error:e&&e.offsetParent?e.innerText.trim().slice(0,300):''," +
            "video:!!(v&&(v.currentSrc||v.src)),t:v?n(v.currentTime):0,len:v?n(v.duration):0,live:!!v&&v.duration===Infinity,vol:v?v.volume:1,paused:!v||v.paused,ended:!!v&&v.ended,ready:!!v&&v.readyState>2,ad:!!m&&m.classList.contains('ad-showing')," +
            "wall:!!d&&!!d.offsetParent,sx:b?b.x+b.width/2:0,sy:b?b.y+b.height/2:0,x:r.x,y:r.y,w:r.width,h:r.height,theater:!!q('ytd-watch-flexy[theater]')})})()";

        private readonly WebHost _host = new WebHost();
        // Vídeos que o dono só deixa tocar no site.
        private static readonly HashSet<string> _siteOnly = new HashSet<string>();
        private volatile string _frame;
        private volatile PageInfo _inside;
        private int _peek;
        private float _loud = 1f;

        private readonly CancellationTokenSource _off = new CancellationTokenSource();
        // Um recado por vez e na ordem.
        private readonly ConcurrentQueue<byte[]> _outbox = new ConcurrentQueue<byte[]>();
        private readonly SemaphoreSlim _posted = new SemaphoreSlim(0);
        private readonly ConcurrentQueue<PageInfo> _news = new ConcurrentQueue<PageInfo>();
        private readonly WebImage _image = new WebImage();
        private string _profile;
        private readonly IntPtr _before;
        private Process _process;
        private WebSound _sound;
        private IntPtr _job;
        private ClientWebSocket _socket;
        private int _id, _port;
        private string _target, _first;
        private volatile bool _open, _watching;
        private volatile string _problem;
        private volatile int _look;
        private float _nextLook, _nextWide, _nextSkip;
        private bool _skip;
        private readonly string _extra;
        private bool _wide, _big, _hidden;
        private int _quality;
        private double _went, _born;
        private int _since = int.MaxValue;
        private volatile int _step;
        private volatile int _frames;

        /// <summary>A imagem do site, ou null antes do primeiro quadro.</summary>
        public Texture2D Picture { get; private set; }
        public PageInfo Page { get; private set; }
        /// <summary>A resposta já é da página pedida por último, não da anterior.</summary>
        public bool Arrived => Page != null && Page.host != "" && Page.born > _went - 300.0;
        /// <summary>A imagem já é da página pedida por último.</summary>
        public bool Fresh { get; private set; }
        /// <summary>Até onde a abertura chegou: 0 ligando o navegador, 1 carregando a página, 2 a página respondeu.</summary>
        public int Step => Arrived ? 2 : _step;
        /// <summary>Aumenta a cada resposta do site.</summary>
        public int Stamp { get; private set; }
        /// <summary>Por que o navegador não funciona, ou null.</summary>
        public string Problem => _problem;
        /// <summary>Por que o AudioLink não recebe o som, ou null.</summary>
        public string SoundProblem => _sound?.Problem;
        public bool Open => _open;
        /// <summary>A página do vídeo está aberta, e só ele aparece.</summary>
        public bool Full { get; private set; }
        /// <summary>Quantas vezes o Edge nasceu travado e foi aberto de novo.</summary>
        internal int Reopened { get; private set; }

        /// <summary>Aberto com uma extensão de uma cópia particular. O Forge não traz nenhuma.</summary>
        public bool Extended => _extra != null;
        /// <summary>O site já mostra o botão de pular o anúncio.</summary>
        public bool CanSkipAd => Page is { ad: true } p && p.sx > 0f;
        /// <summary>Aperta o botão de pular do próprio site.</summary>
        public void SkipAd() => _skip = CanSkipAd;

        // Uma cópia particular pode completar estes dois.
        static partial void ExtraOf(string url, ref string folder);
        static partial void SkipsAlone(ref bool now);
        internal static string Extra(string url) {
            string folder = null;
            ExtraOf(url, ref folder);
            return folder;
        }

        public WebTube(string url) {
            _quality = MediaQueue.Quality;
            _first = Address(url);
            _extra = Extra(url);
            _before = GetForegroundWindow();
            var edge = YouTube.Edge;
            if (edge == null) { _problem = YouTube.WhyNot(); _image.Dispose(); _host.Dispose(); return; }
            _live.Add(this);
            Task.Run(() => Run(edge));
        }

        private static PageInfo Read(string json) {
            var p = JsonUtility.FromJson<PageInfo>(json);
            p.at = Now;
            return p;
        }

        /// <summary>O relógio das leituras. Vale também fora da linha principal do Unity.</summary>
        internal static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

        // Navegador --------------------------------------------------------------------------

        private static readonly List<WebTube> _live = new List<WebTube>();

        /// <summary>Fecha todos os navegadores do Forge: o editor vai recompilar ou fechar.</summary>
        public static void CloseAll() { foreach (var w in _live.ToArray()) w.Dispose(); }

        private static int FreePort() {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            var p = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return p;
        }

        private async Task Run(string edge) {
            try {
                Clean();
                while (!await Launch(edge)) {
                    if (_problem != null || _off.IsCancellationRequested) return;
                    if (Reopened + 1 >= Tries) { _problem = "O Edge abriu, mas a página dele não respondeu ao Forge. Tente de novo."; return; }
                    Reopened++;
                    End();
                }
                _sound = new WebSound(_process.Id);
                if (_off.IsCancellationRequested) { _sound.Dispose(); return; }
                _ = Task.Run(Post);
                Send("Page.enable");
                Send("Emulation.setFocusEmulationEnabled", "\"enabled\":true");
                Send("Page.addScriptToEvaluateOnNewDocument", "\"source\":" + Quote(Prepare));
                Size();
                // Nada do que a página peça vira arquivo neste computador.
                Send("Browser.setDownloadBehavior", "\"behavior\":\"deny\"");
                _step = 1;
                _open = true;
                Send("Target.setAutoAttach", "\"autoAttach\":true,\"waitForDebuggerOnStart\":false,\"flatten\":true");
                // Avisa na hora quando outra aba nasce, para ela fechar logo.
                Send("Target.setDiscoverTargets", "\"discover\":true");
                Send("Page.navigate", "\"url\":" + Quote(_first));
                if (_watching) Cast(true);
                if (Extended) CloseOthers(1500, 3000, 5000, 8000, 15000);
                await Listen();
                if (!_off.IsCancellationRequested) _problem = "O Edge do Forge foi fechado. Tente de novo.";
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (!_off.IsCancellationRequested) _problem = "O navegador do Forge parou: " + e.Message; }
            finally {
                _open = false;
                // Só aqui ninguém mais escreve nela.
                _image.Dispose();
            }
        }

        /// <summary>Abre um Edge e liga nele. Falso se deu problema, ou se a página nasceu travada: com dois abrindo juntos isso acontece, e ela não volta.</summary>
        private async Task<bool> Launch(string edge) {
            _port = FreePort();
            _hidden = false;
            _profile = Path.Combine(Path.GetTempPath(), Folder, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_profile);
            var args = $"--user-data-dir=\"{_profile}\" --remote-debugging-port={_port} --no-first-run --no-default-browser-check --disable-sync --autoplay-policy=no-user-gesture-required --deny-permission-prompts "
                // Sem isto o perfil novo entraria sozinho na conta Microsoft do Windows. Extensões não funcionam no modo anônimo; o perfil é apagado no fim dos dois jeitos.
                + (Extended ? $"--disable-features=msImplicitSignin,DisableLoadExtensionCommandLineSwitch --load-extension=\"{_extra}\" " : "--disable-features=msImplicitSignin --inprivate ")
                // A janela precisa caber a imagem de 1080 linhas, ou ela sairia cortada. Fora da vista ele continuaria desenhando devagar ou parado.
                + "--disable-backgrounding-occluded-windows --disable-renderer-backgrounding --disable-background-timer-throttling "
                + $"--force-device-scale-factor=1 --window-size={BigWidth + 16},{BigHeight + Theater + 140} --window-position=-4000,-4000 about:blank";
            var p = Process.Start(new ProcessStartInfo(edge, args) { UseShellExecute = false });
            _process = p;
            Bind(p);
            if (_off.IsCancellationRequested) { End(); return false; }
            var clock = Stopwatch.StartNew();
            Target page = null;
            while (page == null) {
                if (clock.ElapsedMilliseconds > OpenLimit) { _problem = "O Edge abriu, mas não respondeu ao Forge. Tente de novo."; return false; }
                if (p.HasExited) { _problem = "O Edge fechou sozinho ao abrir. Tente de novo."; return false; }
                await Task.Delay(150, _off.Token);
                try { foreach (var t in Pages()) if (t.url == "about:blank") { page = t; break; } } catch (WebException) { }
            }
            _target = page.id;
            Quiet(p.Id);
            _socket = new ClientWebSocket();
            await _socket.ConnectAsync(new Uri(page.webSocketDebuggerUrl), _off.Token);
            return await Answers();
        }

        private async Task<bool> Answers() {
            var ask = Encoding.UTF8.GetBytes("{\"id\":" + Interlocked.Increment(ref _id) + ",\"method\":\"Runtime.evaluate\",\"params\":{\"expression\":\"1\"}}");
            using (var wait = CancellationTokenSource.CreateLinkedTokenSource(_off.Token)) {
                wait.CancelAfter(AnswerLimit);
                try {
                    await _socket.SendAsync(new ArraySegment<byte>(ask), WebSocketMessageType.Text, true, wait.Token);
                    var r = await _socket.ReceiveAsync(new ArraySegment<byte>(new byte[4096]), wait.Token);
                    return r.MessageType == WebSocketMessageType.Text && r.EndOfMessage;
                }
                catch (Exception e) when (e is OperationCanceledException || e is WebSocketException) {
                    _socket.Dispose();
                    return false;
                }
            }
        }

        private IEnumerable<Target> Pages() {
            string text;
            using (var c = new WebClient { Encoding = Encoding.UTF8, Proxy = null }) text = c.DownloadString($"http://127.0.0.1:{_port}/json");
            foreach (var t in JsonUtility.FromJson<Targets>("{\"all\":" + text + "}").all) if (t.type == "page") yield return t;
        }

        private async Task Listen() {
            var buffer = new byte[1 << 18];
            var all = new MemoryStream();
            var clock = Stopwatch.StartNew();
            while (!_off.IsCancellationRequested && _socket.State == WebSocketState.Open) {
                all.SetLength(0);
                WebSocketReceiveResult r;
                do {
                    r = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), _off.Token);
                    all.Write(buffer, 0, r.Count);
                } while (!r.EndOfMessage);
                if (r.MessageType == WebSocketMessageType.Close) return;
                byte[] raw = all.GetBuffer();
                var size = (int)all.Length;
                if (Starts(raw, size, FrameMark)) {
                    // São 30 por segundo com centenas de KB: nada aqui cria texto nem memória nova, ou o Unity pararia para limpar.
                    int from = Find(raw, 0, size, DataMark) + DataMark.Length, to = Array.IndexOf(raw, (byte)'"', from, size - from), s = Find(raw, to, size, SessionMark) + SessionMark.Length, session = 0;
                    while (raw[s] >= '0' && raw[s] <= '9') session = session * 10 + raw[s++] - '0';
                    if (_watching && _image.Read(_jpeg, Decode(raw, from, to))) _frames++;
                    // O site só manda o próximo depois deste recado: é o que segura o ritmo.
                    var rest = FrameEvery - (int)clock.ElapsedMilliseconds;
                    if (rest > 0) await Task.Delay(rest, _off.Token);
                    clock.Restart();
                    Send("Page.screencastFrameAck", "\"sessionId\":" + session);
                    continue;
                }
                var text = Encoding.UTF8.GetString(raw, 0, size);
                if (text.StartsWith("{\"method\":\"Page.windowOpen\"", StringComparison.Ordinal)) CloseOthers(400);
                else if (text.StartsWith("{\"method\":\"Target.targetCreated\"", StringComparison.Ordinal)) { if (text.Contains("\"type\":\"page\"") && !text.Contains("\"targetId\":\"" + _target)) CloseOthers(0, 300); }
                // Uma pergunta do site numa janela que ninguém vê travaria a página. Só a de sair recebe "sim".
                else if (text.StartsWith("{\"method\":\"Page.javascriptDialogOpening\"", StringComparison.Ordinal)) Send("Page.handleJavaScriptDialog", "\"accept\":" + (text.Contains("\"type\":\"beforeunload\"") ? "true" : "false"));
                else if (text.StartsWith("{\"method\":\"Target.attachedToTarget\"", StringComparison.Ordinal)) {
                    var a = JsonUtility.FromJson<Attached>(text).@params;
                    // Ao nascer ele ainda não tem endereço.
                    if (a.targetInfo.type == "iframe" && (string.IsNullOrEmpty(a.targetInfo.url) || a.targetInfo.url.Contains("youtube"))) _frame = a.sessionId;
                }
                else if (text.StartsWith("{\"id\":", StringComparison.Ordinal)) {
                    var a = JsonUtility.FromJson<Reply>(text);
                    if (a.id == _peek && !string.IsNullOrEmpty(a.result?.result?.value)) _inside = Read(a.result.result.value);
                    if (a.id == _look && !string.IsNullOrEmpty(a.result?.result?.value)) _news.Enqueue(Read(a.result.result.value));
                }
            }
        }

        private static readonly byte[] FrameMark = Encoding.ASCII.GetBytes("{\"method\":\"Page.screencastFrame\""), DataMark = Encoding.ASCII.GetBytes("\"data\":\""), SessionMark = Encoding.ASCII.GetBytes("\"sessionId\":");
        private static readonly byte[] Base64 = Letters();
        private byte[] _jpeg = new byte[1 << 19];

        private static byte[] Letters() {
            const string all = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
            var t = new byte[256];
            for (var i = 0; i < all.Length; i++) t[all[i]] = (byte)i;
            return t;
        }

        private static bool Starts(byte[] a, int size, byte[] mark) => size > mark.Length && a.AsSpan(0, mark.Length).SequenceEqual(mark);
        private static int Find(byte[] a, int from, int size, byte[] mark) => from + a.AsSpan(from, size - from).IndexOf(mark);

        /// <summary>Base64 para bytes, sempre na mesma memória. Devolve quantos.</summary>
        private int Decode(byte[] a, int from, int to) {
            while (to > from && a[to - 1] == '=') to--;
            var size = (to - from) * 3 / 4;
            if (_jpeg.Length < size + 3) _jpeg = new byte[size * 2];
            byte[] t = Base64, o = _jpeg;
            var n = 0;
            for (; from < to; from += 4) {
                var v = t[a[from]] << 18 | (from + 1 < to ? t[a[from + 1]] : 0) << 12 | (from + 2 < to ? t[a[from + 2]] : 0) << 6 | (from + 3 < to ? t[a[from + 3]] : 0);
                o[n++] = (byte)(v >> 16);
                o[n++] = (byte)(v >> 8);
                o[n++] = (byte)v;
            }
            return size;
        }

        /// <summary>Uma aba nova ficaria na frente do site sem ninguém ver. Uma extensão pode abrir uma de boas-vindas.</summary>
        private void CloseOthers(params int[] waits) => Task.Run(async () => {
            try {
                foreach (var w in waits) {
                    await Task.Delay(w, _off.Token);
                    var any = false;
                    // Com o computador ocupado uma resposta pode falhar: a próxima volta tenta de novo.
                    try {
                        foreach (var t in Pages()) {
                            if (t.id == _target) continue;
                            any = true;
                            using (var c = new WebClient { Proxy = null }) c.DownloadString($"http://127.0.0.1:{_port}/json/close/{t.id}");
                        }
                    }
                    catch (WebException) { }
                    if (any) Send("Page.bringToFront");
                }
            }
            catch (OperationCanceledException) { }
        });

        private int Send(string method, string args = "", string session = null) {
            var id = Interlocked.Increment(ref _id);
            _outbox.Enqueue(Encoding.UTF8.GetBytes($"{{\"id\":{id},\"method\":\"{method}\",\"params\":{{{args}}}{(session == null ? "" : ",\"sessionId\":\"" + session + "\"")}}}"));
            _posted.Release();
            return id;
        }

        private async Task Post() {
            try {
                while (true) {
                    await _posted.WaitAsync(_off.Token);
                    if (_outbox.TryDequeue(out var data)) await _socket.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, _off.Token);
                }
            }
            // Conexão perdida: quem escuta percebe e avisa.
            catch (Exception e) when (e is OperationCanceledException || e is WebSocketException || e is ObjectDisposedException || e is InvalidOperationException) { }
        }

        private static string Quote(string s) {
            var b = new StringBuilder("\"");
            foreach (var c in s) {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < ' ' || c == '\u2028' || c == '\u2029') b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }

        private static string N(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        private int Do(string script, bool answer = false) => Send("Runtime.evaluate", "\"expression\":" + Quote(script) + (answer ? ",\"returnByValue\":true" : ",\"userGesture\":true"));
        /// <summary>O mesmo pedido, ao player de incorporar ou ao do site.</summary>
        private void OnVideo(string light, string site) => Do("(()=>{const f=window.forge;if(f){if(f.up){" + light + "}return}const v=window.__forgeVideo&&__forgeVideo();if(v){" + site + "}})()");
        private void Size() => Send("Emulation.setDeviceMetricsOverride", $"\"width\":{Wide},\"height\":{High},\"deviceScaleFactor\":1,\"mobile\":false");
        private int Wide => _big ? BigWidth : Width;
        private int High => (_big ? BigHeight : Height) + (_wide ? Theater : 0);
        // Em 480 a página é a mesma, e a imagem já sai menor.
        private float Shrink => Mathf.Min(1f, _quality / (float)Height);
        private void Cast(bool on) => Send(on ? "Page.startScreencast" : "Page.stopScreencast", on ? $"\"format\":\"jpeg\",\"quality\":78,\"maxWidth\":{Mathf.CeilToInt((_quality < Height ? Width : BigWidth) * Shrink)},\"maxHeight\":{Mathf.CeilToInt((BigHeight + Theater) * Shrink)}" : "");

        // Uso --------------------------------------------------------------------------------

        /// <summary>Só o player, sem o site em volta.</summary>
        public bool Light => Page is { light: true };
        public static bool SiteOnly(string id) => _siteOnly.Contains(id);

        private static readonly Regex From = new Regex(@"[?&]t=(\d+)");
        internal static int Start(string url) => From.Match(url) is { Success: true } m && int.TryParse(m.Groups[1].Value, out var t) ? t : 0;

        /// <summary>Antes do código de uma playlist: abre o player com ela, parado, só para saber os vídeos.</summary>
        internal const string ListMark = "playlist:";

        private string Address(string url) {
            var cc = MediaQueue.CaptionList[MediaQueue.Captions].code;
            if (url.StartsWith(ListMark, StringComparison.Ordinal)) return _host.Address("", 0, cc, url.Substring(ListMark.Length));
            var id = YouTube.IdOf(url);
            if (id != null && !SiteOnly(id)) return _host.Address(id, Start(url), cc);
            if (id == null && WebSites.Find(url, out var f)) {
                if (f.site == WebSites.Vimeo) return $"https://player.vimeo.com/video/{f.id}?autoplay=1" + (string.IsNullOrEmpty(f.more) ? "" : "&h=" + f.more);
                return _host.Address(f, url);
            }
            return url;
        }

        public void Go(string url) {
            var to = Address(url);
            var id = YouTube.IdOf(url);
            // Com o player já aberto o vídeo troca na hora, sem carregar a página de novo.
            var swap = Light && id != null && to != url;
            if (Page != null) Page.url = "";
            if (!swap) {
                _went = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                Fresh = false;
                _since = int.MaxValue;
            }
            if (!_open) _first = to;
            else if (swap) Do($"window.forge&&forge.up?forge.load('{id}',{Start(url)}):location.replace({Quote(to)})");
            else Send("Page.navigate", "\"url\":" + Quote(to));
        }

        /// <summary>O dono do vídeo não deixa incorporar: este abre no site.</summary>
        internal void UseSite(string id) {
            _siteOnly.Add(id);
            Go(YouTube.Page(id));
        }

        public void Play() => OnVideo("f.p.playVideo()", "v.play()");
        public void Pause() => OnVideo("f.p.pauseVideo()", "v.pause()");
        public void Seek(float to) => OnVideo($"f.p.seekTo({N(to)},true)", "v.currentTime=" + N(to));

        /// <summary>O YouTube só aceita legendas ao nascer o player: ele nasce de novo, no mesmo ponto.</summary>
        internal void Caption(string code, float at) => Do($"window.forge&&forge.up&&forge.again({N(at)},'{code}')");
        internal void Pace(float v) => Do($"window.forge&&forge.speed&&forge.speed({N(v)})");

        public void Volume(float v) {
            _loud = v;
            OnVideo($"f.vol({N(v)})", "v.muted=false;v.volume=" + N(v));
        }

        /// <summary>
        /// Dentro do player leve: o anúncio e o botão Pular, como no site.
        /// O volume dele só vai até 1%, e isso ainda se ouve. Zero calaria também o AudioLink: o mudo fica entre os dois.
        /// </summary>
        private void Inside() {
            var frame = _frame;
            if (!Light || frame == null) return;
            var hush = _loud < 0.01f ? "if(v&&v.volume>" + N(_loud * 1.01f) + ")v.volume=" + N(_loud) + ";" : "";
            _peek = Send("Runtime.evaluate", "\"returnByValue\":true,\"expression\":" + Quote("(()=>{const v=document.querySelector('video');" + hush + "const k=[...document.querySelectorAll('.ytp-skip-ad-button,.ytp-ad-skip-button-modern,.ytp-ad-skip-button')].find(b=>b.offsetParent),b=k?k.getBoundingClientRect():null;return JSON.stringify({t:v?v.currentTime:0,tall:v?v.videoHeight:0,ad:!!document.querySelector('.ad-showing'),sx:b?b.x+b.width/2:0,sy:b?b.y+b.height/2:0})})()"), frame);
        }

        /// <summary>Para de pedir imagens enquanto ninguém olha.</summary>
        public void Watch(bool on) {
            if (_watching == on) return;
            _watching = on;
            if (_open) Cast(on);
        }

        /// <param name="at">De 0 a 1, com a origem no canto de cima da página inteira.</param>
        private void Press(Vector2 at, bool down) {
            if (down) Mouse("mouseMoved", at, "\"button\":\"none\"");
            Mouse(down ? "mousePressed" : "mouseReleased", at, "\"button\":\"left\",\"clickCount\":1");
        }

        private void Mouse(string type, Vector2 at, string more) {
            if (_open) Send("Input.dispatchMouseEvent", $"\"type\":\"{type}\",\"x\":{N(at.x * Wide)},\"y\":{N(at.y * High)},{more}");
        }

        /// <summary>A parte da imagem que a tela mostra, na medida das texturas (origem embaixo).</summary>
        public Rect Crop {
            get {
                var p = Page;
                float wide = Wide, high = High;
                // A imagem ainda é da medida antiga por um instante: mostra inteira.
                if (!Full || p == null || Picture == null || p.w < 200f || p.h < 100f || Mathf.Abs(Picture.height / (float)Picture.width - high / wide) > 0.02f) return new Rect(0f, 0f, 1f, 1f);
                float x0 = Mathf.Clamp01(p.x / wide), x1 = Mathf.Clamp01((p.x + p.w) / wide), y0 = Mathf.Clamp01(p.y / high), y1 = Mathf.Clamp01((p.y + p.h) / high);
                return x1 - x0 < 0.1f || y1 - y0 < 0.1f ? new Rect(0f, 0f, 1f, 1f) : new Rect(x0, 1f - y1, x1 - x0, y1 - y0);
            }
        }

        /// <summary>O som que chegou desde a última vez, em pares.</summary>
        public int Sound(float[] into) => _sound?.Take(into) ?? 0;

        public void Tick() {
            _image.Take((data, w, h) => {
                if (Picture == null || Picture.width != w || Picture.height != h) {
                    if (Picture != null) Object.Destroy(Picture);
                    Picture = new Texture2D(w, h, TextureFormat.BGRA32, false) { name = "Site", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
                }
                Picture.LoadRawTextureData(data, w * h * 4);
                Picture.Apply(false);
            });
            if (Picture != null && _frames > _since) Fresh = true;
            if (_open && _quality != MediaQueue.Quality) {
                _quality = MediaQueue.Quality;
                if (_watching) { Cast(false); Cast(true); }
            }
            while (_news.TryDequeue(out var p)) {
                if (p.light && _inside is { } i) {
                    p.ad = i.ad;
                    p.tall = i.tall;
                    p.sx = i.sx;
                    p.sy = i.sy;
                    // O player só conta o ponto de tempos em tempos; o próprio vídeo sabe na hora.
                    if (!i.ad && !p.paused && p.at - i.at < 1.0) {
                        var t = i.t + (float)(p.at - i.at) * p.rate;
                        if (Mathf.Abs(t - p.t) < 1f) p.t = t;
                    }
                }
                Page = p;
                Stamp++;
                if (Arrived && p.born != _born) {
                    // O pedido de imagens fica preso à página em que foi feito: uma página nova precisa de outro.
                    _born = p.born;
                    if (_watching) { Cast(false); Cast(true); }
                    if (!Fresh) _since = _frames;
                }
                Follow(p);
            }
            if (!_open || Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + PollEvery;
            _look = Do("(()=>{const r=JSON.parse(window.forge?forge.look():location.hostname=='127.0.0.1'?'{\"host\":\"\",\"url\":\"\",\"title\":\"\",\"who\":\"\",\"error\":\"\"}':" + Look + ");r.born=performance.timeOrigin;return JSON.stringify(r)})()", true);
            Inside();
        }

        /// <summary>O botão Pular, e a medida da página para o que ela mostra.</summary>
        private void Follow(PageInfo p) {
            var press = _skip;
            SkipsAlone(ref press);
            if (press && p.sx > 0f && Time.unscaledTime > _nextSkip) {
                _skip = false;
                _nextSkip = Time.unscaledTime + 1f;
                var at = new Vector2(p.sx / Wide, p.sy / High);
                Press(at, true);
                Press(at, false);
            }
            Full = p.video && !p.light && YouTube.IdOf(p.url) != null;
            var big = _quality > Height && (p.light || p.kit || Full || p.host == "player.vimeo.com");
            if (Full != _wide || big != _big) {
                _wide = Full;
                _big = big;
                Size();
            }
            if (!_wide || p.theater || Time.unscaledTime < _nextWide) return;
            _nextWide = Time.unscaledTime + 1.5f;
            Do("(()=>{const b=document.querySelector('.ytp-size-button');if(b)b.click();scrollTo(0,0)})()");
        }

        // Janela -----------------------------------------------------------------------------

        [DllImport("user32")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] private static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
        private delegate bool Each(IntPtr w, IntPtr p);
        [DllImport("user32")] private static extern bool EnumWindows(Each f, IntPtr p);
        [DllImport("user32")] private static extern bool IsWindowVisible(IntPtr w);

        [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")] private class Taskbar { }
        [ComImport, Guid("56FDF342-FD6D-11d0-958A-006097C9A090"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ITaskbar {
            [PreserveSig] int HrInit();
            [PreserveSig] int AddTab(IntPtr w);
            [PreserveSig] int DeleteTab(IntPtr w);
        }

        /// <summary>Tira o botão da barra de tarefas e devolve o teclado a quem o tinha: a janela não serve para nada na mão do usuário.</summary>
        private void Quiet(int pid) {
            if (_hidden) return;
            _hidden = true;
            var mine = new List<IntPtr>();
            Each f = (w, _) => {
                GetWindowThreadProcessId(w, out var p);
                if (p == pid && IsWindowVisible(w)) mine.Add(w);
                return true;
            };
            EnumWindows(f, IntPtr.Zero);
            if (mine.Contains(GetForegroundWindow()) && _before != IntPtr.Zero) SetForegroundWindow(_before);
            try {
                var bar = (ITaskbar)new Taskbar();
                bar.HrInit();
                foreach (var w in mine) bar.DeleteTab(w);
            }
            catch (COMException) { }
        }

        // Fim --------------------------------------------------------------------------------

        [StructLayout(LayoutKind.Sequential)]
        private struct Limits {
            public long a, b;
            public uint flags;
            public UIntPtr c, d;
            public uint e;
            public UIntPtr f;
            public uint g, h;
            public ulong i, j, k, l, m, n;
            public UIntPtr o, p, q, r;
        }
        [DllImport("kernel32")] private static extern IntPtr CreateJobObject(IntPtr a, IntPtr name);
        [DllImport("kernel32")] private static extern bool SetInformationJobObject(IntPtr job, int kind, ref Limits l, int size);
        [DllImport("kernel32")] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32")] private static extern bool CloseHandle(IntPtr h);

        /// <summary>Se o Unity cair, o Windows fecha este Edge junto.</summary>
        private void Bind(Process p) {
            _job = CreateJobObject(IntPtr.Zero, IntPtr.Zero);
            var l = new Limits { flags = 0x2000 };
            SetInformationJobObject(_job, 9, ref l, Marshal.SizeOf<Limits>());
            AssignProcessToJobObject(_job, p.Handle);
        }

        private void End() {
            try { if (_process != null && !_process.HasExited) _process.Kill(); }
            catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { }
            var job = Interlocked.Exchange(ref _job, IntPtr.Zero);
            if (job != IntPtr.Zero) CloseHandle(job);
            var at = _profile;
            if (at == null) return;
            Task.Run(async () => {
                for (var i = 0; i < 10; i++) {
                    await Task.Delay(500);
                    if (Drop(at)) return;
                }
            });
        }

        private static bool Drop(string folder) {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }

        /// <summary>Perfis que sobraram de uma vez em que o Unity caiu. Os em uso não se deixam apagar.</summary>
        private static void Clean() {
            var root = Path.Combine(Path.GetTempPath(), Folder);
            if (!Directory.Exists(root)) return;
            foreach (var d in Directory.GetDirectories(root)) if (Directory.GetCreationTimeUtc(d) < DateTime.UtcNow.AddHours(-12)) Drop(d);
        }

        public void Dispose() {
            if (_off.IsCancellationRequested) return;
            _off.Cancel();
            _live.Remove(this);
            _open = false;
            _sound?.Dispose();
            _host.Dispose();
            End();
            if (Picture != null) { if (Application.isPlaying) Object.Destroy(Picture); else Object.DestroyImmediate(Picture); }
            Picture = null;
        }
    }
}
