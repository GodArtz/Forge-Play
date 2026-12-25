using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using CType = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.ControlType;

namespace GodArtz.Forge.Play {
    public enum TestResult { Error, Stuck, Nothing, Hidden, Worked, Skipped }

    public readonly struct TestLine {
        public readonly TestResult result;
        public readonly string name, detail;
        public TestLine(TestResult result, string name, string detail) { this.result = result; this.name = name; this.detail = detail; }
    }

    /// <summary>
    /// Aciona cada item do menu e cada gesto, um por vez, mede o que mudou no avatar e volta ao estado inicial.
    /// Usa os mesmos valores que o menu do jogo escreve. O relatório diz o que foi medido, sem explicar a causa.
    /// </summary>
    internal sealed class AutoTest {
        private const string Source = "Teste automático";
        private const float Observe = 4f, Patience = 0.6f, Longest = 1.6f, Back = 2f, Control = 0.5f;

        private sealed class Item {
            public string name;
            /// <summary>Um ou mais passos; cada um é a lista de valores a escrever.</summary>
            public List<List<(ForgeParam p, float v)>> steps = new List<List<(ForgeParam, float)>>();
            public string skip, error;
        }

        private readonly PlaySession _session;
        private readonly AvatarWatch _watch;
        private readonly List<Item> _items = new List<Item>();
        private readonly List<TestLine> _lines = new List<TestLine>();
        private readonly Dictionary<ForgeParam, float> _start = new Dictionary<ForgeParam, float>();
        private readonly List<string> _errors = new List<string>();
        private readonly IEnumerator<bool> _run;
        private bool _eyes, _closed;
        private readonly float _began = Time.realtimeSinceStartup;

        public IReadOnlyList<TestLine> Lines => _lines;
        public int Done { get; private set; }
        public int Total => _items.Count;
        public string Current { get; private set; }
        public bool Finished { get; private set; }
        public float Seconds { get; private set; }
        public int Watched => _watch.Count;
        public IReadOnlyList<string> Restless => _watch.Restless;

        /// <summary>O que já se descobriu que se mexe sozinho vale também para o próximo teste.</summary>
        public AvatarWatch Watch => _watch;

        public AutoTest(PlaySession session, MenuAudit menu, ClipCatalog clips, AvatarWatch known) {
            _session = session;
            // Nada pode mexer no avatar além do teste.
            session.SetWalking(false);
            session.RestoreControl();
            session.Mouth.Talking = false;
            FixedCopies.Select(null);
            session.Menu.Release();
            _eyes = session.Eyes.Enabled;
            session.Eyes.Enabled = false;
            // Contatos e PhysBones escrevem sozinhos: não são do teste.
            var outside = new HashSet<string>(session.DynamicsParams);
            foreach (var p in session.Params.All) if (!p.builtin && !outside.Contains(p.name)) _start[p] = p.value;
            foreach (var e in menu.Entries) _items.Add(FromMenu(e));
            foreach (var left in new[] { true, false }) for (var g = 1; g < BodyStates.GestureNames.Length; g++) _items.Add(FromGesture(left, g));
            _watch = known ?? new AvatarWatch(session, clips);
            Application.logMessageReceived += OnLog;
            _run = Run();
        }

        /// <summary>Um passo por quadro, depois da animação.</summary>
        public void Tick() {
            if (Finished) return;
            Seconds = Time.realtimeSinceStartup - _began;
            if (!_run.MoveNext()) Close();
        }

        /// <summary>Para onde estiver e devolve o avatar ao estado em que estava.</summary>
        public void Close() {
            if (_closed) return;
            _closed = Finished = true;
            Application.logMessageReceived -= OnLog;
            Current = null;
            Restore();
            _session.Eyes.Enabled = _eyes;
        }

        private void OnLog(string text, string stack, LogType type) {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            var line = text.Split('\n')[0].Trim();
            if (_errors.Count < 5 && !_errors.Contains(line)) _errors.Add(line.Length > 160 ? line.Substring(0, 160) + "…" : line);
        }

        // Lista -----------------------------------------------------------------------

