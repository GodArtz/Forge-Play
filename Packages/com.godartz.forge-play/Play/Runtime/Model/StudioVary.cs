using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Variações: a mesma pose de outro jeito, e o ângulo escolhido olhando para ela.</summary>
    public sealed partial class StudioModel {
        private const string VaryKey = "GodArtz.Forge.Play.Vary";
        private const int Tries = 24, MostVaried = 24;
        public static readonly (VaryPart part, string name, string note)[] VaryParts = {
            (VaryPart.Body, "Corpo", "Peso, quadril e tronco"), (VaryPart.Head, "Cabeça", "O jeito da cabeça"), (VaryPart.Arms, "Braços", "Braços e mãos"),
            (VaryPart.Legs, "Pernas", "Lugar e ponta dos pés"), (VaryPart.Look, "Olhar", "Para onde olha"), (VaryPart.Camera, "Ângulo", "A câmera da foto")
        };

        private readonly List<((PoseRecipe, bool, PoseTwist) key, AnimationClip clip)> _varied = new List<((PoseRecipe, bool, PoseTwist), AnimationClip)>();
        private readonly Dictionary<PoseRecipe, PoseCheck> _checks = new Dictionary<PoseRecipe, PoseCheck>();
        private float _rest = -1f, _rescale = -1f;

        /// <summary>O que o usuário guardou: a próxima variação não mexe nisso.</summary>
        public VaryPart Kept { get; private set; }
        public void ToggleKept(VaryPart p) => Kept ^= p;
        /// <summary>A escolhida está numa variação, e não na pose como foi feita.</summary>
        public bool Varied => Present && _now.twist != null;
        /// <summary>Quantas tentativas a última variação levou. Para os testes.</summary>
        internal int Tried { get; private set; }

        public static float VaryAmount { get => PlayerPrefs.GetFloat(VaryKey, 0.6f); private set => PlayerPrefs.SetFloat(VaryKey, value); }
        private Knob _vary;
        public Knob VaryKnob => _vary ??= new Knob {
            name = "Quanto variar", min = 0.1f, max = 1f, normal = 0.6f, step = 0.05f, text = Percent, tip = "Pouco muda detalhes; muito também muda o lugar dos braços e da câmera. Vale na hora para a variação em uso",
            get = () => VaryAmount, set = v => { VaryAmount = v; if (Varied) _rescale = UnityEngine.Time.unscaledTime + 0.15f; }
        };

        /// <summary>Numa pose de grupo mudam todas; fora dela, só a escolhida.</summary>
        private List<CastMember> Varying => Team == null ? new List<CastMember> { _now } : Order().Take(Team.Count).ToList();

        /// <summary>A mesma pose, de outro jeito.</summary>
        public void VaryPose() {
            if (!Studio.Inside) { _walk.Tell("Entre no estúdio para variar a pose"); return; }
            if (!Present) Pose();
            if (!Present) return;
            var who = Varying.Where(c => c.move?.recipe != null).ToList();
            if (who.Count == 0) { Say("A variação vale para as poses do Forge. Clipes ficam como são"); return; }
            const VaryPart body = VaryPart.Body | VaryPart.Head | VaryPart.Arms | VaryPart.Legs | VaryPart.Look;
            if ((Kept & body) == body) { Say("Está tudo guardado. Solte alguma parte para variar"); return; }
            Edit.Mark(EditPart.Shot);
            foreach (var c in who) Twist(c, Another(c));
            if ((Kept & VaryPart.Camera) == 0) Camera.Search(false, VaryAmount);
        }

        /// <summary>Outro ângulo, que mostra o rosto e não corta mãos nem orelhas.</summary>
        public void VaryAngle() {
            if (!Studio.Inside) { _walk.Tell("Entre no estúdio para variar o ângulo"); return; }
            if ((Kept & VaryPart.Camera) != 0) { Say("O ângulo está guardado. Solte para variar"); return; }
            Edit.Mark(EditPart.Camera);
            Camera.Search(true, VaryAmount);
        }

        /// <summary>A pose volta a ser como foi feita. O lugar, o rosto e a câmera ficam.</summary>
        public void Unvary() {
            if (!Present || Varying.All(c => c.twist == null)) { Say("A pose já está sem variação"); return; }
            Edit.Mark(EditPart.Pose);
            foreach (var c in Varying) Twist(c, null);
        }

        private void Twist(CastMember c, PoseTwist t) {
            var chosen = _now;
            _now = c;
            Watch(c, t);
            Show(c.move, t);
            c.Stir();
            _now = chosen;
        }

        /// <summary>O olhar vai junto, a não ser que o usuário tenha escolhido outro.</summary>
        private void Watch(CastMember c, PoseTwist t) {
            if ((Kept & VaryPart.Look) != 0 && t != null) return;
            var ours = c.gaze == ModelGaze.Camera || c.gaze == ModelGaze.Manual && c.twist?.Away is Vector2 was && was == c.look;
            if (!ours) return;
            var away = t?.Away;
            c.gaze = away == null ? ModelGaze.Camera : ModelGaze.Manual;
            if (away != null) c.look = away.Value; else if (c.twist?.Away != null) c.look = default;
            c.follow = t?.Follow ?? 0.35f;
        }

        /// <summary>O que não pode mudar nesta pose: o abraço soltaria e a mão entraria na mesa.</summary>
        private VaryPart Fixed(CastMember c) =>
            Team != null && Team.still ? VaryPart.Body | VaryPart.Head | VaryPart.Arms | VaryPart.Look
            : c.move.recipe.item == PoseItem.Chair || Team != null && Team.table ? VaryPart.Body | VaryPart.Arms | VaryPart.Legs : 0;

        private PoseTwist Another(CastMember c) {
            var r = c.move.recipe;
            var kept = Kept & ~VaryPart.Camera | Fixed(c);
            for (Tried = 1; Tried <= Tries; Tried++) {
                var t = PoseTwist.Next(c.twist, kept, VaryAmount, r.moves, Team != null);
                // As primeiras tentativas pedem que ela seja mesmo outra.
                if (Tried < 8 && kept == 0 && t.Far(c.twist) < VaryAmount * 0.22f) continue;
                if (Natural(r, t)) return t;
            }
            return Calm(r, PoseTwist.Next(c.twist, kept, VaryAmount, r.moves, Team != null), kept);
        }

        /// <summary>Enfraquece até caber no corpo.</summary>
        private PoseTwist Calm(PoseRecipe r, PoseTwist t, VaryPart kept) {
            for (var i = 0; i < 10 && !Natural(r, t); i++) t = t.At(i < 6 ? kept : 0, a => i == 9 ? 0f : a * 0.72f);
            return t;
        }

        private bool Natural(PoseRecipe r, PoseTwist t) {
            if (_rest < 0f) _rest = Mathf.Max(Sculptor.Check(PoseBook.All.First(p => p.name == "Confiante"), null).torso);
            if (r.seal) return NaturalSeal(r, t);
            if (!_checks.TryGetValue(r, out var was)) _checks[r] = was = Sculptor.Check(r, null);
            return Sculptor.Check(r, t).Natural(was, Sculptor, _rest);
        }

        /// <summary>A barra mexeu: a mesma variação, com outra força, quando a mão para.</summary>
        private void Rescale() {
            if (_rescale < 0f || UnityEngine.Time.unscaledTime < _rescale) return;
            _rescale = -1f;
            if (!Present) return;
            var kept = Kept & ~VaryPart.Camera;
            var who = Varying.Where(c => c.twist != null && c.move?.recipe != null).ToList();
            if (who.Count == 0) return;
            Edit.Mark(EditPart.Pose, "quanto variar");
            foreach (var c in who) Twist(c, Calm(c.move.recipe, c.twist.At(kept, _ => VaryAmount), kept));
        }

        private AnimationClip BakeVaried(PoseRecipe r) {
            var key = (r, _now.flip, _now.twist);
            var at = _varied.FindIndex(q => q.key.Equals(key));
            if (at >= 0) return _varied[at].clip;
            Sculptor.Twist = _now.twist;
            AnimationClip clip;
            try { clip = Sculptor.Bake("Forge · " + r.name, r.seconds, r.moves ? 24 : 8, r.shape, _now.flip); } finally { Sculptor.Twist = null; }
            _varied.Add((key, clip));
            // As antigas são refeitas se um desfazer voltar a elas.
            for (var i = 0; i < _varied.Count && _varied.Count > MostVaried; i++) {
                if (_cast.Exists(c => c.twist == _varied[i].key.Item3)) continue;
                Object.DestroyImmediate(_varied[i].clip);
                _varied.RemoveAt(i--);
            }
            return clip;
        }

        /// <summary>O elenco inteiro como está. Chamar o que volta o põe no lugar.</summary>
        internal Action KeepAll() {
            var now = _now;
            var all = new List<Action>();
            foreach (var c in _cast) { _now = c; all.Add(KeepPose()); }
            _now = now;
            return () => {
                foreach (var back in all) back();
                if (now.Present) _now = now;
                Changed();
            };
        }

        /// <summary>Pose do elenco e câmera, juntas.</summary>
        internal Action KeepShot() {
            var (pose, camera) = (KeepAll(), Camera.Keep());
            return () => { pose(); camera(); };
        }
    }
}
