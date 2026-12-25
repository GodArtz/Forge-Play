using UnityEngine;
using T = UnityEngine.AnimatorControllerParameterType;

namespace GodArtz.Forge.Play {
    /// <summary>Parâmetros que o próprio VRChat controla. Fonte: creators.vrchat.com/avatars/animator-parameters</summary>
    public static class BuiltinParams {
        public const string IsLocal = "IsLocal", PreviewMode = "PreviewMode", Viseme = "Viseme", Voice = "Voice";
        public const string GestureLeft = "GestureLeft", GestureRight = "GestureRight";
        public const string GestureLeftWeight = "GestureLeftWeight", GestureRightWeight = "GestureRightWeight";
        public const string AngularY = "AngularY", VelocityX = "VelocityX", VelocityY = "VelocityY", VelocityZ = "VelocityZ", VelocityMagnitude = "VelocityMagnitude";
        public const string Upright = "Upright", Grounded = "Grounded", Seated = "Seated", InStation = "InStation", Afk = "AFK";
        public const string TrackingType = "TrackingType", VRMode = "VRMode", MuteSelf = "MuteSelf", Earmuffs = "Earmuffs";
        public const string IsOnFriendsList = "IsOnFriendsList", AvatarVersion = "AvatarVersion", IsAnimatorEnabled = "IsAnimatorEnabled";
        public const string UserEyeTracking = "UserEyeTracking", UserFaceTracking = "UserFaceTracking";
        public const string ScaleModified = "ScaleModified", ScaleFactor = "ScaleFactor", ScaleFactorInverse = "ScaleFactorInverse";
        public const string EyeHeightAsMeters = "EyeHeightAsMeters", EyeHeightAsPercent = "EyeHeightAsPercent";

        private const float MinHeight = 0.2f, MaxHeight = 5f;

        /// <summary>Estado inicial: jogador local, no desktop, parado em pé no chão.</summary>
        internal static void AddTo(ParamStore s, float eyeHeight, bool humanoid) {
            s.AddBuiltin(IsLocal, T.Bool, 1f);
            s.AddBuiltin(PreviewMode, T.Int, 0f);
            s.AddBuiltin(Viseme, T.Int, 0f);
            s.AddBuiltin(Voice, T.Float, 0f);
            s.AddBuiltin(GestureLeft, T.Int, 0f);
            s.AddBuiltin(GestureRight, T.Int, 0f);
            s.AddBuiltin(GestureLeftWeight, T.Float, 0f);
            s.AddBuiltin(GestureRightWeight, T.Float, 0f);
            s.AddBuiltin(AngularY, T.Float, 0f);
            s.AddBuiltin(VelocityX, T.Float, 0f);
            s.AddBuiltin(VelocityY, T.Float, 0f);
            s.AddBuiltin(VelocityZ, T.Float, 0f);
            s.AddBuiltin(VelocityMagnitude, T.Float, 0f);
            s.AddBuiltin(Upright, T.Float, 1f);
            s.AddBuiltin(Grounded, T.Bool, 1f);
            s.AddBuiltin(Seated, T.Bool, 0f);
            s.AddBuiltin(InStation, T.Bool, 0f);
            s.AddBuiltin(Afk, T.Bool, 0f);
            // 3 = humanoide no desktop; 1 = avatar genérico.
            s.AddBuiltin(TrackingType, T.Int, humanoid ? 3f : 1f);
            s.AddBuiltin(VRMode, T.Int, 0f);
            s.AddBuiltin(MuteSelf, T.Bool, 0f);
            s.AddBuiltin(Earmuffs, T.Bool, 0f);
            s.AddBuiltin(IsOnFriendsList, T.Bool, 0f);
            s.AddBuiltin(AvatarVersion, T.Int, 3f);
            s.AddBuiltin(IsAnimatorEnabled, T.Bool, 1f);
            s.AddBuiltin(UserEyeTracking, T.Bool, 0f);
            s.AddBuiltin(UserFaceTracking, T.Bool, 0f);
            s.AddBuiltin(ScaleModified, T.Bool, 0f);
            s.AddBuiltin(ScaleFactor, T.Float, 1f);
            s.AddBuiltin(ScaleFactorInverse, T.Float, 1f);
            s.AddBuiltin(EyeHeightAsMeters, T.Float, eyeHeight);
            s.AddBuiltin(EyeHeightAsPercent, T.Float, Mathf.Clamp01((eyeHeight - MinHeight) / (MaxHeight - MinHeight)));
        }
    }
}
