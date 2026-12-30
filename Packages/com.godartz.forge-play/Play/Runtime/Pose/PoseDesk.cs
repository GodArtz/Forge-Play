using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Uma posição guardada, com miniatura. Só existe no Play.</summary>
    public sealed class PoseShot {
        internal readonly Dictionary<HumanBodyBones, Quaternion> turns = new Dictionary<HumanBodyBones, Quaternion>();
        internal Vector3 hips;
        internal UnityEngine.Avatar rig;
        public RenderTexture Picture { get; internal set; }
    }

    /// <summary>A mesa da pose: em quem se mexe, os ajustes e as posições guardadas. Vale na aba Pose, na Scene e na tela do jogo.</summary>
    public sealed class PoseDesk : IStudy {
        public const int Slots = 5;
        private const string SaveKey = "GodArtz.Forge.Play.Pose";

        [Serializable]
        private sealed class Data {
            public float follow = 0.6f, power = 0.6f;
            public bool limits = true, live, solid = true;
        }

        private static Data _data;
        private static Data Saved => _data ??= JsonUtility.FromJson<Data>(PlayerPrefs.GetString(SaveKey, "{}")) ?? new Data();
        private static void Save() => PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Saved));

        /// <summary>Quanto os vizinhos acompanham, de 0 a 1.</summary>
        public static float Follow { get => Saved.follow; set { Saved.follow = Mathf.Clamp01(value); Save(); } }
        /// <summary>Limites naturais das articulações.</summary>
        public static bool Limits { get => Saved.limits; set { Saved.limits = value; Save(); } }
        /// <summary>Braço, perna, tronco e cabeça não entram uns nos outros.</summary>
        public static bool Solid { get => Saved.solid; set { Saved.solid = value; Save(); } }
        /// <summary>O outro lado do corpo copia o que se faz, na hora.</summary>
        public static bool Live { get => Saved.live; set { Saved.live = value; Save(); } }
        public static Knob Friends { get; } = new Knob {
            name = "Acompanhar", tip = "Quanto os ossos vizinhos acompanham o que você mexe", min = 0f, max = 1f, normal = 0.6f, step = 0.05f,
            get = () => Follow, set = v => Follow = v, text = v => Mathf.RoundToInt(v * 100f) + "%"
        };

        /// <summary>A força do "Analisar e corrigir", de 0 a 1: em 0 ele só tira defeitos.</summary>
        public static float Power { get => Saved.power; set { Saved.power = Mathf.Clamp01(value); Save(); } }
        public static Knob Strength { get; } = new Knob {
            name = "Força da correção", tip = "Em 0% só os defeitos: o que se atravessa, pé fora do chão, juntas forçadas. Quanto mais força, mais solta e natural a pose fica", min = 0f, max = 1f, normal = 0.6f, step = 0.05f,
            get = () => Power, set = v => Power = v, text = v => Mathf.RoundToInt(v * 100f) + "%"
        };

        private static readonly PoseShot[] _shots = new PoseShot[Slots];
        public static IReadOnlyList<PoseShot> Shots => _shots;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() {
            for (var i = 0; i < Slots; i++) Forget(i);
        }

        private readonly PlaySession _session;
        private FixedCopy _target;
        private bool _on;
        private int _develop = -1;
        private float _since;

        internal PoseDesk(PlaySession session) => _session = session;

        /// <summary>Os ossos acendem e respondem ao mouse, na Scene e na tela do jogo.</summary>
        public bool On {
            get => _on;
            set {
                if (value && !Possible) return;
                if (!value) Editor.Drop();
                if (value && !_on) Turn++;
                _on = value;
                if (value) _session.Sway.On = false;
            }
        }

        /// <summary>Muda a cada vez que liga, para a câmera se posicionar de novo.</summary>
        public int Turn { get; private set; }
        PlaySession IStudy.Subject => Subject;
        Vector3? IStudy.Focus => Editor.Bones.TryGetValue(Editor.Selected, out var bone) && bone != null ? bone.position : (Vector3?)null;

        /// <summary>Só corpo humanoide tem ossos conhecidos.</summary>
        public bool Possible => Editor.Bones.Count > 0;

        /// <summary>Cópia em que se mexe, ou null para o avatar em teste.</summary>
        public FixedCopy Target {
            get {
                if (_target != null && !_target.Alive) _target = null;
                return _target;
            }
            set {
                if (_target == value || value != null && !value.Alive) return;
                Editor.Drop();
                var bone = Editor.Selected;
                _target = value;
                Editor.Select(bone);
                Turn++;
            }
        }

        public PoseEditor Editor => Target?.Pose ?? _session.Pose;
        internal PlaySession Subject => Target?.Session ?? _session;
        public string TargetName => Target?.Name ?? "Você";
        /// <summary>Por que o último pedido não valeu, ou null.</summary>
        public string Note { get; private set; }

        // Poses prontas ------------------------------------------------------------------

        private int _shelf, _pose = -1;
        public static IEnumerable<string> ShelfNames { get { foreach (var s in PoseBook.Shelves) yield return s.name; } }
        public static IEnumerable<string> PosesOf(int shelf) { foreach (var p in PoseBook.Shelves[shelf].poses) yield return p.name; }
        public string Shelf => PoseBook.Shelves[_shelf].name;
        /// <summary>O nome da pose pronta em que o corpo está, ou o que falta fazer.</summary>
        public string ReadyName => Editor.Ready ?? "Escolher";

        public void StepShelf(int by) {
            _shelf = (_shelf + by + PoseBook.Shelves.Length) % PoseBook.Shelves.Length;
            _pose = -1;
        }

        public void StepPose(int by) {
            var poses = PoseBook.Shelves[_shelf].poses;
            _pose = _pose < 0 ? by > 0 ? 0 : poses.Length - 1 : (_pose + by + poses.Length) % poses.Length;
            Strike(poses[_pose].name);
        }

        public void Strike(string name) {
            for (var i = 0; i < PoseBook.Shelves.Length; i++) {
                var at = Array.FindIndex(PoseBook.Shelves[i].poses, p => p.name == name);
                if (at >= 0) (_shelf, _pose) = (i, at);
            }
            Editor.Strike(name);
        }

        // Posições ---------------------------------------------------------------------

        public void Keep(int slot) {
            Forget(slot);
            _shots[slot] = Editor.Shoot();
            Note = null;
            _develop = slot;
            _since = 0f;
        }

        public void Recall(int slot) {
            var shot = _shots[slot];
            if (shot == null) return;
            Note = shot.rig == Editor.Animator.avatar ? null : $"A posição {slot + 1} é de outro avatar";
            if (Note == null) Editor.Show(shot);
        }

        public bool Showing(int slot) => _shots[slot] != null && Editor.Shows(_shots[slot]);

        public static void Forget(int slot) {
            if (_shots[slot]?.Picture != null) Object.Destroy(_shots[slot].Picture);
            _shots[slot] = null;
        }

        /// <summary>A miniatura espera o corpo chegar à pose.</summary>
        internal void LateTick(float dt) {
            if (_develop < 0) return;
            _since += dt;
            if (!Editor.Settled && _since < 0.6f) return;
            if (_shots[_develop] != null) _shots[_develop].Picture = Photograph();
            _develop = -1;
        }

        private RenderTexture Photograph() {
            var t = Subject.Avatar.transform;
            var eye = Subject.Body.EyeHeight;
            var picture = new RenderTexture(132, 176, 24) { name = "Forge posição", antiAliasing = 4 };
            var go = new GameObject("Forge miniatura") { hideFlags = HideFlags.HideAndDontSave };
            var c = go.AddComponent<Camera>();
            c.enabled = false;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.13f, 0.13f, 0.15f);
            c.cullingMask = ~((1 << PhotoCamera.HiddenLayer) | (1 << 5));
            c.fieldOfView = 26f;
            c.nearClipPlane = eye * 1.4f;
            c.farClipPlane = eye * 5.6f;
            c.targetTexture = picture;
            var side = t.rotation * Quaternion.Euler(6f, 200f, 0f);
            go.transform.SetPositionAndRotation(t.position + Vector3.up * eye * 0.62f + side * Vector3.back * eye * 3.95f, side);
            c.Render();
            c.targetTexture = null;
            Object.Destroy(go);
            return picture;
        }
    }
}
