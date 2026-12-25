using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Tudo o que define uma foto do Modo foto. Só números e nomes: desfazer é voltar ao texto de antes.</summary>
    [Serializable]
    internal sealed class StillShot {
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

        /// <summary>Falso: o Unity criou um vazio ao abrir a janela, e ainda não há foto.</summary>
        public bool made;

        /// <summary>A foto pronta de onde esta saiu, ou vazio.</summary>
        public string mix = "";

        /// <summary>Dupla ou trio, pelo nome. Com ele, quem faz a pose de cada uma é o grupo.</summary>
        public string team = "";

        /// <summary>Vazio: o corpo como está na cena.</summary>
        public string pose = "Relaxado";
        public bool flip;
        /// <summary>O momento da animação, de 0 a 1.</summary>
        public float at = 0.25f;
        /// <summary>-1: a mão da pose.</summary>
        public int left = -1, right = -1;
        /// <summary>A variação da pose, em texto. Vazio: a pose como ela é.</summary>
        public string twist = "";
        public SealLook seal = new SealLook();
        /// <summary>O selo de cada uma do grupo, na ordem dos lugares.</summary>
        public List<SealLook> seals = new List<SealLook>();
        /// <summary>A cor do guarda-chuva e da flor.</summary>
        public int item;
        public bool looks = true;
        public float head = 0.35f, eyes = 1f;

        public string card = "";
        public float cardPower = 1f;
        public List<Shape> shapes = new List<Shape>();

        public PhotoFrame frame = PhotoFrame.Body;
        public string angle = "";
        public float distance = 1f, lift, slide, orbit, pitch = 3f, roll, fov = 28f;

        public StudioLook look = new StudioLook();
        /// <summary>O céu em imagem: um dos do Forge, ou uma imagem do projeto.</summary>
        public int sky = -1;
        public Texture skyFile;
        public PhotoFinish finish = new PhotoFinish();

        /// <summary>Ícones, moldura e textos, como o editor de thumbnail os guarda.</summary>
        public string thumb = "";
        public bool thumbOn;

        /// <summary>Peças que mudaram em relação à cena.</summary>
        public List<string> on = new List<string>(), off = new List<string>();
        public List<Swap> swaps = new List<Swap>();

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

        /// <summary>Uma pose de uma pessoa só. A variação era da pose de antes.</summary>
        public void Pose(string name) => (team, pose, twist, mix) = ("", name, "", "");

        public void Group(PoseTeam t) {
            (team, twist, flip, mix) = (t.name, "", false, "");
            (left, right) = (-1, -1);
            // Quem segura o mesmo selo tem o mesmo; as outras, cada uma o seu.
            seals = Enumerable.Range(1, t.Count).Select(i => t.seats[i - 1].pose.shares ? seal : StudioModel.First(i, null)).ToList();
            if (t.Count > 0) seals[0] = seal;
        }

        /// <summary>O selo de quem está neste lugar.</summary>
        public SealLook SealOf(int who) => who == 0 || who >= seals.Count || Team is { } t && t.seats[who].pose.shares ? seal : seals[who];

        /// <summary>Uma foto pronta inteira, ou só as partes pedidas.</summary>
        /// <param name="dress">O visual da foto feita por palavras.</param>
        public void Use(PhotoMix m, MixPart parts, float eye, bool vary, WordPhoto dress = null) {
            bool Changes(MixPart p) => (parts & p) != 0;
            var t = m.Team;
            if (Changes(MixPart.Pose)) {
                if (t != null) Group(t); else { Pose(m.pose); flip = m.flip; }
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
                    Pose(name);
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
            (thumb, thumbOn, mix) = (m.thumb, m.thumbOn, "");
        }

        public void Angle(CameraShot a, float eye) {
            Frame(a.frame);
            (angle, distance, lift, slide, orbit, pitch, roll, fov) = (a.name, a.distance, a.lift * eye, a.slide * eye, a.orbit, a.pitch, a.roll, a.fov);
        }

        public void Frame(PhotoFrame f) {
            (frame, angle, distance, lift, slide, orbit, pitch, roll, fov) = (f, "", 1f, 0f, 0f, 0f, 3f, 0f, 28f);
        }

        public Swap SwapOf(string piece, int slot, bool make = false) {
            var s = swaps.Find(x => x.piece == piece && x.slot == slot);
            if (s == null && make) swaps.Add(s = new Swap { piece = piece, slot = slot });
            return s;
        }
    }
}
