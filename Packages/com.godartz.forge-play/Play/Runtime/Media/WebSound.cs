using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Uma cópia do som de um programa só, pela captura por processo do Windows (10 de 2020 em diante). Nada vai para o disco.
    /// Roda em linha própria: o Windows entrega o som aos poucos, e o Unity recolhe quando pode.
    /// </summary>
    internal sealed class WebSound : IDisposable {
        public const int Rate = 48000;
        private const int Ring = Rate * 2;
        private const uint Loopback = 0x20000, Convert = 0x80000000, Silent = 2;

        [ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAgile { }
        [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IHandler { void ActivateCompleted(IOperation op); }
        [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IOperation { void GetActivateResult(out int code, [MarshalAs(UnmanagedType.IUnknown)] out object made); }
        // A ordem das funções é a do Windows; as que não uso ficam só para guardar o lugar.
        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IClient {
            [PreserveSig] int Initialize(int mode, uint flags, long buffer, long period, IntPtr format, IntPtr session);
            [PreserveSig] int GetBufferSize(out uint n);
            [PreserveSig] int GetStreamLatency(out long n);
            [PreserveSig] int GetCurrentPadding(out uint n);
            [PreserveSig] int IsFormatSupported(int mode, IntPtr format, out IntPtr near);
            [PreserveSig] int GetMixFormat(out IntPtr format);
            [PreserveSig] int GetDevicePeriod(out long a, out long b);
            [PreserveSig] int Start();
            [PreserveSig] int Stop();
            [PreserveSig] int Reset();
            [PreserveSig] int SetEventHandle(IntPtr h);
            [PreserveSig] int GetService(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object made);
        }
        [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ICapture {
            [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong a, out ulong b);
            [PreserveSig] int ReleaseBuffer(uint frames);
            [PreserveSig] int GetNextPacketSize(out uint frames);
        }

        [DllImport("Mmdevapi.dll", ExactSpelling = true, PreserveSig = false)]
        private static extern void ActivateAudioInterfaceAsync([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid id, IntPtr ask, IHandler done, out IOperation op);

        private sealed class Waiter : IHandler, IAgile {
            public readonly ManualResetEventSlim done = new ManualResetEventSlim();
            public void ActivateCompleted(IOperation op) => done.Set();
        }

        private readonly float[] _ring = new float[Ring * 2];
        private readonly object _lock = new object();
        private long _in, _out;
        private volatile bool _stop;
        private volatile string _problem;
        private readonly Thread _thread;

        /// <summary>Por que o som não chega, ou null.</summary>
        public string Problem => _problem;

        public WebSound(int process) {
            _thread = new Thread(() => {
                try { Listen(process); }
                catch (Exception e) { _problem = e.Message; }
            }) { IsBackground = true, Name = "Forge: som do YouTube" };
            _thread.SetApartmentState(ApartmentState.MTA);
            _thread.Start();
        }

        /// <summary>Recolhe o que chegou desde a última vez, em pares esquerda e direita. Se passou tempo demais, só o mais novo.</summary>
        /// <returns>Quantos valores foram escritos.</returns>
        public int Take(float[] into) {
            lock (_lock) {
                var n = (int)Math.Min(_in - _out, into.Length);
                _out = _in - n;
                for (var i = 0; i < n; i++) into[i] = _ring[(int)((_out + i) % _ring.Length)];
                _out = _in;
                return n;
            }
        }

        private void Listen(int process) {
            IntPtr ask = Marshal.AllocHGlobal(12), box = Marshal.AllocHGlobal(24), format = Marshal.AllocHGlobal(18);
            IClient client = null;
            try {
                // Capta este processo e os que ele abriu, e mais nenhum.
                Marshal.WriteInt32(ask, 0, 1);
                Marshal.WriteInt32(ask, 4, process);
                Marshal.WriteInt32(ask, 8, 0);
                for (var i = 0; i < 24; i++) Marshal.WriteByte(box, i, 0);
                Marshal.WriteInt16(box, 0, 65);
                Marshal.WriteInt32(box, 8, 12);
                Marshal.WriteIntPtr(box, 16, ask);
                var wait = new Waiter();
                var id = typeof(IClient).GUID;
                ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref id, box, wait, out var op);
                if (!wait.done.Wait(5000)) { _problem = "sem resposta do Windows"; return; }
                op.GetActivateResult(out var code, out var made);
                if (code < 0) { _problem = "erro 0x" + code.ToString("X"); return; }
                client = (IClient)made;
                // Estéreo em números quebrados: baixar o volume quase a zero não perde detalhe.
                Marshal.WriteInt16(format, 0, 3);
                Marshal.WriteInt16(format, 2, 2);
                Marshal.WriteInt32(format, 4, Rate);
                Marshal.WriteInt32(format, 8, Rate * 8);
                Marshal.WriteInt16(format, 12, 8);
                Marshal.WriteInt16(format, 14, 32);
                Marshal.WriteInt16(format, 16, 0);
                code = client.Initialize(0, Loopback | Convert, 2000000, 0, format, IntPtr.Zero);
                if (code < 0) { _problem = "erro 0x" + code.ToString("X"); return; }
                id = typeof(ICapture).GUID;
                client.GetService(ref id, out made);
                var capture = (ICapture)made;
                client.Start();
                var some = new float[Rate];
                while (!_stop) {
                    if (capture.GetNextPacketSize(out var next) < 0) { _problem = "a saída de áudio mudou"; return; }
                    while (next > 0 && !_stop) {
                        if (capture.GetBuffer(out var data, out var frames, out var flags, out _, out _) < 0) break;
                        var n = Math.Min((int)frames * 2, some.Length);
                        if ((flags & Silent) != 0) Array.Clear(some, 0, n); else Marshal.Copy(data, some, 0, n);
                        lock (_lock) {
                            for (var i = 0; i < n; i++) _ring[(int)((_in + i) % _ring.Length)] = some[i];
                            _in += n;
                        }
                        capture.ReleaseBuffer(frames);
                        capture.GetNextPacketSize(out next);
                    }
                    Thread.Sleep(5);
                }
            } finally {
                client?.Stop();
                Marshal.FreeHGlobal(ask);
                Marshal.FreeHGlobal(box);
                Marshal.FreeHGlobal(format);
            }
        }

        public void Dispose() {
            _stop = true;
            _thread.Join(500);
        }
    }
}
