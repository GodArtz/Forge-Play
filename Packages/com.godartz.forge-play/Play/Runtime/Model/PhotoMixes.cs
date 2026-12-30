using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Uma foto inteira pronta: pose, rosto, câmera, fundo com luz e moldura.</summary>
    public sealed partial class PhotoMix {
        public string name, note;
        internal string pose, team, face, shot, look, light, thumb;
        /// <summary>Enquadramento no lugar do que o ângulo usa.</summary>
        internal PhotoFrame? frame;
        /// <summary>Por cima do que o ângulo já pede.</summary>
        internal float closer = 1f, lift, turn;
        internal float follow = 0.5f;
        internal bool flip;
        /// <summary>Feito por palavras, e não um dos prontos.</summary>
        internal bool said;

        internal PoseTeam Team => team == null ? null : StudioModel.Teams.First(t => t.name == team);
        internal PoseRecipe Pose => PoseBook.All.Concat(PoseBook.SealPoses).First(r => r.name == pose);
        public int People => team == null ? 1 : Team.Count;
        internal int Look => Array.FindIndex(Studio.Presets, p => p.name == look);

        private static readonly PhotoMix[] Classics = {
            new PhotoMix { name = "Queda do herói", note = "Pouso de herói visto de baixo, em vermelho", pose = "Queda do herói", face = "Bravo", shot = "Herói", look = "Rubi", thumb = "Impacto", closer = 1.2f, lift = 0.01f },
            new PhotoMix { name = "Noite cyber", note = "Arma de dedo na cidade, câmera torta", pose = "Arma de dedo", face = "Piscadela", shot = "Inclinado", look = "Cidade à noite", light = "Neon", thumb = "Cyber", closer = 1.15f, lift = 0.09f },
            new PhotoMix { name = "Neon de perto", note = "Paz no olho com lente aberta", pose = "Paz no olho", face = "Sorriso", shot = "Lente aberta", look = "Neon", thumb = "Neon", closer = 1.05f, lift = -0.02f },
            new PhotoMix { name = "Gatinho", note = "Patinhas, rosa e corações", pose = "Gatinho", face = "Sorriso", shot = "De cima", look = "Pastel sonhador", thumb = "Fofa", frame = PhotoFrame.Bust, lift = -0.04f, closer = 1.15f },
            new PhotoMix { name = "Capa de revista", note = "Pose em curva e fundo claro", pose = "Curva", face = null, shot = "Três quartos", look = "Editorial claro", thumb = "Revista", closer = 1.15f, lift = 0.17f },
            new PhotoMix { name = "Sonho estrelado", note = "De bruços, com os pés para o alto, entre estrelas", pose = "De bruços", face = "Sorriso", shot = "De cima", look = "Galáxia", thumb = "Neon", turn = -4f, closer = 1.3f, lift = -0.05f },
            new PhotoMix { name = "Pôr do sol", note = "De costas, olhando por cima do ombro", pose = "De costas", face = null, shot = "Por cima do ombro", look = "Pôr do sol", light = "Dourada", thumb = "Faixa", closer = 1.35f, lift = -0.2f },
            new PhotoMix { name = "Gigante retrô", note = "Rente ao chão, no mundo de linhas", pose = "Braços cruzados", face = "Sorriso", shot = "Gigante", look = "Mundo retrô", thumb = "Diagonal", closer = 1.05f, lift = -0.05f },
            new PhotoMix { name = "Voo na aurora", note = "No ar, com o punho para cima", pose = "Voando", face = "Sorriso", shot = "Herói", look = "Aurora", thumb = "Faixa", closer = 1.12f, lift = -0.16f },
            new PhotoMix { name = "Golpe certeiro", note = "Chute alto no palco escuro", pose = "Chute alto", face = "Bravo", shot = "Inclinado", look = "Palco escuro", light = "Três pontos", thumb = "Diagonal", frame = PhotoFrame.Body, closer = 0.95f, lift = -0.04f },
            new PhotoMix { name = "Vem comigo", note = "A mão estendida para quem vê a foto", pose = "Mão para você", face = "Sorriso", shot = "Lente aberta", look = "Fundo do mar", light = "Luz suave", thumb = "Diagonal", closer = 1.22f, lift = 0.03f },
            new PhotoMix { name = "Clareira", note = "Sentada na floresta, como numa lembrança", pose = "Pernas cruzadas", face = "Sorriso", shot = "Três quartos", look = "Floresta encantada", light = "Luz suave", thumb = "Instantânea", frame = PhotoFrame.Body, closer = 1.3f },
            new PhotoMix { name = "Melhores amigas", note = "Dupla abraçada, em rosa", team = "Melhores amigas", face = "Sorriso", shot = "Três quartos", look = "Pastel sonhador", thumb = "Fofa", turn = -32f, closer = 1.1f, lift = -0.06f },
            new PhotoMix { name = "Coração na neve", note = "Dupla formando um coração", team = "Coração a duas", face = "Sorriso", shot = "Três quartos", look = "Montanhas nevadas", thumb = "Instantânea", turn = -38f, closer = 1.12f, lift = -0.02f },
            new PhotoMix { name = "Agentes", note = "Dupla em guarda na cidade", team = "Agentes", face = "Desconfiado", shot = "Herói", look = "Cidade à noite", light = "Neon", thumb = "Cyber", turn = -14f, closer = 1.12f, lift = 0.07f },
            new PhotoMix { name = "Duelo no templo", note = "Dupla se enfrentando, por cima do ombro", team = "Duelo", face = "Bravo", shot = "Por cima do ombro", look = "Templo dourado", light = "Dourada", thumb = "Impacto" },
            new PhotoMix { name = "Esquadrão rubi", note = "Trio de baixo, em vermelho", team = "Esquadrão", face = null, shot = "Herói", look = "Rubi", light = "Três pontos", thumb = "Impacto", turn = -12f, closer = 1.12f, lift = -0.1f },
            new PhotoMix { name = "Show de neon", note = "Trio no palco, câmera torta", team = "Palco", face = "Sorriso", shot = "Inclinado", look = "Neon", thumb = "Neon", frame = PhotoFrame.Body, turn = -16f, closer = 0.98f, lift = -0.06f }
        };
    }

    /// <summary>O que um preset de foto pode mudar. O usuário desliga o que quer manter.</summary>
    [Flags]
    public enum MixPart { Pose = 1, Face = 2, Camera = 4, Look = 8, Thumb = 16, All = 31 }

    public sealed partial class StudioModel {
        private const string PartsKey = "GodArtz.Forge.Play.MixParts";
        public static readonly (MixPart part, string name, string note)[] Parts = {
            (MixPart.Pose, "Pose", "O preset troca a pose e o lugar"), (MixPart.Face, "Rosto", "O preset troca a expressão, pelo Face Tracking do avatar"), (MixPart.Camera, "Câmera", "O preset troca o ângulo"),
            (MixPart.Look, "Fundo e luz", "O preset troca o visual do estúdio"), (MixPart.Thumb, "Moldura", "O preset troca a moldura. O nome que você escreveu e os seus selos ficam")
        };

        public static bool Changes(MixPart p) => ((MixPart)PlayerPrefs.GetInt(PartsKey, (int)MixPart.All) & p) != 0;
        public static void ToggleChange(MixPart p) => PlayerPrefs.SetInt(PartsKey, PlayerPrefs.GetInt(PartsKey, (int)MixPart.All) ^ (int)p);

        /// <summary>O preset em uso, ou null.</summary>
        public PhotoMix Mix { get; private set; }
        public bool HasBefore => _before != null;
        private Before _before;
        private readonly Dictionary<PhotoMix, RenderTexture> _pictures = new Dictionary<PhotoMix, RenderTexture>();
        private float _develop = -1f;
        /// <summary>Muda quando uma miniatura vira foto de verdade.</summary>
        internal int PictureVersion { get; private set; }

        /// <summary>A foto do último uso deste preset, com o seu avatar, ou null.</summary>
        internal RenderTexture PictureOf(PhotoMix m) => _pictures.TryGetValue(m, out var t) ? t : null;

        /// <summary>Monta a foto inteira num clique. O que havia antes fica guardado para voltar.</summary>
        public void Use(PhotoMix m) { if (Use(m, false)) _rolled = null; }

        private bool Use(PhotoMix m, bool vary) => Build(m, (MixPart)PlayerPrefs.GetInt(PartsKey, (int)MixPart.All), () => Dress(m, vary),
            () => PutFrame(m.thumb, FrameOf(m, vary, Studio.Look)));

        /// <summary>A moldura do preset. As clássicas usam as cores do modelo; as outras, as do visual.</summary>
        internal static List<ThumbPiece> FrameOf(PhotoMix m, bool vary, StudioLook look) => m.Group > 0 || vary ? Frame(m.thumb, look) : ThumbModels.All.First(t => t.name == m.thumb).build();

        private bool Build(PhotoMix m, MixPart parts, Action look, Action frame) {
            bool Changes(MixPart p) => (parts & p) != 0;
            if (!Studio.Inside) { _walk.Tell("Entre no estúdio para usar um preset"); return false; }
            if (!_session.Rig.animator.isHuman) { _walk.Tell("As poses são para avatar humanoide"); return false; }
            var before = new Before(this);
            var team = m.Team;
            // Gerar outra depois de outra: voltar desfaz todas.
            var again = _before != null && (m.said ? Mix != null && Mix.said : m.root != null && Mix == m.root);
            // Gerar outro é a mesma foto: o que se ajustou nela fica. Um preset novo só leva o que foi confirmado.
            var fresh = _lucky || m.root == null && !(m.said && again);
            var loose = fresh && DropLoose();
            var icons = Thumb.Own(!fresh || _lucky);
            if (Changes(MixPart.Pose)) {
                _deal = m.seal != null ? m : null;
                if (_deal != null) foreach (var c in _cast) c.seal = null;
                if (team != null) {
                    Group(team);
                    if (Team != team) { _deal = null; return false; }
                } else {
                    if (!Present) Pose();
                    if (!Present) return false;
                    _now.flip = m.flip;
                    Show(new ModelMove { name = m.pose, recipe = m.Pose });
                    // Volta para a lista, para o botão da pose ficar aceso.
                    Move = Array.Find(Poses, p => p.recipe == Move.recipe) ?? Array.Find(SealPoses, p => p.recipe == Move.recipe) ?? Move;
                    Team = null;
                    Lineup = -1;
                    Center();
                    // As outras cópias continuam no estúdio, só não saem na foto.
                    Camera.Everyone = true;
                    if (_cast.Count > 1) Camera.Only(new List<CastMember> { _now });
                    Clear();
                }
                foreach (var c in InMix(team)) for (var i = 0; i < 2; i++) { c.autoHand[i] = true; c.clipHand[i] = c.gestureHand[i] = false; c.amount[i] = 1f; }
                Refit(InMix(team));
                _deal = null;
            } else if (!Present) Pose();
            if (!Present) return false;
            if (!again) _before = before;
            if (Changes(MixPart.Face)) foreach (var c in InMix(team)) {
                c.card = m.face == null ? null : (c.rig?.cards ?? Enumerable.Empty<FaceStep>()).FirstOrDefault(f => f.title == m.face);
                c.cardAmount = 1f;
                c.Stir();
            }
            if (Changes(MixPart.Camera)) {
                foreach (var c in InMix(team)) {
                    (c.gaze, c.follow, c.look) = (ModelGaze.Camera, m.follow, default);
                    if (team != null && Team == team) Watch(c, team, m.follow);
                }
                Camera.Use(CameraShot.Named(m.shot), m.frame, m.closer, m.lift, m.turn);
                Camera.Stay();
            }
            // O guarda-chuva e a flor também trocam de cor.
            if (Changes(MixPart.Pose)) {
                foreach (var c in InMix(team)) c.itemColor = m.root == null ? 0 : (int)Studio.Roll(0f, PoseProp.Paints.Length - 0.01f);
                Items();
            }
            if (m.root != null) {
                if (Changes(MixPart.Pose)) foreach (var c in InMix(team)) if (c.move?.recipe != null) Twist(c, Another(c));
                if (Changes(MixPart.Camera)) Camera.Search(true, 0.3f, m.high, m.thumb == "Revista" || m.thumb == "Cyber" ? 0.13f : 0f, m.thumb == "Instantânea" || m.thumb == "Revista" ? 0f : m.thumb == "Diagonal" ? 0.23f : 0.35f);
            }
            if (Changes(MixPart.Look)) look();
            if (Changes(MixPart.Thumb)) { frame(); Thumb.PutBack(icons); }
            if ((Theme.Use & Theme.Part.Always) != 0) Match(Theme.Last);
            Mix = m.root ?? m;
            _develop = 1.6f;
            Changed();
            SetBase(fresh ? null : _keptFinish == "" ? JsonUtility.ToJson(new PhotoFinish()) : _keptFinish);
            FixedCopies.Say(_lucky ? m.name + ": foto sorteada. Desfazer volta à anterior" : m.root != null ? m.name + ": outra versão. Desfazer volta à anterior" : (m.said ? "Foto de " : "Preset ") + m.name + (m.said ? " pronta" : " pronto") + ". " + (loose ? "O filtro sem Confirmar saiu; Voltar como estava traz de volta" : "Ajuste o que quiser ou salve a foto"));
            return true;
        }

        private List<CastMember> InMix(PoseTeam team) => team == null || Team != team ? new List<CastMember> { _now } : Order().GetRange(0, team.Count);

        /// <summary>Os dedos de cada uma voltam aos da pose.</summary>
        private void Refit(List<CastMember> who) {
            var chosen = _now;
            foreach (var c in who) {
                _now = c;
                Apply();
            }
            _now = chosen;
        }

        /// <summary>Tudo como estava antes do último preset.</summary>
        public void BackFromMix() {
            if (_before == null) return;
            var b = _before;
            _before = null;
            b.Restore(this);
            Mix = null;
            _rolled = null;
            _develop = -1f;
            Changed();
            _walk.Tell("Voltou ao que era antes do preset");
        }

        /// <summary>Depois que a pose e o fundo assentam, a miniatura do preset vira a foto dele.</summary>
        private void Develop(float dt) {
            if (_develop < 0f) return;
            var last = (_develop -= dt) < 0f;
            // A folha precisa de uns quadros para desenhar a moldura já no lugar, antes da foto pequena.
            if (Studio.Inside) SettleFrame(dt, _develop < 0.35f);
            if (!last || Mix == null || !Studio.Inside) return;
            if (!_pictures.TryGetValue(Mix, out var t)) _pictures[Mix] = t = new RenderTexture(288, 216, 0, RenderTextureFormat.ARGB32) { name = "Forge miniatura", hideFlags = HideFlags.HideAndDontSave };
            Camera.Picture(t);
            PictureVersion++;
        }

        private void DropPictures() {
            foreach (var t in _pictures.Values) {
                t.Release();
                Object.Destroy(t);
            }
            _pictures.Clear();
        }

        /// <summary>O estúdio inteiro num momento: cópias, câmera, visual e moldura.</summary>
        private sealed class Before {
            private sealed class One {
                public CastMember who;
                public ModelMove move;
                public int itemColor;
                public SealLook seal;
                public Vector2 look;
                public PoseTwist twist;
                public FaceStep card;
                public float cardAmount, follow;
                public ModelGaze gaze;
                public bool flip, paused;
                public bool[] auto, clip, gesture;
                public float[] amount;
                public Vector3 at;
                public Quaternion turn;
            }

            private readonly List<One> _all;
            private readonly CastMember _now, _lead;
            private readonly PoseTeam _team;
            private readonly int _lineup;
            private readonly float _space;
            private readonly string _look, _finish;
            public string thumb;
            private readonly Skies.Mark _sky;
            private readonly bool _thumbOn, _spin;
            private readonly Action _camera;

            public Before(StudioModel m) {
                _all = m._cast.Where(c => c.Present).Select(c => new One {
                    who = c, seal = c.seal, itemColor = c.itemColor, look = c.look, move = c.move, twist = c.twist, card = c.card, cardAmount = c.cardAmount, follow = c.follow, gaze = c.gaze, flip = c.flip, paused = c.paused,
                    auto = (bool[])c.autoHand.Clone(), clip = (bool[])c.clipHand.Clone(), gesture = (bool[])c.gestureHand.Clone(), amount = (float[])c.amount.Clone(), at = c.Body.position, turn = c.Body.rotation
                }).ToList();
                _now = m._now;
                _lead = m._lead;
                _team = m.Team;
                _lineup = m.Lineup;
                _space = m._space;
                _look = JsonUtility.ToJson(Studio.Look);
                _sky = Skies.Now;
                _spin = Studio.Spinning;
                thumb = Thumb.Snapshot();
                _thumbOn = Thumb.On;
                _finish = JsonUtility.ToJson(Finish.Now);
                _camera = m.Camera.Keep();
            }

            public void Restore(StudioModel m) {
                foreach (var c in m._cast.Where(c => _all.TrueForAll(o => o.who != c)).ToList()) {
                    if (c.copy != null) FixedCopies.Remove(c.copy);
                    c.Leave();
                }
                m._cast.RemoveAll(c => c.copy == null);
                foreach (var o in _all) {
                    if (!o.who.Present) continue;
                    var c = o.who;
                    c.seal = o.seal;
                    c.itemColor = o.itemColor;
                    c.look = o.look;
                    c.card = o.card;
                    c.cardAmount = o.cardAmount;
                    c.follow = o.follow;
                    c.gaze = o.gaze;
                    c.flip = o.flip;
                    o.auto.CopyTo(c.autoHand, 0);
                    o.clip.CopyTo(c.clipHand, 0);
                    o.gesture.CopyTo(c.gestureHand, 0);
                    o.amount.CopyTo(c.amount, 0);
                    c.Body.SetPositionAndRotation(o.at, o.turn);
                    m._now = c;
                    m.Show(o.move, o.twist);
                    c.paused = o.paused;
                    c.Stir();
                }
                if (_now.Present || m._cast.Count == 0) m._now = _now;
                m._lead = _lead;
                m.Team = _team;
                m.Lineup = _lineup;
                m._space = _space;
                Studio.Recall(_look, _sky);
                Studio.Spinning = _spin;
                Thumb.Recall(thumb);
                Thumb.On = _thumbOn;
                Finish.Now = JsonUtility.FromJson<PhotoFinish>(_finish) ?? new PhotoFinish();
                _camera();
            }
        }
    }
}
