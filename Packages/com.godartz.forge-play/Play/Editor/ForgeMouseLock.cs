using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Mantém o mouse dentro do teste, como num jogo. A trava do Unity não serve no editor: ele a nega sem um clique na aba Game,
    /// o Esc a desfaz, e prender o cursor num ponto só briga com outros programas de mouse. Aqui o cursor fica parado e invisível no
    /// meio da tela do jogo, e o movimento é lido antes do Windows (MouseGrip). Se isso falhar, o cursor anda livre e escondido dentro
    /// da tela, e só perto da borda volta ao meio.
    /// Só o Esc, ou ir para outro programa, devolve o mouse.
    /// </summary>
    [InitializeOnLoad]
    internal static class ForgeMouseLock {
        private const double Patience = 0.4;
        private const int PatienceTicks = 12, RefocusTicks = 3;
        private const float Toolbar = 22f;
        private static readonly Type Game = Type.GetType("UnityEditor.GameView,UnityEditor");
        private static readonly MethodInfo Allow = Game?.GetMethod("AllowCursorLockAndHide", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null);
        private static bool _holding;
        private static int _away, _unfocused;
        private static double _awaySince;

        static ForgeMouseLock() {
#if UNITY_EDITOR_WIN
            PlayInput.Mouse = Moved;
#endif
            EditorApplication.update += Check;
            EditorApplication.playModeStateChanged += _ => Release();
            AssemblyReloadEvents.beforeAssemblyReload += End;
            EditorApplication.quitting += End;
        }

        private static void End() {
            Release();
#if UNITY_EDITOR_WIN
            MouseGrip.WaitAll();
#endif
        }

        /// <summary>Solta o cursor do Windows. Necessário antes de abrir uma janela que espera resposta.</summary>
        public static void Release() {
            if (!_holding) return;
            _holding = false;
#if UNITY_EDITOR_WIN
            Drop();
            ClipCursor(IntPtr.Zero);
#endif
        }

        private static int _frames, _warps, _ignored, _freed, _shown, _refocused, _events, _pushed;
        private static float _seconds, _worst;

        /// <summary>Resumo do mouse no último teste, para achar defeitos que só aparecem com o aparelho do usuário.</summary>
        private static void Report() {
#if UNITY_EDITOR_WIN
            try {
                System.IO.File.WriteAllText("Library/GodArtzForgeMouse.txt", $"{DateTime.Now:s} quadros {_frames}, media {_seconds * 1000f / _frames:0.0} ms, pior {_worst * 1000f:0} ms, voltas ao meio {_warps}, ignoradas {_ignored}, trava refeita {_freed}, cursor reapareceu {_shown}, foco retomado {_refocused}, avisos {_events}, cursor empurrado {_pushed}, {MouseGrip.Summary()}\n");
            } catch (System.IO.IOException) { }
#endif
            _frames = _warps = _ignored = _freed = _shown = _refocused = _events = _pushed = 0;
            _seconds = _worst = 0f;
        }

        private static void Check() {
            var walk = PlaySession.Current?.Walk;
            if (walk == null && _frames > 0) Report();
            if (walk == null || PlayInput.Override != null || EditorApplication.isPaused || walk.Waiting) {
                _away = _unfocused = 0;
                Release();
                return;
            }
            if (!InFront()) {
                // Um aviso que pisca na frente não encerra o controle; ficar em outro programa, sim.
                Release();
                if (_away++ == 0) _awaySince = EditorApplication.timeSinceStartup;
                if (_away > PatienceTicks && EditorApplication.timeSinceStartup - _awaySince > Patience) walk.Pause();
                return;
            }
            _away = 0;
            var game = EditorWindow.focusedWindow;
            if (game == null || game.GetType() != Game) {
                // Com o mouse preso ninguém clicou fora: foi outra janela do editor que tomou o foco sozinha.
                game = Resources.FindObjectsOfTypeAll(Game).OfType<EditorWindow>().FirstOrDefault();
                if (game == null) return;
                if (++_unfocused >= RefocusTicks) {
                    _unfocused = 0;
                    _refocused++;
                    game.Focus();
                }
            } else _unfocused = 0;
            Hold(game);
            if (PlayInput.Locked) { Grab(); Hide(game); }
            else Drop();
        }

#if UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)] private struct Spot { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] private struct Box { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct Info { public int size, flags; public IntPtr cursor; public Spot at; }
        [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref Info info);
        [DllImport("user32.dll")] private static extern IntPtr SetCursor(IntPtr cursor);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out Spot at);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] private static extern bool SystemParametersInfo(int what, int a, out int value, int b);
        [DllImport("user32.dll")] private static extern bool ClipCursor(IntPtr none);
        [DllImport("user32.dll")] private static extern bool ClipCursor(ref Box box);
        [DllImport("user32.dll")] private static extern bool GetClipCursor(out Box box);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Box box);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Spot spot);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        private static readonly uint Me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

        private static bool InFront() {
            GetWindowThreadProcessId(GetForegroundWindow(), out var id);
            return id == Me;
        }

        /// <summary>O cursor não sai da tela do jogo.</summary>
        private static void Hold(EditorWindow game) {
            if (!Area(game, out var area)) return;
            _area = area;
            GetClipCursor(out var now);
            if (_holding && now.left == area.left && now.top == area.top && now.right == area.right && now.bottom == area.bottom) return;
            if (_holding) _freed++;
            _holding = true;
            ClipCursor(ref area);
        }

        private static void Hide(EditorWindow game) {
            var info = new Info { size = Marshal.SizeOf(typeof(Info)) };
            if (!GetCursorInfo(ref info) || (info.flags & 1) == 0) return;
            Allow?.Invoke(Allow.IsStatic ? null : game, new object[] { true });
            _shown++;
            Cursor.visible = true;
            Cursor.visible = false;
            SetCursor(IntPtr.Zero);
        }

        private static MouseGrip _grip;
        private static bool _refused;
        private static Texture2D _nothing;

        /// <summary>Com o mouse preso, o movimento é nosso e o cursor não sai do meio da tela do jogo.</summary>
        private static void Grab() {
            if (_grip == null && !_refused) {
                _grip = MouseGrip.Take();
                _refused = _grip == null;
                if (_nothing == null) {
                    _nothing = new Texture2D(32, 32, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                    _nothing.SetPixels32(new Color32[32 * 32]);
                    _nothing.Apply();
                }
                // Se algo mandar o cursor aparecer, o que aparece é uma imagem vazia.
                Cursor.SetCursor(_nothing, Vector2.zero, CursorMode.Auto);
            }
            if (_grip == null) return;
            _grip.Beat();
            var middle = Middle;
            if (!GetCursorPos(out var now) || Mathf.Abs(now.x - middle.x) < 3 && Mathf.Abs(now.y - middle.y) < 3) return;
            _pushed++;
            SetCursorPos(middle.x, middle.y);
        }

        private static void Drop() {
            if (_grip == null && !_refused) return;
            _grip?.Let();
            _grip = null;
            _refused = false;
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }

        private static Spot Middle => new Spot { x = (_area.left + _area.right) / 2, y = (_area.top + _area.bottom) / 2 };

        private static Box _area;
        private static Spot _last, _before, _pace;
        private static int _frame = -1;
        private static bool _warped;

        /// <summary>Quanto o mouse andou desde o quadro anterior, na mesma medida dos eixos do Unity.</summary>
        private static Vector2 Moved() {
            if (!_holding || !GetCursorPos(out var now)) return Vector2.zero;
            int width = _area.right - _area.left, height = _area.bottom - _area.top;
            var middle = Middle;
            var fresh = _frame != Time.frameCount - 1;
            _frame = Time.frameCount;
            if (_grip != null) {
                _grip.Read(out var x, out var y, out var events);
                _last = now;
                _warped = false;
                if (fresh) return Vector2.zero;
                Count();
                _events += events;
                return new Vector2(x, -y) * Scale;
            }
            if (fresh) {
                // Acabou de ganhar o controle: o caminho até aqui não é giro.
                _pace = default;
                Warp(now, middle);
                return Vector2.zero;
            }
            // Mesa digitalizadora e acesso remoto mandam a posição, não o movimento: a volta ao meio não vale para eles.
            // O cursor segue de onde estava antes ou do meio; a velocidade que ele trazia diz qual dos dois.
            if (_warped && (now.x != _last.x || now.y != _last.y)) {
                _warped = false;
                if (Gap(now, _before) < Gap(now, _last)) {
                    _last = _before;
                    _ignored++;
                }
            }
            Count();
            var moved = new Vector2(now.x - _last.x, _last.y - now.y);
            if (!_warped) _pace = new Spot { x = now.x - _last.x, y = now.y - _last.y };
            _last = now;
            if (!_warped && (Mathf.Abs(now.x - middle.x) > width / 4 || Mathf.Abs(now.y - middle.y) > height / 4)) Warp(now, middle);
            return moved * Scale;
        }

        private static void Count() {
            _frames++;
            _seconds += Time.unscaledDeltaTime;
            _worst = Mathf.Max(_worst, Time.unscaledDeltaTime);
        }

        private static float Scale => AxisPerCount / (Speed() * EditorGUIUtility.pixelsPerPoint);

        private const float AxisPerCount = 0.05f;

        private static int Gap(Spot at, Spot from) => Mathf.Abs(at.x - from.x - _pace.x) + Mathf.Abs(at.y - from.y - _pace.y);

        private static void Warp(Spot from, Spot to) {
            _before = from;
            _warps++;
            _warped = SetCursorPos(to.x, to.y);
            _last = _warped ? to : from;
        }

        /// <summary>A velocidade do ponteiro e a escala do monitor mudam os pixels por movimento; dividir por elas mantém o giro igual para todos.</summary>
        private static float Speed() {
            if (!SystemParametersInfo(0x70, 0, out var s, 0)) return 1f;
            return s <= 2 ? s / 32f : s <= 10 ? (s - 2) / 8f : 1f + (s - 10) / 4f;
        }

        /// <summary>A tela do jogo em pixels do Windows. Devolve false se a janela da frente não é a que tem a aba.</summary>
        private static bool Area(EditorWindow game, out Box area) {
            area = default;
            // Por dentro das bordas, do título e do menu.
            var window = GetForegroundWindow();
            var corner = new Spot();
            if (!GetClientRect(window, out var inner) || !ClientToScreen(window, ref corner)) return false;
            var main = EditorGUIUtility.GetMainWindowPosition();
            var at = game.position;
            var k = EditorGUIUtility.pixelsPerPoint;
            float width = inner.right;
            // Aba solta: a janela é só dela.
            var whole = main.Contains(at.center) ? main : new Rect(at.xMin, at.yMin, at.width, at.height);
            if (Mathf.Abs(width - whole.width * k) > width * 0.1f) return false;
            float top = whole == main ? (at.yMin - main.yMin) * k : inner.bottom - at.height * k;
            area.left = Mathf.RoundToInt(corner.x + (at.xMin - whole.xMin) * k);
            area.right = Mathf.RoundToInt(area.left + at.width * k);
            area.bottom = Mathf.RoundToInt(corner.y + top + at.height * k);
            area.top = Mathf.RoundToInt(corner.y + top + Toolbar * k);
            return area.right > area.left && area.bottom > area.top;
        }
#else
        private static bool InFront() => UnityEditorInternal.InternalEditorUtility.isApplicationActive;
        private static void Grab() { }
        private static void Drop() { }
        private static void Hold(EditorWindow game) => _holding = true;
        private static void Hide(EditorWindow game) => Allow?.Invoke(Allow.IsStatic ? null : game, new object[] { true });
#endif
    }
}
