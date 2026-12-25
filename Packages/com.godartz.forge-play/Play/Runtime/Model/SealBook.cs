using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// As poses com o selo na mão. Cada receita põe o selo num lugar e leva as mãos até a borda dele,
    /// com a pegada medida na pele do avatar: por isso a mão encosta e não atravessa.
    /// </summary>
    internal static partial class PoseBook {
        internal const string SealHand = "@selo";
        private const float None = float.NaN;

        private static PoseRecipe Sealed(string name, string left, string right, Action<PoseSculptor, float> shape, float seconds = 0f, bool shares = false) =>
            new PoseRecipe(name, left, right, shape, seconds) { seal = true, shares = shares };

        private static Vector3 Neck(PoseSculptor s) => (s.At(Bone.LeftUpperArm) + s.At(Bone.RightUpperArm)) * 0.5f;
        /// <summary>O alto do selo fica abaixo do queixo, medido em pé: a respiração não o balança.</summary>
        private static float UnderChin(PoseSculptor s) => s.Rest(Bone.Head).y + s.Chin - s.Eye * 0.035f;
        private static float InFront(PoseSculptor s) => s.Bust + s.Hand * 0.42f + s.Size.z;
        /// <summary>Quanto do meio do selo a mão fica, sem que as duas se encontrem.</summary>
        private static float Corner(PoseSculptor s) => Mathf.Min(s.Size.x * 0.5f - s.Hand * 0.5f, s.Wide * 1.35f);
        private static readonly Vector3 ElbowDown = new Vector3(0.55f, -1f, -0.15f);

        /// <summary>Com as duas mãos na frente do peito. O selo estreito fica numa só, e a outra vai à cintura.</summary>
        private static void AtChest(PoseSculptor s, float yaw = 0f, float side = 0f, bool tight = false) {
            var neck = Neck(s);
            var at = new Vector3(neck.x + side, UnderChin(s) - s.Size.y * 0.5f, neck.z + InFront(s));
            // O selo alto leva as mãos para baixo: um pouco mais longe, os pulsos não entortam.
            at.z += Mathf.Max(0f, s.Size.y - s.Eye * 0.24f) * 0.3f;
            var x = Corner(s);
            if (x > s.Hand * 0.42f) s.Grab(at, Quaternion.Euler(-5f, yaw, 0f), -x, x, ElbowDown);
            else {
                // Encostada em alguém não há lugar para o cotovelo.
                if (tight) Hang(s, L, 0f, 0.12f);
                else OnHip(s, L);
                s.Grab(at + V(s.Wide * 0.5f, 0f, 0f), Quaternion.Euler(-5f, yaw, 0f), None, 0f, ElbowDown);
            }
        }

        private static readonly PoseRecipe HoldSeal = Sealed("Segurar o selo", SealHand, SealHand, (s, t) => {
            var b = Wave(t);
            Lean(s, b, R, 0.8f);
            s.Head(V(1f, 5f, 5f));
            AtChest(s);
        });

        private static readonly PoseRecipe RaiseSeal = Sealed("Selo no alto", SealHand, SealHand, Raise);
        /// <summary>Entre outras duas: o selo largo não pode chegar às orelhas delas.</summary>
        private static readonly PoseRecipe RaiseBetween = Sealed("Selo no alto", SealHand, SealHand, (s, t) => {
            s.Limit(0.1f, 0.6f, 0.34f);
            Raise(s, t);
        });

        private static void Raise(PoseSculptor s, float t) {
            var b = Wave(t);
            s.Hips(V(0.03f, -0.03f, 0f), V(-2f, 0f, -3f));
            s.Torso(V(-4f - b, 0f, 5f));
            s.Head(V(-5f, 0f, -5f));
            s.Foot(L, V(0.06f, 0f, 0.05f), 14f);
            s.Foot(R, V(0.05f, 0f, 0f), 12f);
            var neck = Neck(s);
            var low = neck.y + s.Arm * 0.84f + s.Grip(R, s.Size.z).edge;
            var clears = low > s.At(Bone.Head).y + s.Ears + s.Eye * 0.02f;
            var x = Mathf.Max(Corner(s), 0f);
            var at = new Vector3(neck.x, low + s.Size.y * 0.5f + 0.003f * b, neck.z + (clears ? s.Arm * 0.12f : s.Snout + s.Hand * 0.3f));
            if (x > s.Hand * 0.42f) s.Grab(at, Quaternion.Euler(5f, 0f, 2f * b), -x, x, V(1f, -0.3f, 0.1f));
            else {
                OnHip(s, L);
                s.Grab(at + V(s.Wide * 0.8f, 0f, 0f), Quaternion.Euler(5f, 0f, 2f * b), None, 0f, V(1f, -0.3f, 0.1f));
            }
        }

        /// <summary>Ao lado do rosto, numa mão só, com o selo todo para fora dele.</summary>
        private static void Beside(PoseSculptor s, float lift = 0f, float ahead = 0f, float yaw = -6f) {
            var head = s.At(Bone.Head);
            var side = head.x + s.Mane + s.Size.x * 0.5f + s.Eye * 0.025f;
            s.Grab(new Vector3(side, head.y + s.Eyes.y - s.Eye * 0.02f + lift, Neck(s).z + s.Hand * 1.1f + ahead), Quaternion.Euler(0f, yaw, -4f), None, -Mathf.Max(0f, s.Size.x * 0.5f - s.Hand * 0.6f), V(0.8f, -1f, 0f));
        }

        private static readonly PoseRecipe ShowSeal = Sealed("Mostrar o selo", "Reta", SealHand, (s, t) => {
            var b = Wave(t);
            Lean(s, b, L, 1.2f);
            s.Head(V(-1f, 4f, 7f));
            Beside(s);
            OnHip(s, L, b);
        });

        private static readonly PoseRecipe PointSeal = Sealed("Apontar para o selo", SealHand, "Apontar", (s, t) => {
            var b = Wave(t);
            Lean(s, b, R, 1f);
            s.Head(V(1f, -4f, -6f));
            var neck = Neck(s);
            // Largo demais, o braço não alcança o meio dele e o selo viria para dentro do rosto.
            s.Limit(0.05f, 0.56f, 0.32f);
            var grip = Mathf.Min(s.Size.x * 0.22f, s.Wide * 0.7f);
            s.Grab(new Vector3(neck.x - s.Size.x * 0.5f + s.Wide * 0.1f, UnderChin(s) - s.Size.y * 0.5f, neck.z + InFront(s) + s.Hand * 0.15f), Quaternion.Euler(-4f, 6f, 0f), -grip, None, ElbowDown);
            // O dedo para ao lado da borda: em cima, taparia o que está escrito.
            var tip = s.SealAt + s.SealTurn * V(s.Size.x * 0.5f + s.Eye * (0.022f + 0.006f * Wave(t * 2f)), 0f, 0f);
            s.Touch(R, tip, V(-1f, 0.12f, -0.1f), V(0f, -0.4f, -1f), V(0.9f, -0.8f, 0.1f));
        });

        private static readonly PoseRecipe RestSeal = Sealed("Apoiar no selo", "Reta", "Reta", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0.05f, -0.025f, 0f), V(0f, 0f, -4f));
            s.Torso(V(-3f - b, -4f, 5f));
            s.Head(V(-1f, 6f, 6f));
            s.Foot(R, V(0f, 0f, 0f), 8f);
            s.Foot(L, V(0.03f, 0f, 0.1f), 22f);
            var arm = s.Rest(Bone.RightUpperArm);
            var top = new Vector3(arm.x + s.Arm * 0.6f, arm.y - s.Arm * 0.66f, arm.z + s.Arm * 0.12f);
            s.Stand(top.y);
            s.Put(new Vector3(top.x + s.Size.x * 0.5f - s.Hand * 0.55f, top.y - s.Size.y * 0.5f, top.z), Quaternion.identity);
            s.Lay(R, top, V(1f, -0.3f, -0.6f));
            OnHip(s, L, b);
        });

        /// <summary>O corpo encosta de lado na borda do selo, de pé no chão.</summary>
        private static readonly PoseRecipe LeanSeal = Sealed("Encostar no selo", "Reta", "Relaxada", (s, t) => {
            s.Hips(V(0.08f, -0.035f, 0f), V(0f, 0f, -8f));
            s.Torso(V(-2f, 0f, -4f));
            s.Head(V(-2f, 0f, 11f));
            s.Foot(R, V(-0.1f, 0f, 0f), 8f);
            s.Foot(L, V(-0.24f, 0.03f, 0.16f), 2f, 16f);
            Loose(s, R, PoseTwist.Back);
            OnHip(s, L);
            Vector3 shoulder = s.At(Bone.RightUpperArm), elbow = s.At(Bone.RightLowerArm);
            s.Stand(s.Rest(Bone.RightUpperArm).y - s.Eye * 0.02f);
            s.Put(new Vector3(Mathf.Max(shoulder.x + s.ArmThick, elbow.x + s.ArmThick * 0.5f) + s.Eye * 0.008f + s.Size.x * 0.5f, s.Legs + s.Size.y * 0.5f, elbow.z), Quaternion.identity);
        });

        private static readonly PoseRecipe BalanceSeal = Sealed("Equilibrar no dedo", "Reta", "Apontar", (s, t) => {
            float b = Wave(t), c = Wave(t * 2f, 0.1f);
            Lean(s, b, L, 1f);
            s.Torso(V(0f, 0f, 1.5f * b));
            s.Head(V(-5f, 14f, -4f));
            OnHip(s, L);
            var arm = s.At(Bone.RightUpperArm);
            var x = Mathf.Min(s.At(Bone.Head).x + s.Mane + s.Size.x * 0.5f + s.Eye * 0.02f, arm.x + s.Arm * 0.62f);
            s.Touch(R, new Vector3(x + s.Eye * 0.008f * b, arm.y + s.Arm * 0.5f + s.Eye * 0.006f * c, arm.z + s.Arm * 0.55f), V(0.05f, 1f, 0f), Ahead, V(0.9f, -1f, 0f));
            var turn = Quaternion.Euler(0f, 6f * b, 5f * c);
            s.Put(s.TipNow(R) + turn * V(0f, s.Size.y * 0.5f + s.Eye * 0.005f, 0f) + Vector3.up * (Mathf.Abs(Mathf.Sin(5f * c * Mathf.Deg2Rad)) * s.Hand * 0.08f), turn);
            s.Carry(R);
        }, 3f);

        private static readonly PoseRecipe TossSeal = Sealed("Jogar para o alto", "Reta", SealHand, (s, t) => {
            const float go = 0.2f, back = 0.86f;
            var fly = Mathf.Clamp01((t - go) / (back - go));
            // A mão pega impulso antes e cede um pouco na volta.
            var dip = t < go ? Mathf.Sin(t / go * Mathf.PI) : t > back ? 0.6f * Mathf.Sin((t - back) / (1f - back) * Mathf.PI) : 0f;
            s.Hips(V(-0.03f, -0.03f - 0.02f * dip, 0f), V(0f, 4f, 3f));
            s.Torso(V(-3f, 4f, -4f));
            s.Head(V(-3f - 14f * Mathf.Sin(fly * Mathf.PI), 10f, 0f));
            s.Foot(L, V(0.05f, 0f, 0f), 10f);
            s.Foot(R, V(0.06f, 0f, 0.06f), 18f);
            OnHip(s, L);
            // Mais baixo que o rosto e à frente: sobe e desce sem passar pela cabeça.
            Beside(s, -s.Eye * (0.16f + 0.045f * dip), s.Hand * 0.6f, 0f);
            if (fly <= 0f || fly >= 1f) return;
            var high = s.Eye * 0.36f * 4f * fly * (1f - fly);
            s.Put(s.SealAt + Vector3.up * high, s.SealTurn * Quaternion.Euler(-360f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 0.84f, fly)), 0f, 0f));
            s.Release();
        }, 1.7f);

        public static readonly PoseRecipe[] SealPoses = { HoldSeal, RaiseSeal, ShowSeal, PointSeal, RestSeal, LeanSeal, BalanceSeal, TossSeal };

        // Em dupla e em trio ------------------------------------------------------------------

        /// <summary>O mesmo ponto do estúdio para todas, com o selo de frente para a foto.</summary>
        private static void Common(PoseSculptor s, float x, float z, float turn, float y, float pz, float left, float right, Vector3 elbow) =>
            s.Grab(new Vector3(0f, y, 0f) + Meet(s, x, z, turn, 0f, 0f, pz), Quaternion.Euler(0f, -turn, 0f), left, right, elbow, true);

        private const float PassAt = 0.35f, PassTurn = -52f, SideAt = 0.18f, GazeAt = 0.21f, GazeTurn = -46f, TripleAt = 0.37f;

        private static readonly PoseRecipe PassSeal = Sealed("", SealHand, "Relaxada", (s, t) => {
            s.Hips(V(0f, -0.03f, 0f), V(2f, 0f, 0f));
            s.Torso(V(4f, 8f, 0f));
            s.Head(V(1f, 12f, 4f));
            s.Foot(L, V(0.02f, 0f, 0.1f), 6f);
            s.Foot(R, V(0.05f, 0.04f, -0.12f), 18f, 20f);
            Hang(s, R, 0f, 0.05f);
            s.Limit(0.38f, 0.42f, 0.3f);
            Common(s, PassAt, 0f, PassTurn, UnderChin(s) - s.Size.y * 0.35f, 0.1f, s.Size.x * 0.5f - s.Hand * 0.55f, None, V(0.7f, -1f, 0f));
        }, 0f, true);

        /// <summary>Lado a lado: o braço de dentro abraça e o de fora segura a ponta do selo.</summary>
        private static readonly PoseRecipe HoldTogether = Sealed("", "Relaxada", SealHand, (s, t) => {
            s.Hips(V(0.03f, -0.02f, 0f), V(0f, 0f, -3f));
            s.Torso(V(-2f, 0f, 6f));
            s.Head(V(0f, 0f, 9f));
            s.Foot(L, V(-0.02f, 0f, 0f), 6f);
            s.Foot(R, V(0.05f, 0f, 0.05f), 16f);
            Around(s, L, SideAt * 2f);
            s.Limit(0.48f, 0.72f, 0.3f);
            Common(s, SideAt, 0f, 0f, UnderChin(s) - s.Size.y * 0.5f, (InFront(s) + s.Hand) / s.Eye, None, Mathf.Min(s.Size.x * 0.5f - s.Hand * 0.55f, s.Eye * SideAt + s.Wide * 0.7f), ElbowDown);
        }, 0f, true);

        /// <summary>De costas para a outra, cada uma com o seu, virado para a câmera.</summary>
        private static readonly PoseRecipe BackSeal = Sealed("", SealHand, SealHand, (s, t) => {
            var b = Wave(t);
            Lean(s, b, R, 0.5f);
            s.Head(V(-2f, -32f, 0f));
            s.Limit(0.1f, 0.42f, 0.32f);
            AtChest(s, -20f, 0f, true);
        });

        /// <summary>O antebraço descansa no ombro de quem segura o selo.</summary>
        private static readonly PoseRecipe OnShoulder = Part("Relaxada", "Reta", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0.02f, -0.03f, 0f), V(0f, 0f, 5f));
            s.Torso(V(-3f - b, 0f, 5f));
            s.Head(V(-1f, -6f, 6f));
            s.Foot(L, V(0f, 0f, 0f), 6f);
            s.Foot(R, V(-0.2f, 0.03f, 0.13f), 4f, 16f);
            // No ombro de fora dela, e não por trás do pescoço.
            s.Reach(L, V(-(0.36f * s.Eye - s.Wide * 0.75f), s.Rest(Bone.LeftUpperArm).y + s.Wide * 0.34f, -s.Deep * 0.15f), V(0.5f, 0.1f, -1f), V(1f, -0.15f, 0.35f), V(0f, -1f, 0f), 12f);
            OnHip(s, R, b);
        });

        /// <summary>As duas de frente uma para a outra, com o selo entre elas.</summary>
        private static readonly PoseRecipe GazeSeal = Sealed("", SealHand, "Relaxada", (s, t) => {
            s.Hips(V(0f, -0.02f, 0f), V(1f, 0f, 0f));
            s.Torso(V(2f, 0f, 0f));
            s.Head(V(3f, -4f, 7f));
            s.Foot(L, V(0f, 0f, 0.05f), 6f);
            s.Foot(R, V(0.03f, 0.05f, -0.1f), 14f, 24f);
            Hang(s, R, 0f, 0.05f);
            s.Limit(0.31f, 0.34f, 0.26f);
            Common(s, GazeAt, 0f, GazeTurn, UnderChin(s) - s.Size.y * 0.55f, 0.13f, Mathf.Max(s.Size.x * 0.5f - s.Hand * 0.55f, s.Hand * 0.42f), None, V(0.7f, -1f, -0.1f));
        }, 0f, true);

        private static void Triple(PoseSculptor s, bool middle) {
            s.Limit(0.66f, 0.8f, 0.24f);
            var y = UnderChin(s) - s.Size.y * 0.5f;
            var ahead = (InFront(s) + s.Hand * 0.35f) / s.Eye;
            if (middle) Common(s, 0f, -0.02f, 0f, y, ahead, -s.Wide, s.Wide, ElbowDown);
            else Common(s, TripleAt, 0f, -8f, y, ahead, s.Size.x * 0.5f - s.Hand * 0.55f, None, V(0.3f, -1f, -0.2f));
        }

        private static readonly PoseRecipe TripleMiddle = Sealed("", SealHand, SealHand, (s, t) => {
            s.Hips(V(0f, -0.02f, 0f), Vector3.zero);
            s.Torso(V(-3f, 0f, 0f));
            s.Head(V(-2f, 0f, 5f));
            Plant(s, 0.03f);
            Triple(s, true);
        }, 0f, true);

        private static readonly PoseRecipe TripleSide = Sealed("", SealHand, "Reta", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0.02f, -0.03f, 0f), V(0f, 0f, -4f));
            s.Torso(V(-2f, 0f, 6f));
            s.Head(V(0f, 0f, 8f));
            s.Foot(L, V(0f, 0f, 0f), 6f);
            s.Foot(R, V(0.06f, 0.03f, 0.04f), 18f, 12f);
            OnHip(s, R, b);
            Triple(s, false);
        }, 0f, true);

        private static PoseTeam[] _sealTeams;
        public static PoseTeam[] SealTeams => _sealTeams ??= new[] {
            new PoseTeam("Passar o selo", "Uma entrega e a outra recebe", Pair(PassAt, PassTurn, PassSeal)) { faces = true },
            new PoseTeam("Segurar juntas", "Abraçadas, com o selo na frente das duas", Pair(SideAt, 0f, HoldTogether)),
            new PoseTeam("Costas e selos", "De costas uma para a outra, cada uma com o seu", Pair(0.175f, 46f, BackSeal)),
            new PoseTeam("Apoiar no ombro", "Uma segura o selo e a outra se apoia nela", new TeamSeat(-0.16f, 0.03f, 2f, HoldSeal, true), new TeamSeat(0.2f, 0f, -4f, OnShoulder)),
            new PoseTeam("Olhos nos olhos", "Uma olha para a outra, com o selo entre elas", Pair(GazeAt, GazeTurn, GazeSeal)) { faces = true },
            new PoseTeam("Selo e apoio", "Uma no meio com o selo e uma em cada ombro", new TeamSeat(0f, 0.03f, 0f, HoldSeal), new TeamSeat(0.36f, 0f, -4f, OnShoulder), new TeamSeat(-0.36f, 0f, 4f, OnShoulder, true)),
            new PoseTeam("As três seguram", "Um selo largo, com as três segurando", new TeamSeat(0f, -0.02f, 0f, TripleMiddle), new TeamSeat(TripleAt, 0f, -8f, TripleSide), new TeamSeat(-TripleAt, 0f, 8f, TripleSide, true)),
            new PoseTeam("Um selo cada", "Uma ergue o dela e as outras mostram os seus", new TeamSeat(0f, -0.1f, 0f, RaiseBetween), new TeamSeat(0.54f, 0.08f, -8f, ShowSeal), new TeamSeat(-0.54f, 0.08f, 8f, ShowSeal, true))
        };
    }
}
