using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>Poses de foto: atitude, fofas, no chão e de ação.</summary>
    internal static partial class PoseBook {
        private static readonly int[] Sides = { L, R };

        /// <summary>Quanto o quadril desce para um ponto do corpo ficar a esta altura do chão, em pernas.</summary>
        private static float Drop(PoseSculptor s, float height) => -(s.Rest(Bone.LeftUpperLeg).y - height) / s.Leg;

        private static Bone Of(Bone left, int side) => side < 0 ? left : (Bone)((int)left + 1);

        // Atitude --------------------------------------------------------------------------

        private static void Curve(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0.09f, -0.04f + 0.003f * b, 0f), V(0f, -14f, -9f));
            s.Torso(V(-7f - b, 12f, 17f));
            s.Head(V(-2f, 4f, -13f));
            s.Foot(R, V(-0.02f, 0f, -0.04f), 12f);
            s.Foot(L, V(0.02f, 0.05f, 0.16f), 26f, 24f);
            s.Reach(R, s.NearHead(R, s.Skull * 0.8f, s.Skull * 0.45f, -s.Skull * 0.55f), V(1f, 0.6f, 0.1f), V(-0.8f, 0.4f, -0.3f), V(-0.3f, 0f, 1f), 16f);
            s.Touch(R, PoseSculptor.OnHead);
            var knee = s.At(Bone.LeftLowerLeg);
            s.Reach(L, Vector3.Lerp(s.At(Bone.LeftUpperLeg), knee, 0.45f) + V(-0.1f, 0.03f, 0.1f) * s.Leg, V(1f, -0.2f, -0.4f), V(-0.1f, -1f, 0.3f), V(-0.9f, 0f, -0.4f));
            s.Touch(L, PoseSculptor.OnLegs);
        }

        private static void FingerGun(PoseSculptor s, float t) {
            var b = Wave(t);
            Lean(s, b, L, 1.3f);
            s.Head(V(-2f, -8f, -8f));
            s.ArmTo(R, V(0.75f, -0.75f, 0.35f), V(0.35f, 1f, 0.45f), V(-1f, 0f, 0.1f), 6f, V(0.25f, 1f, 0.35f));
            OnHip(s, L, b);
        }

        private static void Salute(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.01f, 0f), V(-2f, 0f, 0f));
            s.Torso(V(-6f - b, 0f, -3f));
            s.Head(V(1f, -4f, 6f));
            s.Foot(L, V(-0.02f, 0f, 0f), 14f);
            s.Foot(R, V(-0.02f, 0f, 0f), 14f);
            s.Reach(R, s.NearHead(R, s.Cheek + s.Hand * 0.75f, s.Eyes.y + s.Skull * 0.15f, s.Eyes.z * 0.8f), V(1f, 0.1f, 0f), V(-0.75f, 0.65f, 0.1f), V(0f, -0.6f, 0.8f), 10f);
            Hang(s, L, b);
        }

        private static void Claws(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.1f + 0.004f * b, -0.03f), V(9f, 0f, 0f));
            s.Torso(V(9f, 0f, 0f));
            s.Head(V(-12f, 0f, 12f));
            s.Foot(L, V(0.1f, 0f, 0.05f), 16f);
            s.Foot(R, V(0.1f, 0f, -0.05f), 20f);
            s.ArmTo(R, V(0.95f, 0.05f, 0.35f), V(0.15f, 0.95f, 0.45f), V(-0.1f, -0.25f, 1f), 14f);
            s.ArmTo(L, V(0.95f, -0.35f, 0.4f), V(0.1f, 0.8f, 0.65f), V(-0.1f, -0.25f, 1f), 10f);
        }

        private static void Horns(PoseSculptor s, float t) {
            var b = Wave(t);
            Lean(s, b, L, 1.4f);
            s.Head(V(-6f, -4f, 12f));
            s.ArmTo(R, V(0.65f, 0.9f, 0.1f), V(0.25f, 1f, 0.1f), V(0f, 0f, 1f), 16f);
            OnHip(s, L, b);
        }

        private static void Offer(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.06f, 0.02f), V(6f, -10f, 0f));
            s.Torso(V(10f - b, -8f, 0f));
            s.Head(V(-10f, 14f, 8f));
            s.Foot(R, V(0.04f, 0f, 0.18f), 6f);
            s.Foot(L, V(0.05f, 0.02f, -0.12f), 26f, 10f);
            s.ArmTo(R, V(0.35f, -0.45f, 1f), V(0.2f, 0.12f + 0.015f * b, 1f), V(-0.5f, 1f, -0.1f), 5f);
            s.ArmTo(L, V(0.5f, -1f, -0.5f), V(0.25f, -1f, 0.1f), V(-1f, 0f, -0.3f));
        }

        private static void Hush(PoseSculptor s, float t) {
            var b = Wave(t);
            Lean(s, b, L, 1.2f);
            s.Head(V(3f, -6f, -8f));
            // O dedo fica à frente da boca, e a mão abaixo do queixo.
            s.Reach(R, s.NearHead(R, s.Hand * 0.2f, s.Chin - s.Hand * 0.45f, s.Snout + s.Hand * 0.25f), V(0.8f, -0.75f, 0f), V(-0.12f, 1f, -0.08f), V(-1f, 0f, -0.25f), 4f);
            OnHip(s, L, b);
        }

        private static void Bow(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.09f, -0.08f), V(16f, 0f, 0f));
            s.Torso(V(18f - b, 0f, 0f));
            s.Head(V(-20f, 0f, 9f));
            s.Foot(R, V(0.02f, 0f, 0.06f), 10f);
            s.Foot(L, V(-0.14f, 0.05f, -0.3f), 20f, 32f);
            s.Reach(R, s.NearChest(R, -s.Wide * 0.35f, -s.Arm * 0.2f, s.Deep * 1.25f), V(0.9f, -0.5f, 0.1f), V(-1f, 0.15f, 0f), V(0f, 0f, -1f));
            s.TouchTrunk(R, V(-0.25f, 0f, 1f), s.NearChest(R, 0f, 0f, 0f));
            s.ArmTo(L, V(1f, -0.25f, -0.15f), V(1f, 0.15f, 0.1f), V(0f, 1f, 0.4f), 5f);
        }

        // Fofas ----------------------------------------------------------------------------

        private static void Kitty(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.05f, 0f), V(4f, 0f, 5f));
            s.Torso(V(4f - b, 0f, -9f));
            s.Head(V(-3f, 0f, 14f));
            s.Foot(L, V(-0.02f, 0f, 0f), -8f);
            s.Foot(R, V(0f, 0.05f, -0.06f), -10f, 26f);
            // Patinhas ao lado do queixo, dobradas para a frente.
            foreach (var side in Sides)
                s.Reach(side, s.NearHead(side, s.Cheek + s.Hand * 0.3f, s.Chin + s.Hand * (side < 0 ? 0.35f : 0.05f), s.Snout * 0.7f), V(0.7f, -1f, 0f), V(-0.1f, 0.35f, 1f), V(0f, -1f, 0.35f), 6f);
        }

        private static void Cheeks(PoseSculptor s, float t) {
            var b = Wave(t);
            Lean(s, b, R, 0.8f);
            s.Head(V(4f, 0f, 9f));
            foreach (var side in Sides) {
                s.Reach(side, s.NearHead(side, s.Cheek + s.Hand * 0.12f, s.Chin - s.Hand * 0.35f, s.Eyes.z * 0.75f), V(0.75f, -1f, 0.3f), V(-0.12f, 1f, 0.05f), V(-1f, 0f, -0.1f), 5f + b);
                s.TouchFace(side, V(1f, -0.3f, 0.35f));
            }
        }

        private static void PeaceEye(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0.05f, -0.03f, 0f), V(0f, -8f, -5f));
            s.Torso(V(-3f - b, 0f, 12f));
            s.Head(V(1f, 4f, 10f));
            s.Foot(R, V(0f, 0f, 0f), 10f);
            s.Foot(L, V(0.02f, 0.06f, -0.1f), -6f, 30f);
            s.Reach(R, s.NearHead(R, s.Cheek + s.Hand * 0.55f, s.Eyes.y - s.Hand * 0.35f, s.Snout * 0.8f), V(1f, -0.35f, 0f), V(-0.3f, 1f, 0.1f), Ahead, 10f);
            OnHip(s, L, b);
        }

        private static void Behind_(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.03f, -0.03f), V(12f, 0f, 3f));
            s.Torso(V(12f - b, 0f, -4f));
            s.Head(V(-16f, 0f, 15f));
            s.Foot(L, V(-0.02f, 0f, 0f), -4f);
            s.Foot(R, V(-0.02f, 0f, 0.03f), -4f);
            foreach (var side in Sides) {
                s.Reach(side, s.NearHips(side, s.Wide * 0.25f, s.Leg * 0.16f, -s.Deep * 1.25f), V(1f, 0f, -0.5f), V(-0.8f, -0.5f, 0f), V(0f, 0f, -1f));
                s.TouchTrunk(side, V(0.45f, 0f, -1f));
            }
        }

        private static void Curtsy(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.13f + 0.004f * b, 0f), V(3f, 0f, 0f));
            s.Torso(V(4f, 0f, 3f));
            s.Head(V(2f, 0f, 10f));
            s.Foot(R, V(0.02f, 0f, 0.08f), 24f);
            s.Foot(L, V(-0.2f, 0.06f, -0.2f), 30f, 34f);
            foreach (var side in Sides) s.ArmTo(side, V(0.7f, -1f, 0.05f), V(0.65f, -0.8f, 0.3f), V(0f, -0.4f, 1f), 3f, V(0.9f, -0.35f, 0.25f));
        }

        // No chão --------------------------------------------------------------------------

        private static void Crossed_(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, Drop(s, s.Thigh * 1.1f), -0.15f), V(-6f, 0f, 0f));
            s.Torso(V(6f - b, 0f, 0f));
            s.Head(V(0f, 0f, 7f));
            foreach (var side in Sides) {
                var hip = s.At(Of(Bone.LeftUpperLeg, side));
                // Canela na frente da outra, joelhos abertos e baixos.
                s.FootTo(side, V(-side * 0.1f * s.Leg, s.Leg * 0.13f, hip.z + s.Leg * (side < 0 ? 0.42f : 0.32f)), V(side, 0.35f, 0.25f), Quaternion.Euler(0f, side * -35f, 0f) * Quaternion.Euler(25f, 0f, side * -60f));
            }
            foreach (var side in Sides) {
                var knee = s.At(Of(Bone.LeftLowerLeg, side));
                s.Reach(side, knee + V(-side * 0.08f, 0.13f, 0.02f) * s.Leg, V(0.9f, -0.3f, -0.5f), V(0.05f, -0.45f, 0.9f), V(-0.2f, -1f, 0f));
                s.Touch(side, PoseSculptor.OnLegs);
            }
        }

        private static void HugKnees(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, Drop(s, s.Thigh * 1.1f), -0.25f), V(6f, 0f, 0f));
            s.Torso(V(18f - b, 0f, 0f));
            s.Head(V(-14f, 0f, 13f));
            foreach (var side in Sides) s.Foot(side, V(-0.03f, 0f, 0.14f), 6f, 0f, 2f, 2f);
            var shin = (s.At(Bone.LeftLowerLeg) + s.At(Bone.RightLowerLeg) + s.At(Bone.LeftFoot) + s.At(Bone.RightFoot)) * 0.25f;
            foreach (var side in Sides) {
                s.Reach(side, shin + V(side * 0.05f, 0.1f + side * 0.03f, 0.17f) * s.Leg, V(1f, -0.35f, 0f), V(-1f, 0f, 0.1f), V(0f, 0f, -1f), 3f);
                s.Touch(side, PoseSculptor.OnLegs);
            }
        }

        /// <summary>De bruços, com o queixo nas mãos e os pés para o alto.</summary>
        private static void Belly(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Facing = -30f;
            s.Hips(V(0f, Drop(s, s.Thigh * 0.85f), -0.4f), V(88f, 0f, 0f));
            s.Torso(V(-40f - b, 0f, 0f));
            s.Head(V(-38f, 20f, 9f));
            var thigh = Vector3.Distance(s.Rest(Bone.LeftUpperLeg), s.Rest(Bone.LeftLowerLeg));
            foreach (var side in Sides) {
                var hip = s.At(Of(Bone.LeftUpperLeg, side));
                var swing = side * (4f + 14f * b);
                s.FootTo(side, hip + V(side * 0.05f * s.Leg, (s.Leg - thigh) * 0.92f, -thigh * 0.96f + s.Leg * 0.18f * side * b), V(side * 0.1f, -1f, -0.25f), Quaternion.Euler(222f + swing, 0f, 0f));
            }
            foreach (var side in Sides)
                s.Reach(side, s.NearHead(side, s.Cheek * 0.9f, s.Chin - s.Hand * 0.45f, s.Eyes.z * 0.6f), V(0.35f, -0.5f, 1f), V(-0.1f, 1f, 0.25f), V(-0.8f, 0f, -0.5f), 8f);
        }

        /// <summary>Deitado de lado, com a cabeça na mão.</summary>
        private static void Lounge(PoseSculptor s, float t) {
            var b = Wave(t);
            var high = s.Wide * 0.72f;
            s.Hips(V(-0.1f, Drop(s, high * 1.35f), 0f), V(0f, 0f, 78f));
            s.Torso(V(-2f, 0f, -34f - b));
            s.Head(V(2f, 0f, -22f));
            var hip = s.At(Bone.Hips);
            // A de baixo quase reta; a de cima com o joelho dobrado à frente.
            s.FootTo(L, V(hip.x + s.Leg * 1.0f, s.Leg * 0.09f, -s.Leg * 0.12f), V(0.1f, 0.2f, 1f), Quaternion.Euler(0f, 0f, 84f) * Quaternion.Euler(38f, 0f, 0f));
            s.FootTo(R, V(hip.x + s.Leg * 0.62f, s.Leg * 0.12f, s.Leg * 0.16f), V(-0.15f, 0.75f, 1f), Quaternion.Euler(0f, -20f, 70f) * Quaternion.Euler(34f, 0f, 0f));
            s.Reach(L, s.NearHead(L, s.Skull * 0.85f, s.Eyes.y - s.Skull * 0.55f, 0f), V(1f, -0.55f, 0.35f), V(0.1f, 1f, 0f), V(-1f, 0f, 0f), 12f);
            s.TouchFace(L, V(1f, 0.1f, -0.15f));
            s.Reach(R, Vector3.Lerp(s.At(Bone.Hips), s.At(Bone.RightLowerLeg), 0.35f) + V(0f, s.Leg * 0.17f, 0.02f), V(0.8f, 0.2f, -0.7f), V(-0.2f, -1f, 0.35f), V(-1f, 0f, -0.1f));
            s.Touch(R, PoseSculptor.OnLegs);
        }

        private static void OneKnee(PoseSculptor s, float t) {
            var b = Wave(t);
            var thigh = Vector3.Distance(s.Rest(Bone.LeftUpperLeg), s.Rest(Bone.LeftLowerLeg));
            s.Hips(V(0f, Drop(s, thigh + s.Leg * 0.07f), 0f), V(2f, 0f, 0f));
            s.Torso(V(4f - b, 0f, 0f));
            s.Head(V(-2f, 0f, -7f));
            var hip = s.At(Bone.RightUpperLeg);
            s.Foot(L, V(0.06f, 0f, 0.42f), 10f);
            s.FootTo(R, V(hip.x, s.Leg * 0.1f, hip.z - (s.Leg - thigh) * 0.98f), V(0.1f, -1f, 0.35f), Quaternion.Euler(78f, 0f, 0f));
            var knee = s.At(Bone.LeftLowerLeg);
            s.Reach(L, knee + V(0.02f, 0.13f, 0.03f) * s.Leg, V(0.9f, -0.4f, -0.3f), V(-0.7f, -0.2f, 0.7f), V(0f, -1f, 0f));
            s.Touch(L, PoseSculptor.OnLegs);
            OnHip(s, R, b);
        }

        // Ação -----------------------------------------------------------------------------

        /// <summary>A queda do herói: joelho, punho e pé no chão.</summary>
        private static void Landing(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.58f, -0.12f), V(38f, 14f, 0f));
            s.Torso(V(26f, 8f, 0f));
            s.Head(V(-46f, -12f, 0f));
            s.Foot(L, V(0.16f, 0f, 0.26f), 22f, 0f, 30f);
            var hip = s.At(Bone.RightUpperLeg);
            s.FootTo(R, V(hip.x + s.Leg * 0.4f, s.Leg * 0.1f, hip.z - s.Leg * 0.42f), V(0.9f, -0.9f, 0.6f), Quaternion.Euler(60f, 40f, 0f));
            var fist = s.At(Bone.RightUpperArm);
            s.Reach(R, V(fist.x + 0.02f * s.Leg, s.Arm * 0.16f, fist.z + 0.1f * s.Leg), V(1f, 0f, -0.3f), V(-0.05f, -0.4f, 1f), V(-0.9f, -0.2f, 0.1f), 0f);
            s.ArmTo(L, V(1f, 0.15f, -0.75f), V(0.75f, 0.55f + 0.02f * b, -0.8f), V(0f, -0.4f, -1f), 8f);
        }

        private static void Fly(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, 0.42f + 0.025f * b, 0f), V(18f, 0f, -8f));
            s.Torso(V(-10f, 0f, 6f));
            s.Head(V(-14f, 0f, -5f));
            var hip = s.At(Bone.Hips);
            s.FootTo(L, hip + V(-0.1f, -0.9f, -0.38f) * s.Leg, V(-0.1f, 0f, 1f), Quaternion.Euler(62f, 0f, 0f));
            s.FootTo(R, hip + V(0.12f, -0.52f, -0.12f) * s.Leg, V(0.3f, 0.3f, 1f), Quaternion.Euler(58f, 0f, 0f));
            s.ArmTo(R, V(0.75f, 1f, 0.25f), V(0.5f, 1f, 0.3f), V(-0.3f, 0f, 1f), 18f);
            s.Reach(L, s.NearHips(L, s.Wide * 1.5f, s.Leg * 0.2f, -s.Deep * 0.1f), V(1f, 0.1f, -0.7f), V(-0.4f, -0.4f, 0.8f), V(-0.8f, 0f, -0.5f));
            s.TouchWaist(L);
        }

        private static void StarJump(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, 0.4f + 0.02f * b, 0f), V(-6f, 0f, 0f));
            s.Torso(V(-10f, 0f, 0f));
            s.Head(V(-4f, 0f, 6f));
            var hip = s.At(Bone.Hips);
            foreach (var side in Sides) {
                s.FootTo(side, hip + V(side * 0.4f, -0.62f, -0.3f) * s.Leg, V(side * 0.6f, 0.1f, 1f), Quaternion.Euler(0f, side * 24f, 0f) * Quaternion.Euler(62f, 0f, 0f));
                s.ArmTo(side, V(0.8f, 1f, 0.1f), V(0.55f, 1f, 0.12f), V(0f, 0f, 1f), 18f);
            }
        }

        private static void Kick(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0.04f, -0.03f, 0f), V(0f, -10f, 24f));
            s.Torso(V(4f, 16f, 4f));
            s.Head(V(0f, -8f, -18f));
            s.Foot(L, V(-0.06f, 0f, 0f), 34f);
            var hip = s.At(Bone.RightUpperLeg);
            s.FootTo(R, hip + V(0.86f, 0.42f + 0.012f * b, 0.24f) * s.Leg, V(0f, 0.4f, 1f), Quaternion.Euler(0f, 0f, 108f) * Quaternion.Euler(20f, 0f, 0f));
            s.Reach(R, s.NearChest(R, s.Wide * 0.75f, -s.Arm * 0.16f, s.Deep + s.Arm * 0.32f), V(0.6f, -1f, 0f), V(-0.2f, 0.9f, 0.3f), V(-1f, 0f, 0f), 4f);
            s.Reach(L, s.NearChest(L, s.Wide * 1.1f, -s.Arm * 0.05f, s.Deep + s.Arm * 0.3f), V(0.7f, -1f, 0f), V(-0.2f, 0.9f, 0.3f), V(-1f, 0f, 0f), 6f);
        }

        private static void Dash(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Facing = 32f;
            s.Hips(V(0f, 0.05f + 0.01f * b, 0f), V(18f, 0f, 0f));
            s.Torso(V(6f, 14f, 0f));
            s.Head(V(-14f, -18f, 0f));
            var hip = s.At(Bone.Hips);
            s.FootTo(R, hip + V(0.08f, -0.55f, 0.36f) * s.Leg, V(0f, 0.5f, 1f), Quaternion.Euler(-8f, 0f, 0f));
            s.FootTo(L, hip + V(-0.08f, -0.62f, -0.62f) * s.Leg, V(0f, -0.3f, 1f), Quaternion.Euler(75f, 0f, 0f));
            s.ArmTo(L, V(0.3f, -0.45f, 1f), V(-0.1f, 0.75f, 0.7f), V(-1f, 0f, 0.1f), 4f);
            s.ArmTo(R, V(0.45f, -0.6f, -1f), V(0.2f, -0.95f, 0.35f), V(-1f, 0f, 0.1f), 4f);
        }

        private static void Punch(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.1f, 0.06f), V(6f, -26f, 0f));
            s.Torso(V(6f, -24f, 0f));
            s.Head(V(-2f, 36f, 0f));
            s.Foot(R, V(0.04f, 0f, 0.24f), 4f);
            s.Foot(L, V(0.1f, 0.03f, -0.22f), 40f, 12f);
            s.ArmTo(R, V(0.75f, 0.0f, 1f), V(0.45f, 0.06f + 0.01f * b, 1f), V(0f, -1f, 0f), 6f);
            s.Reach(L, s.NearChest(L, s.Wide * 0.95f, -s.Arm * 0.1f, s.Deep + s.Arm * 0.12f), V(0.6f, -1f, -0.2f), V(-0.15f, 0.8f, 0.55f), V(-1f, 0f, 0f), 4f);
        }

        // Animações ------------------------------------------------------------------------

        private static void Clap(PoseSculptor s, float t) {
            float open = 0.5f + 0.5f * Mathf.Cos(t * 4f * Mathf.PI), b = Wave(t);
            s.Hips(V(0.02f * b, -0.03f - 0.012f * (1f - open), 0f), V(0f, 0f, 2f * b));
            s.Torso(V(2f, 0f, -3f * b));
            s.Head(V(-2f, 0f, 7f * b));
            Plant(s, 0.04f);
            foreach (var side in Sides)
                s.Reach(side, s.NearChest(side, s.Arm * (0.05f + 0.22f * open), -s.Arm * 0.12f, s.Deep + s.Arm * 0.42f), V(0.9f, -0.8f, 0f), V(-0.25f + 0.2f * open, 0.8f, 0.6f), V(-1f, 0f, 0.1f), 3f);
        }

        private static void Bounce(PoseSculptor s, float t) {
            float b = Wave(t), beat = Mathf.Abs(Mathf.Sin(t * 2f * Mathf.PI));
            s.Hips(V(0.035f * b, -0.07f + 0.05f * beat, 0f), V(4f, 0f, -4f * b));
            s.Torso(V(6f * (1f - beat), 0f, 6f * b));
            s.Head(V(9f * (1f - beat) - 3f, 0f, -4f * b));
            s.Foot(L, V(0.06f, 0f, 0f), 14f);
            s.Foot(R, V(0.06f, 0f, 0f), 14f);
            foreach (var side in Sides) s.ArmTo(side, V(0.5f, -1f, 0.15f), V(0.1f, 0.35f * beat, 1f), V(-1f, 0f, 0.1f), 3f);
        }
    }
}
