using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>O que há atrás do avatar no estúdio. Sky usa a hora e o clima do laboratório; Art é um fundo chapado com formas ou traços.</summary>
    public enum StudioBack { Gradient, Solid, Green, Image, Sky, Art }
    /// <summary>Peça de luz do cenário.</summary>
    public enum StudioProp { None, Neon, Capsule, Beams, Sun, Aurora, Stars }

    /// <summary>O lugar em volta da plataforma.</summary>
    public enum StudioScene { None, City, Temple, Retro, Forest, Peaks, Crystals }

    /// <summary>Móveis e paredes que só algumas cenas têm.</summary>
    public enum StudioExtra { None, Table, Roof }

    /// <summary>Cor em matiz, saturação e claridade, de 0 a 1: guardada assim, o matiz não se perde no cinza.</summary>
    [Serializable]
    public sealed class Tint {
        public float h, s, v = 1f;
        public Tint() { }
        public Tint(int rgb) => Rgb = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        public Color Rgb {
            get => Color.HSVToRGB(Mathf.Repeat(h, 1f), Mathf.Clamp01(s), Mathf.Clamp01(v));
            set {
                Color.RGBToHSV(value, out var hue, out s, out v);
                if (s > 0f && v > 0f) h = hue;
            }
        }
    }

    /// <summary>Tudo o que define o estúdio: fundo, efeitos e as luzes dele.</summary>
    [Serializable]
    public sealed class StudioLook {
        public int preset;
        public StudioBack back;
        /// <summary>De baixo para cima. Com duas cores a do meio é calculada.</summary>
        public Tint a = new Tint(), b = new Tint(), c = new Tint(), floor = new Tint(), orbTint = new Tint(), dustTint = new Tint(), propTint = new Tint(), sceneTint = new Tint();
        public bool three = true;
        public float spread = 0.8f, slant, blur = 0.5f, fog, imageTurn, gloss = 0.35f;
        /// <summary>O desenho do fundo chapado: qual, de 1 em diante, e como ele é.</summary>
        public int art;
        public float artSize = 1f, artTurn, artWide = 0.5f, artX, artY, artShade = 0.5f;
        public float orbs, orbSize = 1f, orbPower = 0.7f, dust;
        public StudioProp prop;
        public float propPower = 1f;
        public StudioScene scene;
        /// <summary>O que as fotos prontas põem a mais: mesa ou telhado, chuva e explosão de luz, de 0 a 1.</summary>
        public StudioExtra extra;
        public float rain, burst;
        /// <summary>Do modo simples: quanto a cor de tudo já girou e quanto as luzes já cresceram.</summary>
        public float tone, power = 1f;
        /// <summary>Número do sorteio que fez este visual, ou zero.</summary>
        public int mix;
        /// <summary>As palavras que fizeram este visual, quando foi por elas.</summary>
        public string said = "";
        /// <summary>Feito por palavras: para que lado o fundo olha, para ficar atrás de quem é fotografado. Free: a câmera ainda não chegou.</summary>
        public float face = Free;
        public const float Free = 999f;
        public float bright, bloom = 0.3f, vignette = 0.25f, bars;
        /// <summary>Luz geral de frente e luz que vem de todos os lados.</summary>
        public float sun = 0.6f, ambient = 0.8f;
        /// <summary>Graus por segundo da plataforma; negativo gira para o outro lado.</summary>
        public float spin = 25f;
        public LabLight key = new LabLight { shadow = true }, fill = new LabLight(), rim = new LabLight(), lamp = new LabLight { power = 1.5f, kelvin = 4000f, range = 3f };

        public LabLight Light(int i) => i == 0 ? key : i == 1 ? fill : i == 2 ? rim : lamp;

        /// <summary>Um número que muda quando qualquer campo muda. Pode ser pedido a cada quadro: não gasta memória. Campo novo entra aqui também.</summary>
        internal long Mark() {
            var m = 17L;
            Add(ref m, preset); Add(ref m, (int)back); Add(ref m, (int)prop); Add(ref m, (int)scene); Add(ref m, (int)extra); Add(ref m, mix); Add(ref m, three ? 1 : 0); Add(ref m, said == null ? 0 : said.GetHashCode());
            Add(ref m, a); Add(ref m, b); Add(ref m, c); Add(ref m, floor); Add(ref m, orbTint); Add(ref m, dustTint); Add(ref m, propTint); Add(ref m, sceneTint);
            Add(ref m, spread); Add(ref m, slant); Add(ref m, blur); Add(ref m, fog); Add(ref m, imageTurn); Add(ref m, gloss);
            Add(ref m, orbs); Add(ref m, orbSize); Add(ref m, orbPower); Add(ref m, dust); Add(ref m, propPower); Add(ref m, rain); Add(ref m, burst); Add(ref m, tone); Add(ref m, power); Add(ref m, face);
            Add(ref m, art); Add(ref m, artSize); Add(ref m, artTurn); Add(ref m, artWide); Add(ref m, artX); Add(ref m, artY); Add(ref m, artShade);
            Add(ref m, bright); Add(ref m, bloom); Add(ref m, vignette); Add(ref m, bars); Add(ref m, sun); Add(ref m, ambient); Add(ref m, spin);
            Add(ref m, key); Add(ref m, fill); Add(ref m, rim); Add(ref m, lamp);
            return m;
        }

        internal static void Add(ref long m, int v) => m = unchecked((m ^ v) * 1099511628211L + 7L);
        private static void Add(ref long m, float v) => Add(ref m, BitConverter.SingleToInt32Bits(v));
        private static void Add(ref long m, Tint t) { Add(ref m, t.h); Add(ref m, t.s); Add(ref m, t.v); }
        private static void Add(ref long m, LabLight l) {
            Add(ref m, (l.on ? 1 : 0) + (l.shadow ? 2 : 0));
            Add(ref m, l.power); Add(ref m, l.kelvin); Add(ref m, l.around); Add(ref m, l.height); Add(ref m, l.range); Add(ref m, l.hue); Add(ref m, l.tint); Add(ref m, l.away);
        }
    }

    /// <summary>
    /// O estúdio do laboratório. Vale só dentro dele: ao sair, o mapa volta como estava.
    /// O visual escolhido fica guardado neste computador; nada vai para a cena nem para o avatar.
    /// </summary>
    public static partial class Studio {
        private const string Key = "GodArtz.Forge.Play.Studio";
        private static readonly string[] Saved = new string[2];
        private static readonly Skies.Mark[] SavedSky = new Skies.Mark[2];
        private static StudioLook _look, _base;
        private static int _baseOf = -1;

        public static readonly string[] BackNames = { "Degradê", "Cor lisa", "Tela verde", "HDRI", "Céu e clima", "Desenho" };
        public static readonly string[] BackNotes = { "Duas ou três cores que se misturam", "Uma cor só, do chão ao teto", "Fundo uniforme para recortar em outro programa", "Uma imagem do projeto em volta de tudo", "A hora e o clima do painel de luz", "Fundo chapado, com formas ou traços" };
        public static readonly string[] PropNames = { "Nenhuma", "Neon", "Cápsula de luz", "Holofotes", "Sol", "Aurora", "Estrelas" };

        public static readonly string[] SceneNames = { "Sem lugar", "Cidade", "Templo", "Retrô", "Floresta", "Neve", "Cristais" };

        /// <summary>Altura dos olhos, do assento e da mesa, na medida do avatar.</summary>
        internal static Func<Vector3> Measure;

        /// <summary>O avatar está dentro do estúdio.</summary>
        public static bool Inside { get; internal set; }
        /// <summary>O fundo é do estúdio, e não a hora e o clima do laboratório.</summary>
        internal static bool Painting => Inside && Look.back != StudioBack.Sky;
        public static bool Spinning { get; set; }
        /// <summary>A imagem do fundo HDRI, quando há uma.</summary>
        public static Texture Image => Skies.Image;
        /// <summary>As imagens do projeto que servem de fundo. Quem procura é o editor.</summary>
        public static Func<Texture[]> FindImages;

        private const string ReactKey = "GodArtz.Forge.Play.Studio.React", FullKey = "GodArtz.Forge.Play.Studio.Full", LeanKey = "GodArtz.Forge.Play.Studio.Lean";
        /// <summary>Partículas, brilhos e cenário seguem a música pelo AudioLink. Fica salvo neste computador.</summary>
        public static bool React { get => PlayerPrefs.GetInt(ReactKey, 1) != 0; set => PlayerPrefs.SetInt(ReactKey, value ? 1 : 0); }
        /// <summary>Menos sombra e menos luz só enquanto se anda pelo estúdio. A foto ao vivo e a foto salva não mudam. Fica salvo neste computador.</summary>
        public static bool Lean { get => _lean ??= PlayerPrefs.GetInt(LeanKey, 0) != 0; set => PlayerPrefs.SetInt(LeanKey, (_lean = value).Value ? 1 : 0); }
        private static bool? _lean;
        /// <summary>Edição avançada, com todos os ajustes. Desligada fica a simples.</summary>
        public static bool Full { get => PlayerPrefs.GetInt(FullKey, 0) != 0; set => PlayerPrefs.SetInt(FullKey, value ? 1 : 0); }

        public static StudioLook Look {
            get {
                if (_look != null) return _look;
                _look = Make(0);
                try { JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key, "{}"), _look); } catch (ArgumentException) { _look = Make(0); }
                _look.preset = Mathf.Clamp(_look.preset, 0, Presets.Length - 1);
                // A imagem não é guardada: sem ela o fundo ficaria vazio.
                if (_look.back == StudioBack.Image) _look.back = StudioBack.Gradient;
                return _look;
            }
            private set => _look = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() {
            _look = null;
            _lean = null;
            Inside = Spinning = false;
            Past.Clear();
            _mixes = 0;
            Saved[0] = Saved[1] = null;
        }

        internal static void Store() => PlayerPrefs.SetString(Key, JsonUtility.ToJson(Look));

        // Predefinições --------------------------------------------------------------

        public sealed class Preset {
            public string name, note;
            /// <summary>Tem um lugar em volta, e não só fundo e luz.</summary>
            public bool scene;
            internal Action<StudioLook> build;
        }

        public static readonly Preset[] Presets = {
            new Preset { name = "Pastel sonhador", note = "Rosa e lilás, orbes desfocados e contraluz", build = s => {
                Colors(s, 0xF3B0CB, 0xEBA6DB, 0xB4A0F2, 0xF1BAD6);
                s.slant = 0.35f; s.fog = 0.12f;
                Air(s, 95, 1.2f, 1f, 0xFFF1FA, 150, 0xFFFFFF);
                s.bloom = 0.55f; s.vignette = 0.2f; s.sun = 0.75f; s.ambient = 0.95f;
                Lamps(s, 0.9f, 5400, 30, 0.6f, 7000, -60, 6f, 7500, 160);
                Paint(s.rim, 0xFF9BE0, 0.45f);
            } },
            new Preset { name = "Estúdio neutro", note = "Cinza contínuo e luz branca, para conferir as cores", build = s => {
                Colors(s, 0x8C8C8C, 0xA2A2A2, 0xB9B9B9, 0x929292);
                s.bloom = 0f; s.vignette = 0.12f; s.gloss = 0.15f; s.sun = 0.75f; s.ambient = 0.85f;
                Lamps(s, 0.8f, 6500, 35, 0.4f, 6500, -50, 1.2f, 6500, 165);
            } },
            new Preset { name = "Neon", note = "Tubos acesos, magenta e ciano num fundo escuro", build = s => {
                Colors(s, 0x0D0620, 0x1C0A3C, 0x080414, 0x120A24);
                s.gloss = 0.9f; s.fog = 0.08f;
                Air(s, 36, 0.8f, 0.6f, 0x39D8FF, 70, 0xFF7BE6);
                Piece(s, StudioProp.Neon, 0xFF2FC8, 1f);
                s.bloom = 0.95f; s.vignette = 0.4f; s.sun = 0.12f; s.ambient = 0.4f;
                NeonLights(s);
            } },
            new Preset { name = "Palco escuro", note = "Holofotes descendo num palco preto", build = s => {
                Colors(s, 0x15130F, 0x0D0C10, 0x030304, 0x1B1815);
                s.gloss = 0.6f; s.fog = 0.18f;
                Air(s, 0, 1f, 0.6f, 0xFFE3B0, 170, 0xFFE9C8);
                Piece(s, StudioProp.Beams, 0xFFD79A, 0.8f);
                s.bloom = 0.6f; s.vignette = 0.6f; s.sun = 0.08f; s.ambient = 0.3f;
                Lamps(s, 2.6f, 5400, 25, 0f, 5000, -60, 7f, 5000, 170);
            } },
            new Preset { name = "Pôr do sol", note = "Sol baixo, laranja e violeta", build = s => {
                Colors(s, 0xFF8A4C, 0xF2657A, 0x5B3E94, 0xB05A54);
                s.spread = 0.65f; s.gloss = 0.7f; s.fog = 0.06f;
                Air(s, 40, 0.9f, 0.7f, 0xFFD29A, 110, 0xFFDDAA);
                Piece(s, StudioProp.Sun, 0xFFC36B, 1f);
                s.bloom = 0.7f; s.vignette = 0.3f; s.sun = 0.7f; s.ambient = 0.95f;
                Lamps(s, 1f, 4200, 40, 0.5f, 8500, -60, 7f, 2600, 180);
            } },
            new Preset { name = "Aurora", note = "Cortinas verdes que se movem na noite", build = s => {
                Colors(s, 0x0B2A33, 0x0A1B3A, 0x5A3AA8, 0x0F2A33);
                s.gloss = 0.85f; s.fog = 0.05f;
                Air(s, 24, 0.6f, 0.55f, 0x8FFFE0, 130, 0xD8FFF4);
                Piece(s, StudioProp.Aurora, 0x3DFFA8, 1f);
                s.bloom = 0.6f; s.vignette = 0.35f; s.sun = 0.6f; s.ambient = 0.95f;
                Lamps(s, 1.2f, 6800, 30, 0.7f, 9500, -60, 6f, 9000, 165);
                Paint(s.rim, 0x5DFFB6, 0.6f);
            } },
            new Preset { name = "Cápsula de luz", note = "Cilindro de luz azul em volta da plataforma", build = s => {
                Colors(s, 0x0E2A4A, 0x0A1730, 0x050A18, 0x0E2036);
                s.gloss = 0.95f; s.fog = 0.1f;
                Air(s, 24, 0.6f, 0.5f, 0x7FD4FF, 200, 0xBCEBFF);
                Piece(s, StudioProp.Capsule, 0x55C8FF, 1f);
                s.bloom = 0.9f; s.vignette = 0.45f; s.sun = 0.55f; s.ambient = 0.95f;
                Lamps(s, 1.3f, 7500, 25, 1f, 9500, -70, 6f, 9500, 180);
                Paint(s.rim, 0x55C8FF, 0.6f);
            } },
            new Preset { name = "Galáxia", note = "Estrelas e poeira violeta", build = s => {
                Colors(s, 0x1A0F3A, 0x110A2C, 0x04040F, 0x140E2A);
                s.gloss = 0.9f;
                Air(s, 44, 0.7f, 0.6f, 0xB58CFF, 160, 0xE6DCFF);
                Piece(s, StudioProp.Stars, 0xA05CFF, 1f);
                s.bloom = 0.65f; s.vignette = 0.4f; s.sun = 0.6f; s.ambient = 0.95f;
                Lamps(s, 1.2f, 6500, 30, 1f, 9000, -65, 6f, 8000, 165);
                Paint(s.fill, 0x7A5CFF, 0.6f);
                Paint(s.rim, 0xC58CFF, 0.5f);
            } },
            new Preset { name = "Rubi", note = "Vermelho GodArtz sobre preto", build = s => {
                Colors(s, 0x5A0F12, 0x2A090C, 0x090405, 0x2A0B0D);
                s.gloss = 0.8f; s.fog = 0.08f;
                Air(s, 50, 0.9f, 0.7f, 0xFF5A50, 140, 0xFFB0A0);
                s.bloom = 0.6f; s.vignette = 0.45f; s.sun = 0.55f; s.ambient = 0.85f;
                Lamps(s, 1.6f, 5800, 35, 0.4f, 6500, -55, 8f, 5000, 165);
                Paint(s.rim, 0xE53935, 0.85f);
            } },
            new Preset { name = "Fundo do mar", note = "Turquesa profundo, bolhas e luz do alto", build = s => {
                Colors(s, 0x04283A, 0x0B6378, 0x5FD0CF, 0x0C4655);
                s.spread = 0.9f; s.fog = 0.3f; s.gloss = 0.25f;
                Air(s, 60, 0.45f, 0.75f, 0xBDFBFF, 220, 0xE0FFFF);
                Piece(s, StudioProp.Beams, 0x8FF3EE, 0.45f);
                s.bloom = 0.45f; s.vignette = 0.4f; s.sun = 0.75f; s.ambient = 1.05f;
                Lamps(s, 0.9f, 7500, 20, 0.7f, 10000, -60, 5f, 9000, 175);
                Paint(s.rim, 0x7FF5F0, 0.5f);
            } },
            new Preset { name = "Editorial claro", note = "Branco de revista, luz grande e macia", build = s => {
                Colors(s, 0xE6E4E1, 0xEFEDEA, 0xDCDDE2, 0xE4E1DD);
                s.gloss = 0.3f; s.bloom = 0.2f; s.vignette = 0.1f; s.sun = 0.85f; s.ambient = 0.95f;
                Lamps(s, 0.5f, 5800, 45, 0.4f, 6500, -45, 1.6f, 6500, 160);
            } },
            new Preset { name = "Tela verde", note = "Fundo uniforme para recorte, sem efeitos", build = s => {
                Colors(s, 0x00B140, 0x00B140, 0x00B140, 0x00B140);
                s.back = StudioBack.Green; s.gloss = 0f; s.bloom = 0f; s.vignette = 0f; s.sun = 0.75f; s.ambient = 0.85f;
                Lamps(s, 0.6f, 6500, 35, 0.5f, 6500, -45, 1f, 6500, 165);
            } },
            // Daqui para baixo são os cenários: além do fundo há um lugar em volta.
            new Preset { name = "Cidade à noite", note = "Prédios com janelas acesas e letreiros", scene = true, build = s => {
                Colors(s, 0x8A3A96, 0x3A2470, 0x0E0F2C, 0x1C1830);
                s.gloss = 0.9f; s.fog = 0.1f;
                Air(s, 22, 0.7f, 0.5f, 0x38D6FF, 90, 0xFFC7F2);
                Place(s, StudioScene.City, 0x3C4078, 0xFF3DAE, 1f);
                s.bloom = 0.85f; s.vignette = 0.4f; s.sun = 0.3f; s.ambient = 0.75f;
                Lamps(s, 1.5f, 5600, 35, 1.2f, 8500, -60, 6f, 7500, 175);
                Paint(s.fill, 0x22C8FF, 0.6f);
                Paint(s.rim, 0xFF3DAE, 0.65f);
            } },
            new Preset { name = "Templo dourado", note = "Colunas de pedra na luz do fim da tarde", scene = true, build = s => {
                Colors(s, 0xF7C58C, 0xF0A07C, 0x7E8FCB, 0xC9A383);
                s.spread = 0.7f; s.gloss = 0.35f; s.fog = 0.14f;
                Air(s, 14, 0.8f, 0.4f, 0xFFE0A8, 200, 0xFFE8BE);
                Place(s, StudioScene.Temple, 0xD9C2A4, 0xFFC878, 0.8f);
                s.prop = StudioProp.Sun;
                s.bloom = 0.5f; s.vignette = 0.3f; s.sun = 0.8f; s.ambient = 0.95f;
                Lamps(s, 0.8f, 4400, 40, 0.4f, 8000, -60, 5f, 2900, 180);
            } },
            new Preset { name = "Mundo retrô", note = "Grade acesa, montanhas de linhas e um sol grande", scene = true, build = s => {
                Colors(s, 0xFF5E9C, 0x7A2BA8, 0x120A3A, 0x120828);
                s.spread = 0.55f; s.gloss = 0.5f;
                Air(s, 0, 0.7f, 0.6f, 0x28E0FF, 80, 0xFF9AE0);
                Place(s, StudioScene.Retro, 0x2A1050, 0xFFB03A, 1f);
                s.prop = StudioProp.Sun;
                s.bloom = 0.9f; s.vignette = 0.35f; s.sun = 0.35f; s.ambient = 0.75f;
                Lamps(s, 1.4f, 5800, 35, 1.4f, 8500, -60, 6f, 6500, 178);
                Paint(s.fill, 0x28E0FF, 0.7f);
                Paint(s.rim, 0xFF4FA8, 0.7f);
            } },
            new Preset { name = "Floresta encantada", note = "Clareira entre árvores, com luzinhas no ar", scene = true, build = s => {
                Colors(s, 0x9BD6B8, 0x5AA79A, 0x24506B, 0x4C7A58);
                s.gloss = 0.12f; s.fog = 0.2f;
                Air(s, 26, 0.35f, 0.8f, 0xFFF2A0, 260, 0xF6FFB0);
                Place(s, StudioScene.Forest, 0x5CA86A, 0xFFF0B0, 0.35f);
                s.prop = StudioProp.Beams;
                s.bloom = 0.6f; s.vignette = 0.35f; s.sun = 0.75f; s.ambient = 0.95f;
                Lamps(s, 0.8f, 5200, 35, 0.4f, 7500, -60, 5f, 4600, 170);
            } },
            new Preset { name = "Montanhas nevadas", note = "Vale branco, pinheiros e neve caindo", scene = true, build = s => {
                Colors(s, 0xBFD6EA, 0x8FB6DC, 0x3E70B4, 0xAFC3D8);
                s.spread = 0.6f; s.gloss = 0.1f; s.fog = 0.06f; s.blur = 0.35f;
                Air(s, 0, 0.5f, 0.6f, 0xFFFFFF, 320, 0xFFFFFF);
                Place(s, StudioScene.Peaks, 0x5C6C82, 0xFFFFFF, 1f);
                s.bloom = 0.3f; s.vignette = 0.15f; s.sun = 0.6f; s.ambient = 0.8f;
                Lamps(s, 0.5f, 6000, 40, 0.3f, 9000, -60, 3f, 7500, 165);
            } },
            new Preset { name = "Gruta de cristal", note = "Cristais acesos em violeta e azul", scene = true, build = s => {
                Colors(s, 0x3E2280, 0x23145A, 0x0A0726, 0x1E1444);
                s.gloss = 0.95f; s.fog = 0.16f;
                Air(s, 30, 0.45f, 0.6f, 0x4FC8FF, 220, 0xD9C2FF);
                Place(s, StudioScene.Crystals, 0x3A2A72, 0xB45CFF, 1f);
                s.bloom = 0.8f; s.vignette = 0.45f; s.sun = 0.4f; s.ambient = 0.85f;
                Lamps(s, 1.3f, 6500, 30, 1.3f, 9500, -65, 6f, 8500, 170);
                Paint(s.fill, 0x4FA8FF, 0.6f);
                Paint(s.rim, 0xB45CFF, 0.6f);
            } }
        };
        /// <summary>Os doze visuais de sempre vêm primeiro; depois deles, os cenários.</summary>
        public const int Looks = 12;
        internal const int NeutralPreset = 1;

        internal static void Colors(StudioLook s, int low, int middle, int high, int floor) {
            s.a = new Tint(low);
            s.b = new Tint(middle);
            s.c = new Tint(high);
            s.floor = new Tint(floor);
            s.orbTint = new Tint(0xFFFFFF);
            s.dustTint = new Tint(0xFFFFFF);
            s.propTint = new Tint(0xFFFFFF);
        }

        private static void Place(StudioLook s, StudioScene scene, int tint, int propTint, float power) {
            s.scene = scene;
            s.sceneTint = new Tint(tint);
            s.propTint = new Tint(propTint);
            s.propPower = power;
        }

        private static readonly int[] SceneTints = { 0xFFFFFF, 0x3C4078, 0xD9C2A4, 0x2A1050, 0x5CA86A, 0x5C6C82, 0x3A2A72 };

        /// <summary>Põe um lugar em volta de qualquer visual, com a cor própria do lugar.</summary>
        public static void SetScene(StudioScene scene) {
            Look.scene = scene;
            if (Base.scene != scene) Look.sceneTint = new Tint(SceneTints[(int)scene]);
            else Look.sceneTint.Rgb = Base.sceneTint.Rgb;
        }

        internal static void Air(StudioLook s, float orbs, float size, float power, int orbTint, float dust, int dustTint) {
            s.orbs = orbs;
            s.orbSize = size;
            s.orbPower = power;
            s.orbTint = new Tint(orbTint);
            s.dust = dust;
            s.dustTint = new Tint(dustTint);
        }

        private static void Piece(StudioLook s, StudioProp prop, int tint, float power) {
            s.prop = prop;
            s.propTint = new Tint(tint);
            s.propPower = power;
        }

        private static void Set(LabLight l, float power, float kelvin, float around, float height) {
            l.on = power > 0f;
            l.power = power;
            l.kelvin = kelvin;
            l.around = around;
            l.height = height;
            l.range = 8f;
            l.hue = l.tint = 0f;
        }

        internal static void Paint(LabLight l, int rgb, float force) {
            l.hue = new Tint(rgb).h;
            l.tint = force;
        }

        internal static void Lamps(StudioLook s, float key, float keyK, float keyAt, float fill, float fillK, float fillAt, float rim, float rimK, float rimAt) {
            Set(s.key, key, keyK, keyAt, 2.2f);
            Set(s.fill, fill, fillK, fillAt, 1.4f);
            Set(s.rim, rim, rimK, rimAt, 2.4f);
        }

        private static void NeonLights(StudioLook s) {
            Lamps(s, 2.6f, 6500, -65, 2.4f, 6500, 65, 3f, 6500, 180);
            Paint(s.key, 0xFF2FC8, 0.8f);
            Paint(s.fill, 0x22D3FF, 0.8f);
            Paint(s.rim, 0x8A4BFF, 0.7f);
        }

        private static StudioLook Make(int preset) {
            var s = new StudioLook { preset = preset };
            Presets[preset].build(s);
            return s;
        }

        /// <summary>Uma predefinição só para olhar as cores, sem usá-la.</summary>
        internal static StudioLook Sample(int preset) => Make(preset);

        /// <summary>A predefinição sem mudanças, que é o padrão de cada barra.</summary>
        internal static StudioLook Base {
            get {
                if (_baseOf != Look.preset) _base = Make(_baseOf = Look.preset);
                return _base;
            }
        }

        /// <summary>Troca o visual. A velocidade da plataforma e a luz móvel continuam como estão.</summary>
        public static void Use(int preset) {
            Remember();
            var next = Make(preset);
            next.spin = Look.spin;
            next.lamp = Look.lamp;
            Look = next;
        }

        /// <summary>Esta predefinição está em uso, com ou sem ajustes.</summary>
        public static bool Using(int preset) => Look.preset == preset && Look.mix == 0 && Look.back != StudioBack.Art;

        public static bool Changed {
            get {
                var b = Base;
                float spin = b.spin;
                var lamp = b.lamp;
                b.spin = Look.spin;
                b.lamp = Look.lamp;
                var same = JsonUtility.ToJson(b) == JsonUtility.ToJson(Look);
                b.spin = spin;
                b.lamp = lamp;
                return !same;
            }
        }

        /// <summary>O nome do visual em uso.</summary>
        public static string Name => Look.back == StudioBack.Art ? "Fundo simples: " + (Array.Find(StudioArt.All, a => a.On(Look))?.name ?? StudioArt.Kinds[Mathf.Clamp(Look.art, 1, StudioArt.Kinds.Length) - 1]) : Look.back == StudioBack.Image && Skies.Name != null ? "Céu: " + Skies.Name : Look.mix > 0 ? Mixed : Presets[Look.preset].name;
        private static string Mixed => string.IsNullOrEmpty(Look.said) ? "Sorteio " + Look.mix : Look.said;

        /// <summary>A cor mais viva do visual, para o que anuncia o estúdio.</summary>
        internal static Color Accent {
            get {
                Tint best = null;
                foreach (var t in new[] { Look.propTint, Look.orbTint, Look.a, Look.b, Look.c }) if (best == null || t.s * t.v > best.s * best.v + 0.05f) best = t;
                return best.s * best.v < 0.15f ? WallPage.Red : Color.HSVToRGB(best.h, Mathf.Clamp(best.s, 0.45f, 0.85f), 1f);
            }
        }

        // Sorteio ---------------------------------------------------------------------

        private static readonly List<(string look, Skies.Mark sky)> Past = new List<(string, Skies.Mark)>();
        private static readonly System.Random Dice = new System.Random();
        private static int _mixes;

        /// <summary>Há um visual anterior para voltar.</summary>
        public static bool HasPast => Past.Count > 0;

        private static void Remember() {
            var now = JsonUtility.ToJson(Look);
            if (Past.Count > 0 && Past[Past.Count - 1].look == now) return;
            Past.Add((now, Skies.Now));
            if (Past.Count > 40) Past.RemoveAt(0);
        }

        /// <summary>Volta ao visual de antes do último sorteio ou da última troca, com os ajustes que ele tinha.</summary>
        public static void Back() {
            if (Past.Count == 0) {
                PlaySession.Current?.Walk?.Tell("Não há visual anterior");
                return;
            }
            var last = Past[Past.Count - 1];
            Past.RemoveAt(Past.Count - 1);
            Recall(last.look, last.sky);
        }

        /// <summary>Faz uma mudança do estúdio num visual emprestado, e devolve como ele ficou. O do estúdio não muda.</summary>
        internal static StudioLook With(StudioLook look, Action act) {
            var (was, count) = (_look, Past.Count);
            _look = look;
            try {
                act();
                return _look;
            } finally {
                _look = was;
                if (Past.Count > count) Past.RemoveRange(count, Past.Count - count);
            }
        }

        internal static void Recall(string look, Skies.Mark sky) {
            float spin = Look.spin;
            var next = JsonUtility.FromJson<StudioLook>(look);
            next.spin = spin;
            Look = next;
            if (next.back != StudioBack.Image) return;
            Skies.Recall(sky);
            if (Image == null) next.back = StudioBack.Gradient;
        }

        /// <summary>
        /// Sorteia cores, lugar, peça de luz, partículas e luzes. As cores saem de uma harmonia, e não soltas,
        /// e a luz tem um mínimo: o avatar nunca fica no escuro.
        /// </summary>
        public static void Shuffle() {
            Remember();
            float Roll(float a, float b) => a + (b - a) * (float)Dice.NextDouble();
            bool Chance(float p) => Dice.NextDouble() < p;
            var old = Look;
            var s = new StudioLook { preset = old.preset, spin = old.spin, lamp = old.lamp, mix = ++_mixes };
            // Bem longe da cor anterior, para cada clique ser mesmo outro visual
            var h = Mathf.Repeat((old.mix > 0 ? Mathf.Clamp01(Mathf.Repeat(old.a.h - 0.43f, 1f) / 0.64f) : Roll(0f, 1f)) + Roll(0.18f, 0.82f), 1f);
            // Vizinhas, opostas, em triângulo ou uma cor só
            var kind = Dice.Next(4);
            float second = kind == 0 ? Roll(0.06f, 0.12f) * (Chance(0.5f) ? 1f : -1f) : kind == 1 ? 0.5f + Roll(-0.05f, 0.05f) : kind == 2 ? 0.22f : Roll(-0.03f, 0.03f);
            // Sem o trecho do amarelo ao verde, que suja a pele e o cenário
            Tint T(float hue, float sat, float v) => new Tint { h = Mathf.Repeat(0.43f + Mathf.Repeat(hue, 1f) * 0.64f, 1f), s = sat, v = v };
            var mood = Dice.Next(5);
            // 0 e 1: noite; 2: pastel; 3: vivo; 4: entardecer, claro embaixo e fundo em cima
            var night = mood < 2;
            float sat = night ? Roll(0.6f, 0.85f) : mood == 2 ? Roll(0.18f, 0.35f) : Roll(0.5f, 0.75f);
            s.a = T(h, sat, night ? Roll(0.22f, 0.42f) : mood == 2 ? 0.95f : Roll(0.85f, 1f));
            s.b = T(h + second * 0.5f, sat * Roll(0.8f, 1f), night ? Roll(0.12f, 0.25f) : mood == 2 ? 0.92f : Roll(0.6f, 0.85f));
            s.c = T(h + second, sat, night ? Roll(0.04f, 0.12f) : mood == 2 ? 0.93f : mood == 4 ? Roll(0.3f, 0.5f) : Roll(0.5f, 0.8f));
            s.floor = T(h + second * 0.25f, sat * 0.75f, night ? Roll(0.1f, 0.18f) : mood == 2 ? 0.9f : Roll(0.45f, 0.65f));
            s.propTint = T(h + second + (kind == 3 ? 0.08f : 0f), night ? Roll(0.55f, 0.85f) : Roll(0.25f, 0.5f), 1f);
            s.orbTint = T(h + (kind == 2 ? -0.2f : second * 0.5f), night ? Roll(0.45f, 0.75f) : Roll(0.05f, 0.25f), 1f);
            s.dustTint = T(h + second, Roll(0.05f, 0.3f), 1f);
            s.three = Chance(0.8f);
            s.spread = Roll(0.55f, 1f);
            s.slant = Chance(0.4f) ? Roll(-0.5f, 0.5f) : 0f;
            s.blur = Roll(0.3f, 0.8f);
            s.fog = Roll(0f, 0.22f);
            s.gloss = night ? Roll(0.6f, 0.95f) : Roll(0.1f, 0.6f);
            // Metade das vezes com um lugar em volta, e nunca o mesmo duas vezes seguidas
            if (Chance(0.55f)) {
                do s.scene = (StudioScene)Dice.Next(1, SceneNames.Length); while (s.scene == old.scene);
                var paint = new Tint(SceneTints[(int)s.scene]);
                // A neve vai até a plataforma: o piso clareia com ela
                if (s.scene == StudioScene.Peaks) s.floor = T(h, sat * 0.25f, night ? 0.4f : 0.75f);
                s.sceneTint = T(h + second * 0.5f, Mathf.Lerp(paint.s, sat, 0.6f), Mathf.Clamp(paint.v * Roll(0.85f, 1.2f), 0.1f, 0.9f));
            }
            if (s.scene == StudioScene.None || Chance(0.35f)) {
                // Neon e cápsula ficam bem no escuro; o sol, no claro
                var fits = night ? new[] { StudioProp.Neon, StudioProp.Capsule, StudioProp.Beams, StudioProp.Aurora, StudioProp.Stars } : new[] { StudioProp.None, StudioProp.Sun, StudioProp.Beams, StudioProp.Neon };
                do s.prop = fits[Dice.Next(fits.Length)]; while (s.prop == old.prop && s.prop != StudioProp.None);
            }
            // Só fundo e luz ficaria vazio
            if (s.scene == StudioScene.None && s.prop == StudioProp.None) s.prop = StudioProp.Sun;
            s.propPower = night ? Roll(0.7f, 1.2f) : Roll(0.35f, 0.8f);
            s.orbs = Chance(0.75f) ? Roll(12f, 90f) : 0f;
            s.orbSize = Roll(0.4f, 1.3f);
            s.orbPower = Roll(0.4f, 0.9f);
            s.dust = Mathf.Round(Roll(4f, 28f)) * 10f;
            s.bloom = night ? Roll(0.5f, 0.95f) : Roll(0.2f, 0.6f);
            s.vignette = night ? Roll(0.3f, 0.5f) : Roll(0.08f, 0.3f);
            s.sun = night ? Roll(0.35f, 0.6f) : Roll(0.6f, 0.85f);
            s.ambient = night ? Roll(0.75f, 0.95f) : Roll(0.85f, 1f);
            var way = Chance(0.5f) ? 1f : -1f;
            Lamps(s, night ? Roll(1f, 1.7f) : Roll(0.4f, 0.9f), Roll(4800f, 6800f), way * Roll(25f, 50f), night ? Roll(0.6f, 1.2f) : Roll(0.2f, 0.5f), Roll(6500f, 9000f), way * -Roll(45f, 70f), Roll(3f, 6.5f), Roll(5000f, 8500f), Roll(155f, 200f));
            s.rim.hue = s.propTint.h;
            s.rim.tint = Roll(0.4f, 0.7f);
            if (night) {
                s.fill.hue = s.orbTint.h;
                s.fill.tint = Roll(0.35f, 0.6f);
            }
            Look = s;
        }

        /// <summary>Pinta o visual inteiro numa cor, mantendo o que é claro e o que é escuro. Null: tons de cinza.</summary>
        public static void PaintAll(float? hue) {
            for (var i = 0; i < TintNames.Length; i++) {
                var t = TintOf(Look, i);
                t.s = hue == null ? 0f : Mathf.Max(t.s, i < 4 || i == 7 ? 0.45f : 0.35f);
                // As cores vizinhas dão vida; todas iguais ficariam chapadas
                if (hue != null) t.h = Mathf.Repeat(hue.Value + (i == 1 ? 0.03f : i == 2 || i == 6 ? 0.07f : i == 4 ? -0.05f : 0f), 1f);
            }
            foreach (var l in new[] { Look.fill, Look.rim }) {
                if (l.tint <= 0f) continue;
                if (hue == null) l.tint = 0f; else l.hue = hue.Value;
            }
            Look.tone = 0f;
        }

        public static readonly (string name, float? hue)[] Paints = { ("Vermelho", 0f), ("Laranja", 0.07f), ("Dourado", 0.12f), ("Verde", 0.38f), ("Ciano", 0.5f), ("Azul", 0.6f), ("Violeta", 0.73f), ("Rosa", 0.9f), ("Cinza", null) };

        /// <summary>Gira o matiz de tudo de uma vez, das cores às luzes coloridas.</summary>
        internal static void Tone(StudioLook s, float to) {
            var by = (to - s.tone) / 360f;
            s.tone = to;
            for (var i = 0; i < TintNames.Length; i++) TintOf(s, i).h = Mathf.Repeat(TintOf(s, i).h + by, 1f);
            foreach (var l in new[] { s.key, s.fill, s.rim }) l.hue = Mathf.Repeat(l.hue + by, 1f);
        }

        /// <summary>Todas as luzes do estúdio juntas, na proporção em que estão.</summary>
        private static void Power(StudioLook s, float to) {
            to = Mathf.Clamp(to, 0.2f, 2f);
            var by = to / Mathf.Max(0.01f, s.power);
            s.power = to;
            s.key.power *= by;
            s.fill.power *= by;
            s.rim.power *= by;
            s.sun *= by;
            s.ambient *= by;
        }

        public static string Describe() => "Estúdio: " + (Look.mix > 0 ? Mixed : Presets[Look.preset].name) + (Look.back != Base.back ? " · " + BackNames[(int)Look.back] + (Look.back == StudioBack.Image ? " " + Skies.Name : "") : "") + (Look.mix == 0 && Changed ? " (ajustado)" : "");

        // Luzes prontas ---------------------------------------------------------------

        public static readonly (string name, string note, Action<StudioLook> set)[] LightSets = {
            ("Três pontos", "Principal, preenchimento e recorte, a base de todo estúdio", s => { s.sun = 0.55f; s.ambient = 0.8f; Lamps(s, 1.9f, 5800, 38, 0.8f, 6500, -50, 2.6f, 7000, 165); }),
            ("Contraluz", "Quase tudo vem de trás e desenha as bordas", s => { s.sun = 0.1f; s.ambient = 0.35f; Lamps(s, 0.25f, 5600, 30, 0f, 6500, -60, 6f, 7500, 178); }),
            ("Neon", "Magenta de um lado e ciano do outro", s => { s.sun = 0.1f; s.ambient = 0.4f; NeonLights(s); }),
            ("Luz suave", "Clara de todos os lados, quase sem sombra", s => { s.sun = 0.6f; s.ambient = 0.95f; Lamps(s, 0.4f, 5800, 35, 0.4f, 6200, -40, 0.8f, 6500, 165); }),
            ("Dramática", "Um lado aceso e o outro no escuro", s => { s.sun = 0.05f; s.ambient = 0.25f; Lamps(s, 3.2f, 4600, 75, 0f, 6500, -60, 2f, 7500, -150); }),
            ("Dourada", "Sol baixo e quente por trás", s => { s.sun = 0.5f; s.ambient = 0.75f; Lamps(s, 1.6f, 3600, 45, 0.4f, 8000, -60, 4.5f, 2500, 170); })
        };

        /// <summary>Mais luzes, para a fita da edição da foto.</summary>
        public static readonly (string name, string note, Action<StudioLook> set)[] MoreLights = {
            ("Borda vermelha", "Quase escuro, com um fio vermelho em volta", s => { s.sun = 0.1f; s.ambient = 0.3f; Lamps(s, 0.7f, 5600, 30, 0f, 6500, -60, 7f, 6500, 175); Paint(s.rim, 0xFF1F2A, 0.95f); }),
            ("Rosa e azul", "Rosa de um lado, azul do outro, macias", s => { s.sun = 0.25f; s.ambient = 0.6f; Lamps(s, 1.8f, 6500, -55, 1.8f, 6500, 55, 2.4f, 6800, 180); Paint(s.key, 0xFF8AC4, 0.55f); Paint(s.fill, 0x86B8FF, 0.6f); }),
            ("Luar", "Azul que vem de cima e de trás", s => { s.sun = 0.08f; s.ambient = 0.42f; Lamps(s, 0.8f, 9500, 40, 0.3f, 9000, -50, 4.2f, 11000, 160); }),
            ("Vela", "Quente, baixa e de um lado só", s => { s.sun = 0.06f; s.ambient = 0.3f; Lamps(s, 2.4f, 3300, 48, 0.2f, 3800, -40, 0.9f, 3000, -165); s.key.height = 0.9f; }),
            ("De baixo", "Luz de história de terror", s => { s.sun = 0f; s.ambient = 0.22f; Lamps(s, 3f, 5200, 8, 0f, 6500, -60, 2.2f, 8000, 175); s.key.height = 0.15f; }),
            ("Duelo", "Vermelho contra azul, um de cada lado", s => { s.sun = 0.05f; s.ambient = 0.28f; Lamps(s, 3.2f, 6500, -80, 3.2f, 6500, 80, 1.8f, 6500, 180); Paint(s.key, 0xFF2A2A, 0.85f); Paint(s.fill, 0x2A6BFF, 0.85f); })
        };

        private static readonly Dictionary<Action<StudioLook>, StudioLook> _lit = new Dictionary<Action<StudioLook>, StudioLook>();

        /// <summary>As luzes de agora são estas, sem ajuste nenhum.</summary>
        internal static bool Lit(Action<StudioLook> set) {
            if (!_lit.TryGetValue(set, out var s)) set(_lit[set] = s = new StudioLook());
            bool Same(LabLight a, LabLight b) => a.on == b.on && a.power == b.power && a.kelvin == b.kelvin && a.around == b.around && a.height == b.height && a.hue == b.hue && a.tint == b.tint;
            return Look.sun == s.sun && Look.ambient == s.ambient && Same(Look.key, s.key) && Same(Look.fill, s.fill) && Same(Look.rim, s.rim);
        }

        /// <summary>O visual é o de quem entra pela primeira vez.</summary>
        internal static bool Fresh => JsonUtility.ToJson(Look) == JsonUtility.ToJson(Make(0));

        /// <summary>Volta ao visual do começo, sem nada para desfazer.</summary>
        internal static void Restart() {
            Look = Make(0);
            Past.Clear();
            Store();
        }

        /// <summary>Muda só as luzes: o fundo e os efeitos ficam.</summary>
        /// <summary>Uma das luzes prontas, pelo nome, num visual.</summary>
        internal static void Light(StudioLook s, string name) {
            s.power = 1f;
            Array.Find(LightSets, l => l.name == name).set?.Invoke(s);
            Array.Find(MoreLights, l => l.name == name).set?.Invoke(s);
        }

        public static void UseLights(int i) {
            Look.power = 1f;
            LightSets[i].set(Look);
        }

        // Fundo -----------------------------------------------------------------------

        public static void SetBack(StudioBack back) {
            if (back == StudioBack.Image && Image == null) { Skies.Use(0); return; }
            if (back == StudioBack.Green && Look.back != StudioBack.Green) Look.a = new Tint(0x00B140);
            else if (back != StudioBack.Green && Look.back == StudioBack.Green) Look.a = new Tint { h = Base.a.h, s = Base.a.s, v = Base.a.v };
            // Sem desenho nenhum ainda: entra o primeiro dos prontos.
            if (back == StudioBack.Art && Look.art == 0) StudioArt.All[0].Set(Look);
            Look.back = back;
            // Vindo da cena sem mudanças não haveria céu para mostrar.
            if (back == StudioBack.Sky && (Lab.Look.mode == LabMode.Scene || Lab.Look.mode == LabMode.Image)) Lab.Look.mode = LabMode.Sky;
        }

        public static void ToggleSpin() => Spinning = !Spinning;

        // Comparar --------------------------------------------------------------------

        internal static bool Has(int slot) => Saved[slot] != null;
        internal static void Save(int slot) {
            Saved[slot] = JsonUtility.ToJson(Look);
            SavedSky[slot] = Skies.Now;
        }
        internal static void Show(int slot) {
            if (!Has(slot)) return;
            Remember();
            Look = JsonUtility.FromJson<StudioLook>(Saved[slot]);
            if (Look.back == StudioBack.Image) Skies.Recall(SavedSky[slot]);
            if (Look.back == StudioBack.Image && Image == null) Look.back = StudioBack.Gradient;
        }
        internal static bool Showing(int slot) => Has(slot) && JsonUtility.ToJson(Look) == Saved[slot];

        // Ajustes ---------------------------------------------------------------------

        private static Knob K(string name, string unit, float min, float max, float step, float scale, Func<StudioLook, float> get, Action<StudioLook, float> set, string tip = null) => new Knob {
            name = name, unit = unit, min = min, max = max, step = step, tip = tip, normal = get(new StudioLook()) * scale,
            get = () => get(Look) * scale, set = v => set(Look, v / scale), home = () => get(Base) * scale
        };

        public static readonly Knob[] BackKnobs = {
            K("Espalhamento", "%", 20f, 150f, 5f, 100f, s => s.spread, (s, v) => s.spread = v, "Quanto do fundo as cores ocupam. Vale no degradê"),
            K("Diagonal", "%", -100f, 100f, 5f, 100f, s => s.slant, (s, v) => s.slant = v, "Inclina o degradê"),
            K("Desfoque do fundo", "%", 0f, 100f, 5f, 100f, s => s.blur, (s, v) => s.blur = v, "Deixa macios os orbes, as partículas e o HDRI. O avatar continua nítido"),
            K("Névoa", "%", 0f, 100f, 5f, 100f, s => s.fog, (s, v) => s.fog = v),
            K("Giro do HDRI", "°", -180f, 180f, 5f, 1f, s => s.imageTurn, (s, v) => s.imageTurn = v, "Vira a imagem em volta do avatar")
        };
        public static readonly Knob[] AirKnobs = {
            K("Orbes", "", 0f, 160f, 1f, 1f, s => s.orbs, (s, v) => s.orbs = v, "Quantidade de luzes desfocadas no ar"),
            K("Tamanho dos orbes", "%", 20f, 300f, 5f, 100f, s => s.orbSize, (s, v) => s.orbSize = v),
            K("Brilho dos orbes", "%", 0f, 100f, 5f, 100f, s => s.orbPower, (s, v) => s.orbPower = v),
            K("Partículas", "", 0f, 400f, 10f, 1f, s => s.dust, (s, v) => s.dust = v, "Pontinhos que flutuam em volta do avatar"),
            K("Força da peça de luz", "%", 0f, 200f, 5f, 100f, s => s.propPower, (s, v) => s.propPower = v, "Neon, cápsula, holofotes, sol, aurora ou estrelas")
        };
        public static readonly Knob[] PictureKnobs = {
            K("Brilho geral", "EV", -2f, 2f, 0.1f, 1f, s => s.bright, (s, v) => s.bright = v, "Clareia ou escurece a imagem inteira"),
            K("Bloom", "%", 0f, 200f, 5f, 100f, s => s.bloom, (s, v) => s.bloom = v, "Brilho em volta do que é muito claro"),
            K("Vinheta", "%", 0f, 100f, 5f, 100f, s => s.vignette, (s, v) => s.vignette = v, "Escurece os cantos"),
            K("Barras de cinema", "%", 0f, 20f, 1f, 100f, s => s.bars, (s, v) => s.bars = v, "Faixas pretas em cima e embaixo, também na foto"),
            K("Reflexo do chão", "%", 0f, 100f, 5f, 100f, s => s.gloss, (s, v) => s.gloss = v, "O fundo refletido no piso")
        };
        public static readonly Knob
            Sun = K("Luz geral", "", 0f, 2f, 0.05f, 1f, s => s.sun, (s, v) => s.sun = v, "Vem de cima e da frente e faz sombra no chão"),
            Ambient = K("Luz ambiente", "%", 0f, 200f, 5f, 100f, s => s.ambient, (s, v) => s.ambient = v, "Vem de todos os lados, com um pouco da cor do fundo"),
            Rain = K("Chuva no estúdio", "%", 0f, 100f, 5f, 100f, s => s.rain, (s, v) => s.rain = v, "Gotas e respingos em volta de quem posa. Debaixo do guarda-chuva não chove"),
            Speed = K("Velocidade", "°/s", -120f, 120f, 5f, 1f, s => s.spin, (s, v) => s.spin = v, "Negativo gira para o outro lado");

        /// <summary>O modo simples: poucas barras que mexem em muita coisa.</summary>
        public static readonly Knob[] EasyKnobs = {
            K("Cor", "°", -180f, 180f, 5f, 1f, s => s.tone, Tone, "Gira a cor de tudo ao mesmo tempo: fundo, efeitos, cenário e luzes coloridas"),
            K("Luz no avatar", "%", 20f, 200f, 5f, 100f, s => s.power, Power, "Todas as luzes juntas"),
            K("Brilho", "%", 0f, 200f, 5f, 100f, s => s.bloom, (s, v) => s.bloom = v, "Brilho em volta do que é muito claro"),
            K("Efeitos no ar", "%", 0f, 100f, 5f, 100f, s => s.dust / 400f, (s, v) => { s.dust = v * 400f; s.orbs = v * 110f; }, "Partículas e luzes desfocadas"),
            K("Clarear a imagem", "EV", -2f, 2f, 0.1f, 1f, s => s.bright, (s, v) => s.bright = v, "Clareia ou escurece a imagem inteira, também na foto")
        };

        public static readonly string[] TintNames = { "Cor 1", "Cor 2", "Cor 3", "Chão", "Orbes", "Partíc.", "Peça", "Cenário" };
        public static readonly string[] TintNotes = { "A de baixo. É a única da cor lisa e da tela verde", "A do meio", "A de cima", "O piso perto do avatar", "Orbes de luz", "Partículas", "Neon, cápsula, holofotes, sol, aurora, estrelas e as luzes do cenário", "Prédios, pedra, folhas, montanhas ou cristais" };
        public static Tint TintOf(StudioLook s, int i) => i == 0 ? s.a : i == 1 ? s.b : i == 2 ? s.c : i == 3 ? s.floor : i == 4 ? s.orbTint : i == 5 ? s.dustTint : i == 6 ? s.propTint : s.sceneTint;
        /// <summary>Matiz, saturação e claridade de cada cor.</summary>
        public static readonly Knob[][] TintKnobs = Array.ConvertAll(new[] { 0, 1, 2, 3, 4, 5, 6, 7 }, i => new[] {
            K("Matiz", "°", 0f, 360f, 5f, 360f, s => TintOf(s, i).h, (s, v) => TintOf(s, i).h = v, TintNotes[i]),
            K("Saturação", "%", 0f, 100f, 5f, 100f, s => TintOf(s, i).s, (s, v) => TintOf(s, i).s = v, "Em 0% a cor vira cinza"),
            K("Claridade", "%", 0f, 100f, 5f, 100f, s => TintOf(s, i).v, (s, v) => TintOf(s, i).v = v)
        });
    }
}
