using UnityEngine;
using LayerType = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.AnimLayerType;

namespace GodArtz.Forge.Play {
    /// <summary>Estados que no jogo vêm do jogador: gestos, sentar, AFK, poses de calibração, altura.</summary>
    public sealed class BodyStates {
        public static readonly string[] GestureNames = { "Neutro", "Punho", "Aberta", "Apontar", "Paz", "Rock", "Pistola", "Positivo" };
        /// <summary>VRCEmote de 1 a 8 no controller Action padrão.</summary>
        public static readonly string[] EmoteNames = { "Acenar", "Bater palmas", "Apontar", "Comemorar", "Dançar", "Mortal", "Triste", "Morrer" };
        /// <summary>Valores de Upright ao agachar e deitar no computador. O VRChat não os documenta; ficam dentro das faixas do controller do SDK.</summary>
        public const float CrouchUpright = 0.55f, ProneUpright = 0.3f;
        public const float MinHeight = 0.2f, MaxHeight = 5f;

        internal const string Source = "Janela";
        private readonly PlaySession _session;
        private readonly Vector3 _scale;
        private readonly float _eye;
        private ParamStore P => _session.Params;

        internal BodyStates(PlaySession session) {
            _session = session;
            _scale = session.Avatar.transform.localScale;
            _eye = Mathf.Max(0.01f, session.Avatar.ViewPosition.y);
            EyeHeight = _eye;
            // Vale também quando Seated é mudado direto na lista de parâmetros.
            P.Find(BuiltinParams.Seated).Changed += p => {
                P.Set(BuiltinParams.InStation, p.Value, Source);
                _session.Rig.SetWeight(LayerType.Sitting, p.Value, 0.2f);
            };
        }

        public int Gesture(bool left) => P.Find(left ? BuiltinParams.GestureLeft : BuiltinParams.GestureRight).Int;
        public float GestureWeight(bool left) => P.Get(left ? BuiltinParams.GestureLeftWeight : BuiltinParams.GestureRightWeight);

        private readonly bool[] _locked = new bool[2];
        /// <summary>Uma mão repete a outra.</summary>
        public bool MirrorHands { get; set; }
        /// <summary>A mão fica como está, venha o pedido da janela ou do teclado.</summary>
        public bool IsLocked(bool left) => _locked[left ? 0 : 1];
        public void Lock(bool left, bool on) => _locked[left ? 0 : 1] = on;

        /// <summary>As duas mãos no neutro, soltas e independentes.</summary>
        public void ResetHands() {
            MirrorHands = _locked[0] = _locked[1] = false;
            Put(true, 0);
            Put(false, 0);
        }

        public void SetGesture(bool left, int gesture) {
            if (!IsLocked(left)) Put(left, gesture);
            if (MirrorHands && !IsLocked(!left)) Put(!left, gesture);
        }

        public void SetGestureWeight(bool left, float weight) {
            if (!IsLocked(left)) Squeeze(left, weight);
            if (MirrorHands && !IsLocked(!left)) Squeeze(!left, weight);
        }

        private void Put(bool left, int gesture) {
            var before = Gesture(left);
            P.Set(left ? BuiltinParams.GestureLeft : BuiltinParams.GestureRight, gesture, Source);
            // Sair do neutro aperta o gatilho; voltar ao neutro solta. Entre gestos vale o que foi ajustado.
            if (gesture == 0) Squeeze(left, 0f);
            else if (before == 0) Squeeze(left, 1f);
        }

        private void Squeeze(bool left, float weight) =>
            P.Set(left ? BuiltinParams.GestureLeftWeight : BuiltinParams.GestureRightWeight, Mathf.Clamp01(weight), Source);

        public bool Afk { get => P.Get(BuiltinParams.Afk) != 0f; set => P.Set(BuiltinParams.Afk, value ? 1f : 0f, Source); }

        public bool Seated {
            get => P.Get(BuiltinParams.Seated) != 0f;
            set => P.Set(BuiltinParams.Seated, value ? 1f : 0f, Source);
        }

        public bool TPose { get => _session.Rig.GetWeight(LayerType.TPose) > 0.5f; set => Pose(LayerType.TPose, value); }
        public bool IKPose { get => _session.Rig.GetWeight(LayerType.IKPose) > 0.5f; set => Pose(LayerType.IKPose, value); }

        private void Pose(LayerType type, bool on) {
            _session.Rig.SetWeight(LayerType.TPose, on && type == LayerType.TPose ? 1f : 0f);
            _session.Rig.SetWeight(LayerType.IKPose, on && type == LayerType.IKPose ? 1f : 0f);
        }

        public float DefaultEyeHeight => _eye;
        /// <summary>Altura dos olhos em metros; muda a escala do avatar como no jogo.</summary>
        public float EyeHeight { get; private set; }

        public void SetEyeHeight(float meters) {
            EyeHeight = Mathf.Clamp(meters, MinHeight, MaxHeight);
            var f = EyeHeight / _eye;
            _session.Avatar.transform.localScale = _scale * f;
            P.Set(BuiltinParams.ScaleModified, Mathf.Abs(f - 1f) > 0.001f ? 1f : 0f, Source);
            P.Set(BuiltinParams.ScaleFactor, f, Source);
            P.Set(BuiltinParams.ScaleFactorInverse, 1f / f, Source);
            P.Set(BuiltinParams.EyeHeightAsMeters, EyeHeight, Source);
            P.Set(BuiltinParams.EyeHeightAsPercent, (EyeHeight - MinHeight) / (MaxHeight - MinHeight), Source);
        }

        /// <summary>Velocidade simulada em m/s, no espaço do avatar.</summary>
        public void SetVelocity(float x, float z) {
            P.Set(BuiltinParams.VelocityX, x, Source);
            P.Set(BuiltinParams.VelocityZ, z, Source);
            P.Set(BuiltinParams.VelocityMagnitude, new Vector2(x, z).magnitude, Source);
        }
    }
}
