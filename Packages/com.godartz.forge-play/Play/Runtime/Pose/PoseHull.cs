using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O corpo é sólido: com a pele medida pelo <see cref="BodySkin"/>, uma parte desliza em volta da outra em vez de entrar nela,
    /// a mão e os dedos se moldam ao que tocam, e "Analisar e corrigir" sabe o que arrumar.
    /// O que já encostava no começo do gesto pode continuar como estava, mas não piorar.
    /// </summary>
    internal sealed partial class PoseBody {
        private const int Trunk_ = 0, Head_ = 1, Limbs_ = 2, Mirror_ = 6, Guest_ = 7, Kinds = 8, Samples = 11;
        /// <summary>Quanto uma parte pode afundar na outra, em grossuras dela: pele e pelo cedem um pouco.</summary>
        private const float Soft = 0.3f, SoftFix = 0.6f, SoftHand = 0.15f;

        private readonly Animator _animator;
        private readonly Dictionary<Bone, Vector3> _restAt = new Dictionary<Bone, Vector3>();
        private readonly Dictionary<Bone, Matrix4x4> _stand = new Dictionary<Bone, Matrix4x4>();
        private readonly float[,] _thick = new float[4, 3];
        private readonly float[,] _was = new float[4, Kinds];
        private readonly Vector3[,] _spots = new Vector3[4, Samples];
        private readonly float[,] _fat = new float[4, Samples];
        private readonly Vector3[,] _line = new Vector3[4, 4];
        private Vector3 _skull, _skullAt, _middle, _aside, _hipsAt, _hipsAside;
        private float _round, _soft = Soft, _swivel, _give;
        private BodySkin _skin;
        /// <summary>O último lugar livre deste gesto: quando não há mais como seguir o cursor, o membro para nele em vez de pular.</summary>
        private (Vector3 at, float turn)? _free;

        /// <summary>O outro lado copia o que se faz: nada passa do meio do corpo, onde os dois se encontrariam.</summary>
        public bool Both { get; set; }
        /// <summary>De que lado está quem olha, no espaço do avatar: a mão que entraria no corpo passa pela frente dele, vista daí. Zero: a frente do peito.</summary>
        public Vector3 Toward { get; set; }
        /// <summary>O contato com os outros faz parte da pose, como num abraço: corrigir não os separa.</summary>
        public bool Near { get; set; }
        /// <summary>Quanto tronco e cabeça já entravam em alguém no começo do gesto.</summary>
        private float _bump;
        public float HeadRound { get { Measure(); return _round; } }

        // Medir ----------------------------------------------------------------------------

        private void Measure() {
            var had = _skin?.Parts;
            _skin ??= new BodySkin(_animator, _bones, _rest, _restAt, _stand);
            _skin.Measure();
            if (ReferenceEquals(had, _skin.Parts)) return;
            for (var i = 0; i < _joints.Count; i++) {
                for (var k = 0; k < 2; k++) _thick[i, k] = _skin.PartOf(i, k).mean;
                _thick[i, 2] = _skin.Flat(i).x;
            }
            (_skull, _round) = (_skin.Head.off, _skin.Head.mean);
        }

        // Os outros -------------------------------------------------------------------------

        /// <summary>A pele como o avatar está neste instante, no espaço dele. Não vale no meio de um gesto deste corpo.</summary>
        internal BodySkin Now() {
            foreach (var (real, mine) in _pairs) {
                mine.localPosition = real.localPosition;
                mine.localRotation = real.localRotation;
                mine.localScale = real.localScale;
            }
            Measure();
            _skin.Follow();
            return _skin;
        }

        /// <summary>Ninguém por perto.</summary>
        internal void Leave() => _skin?.Guests.Clear();

        /// <summary>Este corpo passa a esbarrar também no outro. Vale até <see cref="Leave"/>.</summary>
        /// <param name="to">Do espaço do outro para o deste.</param>
        internal void Meet(PoseBody other, Matrix4x4 to) {
            Measure();
            _skin.Meet(other.Now(), to);
        }

        /// <summary>Tronco ou cabeça dentro de outra pessoa, mais do que já estavam.</summary>
        private bool Bumps {
            get {
                if (_skin.Guests.Count == 0) return false;
                _skin.Follow();
                return _skin.Against(false, Vector3.zero, out _) > _bump + _round * 0.02f;
            }
        }

        // Encostar -------------------------------------------------------------------------

        private Vector3 Tip(Joint j) {
            var next = j.arm ? j.side < 0f ? Bone.LeftMiddleProximal : Bone.RightMiddleProximal : j.side < 0f ? Bone.LeftToes : Bone.RightToes;
            Vector3 end = _bones[j.end].position;
            if (Has(next)) return end + (_bones[next].position - end) * (j.arm ? 1.5f : 1.1f);
            return end + (end - _bones[j.lower].position).normalized * j.limb.Length * 0.15f;
        }

        private Vector3 Skull => _bones[Bone.Head].position + Frame(Bone.Head) * _skull;

        /// <summary>Pontos ao longo de cada membro. O começo do braço e da coxa fica de fora: ali ele sai do corpo.</summary>
        private void Spots() {
            _skin.Follow();
            _skullAt = Skull;
            (_middle, _aside) = (_bones[Chest()].position, Frame(Chest()) * Vector3.right);
            (_hipsAt, _hipsAside) = (_bones[Bone.Hips].position, Frame(Bone.Hips) * Vector3.right);
            for (var i = 0; i < _joints.Count; i++) {
                var j = _joints[i];
                Vector3 a = _bones[j.upper].position, b = _bones[j.lower].position, c = _bones[j.end].position, d = Tip(j);
                (_line[i, 0], _line[i, 1], _line[i, 2], _line[i, 3]) = (a, b, c, d);
                // Da palma, os dois cantos também: ela é mais larga do que grossa.
                var flat = _skin.Flat(i);
                var corner = Frame(j.end) * _skin.PartOf(i, 2).e2 * Mathf.Max(0f, flat.y - flat.x);
                for (var k = 0; k < Samples; k++) {
                    var part = k < 3 ? 0 : k < 7 ? 1 : 2;
                    _spots[i, k] = k < 3 ? Vector3.Lerp(a, b, 0.6f + k * 0.2f) : k < 7 ? Vector3.Lerp(b, c, (k - 2) * 0.25f) : k < 9 ? Vector3.Lerp(c, d, (k - 6) * 0.42f) : Vector3.Lerp(c, d, 0.55f) + corner * (k == 9 ? 1f : -1f);
                    _fat[i, k] = k == 2 ? Mathf.Min(_thick[i, 0], _thick[i, 1]) : _thick[i, part];
                }
            }
        }

        /// <summary>Quanto este ponto entra no que está do outro lado, e para que lado ele sairia.</summary>
        private float Into(int limb, int spot, int kind, out Vector3 way) {
            way = Vector3.zero;
            var at = _spots[limb, spot];
            var fat = _fat[limb, spot];
            var arm = _joints[limb].arm;
            switch (kind) {
                case Trunk_:
                case Head_: {
                    var worst = -1f;
                    foreach (var p in _skin.Parts) {
                        if (p.limb != (kind == Trunk_ ? -1 : -2)) continue;
                        // A coxa nasce no quadril e dobra contra a barriga.
                        if (!arm && kind == Trunk_ && spot < 3 && (spot < 2 || p.from == Bone.Hips || p.from == Bone.Spine)) continue;
                        var deep = BodySkin.Into(p, at, fat, out var to);
                        if (deep > worst) (worst, way) = (deep, to);
                    }
                    return worst;
                }
                case Guest_: {
                    var worst = -1f;
                    foreach (var p in _skin.Guests) {
                        var deep = BodySkin.Into(p, at, fat, out var to);
                        if (deep > worst) (worst, way) = (deep, to);
                    }
                    return worst;
                }
                case Mirror_: {
                    if (!Both || spot < 2) return -1f;
                    way = (arm ? _aside : _hipsAside) * _joints[limb].side;
                    return fat - Vector3.Dot(at - (arm ? _middle : _hipsAt), way);
                }
                default: {
                    var other = kind - Limbs_;
                    if (other >= _joints.Count || other == limb) return -1f;
                    var worst = -1f;
                    for (var k = 0; k < 3; k++) {
                        var p = _skin.PartOf(other, k);
                        // As coxas se encostam em cima em quase toda pose.
                        if (k == 0 && !arm && !_joints[other].arm && Vector3.Dot(p.back * (at - p.at), p.axis) < p.length * 0.5f) continue;
                        var deep = BodySkin.Into(p, at, fat, out var to);
                        if (deep > worst) (worst, way) = (deep, to);
                    }
                    return worst;
                }
            }
        }

        /// <summary>Quanto este ponto pode afundar: a pele cede um pouco, a palma quase nada.</summary>
        private float Give(int limb, int spot) => _fat[limb, spot] * (spot > 6 && _joints[limb].arm ? SoftHand : _soft);

        private void Remember() {
            Measure();
            Spots();
            for (var i = 0; i < _joints.Count; i++)
                for (var kind = 0; kind < Kinds; kind++) {
                    _was[i, kind] = 0f;
                    for (var k = 0; k < Samples; k++) _was[i, kind] = Mathf.Max(_was[i, kind], Into(i, k, kind, out _));
                }
            _bump = _skin.Guests.Count == 0 ? 0f : Mathf.Max(0f, _skin.Against(false, Vector3.zero, out _));
        }

        /// <summary>O pior cruzamento além do que pode. Zero ou menos: nada se atravessa.</summary>
        /// <param name="only">Só o que envolve este membro. -1: o corpo inteiro.</param>
        /// <param name="way">Para onde "only" sairia.</param>
        private float Cross(int only, out Vector3 way, out int limb, out int kind) {
            Spots();
            var worst = -1f;
            (way, limb, kind) = (Vector3.zero, -1, -1);
            for (var i = 0; i < _joints.Count; i++)
                for (var w = 0; w < Kinds; w++) {
                    if (only >= 0 && i != only && w != Limbs_ + only) continue;
                    for (var k = 0; k < Samples; k++) {
                        var deep = Into(i, k, w, out var to);
                        if (deep <= 0f) continue;
                        deep -= Mathf.Max(Give(i, k), _was[i, w] + _fat[i, k] * 0.03f);
                        if (deep <= worst) continue;
                        (worst, way, limb, kind, _worst) = (deep, i == only || only < 0 ? to : -to, i, w, i == only ? k : -1);
                    }
                }
            return worst;
        }

        /// <summary>O ponto do membro que ficou pior na última conta, ou -1 se é o outro que entra nele.</summary>
        private int _worst;

        private bool Crossing => Cross(-1, out _, out _, out _) > 0f || Bumps;

        /// <summary>Leva a ponta do membro até perto de "goal", por onde ele não atravessa nada.</summary>
        /// <param name="place">Põe o membro no lugar pedido, com o cotovelo girado estes graus.</param>
        private void Around(Joint j, Vector3 goal, Action<Vector3, float> place) {
            var limb = _joints.IndexOf(j);
            var least = float.MaxValue;
            var found = (goal, swivel: 0f);
            // Sai para o lado de quem olha: a mão continua debaixo do cursor. A que começou atrás do corpo desliza por trás.
            var front = Toward == Vector3.zero ? Frame(Chest()) * Vector3.forward : Toward.normalized;
            // Medido na altura da mão: de braço solto ela fica ao lado do quadril, e não do peito.
            var beside = Mathf.Abs(_at[j.end].y - _at[Bone.Hips].y) < Mathf.Abs(_at[j.end].y - _at[Chest()].y) ? Bone.Hips : Chest();
            if (Vector3.Dot(_at[j.end] - _at[beside], front) < -_skin.PartOf(-1, 0).mean * 0.6f) front = -front;
            var turns = _swivel == 0f ? new[] { 0f, 25f, -25f, 50f, -50f } : new[] { 0f, _swivel, 25f, -25f, 50f, -50f };
            foreach (var turn in turns) {
                var at = goal;
                for (var k = 0; k < 9; k++) {
                    // Pela porta dos fundos não: a mão que vai pela frente não aparece nas costas.
                    if (Vector3.Dot(at - goal, front) < -j.limb.Length * 0.12f || Vector3.ProjectOnPlane(at - goal, front).magnitude > j.limb.Length * 0.3f) break;
                    place(at, turn);
                    var deep = Cross(limb, out var way, out _, out var kind);
                    if (deep <= 0f) {
                        _swivel = turn;
                        _free = (at, turn);
                        return;
                    }
                    // Longe do que foi pedido não vale: o membro pularia para o outro lado do corpo.
                    var cost = deep + Vector3.ProjectOnPlane(at - goal, front).magnitude * 0.15f;
                    if (cost < least) (least, found) = (cost, (at, turn));
                    var on = Vector3.Dot(front, way);
                    var slides = j.arm && _worst > 5 && (kind < Limbs_ || kind == Guest_) && on > -0.4f;
                    at += (slides ? front / Mathf.Max(on, 0.45f) : way) * (deep * 1.15f + j.limb.Length * 0.002f);
                }
            }
            // Não há como chegar: para no último ponto livre do caminho.
            var (from, bent) = _free ?? (_at[j.end], 0f);
            float good = 0f, bad = 1f;
            for (var k = 0; k < 7; k++) {
                var t = (good + bad) * 0.5f;
                place(Vector3.Lerp(from, found.goal, t), Mathf.Lerp(bent, found.swivel, t));
                if (Cross(limb, out _, out _, out _) <= 0f) good = t; else bad = t;
            }
            place(Vector3.Lerp(from, found.goal, good), Mathf.Lerp(bent, found.swivel, good));
        }

        /// <summary>Gira o cotovelo ou o joelho em volta da linha que vai do ombro à mão, sem tirar a mão do lugar.</summary>
        private void Swivel(Joint j, float degrees) {
            if (degrees == 0f) return;
            var u = _bones[j.upper];
            var e = _bones[j.end];
            var kept = e.rotation;
            u.rotation = Quaternion.AngleAxis(degrees * j.side, (e.position - u.position).normalized) * u.rotation;
            e.rotation = kept;
        }

        /// <summary>A palma se deita na pele perto dela e cada dedo fecha até encostar.</summary>
        private void Mold(Joint j, bool limits) {
            var limb = _joints.IndexOf(j);
            if (!j.arm || !_skin.Open(limb)) return;
            var kept = _order.ConvertAll(b => _bones[b].localRotation);
            var before = Mathf.Max(0f, Cross(limb, out _, out _, out _));
            var much = 0f;
            for (var pass = 0; pass < 3; pass++) {
                much = _skin.Lay(limb, 0.45f, true);
                if (much <= 0f) break;
                if (limits) Clamp(j.end);
                var deep = Cross(limb, out var way, out _, out _);
                if (deep <= 0f) break;
                var hand = _bones[j.end].rotation;
                Reach(j, _bones[j.end].position + way * (deep * 1.1f), 0f);
                _bones[j.end].rotation = hand;
            }
            if (much > 0f && Cross(limb, out _, out _, out _) > before + 1e-5f) {
                for (var i = 0; i < _order.Count; i++) _bones[_order[i]].localRotation = kept[i];
                Spots();
            }
            _skin.Fingers(limb, much, true);
        }

        /// <summary>Quem ficou no caminho sai da frente: a parte que entrou desliza até a pele.</summary>
        /// <returns>Falso se não havia para onde ir.</returns>
        private bool Slide(bool limits) {
            for (var pass = 0; pass < 4; pass++) {
                var deep = Cross(-1, out _, out var limb, out var kind);
                if (deep <= 0f) return !Bumps;
                if (kind >= Limbs_ && kind < Mirror_ && !_joints[limb].arm && _joints[kind - Limbs_].arm) limb = kind - Limbs_;
                var j = _joints[limb];
                Push(j, _bones[j.end].position);
                if (Cross(limb, out _, out _, out _) > deep * 0.8f) return false;
                Mold(j, limits);
            }
            return !Crossing;
        }

        /// <summary>O corpo como está neste quadro: os braços que entram nele saem até a pele.</summary>
        /// <returns>Falso se nada precisou mudar.</returns>
        internal bool Keep(bool left = true, bool right = true) {
            foreach (var (real, mine) in _pairs) {
                mine.localPosition = real.localPosition;
                mine.localRotation = real.localRotation;
                mine.localScale = real.localScale;
            }
            _swivel = 0f;
            Mark();
            Measure();
            Array.Clear(_was, 0, _was.Length);
            var moved = false;
            for (var i = 0; i < _joints.Count; i++) {
                if (!_joints[i].arm || !(_joints[i].side < 0f ? left : right) || Cross(i, out _, out _, out _) <= 0f) continue;
                Push(_joints[i], _bones[_joints[i].end].position);
                Mold(_joints[i], false);
                moved = true;
            }
            return moved;
        }

        // Analisar e corrigir ---------------------------------------------------------------

        private static string Called(Joint j) => (j.arm ? "o braço " : "a perna ") + (j.side < 0f ? "E" : "D");

        /// <summary>
        /// Arruma o que está errado sem trocar a pose: juntas além do natural, partes que se atravessam, pé dentro do chão, corpo sem apoio e mão na frente dos olhos.
        /// O gesto tem de ter começado por <see cref="Load"/>. Quem mudou sai em <see cref="Changed"/>.
        /// </summary>
        /// <param name="mine">Os ossos que o usuário mexeu: só neles uma junta além do natural é engano.</param>
        /// <param name="pure">A pose sem o que foi mudado à mão. O que nela já encosta é de propósito. Null: não há pose por baixo.</param>
        /// <param name="camera">Onde está a câmera, no espaço do avatar. Null: ninguém está fotografando.</param>
        /// <param name="eyes">Onde estão os olhos. Null: na frente da cabeça.</param>
        /// <param name="power">0 só tira os defeitos; daí até 1, a pose fica cada vez mais solta. 0,6 é o normal.</param>
        /// <returns>O que foi corrigido.</returns>
        public List<string> Fix(HashSet<Bone> mine, Func<Bone, Quaternion> pure, Vector3 pureHips, Vector3? camera, Vector3? eyes = null, float power = 0.6f) {
            Measure();
            var said = new List<string>();
            // Um clique resolve tudo o que dá: sobre o próprio resultado não há o que fazer.
            if (_done != null && _done.Matches(this, power, camera)) return said;
            var start = new Dictionary<Bone, Quaternion>(_start);
            var (hips, first) = (_hipsLocal, _first);
            var (both, soft, was) = (Both, _soft, (float[,])_was.Clone());
            var leg = _joints.Find(j => !j.arm)?.limb.Length ?? 0.8f;
            Both = false;
            (_head0, _world0) = (_at[Bone.Head], _world[Bone.Head] * Quaternion.Inverse(_rest[Bone.Head]));
            _soft = SoftFix;
            Array.Clear(_was, 0, _was.Length);
            (float low, float off) usual = (float.NaN, 0f);
            var loosens = power > 0.02f;
            _loose = loosens ? 0.6f / power : 1f;
            _room = loosens ? Mathf.Clamp(0.06f * _loose, 0.03f, 0.13f) : 0.13f;
            _crouch = false;
            Shape shape = null;
            var stands = false;
            if (pure != null) {
                foreach (var b in _order) _bones[b].localRotation = pure(b);
                _bones[Bone.Hips].localPosition = pureHips;
                Remember();
                // Quem só está ao lado não faz parte da pose.
                if (!Near) for (var i = 0; i < _joints.Count; i++) _was[i, Guest_] = 0f;
                stands = Stands(leg);
                _crouch = loosens && stands;
                usual = (Lowest(), Off(leg, out _));
                shape = Measured();
            }
            Restore();
            try {
                // O começo deixa de contar como permissão.
                _first.muscles = new float[first.muscles.Length];
                _give = 0.15f;
                int Ease(Func<Bone, bool> which) {
                    var count = 0;
                    // Cada parte arrumada recomeça o gesto; o que ela torceu não vira permissão.
                    _first.muscles = new float[first.muscles.Length];
                    foreach (var b in _order) {
                        if (!which(b) || PoseEditor.IsFinger(b) || Natural(b)) continue;
                        if (_joints.Exists(j => j.lower == b)) Hinge(b, true, true); else Clamp(b);
                        count++;
                    }
                    return count;
                }
                _aloft = Lifted(leg);
                if (_aloft != null) (_aloftUpper, _aloftLower, _aloftEnd) = (_bones[_aloft.upper].rotation, _bones[_aloft.lower].rotation, _bones[_aloft.end].rotation);
                bool Moved(Bone b) => mine.Contains(b) || Quaternion.Angle(_bones[b].localRotation, start[b]) > 0.1f;
                var bent = Ease(mine.Contains);
                if (bent > 0) said.Add(bent == 1 ? "uma junta passava do natural" : bent + " juntas passavam do natural");
                Mark();
                if (loosens && shape != null) {
                    // Soltar uma junta pode forçar outra: repete até assentar.
                    for (var round = 0; round < 4; round++) {
                        var last_ = _order.ConvertAll(b => _bones[b].localRotation);
                        var more = new List<string>();
                        Organic(shape, stands, mine.Contains, more);
                        Mark();
                        foreach (var t in more) if (!said.Contains(t)) said.Add(t);
                        if (Ease(Moved) > 0) Mark();
                        var step = 0f;
                        for (var i = 0; i < last_.Count; i++) step = Mathf.Max(step, Quaternion.Angle(_bones[_order[i]].localRotation, last_[i]));
                        if (step < 1f) break;
                    }
                }
                if (Holds) Allow();
                Ground(leg, usual.low, said);
                Part_(said);
                Balance(leg, usual.off, said);
                if (camera is { } from) Uncover(from, eyes is { } e ? Quaternion.Inverse(_world0) * (e - _head0) : _skull + new Vector3(0f, _round * 0.1f, _round * 0.6f), said);
                // Arrumar uma coisa pode ter encostado outra.
                Part_(null);
                // E o que saiu do lugar pode ter torcido uma junta: um clique só resolve tudo.
                for (var pass = 0; pass < 2 && Ease(Moved) > 0; pass++) Part_(null);
                // Pousar a mão pode torcer o pulso outra vez: fica o natural sempre que ele não atravessa nada.
                var touch = Cross(-1, out _, out _, out _);
                var last = _order.ConvertAll(b => _bones[b].localRotation);
                if (Ease(Moved) > 0 && Cross(-1, out _, out _, out _) > Mathf.Max(0f, touch))
                    for (var i = 0; i < last.Count; i++) _bones[_order[i]].localRotation = last[i];
                if (Holds) {
                    // O tronco leva os braços e o letreiro juntos: entre eles nada muda.
                    foreach (var b in _order) if (PoseEditor.IsFinger(b) || b == Bone.LeftShoulder || b == Bone.RightShoulder || _joints.Exists(j => j.arm && (j.upper == b || j.lower == b || j.end == b))) _bones[b].localRotation = start[b];
                    Allow();
                    said.RemoveAll(t => t.StartsWith("o braço") || t.StartsWith("a mão"));
                }
                // Deu no mesmo lugar: é o melhor que esta pose permite, e não há o que anunciar.
                var far = Vector3.Distance(_bones[Bone.Hips].localPosition, hips) > leg * 0.01f ? 90f : 0f;
                foreach (var b in _order) far = Mathf.Max(far, Quaternion.Angle(_bones[b].localRotation, start[b]));
                if (far < 5f) {
                    said.Clear();
                    foreach (var k in start) _bones[k.Key].localRotation = k.Value;
                    _bones[Bone.Hips].localPosition = hips;
                }
                _done = new Done(this, power, camera);
                if (Cross(-1, out _, out var left, out _) > 0f) said.Add(Called(_joints[left]) + " ainda encosta: arraste um pouco para fora");
            } finally {
                foreach (var k in start) _start[k.Key] = k.Value;
                (_hipsLocal, _first, Both, _soft, _give) = (hips, first, both, soft, 0f);
                (_loose, _room, _crouch, _aloft) = (1f, 0.13f, false, null);
                Array.Copy(was, _was, was.Length);
            }
            return said;
        }

        /// <summary>O corpo como a última correção o deixou.</summary>
        private sealed class Done {
            private readonly Dictionary<Bone, Quaternion> _turns = new Dictionary<Bone, Quaternion>();
            private readonly Vector3 _hips;
            private readonly Vector3? _camera;
            private readonly float _power;

            public Done(PoseBody b, float power, Vector3? camera) {
                foreach (var k in b._order) _turns[k] = b._bones[k].localRotation;
                (_hips, _camera, _power) = (b._bones[Bone.Hips].localPosition, camera, power);
            }

            public bool Matches(PoseBody b, float power, Vector3? camera) {
                if (Mathf.Abs(power - _power) > 0.001f || (camera == null) != (_camera == null) || camera is { } c && Vector3.Distance(c, _camera.Value) > c.magnitude * 0.01f) return false;
                if (Vector3.Distance(b._hipsLocal, _hips) > _hips.magnitude * 0.002f) return false;
                foreach (var k in _turns) if (!b._start.TryGetValue(k.Key, out var q) || Quaternion.Angle(q, k.Value) > 0.5f) return false;
                return true;
            }
        }

        private Done _done;
        private Quaternion _aloftUpper, _aloftLower, _aloftEnd;

        /// <summary>As mãos num letreiro não saem dele: o que os braços já encostam pode continuar.</summary>
        private void Allow() {
            Spots();
            for (var i = 0; i < _joints.Count; i++)
                for (var kind = 0; kind < Mirror_; kind++) {
                    if (!_joints[i].arm && (kind < Limbs_ || kind - Limbs_ >= _joints.Count || !_joints[kind - Limbs_].arm)) continue;
                    for (var k = 0; k < Samples; k++) _was[i, kind] = Mathf.Max(_was[i, kind], Into(i, k, kind, out _) + _round * 0.1f);
                }
        }

        private Vector3 _head0;
        private Quaternion _world0;

        private float Lowest() {
            var low = float.MaxValue;
            foreach (var b in new[] { Bone.LeftToes, Bone.RightToes, Bone.LeftFoot, Bone.RightFoot }) if (Has(b)) low = Mathf.Min(low, Sole(b));
            return low;
        }

        /// <summary>Altura da sola neste osso: a altura dele menos a que tem parado em pé.</summary>
        private float Sole(Bone b) => _bones[b].position.y - (b == Bone.LeftFoot || b == Bone.RightFoot ? Mathf.Max(0f, _restAt[b].y - Floor) : 0f) * Mathf.Clamp01((Frame(b) * Vector3.up).y) - _thick[2, 2] * 0.3f;

        private float Floor => Has(Bone.LeftToes) ? _restAt[Bone.LeftToes].y : _restAt[Bone.LeftFoot].y - _thick[2, 2];

        /// <param name="usual">Altura da sola mais baixa na pose sem ajustes. NaN: não há; vale o chão.</param>
        private void Ground(float leg, float usual, List<string> said) {
            float low;
            if (float.IsNaN(usual)) {
                low = float.MaxValue;
                foreach (var b in new[] { Bone.LeftToes, Bone.RightToes, Bone.LeftFoot, Bone.RightFoot }) if (Has(b)) low = Mathf.Min(low, _bones[b].position.y);
            } else low = Lowest() - usual;
            if (low > -0.02f * leg) return;
            _bones[Bone.Hips].position += Vector3.up * -low;
            said.Add("o pé entrava no chão");
            Mark();
        }

        /// <summary>Afasta, um por um, os membros que se atravessam.</summary>
        private void Part_(List<string> said) {
            for (var pass = 0; pass < 5; pass++) {
                if (Cross(-1, out _, out var limb, out var kind) <= 0f) return;
                // Entre braço e perna, quem se mexe é o braço: a perna sustenta o corpo.
                if (kind >= Limbs_ && kind < Mirror_ && !_joints[limb].arm && _joints[kind - Limbs_].arm) (limb, kind) = (kind - Limbs_, Limbs_ + limb);
                var j = _joints[limb];
                Vector3 from = _bones[j.end].position;
                Quaternion u = _bones[j.upper].rotation, l = _bones[j.lower].rotation, e = _bones[j.end].rotation;
                var before = Cross(limb, out _, out _, out _);
                Push(j, from, true);
                // Dentro do natural não coube: vale mais não atravessar.
                if (Cross(limb, out _, out _, out _) > before * 0.7f) {
                    (_bones[j.upper].rotation, _bones[j.lower].rotation, _bones[j.end].rotation) = (u, l, e);
                    Push(j, from);
                }
                if (Cross(limb, out _, out _, out _) > before * 0.7f) {
                    _bones[j.upper].rotation = u;
                    _bones[j.lower].rotation = l;
                    _bones[j.end].rotation = e;
                    Mark();
                    return;
                }
                Mold(j, true);
                said?.Add(Called(j) + (kind == Trunk_ ? " entrava no tronco" : kind == Head_ ? " entrava na cabeça" : kind == Guest_ ? " entrava em outro personagem" : " atravessava " + Called(_joints[kind - Limbs_])));
                Mark();
            }
        }

        /// <summary>Como <see cref="Around(Joint, Vector3, Action{Vector3, float})"/>, mas de onde já se atravessa: vai para o ponto livre mais perto.</summary>
        private void Push(Joint j, Vector3 goal, bool limits = false) {
            var limb = _joints.IndexOf(j);
            Quaternion u = _bones[j.upper].rotation, l = _bones[j.lower].rotation, e = _bones[j.end].rotation;
            void Place(Vector3 at, float turn) {
                _bones[j.upper].rotation = u;
                _bones[j.lower].rotation = l;
                Reach(j, at, 0f);
                Swivel(j, turn);
                if (limits) Hinge(j.lower, true, true);
                _bones[j.end].rotation = e;
                if (limits) Clamp(j.end);
            }
            var least = float.MaxValue;
            var found = (goal, turn: 0f);
            foreach (var turn in new[] { 0f, 20f, -20f, 45f, -45f }) {
                var at = goal;
                for (var k = 0; k < 7; k++) {
                    Place(at, turn);
                    var deep = Cross(limb, out var way, out _, out _);
                    var cost = Mathf.Max(0f, deep) * 6f + Vector3.Distance(at, goal) + Mathf.Abs(turn) * 0.0015f * j.limb.Length;
                    if (cost < least) (least, found) = (cost, (at, turn));
                    if (deep <= 0f) break;
                    at += way * (deep * 1.1f + j.limb.Length * 0.003f);
                }
            }
            Place(found.goal, found.turn);
        }

        /// <summary>O centro do peso fica em cima do que está no chão. Pulo, sentado e deitado não têm o que equilibrar.</summary>
        /// <param name="usual">Quanto a pose sem ajustes já se inclina: um passo de caminhada é assim mesmo.</param>
        private void Balance(float leg, float usual, List<string> said) {
            var moved = false;
            for (var pass = 0; pass < 5; pass++) {
                var off = Off(leg, out var back) - Mathf.Max(0f, usual);
                if (off < leg * (moved ? 0.01f : 0.05f)) break;
                Shift(_bones[Bone.Hips].position + back * Mathf.Min(off * 1.3f, leg * 0.12f));
                Mark();
                moved = true;
            }
            if (moved) said.Add("o peso volta para cima dos pés");
        }

        /// <summary>Em pé, com um pé no chão: nem sentado, nem deitado, nem no ar.</summary>
        private bool Stands(float leg) {
            var low = Lowest();
            return _joints.Count >= 4 && _bones[Bone.Hips].position.y - low >= leg * 0.62f && low <= leg * 0.12f;
        }

        /// <summary>Quanto o peso está fora do apoio dos pés, e para onde fica o apoio.</summary>
        private float Off(float leg, out Vector3 back) {
            back = Vector3.zero;
            var low = Lowest();
            if (_joints.Count < 4 || _bones[Bone.Hips].position.y - low < leg * (_crouch ? 0.25f : 0.62f) || low > leg * 0.12f) return 0f;
            var feet = new List<Vector3>();
            foreach (var b in new[] { Bone.LeftToes, Bone.RightToes, Bone.LeftFoot, Bone.RightFoot }) if (Has(b) && Sole(b) < low + leg * 0.07f) feet.Add(new Vector3(_bones[b].position.x, 0f, _bones[b].position.z));
            var at = Mass();
            at.y = 0f;
            var near = feet[0];
            foreach (var a in feet) foreach (var b in feet) {
                var way = b - a;
                var p = a + way * Mathf.Clamp01(Vector3.Dot(at - a, way) / Mathf.Max(way.sqrMagnitude, 1e-8f));
                if ((p - at).sqrMagnitude < (near - at).sqrMagnitude) near = p;
            }
            back = (near - at).normalized;
            return (at - near).magnitude - leg * _room;
        }

        /// <summary>Centro do peso, com o peso médio de cada parte de uma pessoa.</summary>
        private Vector3 Mass() {
            Vector3 hips = _bones[Bone.Hips].position, neck = (_bones[Bone.LeftUpperArm].position + _bones[Bone.RightUpperArm].position) * 0.5f;
            var sum = Skull * 0.08f + Vector3.Lerp(hips, neck, 0.45f) * 0.5f;
            foreach (var j in _joints) {
                Vector3 a = _bones[j.upper].position, b = _bones[j.lower].position, c = _bones[j.end].position;
                sum += (a + b) * 0.5f * (j.arm ? 0.027f : 0.1f) + (b + c) * 0.5f * (j.arm ? 0.016f : 0.047f) + c * (j.arm ? 0.006f : 0.014f);
            }
            return sum;
        }

        /// <summary>A mão que tapa os olhos sai da frente deles. Perto do rosto ela pode ficar.</summary>
        private void Uncover(Vector3 eye, Vector3 eyes, List<string> said) {
            var face = _bones[Bone.Head].position + Frame(Bone.Head) * eyes;
            var line = (face - eye).normalized;
            // De costas ou de perfil não há olhos para tapar.
            if (Vector3.Dot(Frame(Bone.Head) * Vector3.forward, -line) < 0.4f) return;
            for (var i = 0; i < _joints.Count; i++) {
                var j = _joints[i];
                if (!j.arm) continue;
                var goal = _bones[j.end].position;
                var moved = false;
                for (var pass = 0; pass < 6; pass++) {
                    Spots();
                    var need = 0f;
                    var way = Vector3.zero;
                    for (var k = 4; k < Samples; k++) {
                        var along = Vector3.Dot(_spots[i, k] - eye, line);
                        if (along <= 0f || along > Vector3.Distance(face, eye)) continue;
                        var v = _spots[i, k] - (eye + line * along);
                        var over = _round * 0.22f + _fat[i, k] * 0.5f - v.magnitude;
                        if (over <= need) continue;
                        need = over;
                        // Para baixo e para o lado dela: é por onde a mão sai com menos esforço.
                        way = Vector3.ProjectOnPlane(v.normalized * 0.6f + Vector3.down * 0.7f + Frame(Chest()) * new Vector3(j.side * 0.35f, 0f, 0f), line).normalized;
                    }
                    if (need <= 0f) break;
                    goal += way * (need + _round * 0.08f);
                    Push(j, goal);
                    goal = _bones[j.end].position;
                    moved = true;
                }
                if (!moved) continue;
                said.Add((j.side < 0f ? "a mão E" : "a mão D") + " tapava os olhos");
                Mark();
            }
        }
    }
}
