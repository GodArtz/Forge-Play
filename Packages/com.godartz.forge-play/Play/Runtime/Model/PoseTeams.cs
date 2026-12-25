using System;
using System.Linq;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>O lugar de uma cópia numa pose de grupo. Lado e frente em alturas de olho, a partir do meio do estúdio.</summary>
    internal sealed class TeamSeat {
        public readonly float x, z, turn;
        public readonly PoseRecipe pose;
        public readonly bool flip;
        /// <summary>Meia distância até a outra, medida no corpo. Com ela, x é só o lado e o par gira em volta do meio.</summary>
        public Func<PoseSculptor, float> gap;
        public float around;

        public TeamSeat(float x, float z, float turn, PoseRecipe pose, bool flip = false) {
            this.x = x;
            this.z = z;
            this.turn = turn;
            this.pose = pose;
            this.flip = flip;
        }

        /// <summary>Lado e frente, em alturas de olho.</summary>
        public Vector2 At(PoseSculptor s) {
            if (gap == null) return new Vector2(x, z);
            var p = Quaternion.Euler(0f, around, 0f) * new Vector3(Mathf.Sign(x) * gap(s) / s.Eye, 0f, z);
            return new Vector2(p.x, p.z);
        }
    }

    /// <summary>Uma pose de dupla ou de trio: quem fica onde, e o que cada uma faz.</summary>
    public sealed class PoseTeam {
        public readonly string name, note;
        internal readonly TeamSeat[] seats;
        public int Count => seats.Length;
        /// <summary>Elas olham uma para a outra, e não para a câmera.</summary>
        internal bool faces;
        /// <summary>A cabeça fica onde a pose a põe: encostada, ela não segue câmera nenhuma.</summary>
        internal bool still;
        /// <summary>Precisa da mesa no estúdio.</summary>
        internal bool table;
        internal bool Close => faces || still;

        internal PoseTeam(string name, string note, params TeamSeat[] seats) {
            this.name = name;
            this.note = note;
            this.seats = seats;
        }
    }

    internal static partial class PoseBook {
        /// <summary>Um ponto do estúdio visto por quem está neste lugar. A altura também é em alturas de olho.</summary>
        private static Vector3 Meet(PoseSculptor s, float x, float z, float turn, float px, float py, float pz) =>
            Quaternion.Euler(0f, -turn, 0f) * V(px - x, 0f, pz - z) * s.Eye + Vector3.up * (py * s.Eye);

        /// <summary>Uma pose que só existe em grupo. Quem fica do outro lado usa a mesma, espelhada.</summary>
        private static PoseRecipe Part(string left, string right, Action<PoseSculptor, float> shape) => new PoseRecipe("", left, right, shape);

        // As receitas são de quem está à direita dele mesmo (x positivo): a companhia fica do lado esquerdo.

        private const float HugAt = 0.17f, HeartAt = 0.24f, FiveAt = 0.3f, HandAt = 0.27f;

        /// <summary>O braço de dentro passa por trás e descansa no ombro da outra.</summary>
        private static void Around(PoseSculptor s, int side, float apart) =>
            s.Reach(side, V(side * (apart * s.Eye + s.Wide * 0.35f), s.At(Of(Bone.LeftUpperArm, side)).y + s.Wide * 0.22f, -s.Deep * 0.7f), V(0.3f, 0.3f, -1f), V(0.8f, -0.45f, 0.75f), V(0.2f, -1f, -0.2f), 10f);

        private static readonly PoseRecipe SideHug = Part("Relaxada", "Paz", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0.03f, -0.02f, 0f), V(0f, 0f, -3f));
            s.Torso(V(-2f - b, 0f, 8f));
            s.Head(V(0f, 0f, 9f));
            s.Foot(L, V(-0.02f, 0f, 0f), 6f);
            s.Foot(R, V(0.05f, 0f, 0.05f), 16f);
            Around(s, L, HugAt * 2f);
            s.Reach(R, s.NearHead(R, s.Skull * 2.2f, s.Eyes.y - s.Skull * 0.2f, s.Eyes.z), V(1f, -0.6f, 0f), V(0.05f, 1f, 0.08f), Ahead, 8f);
        });

        private static readonly PoseRecipe HalfHeart = Part("Coração", "Reta", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0.03f, -0.02f, 0f), V(0f, 0f, -3f));
            s.Torso(V(-2f, 0f, 9f));
            s.Head(V(0f, 0f, 3f));
            s.Foot(L, V(-0.01f, 0f, 0f), 6f);
            s.Foot(R, V(0.05f, 0.03f, 0.03f), 16f, 14f);
            s.Reach(L, Meet(s, HeartAt, 0f, -6f, 0.015f, 1.16f + 0.004f * b, 0.12f), V(0f, 1f, 0.05f), V(0.55f, -0.9f, 0.05f), V(0f, -0.3f, -1f), 16f);
            OnHip(s, R, b);
        });

        private static readonly PoseRecipe HighFive = Part("Aberta", "Punho", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0f, -0.03f, 0f), V(0f, 0f, 0f));
            s.Torso(V(-3f - b, 10f, 0f));
            s.Head(V(-6f, 18f, 5f));
            s.Foot(L, V(0.04f, 0f, 0.12f), 8f);
            s.Foot(R, V(0.04f, 0.05f, -0.16f), 20f, 24f);
            s.Reach(L, Meet(s, FiveAt, 0f, -62f, 0.03f, 1.05f, 0.1f), V(0.6f, -1f, 0f), V(0f, 1f, 0.12f), Ahead, 12f);
            s.ArmTo(R, V(0.55f, -1f, -0.25f), V(0.2f, 0.5f, 1f), V(-1f, 0f, 0.1f));
        });

        private static readonly PoseRecipe HoldHands = Part("Relaxada", "Aberta", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0.04f, -0.03f, 0f), V(0f, 0f, -6f));
            s.Torso(V(-3f - b, 0f, -3f));
            s.Head(V(0f, 0f, 12f));
            s.Foot(L, V(0f, 0f, 0f), 8f);
            s.Foot(R, V(0.1f, 0.05f, 0.02f), 18f, 20f);
            s.Reach(L, Meet(s, HandAt, 0f, -8f, 0.035f, 0.5f, 0.05f), V(0.3f, -0.4f, -1f), V(0.35f, -1f, 0.1f), V(0f, 0.1f, -1f), 0f);
            s.ArmTo(R, V(1f, 0.25f, 0.1f), V(0.75f, 0.8f + 0.02f * b, 0.15f), V(0f, 0f, 1f), 10f);
        });

        /// <summary>De costas para a outra, de braços cruzados e com o rosto para a câmera.</summary>
        private static readonly PoseRecipe Leaning = Part("Reta", "Relaxada", (s, t) => {
            Crossed(s, t);
            s.Head(V(-2f, -34f, 0f));
        });

        private static readonly PoseRecipe GunUp = Part("Relaxada", "Arma", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0f, -0.03f, 0f), V(-3f, 0f, 0f));
            s.Torso(V(-5f - b, 0f, 0f));
            s.Head(V(-2f, -34f, 0f));
            s.Foot(L, V(0.02f, 0f, -0.02f), 6f);
            s.Foot(R, V(0.04f, 0f, 0.16f), 10f);
            // As duas mãos juntas na frente do peito, com a arma de dedo para cima.
            s.Reach(R, s.NearChest(R, s.Wide * 0.15f, -s.Arm * 0.04f, s.Deep + s.Arm * 0.32f), V(0.8f, -0.8f, 0f), V(-0.05f, 1f, 0.15f), V(-1f, 0f, 0f), 4f);
            s.Reach(L, s.NearChest(L, s.Wide * 0.1f, -s.Arm * 0.16f, s.Deep + s.Arm * 0.3f), V(0.8f, -0.8f, 0f), V(-0.5f, 0.75f, 0.2f), V(-0.8f, 0f, -0.3f), 4f);
        });

        private static readonly PoseRecipe Selfie = Part("Relaxada", "Aberta", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0f, -0.02f, 0f), V(0f, 0f, -3f));
            s.Torso(V(-4f - b, -10f, 6f));
            s.Head(V(-4f, 10f, 9f));
            s.Foot(L, V(0.02f, 0f, 0f), 8f);
            s.Foot(R, V(0.04f, 0f, 0.06f), 14f);
            s.ArmTo(R, V(0.7f, 0.3f, 1f), V(0.45f, 0.4f, 1f), V(-0.2f, 0.5f, -1f), 10f, V(0.2f, 0.9f, 0.4f));
            Around(s, L, HugAt * 2f);
        });

        private static readonly PoseRecipe SelfieFriend = Part("Reta", "Paz", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0f, -0.05f, 0f), V(2f, 0f, -4f));
            s.Torso(V(3f - b, 0f, 12f));
            s.Head(V(-4f, 0f, 14f));
            s.Foot(L, V(0f, 0f, 0f), 6f);
            s.Foot(R, V(0.08f, 0.06f, -0.06f), 14f, 26f);
            s.Reach(R, s.NearHead(R, s.Cheek + s.Hand * 0.6f, s.Eyes.y - s.Hand * 0.4f, s.Snout * 0.8f), V(1f, -0.5f, 0f), V(-0.3f, 1f, 0.08f), Ahead, 8f);
            OnHip(s, L, b);
        });

        /// <summary>Inclinada para a outra, com a mão ao lado da boca.</summary>
        private static readonly PoseRecipe Whisper = Part("Relaxada", "Reta", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0f, -0.03f, 0f), V(4f, 0f, 3f));
            s.Torso(V(8f, -6f, 13f + b));
            s.Head(V(0f, -10f, 4f));
            s.Foot(L, V(0.02f, 0f, 0.08f), 6f);
            s.Foot(R, V(0.02f, 0.07f, -0.12f), 10f, 28f);
            s.Reach(R, s.NearHead(R, s.Cheek * 0.9f, s.Chin - s.Hand * 0.1f, s.Snout), V(1f, -0.6f, 0.1f), V(-0.2f, 1f, 0.35f), V(-1f, 0f, -0.2f), 8f);
            Hang(s, L, b, -0.2f);
        });

        private static readonly PoseRecipe Shocked = Part("Aberta", "Aberta", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0f, -0.03f, 0f), V(0f, 0f, 2f));
            s.Torso(V(-4f - b, 0f, -3f));
            s.Head(V(-3f, 0f, 5f));
            s.Foot(L, V(0f, 0f, 0f), -6f);
            s.Foot(R, V(0f, 0f, 0f), -6f);
            foreach (var side in Sides)
                s.Reach(side, s.NearHead(side, s.Cheek + s.Hand * 0.25f, s.Chin - s.Hand * 0.35f, s.Eyes.z * 0.8f), V(0.8f, -0.8f, 0.2f), V(0.15f, 1f, 0.1f), V(-0.9f, 0f, 0.3f), 8f);
        });

        /// <summary>No meio do trio, com um braço em cada lado.</summary>
        private static readonly PoseRecipe Middle = Part("Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0f, -0.02f, 0f), Vector3.zero);
            s.Torso(V(-4f - b, 0f, 0f));
            s.Head(V(-2f, 0f, 6f));
            Plant(s, 0.03f);
            Around(s, L, 0.35f);
            Around(s, R, 0.35f);
        });

        private static readonly PoseRecipe Star = Part("Relaxada", "Apontar", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0.07f, -0.05f, 0f), V(0f, -8f, -8f));
            s.Torso(V(-6f - b, 6f, 14f));
            s.Head(V(-6f, 0f, -8f));
            s.Foot(R, V(0f, 0f, 0f), 12f);
            s.Foot(L, V(0.14f, 0.04f, 0.06f), 26f, 18f);
            s.ArmTo(R, V(0.45f, 1f, 0.05f), V(0.3f, 1f, 0.02f), V(0f, 0f, 1f), 20f);
            OnHip(s, L, b);
        });

        // Quem está do lado negativo é o espelho de quem está do positivo.
        private static TeamSeat[] Pair(float x, float turn, PoseRecipe pose, PoseRecipe other = null) =>
            new[] { new TeamSeat(x, 0f, turn, pose), new TeamSeat(-x, 0f, -turn, other ?? pose, true) };

        private static PoseRecipe N(string name) => All.First(r => r.name == name);

        private static PoseTeam[] _duos, _trios;
        // Feitas no primeiro uso: precisam da lista de poses, que está em outro arquivo desta classe.
        public static PoseTeam[] Duos => _duos ??= new[] {
            new PoseTeam("Melhores amigas", "Abraçadas de lado, com sinal de paz", Pair(HugAt, 0f, SideHug)),
            new PoseTeam("Coração a duas", "Cada uma faz metade do coração", Pair(HeartAt, -6f, HalfHeart)),
            new PoseTeam("Toca aqui", "As mãos se encontram no alto", Pair(FiveAt, -62f, HighFive)),
            new PoseTeam("De mãos dadas", "Mãos dadas e a outra no ar", Pair(HandAt, -8f, HoldHands)),
            new PoseTeam("Costas com costas", "De braços cruzados, rosto para a câmera", Pair(0.155f, 62f, Leaning)),
            new PoseTeam("Agentes", "De costas uma para a outra, em guarda", Pair(0.14f, 58f, GunUp)),
            new PoseTeam("Duelo", "Uma de frente para a outra", new TeamSeat(0.44f, 0f, -72f, N("Em guarda")), new TeamSeat(-0.44f, 0f, 72f, N("Soco"), true)),
            new PoseTeam("Selfie", "Uma segura o celular e a outra entra na foto", new TeamSeat(HugAt, 0.06f, -4f, Selfie), new TeamSeat(-HugAt, 0f, 6f, SelfieFriend, true)),
            new PoseTeam("Segredo", "Uma cochicha e a outra se espanta", new TeamSeat(0.2f, -0.02f, -16f, Whisper), new TeamSeat(-0.2f, 0.03f, 6f, Shocked)),
            new PoseTeam("Em dois andares", "Uma no chão e a outra em pé, atrás", new TeamSeat(0.12f, 0.3f, -6f, N("De bruços")), new TeamSeat(-0.14f, -0.32f, 6f, N("Curva")))
        };

        public static PoseTeam[] Trios => _trios ??= new[] {
            new PoseTeam("Esquadrão", "Líder na frente, braços cruzados atrás", new TeamSeat(0f, 0.24f, 0f, N("Confiante")), new TeamSeat(0.42f, -0.1f, 16f, N("Braços cruzados")), new TeamSeat(-0.42f, -0.1f, -16f, N("Braços cruzados"), true)),
            new PoseTeam("Abraço de trio", "As três abraçadas", new TeamSeat(0f, 0f, 0f, Middle), new TeamSeat(0.35f, 0.02f, -8f, SideHug), new TeamSeat(-0.35f, 0.02f, 8f, SideHug, true)),
            new PoseTeam("Escadinha", "Uma sentada, uma ajoelhada e uma em pé", new TeamSeat(0.02f, 0.34f, 0f, N("Pernas cruzadas")), new TeamSeat(0.36f, 0f, -12f, N("Um joelho")), new TeamSeat(-0.26f, -0.16f, 8f, N("Mão na cintura"), true)),
            new PoseTeam("Salto triplo", "As três no ar", new TeamSeat(0f, 0.14f, 0f, N("Vitória no ar")), new TeamSeat(0.5f, -0.12f, 0f, N("Salto")), new TeamSeat(-0.5f, -0.12f, 0f, N("Salto"), true)),
            new PoseTeam("Trio de ação", "Queda do herói na frente, guarda atrás", new TeamSeat(0f, 0.34f, 0f, N("Queda do herói")), new TeamSeat(0.42f, -0.18f, 58f, GunUp), new TeamSeat(-0.42f, -0.18f, -58f, GunUp, true)),
            new PoseTeam("Palco", "Estrela no meio e apoio dos lados", new TeamSeat(0f, 0.18f, 0f, Star), new TeamSeat(0.46f, -0.08f, -10f, N("Curva")), new TeamSeat(-0.46f, -0.08f, 10f, N("Curva"), true))
        };
    }
}