        private float Now(ForgeParam p) => _start.TryGetValue(p, out var v) ? v : p.value;

        private Item FromMenu(MenuEntry e) {
            var c = e.control;
            var item = new Item { name = e.path };
            var why = _session.Menu.Problem(c);
            if (why != null) { item.error = why + "."; return item; }
            ForgeParam Of(VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.Parameter p) {
                var f = p == null ? null : _session.Params.Find(p.name);
                return f == null || f.builtin ? null : f;
            }
            var main = Of(c.parameter);
            var on = main == null ? 0f : MenuNavigator.ValueOf(c, main);
            if (c.type == CType.Button || c.type == CType.Toggle || c.type == CType.SubMenu) {
                if (main == null) { item.error = "O parâmetro é do VRChat e o menu não o muda."; return item; }
                // Já ligado no estado inicial: o que dá para testar é desligar.
                if (!Mathf.Approximately(Now(main), on)) item.steps.Add(new List<(ForgeParam, float)> { (main, on) });
                else if (!Mathf.Approximately(on, 0f)) item.steps.Add(new List<(ForgeParam, float)> { (main, 0f) });
                else item.skip = "Escreve 0, que já é o valor de agora.";
                return item;
            }
            var subs = (c.subParameters ?? new VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.Parameter[0]).Select(Of).ToArray();
            void Step(int i, float v) {
                if (i >= subs.Length || subs[i] == null || Mathf.Approximately(Now(subs[i]), v)) return;
                var s = new List<(ForgeParam, float)>();
                if (main != null) s.Add((main, on));
                s.Add((subs[i], v));
                item.steps.Add(s);
            }
            for (var i = 0; i < subs.Length; i++) {
                Step(i, 1f);
                if (c.type == CType.RadialPuppet) { Step(i, 0f); break; }
                if (c.type == CType.TwoAxisPuppet) Step(i, -1f);
            }
            if (item.steps.Count == 0) item.skip = "O puppet não tem eixo com parâmetro.";
            return item;
        }

        private Item FromGesture(bool left, int gesture) {
            var hand = _session.Params.Find(left ? BuiltinParams.GestureLeft : BuiltinParams.GestureRight);
            var weight = _session.Params.Find(left ? BuiltinParams.GestureLeftWeight : BuiltinParams.GestureRightWeight);
            return new Item { name = $"Gesto {BodyStates.GestureNames[gesture]}, mão {(left ? "esquerda" : "direita")}", steps = { new List<(ForgeParam, float)> { (hand, gesture), (weight, 1f) } } };
        }

        // Teste -----------------------------------------------------------------------

        private void Restore() {
            _session.Body.ResetHands();
            foreach (var p in _start) if (!Mathf.Approximately(p.Key.value, p.Value)) _session.Params.Drive(p.Key, p.Value, Source);
        }

        private int States() {
            var hash = 17;
            foreach (var l in _session.Rig.layers) {
                if (!l.playable.IsValid()) continue;
                for (var i = 0; i < l.playable.GetLayerCount(); i++) hash = hash * 31 + l.playable.GetCurrentAnimatorStateInfo(i).fullPathHash;
            }
            return hash;
        }

        private IEnumerator<bool> Run() {
            Current = "observando o avatar parado";
            // Tempo para o que foi solto acima assentar.
            for (var t = 0f; t < 0.6f; t += Time.deltaTime) yield return true;
            _watch.Learn();
            for (var t = 0f; t < Observe; t += Time.deltaTime) { _watch.LearnMore(); yield return true; }
            _watch.EndLearning();

            foreach (var item in _items) {
                Current = item.name;
                if (item.error != null) _lines.Add(new TestLine(TestResult.Error, item.name, item.error));
                else if (item.skip != null) _lines.Add(new TestLine(TestResult.Skipped, item.name, item.skip));
                else for (var r = One(item); r.MoveNext();) yield return true;
                Done++;
            }
        }

