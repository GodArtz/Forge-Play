using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// A página do Forge com o player oficial de incorporar do site, e mais nada. YouTube: developers.google.com/youtube/iframe_api_reference
    /// O player só aceita rodar dentro de um endereço de verdade, então ela é servida por este computador e só para ele.
    /// </summary>
    internal sealed class WebHost : IDisposable {
        private const string Page = @"<!doctype html><meta charset=utf-8><meta name=referrer content=strict-origin-when-cross-origin><title>GodArtz Forge</title>
<style>html,body{margin:0;height:100%;background:#000;overflow:hidden}iframe{width:100vw;height:100vh;border:0;display:block}</style><div id=p></div>
<script>
const q=new URLSearchParams(location.search);
window.forge={id:q.get('v'),l:q.get('l')||'',cc:q.get('cc')||'',pace:1,v:1,refused:0,s:-1,
make(t){const f=this,o={autoplay:f.l?0:1,controls:0,iv_load_policy:3,playsinline:1,rel:0,fs:0,hl:'pt',origin:location.origin};if(f.l){o.listType='playlist';o.list=f.l}if(t>0)o.start=Math.floor(t);if(f.cc){o.cc_load_policy=1;o.cc_lang_pref=f.cc}
if(!document.getElementById('p')){const d=document.createElement('div');d.id='p';document.body.prepend(d)}
const a={width:'100%',height:'100%',playerVars:o};if(!f.l)a.videoId=f.id;const me=()=>f.p===p;
a.events={onReady:e=>{if(!me())return;f.up=1;f.vol(f.v);if(f.l)return;if(t>0)e.target.seekTo(t,true);e.target.playVideo()},onStateChange:e=>{if(!me())return;f.s=e.data;if(e.data==1)f.speed(f.pace)},onError:e=>{if(me())f.refused=e.data}};
const p=new YT.Player('p',a);f.p=p},
again(t,cc){this.cc=cc;this.up=0;this.s=-1;this.refused=0;this.p.destroy();this.make(t)},
speed(r){this.pace=r;if(this.up&&this.p.getPlaybackRate()!=r)this.p.setPlaybackRate(r)},
load(id,t){this.id=id;this.l='';this.refused=0;this.s=-1;this.p.loadVideoById({videoId:id,startSeconds:t})},
vol(v){this.v=v;if(!this.up)return;this.p.unMute();this.p.setVolume(v>0?Math.max(1,Math.round(v*100)):0)},
look(){const u=this.up,d=u&&this.p.getVideoData?this.p.getVideoData()||{}:{},s=this.s,n=x=>isFinite(x)?x:0;
return JSON.stringify({light:true,up:!!u,cc:this.cc,pace:this.pace,rate:u&&s==1?this.p.getPlaybackRate()||1:this.pace,list:u&&this.l?(this.p.getPlaylist()||[]).join(' '):'',host:'www.youtube.com',url:'https://www.youtube.com/watch?v='+this.id,title:d.title||'',who:d.author||'',error:this.refused==100?'este vídeo não existe mais ou é privado':this.refused==5?'o player não conseguiu tocar este vídeo':'',refused:this.refused,
video:!this.refused&&(s>-1),t:u?n(this.p.getCurrentTime()):0,len:u?n(this.p.getDuration()):0,live:!!d.isLive,vol:this.v,paused:s!=1&&s!=3,ended:s==0,ready:s!=3&&s!=-1})}};
function onYouTubeIframeAPIReady(){if(forge.id||forge.l)forge.make(+q.get('t')||0)}
</script><script src='https://www.youtube.com/iframe_api'></script>";

        /// <summary>O mesmo para a Twitch (dev.twitch.tv/docs/embed) e o SoundCloud (developers.soundcloud.com/docs/api/html5-widget).</summary>
        private const string Kit = @"<!doctype html><meta charset=utf-8><title>GodArtz Forge</title>
<style>html,body{margin:0;height:100%;background:#000;overflow:hidden}#p,iframe{width:100vw;height:100vh;border:0;display:block}</style><div id=p></div>
<script>
const q=new URLSearchParams(location.search),k=q.get('k'),c=q.get('c'),m=q.get('m'),n=x=>isFinite(x)?x:0;
window.forge={v:1,on:false,s:'',t:0,len:0,title:'',who:'',thumb:'',bad:'',vol(v){this.v=v;if(this.up)this.set(v)},
look(){if(this.up&&this.ask)this.ask();return JSON.stringify({kit:true,host:k,url:q.get('u'),title:this.title,who:this.who,thumb:this.thumb,error:this.bad,refused:0,video:this.on,t:n(this.t),len:n(this.len),live:m=='channel',vol:this.v,paused:this.s!='play',ended:this.s=='end',ready:this.on})}};
const f=forge,add=(s,go)=>{const e=document.createElement('script');e.src=s;e.onload=go;e.onerror=()=>f.bad='o player do site não carregou';document.head.append(e)};
if(k=='Twitch')add('https://player.twitch.tv/js/embed/v1.js',()=>{
const w=new Twitch.Player('p',{width:'100%',height:'100%',parent:['localhost'],autoplay:true,muted:false,allowfullscreen:false,[m]:c}),P=Twitch.Player;f.title=m=='channel'?c:'';f.who='Twitch';
f.p={playVideo:()=>w.play(),pauseVideo:()=>w.pause(),seekTo:t=>w.seek(t)};f.set=v=>{w.setMuted(false);w.setVolume(v<.01?0:v)};f.ask=()=>{f.t=w.getCurrentTime();f.len=m=='video'?w.getDuration():0};
w.addEventListener(P.READY,()=>{f.up=1;f.vol(f.v)});w.addEventListener(P.PLAYING,()=>{f.s='play';f.on=true;f.bad=''});w.addEventListener(P.PAUSE,()=>f.s='pause');w.addEventListener(P.ENDED,()=>f.s='end');w.addEventListener(P.OFFLINE,()=>f.bad='este canal não está ao vivo agora')});
else{const e=document.createElement('iframe');e.allow='autoplay';e.src='https://w.soundcloud.com/player/?auto_play=true&visual=true&show_comments=false&url='+encodeURIComponent(c);document.getElementById('p').replaceWith(e);
add('https://w.soundcloud.com/player/api.js',()=>{const w=SC.Widget(e),E=SC.Widget.Events,about=()=>{w.getDuration(d=>f.len=d/1000);w.getCurrentSound(s=>{if(!s)return;f.title=s.title;f.who=s.user?s.user.username:'';f.thumb=s.artwork_url||''})};
f.p={playVideo:()=>w.play(),pauseVideo:()=>w.pause(),seekTo:t=>w.seekTo(t*1000)};f.set=v=>w.setVolume(v*100);
w.bind(E.READY,()=>{f.up=1;f.vol(f.v);about();w.play()});w.bind(E.PLAY,()=>{f.s='play';f.on=true;about()});w.bind(E.PAUSE,()=>{if(f.s!='end')f.s='pause'});w.bind(E.PLAY_PROGRESS,x=>f.t=x.currentPosition/1000);w.bind(E.ERROR,()=>f.bad='esta música não toca fora do site');
w.bind(E.FINISH,()=>w.getSounds(a=>w.getCurrentSoundIndex(i=>{if(i>=a.length-1)f.s='end'})))})}
</script>";

        private readonly TcpListener _door = new TcpListener(IPAddress.Loopback, 0);
        private readonly string _root;

        public WebHost() {
            _door.Start();
            _root = $"http://127.0.0.1:{((IPEndPoint)_door.LocalEndpoint).Port}/";
            Task.Run(Serve);
        }

        public string Address(string id, int from, string captions, string list = "") => $"{_root}?v={id}&t={from}&cc={captions}&l={list}";

        // A Twitch só aceita ser incorporada por um nome, não por um número de IP.
        internal string Address(WebSites.Found f, string at) => $"{_root.Replace("127.0.0.1", "localhost")}?k={f.site}&m={f.more}&c={Uri.EscapeDataString(f.id)}&u={Uri.EscapeDataString(at)}";

        private async Task Serve() {
            byte[] page = Encoding.UTF8.GetBytes(Page), kit = Encoding.UTF8.GetBytes(Kit);
            while (true) {
                TcpClient c;
                try { c = await _door.AcceptTcpClientAsync(); }
                catch (Exception e) when (e is ObjectDisposedException || e is SocketException || e is InvalidOperationException) { return; }
                _ = Task.Run(async () => {
                    try {
                        using (c) using (var s = c.GetStream()) {
                            var line = await new StreamReader(s).ReadLineAsync() ?? "";
                            var body = line.StartsWith("GET /?k=", StringComparison.Ordinal) ? kit : page;
                            var ours = body == kit || line.StartsWith("GET /?v=", StringComparison.Ordinal);
                            var head = Encoding.ASCII.GetBytes((ours ? "HTTP/1.1 200 OK" : "HTTP/1.1 404 Not Found") + $"\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {(ours ? body.Length : 0)}\r\nConnection: close\r\n\r\n");
                            await s.WriteAsync(head, 0, head.Length);
                            if (ours) await s.WriteAsync(body, 0, body.Length);
                        }
                    }
                    catch (Exception e) when (e is IOException || e is ObjectDisposedException || e is SocketException) { }
                });
            }
        }

        public void Dispose() => _door.Stop();
    }
}
