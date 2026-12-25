using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace GodArtz.Forge.Play {
    /// <summary>Todos os parâmetros do avatar em teste, com histórico de quem mudou o quê.</summary>
    public sealed class ParamStore {
        public readonly struct Change {
            public readonly float time, from, to;
            public readonly string param, source;
            public Change(float time, string param, float from, float to, string source) {
                this.time = time; this.param = param; this.from = from; this.to = to; this.source = source;
            }
        }

        private const int HistorySize = 200;
        private readonly Dictionary<string, ForgeParam> _map = new Dictionary<string, ForgeParam>();
        private readonly List<ForgeParam> _list = new List<ForgeParam>();
        private readonly List<Change> _history = new List<Change>();

        public IReadOnlyList<ForgeParam> All => _list;
        /// <summary>Do mais antigo para o mais novo.</summary>
        public IReadOnlyList<Change> History => _history;
        internal event System.Action<ForgeParam> Changed;
        public int SyncedBits { get; private set; }

        public ForgeParam Find(string name) => !string.IsNullOrEmpty(name) && _map.TryGetValue(name, out var p) ? p : null;

        public ForgeParam FindOrAdd(string name, AnimatorControllerParameterType type) {
            if (_map.TryGetValue(name, out var p)) return p;
            p = new ForgeParam(name, type);
            _map[name] = p;
            _list.Add(p);
            return p;
        }

        public float Get(string name) => Find(name)?.Value ?? 0f;

        public void Set(string name, float value, string source) {
            var p = Find(name);
            if (p != null) Set(p, value, source);
        }

        public void Set(ForgeParam p, float value, string source) => Set(p, value, source, true);

        /// <summary>Valor que muda a cada quadro: não entra no histórico, que perderia tudo o que o usuário fez.</summary>
        internal void Drive(ForgeParam p, float value, string source) => Set(p, value, source, false);

        private void Set(ForgeParam p, float value, string source, bool record) {
            var before = p.value;
            if (!p.Apply(value, source)) return;
            // Parâmetros do VRChat mudam todo quadro (velocidade): ficam fora do histórico.
            if (!p.builtin && record) {
                if (_history.Count >= HistorySize) _history.RemoveAt(0);
                _history.Add(new Change(Time.unscaledTime, p.name, before, p.value, source));
            }
            p.RaiseChanged();
            Changed?.Invoke(p);
        }

        // Montagem ------------------------------------------------------------

        internal void AddExpressionParameters(VRCExpressionParameters asset) {
            if (asset == null || asset.parameters == null) return;
            foreach (var e in asset.parameters) {
                if (e == null || string.IsNullOrEmpty(e.name)) continue;
                var p = FindOrAdd(e.name, TypeOf(e.valueType));
                p.type = TypeOf(e.valueType);
                p.declared = true;
                p.synced = e.networkSynced;
                p.saved = e.saved;
                p.value = p.defaultValue = ForgeParam.Convert(e.defaultValue, p.type);
            }
            SyncedBits = asset.CalcTotalCost();
        }

        internal void AddBuiltin(string name, AnimatorControllerParameterType type, float value) {
            var p = FindOrAdd(name, type);
            p.type = type;
            p.builtin = true;
            p.value = p.defaultValue = value;
        }

        /// <summary>Liga os parâmetros de uma camada. Quem ninguém declarou começa com o padrão do controller.</summary>
        internal void AddController(AnimatorControllerPlayable playable) {
            for (var i = 0; i < playable.GetParameterCount(); i++) {
                var c = playable.GetParameter(i);
                var isNew = !_map.ContainsKey(c.name);
                var p = FindOrAdd(c.name, c.type);
                if (isNew) p.value = p.defaultValue = DefaultOf(c);
                var t = new ForgeParam.Target { playable = playable, hash = c.nameHash, type = c.type };
                p.targets.Add(t);
                // Só empurra o valor de quem tem dono; os demais mantêm o padrão de cada controller, como no jogo.
                if (p.declared || p.builtin) PushInitial(p);
            }
        }

        private static void PushInitial(ForgeParam p) => p.Apply(p.value, p.lastSource);

        private static float DefaultOf(AnimatorControllerParameter c) {
            switch (c.type) {
                case AnimatorControllerParameterType.Float: return c.defaultFloat;
                case AnimatorControllerParameterType.Int: return c.defaultInt;
                default: return c.defaultBool ? 1f : 0f;
            }
        }

        private static AnimatorControllerParameterType TypeOf(VRCExpressionParameters.ValueType t) {
            switch (t) {
                case VRCExpressionParameters.ValueType.Int: return AnimatorControllerParameterType.Int;
                case VRCExpressionParameters.ValueType.Float: return AnimatorControllerParameterType.Float;
                default: return AnimatorControllerParameterType.Bool;
            }
        }
    }
}
