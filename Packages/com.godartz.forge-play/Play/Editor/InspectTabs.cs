using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;

namespace GodArtz.Forge.Play {
    /// <summary>Texto recolhível com o que os parâmetros estão causando. Só calcula enquanto está aberto.</summary>
    internal sealed class ExplainBox : Foldout {
        private const int MaxLines = 14;
        private readonly Label _text;
        private double _next;

        public ExplainBox(string title) {
            text = title;
            value = false;
            Add(_text = ForgeTheme.Text("", "forge-hint"));
            this.RegisterValueChangedCallback(_ => _next = 0);
        }

        public void Show(PlaySession s, params string[] parameters) {
            if (!value || EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 0.5;
            var lines = new List<string>();
            foreach (var name in parameters) {
                var p = s.Params.Find(name);
                lines.Add(p == null ? $"{name}: este avatar não tem o parâmetro." : $"{p.name} = {p.Value:0.##}" + (p.DrivenByAnimation ? " (quem escreve é uma animação)" : ""));
                if (p != null) lines.AddRange(s.Why.Explain(name).Select(l => "· " + l));
            }
            _text.text = Tx.T(string.Join("\n", lines.Take(MaxLines)) + (lines.Count > MaxLines ? $"\n… e mais {lines.Count - MaxLines} linhas" : ""));
        }
    }

    /// <summary>Aba "Pose": gira ossos do corpo durante o teste, por cima da animação.</summary>
    internal sealed class PoseTab : ForgePlayTab {
        private static readonly string[] Axes = { "X", "Y", "Z" };
        private readonly Button _edit, _undo, _redo, _free, _rest;
        private readonly DropdownField _bone;
        private readonly Slider[] _turn = new Slider[3];
        private readonly VisualElement _held, _controls, _targets;
        private readonly Label _note, _none;
        private readonly KnobRow _power, _follow;
        private readonly Button _limits, _live, _solid;
        private readonly Label _said;
        private readonly Button[] _shots = new Button[PoseDesk.Slots], _aways = new Button[PoseDesk.Slots];
        private readonly List<(Button button, FixedCopy copy)> _who = new List<(Button, FixedCopy)>();
        private int _copies = -1;
        private readonly List<HumanBodyBones> _bones = new List<HumanBodyBones>();
        private string _shown;

