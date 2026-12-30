using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// As peças de um modelo desviam do rosto e das mãos quando a pose muda. Cada uma tem um lugar de origem e volta a ele
    /// assim que há espaço. O que você travou, arrastou, girou ou mudou de tamanho nunca anda sozinho.
    /// </summary>
    public static partial class Thumb {
        private const string FollowKey = Key + "Follow";
        /// <summary>Ligado: as peças seguem a pose. Desligado, voltam ao lugar do modelo.</summary>
        public static bool Follow {
            get => PlayerPrefs.GetInt(FollowKey, 1) != 0;
            set {
                if (Follow == value) return;
                PlayerPrefs.SetInt(FollowKey, value ? 1 : 0);
                _laidFor = null;
                Version++;
            }
        }

        /// <summary>A escolhida segue a pose. Todas, quando é um grupo.</summary>
        public static bool Follows => _selected != null && Chosen.All(p => p.auto);
        /// <summary>Pode andar sozinha: a moldura que enche a foto não tem para onde ir.</summary>
        internal static bool Able(ThumbPiece p) => p != null && p.face <= 0 && (p.kind != ThumbKind.Frame || p.pop != "");

        /// <summary>Volta a seguir a pose a partir de onde está, ou fica parada ali.</summary>
        public static void FollowChosen() {
            var all = Chosen.Where(p => !p.locked && Able(p)).ToList();
            if (all.Count == 0) return;
            var on = !all.All(p => p.auto);
            Before(null);
            foreach (var p in all) {
                (p.auto, p.put) = (on, !on);
                if (on) Home(p);
            }
            Changed();
            Store();
        }

        /// <summary>O lugar de agora passa a ser o de origem.</summary>
        private static void Home(ThumbPiece p) => p.home = new ThumbHome { x = p.x, y = p.y, size = p.size, turn = p.turn, wide = p.wide, tall = p.tall, thick = p.thick, flip = p.flip, style = p.style };

        /// <summary>As de um modelo novo.</summary>
        private static void Homed(IEnumerable<ThumbPiece> all) { foreach (var p in all) if (p.auto) Home(p); }

        /// <summary>Quem mexeu no lugar, no tamanho ou no giro passa a mandar nesta peça.</summary>
        private static void Mine_(ThumbPiece p) => (p.auto, p.put) = (false, true);

        /// <summary>As peças de uma moldura do 3D interativo, na ordem em que nascem.</summary>
        internal static void Popped(string name, IReadOnlyList<ThumbPiece> all) {
            for (var i = 0; i < all.Count; i++) if (!all[i].locked && !all[i].put) { (all[i].auto, all[i].pop) = (true, name + ":" + i); Home(all[i]); }
        }

        // Quando ------------------------------------------------------------------------------

        private static Vector2[] _laidFor;
        private static int _laidWith;

        /// <summary>O que muda a arrumação sem mudar a pose: um texto maior, uma peça nova, uma que você levou para outro lugar.</summary>
        private static int Look() {
            var h = On ? 17 : 3;
            unchecked {
                foreach (var p in Pieces) {
                    h = h * 31 + (int)p.kind + (p.hidden ? 7 : 0) + (p.locked ? 11 : 0) + (p.auto ? 13 : 0);
                    h = h * 31 + (p.kind == ThumbKind.Text || p.kind == ThumbKind.Badge ? p.text.GetHashCode() + p.style * 7 + p.font : 0);
                    var (x, y, s) = p.auto ? (p.home.x, p.home.y, p.home.size) : p.face > 0 ? (0f, 0f, 0f) : (p.x, p.y, p.size);
                    h = h * 31 + Mathf.RoundToInt(x) * 1009 + Mathf.RoundToInt(y) * 13 + Mathf.RoundToInt(s * 100f);
                }
            }
            return h;
        }

        /// <summary>A pose, a câmera ou as peças mudaram o bastante desde a última arrumação.</summary>
        internal static bool Stale(PopSpots[] who, float by) {
            if (!Pieces.Any(p => p.auto)) return false;
            if (_laidFor == null || _laidWith != Look()) return true;
            return Apart(_laidFor, Points(who)) > by;
        }

        internal static Vector2[] Points(PopSpots[] who) => who.SelectMany(s => new[] { s.crown, s.head, s.handL, s.handR, s.hips, s.footL, s.footR }).ToArray();
        internal static float Apart(Vector2[] a, Vector2[] b) {
            if (a == null || b == null || a.Length != b.Length) return float.MaxValue;
            var most = 0f;
            for (var i = 0; i < a.Length; i++) most = Mathf.Max(most, (a[i] - b[i]).magnitude);
            return most;
        }

        // Andar -------------------------------------------------------------------------------

        private const float GlideTime = 0.45f;
        private static List<(ThumbPiece piece, ThumbHome from, ThumbHome to)> _glide;
        private static float _glided;
        internal static bool Gliding => _glide != null;

        /// <summary>Arruma as peças em volta destas pessoas.</summary>
        /// <param name="now">Já no lugar, sem deslizar.</param>
        /// <returns>Alguma peça muda de lugar.</returns>
        internal static bool Arrange(PopSpots[] who, bool now) {
            (_laidFor, _laidWith, _glide) = (Points(who), Look(), null);
            var goals = ThumbSpace.Solve(Pieces, Follow && On ? who : Array.Empty<PopSpots>());
            var moved = goals.Where(g => !g.goal.Near(ThumbHome.Of(g.piece))).ToList();
            if (moved.Count == 0) return false;
            if (now) {
                foreach (var (p, to) in moved) { to.Give(p); p.stamp = ++_count; }
                Changed();
                Store();
                return true;
            }
            _glide = new List<(ThumbPiece, ThumbHome, ThumbHome)>();
            foreach (var (p, to) in moved) {
                // Espelhar é na hora; o resto desliza.
                if (p.flip != to.flip || p.style != to.style) { (p.flip, p.style) = (to.flip, to.style); p.stamp = ++_count; }
                _glide.Add((p, ThumbHome.Of(p), to));
            }
            _glided = 0f;
            return true;
        }

        /// <returns>Ainda há peça andando, ou acabou de chegar.</returns>
        internal static bool Glide(float dt) {
            if (_glide == null) return false;
            _glided += Mathf.Min(dt, 0.1f) / GlideTime;
            // Uma peça que você pegou no caminho é sua.
            _glide.RemoveAll(g => !g.piece.auto || g.piece.locked || !_pieces.Contains(g.piece));
            var t = Mathf.SmoothStep(0f, 1f, _glided);
            foreach (var (p, from, to) in _glide) {
                var at = _glided >= 1f ? to : ThumbHome.Lerp(from, to, t);
                var again = !Mathf.Approximately(p.size, at.size) || !Mathf.Approximately(p.wide, at.wide) || !Mathf.Approximately(p.tall, at.tall) || !Mathf.Approximately(p.thick, at.thick);
                at.Give(p);
                if (again) p.stamp = ++_count;
            }
            Version++;
            if (_glided >= 1f) { _glide = null; Store(); }
            return true;
        }
    }

    /// <summary>Lugar, tamanho e giro de uma peça.</summary>
    [Serializable]
    public struct ThumbHome {
        public float x, y, size, turn, wide, tall, thick;
        public bool flip;
        public int style;

        internal static ThumbHome Of(ThumbPiece p) => new ThumbHome { x = p.x, y = p.y, size = p.size, turn = p.turn, wide = p.wide, tall = p.tall, thick = p.thick, flip = p.flip, style = p.style };
        internal readonly void Give(ThumbPiece p) {
            (p.x, p.y, p.size, p.turn, p.tall, p.thick, p.flip) = (x, y, size, turn, tall, thick, flip);
            // Num texto a largura é o espaço das letras. E só o fumê troca de desenho, para mudar de lado.
            if (p.kind != ThumbKind.Text) p.wide = wide;
            if (p.kind == ThumbKind.Band && p.style >= 3 && p.style <= 6) p.style = style;
        }
        internal readonly bool Near(in ThumbHome o) => Mathf.Abs(x - o.x) < 2f && Mathf.Abs(y - o.y) < 2f && Mathf.Abs(size - o.size) < 0.01f && Mathf.Abs(Mathf.DeltaAngle(turn, o.turn)) < 0.3f &&
            Mathf.Abs(wide - o.wide) < 0.004f && Mathf.Abs(tall - o.tall) < 0.004f && Mathf.Abs(thick - o.thick) < 0.01f && flip == o.flip && style == o.style;
        internal static ThumbHome Lerp(in ThumbHome a, in ThumbHome b, float t) => new ThumbHome {
            x = Mathf.Lerp(a.x, b.x, t), y = Mathf.Lerp(a.y, b.y, t), size = Mathf.Lerp(a.size, b.size, t), turn = Mathf.LerpAngle(a.turn, b.turn, t),
            wide = Mathf.Lerp(a.wide, b.wide, t), tall = Mathf.Lerp(a.tall, b.tall, t), thick = Mathf.Lerp(a.thick, b.thick, t), flip = b.flip, style = b.style
        };
    }
}
