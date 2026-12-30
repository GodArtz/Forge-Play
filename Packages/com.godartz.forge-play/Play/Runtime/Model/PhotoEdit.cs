using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A parte da foto que uma edição muda. Desfazer volta só ela.</summary>
    internal enum EditPart { Finish, Look, Thumb, Camera, Pose, Shot, Mix, All }

    /// <summary>Uma opção da fita: um filtro, uma luz, uma moldura.</summary>
    internal sealed class EditChoice {
        public string name, note;
        public Glyph glyph;
        /// <summary>Null: não fica acesa, só acontece.</summary>
        public Func<bool> on;
        public Action click;
        /// <summary>Mostra sem aplicar e devolve o que desfaz. Null: nada a experimentar.</summary>
        public Func<Action> peek;
        /// <summary>O acabamento que a miniatura mostra em cima da foto de agora.</summary>
        public Func<PhotoFinish> mini;
        /// <summary>Um desenho por cima da miniatura, feito uma vez.</summary>
        public Action<VisualElement> draw;
    }

    /// <summary>Um assunto, com a sua fita e as suas barras.</summary>
    internal sealed class EditTopic {
        public string name, note;
        public Glyph glyph;
        public EditPart part;
        public EditChoice[] choices;
        public Func<Knob[]> knobs;
        /// <summary>De vez em quando, com o assunto aberto. Verdadeiro: os desenhos mudaram.</summary>
        public Func<bool> renew;
        /// <summary>As miniaturas são a foto ao vivo.</summary>
        public bool Photo => choices[0].mini != null;
    }

    /// <summary>
    /// A edição da foto do estúdio. Os botões em volta da foto, o menu R e a janela usam as mesmas listas daqui.
    /// </summary>
    public sealed class PhotoEdit {
        private const int Most = 40;
        private const float Together = 1.2f;

        private readonly StudioModel _model;
        private readonly List<(EditPart part, Action back)> _past = new List<(EditPart, Action)>(), _next = new List<(EditPart, Action)>();
        private string _what;
        private float _when;
        private int _effect, _layer, _marked = -1;
        private bool _stepping;
        private EditChoice _peeked;
        private Action _restore;

        internal EditTopic[] Topics { get; }
        public bool CanUndo => _past.Count > 0;
        public bool CanRedo => _next.Count > 0;

        internal PhotoEdit(StudioModel model) {
            _model = model;
            // As peças mudadas na aba Camadas entram no mesmo Desfazer da foto.
            Thumb.Touched = what => { if (Studio.Inside && !_stepping && _marked != Time.frameCount) Mark(EditPart.Thumb, what); };
            Topics = new[] { Filters(), Blurs(), Glows(), Lights(), Effects(), Lines(), Arts(), Themes(), Frames(), Icons(), Faces(), Shots(), Stack() };
        }

        // Desfazer -------------------------------------------------------------------------

        private Action Capture(EditPart part) {
            switch (part) {
                case EditPart.Finish: { var was = JsonUtility.ToJson(Finish.Now); return () => Finish.Now = JsonUtility.FromJson<PhotoFinish>(was); }
                case EditPart.Look: { var (look, sky) = (JsonUtility.ToJson(Studio.Look), Skies.Now); return () => Studio.Recall(look, sky); }
                case EditPart.Thumb: { var (all, on) = (Thumb.Snapshot(), Thumb.On); return () => { Thumb.Recall(all); Thumb.On = on; }; }
                case EditPart.Camera: return _model.Camera.Keep();
                // Pose e câmera de uma vez, com o elenco inteiro.
                case EditPart.Shot: return _model.KeepShot();
                case EditPart.Mix: return _model.KeepMix();
                case EditPart.All: return _model.KeepEverything();
                default: return _model.Team != null ? _model.KeepAll() : _model.KeepPose();
            }
        }

        /// <summary>Antes de mudar. O que se faz de uma vez só, como arrastar uma barra, volta de uma vez só.</summary>
        internal void Mark(EditPart part, string what = null) {
            EndPeek();
            _marked = Time.frameCount;
            var again = what != null && what == _what && Time.unscaledTime - _when < Together;
            _what = what;
            _when = Time.unscaledTime;
            if (again) return;
            if (part == EditPart.Camera) _model.Camera.Touched();
            _past.Add((part, Capture(part)));
            if (_past.Count > Most) _past.RemoveAt(0);
            _next.Clear();
        }

        public void Undo() => Step(_past, _next);
        public void Redo() => Step(_next, _past);

        private void Step(List<(EditPart part, Action back)> from, List<(EditPart, Action)> to) {
            EndPeek();
            _what = null;
            if (from.Count == 0) { _model.Say(from == _past ? "Nada a desfazer na edição da foto" : "Nada a refazer"); return; }
            var (part, back) = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add((part, Capture(part)));
            _stepping = true;
            try { back(); } finally { _stepping = false; }
        }

        internal void Forget() {
            EndPeek();
            _past.Clear();
            _next.Clear();
            _what = null;
            _effect = 0;
            _layer = 0;
        }

        // Experimentar ---------------------------------------------------------------------

        /// <summary>A mira está nesta opção: a foto mostra como ficaria. Null: a mira saiu.</summary>
        internal void Peek(EditChoice c) {
            if (c == _peeked) return;
            EndPeek();
            _peeked = c;
            _restore = c?.peek?.Invoke();
        }

        internal bool Peeking => _restore != null;

        internal void EndPeek() {
            var back = _restore;
            _restore = null;
            _peeked = null;
            back?.Invoke();
        }

        internal void Pick(EditTopic t, EditChoice c) {
            if (!Studio.Inside) return;
            Mark(t.part);
            c.click();
            // A mira continua em cima: já aplicada, não há o que experimentar.
            _peeked = c;
        }

        /// <summary>Apaga a peça escolhida na foto.</summary>
        public void Erase() {
            if (Thumb.Selected is not { } p) return;
            Mark(EditPart.Thumb);
            Thumb.Erase();
            _model.Say(p.Title + ": apagado. Desfazer traz de volta");
        }

        // Voltar ao original ---------------------------------------------------------------

        public void ToggleCompare() {
            Finish.Compare = !Finish.Compare;
            if (Finish.Compare) _model.Say(Finish.Now.Any ? "À esquerda, sem filtro nem efeito. À direita, com eles" : "Escolha um filtro ou efeito para comparar");
        }

        /// <summary>Tira filtro, desfoque, brilho e efeitos. Pose, câmera, luz e moldura ficam.</summary>
        public void Clean() {
            if (!Finish.Now.Any) { _model.Say("A foto já está sem filtro nem efeito"); return; }
            Mark(EditPart.Finish);
            Finish.Now = new PhotoFinish();
        }

        public void OriginalCamera() {
            Mark(EditPart.Camera);
            _model.Camera.Fit(_model.Camera.Frame);
            _model.Say("Câmera original");
        }

        public void OriginalPose() {
            if (!_model.Present) { _model.Say("Posicione a cópia primeiro"); return; }
            Mark(EditPart.Pose);
            _model.NaturalPose();
            _model.Say("Pose original: em pé, sem ajuste à mão");
        }

        // Listas ---------------------------------------------------------------------------

        private Knob Marked(EditPart part, Knob k) => new Knob {
            name = k.name, unit = k.unit, tip = k.tip, min = k.min, max = k.max, normal = k.normal, step = k.step, get = k.get, on = k.on, turn = k.turn, text = k.text,
            set = v => { if (Mathf.Approximately(v, k.get())) return; Mark(part, k.name); k.set(v); }, home = k.home ?? (() => k.normal)
        };

        private Knob[] Bars(EditPart part, params Knob[] all) => Array.ConvertAll(all, k => Marked(part, k));

        private static string Percent(float v) => Mathf.RoundToInt(v * 100f) + "%";

        private static Knob Part(string name, float min, float max, float normal, Func<PhotoFinish, float> get, Action<PhotoFinish, float> set, string tip) => new Knob {
            name = name, min = min, max = max, normal = normal, step = 0.05f, text = Percent, tip = tip, get = () => get(Finish.Now), set = v => set(Finish.Now, v)
        };

        private static Action Try(Action<PhotoFinish> change) {
            Finish.Trying = Finish.Now.With(change);
            return () => Finish.Trying = null;
        }

        private EditTopic Filters() {
            var bars = Bars(EditPart.Finish, Part("Força do filtro", 0f, 1f, 1f, f => f.filterPower, (f, v) => f.filterPower = v, "Quanto do filtro entra na foto"),
                Part("Cor", -1f, 1f, 0f, f => f.color, (f, v) => f.color = v, "Menos chega ao preto e branco"), Part("Contraste", -0.6f, 0.8f, 0f, f => f.contrast, (f, v) => f.contrast = v, "Diferença entre claro e escuro"),
                Part("Quente ou frio", -1f, 1f, 0f, f => f.warm, (f, v) => f.warm = v, "Mais puxa para o laranja, menos para o azul"));
            return new EditTopic {
                name = "Filtros", note = "Cor da foto inteira, em um clique", glyph = Glyph.Filter, part = EditPart.Finish, knobs = () => bars,
                choices = Finish.Filters.Select((s, i) => {
                    void Set(PhotoFinish f) { f.filter = i; if (f.filterPower < 0.05f) f.filterPower = 1f; }
                    return new EditChoice { name = s.name, note = s.note, glyph = Glyph.Filter, on = () => Finish.Now.filter == i, click = () => Set(Finish.Now), peek = () => Try(Set), mini = () => Finish.Now.With(Set) };
                }).ToArray()
            };
        }

        private EditTopic Blurs() {
            var bars = Bars(EditPart.Finish, Part("Força do desfoque", 0f, 1f, 0.5f, f => f.blurPower, (f, v) => f.blurPower = v, "Quanto sai de foco"),
                Part("Altura da faixa nítida", 0f, 1f, 0.5f, f => f.focusY, (f, v) => f.focusY = v, "Só na Miniatura: 0% embaixo, 100% em cima"));
            return new EditTopic {
                name = "Desfoque", note = "Fundo macio, miniatura, zoom e movimento", glyph = Glyph.Drop, part = EditPart.Finish, knobs = () => bars,
                choices = Finish.Blurs.Select((b, i) => {
                    void Set(PhotoFinish f) { f.blur = i; if (f.blurPower < 0.05f) f.blurPower = 0.5f; }
                    return new EditChoice { name = b.name, note = b.note, glyph = Glyph.Drop, on = () => Finish.Now.blur == i, click = () => Set(Finish.Now), peek = () => Try(Set), mini = () => Finish.Now.With(Set) };
                }).ToArray()
            };
        }

        private EditTopic Glows() {
            var bars = Bars(EditPart.Finish, Part("Força do brilho", 0f, 1f, 0.5f, f => f.glowPower, (f, v) => f.glowPower = v, "Quanto brilha em volta do que é claro"))
                .Concat(Bars(EditPart.Look, Studio.PictureKnobs[0], Studio.PictureKnobs[1])).ToArray();
            return new EditTopic {
                name = "Brilho", note = "Véu, estrelas, risco de cinema e claridade", glyph = Glyph.Shine, part = EditPart.Finish, knobs = () => bars,
                choices = Finish.Glows.Select((g, i) => {
                    void Set(PhotoFinish f) { f.glow = i; if (f.glowPower < 0.05f) f.glowPower = 0.5f; }
                    return new EditChoice { name = g.name, note = g.note, glyph = Glyph.Shine, on = () => Finish.Now.glow == i, click = () => Set(Finish.Now), peek = () => Try(Set), mini = () => Finish.Now.With(Set) };
                }).ToArray()
            };
        }

        private EditTopic Effects() {
            var bars = Finish.Effects.Select((e, i) => Marked(EditPart.Finish, Part(e.name, 0f, 1f, 0.5f, f => f.power[i], (f, v) => f.power[i] = v, e.note))).ToArray();
            for (var i = 0; i < bars.Length; i++) {
                var bit = 1 << i;
                bars[i].on = () => (Finish.Now.fx & bit) != 0;
                bars[i].turn = _ => { Mark(EditPart.Finish); Finish.Now.fx ^= bit; };
            }
            return new EditTopic {
                name = "Efeitos", note = "Vários ao mesmo tempo, cada um com a sua força", glyph = Glyph.Magic, part = EditPart.Finish, knobs = () => new[] { bars[_effect] }.Concat(bars.Where((b, i) => i != _effect && Finish.Now.Has(i))).ToArray(),
                choices = Finish.Effects.Select((e, i) => {
                    void Set(PhotoFinish f) { f.fx |= 1 << i; if (f.power[i] < 0.05f) f.power[i] = 0.5f; }
                    return new EditChoice {
                        name = e.name, note = e.note + ". Clique de novo para tirar", glyph = Glyph.Magic, on = () => Finish.Now.Has(i),
                        click = () => { _effect = i; if (Finish.Now.Has(i)) Finish.Now.fx &= ~(1 << i); else Set(Finish.Now); },
                        peek = () => Finish.Now.Has(i) ? null : Try(Set), mini = () => Finish.Now.With(Set)
                    };
                }).ToArray()
            };
        }

        /// <summary>O filtro da pilha que as barras mudam. Null: a pilha está vazia.</summary>
        private FilterLayer Layer => Finish.Now.layers.Count == 0 ? null : Finish.Now.layers[Mathf.Clamp(_layer, 0, Finish.Now.layers.Count - 1)];

        private Knob[] LayerKnobs(FilterKind k, int count) {
            float Say(Func<FilterLayer, float> of) => Layer is { } l ? of(l) : 0f;
            Knob One(string name, float max, float normal, Func<FilterLayer, float> get, Action<FilterLayer, float> set, string tip, Func<float, string> text = null) => new Knob {
                name = name, max = max, normal = normal, step = text == Percent ? 0.05f : max > 100f ? 5f : 1f, unit = max > 100f ? "°" : "", tip = tip, text = text, get = () => Say(get), set = v => { if (Layer is { } l) set(l, v); }
            };
            string Of(string[] all, float v) => all[Mathf.Clamp(Mathf.RoundToInt(v), 0, all.Length - 1)];
            var n = k.New();
            var all = new List<Knob>();
            if (count > 1) all.Add(new Knob {
                name = "Filtro que você ajusta", min = 1f, max = count, normal = count, step = 1f, tip = "1 é o de baixo. As outras barras mudam só este",
                get = () => Mathf.Clamp(_layer, 0, count - 1) + 1, set = v => _layer = Mathf.RoundToInt(v) - 1, home = () => Mathf.Clamp(_layer, 0, count - 1) + 1,
                text = v => Mathf.Clamp(Mathf.RoundToInt(v) - 1, 0, Finish.Now.layers.Count - 1) is var at && at >= 0 ? at + 1 + ": " + FilterStack.Named(Finish.Now.layers[at]) : ""
            });
            void Add(Knob knob) => all.Add(Marked(EditPart.Finish, knob));
            Add(One("Onde vale", 2f, (float)k.area, l => l.area, (l, v) => l.area = Mathf.RoundToInt(v), "Na foto toda, só no fundo ou só no personagem", v => Of(FilterKind.Areas, v)));
            Add(One("Força do filtro", 1f, n.power, l => l.power, (l, v) => l.power = v, "Em 0% ele some", Percent));
            if (k.size != null) Add(One(k.size, 1f, 0.5f, l => l.size, (l, v) => l.size = v, k.note, Percent));
            if (k.more != null) Add(One(k.more, 1f, n.more, l => l.more, (l, v) => l.more = v, k.note, Percent));
            if (k.turn != null) Add(One(k.turn, 180f, n.turn, l => l.turn, (l, v) => l.turn = v, "Para que lado ele aponta"));
            if (k.tint != null) {
                Add(One(k.tint, 360f, n.tint.h * 360f, l => l.tint.h * 360f, (l, v) => l.tint.h = v / 360f, "0 vermelho, 120 verde, 240 azul. Sem saturação ela é branca, cinza ou preta"));
                Add(One("Saturação da cor", 1f, n.tint.s, l => l.tint.s, (l, v) => l.tint.s = v, "Em 0% não há cor", Percent));
                Add(One("Claridade da cor", 1f, n.tint.v, l => l.tint.v, (l, v) => l.tint.v = v, "Em 0% ela é preta", Percent));
            }
            if (k.Blendable) Add(One("Mistura", 3f, n.blend, l => l.blend, (l, v) => l.blend = Mathf.RoundToInt(v), "Como a textura entra na foto: por cima, escurecendo, clareando ou como luz suave", v => Of(FilterKind.Blends, v)));
            if (count > 1) Add(new Knob {
                name = "Lugar na pilha", min = 1f, max = count, normal = count, step = 1f, tip = "O de cima muda tudo o que está embaixo dele", get = () => Mathf.Clamp(_layer, 0, count - 1) + 1, home = () => Mathf.Clamp(_layer, 0, count - 1) + 1,
                set = v => { var at = Mathf.Clamp(_layer, 0, Finish.Now.layers.Count - 1); _layer = FilterStack.Move(Finish.Now, at, Mathf.RoundToInt(v) - 1 - at); }
            });
            return all.ToArray();
        }

        private EditTopic Stack() {
            var bars = new Dictionary<(int, int), Knob[]>();
            var mixes = FilterMix.All.Select(m => new EditChoice {
                name = m.name, note = m.note + ". Troca os filtros somados por estes. Clique de novo para tirar", glyph = Glyph.Stack, on = () => m.On(Finish.Now),
                click = () => { if (m.On(Finish.Now)) Finish.Now.layers.Clear(); else m.Set(Finish.Now); _layer = Finish.Now.layers.Count - 1; },
                peek = () => m.On(Finish.Now) ? null : Try(m.Set), mini = () => Finish.Now.With(m.Set)
            });
            var kinds = FilterKind.All.Select(k => {
                void Put(PhotoFinish f) { if (!FilterStack.Has(f, k)) FilterStack.Add(f, k); }
                return new EditChoice {
                    name = k.name, note = k.note + ". Soma com os que já estão na foto. Clique de novo para tirar", glyph = k.shelf == FilterKind.Blurs ? Glyph.Drop : k.shelf == FilterKind.Colors ? Glyph.Palette : Glyph.Magic,
                    on = () => FilterStack.Has(Finish.Now, k), mini = () => Finish.Now.With(Put), peek = () => FilterStack.Has(Finish.Now, k) ? null : Try(Put),
                    click = () => {
                        if (FilterStack.Has(Finish.Now, k)) FilterStack.Drop(Finish.Now, k);
                        else if (FilterStack.Add(Finish.Now, k) < 0) { _model.Say($"Cabem até {FilterStack.Most} filtros. Tire um para pôr outro"); return; }
                        _layer = Finish.Now.layers.Count - 1;
                    }
                };
            });
            return new EditTopic {
                name = "Somar", note = "Filtros que somam, na foto toda, no fundo ou em quem posa", glyph = Glyph.Stack, part = EditPart.Finish, choices = mixes.Concat(kinds).ToArray(),
                knobs = () => {
                    if (Layer?.Kind is not { } k) return Array.Empty<Knob>();
                    var key = (k.id, Finish.Now.layers.Count);
                    return bars.TryGetValue(key, out var had) ? had : bars[key] = LayerKnobs(k, key.Count);
                }
            };
        }

        private EditTopic Lines() {
            string High(float v) => (v * 100f).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + "%";
            Knob Wide(string name, float max, float normal, Func<PhotoFinish, float> get, Action<PhotoFinish, float> set, string tip) => new Knob {
                name = name, min = 0f, max = max, normal = normal, step = 0.001f, text = High, tip = tip, get = () => get(Finish.Now), set = v => set(Finish.Now, v)
            };
            Knob Turn(string name, Func<PhotoFinish, Tint> of, string tip) => new Knob { name = name, min = 0f, max = 360f, normal = 0f, step = 5f, unit = "°", tip = tip, get = () => of(Finish.Now).h * 360f, set = v => of(Finish.Now).h = v / 360f };
            const string far = "0 vermelho, 120 verde, 240 azul. Sem saturação ela é branca, cinza ou preta";
            Knob[] one = Bars(EditPart.Finish, Wide("Grossura do contorno", 0.05f, 0.01f, f => f.lineWide, (f, v) => f.lineWide = v, "Em partes da altura da foto: a prévia e a foto salva saem iguais"),
                    Turn("Matiz da linha", f => f.lineA, far), Part("Saturação da linha", 0f, 1f, 0f, f => f.lineA.s, (f, v) => f.lineA.s = v, "Em 0% não há cor"), Part("Claridade da linha", 0f, 1f, 1f, f => f.lineA.v, (f, v) => f.lineA.v = v, "Em 0% ela é preta")),
                two = Bars(EditPart.Finish, Wide("Grossura da de fora", 0.08f, 0.006f, f => f.lineMore, (f, v) => f.lineMore = v, "A segunda linha, ou até onde o brilho vai"),
                    Turn("Matiz da de fora", f => f.lineB, far), Part("Saturação da de fora", 0f, 1f, 0f, f => f.lineB.s, (f, v) => f.lineB.s = v, "Em 0% não há cor"), Part("Claridade da de fora", 0f, 1f, 0f, f => f.lineB.v, (f, v) => f.lineB.v = v, "Em 0% ela é preta")),
                both = new[] { one[0], two[0] }.Concat(one.Skip(1)).Concat(two.Skip(1)).ToArray();
            return new EditTopic {
                name = "Contorno", note = "Linha em volta de quem posa", glyph = Glyph.Person, part = EditPart.Finish, knobs = () => Finish.Now.line == 0 ? Array.Empty<Knob>() : Finish.Now.line == (int)LineKind.One ? one : both,
                choices = LineStyle.All.Select(l => new EditChoice {
                    name = l.name, note = l.note, glyph = Glyph.Person, on = () => l.On(Finish.Now), click = () => l.Set(Finish.Now), peek = () => l.On(Finish.Now) ? null : Try(l.Set), draw = l.Sketch
                }).ToArray()
            };
        }

        private EditTopic Arts() {
            var bars = Bars(EditPart.Look, Studio.ArtKnobs);
            bool Now() => Studio.Look.back == StudioBack.Art;
            return new EditTopic {
                name = "Simples", note = "Fundo chapado, com formas ou traços. As cores ficam em Ajustes", glyph = Glyph.Picture, part = EditPart.Look,
                knobs = () => !Now() ? Array.Empty<Knob>() : bars.Where((k, i) => i < 4 ? i != 1 || StudioArt.Thick(Studio.Look.art) : StudioArt.Centered(Studio.Look.art)).ToArray(),
                choices = StudioArt.All.Select((a, i) => new EditChoice {
                    name = a.name, note = a.note, glyph = Glyph.Picture, on = () => a.On(Studio.Look), click = () => a.Set(Studio.Look),
                    draw = e => { e.style.backgroundImage = Background.FromTexture2D(StudioArt.Picture(i)); e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover); WallPage.Area(e, 0f, 0f, 0f, 0f, Color.clear); },
                    peek = () => { if (a.On(Studio.Look)) return null; var was = JsonUtility.ToJson(Studio.Look); a.Set(Studio.Look); return () => JsonUtility.FromJsonOverwrite(was, Studio.Look); }
                }).ToArray()
            };
        }

        private EditTopic Themes() {
            Knob Choice(Theme.Part part, string name, string note) => new Knob {
                name = name, min = 0f, max = 1f, normal = part == Theme.Part.Always ? 0f : 1f, step = 1f, tip = note, text = v => v > 0.5f ? "Sim" : "Não",
                get = () => (Theme.Use & part) != 0 ? 1f : 0f, set = v => Theme.Use = v > 0.5f ? Theme.Use | part : Theme.Use & ~part
            };
            // Escolher outra cor já mostra a foto com ela.
            var lead = Marked(EditPart.All, new Knob {
                name = "Cor que dá o tom", min = 0f, max = 6f, normal = 0f, step = 1f, tip = "0 é a mais viva da roupa. As outras vão da que mais aparece para a que menos aparece",
                text = v => Theme.Colors == null ? "" : v < 0.5f ? "a mais viva: " + AvatarColors.Name(Theme.Colors.main) : Mathf.RoundToInt(v) + ": " + AvatarColors.Name(Theme.Colors.main),
                get = () => Theme.Chosen && Theme.Colors != null ? Theme.Colors.mainAt + 1 : 0f,
                set = v => { Theme.Lead(Mathf.RoundToInt(v) - 1); _model.Match(Theme.Last); }
            });
            var all = new[] { lead }.Concat(Theme.Parts.Select(p => Choice(p.part, "Muda: " + p.name, p.note))).Append(Choice(Theme.Part.Always, "Combinar sempre", Theme.AlwaysNote)).ToArray();
            return new EditTopic {
                name = "Do avatar", note = "Fundo, luz e textos no tom da roupa de agora", glyph = Glyph.Magic, part = EditPart.All,
                knobs = () => { if (Theme.Colors != null) lead.max = Theme.Colors.all.Count; return all; },
                renew = () => Theme.Follow(_model.Dressed),
                choices = Theme.All.Select((t, i) => new EditChoice {
                    name = t.name, note = t.note, glyph = Glyph.Magic, on = () => Theme.On(i, Studio.Look), draw = e => Theme.Sketch(e, i),
                    click = () => { if (_model.Match(i)) _model.Say(t.name + ": a foto está nas cores do avatar"); }
                }).ToArray()
            };
        }

        private EditTopic Lights() {
            var bars = Bars(EditPart.Look, Studio.EasyKnobs[1], Studio.Sun, Studio.Ambient, Studio.Rain);
            return new EditTopic {
                name = "Luz", note = "Luzes prontas, sem mudar o fundo", glyph = Glyph.Sun, part = EditPart.Look, knobs = () => bars,
                choices = Studio.LightSets.Concat(Studio.MoreLights).Select(l => {
                    void Set() { Studio.Look.power = 1f; l.set(Studio.Look); }
                    return new EditChoice {
                        name = l.name, note = l.note, glyph = Glyph.Sun, on = () => Studio.Lit(l.set), click = Set, draw = e => LightSketch.Fill(e, l.set),
                        peek = () => { var was = JsonUtility.ToJson(Studio.Look); Set(); return () => JsonUtility.FromJsonOverwrite(was, Studio.Look); }
                    };
                }).ToArray()
            };
        }

        private EditTopic Frames() {
            ThumbPiece Frame() => Thumb.On ? Thumb.Pieces.FirstOrDefault(p => p.kind == ThumbKind.Frame) : null;
            Knob Bar(string name, float min, float max, float normal, Func<ThumbPiece, float> get, Action<ThumbPiece, float> set, string tip) => new Knob {
                name = name, min = min, max = max, normal = normal, step = 0.05f, text = Percent, tip = tip, get = () => Frame() is ThumbPiece p ? get(p) : normal, set = v => { if (Frame() is ThumbPiece p) Thumb.Edit(name, q => set(q, v), true, p); }
            };
            var bars = Bars(EditPart.Thumb, Bar("Grossura da moldura", 0.3f, 3f, 1f, p => p.thick, (p, v) => p.thick = v, "Quanto ela entra na foto"), Bar("Opacidade", 0.05f, 1f, 1f, p => p.alpha, (p, v) => p.alpha = v, "Menor deixa a foto aparecer"));
            var none = new EditChoice {
                name = "Sem moldura", note = "Tira a moldura. Textos, ícones e selos ficam", glyph = Glyph.Corners, mini = () => Finish.Now, on = () => Frame() == null, click = () => { if (Frame() is ThumbPiece p) Thumb.Remove(p); }
            };
            return new EditTopic {
                name = "Moldura", note = "Uma por vez. Cores na aba Thumbnail", glyph = Glyph.Corners, part = EditPart.Thumb, knobs = () => bars,
                choices = new[] { none }.Concat(ThumbArt.Frames.Select((n, i) => new EditChoice {
                    name = n, note = "Troca a moldura por esta. Clique de novo para tirar", glyph = Glyph.Corners, on = () => Frame()?.style == i, mini = () => Finish.Now,
                    // Desligada, a folha pode ter uma moldura esquecida: ela volta com o clique, sem sumir.
                    click = () => { if (Thumb.On || Thumb.Pieces.All(p => p.kind != ThumbKind.Frame || p.style != i)) Thumb.Add(ThumbKind.Frame, i); else Thumb.On = true; Thumb.Select(null); },
                    peek = () => Frame()?.style == i ? null : Thumb.Peek(Thumb.New(ThumbKind.Frame, i)),
                    draw = e => ThumbView.Mini(e, new[] { Thumb.New(ThumbKind.Frame, i) }, PhotoDesk.Shot)
                })).ToArray()
            };
        }

        private EditTopic Icons() {
            var all = new List<EditChoice> {
                new EditChoice { name = "Meus selos", note = "Põe os selos do que o Forge achou no seu avatar, como GoGo Loco e Face Tracking", glyph = Glyph.Stack, click = Thumb.FoundOnly, draw = e => Signs(e) },
                new EditChoice { name = "Tirar ícones", note = "Tira adesivos, imagens, marcas, formas e selos. A moldura e os textos ficam", glyph = Glyph.Trash, click = () => Thumb.RemoveKinds(ThumbKind.Sticker, ThumbKind.Mark, ThumbKind.Shape, ThumbKind.Badge, ThumbKind.Face, ThumbKind.Picture), draw = e => WallPage.Put(e, new MenuGlyph(Glyph.Trash), 71f, 48f, 54f, 54f) }
            };
            foreach (var kind in new[] { ThumbKind.Sticker, ThumbKind.Mark, ThumbKind.Shape }) {
                var names = ThumbArt.Names(kind);
                for (var i = 0; i < names.Length; i++) {
                    var k = i;
                    all.Add(new EditChoice {
                        name = names[i], note = "Põe na foto. Depois arraste; a roda aumenta", glyph = Glyph.Sticker, click = () => Thumb.Add(kind, k), peek = () => Thumb.Peek(Thumb.New(kind, k)),
                        draw = e => {
                            var p = Thumb.New(kind, k);
                            var s = ThumbArt.SizeOf(kind, k);
                            p.size = Mathf.Min(1300f / s.x, 980f / s.y);
                            ThumbView.Mini(e, new[] { p }, PhotoDesk.Shot);
                        }
                    });
                }
            }
            return new EditTopic {
                name = "Ícones", note = "Adesivos, marcas, formas e selos. Arraste na foto", glyph = Glyph.Sticker, part = EditPart.Thumb, choices = all.ToArray(),
                knobs = () => Thumb.Selected != null ? Thumb.Knobs : Array.Empty<Knob>()
            };
        }

        /// <summary>Os adesivos que moram no rosto e as imagens da pessoa.</summary>
        private EditTopic Faces() {
            var all = new List<EditChoice> {
                new EditChoice { name = "Prender no rosto", note = "A peça escolhida passa a acompanhar o rosto, ou se solta dele", glyph = Glyph.Face, on = () => Thumb.AllStuck, click = Thumb.StickChosen, draw = e => WallPage.Put(e, new MenuGlyph(Glyph.Face), 71f, 48f, 54f, 54f) },
                new EditChoice { name = "Tirar do rosto", note = "Tira todos os adesivos de rosto", glyph = Glyph.Trash, click = () => Thumb.RemoveKinds(ThumbKind.Face), draw = e => WallPage.Put(e, new MenuGlyph(Glyph.Trash), 71f, 48f, 54f, 54f) }
            };
            for (var s = 0; s < ThumbFaces.Shelves.Length; s++) for (var i = 0; i < ThumbFaces.All.Length; i++) {
                if (ThumbFaces.All[i].shelf != s) continue;
                var k = i;
                all.Add(new EditChoice {
                    name = ThumbFaces.All[i].name, note = ThumbFaces.All[i].note + ". Já nasce no lugar. Clique de novo para tirar", glyph = Glyph.Face, on = () => Thumb.HasFace(k), click = () => Thumb.AddFace(k),
                    peek = () => Thumb.HasFace(k) ? null : Thumb.PeekFace(k),
                    draw = e => {
                        e.style.backgroundColor = new Color(0.42f, 0.44f, 0.52f);
                        var p = Thumb.New(ThumbKind.Face, k);
                        var size = ThumbArt.SizeOf(p);
                        (p.turn, p.size) = (0f, Mathf.Min(1200f / size.x, 880f / size.y));
                        ThumbView.Mini(e, new[] { p }, PhotoDesk.Shot);
                    }
                });
            }
            foreach (var path in ThumbPictures.All.Take(24)) {
                var file = path;
                all.Add(new EditChoice {
                    name = ThumbPictures.NameOf(path), note = "Imagem sua. Põe na foto; depois arraste ou prenda no rosto", glyph = Glyph.Picture, click = () => Thumb.AddPicture(file),
                    draw = e => {
                        e.style.backgroundColor = new Color(0.42f, 0.44f, 0.52f);
                        var p = Thumb.New(ThumbKind.Picture, 0);
                        p.id = file;
                        var size = ThumbArt.SizeOf(p);
                        p.size = Mathf.Min(1300f / size.x, 1000f / size.y);
                        ThumbView.Mini(e, new[] { p }, PhotoDesk.Shot);
                    }
                });
            }
            return new EditTopic {
                name = "No rosto", note = "Blush, lágrimas, orelhas e as suas imagens. Eles acompanham a pose e a câmera", glyph = Glyph.Face, part = EditPart.Thumb, choices = all.ToArray(),
                knobs = () => Thumb.Selected != null ? Thumb.Knobs : Array.Empty<Knob>()
            };
        }

        private static void Signs(VisualElement e) {
            var three = AvatarTraits.All.Take(3).Select((t, i) => { var p = Thumb.New(ThumbKind.Badge, 0); p.text = Tx.T(t.name); p.id = t.id; p.size = 2.6f; p.y = 260f + i * 340f; return p; }).ToArray();
            ThumbView.Mini(e, three, PhotoDesk.Shot);
        }

        private EditTopic Shots() {
            var bars = Bars(EditPart.Camera, _model.Camera.Knobs);
            return new EditTopic {
                name = "Câmera", note = "Ângulos prontos e ajuste fino", glyph = Glyph.Camera, part = EditPart.Camera, knobs = () => bars,
                choices = CameraShot.All.Select(s => new EditChoice {
                    name = s.name, note = s.note, glyph = Glyph.Camera, on = () => _model.Camera.Shot == s, click = () => _model.Camera.Use(s),
                    peek = () => { if (_model.Camera.Shot == s) return null; var back = _model.Camera.Keep(); _model.Camera.Use(s); return back; },
                    draw = e => PoseSketch.Fill(e, new PhotoMix { pose = "Curva", shot = s.name, look = "Editorial claro" }, _model.Sculptor)
                }).ToArray()
            };
        }
    }

    /// <summary>Uma bola iluminada: mostra de onde vem cada luz, a cor e a força, sem gastar câmera.</summary>
    internal static class LightSketch {
        public static void Fill(VisualElement e, Action<StudioLook> set) {
            var look = new StudioLook();
            set(look);
            e.style.backgroundColor = new Color(0.09f, 0.085f, 0.1f);
            var art = WallPage.Area(e, 0f, 0f, 0f, 0f, Color.clear);
            art.style.width = art.style.height = new Length(100f, LengthUnit.Percent);
            art.generateVisualContent += to => Paint(to, look);
        }

        private static void Paint(MeshGenerationContext to, StudioLook look) {
            var r = to.visualElement.contentRect;
            if (float.IsNaN(r.width) || r.width < 8f) return;
            var p = to.painter2D;
            float size = r.height * 0.4f, all = Mathf.Clamp01(look.ambient * 0.2f + look.sun * 0.25f);
            void Disc(Vector2 at, float radius, Color c) {
                p.fillColor = c;
                p.BeginPath();
                p.Arc(at, radius, 0f, 360f);
                p.Fill();
            }
            // A de trás aparece como um fio de luz em volta.
            Lamp(look.rim, true);
            Disc(r.center, size, new Color(0.13f + all, 0.12f + all, 0.14f + all));
            Lamp(look.key, false);
            Lamp(look.fill, false);

            void Lamp(LabLight l, bool behind) {
                if (!l.on || l.power <= 0f) return;
                var c = Mathf.CorrelatedColorTemperatureToRGB(l.kelvin) * Color.HSVToRGB(Mathf.Repeat(l.hue, 1f), Mathf.Clamp01(l.tint), 1f);
                var power = Mathf.Clamp01(l.power / 3.2f);
                var way = new Vector2(-Mathf.Sin(l.around * Mathf.Deg2Rad), -Mathf.Clamp((l.height - 1.2f) * 0.5f, -0.6f, 0.75f));
                if (behind) {
                    for (var i = 5; i > 0; i--) { c.a = power * 0.16f; Disc(r.center + way * size * 0.12f, size * (1.02f + i * 0.045f), c); }
                    return;
                }
                const int steps = 14;
                var front = Mathf.Cos(l.around * Mathf.Deg2Rad) > 0f;
                for (var i = 1; i <= steps; i++) {
                    var t = i / (float)steps;
                    c.a = power * (front ? 0.13f : 0.05f);
                    Disc(r.center + way.normalized * (size * t * 0.8f * Mathf.Min(1f, way.magnitude + 0.15f)), size * (1f - t * 0.82f), c);
                }
            }
        }
    }
}
