using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>O que "Gerar outro" pode trocar sem sair do tema: nomes separados por vírgula. Vazio: fica o do preset.</summary>
    internal sealed class MixTheme {
        public string poses, shots, lights, faces, thumbs, forms, colors;
    }

    /// <summary>As fotos prontas românticas, de filme e com selo, e o que muda em cada uma ao gerar outra.</summary>
    public sealed partial class PhotoMix {
        internal MixTheme theme;
        /// <summary>O preset de onde esta variação saiu, ou null.</summary>
        internal PhotoMix root;
        /// <summary>O que o visual do estúdio ganha: chuva, explosão, móveis.</summary>
        internal Action<StudioLook> dress;
        /// <summary>O selo de quem segura; cada cópia fica com outro desenho.</summary>
        internal SealLook seal;
        internal int sealTurn;
        internal string sealColors;
        /// <summary>O quanto a câmera pode subir ao procurar outro ângulo: de cima, o fundo da cena some.</summary>
        internal float high = 46f;

        private static readonly MixTheme[] Themes = {
            new MixTheme(),
            new MixTheme { lights = "Luz suave,Dourada,Rosa e azul,Três pontos", faces = "Sorriso,-", thumbs = "Fofa,Instantânea,Revista" },
            new MixTheme { lights = "Dramática,Contraluz,Três pontos", faces = "Bravo,Desconfiado,-", thumbs = "Impacto,Diagonal,Faixa,Cyber" },
            new MixTheme { lights = "Três pontos,Luz suave,Rosa e azul", faces = "Sorriso,Piscadela,-", thumbs = "Impacto,Diagonal,Neon", colors = "0,1,2,3,4,5,7" },
            // No 3D interativo a moldura é a ideia da foto: não troca.
            new MixTheme { lights = "Três pontos,Luz suave,Rosa e azul", faces = "Sorriso,Piscadela,-" }
        };

        /// <summary>Molduras do mesmo clima, para os presets sem lista própria.</summary>
        private static readonly string[] Kin = { "Impacto,Diagonal", "Cyber,Neon", "Fofa,Instantânea", "Revista,Faixa" };

        internal int Group => Array.FindIndex(Groups, g => Array.IndexOf(g.mixes, root ?? this) >= 0);

        /// <summary>Outra foto do mesmo tema. As escolhas da última não se repetem quando há outras.</summary>
        internal PhotoMix Another(PhotoMix last) {
            var m = (PhotoMix)MemberwiseClone();
            m.root = this;
            var g = Mathf.Max(0, Group);
            string Pick(Func<MixTheme, string> of, string own, string was) {
                var list = ((theme != null ? of(theme) : null) ?? of(Themes[g]))?.Split(',').ToList();
                if (list == null) return own;
                if (!list.Contains(own ?? "-")) list.Add(own ?? "-");
                if (list.Count > 1) list.Remove(was ?? "-");
                var got = list[Mathf.Min(list.Count - 1, (int)Studio.Roll(0f, list.Count))];
                return got == "-" ? null : got;
            }
            last ??= this;
            var who = Pick(t => t.poses, team ?? pose, last.team ?? last.pose);
            if (team != null) m.team = who; else m.pose = who;
            m.shot = Pick(t => t.shots, shot, last.shot);
            m.light = Pick(t => t.lights, light, last.light);
            m.face = Pick(t => t.faces, face, last.face);
            m.thumb = Pick(t => t.thumbs ?? Array.Find(Kin, k => k.Contains(thumb)), thumb, last.thumb) ?? thumb;
            // Os ajustes finos são do ângulo do preset; noutro, quem acerta é a procura.
            if (m.shot != shot) (m.closer, m.lift, m.turn) = (1.12f, 0f, team == null ? 0f : CameraShot.Named(shot).orbit + turn - CameraShot.Named(m.shot).orbit);
            if (seal != null) {
                m.sealTurn = last.sealTurn + 1;
                m.sealColors = theme?.colors ?? Themes[g].colors ?? "0";
                var form = int.Parse(Pick(t => t.forms, seal.form.ToString(), last.seal.form.ToString()));
                m.seal = seal.With(l => { l.form = form; l.size = seal.size * Studio.Roll(0.92f, 1.08f); });
            }
            return m;
        }

        // Cenas ---------------------------------------------------------------------------------

        /// <summary>O fundo desta cena gira para ficar atrás de quem é fotografado.</summary>
        private static void Turned(StudioLook s) => (s.said, s.face) = ("cena", StudioLook.Free);

        private static Action<StudioLook> Boom(float power, int tint = 0xFF7A1E) => s => {
            Turned(s);
            (s.prop, s.scene, s.burst) = (StudioProp.None, StudioScene.None, power);
            Studio.Colors(s, 0x3A170A, 0x1C0B08, 0x070405, 0x20130E);
            Studio.Air(s, 14, 0.5f, 0.6f, 0xFFB060, 260, 0xFFA040);
            s.propTint.Rgb = new Color32((byte)(tint >> 16), (byte)(tint >> 8), (byte)tint, 255);
            (s.gloss, s.bloom, s.vignette, s.fog) = (0.7f, 0.75f, 0.4f, 0.05f);
            Studio.Paint(s.rim, tint, 0.7f);
            s.rim.power = 8f;
        };

        private static Action<StudioLook> Rain(float much, float bars = 0f) => s => {
            Turned(s);
            (s.rain, s.gloss, s.bars) = (much, 0.95f, bars);
            s.dust *= 0.3f;
        };

        /// <summary>Noite azul e molhada, com luz só por trás.</summary>
        private static void Night(StudioLook s) {
            Turned(s);
            Studio.Colors(s, 0x1C3350, 0x0E1B30, 0x050912, 0x0E1722);
            Studio.Air(s, 26, 0.9f, 0.5f, 0x8FC6FF, 0, 0xFFFFFF);
            (s.rain, s.gloss, s.fog, s.bloom, s.vignette) = (0.9f, 0.95f, 0.12f, 0.6f, 0.45f);
            s.propTint.Rgb = new Color(0.62f, 0.82f, 1f);
        }

        private static Action<StudioLook> Roof(float rain) => s => {
            Turned(s);
            (s.extra, s.rain, s.gloss) = (StudioExtra.Roof, rain, rain > 0f ? 0.8f : 0.3f);
            s.prop = StudioProp.None;
            s.ambient = Mathf.Max(s.ambient, 0.6f);
        };

        private static void Room(StudioLook s) {
            (s.extra, s.prop, s.scene) = (StudioExtra.Table, StudioProp.None, StudioScene.None);
            Studio.Colors(s, 0x1B211F, 0x101413, 0x050606, 0x1A1E1D);
            Studio.Air(s, 0, 1f, 0.5f, 0xFFFFFF, 120, 0xFFE9C0);
            s.propTint.Rgb = new Color(1f, 0.86f, 0.6f);
            (s.gloss, s.fog, s.bloom, s.vignette, s.sun, s.ambient) = (0.35f, 0.12f, 0.5f, 0.55f, 0.12f, 0.4f);
            Studio.Lamps(s, 3f, 4300, 12, 0.4f, 7500, -70, 2.6f, 6500, 165);
            s.key.height = 2.2f;
        }

        private static readonly PhotoMix[] Loves = {
            new PhotoMix { name = "Mãos dadas", note = "Dupla de mãos dadas, em rosa", team = "De mãos dadas", face = "Sorriso", shot = "Três quartos", look = "Pastel sonhador", thumb = "Fofa", frame = PhotoFrame.Body, turn = -34f, closer = 1.1f, theme = new MixTheme { poses = "De mãos dadas,Coração a duas" } },
            new PhotoMix { name = "Abraço apertado", note = "Um abraço de frente entre luzinhas da floresta", team = "Abraço", shot = "Três quartos", look = "Floresta encantada", light = "Luz suave", thumb = "Instantânea", turn = -26f, closer = 1.15f, high = 18f },
            new PhotoMix { name = "Testa com testa", note = "De perto, sob as estrelas", team = "Testa com testa", face = "Sorriso", shot = "Três quartos", look = "Galáxia", light = "Rosa e azul", thumb = "Revista", turn = -38f, closer = 1.2f, lift = 0.17f, high = 18f },
            new PhotoMix { name = "Primeira dança", note = "Dança a dois na luz do palco", team = "Dança a dois", face = "Sorriso", shot = "Três quartos", look = "Palco escuro", light = "Dourada", thumb = "Faixa", frame = PhotoFrame.Body, turn = -4f, closer = 1.12f, theme = new MixTheme { poses = "Dança a dois,Rodopio", lights = "Dourada,Rosa e azul,Três pontos", thumbs = "Faixa,Instantânea,Revista" } },
            new PhotoMix { name = "Giro no salão", note = "Um rodopio entre as colunas douradas", team = "Rodopio", face = "Sorriso", shot = "Três quartos", look = "Templo dourado", light = "Dourada", thumb = "Instantânea", frame = PhotoFrame.Body, turn = -34f, closer = 1.1f },
            new PhotoMix { name = "Pedido de namoro", note = "De joelho, com uma flor, ao pôr do sol", team = "Pedido", face = "Sorriso", shot = "Três quartos", look = "Pôr do sol", light = "Dourada", thumb = "Fofa", frame = PhotoFrame.Body, turn = -38f, closer = 1.1f, high = 16f, theme = new MixTheme { lights = "Dourada,Luz suave,Três pontos" } },
            new PhotoMix { name = "Chuva a duas", note = "Um guarda-chuva só, na cidade molhada", team = "Um guarda-chuva só", face = "Sorriso", shot = "Três quartos", look = "Cidade à noite", light = "Rosa e azul", thumb = "Instantânea", frame = PhotoFrame.Body, turn = -26f, closer = 1.1f, high = 6f, dress = Rain(0.85f), theme = new MixTheme { lights = "Rosa e azul,Três pontos,Neon", thumbs = "Instantânea,Faixa,Fofa" } },
            new PhotoMix { name = "Fim de tarde juntas", note = "Sentadas, a cabeça no ombro, vendo o sol", team = "Juntinhas", shot = "Três quartos", look = "Pôr do sol", light = "Dourada", thumb = "Faixa", frame = PhotoFrame.Body, turn = -24f, closer = 1.1f, high = 20f, theme = new MixTheme { lights = "Dourada,Luz suave" } },
            new PhotoMix { name = "Passeio na neve", note = "De mãos dadas no vale branco", team = "De mãos dadas", face = "Sorriso", shot = "Herói", look = "Montanhas nevadas", light = "Luz suave", thumb = "Instantânea", frame = PhotoFrame.Body, turn = -14f, closer = 1.1f, high = 24f, theme = new MixTheme { poses = "De mãos dadas,Melhores amigas,Abraço" } },
            new PhotoMix { name = "Céu de nós duas", note = "Juntinhas embaixo da aurora", team = "Juntinhas", face = "Sorriso", shot = "Três quartos", look = "Aurora", thumb = "Neon", frame = PhotoFrame.Body, turn = -52f, closer = 1.15f, high = 14f, theme = new MixTheme { lights = "Luar,Rosa e azul,Três pontos", thumbs = "Neon,Faixa,Instantânea" } },
            new PhotoMix { name = "Uma flor para você", note = "Sozinha, com uma flor para quem vê", pose = "Flor na mão", face = "Sorriso", shot = "Três quartos", look = "Pastel sonhador", light = "Luz suave", thumb = "Fofa", turn = -24f, closer = 1.15f, theme = new MixTheme { faces = "Sorriso,Piscadela,Beijo" } },
            new PhotoMix { name = "Sozinha na chuva", note = "Guarda-chuva e gotas numa noite azul", pose = "Guarda-chuva", shot = "Três quartos", look = "Cápsula de luz", light = "Luar", thumb = "Faixa", turn = -20f, closer = 1.12f, high = 6f, dress = s => { Night(s); s.prop = StudioProp.None; }, theme = new MixTheme { lights = "Luar,Rosa e azul,Três pontos", faces = "-,Triste,Sorriso", thumbs = "Faixa,Instantânea,Fofa" } }
        };

        private static readonly PhotoMix[] Films = {
            new PhotoMix { name = "Sem olhar para trás", note = "Andando para a câmera, com a explosão atrás", pose = "Caminhada", face = "Desconfiado", shot = "Herói", look = "Palco escuro", light = "Três pontos", thumb = "Impacto", turn = -16f, closer = 1.1f, high = 8f, follow = 0.25f, dress = Boom(1f), theme = new MixTheme { lights = "Três pontos,Dramática", faces = "Desconfiado,-,Bravo" } },
            new PhotoMix { name = "Saída em dupla", note = "As duas andando, e tudo explode atrás", team = "Saída em dupla", face = "Desconfiado", shot = "Herói", look = "Palco escuro", light = "Três pontos", thumb = "Diagonal", turn = -22f, closer = 1.1f, high = 8f, dress = Boom(1.05f, 0xFF5A1E), theme = new MixTheme { lights = "Três pontos,Dramática" } },
            new PhotoMix { name = "Pouso na tempestade", note = "Queda do herói na chuva", pose = "Queda do herói", face = "Bravo", shot = "Herói", look = "Cápsula de luz", light = "Luar", thumb = "Impacto", closer = 1.2f, high = 20f, dress = s => { Night(s); s.propPower = 0.5f; }, theme = new MixTheme { lights = "Luar,Três pontos,Borda vermelha", faces = "Bravo,Desconfiado" } },
            new PhotoMix { name = "Duelo ao amanhecer", note = "Uma mira na outra, com o sol no meio", team = "Frente a frente", face = "Desconfiado", shot = "Três quartos", look = "Pôr do sol", light = "Dourada", thumb = "Faixa", frame = PhotoFrame.Body, turn = -38f, closer = 1.18f, high = 10f, dress = s => { Turned(s); s.bars = 0.06f; }, theme = new MixTheme { poses = "Frente a frente,Duelo", lights = "Dourada,Dramática" } },
            new PhotoMix { name = "Duelo na chuva", note = "Vermelho contra azul, com as gotas no meio", team = "Duelo", face = "Bravo", shot = "Três quartos", look = "Palco escuro", light = "Duelo", thumb = "Impacto", frame = PhotoFrame.Body, turn = -34f, closer = 1.05f, high = 14f, dress = Rain(1f), theme = new MixTheme { poses = "Duelo,Frente a frente", lights = "Duelo", faces = "Bravo,Desconfiado" } },
            new PhotoMix { name = "Equipe em linha", note = "As três andando lado a lado na cidade", team = "Equipe em linha", face = "Desconfiado", shot = "Herói", look = "Cidade à noite", light = "Três pontos", thumb = "Impacto", turn = -6f, closer = 1.1f, high = 8f, dress = Turned, theme = new MixTheme { lights = "Três pontos,Neon,Dramática" } },
            new PhotoMix { name = "Contraluz na chuva", note = "Só a silhueta e as gotas acesas por trás", pose = "Confiante", shot = "Herói", look = "Palco escuro", light = "Contraluz", thumb = "Faixa", turn = -14f, closer = 1.1f, high = 10f, dress = s => { Night(s); s.propPower = 0.9f; s.rain = 1f; s.sun = 0.14f; s.ambient = 0.45f; }, theme = new MixTheme { poses = "Confiante,Braços cruzados,Caminhada", lights = "Contraluz,Borda vermelha", thumbs = "Faixa,Impacto,Diagonal" } },
            new PhotoMix { name = "Interrogatório", note = "Uma pergunta, a outra não conta nada", team = "Interrogatório", face = "Desconfiado", shot = "Três quartos", look = "Palco escuro", thumb = "Diagonal", frame = PhotoFrame.Body, turn = -44f, closer = 1.18f, lift = 0.05f, high = 10f, dress = Room, theme = new MixTheme { lights = "-", thumbs = "Diagonal,Impacto", faces = "Desconfiado,Bravo" } },
            new PhotoMix { name = "Suspeita", note = "Sozinha à mesa, embaixo da lâmpada", pose = "Sentado à mesa", face = "Piscadela", shot = "Três quartos", look = "Palco escuro", thumb = "Diagonal", frame = PhotoFrame.Body, turn = -14f, closer = 1.2f, lift = 0.06f, high = 10f, dress = Room, theme = new MixTheme { lights = "-", thumbs = "Diagonal,Impacto", faces = "Piscadela,Desconfiado,Sorriso,-" } },
            new PhotoMix { name = "Telhado à noite", note = "No alto, com os prédios lá embaixo", pose = "Braços cruzados", face = "Desconfiado", shot = "Herói", look = "Cidade à noite", light = "Luar", thumb = "Diagonal", turn = -10f, closer = 1.12f, high = 8f, dress = Roof(0f), theme = new MixTheme { poses = "Braços cruzados,Confiante,Um joelho,Caminhada", lights = "Luar,Neon,Borda vermelha" } },
            new PhotoMix { name = "Golpe final", note = "O soco e a explosão no mesmo instante", pose = "Soco", face = "Bravo", shot = "Inclinado", look = "Rubi", light = "Três pontos", thumb = "Diagonal", frame = PhotoFrame.Body, turn = 6f, closer = 1.05f, high = 8f, dress = Boom(0.9f, 0xFF2E1E), theme = new MixTheme { poses = "Soco,Chute alto,Em guarda", lights = "Três pontos,Dramática", faces = "Bravo" } },
            new PhotoMix { name = "Costas protegidas", note = "Dupla em guarda no telhado, na chuva", team = "Agentes", face = "Desconfiado", shot = "Herói", look = "Cidade à noite", light = "Neon", thumb = "Cyber", turn = -20f, closer = 1.18f, lift = 0.09f, high = 8f, dress = Roof(0.8f), theme = new MixTheme { poses = "Agentes,Costas com costas", lights = "Neon,Luar,Borda vermelha" } },
            new PhotoMix { name = "Perseguição", note = "Correndo pela cidade, com barras de cinema", pose = "Correndo", face = "Bravo", shot = "Inclinado", look = "Cidade à noite", light = "Neon", thumb = "Diagonal", frame = PhotoFrame.Body, turn = 32f, closer = 0.95f, high = 12f, dress = Rain(0.5f, 0.07f), theme = new MixTheme { lights = "Neon,Três pontos,Luar", faces = "Bravo,Medo" } }
        };

        private static SealLook Held(int form, int color, float size = 1f) => new SealLook { form = form, color = color, size = size };

        private static readonly PhotoMix[] Seals = {
            new PhotoMix { name = "Apresentação", note = "O nome do avatar na placa, em fundo de revista", pose = "Segurar o selo", face = "Sorriso", shot = "Três quartos", look = "Editorial claro", thumb = "Revista", turn = -28f, closer = 1.2f, lift = 0.17f, seal = Held(0, 0), theme = new MixTheme { poses = "Segurar o selo,Mostrar o selo", forms = "0,3", thumbs = "Revista,Diagonal" } },
            new PhotoMix { name = "Carta na mão", note = "Uma carta com o seu nome, em vermelho", pose = "Mostrar o selo", face = "Piscadela", shot = "Três quartos", look = "Rubi", thumb = "Diagonal", turn = -24f, closer = 1.2f, seal = Held(1, 1, 1.25f), theme = new MixTheme { poses = "Mostrar o selo,Equilibrar no dedo", colors = "0,1,2,7" } },
            new PhotoMix { name = "Letreiro no alto", note = "O nome aceso acima da cabeça", pose = "Selo no alto", face = "Sorriso", shot = "Herói", look = "Neon", light = "Neon", thumb = "Neon", turn = -14f, closer = 1.12f, seal = Held(3, 1), theme = new MixTheme { lights = "Neon,Rosa e azul", colors = "1,3,4,5" } },
            new PhotoMix { name = "Encostada no letreiro", note = "O letreiro no chão e a cidade atrás", pose = "Encostar no selo", face = "Desconfiado", shot = "Três quartos", look = "Cidade à noite", light = "Neon", thumb = "Cyber", frame = PhotoFrame.Body, turn = -20f, closer = 1.2f, lift = 0.09f, seal = Held(3, 1), theme = new MixTheme { poses = "Encostar no selo,Apoiar no selo", lights = "Neon,Três pontos", colors = "0,1,4,5" } },
            new PhotoMix { name = "Olha isto", note = "Apontando para a bolha, em rosa", pose = "Apontar para o selo", face = "Sorriso", shot = "Três quartos", look = "Pastel sonhador", thumb = "Fofa", turn = -28f, closer = 1.18f, seal = Held(2, 3), theme = new MixTheme { forms = "2,0", colors = "2,3,4,5", thumbs = "Fofa,Instantânea" } },
            new PhotoMix { name = "Na ponta do dedo", note = "Equilíbrio entre as estrelas", pose = "Equilibrar no dedo", face = "Sorriso", shot = "Herói", look = "Galáxia", thumb = "Neon", turn = -14f, closer = 1.12f, seal = Held(1, 4), theme = new MixTheme { forms = "1,2,0" } },
            new PhotoMix { name = "Sorte no ar", note = "A carta voando na luz do palco", pose = "Jogar para o alto", face = "Sorriso", shot = "Três quartos", look = "Palco escuro", light = "Três pontos", thumb = "Impacto", frame = PhotoFrame.Body, turn = -66f, closer = 1.1f, seal = Held(1, 7, 1.2f), theme = new MixTheme { colors = "0,1,2,7", thumbs = "Impacto,Diagonal,Faixa" } },
            new PhotoMix { name = "Dona do palco", note = "Apoiada na placa, na luz azul", pose = "Apoiar no selo", face = "Sorriso", shot = "Três quartos", look = "Cápsula de luz", thumb = "Diagonal", frame = PhotoFrame.Body, turn = -20f, closer = 1.1f, seal = Held(0, 5, 1.2f), theme = new MixTheme { poses = "Apoiar no selo,Encostar no selo", forms = "0,3" } },
            new PhotoMix { name = "Apresentação em dupla", note = "Abraçadas, com um selo só", team = "Segurar juntas", face = "Sorriso", shot = "Três quartos", look = "Pastel sonhador", light = "Luz suave", thumb = "Fofa", turn = -34f, closer = 1.2f, lift = -0.12f, seal = Held(0, 3), theme = new MixTheme { poses = "Segurar juntas,Apoiar no ombro", colors = "0,2,3,4", thumbs = "Fofa,Instantânea" } },
            new PhotoMix { name = "Baralho em dupla", note = "De costas uma para a outra, cada uma com a sua carta", team = "Costas e selos", face = "Desconfiado", shot = "Herói", look = "Rubi", light = "Três pontos", thumb = "Impacto", turn = -22f, closer = 1.1f, seal = Held(1, 1, 1.2f), theme = new MixTheme { colors = "0,1,2,7", faces = "Desconfiado,Piscadela,-", thumbs = "Impacto,Diagonal" } },
            new PhotoMix { name = "Presente", note = "Uma entrega o selo para a outra", team = "Passar o selo", face = "Sorriso", shot = "Três quartos", look = "Floresta encantada", light = "Luz suave", thumb = "Instantânea", turn = -38f, closer = 1.12f, seal = Held(2, 3), theme = new MixTheme { poses = "Passar o selo,Olhos nos olhos", forms = "2,1", colors = "0,3,4,7", thumbs = "Instantânea,Fofa" } },
            new PhotoMix { name = "Trio do letreiro", note = "As três segurando um letreiro só", team = "As três seguram", face = "Sorriso", shot = "Três quartos", look = "Mundo retrô", thumb = "Diagonal", turn = -38f, closer = 1.2f, lift = -0.1f, seal = Held(3, 1), theme = new MixTheme { colors = "0,1,3,4", lights = "Três pontos,Rosa e azul,Neon" } },
            new PhotoMix { name = "Cartas na mão", note = "Trio, cada uma com a sua carta", team = "Um selo cada", face = "Sorriso", shot = "Herói", look = "Gruta de cristal", light = "Três pontos", thumb = "Impacto", turn = -26f, closer = 1.12f, lift = -0.05f, seal = Held(1, 1, 1.2f), theme = new MixTheme { forms = "1,2", colors = "0,1,3,4,5,7", thumbs = "Impacto,Neon" } }
        };

        private static (string name, string note, PhotoMix[] mixes)[] _groups;
        private static PhotoMix[] _all;
        // No primeiro uso: a lista das clássicas está em outro arquivo desta classe.
        public static (string name, string note, PhotoMix[] mixes)[] Groups => _groups ??= new[] {
            ("Clássicas", "As 18 primeiras, de uma, duas e três", Classics), ("Românticas", "Abraço, dança, pedido, chuva e pôr do sol", Loves),
            ("Ação", "Com jeito de filme: explosão, duelo, telhado e interrogatório", Films), ("Com selo", "O selo do avatar na mão: placa, carta, bolha e letreiro", Seals),
            ("3D interativo", "O corpo passa por cima do 2D: sai da borda, segura a moldura e senta no nome", Pops)
        };
        public static PhotoMix[] All => _all ??= Groups.SelectMany(g => g.mixes).ToArray();
    }

    public sealed partial class StudioModel {
        /// <summary>A última variação do preset em uso, ou null.</summary>
        private PhotoMix _rolled;
        /// <summary>Quem está recebendo o selo de um preset agora.</summary>
        private PhotoMix _deal;

        /// <summary>Outra foto do mesmo preset: pose, ângulo, luz, cores e moldura mudam, e o tema fica. Desfazer volta à anterior.</summary>
        public void Reroll() {
            if (!Studio.Inside) { _walk.Tell("Entre no estúdio para gerar a foto"); return; }
            if (Mix == null || !Present) { _walk.Tell("Escolha uma foto pronta primeiro"); return; }
            if (Mix.said) { Generate(); return; }
            Edit.Mark(EditPart.Mix);
            var next = Mix.Another(_rolled);
            if (Use(next, true)) _rolled = next;
        }

        /// <summary>Veste o estúdio com o visual do preset. Variando, as cores e as luzes andam um pouco sem sair do tema.</summary>
        private static void Dress(PhotoMix m, bool vary) {
            Studio.Use(m.Look);
            Dress(Studio.Look, m, vary);
            Studio.Spinning = false;
        }

        /// <summary>A luz e os efeitos do preset por cima de um visual já posto.</summary>
        internal static void Dress(StudioLook s, PhotoMix m, bool vary) {
            if (m.light != null) Studio.Light(s, m.light);
            m.dress?.Invoke(s);
            if (vary) {
                float R(float by) => Studio.Roll(-by, by);
                // A explosão e o sol não podem ficar verdes.
                Studio.Tone(s, s.tone + R(s.burst > 0f || s.prop == StudioProp.Sun ? 9f : 20f));
                s.key.around += R(16f);
                s.fill.around += R(14f);
                s.rim.around += R(18f);
                s.key.power *= 1f + R(0.12f);
                s.rim.power *= 1f + R(0.2f);
                s.orbs *= 1f + R(0.4f);
                s.dust *= 1f + R(0.4f);
                if (s.scene == StudioScene.None) s.slant += R(0.3f);
                s.burst *= 1f + R(0.12f);
                s.rain *= Studio.Roll(0.75f, 1f);
            }
        }

        /// <summary>O selo que o preset dá a cada cópia: a primeira fica com o nome do avatar.</summary>
        private static SealLook Dealt(PhotoMix m, int number, List<string> has) {
            var colors = (m.sealColors ?? m.seal.color.ToString()).Split(',');
            // O nome aparece mais do que os outros: é ele que apresenta.
            var at = number - 1 + (m.sealTurn % 2 == 0 ? 0 : m.sealTurn);
            var paint = m.root == null ? new[] { m.seal.color, 2, 0, 4 }[(number - 1) % 4] : int.Parse(colors[(m.sealTurn + number - 1) % colors.Length]);
            return m.seal.With(l => { l.id = has[at % has.Count]; l.color = paint; });
        }

        /// <summary>O estúdio inteiro com o preset em uso, para desfazer uma foto gerada.</summary>
        internal Action KeepMix() {
            var (was, mix, before, rolled, point) = (new Before(this), Mix, _before, _rolled, _base);
            return () => {
                was.Restore(this);
                (Mix, _before, _rolled, _base) = (mix, before, rolled, point);
                Changed();
            };
        }
    }
}
