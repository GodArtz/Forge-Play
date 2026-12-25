using System;
using System.Runtime.InteropServices;

namespace GodArtz.Forge.Play {
    /// <summary>Abre imagens JPEG pelo Windows (GDI+), fora da linha principal do Unity: lá cada quadro custaria metade do tempo dele.</summary>
    internal sealed class WebImage : IDisposable {
        private const int Bgra = 0x26200A, FlipY = 6, ReadToMine = 1 | 4;

        [StructLayout(LayoutKind.Sequential)] private struct Start { public uint version; public IntPtr debug; public int noThread, noCodecs; }
        [StructLayout(LayoutKind.Sequential)] private struct Box { public int x, y, width, height; }
        [StructLayout(LayoutKind.Sequential)] private struct Bits { public int width, height, stride, format; public IntPtr scan, reserved; }
        [DllImport("gdiplus")] private static extern int GdiplusStartup(out IntPtr token, ref Start input, IntPtr output);
        [DllImport("gdiplus")] private static extern void GdiplusShutdown(IntPtr token);
        [DllImport("gdiplus")] private static extern int GdipCreateBitmapFromStream(IntPtr stream, out IntPtr image);
        [DllImport("gdiplus")] private static extern int GdipGetImageWidth(IntPtr image, out int v);
        [DllImport("gdiplus")] private static extern int GdipGetImageHeight(IntPtr image, out int v);
        [DllImport("gdiplus")] private static extern int GdipImageRotateFlip(IntPtr image, int how);
        [DllImport("gdiplus")] private static extern int GdipBitmapLockBits(IntPtr image, ref Box box, int mode, int format, ref Bits bits);
        [DllImport("gdiplus")] private static extern int GdipBitmapUnlockBits(IntPtr image, ref Bits bits);
        [DllImport("gdiplus")] private static extern int GdipDisposeImage(IntPtr image);
        [DllImport("shlwapi")] private static extern IntPtr SHCreateMemStream(byte[] data, int size);

        private IntPtr _token, _back, _front;
        private int _backSize, _frontSize, _width, _height;
        private bool _fresh;
        private readonly object _lock = new object();

        public WebImage() {
            var s = new Start { version = 1 };
            GdiplusStartup(out _token, ref s, IntPtr.Zero);
        }

        /// <summary>Abre um quadro e o deixa pronto para <see cref="Take"/>, já com a primeira linha embaixo, como o Unity quer.</summary>
        public bool Read(byte[] jpeg, int length) {
            var stream = SHCreateMemStream(jpeg, length);
            if (stream == IntPtr.Zero) return false;
            var image = IntPtr.Zero;
            try {
                if (GdipCreateBitmapFromStream(stream, out image) != 0) return false;
                GdipGetImageWidth(image, out var w);
                GdipGetImageHeight(image, out var h);
                GdipImageRotateFlip(image, FlipY);
                var size = w * h * 4;
                if (_backSize != size) {
                    if (_back != IntPtr.Zero) Marshal.FreeHGlobal(_back);
                    _back = Marshal.AllocHGlobal(size);
                    _backSize = size;
                }
                var box = new Box { width = w, height = h };
                var bits = new Bits { width = w, height = h, stride = w * 4, format = Bgra, scan = _back };
                if (GdipBitmapLockBits(image, ref box, ReadToMine, Bgra, ref bits) != 0) return false;
                GdipBitmapUnlockBits(image, ref bits);
                lock (_lock) {
                    (_back, _front) = (_front, _back);
                    (_backSize, _frontSize) = (_frontSize, _backSize);
                    _width = w;
                    _height = h;
                    _fresh = true;
                }
                return true;
            } finally {
                if (image != IntPtr.Zero) GdipDisposeImage(image);
                Marshal.Release(stream);
            }
        }

        /// <summary>Entrega o quadro mais novo, se houver um que ainda não foi visto.</summary>
        public void Take(Action<IntPtr, int, int> use) {
            lock (_lock) {
                if (!_fresh) return;
                _fresh = false;
                use(_front, _width, _height);
            }
        }

        public void Dispose() {
            lock (_lock) {
                if (_back != IntPtr.Zero) Marshal.FreeHGlobal(_back);
                if (_front != IntPtr.Zero) Marshal.FreeHGlobal(_front);
                _back = _front = IntPtr.Zero;
                _backSize = _frontSize = 0;
                _fresh = false;
                if (_token != IntPtr.Zero) GdiplusShutdown(_token);
                _token = IntPtr.Zero;
            }
        }
    }
}
