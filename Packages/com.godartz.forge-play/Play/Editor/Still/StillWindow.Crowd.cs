using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A parte da janela que cuida de quem está na foto: clones, quem os ajustes mudam e o lugar de cada um.</summary>
    public sealed partial class StillWindow {
        /// <summary>Os ajustes de pose, rosto e roupa valem para todos de uma vez.</summary>
        private bool _every;
        private int _filled;
        private DropdownField _twin;

        internal int Who => _rig?.Who ?? 0;
        private StillOne One => _shot.One(Who);
        /// <summary>A cópia escolhida, com as peças e as formas dela.</summary>
        private StillSitter Them => _stage.Sitters[Mathf.Clamp(Who, 0, _stage.Sitters.Count - 1)];
        private bool Crowded => !_flat && !_clean && (_tab == 1 || _tab == 2 || _tab == 8) && _stage != null && _shot != null && _shot.Count > 1;

        private IEnumerable<int> Whom(StillShot s) => (_every ? Enumerable.Range(0, s.team != "" ? 1 : s.Count) : new[] { Mathf.Min(Who, s.Count - 1) }).Where(i => !s.One(i).held);

        /// <summary>Muda quem está escolhido, ou todos.</summary>
        /// <param name="loose">Numa dupla ou num trio a pose é do grupo: mudar a de um solta todos.</param>
        internal void Each(string key, Action<StillShot, int> what, bool loose) {
            if (_shot != null && !Whom(_shot).Any()) { _status.text = Tx.T("Quem está escolhido está travado. Destrave no cadeado dele, em Camadas"); return; }
            Change(key, s => {
                if (loose || !_every) _stage.Loose(s);
                foreach (var i in Whom(s).ToList()) what(s, i);
            });
        }

        private Button StateOf(VisualElement parent, string text, string tip, Func<bool> on, Action<StillShot, int> click, bool loose = true) {
            var b = Press(text, tip, () => Each(null, click, loose));
            _states.Add((b, on));
            parent.Add(b);
            return b;
        }

        private void BarOf(VisualElement parent, string name, float min, float max, float normal, float step, string unit, Func<StillOne, float> get, Action<StillOne, float> set, string tip = null, Func<bool> shown = null, float show = 1f, bool loose = true) {
            var key = name + parent.GetHashCode();
            var row = new KnobRow(new Knob { name = name, min = min * show, max = max * show, normal = normal * show, step = step, unit = unit, tip = tip, get = () => _shot == null ? 0f : get(One) * show, set = v => Each(key, (s, i) => set(s.One(i), v / show), loose) });
            _bars.Add((row, shown));
            parent.Add(row);
        }

        private void PercentOf(VisualElement parent, string name, float normal, Func<StillOne, float> get, Action<StillOne, float> set, string tip = null, Func<bool> shown = null, bool loose = false) =>
            BarOf(parent, name, 0f, 1f, normal, 1f, "%", get, set, tip, shown, 100f, loose);

        // Quem -----------------------------------------------------------------------------

        /// <summary>Quem os ajustes mudam. Fica à vista em pose, rosto e roupas.</summary>
        private VisualElement CrowdBar(VisualElement parent) {
            var box = new VisualElement();
            box.style.flexShrink = 0f;
            parent.Add(box);
            When(box, () => !_flat && (_tab == 1 || _tab == 2 || _tab == 8));
            var row = Wrap(box, "Quem os ajustes mudam");
            var all = Press("Todos", "Pose, rosto e roupa mudam em todos de uma vez", () => { _every = !_every; Paint(); });
            _states.Add((all, () => _every));
            row.Add(all);
            When(all, () => _shot.Count > 1);
            for (var i = 0; i <= StillShot.MostClones; i++) {
                var k = i;
                var b = Press(i == 0 ? "1 Principal" : (i + 1).ToString(), i == 0 ? "O avatar da foto" : "Escolher este. Ou clique nele na foto", () => Choose(k));
                _states.Add((b, () => !_every && Who == k));
                row.Add(b);
                When(b, () => _shot.Count > k);
            }
            var add = Press("+ Clone", "Outra cópia de quem está escolhido, ao lado. A pose, o rosto e a roupa dela mudam à parte", AddClone);
            row.Add(add);
            var less = Press("Tirar", "Tira da foto o personagem escolhido. A principal não sai", RemoveClone);
            row.Add(less);
            When(less, () => _shot.Count > 1);
            var only = Press("Só a principal", "Tira todos os outros da foto", () => { Change(null, s => { _stage.Loose(s); s.Only(); }); Choose(0); });
            row.Add(only);
            When(only, () => _shot.Count > 1);
            _paints.Add(() => {
                add.SetEnabled(_stage != null && _shot != null && _shot.Count <= StillShot.MostClones);
                less.SetEnabled(!_every && Who > 0);
            });
            _twin = Tx.Drop(new DropdownField(Tx.T("Avatar deste")) { tooltip = Tx.T("Outro avatar da sua cena no lugar deste clone. Só os que estão ativos aparecem" )});
            _twin.RegisterValueChangedCallback(_ => {
                if (_twin.index < 0 || _twin.index >= _avatars.Length || _shot == null || Who == 0) return;
                var path = _avatars[_twin.index] == _avatar ? "" : SourceCheck.PathOf(_avatars[_twin.index].transform);
                var who = Who;
                Change(null, s => {
                    _stage.Loose(s);
                    var one = s.One(who);
                    if (one.avatar == path) return;
                    one.avatar = path;
                    one.Undress();
                    one.card = "";
                    _stage.Pose(s);
                });
                _again = 3;
                FillOne();
            });
            box.Add(_twin);
            When(_twin, () => _avatars.Length > 1 && !_every && Who > 0);
            _paints.Add(() => {
                if (_shot == null || Who == 0 || _avatars.Length < 2) return;
                _twin.choices = _avatars.Select((a, i) => (i + 1) + ". " + a.name).ToList();
                var at = Array.FindIndex(_avatars, a => a != null && (One.avatar == "" ? a == _avatar : SourceCheck.PathOf(a.transform) == One.avatar));
                _twin.SetValueWithoutNotify(at < 0 ? "" : _twin.choices[at]);
            });
            return box;
        }

        internal void Choose(int who) {
            _every = false;
            _rig.Select(who, HumanBodyBones.LastBone);
        }

        internal void AddClone() {
            if (_stage == null || _shot.Count > StillShot.MostClones) return;
            var from = Mathf.Min(Who, _shot.Count - 1);
            var made = -1;
            Change(null, s => {
                _stage.Loose(s);
                made = s.Clone(from, _stage.Free(s, from));
                _stage.Fit(s);
            });
            if (made < 0) return;
            _again = 3;
            Choose(made);
            _status.text = Tx.T($"Clone {made + 1} na foto. Arraste o número dele para levar pelo chão e a bolinha para girar");
        }

        internal void RemoveClone() {
            var who = Who;
            if (_stage == null || who == 0 || who >= _shot.Count || _shot.One(who).held) return;
            Change(null, s => {
                _stage.Loose(s);
                s.Remove(who);
                _stage.Pose(s);
            });
            Choose(Mathf.Min(who, _shot.Count - 1));
            _status.text = Tx.T("Fora da foto. Desfazer traz de volta");
        }

        /// <summary>O lugar de cada um no chão. Só com mais de uma pessoa.</summary>
        private void PlacePart(VisualElement page) {
            var box = new VisualElement();
            page.Add(box);
            When(box, () => _shot.Count > 1);
            var forms = Wrap(box, "Lugar no chão");
            _paints.Add(() => forms.SetEnabled(_shot != null && !_shot.Everyone.Any(o => o.held)));
            for (var i = 0; i < StillStage.Forms.Length; i++) {
                var k = i;
                forms.Add(Press(StillStage.Forms[i].name, StillStage.Forms[i].note, () => Change(null, s => { _stage.Loose(s); _stage.Pose(s); _stage.Form(s, k); _stage.Fit(s, true); })));
            }
            forms.Add(Press("De frente um para o outro", "O corpo e o olhar de cada um vão para quem está mais perto dele", () => Change(null, s => {
                _stage.Loose(s);
                _stage.FaceEach(s, Enumerable.Range(0, s.Count));
                foreach (var one in s.Everyone) (one.mate, one.looks) = (true, false);
            })));
            box.Add(ForgeTheme.Text("Na foto: arraste o número para levar, com a roda do mouse para longe ou perto, e a bolinha para girar. Com \"Evitar atravessar\", um corpo desliza em volta do outro.", "forge-hint"));
            BarOf(box, "Para o lado", -4f, 4f, 0f, 0.05f, "", o => -o.place.x, (o, v) => o.place.x = -v, "Em alturas dos olhos do avatar", () => !_every);
            BarOf(box, "Para a frente", -4f, 4f, 0f, 0.05f, "", o => o.place.z, (o, v) => o.place.z = v, "Em alturas dos olhos do avatar", () => !_every);
            BarOf(box, "Do chão para cima", 0f, 2f, 0f, 0.02f, "", o => o.place.y, (o, v) => o.place.y = v, "Para quem pula, voa ou está em cima de algo");
        }

        // O que depende de quem está escolhido ------------------------------------------------

        private void FillOne() {
            if (_stage == null || _cards == null) return;
            _filled = Who;
            // As expressões são as que este avatar consegue fazer.
            _states.RemoveAll(s => _cards.Contains(s.button));
            _live.RemoveAll(l => _cards.Contains(l.art));
            _cards.Clear();
            var was = _building;
            _building = 2;
            foreach (var (name, note, card) in new[] { ("Como na cena", "Sem expressão do Forge", "") }.Concat(Them.cards.Select(c => (c.title, "Expressão pronta, com as formas do seu avatar. De novo, solta", c.title))))
                Solo(_cards, name, note, () => One.card == card, PhotoFrame.Face, (s, i) => s.One(i).card = card, () => {
                    var to = One.card == card ? "" : card;
                    Each(null, (s, i) => s.One(i).card = to, false);
                });
            _building = was;
            if (Them.cards.Count == 0) _cards.Add(ForgeTheme.Text("O avatar não tem formas de Face Tracking que o Forge conheça. Use as formas por nome, abaixo.", "forge-hint"));
            Shapes();
            Pieces();
            Paint();
        }
    }
}