        public PoseTab() {
            Add(_none = ForgeTheme.Text("Este avatar é Genérico: não há ossos de humanoide para girar.", "forge-hint", "forge-warning"));
            Add(_controls = new VisualElement());
            _controls.Add(ForgeTheme.Text("Ligue os ossos e mexa direto no corpo, na aba Scene ou na tela do jogo (tecla B). A pose existe só no teste.", "forge-hint"));
            var top = Wrap(_controls, null);
            top.Add(_edit = ForgeTheme.Button("Mexer nos ossos", () => {
                var d = PlaySession.Current?.Bones;
                if (d == null) return;
                d.On = !d.On;
                SceneView.RepaintAll();
            }, true));
            _edit.tooltip = Tx.T("Passe o mouse para acender, clique para escolher, arraste mão, pé ou quadril, gire pelos aros");
            _targets = Wrap(_controls, "Quem");
            _controls.Add(_follow = new KnobRow(PoseDesk.Friends));
            var how = Wrap(_controls, null);
            _limits = Set(how, "Limites do corpo", "Cotovelos, joelhos e as outras juntas não passam do natural", () => PoseDesk.Limits = !PoseDesk.Limits);
            _live = Set(how, "Espelhar ao vivo", "O outro lado copia o que você faz, na hora", () => PoseDesk.Live = !PoseDesk.Live);
            _solid = Set(how, "Evitar atravessar", "O corpo é sólido: o que você puxa para dentro dele desliza em volta, e a mão e os dedos se moldam ao que tocam", () => PoseDesk.Solid = !PoseDesk.Solid);
            var fix = Act("Analisar e corrigir", "Deixa a pose solta e natural sem trocá-la: coluna, cabeça, ombros, braços, joelhos e dedos, peso nos pés e o que se atravessa", p => _said.text = Tx.T(p.Fix()));
            how.Add(fix);
            how.Add(Act("Esquerda para direita", "Copia braço, perna e dedos da esquerda para a direita", p => p.Mirror(true)));
            how.Add(Act("Direita para esquerda", "Copia braço, perna e dedos da direita para a esquerda", p => p.Mirror(false)));
            _controls.Add(_power = new KnobRow(PoseDesk.Strength));
            _controls.Add(_said = ForgeTheme.Text("", "forge-hint"));
            var ready = Tx.Drop(new DropdownField(Tx.T("Pose pronta"), PoseDesk.ShelfNames.SelectMany((shelf, i) => PoseDesk.PosesOf(i).Select(pose => shelf + "/" + pose)).ToList(), -1) {
                tooltip = "As poses do Modo foto, montadas para este corpo: a mão na cintura chega à cintura dele. Dá para andar com ela."
            });
            ready.AddToClassList("forge-short");
            ready.style.flexGrow = 0f;
            ready.style.flexBasis = StyleKeyword.Auto;
            ready.RegisterValueChangedCallback(e => {
                if (string.IsNullOrEmpty(e.newValue)) return;
                PlaySession.Current?.Bones.Strike(e.newValue.Substring(e.newValue.IndexOf('/') + 1));
                SceneView.RepaintAll();
            });
            _controls.Add(ready);
            _controls.Add(_bone = Tx.Drop(new DropdownField(Tx.T("Osso"))));
            _bone.AddToClassList("forge-short");
            _bone.style.flexGrow = 0f;
            _bone.style.flexBasis = StyleKeyword.Auto;
            _bone.RegisterValueChangedCallback(_ => {
                if (_bone.index >= 0) PlaySession.Current?.Bones.Editor.Select(_bones[_bone.index]);
                SceneView.RepaintAll();
            });
            for (var i = 0; i < 3; i++) {
                _controls.Add(_turn[i] = new Slider(Tx.T(Axes[i]), -180f, 180f) { showInputField = true, tooltip = Tx.T("Giro em graus, a partir de onde a animação deixou o osso" )});
                _turn[i].AddToClassList("forge-axis");
                _turn[i].RegisterValueChangedCallback(_ => {
                    var p = PlaySession.Current?.Bones.Editor;
                    if (p != null && p.Selected != HumanBodyBones.LastBone) p.Turn(p.Selected, new Vector3(_turn[0].value, _turn[1].value, _turn[2].value));
                });
            }
            var act = Wrap(_controls, null);
            act.Add(_undo = Act("Desfazer", "Desfaz só a pose. O Ctrl+Z do Unity não vale aqui.", p => p.Undo()));
            act.Add(_redo = Act("Refazer", "Refaz o que foi desfeito na pose", p => p.Redo()));
            act.Add(_free = Act("Soltar osso", "Este osso volta à animação", p => p.Release(p.Selected)));
            act.Add(_rest = Act("Voltar ao repouso", "Todos os ossos voltam à animação. Dá para desfazer.", p => p.ReleaseAll()));
            var shots = Wrap(_controls, "Posições (só neste Play)");
            for (var i = 0; i < PoseDesk.Slots; i++) Slot(shots, i);
            _controls.Add(_note = ForgeTheme.Text("", "forge-hint", "forge-warning"));
            _held = Wrap(_controls, "Ossos manuais");
        }

        private static Button Set(VisualElement row, string name, string tip, Action run) {
            var b = ForgeTheme.Button(name, run);
            b.tooltip = Tx.T(tip);
            row.Add(b);
            return b;
        }

        private void Slot(VisualElement row, int index) {
            var b = _shots[index] = ForgeTheme.Button("", () => {
                var d = PlaySession.Current?.Bones;
                if (d == null) return;
                if (PoseDesk.Shots[index] == null) d.Keep(index); else d.Recall(index);
                SceneView.RepaintAll();
            });
            b.style.width = 66f;
            b.style.height = 88f;
            var away = _aways[index] = ForgeTheme.Button("×", () => PoseDesk.Forget(index));
            away.tooltip = Tx.T("Apagar esta posição");
            away.style.position = Position.Absolute;
            away.style.right = away.style.top = 0f;
            away.style.paddingLeft = away.style.paddingRight = 5f;
            away.style.paddingTop = away.style.paddingBottom = 0f;
            b.Add(away);
            row.Add(b);
        }

