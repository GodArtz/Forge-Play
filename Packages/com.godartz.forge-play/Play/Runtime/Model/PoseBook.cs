using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>Uma pose ou animação do Forge: como se monta o corpo em cada momento, de 0 a 1.</summary>
    internal sealed class PoseRecipe {
        public readonly string name, left, right;
        public readonly bool moves;
        public readonly float seconds;
        /// <summary>Segura um selo; e o mesmo selo com as outras do grupo.</summary>
        public bool seal, shares;
        /// <summary>O objeto da pose, em que mão, e quanto ele inclina.</summary>
        public PoseItem item;
        public bool itemLeft;
        public Vector3 tilt;
        public readonly Action<PoseSculptor, float> shape;

        public PoseRecipe(string name, string left, string right, Action<PoseSculptor, float> shape, float seconds = 0f) {
            this.name = name;
            this.left = left;
            this.right = right;
            this.shape = shape;
            moves = seconds > 0f;
            this.seconds = moves ? seconds : 4f;
        }

        public PoseRecipe With(PoseItem what, Vector3 lean, bool left = false) {
            (item, tilt, itemLeft) = (what, lean, left);
            return this;
        }
    }

    /// <summary>As poses e animações próprias do Forge. L é o lado esquerdo do avatar e R o direito.</summary>
    internal static partial class PoseBook {
        private const int L = -1, R = 1;
        private static readonly Vector3 Ahead = Vector3.forward, Down = Vector3.down;

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static float Wave(float t, float shift = 0f) => Mathf.Sin((t + shift) * 2f * Mathf.PI);

        // Peças que várias poses usam ---------------------------------------------------

        /// <summary>Braço solto ao lado do corpo.</summary>
        private static void Hang(PoseSculptor s, int side, float breath, float ahead = 0f) =>
            s.ArmTo(side, V(0.3f + 0.012f * breath, -1f, -0.04f + ahead), V(0.13f, -1f, 0.2f + ahead), V(-1f, 0f, -0.15f));

        /// <summary>A receita dá o jeito do braço; a cintura de verdade é a deste avatar.</summary>
        private static void OnHip(PoseSculptor s, int side, float breath = 0f) {
            s.Reach(side, s.NearHips(side, s.Wide * 1.6f, s.Leg * 0.2f, -s.Deep * 0.25f), V(1f, 0.05f, -0.6f), V(-0.5f, -0.45f, 0.75f), V(-0.85f, -0.1f, -0.5f), 3f + breath);
            s.TouchWaist(side);
        }

        private static void Plant(PoseSculptor s, float apart = 0.03f) {
            s.Foot(L, V(apart, 0f, 0f), 8f);
            s.Foot(R, V(apart, 0f, 0f), 8f);
        }

        /// <summary>Peso numa perna só, com a outra solta à frente.</summary>
        private static void Lean(PoseSculptor s, float b, int free, float amount = 1f) {
            s.Hips(V(-free * 0.045f * amount, -0.02f + 0.003f * b, 0f), V(0f, free * 4f * amount, free * 4f * amount));
            s.Torso(V(-2f - b, -free * 5f * amount, -free * 7f * amount));
            s.Foot(-free, V(-0.01f, 0f, 0f), 6f);
            s.Foot(free, V(0.05f, 0f, 0.1f * amount), 20f);
        }

        // Poses ---------------------------------------------------------------------------

        private static void Relaxed(PoseSculptor s, float t) {
            var b = Wave(t);
            Lean(s, b, R, 1.35f);
            s.Head(V(1f, 8f, 7f));
            Hang(s, L, b, -0.12f);
            s.ArmTo(R, V(0.38f + 0.012f * b, -1f, -0.1f), V(0.05f, -1f, 0.42f), V(-1f, 0f, -0.15f));
        }

        private static void HandOnHip(PoseSculptor s, float t) {
            var b = Wave(t);
            Lean(s, b, L, 1.3f);
            s.Head(V(0f, -6f, -6f));
            OnHip(s, R, b);
            Hang(s, L, b);
        }

        private static void Hero(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.025f, 0f), V(-3f, 0f, 0f));
            s.Torso(V(-7f - b, 0f, 0f));
            s.Head(V(4f, 0f, 0f));
            s.Foot(L, V(0.13f, 0f, 0f), 18f);
            s.Foot(R, V(0.13f, 0f, 0f), 18f);
            OnHip(s, L, b);
            OnHip(s, R, b);
        }

        private static void Crossed(PoseSculptor s, float t) {
            var b = Wave(t);
            Lean(s, b, R, 1.1f);
            s.Head(V(-3f, 8f, 7f));
            var up = 0.02f * b * s.Wide;
            s.Reach(L, s.NearChest(L, -s.Wide * 0.55f, -s.Arm * 0.34f + up, s.Deep * 1.0f), V(0.75f, -0.65f, 0.1f), V(-1f, 0.12f, -0.15f), V(0f, 0f, -1f));
            s.Reach(R, s.NearChest(R, -s.Wide * 0.5f, -s.Arm * 0.26f + up, s.Deep * 1.4f), V(0.75f, -0.65f, 0.1f), V(-1f, 0.35f, -0.45f), V(-0.2f, 0f, -1f));
        }

        private static void Peace(PoseSculptor s, float t) {
            var b = Wave(t);
            Lean(s, b, L, 1.2f);
            s.Head(V(-2f, -5f, -11f));
            s.Reach(R, s.NearHead(R, s.Skull * 3f, s.Eyes.y * 0.1f + 0.01f * b * s.Arm, Mathf.Max(s.Eyes.z, s.Deep) * 0.9f), V(0.9f, -0.7f, -0.1f), V(-0.1f, 1f, 0.08f), Ahead, 8f);
            OnHip(s, L, b);
        }

        private static void Think(PoseSculptor s, float t) {
            var b = Wave(t);
            Lean(s, b, R, 1.1f);
            s.Head(V(-3f, 10f, -10f));
            // A mão fica ao lado do queixo, para o rosto aparecer inteiro.
            s.Reach(R, s.NearHead(R, s.Cheek * 0.75f, s.Chin - s.Hand * 0.75f, s.Snout * 0.8f), V(0.6f, -1f, 0.2f), V(-0.3f, 1f, 0.05f), V(-0.75f, 0f, -0.7f), 3f);
            var elbow = s.At(Bone.RightLowerArm);
            s.Reach(L, elbow + V(-0.12f * s.Arm, -0.08f * s.Arm, 0.1f * s.Arm), V(0.7f, -0.7f, 0.1f), V(-1f, 0.05f, 0.1f), V(0f, 1f, -0.4f));
        }

        private static void Runway(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0.05f, -0.035f + 0.002f * b, 0f), V(0f, 10f, -5f));
            s.Torso(V(-5f - b, -12f, 8f));
            s.Head(V(2f, -8f, -4f));
            s.Foot(R, V(0.01f, 0f, -0.1f), 24f);
            s.Foot(L, V(-0.11f, 0.02f, 0.18f), 4f, 10f);
            OnHip(s, R, b);
            s.ArmTo(L, V(0.4f, -1f, -0.35f), V(0.25f, -1f, -0.05f), V(-1f, 0f, -0.3f), 0f, V(0.5f, -0.8f, 0.1f));
        }

        private static void PointAt(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(-0.03f, -0.04f, 0f), V(0f, 10f, 4f));
            s.Torso(V(-4f - b, 12f, -9f));
            s.Head(V(-2f, -8f, 9f));
            s.Foot(L, V(0f, 0f, 0f), 10f);
            s.Foot(R, V(0.12f, 0f, 0.05f), 32f);
            // Para o lado e um pouco para a frente: de frente para a câmera o braço sumiria.
            s.ArmTo(R, V(1f, 0.28f, 0.35f), V(1f, 0.42f + 0.012f * b, 0.35f), V(0f, -1f, 0.2f), 12f);
            OnHip(s, L, b);
        }

        private static void Heart(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.02f, 0f), V(0f, 0f, 3f));
            s.Torso(V(-4f - b, 0f, -4f));
            s.Head(V(0f, 0f, 6f));
            Plant(s, 0f);
            // Os braços fazem o coração: cotovelos abertos, pontas dos dedos juntas acima da testa.
            foreach (var side in Sides)
                s.Reach(side, s.NearHead(side, s.Hand * 0.55f, s.Eyes.y + s.Skull * 1.5f + s.Hand * 0.5f + 0.01f * b * s.Arm, s.Snout), V(1f, 0.5f, 0.1f), V(-0.75f, -0.75f, 0.05f), V(0f, -0.4f, -1f), 18f);
        }

        private static void Victory(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.03f, 0f), V(-3f, 0f, 0f));
            s.Torso(V(-9f, 0f, 0f));
            s.Head(V(-4f, 0f, 0f));
            s.Foot(L, V(0.12f, 0f, 0f), 16f);
            s.Foot(R, V(0.12f, 0f, 0f), 16f);
            foreach (var side in new[] { L, R }) s.ArmTo(side, V(1f, 0.45f + 0.02f * b, 0.1f), V(0.25f, 1f, 0.12f), V(-0.35f, 0f, 1f), 12f);
        }

        private static void Leap(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, 0.36f + 0.015f * b, 0f), V(-4f, 0f, 3f));
            s.Torso(V(-7f, 0f, -4f));
            s.Head(V(-3f, 0f, 5f));
            s.Foot(L, V(0.06f, 0.72f, -0.3f), 6f, 62f, 14f);
            s.Foot(R, V(0.05f, 0.42f, 0.02f), 6f, 34f);
            s.ArmTo(L, V(0.7f, 1f, 0.05f), V(0.4f, 1f, 0.1f), V(0f, 0f, 1f), 16f);
            s.ArmTo(R, V(1f, 0.35f, 0.05f), V(0.9f, 0.75f, 0.2f), V(0f, -0.3f, 1f), 8f);
        }

        private static void Crouch(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.62f + 0.004f * b, -0.1f), V(14f, 0f, 0f));
            s.Torso(V(8f - b, 0f, 0f));
            s.Head(V(-20f, 0f, 6f));
            s.Foot(L, V(0.05f, 0f, 0.06f), 22f, 0f, 26f);
            s.Foot(R, V(0.05f, 0.07f, -0.06f), 18f, 24f, 24f);
            foreach (var side in new[] { L, R }) {
                var knee = s.At(side < 0 ? Bone.LeftLowerLeg : Bone.RightLowerLeg);
                s.Reach(side, knee + V(-side * 0.05f, 0.1f, 0.12f) * s.Leg, V(0.8f, -0.4f, -0.3f), V(-0.45f, -0.35f, 0.8f), V(-0.2f, -1f, 0f));
                s.Touch(side, PoseSculptor.OnLegs);
            }
        }

        private static void Seated(PoseSculptor s, float t) {
            var b = Wave(t);
            // As coxas e os calcanhares descansam no chão, seja o corpo fino ou grosso.
            var down = -(s.Rest(Bone.LeftUpperLeg).y - s.Thigh * 1.05f) / s.Leg;
            // De três quartos: de frente os pés tapariam o corpo.
            s.Facing = 34f;
            s.Hips(V(0f, down, -0.2f), V(-16f, 0f, 0f));
            s.Torso(V(8f - b, -8f, 0f));
            s.Head(V(2f, -24f, 8f));
            s.Foot(L, V(0.06f, 0.05f, 0.66f), 10f, -34f, 8f, 4f);
            s.Foot(R, V(0.02f, 0f, 0.26f), 6f, 0f, 4f, 1.5f);
            foreach (var side in new[] { L, R }) {
                var at = s.NearHips(side, s.Wide * 1.5f, 0f, 0f);
                at.y = s.Arm * 0.2f;
                at.z = s.At(Bone.Hips).z - s.Leg * 0.3f;
                if (side > 0) {
                    s.Reach(side, s.At(Bone.RightLowerLeg) + V(0f, 0.12f, 0.02f) * s.Leg, V(1f, -0.2f, -0.3f), V(-0.5f, -0.3f, 0.8f), V(0f, -1f, 0f), 2f);
                    s.Touch(side, PoseSculptor.OnLegs);
                } else s.Reach(side, at, V(0.5f, 0f, -1f), V(0.45f, -0.25f, -0.9f), Down, 4f);
            }
        }

        private static void Kneel(PoseSculptor s, float t) {
            var b = Wave(t);
            var thigh = Vector3.Distance(s.Rest(Bone.LeftUpperLeg), s.Rest(Bone.LeftLowerLeg));
            var foot = s.Rest(Bone.LeftFoot).y;
            var down = -(s.Rest(Bone.LeftUpperLeg).y - thigh * 0.82f - s.Leg * 0.08f) / s.Leg;
            s.Hips(V(0f, down, -0.1f), V(0f, 0f, 0f));
            s.Torso(V(-3f - b, 0f, 0f));
            s.Head(V(2f, 0f, -7f));
            foreach (var side in new[] { L, R }) {
                s.Foot(side, V(0.05f, (s.Leg * 0.07f - foot) / s.Leg, -0.3f), -4f, 84f, 10f);
                var knee = s.At(side < 0 ? Bone.LeftLowerLeg : Bone.RightLowerLeg);
                s.Reach(side, Vector3.Lerp(s.At(Bone.Hips) + V(side * s.Wide * 0.7f, 0f, 0f), knee, 0.65f) + V(0f, 0.11f * s.Leg, 0.05f * s.Leg), V(0.9f, -0.2f, -0.4f), V(-0.35f, -0.45f, 0.8f), V(0f, -1f, -0.4f));
                s.Touch(side, PoseSculptor.OnLegs);
            }
        }

        private static void LookBack(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Facing = 152f;
            s.Hips(V(0.05f, -0.03f, 0f), V(0f, -8f, -7f));
            s.Torso(V(-7f - b, -30f, 10f));
            s.Head(V(4f, -58f, -6f));
            s.Foot(R, V(0f, 0f, 0f), 8f);
            s.Foot(L, V(0.02f, 0.07f, -0.12f), 6f, 34f);
            s.ArmTo(L, V(0.35f, -1f, -0.35f), V(0.2f, -1f, 0.05f), V(-1f, 0f, -0.2f));
            OnHip(s, R, b);
        }

        private static void Guard(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.12f + 0.008f * b, 0f), V(6f, 26f, 0f));
            s.Torso(V(9f, 10f, 0f));
            s.Head(V(0f, -30f, 0f));
            s.Foot(L, V(0.12f, 0f, 0.2f), 6f);
            s.Foot(R, V(0.14f, 0.03f, -0.2f), 40f, 12f);
            s.Reach(L, s.NearChest(L, s.Wide * 1.35f, -s.Arm * 0.02f, s.Deep + s.Arm * 0.52f), V(0.7f, -1f, 0f), V(-0.1f, 0.85f, 0.45f), V(-0.8f, 0f, -0.5f), 6f);
            s.Reach(R, s.NearChest(R, s.Wide * 1.5f, -s.Arm * 0.12f, s.Deep + s.Arm * 0.12f), V(0.8f, -1f, -0.1f), V(-0.25f, 0.9f, 0.35f), V(-0.8f, 0f, -0.5f), 6f);
        }

        private static void Shy(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0f, -0.05f, -0.01f), V(4f, 8f, 3f));
            s.Torso(V(6f - b, -4f, -4f));
            s.Head(V(7f, -8f, 13f));
            s.Foot(L, V(0.01f, 0f, 0f), -16f);
            s.Foot(R, V(0.01f, 0f, 0.03f), -20f);
            // As mãos juntas na altura do peito, com os dedos se tocando.
            foreach (var side in Sides)
                s.Reach(side, s.NearChest(side, s.Wide * 0.3f, -s.Arm * 0.3f, s.Deep * 1.45f), V(0.9f, -0.8f, -0.1f), V(-0.55f, 0.8f, 0.15f), V(-0.8f, 0f, -0.5f), 9f);
        }

        private static void Nape(PoseSculptor s, float t) {
            var b = Wave(t);
            Lean(s, b, L, 1.2f);
            s.Head(V(-3f, 4f, -4f));
            foreach (var side in new[] { L, R }) {
                s.Reach(side, s.NearHead(side, s.Skull * 0.55f, s.Skull * 0.35f, -s.Skull * 0.75f), V(1f, 0.35f, 0.25f), V(-1f, 0.2f, -0.2f), V(0f, 0f, 1f), 14f + b);
                s.Touch(side, PoseSculptor.OnHead);
            }
        }

        private static void Welcome(PoseSculptor s, float t) {
            var b = Wave(t);
            Lean(s, b, R, 0.7f);
            s.Head(V(0f, 0f, 6f));
            foreach (var side in new[] { L, R }) s.ArmTo(side, V(0.8f, -0.85f, 0.25f), V(1f, 0.05f + 0.02f * b, 0.6f), V(0f, 1f, 0.35f), 4f);
        }

        // Animações -----------------------------------------------------------------------

        private static void Greet(PoseSculptor s, float t) {
            float b = Wave(t), w = Wave(t * 2f);
            Lean(s, b, L);
            s.Head(V(-1f, -4f, -7f + b));
            Hang(s, L, b);
            s.ArmTo(R, V(1f, 0.12f, 0.25f), V(0.15f + 0.42f * w, 1f, 0.2f), V(0f, 0f, 1f), 8f, V(0.1f + 0.6f * Wave(t * 2f, -0.06f), 1f, 0.12f));
        }

        private static void Sway(PoseSculptor s, float t) {
            float w = Wave(t), late = Wave(t, -0.07f);
            s.Hips(V(0.06f * w, -0.03f - 0.012f * Mathf.Abs(w), 0f), V(0f, 5f * w, -5f * w));
            s.Torso(V(-2f, -6f * late, 8f * late));
            s.Head(V(0f, 5f * w, -7f * late));
            s.Foot(L, V(0.04f, 0f, 0.02f), 12f);
            s.Foot(R, V(0.04f, 0f, 0.02f), 12f);
            Hang(s, L, 4f * late, 0.1f * late);
            Hang(s, R, -4f * late, -0.1f * late);
        }

        private static void Dance(PoseSculptor s, float t) {
            // Dois tempos por lado: o quadril vai, o joelho dobra e os braços trocam.
            float w = Wave(t), bounce = Mathf.Abs(Wave(t)), late = Wave(t, -0.06f);
            s.Hips(V(0.075f * w, -0.1f + 0.055f * bounce, 0f), V(3f, 9f * w, -6f * w));
            s.Torso(V(2f - 4f * bounce, -14f * late, 10f * late));
            s.Head(V(-2f + 5f * bounce, 8f * w, -6f * late));
            s.Foot(L, V(0.07f, 0.09f * Mathf.Max(0f, w), 0.02f), 14f, 26f * Mathf.Max(0f, w));
            s.Foot(R, V(0.07f, 0.09f * Mathf.Max(0f, -w), 0.02f), 14f, 26f * Mathf.Max(0f, -w));
            foreach (var side in new[] { L, R }) {
                var v = side * late;
                s.ArmTo(side, V(0.75f, -0.45f + 0.3f * v, 0.25f + 0.3f * v), V(0.05f + 0.1f * v, 0.55f + 0.5f * v, 1f), V(-0.8f, 0f, 0.4f), 5f + 5f * v);
            }
        }

        private static void Cheer(PoseSculptor s, float t) {
            // Agacha até 0,3, voa até 0,75 e amortece.
            var air = t > 0.3f && t < 0.75f ? Mathf.Sin((t - 0.3f) / 0.45f * Mathf.PI) : 0f;
            var bend = t <= 0.3f ? Mathf.Sin(t / 0.3f * Mathf.PI) : t >= 0.75f ? Mathf.Sin((t - 0.75f) / 0.25f * Mathf.PI) * 0.7f : 0f;
            var open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.42f, t)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, t)));
            s.Hips(V(0f, -0.03f - 0.17f * bend + 0.3f * air, -0.05f * bend), V(10f * bend - 4f * air, 0f, 0f));
            s.Torso(V(8f * bend - 8f * air, 0f, 0f));
            s.Head(V(-8f * bend - 4f * air, 0f, 0f));
            s.Foot(L, V(0.06f, 0.3f * air + 0.1f * air, -0.12f * air), 10f, 45f * air, 12f);
            s.Foot(R, V(0.06f, 0.3f * air + 0.1f * air, -0.12f * air), 10f, 45f * air, 12f);
            foreach (var side in new[] { L, R }) {
                var up = Vector3.Slerp(V(0.5f, -1f, -0.25f).normalized, V(0.75f, 1f, 0.1f).normalized, open);
                var fore = Vector3.Slerp(V(0.2f, -0.6f, 0.75f).normalized, V(0.3f, 1f, 0.15f).normalized, open);
                s.ArmTo(side, up, fore, V(-0.4f, 0f, 1f), 14f * open);
            }
        }

        private static void Strut(PoseSculptor s, float t) {
            float w = Wave(t), twice = Wave(t * 2f, 0.12f);
            s.Hips(V(0.03f * w, -0.035f + 0.012f * twice, 0f), V(1f, 9f * Wave(t, 0.25f), -5f * w));
            s.Torso(V(-3f, -14f * Wave(t, 0.25f), 6f * w));
            s.Head(V(1f, 5f * Wave(t, 0.25f), -2f * w));
            foreach (var side in new[] { L, R }) {
                // Meio ciclo no chão, vindo para trás; meio ciclo no ar, indo para a frente.
                var p = Mathf.Repeat(t + (side < 0 ? 0f : 0.5f), 1f);
                float z, y = 0f, tip;
                if (p < 0.55f) {
                    z = Mathf.Lerp(0.24f, -0.24f, p / 0.55f);
                    tip = Mathf.Lerp(-14f, 0f, p / 0.12f) + 26f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.55f, p));
                    y = 0.05f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.55f, p));
                } else {
                    var k = (p - 0.55f) / 0.45f;
                    z = Mathf.Lerp(-0.24f, 0.24f, Mathf.SmoothStep(0f, 1f, k));
                    y = 0.05f * (1f - k) + 0.13f * Mathf.Sin(k * Mathf.PI);
                    tip = Mathf.Lerp(26f, -14f, k);
                }
                s.Foot(side, V(-0.035f, y, z), 5f, tip);
                var swing = -Mathf.Cos((p - 0.02f) * 2f * Mathf.PI);
                s.ArmTo(side, V(0.3f, -1f, 0.42f * swing), V(0.12f, -1f, 0.35f + 0.5f * swing), V(-1f, 0f, -0.1f));
            }
        }

        private static void Stretch(PoseSculptor s, float t) {
            float w = Wave(t), b = Mathf.Cos(t * 4f * Mathf.PI);
            s.Hips(V(0.04f * w, -0.02f, 0f), V(0f, 0f, 3f * w));
            s.Torso(V(-6f + b, 0f, 16f * w));
            s.Head(V(-3f, 0f, 6f * w));
            s.Foot(L, V(0.07f, 0f, 0f), 10f);
            s.Foot(R, V(0.07f, 0f, 0f), 10f);
            foreach (var side in new[] { L, R }) s.ArmTo(side, V(0.42f, 1f, 0.02f), V(-0.22f, 1f, 0.08f), V(0f, 0.2f, 1f), 18f);
        }

        private static void Ripple(PoseSculptor s, float t) {
            float w = Wave(t);
            s.Hips(V(0.04f * w, -0.05f, 0f), V(0f, 0f, -3f * w));
            s.Torso(V(-3f, 0f, 7f * Wave(t, -0.08f)));
            s.Head(V(0f, 12f * w, 5f * w));
            s.Foot(L, V(0.08f, 0f, 0f), 14f);
            s.Foot(R, V(0.08f, 0f, 0f), 14f);
            foreach (var side in new[] { L, R }) {
                // A onda entra por uma mão e sai pela outra.
                float A(float at) => Wave(t, -at * 0.13f * side);
                s.ArmTo(side, V(1f, 0.1f + 0.35f * A(1f), 0.12f), V(1f, 0.1f + 0.55f * A(2f), 0.2f), V(0f, -1f, 0.1f), 5f * A(0.5f), V(1f, 0.7f * A(3f), 0.12f));
            }
        }

        /// <summary>As estantes de poses, na ordem em que aparecem.</summary>
        public static readonly (string name, PoseRecipe[] poses)[] Shelves = {
            ("Em pé", new[] {
                new PoseRecipe("Relaxado", "Relaxada", "Relaxada", Relaxed),
                new PoseRecipe("Mão na cintura", "Relaxada", "Reta", HandOnHip),
                new PoseRecipe("Confiante", "Reta", "Reta", Hero),
                new PoseRecipe("Braços cruzados", "Reta", "Relaxada", Crossed),
                new PoseRecipe("Pensando", "Relaxada", "Relaxada", Think),
                new PoseRecipe("Passarela", "Relaxada", "Reta", Runway),
                new PoseRecipe("De costas", "Relaxada", "Reta", LookBack),
                new PoseRecipe("Mãos na nuca", "Reta", "Reta", Nape),
                new PoseRecipe("Boas-vindas", "Aberta", "Aberta", Welcome),
                new PoseRecipe("Reverência", "Aberta", "Reta", Bow)
            }),
            ("Atitude", new[] {
                new PoseRecipe("Curva", "Reta", "Relaxada", Curve),
                new PoseRecipe("Arma de dedo", "Reta", "Arma", FingerGun),
                new PoseRecipe("Apontar", "Reta", "Apontar", PointAt),
                new PoseRecipe("Rock", "Reta", "Rock", Horns),
                new PoseRecipe("Silêncio", "Reta", "Apontar", Hush),
                new PoseRecipe("Continência", "Relaxada", "Reta", Salute),
                new PoseRecipe("Garras", "Garra", "Garra", Claws),
                new PoseRecipe("Mão para você", "Relaxada", "Aberta", Offer),
                new PoseRecipe("Vitória", "Punho", "Punho", Victory)
            }),
            ("Fofas", new[] {
                new PoseRecipe("Paz e amor", "Reta", "Paz", Peace),
                new PoseRecipe("Paz no olho", "Reta", "Paz", PeaceEye),
                new PoseRecipe("Coração", "Coração", "Coração", Heart),
                new PoseRecipe("Gatinho", "Punho", "Punho", Kitty),
                new PoseRecipe("Mãos no rosto", "Reta", "Reta", Cheeks),
                new PoseRecipe("Mãos para trás", "Relaxada", "Relaxada", Behind_),
                new PoseRecipe("Com vergonha", "Relaxada", "Relaxada", Shy),
                new PoseRecipe("Cortesia", "Relaxada", "Relaxada", Curtsy)
            }),
            ("No chão", new[] {
                new PoseRecipe("Agachado", "Relaxada", "Relaxada", Crouch),
                new PoseRecipe("Sentado no chão", "Aberta", "Relaxada", Seated),
                new PoseRecipe("Pernas cruzadas", "Relaxada", "Relaxada", Crossed_),
                new PoseRecipe("Abraçando os joelhos", "Relaxada", "Relaxada", HugKnees),
                new PoseRecipe("Ajoelhado", "Reta", "Reta", Kneel),
                new PoseRecipe("Um joelho", "Relaxada", "Reta", OneKnee),
                new PoseRecipe("De bruços", "Relaxada", "Relaxada", Belly),
                new PoseRecipe("Deitado de lado", "Relaxada", "Relaxada", Lounge)
            }),
            ("Ação", new[] {
                new PoseRecipe("Em guarda", "Punho", "Punho", Guard),
                new PoseRecipe("Soco", "Punho", "Punho", Punch),
                new PoseRecipe("Chute alto", "Punho", "Punho", Kick),
                new PoseRecipe("Queda do herói", "Aberta", "Punho", Landing),
                new PoseRecipe("Voando", "Punho", "Punho", Fly),
                new PoseRecipe("Correndo", "Punho", "Punho", Dash),
                new PoseRecipe("Salto", "Aberta", "Aberta", Leap),
                new PoseRecipe("Vitória no ar", "Punho", "Punho", StarJump)
            }),
            ("Cena", SceneAlone),
            ("Animações", new[] {
                new PoseRecipe("Acenar", "Relaxada", "Aberta", Greet, 1.8f),
                new PoseRecipe("Balançar", "Relaxada", "Relaxada", Sway, 3.6f),
                new PoseRecipe("Dançar", "Relaxada", "Relaxada", Dance, 1.1f),
                new PoseRecipe("Curtir o som", "Punho", "Punho", Bounce, 1.2f),
                new PoseRecipe("Aplaudir", "Reta", "Reta", Clap, 1.1f),
                new PoseRecipe("Comemorar", "Punho", "Punho", Cheer, 1.1f),
                new PoseRecipe("Andar no lugar", "Relaxada", "Relaxada", Strut, 1.15f),
                new PoseRecipe("Alongar", "Reta", "Reta", Stretch, 5f),
                new PoseRecipe("Onda", "Reta", "Reta", Ripple, 2.2f)
            })
        };

        public static readonly PoseRecipe[] All = Array.ConvertAll(Shelves, s => s.poses).SelectMany(p => p).ToArray();
    }
}
