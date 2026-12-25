using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    public enum FaceRun { None, Demo, Card, Scan }
    public enum FaceEye { Zoom, Mirror, Free }

    /// <summary>Demonstração do Face Tracking: percorre o rosto sozinha, mostra uma expressão ou procura problemas. Nada fica no avatar.</summary>
    public sealed class FaceDemo {
        internal const string Source = "Demonstração";
        private const string SaveKey = "GodArtz.Forge.Play.Face";
        private const float Rise = 0.35f, Rest = 0.22f, Smooth = 0.11f, Lag = 0.06f, Gone = 0.004f;
        internal const float Travel = 0.9f;
        public const float MinSpeed = 0.25f, MaxSpeed = 3f;
        public static readonly string[] EyeNames = { "Zoom no rosto", "Espelho facial", "Câmera livre" };
        public static readonly string[] EyeNotes = {
            "A câmera chega perto do rosto. O mouse gira em volta e a roda aproxima; andar solta a câmera",
            "Abre o espelho facial no canto e a câmera não sai do lugar. Só mostra o seu avatar", "A câmera fica com você"
        };

        [Serializable]
        private sealed class Data {
            public float speed = 1f;
            public bool loop = true, meters = true;
            public FaceEye eye = FaceEye.Zoom;
        }

        private static Data _data;
        private static Data Saved => _data ??= JsonUtility.FromJson<Data>(PlayerPrefs.GetString(SaveKey, "{}")) ?? new Data();
        private static void Save() => PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Saved));

        public static float Speed { get => Saved.speed; set { Saved.speed = Mathf.Clamp(value, MinSpeed, MaxSpeed); Save(); } }
        public static bool Loop { get => Saved.loop; set { Saved.loop = value; Save(); } }
        /// <summary>Medidores na tela do jogo.</summary>
        public static bool Meters { get => Saved.meters; set { Saved.meters = value; Save(); } }
        public static FaceEye Eye { get => Saved.eye; set { Saved.eye = value; Save(); } }
        public static Knob Pace { get; } = new Knob { name = "Velocidade", unit = "×", min = MinSpeed, max = MaxSpeed, normal = 1f, step = 0.05f, get = () => Speed, set = v => Speed = v };

        private readonly PlaySession _session;
        private readonly float[] _face = new float[FaceKeys.Count], _speed = new float[FaceKeys.Count], _goal = new float[FaceKeys.Count];
        private FaceRig _rig;
        private List<FaceStep> _steps;
        private float _time, _extra, _extraSpeed;
        private int _at;
        private FaceChannel _extraOf;
        private FaceStep _card;
        private FaceScan _scan;
        private IEnumerator<bool> _scanning;
        private FixedCopy _target;

        public FaceRun Run { get; private set; }
        /// <summary>Rodando, ou ainda voltando ao repouso.</summary>
        public bool Busy => _rig != null && _rig.Active;
        /// <summary>O usuário andou: a câmera é dele até a próxima vez.</summary>
        internal bool Released { get; set; }
        /// <summary>Muda a cada começo, para a câmera saber que é outra vez.</summary>
        internal int Turn { get; private set; }

        internal FaceDemo(PlaySession session) => _session = session;

        /// <summary>O rosto escolhido. A leitura do avatar só acontece quando alguém precisa dela.</summary>
        internal FaceRig Rig {
            get {
                Lost();
                return _rig ??= new FaceRig(_target?.Session ?? _session, _target);
            }
        }

        /// <summary>Cópia que faz o rosto, ou null para o avatar em teste.</summary>
        public FixedCopy Target {
            get => _target;
            set {
                if (_target == value) return;
                var run = Run;
                var card = _card;
                Finish();
                _target = value;
                _rig = null;
                Problems = null;
                if (value != null && !value.Alive) return;
                if (run == FaceRun.Demo) Play();
                else if (run == FaceRun.Card) Show(card);
            }
        }

        /// <summary>Muda quando o rosto escolhido é outro.</summary>
        public object Subject => Rig;
        public string TargetName => _target != null ? _target.Name : "Você";
        public string Method => Rig.Method;
        public string Detail => Rig.Detail;
        public bool Any => Rig.Any;
        public IReadOnlyList<FaceStep> Cards => Rig.cards;
        public FaceStep Card => Run == FaceRun.Card ? _card : null;
        /// <summary>Último resultado da busca, ou null.</summary>
        public IReadOnlyList<FaceProblem> Problems { get; private set; }
        public int Tested { get; private set; }

        public string Title {
            get {
                switch (Run) {
                    case FaceRun.Demo: return _steps[_at].title;
                    case FaceRun.Card: return _card.title;
                    case FaceRun.Scan: return "Procurando problemas";
                    default: return Busy ? "Voltando ao repouso" : "Face Tracking";
                }
            }
        }

        public string Status {
            get {
                switch (Run) {
                    case FaceRun.Demo: return $"{_at + 1} de {_steps.Count}" + (Loop ? " · em loop" : "");
                    case FaceRun.Card: return "Expressão";
                    case FaceRun.Scan: return $"{_scan.Tested} de {_scan.Total}" + (_scan.Current != null ? " · " + _scan.Current : "");
                    default: return Method;
                }
            }
        }

        public float Progress {
            get {
                switch (Run) {
                    case FaceRun.Demo: return (_at + Mathf.Clamp01(_time / Length(_steps[_at]))) / _steps.Count;
                    case FaceRun.Scan: return _scan.Total == 0 ? 0f : (float)_scan.Tested / _scan.Total;
                    default: return 0f;
                }
            }
        }

        /// <summary>Texto para o aviso de teste na tela, ou null.</summary>
        internal string Notice => Run == FaceRun.None ? null : "rosto" + (_target != null ? " da " + _target.Name : "") + ": " + (Run == FaceRun.Scan ? "procurando problemas" : Title);

        // Comandos ---------------------------------------------------------------------

        public void Play() {
            if (!Ready()) return;
            _steps = Rig.moves.Concat(Rig.cards).ToList();
            Start(FaceRun.Demo);
            _at = 0;
            // O primeiro movimento espera a câmera chegar ao rosto.
            _time = Eye == FaceEye.Zoom && _session.Walk is WalkMode w && w.View.Closeness < 0.9f ? -Travel * Speed : 0f;
        }

        public void TogglePlay() { if (Run == FaceRun.Demo) Stop(); else Play(); }

        /// <summary>Leva o rosto a uma expressão; a mesma de novo solta.</summary>
        public void Show(FaceStep card) {
            if (Run == FaceRun.Card && _card == card) { Stop(); return; }
            if (!Ready()) return;
            // Trocar de um cartão para outro não refaz a câmera.
            var again = Run != FaceRun.Card;
            _card = card;
            if (again) Start(FaceRun.Card);
        }

        /// <summary>Pula para o próximo movimento.</summary>
        public void Skip(int by) {
            if (Run != FaceRun.Demo) return;
            _at = (_at + by + _steps.Count) % _steps.Count;
            _time = 0f;
        }

        /// <summary>Mede controle por controle.</summary>
        public void Search() {
            if (Run == FaceRun.Scan) { Stop(); return; }
            if (Run != FaceRun.None || Busy) Finish();
            Problems = null;
            _scan = new FaceScan(Rig);
            Start(FaceRun.Scan);
            _scanning = _scan.Run();
        }

        /// <summary>Volta ao repouso com suavidade e devolve os valores do avatar.</summary>
        public void Stop() {
            if (Run == FaceRun.Scan) { Finish(); return; }
            Run = FaceRun.None;
        }

        /// <summary>Para já, sem transição.</summary>
        internal void Finish() {
            Run = FaceRun.None;
            _scanning = null;
            _rig?.End();
            Array.Clear(_face, 0, _face.Length);
            Array.Clear(_speed, 0, _speed.Length);
            _extra = _extraSpeed = 0f;
        }

        private bool Ready() {
            if (Run == FaceRun.Scan) Finish();
            if (Rig.Any) return true;
            _session.Walk?.Tell("Este avatar não tem Face Tracking");
            return false;
        }

        private void Start(FaceRun run) {
            if (!Rig.Active) Rig.Begin();
            Run = run;
            Released = false;
            Turn++;
        }

        /// <summary>A cópia escolhida foi apagada: a demonstração acaba com ela, em vez de passar para o avatar.</summary>
        private void Lost() {
            if (_target == null || _target.Alive) return;
            Finish();
            Target = null;
        }

        // Quadro -----------------------------------------------------------------------

        private static float Length(FaceStep s) => Rise + s.hold + Rest;

        internal void Tick(float dt) {
            Lost();
            if (!Busy || Run == FaceRun.Scan) return;
            var pace = Run == FaceRun.Demo ? Speed : 1f;
            FaceStep now = null;
            var part = 0f;
            if (Run == FaceRun.Demo) {
                _time += dt * pace;
                if (_time >= Length(_steps[_at])) {
                    _time = 0f;
                    if (++_at >= _steps.Count) {
                        _at = 0;
                        if (!Loop) { _at = _steps.Count - 1; Stop(); }
                    }
                }
                if (Run == FaceRun.Demo && _time >= 0f && _time < Length(_steps[_at]) - Rest) now = _steps[_at];
                part = _time;
            } else if (Run == FaceRun.Card) {
                now = _card;
                part = 1f;
            }

            var far = 0f;
            for (var k = 0; k < _face.Length; k++) {
                // O lado direito sai um instante depois do esquerdo, como num rosto de verdade.
                var late = Run == FaceRun.Demo && part < Lag && FaceKeys.Names[k].EndsWith("Right", StringComparison.Ordinal);
                if (!late) _goal[k] = now != null ? now.face[k] : 0f;
                _face[k] = Mathf.Clamp01(Mathf.SmoothDamp(_face[k], _goal[k], ref _speed[k], Smooth / Mathf.Max(1f, pace), Mathf.Infinity, dt));
                far = Mathf.Max(far, _face[k]);
            }
            if (now?.extra != null) _extraOf = now.extra;
            _extra = Mathf.SmoothDamp(_extra, now?.extra != null ? 1f : 0f, ref _extraSpeed, Smooth / Mathf.Max(1f, pace), Mathf.Infinity, dt);
            _rig.Apply(_face, _extraOf, _extra);
            if (Run == FaceRun.None && Mathf.Max(far, _extra) < Gone) Finish();
        }

        internal void LateTick() {
            if (!Busy) return;
            _rig.LateApply();
            if (Run != FaceRun.Scan) return;
            var more = _scanning.MoveNext();
            if (more) return;
            Problems = _scan.Found;
            Tested = _scan.Tested;
            Finish();
            var bad = Problems.Count(p => p.kind != FaceIssue.Note);
            _session.Log("Rosto", bad == 0 ? "nenhum problema medido" : $"{bad} problemas medidos");
            _session.Walk?.Tell(bad == 0 ? "Nenhum problema medido no rosto" : $"{bad} problemas no rosto: veja a aba Rosto");
        }
    }
}
