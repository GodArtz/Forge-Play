using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>O que a demonstração do rosto usa no modo andar: medidores na tela, zoom e espelho facial.</summary>
    internal sealed class FaceView {
        private const float Width = 372f;

        private readonly PlaySession _session;
        private readonly WalkMode _walk;
        private readonly VisualElement _panel;
        private readonly FaceMeters _meters;
        private int _turn;
        private bool _mirrorOurs, _seen;
        private float _shown;

        public FaceView(PlaySession session, WalkMode walk, ScreenUi ui) {
            _session = session;
            _walk = walk;
            _panel = new VisualElement { pickingMode = PickingMode.Ignore };
            var s = _panel.style;
            s.position = Position.Absolute;
            s.left = ScreenHud.Margin;
            s.top = ScreenHud.Margin + 104f + 22f;
            s.width = Width;
            s.paddingLeft = s.paddingRight = 20f;
            s.paddingTop = 14f;
            s.paddingBottom = 16f;
            s.backgroundColor = new Color(0.07f, 0.07f, 0.09f, 0.82f);
            ScreenUi.Round(_panel, ScreenHud.Corner);
            _panel.Add(_meters = new FaceMeters(6, 16f));
            _panel.style.display = DisplayStyle.None;
            ui.Root.Add(_panel);
        }

        public void Tick(bool moving, float dt) {
            var face = _session.Face;
            var on = face.Run != FaceRun.None;
            if (on && _turn != face.Turn) {
                _turn = face.Turn;
                Open(face);
            }
            if (on && moving) face.Released = true;
            // Espelho que já estava aberto não é nosso para fechar; nem o que o usuário fechou e abriu.
            if (_mirrorOurs && !_walk.FaceMirrorOn) _mirrorOurs = false;
            if (_mirrorOurs && (!on || FaceDemo.Eye != FaceEye.Mirror)) {
                _mirrorOurs = false;
                _walk.SetFace(FaceMode.Off);
            }
            var zoom = on && !face.Released && !_walk.CameraOn && (FaceDemo.Eye == FaceEye.Zoom || FaceDemo.Eye == FaceEye.Mirror && face.Target != null);
            _walk.View.Close = zoom ? face.Rig : null;

            _shown = Mathf.MoveTowards(_shown, on && FaceDemo.Meters && !_session.Bones.On && !_session.Sway.On && !_session.HideHelp && !_walk.Paused ? 1f : 0f, dt * 5f);
            var show = _shown > 0f;
            if (show != _seen) {
                _seen = show;
                _panel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!show) return;
            _panel.style.opacity = _shown;
            _meters.Tick(face, dt);
        }

        private void Open(FaceDemo face) {
            if (FaceDemo.Eye != FaceEye.Mirror) return;
            if (face.Target != null) {
                _walk.Tell("O espelho facial só mostra o seu avatar: usando o zoom na cópia");
                return;
            }
            if (_walk.FaceMirrorOn) return;
            _walk.SetFace(Mirrors.Face.last);
            _mirrorOurs = _walk.FaceMirrorOn;
        }
    }
}