        private IEnumerator<bool> One(Item item) {
            _errors.Clear();
            _watch.Hold();
            var states = States();
            var moved = new HashSet<int>();
            var left = new List<int>();
            // Uma transição em andamento ganha mais tempo antes de o item ser dado como mudo.
            bool switched = false;
            var others = new HashSet<string>();
            // Orelha ou cauda que se mexe de vez em quando pode coincidir com o item: só vale o osso que responde duas vezes.
            HashSet<int> twice = null;
            for (var round = 0; round < 2; round++) {
                if (round == 1) {
                    if (!moved.Any(_watch.Loose)) break;
                    twice = new HashSet<int>();
                }
                foreach (var step in item.steps) {
                    _watch.Forget();
                    foreach (var (p, v) in step) _session.Params.Drive(p, v, Source);
                    // O valor escrito agora só chega ao avatar na animação do próximo quadro.
                    yield return true;
                    yield return true;
                    var calm = 0;
                    for (var t = 0f; t < Longest; t += Time.deltaTime) {
                        calm = _watch.Look() ? calm + 1 : 0;
                        switched |= States() != states;
                        if (calm >= 4 && t > (_watch.Any ? 0.12f : switched ? Longest : Patience)) break;
                        yield return true;
                    }
                    foreach (var i in _watch.Changed()) (twice ?? moved).Add(i);
                    foreach (var p in _start) if (!Mathf.Approximately(p.Key.value, p.Value) && !step.Any(s => s.p == p.Key) && p.Key.declared) others.Add(MenuAudit.Nice(p.Key.name));
                    // Solta o item como o jogo faz: só o que ele escreveu.
                    foreach (var (p, _) in step) _session.Params.Drive(p, _start.TryGetValue(p, out var v) ? v : 0f, Source);
                    yield return true;
                    yield return true;
                    for (var r = Home(); r.MoveNext();) yield return true;
                    left.AddRange(_watch.Left().Where(i => !left.Contains(i)));
                    var drove = _start.Any(p => !Mathf.Approximately(p.Key.value, p.Value));
                    var clean = _watch.Left().Count == 0;
                    Restore();
                    if (clean && !drove) continue;
                    // Drivers podem ter mudado outros itens: tudo volta antes do próximo passo.
                    yield return true;
                    yield return true;
                    for (var r = Home(); r.MoveNext();) yield return true;
                }
            }
            // Contraprova: o mesmo olhar com o avatar parado. O que muda aqui não foi o item.
            if (moved.Any(_watch.Doubtful)) {
                _watch.Hold();
                for (var t = 0f; t < Control; t += Time.deltaTime) { _watch.Look(); yield return true; }
                _watch.Exclude(_watch.Changed());
                moved.RemoveWhere(_watch.Excluded);
                left.RemoveAll(_watch.Excluded);
            }
            if (twice != null) {
                moved.RemoveWhere(i => _watch.Loose(i) && !twice.Contains(i));
                left.RemoveAll(i => _watch.Loose(i) && !moved.Contains(i));
            }
            var extra = others.Count == 0 ? "" : $" Também mudou os parâmetros {SourceCheck.Names(others.ToList(), 4)}";
            if (_errors.Count > 0) _lines.Add(new TestLine(TestResult.Error, item.name, "Erro no Console durante este item: " + string.Join(" | ", _errors) + (moved.Count > 0 ? " Mudou " + _watch.Describe(moved) + "." : "")));
            else if (moved.Count == 0) _lines.Add(new TestLine(TestResult.Nothing, item.name, "Nada medido mudou no avatar." + extra));
            else if (left.Count > 0) _lines.Add(new TestLine(TestResult.Stuck, item.name, $"Mudou {_watch.Describe(moved)}. {Back:0} s depois de soltar, ainda sobra {_watch.Describe(left)}." + extra));
            else if (_watch.Hidden(moved)) _lines.Add(new TestLine(TestResult.Hidden, item.name, $"Mudou {_watch.Describe(moved)}, tudo em peça desligada agora." + extra));
            else _lines.Add(new TestLine(TestResult.Worked, item.name, _watch.Describe(moved) + "." + extra));
        }

        private IEnumerator<bool> Home() {
            for (var t = 0f; t < Back; t += Time.deltaTime) {
                _watch.Look();
                if (_watch.Left().Count == 0) yield break;
                yield return true;
            }
        }
    }
}
