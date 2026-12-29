using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Uma pessoa da foto: pose, mãos, lugar, olhar, rosto e roupa.</summary>
    [Serializable]
    internal class StillOne {
        /// <summary>O avatar da cena, pelo caminho dele. Vazio: o mesmo da principal.</summary>
        public string avatar = "";
        /// <summary>Vazio: o corpo como está na cena. "@lugar@grupo": o que alguém fazia numa dupla ou num trio.</summary>
        public string pose = "Relaxado";
        public bool flip;
        /// <summary>O momento da animação, de 0 a 1.</summary>
        public float at = 0.25f;
        /// <summary>-1: a mão da pose.</summary>
        public int left = -1, right = -1;
        /// <summary>A variação da pose, em texto. Vazio: a pose como ela é.</summary>
        public string twist = "";
        /// <summary>Onde está no chão, em alturas dos olhos da principal.</summary>
        public Vector3 place;
        /// <summary>Quanto o corpo está girado no chão.</summary>
        public float turn;
        public SealLook seal = new SealLook();
        /// <summary>A cor do guarda-chuva e da flor.</summary>
        public int item;
        /// <summary>Olha para a câmera, ou para quem está mais perto.</summary>
        public bool looks = true, mate;
        public float head = 0.35f, eyes = 1f;
        /// <summary>Camadas: fora da foto, e travada, que nem o mouse nem as fotos prontas mudam.</summary>
        public bool hidden, held;

        public string card = "";
        public float cardPower = 1f;
        public List<StillShot.Shape> shapes = new List<StillShot.Shape>();

        /// <summary>Peças que mudaram em relação à cena.</summary>
        public List<string> on = new List<string>(), off = new List<string>();
        public List<StillShot.Swap> swaps = new List<StillShot.Swap>();
        /// <summary>Os botões do menu do avatar que foram mexidos.</summary>
        public List<StillShot.Choice> menu = new List<StillShot.Choice>();
        /// <summary>Peças tiradas do lugar.</summary>
        public List<StillShot.Move> moves = new List<StillShot.Move>();

        /// <summary>A pose e o contato com os outros vêm de uma dupla ou de um trio.</summary>
        public bool Teamed => pose.StartsWith("@", StringComparison.Ordinal);

        public PoseRecipe Recipe {
            get {
                if (!Teamed) return Array.Find(StillSitter.Poses, p => p.name == pose);
                var part = pose.Split(new[] { '@' }, 3);
                var team = part.Length < 3 ? null : StudioModel.Teams.FirstOrDefault(t => t.name == part[2]);
                return team != null && int.TryParse(part[1], out var i) && i >= 0 && i < team.Count ? team.seats[i].pose : null;
            }
        }

        public string PoseName => Teamed ? pose.Split(new[] { '@' }, 3).Last() : pose == "" ? "como na cena" : pose;

        /// <summary>Outra igual, sem nada em comum com esta.</summary>
        public StillOne Copy() => JsonUtility.FromJson<StillOne>(JsonUtility.ToJson(this));

        /// <summary>Peças e formas são do avatar: outro avatar não tem as mesmas.</summary>
        public void Undress() {
            on.Clear();
            off.Clear();
            swaps.Clear();
            shapes.Clear();
            menu.Clear();
            moves.Clear();
        }

        /// <summary>Há roupa mudada em relação à cena.</summary>
        public bool Redone => on.Count + off.Count + swaps.Count + menu.Count + moves.Count > 0;

        /// <summary>A roupa como está na cena: o que é do menu, da mão e dos materiais.</summary>
        public void Redress() {
            var face = shapes.ToList();
            Undress();
            shapes.AddRange(face);
        }

        public StillShot.Move MoveOf(string piece, bool make = false) {
            var m = moves.Find(x => x.piece == piece);
            if (m == null && make) moves.Add(m = new StillShot.Move { piece = piece });
            return m;
        }

        public StillShot.Swap SwapOf(string piece, int slot, bool make = false) {
            var s = swaps.Find(x => x.piece == piece && x.slot == slot);
            if (s == null && make) swaps.Add(s = new StillShot.Swap { piece = piece, slot = slot });
            return s;
        }
    }

    /// <summary>
    /// Tudo o que define uma foto do Modo foto. Só números e nomes: desfazer é voltar ao texto de antes.
    /// A principal é a própria foto; os clones ficam na lista.
    /// </summary>
    [Serializable]
    internal sealed class StillShot : StillOne {
        /// <summary>Quantos cabem além da principal: cada um é um avatar inteiro para desenhar.</summary>
        public const int MostClones = 5;

        /// <summary>Uma forma do rosto mexida à mão: peça, nome e valor de 0 a 1.</summary>
        [Serializable]
        public sealed class Shape {
            public string piece, name;
            public float value;
        }

        /// <summary>O que foi trocado num material de uma peça. Vazio: fica como está.</summary>
        [Serializable]
        public sealed class Swap {
            public string piece;
            public int slot;
            public Material material;
            public Texture texture;
        }

        /// <summary>Um botão do menu, com o valor que a foto lhe deu.</summary>
        [Serializable]
        public sealed class Choice {
            public string id;
            public float value;
        }

        /// <summary>Uma peça fora do lugar. Lado, altura e frente são os do corpo em pose T, em alturas dos olhos: ela continua presa à parte em que está.</summary>
        [Serializable]
        public sealed class Move {
            public string piece;
            public Vector3 at, turn;
            public float size = 1f;
            public bool Nothing => at.sqrMagnitude < 1e-8f && turn.sqrMagnitude < 1e-4f && Mathf.Abs(size - 1f) < 1e-3f;
        }

        /// <summary>
        /// Um osso virado à mão por cima da pose. O giro é nos eixos do corpo em pose T, e não nos do osso: serve em outro avatar e dá para espelhar.
        /// </summary>
        [Serializable]
        public sealed class Bend {
            /// <summary>De quem é, na ordem dos lugares.</summary>
            public int who;
            public int bone;
            public Quaternion turn = Quaternion.identity;
            /// <summary>Só no quadril: quanto o corpo andou, em alturas dos olhos.</summary>
            public Vector3 move;

            public Bend Copy() => (Bend)MemberwiseClone();
            public bool Nothing => move.sqrMagnitude < 1e-8f && Quaternion.Angle(turn, Quaternion.identity) < 0.05f;

            public static Bend Of(List<Bend> all, int who, HumanBodyBones bone) {
                var b = all.Find(k => k.who == who && k.bone == (int)bone);
                if (b == null) all.Add(b = new Bend { who = who, bone = (int)bone });
                return b;
            }
        }

        /// <summary>Um dedo fechado à mão, de 0 (reto) a 1 (fechado). De 0 a 4 na esquerda e de 5 a 9 na direita, a partir do polegar.</summary>
        [Serializable]
        public sealed class Finger {
            public int who, finger;
            public float close;
        }

        /// <summary>Falso: o Unity criou um vazio ao abrir a janela, e ainda não há foto.</summary>
        public bool made;

        /// <summary>A foto pronta de onde esta saiu, ou vazio.</summary>
        public string mix = "";

        /// <summary>Dupla ou trio, pelo nome. Com ele, quem faz a pose de cada uma é o grupo.</summary>
        public string team = "";

        /// <summary>Os outros da foto, na ordem deles. Com um grupo não há clones: cada lugar já é de alguém.</summary>
        public List<StillOne> clones = new List<StillOne>();
        /// <summary>O que foi mudado à mão por cima da pose.</summary>
        public List<Bend> bends = new List<Bend>();
        public List<Finger> fingers = new List<Finger>();
        /// <summary>O selo de cada uma do grupo, na ordem dos lugares.</summary>
        public List<SealLook> seals = new List<SealLook>();

        public PhotoFrame frame = PhotoFrame.Body;
        public string angle = "";
        public float distance = 1f, lift, slide, orbit, pitch = 3f, roll, fov = 28f;

        public StudioLook look = new StudioLook();
        /// <summary>O céu em imagem: um dos do Forge, ou uma imagem do projeto.</summary>
        public int sky = -1;
        public Texture skyFile;
        public PhotoFinish finish = new PhotoFinish();

        /// <summary>Camadas escondidas e travadas, um bit de StillLayer cada.</summary>
        public int off, locks;

        /// <summary>Ícones, moldura e textos, como o editor de thumbnail os guarda.</summary>
        public string thumb = "";
        public bool thumbOn;

        public static StillShot Fresh() {
            var s = new StillShot { made = true };
            s.Dress(0);
            return s;
        }

        /// <summary>Fundo, cenário e luz de um dos visuais do Estúdio. O que é escolhido lá não muda.</summary>
        public void Dress(int preset) {
            look = new StudioLook { preset = preset };
            Studio.Presets[preset].build(look);
        }

        public PoseTeam Team => team == "" ? null : StudioModel.Teams.FirstOrDefault(t => t.name == team);

        /// <summary>Quantas pessoas a foto pede.</summary>
        public int Count => Team?.Count ?? 1 + clones.Count;

        /// <summary>Quem está neste lugar. Num grupo, rosto e roupa são os mesmos para todos.</summary>
        public StillOne One(int who) => who <= 0 || team != "" || clones.Count == 0 ? this : clones[Mathf.Min(who, clones.Count) - 1];

        public IEnumerable<StillOne> Everyone => team != "" ? new StillOne[] { this } : new StillOne[] { this }.Concat(clones);

        /// <summary>Uma foto de uma pessoa só, nesta pose.</summary>
        public void Alone(string name) {
            Only();
            Pose(0, name);
        }

        /// <summary>Fica só a principal.</summary>
        public void Only() {
            team = "";
            clones.Clear();
            bends.RemoveAll(b => b.who > 0);
            fingers.RemoveAll(f => f.who > 0);
            (place, mate, hidden) = (Vector3.zero, false, false);
        }

        /// <summary>Outra pose para uma pessoa. A variação era da pose de antes.</summary>
        public void Pose(int who, string name) {
            var one = One(who);
            (one.pose, one.twist, mix) = (name, "", "");
            Unbend(who);
        }

        /// <summary>O corpo volta a ser só o da pose.</summary>
        public void Unbend(int who) {
            bends.RemoveAll(b => b.who == who);
            fingers.RemoveAll(f => f.who == who);
        }

        /// <summary>Mais um, com tudo o que este tem.</summary>
        /// <returns>O lugar dele na ordem, ou -1 se não cabe mais ninguém.</returns>
        public int Clone(int who, Vector3 where) {
            if (team != "" || clones.Count >= MostClones) return -1;
            var made = One(who).Copy();
            (made.place, made.hidden, made.held) = (where, false, false);
            clones.Add(made);
            var now = clones.Count;
            foreach (var b in bends.Where(b => b.who == who).ToList()) { var c = b.Copy(); c.who = now; bends.Add(c); }
            foreach (var f in fingers.Where(f => f.who == who).ToList()) fingers.Add(new Finger { who = now, finger = f.finger, close = f.close });
            return now;
        }

        public void Remove(int who) {
            if (who < 1 || who > clones.Count || team != "") return;
            clones.RemoveAt(who - 1);
            Unbend(who);
            foreach (var b in bends) if (b.who > who) b.who--;
            foreach (var f in fingers) if (f.who > who) f.who--;
            if (clones.Count == 0) Only();
        }

        /// <summary>A dupla ou o trio vira gente solta, na mesma pose e no mesmo lugar: daí em diante cada um se mexe sozinho.</summary>
        /// <param name="at">Onde fica cada lugar, em alturas dos olhos.</param>
        public void Loose(Func<TeamSeat, int, Vector2> at) {
            var t = Team;
            if (t == null) { team = ""; return; }
            var held = Enumerable.Range(0, t.Count).Select(SealOf).ToArray();
            var name = team;
            var made = Enumerable.Range(0, t.Count).Select(i => i == 0 ? this : Copy()).ToArray();
            for (var i = 0; i < made.Length; i++) {
                var (one, seat) = (made[i], t.seats[i]);
                var p = at(seat, i);
                (one.pose, one.twist, one.flip, one.turn, one.seal) = ("@" + i + "@" + name, "", seat.flip, seat.turn, held[i]);
                one.place = new Vector3(p.x, 0f, p.y);
                if (i > 0) (one.left, one.right) = (-1, -1);
                one.mate = t.faces;
                if (t.faces) one.head = 0.45f;
                if (t.faces || t.still) one.looks = false;
            }
            team = "";
            clones = made.Skip(1).ToList();
        }

        /// <summary>A pose e o que foi mudado nela, do outro lado.</summary>
        public void Flip(int who) {
            var one = One(who);
            one.flip = !one.flip;
            one.turn = -one.turn;
            (one.left, one.right) = (one.right, one.left);
            foreach (var b in bends) {
                if (b.who != who) continue;
                b.bone = (int)PoseBody.Other((HumanBodyBones)b.bone);
                b.turn = new Quaternion(b.turn.x, -b.turn.y, -b.turn.z, b.turn.w);
                b.move.x = -b.move.x;
            }
            foreach (var f in fingers) if (f.who == who) f.finger = (f.finger + 5) % 10;
        }

        public Finger FingerOf(int who, int finger, bool make = false) {
            var f = fingers.Find(k => k.who == who && k.finger == finger);
            if (f == null && make) fingers.Add(f = new Finger { who = who, finger = finger });
            return f;
        }

        public void Group(PoseTeam t) {
            // Quem saiu de um grupo ficou com a pose dele: sozinha ela não diz nada.
            if (Teamed) pose = "Relaxado";
            Only();
            (team, twist, flip, mix) = (t.name, "", false, "");
            (left, right, turn) = (-1, -1, 0f);
            Unbend(0);
            // Quem segura o mesmo selo tem o mesmo; as outras, cada uma o seu.
            seals = Enumerable.Range(1, t.Count).Select(i => t.seats[i - 1].pose.shares ? seal : StudioModel.First(i, null)).ToList();
            if (t.Count > 0) seals[0] = seal;
        }

        /// <summary>O selo de quem está neste lugar.</summary>
        public SealLook SealOf(int who) => team == "" ? One(who).seal : who == 0 || who >= seals.Count || Team is { } t && t.seats[who].pose.shares ? seal : seals[who];

        /// <summary>Uma foto pronta inteira, ou só as partes pedidas.</summary>
        /// <param name="dress">O visual da foto feita por palavras.</param>
        public void Use(PhotoMix m, MixPart parts, float eye, bool vary, WordPhoto dress = null) {
            bool Changes(MixPart p) => (parts & p) != 0;
            var t = m.Team;
            if (Changes(MixPart.Pose)) {
                if (t != null) Group(t); else { Alone(m.pose); (flip, turn) = (m.flip, 0f); }
                (left, right) = (-1, -1);
                item = m.root == null ? 0 : (int)Studio.Roll(0f, PoseProp.Paints.Length - 0.01f);
                if (m.seal != null) {
                    seal = StudioModel.First(1, m);
                    seals = Enumerable.Range(1, m.People).Select(i => t != null && t.seats[i - 1].pose.shares ? seal : StudioModel.First(i, m)).ToList();
                }
            }
            if (Changes(MixPart.Face)) (card, cardPower) = (m.face ?? "", 1f);
            if (Changes(MixPart.Camera)) {
                (looks, head, eyes) = (true, m.follow, 1f);
                var a = CameraShot.Named(m.shot);
                Angle(a, eye);
                frame = m.frame ?? a.frame;
                distance *= m.closer;
                lift += m.lift * eye;
                orbit = Mathf.Repeat(orbit + m.turn + 180f, 360f) - 180f;
            }
            if (Changes(MixPart.Look)) {
                if (m.said) Wear(dress);
                else {
                    Dress(m.Look);
                    StudioModel.Dress(look, m, vary);
                    (sky, skyFile) = (-1, null);
                }
                // O fundo da cena fica atrás de quem é fotografado.
                if (look.said != "" && !(t != null && CameraShot.Named(m.shot).shoulder)) look.face = orbit;
            }
            mix = (m.root ?? m).name;
        }

        private void Wear(WordPhoto p) {
            look = JsonUtility.FromJson<StudioLook>(p.look);
            (sky, skyFile) = (p.sky.own, p.sky.file);
            if (look.back == StudioBack.Image && sky < 0 && skyFile == null) look.back = StudioBack.Gradient;
        }

        /// <summary>O que você deixou no Estúdio, no Play: a principal, ou o grupo dela, com câmera, fundo, moldura e filtro.</summary>
        public void Load(Montage m, IEnumerable<StillSitter.Piece> pieces) {
            var one = m.cast.Find(c => c.number == m.lead) ?? m.cast.Find(c => c.number == m.now) ?? m.cast.FirstOrDefault();
            if (one != null) {
                var group = StudioModel.Teams.FirstOrDefault(t => t.name == m.team);
                SealLook Of(Montage.One c) => string.IsNullOrEmpty(c?.seal) ? null : JsonUtility.FromJson<SealLook>(c.seal);
                if (group != null) {
                    Group(group);
                    seal = Of(one) ?? seal;
                    seals[0] = seal;
                    foreach (var c in m.cast) {
                        // "t:lugar:grupo"
                        var part = c.move.Split(new[] { ':' }, 3);
                        if (part[0] == "t" && int.TryParse(part[1], out var i) && i > 0 && i < seals.Count) seals[i] = Of(c) ?? seals[i];
                    }
                } else {
                    var name = one.move.StartsWith("f:", StringComparison.Ordinal) || one.move.StartsWith("s:", StringComparison.Ordinal) ? one.move.Substring(2) : "";
                    Alone(name);
                    turn = 0f;
                    (flip, twist, seal) = (one.flip, one.twist, Of(one) ?? seal);
                }
                int Hand(int i) => one.auto != null && one.auto.Length > i && !one.auto[i] && one.hands != null && one.hands.Length > i ? one.hands[i] : -1;
                (left, right) = (Hand(0), Hand(1));
                (card, cardPower) = (one.card, one.cardAmount);
                (looks, head, eyes) = (one.gaze == (int)ModelGaze.Camera || one.gaze == (int)ModelGaze.You || group != null, one.follow, 1f);
                shapes.Clear();
                for (var i = 0; i < one.shapes.Count && i < one.shapeValues.Count; i++) {
                    var at = one.shapes[i].IndexOf('/');
                    if (at < 0) continue;
                    string mesh = one.shapes[i].Substring(0, at), name = one.shapes[i].Substring(at + 1);
                    var piece = pieces.FirstOrDefault(p => p.name == mesh);
                    if (piece != null) shapes.Add(new Shape { piece = piece.id, name = name, value = one.shapeValues[i] });
                }
            }
            Frame((PhotoFrame)m.frame);
            angle = m.shot;
            if (m.camera != null && m.camera.Length == 7) (distance, lift, slide, orbit, pitch, roll, fov) = (m.camera[0], m.camera[1], m.camera[2], m.camera[3], m.camera[4], m.camera[5], m.camera[6]);
            Wear(new WordPhoto { look = m.look, sky = new Skies.Mark { own = m.skyOwn, file = m.skyFile == "" ? null : AssetDatabase.LoadAssetAtPath<Texture>(m.skyFile) } });
            finish = JsonUtility.FromJson<PhotoFinish>(m.finish) ?? new PhotoFinish();
            (thumb, thumbOn, mix, off, locks, hidden, held) = (m.thumb, m.thumbOn, "", 0, 0, false, false);
        }

        public void Angle(CameraShot a, float eye) {
            Frame(a.frame);
            (angle, distance, lift, slide, orbit, pitch, roll, fov) = (a.name, a.distance, a.lift * eye, a.slide * eye, a.orbit, a.pitch, a.roll, a.fov);
        }

        public void Frame(PhotoFrame f) {
            (frame, angle, distance, lift, slide, orbit, pitch, roll, fov) = (f, "", 1f, 0f, 0f, 0f, 3f, 0f, 28f);
        }
    }
}
