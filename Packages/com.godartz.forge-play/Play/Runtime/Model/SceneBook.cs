using System;
using System.Linq;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>O objeto que uma pose usa.</summary>
    internal enum PoseItem { None, Umbrella, Rose, Chair }

    /// <summary>Lugares fixos das cenas, em alturas de olho.</summary>
    internal static class SceneAt {
        public const float TableZ = 0.12f, SeatZ = -0.24f;
    }

    internal sealed partial class PoseSculptor {
        /// <summary>Altura do assento em que os pés deste corpo chegam ao chão, e da mesa em que os braços dele descansam.</summary>
        public float SeatHigh => _at[Bone.LeftLowerLeg].y - Thigh * 0.95f;
        public float TableHigh {
            get {
                var shoulder = _at[Bone.LeftLowerLeg].y + _at[Bone.LeftUpperArm].y - _at[Bone.LeftUpperLeg].y;
                return Mathf.Max(shoulder - Arm * 0.66f, _at[Bone.LeftLowerLeg].y + Thigh * 1.25f);
            }
        }
    }

    /// <summary>Poses das cenas prontas: românticas, de filme e com objeto na mão.</summary>
    internal static partial class PoseBook {
        /// <summary>Punho em volta de um cabo em pé: os dedos para a frente e o polegar para cima.</summary>
        private static readonly Vector3 FistWay = new Vector3(-0.25f, 0.12f, 1f), FistPalm = new Vector3(-1f, 0f, -0.2f);

        // Sozinha ------------------------------------------------------------------------------

        /// <summary>Um passo no meio, vindo para a câmera.</summary>
        private static void Stride(PoseSculptor s, float b, float yaw) {
            s.Hips(V(0.02f, -0.045f, 0f), V(3f, yaw, -3f));
            s.Torso(V(-1f - b, -yaw * 1.7f, 4f));
            s.Foot(R, V(-0.03f, 0f, 0.27f), 5f, -13f);
            s.Foot(L, V(-0.02f, 0.055f, -0.27f), 8f, 32f);
        }

        private static PoseRecipe Walk => _walk ??= new PoseRecipe("Caminhada", "Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            Stride(s, b, 7f);
            s.Head(V(5f, 4f, -3f));
            s.ArmTo(L, V(0.32f, -1f, 0.34f), V(0.1f, -1f, 0.62f), V(-1f, 0f, -0.15f));
            s.ArmTo(R, V(0.38f, -1f, -0.42f), V(0.16f, -1f, -0.12f), V(-1f, 0f, -0.2f));
        });

        /// <summary>A mesma caminhada, com uma mão ajeitando a gola.</summary>
        private static readonly PoseRecipe WalkCollar = Part("Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            Stride(s, b, 5f);
            s.Head(V(3f, 9f, 5f));
            s.ArmTo(L, V(0.3f, -1f, 0.3f), V(0.1f, -1f, 0.5f), V(-1f, 0f, -0.15f));
            s.Reach(R, s.NearChest(R, s.Wide * 0.35f, -s.Arm * 0.16f, s.Bust + s.Hand * 0.35f), V(0.9f, -0.8f, 0f), V(-0.6f, 0.75f, -0.1f), V(-0.3f, 0f, -1f), 3f);
        });

        /// <summary>A mesma caminhada, com uma mão na cintura.</summary>
        private static readonly PoseRecipe WalkHip = Part("Relaxada", "Reta", (s, t) => {
            var b = Wave(t);
            Stride(s, b, 8f);
            s.Head(V(1f, -5f, -6f));
            s.ArmTo(L, V(0.34f, -1f, 0.3f), V(0.12f, -1f, 0.55f), V(-1f, 0f, -0.15f));
            OnHip(s, R, b);
        });

        private static PoseRecipe UnderUmbrella => _underUmbrella ??= new PoseRecipe("Guarda-chuva", "Aberta", "Punho", (s, t) => {
            var b = Wave(t);
            Lean(s, b, L, 1.1f);
            s.Head(V(-4f, 10f, 7f));
            var neck = Neck(s);
            s.Reach(R, new Vector3(neck.x + Mathf.Max(s.Mane + s.Eye * 0.015f, s.Wide * 0.8f), neck.y - s.Arm * 0.24f, neck.z + s.Deep + s.Arm * 0.3f), V(0.8f, -1f, 0f), FistWay, FistPalm, 3f);
            // A outra sai de baixo dele para sentir a chuva.
            s.ArmTo(L, V(0.75f, -0.6f, 0.45f), V(0.6f, 0.1f + 0.015f * b, 0.75f), V(0f, 1f, 0.1f), 4f);
        }) { item = PoseItem.Umbrella, tilt = new Vector3(-3f, 0f, 9f) };

        private static PoseRecipe GiveRose => _giveRose ??= new PoseRecipe("Flor na mão", "Relaxada", "Punho", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0.03f, -0.03f, 0f), V(3f, 4f, -4f));
            s.Torso(V(4f - b, -4f, 7f));
            s.Head(V(-3f, 0f, 9f));
            s.Foot(R, V(0f, 0f, 0.02f), 6f);
            s.Foot(L, V(0.02f, 0.05f, -0.1f), 10f, 26f);
            s.Reach(R, s.NearChest(R, s.Wide * 1.9f, -s.Arm * 0.1f, s.Deep + s.Arm * 0.4f), V(0.7f, -1f, 0f), FistWay, FistPalm, 4f);
            Loose(s, L, PoseTwist.Back);
        }) { item = PoseItem.Rose, tilt = new Vector3(12f, 0f, -8f) };

        /// <summary>Do lado certo de uma mesa: quadril no assento, canelas em pé.</summary>
        private static void Sit(PoseSculptor s, Vector3 turn) {
            var thigh = Vector3.Distance(s.Rest(Bone.LeftUpperLeg), s.Rest(Bone.LeftLowerLeg)) / s.Leg;
            s.Hips(V(0f, Drop(s, s.Rest(Bone.LeftLowerLeg).y + s.Leg * 0.01f), 0f), turn);
            s.Foot(L, V(0.03f, 0f, thigh * 0.97f), 8f, 0f, 4f, 2f);
            s.Foot(R, V(0.05f, 0f, thigh * 1.03f), 10f, 0f, 6f, 2f);
        }

        /// <summary>As duas mãos na mesa, uma por cima da outra.</summary>
        private static PoseRecipe Suspect => _suspect ??= new PoseRecipe("Sentado à mesa", "Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            Sit(s, V(4f, 0f, 0f));
            s.Torso(V(9f - b, 5f, 0f));
            s.Head(V(1f, -5f, 9f));
            foreach (var side in Sides)
                s.Reach(side, V(side * s.Wide * 0.55f, s.TableHigh + s.Hand * (side < 0 ? 0.16f : 0.24f), Neck(s).z + s.Arm * (side < 0 ? 0.56f : 0.6f)), V(1f, -0.5f, -0.2f), V(-0.85f, -0.05f, 0.5f), V(0f, -1f, 0.1f), 3f);
        }) { item = PoseItem.Chair };

        // Feitas no primeiro uso: a lista de poses, em outro arquivo desta classe, precisa delas antes.
        private static PoseRecipe _walk, _underUmbrella, _giveRose, _suspect;
        private static PoseRecipe[] SceneAlone => new[] { Walk, UnderUmbrella, GiveRose, Suspect }.Concat(PopAlone).ToArray();

        // Românticas ---------------------------------------------------------------------------

        /// <summary>Meia distância entre os corpos num abraço de frente.</summary>
        private static float HugGap(PoseSculptor s) => Mathf.Max(s.Bust, s.Deep) * 0.82f + s.Eye * 0.012f;
        /// <summary>Meia distância com as testas encostadas, contando o tronco que se inclina.</summary>
        private static float BrowGap(PoseSculptor s) => Mathf.Max(s.Eyes.z + s.Skull * 0.42f, s.Snout * 0.93f) + s.Eye * 0.052f;
        private static float DanceGap(PoseSculptor s) => HugGap(s) + s.Eye * 0.05f;

        /// <summary>Os braços por cima dos ombros da outra, que está à frente e um pouco à esquerda.</summary>
        private static readonly PoseRecipe HugOver = Part("Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            float far = HugGap(s) * 2f, off = -HugSide * 2f * s.Eye;
            s.Hips(V(0f, -0.005f, 0f), V(2f, 0f, 0f));
            s.Torso(V(4f - b, 0f, -4f));
            s.Head(V(-4f, 16f, -11f));
            s.Foot(L, V(-0.01f, 0.03f, -0.03f), 6f, 18f);
            s.Foot(R, V(-0.01f, 0.05f, -0.09f), 8f, 28f);
            var high = s.Rest(Bone.LeftUpperArm).y;
            s.Reach(L, V(off + s.Wide * 0.15f, high + s.Wide * 0.02f, far + s.Deep * 0.85f), V(0.9f, 0.35f, 0f), V(-0.9f, -0.35f, 0.15f), V(-0.2f, -0.1f, -1f), 12f);
            s.Reach(R, V(off + s.Wide * 0.35f, high - s.Arm * 0.12f, far + s.Deep * 0.95f), V(0.9f, 0.2f, 0f), V(-0.85f, -0.5f, 0.1f), V(-0.2f, -0.1f, -1f), 12f);
        });

        /// <summary>Os braços em volta da cintura.</summary>
        private static readonly PoseRecipe HugUnder = Part("Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            float far = HugGap(s) * 2f, off = -HugSide * 2f * s.Eye;
            s.Hips(V(0f, -0.025f, 0f), V(1f, 0f, 0f));
            s.Torso(V(3f - b, 0f, -4f));
            s.Head(V(6f, 12f, -12f));
            s.Foot(L, V(0.03f, 0f, 0.02f), 10f);
            s.Foot(R, V(0.04f, 0f, -0.05f), 14f);
            var hips = s.At(Bone.Hips);
            foreach (var side in Sides)
                s.Reach(side, V(off + side * s.Wide * 0.38f, hips.y + s.Leg * (side < 0 ? 0.3f : 0.2f), far + s.Deep * 0.9f), V(1f, -0.25f, 0.1f), V(-0.95f, side < 0 ? 0.25f : 0.05f, 0.1f), V(-0.1f, 0f, -1f), 2f);
        });

        private const float HugSide = 0.045f;

        /// <summary>Testa com testa, de mãos dadas entre as duas.</summary>
        private static readonly PoseRecipe Brow = Part("Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0f, -0.02f, 0f), V(3f, 0f, 0f));
            s.Torso(V(5f - 0.5f * b, 0f, 0f));
            s.Head(V(2f, 0f, -4f));
            s.Foot(L, V(0.01f, 0f, 0.03f), 6f);
            s.Foot(R, V(0.02f, 0.03f, -0.1f), 12f, 18f);
            foreach (var side in Sides)
                s.Reach(side, V(side * s.Wide * 0.72f, Neck(s).y - s.Arm * 0.42f, BrowGap(s) - s.Hand * 0.36f), V(1f, -0.9f, -0.3f), V(-0.1f, 0.75f, 0.65f), V(-0.25f, -0.2f, 1f), 2f);
        });

        /// <summary>Quem conduz: uma mão nas costas dela, a outra segura a dela no ar.</summary>
        private static readonly PoseRecipe Lead = Part("Relaxada", "Reta", (s, t) => {
            var b = Wave(t);
            var far = DanceGap(s);
            s.Hips(V(0f, -0.02f, 0f), V(0f, -6f, 0f));
            s.Torso(V(-3f - b, 4f, 3f));
            s.Head(V(3f, 0f, 5f));
            s.Foot(L, V(0.03f, 0f, 0.1f), 8f);
            s.Foot(R, V(0.03f, 0.035f, -0.12f), 14f, 20f);
            s.Reach(L, V(-0.36f * s.Eye, s.Rest(Bone.LeftUpperArm).y + s.Arm * 0.02f, far - s.Hand * 0.12f), V(0.5f, -1f, -0.2f), V(0.6f, 0.7f, 0.25f), V(-0.2f, 0.3f, 1f), 5f);
            s.Reach(R, V(s.Wide * 0.45f, s.At(Bone.Hips).y + s.Leg * 0.36f, far * 2f + s.Deep * 0.9f), V(1f, 0.1f, 0f), V(-0.95f, 0.15f, 0.15f), V(-0.1f, 0f, -1f), 4f);
        });

        private static readonly PoseRecipe Follow = Part("Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            var far = DanceGap(s);
            s.Hips(V(0f, -0.01f, 0f), V(0f, 6f, 0f));
            s.Torso(V(-8f - b, -4f, -5f));
            s.Head(V(-3f, 6f, -9f));
            s.Foot(R, V(0f, 0f, -0.04f), 8f);
            s.Foot(L, V(0f, 0.08f, -0.24f), 8f, 40f);
            s.Reach(R, V(0.36f * s.Eye, s.Rest(Bone.LeftUpperArm).y + s.Arm * 0.02f, far - s.Hand * 0.12f), V(0.5f, -1f, -0.2f), V(0.55f, 0.75f, 0.2f), V(-0.2f, -0.2f, 1f), 5f);
            s.Reach(L, V(-s.Wide * 0.85f, s.Rest(Bone.LeftUpperArm).y + s.Wide * 0.18f, far * 2f - s.Hand * 0.2f), V(0.9f, -0.3f, 0f), V(-0.2f, 0.1f, 1f), V(0f, -1f, 0.2f), 6f);
        });

        private const float SpinAt = 0.29f, SpinPartner = -0.13f;
        private static float SpinHigh(PoseSculptor s) => s.Rest(Bone.LeftUpperArm).y + s.Arm * 0.8f;

        private static readonly PoseRecipe Twirler = Part("Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0f, -0.03f, 0f), V(0f, 0f, 3f));
            s.Torso(V(-5f - b, 0f, -3f));
            s.Head(V(-3f, -6f, 5f));
            s.Foot(R, V(0.05f, 0f, -0.06f), 16f);
            s.Foot(L, V(0.02f, 0f, 0.08f), 8f);
            s.Reach(L, Meet(s, SpinAt, 0f, -38f, 0.045f, SpinHigh(s) / s.Eye + 0.02f, 0.02f), V(1f, 0f, -0.2f), V(0.35f, 0.9f, 0f), V(0f, -0.4f, -1f), 16f);
            s.ArmTo(R, V(0.7f, -0.8f, 0.1f), V(0.75f, -0.15f, 0.5f), V(0f, 1f, 0.2f), 2f);
        });

        /// <summary>Na ponta do pé, girando por baixo da mão da outra.</summary>
        private static readonly PoseRecipe Twirled = Part("Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0f, 0.03f, 0f), V(0f, 12f, -4f));
            s.Torso(V(-7f - b, -14f, 10f));
            s.Head(V(-3f, -6f, -10f));
            s.Foot(R, V(-0.05f, 0.05f, 0.02f), 14f, 30f);
            var hip = s.At(Bone.LeftUpperLeg);
            s.FootTo(L, hip + V(-0.14f, -0.6f, -0.42f) * s.Leg, V(-0.15f, -0.4f, 1f), Quaternion.Euler(70f, 0f, 0f));
            s.Reach(R, Meet(s, SpinPartner, 0f, 0f, 0.02f, SpinHigh(s) / s.Eye - 0.02f, 0.02f), V(1f, 0f, -0.1f), V(0f, 1f, 0f), V(-0.3f, 0f, 1f), 18f);
            s.ArmTo(L, V(0.95f, -0.45f, 0.05f), V(1f, -0.1f, 0.15f), V(0f, -0.6f, 1f), 3f, V(0.9f, 0.3f, 0.1f));
        });

        /// <summary>De joelho, com a flor estendida.</summary>
        private static readonly PoseRecipe Propose = Part("Reta", "Punho", (s, t) => {
            var b = Wave(t);
            var thigh = Vector3.Distance(s.Rest(Bone.LeftUpperLeg), s.Rest(Bone.LeftLowerLeg));
            s.Hips(V(0f, Drop(s, thigh + s.Leg * 0.07f), 0f), V(2f, 0f, 0f));
            s.Torso(V(3f - b, 0f, 0f));
            s.Head(V(-16f, 0f, 5f));
            var hip = s.At(Bone.RightUpperLeg);
            s.Foot(L, V(0.05f, 0f, 0.42f), 8f);
            s.FootTo(R, V(hip.x, s.Leg * 0.1f, hip.z - (s.Leg - thigh) * 0.98f), V(0.1f, -1f, 0.35f), Quaternion.Euler(78f, 0f, 0f));
            s.Reach(R, s.NearChest(R, -s.Wide * 0.2f, s.Arm * 0.05f, s.Deep + s.Arm * 0.6f), V(0.7f, -1f, 0f), FistWay, FistPalm, 6f);
            s.Reach(L, s.NearChest(L, -s.Wide * 0.25f, -s.Arm * 0.2f, s.Bust + s.Hand * 0.25f), V(0.9f, -0.6f, 0f), V(-0.9f, 0.45f, 0f), V(-0.1f, 0f, -1f), 2f);
        }).With(PoseItem.Rose, new Vector3(14f, 0f, 0f));

        /// <summary>Segura o guarda-chuva no meio das duas.</summary>
        private const float DryAt = 0.135f;
        private static readonly PoseRecipe ShareUmbrella = Part("Punho", "Relaxada", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0.03f, -0.02f, 0f), V(0f, 0f, -3f));
            s.Torso(V(-2f - b, 0f, 6f));
            s.Head(V(0f, 0f, 8f));
            s.Foot(L, V(-0.01f, 0f, 0f), 6f);
            s.Foot(R, V(0.05f, 0f, 0.05f), 16f);
            s.Reach(L, Meet(s, DryAt, 0f, -6f, 0.012f, (s.Rest(Bone.LeftUpperArm).y - s.Arm * 0.3f) / s.Eye, 0.135f), V(0.7f, -1f, 0f), new Vector3(0f, 0.12f, 1f), FistPalm, 2f);
            Hang(s, R, b, 0.02f);
        }).With(PoseItem.Umbrella, default, true);

        /// <summary>Agarrada no braço de quem segura.</summary>
        private static readonly PoseRecipe ClingArm = Part("Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0.03f, -0.02f, 0f), V(0f, -6f, -4f));
            s.Torso(V(0f - b, -6f, 8f));
            s.Head(V(2f, 0f, 14f));
            s.Foot(L, V(-0.01f, 0f, 0f), 4f);
            s.Foot(R, V(0.02f, 0.05f, -0.08f), 12f, 24f);
            var high = s.Rest(Bone.LeftUpperArm).y;
            s.Reach(L, V(-DryAt * 1.05f * s.Eye, high - s.Arm * 0.5f, s.Deep * 0.7f + s.ArmThick), V(0.8f, -1f, -0.3f), V(0.6f, 0.4f, 0.6f), V(-0.8f, -0.2f, -0.3f), 0f);
            s.Reach(R, V(-DryAt * 0.75f * s.Eye, high - s.Arm * 0.4f, s.Bust + s.Hand * 0.45f), V(0.9f, -0.9f, 0.1f), V(-1f, 0.15f, 0.2f), V(0f, -0.1f, -1f), 2f);
        });

        /// <summary>Sentada no chão, de joelhos para cima.</summary>
        private static void Ground(PoseSculptor s, float b) {
            s.Hips(V(0f, Drop(s, s.Thigh * 1.1f), -0.22f), V(-2f, 0f, 0f));
            s.Torso(V(9f - b, 0f, 7f));
        }

        private const float SitAt = 0.15f;
        private static readonly PoseRecipe SitHug = Part("Relaxada", "Relaxada", (s, t) => {
            Ground(s, Wave(t));
            s.Head(V(-3f, 0f, 11f));
            s.Foot(L, V(-0.02f, 0f, 0.2f), 5f, 0f, 3f, 2f);
            s.Foot(R, V(0.06f, 0f, 0.3f), 10f, 0f, 8f, 1.6f);
            var other = s.At(Bone.LeftUpperArm);
            s.Reach(L, V(-(SitAt * 2f * s.Eye + s.Wide * 0.35f), other.y + s.Wide * 0.1f, other.z - s.Deep * 0.7f), V(0.3f, 0.3f, -1f), V(0.8f, -0.45f, 0.75f), V(0.2f, -1f, -0.2f), 10f);
            s.Reach(R, s.At(Bone.RightLowerLeg) + V(-0.04f, 0.12f, 0.02f) * s.Leg, V(1f, -0.3f, -0.3f), V(-0.3f, -0.35f, 0.9f), V(0f, -1f, 0f), 2f);
        });

        private static readonly PoseRecipe SitRest = Part("Relaxada", "Relaxada", (s, t) => {
            Ground(s, Wave(t));
            s.Head(V(3f, 0f, 22f));
            foreach (var side in Sides) s.Foot(side, V(-0.02f, 0f, 0.16f), 5f, 0f, 2f, 2f);
            var knees = (s.At(Bone.LeftLowerLeg) + s.At(Bone.RightLowerLeg)) * 0.5f;
            foreach (var side in Sides) s.Reach(side, knees + V(side * 0.1f, 0.04f + side * 0.02f, 0.13f) * s.Leg, V(1f, -0.3f, -0.1f), V(-0.95f, -0.1f, 0.3f), V(0f, -0.4f, -1f), 2f);
        });

        // De filme -------------------------------------------------------------------------------

        /// <summary>Braço esticado com a arma de dedo, firme.</summary>
        private static readonly PoseRecipe Draw = Part("Reta", "Arma", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0f, -0.06f, 0f), V(2f, -18f, 0f));
            s.Torso(V(0f - b, -16f, 0f));
            s.Head(V(2f, 30f, 0f));
            s.Foot(R, V(0.06f, 0f, 0.16f), 2f);
            s.Foot(L, V(0.09f, 0f, -0.18f), 44f);
            s.ArmTo(R, V(0.55f, 0.02f, 1f), V(0.42f, 0.05f + 0.006f * b, 1f), V(-1f, 0f, 0f), 6f);
            Loose(s, L, PoseTwist.Back);
        });

        /// <summary>De pé na ponta da mesa, com uma mão nela e o corpo por cima.</summary>
        private const float AskX = 0.68f, AskZ = 0.1f;
        private static readonly PoseRecipe Question = Part("Reta", "Relaxada", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0f, -0.03f, -0.1f), V(14f, 0f, 0f));
            s.Torso(V(19f - b, 6f, 0f));
            s.Head(V(-16f, -6f, 0f));
            s.Foot(L, V(0.05f, 0f, 0.06f), 8f);
            s.Foot(R, V(0.06f, 0f, -0.16f), 16f);
            var edge = (AskX - 0.5f) * s.Eye + s.Hand * 0.35f;
            s.Reach(L, V(-s.Wide * 1.05f, s.TableHigh + s.Hand * 0.2f, Mathf.Max(edge, s.At(Bone.LeftUpperArm).z - s.Hand * 0.2f)), V(0.8f, 0f, -1f), V(0.25f, -0.1f, 1f), V(0f, -1f, 0f), 4f);
            OnHip(s, R, b);
        });

        // Quem fica atrás do ombro esquerdo dela é a primeira de cada lista; o sinal diz de que lado.
        private static TeamSeat[] Couple(Func<PoseSculptor, float> gap, float around, PoseRecipe one, PoseRecipe two, float side = 0f) =>
            new[] { new TeamSeat(1f, side, around - 90f, one) { gap = gap, around = around }, new TeamSeat(-1f, -side, around + 90f, two) { gap = gap, around = around } };

        private static PoseTeam[] _loves, _films;
        public static PoseTeam[] Loves => _loves ??= new[] {
            new PoseTeam("Abraço", "Um abraço de frente, bem apertado", Couple(HugGap, 28f, HugOver, HugUnder, HugSide)) { still = true },
            new PoseTeam("Testa com testa", "De mãos dadas, com as testas encostadas", new[] { new TeamSeat(1f, 0f, -72f, Brow) { gap = BrowGap }, new TeamSeat(-1f, 0f, 72f, Brow, true) { gap = BrowGap } }) { still = true },
            new PoseTeam("Dança a dois", "Uma conduz e a outra se deixa levar", Couple(DanceGap, 34f, Lead, Follow)) { faces = true },
            new PoseTeam("Rodopio", "Um giro na ponta do pé, por baixo da mão", new TeamSeat(SpinPartner, 0f, 0f, Twirled), new TeamSeat(SpinAt, 0f, -38f, Twirler)),
            new PoseTeam("Pedido", "De joelho, com uma flor na mão", new TeamSeat(0.33f, 0.02f, -70f, Propose), new TeamSeat(-0.24f, 0f, 62f, Shocked)) { faces = true },
            new PoseTeam("Um guarda-chuva só", "As duas bem juntas embaixo dele", new TeamSeat(DryAt, 0f, -6f, ShareUmbrella), new TeamSeat(-DryAt, 0f, 6f, ClingArm, true)),
            new PoseTeam("Juntinhas", "Sentadas no chão, a cabeça no ombro", new TeamSeat(SitAt, 0f, 0f, SitHug), new TeamSeat(-SitAt, 0.01f, 0f, SitRest, true))
        };

        public static PoseTeam[] Films => _films ??= new[] {
            new PoseTeam("Saída em dupla", "As duas andando para a câmera", new TeamSeat(0.23f, 0.05f, -4f, WalkCollar), new TeamSeat(-0.23f, -0.05f, 4f, WalkHip, true)),
            new PoseTeam("Frente a frente", "Uma mira na outra", Pair(0.6f, -78f, Draw)) { faces = true },
            new PoseTeam("Interrogatório", "Uma sentada e a outra apoiada na mesa", new TeamSeat(0f, SceneAt.SeatZ, 0f, Suspect), new TeamSeat(AskX, AskZ, -98f, Question)) { faces = true, table = true },
            new PoseTeam("Equipe em linha", "As três andando lado a lado", new TeamSeat(0f, 0.14f, 0f, Walk), new TeamSeat(0.46f, -0.05f, -4f, WalkCollar), new TeamSeat(-0.46f, -0.05f, 4f, WalkHip, true))
        };
    }
}
