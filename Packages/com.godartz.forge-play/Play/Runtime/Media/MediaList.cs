using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A fila do player, na frente do vídeo: o que toca, o que vem depois, a ordem e o que sai.</summary>
    internal sealed class MediaList {
        private const int Rows = 7;
        private const float Top = 132f, Step = 130f;
        private static readonly Color Lit = new Color(0.9f, 0.22f, 0.21f, 0.28f);

        private sealed class Row {
            public VisualElement box, image, up;
            public Label blank, name, about;
        }

        private readonly MediaPlayer _media;
        private readonly VisualElement _box, _turn;
        private readonly Label _where, _empty, _clear;
        private readonly Row[] _rows = new Row[Rows];
        private int _from;
        private float _sureUntil;

        public MediaList(WallPage page, MediaPlayer media, Action close) {
            _media = media;
            _box = WallPage.Area(page.Root, 0f, 0f, MediaStage.PageWidth, MediaStage.CoverHeight, new Color(0.05f, 0.045f, 0.055f));
            WallPage.Line(_box, "Fila", 54f, 40f, 24f, 300f, 80f, FontStyle.Bold);
            _turn = WallPage.Area(_box, 1000f, 28f, 300f, 76f, Color.clear);
            var x = 0f;
            page.Button(_turn, ref x, "‹", "Página anterior. A roda também troca", () => Turn(1f), 0f, 80f, 76f, 44f);
            _where = WallPage.Put(_turn, ScreenUi.Text("", 30f), 80f, 0f, 140f, 76f);
            x = 220f;
            page.Button(_turn, ref x, "›", "Próxima página. A roda também troca", () => Turn(-1f), 0f, 80f, 76f, 44f);
            x = 1340f;
            _clear = page.Button(_box, ref x, "", "Tira tudo da fila. Nenhum arquivo é apagado", Clear, 28f, 330f, 76f, 30f);
            page.Button(_box, ref x, "Fechar", "Voltar para o vídeo", close, 28f, 190f, 76f, 30f);
            _empty = WallPage.Put(_box, ScreenUi.Text("A fila está vazia.\nCole um link na barra embaixo da tela.", 42f), 260f, 420f, 1400f, 200f);
            _empty.style.color = WallPage.Dim;

            for (var i = 0; i < Rows; i++) {
                var k = i;
                var r = _rows[i] = new Row { box = WallPage.Area(_box, 40f, Top + i * Step, 1840f, 120f, Color.clear) };
                ScreenUi.Round(r.box, 14f);
                var spot = page.Add(r.box, "Tocar esta", () => { MediaQueue.Choose(_from + k, true); close(); });
                spot.rest = () => _from + k == MediaQueue.Index ? Lit : new Color(1f, 1f, 1f, 0.05f);
                spot.wheel = Turn;
                r.image = WallPage.Area(r.box, 14f, 10f, 178f, 100f, new Color(1f, 1f, 1f, 0.06f));
                ScreenUi.Round(r.image, 8f);
                r.image.style.overflow = Overflow.Hidden;
                r.image.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                r.image.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                r.image.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
                r.blank = WallPage.Put(r.image, ScreenUi.Text("", 28f, FontStyle.Bold), 0f, 0f, 178f, 100f);
                r.blank.style.color = WallPage.Dim;
                r.name = WallPage.Line(r.box, "", 38f, 220f, 12f, 1330f, 54f, FontStyle.Bold);
                r.about = WallPage.Line(r.box, "", 28f, 220f, 64f, 1330f, 42f);
                x = 1590f;
                r.up = page.Button(r.box, ref x, Glyph.Up, "Subir na fila", () => MediaQueue.Raise(_from + k), 11f).parent;
                page.Last.wheel = Turn;
                page.Button(r.box, ref x, Glyph.Close, "Tirar da fila. Nenhum arquivo é apagado", () => MediaQueue.Remove(_from + k), 11f);
                page.Last.wheel = Turn;
            }
        }

        /// <summary>O que escrever no lugar de uma miniatura que não existe.</summary>
        internal static string Badge(MediaItem i) => i.OnSite ? WebSites.Of(i.at) : i.Extension.TrimStart('.').ToUpperInvariant() is { Length: > 0 } e ? e : "LINK";

        /// <summary>Abre na página do que está tocando.</summary>
        public void Open() { _from = MediaQueue.Index / Rows * Rows; _sureUntil = 0f; }

        private void Turn(float way) => _from = Mathf.Clamp(_from - (int)Mathf.Sign(way) * Rows, 0, Mathf.Max(0, (MediaQueue.Items.Count - 1) / Rows * Rows));

        /// <summary>O primeiro clique pergunta, o segundo esvazia.</summary>
        private void Clear() {
            if (Time.unscaledTime < _sureUntil) { _sureUntil = 0f; MediaQueue.Clear(); }
            else _sureUntil = Time.unscaledTime + 4f;
        }

        public void Paint(bool on) {
            WallPage.Show(_box, on);
            if (!on) return;
            var all = MediaQueue.Items;
            _from = Mathf.Min(_from, Mathf.Max(0, (all.Count - 1) / Rows * Rows));
            WallPage.Show(_empty, all.Count == 0);
            WallPage.Show(_clear.parent, all.Count > 0);
            WallPage.Set(_clear, Time.unscaledTime < _sureUntil ? "Esvaziar mesmo?" : "Esvaziar a fila");
            WallPage.Show(_turn, all.Count > Rows);
            WallPage.Set(_where, $"{_from / Rows + 1} de {(all.Count - 1) / Rows + 1}");
            for (var i = 0; i < Rows; i++) {
                var r = _rows[i];
                var at = _from + i;
                WallPage.Show(r.box, at < all.Count);
                if (at >= all.Count) continue;
                var item = all[at];
                var art = YouTube.Thumb(item);
                if (r.image.style.backgroundImage.value.texture != art) r.image.style.backgroundImage = art;
                WallPage.Set(r.blank, art == null ? Badge(item) : "");
                WallPage.Set(r.name, at + 1 + ". " + item.Name);
                WallPage.Set(r.about, item == _media.Item ? item.About + " · " + _media.Status : item.About);
                WallPage.Show(r.up, at > 0);
            }
        }
    }
}
