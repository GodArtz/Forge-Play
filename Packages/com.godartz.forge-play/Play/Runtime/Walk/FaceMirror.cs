using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Tamanhos do espelho facial, na ordem em que F4 passa por eles.</summary>
    public enum FaceMode { Off, Large, Compact, Free }

    /// <summary>
    /// Espelho facial: o busto do avatar, sem o cenário atrás, com os lados trocados.
    /// O mesmo avatar é fotografado sobre preto e sobre branco, e a diferença dá o recorte exato de cabelo e transparências.
    /// </summary>
    internal sealed class FaceMirror : IDisposable {
        private const float Fov = 24f, LargeSize = 345f, CompactSize = 184f;
        /// <summary>No recorte livre o topo da cabeça fica a 45% da altura e o rosto a 82% da largura.</summary>
        private const float FreeTop = 0.45f, FreeAt = 0.82f;
        /// <summary>Espaço acima da cabeça, em parte da imagem. Os olhos ficam no meio.</summary>
        private const float Headroom = 0.1f;

        private readonly PlaySession _session;
        private readonly ScreenUi _ui;
        private readonly Transform _head;
        private readonly Camera _black, _white, _viewer;
        private readonly VisualElement _frame;
        private readonly Image _view;
        private readonly Material _cut;
        private readonly MirrorGroups _groups;
        private RenderTexture _onBlack, _onWhite, _image;
        private float _half;
        private bool _moved, _working;
        private int _cascades;
        private float _shadows;

        public FaceMode Mode { get; private set; }
        public bool Visible => Mode != FaceMode.Off;
        /// <summary>Lado do quadro encostado na coluna de atalhos, ou zero.</summary>
        public float Docked { get; private set; }
        /// <summary>Tamanho real da foto do rosto.</summary>
        public int Pixels => _image != null ? _image.width : 0;
        private static int Largest => Mathf.Min(2048, SystemInfo.maxTextureSize);

        public FaceMirror(PlaySession session, ScreenUi ui, Transform parent, Camera viewer, MirrorGroups groups) {
            _groups = groups;
            _session = session;
            _ui = ui;
            _viewer = viewer;
            var a = session.Rig.animator;
            _head = a.isHuman ? a.GetBoneTransform(HumanBodyBones.Head) : null;
            _cut = new Material(Shader.Find("Hidden/GodArtz/Forge/Cutout"));
            _black = Make("Espelho facial (preto)", parent, Color.black, 3f);
            _white = Make("Espelho facial (branco)", parent, Color.white, 2f);

            ui.Root.Add(_frame = new VisualElement { pickingMode = PickingMode.Ignore });
            _frame.style.position = Position.Absolute;
            _frame.style.overflow = Overflow.Hidden;
            _frame.style.display = DisplayStyle.None;
            _frame.Add(_view = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill });
            _view.style.position = Position.Absolute;
            _view.style.left = _view.style.right = _view.style.top = _view.style.bottom = 0f;
            Camera.onPreCull += Before;
            Camera.onPostRender += After;
        }

        private Camera Make(string name, Transform parent, Color back, float before) {
            var c = new GameObject(name).AddComponent<Camera>();
            c.transform.SetParent(parent, false);
            c.depth = _viewer.depth - before;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = back;
            c.cullingMask = _groups.Self;
            c.allowHDR = false;
            c.fieldOfView = Fov;
            c.aspect = 1f;
            c.enabled = false;
            return c;
        }

        public void Set(FaceMode mode) {
            if (Mode == mode) return;
            Mode = mode;
            if (Visible && Mirrors.Face.last != mode) {
                Mirrors.Face.last = mode;
                Mirrors.Save();
            }
            _frame.style.display = Visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Só fotografa se alguém vai ver: o quadro na tela ou a janela de transmissão.</summary>
        private void Work(bool on) {
            if (_working == on) return;
            _working = on;
            _black.enabled = _white.enabled = on;
            if (!on) { Free(); return; }
            _groups.Refresh();
            // O avatar pode ter trocado de cabelo ou acessório desde a última vez.
            _half = 0f;
        }

        /// <summary>De 0 a 100% com o tamanho do jogo no meio.</summary>
        private static float Scale(float size) => size < 0.5f ? Mathf.Lerp(0.4f, 1f, size * 2f) : Mathf.Lerp(1f, 1.8f, size * 2f - 1f);

        /// <summary>Acima da metade o rosto chega mais perto; abaixo, mostra mais do corpo.</summary>
        private static float Closeness(float zoom) => zoom < 0.5f ? Mathf.Pow(1.75f, 1f - zoom * 2f) : Mathf.Pow(0.45f, zoom * 2f - 1f);

        private float Place() {
            var o = Mirrors.Face;
            float side;
            var framed = Mode != FaceMode.Free;
            if (framed) {
                // Cresce para a esquerda e para baixo: a coluna de atalhos fica onde está.
                side = (Mode == FaceMode.Large ? LargeSize : CompactSize) * Scale(o.size);
                side = Mathf.Min(side, _ui.Width - 2f * ScreenHud.Margin - ScreenHud.ColumnWidth, _ui.Height - 2f * ScreenHud.Margin);
                _frame.style.left = _ui.Width - ScreenHud.Margin - ScreenHud.ColumnWidth - side;
                _frame.style.top = ScreenHud.Margin;
            } else {
                side = Mathf.Min(_ui.Height * (1f - FreeTop) / (1f - Headroom) * Scale(o.size), _ui.Height, _ui.Width);
                // Em aba estreita o busto encosta na borda em vez de sair da tela.
                _frame.style.left = Mathf.Min(_ui.Width * FreeAt, _ui.Width - side * 0.5f) - side * 0.5f;
                _frame.style.top = _ui.Height - side;
            }
            var back = framed && o.back;
            Docked = back ? side : 0f;
            _frame.style.width = _frame.style.height = side;
            _frame.style.opacity = o.opacity;
            _frame.style.backgroundColor = back ? ScreenHud.Panel : Color.clear;
            ScreenUi.Round(_frame, back ? ScreenHud.Corner : 0f, 0f, back && side > ScreenHud.ColumnHeight ? ScreenHud.Corner : 0f, back ? ScreenHud.Corner : 0f);
            return side;
        }

        /// <summary>Depois da animação e do giro da cabeça.</summary>
        public void LateTick() {
            if (!_ui.Ready) return;
            if (!Visible) Docked = 0f;
            var side = Visible ? Place() : 0f;
            Work(Visible && Mirrors.Face.opacity > 0.001f || Mirrors.Streaming);
            if (!_working) return;
            Resize(Mirrors.Streaming ? Largest : Mathf.Clamp(Mathf.RoundToInt(side * _ui.Pixels), 64, Largest));

            var root = _session.Avatar.transform;
            var eye = _session.Body.EyeHeight;
            var scale = eye / _session.Body.DefaultEyeHeight;
            var turn = _head != null ? _head.rotation * Quaternion.Inverse(_session.HeadRest) : root.rotation;
            // O osso da cabeça fica no pescoço: o rosto está na altura da View Position.
            var face = _head != null ? _head.position + turn * (_session.EyesFromHead * scale) : root.position + root.up * eye;
            if (_half <= 0f) _half = Measure(face, turn) / scale;
            var half = _half * scale * Closeness(Mirrors.Face.zoom);
            // A lente aproxima, e a câmera fica onde está: chegar perto de verdade deformaria o nariz.
            var away = _half * scale / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            var fov = 2f * Mathf.Atan(half / away) * Mathf.Rad2Deg;
            Aim(_black);
            Aim(_white);

            void Aim(Camera c) {
                c.fieldOfView = fov;
                c.nearClipPlane = Mathf.Max(0.01f, away * 0.2f);
                c.farClipPlane = away + eye * 3f;
                c.transform.SetPositionAndRotation(face + turn * Vector3.forward * away, Quaternion.LookRotation(turn * Vector3.back, turn * Vector3.up));
            }
        }

        /// <summary>Metade da altura da foto, para caberem as orelhas e o cabelo. Mede a malha uma vez, ao ligar.</summary>
        private float Measure(Vector3 face, Quaternion turn) {
            var eye = _session.Body.EyeHeight;
            float top = 0f, wide = 0f, reach = eye * 0.45f;
            var mesh = new Mesh();
            var points = new List<Vector3>();
            foreach (var r in _session.Avatar.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                if (!r.enabled || r.sharedMesh == null) continue;
                r.BakeMesh(mesh, true);
                mesh.GetVertices(points);
                var m = Matrix4x4.Rotate(Quaternion.Inverse(turn)) * Matrix4x4.Translate(-face) * r.transform.localToWorldMatrix;
                // Um em cada quatro pontos basta para achar o contorno.
                for (var i = 0; i < points.Count; i += 4) {
                    var p = m.MultiplyPoint3x4(points[i]);
                    // Só o que está em volta da cabeça: cauda e asas não contam.
                    if (p.y < 0f || p.y > eye || Mathf.Abs(p.x) > reach || Mathf.Abs(p.z) > reach) continue;
                    top = Mathf.Max(top, p.y);
                    wide = Mathf.Max(wide, Mathf.Abs(p.x));
                }
            }
            Object.Destroy(mesh);
            return Mathf.Clamp(Mathf.Max(top / (1f - 2f * Headroom), wide / 0.95f), eye * 0.16f, eye * 0.7f);
        }

        private void Resize(int pixels) {
            if (_image != null && _image.width == pixels) return;
            Free();
            _black.targetTexture = _onBlack = New("Forge rosto preto", 24, 4);
            _white.targetTexture = _onWhite = New("Forge rosto branco", 24, 4);
            // Com níveis menores, a foto grande da transmissão continua lisa no quadro pequeno da tela.
            _image = new RenderTexture(pixels, pixels, 0) { name = "Forge rosto", useMipMap = true, autoGenerateMips = true };
            _view.image = Mirrors.FaceImage = _image;

            RenderTexture New(string name, int depth, int samples) => new RenderTexture(pixels, pixels, depth) { antiAliasing = samples, name = name };
        }

        private void Free() {
            if (_black != null) _black.targetTexture = null;
            if (_white != null) _white.targetTexture = null;
            _view.image = null;
            if (Mirrors.FaceImage == _image) Mirrors.FaceImage = null;
            foreach (var t in new[] { _onBlack, _onWhite, _image }) {
                if (t == null) continue;
                t.Release();
                Object.Destroy(t);
            }
            _onBlack = _onWhite = _image = null;
        }

        private void Before(Camera c) {
            if (!_working) return;
            if (c == _black) Move();
            else if (c == _viewer && _image != null) {
                // As duas fotos já estão prontas: a câmera do jogador é a última.
                var active = RenderTexture.active;
                _cut.SetTexture("_White", _onWhite);
                Graphics.Blit(_onBlack, _image, _cut);
                RenderTexture.active = active;
            }
        }

        private void After(Camera c) { if (c == _white) Restore(); }

        private void Move() {
            if (_moved) return;
            _moved = true;
            // A sombra é o que mais pesa na foto. Um nível só, curto, basta para o busto e ainda fica mais nítido.
            _cascades = QualitySettings.shadowCascades;
            _shadows = QualitySettings.shadowDistance;
            QualitySettings.shadowCascades = 1;
            QualitySettings.shadowDistance = Mathf.Min(_shadows, _black.farClipPlane);
        }

        private void Restore() {
            if (!_moved) return;
            _moved = false;
            QualitySettings.shadowCascades = _cascades;
            QualitySettings.shadowDistance = _shadows;
        }

        public void Dispose() {
            Camera.onPreCull -= Before;
            Camera.onPostRender -= After;
            Restore();
            Free();
            if (_black != null) Object.Destroy(_black.gameObject);
            if (_white != null) Object.Destroy(_white.gameObject);
            Object.Destroy(_cut);
        }
    }
}
