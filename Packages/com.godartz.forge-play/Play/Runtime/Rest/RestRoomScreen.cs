using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// A tela do player no quarto. É mais uma vista da mesma tela do mapa: a página, o vídeo e os comandos são um só.
    /// Guardada, ela não desenha nem pede imagem. Aberta, clareia o quarto com a cor média do vídeo.
    /// </summary>
    internal abstract partial class RestRoom {
        private MediaStage.Face _face;
        // O tampo que cobre a tela, e a barra na ponta dele.
        private Transform _board, _bar;
        private float _edge, _travel;
        private const float Unroll = 1.7f;
        private float _unrolled = -1f;
        protected float _faceNow;
        private bool _wanted;

        /// <summary>O quanto a tela já se abriu, de 0 a 1, e o brilho dela agora. Para os testes e para a luz.</summary>
        internal float Unrolled => Mathf.Clamp01(_unrolled);
        internal float FaceNow => _faceNow;
        internal MediaStage.Face Face => _face;

        /// <summary>A cor média do vídeo, já macia, em luz linear. Sem vídeo é um cinza bem fraco.</summary>
        protected Color _cast2 = new Color(0.10f, 0.10f, 0.12f);
        /// <summary>Que luz do quarto é a da tela, ou -1, e a força dela.</summary>
        private int _castInk = -1;
        private float _castPower;
        private RenderTexture _small;
        private Color _castTo = new Color(0.10f, 0.10f, 0.12f);
        private float _castNext;
        private bool _asking;

        /// <summary>Monta a tela, que sobe de dentro de um móvel.</summary>
        /// <param name="at">O meio da imagem.</param>
        /// <param name="edge">A altura do móvel.</param>
        /// <param name="ink">Que luz do quarto passa a ser a da tela.</param>
        protected void Theatre(Vector3 at, float width, float edge, Color wood, Color metal, int ink) {
            Vector3 On(float y, float z) => new Vector3(at.x, y, at.z + z);
            float high = at.y + MediaStage.Reach(width) + 0.04f, half = width * 0.5f + 0.06f;
            var dark = new Color(0.02f, 0.02f, 0.022f);
            _face = _session.Walk.Stage.Put(_root, at, Quaternion.identity, width);
            (_edge, _travel, _castInk, _castPower) = (edge, high - edge, ink, width);
            _board = Show("Tampo da tela", new RoomMesh().Of(dark, Stuff.Plain).Box(On((edge + high) * 0.5f, 0.02f), new Vector3(half * 2f, high - edge, 0.012f)).Of(wood, Stuff.Plain, 0.3f).Box(On((edge + high) * 0.5f, 0.036f), new Vector3(half * 2f, high - edge, 0.02f)).Make("Tampo da tela"), _room);
            _bar = Show("Barra da tela", new RoomMesh().Of(metal, Stuff.Plain, 0.7f).Round(On(high + 0.01f, 0.025f), new Vector3(half * 2f + 0.03f, 0.03f, 0.05f), 0.012f).Make("Barra da tela"), _room);
            Show("Móvel da tela", new RoomMesh().Of(wood, Stuff.Plain, 0.4f).Round(On(edge * 0.5f, 0.03f), new Vector3(half * 2f + 0.12f, edge, 0.20f), 0.03f).Of(metal, Stuff.Plain, 0.9f).Box(On(edge + 0.002f, 0.025f), new Vector3(half * 2f + 0.02f, 0.006f, 0.06f)).Make("Móvel da tela"), _room);
            Block("Móvel da tela", On(edge * 0.5f, 0.03f), new Vector3(half * 2f + 0.12f, edge, 0.24f));
            var box = new Bounds(On(edge * 0.5f, 0f), new Vector3(half * 2f + 0.14f, edge, 0.34f));
            Add(() => box, () => Rest.Look.tele ? "Clique para guardar a tela do player" : "Clique para abrir a tela do player", TurnScreen);
            Acts.Add(new Act { name = "Tela", hint = "A tela do player no quarto. O vídeo é o mesmo em todas as telas", on = () => Rest.Look.tele && !Rest.Asleep, use = TurnScreen });
            _at[ink] = Spot(On(at.y, -0.35f), 5f + width);
        }

        /// <summary>Abre ou guarda a tela do quarto.</summary>
        internal void TurnScreen() {
            if (_face == null) return;
            if (Rest.Asleep) { Rest.Wake(); return; }
            Rest.Set(l => l.tele = !l.tele);
        }

        internal bool HasScreen => _face != null;

        private void TickScreens(float dt, float ease) {
            if (_face == null) return;
            var on = Rest.Look.tele;
            if (on != _wanted && _unrolled >= 0f) Sounds.Once(RoomTunes.Curtain, _board.parent.InverseTransformPoint(_face.stand.position));
            _wanted = on;
            // Quem chega já encontra a tela como a deixou. Para guardar, a imagem se apaga antes de o tampo descer.
            var go = _unrolled < 0f ? (on ? 1f : 0f) : Mathf.MoveTowards(_unrolled, on ? 1f : _faceNow > 0.02f ? _unrolled : 0f, dt / Unroll);
            if (go != _unrolled) {
                _unrolled = go;
                Pull(Mathf.SmoothStep(0f, 1f, go));
            }
            var want = on && go > 0.985f && !_away ? Rest.ScreenLeft * Rest.ScreenNight : 0f;
            _faceNow = dt <= 0f ? want : Mathf.MoveTowards(_faceNow, want, dt / 0.4f);
            var lit = _faceNow > 0.004f;
            _face.Show(lit);
            if (lit) _face.Bright(_faceNow);
            Average(lit, dt);
        }

        private void Pull(float k) {
            k = Mathf.Max(0.002f, k);
            _board.localScale = new Vector3(1f, k, 1f);
            _board.localPosition = new Vector3(0f, _edge * (1f - k), 0f);
            _board.gameObject.SetActive(k > 0.003f);
            _bar.localPosition = new Vector3(0f, -_travel * (1f - k), 0f);
        }

        /// <summary>A luz que a tela joga no quarto: a cor média do vídeo, umas oito vezes por segundo, sem a placa de vídeo esperar.</summary>
        private void Average(bool lit, float dt) {
            var media = _session.Media;
            var picture = lit && !_session.Walk.Stage.Browsing ? media?.Picture : null;
            if (picture == null) _castTo = new Color(0.035f, 0.035f, 0.045f);
            else if (!_asking && Time.unscaledTime >= _castNext) {
                _castNext = Time.unscaledTime + 0.12f;
                if (_small == null) {
                    _small = new RenderTexture(64, 32, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Cor do vídeo", useMipMap = true, autoGenerateMips = false };
                    _made.Add(_small);
                }
                var crop = media.Crop;
                Graphics.Blit(picture, _small, crop.size, crop.position);
                _small.GenerateMips();
                _asking = true;
                AsyncGPUReadback.Request(_small, 5, TextureFormat.RGBA32, got => {
                    _asking = false;
                    if (got.hasError || _root == null) return;
                    NativeArray<Color32> data = got.GetData<Color32>();
                    var sum = Color.clear;
                    foreach (var c in data) sum += ((Color)c).linear;
                    _castTo = sum / Mathf.Max(1, data.Length);
                });
            }
            _cast2 = Color.Lerp(_cast2, _castTo, dt <= 0f ? 1f : 1f - Mathf.Exp(-dt / 0.28f));
        }

        /// <summary>A luz da tela entra depois das outras: o jeito do quarto não muda a cor do vídeo.</summary>
        private void Cast() {
            if (_castInk < 0) return;
            var c = _cast2 * (_faceNow * _castPower * 1.15f);
            _ink[_castInk] = new Vector4(c.r, c.g, c.b, 1f);
        }

        private void TakeScreens() {
            if (_face != null) _session.Walk?.Stage?.Take(_face);
            _face = null;
        }
    }
}
