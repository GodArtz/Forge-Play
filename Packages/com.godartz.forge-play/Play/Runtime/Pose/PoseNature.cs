using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O que faz uma pose parecer de gente e não de boneco: a coluna dobra inteira e não num osso só, a cabeça procura o nível,
    /// o ombro sobe com o braço, cotovelo e pulso não travam, o joelho segue o pé e cada dedo dobra um pouco diferente.
    /// Cada medida tem uma faixa; o que passa dela volta até a borda e o resto não se mexe. O que a pose pronta já faz é de propósito e continua.
    /// </summary>
    internal sealed partial class PoseBody {
        /// <summary>As mãos seguram alguma coisa: braços e dedos ficam como estão.</summary>
        public bool Holds { get; set; }

        /// <summary>Quanto a faixa abre: 1 na força normal, menos quando se pede mais.</summary>
        private float _loose = 1f;
        /// <summary>Até onde o peso pode sair do apoio, em pernas; e se vale também agachado.</summary>
        private float _room = 0.13f;
        private bool _crouch;

        private sealed class Shape {
            public readonly Dictionary<Bone, Vector3> part = new Dictionary<Bone, Vector3>();
            public Vector3 trunk, neck;
            public float roll;
            public readonly float[] stretch = new float[4], pole = new float[4], lift = new float[4], ahead = new float[4];
            public readonly Vector3[] end = new Vector3[4], way = new Vector3[4];
        }

        private struct Hold { public int limb; public Bone on; public Vector3 at; public Quaternion turn; }

        private static Vector3 Vec(Quaternion q) {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            q.ToAngleAxis(out var a, out var axis);
            return a < 1e-3f || float.IsInfinity(axis.x) ? Vector3.zero : axis * Mathf.DeltaAngle(0f, a);
        }

        private static Quaternion Rot(Vector3 v) => Quaternion.AngleAxis(v.magnitude, v.normalized);
        private Quaternion Part(Bone b) => Quaternion.Inverse(Frame(Parent(b))) * Frame(b);
        private void Lay(Bone b, Quaternion part) => _bones[b].rotation = Frame(Parent(b)) * part * _rest[b];

        private List<Bone> Spine_() {
            var all = new List<Bone>();
            foreach (var b in new[] { Bone.Spine, Bone.Chest, Bone.UpperChest }) if (Has(b)) all.Add(b);
            return all;
        }

        private List<Bone> Neck_() {
            var all = new List<Bone>();
            foreach (var b in new[] { Bone.Neck, Bone.Head }) if (Has(b)) all.Add(b);
            return all;
        }

        private float Range(float now, float low, float high, float own) => Mathf.Clamp(now, Mathf.Min(low * _loose, own), Mathf.Max(high * _loose, own));

        /// <summary>A pose que está no rascunho agora, em medidas que servem em qualquer corpo.</summary>
        private Shape Measured() {
            var s = new Shape();
            foreach (var b in _order) if (b != Bone.Hips && !PoseEditor.IsFinger(b)) s.part[b] = Vec(Part(b));
            s.trunk = Vec(Quaternion.Inverse(Frame(Bone.Hips)) * Frame(Chest()));
            s.neck = Vec(Quaternion.Inverse(Frame(Chest())) * Frame(Bone.Head));
            s.roll = Roll_();
            for (var i = 0; i < _joints.Count; i++) {
                var j = _joints[i];
                s.stretch[i] = Vector3.Distance(_bones[j.end].position, _bones[j.upper].position) / j.limb.Length;
                s.pole[i] = Bowed(j) > 0.04f ? Pole(j) : 0f;
                s.end[i] = Vec(Quaternion.Inverse(Frame(j.lower)) * Frame(j.end));
                s.way[i] = Toward_(j);
                if (j.arm) Raised(j, out s.lift[i], out s.ahead[i]);
            }
            return s;
        }

        /// <summary>Para onde o membro aponta, visto do tronco.</summary>
        private Vector3 Toward_(Joint j) => Quaternion.Inverse(Frame(j.arm ? Chest() : Bone.Hips)) * (_bones[j.end].position - _bones[j.upper].position).normalized;

        /// <summary>A perna bem erguida com a outra no chão, ou null.</summary>
        private Joint Lifted(float leg) {
            Joint up = null;
            var low = Lowest();
            foreach (var j in _joints) if (!j.arm && Sole(j.end) > low + leg * 0.3f) up = up == null ? j : null;
            return up;
        }

        /// <summary>Quem ergue uma perna deita o tronco para o outro lado. De tronco reto parece um boneco com a perna trocada.</summary>
        private void Counter(List<string> said) {
            var hip = _bones[_aloft.upper].position;
            var way = _bones[_aloft.end].position - hip;
            var flat = new Vector3(way.x, 0f, way.z);
            var want = 17f * Mathf.Clamp01(flat.magnitude / _aloft.limb.Length) * Mathf.Clamp(1f / _loose, 0.3f, 1.5f);
            var to = -flat.normalized;
            var now = Mathf.Asin(Mathf.Clamp(Vector3.Dot(Frame(Chest()) * Vector3.up, to), -1f, 1f)) * Mathf.Rad2Deg;
            // Chutar para a frente já curva o corpo; o que ele tem conta.
            if (want < 4f || now > want - 3f) return;
            var axis = Vector3.Cross(Vector3.up, to).normalized;
            var more = Mathf.Min(want - now, 30f);
            _bones[Bone.Hips].rotation = Quaternion.AngleAxis(more * 0.4f, axis) * _bones[Bone.Hips].rotation;
            var spine = Spine_();
            foreach (var b in spine) _bones[b].rotation = Quaternion.AngleAxis(more * 0.6f / spine.Count, axis) * _bones[b].rotation;
            // Com a bacia inclinada a perna alcança a altura que se pediu, ou chega mais perto dela.
            (_bones[_aloft.upper].rotation, _bones[_aloft.lower].rotation, _bones[_aloft.end].rotation) = (_aloftUpper, _aloftLower, _aloftEnd);
            foreach (var b in new[] { _aloft.upper, _aloft.end }) if (!Natural(b)) Clamp(b);
            Plant(1f, Bone.LastBone);
            said.Add("o tronco faz contrapeso à perna erguida");
        }

        /// <summary>Quanto a cabeça cai para um dos lados.</summary>
        private float Roll_() => Mathf.Asin(Mathf.Clamp((Frame(Bone.Head) * Vector3.right).y, -1f, 1f)) * Mathf.Rad2Deg;

        /// <summary>Quanto a clavícula acompanha o braço: nada com ele baixo, um terço dele acima do ombro.</summary>
        private void Raised(Joint j, out float lift, out float ahead) {
            var way = Quaternion.Inverse(Frame(Chest())) * (_bones[j.lower].position - _bones[j.upper].position).normalized;
            lift = Mathf.Clamp((Vector3.Angle(way, Vector3.down) - 40f) * 0.22f, 0f, 24f);
            ahead = Mathf.Clamp(way.z * 10f, -6f, 10f);
        }

        /// <summary>Quanto a junta sai da linha entre as pontas do membro, em membros.</summary>
        private float Bowed(Joint j) => Vector3.ProjectOnPlane(_bones[j.lower].position - _bones[j.upper].position, _bones[j.end].position - _bones[j.upper].position).magnitude / j.limb.Length;

        /// <summary>No braço, quanto o cotovelo foge de para onde ele cairia. Na perna, quanto o pé foge do joelho.</summary>
        private float Pole(Joint j) {
            var line = _bones[j.end].position - _bones[j.upper].position;
            var now = Vector3.ProjectOnPlane(_bones[j.lower].position - _bones[j.upper].position, line);
            var to = Vector3.ProjectOnPlane(j.arm ? Usual(j, line) : Frame(j.end) * Vector3.forward, line);
            return to.sqrMagnitude < 0.05f ? 0f : Vector3.SignedAngle(now, to, line);
        }

        /// <summary>Divide a volta entre todos os ossos da corrente. O que a pose pronta já dividia continua dividido igual.</summary>
        /// <returns>Falso se já estava bom.</returns>
        private bool Chain(List<Bone> bones, float[] bend, float[] twist, Quaternion from, Vector3 to, bool moved, Shape pure) {
            var sum = Vector3.zero;
            foreach (var b in bones) sum += pure.part[b];
            float allBend = 0f, allTwist = 0f;
            for (var i = 0; i < bones.Count; i++) { allBend += bend[i]; allTwist += twist[i]; }
            var goal = new Quaternion[bones.Count];
            var worst = 0f;
            for (var i = 0; i < bones.Count; i++) {
                var more = to - sum;
                goal[i] = Rot(pure.part[bones[i]] + new Vector3(more.x * bend[i] / allBend, more.y * twist[i] / allTwist, more.z * bend[i] / allBend));
                worst = Mathf.Max(worst, Quaternion.Angle(goal[i], Part(bones[i])));
            }
            if (!moved && worst < 9f * _loose) return false;
            for (var i = 0; i < bones.Count; i++) Lay(bones[i], goal[i]);
            // Giros em sequência não somam certinho: a diferença, pequena, também se divide.
            for (var pass = 0; pass < 3; pass++) {
                var off = Vec(from * Rot(to) * Quaternion.Inverse(Frame(bones[bones.Count - 1]))) / bones.Count;
                foreach (var b in bones) _bones[b].rotation = Rot(off) * _bones[b].rotation;
            }
            return true;
        }

        /// <summary>Traz para dentro da faixa tudo o que deixa a pose dura.</summary>
        private void Organic(Shape pure, bool stands, Func<Bone, bool> mine, List<string> said) {
            var was = new Dictionary<Bone, Quaternion>();
            foreach (var b in _order) was[b] = Frame(b);
            var touches = Touching();

            if (stands && _aloft != null && mine(_aloft.upper)) Counter(said);

            // A coluna ---------------------------------------------------------------------
            var hips = Frame(Bone.Hips);
            var now = Vec(Quaternion.Inverse(hips) * Frame(Chest()));
            var to = new Vector3(Range(now.x, -22f, 48f, pure.trunk.x), Range(now.y, -38f, 38f, pure.trunk.y), Range(now.z, -24f, 24f, pure.trunk.z));
            var over = now.z - to.z;
            var spine = Spine_();
            float[] Of(List<Bone> list, params float[] parts) { var a = new float[list.Count]; for (var i = 0; i < a.Length; i++) a[i] = parts[i]; return a; }
            if (stands && Mathf.Abs(over) > 0.5f) {
                // O que a coluna não dobra, a bacia inclina, com os pés parados.
                _bones[Bone.Hips].rotation = hips * Quaternion.AngleAxis(Mathf.Clamp(over * 0.45f, -12f, 12f), Vector3.forward) * _rest[Bone.Hips];
                hips = Frame(Bone.Hips);
            }
            if (Chain(spine, Of(spine, 0.42f, 0.33f, 0.25f), Of(spine, 0.2f, 0.35f, 0.45f), hips, to, (to - now).magnitude > 0.5f, pure)) said.Add("a coluna dobra inteira, e não num ponto só");
            if (stands) Plant(1f, Bone.LastBone);

            // A cabeça ---------------------------------------------------------------------
            var chest = Frame(Chest());
            now = Vec(Quaternion.Inverse(chest) * Frame(Bone.Head));
            to = new Vector3(Range(now.x, -28f, 34f, pure.neck.x), Range(now.y, -58f, 58f, pure.neck.y), Range(now.z, -24f, 24f, pure.neck.z));
            var neck = Neck_();
            var head = Chain(neck, neck.Count == 2 ? new[] { 0.42f, 0.58f } : new[] { 1f }, neck.Count == 2 ? new[] { 0.4f, 0.6f } : new[] { 1f }, chest, to, (to - now).magnitude > 0.5f, pure);
            if ((Frame(Bone.Hips) * Vector3.up).y > 0.5f) {
                var roll = Roll_();
                var most = Mathf.Max(13f * _loose, Mathf.Abs(pure.roll));
                if (Mathf.Abs(roll) > most + 0.5f) {
                    var back = (Mathf.Abs(roll) - most) * -Mathf.Sign(roll);
                    var axis = Frame(Bone.Head) * Vector3.forward;
                    foreach (var b in neck) _bones[b].rotation = Quaternion.AngleAxis(back / neck.Count, axis) * _bones[b].rotation;
                    head = true;
                }
            }
            if (head) said.Add("a cabeça procura o nível");

            // Os braços --------------------------------------------------------------------
            for (var i = 0; i < _joints.Count; i++) {
                var j = _joints[i];
                if (!j.arm || Holds) continue;
                var clavicle = j.side < 0f ? Bone.LeftShoulder : Bone.RightShoulder;
                var freed = false;
                if (Has(clavicle)) {
                    Raised(j, out var lift, out var ahead);
                    var part = Vec(Part(clavicle));
                    var want = pure.part[clavicle] + new Vector3(0f, -j.side * (ahead - pure.ahead[i]), j.side * (lift - pure.lift[i]));
                    var off = part - want;
                    if (off.magnitude > 9f * _loose) {
                        // O braço continua apontando para onde estava; só o lugar de onde ele sai se mexe.
                        var kept = _bones[j.upper].rotation;
                        Lay(clavicle, Rot(want + off.normalized * (9f * _loose)));
                        _bones[j.upper].rotation = kept;
                        freed = off.magnitude > 13f * _loose;
                    }
                }
                if (touches.Exists(t => t.limb == i)) {
                    if (freed) said.Add("o ombro " + Letter(j) + " acompanha o braço");
                    continue;
                }
                Vector3 root = _bones[j.upper].position, line = _bones[j.end].position - root;
                var hand = _bones[j.end].rotation;
                var far = line.magnitude / j.limb.Length;
                var longest = Mathf.Max(1f - 0.024f / Mathf.Max(_loose, 0.4f), Vector3.Angle(Toward_(j), pure.way[i]) < 20f ? Mathf.Min(pure.stretch[i], 0.997f) : 0f);
                if (far > longest + 0.002f) {
                    Reach(j, root + line * (longest / far), 0f);
                    _bones[j.end].rotation = hand;
                    freed = true;
                }
                if (Bowed(j) > 0.04f) {
                    var pole = Pole(j);
                    var most = Mathf.Max(55f * _loose, Mathf.Abs(pure.pole[i]));
                    if (Mathf.Abs(pole) > most + 1f) {
                        var axis = (_bones[j.end].position - root).normalized;
                        _bones[j.upper].rotation = Quaternion.AngleAxis((Mathf.Abs(pole) - most) * Mathf.Sign(pole), axis) * _bones[j.upper].rotation;
                        _bones[j.end].rotation = hand;
                        freed = true;
                    }
                }
                var wrist = Vec(Quaternion.Inverse(Frame(j.lower)) * Frame(j.end));
                var soft = new Vector3(Range(wrist.x, -75f, 75f, pure.end[i].x), Range(wrist.y, -20f, 20f, pure.end[i].y), Range(wrist.z, -42f, 42f, pure.end[i].z));
                if ((soft - wrist).magnitude > 1f) {
                    _bones[j.end].rotation = Frame(j.lower) * Rot(soft) * _rest[j.end];
                    freed = freed || (soft - wrist).magnitude > 6f;
                }
                if (freed) said.Add("o braço " + Letter(j) + " deixa de estar duro");
            }
            foreach (var t in touches) {
                // A mão que tocava o corpo continua no mesmo lugar dele.
                var j = _joints[t.limb];
                Reach(j, _bones[t.on].position + Frame(t.on) * t.at, 0f);
                _bones[j.end].rotation = Frame(t.on) * t.turn * _rest[j.end];
            }

            // As pernas --------------------------------------------------------------------
            var knees = false;
            for (var i = 0; i < _joints.Count; i++) {
                var j = _joints[i];
                if (j.arm) continue;
                var root = _bones[j.upper].position;
                var line = _bones[j.end].position - root;
                var foot = _bones[j.end].rotation;
                var far = line.magnitude / j.limb.Length;
                var longest = Mathf.Max(1f - 0.01f / Mathf.Max(_loose, 0.4f), Mathf.Min(pure.stretch[i], 0.998f));
                // A perna de apoio não encurta: o pé sairia do chão.
                if (far > longest + 0.002f && _bones[j.end].position.y > _at.Where(p => p.Key == Bone.LeftFoot || p.Key == Bone.RightFoot).Min(p => p.Value.y) + j.limb.Length * 0.15f) {
                    Reach(j, root + line * (longest / far), 0f);
                    _bones[j.end].rotation = foot;
                    knees = true;
                }
                if (Bowed(j) < 0.08f) continue;
                var toe = Pole(j);
                var most = Mathf.Max(24f * _loose, Mathf.Abs(pure.pole[i]));
                if (Mathf.Abs(toe) <= most + 1f || Mathf.Abs(toe) > 120f) continue;
                var axis = line.normalized;
                var turn = (Mathf.Abs(toe) - most) * Mathf.Sign(toe);
                _bones[j.upper].rotation = Quaternion.AngleAxis(turn * 0.6f, axis) * _bones[j.upper].rotation;
                _bones[j.end].rotation = Quaternion.AngleAxis(-turn * 0.4f, axis) * foot;
                knees = true;
            }
            if (knees) said.Add("o joelho segue o pé");

            for (var side = 0; side < 2 && !Holds; side++) {
                var limb = _joints.FindIndex(j => j.arm && j.side < 0f == (side == 0));
                if (limb >= 0 && !touches.Exists(t => t.limb == limb) && Cascade(side == 0)) said.Add("os dedos da mão " + (side == 0 ? "E" : "D") + " dobram cada um de um jeito");
            }
        }

        private static string Letter(Joint j) => j.side < 0f ? "E" : "D";

        /// <summary>As mãos que tocam o corpo, e onde.</summary>
        private List<Hold> Touching() {
            var all = new List<Hold>();
            _skin.Follow();
            for (var i = 0; i < _joints.Count; i++) {
                var j = _joints[i];
                if (!j.arm) continue;
                var fat = _skin.Flat(i).x;
                BodySkin.Part on = null;
                var best = -_skin.Half(i) * 0.35f;
                foreach (var p in _skin.Parts) {
                    if (p.limb >= 0 && p.limb < 2) continue;
                    foreach (var at in new[] { _skin.Palm(i), _bones[j.end].position, Tip(j) }) {
                        var deep = BodySkin.Into(p, at, fat, out _);
                        if (deep > best) (best, on) = (deep, p);
                    }
                }
                if (on == null) continue;
                var back = Quaternion.Inverse(Frame(on.from));
                all.Add(new Hold { limb = i, on = on.from, at = back * (_bones[j.end].position - _bones[on.from].position), turn = back * Frame(j.end) });
            }
            // De braço solto a mão roça a coxa: isso não é apoiar.
            all.RemoveAll(t => { var j = _joints[t.limb]; return t.on != Bone.Head && Vector3.Angle(_bones[j.end].position - _bones[j.upper].position, Frame(Bone.Hips) * Vector3.down) < 28f && Bowed(j) < 0.16f; });
            return all;
        }

        private static readonly float[] First = { 0f, 0.18f, 0.04f, -0.09f, -0.2f }, Rest_ = { 0f, 0.1f, 0f, -0.08f, -0.16f };

        /// <summary>Mão aberta com os dedos todos iguais: o indicador fica o mais solto e o mínimo o mais dobrado. Punho e sinais ficam como estão.</summary>
        private bool Cascade(bool left) {
            Bone Of(int f, int k) => (Bone)((int)(left ? Bone.LeftThumbProximal : Bone.RightThumbProximal) + f * 3 + k);
            for (var f = 1; f < 5; f++) if (!Has(Of(f, 0))) return false;
            _handler.GetHumanPose(ref _pose);
            float low = 9f, high = -9f, all = 0f;
            for (var f = 1; f < 5; f++) {
                var sum = 0f;
                for (var k = 0; k < 3; k++) sum += _pose.muscles[HumanTrait.MuscleFromBone((int)Of(f, k), 2)] / 3f;
                (low, high, all) = (Mathf.Min(low, sum), Mathf.Max(high, sum), all + sum / 4f);
            }
            if (high - low > 0.2f || all < 0.3f + 0.12f * (_loose - 1f)) return false;
            for (var i = 0; i < _pairs.Count; i++) _keep[i] = _pairs[i].mine.localRotation;
            _keepHips = _bones[Bone.Hips].localPosition;
            var turns = new Dictionary<Bone, Quaternion>();
            void Read() { for (var f = 0; f < 5; f++) for (var k = 0; k < 3; k++) if (Has(Of(f, k))) turns[Of(f, k)] = _bones[Of(f, k)].localRotation; }
            all = Mathf.Min(all, 0.5f);
            for (var f = 0; f < 5; f++)
                for (var k = 0; k < 3; k++) {
                    var m = HumanTrait.MuscleFromBone((int)Of(f, k), 2);
                    _pose.muscles[m] = f == 0 ? Mathf.Min(_pose.muscles[m], 0.45f) : k == 0 ? all + First[f] : all - 0.22f + Rest_[f];
                }
            _handler.SetHumanPose(ref _pose);
            Read();
            for (var i = 0; i < _pairs.Count; i++) _pairs[i].mine.localRotation = _keep[i];
            _bones[Bone.Hips].localPosition = _keepHips;
            foreach (var t in turns) _bones[t.Key].localRotation = t.Value;
            return true;
        }
    }
}
