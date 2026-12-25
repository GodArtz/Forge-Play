using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using VRC.SDKBase;

namespace GodArtz.Forge.Play {
    /// <summary>Um parâmetro do avatar. Guarda um valor só e o repassa para todas as camadas que o usam.</summary>
    public sealed class ForgeParam {
        internal struct Target {
            public AnimatorControllerPlayable playable;
            public int hash;
            public AnimatorControllerParameterType type;
        }

        public readonly string name;
        /// <summary>Tipo na lista de parâmetros do avatar ou, sem ela, no primeiro controller que o usa.</summary>
        public AnimatorControllerParameterType type;
        /// <summary>Está na lista de parâmetros do avatar (Expression Parameters).</summary>
        public bool declared;
        public bool synced, saved;
        /// <summary>Controlado pelo VRChat: menu e Parameter Driver não podem mudar.</summary>
        public bool builtin;
        public string lastSource = "Padrão";
        internal readonly List<Target> targets = new List<Target>();
        internal float value;
        /// <summary>Valor com que o avatar começa.</summary>
        public float defaultValue;

        public event Action<ForgeParam> Changed;

        internal ForgeParam(string name, AnimatorControllerParameterType type) {
            this.name = name;
            this.type = type;
        }

        /// <summary>Alguma camada usa este parâmetro.</summary>
        public bool UsedByAnimator => targets.Count > 0;

        /// <summary>Uma animação está escrevendo neste parâmetro agora; o valor guardado é ignorado pelo Animator.</summary>
        public bool DrivenByAnimation {
            get {
                foreach (var t in targets)
                    if (t.playable.IsValid() && t.playable.IsParameterControlledByCurve(t.hash)) return true;
                return false;
            }
        }

        /// <summary>Valor em uso: o da animação quando ela controla o parâmetro, senão o guardado.</summary>
        public float Value {
            get {
                foreach (var t in targets)
                    if (t.type == AnimatorControllerParameterType.Float && t.playable.IsValid() && t.playable.IsParameterControlledByCurve(t.hash))
                        return t.playable.GetFloat(t.hash);
                return value;
            }
        }

        public bool Bool => Value != 0f;
        public int Int => Mathf.RoundToInt(Value);

        /// <summary>Regra do Animator: float para int arredonda; qualquer coisa diferente de 0 é verdadeira.</summary>
        internal static float Convert(float v, AnimatorControllerParameterType to) {
            switch (to) {
                case AnimatorControllerParameterType.Int: return Mathf.RoundToInt(v);
                case AnimatorControllerParameterType.Bool:
                case AnimatorControllerParameterType.Trigger: return v != 0f ? 1f : 0f;
                default: return v;
            }
        }

        /// <summary>Limite de um parâmetro sincronizado: inteiro 0 a 255, decimal -1 a 1.</summary>
        internal float ClampToSync(float v) {
            if (!declared) return v;
            if (type == AnimatorControllerParameterType.Int) return Mathf.Clamp(v, 0f, 255f);
            if (type == AnimatorControllerParameterType.Float) return Mathf.Clamp(v, -1f, 1f);
            return v;
        }

        internal bool Apply(float v, string source) {
            v = Convert(v, type);
            var changed = !Mathf.Approximately(v, value);
            value = v;
            foreach (var t in targets) Push(t, v);
            if (!changed) return false;
            lastSource = source;
            return true;
        }

        internal void RaiseChanged() => Changed?.Invoke(this);

        private static void Push(Target t, float v) {
            if (!t.playable.IsValid() || t.playable.IsParameterControlledByCurve(t.hash)) return;
            switch (t.type) {
                case AnimatorControllerParameterType.Float: t.playable.SetFloat(t.hash, v); break;
                case AnimatorControllerParameterType.Int: t.playable.SetInteger(t.hash, Mathf.RoundToInt(v)); break;
                case AnimatorControllerParameterType.Bool: t.playable.SetBool(t.hash, v != 0f); break;
                case AnimatorControllerParameterType.Trigger:
                    if (v != 0f) t.playable.SetTrigger(t.hash); else t.playable.ResetTrigger(t.hash);
                    break;
            }
        }
    }

    /// <summary>Entrega ao SDK (PhysBones, contatos, raycasts) um parâmetro nosso no lugar do Animator.</summary>
    internal sealed class ForgeParamAccess : IAnimParameterAccess {
        private readonly ParamStore _store;
        private readonly ForgeParam _param;
        private readonly string _source;

        public ForgeParamAccess(ParamStore store, ForgeParam param, string source) {
            _store = store;
            _param = param;
            _source = source;
        }

        public bool boolVal { get => _param.Bool; set => _store.Set(_param, value ? 1f : 0f, _source); }
        public int intVal { get => _param.Int; set => _store.Set(_param, value, _source); }
        public float floatVal { get => _param.Value; set => _store.Set(_param, value, _source); }
    }
}
