using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDKBase;
using Control = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control;
using CType = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.ControlType;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Os botões do menu do avatar que mudam o que se vê: peças, formas do corpo, materiais e cores.
    /// Lê o menu comum com as camadas dele, o VRCFury e o Modular Avatar, sem montar o avatar nem entrar no Play. Nada é gravado.
    /// </summary>
    internal sealed class StillMenu {
        internal enum What { Active, Enabled, Shape, Material, Value }

        /// <summary>Uma coisa que um botão escreve no avatar.</summary>
        internal struct Write {
            public What what;
            /// <summary>Um Transform quando liga um objeto; nos outros, a malha.</summary>
            public Component on;
            public string name;
            public int slot;
            public float value;
            public Material material;
            public (What, Component, string, int) Key => (what, on, name, slot);
            public bool Same(Write o) => what == What.Material ? material == o.material : what == What.Active || what == What.Enabled ? value > 0.5f == o.value > 0.5f : Mathf.Abs(value - o.value) < 0.01f;
        }

        public sealed class Item {
            /// <summary>O que fica guardado na foto. Itens do mesmo parâmetro têm o mesmo.</summary>
            public string id;
            public string name, folder, tool;
            public Texture2D icon;
            public bool slider;
            /// <summary>O valor que o item dá ao parâmetro.</summary>
            public float value = 1f;
            /// <summary>Como ele está na cena.</summary>
            public float usual;
            /// <summary>As peças que ele mostra ou esconde.</summary>
            public readonly HashSet<string> pieces = new HashSet<string>();
            public bool shapes, paints;

            internal Rig rig;
            internal string param;
            internal string[] tags = Array.Empty<string>();
            internal bool rest;
            internal List<Write> on = new List<Write>(), off = new List<Write>();
            internal List<AnimationClip> clips = new List<AnimationClip>();
            internal Transform at;
        }

        /// <summary>O que o avatar mostra com as escolhas de uma foto.</summary>
        public sealed class Outfit {
            public readonly HashSet<string> shown = new HashSet<string>();
            public readonly Dictionary<(SkinnedMeshRenderer mesh, string name), float> shapes = new Dictionary<(SkinnedMeshRenderer, string), float>();
            public readonly Dictionary<(Renderer mesh, int slot), Material> materials = new Dictionary<(Renderer, int), Material>();
            /// <summary>Cor, matiz e outros números dos materiais.</summary>
            public readonly Dictionary<(Renderer mesh, string name), float> values = new Dictionary<(Renderer, string), float>();
        }

        /// <summary>Camadas e parâmetros que conversam entre si.</summary>
        internal sealed class Rig {
            public string name = "";
            public readonly List<Layer> layers = new List<Layer>();
            public readonly Dictionary<string, float> rest = new Dictionary<string, float>();
        }

        internal sealed class Layer {
            public AnimatorStateMachine machine;
            /// <summary>De onde os caminhos dos clipes partem.</summary>
            public Transform at;
            public HashSet<string> reads;
            public AnimatorState start;
            public bool started;
        }

        /// <summary>Um componente do Modular Avatar que age enquanto o objeto dele está ligado.</summary>
        private sealed class React {
            public Transform at;
            public bool inverted;
            public readonly List<(string param, float value)> needs = new List<(string, float)>();
            public readonly List<Write> writes = new List<Write>();
        }

        private sealed class State {
            public readonly Dictionary<(What, Component, string, int), Write> all = new Dictionary<(What, Component, string, int), Write>();
            public void Put(Write w) => all[w.Key] = w;
        }

        private struct Mesh_ { public StillSitter.Piece piece; public Transform[] chain; public bool enabled; }

        private readonly Transform _root;
        private readonly Dictionary<Transform, bool> _active = new Dictionary<Transform, bool>();
        private readonly Dictionary<Transform, Transform> _up = new Dictionary<Transform, Transform>();
        private readonly List<Mesh_> _meshes = new List<Mesh_>();
        private readonly Dictionary<(What, Component, string, int), Write> _scene = new Dictionary<(What, Component, string, int), Write>();
        private readonly List<React> _reacts = new List<React>();
        private readonly Rig _main = new Rig();
        private readonly Dictionary<AnimationClip, List<(EditorCurveBinding at, AnimationCurve curve, ObjectReferenceKeyframe[] keys)>> _clips = new Dictionary<AnimationClip, List<(EditorCurveBinding, AnimationCurve, ObjectReferenceKeyframe[])>>();
        private string _key;
        private Outfit _worn;

        public readonly List<Item> items = new List<Item>();
        /// <summary>O que não foi entendido, com o motivo.</summary>
        public readonly List<string> missed = new List<string>();

        // O que o jogo põe sozinho, com o avatar parado em pé no PC.
        private static readonly Dictionary<string, float> Game = new Dictionary<string, float> {
            ["IsLocal"] = 1f, ["Grounded"] = 1f, ["Upright"] = 1f, ["TrackingType"] = 3f, ["AvatarVersion"] = 3f, ["ScaleFactor"] = 1f, ["ScaleFactorInverse"] = 1f, ["IsAnimatorEnabled"] = 1f
        };

        // Ler ------------------------------------------------------------------------------

        /// <param name="root">A cópia do avatar, com os objetos ligados e desligados como na cena e com os scripts dela.</param>
        /// <param name="pieces">As malhas, na ordem da cópia.</param>
        public StillMenu(Transform root) {
            _root = root;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) (_active[t], _up[t]) = (t == root || t.gameObject.activeSelf, t == root ? null : t.parent);
        }

        /// <summary>Uma malha, antes de o objeto dela ser mexido.</summary>
        public void Add(StillSitter.Piece piece) {
            var chain = new List<Transform>();
            for (var t = piece.renderer.transform; t != null && t != _root; t = _up[t]) chain.Add(t);
            _meshes.Add(new Mesh_ { piece = piece, chain = chain.ToArray(), enabled = piece.renderer.enabled });
        }

        /// <summary>Lê os botões. Uma ferramenta de outra versão só perde os botões dela.</summary>
        public void Read(VRCAvatarDescriptor avatar) {
            void Safe(string who, Action what) {
                try { what(); } catch (Exception e) when (!(e is OutOfMemoryException)) { missed.Add(who + ": " + (e.InnerException ?? e).Message); }
            }
            foreach (var g in Game) _main.rest[g.Key] = g.Value;
            Safe("Menu do avatar", () => {
                if (avatar.customizeAnimationLayers && avatar.baseAnimationLayers != null)
                    foreach (var l in avatar.baseAnimationLayers) if (l.type == VRCAvatarDescriptor.AnimLayerType.FX && !l.isDefault) Controller(_main, l.animatorController, _root);
                if (!avatar.customExpressions) return;
                Params(_main, avatar.expressionParameters);
                Walk(_main, avatar.expressionsMenu, "", "Menu", new List<VRCExpressionsMenu>());
            });
            var all = _root.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c != null).ToArray();
            foreach (var c in all) {
                var kind = c.GetType().FullName ?? "";
                if (kind == "VF.Model.VRCFury") Safe(c.name, () => Fury(c));
                else if (kind.StartsWith("nadena.dev.modular_avatar.core.", StringComparison.Ordinal)) Safe(c.name, () => Modular(c, kind.Substring(kind.LastIndexOf('.') + 1)));
            }
            foreach (var c in all) if (c.GetType().Name == "ModularAvatarMenuItem") Safe(c.name, () => ModularItem(c));
            foreach (var c in all) if ((c.GetType().FullName ?? "").StartsWith("nadena.dev.modular_avatar.core.", StringComparison.Ordinal)) Safe(c.name, () => Reactive(c));
            foreach (var i in items.ToList()) Safe(i.name, () => Learn(i));
            items.RemoveAll(i => i.pieces.Count == 0 && !i.shapes && !i.paints);
            // O mesmo menu instalado por dois caminhos aparece uma vez só.
            var seen = new HashSet<(string, float, string)>();
            items.RemoveAll(i => !seen.Add((i.id, i.value, i.folder + "/" + i.name)));
            _worn = null;
        }

        private static string Text(object v) => v as string ?? "";

        private static float Number(object v) => v is bool b ? b ? 1f : 0f : Convert.ToSingle(v);

        /// <summary>O objeto que um campo do VRCFury ou do Modular Avatar guarda.</summary>
        private static Object Held(object wrap) => wrap == null ? null : ClothJoin.Get(wrap, "objRef") as Object;

        private void Params(Rig rig, VRCExpressionParameters list) {
            if (list == null || list.parameters == null) return;
            foreach (var p in list.parameters) if (p != null && !string.IsNullOrEmpty(p.name)) rig.rest[p.name] = p.defaultValue;
        }

        private void Controller(Rig rig, RuntimeAnimatorController c, Transform at) {
            while (c is AnimatorOverrideController o) c = o.runtimeAnimatorController;
            if (!(c is AnimatorController made)) return;
            foreach (var p in made.parameters)
                if (!rig.rest.ContainsKey(p.name)) rig.rest[p.name] = p.type == AnimatorControllerParameterType.Float ? p.defaultFloat : p.type == AnimatorControllerParameterType.Int ? p.defaultInt : p.defaultBool ? 1f : 0f;
            var layers = made.layers;
            for (var i = 0; i < layers.Length; i++) {
                if (layers[i].stateMachine == null || layers[i].syncedLayerIndex >= 0 || i > 0 && layers[i].defaultWeight <= 0f) continue;
                var l = new Layer { machine = layers[i].stateMachine, at = at, reads = new HashSet<string>() };
                Reads(l.machine, l.reads);
                if (l.reads.Count > 0) rig.layers.Add(l);
            }
        }

        private static void Reads(AnimatorStateMachine m, HashSet<string> into) {
            void Of(IEnumerable<AnimatorTransitionBase> all) { foreach (var t in all) if (t != null) foreach (var c in t.conditions) into.Add(c.parameter); }
            Of(m.anyStateTransitions);
            Of(m.entryTransitions);
            foreach (var s in m.states) {
                if (s.state == null) continue;
                Of(s.state.transitions);
                if (s.state.timeParameterActive) into.Add(s.state.timeParameter);
                Tree(s.state.motion);
            }
            foreach (var c in m.stateMachines) if (c.stateMachine != null) Reads(c.stateMachine, into);

            void Tree(Motion motion) {
                if (!(motion is BlendTree t)) return;
                if (t.blendType != BlendTreeType.Direct) into.Add(t.blendParameter);
                if (t.blendType != BlendTreeType.Direct && t.blendType != BlendTreeType.Simple1D) into.Add(t.blendParameterY);
                foreach (var c in t.children) { if (t.blendType == BlendTreeType.Direct) into.Add(c.directBlendParameter); Tree(c.motion); }
            }
        }

        private void Walk(Rig rig, VRCExpressionsMenu menu, string at, string tool, List<VRCExpressionsMenu> above) {
            if (menu == null || menu.controls == null || above.Contains(menu)) return;
            above.Add(menu);
            foreach (var c in menu.controls) {
                if (c == null) continue;
                var name = MenuNavigator.Clean(c.name);
                if (c.type == CType.SubMenu) Walk(rig, c.subMenu, at == "" ? name : at + "/" + name, tool, above);
                else Entry(rig, c, name, at, tool);
            }
            above.RemoveAt(above.Count - 1);
        }

        private void Entry(Rig rig, Control c, string name, string at, string tool) {
            var turns = c.type == CType.RadialPuppet;
            if (!turns && c.type != CType.Toggle && c.type != CType.Button) return;
            var param = turns ? c.subParameters != null && c.subParameters.Length > 0 ? c.subParameters[0]?.name : null : c.parameter?.name;
            if (string.IsNullOrEmpty(param)) return;
            items.Add(new Item { id = "p|" + rig.name + "|" + param, name = name, folder = at, tool = tool, icon = c.icon, slider = turns, value = turns ? 1f : c.value, rig = rig, param = param });
        }

        // VRCFury --------------------------------------------------------------------------

        private void Fury(MonoBehaviour c) {
            var get = c.GetType().GetMethod("GetAllFeatures", ClothJoin.Any) ?? throw new MissingMethodException("GetAllFeatures");
            var at = AnimationUtility.CalculateTransformPath(c.transform, _root);
            var n = 0;
            foreach (var f in (IEnumerable)get.Invoke(c, null)) {
                if (f == null) continue;
                n++;
                if (f.GetType().Name == "Toggle") Toggle(c, f, "f|" + at + "|" + n);
                else if (f.GetType().Name == "FullController") Full(c, f, at + "|" + n);
            }
        }

        private void Toggle(MonoBehaviour c, object f, string id) {
            var path = Text(ClothJoin.Get(f, "name"));
            if (path == "") return;
            var cut = path.LastIndexOf('/');
            var i = new Item { name = MenuNavigator.Clean(path.Substring(cut + 1)), folder = cut < 0 ? "" : path.Substring(0, cut), tool = "VRCFury", slider = (bool)ClothJoin.Get(f, "slider"), at = c.transform, id = id + "|" + path };
            i.usual = i.slider ? Number(ClothJoin.Get(f, "defaultSliderValue")) : Number(ClothJoin.Get(f, "defaultOn"));
            i.rest = (bool)ClothJoin.Get(f, "exclusiveOffState");
            if ((bool)ClothJoin.Get(f, "enableExclusiveTag")) i.tags = Text(ClothJoin.Get(f, "exclusiveTag")).Split(',').Select(t => t.Trim()).Where(t => t != "").ToArray();
            if ((bool)ClothJoin.Get(f, "enableIcon")) i.icon = Held(ClothJoin.Get(f, "icon")) as Texture2D;
            foreach (var a in (IEnumerable)ClothJoin.Get(ClothJoin.Get(f, "state"), "actions")) if (a != null) Act(i, a);
            items.Add(i);
        }

        private void Act(Item i, object a) {
            switch (a.GetType().Name) {
                case "ObjectToggleAction": {
                    if (!(ClothJoin.Get(a, "obj") is GameObject g) || g == null || !_active.ContainsKey(g.transform)) return;
                    var mode = ClothJoin.Get(a, "mode").ToString();
                    var on = mode == "TurnOn" || mode == "Toggle" && !_active[g.transform];
                    i.on.Add(new Write { what = What.Active, on = g.transform, value = on ? 1f : 0f });
                    i.off.Add(new Write { what = What.Active, on = g.transform, value = on ? 0f : 1f });
                    return;
                }
                case "BlendShapeAction": {
                    var name = Text(ClothJoin.Get(a, "blendShape"));
                    var only = (bool)ClothJoin.Get(a, "allRenderers") ? null : ClothJoin.Get(a, "renderer") as Renderer;
                    foreach (var m in _meshes) {
                        if (!(m.piece.renderer is SkinnedMeshRenderer s) || s.sharedMesh == null || only != null && only != s || s.sharedMesh.GetBlendShapeIndex(name) < 0) continue;
                        i.on.Add(new Write { what = What.Shape, on = s, name = name, value = Number(ClothJoin.Get(a, "blendShapeValue")) });
                    }
                    return;
                }
                case "MaterialAction": {
                    if (!(ClothJoin.Get(a, "renderer") is Renderer r) || r == null) return;
                    if (Held(ClothJoin.Get(a, "mat")) is Material mat && mat != null) i.on.Add(new Write { what = What.Material, on = r, slot = (int)ClothJoin.Get(a, "materialIndex"), material = mat });
                    return;
                }
                case "AnimationClipAction":
                    if (Held(ClothJoin.Get(a, "clip")) is AnimationClip clip && clip != null) i.clips.Add(clip);
                    return;
            }
        }

        private void Full(MonoBehaviour c, object f, string id) {
            var rig = new Rig { name = id };
            foreach (var g in Game) rig.rest[g.Key] = g.Value;
            var at = ClothJoin.Get(f, "rootObjOverride") is GameObject o && o != null ? o.transform : c.transform;
            foreach (var p in (IEnumerable)ClothJoin.Get(f, "prms")) if (p != null) Params(rig, Held(ClothJoin.Get(p, "parameters")) as VRCExpressionParameters);
            foreach (var k in (IEnumerable)ClothJoin.Get(f, "controllers")) if (k != null && ClothJoin.Get(k, "type").ToString() == "FX") Controller(rig, Held(ClothJoin.Get(k, "controller")) as RuntimeAnimatorController, at);
            if (rig.layers.Count == 0) return;
            foreach (var m in (IEnumerable)ClothJoin.Get(f, "menus")) if (m != null) Walk(rig, Held(ClothJoin.Get(m, "menu")) as VRCExpressionsMenu, Text(ClothJoin.Get(m, "prefix")), "VRCFury", new List<VRCExpressionsMenu>());
        }

        // Modular Avatar -------------------------------------------------------------------

        private void Modular(MonoBehaviour c, string kind) {
            if (kind == "ModularAvatarMergeAnimator") {
                if (ClothJoin.Get(c, "layerType").ToString() != "FX") return;
                var at = ClothJoin.Get(c, "pathMode").ToString() == "Absolute" ? _root : Target(ClothJoin.Get(c, "relativePathRoot"), c) ?? c.transform;
                Controller(_main, ClothJoin.Get(c, "animator") as RuntimeAnimatorController, at);
            } else if (kind == "ModularAvatarMenuInstaller") {
                Walk(_main, ClothJoin.Get(c, "menuToAppend") as VRCExpressionsMenu, "", "Modular Avatar", new List<VRCExpressionsMenu>());
            } else if (kind == "ModularAvatarParameters") {
                foreach (var p in (IEnumerable)ClothJoin.Get(c, "parameters")) {
                    var name = Text(ClothJoin.Get(p, "nameOrPrefix"));
                    if (name != "" && !(bool)ClothJoin.Get(p, "isPrefix")) _main.rest[name] = Number(ClothJoin.Get(p, "defaultValue"));
                }
            }
        }

        /// <summary>O objeto a que uma referência do Modular Avatar leva.</summary>
        private Transform Target(object reference, Component from) {
            if (reference == null) return null;
            if (ClothJoin.Get(reference, "targetObject") is GameObject g && g != null && _active.ContainsKey(g.transform)) return g.transform;
            var path = Text(ClothJoin.Get(reference, "referencePath"));
            return path == "" ? null : path == "$$$AVATAR_ROOT$$$" ? _root : _root.Find(path);
        }

        private readonly Dictionary<Transform, (string param, float value)> _switches = new Dictionary<Transform, (string, float)>();
        private readonly Dictionary<string, int> _shared = new Dictionary<string, int>();

        private void ModularItem(MonoBehaviour c) {
            if (!(ClothJoin.Get(c, "Control") is Control control)) return;
            if (control.type == CType.SubMenu) {
                if (ClothJoin.Get(c, "MenuSource").ToString() == "MenuAsset") Walk(_main, control.subMenu, Label(c), "Modular Avatar", new List<VRCExpressionsMenu>());
                return;
            }
            var turns = control.type == CType.RadialPuppet;
            if (!turns && control.type != CType.Toggle && control.type != CType.Button) return;
            var param = turns ? control.subParameters != null && control.subParameters.Length > 0 ? control.subParameters[0]?.name : null : control.parameter?.name;
            // Sem nome, o Modular Avatar inventa um só para este item.
            if (string.IsNullOrEmpty(param)) param = "ma:" + AnimationUtility.CalculateTransformPath(c.transform, _root);
            var value = turns ? 1f : control.value;
            if (!turns && (bool)ClothJoin.Get(c, "automaticValue")) {
                _shared.TryGetValue(param, out var before);
                _shared[param] = before + 1;
                value = before + 1;
            }
            if ((bool)ClothJoin.Get(c, "isDefault")) _main.rest[param] = value;
            else if (!_main.rest.ContainsKey(param)) _main.rest[param] = 0f;
            _switches[c.transform] = (param, value);
            var folder = new List<string>();
            for (var t = c.transform.parent; t != null && t != _root; t = t.parent)
                if (t.GetComponents<MonoBehaviour>().FirstOrDefault(k => k != null && k.GetType().Name == "ModularAvatarMenuItem") is { } up) folder.Insert(0, Label(up));
            items.Add(new Item { id = "p||" + param, name = Label(c), folder = string.Join("/", folder), tool = "Modular Avatar", icon = control.icon, slider = turns, value = value, rig = _main, param = param });
        }

        private static string Label(MonoBehaviour c) {
            var own = c.GetType().GetField("label", ClothJoin.Any)?.GetValue(c) as string;
            return MenuNavigator.Clean(string.IsNullOrEmpty(own) ? c.name : own);
        }

        private void Reactive(MonoBehaviour c) {
            var kind = c.GetType().Name;
            if (kind != "ModularAvatarObjectToggle" && kind != "ModularAvatarShapeChanger" && kind != "ModularAvatarMaterialSetter") return;
            var r = new React { at = c.transform, inverted = (bool)ClothJoin.Get(c, "Inverted") };
            for (var t = c.transform; t != null; t = _up[t]) if (_switches.TryGetValue(t, out var s)) r.needs.Add(s);
            foreach (var o in (IEnumerable)ClothJoin.Get(c, kind == "ModularAvatarShapeChanger" ? "Shapes" : "Objects")) {
                var to = Target(ClothJoin.Get(o, "Object"), c);
                if (to == null) continue;
                if (kind == "ModularAvatarObjectToggle") r.writes.Add(new Write { what = What.Active, on = to, value = (bool)ClothJoin.Get(o, "Active") ? 1f : 0f });
                else if (kind == "ModularAvatarShapeChanger") {
                    var name = Text(ClothJoin.Get(o, "ShapeName"));
                    if (to.GetComponent<SkinnedMeshRenderer>() is not { } s || s == null || s.sharedMesh == null || s.sharedMesh.GetBlendShapeIndex(name) < 0) continue;
                    // Apagar a parte do corpo dá na mesma que encolhê-la inteira.
                    r.writes.Add(new Write { what = What.Shape, on = s, name = name, value = ClothJoin.Get(o, "ChangeType").ToString() == "Delete" ? 100f : Number(ClothJoin.Get(o, "Value")) });
                } else if (to.GetComponent<Renderer>() is { } mesh && mesh != null && ClothJoin.Get(o, "Material") is Material mat && mat != null)
                    r.writes.Add(new Write { what = What.Material, on = mesh, slot = (int)ClothJoin.Get(o, "MaterialIndex"), material = mat });
            }
            if (r.writes.Count > 0) _reacts.Add(r);
        }

        // Clipes ---------------------------------------------------------------------------

        private List<(EditorCurveBinding at, AnimationCurve curve, ObjectReferenceKeyframe[] keys)> Curves(AnimationClip clip) {
            if (_clips.TryGetValue(clip, out var known)) return known;
            var all = new List<(EditorCurveBinding, AnimationCurve, ObjectReferenceKeyframe[])>();
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
                if (b.type == typeof(GameObject) && b.propertyName == "m_IsActive" || typeof(Renderer).IsAssignableFrom(b.type) && (b.propertyName == "m_Enabled" || b.propertyName.StartsWith("blendShape.", StringComparison.Ordinal) || b.propertyName.StartsWith("material.", StringComparison.Ordinal)))
                    all.Add((b, AnimationUtility.GetEditorCurve(clip, b), null));
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                if (typeof(Renderer).IsAssignableFrom(b.type) && b.propertyName.StartsWith("m_Materials.Array.data[", StringComparison.Ordinal)) all.Add((b, null, AnimationUtility.GetObjectReferenceCurve(clip, b)));
            return _clips[clip] = all;
        }

        /// <summary>O objeto de um caminho. Uma peça instalada pode ter os caminhos a partir dela ou de quem está acima.</summary>
        private Transform Resolve(Transform at, string path) {
            for (var t = at; t != null; t = _up.TryGetValue(t, out var up) ? up : null) {
                var found = path == "" ? t : t.Find(path);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>O que um clipe escreve num momento dele, somado com o peso que ele tem.</summary>
        /// <param name="moment">De 0 a 1. Negativo: o fim, ou o começo num clipe que repete.</param>
        private void Sample(AnimationClip clip, Transform at, float weight, float moment, Dictionary<(What, Component, string, int), (Write write, float sum)> into) {
            var time = moment >= 0f ? moment * clip.length : AnimationUtility.GetAnimationClipSettings(clip).loopTime ? 0f : clip.length;
            foreach (var (b, curve, keys) in Curves(clip)) {
                var t = Resolve(at, b.path);
                if (t == null) continue;
                var w = new Write();
                if (b.type == typeof(GameObject)) (w.what, w.on) = (What.Active, t);
                else {
                    if (t.GetComponent<Renderer>() is not { } r || r == null) continue;
                    w.on = r;
                    if (keys != null) {
                        w.what = What.Material;
                        w.slot = int.TryParse(b.propertyName.Substring(23).TrimEnd(']'), out var slot) ? slot : 0;
                        foreach (var k in keys) if (w.material == null || k.time <= time + 1e-4f) w.material = k.value as Material;
                        if (w.material == null) continue;
                    } else if (b.propertyName == "m_Enabled") w.what = What.Enabled;
                    else if (b.propertyName.StartsWith("blendShape.", StringComparison.Ordinal)) {
                        (w.what, w.name) = (What.Shape, b.propertyName.Substring(11));
                        if (!(r is SkinnedMeshRenderer s) || s.sharedMesh == null || s.sharedMesh.GetBlendShapeIndex(w.name) < 0) continue;
                    } else (w.what, w.name) = (What.Value, b.propertyName.Substring(9));
                }
                if (curve != null) w.value = curve.Evaluate(time) * weight;
                if (into.TryGetValue(w.Key, out var had)) { w.value += had.write.value; if (w.what == What.Material && had.sum > weight) w.material = had.write.material; }
                into[w.Key] = (w, had.sum + weight);
            }
        }

        private static float Of(Dictionary<string, float> values, string name) => name != null && values.TryGetValue(name, out var v) ? v : 0f;

        private void Play(Motion motion, Transform at, float weight, float moment, Dictionary<string, float> values, Dictionary<(What, Component, string, int), (Write, float)> into) {
            if (motion == null || weight <= 0.001f) return;
            if (motion is AnimationClip clip) { Sample(clip, at, weight, moment, into); return; }
            if (!(motion is BlendTree t)) return;
            var kids = t.children;
            if (kids.Length == 0) return;
            if (t.blendType == BlendTreeType.Direct) {
                foreach (var k in kids) Play(k.motion, at, weight * Of(values, k.directBlendParameter), moment, values, into);
                return;
            }
            var x = Of(values, t.blendParameter);
            if (t.blendType == BlendTreeType.Simple1D) {
                var next = Array.FindIndex(kids, k => k.threshold >= x);
                if (next == 0 || next < 0) { Play(kids[next < 0 ? kids.Length - 1 : 0].motion, at, weight, moment, values, into); return; }
                var part = Mathf.InverseLerp(kids[next - 1].threshold, kids[next].threshold, x);
                Play(kids[next - 1].motion, at, weight * (1f - part), moment, values, into);
                Play(kids[next].motion, at, weight * part, moment, values, into);
                return;
            }
            // Dois eixos: o ponto mais perto basta para uma foto.
            var here = new Vector2(x, Of(values, t.blendParameterY));
            Play(kids.OrderBy(k => (k.position - here).sqrMagnitude).First().motion, at, weight, moment, values, into);
        }

        // Camadas --------------------------------------------------------------------------

        private static bool Passes(AnimatorTransitionBase t, Dictionary<string, float> values) {
            foreach (var c in t.conditions) {
                var v = Of(values, c.parameter);
                var ok = c.mode switch {
                    AnimatorConditionMode.If => v > 0.5f, AnimatorConditionMode.IfNot => v <= 0.5f, AnimatorConditionMode.Greater => v > c.threshold,
                    AnimatorConditionMode.Less => v < c.threshold, AnimatorConditionMode.Equals => Mathf.RoundToInt(v) == Mathf.RoundToInt(c.threshold), _ => Mathf.RoundToInt(v) != Mathf.RoundToInt(c.threshold)
                };
                if (!ok) return false;
            }
            return true;
        }

        private static AnimatorState Enter(AnimatorStateMachine m, Dictionary<string, float> values, int deep = 0) {
            if (m == null || deep > 8) return null;
            foreach (var t in m.entryTransitions) if (!t.mute && Passes(t, values)) return t.destinationState != null ? t.destinationState : Enter(t.destinationStateMachine, values, deep + 1);
            return m.defaultState != null ? m.defaultState : null;
        }

        /// <summary>O estado em que a camada para com estes valores.</summary>
        private static AnimatorState Settle(Layer l, AnimatorState from, Dictionary<string, float> values, Action<AnimatorState> entered) {
            var now = from != null ? from : Enter(l.machine, values);
            var seen = new HashSet<AnimatorState>();
            while (now != null && seen.Add(now) && seen.Count < 32) {
                AnimatorTransitionBase go = null;
                foreach (var t in l.machine.anyStateTransitions) if (!t.mute && t.destinationState != now && t.conditions.Length > 0 && Passes(t, values)) { go = t; break; }
                if (go == null) foreach (var t in now.transitions) if (!t.mute && (t.conditions.Length > 0 || t.hasExitTime) && Passes(t, values)) { go = t; break; }
                if (go == null) break;
                var to = go.destinationState != null ? go.destinationState : Enter(go.destinationStateMachine != null ? go.destinationStateMachine : l.machine, values);
                if (to == null) break;
                now = to;
                entered?.Invoke(now);
            }
            return now;
        }

        /// <summary>O que as camadas escrevem quando estes parâmetros mudam. Só as que os leem falam: o resto fica como na cena.</summary>
        /// <param name="touched">Ganha os parâmetros que o próprio avatar mudou em resposta.</param>
        private List<Write> Run(Rig rig, Dictionary<string, float> values, HashSet<string> touched) {
            var ends = new Dictionary<Layer, AnimatorState>();
            for (var round = 0; round < 4; round++) {
                var moved = false;
                foreach (var l in rig.layers) {
                    if (!l.reads.Overlaps(touched)) continue;
                    if (!l.started) (l.start, l.started) = (Settle(l, null, rig.rest, null), true);
                    ends[l] = Settle(l, l.start, values, s => {
                        foreach (var b in s.behaviours) {
                            if (!(b is VRC_AvatarParameterDriver d) || d.parameters == null) continue;
                            foreach (var p in d.parameters) {
                                float v;
                                if (p.type == VRC_AvatarParameterDriver.ChangeType.Set) v = p.value;
                                else if (p.type == VRC_AvatarParameterDriver.ChangeType.Copy) v = Of(values, p.source);
                                else continue;
                                if (Mathf.Abs(Of(values, p.name) - v) < 1e-4f) continue;
                                values[p.name] = v;
                                touched.Add(p.name);
                                moved = true;
                            }
                        }
                    });
                }
                if (!moved) break;
            }
            var all = new List<Write>();
            foreach (var l in rig.layers) {
                if (!ends.TryGetValue(l, out var s) || s == null) continue;
                var sum = new Dictionary<(What, Component, string, int), (Write write, float sum)>();
                Play(s.motion, l.at, 1f, s.timeParameterActive ? Mathf.Clamp01(Of(values, s.timeParameter)) : -1f, values, sum);
                foreach (var (w, part) in sum.Values) {
                    var one = w;
                    // O que falta de peso fica com o valor da cena.
                    if (part < 0.999f && w.what != What.Material) one.value += Scene(w).value * (1f - part);
                    all.Add(one);
                }
            }
            return all;
        }

        /// <summary>O que o avatar tem na cena neste lugar.</summary>
        private Write Scene(Write w) {
            if (_scene.TryGetValue(w.Key, out var known)) return known;
            var s = w;
            switch (w.what) {
                case What.Active: s.value = _active.TryGetValue((Transform)w.on, out var on) && on ? 1f : 0f; break;
                case What.Enabled: s.value = _meshes.Any(m => m.piece.renderer == w.on && m.enabled) ? 1f : 0f; break;
                case What.Shape: { var mesh = (SkinnedMeshRenderer)w.on; s.value = mesh.GetBlendShapeWeight(mesh.sharedMesh.GetBlendShapeIndex(w.name)); break; }
                case What.Material: { var mats = ((Renderer)w.on).sharedMaterials; s.material = w.slot >= 0 && w.slot < mats.Length ? mats[w.slot] : null; break; }
                case What.Value: s.value = Paint((Renderer)w.on, w.name); break;
            }
            return _scene[w.Key] = s;
        }

        /// <summary>O número de um material, como "_Hue" ou "_Color.r".</summary>
        private static float Paint(Renderer r, string name) {
            var dot = name.LastIndexOf('.');
            var part = dot > 0 && dot == name.Length - 2 ? "rgbaxyzw".IndexOf(name[dot + 1]) : -1;
            var head = part >= 0 ? name.Substring(0, dot) : name;
            foreach (var m in r.sharedMaterials) {
                if (m == null || !m.HasProperty(head)) continue;
                return part >= 0 ? m.GetVector(head)[part % 4] : m.GetFloat(head);
            }
            return 0f;
        }

        // Conhecer cada botão ----------------------------------------------------------------

        private void Learn(Item i) {
            if (i.param == null) {
                var on = new Dictionary<(What, Component, string, int), (Write write, float sum)>();
                foreach (var c in i.clips) Sample(c, i.at, 1f, i.slider ? 1f : -1f, on);
                if (!i.slider || i.clips.All(c => c.length < 0.02f)) { i.on.AddRange(on.Values.Select(w => w.write)); i.clips.Clear(); }
                foreach (var w in i.on.Where(w => w.what != What.Active || !i.off.Any(o => o.Key == w.Key)).ToList()) i.off.Add(Scene(w));
                Mark(i, i.on.Concat(i.slider ? on.Values.Select(w => w.write) : Enumerable.Empty<Write>()), i.off);
            } else {
                var rest = Of(i.rig.rest, i.param);
                List<Write> With(float v) => Run(i.rig, new Dictionary<string, float>(i.rig.rest) { [i.param] = v }, new HashSet<string> { i.param });
                var other = i.slider ? 0f : Mathf.Abs(i.value) < 0.001f ? 1f : 0f;
                (i.on, i.off) = (With(i.value), With(other));
                i.usual = i.slider ? rest : Mathf.Abs(rest - i.value) < 0.01f ? 1f : 0f;
                // Um botão que gira pode só mudar no meio do caminho.
                Mark(i, i.slider ? i.on.Concat(With(0.5f)) : i.on, i.off);
                foreach (var r in _reacts.Where(r => r.needs.Any(n => n.param == i.param && Mathf.Abs(n.value - i.value) < 0.01f)))
                    foreach (var w in r.writes) Mark(i, w);
            }
            if (i.slider) return;
            // Na cena ele pode já estar vestido, seja qual for o valor de fábrica.
            bool Like(List<Write> all, List<Write> not) {
                var differ = all.Where(w => w.what != What.Value && not.Any(o => o.Key == w.Key && !o.Same(w))).ToList();
                return differ.Count > 0 && differ.All(w => Scene(w).Same(w));
            }
            bool on_ = Like(i.on, i.off), off_ = Like(i.off, i.on);
            if (on_ != off_) i.usual = on_ ? 1f : 0f;
        }

        private void Mark(Item i, IEnumerable<Write> on, List<Write> off) {
            foreach (var w in on) {
                var o = off.FindIndex(k => k.Key == w.Key);
                if (!(o >= 0 ? off[o] : Scene(w)).Same(w)) Mark(i, w);
            }
        }

        private void Mark(Item i, Write w) {
            if (w.what == What.Active) foreach (var m in _meshes) { if (Array.IndexOf(m.chain, (Transform)w.on) >= 0) i.pieces.Add(m.piece.id); }
            else if (w.what == What.Enabled) foreach (var m in _meshes) { if (m.piece.renderer == w.on) i.pieces.Add(m.piece.id); }
            else if (w.what == What.Shape) i.shapes = true;
            else i.paints = true;
        }

        // Escolher -------------------------------------------------------------------------

        /// <summary>Quanto o item vale nesta pessoa: 0 ou 1 num botão, de 0 a 1 numa barra.</summary>
        public float Now(Item i, StillOne s) {
            var c = s.menu.Find(k => k.id == i.id);
            return c == null ? i.usual : i.param == null || i.slider ? c.value : Mathf.Abs(c.value - i.value) < 0.01f ? 1f : 0f;
        }

        /// <summary>Liga, desliga ou gira um item. Quem não pode ficar junto com ele sai, como no jogo.</summary>
        public void Set(Item i, StillOne s, float v) {
            void Put(string id, float value) {
                // Desligar de novo o que nasceu desligado é voltar à cena.
                if (value <= 0f && items.Find(k => k.id == id) is { param: null, slider: false, usual: 0f }) { s.menu.RemoveAll(k => k.id == id); return; }
                var c = s.menu.Find(k => k.id == id);
                if (c == null) s.menu.Add(new StillShot.Choice { id = id, value = value }); else c.value = value;
            }
            // O botão manda nas peças dele: o que foi escondido à mão deixa de valer.
            if (!i.slider) { s.on.RemoveAll(i.pieces.Contains); s.off.RemoveAll(i.pieces.Contains); }
            if (i.param == null) {
                Put(i.id, v);
                if (i.tags.Length == 0 || i.slider) return;
                var same = items.Where(k => k != i && k.param == null && k.tags.Intersect(i.tags).Any()).ToList();
                if (v > 0f) foreach (var k in same.Where(k => Now(k, s) > 0f)) Put(k.id, 0f);
                else if (same.Find(k => k.rest) is { } fall && same.All(k => Now(k, s) <= 0f)) Put(fall.id, 1f);
                return;
            }
            var value = i.slider ? v : v > 0f ? i.value : Mathf.Abs(i.value) < 0.001f ? 1f : 0f;
            Put(i.id, value);
            // O próprio avatar pode mudar outros parâmetros em resposta.
            var (values, touched) = Values(i.rig, s);
            var before = new HashSet<string>(touched);
            Run(i.rig, values, touched);
            foreach (var p in touched) if (items.Any(k => k.rig == i.rig && k.param == p) && (!before.Contains(p) || p != i.param)) Put("p|" + i.rig.name + "|" + p, values[p]);
        }

        private (Dictionary<string, float> values, HashSet<string> touched) Values(Rig rig, StillOne s) {
            var values = new Dictionary<string, float>(rig.rest);
            var touched = new HashSet<string>();
            var head = "p|" + rig.name + "|";
            foreach (var c in s.menu) {
                if (!c.id.StartsWith(head, StringComparison.Ordinal)) continue;
                var name = c.id.Substring(head.Length);
                values[name] = c.value;
                touched.Add(name);
            }
            return (values, touched);
        }

        // Vestir ---------------------------------------------------------------------------

        /// <summary>O que aparece com as escolhas desta pessoa: primeiro o menu, depois o que foi posto ou tirado à mão.</summary>
        public Outfit Wear(StillOne s) {
            var key = string.Join("\n", s.menu.Select(c => c.id + "=" + c.value.ToString("R"))) + "\n+" + string.Join("\n", s.on) + "\n-" + string.Join("\n", s.off);
            if (_worn != null && key == _key) return _worn;
            _key = key;
            var now = new State();
            var mine = items.Where(i => i.param == null).Select(i => (item: i, choice: s.menu.Find(c => c.id == i.id))).Where(x => x.choice != null).ToList();
            foreach (var (i, c) in mine) if (c.value <= 0f) foreach (var w in i.off) now.Put(w);
            foreach (var (i, c) in mine) if (c.value > 0f) foreach (var w in Amount(i, c.value)) now.Put(w);
            foreach (var rig in items.Where(i => i.param != null).Select(i => i.rig).Distinct()) {
                var (values, touched) = Values(rig, s);
                if (touched.Count > 0) foreach (var w in Run(rig, values, touched)) now.Put(w);
            }
            Dress(now, s);

            var made = new Outfit();
            foreach (var m in _meshes) if (Seen(m, now, s)) made.shown.Add(m.piece.id);
            Follow(now, s, made);
            foreach (var w in now.all.Values) {
                if (w.what == What.Shape) made.shapes[((SkinnedMeshRenderer)w.on, w.name)] = w.value;
                else if (w.what == What.Material) made.materials[((Renderer)w.on, w.slot)] = w.material;
                else if (w.what == What.Value) made.values[((Renderer)w.on, w.name)] = w.value;
            }
            return _worn = made;
        }

        /// <summary>O que uma barra do VRCFury escreve num ponto dela.</summary>
        private IEnumerable<Write> Amount(Item i, float v) {
            if (!i.slider) return i.on;
            var into = new Dictionary<(What, Component, string, int), (Write write, float sum)>();
            foreach (var c in i.clips) Sample(c, i.at, 1f, v, into);
            return i.on.Select(w => { if (w.what == What.Shape || w.what == What.Value) w.value = Mathf.Lerp(Scene(w).value, w.value, v); return w; }).Concat(into.Values.Select(x => x.write));
        }

        private bool On(Transform t, State now) => now.all.TryGetValue((What.Active, t, null, 0), out var w) ? w.value > 0.5f : !_active.TryGetValue(t, out var on) || on;

        private bool Seen(Mesh_ m, State now, StillOne s) {
            if (s.off.Contains(m.piece.id)) return false;
            if (s.on.Contains(m.piece.id)) return true;
            return (now.all.TryGetValue((What.Enabled, m.piece.renderer, null, 0), out var e) ? e.value > 0.5f : m.enabled) && m.chain.All(t => On(t, now));
        }

        /// <summary>Modular Avatar: cada componente age enquanto o objeto dele está ligado. Um pode ligar o objeto do outro.</summary>
        private void Dress(State now, StillOne s) {
            if (_reacts.Count == 0) return;
            var (values, _) = Values(_main, s);
            var own = now.all.ToDictionary(k => k.Key, k => k.Value);
            var last = "";
            for (var pass = 0; pass < 5; pass++) {
                var acts = _reacts.Select(r => Acts(r, now, s, values)).ToArray();
                var mark = string.Concat(acts.Select(a => a ? '1' : '0'));
                if (mark == last) break;
                last = mark;
                now.all.Clear();
                foreach (var k in own) now.all[k.Key] = k.Value;
                for (var i = 0; i < acts.Length; i++) if (acts[i]) foreach (var w in _reacts[i].writes) now.Put(w);
            }
        }

        private bool Acts(React r, State now, StillOne s, Dictionary<string, float> values) {
            var on = r.needs.All(n => Mathf.Abs(Of(values, n.param) - n.value) < 0.01f);
            for (var t = r.at; on && t != null && t != _root; t = _up[t]) on = On(t, now);
            // A peça em que ele está foi tirada ou posta à mão: ele acompanha.
            var under = _meshes.Where(m => Array.IndexOf(m.chain, r.at) >= 0).ToList();
            if (under.Count > 0) {
                if (under.All(m => s.off.Contains(m.piece.id))) on = false;
                else if (under.Any(m => s.on.Contains(m.piece.id))) on = true;
            }
            return on != r.inverted;
        }

        /// <summary>Uma roupa tirada ou posta à mão leva junto a forma do corpo que o botão dela mudaria: o corpo não fica com o buraco dela, nem a atravessa.</summary>
        private void Follow(State now, StillOne s, Outfit made) {
            if (s.on.Count == 0 && s.off.Count == 0) return;
            foreach (var i in items) {
                if (i.slider || !i.shapes || i.pieces.Count == 0 || s.menu.Exists(c => c.id == i.id) || !i.pieces.Any(p => s.on.Contains(p) || s.off.Contains(p))) continue;
                bool Like(List<Write> all, List<Write> not) {
                    var any = false;
                    foreach (var w in all) {
                        if (w.what != What.Active && w.what != What.Enabled || not.Any(o => o.Key == w.Key && o.Same(w))) continue;
                        foreach (var m in _meshes) {
                            if (w.what == What.Active ? Array.IndexOf(m.chain, (Transform)w.on) < 0 : m.piece.renderer != w.on) continue;
                            any = true;
                            if (made.shown.Contains(m.piece.id) != w.value > 0.5f) return false;
                        }
                    }
                    return any;
                }
                bool on = Like(i.on, i.off), off = Like(i.off, i.on);
                if (on == off || on == i.usual > 0f) continue;
                foreach (var w in on ? i.on : i.off) if (w.what == What.Shape && !now.all.ContainsKey(w.Key)) now.Put(w);
            }
        }
    }
}
