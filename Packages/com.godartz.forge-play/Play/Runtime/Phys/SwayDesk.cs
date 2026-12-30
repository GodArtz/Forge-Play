using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEngine;
using VRC.Dynamics;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// A mesa da física: onde o avatar tem PhysBone, qual está escolhido e os testes. Vale na aba Física, na Scene e na tela do jogo.
    /// Nenhum ajuste do componente muda. O vento e o empurrão entram na velocidade que o SDK calcula, e somem sozinhos.
    /// </summary>
    public sealed class SwayDesk : IStudy {
        private const string SaveKey = "GodArtz.Forge.Play.Sway";
        private const float TugIn = 0.45f, TugHold = 0.25f, Longest = 4f, LookFor = 2.4f;

        private static float _force = -1f;
        /// <summary>Força do vento, de 0 a 1.</summary>
        public static float Force {
            get => _force >= 0f ? _force : _force = Mathf.Clamp01(PlayerPrefs.GetFloat(SaveKey, 0.4f));
            set => PlayerPrefs.SetFloat(SaveKey, _force = Mathf.Clamp01(value));
        }

        public static Knob Strength { get; } = new Knob {
            name = "Força do vento", tip = "Só empurra a física, em rajadas. Não muda nada no componente", min = 0.05f, max = 1f, normal = 0.4f, step = 0.05f,
            get = () => Force, set = v => Force = v, text = v => Mathf.RoundToInt(v * 100f) + "%"
        };

        private enum Test { None, Tug, Shake, Review }

        private readonly PlaySession _session;
        private readonly List<SwayChain> _chains = new List<SwayChain>();
        private bool _on, _scanned;
        private float _since, _time;
        private PhysBoneManager.Grab _grab;
        private Vector3 _hand;
        private Test _test;
        private SwayChain _tested;
        private Vector3 _from, _to, _lastTip;
        private float _most, _calm;
        private bool _let;
        private readonly Dictionary<SwayChain, float> _moved = new Dictionary<SwayChain, float>();

        internal SwayDesk(PlaySession session) => _session = session;

        /// <summary>A física aparece marcada e responde ao mouse, na Scene e na tela do jogo.</summary>
        public bool On {
            get => _on;
            set {
                if (value == _on || value && !Possible) return;
                _on = value;
                if (value) {
                    Turn++;
                    _session.Bones.On = false;
                    Measure();
                } else {
                    LetGo(false);
                    Over = null;
                    Wind = SwayWind.Off;
                    Finish();
                }
            }
        }

        public bool Possible => Chains.Count > 0;

        /// <summary>Tudo o que tem PhysBone, com as peças desligadas no fim de cada parte do corpo.</summary>
        public IReadOnlyList<SwayChain> Chains {
            get {
                if (!_scanned) Scan();
                return _chains;
            }
        }

        public SwayChain Selected { get; private set; }
        /// <summary>Debaixo do cursor, no corpo ou na lista.</summary>
        public SwayChain Over { get; internal set; }
        public SwayWind Wind { get; set; }
        /// <summary>O que o último teste mostrou, ou null.</summary>
        public string Said { get; private set; }
        /// <summary>Um teste automático está correndo.</summary>
        public bool Busy => _test != Test.None;
        public int Pins => Chains.Count(c => c.State == SwayState.Pinned);
        internal bool Holding => _grab != null;
        internal Vector3 Center => _session.Avatar.transform.position + Vector3.up * _session.Body.EyeHeight * 0.6f;

        // Câmera do modo andar --------------------------------------------------------------

        public int Turn { get; private set; }
        PlaySession IStudy.Subject => _session;
        Vector3? IStudy.Focus => Selected != null && Selected.Live ? Selected.Middle : (Vector3?)null;

        // Achar ---------------------------------------------------------------------------

        private static readonly (string name, HumanBodyBones[] bones)[] Places = {
            ("Cabeça", new[] { HumanBodyBones.Head, HumanBodyBones.Neck }),
            ("Braços", new[] { HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm }),
            ("Pernas", new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg }),
            ("Tronco", new[] { HumanBodyBones.Hips })
        };

        private void Scan() {
            _scanned = true;
            _chains.Clear();
            if (_session.Avatar == null) return;
            var known = new Dictionary<Transform, int>();
            var animator = _session.Rig?.animator;
            if (animator != null && animator.isHuman)
                for (var i = 0; i < Places.Length; i++)
                    foreach (var b in Places[i].bones) if (animator.GetBoneTransform(b) is Transform t && t != null) known[t] = i;
            int Of(Transform t) {
                for (; t != null; t = t.parent) if (known.TryGetValue(t, out var i)) return i;
                return Places.Length;
            }
            var found = new List<(int place, SwayChain chain)>();
            foreach (var b in _session.Avatar.GetComponentsInChildren<VRCPhysBoneBase>(true)) {
                var root = b.GetRootTransform();
                var at = Of(root != null ? root : b.transform);
                found.Add((at, new SwayChain(b, at < Places.Length ? Places[at].name : known.Count > 0 ? "Outros" : "Corpo")));
            }
            _chains.AddRange(found.OrderBy(f => f.place).ThenBy(f => f.chain.Live ? 0 : 1).ThenBy(f => f.chain.Name, StringComparer.OrdinalIgnoreCase).Select(f => f.chain));
        }

        private void Measure() {
            if (!_scanned || _chains.Exists(c => c.bone == null)) {
                var was = Selected?.bone;
                Scan();
                Selected = was == null ? null : _chains.Find(c => c.bone == was);
            }
            foreach (var c in _chains) c.Measure();
            _since = 0f;
        }

        public void Select(SwayChain chain) {
            if (Selected == chain) return;
            Selected = chain;
            if (!Busy) Said = null;
        }

        internal void Select(VRCPhysBoneBase bone) {
            var c = _chains.Find(x => x.bone == bone);
            if (c != null) Select(c);
        }

        public void Step(int by) {
            var live = Chains.Where(c => c.Live).ToList();
            if (live.Count == 0) return;
            var at = live.IndexOf(Selected);
            Select(live[at < 0 ? by > 0 ? 0 : live.Count - 1 : (at + by + live.Count) % live.Count]);
        }

        // Puxar ---------------------------------------------------------------------------

        /// <param name="to">Osso em que o trecho puxado termina: é ele que vai para a mão.</param>
        internal bool Take(SwayChain c, int to, Vector3 hand) {
            Finish();
            LetGo(false);
            return Hold(c, to, hand);
        }

        private bool Hold(SwayChain c, int to, Vector3 hand) {
            if (PhysBoneManager.Inst == null || c == null || !c.Live || !c.CanPull) return false;
            // O SDK puxa a ponta do trecho, então o osso a pedir é o que vem antes dela.
            var bone = Mathf.Max(0, c.Up(to));
            _grab = PhysBoneManager.Inst.AttemptGrab(-1, c.bone.chainId, bone);
            if (_grab == null) return false;
            Hand = hand;
            return true;
        }

        internal Vector3 Hand {
            get => _hand;
            set {
                _hand = value;
                if (_grab != null) _grab.GlobalPosition = value;
            }
        }

        /// <param name="pin">Deixa parado onde está, se o PhysBone permitir.</param>
        internal void LetGo(bool pin) {
            if (_grab == null) return;
            if (PhysBoneManager.Inst != null) PhysBoneManager.Inst.ReleaseGrab(_grab, pin);
            _grab = null;
        }

        /// <summary>Solta tudo o que ficou fixado, seja quem for que fixou.</summary>
        public void ReleasePins() {
            foreach (var c in Chains) if (c.bone != null && c.bone.IsPosed) c.bone.ReleasePoses();
        }

        // Testes ---------------------------------------------------------------------------

        /// <summary>Soma um tanto à velocidade de cada osso, em pedaços do tamanho dele por quadro.</summary>
        private static void Push(SwayChain c, Vector3 way) {
            var m = PhysBoneManager.Inst;
            if (m == null || !c.Live) return;
            var index = m.FindChainIndex(c.bone.chainId);
            if (index < 0) return;
            var chain = m.GetChain(index);
            for (var i = 0; i < chain.boneCount; i++) {
                var b = m.GetBone(chain.boneOffset + i);
                if (!b.isSimulated) continue;
                b.prevVelocity += (float3)(way * b.globalRestLength);
                m.SetBone(chain.boneOffset + i, b);
            }
        }

        private void Begin(Test test, SwayChain c) {
            Finish();
            LetGo(false);
            _test = test;
            _tested = c;
            _time = _most = _calm = 0f;
            _let = false;
            Said = null;
        }

        private void Finish() {
            if (_test == Test.Tug) LetGo(false);
            _test = Test.None;
            _tested = null;
        }

        /// <summary>Um empurrão para o lado, como um passo.</summary>
        public void Shake() {
            if (Selected == null || !Selected.Live) return;
            Begin(Test.Shake, Selected);
            _lastTip = Local(Selected);
        }

        /// <summary>Puxa a ponta para fora, solta e mede quanto abriu e quando assentou.</summary>
        public void Tug() {
            var c = Selected;
            if (c == null || !c.Live) return;
            if (!c.CanPull) { Shake(); return; }
            Begin(Test.Tug, c);
            var tip = c.Tip;
            var at = c.At(tip);
            var root = c.At(Mathf.Max(0, c.Up(tip)));
            var t = _session.Avatar.transform;
            // Para o lado que não é o do próprio osso: ao longo dele não haveria o que abrir.
            var way = Vector3.ProjectOnPlane(at - t.position, at - root);
            way = Vector3.ProjectOnPlane(way, t.up);
            if (way.magnitude < c.Length * 0.1f) way = Vector3.ProjectOnPlane(t.right, at - root);
            _from = at;
            _to = at + way.normalized * c.Length * 0.7f;
            _lastTip = Local(c);
            if (!Hold(c, tip, at)) _test = Test.None;
        }

        /// <summary>Empurra todas para três lados e diz quais não se mexeram.</summary>
        public void Review() {
            Measure();
            Begin(Test.Review, null);
            _moved.Clear();
            foreach (var c in _chains) if (c.Live) _moved[c] = c.Angle;
        }

        private Vector3 Local(SwayChain c) {
            var root = c.bone.GetRootTransform();
            return (root.parent != null ? root.parent : root).InverseTransformPoint(c.At(c.Tip));
        }

        internal void Tick(float dt) {
            if (!_on && !Busy) return;
            _since += dt;
            if (_since > 1f) Measure();
            if (Selected != null && Selected.bone == null) Selected = null;
            if (_tested != null && !_tested.Live) Finish();
            var pushes = Wind != SwayWind.Off || _test == Test.Shake || _test == Test.Review;
            // O cálculo do SDK corre em outras linhas: mexer nele antes de acabar daria erro.
            if (pushes && PhysBoneManager.Inst != null) PhysBoneManager.Inst.CompleteJob();
            if (Wind != SwayWind.Off) Blow();
            if (_test == Test.None) return;
            _time += dt;
            if (_test == Test.Review) TickReview();
            else TickOne(dt);
        }

        private void Blow() {
            var t = _session.Avatar.transform;
            var time = Time.time;
            foreach (var c in _chains) {
                if (!c.Live || Wind == SwayWind.One && c != Selected) continue;
                // Cada parte sente a rajada um pouco depois da outra, pelo lugar em que está.
                var late = Vector3.Dot(c.At(0) - t.position, t.right) * 1.5f;
                var gust = Mathf.PerlinNoise((time - late) * 0.9f, 3.7f);
                gust = Mathf.Clamp01(gust * 1.7f - 0.35f);
                var flutter = Mathf.Sin((time - late) * 9f) * 0.25f;
                var side = Mathf.PerlinNoise(8.1f, time * 0.35f) - 0.5f;
                Push(c, (t.right + t.forward * side + t.up * flutter * 0.3f).normalized * (Force * (gust + flutter * gust) * 0.12f));
            }
        }

        private void TickOne(float dt) {
            var c = _tested;
            _most = Mathf.Max(_most, c.Angle);
            if (_test == Test.Shake && !_let) {
                Push(c, _session.Avatar.transform.right * 0.5f);
                if (_time > 0.08f) (_let, _time) = (true, 0f);
                return;
            }
            if (_test == Test.Tug && !_let) {
                Hand = Vector3.Lerp(_from, _to, Mathf.SmoothStep(0f, 1f, _time / TugIn));
                if (_time < TugIn + TugHold) return;
                LetGo(false);
                (_let, _time) = (true, 0f);
                _lastTip = Local(c);
                return;
            }
            var tip = Local(c);
            var root = c.bone.GetRootTransform();
            var speed = (tip - _lastTip).magnitude * (root.parent != null ? root.parent.lossyScale.x : 1f) / Mathf.Max(dt, 1e-4f);
            _lastTip = tip;
            _calm = speed < c.Length * 0.12f ? _calm + dt : 0f;
            if (_calm < 0.3f && _time < Longest) return;
            var settled = _calm >= 0.3f;
            var time = Mathf.Max(0f, _time - _calm);
            Said = _most < 1f ? $"{c.Name} não se mexeu · {Why(c)}"
                : settled ? $"{c.Name}: abriu {_most:0}° e assentou em {time:0.0} s" : $"{c.Name}: abriu {_most:0}° e ainda balança depois de {Longest:0} s";
            Finish();
        }

        private void TickReview() {
            var t = _session.Avatar.transform;
            var part = (int)(_time / (LookFor / 3f));
            if (part < 3) {
                // Empurra no começo de cada terço e deixa voltar no resto.
                var into = _time - part * LookFor / 3f;
                if (into < 0.1f) {
                    var way = part == 0 ? t.right : part == 1 ? t.forward : t.up;
                    foreach (var c in _chains) Push(c, way * 0.4f);
                }
            }
            foreach (var c in _chains) if (c.Live && _moved.TryGetValue(c, out var was)) _most = Mathf.Max(_most, _moved[c] = Mathf.Max(was, c.Angle));
            if (_time < LookFor) return;
            int live = _moved.Count, off = _chains.Count - live;
            var still = _moved.Where(m => m.Value < 1f && m.Key.State != SwayState.Pinned).Select(m => m.Key).ToList();
            var said = still.Count == 0 ? $"As {live} partes ligadas se mexem" : $"{live - still.Count} de {live} se mexem";
            if (off > 0) said += off == 1 ? " · 1 desligada" : $" · {off} desligadas";
            foreach (var c in still.Take(4)) said += $"\n{c.Name}: {Why(c)}";
            if (still.Count > 4) said += $"\ne mais {still.Count - 4}";
            Said = said;
            if (still.Count > 0) Select(still[0]);
            Said = said;
            Finish();
        }

        /// <summary>O motivo mais provável de uma parte não balançar.</summary>
        private static string Why(SwayChain c) {
            var b = c.bone;
            if (c.State == SwayState.Pinned) return "está fixada";
            if (b.limitType != VRCPhysBoneBase.LimitType.None && b.maxAngleX < 1f && (b.limitType != VRCPhysBoneBase.LimitType.Polar || b.maxAngleZ < 1f)) return "o limite de ângulo está em zero";
            if (b.stiffness > 0.9f) return "a rigidez (Stiffness) está no máximo";
            if (b.pull > 0.95f) return "a força de volta (Pull) está no máximo";
            return "confira Pull, Stiffness e os limites";
        }
    }

    public enum SwayWind { Off, One, All }

    /// <summary>O que a câmera do modo andar rodeia enquanto se mexe no corpo.</summary>
    internal interface IStudy {
        /// <summary>Muda a cada vez que liga, para a câmera se posicionar de novo.</summary>
        int Turn { get; }
        PlaySession Subject { get; }
        /// <summary>Para onde o centro vai quando se chega perto, ou null para o corpo.</summary>
        Vector3? Focus { get; }
    }
}