        private static Button Act(string text, string tip, Action<PoseEditor> run) {
            var b = ForgeTheme.Button(text, () => {
                var s = PlaySession.Current;
                if (s != null) run(s.Bones.Editor);
                SceneView.RepaintAll();
            });
            b.tooltip = Tx.T(tip);
            return b;
        }

        private void Who(string name, FixedCopy copy) {
            var b = ForgeTheme.Button(name, () => {
                var d = PlaySession.Current?.Bones;
                if (d != null) d.Target = copy;
                SceneView.RepaintAll();
            });
            _targets.Add(b);
            _who.Add((b, copy));
        }

        public override void Bind(PlaySession s) {
            _bones.Clear();
            _shown = null;
            _copies = -1;
            if (s != null) _bones.AddRange(PoseEditor.Names.Select(n => n.bone).Where(s.Pose.Bones.ContainsKey));
            _bone.choices = _bones.Select(PoseEditor.NameOf).ToList();
            _controls.style.display = _bones.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _none.style.display = s != null && _bones.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public override void Tick(PlaySession s) {
            var d = s.Bones;
            var p = d.Editor;
            _edit.EnableInClassList("forge-on", d.On);
            _edit.text = Tx.T(d.On ? "✓ Mexendo nos ossos" : "Mexer nos ossos");
            _follow.Tick();
            _power.Tick();
            _limits.EnableInClassList("forge-on", PoseDesk.Limits);
            _solid.EnableInClassList("forge-on", PoseDesk.Solid);
            _live.EnableInClassList("forge-on", PoseDesk.Live);
            if (_copies != FixedCopies.Version) {
                _copies = FixedCopies.Version;
                _targets.Clear();
                _who.Clear();
                Who("Você", null);
                foreach (var c in FixedCopies.All) Who(c.Name, c);
            }
            foreach (var (b, c) in _who) b.EnableInClassList("forge-on", d.Target == c);
            for (var i = 0; i < PoseDesk.Slots; i++) {
                var shot = PoseDesk.Shots[i];
                var b = _shots[i];
                b.text = Tx.T(shot == null ? "Guardar\n" + (i + 1) : shot.Picture == null ? (i + 1).ToString() : "");
                b.style.backgroundImage = shot?.Picture != null ? Background.FromRenderTexture(shot.Picture) : new StyleBackground(StyleKeyword.Null);
                b.tooltip = Tx.T(shot == null ? "Guarda o corpo como está agora" : "Leva o corpo a esta posição");
                b.EnableInClassList("forge-on", d.Showing(i));
                _aways[i].style.display = shot == null ? DisplayStyle.None : DisplayStyle.Flex;
            }
            var has = p.Selected != HumanBodyBones.LastBone;
            _bone.SetValueWithoutNotify(has ? PoseEditor.NameOf(p.Selected) : "Escolha um osso");
            var turn = p.TurnOf(p.Selected);
            for (var i = 0; i < 3; i++) {
                _turn[i].SetEnabled(has);
                _turn[i].SetValueWithoutNotify(turn[i]);
            }
            _undo.SetEnabled(p.CanUndo);
            _redo.SetEnabled(p.CanRedo);
            _free.SetEnabled(has && p.Holds(p.Selected));
            _rest.SetEnabled(p.Active);
            _note.text = Tx.T(d.Note != null ? d.Note : d.Target == null && s.Rig.Suspended ? "O Animator está suspenso: a pose só se mantém quando ele voltar (aba Detalhes)."
                : p.PausedClip ? "O movimento foi pausado para você editar. Os ossos da lista são seus; o resto é do quadro pausado."
                : p.Active ? "Os ossos da lista são seus; o resto continua com a animação." : "");
            var held = string.Join("|", p.Held);
            if (held == _shown) return;
            _shown = held;
            _held.Clear();
            foreach (var b in p.Held) {
                var bone = b;
                _held.Add(ForgeTheme.Button(PoseEditor.NameOf(b), () => {
                    PlaySession.Current?.Bones.Editor.Select(bone);
                    SceneView.RepaintAll();
                }));
            }
            if (!p.Active) _held.Add(ForgeTheme.Text("Nenhum.", "forge-hint"));
        }
    }

