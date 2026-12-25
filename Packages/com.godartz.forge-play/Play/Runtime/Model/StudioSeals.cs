using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>O selo na mão: qual, em que pose, e as peças que o mostram no estúdio.</summary>
    public sealed partial class StudioModel {
        private const int MostSealed = 24;
        public static readonly ModelMove[] SealPoses = PoseBook.SealPoses.Select(r => new ModelMove { name = r.name, recipe = r }).ToArray();
        public static PoseTeam[] SealTeams => PoseBook.SealTeams;
        /// <summary>Todas as poses de grupo, com e sem selo.</summary>
        internal static IEnumerable<PoseTeam> Teams => Duos.Concat(Trios).Concat(SealTeams).Concat(Loves).Concat(Films);

        private sealed class BakedSeal {
            public PoseRecipe recipe;
            public bool flip;
            public PoseTwist twist;
            public string fit;
            public AnimationClip clip;
            public SealTrack track;
        }

        private readonly List<BakedSeal> _sealed = new List<BakedSeal>();
        private readonly List<CastMember> _with = new List<CastMember>();
        private SealPainter _painter;
        private Transform _room;
        private float _resize = -1f, _resizeTo;

        /// <summary>O selo da escolhida, ou o que ela vai segurar.</summary>
        public SealLook Seal => _now.seal ??= First(_now.number);
        /// <summary>A escolhida está numa pose com selo.</summary>
        public bool Sealed => Present && _now.move?.recipe != null && _now.move.recipe.seal;

        /// <summary>Cada cópia começa com outro selo que o avatar tem mesmo.</summary>
        private SealLook First(int number) {
            AvatarTraits.Look(_session);
            return First(number, _deal);
        }

        internal static SealLook First(int number, PhotoMix deal) {
            var has = AvatarTraits.All.Where(t => t.id != "pc" && AvatarTraits.Has(t.id)).Select(t => t.id).ToList();
            has.Insert(0, SealLook.OfName);
            if (deal != null) return Dealt(deal, number, has);
            return new SealLook { id = has[(number - 1) % has.Count], color = new[] { 0, 1, 3, 4 }[(number - 1) % 4] };
        }

        /// <summary>Quem segura o mesmo selo muda junto.</summary>
        private List<CastMember> Sharing => Team != null && _now.move?.recipe != null && _now.move.recipe.shares ? _cast.Where(c => c.move?.recipe != null && c.move.recipe.shares && c.move.name == _now.move.name).ToList() : new List<CastMember> { _now };

        /// <summary>Muda o selo da escolhida. Se ela não segura nenhum, passa a segurar.</summary>
        private void Reseal(string what, Action<SealLook> change) {
            if (!Studio.Inside) { _walk.Tell("Entre no estúdio para usar o selo"); return; }
            if (!Present) Pose();
            if (!Present) return;
            Edit.Mark(EditPart.Shot, what);
            var look = Seal.With(change);
            if (!Sealed) {
                Team = null;
                _now.seal = look;
                Show(SealPoses[0]);
                Camera.Search(false, 0.2f);
                return;
            }
            var chosen = _now;
            foreach (var c in Sharing) {
                var again = c.track == null || c.seal == null || c.seal.Fit != look.Fit;
                c.seal = look;
                _now = c;
                if (again) { Show(c.move, c.twist); Camera.Search(false, 0.2f); }
                c.Stir();
            }
            _now = chosen;
            Seals();
            Version++;
        }

        public void SetSealForm(int form) => Reseal(null, l => l.form = form);
        public void SetSealColor(int color) => Reseal(null, l => l.color = color);
        public void SetSealId(string id) => Reseal(null, l => l.id = id);
        /// <summary>Um texto livre no selo, com até 24 letras.</summary>
        public void SetSealText(string text) => Reseal("texto do selo", l => { l.id = SealLook.OfText; l.text = text; });

        /// <summary>Uma pose com selo, para a escolhida.</summary>
        public void TakeSeal(ModelMove m) {
            if (!Studio.Inside) { _walk.Tell("Entre no estúdio para usar o selo"); return; }
            if (!Present) Pose();
            if (!Present) return;
            Edit.Mark(EditPart.Shot);
            Show(m);
            Camera.Search(false, 0.2f);
        }

        /// <summary>Larga o selo e volta para uma pose comum.</summary>
        public void DropSeal() {
            if (!Sealed) { Say("Ela não está com selo"); return; }
            Edit.Mark(EditPart.Shot);
            Team = null;
            Show(Poses[0]);
        }

        private Knob _sealSize;
        public Knob SealSize => _sealSize ??= new Knob {
            name = "Tamanho do selo", unit = "×", min = SealLook.MinScale, max = SealLook.MaxScale, normal = 1f, step = 0.05f, tip = "As mãos se ajeitam para o tamanho novo quando a barra para",
            get = () => _resize >= 0f ? _resizeTo : Seal.size, set = v => { _resizeTo = v; _resize = UnityEngine.Time.unscaledTime + 0.15f; }
        };

        private void Resize() {
            if (_resize < 0f || UnityEngine.Time.unscaledTime < _resize) return;
            _resize = -1f;
            if (Sealed && !Mathf.Approximately(Seal.size, _resizeTo)) Reseal("tamanho do selo", l => l.size = _resizeTo);
        }

        // Pose --------------------------------------------------------------------------------

        private AnimationClip BakeSeal(PoseRecipe r) {
            var look = Seal;
            var known = _sealed.Find(b => b.recipe == r && b.flip == _now.flip && Equals(b.twist, _now.twist) && b.fit == look.Fit);
            if (known == null) {
                known = new BakedSeal { recipe = r, flip = _now.flip, twist = _now.twist, fit = look.Fit };
                Sculptor.Use(look);
                Sculptor.Twist = _now.twist;
                try {
                    known.clip = Sculptor.Bake("Forge · " + r.name, r.seconds, r.moves ? 36 : 8, r.shape, _now.flip);
                    known.track = Sculptor.Track;
                } finally {
                    Sculptor.Twist = null;
                    Sculptor.Use(null);
                }
                _sealed.Add(known);
                for (var i = 0; i < _sealed.Count && _sealed.Count > MostSealed; i++) {
                    if (_sealed[i] == known || _cast.Exists(c => c.track == _sealed[i].track)) continue;
                    Object.DestroyImmediate(_sealed[i].clip);
                    _sealed.RemoveAt(i--);
                }
            }
            _now.track = known.track;
            for (var i = 0; i < 2; i++) _now.handRest[i] = Sculptor.RestOf(i);
            return known.clip;
        }

        /// <summary>A pose cabe no corpo, contando o selo na mão.</summary>
        private bool NaturalSeal(PoseRecipe r, PoseTwist t) {
            Sculptor.Use(Seal);
            try { return Sculptor.Check(r, t).Natural(Sculptor.Check(r, null), Sculptor, _rest); } finally { Sculptor.Use(null); }
        }

        // Peças -------------------------------------------------------------------------------

        /// <summary>Quem tem selo ganha a peça, quem largou a perde. O que é de várias tem uma peça só, com a primeira delas.</summary>
        private void Seals() {
            Items();
            foreach (var c in _cast) {
                var r = c.Present ? c.move?.recipe : null;
                if (r == null || !r.seal || c.track == null || r.shares && Owner(c) != c) { c.Unseal(); continue; }
                if (_painter == null) _painter = new SealPainter(_room) { Used = t => _cast.Exists(k => k.prop != null && k.prop.Image == t) };
                c.prop ??= new SealProp(_room);
                c.prop.Dress(c.seal ??= First(c.number), c.track, _painter);
                CarrySeal(c, true);
            }
            if (_cast.TrueForAll(c => c.prop == null)) _painter?.Forget();
            Camera.Regroup();
        }

        /// <summary>O objeto que a pose usa nasce com ela e some com ela.</summary>
        private void Items() {
            foreach (var c in _cast) {
                var r = c.Present ? c.move?.recipe : null;
                if (r == null || r.item == PoseItem.None) { c.DropItem(); continue; }
                var s = Sculptor;
                c.item ??= new PoseProp(_room);
                c.item.Dress(r.item, s.Eye, PoseProp.TallOf(s, r, c.twist), c.itemColor, new Vector2(s.Thigh * 2.3f, s.Leg * 0.62f));
                c.item.Follow(c, true);
            }
        }

        /// <summary>Debaixo do guarda-chuva não chove.</summary>
        private void Shelters() {
            var n = 0;
            if (Studio.Look.rain > 0f) foreach (var c in _cast) if (n < 2 && c.Present && c.item != null && c.item.Kind == PoseItem.Umbrella) StudioExtras.Shelter(n++, c.item.Shade);
            while (n < 2) StudioExtras.Shelter(n++, Vector4.zero);
        }

        private CastMember Owner(CastMember c) => c.move.recipe.shares ? _cast.Find(k => k.Present && k.track != null && k.move?.recipe != null && k.move.recipe.shares && k.move.name == c.move.name) : c;

        /// <summary>Chamado depois que os ossos da cópia chegaram ao lugar do quadro.</summary>
        /// <param name="moved">Falso quando ela descansa: só acompanha se foi levada para outro lugar.</param>
        internal void CarrySeal(CastMember c, bool moved) {
            if (c.track == null || c.move?.recipe == null || !c.move.recipe.seal) return;
            var owner = Owner(c);
            if (owner?.prop == null) return;
            var (at, turn) = (c.Body.position, c.Body.rotation);
            if (!moved && at == c.sealFrom && turn == c.sealFacing) return;
            (c.sealFrom, c.sealFacing) = (at, turn);
            _with.Clear();
            if (c.move.recipe.shares) foreach (var k in _cast) if (k != owner && k.Present && k.track != null && k.move?.recipe != null && k.move.recipe.shares && k.move.name == owner.move.name) _with.Add(k);
            owner.prop.Follow(owner, _with);
        }

        /// <summary>O rosto da companhia mais perto, para quem olha para ela.</summary>
        internal Vector3? Partner(CastMember c) {
            CastMember best = null;
            // Em grupo, quem sobra atrás não conta.
            var near = Team == null ? _cast : Order().GetRange(0, Mathf.Min(Team.Count, _cast.Count));
            foreach (var k in near.Contains(c) ? near : _cast) if (k != c && k.Present && k.rig != null && (best == null || (k.Body.position - c.Body.position).sqrMagnitude < (best.Body.position - c.Body.position).sqrMagnitude)) best = k;
            if (best == null) return null;
            best.rig.Where(out var at, out _, out _);
            return at;
        }

        private void DropSeals() {
            foreach (var c in _cast) c.Unseal();
            _now.Unseal();
            _painter?.Dispose();
            _painter = null;
            foreach (var b in _sealed) Object.DestroyImmediate(b.clip);
            _sealed.Clear();
        }
    }
}
