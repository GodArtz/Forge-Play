using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Uma peça da thumbnail como elemento de página, igual na foto, no mapa e nas miniaturas.</summary>
    internal static class ThumbView {
        private const float FontSize = 120f;
        private static readonly Dictionary<int, FontAsset> Letters = new Dictionary<int, FontAsset>();

        /// <summary>Letras do Windows, carregadas só quando alguém usa.</summary>
        internal static FontAsset Font(int k) {
            k = Mathf.Clamp(k, 0, Thumb.Fonts.Length - 1);
            if (Letters.TryGetValue(k, out var f) && f != null) return f;
            // A Arial Black é um estilo da Arial, e não uma família.
            var family = Thumb.Fonts[k] == "Arial Black" ? "Arial" : Thumb.Fonts[k];
            foreach (var style in family != Thumb.Fonts[k] ? new[] { "Black", "Bold" } : new[] { "Bold", "Regular" }) {
                f = FontAsset.CreateFontAsset(family, style, 140);
                if (f != null) break;
            }
            if (f != null && !Application.isPlaying) {
                // Abrir outra cena apagaria as letras.
                Gone.Hold(f);
                if (f.material != null) Gone.Hold(f.material);
                foreach (var t in f.atlasTextures) if (t != null) Gone.Hold(t);
            }
            return Letters[k] = f;
        }

        public static void Forget() {
            foreach (var f in Letters.Values) if (f != null) Gone.Drop(f);
            Letters.Clear();
        }

        /// <summary>O desenho parado no lugar certo da folha. Mover, girar e espelhar é com Place.</summary>
        /// <param name="small">Miniatura: menos cópias do texto.</param>
        public static VisualElement Make(ThumbPiece p, bool small = false) {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            if (p.kind == ThumbKind.Text) Text(e, p, small);
            else if (p.kind == ThumbKind.Badge) Badge(e, p);
            else Art(e, p);
            Place(e, p);
            return e;
        }

        public static void Place(VisualElement e, ThumbPiece p) {
            e.style.left = p.x;
            e.style.top = p.y;
            e.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
            e.style.rotate = new Rotate(p.turn);
            e.style.scale = new Scale(new Vector2(p.flip ? -1f : 1f, 1f));
            e.style.opacity = p.alpha;
            e.style.display = p.hidden ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>A folha inteira de 1600 × 1200, encolhida para uma miniatura.</summary>
        public static VisualElement Mini(VisualElement parent, IEnumerable<ThumbPiece> pieces, float width) {
            var sheet = WallPage.Area(parent, 0f, 0f, ThumbArt.Wide, ThumbArt.High, Color.clear);
            sheet.style.transformOrigin = new TransformOrigin(0f, 0f);
            sheet.style.scale = new Scale(Vector2.one * (width / ThumbArt.Wide));
            foreach (var p in pieces) sheet.Add(Make(p, true));
            return sheet;
        }

        private static void Art(VisualElement e, ThumbPiece p) {
            var s = ThumbArt.SizeOf(p.kind, p.style) * p.size;
            s = new Vector2(s.x * p.wide, s.y * p.tall);
            e.style.width = s.x;
            e.style.height = s.y;
            var inks = ThumbArt.Make(p.kind, p.style, s.x, s.y, p.thick);
            Color a = p.a, b = p.b, rim = p.rim, dark = p.dark;
            // Contorno e sombra são da foto, não da peça: a mesma grossura em peça grande e pequena.
            float edge = p.edge * 24f, shade = p.shade;
            e.generateVisualContent += to => {
                for (var i = 3; i > 0 && shade > 0f; i--) {
                    var c = dark;
                    c.a = shade * 0.32f;
                    ThumbArt.Paint(to, inks, c, c, c, edge + i * 5f, new Vector2(8f, 10f));
                }
                if (edge > 0f) ThumbArt.Paint(to, inks, rim, rim, rim, edge);
                ThumbArt.Paint(to, inks, a, b);
            };
        }

        private static void Text(VisualElement e, ThumbPiece p, bool small) {
            var size = FontSize * p.size;
            var said = p.text == "" ? " " : p.text;
            void Copy(float x, float y, Color c, bool main = false) {
                var l = new Label(said) { pickingMode = PickingMode.Ignore, enableRichText = false };
                if (Font(p.style) is FontAsset f) l.style.unityFontDefinition = FontDefinition.FromSDFFont(f);
                l.style.fontSize = size;
                l.style.whiteSpace = WhiteSpace.NoWrap;
                l.style.color = c;
                l.style.letterSpacing = (p.wide - 1f) * size * 0.5f;
                l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0f;
                l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0f;
                if (!main) {
                    l.style.position = Position.Absolute;
                    l.style.left = x;
                    l.style.top = y;
                }
                e.Add(l);
            }
            // O contorno da fonte tem limite de grossura: cópias em volta fazem qualquer uma, com a ponta redonda.
            var edge = p.edge * 0.14f * size;
            if (p.shade > 0f) {
                var n = small ? 1 : 3;
                for (var i = n; i > 0; i--) {
                    var c = p.dark;
                    c.a = p.shade * (small ? 0.8f : 0.42f);
                    var by = size * (0.02f + 0.022f * i) + edge * 0.7f;
                    Copy(by * 0.8f, by, c);
                }
            }
            if (edge > 0f) {
                var n = small ? 6 : 20;
                for (var i = 0; i < n; i++) { var a = i * Mathf.PI * 2f / n; Copy(Mathf.Cos(a) * edge, Mathf.Sin(a) * edge, p.rim); }
            }
            Copy(0f, 0f, p.a, true);
        }

        private static void Badge(VisualElement e, ThumbPiece p) {
            var s = Thumb.BadgeSize(p);
            var u = p.size;
            e.style.width = s.x;
            e.style.height = s.y;
            var round = p.style == 2 ? 26f * u : s.y * 0.5f;
            VisualElement Plate(float by, Color c) {
                var plate = WallPage.Area(e, by, by * 1.2f, s.x, s.y, c);
                ScreenUi.Round(plate, round);
                return plate;
            }
            if (p.shade > 0f) for (var i = 3; i > 0; i--) { var c = p.dark; c.a = p.shade * 0.4f; Plate(3f * u * i, c); }
            var ground = p.a;
            // No estilo de contorno a foto aparece por dentro.
            if (p.style == 3) ground.a *= 0.55f;
            var body = Plate(0f, ground);
            var edge = p.style == 3 ? Mathf.Max(4f, p.edge * 14f) * u : p.edge * 14f * u;
            body.style.borderLeftWidth = body.style.borderRightWidth = body.style.borderTopWidth = body.style.borderBottomWidth = edge;
            body.style.borderLeftColor = body.style.borderRightColor = body.style.borderTopColor = body.style.borderBottomColor = p.rim;

            var side = (p.style == 1 ? 56f : p.style == 2 ? 66f : 42f) * u;
            var icon = WallPage.Area(e, p.style == 1 || p.style == 2 ? (s.x - side) * 0.5f : 26f * u, p.style == 2 ? 16f * u : (s.y - side) * 0.5f, side, side, Color.clear);
            var inks = ThumbArt.Icon(p.id, side);
            var ink = p.b;
            icon.generateVisualContent += to => ThumbArt.Paint(to, inks, ink, ink);
            if (p.style == 1) return;
            var label = new Label(p.text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            if (Font(2) is FontAsset f) label.style.unityFontDefinition = FontDefinition.FromSDFFont(f);
            WallPage.Put(e, label, p.style == 2 ? 0f : 78f * u, p.style == 2 ? 88f * u : 0f, p.style == 2 ? s.x : s.x - 100f * u, p.style == 2 ? 34f * u : s.y);
            label.style.fontSize = (p.style == 2 ? 27f : 37f) * u;
            label.style.color = p.b;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0f;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0f;
        }
    }
}
