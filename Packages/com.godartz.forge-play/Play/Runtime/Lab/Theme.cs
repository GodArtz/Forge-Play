using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>As cores que uma combinação dá à foto.</summary>
    internal struct ThemeSet { public Shade back, one, two, line, edge, lead, mate; }

    /// <summary>
    /// Põe a foto no tom do avatar: fundo, luz, contorno e o que está por cima dela.
    /// Só as cores mudam. O desenho do fundo, o lugar, a pose e a posição das peças ficam.
    /// </summary>
    internal static class Theme {
        [Flags] public enum Part { Back = 1, Light = 2, Line = 4, Pieces = 8, All = 15, Always = 16 }
        public static readonly (Part part, string name, string note)[] Parts = {
            (Part.Back, "Fundo", "O fundo, o chão, o lugar e as partículas"), (Part.Light, "Luz", "A luz de trás e as que já têm cor. A luz da frente fica branca, para a roupa não mudar de cor"),
            (Part.Line, "Contorno", "Só quando a foto tem contorno"), (Part.Pieces, "Textos e selos", "Textos, selos, faixas e molduras. Os adesivos ficam como estão")
        };

        public const string AlwaysNote = "Toda foto pronta que você escolher já vem nas cores do avatar";
        private const string Key = "GodArtz.Forge.Play.Theme.Parts";
        public static Part Use {
            get => (Part)PlayerPrefs.GetInt(Key, (int)Part.All);
            set => PlayerPrefs.SetInt(Key, (int)value);
        }

        public static readonly (string name, string note)[] All = {
            ("Tom do avatar", "O fundo na cor mais viva dele"), ("Clarinho", "Fundo claro, quase branco, com a cor dele nos detalhes"), ("No escuro", "Fundo escuro, com a cor dele acesa"),
            ("Contraste", "A cor oposta atrás: ele salta da foto"), ("Vizinhas", "Cores ao lado da dele, macias juntas"), ("Duas cores", "A segunda cor dele no fundo e a primeira nos detalhes")
        };

        /// <summary>As últimas cores lidas.</summary>
        public static AvatarColors Colors { get; private set; }
        /// <summary>Muda quando as cores lidas mudam.</summary>
        public static int Version { get; private set; }
        private static int _stamp;
        private static Shade? _lead;
        private static (int mix, long look) _last = (-1, 0L);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() {
            Colors = null;
            _lead = null;
            _stamp = 0;
            _last = (-1, 0L);
        }

        /// <summary>Lê de novo se a roupa mudou. Verdadeiro: as cores são outras.</summary>
        public static bool Follow(GameObject body) {
            var stamp = AvatarColors.Stamp(body);
            if (Colors != null && stamp == _stamp) return false;
            _stamp = stamp;
            Colors = AvatarColors.Read(body);
            if (Colors != null && _lead is { } want && Colors.all.Count > 0) {
                // A cor escolhida à mão continua valendo enquanto o avatar ainda a tiver.
                var near = Enumerable.Range(0, Colors.all.Count).OrderBy(i => Shade.Between(Colors.all[i].shade, want)).First();
                if (Shade.Between(Colors.all[near].shade, want) < 0.12f) Colors.Lead(near); else _lead = null;
            }
            Version++;
            return true;
        }

        /// <param name="at">Qual das cores lidas dá o tom. -1: o Forge escolhe.</param>
        public static void Lead(int at) {
            if (Colors == null) return;
            Colors.Lead(at);
            _lead = at < 0 ? (Shade?)null : Colors.main;
            Version++;
        }
        public static bool Chosen => _lead != null;
        /// <summary>A combinação que vale quando só se pede para combinar: a última usada, ou a primeira.</summary>
        public static int Last => Mathf.Max(0, _last.mix);

        // Combinações ----------------------------------------------------------------------

        /// <summary>A claridade mais perto da pedida em que o avatar não some no fundo.</summary>
        private static Shade Clear(AvatarColors who, Shade want, float low, float high) {
            Shade best = want;
            var cost = float.MaxValue;
            for (var l = low; l <= high + 1e-4f; l += 0.02f) {
                var s = Shade.Of(want.With(l: l).Rgb);
                var c = who.Lost(s) + Mathf.Abs(l - want.l) * 0.6f;
                if (c < cost) (cost, best) = (c, s);
            }
            return best;
        }

        /// <summary>A mesma cor, afastada na claridade até se separar da outra.</summary>
        private static Shade Off(Shade s, Shade from, float gap) {
            if (Shade.Between(s, from) >= gap) return s;
            var up = from.l < 0.6f ? 1f : -1f;
            foreach (var way in new[] { up, -up })
                for (var l = s.l; l > 0.08f && l < 0.98f; l += way * 0.02f) {
                    var t = Shade.Of(s.With(l: l).Rgb);
                    if (Shade.Between(t, from) >= gap) return t;
                }
            return Shade.Of(s.With(l: from.l < 0.6f ? 0.95f : 0.15f).Rgb);
        }

        public static ThemeSet Make(AvatarColors who, int mix) {
            Shade a = who.main, b = who.second;
            var pale = who.light > 0.6f;
            float Hue(float by) => Mathf.Repeat(a.h + by, 360f);
            ThemeSet t = default;
            switch (mix) {
                case 1:
                    t.back = Clear(who, new Shade(0.92f, 0.03f, a.h), 0.74f, 0.95f);
                    // Mais escuro, um tom tão fraco pareceria sujo.
                    t.back = Shade.Of(t.back.With(c: Mathf.Lerp(0.075f, 0.03f, Mathf.InverseLerp(0.76f, 0.93f, t.back.l))).Rgb);
                    (t.one, t.two) = (new Shade(t.back.l - 0.1f, Mathf.Min(a.c, 0.09f), a.h), a);
                    break;
                case 2:
                    t.back = Clear(who, new Shade(0.2f, 0.035f, a.h), 0.13f, 0.32f);
                    (t.one, t.two) = (a, new Shade(0.4f, Mathf.Min(a.c, 0.1f), a.h));
                    break;
                case 3:
                    t.back = Clear(who, new Shade(pale ? 0.56f : 0.78f, 0.12f, Hue(180f)), 0.36f, 0.88f);
                    (t.one, t.two) = (t.back.With(l: t.back.l + 0.08f), a);
                    break;
                case 4:
                    t.back = Clear(who, new Shade(pale ? 0.54f : 0.8f, 0.12f, Hue(-45f)), 0.36f, 0.88f);
                    (t.one, t.two) = (new Shade(t.back.l + (pale ? 0.1f : -0.1f), 0.13f, a.h), new Shade(t.back.l + (pale ? 0.2f : -0.2f), 0.12f, Hue(45f)));
                    break;
                case 5:
                    // Com a segunda branca ou preta, o fundo é o neutro que o destaca.
                    var gray = b.c < AvatarColors.Gray;
                    t.back = gray ? Clear(who, new Shade(pale ? 0.32f : 0.9f, 0.012f, a.h), pale ? 0.24f : 0.7f, pale ? 0.5f : 0.95f) : Clear(who, new Shade(pale ? 0.5f : 0.82f, Mathf.Clamp(b.c, 0.07f, 0.14f), b.h), 0.3f, 0.9f);
                    (t.one, t.two) = (a, gray ? new Shade(pale ? 0.95f : 0.25f, 0.01f, a.h) : new Shade(0.93f, 0.04f, b.h));
                    break;
                default:
                    t.back = Clear(who, new Shade(pale ? 0.52f : 0.82f, Mathf.Clamp(a.c, 0.07f, 0.17f), a.h), 0.34f, 0.9f);
                    (t.one, t.two) = (t.back.With(l: t.back.l + (t.back.l < 0.6f ? 0.08f : -0.07f)), b);
                    break;
            }
            t.one = Off(t.one, t.back, 0.07f);
            t.two = Off(t.two, t.back, 0.1f);
            var white = new Shade(1f, 0f, 0f);
            t.line = Shade.Between(white, t.back) > 0.22f ? white : new Shade(0.22f, 0.04f, a.h);
            t.edge = Off(Off(a, t.back, 0.18f), t.line, 0.18f);
            // As peças por cima da foto precisam de uma cor que se leia: nem quase preta, nem quase branca.
            t.lead = Off(a.With(l: Mathf.Clamp(a.l, 0.45f, 0.85f)), t.back, 0.12f);
            t.mate = Off(b.c < AvatarColors.Gray ? b : b.With(l: Mathf.Clamp(b.l, 0.45f, 0.85f)), t.back, 0.12f);
            return t;
        }

        // Pintar ---------------------------------------------------------------------------

        /// <summary>Este fundo não tem cores do Forge para mudar.</summary>
        public static bool Fixed(StudioLook s) => s.back == StudioBack.Image || s.back == StudioBack.Sky || s.back == StudioBack.Green;

        private static void Turn(Tint t, Shade to, float least) {
            var hue = new Tint { Rgb = to.Rgb };
            (t.h, t.s) = (hue.h, Mathf.Clamp(t.s, least, 0.65f));
        }

        public static void Paint(int mix, StudioLook s, PhotoFinish f) {
            if (Colors == null) return;
            var t = Make(Colors, mix);
            var use = Use;
            if ((use & Part.Back) != 0 && !Fixed(s)) {
                s.tone = 0f;
                if (s.back == StudioBack.Gradient) {
                    var far = Shade.From(Vector3.Lerp(t.back.With(l: t.back.l + 0.1f).Lab, t.two.Lab, 0.18f));
                    (s.a.Rgb, s.b.Rgb, s.c.Rgb) = (t.back.With(l: t.back.l - 0.06f).Rgb, t.back.Rgb, far.Rgb);
                    s.floor.Rgb = t.back.With(l: t.back.l - 0.05f, c: t.back.c * 0.8f).Rgb;
                } else {
                    (s.a.Rgb, s.b.Rgb, s.c.Rgb) = (t.back.Rgb, t.one.Rgb, t.two.Rgb);
                    s.floor.Rgb = t.back.Rgb;
                }
                var spark = t.lead.With(l: 0.88f, c: Mathf.Min(t.lead.c, 0.08f)).Rgb;
                (s.orbTint.Rgb, s.dustTint.Rgb) = (spark, spark);
                s.propTint.Rgb = t.edge.With(l: Mathf.Max(0.62f, t.edge.l)).Rgb;
                // O lugar guarda a claridade dele: a noite continua noite.
                Turn(s.sceneTint, t.back, 0.2f);
            }
            if ((use & Part.Light) != 0 && s.back != StudioBack.Green) {
                static float Hue(Shade c) => new Tint { Rgb = c.Rgb }.h;
                s.rim.hue = Hue(t.lead);
                s.rim.tint = Mathf.Max(s.rim.tint, 0.35f);
                if (s.key.tint > 0f) s.key.hue = Hue(t.lead);
                if (s.fill.tint > 0f) s.fill.hue = Hue(t.mate);
            }
            if ((use & Part.Line) != 0 && f.line > 0) {
                f.lineA.Rgb = f.line == (int)LineKind.Glow ? t.edge.With(l: 0.95f, c: 0.03f).Rgb : t.line.Rgb;
                f.lineB.Rgb = t.edge.Rgb;
            }
            _last = (mix, s.Mark());
        }

        /// <summary>A última combinação usada, enquanto o fundo e a luz continuam os dela.</summary>
        public static bool On(int mix, StudioLook s) => _last.mix == mix && _last.look == s.Mark();

        // Peças por cima da foto -------------------------------------------------------------

        private static bool Paints(ThumbPiece p) => p.kind == ThumbKind.Text || p.kind == ThumbKind.Badge || p.kind == ThumbKind.Band || p.kind == ThumbKind.Frame;

        /// <summary>Troca as cores vivas das peças pelas do avatar. Brancos, cinzas e pretos ficam, e o que se lê continua legível.</summary>
        public static bool Paint(int mix, List<ThumbPiece> all) {
            if (Colors == null || (Use & Part.Pieces) == 0) return false;
            var t = Make(Colors, mix);
            // O matiz que mais aparece vira a primeira cor; os outros, a segunda.
            var hues = new List<(float h, float n)>();
            void Vote(Color c, float n) { var s = Shade.Of(c); if (s.c >= Gray(s)) hues.Add((s.h, n)); }
            foreach (var p in all) {
                if (!Paints(p)) continue;
                Vote(p.a, p.kind == ThumbKind.Frame ? 3f : p.kind == ThumbKind.Band ? 2f : 1f);
                if (p.kind != ThumbKind.Text) Vote(p.b, 0.5f);
                if (p.edge > 0f) Vote(p.rim, 0.5f);
            }
            var first = hues.Count == 0 ? 0f : hues.OrderByDescending(h => hues.Sum(o => Shade.Apart(o.h, h.h) < 35f ? o.n : 0f)).First().h;
            Color New(Color was) {
                var s = Shade.Of(was);
                if (s.c < Gray(s)) return was;
                var to = Shade.Apart(s.h, first) < 35f ? t.lead : t.mate;
                var now = (s.l < 0.35f ? new Shade(s.l, Mathf.Min(s.c, 0.06f), to.h) : s.l > 0.87f ? new Shade(s.l, Mathf.Min(s.c, 0.05f), to.h) : to).Rgb;
                now.a = was.a;
                return now;
            }
            foreach (var p in all) {
                if (!Paints(p)) continue;
                (p.a, p.b, p.rim, p.dark) = (New(p.a), New(p.b), New(p.rim), New(p.dark));
                foreach (var s in p.spans) if (s.inked) s.ink = New(s.ink);
                if (p.kind == ThumbKind.Badge) p.b = Read(p.b, p.a);
                if (p.kind == ThumbKind.Text && p.edge > 0f) p.rim = Read(p.rim, p.a);
            }
            return true;
        }

        private static float Gray(Shade s) => s.l < 0.3f ? 0.03f : AvatarColors.Gray;

        private static Color Read(Color ink, Color on) {
            if (Shade.Contrast(ink, on) >= 2.8f) return ink;
            Color white = Color.white, black = new Color(0.04f, 0.04f, 0.05f);
            var best = Shade.Contrast(white, on) >= 2.8f ? white : black;
            best.a = ink.a;
            return best;
        }

        // Botões ---------------------------------------------------------------------------

        /// <summary>O fundo, os detalhes e uma pessoa com as cores do avatar, para o botão.</summary>
        public static void Sketch(VisualElement e, int mix) {
            var art = new VisualElement { pickingMode = PickingMode.Ignore, name = "tema" };
            art.style.position = Position.Absolute;
            art.style.left = art.style.top = 0f;
            art.style.width = art.style.height = new Length(100f, LengthUnit.Percent);
            art.generateVisualContent += to => {
                var r = to.visualElement.contentRect;
                if (Colors == null || float.IsNaN(r.height) || r.height < 8f) return;
                var t = Make(Colors, mix);
                var p = to.painter2D;
                var u = r.height;
                void Box(float x, float y, float w, float h, Color c) {
                    p.fillColor = c;
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + w, y)); p.LineTo(new Vector2(x + w, y + h)); p.LineTo(new Vector2(x, y + h));
                    p.ClosePath();
                    p.Fill();
                }
                void Round(Vector2 at, float size, float from, Color c) {
                    p.fillColor = c;
                    p.BeginPath();
                    p.Arc(at, size, from, 360f);
                    p.Fill();
                }
                Box(r.x, r.y, r.width, r.height, t.back.Rgb);
                for (var i = 0; i < 4; i++) Box(r.x + r.width * (i * 0.25f + 0.04f), r.y, r.width * 0.1f, r.height, t.one.Rgb);
                Round(new Vector2(r.x + u * 0.2f, r.y + u * 0.2f), u * 0.1f, 0f, t.two.Rgb);
                Round(new Vector2(r.xMax - u * 0.2f, r.y + u * 0.2f), u * 0.1f, 0f, t.lead.Rgb);
                Vector2 head = new Vector2(r.center.x, r.y + u * 0.36f), body = new Vector2(r.center.x, r.yMax);
                Round(head, u * 0.21f, 0f, t.line.Rgb);
                Round(body, u * 0.38f, 180f, t.line.Rgb);
                Round(head, u * 0.17f, 0f, Colors.all[0].shade.Rgb);
                Round(body, u * 0.34f, 180f, Colors.main.Rgb);
            };
            e.Add(art);
        }
    }
}
