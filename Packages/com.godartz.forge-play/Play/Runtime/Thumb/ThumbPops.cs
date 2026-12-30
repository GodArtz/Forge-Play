using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// As molduras do 3D interativo: o corpo passa por cima delas. Depois que a pose e a câmera assentam,
    /// cada peça anda até a parte do corpo que mexe com ela, medida neste avatar.
    /// </summary>
    internal sealed class ThumbPops {
        public string name;
        public Func<List<ThumbPiece>> build;
        /// <summary>As peças na ordem em que foram feitas, e quem está na foto.</summary>
        private Action<ThumbPiece[], PopSpots[]> _fit;

        private const float W = ThumbArt.Wide, H = ThumbArt.High;
        private const int All = BodyOver.All, Arms = BodyOver.Arms, Head = BodyOver.Head, Legs = BodyOver.Legs;
        private static readonly Color White = Color.white, Black = new Color(0.02f, 0.02f, 0.025f), Red = new Color(0.9f, 0.16f, 0.17f), Cyan = new Color(0.15f, 0.9f, 0.95f), Gold = new Color(1f, 0.8f, 0.2f), Pink = new Color(1f, 0.4f, 0.7f);

        private static ThumbPiece P(ThumbKind kind, int style, Color a, Color b, int over, float x = W * 0.5f, float y = H * 0.5f, float wide = 1f, float tall = 1f, float shade = 0f) =>
            new ThumbPiece { kind = kind, style = style, x = x, y = y, a = a, b = b, over = over, wide = wide, tall = tall, shade = shade };

        private static ThumbPiece Name(int font, float y, float size, Color a, Color rim, int over, float edge = 0.4f, float shade = 0.4f) =>
            new ThumbPiece { kind = ThumbKind.Text, id = "nome", text = Tx.T("NOME"), style = font, x = W * 0.5f, y = y, size = size, a = a, rim = rim, edge = edge, shade = shade, over = over };

        private const int Window = 12, Bars = 13, Held = 14, Comic = 15;

        public static readonly ThumbPops[] Every = {
            new ThumbPops { name = "Janela", build = () => new List<ThumbPiece> { P(ThumbKind.Frame, Window, Black, White, All), Name(9, 1120f, 0.8f, White, Black, 0, 0f, 0f) }, _fit = (p, who) => {
                var b = Round(who);
                // A cabeça e os pés saem; o tronco fica dentro.
                Hole(p[0], Mathf.Clamp(b.xMin + b.width * 0.08f, 150f, 340f), Mathf.Clamp(b.yMin + b.height * 0.13f, 150f, 420f), Mathf.Clamp(b.xMax - b.width * 0.08f, W - 340f, W - 150f), Mathf.Clamp(b.yMax - b.height * 0.1f, 760f, 1010f));
                Big(p[1], Mathf.Max(300f, b.xMin - 160f), 90f);
                Clear(p[1], b, 1120f, p[0].x - p[0].wide * W * 0.375f);
            } },
            new ThumbPops { name = "Cinema", build = () => new List<ThumbPiece> { P(ThumbKind.Frame, Bars, Black, Black, All), Name(25, 1110f, 0.7f, White, Black, 0, 0f, 0f) }, _fit = (p, who) => {
                var b = Round(who);
                Hole(p[0], 0f, Mathf.Clamp(b.yMin + b.height * 0.14f, 150f, 400f), W, Mathf.Clamp(b.yMax - b.height * 0.12f, 800f, 1010f));
                Big(p[1], Mathf.Max(300f, b.xMin - 160f), 80f);
                Clear(p[1], b, 1115f, 100f);
            } },
            new ThumbPops { name = "Quadrinho", build = () => new List<ThumbPiece> { P(ThumbKind.Frame, Comic, White, Black, All), Name(14, 1080f, 1f, Gold, Black, 0, 0.7f, 0.5f) }, _fit = (p, who) => {
                // O lado de quem golpeia fica mais estreito: o punho ou o pé atravessa a borda.
                var s = who[0];
                var b = Round(who);
                float mid = s.hips.x, left = mid - b.xMin, right = b.xMax - mid;
                float x0 = Mathf.Clamp(b.xMin - 60f, 90f, 420f), x1 = Mathf.Clamp(b.xMax + 60f, W - 420f, W - 90f);
                if (left > right) x0 = Mathf.Clamp(Mathf.Lerp(b.xMin, mid, 0.34f), 140f, mid - 60f); else x1 = Mathf.Clamp(Mathf.Lerp(b.xMax, mid, 0.34f), mid + 60f, W - 140f);
                // Do outro lado o quadro cresce, para mostrar o cenário.
                if (left > right) x1 = Mathf.Max(x1, W - 250f); else x0 = Mathf.Min(x0, 250f);
                Hole(p[0], x0, 100f, x1, Mathf.Clamp(b.yMax - b.height * 0.06f, 820f, 1040f));
                Big(p[1], 760f, 130f);
                Middle(p[1], 1085f);
                p[1].x = left > right ? W - 110f - ThumbView.Wide(p[1]) * 0.5f : 110f + ThumbView.Wide(p[1]) * 0.5f;
            } },
            new ThumbPops { name = "Na mão", build = () => new List<ThumbPiece> { P(ThumbKind.Frame, Held, White, Red, Arms, shade: 0.5f), Name(6, 1000f, 0.8f, Black, White, Arms, 0f, 0f) }, _fit = (p, who) => {
                var s = who[0];
                // Os lados da moldura passam pelas duas palmas, e ela inclina com elas.
                Vector2 l = s.left, r = s.right;
                if (r.x - l.x < Mathf.Max(260f, s.hand * 2f)) (l, r) = (new Vector2(s.chest.x - 400f, s.chest.y), new Vector2(s.chest.x + 400f, s.chest.y));
                var way = r - l;
                var turn = Mathf.Clamp(Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg, -20f, 20f);
                var thick = Mathf.Clamp(s.hand * 0.5f, 34f, 64f);
                float wide = way.magnitude + thick, top = Mathf.Min(s.crown.y - s.hand * 0.5f, (l.y + r.y) * 0.5f - wide * 0.3f);
                var mid = (l + r) * 0.5f;
                var tall = Mathf.Clamp((mid.y - Mathf.Max(top, 24f)) * 1.75f, wide * 0.62f, wide * 1.2f);
                var up = Quaternion.Euler(0f, 0f, turn) * Vector2.up;
                // As mãos ficam um pouco abaixo do meio.
                var at = mid - (Vector2)up * tall * 0.07f;
                at.y = Mathf.Min(at.y, Mathf.Max(tall * 0.5f + 20f, H - 30f - tall * 0.5f));
                (p[0].x, p[0].y, p[0].turn, p[0].wide, p[0].tall, p[0].thick) = (at.x, at.y, turn, wide / W, tall / H, thick / 46f);
                var strip = ThumbArt.HeldFoot * thick / 46f;
                Big(p[1], wide * 0.72f, strip * 0.5f);
                var foot = at + (Vector2)up * (tall * 0.5f - strip * 0.5f);
                (p[1].x, p[1].turn, p[1].over) = (foot.x, turn, s.guess ? 0 : Arms);
                // Em cima do corpo, a letra escura precisa de contorno.
                if (s.guess) p[1].edge = 0.5f;
                Middle(p[1], foot.y);
            } },
            new ThumbPops { name = "Cartão", build = () => new List<ThumbPiece> { P(ThumbKind.Frame, Held, Gold, Black, All, shade: 0.5f), Name(10, 1000f, 0.8f, Black, White, 0, 0f, 0f) }, _fit = (p, who) => {
                var s = who[0];
                var b = Round(who);
                // Estreito: os braços abertos e a cabeça saem dele.
                // Os pés pisam na faixa do nome, sem tapar as letras.
                float top = Mathf.Max(b.yMin + b.height * 0.13f, 60f), low = Mathf.Min(b.yMax + ThumbArt.HeldFoot + 8f, H - 20f), tall = low - top, wide = Mathf.Min(tall * 0.72f, Mathf.Max(b.width * 0.72f, tall * 0.56f));
                var y = (top + low) * 0.5f;
                (p[0].x, p[0].y, p[0].wide, p[0].tall) = (s.chest.x, y, wide / W, tall / H);
                Big(p[1], wide * 0.76f, ThumbArt.HeldFoot * 0.5f);
                p[1].x = s.chest.x;
                Middle(p[1], y + tall * 0.5f - ThumbArt.HeldFoot * 0.5f);
            } },
            new ThumbPops { name = "Mão no nome", build = () => new List<ThumbPiece> { Name(9, 760f, 3f, White, Red, Arms, 0.5f, 0.6f) }, _fit = (p, who) => {
                var s = who[0];
                // A mão mais afastada do corpo é a que passa pelas letras.
                var hand = Mathf.Abs(s.handL.x - s.chest.x) > Mathf.Abs(s.handR.x - s.chest.x) ? s.handL : s.handR;
                Big(p[0], 1430f, 280f);
                ThumbView.Caps(p[0], out var top, out var foot);
                // Um pouco abaixo da palma, e nunca em cima do rosto.
                var cap = foot - top;
                // Um nome curto vai para o lado da mão, para ela cair em cima de uma letra.
                float half = ThumbView.Wide(p[0]) * 0.5f, reach = half - s.hand * 0.75f;
                p[0].x = Mathf.Clamp(hand.x < s.chest.x ? Mathf.Min(W * 0.5f, hand.x + reach) : Mathf.Max(W * 0.5f, hand.x - reach), half + 40f, W - 40f - half);
                if (s.guess) p[0].x = W * 0.5f;
                Middle(p[0], Mathf.Clamp(Mathf.Max(hand.y + cap * 0.18f, s.head.y + s.eye * 0.06f + cap * 0.5f), 200f, H - 60f - cap * 0.5f));
            } },
            new ThumbPops { name = "Nome atrás", build = () => new List<ThumbPiece> { Name(9, 420f, 4f, White, Black, All, 0f, 0.4f), P(ThumbKind.Band, 3, Black, Black, 0, y: 940f), new ThumbPiece { kind = ThumbKind.Text, id = "linha", text = Tx.T("Avatar para VRChat"), style = 25, x = 800f, y = 1090f, size = 0.5f, a = White, wide = 1.3f, shade = 0.4f } }, _fit = (p, who) => {
                var b = Round(who);
                Big(p[0], 1500f, 460f);
                ThumbView.Caps(p[0], out var top, out var foot);
                var cap = foot - top;
                // A cabeça tapa só a parte de baixo das letras: o nome continua legível.
                Middle(p[0], Mathf.Clamp(who.Min(s => s.crown.y) + cap * 0.12f, 60f + cap * 0.5f, 640f));
            } },
            new ThumbPops { name = "Muro", build = () => new List<ThumbPiece> { P(ThumbKind.Shape, 2, Red, Black, Arms, y: 950f, wide: 5.6f, tall: 1.8f, shade: 0.6f), Name(9, 960f, 2f, White, Black, Arms, 0f, 0.4f) }, _fit = (p, who) => {
                var s = who[0];
                var way = s.right - s.left;
                var turn = way.x < 60f ? 0f : Mathf.Clamp(Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg, -12f, 12f);
                var mid = (s.left + s.right) * 0.5f;
                // A beirada passa pelas palmas: os dedos caem na frente dela.
                var edge = Mathf.Clamp(mid.y + Mathf.Tan(turn * Mathf.Deg2Rad) * (W * 0.5f - mid.x) - s.hand * 0.1f, 520f, 980f);
                var tall = H - edge + 260f;
                var down = Quaternion.Euler(0f, 0f, turn) * Vector2.up;
                var at = new Vector2(W * 0.5f, edge) + (Vector2)down * tall * 0.5f;
                (p[0].x, p[0].y, p[0].turn, p[0].wide, p[0].tall) = (at.x, at.y, turn, 1960f / 300f, tall / 300f);
                var room = H - edge - s.hand * 0.7f;
                Big(p[1], 1320f, Mathf.Clamp(room * 0.62f, 70f, 330f));
                (p[1].turn, p[1].over) = (turn, s.guess ? 0 : Arms);
                Middle(p[1], edge + s.hand * 0.7f + room * 0.44f);
            } },
            new ThumbPops { name = "Assento", build = () => new List<ThumbPiece> { Name(10, 900f, 3f, White, Red, Legs, 0.5f, 0.6f) }, _fit = (p, who) => {
                var s = who[0];
                var seat = s.thigh.y + s.eye * 0.045f;
                Big(p[0], 1420f, Mathf.Clamp(H - 60f - seat, 120f, 420f));
                ThumbView.Caps(p[0], out var top, out var foot);
                Middle(p[0], Mathf.Min(seat + (foot - top) * 0.5f, H - 40f - (foot - top) * 0.5f));
            } }
        };

        public static ThumbPops Named(string name) => Array.Find(Every, p => p.name == name);

        /// <summary>Uma moldura das fotos prontas, seja do 3D interativo ou das outras.</summary>
        public static List<ThumbPiece> Build(string name) => (Named(name)?.build ?? ThumbModels.All.First(t => t.name == name).build)();

        /// <summary>Leva cada peça ao lugar. Vazio: ninguém humanoide na foto, e a moldura fica no lugar dela.</summary>
        public void Fit(ThumbPiece[] parts, PopSpots[] who) {
            if (who.Length > 0) { _fit(parts, who); return; }
            foreach (var p in parts) if (p.kind == ThumbKind.Text) Big(p, 1300f, 300f);
        }

        // Medidas ------------------------------------------------------------------------------

        /// <summary>O que todas ocupam, dentro da foto.</summary>
        private static Rect Round(PopSpots[] who) => Rect.MinMaxRect(Mathf.Clamp(who.Min(s => s.body.xMin), 0f, W * 0.45f), Mathf.Clamp(who.Min(s => s.body.yMin), 0f, H * 0.45f),
            Mathf.Clamp(who.Max(s => s.body.xMax), W * 0.55f, W), Mathf.Clamp(who.Max(s => s.body.yMax), H * 0.55f, H));

        /// <summary>Põe o vão da moldura neste retângulo.</summary>
        private static void Hole(ThumbPiece p, float x0, float y0, float x1, float y1) {
            var part = 1f - ThumbArt.Sill * 2f;
            (p.x, p.y, p.tall) = ((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (y1 - y0) / (H * part));
            p.wide = p.style == Bars ? 1f : (x1 - x0) / (W * part);
        }

        /// <summary>O maior tamanho em que as letras cabem nesta largura e nesta altura.</summary>
        private static void Big(ThumbPiece p, float wide, float high) {
            p.size = 1f;
            ThumbView.Caps(p, out var top, out var foot);
            p.size = Mathf.Max(0.2f, Mathf.Min(wide / Mathf.Max(1f, ThumbView.Wide(p)), high / Mathf.Max(1f, foot - top)));
        }

        /// <summary>Embaixo e no meio. Se há pés ali, no canto da esquerda.</summary>
        private static void Clear(ThumbPiece p, Rect body, float y, float edge) {
            ThumbView.Caps(p, out var top, out var foot);
            var half = ThumbView.Wide(p) * 0.5f;
            p.x = body.yMax + 50f < y - (foot - top) * 0.5f ? W * 0.5f : Mathf.Max(60f, edge) + half;
            Middle(p, y);
        }

        /// <summary>O meio das maiúsculas nesta altura: cada letra tem um espaço diferente em cima e embaixo.</summary>
        private static void Middle(ThumbPiece p, float y) {
            ThumbView.Caps(p, out var top, out var foot);
            p.y = y - (top + foot) * 0.5f;
        }
    }

    public static partial class Thumb {
        /// <summary>As peças mudaram de lugar sozinhas, para encostar no corpo. Não é um passo a desfazer.</summary>
        internal static void Settled(IEnumerable<ThumbPiece> moved) {
            foreach (var p in moved) p.stamp = ++_count;
            Changed();
            Store();
        }
    }
}
