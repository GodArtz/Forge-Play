using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>A parte da janela que ajusta a pose à mão: ossos, ajudas, dedos e as poses que você guarda.</summary>
    public sealed partial class StillWindow {
        private const string RigKey = "GodArtz.Forge.Play.StillRig", PosesKey = "GodArtz.Forge.Play.StillPoses";
        private const int MostPoses = 60;

        /// <summary>Uma pose do usuário: a do Forge de onde saiu e o que foi mudado nela. Serve em qualquer avatar.</summary>
        [Serializable]
        internal sealed class MyPose {
            public string name = "", pose = "", twist = "";
            public bool flip;
            public float at = 0.25f;
            public int left = -1, right = -1;
            public List<StillShot.Bend> bends = new List<StillShot.Bend>();
            public List<StillShot.Finger> fingers = new List<StillShot.Finger>();
        }

        [Serializable]
        private sealed class MyPoses { public List<MyPose> all = new List<MyPose>(); }

        private static MyPoses _poses;
        private static MyPoses Poses {
            get {
                if (_poses != null) return _poses;
                try { _poses = JsonUtility.FromJson<MyPoses>(EditorPrefs.GetString(PosesKey, "{}")); } catch (ArgumentException) { }
                return _poses ??= new MyPoses();
            }
        }

        private StillRig _rig;
        private bool _bone, _rightHand;
        private float _moved;
        private Label _fixed;
        private VisualElement _mine;

        internal StillRig Rig => _rig;
        private static bool RigOn { get => EditorPrefs.GetBool(RigKey, true); set => EditorPrefs.SetBool(RigKey, value); }
        /// <summary>Clicar no corpo escolhe um osso. Só na página da pose: nas outras, arrastar é sempre a câmera.</summary>
        private bool Boning => !_flat && !_clean && _tab == 1 && RigOn && _stage is { } s && s.Sitters.Take(s.People).Any(c => c.Human);
        /// <summary>O mouse mexe em quem está na foto: nos ossos, ou só no lugar de cada um.</summary>
        internal bool Rigging => Boning || Crowded;

        private void OnBone() {
            var b = _rig.Selected;
            // Quem foi clicado passa a ser quem os ajustes mudam.
            if (b != HumanBodyBones.LastBone || Who != _filled) _every = false;
            if (Who != _filled) FillOne();
            // A mão escolhida na foto é a dos dedos.
            if (b != HumanBodyBones.LastBone && PoseBody.IsSide(b) && (PoseEditor.IsFinger(b) || b == HumanBodyBones.LeftHand || b == HumanBodyBones.RightHand)) _rightHand = !PoseBody.IsLeft(b);
            Paint();
        }

        /// <summary>Escolher outra forma de mão solta os dedos que foram fechados nela.</summary>
        private static void Loosen(StillShot s, int who, bool left) {
            s.fingers.RemoveAll(f => f.who == who && f.finger < 5 == left);
            s.bends.RemoveAll(b => b.who == who && PoseEditor.IsFinger((HumanBodyBones)b.bone) && PoseBody.IsLeft((HumanBodyBones)b.bone) == left);
        }

        private void RigPart(VisualElement page) {
            var box = new VisualElement();
            page.Add(box);
            When(box, () => _stage == null || Them.Human);
            var top = Wrap(box, "Mexer no corpo");
            Toggle(top, "Mexer nos ossos", "Ligado: clique numa parte do corpo e arraste. Desligado: arrastar é só a câmera", () => RigOn, () => { RigOn = !RigOn; Paint(); });
            Toggle(top, "Os dois lados", "O que um braço ou uma perna faz, o outro copia", () => PoseDesk.Live, () => { PoseDesk.Live = !PoseDesk.Live; Paint(); });
            Toggle(top, "Limites do corpo", "Cada articulação para onde a de uma pessoa pararia", () => PoseDesk.Limits, () => { PoseDesk.Limits = !PoseDesk.Limits; Paint(); });
            Toggle(top, "Evitar atravessar", "O corpo é sólido: o que você puxa para dentro dele desliza em volta, e a mão e os dedos se moldam ao que tocam", () => PoseDesk.Solid, () => { PoseDesk.Solid = !PoseDesk.Solid; Paint(); });
            var fix = Wrap(box);
            fix.Add(ForgeTheme.Button("Analisar e corrigir", Fix, true));
            fix[0].tooltip = Tx.T("Deixa a pose solta e natural sem trocá-la: a coluna dobra inteira, a cabeça procura o nível, ombros, braços, joelhos e dedos relaxam, o peso fica sobre os pés e nada se atravessa");
            var before = Lit(Press("Ver antes", "Aceso: a foto mostra a pose de antes da correção. Clique de novo para ver a corrigida", BeforeFix), () => _fixing == Fixing.Before);
            fix.Add(before);
            _paints.Add(() => before.SetEnabled(_fixing != Fixing.No && _fixMade));
            var power = new KnobRow(new Knob {
                name = PoseDesk.Strength.name, tip = PoseDesk.Strength.tip + ". Depois de corrigir, mude aqui e a pose acompanha", min = 0f, max = 100f, normal = 60f, step = 5f, unit = "%",
                get = () => PoseDesk.Power * 100f, set = v => { PoseDesk.Power = Mathf.Round(v / 5f) * 0.05f; Refix(); }
            });
            _bars.Add((power, null));
            box.Add(power);
            box.Add(_fixed = ForgeTheme.Text("", "forge-hint"));
            var note = ForgeTheme.Text("", "forge-hint");
            box.Add(note);
            _paints.Add(() => {
                if (_shot == null || _rig == null) return;
                var n = _shot.bends.Count(b => b.who == _rig.Who);
                note.text = Tx.T(_rig.Selected != HumanBodyBones.LastBone ? "Escolhido: " + PoseEditor.NameOf(_rig.Selected) + (_rig.Bends(_rig.Selected) ? ", mudado por você" : "")
                    : n == 0 ? "Clique numa parte do corpo: aparecem as setas para levar e os aros para girar." : n == 1 ? "1 osso mudado por você, em amarelo" : n + " ossos mudados por você, em amarelo");
            });

            var help = Wrap(box, "Ajuda");
            help.Add(Lit(Press("Olhar para a câmera", "Aceso: a cabeça e os olhos vão para a câmera e continuam nela quando você muda o ângulo. Clique de novo para desligar. Tecla L", GazeSwitch), () => Gazing));
            var face = Press("Virar o corpo para a câmera", "O corpo gira no chão até o peito ficar de frente", FaceCamera);
            help.Add(face);
            help.Add(Press("Mostrar a pata", "Vira a sola do pé escolhido para a câmera, na mesma pose. Sem nenhum escolhido, usa o pé que está mais no alto", () => _status.text = Tx.T(_rig.Paw())));
            help.Add(Press("Copiar E para D", "O lado direito fica igual ao esquerdo", () => _rig.Mirror(true)));
            help.Add(Press("Copiar D para E", "O lado esquerdo fica igual ao direito", () => _rig.Mirror(false)));
            var free = Press("Soltar este osso", "Volta a ser como na pose. Tecla Delete", () => _rig.Release(_rig.Selected));
            help.Add(free);
            var all = Press("Soltar tudo", "O corpo volta a ser só o da pose. Desfazer traz de volta", () => Each(null, (s, i) => { s.Unbend(i); if (s.team == "" && !s.One(i).Teamed) s.One(i).turn = 0f; }, false));
            help.Add(all);
            _paints.Add(() => {
                if (_shot == null || _rig == null) return;
                free.SetEnabled(_rig.Selected != HumanBodyBones.LastBone && _rig.Bends(_rig.Selected));
                all.SetEnabled(_shot.bends.Count + _shot.fingers.Count > 0 || One.turn != 0f);
            });
            BarOf(box, "Girar o corpo", -180f, 180f, 0f, 1f, "°", s => s.turn, (s, v) => s.turn = v, "O corpo gira no chão; a câmera, a luz e o fundo ficam", () => _shot.team == "");

        }

        /// <summary>Uma mão por vez: a forma dela e, embaixo, dedo por dedo.</summary>
        private void HandPart(VisualElement page) {
            var box = new VisualElement();
            page.Add(box);
            When(box, () => _stage == null || Them.Human);
            var which = Wrap(box, "Qual mão");
            Toggle(which, "Esquerda", "A mão esquerda do avatar", () => !_rightHand, () => { _rightHand = false; Paint(); });
            Toggle(which, "Direita", "A mão direita do avatar", () => _rightHand, () => { _rightHand = true; Paint(); });
            var shapes = Wrap(box, "Forma da mão");
            int Is() => _rightHand ? One.right : One.left;
            void Use(int shape) => Each(null, (s, w) => { Loosen(s, w, !_rightHand); if (_rightHand) s.One(w).right = shape; else s.One(w).left = shape; }, true);
            Pick(shapes, "Da pose", "A mão que combina com a pose", () => Is() < 0, () => Use(-1), Sign(Glyph.Person));
            for (var i = 0; i < HandShape.All.Length; i++) {
                var k = i;
                Pick(shapes, HandShape.All[i].name, "Fica assim em qualquer pose", () => Is() == k, () => Use(k), e => {
                    Hand(e, HandShape.All[k], () => !_rightHand);
                    _paints.Add(() => e[0].MarkDirtyRepaint());
                });
            }
            var hands = Wrap(box, "Dedo por dedo");
            foreach (var (name, close) in new[] { ("Abrir todos", 0f), ("Fechar todos", 1f) }) {
                var v = close;
                hands.Add(Press(name, "Os cinco dedos desta mão", () => Change(null, s => { for (var i = 0; i < 5; i++) s.FingerOf(_rig.Who, Finger(i), true).close = v; })));
            }
            for (var i = 0; i < 5; i++) {
                var k = i;
                var row = new KnobRow(new Knob {
                    name = new[] { "Polegar", "Indicador", "Médio", "Anelar", "Mínimo" }[k], min = 0f, max = 100f, normal = 0f, step = 1f, unit = "%", tip = "0 é o dedo reto e 100 é fechado. A seta devolve o dedo à pose",
                    get = () => _shot == null ? 0f : (_shot.FingerOf(_rig.Who, Finger(k))?.close ?? _stage?.Sitters[Mathf.Min(_rig.Who, _stage.People - 1)].Closed(Finger(k)) ?? 0f) * 100f,
                    home = () => -1f,
                    set = v => Change("dedo " + Finger(k), s => { if (v < 0f) s.fingers.RemoveAll(f => f.who == _rig.Who && f.finger == Finger(k)); else s.FingerOf(_rig.Who, Finger(k), true).close = v / 100f; })
                });
                _bars.Add((row, null));
                box.Add(row);
            }

        }

        private void MinePart(VisualElement box) {
            box.Add(ForgeTheme.Text("Mude uma pose em Ajustar, dê um nome e guarde. Ela serve em outros avatares.", "forge-hint"));
            var keep = new VisualElement();
            keep.AddToClassList("forge-row");
            box.Add(keep);
            var called = new TextField { maxLength = 32, tooltip = Tx.T("Nome da pose") };
            called.AddToClassList("forge-grow");
            keep.Add(called);
            var save = Press("Guardar pose", "Guarda esta pose com o que você mudou nela. Serve em outros avatares e projetos deste computador", () => { if (KeepPose(called.value)) called.SetValueWithoutNotify(""); });
            keep.Add(save);
            _paints.Add(() => save.SetEnabled(_shot != null && _shot.team == ""));
            _mine = Wrap(box);
            Mine();
        }

        private int Finger(int i) => i + (_rightHand ? 5 : 0);

        /// <summary>Um botão aceso que não muda a foto: só o jeito de mexer.</summary>
        private void Toggle(VisualElement parent, string text, string tip, Func<bool> on, Action click) {
            var b = Press(text, tip, click);
            _states.Add((b, on));
            parent.Add(b);
        }

        private enum Fixing { No, After, Before }
        /// <summary>A foto está logo depois de uma correção, ou mostrando como era antes dela.</summary>
        private Fixing _fixing;
        private bool _fixMade;
        private float _fixPower;

        /// <summary>Volta à pose de antes da correção, e de novo à corrigida.</summary>
        internal void BeforeFix() {
            if (_fixing == Fixing.No || !_fixMade) return;
            var (to, text) = (_fixing == Fixing.After ? Fixing.Before : Fixing.After, _fixed.text);
            if (to == Fixing.Before) Undo(); else Redo();
            (_fixing, _fixed.text) = (to, text);
            Paint();
        }

        /// <summary>A mesma correção com outra força, a partir da pose de antes dela.</summary>
        private void Refix() {
            if (_fixing == Fixing.No || Mathf.Approximately(_fixPower, PoseDesk.Power)) return;
            if (_fixing == Fixing.After && _fixMade) {
                Undo();
                _next.RemoveAt(_next.Count - 1);
            }
            Fix();
        }

        internal void Fix() {
            if (_stage == null) return;
            var past = _past.Count;
            var before = JsonUtility.ToJson(_shot);
            var said = _rig.Fix();
            if (said.Count == 0) {
                // Nada mudou: não ocupa um desfazer.
                _shot = JsonUtility.FromJson<StillShot>(before);
                if (_past.Count > past) _past.RemoveRange(past, _past.Count - past);
            } else if (_past.Count > past + 1) _past.RemoveRange(past + 1, _past.Count - past - 1);
            _last = null;
            (_fixing, _fixMade, _fixPower) = (Fixing.After, said.Count > 0, PoseDesk.Power);
            _fixed.text = Tx.T(said.Count == 0 ? "Nada para corrigir: a pose está boa." : "Corrigido: " + string.Join("; ", said) + ". Desfazer volta.");
            Paint();
        }

        /// <summary>Quem estava com a cabeça virada à mão volta a seguir a câmera.</summary>
        internal void Gaze() {
            Each(null, (s, i) => {
                s.bends.RemoveAll(b => (_every || b.who == i) && (b.bone == (int)HumanBodyBones.Head || b.bone == (int)HumanBodyBones.Neck));
                var o = s.One(i);
                (o.looks, o.mate, o.head, o.eyes) = (true, false, 1f, 1f);
            }, _shot.Team is { Close: true });
            _status.text = Tx.T("A cabeça e os olhos seguem a câmera");
        }

        internal void FaceCamera() {
            if (_stage == null || !Them.Human) return;
            Each("corpo para a câmera", (s, i) => { if (_stage.Sitters[i].Human) s.One(i).turn = Mathf.Repeat(s.orbit - _stage.Sitters[i].Facing() + 180f, 360f) - 180f; }, true);
            Change("corpo para a câmera", s => _stage.Keep(s));
            _status.text = Tx.T("O peito está de frente para a câmera");
        }

        // Minhas poses ---------------------------------------------------------------------

        internal bool KeepPose(string name) {
            name = (name ?? "").Trim();
            if (_shot == null || _shot.team != "") return false;
            if (name == "") { _status.text = Tx.T("Dê um nome para a pose"); return false; }
            var old = Poses.all.FindIndex(p => p.name == name);
            if (old < 0 && Poses.all.Count >= MostPoses) { _status.text = Tx.T($"Já são {MostPoses} poses. Apague uma para guardar outra"); return false; }
            var made = new MyPose {
                name = name, pose = One.pose, twist = One.twist, flip = One.flip, at = One.at, left = One.left, right = One.right,
                bends = _shot.bends.Where(b => b.who == Who).Select(b => { var c = b.Copy(); c.who = 0; return c; }).ToList(),
                fingers = _shot.fingers.Where(f => f.who == Who).Select(f => new StillShot.Finger { finger = f.finger, close = f.close }).ToList()
            };
            if (old < 0) Poses.all.Add(made); else Poses.all[old] = made;
            Store();
            _status.text = Tx.T((old < 0 ? "Pose guardada: " : "Pose trocada: ") + name);
            return true;
        }

        internal void UsePose(string name) {
            var p = Poses.all.Find(k => k.name == name);
            if (p == null) return;
            Each(null, (s, i) => Put(s, i, p), true);
            _status.text = Tx.T("Pose: " + name);
        }

        private static void Put(StillShot s, int i, MyPose p) {
            s.Pose(i, p.pose);
            var o = s.One(i);
            (o.twist, o.flip, o.at, o.left, o.right) = (p.twist, p.flip, p.at, p.left, p.right);
            s.bends.AddRange(p.bends.Select(b => { var c = b.Copy(); c.who = i; return c; }));
            s.fingers.AddRange(p.fingers.Select(f => new StillShot.Finger { who = i, finger = f.finger, close = f.close }));
        }

        internal void ForgetPose(string name) {
            Poses.all.RemoveAll(p => p.name == name);
            Store();
            _status.text = Tx.T("Pose apagada: " + name);
        }

        private void Store() {
            EditorPrefs.SetString(PosesKey, JsonUtility.ToJson(Poses));
            Mine();
        }

        private void Mine() {
            if (_mine == null) return;
            _live.RemoveAll(l => _mine.Contains(l.art));
            _mine.Clear();
            if (Poses.all.Count == 0) { _mine.Add(ForgeTheme.Text("Nenhuma ainda. Mude uma pose, dê um nome e guarde.", "forge-hint")); return; }
            var was = _building;
            _building = 1;
            foreach (var p in Poses.all) {
                var (name, pose) = (p.name, p);
                var b = Solo(_mine, name, "Usar esta pose", null, PhotoFrame.Body, (s, i) => Put(s, i, pose), () => UsePose(name));
                var x = Press("Apagar", "Apagar " + name, () => { if (EditorUtility.DisplayDialog(Tx.T("Apagar pose"), Tx.T($"Apagar a pose \"{name}\"? Isso não tem volta."), Tx.T("Apagar"), Tx.T("Manter"))) ForgetPose(name); });
                x.AddToClassList("forge-tile-button");
                b.Add(x);
            }
            _building = was;
        }
    }
}
