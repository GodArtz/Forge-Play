using System.Collections.Generic;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// A mão que a pose apoia no corpo chega à pele deste avatar, seja a cintura fina ou larga, e os dedos se moldam a ela.
    /// As que só passam perto saem de dentro dele.
    /// </summary>
    internal sealed partial class PoseSculptor {
        private readonly Dictionary<Bone, Matrix4x4> _stand = new Dictionary<Bone, Matrix4x4>();
        private readonly Dictionary<AnimationClip, HandShape[]> _inClip = new Dictionary<AnimationClip, HandShape[]>();
        private readonly bool[] _touched = new bool[2];
        private BodySkin _skin;

        private BodySkin Flesh {
            get {
                _skin ??= new BodySkin(_animator, _bones, _turn, _at, _stand);
                _skin.Measure();
                _skin.Follow();
                return _skin;
            }
        }

        /// <summary>Os dedos de cada mão apoiada, na última pose montada. Null: a mão é a da receita.</summary>
        public HandShape[] Rested { get; private set; } = new HandShape[2];
        /// <summary>O mesmo, de um clipe gravado aqui.</summary>
        public HandShape RestedIn(AnimationClip clip, int side) => clip != null && _inClip.TryGetValue(clip, out var h) ? h[side] : null;

        /// <summary>A mão na cintura: o ponto mais fino do tronco deste corpo, com a palma apoiada logo abaixo dele.</summary>
        public void TouchWaist(int side) {
            var skin = Flesh;
            Vector3 low = At(Bone.Hips), high = At(_spine[_spine.Length - 1]);
            var out_ = Pelvis * Vector3.right * side;
            var (at, thin) = (0.4f, float.MaxValue);
            for (var u = 0.1f; u < 0.95f; u += 0.07f) {
                skin.Trunk(Vector3.LerpUnclamped(low, high, u), out_, out var wide);
                if (wide < thin * 0.995f) (at, thin) = (u, wide);
            }
            var up = (high - low).normalized;
            var from = Vector3.LerpUnclamped(low, high, at) - up * Hand * 0.16f;
            var bones = new[] { Side(Bone.LeftUpperArm, side), Side(Bone.LeftLowerArm, side), Side(Bone.LeftHand, side) };
            var before = System.Array.ConvertAll(bones, b => _bones[b].rotation);
            var tip = System.Array.Find(new[] { Finger(side, 2, 2), Finger(side, 2, 1), Finger(side, 2, 0), bones[2] }, Has);
            var front = Vector3.ProjectOnPlane(Pelvis * Vector3.forward, up).normalized;
            var back = -12f;
            for (var pass = 0; pass < 3; pass++) {
                Touch(side, OnTrunk, skin.Trunk(from, Quaternion.AngleAxis(side * back, up) * out_, out _));
                // Numa cintura fina a mão dá a volta: ela se apoia mais atrás, até os dedos pararem na frente do lado.
                var off = Vector3.ProjectOnPlane(At(tip) - from, up);
                var past = Mathf.Atan2(Vector3.Dot(off, front), Vector3.Dot(off, out_)) * Mathf.Rad2Deg - 58f;
                if (past < 4f || back > 50f || pass == 2) break;
                back = Mathf.Min(back + past * 0.8f, 55f);
                for (var i = 0; i < bones.Length; i++) _bones[bones[i]].rotation = before[i];
            }
        }

        /// <summary>A palma no tronco, na altura em que a receita a deixou ou na de "high".</summary>
        /// <param name="way">Rumo a partir do meio do corpo: x para fora, z para a frente.</param>
        public void TouchTrunk(int side, Vector3 way, Vector3? high = null) {
            var skin = Flesh;
            Touch(side, OnTrunk, skin.Trunk(high ?? skin.Palm(side < 0 ? 0 : 1), Chest * new Vector3(side * way.x, 0f, way.z), out _));
        }

        /// <summary>Onde a mão se apoia.</summary>
        public const int OnTrunk = -1, OnHead = -2, OnLegs = 2;

        /// <summary>A palma no lado do rosto, sem tapar os olhos.</summary>
        /// <param name="way">Rumo a partir do meio da cabeça: x para fora, y para cima, z para a frente.</param>
        public void TouchFace(int side, Vector3 way) => Touch(side, OnHead, Flesh.Face(new Vector3(side * way.x, way.y, way.z)));

        /// <summary>Encosta a palma na pele mais perto dela.</summary>
        /// <param name="onto">A região: <see cref="OnTrunk"/>, <see cref="OnHead"/> ou <see cref="OnLegs"/>.</param>
        /// <param name="spot">O ponto da pele em que ela se apoia. Null: o mais perto de onde a mão já está.</param>
        public void Touch(int side, int onto, Vector3? spot = null) {
            var skin = Flesh;
            var limb = side < 0 ? 0 : 1;
            Bone upper = Side(Bone.LeftUpperArm, side), lower = Side(Bone.LeftLowerArm, side), end = Side(Bone.LeftHand, side);
            var thick = skin.Flat(limb).x;
            var start = At(end);
            var goal = start;
            var pole = At(lower) - At(upper);
            var middle = side < 0 ? Bone.LeftMiddleProximal : Bone.RightMiddleProximal;
            var along = Has(middle) ? _at[middle] - _at[end] : _at[end] - _at[lower];
            // Os dedos seguem o rumo da receita, deitados na pele.
            var way0 = _bones[end].rotation * Quaternion.Inverse(_turn[end]) * along;
            void Set(Vector3 out_) {
                var flat = Vector3.ProjectOnPlane(way0, out_);
                if (flat.sqrMagnitude > way0.sqrMagnitude * 0.01f) Aim(end, along, Vector3.down, flat, -out_);
            }
            void Go(Vector3 to) {
                var turn = _bones[end].rotation;
                Bend(upper, lower, end, to, pole, Hinge(side));
                _bones[end].rotation = turn;
            }
            if (spot is { } there) {
                goal += there - skin.Palm(limb);
                Go(goal);
                skin.Onto(onto, there, thick, limb, out var out_);
                Set(out_);
                goal = there + out_ * thick + At(end) - skin.Palm(limb);
                start = goal;
                Go(goal);
            }
            // Com o lugar escolhido, a mão só entra e sai na direção dele: não escorrega para o lado.
            Vector3? line = null;
            if (spot != null) line = _bones[end].rotation * Quaternion.Inverse(_turn[end]) * Vector3.up;
            var met = false;
            for (var pass = 0; pass < 6; pass++) {
                var deep = skin.Onto(onto, skin.Palm(limb), thick, limb, out var way);
                if (float.IsInfinity(deep) || deep < -Hand * 1.6f) break;
                met = true;
                Set(line ?? way);
                deep = skin.Pressed(onto, limb, out way);
                if (float.IsInfinity(deep)) break;
                if (line is { } l) way = l;
                goal = start + Vector3.ClampMagnitude(goal + way * (deep - thick * 0.1f) - start, Hand * 1.6f);
                Go(goal);
                if (pass > 1 && Mathf.Abs(deep - thick * 0.1f) < Hand * 0.01f) break;
            }
            if (!met) return;
            Spare(side, goal, pole);
            skin.Ease(limb);
            skin.Fingers(limb, 1f, false);
            _touched[limb] = true;
        }

        /// <summary>O antebraço que entraria no corpo gira em volta da mão, que não sai do lugar.</summary>
        private void Spare(int side, Vector3 goal, Vector3 pole) {
            Bone upper = Side(Bone.LeftUpperArm, side), lower = Side(Bone.LeftLowerArm, side), end = Side(Bone.LeftHand, side);
            var limb = side < 0 ? 0 : 1;
            var fat = _skin.PartOf(limb, 1).mean;
            var line = goal - At(upper);
            var hand = _bones[end].rotation;
            float best = 0f, least = float.MaxValue;
            void Go(float turn) {
                Bend(upper, lower, end, goal, Quaternion.AngleAxis(turn, line) * pole, Hinge(side));
                _bones[end].rotation = hand;
            }
            foreach (var turn in new[] { 0f, 15f, -15f, 30f, -30f, 45f, -45f }) {
                Go(turn);
                var deep = 0f;
                for (var k = 0; k < 4; k++) deep = Mathf.Max(deep, _skin.Into(Vector3.Lerp(At(lower), At(end), k * 0.25f), fat * 0.7f, limb, false, out _));
                var cost = deep + Mathf.Abs(turn) * 0.0004f * Arm;
                if (cost < least) (least, best) = (cost, turn);
                if (turn == 0f && deep <= 0f) break;
            }
            Go(best);
        }

        /// <summary>Num corpo mais largo que o da receita, a mão que só passaria perto sai de dentro dele.</summary>
        private void Free() {
            BodySkin skin = null;
            foreach (var side in new[] { -1, 1 }) {
                var limb = side < 0 ? 0 : 1;
                if (_touched[limb]) continue;
                skin ??= Flesh;
                Bone upper = Side(Bone.LeftUpperArm, side), lower = Side(Bone.LeftLowerArm, side), end = Side(Bone.LeftHand, side);
                float thick = skin.Flat(limb).x, fat = skin.PartOf(limb, 1).mean * 0.7f;
                for (var pass = 0; pass < 5; pass++) {
                    var deep = skin.Into(skin.Palm(limb), thick, limb, false, out var way) - thick * 0.2f;
                    for (var k = 1; k < 4; k++) {
                        var d = skin.Into(Vector3.Lerp(At(lower), At(end), k / 3f), fat, limb, false, out var to) - fat * 0.2f;
                        // No meio do antebraço a mão tem de andar mais para o mesmo efeito.
                        if (d * 3f / k > deep) (deep, way) = (d * 3f / k, to);
                    }
                    if (!(deep > thick * 0.05f)) break;
                    var turn = _bones[end].rotation;
                    Bend(upper, lower, end, At(end) + way * Mathf.Min(deep * 1.05f, Hand), At(lower) - At(upper), Hinge(side));
                    _bones[end].rotation = turn;
                }
            }
        }

        /// <summary>Lê os dedos que a pele moldou, depois de o humanoide ter sido lido em _pose.</summary>
        private void Read() {
            Rested = new HandShape[2];
            for (var i = 0; i < 2; i++) {
                if (!_touched[i]) continue;
                var side = i == 0 ? -1 : 1;
                float[] curl = new float[15], spread = new float[5];
                for (var f = 0; f < 5; f++) {
                    for (var k = 0; k < 3; k++) curl[f * 3 + k] = _pose.muscles[HumanTrait.MuscleFromBone((int)Finger(side, f, k), 2)];
                    spread[f] = _pose.muscles[HumanTrait.MuscleFromBone((int)Finger(side, f, 0), 1)];
                }
                Rested[i] = HandShape.Molded(curl, spread);
            }
        }
    }
}
