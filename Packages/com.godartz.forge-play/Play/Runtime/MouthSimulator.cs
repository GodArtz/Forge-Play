using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using Style = VRC.SDKBase.VRC_AvatarDescriptor.LipSyncStyle;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Boca: o VRChat mexe nela direto, por cima das animações, e também informa Viseme e Voice.
    /// Só age enquanto há fala simulada; em silêncio devolve a boca às animações.
    /// </summary>
    public sealed class MouthSimulator {
        public static readonly string[] Names = { "sil", "PP", "FF", "TH", "DD", "kk", "CH", "SS", "nn", "RR", "aa", "E", "ih", "oh", "ou" };

        private const string Source = "Boca";
        private const float Fade = 14f;
        private readonly PlaySession _session;
        private readonly VRCAvatarDescriptor _avatar;
        private readonly float[] _weights = new float[15];
        private readonly int[] _shapes = new int[15];
        private readonly int _open = -1;
        private bool _talking, _touched;
        private float _next;

        /// <summary>Viseme fixo escolhido na tela (0 = silêncio).</summary>
        public int Held { get; private set; }

        internal MouthSimulator(PlaySession session) {
            _session = session;
            _avatar = session.Avatar;
            var mesh = _avatar.VisemeSkinnedMesh != null ? _avatar.VisemeSkinnedMesh.sharedMesh : null;
            for (var i = 0; i < 15; i++)
                _shapes[i] = mesh != null && _avatar.VisemeBlendShapes != null && i < _avatar.VisemeBlendShapes.Length && !string.IsNullOrEmpty(_avatar.VisemeBlendShapes[i])
                    ? mesh.GetBlendShapeIndex(_avatar.VisemeBlendShapes[i]) : -1;
            if (mesh != null && !string.IsNullOrEmpty(_avatar.MouthOpenBlendShapeName)) _open = mesh.GetBlendShapeIndex(_avatar.MouthOpenBlendShapeName);
        }

        public bool Talking {
            get => _talking;
            set {
                _talking = value;
                Held = 0;
                _next = 0f;
                if (!value) Say(0, 0f);
            }
        }

        public void Hold(int viseme) {
            _talking = false;
            Held = Mathf.Clamp(viseme, 0, 14);
            Say(Held, Held == 0 ? 0f : 1f);
        }

        private bool Jaw => _avatar.lipSync == Style.JawFlapBone || _avatar.lipSync == Style.JawFlapBlendShape;

        private void Say(int viseme, float volume) {
            _session.Params.Set(BuiltinParams.Voice, volume, Source);
            // Nos modos de mandíbula o parâmetro Viseme traz o volume, de 0 a 100.
            _session.Params.Set(BuiltinParams.Viseme, Jaw ? Mathf.Round(volume * 100f) : viseme, Source);
        }

        internal void Tick(float dt) {
            if (!_talking) return;
            _next -= dt;
            if (_next > 0f) return;
            _next = Random.Range(0.07f, 0.16f);
            var pause = Random.value < 0.12f;
            Say(pause ? 0 : Random.Range(1, 15), pause ? 0f : Random.Range(0.35f, 1f));
        }

        /// <summary>Depois da animação do quadro.</summary>
        internal void LateTick(float dt) {
            var tracked = _session.Behaviours.TrackingState[BodyPart.Mouth] != VRC_AnimatorTrackingControl.TrackingType.Animation;
            var volume = tracked ? _session.Params.Get(BuiltinParams.Voice) : 0f;
            var viseme = _session.Params.Find(BuiltinParams.Viseme).Int;
            var any = false;
            for (var i = 1; i < 15; i++) {
                var goal = !Jaw && volume > 0f && viseme == i ? volume : 0f;
                _weights[i] = Mathf.MoveTowards(_weights[i], goal, dt * Fade);
                any |= _weights[i] > 0f;
            }
            if (Jaw) {
                _weights[0] = Mathf.MoveTowards(_weights[0], volume, dt * Fade);
                any = _weights[0] > 0f;
            }
            if (!any && !_touched) return;
            _touched = any;

            switch (_avatar.lipSync) {
                case Style.VisemeBlendShape:
                case Style.VisemeBlendShapeFaceTracking:
                    if (_avatar.VisemeSkinnedMesh == null) return;
                    for (var i = 1; i < 15; i++)
                        if (_shapes[i] >= 0) _avatar.VisemeSkinnedMesh.SetBlendShapeWeight(_shapes[i], _weights[i] * 100f);
                    break;
                case Style.JawFlapBlendShape:
                    if (_open >= 0) _avatar.VisemeSkinnedMesh.SetBlendShapeWeight(_open, _weights[0] * 100f);
                    break;
                case Style.JawFlapBone:
                    if (_avatar.lipSyncJawBone != null)
                        _avatar.lipSyncJawBone.localRotation = Quaternion.Slerp(_avatar.lipSyncJawClosed, _avatar.lipSyncJawOpen, _weights[0]);
                    break;
            }
        }
    }
}
