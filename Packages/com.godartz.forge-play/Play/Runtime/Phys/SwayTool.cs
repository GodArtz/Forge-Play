using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// A física numa câmera: acende a parte debaixo do cursor, escolhe com o clique e puxa com o arraste. O direito fixa o que está puxado.
    /// A tela do jogo e a aba Scene têm um cada, com a mesma escolha.
    /// </summary>
    public sealed class SwayTool : IDisposable {
        private const float Near = 15f, Least = 5f, Most = 13f;

        private readonly SwayDesk _desk;
        private readonly SwayArt _art = new SwayArt();
        private readonly List<Vector3> _at = new List<Vector3>();
        private readonly List<float> _half = new List<float>();
        private readonly Dictionary<SwayChain, float> _lit = new Dictionary<SwayChain, float>();
        private Camera _camera;
        private SwayChain _over;
        private int _end;
        private Vector3 _spot;
        private bool _held;
        private float _deep;
        private string _note;
        private float _noteUntil;

        public SwayTool(SwayDesk desk) => _desk = desk;

        /// <summary>O mouse é da física até soltar o botão.</summary>
        public bool Dragging => _held;
        /// <summary>O cursor está em algo que responde ao clique.</summary>
        public bool Ready => _held || _over != null;

        /// <summary>O que o clique faz agora.</summary>
        public string Hint {
            get {
                if (_note != null && Time.unscaledTime < _noteUntil) return _note;
                if (_held && _desk.Holding) return $"Puxando {_desk.Selected?.Name} · {(_desk.Selected?.CanPin == true ? "botão direito fixa" : "esta não deixa fixar")} · a roda aproxima e afasta";
                if (_over == null) return null;
                switch (_over.State) {
                    case SwayState.Pinned: return $"{_over.Name} · fixada: arraste para soltar";
                    case SwayState.Locked: return $"{_over.Name} · clique escolhe · não deixa puxar";
                    default: return $"{_over.Name} · clique escolhe, arraste puxa";
                }
            }
        }

        // Entrada --------------------------------------------------------------------------

        /// <param name="pointer">Em pixels da câmera, com a origem embaixo.</param>
        /// <param name="pin">O botão direito foi apertado agora.</param>
        /// <param name="free">O cursor está sobre a cena, e não sobre um painel.</param>
        public void Tick(Camera camera, Vector2 pointer, bool press, bool hold, bool pin, float wheel, bool free) {
            _camera = camera;
            if (!_desk.On || camera == null) {
                _held = false;
                _over = null;
                _art.Aim(null);
                return;
            }
            if (_held) {
                if (pin && _desk.Holding) Pin();
                else if (!hold) Drop();
                else if (_desk.Holding) Pull(pointer, wheel);
                return;
            }
            Look(pointer, free);
            if (!press || !free || _over == null) return;
            _held = true;
            _desk.Select(_over);
            if (!_desk.Take(_over, _end, _spot)) return;
            var t = camera.transform;
            _deep = Vector3.Dot(_spot - t.position, t.forward);
        }

        private void Pin() {
            var c = _desk.Selected;
            _desk.LetGo(true);
            _held = false;
            Note(c?.CanPin == true ? $"{c.Name} fixada" : "Este PhysBone não deixa fixar: Allow Posing está desligado");
        }

        private void Drop() {
            if (!_desk.Holding && _over != null && _over.Live && !_over.CanPull) Note("Este PhysBone não deixa puxar: Allow Grabbing está desligado. Use Empurrar ou o vento");
            _desk.LetGo(false);
            _held = false;
        }

        private void Note(string text) {
            _note = text;
            _noteUntil = Time.unscaledTime + 2.5f;
        }

        private void Pull(Vector2 pointer, float wheel) {
            var t = _camera.transform;
            _deep = Mathf.Max(_camera.nearClipPlane * 1.5f, _deep * (1f + wheel * 0.05f));
            _desk.Hand = _camera.ScreenToWorldPoint(new Vector3(pointer.x, pointer.y, _deep));
        }

        private float Unit => Mathf.Max(0.6f, _camera.pixelHeight / 800f);

        private float PixelAt(Vector3 at) {
            var depth = Vector3.Dot(at - _camera.transform.position, _camera.transform.forward);
            return _camera.orthographic ? 2f * _camera.orthographicSize / _camera.pixelHeight : 2f * Mathf.Max(depth, 0.01f) * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / _camera.pixelHeight;
        }

        /// <summary>A fita mais perto do cursor; entre duas iguais, a que está na frente.</summary>
        private void Look(Vector2 pointer, bool free) {
            _over = null;
            if (free) {
                var best = float.MaxValue;
                // Medido pela distância do corpo: frente e costas dão uns pixels de diferença, de perto ou de longe.
                var middle = Vector3.Distance(_camera.transform.position, _desk.Center);
                foreach (var c in _desk.Chains) {
                    if (!c.Live) continue;
                    foreach (var path in c.paths) {
                        for (var i = Fork(c, path) ? 2 : 1; i < path.Length; i++) {
                            Vector3 a = c.At(path[i - 1]), b = c.At(path[i]);
                            Vector3 sa = _camera.WorldToScreenPoint(a), sb = _camera.WorldToScreenPoint(b);
                            if (sa.z <= 0f || sb.z <= 0f) continue;
                            Vector2 from = sa, way = (Vector2)sb - from;
                            var k = Mathf.Clamp01(Vector2.Dot(pointer - from, way) / Mathf.Max(way.sqrMagnitude, 1e-4f));
                            var far = Vector2.Distance(pointer, from + way * k);
                            if (far > Mathf.Max(Near * Unit, Half(c, path[i]) / PixelAt(b))) continue;
                            var score = far + Mathf.Lerp(sa.z, sb.z, k) / Mathf.Max(0.01f, middle) * 40f;
                            if (score >= best) continue;
                            best = score;
                            _over = c;
                            _end = path[i];
                            _spot = b;
                        }
                    }
                }
            }
            // A lista do painel também acende, então só mexe quando é daqui.
            if (free) _desk.Over = _over;
        }

        /// <summary>Uma raiz com vários ramos não se mexe: o trecho até o começo de cada um não é física.</summary>
        private static bool Fork(SwayChain c, int[] path) => c.bone.bones[path[0]].parentIndex < 0 && c.paths.Count > 1 && path.Length > 2;

        private float Half(SwayChain c, int i) => Mathf.Clamp(c.radius[i], PixelAt(c.At(i)) * Least * Unit, PixelAt(c.At(i)) * Most * Unit);

        // Desenho --------------------------------------------------------------------------

        public void Draw(float dt) {
            if (!_desk.On || _camera == null) return;
            _art.Aim(_camera);
            _art.Clear();
            foreach (var c in _desk.Chains) if (c != _desk.Selected) One(c, dt);
            // A escolhida por último, por cima das outras.
            if (_desk.Selected != null) One(_desk.Selected, dt);
            _art.Draw();
        }

        private void One(SwayChain c, float dt) {
            if (!c.Live) return;
            var state = c.State;
            bool chosen = c == _desk.Selected, over = c == _desk.Over, busy = state == SwayState.Pulled || _desk.Wind == SwayWind.All || _desk.Wind == SwayWind.One && chosen;
            _lit.TryGetValue(c, out var lit);
            _lit[c] = lit = Mathf.MoveTowards(lit, chosen || state == SwayState.Pulled ? 1f : over ? 0.8f : 0f, dt * 7f);
            var ink = SwayArt.Of(state);
            // Com uma escolhida, as outras recuam para ela aparecer.
            ink.a = Mathf.Lerp(_desk.Selected != null ? 0.6f : 0.9f, 1f, lit);
            var speed = busy ? 1.6f : lit > 0.05f ? 0.7f : 0f;
            foreach (var path in c.paths) {
                _at.Clear();
                _half.Clear();
                var first = Fork(c, path) ? 1 : 0;
                for (var i = first; i < path.Length; i++) {
                    var p = c.At(path[i]);
                    _at.Add(p);
                    _half.Add(Half(c, path[i]) * Mathf.Lerp(0.62f, 1f, lit) * (i == path.Length - 1 ? 0.6f : 1f));
                }
                if (_at.Count < 2) continue;
                _art.Strip(_at, _half, ink, state == SwayState.Locked, state == SwayState.Pinned ? 0f : speed);
                _art.Gem(_at[0], _half[0] * 1.35f, ink);
                if (state == SwayState.Pinned) _art.Gem(_at[_at.Count - 1], _half[0] * 1.35f, ink);
                if (lit < 0.95f) continue;
                for (var i = first; i < path.Length; i++) {
                    var p = c.At(path[i]);
                    var pixel = PixelAt(p);
                    // Um raio menor que a própria fita só sujaria o desenho.
                    if (c.radius[path[i]] < _half[i - first] * 1.15f) continue;
                    var way = i > first ? p - _at[i - first - 1] : _at[1] - p;
                    _art.Hoop(p, way, c.radius[path[i]], pixel * 1.1f * Unit, new Color(ink.r, ink.g, ink.b, 0.5f));
                }
            }
            if (!_held || !_desk.Holding || !chosen) return;
            // Um elástico da mão até onde o osso conseguiu chegar.
            var end = c.At(_end);
            _art.Line(end, _desk.Hand, PixelAt(end) * 1.3f * Unit, SwayArt.Pulled);
            _art.Gem(_desk.Hand, PixelAt(_desk.Hand) * 9f * Unit, Color.white);
        }

        public void Dispose() => _art.Dispose();
    }
}
