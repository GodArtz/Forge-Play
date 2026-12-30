using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// As peças presas num rosto. O que fica guardado é o lugar delas nele; o lugar na foto é refeito a cada foto,
    /// e por isso elas acompanham a pose, a câmera e o avatar, sem contar como uma edição.
    /// </summary>
    public static partial class Thumb {
        /// <summary>Uma peça de tamanho 1 tem o tamanho dela quando os olhos estão a esta distância na foto.</summary>
        internal const float FaceUnit = 100f;
        private static FaceSpot[] _faces = Array.Empty<FaceSpot>();
        private static int _clung;
        /// <summary>Muda com qualquer peça que se move, também as que andam sozinhas com o rosto.</summary>
        internal static int Sight => Version + _clung;
        /// <summary>Quem está escolhido na foto, a partir de 1: é nele que um adesivo novo prende.</summary>
        internal static int Person { get; set; } = 1;

        public static bool Stuck(ThumbPiece p) => p != null && p.face > 0;
        internal static bool OneInk => _selected != null && Chosen.All(p => p.kind == ThumbKind.Text || p.kind == ThumbKind.Picture);
        /// <summary>Alguma peça à vista precisa saber onde o rosto está.</summary>
        internal static bool Clings => On && Pieces.Any(p => p.face > 0);
        /// <summary>Tamanho e giro como as barras os mostram: numa peça presa, os do rosto.</summary>
        internal static float Scaled(ThumbPiece p) => p.face > 0 ? p.stick.size : p.size;
        internal static float Turned(ThumbPiece p) => p.face > 0 ? p.stick.turn : p.turn;
        private static float Widened(ThumbPiece p) => p.face > 0 ? p.stick.wide : p.wide;
        private static float Raised(ThumbPiece p) => p.face > 0 ? p.stick.tall : p.tall;

        /// <summary>Procura os rostos agora mesmo, na foto como ela está.</summary>
        internal static Func<FaceSpot[]> Ask;

        private static FaceSpot FaceOf(int n) => n > 0 && n <= _faces.Length ? _faces[n - 1] : null;

        /// <summary>Leva cada peça presa para onde o rosto dela está nesta foto.</summary>
        /// <param name="faces">Um por pessoa; null para quem não aparece.</param>
        internal static void Cling(FaceSpot[] faces) {
            _faces = faces ?? Array.Empty<FaceSpot>();
            var moved = false;
            foreach (var p in Pieces) if (p.face > 0) moved |= Give(p, FaceOf(p.face));
            if (moved) _clung++;
        }

        private static bool Give(ThumbPiece p, FaceSpot face) {
            if (face == null || !face.Show(p.stick, out var s)) {
                if (p.away >= 1f) return false;
                p.away = 1f;
                return true;
            }
            var letters = Worded(p);
            float size = p.stick.size * s.size / FaceUnit, turn = p.stick.turn + s.turn, wide = letters ? p.stick.wide : p.stick.wide * s.wide, tall = letters ? p.stick.tall : p.stick.tall * s.tall;
            var again = Mathf.Abs(size - p.size) > size * 0.008f || Mathf.Abs(wide - p.wide) > 0.008f || Mathf.Abs(tall - p.tall) > 0.008f;
            // Quem respira mexe menos que isto: a imagem pronta continua servindo.
            if (!again && Mathf.Abs(p.x - s.at.x) < 0.4f && Mathf.Abs(p.y - s.at.y) < 0.4f && Mathf.Abs(Mathf.DeltaAngle(turn, p.turn)) < 0.15f && Mathf.Abs(p.away - s.away) < 0.01f) return false;
            (p.x, p.y, p.turn, p.away) = (s.at.x, s.at.y, Mathf.Repeat(turn + 180f, 360f) - 180f, s.away);
            if (again) { (p.size, p.wide, p.tall) = (size, wide, tall); p.stamp = ++_count; }
            return true;
        }

        /// <summary>Para guardar: como num rosto de frente. Assim o que foi guardado só muda quando alguém edita.</summary>
        private static ThumbPiece Filed(ThumbPiece p) {
            if (p.face <= 0) return p;
            var q = p.Copy();
            FaceSpot.Front.Show(q.stick, out var s);
            (q.x, q.y, q.size, q.turn, q.wide, q.tall) = (s.at.x, s.at.y, q.stick.size * s.size / FaceUnit, q.stick.turn, q.stick.wide, q.stick.tall);
            return q;
        }

        // Editar -------------------------------------------------------------------------------

        /// <summary>Uma edição mexe no tamanho e no giro que a pessoa vê nas barras.</summary>
        private static void Loosen(ThumbPiece p) => (p.size, p.turn, p.wide, p.tall) = (p.stick.size, p.stick.turn, p.stick.wide, p.stick.tall);

        /// <summary>Depois da edição, o lugar novo passa a ser um lugar do rosto.</summary>
        private static void Fasten(ThumbPiece p, bool moved) {
            (p.stick.size, p.stick.turn, p.stick.wide, p.stick.tall) = (p.size, p.turn, p.wide, p.tall);
            var face = FaceOf(p.face);
            var to = new Vector2(p.x, p.y);
            if (moved) {
                // Levada para perto de outra pessoa, a peça é dela.
                for (var i = 0; i < _faces.Length; i++) {
                    if (_faces[i] == null || i == p.face - 1) continue;
                    var there = (to - _faces[i].At).magnitude / _faces[i].Size;
                    if (there < 2f && (face == null || there < (to - face.At).magnitude / face.Size * 0.6f)) (p.face, face) = (i + 1, _faces[i]);
                }
                Reach(p, face ?? FaceSpot.Front, to);
            }
            // O tamanho e o giro mudaram de medida: refeitos mesmo que pareçam iguais.
            p.wide = -1f;
            Give(p, face ?? FaceSpot.Front);
        }

        private static void Reach(ThumbPiece p, FaceSpot face, Vector2 to) {
            var s = p.stick;
            if (s.born == ThumbWay.Skin) {
                s.way = ThumbWay.Skin;
                if (p.stick.way != ThumbWay.Skin) (s.u, s.v) = (Mathf.Clamp(s.u, -0.8f, 0.8f), Mathf.Clamp(s.v, -0.8f, face.Mouth));
                if (face.Reach(ref s, to) < face.Size * 0.05f && face.Face(s)) { p.stick = s; return; }
                s = p.stick;
                s.way = ThumbWay.Beside;
                if (p.stick.way == ThumbWay.Skin) s.deep = 0f;
            }
            face.Reach(ref s, to);
            p.stick = s;
        }

        /// <summary>Mudou de lugar sem passar por Edit: alinhada, espaçada ou duplicada.</summary>
        private static void Moved(ThumbPiece p) {
            if (p.face <= 0) return;
            Loosen(p);
            Fasten(p, true);
        }

        // Prender ------------------------------------------------------------------------------

        /// <summary>Uma moldura e uma faixa são da foto, e não de um rosto.</summary>
        internal static bool Sticks(ThumbPiece p) => p != null && p.kind != ThumbKind.Frame && p.kind != ThumbKind.Band && !(p.kind == ThumbKind.Mark && p.style == 9);
        internal static bool AllStuck => _selected != null && Chosen.All(Stuck);

        /// <summary>Prende as escolhidas no rosto mais perto, ou solta, sem elas saírem do lugar.</summary>
        internal static void StickChosen() {
            var all = Chosen.Where(p => !p.locked && Sticks(p)).ToList();
            if (all.Count == 0) return;
            var off = all.All(Stuck);
            if (!off && Ask != null) _faces = Ask();
            if (!off && _faces.All(f => f == null)) { PlaySession.Current?.Walk?.Tell("Nenhum rosto aparece na foto"); return; }
            Before(null);
            foreach (var p in all) {
                if (off) (p.face, p.away, p.size) = (0, 0f, Mathf.Clamp(p.size, MinSize, MaxSize));
                else if (p.face <= 0) Hold(p);
                (p.auto, p.put) = (false, true);
                p.stamp = ++_count;
            }
            Changed();
            Store();
        }

        private static void Hold(ThumbPiece p) {
            var to = new Vector2(p.x, p.y);
            var best = -1;
            for (var i = 0; i < _faces.Length; i++) if (_faces[i] != null && (best < 0 || (to - _faces[i].At).magnitude / _faces[i].Size < (to - _faces[best].At).magnitude / _faces[best].Size)) best = i;
            var face = _faces[best];
            var was = (p.size, p.turn, p.wide, p.tall);
            var born = p.kind == ThumbKind.Face ? ThumbFaces.Of(p.style).way : Worded(p) ? ThumbWay.Beside : ThumbWay.Skin;
            p.face = best + 1;
            p.stick = new ThumbStick { way = born, born = born, deep = p.kind == ThumbKind.Face ? ThumbFaces.Of(p.style).deep : 0f, size = p.size, turn = p.turn, wide = p.wide, tall = p.tall };
            Reach(p, face, to);
            // Duas voltas bastam para ela ficar com a mesma cara de antes.
            for (var n = 0; n < 2; n++) {
                if (!face.Show(p.stick, out var s)) return;
                p.stick.turn = Mathf.Repeat(was.turn - s.turn + 180f, 360f) - 180f;
                p.stick.size = was.size * FaceUnit / s.size;
                if (!Worded(p)) (p.stick.wide, p.stick.tall) = (Mathf.Clamp(was.wide / s.wide, 0.3f, 4f), Mathf.Clamp(was.tall / s.tall, 0.3f, 4f));
            }
            Give(p, face);
        }

        // Adesivos de rosto --------------------------------------------------------------------

        /// <summary>Um adesivo, já no lugar dele. Os de bochecha e de olho vêm em par.</summary>
        internal static ThumbPiece[] FacePieces(int style, int person) {
            var f = ThumbFaces.Of(style);
            var all = new ThumbPiece[f.pair ? 2 : 1];
            var face = FaceOf(person) ?? FaceSpot.Front;
            // Num focinho curto as lágrimas também encurtam, para não correrem pela roupa.
            var fit = f.from == 0 && f.v > 0.3f ? Mathf.Clamp(face.Mouth, 0.55f, 1f) : 1f;
            for (var i = 0; i < all.Length; i++) {
                var p = New(ThumbKind.Face, style);
                // Sem ossos de gente a mão não se separa do corpo, e o corpo todo cobriria o adesivo.
                if (!face.Parts) p.over = 0;
                var side = i == 1 ? -1f : 1f;
                p.face = person;
                p.flip = i == 1;
                p.stick = new ThumbStick { way = f.way, born = f.way, u = f.u * side, v = f.from == 1 ? face.Mouth * f.v : f.from == 2 ? f.v - face.Crown : f.v * fit, deep = f.deep, size = fit, turn = f.turn * side, wide = 1f, tall = 1f };
                p.wide = -1f;
                Give(p, face);
                all[i] = p;
            }
            return all;
        }

        /// <summary>A pessoa escolhida, ou a primeira que aparece quando ela não está na foto.</summary>
        private static int Whose() {
            if (FaceOf(Person) != null || _faces.All(f => f == null)) return Mathf.Max(1, Person);
            return Array.FindIndex(_faces, f => f != null) + 1;
        }

        internal static bool HasFace(int style) { var who = Whose(); return On && Pieces.Any(p => p.kind == ThumbKind.Face && p.style == style && (p.face == who || p.face == 0)); }

        /// <summary>Põe este adesivo no rosto da pessoa escolhida, ou tira o que já está lá.</summary>
        public static void AddFace(int style) {
            var who = Whose();
            var old = On ? Pieces.Where(p => p.kind == ThumbKind.Face && p.style == style && !p.locked && (p.face == who || p.face == 0)).ToList() : new List<ThumbPiece>();
            if (old.Count > 0) {
                Before(null);
                _pieces.RemoveAll(old.Contains);
                Selected = null;
                Writing = false;
                Changed();
                Store();
                return;
            }
            if (HasFace(style)) return;
            if (Ask != null) { _faces = Ask(); who = Whose(); }
            Place(FacePieces(style, who));
        }

        internal static Action PeekFace(int style) {
            if (Ask != null) _faces = Ask();
            return Peek(FacePieces(style, Whose()));
        }

        /// <summary>Uma imagem do projeto, no meio da foto. Prender é com um botão.</summary>
        internal static void AddPicture(string path, Vector2? at = null) {
            var p = New(ThumbKind.Picture, 0);
            p.id = path;
            if (at is { } to) (p.x, p.y) = (Mathf.Clamp(to.x, 0f, 1600f), Mathf.Clamp(to.y, 0f, 1200f));
            Place(p);
        }

        private static void Place(params ThumbPiece[] all) {
            if (Pieces.Count + all.Length > MaxPieces) { PlaySession.Current?.Walk?.Tell($"Cabem até {MaxPieces} peças. Apague uma para pôr outra"); return; }
            Before(null);
            foreach (var p in all) { p.stamp = ++_count; (p.mine, p.auto) = (true, false); _pieces.Add(p); }
            On = true;
            Selected = all[0];
            Others.AddRange(all.Skip(1));
            Writing = false;
            Changed();
            Store();
        }
    }
}