    /// <summary>Os mesmos ossos da tela do jogo, na aba Scene.</summary>
    [InitializeOnLoad]
    internal static class PoseHandles {
        private static readonly int Id = "GodArtzForgeOssos".GetHashCode();
        private static PoseTool _tool;
        private static PoseDesk _desk;
        private static SceneView _view;
        private static bool _hold;
        private static double _last;

        static PoseHandles() {
            SceneView.duringSceneGui += Draw;
            PlaySession.Ending += _ => Close();
            EditorApplication.playModeStateChanged += _ => Close();
            AssemblyReloadEvents.beforeAssemblyReload += Close;
            EditorApplication.update += () => {
                // Sem isto a Scene só anda quando o mouse passa por cima dela.
                if (_desk == null) return;
                if (PlaySession.Current?.Bones != _desk || !_desk.On) Close();
                else if (_view != null) _view.Repaint();
            };
            Selection.selectionChanged += () => {
                var d = PlaySession.Current?.Bones;
                if (d == null || !d.On || Selection.activeTransform == null) return;
                foreach (var b in d.Editor.Bones) if (b.Value == Selection.activeTransform) d.Editor.Select(b.Key);
            };
        }

        private static void Close() {
            _tool?.Dispose();
            _tool = null;
            _desk = null;
            _hold = false;
            SceneView.RepaintAll();
        }

        private static void Draw(SceneView view) {
            var s = PlaySession.Current;
            if (s == null || !s.Bones.On || !s.Rig.IsValid) return;
            if (_desk != s.Bones) {
                Close();
                _desk = s.Bones;
                _tool = new PoseTool(_desk);
            }
            var e = Event.current;
            var id = GUIUtility.GetControlID(Id, FocusType.Passive);
            // Com duas Scenes abertas, vale a que tem o mouse.
            if (_view == null || EditorWindow.mouseOverWindow == view && !_hold) _view = view;
            if (_view != view) return;
            var at = HandleUtility.GUIPointToScreenPixelCoordinate(e.mousePosition);
            var inside = (e.isMouse || EditorWindow.mouseOverWindow == view) && !e.alt && Tools.viewTool != ViewTool.FPS;
            var kind = e.GetTypeForControl(id);
            // Trocar de janela no meio do arraste tira o mouse da Scene sem avisar.
            if (_hold && GUIUtility.hotControl != id) {
                _hold = false;
                Step(view, at, false, 0f, false);
            }
            switch (kind) {
                case EventType.Layout:
                    if (_tool.Ready) HandleUtility.AddDefaultControl(id);
                    break;
                case EventType.MouseMove:
                    Step(view, at, false, 0f, inside);
                    break;
                case EventType.MouseDown when e.button == 0 && inside && HandleUtility.nearestControl == id:
                    GUIUtility.hotControl = id;
                    _hold = true;
                    Step(view, at, true, 0f, true);
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    Step(view, at, false, 0f, true);
                    e.Use();
                    break;
                case EventType.ScrollWheel when _hold:
                    Step(view, at, false, -e.delta.y / 3f, true);
                    e.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    _hold = false;
                    Step(view, at, false, 0f, inside);
                    e.Use();
                    break;
                case EventType.Repaint:
                    if (!_hold) Step(view, at, false, 0f, inside);
                    var now = EditorApplication.timeSinceStartup;
                    _tool.Draw(Mathf.Clamp((float)(now - _last), 0.001f, 0.1f));
                    _last = now;
                    if (_tool.Hint != null) {
                        Handles.BeginGUI();
                        GUI.Label(new Rect(e.mousePosition.x + 18f, e.mousePosition.y + 12f, 460f, 22f), Tx.T(_tool.Hint), EditorStyles.whiteBoldLabel);
                        Handles.EndGUI();
                    }
                    break;
            }
        }

