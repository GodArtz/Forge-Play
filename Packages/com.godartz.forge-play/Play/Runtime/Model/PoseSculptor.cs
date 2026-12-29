using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Monta poses num esqueleto de rascunho com as medidas do avatar e as grava como clipe de humanoide, só na memória.
    /// As poses são descritas por onde ficam pés e mãos, em pernas e larguras de ombro, então servem em corpos de proporções diferentes.
    /// Nas direções dos braços x é para fora do corpo, y para cima e z para a frente.
    /// </summary>
    internal sealed partial class PoseSculptor : IDisposable {
        private readonly GameObject _ghost;
        private readonly HumanPoseHandler _handler;
        private readonly Dictionary<Bone, Transform> _bones = new Dictionary<Bone, Transform>();
        private readonly Dictionary<Transform, (Vector3 at, Quaternion turn)> _local = new Dictionary<Transform, (Vector3, Quaternion)>();
        private readonly Dictionary<Bone, Vector3> _at = new Dictionary<Bone, Vector3>();
        private readonly Dictionary<Bone, Quaternion> _turn = new Dictionary<Bone, Quaternion>();
        private readonly Bone[] _spine;
        private HumanPose _pose;
        private readonly Animator _animator;
        /// <summary>Do osso do avatar ao do rascunho.</summary>
        private readonly Dictionary<Transform, Transform> _map = new Dictionary<Transform, Transform>();

        /// <summary>Do quadril ao tornozelo.</summary>
        public float Leg { get; }
        /// <summary>Do ombro ao pulso.</summary>
        public float Arm { get; }
        /// <summary>Do meio do corpo até a articulação do ombro, e quanto o tronco tem para a frente.</summary>
        public float Wide { get; }
        public float Deep { get; }
        /// <summary>Raio aproximado da cabeça e onde ficam os olhos a partir do osso dela.</summary>
        public float Skull { get; }
        public Vector3 Eyes { get; }
        /// <summary>O rosto medido na malha, a partir do osso da cabeça: metade da largura, a ponta do nariz ou focinho e o queixo.</summary>
        public float Cheek { get; private set; }
        public float Snout { get; private set; }
        public float Chin { get; private set; }
        /// <summary>Do pulso à ponta dos dedos.</summary>
        public float Hand { get; }
        /// <summary>Altura dos olhos em pé: a medida dos lugares nas poses de grupo.</summary>
        public float Eye => _at[Bone.Head].y + Eyes.y;
        /// <summary>Raio da coxa, medido na malha: é a altura em que ela descansa no chão.</summary>
        public float Thigh { get; }
        /// <summary>O corpo inteiro virado, com os pés junto.</summary>
        public float Facing { get; set; }

        public PoseSculptor(Animator animator, Vector3 eyes) {
            _animator = animator;
            _ghost = new GameObject("Forge escultor") { hideFlags = HideFlags.HideAndDontSave };
            _ghost.SetActive(false);
            try {
                var needed = new HashSet<Transform>();
                for (var b = Bone.Hips; b < Bone.LastBone; b++)
                    for (var t = animator.GetBoneTransform(b); t != null && t != animator.transform; t = t.parent) needed.Add(t);
                var rest = new Dictionary<string, SkeletonBone>();
                foreach (var b in animator.avatar.humanDescription.skeleton) if (!rest.ContainsKey(b.name)) rest[b.name] = b;
                Copy(animator.transform, _ghost.transform, needed, _map, rest);
                for (var b = Bone.Hips; b < Bone.LastBone; b++) {
                    var t = animator.GetBoneTransform(b);
                    if (t == null || !_map.TryGetValue(t, out var g)) continue;
                    _bones[b] = g;
                    _at[b] = g.position;
                    _turn[b] = g.rotation;
                    _stand[b] = g.localToWorldMatrix;
                }
                _handler = new HumanPoseHandler(animator.avatar, _ghost.transform);
            } catch {
                Dispose();
                throw;
            }
            var spine = new List<Bone>();
            foreach (var b in new[] { Bone.Spine, Bone.Chest, Bone.UpperChest }) if (Has(b)) spine.Add(b);
            _spine = spine.ToArray();
            Leg = Vector3.Distance(_at[Bone.LeftUpperLeg], _at[Bone.LeftLowerLeg]) + Vector3.Distance(_at[Bone.LeftLowerLeg], _at[Bone.LeftFoot]);
            Arm = Vector3.Distance(_at[Bone.LeftUpperArm], _at[Bone.LeftLowerArm]) + Vector3.Distance(_at[Bone.LeftLowerArm], _at[Bone.LeftHand]);
            Wide = Mathf.Abs(_at[Bone.LeftUpperArm].x - _at[Bone.RightUpperArm].x) * 0.5f;
            Deep = Wide * 0.95f;
            Eyes = eyes / Mathf.Max(0.001f, animator.transform.lossyScale.y);
            Thigh = Thick(animator, Bone.LeftUpperLeg, Bone.LeftLowerLeg) ?? Leg * 0.18f;
            Skull = Mathf.Max(Mathf.Abs(Eyes.y) * 1.15f, Wide * 0.7f);
            Hand = Has(Bone.LeftMiddleProximal) ? Vector3.Distance(_at[Bone.LeftHand], _at[Bone.LeftMiddleProximal]) * 2f : Arm * 0.3f;
            Cheek = Skull;
            Snout = Eyes.z + Skull * 0.3f;
            Chin = Eyes.y - Skull * 1.2f;
            Face(animator);
        }

        /// <summary>Do osso à pele, no meio dele. Quase o maior valor: uma fivela não conta.</summary>
        private float? Thick(Animator animator, Bone bone, Bone next) {
            Transform t = animator.GetBoneTransform(bone), end = animator.GetBoneTransform(next);
            var size = t.lossyScale.x / Mathf.Max(0.0001f, animator.transform.lossyScale.x);
            var axis = end.localPosition;
            var far = new List<float>();
            foreach (var r in animator.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                var mesh = r.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var at = Array.IndexOf(r.bones, t);
                var binds = mesh.bindposes;
                if (at < 0 || at >= binds.Length) continue;
                var points = mesh.vertices;
                var weights = mesh.boneWeights;
                for (var i = 0; i < weights.Length; i += 2) {
                    if (weights[i].boneIndex0 != at) continue;
                    var p = binds[at].MultiplyPoint3x4(points[i]);
                    var along = Vector3.Dot(p, axis) / axis.sqrMagnitude;
                    if (along > 0.25f && along < 0.75f) far.Add((p - axis * along).magnitude * size);
                }
            }
            if (far.Count < 12) return null;
            far.Sort();
            return Mathf.Clamp(far[far.Count * 9 / 10], Leg * 0.05f, Leg * 0.35f);
        }

        /// <summary>O contorno do rosto, na altura dos olhos para baixo. O cabelo comprido e as orelhas não contam.</summary>
        private void Face(Animator animator) {
            var head = animator.GetBoneTransform(Bone.Head);
            var turn = Quaternion.Inverse(_turn[Bone.Head]);
            var size = head.lossyScale.x / Mathf.Max(0.0001f, animator.transform.lossyScale.x);
            var all = new List<Vector3>();
            foreach (var r in animator.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                var mesh = r.sharedMesh;
                if (mesh == null || !mesh.isReadable || mesh.blendShapeCount < 5) continue;
                var at = Array.IndexOf(r.bones, head);
                var binds = mesh.bindposes;
                if (at < 0 || at >= binds.Length) continue;
                var points = mesh.vertices;
                var weights = mesh.boneWeights;
                for (var i = 0; i < weights.Length; i++) {
                    if (weights[i].boneIndex0 != at || weights[i].weight0 < 0.6f) continue;
                    var p = Quaternion.Inverse(turn) * binds[at].MultiplyPoint3x4(points[i]) * size;
                    if (p.z > Eyes.z * 0.2f && p.y < Eyes.y + Skull * 0.3f && p.y > Eyes.y - Skull * 3f) all.Add(p);
                }
            }
            if (all.Count < 40) return;
            float At(Func<Vector3, float> of, float part) { var v = all.ConvertAll(p => of(p)); v.Sort(); return v[Mathf.Clamp((int)(v.Count * part), 0, v.Count - 1)]; }
            Cheek = Mathf.Clamp(At(p => Mathf.Abs(p.x), 0.96f), Skull * 0.7f, Skull * 3f);
            Snout = Mathf.Clamp(At(p => p.z, 0.97f), Eyes.z, Eyes.z + Skull * 3f);
            Chin = Mathf.Clamp(At(p => p.y, 0.03f), Eyes.y - Skull * 3f, Eyes.y - Skull * 0.6f);
        }

        private void Copy(Transform from, Transform to, HashSet<Transform> needed, Dictionary<Transform, Transform> map, Dictionary<string, SkeletonBone> rest) {
            foreach (Transform c in from) {
                if (!needed.Contains(c)) continue;
                var g = new GameObject(c.name) { hideFlags = HideFlags.HideAndDontSave }.transform;
                g.SetParent(to, false);
                var known = rest.TryGetValue(c.name, out var r);
                g.localPosition = known ? r.position : c.localPosition;
                g.localRotation = known ? r.rotation : c.localRotation;
                g.localScale = c.localScale;
                _local[g] = (g.localPosition, g.localRotation);
                map[c] = g;
                Copy(c, g, needed, map, rest);
            }
        }

        private bool Has(Bone b) => _bones.ContainsKey(b);
        public Vector3 At(Bone b) => _bones[b].position;
        public Vector3 Rest(Bone b) => _at[b];
        private static Bone Side(Bone left, int side) => side < 0 ? left : (Bone)((int)left + 1);
        private Quaternion Chest => _bones[_spine[_spine.Length - 1]].rotation * Quaternion.Inverse(_turn[_spine[_spine.Length - 1]]);
        private Quaternion Pelvis => _bones[Bone.Hips].rotation * Quaternion.Inverse(_turn[Bone.Hips]);

        /// <summary>Um ponto perto do peito: x para fora, y para cima e z para a frente, a partir do meio dos ombros.</summary>
        public Vector3 NearChest(int side, float x, float y, float z) => (At(Bone.LeftUpperArm) + At(Bone.RightUpperArm)) * 0.5f + Chest * new Vector3(side * x, y, z);
        public Vector3 NearHips(int side, float x, float y, float z) => At(Bone.Hips) + Pelvis * new Vector3(side * x, y, z);
        public Vector3 NearHead(int side, float x, float y, float z) {
            var turn = _bones[Bone.Head].rotation * Quaternion.Inverse(_turn[Bone.Head]);
            return At(Bone.Head) + turn * new Vector3(side * x, y, z);
        }

        // Moldar ---------------------------------------------------------------------

        public void Reset() {
            // O contorno é medido com o corpo em pé: no meio de uma pose, ele a desfaria.
            Outline();
            foreach (var kv in _local) kv.Key.SetLocalPositionAndRotation(kv.Value.at, kv.Value.turn);
            Facing = 0f;
            _touched[0] = _touched[1] = false;
            Twist?.Begin();
            Begin();
        }

        /// <param name="move">Em pernas, a partir de estar em pé.</param>
        /// <param name="turn">x inclina para a frente, y vira, z tomba para a esquerda.</param>
        public void Hips(Vector3 move, Vector3 turn) {
            Twist?.OnHips(ref move, ref turn);
            var t = _bones[Bone.Hips];
            t.SetPositionAndRotation(_at[Bone.Hips] + move * Leg, Quaternion.Euler(turn) * _turn[Bone.Hips]);
        }

        public void Torso(Vector3 turn) {
            Twist?.OnTorso(ref turn);
            var part = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(turn), 1f / _spine.Length);
            var body = Pelvis;
            foreach (var b in _spine) _bones[b].rotation = body * part * Quaternion.Inverse(body) * _bones[b].rotation;
        }

        public void Head(Vector3 turn) {
            Twist?.OnHead(ref turn);
            var body = Chest;
            var whole = Quaternion.Euler(turn);
            if (Has(Bone.Neck)) {
                _bones[Bone.Neck].rotation = body * Quaternion.Slerp(Quaternion.identity, whole, 0.4f) * Quaternion.Inverse(body) * _bones[Bone.Neck].rotation;
                whole = Quaternion.Slerp(Quaternion.identity, whole, 0.6f);
            }
            _bones[Bone.Head].rotation = body * whole * Quaternion.Inverse(body) * _bones[Bone.Head].rotation;
        }

        /// <summary>Leva o pé a um lugar, com o joelho apontado para a frente dele.</summary>
        /// <param name="side">-1 esquerda, 1 direita.</param>
        /// <param name="move">Em pernas a partir de onde o pé fica parado; x é para fora.</param>
        /// <param name="yaw">Ponta para fora.</param>
        /// <param name="tip">Ponta para baixo.</param>
        public void Foot(int side, Vector3 move, float yaw = 6f, float tip = 0f, float knee = float.NaN, float up = 0f) {
            Twist?.OnFoot(side, ref move, ref yaw);
            Bone upper = Side(Bone.LeftUpperLeg, side), lower = Side(Bone.LeftLowerLeg, side), foot = Side(Bone.LeftFoot, side);
            var goal = _at[foot] + new Vector3(side * move.x, move.y, move.z) * Leg;
            var pole = Quaternion.Euler(0f, side * (float.IsNaN(knee) ? yaw : knee), 0f) * new Vector3(0f, up, 1f);
            Bend(upper, lower, foot, goal, pole, Vector3.right);
            _bones[foot].rotation = Quaternion.Euler(0f, side * yaw, 0f) * Quaternion.Euler(tip, 0f, 0f) * _turn[foot];
        }

        /// <summary>Leva o pé a um ponto qualquer, para as poses deitadas e no ar.</summary>
        /// <param name="pole">Para onde o joelho aponta.</param>
        /// <param name="turn">Giro do pé a partir de como ele fica em pé.</param>
        public void FootTo(int side, Vector3 goal, Vector3 pole, Quaternion turn) {
            Bone foot = Side(Bone.LeftFoot, side);
            Bend(Side(Bone.LeftUpperLeg, side), Side(Bone.LeftLowerLeg, side), foot, goal, pole, Vector3.right);
            _bones[foot].rotation = turn * _turn[foot];
        }

        /// <summary>Leva o pulso a um ponto.</summary>
        /// <param name="elbow">Para onde o cotovelo aponta.</param>
        public void Reach(int side, Vector3 goal, Vector3 elbow, Vector3 hand, Vector3 palm, float shrug = 0f) {
            Twist?.OnReach(side, ref elbow, ref hand, ref shrug);
            Bone upper = Side(Bone.LeftUpperArm, side), lower = Side(Bone.LeftLowerArm, side), end = Side(Bone.LeftHand, side);
            Shrug(side, shrug);
            Bend(upper, lower, end, goal, Out(side, elbow), Hinge(side));
            Palm(side, hand, palm);
        }

        /// <summary>Braço e antebraço por direção.</summary>
        public void ArmTo(int side, Vector3 upperWay, Vector3 foreWay, Vector3 palm, float shrug = 0f, Vector3? hand = null) {
            if (Twist != null && Twist.OnArm(this, side, ref upperWay, ref foreWay, ref shrug)) return;
            Bone upper = Side(Bone.LeftUpperArm, side), lower = Side(Bone.LeftLowerArm, side), end = Side(Bone.LeftHand, side);
            Shrug(side, shrug);
            Vector3 a = Out(side, upperWay), b = Out(side, foreWay);
            var hinge = Vector3.Cross(a, b);
            if (hinge.sqrMagnitude < 0.0004f) hinge = Vector3.Cross(a, Chest * Vector3.forward);
            Aim(upper, _at[lower] - _at[upper], Hinge(side), a, hinge);
            Aim(lower, _at[end] - _at[lower], Hinge(side), b, hinge);
            Palm(side, hand ?? foreWay, palm);
        }

        private Vector3 Out(int side, Vector3 v) => (Chest * new Vector3(side * v.x, v.y, v.z)).normalized;
        /// <summary>O eixo em que o cotovelo dobra com os braços abertos: o antebraço vem para a frente.</summary>
        private Vector3 Hinge(int side) => Vector3.Cross(new Vector3(side, 0f, 0f), Vector3.forward);

        private void Shrug(int side, float degrees) {
            var b = Side(Bone.LeftShoulder, side);
            if (degrees == 0f || !Has(b)) return;
            _bones[b].rotation = Quaternion.AngleAxis(side * degrees, Chest * Vector3.forward) * _bones[b].rotation;
        }

        private void Palm(int side, Vector3 way, Vector3 palm) {
            Bone hand = Side(Bone.LeftHand, side), middle = side < 0 ? Bone.LeftMiddleProximal : Bone.RightMiddleProximal;
            var along = Has(middle) ? _at[middle] - _at[hand] : new Vector3(side, 0f, 0f);
            Aim(hand, along, Vector3.down, Out(side, way), Out(side, palm));
        }

        private void Aim(Bone bone, Vector3 restWay, Vector3 restUp, Vector3 way, Vector3 up) =>
            _bones[bone].rotation = Quaternion.LookRotation(way, up) * Quaternion.Inverse(Quaternion.LookRotation(restWay, restUp)) * _turn[bone];

        private void Bend(Bone upper, Bone lower, Bone end, Vector3 goal, Vector3 pole, Vector3 restHinge) {
            var from = At(upper);
            float a = Vector3.Distance(_at[upper], _at[lower]), b = Vector3.Distance(_at[lower], _at[end]);
            var way = goal - from;
            // Nunca esticado de todo: o joelho e o cotovelo travados parecem de boneco.
            var far = Mathf.Clamp(way.magnitude, Mathf.Abs(a - b) + 0.05f * a, (a + b) * 0.997f);
            way = way.normalized;
            var out_ = Vector3.ProjectOnPlane(pole, way).normalized;
            if (out_ == Vector3.zero) out_ = Vector3.ProjectOnPlane(Vector3.up, way).normalized;
            var cos = Mathf.Clamp((a * a + far * far - b * b) / (2f * a * far), -1f, 1f);
            var joint = from + way * (a * cos) + out_ * (a * Mathf.Sqrt(1f - cos * cos));
            var hinge = -Vector3.Cross(way, out_);
            Aim(upper, _at[lower] - _at[upper], restHinge, joint - from, hinge);
            Aim(lower, _at[end] - _at[lower], restHinge, from + way * far - joint, hinge);
        }

        /// <summary>A pose num momento só, para pôr num corpo parado, sem clipe nem Animator.</summary>
        public HumanPose Strike(PoseRecipe recipe, float at, bool flip) {
            Reset();
            recipe.shape(this, at);
            if (!recipe.seal) Free();
            // Uma pose só: o selo tem um lugar só.
            Track = Seal != null && recipe.seal ? new SealTrack(1) : null;
            if (Track != null) Record(Track, 0, flip);
            _handler.GetHumanPose(ref _pose);
            Read();
            var turn = Quaternion.Euler(0f, Facing, 0f);
            var pose = new HumanPose { bodyPosition = turn * _pose.bodyPosition, bodyRotation = turn * _pose.bodyRotation, muscles = (float[])_pose.muscles.Clone() };
            if (!flip) return pose;
            for (var i = 0; i < pose.muscles.Length; i++) pose.muscles[i] = Mirrored(i);
            var q = pose.bodyRotation;
            pose.bodyRotation = new Quaternion(q.x, -q.y, -q.z, q.w);
            pose.bodyPosition.x = -pose.bodyPosition.x;
            return pose;
        }

        /// <summary>A pose pronta osso por osso, para a pose manual segurar num corpo que anda.</summary>
        internal PoseShot Shot(PoseRecipe recipe) {
            Twist = null;
            Strike(recipe, recipe.moves ? 0f : 0.25f, false);
            var shot = new PoseShot { rig = _animator.avatar, hips = _bones[Bone.Hips].localPosition };
            foreach (var b in _bones) shot.turns[b.Key] = b.Value.localRotation;
            return shot;
        }

        // Gravar ---------------------------------------------------------------------

        /// <summary>Um clipe que se repete, com a pose calculada em vários momentos dele.</summary>
        /// <param name="flip">A mesma pose vista no espelho: o que era do lado esquerdo passa para o direito.</param>
        public AnimationClip Bake(string name, float seconds, int frames, Action<PoseSculptor, float> shape, bool flip = false) {
            var body = HumanTrait.MuscleFromBone((int)Bone.LeftThumbProximal, 2);
            var names = new List<string>();
            var from = new List<int>();
            for (var i = 0; i < body; i++) {
                var n = HumanTrait.MuscleName[i];
                if (n.Contains("Eye") || n.StartsWith("Jaw")) continue;
                names.Add(n);
                from.Add(i);
            }
            var values = new float[names.Count + 7][];
            for (var i = 0; i < values.Length; i++) values[i] = new float[frames + 1];
            var before = Quaternion.identity;
            Track = Seal != null ? new SealTrack(frames) : null;
            for (var f = 0; f < frames; f++) {
                Reset();
                shape(this, f / (float)frames);
                if (Track == null) Free(); else Record(Track, f, flip);
                _handler.GetHumanPose(ref _pose);
                if (f == frames / 4) Read();
                var turn = Quaternion.Euler(0f, Facing, 0f);
                var at = turn * _pose.bodyPosition;
                var q = turn * _pose.bodyRotation;
                if (f > 0 && Quaternion.Dot(q, before) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                before = q;
                if (flip) {
                    at.x = -at.x;
                    q = new Quaternion(q.x, -q.y, -q.z, q.w);
                }
                for (var i = 0; i < names.Count; i++) values[i][f] = flip ? Mirrored(from[i]) : _pose.muscles[from[i]];
                for (var i = 0; i < 3; i++) values[names.Count + i][f] = at[i];
                for (var i = 0; i < 4; i++) values[names.Count + 3 + i][f] = q[i];
            }
            foreach (var v in values) v[frames] = v[0];
            foreach (var n in new[] { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" }) names.Add(n);
            var clip = Write(name, seconds, names, values, true);
            _inClip[clip] = Rested;
            return clip;
        }

        /// <summary>O músculo do outro lado do corpo; os do meio trocam de sentido.</summary>
        private float Mirrored(int muscle) {
            var n = HumanTrait.MuscleName[muscle];
            if (n.EndsWith("Left-Right")) return -_pose.muscles[muscle];
            var other = n.StartsWith("Left ") ? "Right " + n.Substring(5) : n.StartsWith("Right ") ? "Left " + n.Substring(6) : null;
            return _pose.muscles[other == null ? muscle : Array.IndexOf(HumanTrait.MuscleName, other)];
        }

        /// <summary>Os dedos das duas mãos. O tempo do clipe é quanto da forma aparece: em 0 a mão está relaxada.</summary>
        public static AnimationClip Fingers(HandShape left, HandShape right) {
            var names = new List<string>();
            var values = new List<float[]>();
            var fingers = new[] { "Thumb", "Index", "Middle", "Ring", "Little" };
            for (var side = 0; side < 2; side++) {
                var hand = side == 0 ? left : right;
                for (var f = 0; f < 5; f++) {
                    for (var k = 0; k < 3; k++) {
                        names.Add($"{(side == 0 ? "Left" : "Right")}Hand.{fingers[f]}.{k + 1} Stretched");
                        values.Add(new[] { HandShape.Relaxed.Curl(f, k), hand.Curl(f, k) });
                    }
                    names.Add($"{(side == 0 ? "Left" : "Right")}Hand.{fingers[f]}.Spread");
                    values.Add(new[] { HandShape.Relaxed.spread[f], hand.spread[f] });
                }
            }
            return Write("Mãos", 1f, names, values.ToArray(), false);
        }

        private static AnimationClip Write(string name, float seconds, List<string> names, float[][] values, bool loop) {
            var clip = new AnimationClip { name = name, frameRate = 60f, hideFlags = HideFlags.HideAndDontSave };
            var bindings = new EditorCurveBinding[names.Count];
            var curves = new AnimationCurve[names.Count];
            for (var i = 0; i < names.Count; i++) {
                bindings[i] = EditorCurveBinding.FloatCurve("", typeof(Animator), names[i]);
                var v = values[i];
                var last = v.Length - 1;
                var step = seconds / last;
                var keys = new Keyframe[v.Length];
                for (var k = 0; k < keys.Length; k++) {
                    float a = k > 0 ? v[k - 1] : loop ? v[last - 1] : v[0], b = k < last ? v[k + 1] : loop ? v[1] : v[last];
                    var slope = !loop && (k == 0 || k == last) ? (v[last] - v[0]) / seconds : (b - a) / (2f * step);
                    keys[k] = new Keyframe(k * step, v[k], slope, slope);
                }
                curves[i] = new AnimationCurve(keys);
            }
            AnimationUtility.SetEditorCurves(clip, bindings, curves);
            var set = AnimationUtility.GetAnimationClipSettings(clip);
            set.loopTime = loop;
            // O corpo fica onde a pose diz, em vez de virar deslocamento do avatar.
            set.loopBlendOrientation = set.loopBlendPositionY = set.loopBlendPositionXZ = true;
            set.keepOriginalOrientation = set.keepOriginalPositionY = set.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, set);
            return clip;
        }

        public void Dispose() {
            _handler?.Dispose();
            if (_ghost != null) Object.DestroyImmediate(_ghost);
        }
    }

    /// <summary>Uma forma de mão: 1 é o dedo esticado e -1 todo fechado.</summary>
    public sealed class HandShape {
        public readonly string name;
        private readonly float[] _curl;
        public readonly float[] spread;
        /// <summary>Quanto as duas últimas juntas fecham além da primeira.</summary>
        private readonly float _hook;
        /// <summary>Cada junta por si, quando a forma foi medida num avatar.</summary>
        private float[] _joints;

        public HandShape(string name, float[] curl, float[] spread = null, float hook = 0f) {
            this.name = name;
            _curl = curl;
            this.spread = spread ?? new float[5];
            _hook = hook;
        }

        public float Curl(int finger, int joint) => _joints != null ? _joints[finger * 3 + joint] : joint == 0 || finger == 0 ? _curl[finger] : _curl[finger] - _hook;

        /// <summary>Uma pegada de placa: quatro dedos retos e o polegar onde ele não a atravessa.</summary>
        internal static HandShape Grip(float curl, float spread, float root, float tip) {
            var all = new float[15];
            for (var i = 0; i < 15; i++) all[i] = i == 0 ? root : i < 3 ? tip : curl;
            return new HandShape("Selo", new float[5], new[] { spread, 0f, 0f, 0f, 0f }) { _joints = all };
        }

        /// <summary>A mesma mão com cada dedo um pouco diferente do outro: o indicador mais solto, o mínimo mais dobrado e mais aberto.</summary>
        internal HandShape Fanned(float much) {
            var all = new float[15];
            for (var f = 0; f < 5; f++) for (var k = 0; k < 3; k++)
                all[f * 3 + k] = Curl(f, k) + (f == 0 ? 0f : (k == 0 ? new[] { 0.1f, -0.02f, -0.12f, -0.26f }[f - 1] : new[] { -0.12f, -0.24f, -0.34f, -0.46f }[f - 1]) * much);
            var open = (float[])spread.Clone();
            for (var f = 1; f < 5; f++) open[f] += new[] { -0.35f, 0f, 0.25f, 0.55f }[f - 1] * much;
            return new HandShape(name, new float[5], open) { _joints = all };
        }

        /// <summary>Dedos moldados ao que tocam, junta por junta.</summary>
        internal static HandShape Molded(float[] joints, float[] spread) => new HandShape("Apoiada", new float[5], spread) { _joints = joints };

        public static readonly HandShape Relaxed = new HandShape("Relaxada", new[] { 0.25f, 0.45f, 0.35f, 0.25f, 0.2f }, null, 0.15f);
        public static readonly HandShape[] All = {
            Relaxed,
            new HandShape("Aberta", new[] { 0.7f, 0.85f, 0.85f, 0.85f, 0.85f }, new[] { 0.4f, -0.5f, 0f, 0.4f, 0.8f }),
            new HandShape("Reta", new[] { 0.3f, 0.8f, 0.8f, 0.8f, 0.8f }, new[] { -0.5f, 0.3f, 0f, -0.2f, -0.5f }),
            new HandShape("Punho", new[] { -0.7f, -0.95f, -0.95f, -0.95f, -0.95f }),
            new HandShape("Apontar", new[] { -0.6f, 0.85f, -0.95f, -0.95f, -0.95f }),
            new HandShape("Paz", new[] { -0.7f, 0.85f, 0.85f, -0.95f, -0.95f }, new[] { 0f, -0.9f, 0.4f, 0f, 0f }),
            new HandShape("Rock", new[] { -0.6f, 0.85f, -0.95f, -0.95f, 0.85f }, new[] { 0f, -0.3f, 0f, 0f, 0.6f }),
            new HandShape("Joinha", new[] { 0.95f, -0.95f, -0.95f, -0.95f, -0.95f }, new[] { 0.6f, 0f, 0f, 0f, 0f }),
            new HandShape("Arma", new[] { 0.8f, 0.85f, -0.95f, -0.95f, -0.95f }),
            new HandShape("Coração", new[] { 0.6f, 0.35f, 0.3f, 0.3f, 0.3f }, null, 0.5f),
            new HandShape("Garra", new[] { 0.2f, 0.7f, 0.7f, 0.7f, 0.7f }, new[] { 0.5f, -0.6f, 0f, 0.5f, 0.9f }, 1.1f)
        };

        public static int Find(string name) => Array.FindIndex(All, h => h.name == name);
    }
}
