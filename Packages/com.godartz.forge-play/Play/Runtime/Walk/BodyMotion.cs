using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Corpo em movimento: passos, pulo, queda, pouso, agachar e deitar.
    /// Os clipes proxy_* do SDK são só uma pose parada: os de verdade existem só dentro do jogo. Aqui a pose sai, a cada quadro,
    /// da velocidade e da altura que aconteceram, por isso nada espera o fim de uma animação para responder.
    /// Entra entre a camada Base e as outras, e cede o lugar quando a Base toca animações próprias do avatar.
    /// </summary>
    internal sealed class BodyMotion : IDisposable {
        private const float Gravity = 9.81f, MinSpeed = 0.05f;
        private const string ProxyFolder = "Packages/com.vrchat.avatars/Samples/AV3 Demo Assets/Animation/ProxyAnim/";

        /// <summary>Poses paradas do SDK que esta classe substitui.</summary>
        private static readonly string[] Replaced = {
            "proxy_stand_still", "proxy_walk_", "proxy_run_", "proxy_sprint_", "proxy_strafe_", "proxy_crouch_", "proxy_low_crawl_",
            "proxy_fall_", "proxy_land"
        };
        private static readonly string[] Muscles = HumanTrait.MuscleName;

        /// <summary>
        /// Um jeito de andar. "n" é a velocidade comparada ao tamanho da perna: uma perna curta a 2 m/s precisa trotar, uma comprida só anda.
        /// Comprimentos em relação à perna, ângulos em graus.
        /// </summary>
        private struct Gait {
            public float n, stride; // distância de um ciclo, com dois passos
            public float duty;      // parte do ciclo com o pé no chão
            public float lift, drop, bob, lean, arms, elbow;

            public static Gait Lerp(Gait a, Gait b, float t) => new Gait {
                stride = Mathf.Lerp(a.stride, b.stride, t), duty = Mathf.Lerp(a.duty, b.duty, t), lift = Mathf.Lerp(a.lift, b.lift, t),
                drop = Mathf.Lerp(a.drop, b.drop, t), bob = Mathf.Lerp(a.bob, b.bob, t), lean = Mathf.Lerp(a.lean, b.lean, t),
                arms = Mathf.Lerp(a.arms, b.arms, t), elbow = Mathf.Lerp(a.elbow, b.elbow, t)
            };
        }

        // Ritmo medido em gravações do jogo: a 2 m/s um trote solto de 0,9 s por ciclo, a 4 m/s uma corrida de 0,7 s.
        private static readonly Gait[] Gaits = {
            new Gait { n = 0f, stride = 0.6f, duty = 0.64f, lift = 0.05f, drop = 0.02f, bob = 0.004f, lean = 1f, arms = 5f, elbow = 14f },
            new Gait { n = 0.3f, stride = 1.35f, duty = 0.58f, lift = 0.12f, drop = 0.05f, bob = 0.012f, lean = 2f, arms = 14f, elbow = 30f },
            new Gait { n = 0.65f, stride = 2.4f, duty = 0.42f, lift = 0.24f, drop = 0.085f, bob = 0.022f, lean = 3f, arms = 24f, elbow = 66f },
            new Gait { n = 0.95f, stride = 3.5f, duty = 0.3f, lift = 0.34f, drop = 0.1f, bob = 0.034f, lean = 4f, arms = 30f, elbow = 84f },
            new Gait { n = 1.4f, stride = 4.3f, duty = 0.26f, lift = 0.44f, drop = 0.11f, bob = 0.04f, lean = 8f, arms = 38f, elbow = 90f },
            new Gait { n = 1.9f, stride = 5.6f, duty = 0.205f, lift = 0.54f, drop = 0.115f, bob = 0.045f, lean = 12f, arms = 46f, elbow = 94f }
        };

        /// <summary>Corpo no ar. Deslocamento de cada pé em relação a estar em pé, em pernas; ponta do pé para baixo, em graus.</summary>
        private struct Flight {
            public Vector2 lead, trail; // x = para a frente, y = para cima
            public float leadTip, trailTip, lean, spread, reach, elbow;

            public static Flight Lerp(Flight a, Flight b, float t) => new Flight {
                lead = Vector2.Lerp(a.lead, b.lead, t), trail = Vector2.Lerp(a.trail, b.trail, t),
                leadTip = Mathf.Lerp(a.leadTip, b.leadTip, t), trailTip = Mathf.Lerp(a.trailTip, b.trailTip, t), lean = Mathf.Lerp(a.lean, b.lean, t),
                spread = Mathf.Lerp(a.spread, b.spread, t), reach = Mathf.Lerp(a.reach, b.reach, t), elbow = Mathf.Lerp(a.elbow, b.elbow, t)
            };
        }

        private static readonly Flight
            Push = new Flight { lead = new Vector2(0f, 0.04f), trail = new Vector2(-0.12f, 0.07f), leadTip = 30f, trailTip = 36f, lean = -3f, spread = 10f, reach = 22f, elbow = 25f },
            Tuck = new Flight { lead = new Vector2(0.15f, 0.3f), trail = new Vector2(-0.08f, 0.21f), leadTip = 14f, trailTip = 30f, lean = 9f, spread = 24f, reach = 14f, elbow = 38f },
            Reach = new Flight { lead = new Vector2(0.06f, 0.05f), trail = new Vector2(-0.04f, 0.03f), leadTip = 8f, trailTip = 14f, lean = 4f, spread = 18f, reach = 4f, elbow = 24f },
            Plunge = new Flight { lead = new Vector2(0.14f, 0.2f), trail = new Vector2(-0.14f, 0.12f), leadTip = 16f, trailTip = 26f, lean = 12f, spread = 70f, reach = 10f, elbow = 30f };

        private sealed class Leg {
            public Transform upper, foot;
            public Limb limb;
            public Vector3 rest;
            public Quaternion flat;
            /// <summary>Do tornozelo até onde os dedos dobram.</summary>
            public Vector3 ball;
            public float phase;
        }

        private struct Pose : IAnimationJob {
            [ReadOnly] public NativeArray<MuscleHandle> handles;
            [ReadOnly] public NativeArray<float> muscles;
            /// <summary>Posição (3) e giro (4) do corpo.</summary>
            [ReadOnly] public NativeArray<float> body;

            public void ProcessRootMotion(AnimationStream stream) { }
            public void ProcessAnimation(AnimationStream stream) {
                if (!stream.isHumanStream) return;
                var h = stream.AsHuman();
                for (var i = 0; i < handles.Length; i++) h.SetMuscle(handles[i], muscles[i]);
                h.bodyLocalPosition = new Vector3(body[0], body[1], body[2]);
                h.bodyLocalRotation = new Quaternion(body[3], body[4], body[5], body[6]);
            }
        }

        private readonly Animator _animator;
        private readonly ParamStore _params;
        private readonly AnimatorControllerPlayable _base;
        private readonly List<AnimatorClipInfo> _clips = new List<AnimatorClipInfo>();
        private readonly Dictionary<AnimationClip, bool> _known = new Dictionary<AnimationClip, bool>();

        private GameObject _ghost;
        private HumanPoseHandler _handler;
        private readonly Dictionary<HumanBodyBones, Transform> _bones = new Dictionary<HumanBodyBones, Transform>();
        private readonly Transform _hips, _neck, _head;
        private readonly Limb _armL, _armR;
        private readonly Transform[] _spine;
        private readonly Leg[] _legs;
        private readonly HumanPose _stand, _crouch, _prone;
        private HumanPose _work, _out;
        private readonly float _length, _ground;

        private NativeArray<MuscleHandle> _handles;
        private NativeArray<float> _values, _body;
        private readonly int[] _index;
        private readonly AvatarMask _mask;

        private Vector2 _dir, _before, _push;
        private float _amp, _phase = 0.25f, _air, _lastFall, _drop, _dropSpeed, _turn, _swing, _pace, _armsAhead;
        private bool _wasGrounded = true, _rose, _leftLeads, _nextLeft;

        public AnimationScriptPlayable Playable { get; }
        public AvatarMask Mask => _mask;
        /// <summary>Quanto do corpo está com esta classe; o resto é da animação do avatar.</summary>
        public float Weight { get; private set; } = 1f;
        /// <summary>Onde a cabeça estaria só pela postura, sem o balanço dos passos, no espaço do avatar e em metros.</summary>
        public Vector3 HeadAt { get; private set; }

        public BodyMotion(Animator animator, ParamStore parameters, PlayableGraph graph, AnimatorControllerPlayable baseLayer) {
            _animator = animator;
            _params = parameters;
            _base = baseLayer;
            try {
                MakeGhost();
                _hips = Bone(HumanBodyBones.Hips);
                _neck = Bone(HumanBodyBones.Neck);
                _head = Bone(HumanBodyBones.Head);
                var spine = new List<Transform>();
                foreach (var b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest }) if (Bone(b) != null) spine.Add(Bone(b));
                _spine = spine.ToArray();

                _stand = Load("proxy_stand_still", true);
                _crouch = Load("proxy_crouch_still", false);
                _prone = Load("proxy_low_crawl_still", false);
                _work = new HumanPose { muscles = new float[HumanTrait.MuscleCount] };
                _armL = MakeLimb(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, "Left Forearm Stretch");
                _armR = MakeLimb(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, "Right Forearm Stretch");
                var left = MakeLimb(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, "Left Lower Leg Stretch");
                var right = MakeLimb(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, "Right Lower Leg Stretch");
                Apply(_stand, _stand, 0f);
                _legs = new[] {
                    MakeLeg(left, 0f), MakeLeg(right, 0.5f)
                };
                _length = left.Length;
                // Os dois pés partem da mesma altura, mesmo que a pose parada tenha um joelho mais dobrado.
                _ground = Mathf.Min(_legs[0].rest.y, _legs[1].rest.y);
                foreach (var l in _legs) l.rest.y = _ground;
                Ball(_legs[0], HumanBodyBones.LeftToes);
                Ball(_legs[1], HumanBodyBones.RightToes);

                var all = new MuscleHandle[MuscleHandle.muscleHandleCount];
                MuscleHandle.GetMuscleHandles(all);
                var handles = new List<MuscleHandle>();
                var index = new List<int>();
                foreach (var h in all) {
                    // Dedos, olhos e mandíbula são de outras camadas.
                    var i = Array.IndexOf(Muscles, h.name);
                    if (i < 0 || i >= HumanTrait.MuscleFromBone((int)HumanBodyBones.LeftThumbProximal, 2) || h.name.Contains("Eye") || h.name.StartsWith("Jaw")) continue;
                    handles.Add(h);
                    index.Add(i);
                }
                _index = index.ToArray();
                _handles = new NativeArray<MuscleHandle>(handles.ToArray(), Allocator.Persistent);
                _values = new NativeArray<float>(_index.Length, Allocator.Persistent);
                _body = new NativeArray<float>(7, Allocator.Persistent);
                _mask = new AvatarMask { name = "Forge corpo", hideFlags = HideFlags.HideAndDontSave };
                foreach (var p in new[] { AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers, AvatarMaskBodyPart.LeftFootIK, AvatarMaskBodyPart.RightFootIK, AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK })
                    _mask.SetHumanoidBodyPartActive(p, false);
                Playable = AnimationScriptPlayable.Create(graph, new Pose { handles = _handles, muscles = _values, body = _body });
                Tick(0f);
            } catch {
                Dispose();
                throw;
            }
        }

        // Esqueleto de rascunho --------------------------------------------------

        /// <summary>Cópia só dos ossos do corpo, para calcular poses sem tocar no avatar.</summary>
        private void MakeGhost() {
            var root = _animator.transform;
            var needed = new HashSet<Transform>();
            for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++)
                for (var t = _animator.GetBoneTransform(b); t != null && t != root; t = t.parent) needed.Add(t);
            _ghost = new GameObject("Forge rascunho") { hideFlags = HideFlags.HideAndDontSave };
            _ghost.SetActive(false);
            var map = new Dictionary<Transform, Transform>();
            Copy(root, _ghost.transform, needed, map);
            _handler = new HumanPoseHandler(_animator.avatar, _ghost.transform);
            for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++) {
                var t = _animator.GetBoneTransform(b);
                if (t != null && map.TryGetValue(t, out var g)) _bones[b] = g;
            }
        }

        private static void Copy(Transform from, Transform to, HashSet<Transform> needed, Dictionary<Transform, Transform> map) {
            foreach (Transform c in from) {
                if (!needed.Contains(c)) continue;
                var g = new GameObject(c.name) { hideFlags = HideFlags.HideAndDontSave }.transform;
                g.SetParent(to, false);
                g.localPosition = c.localPosition;
                g.localRotation = c.localRotation;
                g.localScale = c.localScale;
                map[c] = g;
                Copy(c, g, needed, map);
            }
        }

        private Transform Bone(HumanBodyBones b) => _bones.TryGetValue(b, out var t) ? t : null;

        private Limb MakeLimb(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, string stretch) {
            var i = Array.IndexOf(Muscles, stretch);
            return new Limb(Bone(upper), Bone(lower), Bone(end), v => {
                Apply(_stand, _stand, 0f);
                _work.muscles[i] = v;
                _handler.SetHumanPose(ref _work);
            });
        }

        private static Leg MakeLeg(Limb limb, float phase) =>
            new Leg { limb = limb, upper = limb.upper, foot = limb.end, phase = phase, rest = limb.end.position, flat = limb.end.rotation };

        /// <summary>O braço medido, para quem precisa dobrá-lo no avatar.</summary>
        public Limb ArmOf(bool left) => left ? _armL : _armR;

        private void Ball(Leg l, HumanBodyBones toes) {
            var t = Bone(toes);
            var to = t != null ? t.position - l.foot.position : Vector3.forward * (0.22f * _length);
            l.ball = new Vector3(0f, -_ground, Mathf.Max(0f, to.z));
        }

        /// <summary>Pose parada do SDK; com "even" os dois lados ficam iguais, para o passo não mancar.</summary>
        private static HumanPose Load(string clip, bool even) {
            var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(ProxyFolder + clip + ".anim");
            if (source == null) throw new InvalidOperationException("Pose do SDK não encontrada: " + clip);
            var pose = new HumanPose { muscles = new float[HumanTrait.MuscleCount], bodyRotation = Quaternion.identity };
            var q = new Vector4(0f, 0f, 0f, 1f);
            foreach (var b in AnimationUtility.GetCurveBindings(source)) {
                var v = AnimationUtility.GetEditorCurve(source, b).Evaluate(0f);
                switch (b.propertyName) {
                    case "RootT.x": pose.bodyPosition.x = v; break;
                    case "RootT.y": pose.bodyPosition.y = v; break;
                    case "RootT.z": pose.bodyPosition.z = v; break;
                    case "RootQ.x": q.x = v; break;
                    case "RootQ.y": q.y = v; break;
                    case "RootQ.z": q.z = v; break;
                    case "RootQ.w": q.w = v; break;
                    default:
                        var i = Array.IndexOf(Muscles, b.propertyName);
                        if (i >= 0) pose.muscles[i] = v;
                        break;
                }
            }
            pose.bodyPosition.y -= AnimationUtility.GetAnimationClipSettings(source).level;
            q.Normalize();
            pose.bodyRotation = new Quaternion(q.x, q.y, q.z, q.w);
            if (!even) return pose;
            pose.bodyRotation = Quaternion.identity;
            for (var i = 0; i < Muscles.Length; i++) {
                if (Muscles[i].Contains("Left-Right")) pose.muscles[i] = 0f;
                if (!Muscles[i].StartsWith("Left ")) continue;
                var r = Array.IndexOf(Muscles, "Right " + Muscles[i].Substring(5));
                if (r >= 0) pose.muscles[i] = pose.muscles[r] = (pose.muscles[i] + pose.muscles[r]) * 0.5f;
            }
            return pose;
        }

        private void Apply(HumanPose a, HumanPose b, float t) {
            for (var i = 0; i < _work.muscles.Length; i++) _work.muscles[i] = Mathf.Lerp(a.muscles[i], b.muscles[i], t);
            _work.bodyPosition = Vector3.Lerp(a.bodyPosition, b.bodyPosition, t);
            _work.bodyRotation = Quaternion.Slerp(a.bodyRotation, b.bodyRotation, t);
            _handler.SetHumanPose(ref _work);
        }

        private static void Turn(Transform t, float degrees, Vector3 axis) {
            if (t != null && degrees != 0f) t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation;
        }

        // A cada quadro ----------------------------------------------------------

        public void Tick(float dt) {
            Weight = Share();
            var scale = Mathf.Max(0.001f, _animator.transform.lossyScale.y);
            var leg = _length * scale;
            var speed = new Vector2(_params.Get(BuiltinParams.VelocityX), _params.Get(BuiltinParams.VelocityZ));
            var fall = _params.Get(BuiltinParams.VelocityY);
            var grounded = _params.Get(BuiltinParams.Grounded) != 0f;
            var upright = _params.Get(BuiltinParams.Upright);
            var v = speed.magnitude;
            var moving = v > MinSpeed;

            // Passos: a fase anda com a distância percorrida, então a cadência segue o deslocamento de verdade.
            var n = v / Mathf.Sqrt(Gravity * leg);
            if (moving) {
                // Quem freia de repente não troca de jeito de andar no meio do passo.
                _pace = _amp < 0.05f ? n : Mathf.Lerp(_pace, n, Ease(dt, 0.08f));
            }
            var gait = At(_pace);
            var low = Mathf.Clamp01(Mathf.InverseLerp(1f, BodyStates.CrouchUpright, upright));
            var prone = Mathf.Clamp01(Mathf.InverseLerp(BodyStates.CrouchUpright, BodyStates.ProneUpright, upright));
            if (moving) {
                if (_amp < 0.05f && grounded) {
                    // Sai do repouso com um pé no meio do apoio e o outro já no ar, alternando o lado.
                    _phase = gait.duty * 0.5f + (_nextLeft ? 0.5f : 0f);
                    _nextLeft = !_nextLeft;
                    _dir = speed / v;
                }
                _dir = Vector2.Lerp(_dir, speed / v, Ease(dt, 0.045f));
            }
            _amp = Mathf.Lerp(_amp, moving ? 1f : 0f, Ease(dt, moving ? 0.05f : 0.08f));
            if (_amp < 0.002f) _amp = 0f;
            _swing = Mathf.Lerp(_swing, _amp, Ease(dt, 0.08f));
            if (_swing < 0.002f) _swing = 0f;
            var side = _dir.sqrMagnitude > 0f ? Mathf.Abs(_dir.x) / _dir.magnitude : 0f;
            gait.stride *= Mathf.Lerp(1f, 0.92f, side * side) * Mathf.Lerp(1f, 0.85f, Mathf.Clamp01(-_dir.y)) * Mathf.Lerp(1f, 0.85f, low);
            gait.lift *= 1f - 0.45f * low;
            var stride = Mathf.Lerp(gait.stride, 0.9f, prone);
            if (grounded) _phase = Mathf.Repeat(_phase + v * dt / (stride * leg), 1f);

            _turn = Mathf.Lerp(_turn, Heading(_dir) * _amp * (1f - 0.35f * low) * (1f - prone), Ease(dt, 0.07f));

            _armsAhead = Mathf.Lerp(_armsAhead, (Quaternion.AngleAxis(-_turn, Vector3.up) * new Vector3(_dir.x, 0f, _dir.y)).z, Ease(dt, 0.08f));

            // Inclina um pouco para o lado em que acelera.
            if (dt > 0f) _push = Vector2.Lerp(_push, Vector2.ClampMagnitude((speed - _before) / dt, 40f), Ease(dt, 0.1f));
            _before = speed;

            Fly(grounded, fall, leg, v, dt);
            Build(gait, low, prone, fall, _pace, scale);
        }

        /// <summary>
        /// Para que lado o corpo vira, em graus, com a cabeça olhando para a frente. De lado o quadril acompanha o movimento
        /// e as pernas se cruzam; na diagonal para trás vira ao contrário, para recuar de costas.
        /// </summary>
        private static float Heading(Vector2 dir) {
            if (dir.sqrMagnitude < 1e-4f) return 0f;
            var angle = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            var off = Mathf.Abs(angle);
            return Mathf.Sign(angle) * 0.6f * Mathf.Lerp(off, off - 180f, Mathf.SmoothStep(0f, 1f, (off - 95f) / 30f));
        }

        /// <summary>Ar e pouso.</summary>
        private void Fly(bool grounded, float fall, float leg, float v, float dt) {
            if (grounded && !_wasGrounded) {
                // O impacto vira velocidade do quadril para baixo, que os joelhos freiam: queda maior, flexão maior.
                var stiff = Stiffness(leg);
                var hit = Mathf.Max(0f, -_lastFall - 0.5f) * (v > MinSpeed ? 0.75f : 1f);
                _dropSpeed = Mathf.Max(_dropSpeed, Mathf.Min(hit, 0.5f * leg * stiff * 2.718f));
                // Quem cai andando toca o chão com o pé que vinha à frente.
                _phase = _leftLeads ? 0.06f : 0.56f;
            } else if (!grounded && _wasGrounded) {
                _rose = fall > 0.1f;
                _leftLeads = _amp > 0.1f ? _phase > 0.5f : _nextLeft;
            }
            if (!grounded) { _lastFall = fall; _rose |= fall > 0.1f; }
            _wasGrounded = grounded;
            _air = Mathf.MoveTowards(_air, grounded ? 0f : 1f, dt / (grounded ? 0.07f : 0.06f));

            // Mola sem balanço, pela conta exata: igual a 30 ou a 120 quadros por segundo.
            var w = Stiffness(leg);
            var j = _dropSpeed + w * _drop;
            var e = Mathf.Exp(-w * dt);
            _drop = (_drop + j * dt) * e;
            _dropSpeed = (_dropSpeed - w * j * dt) * e;
            if (_drop < 1e-4f && _dropSpeed < 1e-3f) _drop = _dropSpeed = 0f;
        }

        private static float Stiffness(float leg) => 2.9f * Mathf.Sqrt(Gravity / leg);
        private static float Ease(float dt, float time) => 1f - Mathf.Exp(-dt / time);

        private static Gait At(float n) {
            for (var i = 1; i < Gaits.Length; i++)
                if (n < Gaits[i].n) return Gait.Lerp(Gaits[i - 1], Gaits[i], (n - Gaits[i - 1].n) / (Gaits[i].n - Gaits[i - 1].n));
            return Gaits[Gaits.Length - 1];
        }

        private Flight InAir(float fall, float leg) {
            var f = Reach;
            if (_rose) {
                // Subindo recolhe as pernas; perdendo altura estica para o chão.
                f = fall > 0f ? Flight.Lerp(Tuck, Push, Mathf.SmoothStep(0f, 1f, (fall - 0.6f) / 2.2f))
                    : Flight.Lerp(Tuck, Reach, Mathf.SmoothStep(0f, 1f, -fall / 2.4f));
            }
            return Flight.Lerp(f, Plunge, Mathf.SmoothStep(0f, 1f, (-fall - 6f) / 8f));
        }

        private void Build(Gait g, float low, float prone, float fall, float n, float scale) {
            if (prone > 0f) Apply(_crouch, _prone, prone); else Apply(_stand, _crouch, low);
            HeadAt = (_head != null ? _head.position : _hips.position) * scale;

            var l = _length;
            var feet = 1f - prone; // deitado os pés não sustentam o corpo
            var a = _amp * feet;
            var air = Mathf.SmoothStep(0f, 1f, _air) * feet;
            var step = a * (1f - air);
            var flight = InAir(fall, l);
            var drop = Mathf.Min(_drop / scale, 0.5f * l) * feet * (1f - 0.6f * low);
            var along = new Vector3(_dir.x, 0f, _dir.y);
            var heading = Quaternion.AngleAxis(_turn, Vector3.up);
            var across = heading * Vector3.right;
            var forward = Mathf.Clamp((Quaternion.Inverse(heading) * along).z, -1f, 1f);
            var half = g.stride * g.duty * 0.5f * l;
            var p = _phase;
            var beat = Mathf.Cos(p * 2f * Mathf.PI); // 1 com o pé esquerdo à frente

            // Onde os pés devem ficar, antes de mexer no quadril.
            var target = new Vector3[2];
            var tilt = new Quaternion[2];
            for (var i = 0; i < 2; i++) {
                var leg = _legs[i];
                var still = leg.foot.position;
                still.y = Mathf.Max(still.y, _ground * Mathf.Lerp(1f, 0.3f, prone));
                Step(Mathf.Repeat(p + leg.phase, 1f), g, along, forward, half, out var at, out var tip);
                // Calcanhar no ar: o pé gira na ponta, que fica parada no chão.
                if (tip > 0f) at += heading * (leg.ball - Quaternion.AngleAxis(tip, Vector3.right) * leg.ball);
                var to = Vector3.Lerp(still, heading * leg.rest, a) + at * step;
                var roll = tip * step;
                var lead = _leftLeads == (i == 0);
                var f = lead ? flight.lead : flight.trail;
                // Pulando em movimento as pernas abrem na direção da corrida.
                var open = _amp * Mathf.Min(n, 2f) * 0.09f * (lead ? 1f : -1f);
                to += (heading * new Vector3(0f, f.y, f.x) + along * open) * (l * air * (1f - 0.5f * low));
                roll += (lead ? flight.leadTip : flight.trailTip) * air;
                target[i] = to;
                tilt[i] = Quaternion.AngleAxis(roll, across) * Quaternion.Slerp(leg.foot.rotation, heading * leg.flat, a);
            }

            // Quadril: desce nos passos e no pouso, pesa para o pé de apoio e gira com a perna que avança.
            var wave = Mathf.Cos((p - g.duty * 0.5f) * 4f * Mathf.PI);
            var bob = Mathf.Clamp((g.duty - 0.5f) * 12f, -1f, 1f) * wave * g.bob;
            _hips.position += across * (-Mathf.Sin(p * 2f * Mathf.PI) * 0.025f * l * step) + new Vector3(0f, l * (bob - g.drop * (1f - 0.7f * low)) * step - drop, 0f);
            Turn(_hips, _turn + beat * 7f * forward * step, Vector3.up);

            var lean = Mathf.Clamp(_push.y * 0.3f, -6f, 6f) * step * (1f - 0.5f * low) + flight.lean * air + drop / l * 45f;
            var tiltAxis = Vector3.Cross(Vector3.up, along);
            var into = g.lean * along.magnitude * step * (1f - 0.5f * low);
            var twist = beat * (6f + g.arms * 0.2f) * forward * step;
            foreach (var t in _spine) {
                Turn(t, lean / _spine.Length, Vector3.right);
                Turn(t, into / _spine.Length, tiltAxis);
                Turn(t, -Mathf.Clamp(_push.x * 0.2f, -4f, 4f) * step / _spine.Length, Vector3.forward);
                Turn(t, (-twist - _turn * SpineShare) / _spine.Length, Vector3.up);
            }
            // A cabeça segue olhando para a frente.
            var look = _neck != null ? _neck : _head;
            Turn(look, -lean * 0.75f, Vector3.right);
            Turn(look, -into * 0.75f, tiltAxis);
            var chest = _turn * (1f - SpineShare) + beat * 7f * forward * step - twist;
            Turn(_neck, -chest * (_head != null ? 0.45f : 1f), Vector3.up);
            Turn(_head, -chest * (_neck != null ? 0.55f : 1f), Vector3.up);

            PlaceFeet(target, tilt, heading, feet);

            var spread = flight.spread * air + drop / l * 45f;
            var frame = Quaternion.AngleAxis(chest, Vector3.up);
            for (var i = 0; i < 2; i++) {
                var arm = i == 0 ? _armL : _armR;
                float side = i == 0 ? -1f : 1f;
                // Cada braço acompanha a perna do outro lado.
                Swing(arm, side, g, frame, side * beat * _armsAhead, _swing * feet * (1f - air) * (1f - 0.4f * low));
                Turn(arm.upper, -flight.reach * air, Vector3.right);
                Turn(arm.upper, side * spread, Vector3.forward);
                if (air > 0f) arm.Fold(arm.Folded + flight.elbow * air * (1f - 0.7f * step));
            }

            Crawl(_amp * prone, p);

            _handler.GetHumanPose(ref _out);
            if (feet > 0.001f && (step > 0f || _swing > 0f || air > 0f || drop > 0f)) {
                // Os músculos do humanoide não descrevem toda pose: relê o que sobrou e encosta os pés de novo.
                _handler.SetHumanPose(ref _out);
                PlaceFeet(target, tilt, heading, feet);
                _handler.GetHumanPose(ref _out);
            }
            for (var i = 0; i < _index.Length; i++) _values[i] = _out.muscles[_index[i]];
            var q = _out.bodyRotation;
            _body[0] = _out.bodyPosition.x; _body[1] = _out.bodyPosition.y; _body[2] = _out.bodyPosition.z;
            _body[3] = q.x; _body[4] = q.y; _body[5] = q.z; _body[6] = q.w;
        }

        private const float SpineShare = 0.2f;

        /// <summary>Onde está o pé neste ponto do ciclo: no chão anda para trás na velocidade do corpo, no ar volta para a frente.</summary>
        private void Step(float q, Gait g, Vector3 along, float forward, float half, out Vector3 at, out float tip) {
            const float heelTip = 34f;
            float ahead = Mathf.Max(0f, forward), behind = Mathf.Max(0f, -forward);
            float front = half * 0.88f, back = -half * 1.12f;
            if (q < g.duty) {
                var s = q / g.duty;
                // Para a frente o calcanhar sobe no fim do apoio; de costas a ponta toca primeiro.
                at = along * Mathf.Lerp(front, back, s);
                tip = heelTip * (Mathf.SmoothStep(0f, 1f, (s - 0.5f) / 0.5f) * ahead + (1f - Mathf.SmoothStep(0f, 1f, s / 0.4f)) * 0.6f * behind);
            } else {
                var s = (q - g.duty) / (1f - g.duty);
                var ease = Mathf.SmoothStep(0f, 1f, s);
                // Sai e chega ainda andando para trás, para o pé não parar no ar nem patinar ao tocar o chão.
                var carry = -(front - back) * s * (1f - s) * (1f - 2f * s);
                // O calcanhar sobe logo atrás do corpo e o pé desce manso à frente.
                var kick = 10.9f * s * Mathf.Sqrt(s) * (1f - s) * (1f - s);
                var lift = g.lift * (0.4f + 0.6f * ahead);
                at = along * (Mathf.Lerp(back, front, ease) + carry) + Vector3.up * (_length * Mathf.Lerp(Mathf.Sin(s * Mathf.PI), kick, ahead) * lift);
                tip = (Mathf.Lerp(heelTip, -10f, Mathf.SmoothStep(0f, 1f, s * 1.3f)) * Mathf.Min(1f, (1f - s) * 5f) + kick * g.lift * 105f) * ahead + ease * heelTip * 0.6f * behind;
            }
        }

        /// <summary>Leva os pés aos pontos, com o joelho para onde a pose e o quadril apontam.</summary>
        private void PlaceFeet(Vector3[] target, Quaternion[] tilt, Quaternion heading, float amount) {
            if (amount < 0.001f) return;
            for (var i = 0; i < 2; i++) {
                var l = _legs[i];
                var goal = target[i];
                Quaternion upper = l.upper.rotation, lower = l.limb.lower.localRotation;
                var dir = (goal - l.upper.position).normalized;
                var knee = Vector3.ProjectOnPlane(l.limb.lower.position - l.upper.position, dir);
                var rotation = Quaternion.Slerp(l.foot.rotation, tilt[i], amount);
                // Andando, o joelho vai para a frente do corpo. A pose agachada tem um joelho no chão, e segui-la viraria a perna no meio do passo.
                var side = i == 0 ? -0.12f : 0.12f;
                l.limb.Reach(goal, knee * (1f - 0.9f * _amp) + heading * new Vector3(side, 0f, 1f) * (0.3f * _length));
                l.upper.rotation = Quaternion.Slerp(upper, l.upper.rotation, amount);
                l.limb.lower.localRotation = Quaternion.Slerp(lower, l.limb.lower.localRotation, amount);
                l.foot.rotation = rotation;
            }
        }

        /// <summary>Braço de quem trota: cotovelo dobrado, punho indo e vindo à frente do peito. "ahead" vai de -1, atrás, a 1.</summary>
        private static void Swing(Limb arm, float side, Gait g, Quaternion frame, float ahead, float amount) {
            if (amount < 0.001f) return;
            Quaternion upper = arm.upper.rotation, lower = arm.lower.localRotation;
            var bend = g.elbow + ahead * g.elbow * 0.16f;
            var rise = Quaternion.AngleAxis(-(ahead * g.arms - g.elbow * 0.13f), Vector3.right);
            var first = rise * new Vector3(side * 0.24f, -1f, 0f).normalized;
            var second = rise * Quaternion.AngleAxis(-bend, Vector3.right) * Vector3.down + new Vector3(-side * 0.3f * Mathf.Clamp01(bend / 90f), 0f, 0f);
            float a = Vector3.Distance(arm.upper.position, arm.lower.position), b = Vector3.Distance(arm.lower.position, arm.end.position);
            arm.Reach(arm.upper.position + frame * (first * a + second.normalized * b), frame * (first - second.normalized));
            arm.upper.rotation = Quaternion.Slerp(upper, arm.upper.rotation, amount);
            arm.lower.localRotation = Quaternion.Slerp(lower, arm.lower.localRotation, amount);
        }

        /// <summary>Rastejar: braço e joelho de lados opostos avançam juntos; a canela compensa para seguir rente ao chão.</summary>
        private void Crawl(float amount, float p) {
            if (amount < 0.001f) return;
            var s = Mathf.Sin(p * 2f * Mathf.PI) * amount;
            for (var i = 0; i < 2; i++) {
                var back = i == 0 ? s * 16f : -s * 16f;
                var folded = _legs[i].limb.Folded;
                Turn(_legs[i].upper, back, Vector3.right);
                _legs[i].limb.Fold(folded - back);
            }
            Turn(_armL.upper, -s * 20f, Vector3.right);
            Turn(_armR.upper, s * 20f, Vector3.right);
            if (_spine.Length > 0) Turn(_spine[0], s * 5f, Vector3.up);
        }

        // Convivência com as animações do avatar ----------------------------------

        private float Share() {
            if (!_base.IsValid()) return 0f;
            _base.GetCurrentAnimatorClipInfo(0, _clips);
            var now = Part();
            if (!_base.IsInTransition(0)) return now < 0f ? Weight : now;
            _base.GetNextAnimatorClipInfo(0, _clips);
            var next = Part();
            if (now < 0f) now = Weight;
            if (next < 0f) next = now;
            return Mathf.Lerp(now, next, _base.GetAnimatorTransitionInfo(0).normalizedTime);
        }

        /// <summary>Parte do que a Base toca que são poses paradas do SDK; -1 se não toca nada.</summary>
        private float Part() {
            float all = 0f, mine = 0f;
            foreach (var c in _clips) {
                all += c.weight;
                if (!_known.TryGetValue(c.clip, out var ours)) _known[c.clip] = ours = IsReplaced(c.clip.name);
                if (ours) mine += c.weight;
            }
            return all < 0.001f ? -1f : mine / all;
        }

        private static bool IsReplaced(string clip) {
            foreach (var r in Replaced) if (clip.StartsWith(r, StringComparison.Ordinal)) return true;
            return false;
        }

        public static bool Replaces(RuntimeAnimatorController controller) {
            foreach (var c in controller.animationClips) if (c != null && IsReplaced(c.name)) return true;
            return false;
        }

        public void Dispose() {
            _handler?.Dispose();
            _handler = null;
            if (_ghost != null) Object.DestroyImmediate(_ghost);
            if (_mask != null) Object.DestroyImmediate(_mask);
            if (_handles.IsCreated) _handles.Dispose();
            if (_values.IsCreated) _values.Dispose();
            if (_body.IsCreated) _body.Dispose();
        }
    }
}
