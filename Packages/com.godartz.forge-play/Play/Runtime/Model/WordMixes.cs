using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>O que o usuário gostou e não quer que a próxima foto troque.</summary>
    [Flags]
    public enum WordLock { None = 0, Colors = 1, Place = 2, Light = 4, Air = 8, Thumb = 16, Pose = 32, Camera = 64 }

    /// <summary>O jeito de uma palavra: as poses, os rostos, os ângulos, as molduras e as luzes que servem para ela.</summary>
    internal sealed class Feel {
        public string poses, faces, shots, thumbs, lights;
        public static readonly Dictionary<char, Feel> All = new Dictionary<char, Feel> {
            ['F'] = new Feel { poses = "Gatinho,Paz e amor,Paz no olho,Coração,Mãos no rosto,Cortesia,Mãos para trás", faces = "Sorriso,Piscadela,Bochechas,Beijo", shots = "De cima,Três quartos,Lente aberta", thumbs = "Fofa,Instantânea", lights = "Luz suave,Três pontos" },
            ['T'] = new Feel { poses = "Com vergonha,Mãos para trás,Mãos no rosto,Abraçando os joelhos", faces = "-,Medo,Bochechas", shots = "De cima,Três quartos,Ao lado do texto", thumbs = "Instantânea,Fofa", lights = "Luz suave" },
            ['P'] = new Feel { poses = "Braços cruzados,Confiante,Queda do herói,Garras,Em guarda,Arma de dedo,Um joelho", faces = "Bravo,Desconfiado,Travessura", shots = "Herói,Gigante,Inclinado", thumbs = "Impacto,Diagonal", lights = "Dramática,Três pontos" },
            ['E'] = new Feel { poses = "Curva,Passarela,Mão na cintura,De costas,Reverência,Mãos na nuca", faces = "-,Sorriso,Desconfiado", shots = "Três quartos,Perfil,Ao lado do texto", thumbs = "Revista,Faixa", lights = "Três pontos,Luz suave" },
            ['A'] = new Feel { poses = "Soco,Chute alto,Salto,Correndo,Voando,Vitória no ar,Em guarda", faces = "Bravo,Risada", shots = "Inclinado,Herói", thumbs = "Diagonal,Impacto,Faixa", lights = "Três pontos,Dramática" },
            ['C'] = new Feel { poses = "Relaxado,Sentado no chão,Pernas cruzadas,De bruços,Deitado de lado,Pensando", faces = "Sorriso,-", shots = "Três quartos,De cima", thumbs = "Instantânea,Revista", lights = "Luz suave,Dourada" },
            ['D'] = new Feel { poses = "Vitória,Rock,Boas-vindas,Vitória no ar,Salto,Paz e amor", faces = "Risada,Sorriso,Cantar", shots = "Inclinado,Lente aberta,Herói", thumbs = "Neon,Cyber,Fofa", lights = "Neon,Três pontos" },
            ['M'] = new Feel { poses = "Silêncio,De costas,Garras,Pensando,Agachado", faces = "Desconfiado,-,Travessura", shots = "Inclinado,Perfil,Herói", thumbs = "Neon,Impacto", lights = "Dramática,Neon" },
            ['R'] = new Feel { poses = "Coração,Mão para você,Mãos no rosto,Deitado de lado,Curva", faces = "Beijo,Sorriso,Piscadela", shots = "Três quartos,De cima", thumbs = "Fofa,Instantânea,Revista", lights = "Luz suave,Dourada" },
            ['B'] = new Feel { poses = "Paz no olho,Arma de dedo,Gatinho,Apontar,Rock", faces = "Língua,Piscadela,Travessura", shots = "Lente aberta,Inclinado,De cima", thumbs = "Fofa,Diagonal,Cyber", lights = "Três pontos,Neon" },
            ['S'] = new Feel { poses = "Abraçando os joelhos,Sentado no chão,De costas,Ajoelhado", faces = "Triste,-", shots = "Perfil,De cima,Três quartos", thumbs = "Revista,Instantânea", lights = "Luz suave,Dramática" },
            ['H'] = new Feel { poses = "Continência,Em guarda,Mão para você,Braços cruzados,Apontar", faces = "-,Desconfiado", shots = "Herói,Ao lado do texto,Três quartos", thumbs = "Cyber,Diagonal", lights = "Neon,Três pontos" }
        };

        public static string Pick(IReadOnlyList<Word> words, Func<Feel, string> from, params string[] recent) {
            var got = Studio.Vote(words.SelectMany(w => w.feels.SelectMany(f => from(All[f]).Split(',').Select(n => (n, 1f / w.feels.Length / from(All[f]).Split(',').Length)))), recent.Select(r => r ?? "-").ToArray());
            return got == "-" ? null : got;
        }
    }

    /// <summary>Uma foto que as palavras fizeram, inteira, para poder voltar a ela.</summary>
    public sealed class WordPhoto {
        public string Title => mix.name;
        internal PhotoMix mix;
        internal string look;
        internal Skies.Mark sky;
        internal string thumb;
        /// <summary>O lugar e a peça de luz, uma letra cada.</summary>
        internal string trace;
        internal WordLock locks;
    }

    public sealed partial class StudioModel {
        public const int WordsKept = 6;
        public static readonly (WordLock part, string name, string note)[] Locks = {
            (WordLock.Colors, "Cores", "As cores do fundo, das peças e das partículas ficam"), (WordLock.Place, "Lugar", "O cenário, o céu e a peça de luz ficam"), (WordLock.Light, "Luz", "As luzes ficam"),
            (WordLock.Air, "Partículas", "Orbes e poeira ficam"), (WordLock.Thumb, "Moldura", "A moldura e os textos ficam"), (WordLock.Pose, "Pose", "A pose e o rosto ficam"), (WordLock.Camera, "Câmera", "O ângulo fica")
        };

        public WordLock Locked { get; private set; }
        public void ToggleLock(WordLock part) => Locked ^= part;

        private readonly List<WordPhoto> _said = new List<WordPhoto>();
        /// <summary>As últimas fotos feitas por palavras, da mais nova para a mais velha.</summary>
        public IReadOnlyList<WordPhoto> Said => _said;
        internal int SaidVersion { get; private set; }

        /// <summary>Faz uma foto com as palavras marcadas. Cada chamada faz outra, e o que está travado fica.</summary>
        public void Generate() {
            var words = Words.Marked;
            if (words.Count == 0) { _walk.Tell("Marque pelo menos uma palavra"); return; }
            if (!Studio.Inside) { _walk.Tell("Entre no estúdio para gerar a foto"); return; }
            var made = Compose(words, Locked, _said, Move);
            if (!Wear(made)) return;
            made.thumb = Thumb.Snapshot();
            _said.Insert(0, made);
            while (_said.Count > WordsKept) {
                var old = _said[_said.Count - 1];
                _said.RemoveAt(_said.Count - 1);
                if (!_pictures.TryGetValue(old.mix, out var t)) continue;
                _pictures.Remove(old.mix);
                t.Release();
                Object.Destroy(t);
            }
            SaidVersion++;
        }

        /// <summary>Monta a foto das palavras, sem pôr nada no estúdio.</summary>
        /// <param name="now">A pose de agora, que fica quando está travada.</param>
        internal static WordPhoto Compose(IReadOnlyList<Word> words, WordLock locked, IReadOnlyList<WordPhoto> said, ModelMove now) {
            string[] Lately(Func<PhotoMix, string> of) => said.Select(p => of(p.mix)).ToArray();
            var pose = Feel.Pick(words, f => f.poses, Lately(m => m.pose));
            var shot = Feel.Pick(words, f => f.shots, Lately(m => m.shot));
            var thumb = Feel.Pick(words, f => f.thumbs, Lately(m => m.thumb));
            var held = (locked & WordLock.Pose) != 0;
            // No chão, voando ou de ponta-cabeça, meio corpo corta a pose.
            var shelf = PoseBook.Shelves.FirstOrDefault(s => s.poses.Any(p => p.name == (held ? now?.name ?? pose : pose) || p == now?.recipe && held)).name;
            var whole = shelf == "No chão" || shelf == "Ação";
            var title = thumb == "Revista" || thumb == "Cyber";
            var flip = Studio.Roll(0f, 1f) < 0.5f;
            var (look, sky, trace) = Studio.Say(words, locked, Feel.Pick(words, f => f.lights), said.Select(p => p.trace).ToList(), shelf == "No chão" || CameraShot.Named(shot).pitch > 25f);
            return new WordPhoto {
                look = look, sky = sky, trace = trace, locks = locked,
                mix = new PhotoMix {
                    said = true, name = Words.Title, note = "Feita por palavras", pose = pose, flip = flip, face = Feel.Pick(words, f => f.faces, Lately(m => m.face)), shot = shot, thumb = thumb,
                    frame = whole ? PhotoFrame.Body : (PhotoFrame?)null, closer = whole ? 1.22f : 1.24f, lift = title ? 0.11f : whole ? -0.03f : 0.02f,
                    // Pose espelhada, câmera espelhada: a mão que ficaria na frente do rosto continua do outro lado.
                    turn = Studio.Roll(-7f, 7f) - (flip && !held ? CameraShot.Named(shot).orbit * 2f : 0f)
                }
            };
        }

        /// <summary>Escolhe duas ou três palavras por você e faz a foto.</summary>
        public void Surprise() {
            var list = new List<Word>();
            for (var n = Studio.Roll(0f, 1f) < 0.6f ? 2 : 3; list.Count < n;) {
                var w = Words.Every[(int)Studio.Roll(0f, Words.Every.Length - 0.01f)];
                if (!list.Contains(w)) list.Add(w);
            }
            Words.Mark(list);
            Generate();
        }

        /// <summary>Volta a uma das últimas, com a moldura que ela tinha.</summary>
        public void Again(WordPhoto p) => Wear(p);

        private bool Wear(WordPhoto p) {
            var again = p.thumb != null;
            // Ao rever uma foto antiga ela volta inteira. As travas valem para as novas.
            var parts = MixPart.All;
            if (!again) {
                if ((p.locks & WordLock.Pose) != 0) parts &= ~(MixPart.Pose | MixPart.Face);
                if ((p.locks & WordLock.Camera) != 0) parts &= ~MixPart.Camera;
                if ((p.locks & WordLock.Thumb) != 0) parts &= ~MixPart.Thumb;
                if ((parts & MixPart.Pose) == 0 && Move != null) p.mix.pose = Move.recipe?.name ?? p.mix.pose;
            }
            return Build(p.mix, parts, () => { Studio.Wear(p.look, p.sky); Studio.Spinning = false; }, () => { if (again) Thumb.Recall(p.thumb); else Thumb.Use(Frame(p.mix.thumb), true); });
        }

        private static Color Deep(Color c) {
            Color.RGBToHSV(c, out var h, out var s, out _);
            return Color.HSVToRGB(h, s < 0.05f ? 0f : Mathf.Max(s, 0.75f), 0.4f);
        }

        /// <summary>A moldura do modelo com as cores do visual. Branco, preto e cinza ficam: são o que se lê.</summary>
        internal static List<ThumbPiece> Frame(string name, StudioLook look = null) {
            var all = ThumbModels.All.First(t => t.name == name).build();
            look ??= Studio.Look;
            var hues = new List<float>();
            Color Dye(Color c) {
                Color.RGBToHSV(c, out var h, out var s, out var v);
                if (s < 0.25f || v < 0.2f) return c;
                var at = hues.FindIndex(k => Mathf.Abs(Mathf.DeltaAngle(k * 360f, h * 360f)) < 25f);
                if (at < 0) { at = hues.Count; hues.Add(h); }
                var to = at % 2 == 0 ? look.propTint : look.orbTint;
                var gray = to.s < 0.12f;
                return Color.HSVToRGB(to.h, gray ? to.s : Mathf.Max(to.s, s * 0.75f), gray ? 0.95f : v);
            }
            foreach (var p in all) {
                p.a = Dye(p.a);
                p.b = Dye(p.b);
                p.rim = Dye(p.rim);
                // Letra clara em cima de cor clara não se lê.
                if (p.kind == ThumbKind.Badge && Mathf.Abs(p.a.grayscale - p.b.grayscale) < 0.35f) { if (p.a.grayscale < p.b.grayscale) p.a = Deep(p.a); else p.b = Deep(p.b); }
                if (p.kind == ThumbKind.Text && p.edge > 0f && Mathf.Abs(p.a.grayscale - p.rim.grayscale) < 0.35f) p.rim = Deep(p.rim);
            }
            return all;
        }
    }
}