        private static void Step(SceneView view, Vector2 at, bool press, float wheel, bool free) => _tool.Tick(view.camera, at, press, _hold, wheel, free);
    }

    /// <summary>Aba "Contatos": toca os receptores do avatar e mostra o que cada um muda.</summary>
    internal sealed class ContactsTab : ForgePlayTab {
        private readonly VisualElement _list, _detail, _body;
        private readonly Label _empty, _about, _value;
        private readonly Slider _depth;
        private readonly ExplainBox _why = new ExplainBox("O que este parâmetro muda");
        private readonly List<(ContactReceiver contact, Button button, Label value)> _rows = new List<(ContactReceiver, Button, Label)>();
        private ContactReceiver _chosen;
        private double _look;

        public ContactsTab() {
            Add(ForgeTheme.Text("Clique num contato para tocá-lo; clique de novo para soltar. Quem responde é o próprio SDK, com as regras do contato. Andando, mire nele e segure o clique.", "forge-hint"));
            Add(_empty = ForgeTheme.Text("Este avatar não tem contatos que recebem toque.", "forge-hint", "forge-warning"));
            Add(_list = new VisualElement());
            Add(_detail = new VisualElement());
            _detail.Add(_value = ForgeTheme.Text("", "forge-section"));
            _detail.Add(_about = ForgeTheme.Text("", "forge-hint"));
            _detail.Add(_depth = new Slider(Tx.T("Toque"), 0f, 1f) { value = 1f, showInputField = true, tooltip = Tx.T("0 na borda, 1 no centro. Muda o valor dos contatos de proximidade." )});
            _depth.AddToClassList("forge-short");
            _depth.RegisterValueChangedCallback(e => { if (PlaySession.Current != null) PlaySession.Current.Contacts.Depth = e.newValue; });
            _detail.Add(_why);
            _body = Wrap(this, "Contatos do corpo (do descriptor)");
        }

        public override void Bind(PlaySession s) {
            _chosen = null;
            _look = 0;
            Fill(s);
        }

        private void Fill(PlaySession s) {
            _rows.Clear();
            _list.Clear();
            _body.Clear();
            if (s == null) return;
            foreach (var r in s.Contacts.Receivers()) {
                var contact = r;
                var row = new VisualElement();
                row.AddToClassList("forge-row");
                var b = ForgeTheme.Button(r.name, () => Click(contact));
                b.AddToClassList("forge-grow");
                b.AddToClassList("forge-clip-text");
                row.Add(b);
                var v = ForgeTheme.Text("", "forge-chip");
                row.Add(v);
                _list.Add(row);
                _rows.Add((r, b, v));
            }
            _empty.style.display = _rows.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var c in s.Avatar.GetComponentsInChildren<VRCContactSender>(true)) {
                if (c.name != "[GodArtz Forge Colisores]" || c.collisionTags.Count == 0) continue;
                var chip = ForgeTheme.Text(c.collisionTags[c.collisionTags.Count - 1], "forge-chip");
                chip.tooltip = Tx.T("Emite: " + string.Join(", ", c.collisionTags));
                _body.Add(chip);
            }
            if (_body.childCount == 0) _body.Add(ForgeTheme.Text("Todos desligados no descriptor.", "forge-hint"));
        }

        private void Click(ContactReceiver r) {
            var s = PlaySession.Current;
            if (s == null || r == null) return;
            _chosen = r;
            if (s.Contacts.Current == r) s.Contacts.Release();
            else s.Contacts.Touch(r);
            Tick(s);
        }

