using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>Aba "Física": onde o avatar tem PhysBone, puxar e testar cada um. Nada é gravado no avatar.</summary>
    internal sealed class SwayTab : ForgePlayTab {
        private readonly Button _show, _tug, _shake, _review, _free, _ping;
        private readonly Button[] _winds = new Button[3];
        private readonly KnobRow _force;
        private readonly VisualElement _body, _list;
        private readonly Label _none, _count, _name, _now, _rules, _said, _params;
        private readonly List<(SwayChain chain, Button button, VisualElement dot)> _rows = new List<(SwayChain, Button, VisualElement)>();
        private SwayDesk _desk;

        private static SwayDesk Desk => PlaySession.Current?.Sway;

        public SwayTab() {
            Add(_none = ForgeTheme.Text("Este avatar não tem PhysBones: nada nele balança.", "forge-hint", "forge-warning"));
            Add(_body = new VisualElement());
            _body.Add(ForgeTheme.Text("Mostra no corpo tudo o que tem física e deixa puxar, na aba Scene ou na tela do jogo (Shift + B). Existe só no teste.", "forge-hint"));
            var top = Wrap(_body, null);
            top.Add(_show = Act("Ver e puxar a física", "Cada fita é uma física. Clique escolhe, arraste puxa, e o botão direito fixa enquanto você puxa", d => d.On = !d.On, true));
            top.Add(_review = Act("Testar todas", "Empurra todas de uma vez e diz quais não se mexeram, com o motivo mais provável", d => { d.On = true; d.Review(); }));
            top.Add(_free = Act("Soltar fixadas", "Tudo o que ficou parado na mão volta a balançar", d => d.ReleasePins()));
            _body.Add(_said = ForgeTheme.Text("", "forge-hint"));
            _body.Add(_count = ForgeTheme.Text("", "forge-section"));
            _body.Add(_list = new VisualElement());
            _body.Add(_name = ForgeTheme.Text("", "forge-section"));
            _body.Add(_now = ForgeTheme.Text("", "forge-hint"));
            _body.Add(_rules = ForgeTheme.Text("", "forge-hint"));
            _body.Add(_params = ForgeTheme.Text("", "forge-hint"));
            var one = Wrap(_body, null);
            one.Add(_tug = Act("Puxar e soltar", "Puxa a ponta para fora, solta e mede quanto abriu e em quanto tempo assentou", d => { d.On = true; d.Tug(); }));
            one.Add(_shake = Act("Empurrar", "Um empurrão para o lado, como um passo. Serve também para as que não deixam puxar", d => { d.On = true; d.Shake(); }));
            one.Add(_ping = Act("Mostrar na Hierarchy", "Destaca o objeto deste PhysBone, para você achar o componente", d => { if (d.Selected?.bone != null) EditorGUIUtility.PingObject(d.Selected.bone); }));
            var wind = Wrap(_body, "Vento");
            var names = new[] { "Desligado", "Na escolhida", "Em todas" };
            for (var i = 0; i < 3; i++) {
                var way = (SwayWind)i;
                wind.Add(_winds[i] = Act(names[i], "Rajadas de lado, como num dia de vento. Só empurra: os ajustes do PhysBone não mudam", d => { if (way != SwayWind.Off) d.On = true; d.Wind = way; }));
            }
            _body.Add(_force = new KnobRow(SwayDesk.Strength));
        }

        private static Button Act(string text, string tip, Action<SwayDesk> run, bool main = false) {
            var b = ForgeTheme.Button(text, () => {
                if (Desk is SwayDesk d) run(d);
                SceneView.RepaintAll();
            }, main);
            b.tooltip = Tx.T(tip);
            return b;
        }

        public override void Bind(PlaySession s) {
            _desk = null;
            _rows.Clear();
            _list.Clear();
            var has = s != null && s.Sway != null && s.Sway.Possible;
            _body.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            _none.style.display = s != null && !has ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void Fill(SwayDesk d) {
            _desk = d;
            _rows.Clear();
            _list.Clear();
            foreach (var place in d.Chains.GroupBy(c => c.Place)) {
                var row = Wrap(_list, place.Key);
                foreach (var c in place) {
                    var chain = c;
                    var b = ForgeTheme.Button("", () => {
                        d.On = true;
                        d.Select(chain);
                        SceneView.RepaintAll();
                    });
                    b.style.flexDirection = FlexDirection.Row;
                    b.style.alignItems = Align.Center;
                    var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                    dot.style.width = dot.style.height = 8f;
                    dot.style.marginRight = 7f;
                    dot.style.rotate = new Rotate(45f);
                    b.Add(dot);
                    // Nome do avatar: nunca é traduzido.
                    var name = new Label(c.Name) { pickingMode = PickingMode.Ignore };
                    b.Add(name);
                    // Passar o mouse acende a parte no corpo, sem escolher.
                    b.RegisterCallback<MouseEnterEvent>(_ => { d.Over = chain; SceneView.RepaintAll(); });
                    b.RegisterCallback<MouseLeaveEvent>(_ => { if (d.Over == chain) d.Over = null; });
                    row.Add(b);
                    _rows.Add((c, b, dot));
                }
            }
        }

        public override void Tick(PlaySession s) {
            var d = s.Sway;
            if (d == null || !d.Possible) return;
            if (_desk != d || _rows.Count != d.Chains.Count || _rows[0].chain != d.Chains[0]) Fill(d);
            _show.EnableInClassList("forge-on", d.On);
            _show.text = Tx.T(d.On ? "✓ Física à vista" : "Ver e puxar a física");
            var live = 0;
            foreach (var (c, b, dot) in _rows) {
                var state = c.State;
                if (state != SwayState.Off) live++;
                b.SetEnabled(state != SwayState.Off);
                b.EnableInClassList("forge-on", c == d.Selected);
                dot.style.backgroundColor = SwayArt.Of(state);
                var tip = Tx.T(state == SwayState.Off ? SwayView.WhyOff(c) : state == SwayState.Pinned ? "Fixada" : state == SwayState.Pulled ? "Sendo puxada" : state == SwayState.Locked ? "Não deixa puxar" : "Solta");
                if (b.tooltip != tip) b.tooltip = tip;
            }
            _count.text = Tx.T(live == _rows.Count ? $"{live} partes com física" : $"{live} partes com física · desligadas: {_rows.Count - live}");
            var one = d.Selected;
            var can = one != null && one.Live;
            _name.text = one != null ? one.Name : Tx.T("Nenhuma escolhida");
            _now.text = Tx.T(one == null ? "Clique numa da lista ou no corpo" : SwayView.Now(one));
            _rules.text = one == null ? "" : Tx.T(SwayView.Rules(one));
            _params.text = one == null || string.IsNullOrEmpty(one.Parameter) ? "" : string.Join(" · ", s.Params.All.Where(p => p.name.StartsWith(one.Parameter + "_", StringComparison.Ordinal)).Select(p => $"{p.name} = {p.Value:0.##}"));
            _tug.SetEnabled(can && one.CanPull && !d.Busy);
            _shake.SetEnabled(can && !d.Busy);
            _ping.SetEnabled(one != null);
            _review.SetEnabled(!d.Busy);
            _free.SetEnabled(d.Pins > 0);
            _said.text = d.Busy ? Tx.T("Testando…") : d.Said == null ? "" : Tx.T(d.Said);
            for (var i = 0; i < 3; i++) _winds[i].EnableInClassList("forge-on", (int)d.Wind == i);
            _winds[1].SetEnabled(can);
            _force.Tick();
        }
    }

    /// <summary>A mesma física da tela do jogo, na aba Scene.</summary>
    [InitializeOnLoad]
    internal static class SwayHandles {
        private static readonly int Id = "GodArtzForgeFisica".GetHashCode();
        private static SwayTool _tool;
        private static SwayDesk _desk;
        private static SceneView _view;
        private static bool _hold;
        private static double _last;

        static SwayHandles() {
            SceneView.duringSceneGui += Draw;
            PlaySession.Ending += _ => Close();
            EditorApplication.playModeStateChanged += _ => Close();
            AssemblyReloadEvents.beforeAssemblyReload += Close;
            EditorApplication.update += () => {
                if (_desk == null) return;
                if (PlaySession.Current?.Sway != _desk || !_desk.On) Close();
                else if (_view != null) _view.Repaint();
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
            if (s == null || s.Sway == null || !s.Sway.On || !s.Rig.IsValid) return;
            if (_desk != s.Sway) {
                Close();
                _desk = s.Sway;
                _tool = new SwayTool(_desk);
            }
            var e = Event.current;
            var id = GUIUtility.GetControlID(Id, FocusType.Passive);
            // Com duas Scenes abertas, vale a que tem o mouse.
            if (_view == null || EditorWindow.mouseOverWindow == view && !_hold) _view = view;
            if (_view != view) return;
            var at = HandleUtility.GUIPointToScreenPixelCoordinate(e.mousePosition);
            var over = EditorWindow.mouseOverWindow == view;
            var inside = (e.isMouse || over) && !e.alt && Tools.viewTool != ViewTool.FPS;
            // Trocar de janela no meio do arraste tira o mouse da Scene sem avisar.
            if (_hold && GUIUtility.hotControl != id) {
                _hold = false;
                Step(view, at, false, false, 0f, false);
            }
            switch (e.GetTypeForControl(id)) {
                case EventType.Layout:
                    if (_tool.Ready) HandleUtility.AddDefaultControl(id);
                    break;
                case EventType.MouseMove:
                    Step(view, at, false, false, 0f, inside);
                    break;
                case EventType.MouseDown when e.button == 0 && inside && HandleUtility.nearestControl == id:
                    GUIUtility.hotControl = id;
                    _hold = true;
                    Step(view, at, true, false, 0f, true);
                    e.Use();
                    break;
                case EventType.MouseDown when e.button == 1 && _hold:
                    Step(view, at, false, true, 0f, true);
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    Step(view, at, false, false, 0f, true);
                    e.Use();
                    break;
                case EventType.ScrollWheel when _hold:
                    Step(view, at, false, false, -e.delta.y / 3f, true);
                    e.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id && e.button == 0:
                    GUIUtility.hotControl = 0;
                    _hold = false;
                    Step(view, at, false, false, 0f, inside);
                    e.Use();
                    break;
                case EventType.Repaint:
                    // Com o mouse em outro lugar, quem acende é a lista ou a tela do jogo.
                    if (!_hold && over) Step(view, at, false, false, 0f, inside);
                    else if (!_hold) Step(view, at, false, false, 0f, false);
                    var now = EditorApplication.timeSinceStartup;
                    _tool.Draw(Mathf.Clamp((float)(now - _last), 0.001f, 0.1f));
                    _last = now;
                    if (over && _tool.Hint != null) {
                        Handles.BeginGUI();
                        GUI.Label(new Rect(e.mousePosition.x + 18f, e.mousePosition.y + 12f, 620f, 22f), Tx.T(_tool.Hint), EditorStyles.whiteBoldLabel);
                        Handles.EndGUI();
                    }
                    break;
            }
        }

        private static void Step(SceneView view, Vector2 at, bool press, bool pin, float wheel, bool free) => _tool.Tick(view.camera, at, press, _hold, pin, wheel, free);
    }
}
