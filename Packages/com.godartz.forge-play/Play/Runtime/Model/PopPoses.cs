using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>Poses que conversam com o que está desenhado na foto: seguram a moldura, apoiam no nome e sentam nele.</summary>
    internal static partial class PoseBook {
        /// <summary>As duas mãos nos lados de uma moldura em pé, na frente do peito.</summary>
        private static PoseRecipe HoldFrame => _holdFrame ??= new PoseRecipe("Segurar a moldura", "Punho", "Punho", (s, t) => {
            var b = Wave(t);
            Lean(s, b, R, 0.8f);
            s.Head(V(-2f, 4f, 9f));
            foreach (var side in Sides)
                s.Reach(side, s.NearChest(side, s.Wide + s.Arm * 0.62f, -s.Arm * 0.06f, s.Deep + s.Arm * 0.3f), V(0.7f, -1f, 0f), FistWay, FistPalm, 3f);
        });

        /// <summary>As mãos na beira de um muro da altura do peito, e o rosto por cima dele.</summary>
        private static PoseRecipe PeekOver => _peekOver ??= new PoseRecipe("Apoiar na beirada", "Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            s.Hips(V(0.03f, -0.04f, -0.05f), V(9f, 0f, -3f));
            s.Torso(V(13f - b, 4f, 6f));
            s.Head(V(-15f, -5f, 9f));
            Plant(s, 0.05f);
            foreach (var side in Sides)
                s.Reach(side, s.NearChest(side, s.Wide * 1.25f, -s.Arm * 0.3f, s.Bust + s.Arm * 0.3f), V(1f, -0.6f, -0.1f), V(-0.12f, -0.45f, 1f), V(0f, -1f, -0.4f), 6f);
        });

        /// <summary>Uma mão passa por cima das letras; a outra fica na cintura.</summary>
        private static PoseRecipe StrokeName => _strokeName ??= new PoseRecipe("Mão no nome", "Relaxada", "Aberta", (s, t) => {
            var b = Wave(t);
            Lean(s, b, L, 1.1f);
            s.Head(V(4f, 14f, 6f));
            OnHip(s, L, b);
            s.Reach(R, s.NearChest(R, s.Wide * 1.1f + s.Arm * 0.3f, -s.Arm * 0.3f + 0.01f * b * s.Arm, s.Bust + s.Arm * 0.42f), V(0.8f, -1f, 0f), V(0.75f, 0.2f, 0.35f), V(0.2f, -0.1f, -1f), 4f);
        });

        /// <summary>Sentada numa beirada, com as pernas penduradas na frente.</summary>
        private static PoseRecipe SitEdge => _sitEdge ??= new PoseRecipe("Sentar na beirada", "Relaxada", "Relaxada", (s, t) => {
            var b = Wave(t);
            var thigh = Vector3.Distance(s.Rest(Bone.LeftUpperLeg), s.Rest(Bone.LeftLowerLeg)) / s.Leg;
            s.Hips(V(0f, Drop(s, s.Rest(Bone.LeftLowerLeg).y + s.Leg * 0.12f), 0f), V(-5f, 0f, 0f));
            s.Torso(V(3f - b, 5f, 5f));
            s.Head(V(0f, -6f, 8f));
            s.Foot(L, V(-0.02f, 0.13f, thigh * 0.95f), 4f, 24f, 2f, 1.6f);
            s.Foot(R, V(0f, 0.2f, thigh * 1.25f), 6f, 12f, 4f, 1.6f);
            foreach (var side in Sides) s.Reach(side, s.NearHips(side, s.Wide * 1.75f, -s.Leg * 0.02f, s.Leg * 0.06f), V(0.8f, 0f, -0.7f), V(0.25f, -0.35f, 1f), V(0f, -1f, -0.1f), 5f);
        });

        private static PoseRecipe _holdFrame, _peekOver, _strokeName, _sitEdge;
        private static PoseRecipe[] PopAlone => new[] { HoldFrame, PeekOver, StrokeName, SitEdge };
    }
}
