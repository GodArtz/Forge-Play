#if UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Fica com o movimento do mouse antes do Windows e de qualquer outro programa: o cursor nem sai do lugar, e ferramentas
    /// que levam o mouse para outro computador (Mouse Without Borders) não têm o que desfazer. Cliques e roda passam normalmente.
    /// Roda numa linha própria, porque o Windows espera a resposta a cada movimento. Se o teste travar, o mouse volta sozinho.
    /// </summary>
    internal sealed class MouseGrip {
        private const int LowLevelMouse = 14, MoveMessage = 0x200, QuitMessage = 0x12, RenewMessage = 0x8001;
        private const int Alive = 500, Renew = 2000, FarAway = 150;

        [StructLayout(LayoutKind.Sequential)] private struct Spot { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] private struct Event { public Spot at; public uint data, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] private struct Message { public IntPtr window; public uint id; public IntPtr w, l; public uint time; public Spot at; public uint more; }
        private delegate IntPtr Hook(int code, IntPtr what, IntPtr data);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookExW(int kind, Hook hook, IntPtr module, uint thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr what, IntPtr data);
        [DllImport("user32.dll")] private static extern int GetMessageW(out Message m, IntPtr window, uint min, uint max);
        [DllImport("user32.dll")] private static extern bool PeekMessageW(out Message m, IntPtr window, uint min, uint max, uint remove);
        [DllImport("user32.dll")] private static extern bool PostThreadMessageW(uint thread, uint id, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out Spot at);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string name);

        private static readonly List<Thread> Threads = new List<Thread>();
        /// <summary>O aparelho manda a posição, não o movimento: mesa digitalizadora ou acesso remoto.</summary>
        private static volatile bool _absolute;
        private static int _largest, _sent;
        /// <summary>Maior passo e quantos vieram de outro programa, para o registro do teste.</summary>
        public static string Summary() {
            var s = $"maior passo {_largest} px, de outro programa {_sent}, lido como posicao {_absolute}";
            _largest = _sent = 0;
            return s;
        }

        private readonly ManualResetEvent _ready = new ManualResetEvent(false);
        private readonly Hook _hook;
        private IntPtr _handle;
        private uint _thread;
        private volatile bool _on = true;
        private int _x, _y, _events, _beat, _renewed, _streak, _since;
        private Spot _last;

        private MouseGrip() => _hook = Catch;

        /// <summary>Null se o Windows não deixou.</summary>
        public static MouseGrip Take() {
            var g = new MouseGrip();
            g._beat = g._renewed = Environment.TickCount;
            var t = new Thread(g.Run) { IsBackground = true, Name = "Forge mouse", Priority = ThreadPriority.Highest };
            Threads.RemoveAll(x => !x.IsAlive);
            Threads.Add(t);
            t.Start();
            g._ready.WaitOne(1000);
            if (g._handle != IntPtr.Zero) return g;
            g.Let();
            return null;
        }

        /// <summary>Chamado a cada quadro enquanto o mouse for do jogo.</summary>
        public void Beat() {
            var now = Environment.TickCount;
            _beat = now;
            if (now - _renewed < Renew) return;
            // Quem se instala por último é ouvido primeiro, e o Windows descarta quem demorou a responder.
            _renewed = now;
            PostThreadMessageW(_thread, RenewMessage, IntPtr.Zero, IntPtr.Zero);
        }

        /// <summary>Pixels andados desde a última leitura, e quantos avisos chegaram.</summary>
        public void Read(out int x, out int y, out int events) {
            x = Interlocked.Exchange(ref _x, 0);
            y = Interlocked.Exchange(ref _y, 0);
            events = Interlocked.Exchange(ref _events, 0);
        }

        public void Let() {
            _on = false;
            PostThreadMessageW(_thread, QuitMessage, IntPtr.Zero, IntPtr.Zero);
        }

        /// <summary>Antes de recarregar os scripts nada pode estar chamando código daqui.</summary>
        public static void WaitAll() {
            foreach (var t in Threads) t.Join(1500);
            Threads.Clear();
        }

        private void Run() {
            _thread = GetCurrentThreadId();
            PeekMessageW(out _, IntPtr.Zero, 0, 0, 0); // cria a fila de mensagens
            _handle = Install();
            _ready.Set();
            while (GetMessageW(out var m, IntPtr.Zero, 0, 0) > 0) {
                if (m.id != RenewMessage) continue;
                var next = Install();
                if (next == IntPtr.Zero) continue;
                UnhookWindowsHookEx(_handle);
                _handle = next;
            }
            if (_handle != IntPtr.Zero) UnhookWindowsHookEx(_handle);
        }

        private IntPtr Install() => SetWindowsHookExW(LowLevelMouse, _hook, GetModuleHandleW(null), 0);

        /// <summary>
        /// Posição ou movimento? Errar aqui trava o mouse: as idas e voltas de um mouse comum se anulariam. Por isso só vale
        /// como posição o que fica longe do cursor parado por mais tempo do que um puxão de mouse consegue, e um mouse comum
        /// que volte a andar devagar desfaz a conclusão.
        /// </summary>
        private void Judge(Spot at, bool injected, int away, int moved) {
            var now = Environment.TickCount;
            if (_absolute) {
                _streak = away <= 6 ? _streak + 1 : 0;
                if (_streak >= 8) { _absolute = false; _streak = 0; }
                return;
            }
            if (away <= FarAway || moved >= away / 4) { _streak = 0; return; }
            if (_streak++ == 0) _since = now;
            if (_streak < (injected ? 15 : 40) || now - _since < (injected ? 150 : 400)) return;
            _absolute = true;
            _streak = 0;
        }

        private IntPtr Catch(int code, IntPtr what, IntPtr data) {
            if (code < 0 || (int)what != MoveMessage || !_on || Environment.TickCount - _beat > Alive || !GetCursorPos(out var from))
                return CallNextHookEx(IntPtr.Zero, code, what, data);
            var info = Marshal.PtrToStructure<Event>(data);
            var at = info.at;
            int x = at.x - from.x, y = at.y - from.y;
            int moved = Math.Abs(at.x - _last.x) + Math.Abs(at.y - _last.y), away = Math.Abs(x) + Math.Abs(y);
            if (away > _largest) _largest = away;
            if ((info.flags & 1) != 0) _sent++;
            Judge(at, (info.flags & 1) != 0, away, moved);
            if (_absolute) {
                // Caneta que saiu e voltou noutro lugar: o salto não é movimento.
                var jump = moved > FarAway * 4;
                x = jump ? 0 : at.x - _last.x;
                y = jump ? 0 : at.y - _last.y;
            }
            _last = at;
            Interlocked.Add(ref _x, x);
            Interlocked.Add(ref _y, y);
            Interlocked.Increment(ref _events);
            return (IntPtr)1;
        }
    }
}
#endif
