using System;
using System.Collections.Generic;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>O que uma variação muda. O usuário guarda o que gostou, e a próxima só mexe no resto.</summary>
    [Flags]
    public enum VaryPart { None = 0, Body = 1, Head = 2, Arms = 4, Legs = 8, Look = 16, Camera = 32 }

    /// <summary>
    /// Uma variação de pose: pequenos desvios de -1 a 1, somados ao que a receita pede. Não muda depois de criada.
    /// Os pés continuam no chão e as mãos no que tocavam: o que muda são as entradas, e o corpo é montado de novo.
    /// </summary>
    [Serializable]
    internal sealed class PoseTwist {
        private const int Weight = 0, Drop = 1, HipYaw = 2, Pitch = 3, Yaw = 4, Tilt = 5, Head = 6, Arm = 9, ArmSize = 9, Leg = 27, LegSize = 3, Look = 33, Count = 37;
        private static readonly int[] Starts = { 0, Head, Arm, Leg, Look, Count };
        public const int Groups = 5;
        /// <summary>O que faz o braço que estava solto: nada, na cintura, atrás do corpo ou na coxa.</summary>
        public const int Hip = 1, Back = 2, OnThigh = 3;

        public float[] v = new float[Count];
        public float[] amount = new float[Groups];
        /// <summary>Animação: o braço solto continua se mexendo como na receita.</summary>
        public bool moves;
        /// <summary>Em grupo há outra pessoa encostada: menos movimento.</summary>
        public bool close;
        /// <summary>O que cada braço da receita acabou fazendo. Esquerdo e direito.</summary>
        public int[] arm = new int[2];

        // Do que a receita já montou neste momento.
        [NonSerialized] private bool _floor, _air;

        private static int GroupOf(int i) { for (var g = 0; ; g++) if (i < Starts[g + 1]) return g; }
        private float K(int i) => v[i] * amount[GroupOf(i)];

        /// <summary>Outra variação. Os grupos guardados ficam como estão nesta.</summary>
        public static PoseTwist Next(PoseTwist from, VaryPart kept, float amount, bool moves, bool close) {
            var t = new PoseTwist { moves = moves, close = close };
            for (var g = 0; g < Groups; g++) {
                var keep = (kept & (VaryPart)(1 << g)) != 0;
                t.amount[g] = keep ? from?.amount[g] ?? 0f : amount;
                for (var i = Starts[g]; i < Starts[g + 1]; i++) t.v[i] = keep ? from?.v[i] ?? 0f : g == 4 || i == Arm + 8 || i == Arm + ArmSize + 8 ? Studio.Roll(-1f, 1f) : Clear();
            }
            return t;
        }

        /// <summary>Longe do zero: um desvio pequeno demais não se vê na foto.</summary>
        private static float Clear() => Mathf.Lerp(0.3f, 1f, Studio.Roll(0f, 1f)) * (Studio.Roll(0f, 1f) < 0.5f ? -1f : 1f);

        /// <summary>A mesma variação, mais forte ou mais fraca.</summary>
        public PoseTwist At(VaryPart kept, Func<float, float> change) {
            var t = new PoseTwist { v = (float[])v.Clone(), amount = (float[])amount.Clone(), moves = moves, close = close };
            for (var g = 0; g < Groups; g++) if ((kept & (VaryPart)(1 << g)) == 0) t.amount[g] = Mathf.Clamp01(change(amount[g]));
            return t;
        }

        /// <summary>Quanto difere de outra, sem contar o olhar.</summary>
        public float Far(PoseTwist other) {
            var sum = 0f;
            for (var i = 0; i < Look; i++) sum += Mathf.Abs(K(i) - (other?.K(i) ?? 0f));
            return sum / Look;
        }

        public float Follow => Mathf.Clamp(0.45f + K(Look) * 0.4f, 0.1f, 0.85f);
        /// <summary>Olha para outro lado, em vez de para a câmera.</summary>
        public Vector2? Away => (v[Look + 1] + 1f) * 0.5f < amount[4] * 0.35f ? new Vector2(Mathf.Sign(v[Look + 2]) * Mathf.Lerp(0.35f, 0.8f, Mathf.Abs(v[Look + 2])), v[Look + 3] * 0.35f) : (Vector2?)null;

        /// <summary>A mão que combina com o que o braço passou a fazer, ou null.</summary>
        public string Fingers(int side) => arm[side] == 0 ? null : arm[side] == Hip ? "Reta" : "Relaxada";
        public float Close(int side) => 1f - Mathf.Abs(K(Arm + side * ArmSize + 7)) * 0.4f;

        // Em cima da receita -------------------------------------------------------------------

        public void Begin() {
            _floor = _air = false;
            arm[0] = arm[1] = 0;
        }

        private float Trunk => (_floor ? 0.4f : 1f) * (close ? 0.45f : 1f);

        public void OnHips(ref Vector3 move, ref Vector3 turn) {
            _floor = move.y < -0.25f;
            _air = move.y > 0.12f;
            if (_floor) return;
            var side = close || _air ? 0f : K(Weight) * 0.1f;
            move += new Vector3(side, _air ? K(Drop) * 0.03f : -Mathf.Abs(K(Drop)) * 0.05f, 0f);
            turn += new Vector3(0f, K(HipYaw) * 24f * Trunk, -side * 60f + (_air ? K(Weight) * 5f : 0f));
        }

        public void OnTorso(ref Vector3 turn) => turn += new Vector3(K(Pitch) * 13f, K(Yaw) * 24f - (_floor ? 0f : K(HipYaw) * 12f), K(Tilt) * 16f + (_floor || close || _air ? 0f : K(Weight) * 9f)) * Trunk;

        public void OnHead(ref Vector3 turn) => turn += new Vector3(K(Head + 1) * 13f, K(Head) * 24f, K(Head + 2) * 22f) * (close ? 0.5f : 1f);

        public void OnFoot(int side, ref Vector3 move, ref float yaw) {
            if (_floor) return;
            var i = Leg + (side < 0 ? 0 : LegSize);
            var k = close ? 0.5f : 1f;
            move += new Vector3(K(i) * 0.12f, 0f, K(i + 1) * 0.17f) * k;
            yaw += K(i + 2) * 26f * k;
        }

        public void OnReach(int side, ref Vector3 elbow, ref Vector3 hand, ref float shrug) {
            var i = Arm + (side < 0 ? 0 : ArmSize);
            var k = close || _floor ? 0.5f : 1f;
            elbow = elbow.normalized + new Vector3(0f, K(i + 5) * 0.8f, K(i + 6) * 0.55f) * k;
            hand = hand.normalized + new Vector3(K(i + 3) * 0.2f, 0f, K(i + 4) * 0.2f) * k;
            shrug += K(i + 2) * 5f * k;
        }

        /// <summary>O selo muda de lugar e inclina, e as mãos vão junto com ele.</summary>
        public void OnSeal(float eye, ref Vector3 at, ref Quaternion turn) {
            var k = close ? 0.4f : 1f;
            at += new Vector3(K(Arm) * 0.03f, K(Arm + 1) * 0.025f, Mathf.Abs(K(Arm + 2)) * 0.02f) * (eye * k);
            turn = Quaternion.Euler(K(Arm + 3) * 5f * k, K(Arm + 4) * 12f * k, K(Arm + 5) * 11f * k) * turn;
        }

        /// <summary>Verdadeiro se o braço foi posto em outro lugar.</summary>
        public bool OnArm(PoseSculptor s, int side, ref Vector3 upper, ref Vector3 fore, ref float shrug) {
            var i = Arm + (side < 0 ? 0 : ArmSize);
            Vector3 u = upper / Mathf.Max(0.001f, Mathf.Abs(upper.y)), f = fore / Mathf.Max(0.001f, Mathf.Abs(fore.y));
            var hangs = upper.y < 0f && fore.y < 0f && Mathf.Abs(u.x) < 0.6f && Mathf.Abs(u.z) < 0.6f && Mathf.Abs(f.x) < 0.6f && Mathf.Abs(f.z) < 0.8f;
            if (hangs && !moves && !close && !_floor && !_air) {
                var pick = (v[i + 8] + 1f) * 0.5f;
                var still = Mathf.Lerp(1f, 0.25f, amount[2]);
                if (pick > still) {
                    var part = (pick - still) / (1f - still);
                    var kind = part < 0.4f ? Hip : part < 0.65f ? Back : OnThigh;
                    arm[side < 0 ? 0 : 1] = kind;
                    PoseBook.Loose(s, side, kind);
                    return true;
                }
            }
            var k = close || _floor ? 0.4f : 1f;
            if (hangs) {
                // Solto: nunca para dentro do corpo, e o cotovelo só dobra para a frente.
                upper = new Vector3(Mathf.Max(u.x + K(i) * 0.4f * k, Mathf.Min(u.x, 0.22f)), -1f, u.z + K(i + 1) * 0.36f * k);
                fore = new Vector3(Mathf.Max(f.x + K(i + 3) * 0.32f * k, Mathf.Min(f.x, 0.04f)), -1f, Mathf.Max(f.z + K(i + 4) * 0.6f * k, upper.z + 0.06f));
            } else {
                upper = upper.normalized + new Vector3(K(i) * 0.34f, K(i + 1) * 0.34f, K(i + 2) * 0.26f) * k;
                fore = fore.normalized + new Vector3(K(i + 3) * 0.32f, K(i + 4) * 0.26f, K(i + 5) * 0.26f) * k;
            }
            shrug += K(i + 6) * 4f * k;
            return false;
        }
    }

    internal static partial class PoseBook {
        /// <summary>Outros lugares para um braço que estava solto.</summary>
        internal static void Loose(PoseSculptor s, int side, int kind) {
            if (kind == PoseTwist.Hip) OnHip(s, side);
            else {
                if (kind == PoseTwist.Back) s.Reach(side, s.NearHips(side, s.Wide * 0.3f, s.Leg * 0.16f, -s.Deep * 1.25f), V(1f, 0f, -0.5f), V(-0.8f, -0.5f, 0f), V(0f, 0f, -1f));
                else s.Reach(side, Vector3.Lerp(s.At(Of(Bone.LeftUpperLeg, side)), s.At(Of(Bone.LeftLowerLeg, side)), 0.3f) + V(side * 1f, 0f, 0.6f) * s.Thigh * 1.15f, V(1f, -0.2f, -0.5f), V(-0.12f, -1f, 0.25f), V(-0.35f, 0f, -1f));
                if (kind == PoseTwist.Back) s.TouchTrunk(side, new Vector3(0.45f, 0f, -1f));
                else s.Touch(side, PoseSculptor.OnLegs);
            }
        }
    }

    /// <summary>Medidas de uma pose montada no rascunho, para comparar a variação com a original.</summary>
    internal sealed class PoseCheck {
        public readonly float[] torso = new float[2], head = new float[2], thigh = new float[2], face = new float[2];
        public float arms = float.MaxValue, legs = float.MaxValue, low = float.MaxValue, strain;
        /// <summary>O quanto o selo entra no corpo.</summary>
        public float seal;

        /// <param name="free">O quanto uma mão que descansa no corpo já entra nele.</param>
        public bool Natural(PoseCheck was, PoseSculptor s, float free) {
            for (var i = 0; i < 2; i++) {
                if (torso[i] > Mathf.Max(was.torso[i], free) + 0.05f || head[i] > Mathf.Max(was.head[i], 0f) + 0.06f || thigh[i] > Mathf.Max(was.thigh[i], 0.1f) + 0.08f) return false;
                if (face[i] > was.face[i] + 0.15f) return false;
            }
            if (seal > Mathf.Max(was.seal, 0f) + 0.02f) return false;
            return arms > Mathf.Min(was.arms, s.Arm * 0.17f) - s.Arm * 0.02f && legs > Mathf.Min(was.legs, s.Thigh * 1.2f) - s.Thigh * 0.12f && low > was.low - s.Leg * 0.015f && strain < Mathf.Max(was.strain, 0f) + 0.12f;
        }
    }

    internal sealed partial class PoseSculptor {
        /// <summary>A variação somada ao que as receitas pedem, ou null.</summary>
        public PoseTwist Twist { get; set; }

        /// <summary>Monta a pose no rascunho e a mede.</summary>
        public PoseCheck Check(PoseRecipe recipe, PoseTwist twist) {
            var c = new PoseCheck();
            Twist = twist;
            try {
                foreach (var t in recipe.moves ? new[] { 0f, 0.25f, 0.5f, 0.75f } : new[] { 0.25f }) {
                    Reset();
                    recipe.shape(this, t);
                    if (!recipe.seal) Free();
                    Measure(c);
                }
            } finally { Twist = null; }
            return c;
        }

        private readonly Vector3[][] _points = { new Vector3[7], new Vector3[7] };

        private void Measure(PoseCheck c) {
            MeasureSeal(c);
            Vector3 hips = At(Bone.Hips), neck = (At(Bone.LeftUpperArm) + At(Bone.RightUpperArm)) * 0.5f;
            Quaternion chest = Quaternion.Inverse(Chest), skull = Quaternion.Inverse(_bones[Bone.Head].rotation * Quaternion.Inverse(_turn[Bone.Head]));
            for (var i = 0; i < 2; i++) {
                var side = i == 0 ? -1 : 1;
                Vector3 elbow = At(Side(Bone.LeftLowerArm, side)), wrist = At(Side(Bone.LeftHand, side));
                var middle = side < 0 ? Bone.LeftMiddleProximal : Bone.RightMiddleProximal;
                var way = Has(middle) ? (At(middle) - wrist).normalized : (wrist - elbow).normalized;
                var p = _points[i];
                for (var k = 0; k < 5; k++) p[k] = Vector3.Lerp(elbow, wrist, k / 4f);
                p[5] = wrist + way * Hand * 0.4f;
                p[6] = wrist + way * Hand * 0.8f;
                foreach (var at in p) {
                    // O tronco é um cilindro oval do quadril aos ombros.
                    var along = Vector3.Dot(at - hips, neck - hips) / (neck - hips).sqrMagnitude;
                    if (along > -0.15f && along < 1.05f) {
                        var q = chest * (at - Vector3.Lerp(hips, neck, along));
                        c.torso[i] = Mathf.Max(c.torso[i], 1f - new Vector2(q.x / (Wide * 0.9f), q.z / (Deep * 0.8f)).magnitude);
                    }
                    var h = skull * (at - At(Bone.Head)) - new Vector3(0f, Eyes.y, 0f);
                    c.head[i] = Mathf.Max(c.head[i], 1f - new Vector3(h.x / Cheek, h.y / (Skull * 1.2f), h.z / Snout).magnitude);
                    if (h.z > 0f) c.face[i] = Mathf.Max(c.face[i], 1f - new Vector2(h.x / (Cheek * 0.9f), h.y / Skull).magnitude);
                    for (var leg = -1; leg <= 1; leg += 2) {
                        Vector3 a = At(Side(Bone.LeftUpperLeg, leg)), b = At(Side(Bone.LeftLowerLeg, leg));
                        c.thigh[i] = Mathf.Max(c.thigh[i], 1f - Vector3.Distance(at, Vector3.Lerp(a, b, Vector3.Dot(at - a, b - a) / (b - a).sqrMagnitude)) / Thigh);
                    }
                    c.low = Mathf.Min(c.low, at.y);
                }
            }
            foreach (var a in _points[0]) foreach (var b in _points[1]) c.arms = Mathf.Min(c.arms, Vector3.Distance(a, b));
            for (var a = 0; a < 7; a++) for (var b = 0; b < 7; b++) c.legs = Mathf.Min(c.legs, Vector3.Distance(Shin(-1, a / 6f), Shin(1, b / 6f)));
            foreach (var t in _bones.Values) c.low = Mathf.Min(c.low, t.position.y);
            _handler.GetHumanPose(ref _pose);
            for (var i = 0; i < Body.Length; i++) c.strain = Mathf.Max(c.strain, Mathf.Abs(_pose.muscles[Body[i]]) - 1f);
        }

        /// <summary>Do meio da coxa ao tornozelo.</summary>
        private Vector3 Shin(int side, float t) {
            Vector3 a = At(Side(Bone.LeftUpperLeg, side)), b = At(Side(Bone.LeftLowerLeg, side)), c = At(Side(Bone.LeftFoot, side));
            return t < 0.34f ? Vector3.Lerp(a, b, 0.5f + t * 1.5f) : Vector3.Lerp(b, c, (t - 0.34f) / 0.66f);
        }

        private static readonly int[] Body = BodyMuscles();
        private static int[] BodyMuscles() {
            var all = new List<int>();
            for (var i = 0; i < HumanTrait.MuscleFromBone((int)Bone.LeftThumbProximal, 2); i++) if (!HumanTrait.MuscleName[i].Contains("Eye") && !HumanTrait.MuscleName[i].StartsWith("Jaw")) all.Add(i);
            return all.ToArray();
        }
    }
}