        public override void Tick(PlaySession s) {
            // Um toggle pode ligar um objeto que traz contatos novos.
            if (EditorApplication.timeSinceStartup > _look) {
                _look = EditorApplication.timeSinceStartup + 2;
                if (!s.Contacts.Receivers().SequenceEqual(_rows.Select(r => r.contact))) Fill(s);
            }
            foreach (var (contact, button, value) in _rows) {
                if (contact == null) continue;
                var why = ContactTouch.WhyNot(contact);
                var on = s.Contacts.Current == contact;
                button.SetEnabled(why == null);
                button.tooltip = Tx.T(why != null ? "Não dá para tocar: " + why : ContactTouch.Kind(contact));
                button.text = Tx.T((on ? "✓ " : "") + contact.name);
                button.EnableInClassList("forge-on", on);
                var p = s.Params.Find(contact.parameter);
                value.text = Tx.T(p == null ? "sem parâmetro" : p.Value.ToString("0.##"));
            }
            if (s.Contacts.Current != null) _chosen = s.Contacts.Current;
            _detail.style.display = _chosen != null ? DisplayStyle.Flex : DisplayStyle.None;
            _depth.SetValueWithoutNotify(s.Contacts.Depth);
            if (_chosen == null) return;
            var param = s.Params.Find(_chosen.parameter);
            _value.text = Tx.T(string.IsNullOrEmpty(_chosen.parameter) ? _chosen.name + ": sem parâmetro"
                : param == null ? $"{_chosen.parameter}: nenhum controller do avatar tem este parâmetro" : $"{param.name} = {param.Value:0.##}");
            _about.text = Tx.T($"{_chosen.name} · {ContactTouch.Kind(_chosen)} · tags: {string.Join(", ", _chosen.collisionTags)}\n"
                + (_chosen.allowOthers && _chosen.allowSelf ? "Você e os outros podem tocar." : _chosen.allowOthers ? "Só os outros podem tocar." : _chosen.allowSelf ? "Só você pode tocar." : "Ninguém pode tocar.")
                + (ContactTouch.WhyNot(_chosen) is string no ? " Agora não responde: " + no + "." : ""));
            if (param != null) _why.Show(s, param.name);
        }
    }

    /// <summary>Procura um blendshape e diz que camadas o escrevem agora e quais poderiam.</summary>
    internal sealed class ShapeFinder : VisualElement {
        private const int Max = 6;
        private readonly TextField _search;
        private readonly Label _result;
        private double _next;

        public ShapeFinder() {
            Add(ForgeTheme.Text("Quem controla este blendshape?", "forge-section"));
            Add(_search = new TextField { tooltip = Tx.T("Parte do nome, por exemplo: smile" )});
            Add(_result = ForgeTheme.Text("", "forge-hint"));
            _search.RegisterValueChangedCallback(_ => _next = 0);
        }

        public void Tick(PlaySession s) {
            if (EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 0.4;
            _result.text = Tx.T(Describe(s, _search.value));
        }

        public static string Describe(PlaySession s, string search) {
            if (string.IsNullOrWhiteSpace(search)) return "Para uma expressão que não aparece: digite o blendshape dela e veja se outra camada o escreve por último.";
            var all = s.Why.Shapes.Where(n => n.IndexOf(search.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(n => n.Length).ToList();
            if (all.Count == 0) return "Nenhuma camada do avatar escreve um blendshape com esse nome.";
            var lines = new List<string>();
            foreach (var shape in all.Take(Max)) {
                var v = s.Why.ValueOf(shape);
                lines.Add($"{shape} = {(v == null ? "não existe na malha agora, então nada aparece" : v.Value.ToString("0.#"))}");
                var writers = s.Why.WritersOf(shape);
                var now = writers.Where(w => w.Now).ToList();
                foreach (var w in now)
                    lines.Add($"   escreve agora: {w.place} ({w.playing}, peso {w.weight:0.##})" + (now.Count > 1 && w.place.order == now[now.Count - 1].place.order ? " · é a última" : ""));
                var idle = writers.Where(w => !w.Now).Select(w => w.place.name).Distinct().ToList();
                if (idle.Count > 0) lines.Add("   também podem escrever: " + string.Join(", ", idle.Take(5)) + (idle.Count > 5 ? $" e mais {idle.Count - 5}" : ""));
            }
            if (all.Count > Max) lines.Add($"… e mais {all.Count - Max}. Escreva mais do nome.");
            return string.Join("\n", lines);
        }
    }
}
