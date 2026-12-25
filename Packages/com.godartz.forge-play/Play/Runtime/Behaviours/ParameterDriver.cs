using UnityEngine;
using VRC.SDKBase;
using ChangeType = VRC.SDKBase.VRC_AvatarParameterDriver.ChangeType;
using PType = UnityEngine.AnimatorControllerParameterType;

namespace GodArtz.Forge.Play {
    /// <summary>Avatar Parameter Driver: Set, Add, Random e Copy, de cima para baixo.</summary>
    internal sealed class ParameterDriver {
        private const string Source = "Parameter Driver";
        private readonly PlaySession _session;

        public ParameterDriver(PlaySession session) => _session = session;

        public void Run(VRC_AvatarParameterDriver driver) {
            if (driver.parameters == null) return;
            if (driver.localOnly && _session.Params.Get(BuiltinParams.IsLocal) == 0f) return;
            foreach (var op in driver.parameters) {
                if (op == null || string.IsNullOrEmpty(op.name)) continue;
                var p = _session.Params.Find(op.name);
                if (p == null) {
                    _session.Log(Source, $"\"{op.name}\" não existe no avatar");
                    continue;
                }
                if (p.builtin) {
                    _session.Log(Source, $"\"{op.name}\" é do VRChat e não pode ser mudado");
                    continue;
                }
                Run(op, p);
            }
        }

        private void Run(VRC_AvatarParameterDriver.Parameter op, ForgeParam p) {
            switch (op.type) {
                case ChangeType.Set:
                    Write(p, op.value);
                    break;
                case ChangeType.Add:
                    if (p.type == PType.Bool || p.type == PType.Trigger) _session.Log(Source, $"Add não funciona em bool (\"{p.name}\")");
                    else Write(p, p.Value + op.value);
                    break;
                case ChangeType.Random:
                    Write(p, RandomValue(op, p));
                    break;
                case ChangeType.Copy:
                    Copy(op, p);
                    break;
            }
        }

        private static float RandomValue(VRC_AvatarParameterDriver.Parameter op, ForgeParam p) {
            switch (p.type) {
                case PType.Float:
                    return Random.Range(op.valueMin, op.valueMax);
                case PType.Int:
                    int min = Mathf.RoundToInt(op.valueMin), max = Mathf.RoundToInt(op.valueMax), now = p.Int;
                    // Sem repetir: sorteia entre os outros valores e pula o atual.
                    if (op.preventRepeats && max > min && now >= min && now <= max) {
                        var r = Random.Range(min, max);
                        return r >= now ? r + 1 : r;
                    }
                    return Random.Range(min, max + 1);
                default:
                    return Random.value < op.chance ? 1f : 0f;
            }
        }

        private void Copy(VRC_AvatarParameterDriver.Parameter op, ForgeParam p) {
            var from = _session.Params.Find(op.source);
            if (from == null) {
                _session.Log(Source, $"Origem \"{op.source}\" não existe no avatar");
                return;
            }
            if (from.builtin) _session.Log(Source, $"Copiar de \"{op.source}\" (parâmetro do VRChat) não funciona no jogo, segundo a documentação");
            if (from.builtin) return;
            var v = from.Value;
            if (op.convertRange) v = Mathf.Lerp(op.destMin, op.destMax, Mathf.InverseLerp(op.sourceMin, op.sourceMax, v));
            // Diferente do Animator: aqui o VRChat arredonda para baixo.
            if (p.type == PType.Int) v = Mathf.Floor(v);
            Write(p, v);
        }

        private void Write(ForgeParam p, float v) => _session.Params.Set(p, p.ClampToSync(v), Source);
    }
}
