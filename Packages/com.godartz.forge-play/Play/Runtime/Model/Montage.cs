using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>O estúdio inteiro em texto: cópias, pose, rosto, câmera, visual, moldura e acabamento. Serve para voltar depois de sair.</summary>
    [Serializable]
    internal sealed class Montage {
        [Serializable]
        internal sealed class One {
            public int number;
            public string move = "", card = "", twist = "", seal = "";
            public float cardAmount, follow, speed;
            public int gaze;
            public Vector2 look;
            public bool flip, paused, blinks;
            public bool[] auto, clip, gesture;
            public int[] hands;
            public float[] amount;
            public Vector3 at;
            public float turn;
            /// <summary>Roupas e cores do menu, na hora.</summary>
            public List<string> names = new List<string>();
            public List<float> values = new List<float>();
            /// <summary>Formas do rosto mexidas à mão: malha, nome e valor.</summary>
            public List<string> shapes = new List<string>();
            public List<float> shapeValues = new List<float>();
            public List<int> bones = new List<int>();
            public List<Vector3> turns = new List<Vector3>();
        }

        public List<One> cast = new List<One>();
        public int now, lead, lineup = -1;
        public string team = "", avatar = "", when = "", title = "";
        public float space = 1f;
        public string look = "", finish = "", thumb = "", words = "", skyFile = "";
        public int skyOwn = -1;
        public bool thumbOn, everyone = true;
        public int[] only;
        public float[] camera;
        public int frame;
        public string shot = "";
    }

    public sealed partial class StudioModel {
        /// <summary>Lê de novo o que está guardado: fora do Play, ninguém avisa que mudou.</summary>
        internal static Montage Reread() {
            _montageRead = false;
            return Last;
        }

        private const string MontageKey = "GodArtz.Forge.Play.Montage";
        private static Montage _montage;
        private static bool _montageRead;
        private readonly List<(float at, Action run)> _later = new List<(float, Action)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetMontage() {
            _montage = null;
            _montageRead = false;
        }

        internal static Montage Last {
            get {
                if (_montageRead) return _montage;
                _montageRead = true;
                try { _montage = JsonUtility.FromJson<Montage>(PlayerPrefs.GetString(MontageKey, "")); } catch (ArgumentException) { _montage = null; }
                return _montage;
            }
        }

        /// <summary>Há uma montagem guardada da última vez que você saiu do estúdio.</summary>
        public static bool HasMontage => Last != null && Last.look != "";
        public static string MontageTitle => HasMontage ? Last.title : "";

        internal void Say(string text) => _walk.Tell(text);

        private string KeyOf(ModelMove m) => m == null ? "" : m.recipe != null ? SeatOf(m) ?? "f:" + m.recipe.name : m.clip != null && Key(m.clip) is string k ? "c:" + k : "";

        /// <summary>As poses em grupo não estão na lista: valem pelo grupo e pelo lugar.</summary>
        private static string SeatOf(ModelMove m) {
            foreach (var t in Teams) for (var i = 0; i < t.Count; i++) if (t.name == m.name && t.seats[i].pose == m.recipe) return $"t:{i}:{t.name}";
            if (m.recipe.seal) return "s:" + m.recipe.name;
            return null;
        }

        private ModelMove MoveOf(string key) {
            if (key.StartsWith("t:", StringComparison.Ordinal)) {
                var part = key.Split(new[] { ':' }, 3);
                var team = Teams.FirstOrDefault(t => t.name == part[2]);
                return team == null || !int.TryParse(part[1], out var i) || i >= team.Count ? null : new ModelMove { name = team.name, recipe = team.seats[i].pose };
            }
            if (key.StartsWith("s:", StringComparison.Ordinal)) return Array.Find(SealPoses, p => p.name == key.Substring(2));
            if (key.StartsWith("f:", StringComparison.Ordinal)) return Array.Find(Poses, p => p.name == key.Substring(2));
            if (!key.StartsWith("c:", StringComparison.Ordinal)) return null;
            var clip = Find(key.Substring(2));
            return clip == null ? null : Own.Concat(Added).FirstOrDefault(m => m.clip == clip) ?? new ModelMove { name = clip.name, clip = clip };
        }

        private Montage Take() {
            var m = new Montage {
                now = Number, lead = _lead?.number ?? 0, lineup = Lineup, team = Team?.name ?? "", space = _space, avatar = _session.Avatar.name, when = DateTime.Now.ToString("HH:mm"),
                look = JsonUtility.ToJson(Studio.Look), finish = JsonUtility.ToJson(Finish.Now), thumb = Thumb.Snapshot(), thumbOn = Thumb.On, words = string.Join(",", Words.Marked.Select(w => w.name))
            };
            var sky = Skies.Now;
            m.skyOwn = sky.own;
            m.skyFile = sky.file != null ? AssetDatabase.GetAssetPath(sky.file) : "";
            Camera.Write(m);
            foreach (var c in _cast.Where(c => c.Present)) {
                var o = new Montage.One {
                    number = c.number, move = KeyOf(c.move), twist = c.twist == null ? "" : JsonUtility.ToJson(c.twist), seal = c.seal == null ? "" : JsonUtility.ToJson(c.seal), card = c.card?.title ?? "", cardAmount = c.cardAmount, follow = c.follow, speed = c.speed, gaze = (int)c.gaze, look = c.look, flip = c.flip, paused = c.paused, blinks = c.blinks,
                    auto = (bool[])c.autoHand.Clone(), clip = (bool[])c.clipHand.Clone(), gesture = (bool[])c.gestureHand.Clone(), amount = (float[])c.amount.Clone(), hands = Array.ConvertAll(c.hands, h => Array.IndexOf(HandShape.All, h)),
                    at = Quaternion.Inverse(Front) * (c.Body.position - _middle()), turn = Mathf.DeltaAngle(_front, c.Body.eulerAngles.y)
                };
                foreach (var p in c.copy.Params.All) if (p.declared && !p.DrivenByAnimation) { o.names.Add(p.name); o.values.Add(p.Value); }
                foreach (var s in c.shapes) if (s.on && s.mesh != null) { o.shapes.Add(s.mesh.name + "/" + s.name); o.shapeValues.Add(s.value); }
                var pose = c.copy.Pose;
                foreach (var b in pose.Held) { o.bones.Add((int)b); o.turns.Add(pose.TurnOf(b)); }
                m.cast.Add(o);
            }
            m.title = (m.cast.Count == 0 ? "Sem cópia" : m.cast.Count == 1 ? _now.move?.name ?? "1 cópia" : m.cast.Count + " cópias") + " · " + Studio.Name + " · " + m.when;
            return m;
        }

        /// <summary>
        /// Quem sai deixa o estúdio limpo: cópias, pose, rosto, câmera, moldura, visual e acabamento voltam ao começo.
        /// Se havia algo montado, fica guardado para o botão de recuperar.
        /// </summary>
        internal void Leave() {
            Edit.EndPeek();
            if (Used) {
                _montage = Take();
                _montageRead = true;
                PlayerPrefs.SetString(MontageKey, JsonUtility.ToJson(_montage));
            }
            Edit.Forget();
            Clean();
            _said.Clear();
            SaidVersion++;
            Locked = 0;
            Kept = 0;
        }

        private bool Used => Present || Mix != null || Finish.Now.Any || Thumb.Pieces.Count > 0 || !Studio.Fresh;

        /// <summary>O estúdio como quem acaba de entrar.</summary>
        private void Clean() {
            _later.Clear();
            Empty();
            Skies.Recall(new Skies.Mark { own = -1 });
            Studio.Restart();
            Thumb.Restart();
            Words.Clear();
            Finish.Now = new PhotoFinish();
            Finish.Compare = false;
            _before = null;
            Mix = null;
            _rolled = null;
            _base = null;
            _keptFinish = "";
            _develop = -1f;
            _rescale = -1f;
            Version++;
        }

        private void Empty() {
            RemoveAll();
            _now = new CastMember(this);
            _lead = null;
            Team = null;
            Lineup = -1;
            _space = 1f;
            Camera.Everyone = true;
            Camera.ShowsYou = false;
            Camera.Fit(PhotoFrame.Bust);
        }

        /// <summary>Monta de novo o que havia quando você saiu do estúdio.</summary>
        public void Recover() {
            if (!Studio.Inside) { Say("Entre no estúdio para recuperar"); return; }
            if (!HasMontage) { Say("Nenhuma montagem guardada"); return; }
            var m = Last;
            Edit.Forget();
            Load(m);
            // Depois que os ossos chegam, é daqui que Desfazer tudo parte.
            _keptFinish = JsonUtility.ToJson(Finish.Now);
            Thumb.KeepMine();
            SetBase();
            var p = _base;
            _later.Add((UnityEngine.Time.unscaledTime + 1.3f, () => { if (_base == p) SetBase(); }));
            Say(m.avatar == _session.Avatar.name ? "Montagem recuperada" : "Montagem recuperada. Ela era de outro avatar: a roupa é a de agora");
        }

        private void Load(Montage m) {
            Empty();
            var here = new Dictionary<int, CastMember>();
            foreach (var o in m.cast) {
                if (!Add()) break;
                _now.number = o.number;
                here[o.number] = _now;
            }
            _cast.Sort((a, b) => a.number.CompareTo(b.number));
            foreach (var o in m.cast) if (here.TryGetValue(o.number, out var c)) Dress(c, o);
            if (here.TryGetValue(m.now, out var chosen)) _now = chosen;
            here.TryGetValue(m.lead, out _lead);
            Team = m.team == "" ? null : Teams.FirstOrDefault(t => t.name == m.team);
            if (Team != null && _cast.Count < Team.Count) Team = null;
            Lineup = m.lineup;
            _space = m.space;
            Studio.Recall(m.look, new Skies.Mark { own = m.skyOwn, file = m.skyFile == "" ? null : AssetDatabase.LoadAssetAtPath<Texture>(m.skyFile) });
            Finish.Now = JsonUtility.FromJson<PhotoFinish>(m.finish) ?? new PhotoFinish();
            Thumb.Recall(m.thumb);
            Thumb.On = m.thumbOn;
            Words.Mark(m.words.Split(',').Select(n => Array.Find(Words.Every, w => w.name == n)).Where(w => w != null));
            Camera.Read(m, _cast);
            if (Present) Clear();
            Changed();
        }

        private void Dress(CastMember c, Montage.One o) {
            _now = c;
            for (var i = 0; i < o.names.Count; i++) if (c.copy.Params.Find(o.names[i]) is ForgeParam p) c.copy.Params.Set(p, o.values[i], "Recuperar");
            c.flip = o.flip;
            c.seal = string.IsNullOrEmpty(o.seal) ? null : JsonUtility.FromJson<SealLook>(o.seal).With(_ => { });
            for (var i = 0; i < 2; i++) {
                (c.autoHand[i], c.clipHand[i], c.gestureHand[i], c.amount[i]) = (o.auto[i], o.clip[i], o.gesture[i], o.amount[i]);
                if (o.hands[i] >= 0 && o.hands[i] < HandShape.All.Length) c.hands[i] = HandShape.All[o.hands[i]];
            }
            Show(MoveOf(o.move) ?? Poses[0], string.IsNullOrEmpty(o.twist) ? null : JsonUtility.FromJson<PoseTwist>(o.twist));
            (c.cardAmount, c.follow, c.speed, c.gaze, c.look, c.blinks) = (o.cardAmount, o.follow, o.speed, (ModelGaze)o.gaze, o.look, o.blinks);
            c.card = (c.rig?.cards ?? Enumerable.Empty<FaceStep>()).FirstOrDefault(f => f.title == o.card);
            c.Body.SetPositionAndRotation(_middle() + Front * o.at, Quaternion.Euler(0f, _front + o.turn, 0f));
            for (var i = 0; i < o.shapes.Count; i++) {
                var key = o.shapes[i];
                var s = c.shapes.Find(q => q.mesh.name + "/" + q.name == key);
                if (s != null) SetShape(s, o.shapeValues[i]);
            }
            c.Stir();
            // O ajuste de osso parte da pose: ela precisa chegar antes.
            if (o.bones.Count > 0 || o.paused) _later.Add((UnityEngine.Time.unscaledTime + 1f, () => {
                if (!c.Present) return;
                for (var i = 0; i < o.bones.Count; i++) c.copy.Pose.Turn((HumanBodyBones)o.bones[i], o.turns[i]);
                c.paused = o.paused;
                c.Stir();
            }));
        }

        private void RunLater() {
            for (var i = _later.Count - 1; i >= 0; i--) {
                if (UnityEngine.Time.unscaledTime < _later[i].at) continue;
                var run = _later[i].run;
                _later.RemoveAt(i);
                run();
            }
        }

        // Pose original --------------------------------------------------------------------

        /// <summary>A escolhida em pé, sem nada feito à mão: ossos, dedos, rosto, olhar e lugar.</summary>
        internal void NaturalPose() {
            if (!Present) return;
            if (Copy.Pose.Active) Copy.Pose.ReleaseAll();
            ClearFace();
            var c = _now;
            c.flip = false;
            (c.cardAmount, c.follow, c.speed, c.gaze, c.look, c.blinks) = (1f, 0.35f, 1f, ModelGaze.Camera, Vector2.zero, true);
            for (var i = 0; i < 2; i++) (c.autoHand[i], c.clipHand[i], c.gestureHand[i], c.amount[i]) = (true, false, false, 1f);
            Team = null;
            Show(Poses[0]);
            if (_cast.Count == 1) { Center(); return; }
            At = new Vector3(At.x, 0f, At.z);
            Turn = 0f;
        }

        /// <summary>Guarda a escolhida como está. Chamar o que volta a põe no lugar.</summary>
        internal Action KeepPose() {
            if (!Present) return () => { };
            var c = _now;
            var (team, lineup) = (Team, Lineup);
            var (twist, seal) = (c.twist, c.seal);
            var (move, card, amount, follow, speed, gaze, look, flip, paused, blinks) = (c.move, c.card, c.cardAmount, c.follow, c.speed, c.gaze, c.look, c.flip, c.paused, c.blinks);
            var hands = Enumerable.Range(0, 2).Select(i => (c.autoHand[i], c.clipHand[i], c.gestureHand[i], c.amount[i], c.hands[i])).ToArray();
            var shapes = c.shapes.Where(s => s.on).Select(s => (s, s.value)).ToArray();
            var (left, right) = (GestureOf(true), GestureOf(false));
            var (at, turn) = (c.Body.position, c.Body.rotation);
            var held = c.copy.Pose.Active;
            return () => {
                if (!c.Present) return;
                _now = c;
                (Team, Lineup) = (team, lineup);
                c.flip = flip;
                c.seal = seal;
                for (var i = 0; i < 2; i++) (c.autoHand[i], c.clipHand[i], c.gestureHand[i], c.amount[i], c.hands[i]) = hands[i];
                Show(move, twist);
                foreach (var s in c.shapes) if (s.on && shapes.All(q => q.s != s)) Free(s);
                foreach (var (s, v) in shapes) SetShape(s, v);
                SetGesture(true, left);
                SetGesture(false, right);
                (c.card, c.cardAmount, c.follow, c.speed, c.gaze, c.look, c.paused, c.blinks) = (card, amount, follow, speed, gaze, look, paused, blinks);
                c.Body.SetPositionAndRotation(at, turn);
                // Os ossos têm o próprio desfazer.
                if (held && !c.copy.Pose.Active) c.copy.Pose.Undo(); else if (!held && c.copy.Pose.Active) c.copy.Pose.ReleaseAll();
                c.Stir();
                Changed();
            };
        }
    }
}
