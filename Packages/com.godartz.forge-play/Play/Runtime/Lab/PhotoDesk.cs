using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Um assunto da edição na gaveta: as opções em quadros, com a foto de agora em cada um, e as barras embaixo.
    /// Mirar numa opção mostra na foto; clicar aplica.
    /// </summary>
    internal sealed class PhotoDesk : IDisposable {
        /// <summary>A largura da imagem de um quadro.</summary>
        public const float Shot = 196f;
        private const float Side = 40f, Wide = Shot + 20f, Tall = 212f, StepX = Wide + 12f, StepY = Tall + 12f, Rest = 0.12f, Under = 8f + Rows * StepY;
        // Rolando aparece um pedaço de uma linha a mais.
        private const int Columns = 4, Rows = 3, Pool = Columns * (Rows + 1), Bars = 3;

        private sealed class Card {
            public VisualElement box, shot;
            public EditChoice choice;
            public int slot = -1;
        }

        private sealed class Sheet {
            public VisualElement strip;
            public Card[] cards;
            public float at;
            public int first;
            public int Last => Mathf.Max(0, (cards.Length + Columns - 1) / Columns - Rows);
        }

        private readonly WallPage _page;
        private readonly StudioModel _model;
        private readonly PhotoEdit _edit;
        private readonly VisualElement _root, _view, _up, _down, _fine;
        private readonly Label _note, _more, _empty;
        private readonly WallRow[] _bars = new WallRow[Bars];
        private readonly Knob[] _shown = new Knob[Bars];
        private readonly Dictionary<EditTopic, Sheet> _sheets = new Dictionary<EditTopic, Sheet>();
        private readonly RenderTexture[] _pool = new RenderTexture[Pool];
        private readonly Card[] _owner = new Card[Pool];
        private readonly bool[] _fresh = new bool[Pool];
        private EditTopic _open;
        private int _knob, _turn;
        private Card _over;
        private float _overAt, _renewAt;

        public PhotoDesk(StudioModel model, WallPage page, VisualElement parent) {
            _model = model;
            _edit = model.Edit;
            _page = page;
            _root = WallPage.Area(parent, 0f, 0f, 980f, 1180f, WallPage.Back);
            _view = WallPage.Area(_root, Side, 8f, Columns * StepX - 12f, Rows * StepY - 12f, Color.clear);
            _view.style.overflow = Overflow.Hidden;
            _note = WallPage.Line(_root, "", 26f, Side, Under, 500f, 64f);
            _note.style.color = WallPage.Dim;
            _note.style.whiteSpace = WhiteSpace.Normal;
            _more = Small(560f, 224f, "", "As outras barras deste assunto", () => _knob = _knob + Bars < _open.knobs().Length ? _knob + Bars : 0);
            _up = Small(796f, 66f, "▲", "Opções de cima. A roda também rola", () => Slide(-1)).parent;
            _down = Small(874f, 66f, "▼", "Mais opções. A roda também rola", () => Slide(1)).parent;
            _fine = WallPage.Titled(_root, "Ajuste fino", 20f, Under + 76f, 940f, 60f + Bars * WallRow.Tall);
            for (var i = 0; i < Bars; i++) _bars[i] = new WallRow(page, _root, Side, Under + 126f + i * WallRow.Tall);
            _empty = WallPage.Line(_root, "", 30f, Side, Under + 90f, 900f, 90f);
            _empty.style.whiteSpace = WhiteSpace.Normal;
            WallPage.Show(_root, false);
        }

        private Label Small(float x, float width, string text, string hint, Action click) => _page.Button(_root, ref x, text, hint, click, Under, width, 60f, 26f);

        private Sheet Make(EditTopic t) {
            var r = new Sheet { strip = WallPage.Area(_view, 0f, 0f, Columns * StepX, (t.choices.Length + Columns - 1) / Columns * StepY, Color.clear), cards = new Card[t.choices.Length] };
            for (var i = 0; i < t.choices.Length; i++) {
                var c = t.choices[i];
                var card = r.cards[i] = new Card { choice = c };
                card.shot = _page.Card(r.strip, i % Columns * StepX, i / Columns * StepY, Wide, Tall, c.name, null, c.note, () => { _edit.Pick(t, c); _knob = 0; }, c.on, null);
                card.box = card.shot.parent;
                card.box.Q<Label>().style.fontSize = c.name.Length > 16 ? 21f : c.name.Length > 12 ? 24f : 28f;
                _page.Last.wheel = way => Slide(way > 0f ? -1 : 1);
            }
            return r;
        }

        // Folha ----------------------------------------------------------------------------

        /// <summary>Abre um assunto. Null guarda tudo, sem deixar nada experimentado pela metade.</summary>
        public void Open(EditTopic t) {
            if (_open == t) return;
            _edit.EndPeek();
            if (_open != null) WallPage.Show(_sheets[_open].strip, false);
            _open = t;
            _knob = 0;
            _over = null;
            WallPage.Show(_root, t != null);
            for (var i = 0; i < Pool; i++) { _owner[i] = null; _fresh[i] = false; }
            foreach (var s in _sheets.Values) foreach (var c in s.cards) c.slot = -1;
            if (t == null) { Unwatch(); return; }
            if (!_sheets.TryGetValue(t, out var r)) _sheets[t] = r = Make(t);
            WallPage.Show(r.strip, true);
            // Já aberta no que está em uso.
            var on = Array.FindIndex(r.cards, c => c.choice.on != null && c.choice.on());
            r.at = r.first = Mathf.Clamp(Mathf.Max(0, on) / Columns - 1, 0, r.Last);
            if (t.name == "Moldura") Thumb.Select(null);
            Lay();
        }

        internal void OpenTopic(string topic) => Open(_edit.Topics.FirstOrDefault(t => t.name == topic));

        internal void Slide(int by) {
            if (_open == null) return;
            var r = _sheets[_open];
            r.first = Mathf.Clamp(r.first + by, 0, r.Last);
        }

        /// <summary>Só o que está à vista existe para o clique, para a miniatura e para o desenho.</summary>
        private void Lay() {
            var r = _sheets[_open];
            r.at = Mathf.Abs(r.at - r.first) < 0.01f ? r.first : Mathf.Lerp(r.at, r.first, 1f - Mathf.Exp(-14f * Mathf.Min(Time.unscaledDeltaTime, 0.05f)));
            r.strip.style.top = -r.at * StepY;
            for (var i = 0; i < r.cards.Length; i++) {
                var c = r.cards[i];
                var row = i / Columns;
                var seen = row > r.at - 1f && row < r.at + Rows;
                WallPage.Show(c.box, seen);
                if (!seen) { c.slot = -1; continue; }
                if (c.choice.draw != null && c.shot.childCount == 0) {
                    if (c.choice.mini == null) c.shot.style.backgroundColor = new Color(0.3f, 0.31f, 0.36f);
                    c.choice.draw(c.shot);
                }
                if (c.choice.mini == null || c.slot >= 0) continue;
                // A imagem de quem saiu da vista passa para quem entrou.
                c.slot = i % Pool;
                if (_owner[c.slot] != null && _owner[c.slot] != c) _owner[c.slot].slot = -1;
                _owner[c.slot] = c;
                _fresh[c.slot] = false;
                if (_pool[c.slot] == null) _pool[c.slot] = new RenderTexture(240, 180, 0, RenderTextureFormat.ARGB32) { name = "Forge miniatura da gaveta" };
                c.shot.style.backgroundImage = Background.FromRenderTexture(_pool[c.slot]);
                c.shot.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }
            WallPage.Show(_up, r.Last > 0);
            WallPage.Show(_down, r.Last > 0);
        }

        /// <summary>A cada foto ao vivo: as que faltam, quatro por vez, e depois duas.</summary>
        private void Paint(RenderTexture small, FinishLens lens) {
            var left = 4;
            for (var i = 0; i < Pool && left > 0; i++) if (_owner[i]?.slot == i && !_fresh[i]) { Print(i, small, lens); left--; }
            for (var n = 0; n < Pool && left > 2; n++) {
                _turn = (_turn + 1) % Pool;
                if (_owner[_turn]?.slot != _turn) continue;
                Print(_turn, small, lens);
                left--;
            }
        }

        private void Print(int slot, RenderTexture small, FinishLens lens) {
            var f = _owner[slot].choice.mini();
            var from = small;
            RenderTexture soft = null;
            var stacked = f.Stacked;
            var tinted = stacked ? RenderTexture.GetTemporary(small.width, small.height, 0, RenderTextureFormat.DefaultHDR) : _pool[slot];
            if (f.blur > 0) {
                soft = RenderTexture.GetTemporary(small.width, small.height, 0, RenderTextureFormat.DefaultHDR);
                lens.Blur(small, soft, f, _model.Camera.Focus);
                from = soft;
            }
            lens.Color(from, tinted, f, 0f);
            if (stacked) {
                lens.Stack(tinted, _pool[slot], f, 0f, Studio.Look.bars);
                RenderTexture.ReleaseTemporary(tinted);
            }
            if (soft != null) RenderTexture.ReleaseTemporary(soft);
            _fresh[slot] = true;
            _owner[slot].shot.MarkDirtyRepaint();
        }

        // Quadro ---------------------------------------------------------------------------

        /// <summary>Chamado com a página da gaveta já em dia e a foto à vista.</summary>
        public void Tick() {
            if (_open == null) return;
            _model.Camera.Minis = _open.Photo ? Paint : (Action<RenderTexture, FinishLens>)null;
            _model.Camera.MinisDeep = _open.name == "Desfoque";
            _model.Camera.MinisMask = _open.name == "Somar";
            Lay();
            var r = _sheets[_open];
            if (_open.renew != null && Time.unscaledTime > _renewAt) {
                _renewAt = Time.unscaledTime + 1f;
                if (_open.renew()) foreach (var c in r.cards) foreach (var e in c.shot.Children()) e.MarkDirtyRepaint();
            }
            Card over = null;
            foreach (var c in r.cards) if (_page.Hovering(c.box)) over = c;
            if (over != _over) { _over = over; _overAt = Time.unscaledTime; if (over == null) _edit.Peek(null); }
            // Passar por cima correndo não pisca a foto.
            if (over != null && Time.unscaledTime - _overAt > Rest) _edit.Peek(over.choice);

            var knobs = _open.knobs();
            if (_knob >= knobs.Length) _knob = 0;
            for (var i = 0; i < Bars; i++) {
                var k = _knob + i < knobs.Length ? knobs[_knob + i] : null;
                // Trocar a barra no meio do arrasto passaria o valor para outra.
                if (k != _shown[i] && !_page.Holding) _bars[i].Use(_shown[i] = k);
                _bars[i].Paint();
            }
            WallPage.Set(_note, _open.note);
            WallPage.Show(_empty, knobs.Length == 0);
            WallPage.Show(_fine, knobs.Length > 0);
            _fine.style.height = 60f + Mathf.Min(Bars, knobs.Length - _knob) * WallRow.Tall;
            if (knobs.Length == 0) WallPage.Set(_empty, _open.name == "Ícones" || _open.name == "No rosto" ? "Clique numa peça da foto para mudar tamanho, cor e contorno. O X vermelho apaga." : "Escolha um acima e as barras dele aparecem aqui.");
            WallPage.Show(_more.parent, knobs.Length > Bars);
            if (knobs.Length > Bars) WallPage.Set(_more, $"Mais barras {_knob / Bars + 1}/{(knobs.Length + Bars - 1) / Bars}");
        }

        /// <summary>A foto ou a gaveta saiu de vista: nada fica experimentado nem gastando.</summary>
        public void Unwatch() {
            _edit.EndPeek();
            _over = null;
            _model.Camera.Minis = null;
        }

        public void Dispose() {
            _model.Camera.Minis = null;
            foreach (var t in _pool) if (t != null) { t.Release(); Object.Destroy(t); }
        }
    }
}
