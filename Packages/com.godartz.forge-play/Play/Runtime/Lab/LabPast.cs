using System.Collections.Generic;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Desfazer e refazer do ambiente. Compara o estado inteiro quando tudo para de mexer, então vale para qualquer botão ou barra,
    /// venha do mapa, do menu ou da janela. O mapa e o estúdio têm cada um a sua linha.
    /// </summary>
    internal static class LabPast {
        private const float Calm = 0.35f;
        private const int Most = 40;

        private struct Step {
            public string look, studio;
            public Skies.Mark sky;
            public Vector3 lamp;
            /// <summary>A combinação pronta que levou a este estado, ou -1.</summary>
            public int mix;

            public bool Same(Step o) => look == o.look && studio == o.studio && lamp == o.lamp && sky.own == o.sky.own && sky.file == o.sky.file;
        }

        private sealed class Line {
            public readonly List<Step> back = new List<Step>(), ahead = new List<Step>();
            public Step now;
        }

        private static readonly Line[] Lines = { new Line(), new Line() };
        private static Line _here;
        private static float _until;
        // Ir e voltar também mexe em tudo, mas o passo já é conhecido.
        private static bool _waiting, _went;
        private static int _mix = -1;
        private static Vector3 _lampAt;

        /// <summary>A luz móvel, enquanto se anda.</summary>
        internal static Transform Lamp { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Clear() {
            foreach (var l in Lines) {
                l.back.Clear();
                l.ahead.Clear();
            }
            _here = null;
            _waiting = false;
            _mix = -1;
            _lampAt = Vector3.zero;
            Lamp = null;
        }

        public static bool CanUndo => _here != null && _here.back.Count > 0;
        public static bool CanRedo => _here != null && _here.ahead.Count > 0;
        /// <summary>A combinação pronta em uso, ou -1.</summary>
        public static int Mix => _waiting && !_went ? _mix : _here?.now.mix ?? -1;

        internal static void Mixed(int mix) {
            Settle();
            _mix = mix;
            _went = false;
            Touch();
        }

        private static void Touch() {
            _waiting = true;
            _until = Time.unscaledTime + Calm;
        }

        private static Step Take() {
            var look = JsonUtility.FromJson<LabLook>(JsonUtility.ToJson(Lab.Look));
            // O relógio anda sozinho: não é uma mudança de quem usa.
            if (look.sync) look.hour = 0f;
            string studio = null;
            if (Studio.Inside) {
                var s = JsonUtility.FromJson<StudioLook>(JsonUtility.ToJson(Studio.Look));
                s.spin = 0f;
                studio = JsonUtility.ToJson(s);
            }
            return new Step { look = JsonUtility.ToJson(look), studio = studio, sky = Skies.Now, lamp = _lampAt, mix = _mix };
        }

        /// <param name="changed">Algo do ambiente mudou neste quadro.</param>
        public static void Tick(bool changed) {
            var line = Lines[Studio.Inside ? 1 : 0];
            if (_here != line) {
                // Atravessar a porta não é um passo para desfazer.
                _here = line;
                _waiting = false;
                _mix = line.now.look == null ? -1 : line.now.mix;
                line.now = Take();
                _mix = -1;
                return;
            }
            // Só a mira passando por uma luz: não é uma mudança.
            if (PlaySession.Current?.Walk?.Model?.Edit.Peeking == true) return;
            if (changed) Touch();
            if (_waiting && Time.unscaledTime >= _until) Settle();
        }

        private static void Settle() {
            if (!_waiting || _here == null) return;
            _waiting = _went = false;
            var now = Take();
            _mix = -1;
            if (now.Same(_here.now)) return;
            _here.back.Add(_here.now);
            if (_here.back.Count > Most) _here.back.RemoveAt(0);
            _here.ahead.Clear();
            _here.now = now;
        }

        public static void Undo() => Go(false);
        public static void Redo() => Go(true);

        private static void Go(bool ahead) {
            if (_here == null) return;
            Settle();
            List<Step> from = ahead ? _here.ahead : _here.back, to = ahead ? _here.back : _here.ahead;
            if (from.Count == 0) return;
            var next = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(_here.now);
            _here.now = next;
            _went = true;
            Touch();
            Lab.Put(JsonUtility.FromJson<LabLook>(next.look));
            if (next.studio != null) Studio.Recall(next.studio, next.sky);
            else Skies.Recall(next.sky);
            if (next.lamp != _lampAt) {
                _lampAt = next.lamp;
                if (Lamp != null) Lamp.position = _lampAt;
            }
        }

        /// <summary>A planta vai mover a luz móvel: onde ela está agora é o ponto de volta.</summary>
        internal static void Grab() {
            Settle();
            if (Lamp == null || _here == null) return;
            _lampAt = Lamp.position;
            _here.now.lamp = _lampAt;
        }

        internal static void Move(Vector3 to) {
            if (Lamp == null) return;
            Lamp.position = _lampAt = to;
            Touch();
        }
    }
}
