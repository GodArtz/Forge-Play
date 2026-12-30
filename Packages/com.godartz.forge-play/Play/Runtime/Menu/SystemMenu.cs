using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.Dynamics;
using Control = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control;
using CType = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.ControlType;

namespace GodArtz.Forge.Play {
    /// <summary>Item que não é do avatar, e sim do próprio VRChat. Age por código em vez de por parâmetro.</summary>
    internal sealed class SystemItem : Control {
        public Glyph glyph;
        public Color tint = Color.white;
        /// <summary>Desligado aparece riscado de vermelho, como no jogo.</summary>
        public bool slash;
        public Func<IReadOnlyList<Control>> page;
        public Action run;
        public Func<bool> on;
        public Func<float> get;
        public Action<float> set;
        public Func<float, string> text;
        /// <summary>Ferramenta do Forge, que não vai junto com o avatar. Acende em amarelo.</summary>
        public bool local;
        /// <summary>Etiqueta pequena acima do item.</summary>
        public string tag;
        /// <summary>O giro começa no topo e vai para os dois lados, com o meio da faixa em cima.</summary>
        public bool centered;
        /// <summary>Textos em cima, à direita, embaixo e à esquerda do giro.</summary>
        public string[] marks;
        /// <summary>Por que não dá para usar agora, ou null.</summary>
        public Func<string> why;
    }

    /// <summary>
    /// Páginas do Action Menu que existem em todo avatar: raiz, Quick Actions, Options e Tools, com os nomes do jogo.
    /// O que só existe com o jogo rodando aparece apagado, para cada coisa ficar no mesmo lugar.
    /// </summary>
    internal sealed class SystemMenu {
        private const string OnlyInGame = "Só existe dentro do jogo", OnlyWalking = "Só no modo de andar";
        private const float MinSize = 0.5f, MaxSize = 1.5f, MinOpacity = 0.2f;
        private readonly PlaySession _session;
        private readonly MenuNavigator _menu;

        public SystemMenu(PlaySession session, MenuNavigator menu) { _session = session; _menu = menu; }

        private static SystemItem Page(string name, Glyph g, Func<IReadOnlyList<Control>> page) =>
            new SystemItem { name = name, glyph = g, type = CType.SubMenu, page = page };
        private static SystemItem Do(string name, Glyph g, Action run) =>
            new SystemItem { name = name, glyph = g, type = CType.Button, run = run };
        private static SystemItem Switch(string name, Glyph g, Func<bool> on, Action run) =>
            new SystemItem { name = name, glyph = g, type = CType.Toggle, run = run, on = on };
        private static SystemItem Turn(string name, Glyph g, Func<float> get, Action<float> set, Func<float, string> text = null) =>
            new SystemItem { name = name, glyph = g, type = CType.RadialPuppet, get = get, set = set, text = text };
        private static SystemItem Absent(string name, Glyph g) =>
            new SystemItem { name = name, glyph = g, type = CType.Button, why = () => OnlyInGame };

        public IReadOnlyList<Control> Root(Func<IReadOnlyList<Control>> expressions) {
            var expr = Page("Expressions", Glyph.Expressions, expressions);
            // De quem são os itens, quando não são do avatar em teste.
            expr.tag = FixedCopies.Selected?.Name.ToUpperInvariant();
            expr.tint = new Color32(0x22, 0xD3, 0x2E, 0xFF);
            var emoji = Absent("Emoji &\nStickers", Glyph.Emoji);
            emoji.tint = new Color32(0xFF, 0xC8, 0x2E, 0xFF);
            var tools = Page("Tools", Glyph.Tools, Tools);
            tools.tint = new Color32(0x2F, 0x86, 0xEA, 0xFF);
            return new Control[] { Page("Options", Glyph.Options, Options), expr, Absent("Looks", Glyph.Looks), emoji, Absent("Items", Glyph.Items), tools };
        }

        public SystemItem QuickActions() => Page("Quick Actions", Glyph.Gear, () => new Control[] {
            Do("Reset Avatar", Glyph.Reset, () => PlaySession.ResetRequested?.Invoke()),
            Do("Release Poses", Glyph.Release, ReleasePoses),
            Do("Reset Height", Glyph.Person, () => _session.Body.SetEyeHeight(_session.Body.DefaultEyeHeight)),
            // Curva: a maioria dos avatares fica entre 0,5 e 2 m, e em linha reta isso seria um pedaço pequeno da volta.
            Turn("Avatar Height", Glyph.Height,
                () => Mathf.Sqrt(Mathf.InverseLerp(BodyStates.MinHeight, BodyStates.MaxHeight, _session.Body.EyeHeight)),
                v => _session.Body.SetEyeHeight(Mathf.Lerp(BodyStates.MinHeight, BodyStates.MaxHeight, v * v)),
                _ => _session.Body.EyeHeight.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "m"),
            CopyPage()
        });

        private void ReleasePoses() {
            foreach (var b in _session.Avatar.GetComponentsInChildren<VRCPhysBoneBase>(true)) b.ReleasePoses();
        }

        /// <summary>Ferramenta que aparece na tela do jogo: liga, desliga e fica riscada quando desligada.</summary>
        private SystemItem Mirror(string name, Glyph g, Func<WalkMode, bool> on, Action<WalkMode> flip) {
            var m = Switch(name, g, () => _session.Walk != null && on(_session.Walk), () => flip(_session.Walk));
            m.slash = true;
            m.why = () => _session.Walk == null ? OnlyWalking : null;
            return m;
        }

        private SystemItem PersonalMirror() => Mirror("Personal Mirror", Glyph.Mirror, w => w.PersonalMirrorOn, w => w.TogglePersonalMirror());
        private SystemItem FaceMirror() => Mirror("Face Mirror", Glyph.Face, w => w.FaceMirrorOn, w => w.ToggleFaceMirror());

        private SystemItem Mic() {
            var m = Switch("Mic", Glyph.Mic, () => _session.Params.Get(BuiltinParams.MuteSelf) == 0f,
                () => _session.Params.Set(BuiltinParams.MuteSelf, _session.Params.Get(BuiltinParams.MuteSelf) == 0f ? 1f : 0f, "Menu"));
            m.slash = true;
            return m;
        }

        private IReadOnlyList<Control> Options() => new Control[] {
            Absent("Chatbox", Glyph.Chat),
            Absent("Nameplates", Glyph.Nameplate),
            QuickActionsAs("Avatar", Glyph.Person),
            Mic(),
            Absent("OSC", Glyph.Osc),
            Page("Action Menu", Glyph.Wheel, ActionMenu),
            Page("Personal\nMirror", Glyph.Mirror, PersonalPage),
            Page("Face Mirror", Glyph.Face, FacePage),
            // O nome fica em cada idioma, para quem não lê o outro achar.
            Switch("Português", Glyph.Globe, () => !Tx.English, () => Tx.English = !Tx.English),
            Do("Close Menu", Glyph.Close, _menu.Close)
        };

        private SystemItem QuickActionsAs(string name, Glyph g) {
            var q = QuickActions();
            q.name = name;
            q.glyph = g;
            return q;
        }

        private IReadOnlyList<Control> ActionMenu() => new Control[] {
            Turn("Menu Size", Glyph.Size, () => Mathf.InverseLerp(MinSize, MaxSize, MenuSettings.Size),
                v => MenuSettings.Size = Mathf.Lerp(MinSize, MaxSize, v), _ => Mathf.RoundToInt(MenuSettings.Size * 100f) + "%"),
            Turn("Menu Opacity", Glyph.Opacity, () => Mathf.InverseLerp(MinOpacity, 1f, MenuSettings.Opacity),
                v => MenuSettings.Opacity = Mathf.Lerp(MinOpacity, 1f, v), _ => Mathf.RoundToInt(MenuSettings.Opacity * 100f) + "%"),
            Turn("Menu Volume", Glyph.Volume, () => MenuSettings.Volume, v => MenuSettings.Volume = v),
            Walking(Do("Menu\nPosition", Glyph.Move, () => _session.Walk.MoveMenu())),
            Switch("AFK", Glyph.Afk, () => _session.Body.Afk, () => _session.Body.Afk = !_session.Body.Afk),
            // Não aparece nas Quick Actions do jogo, mas o lugar dela fica guardado aqui.
            Absent("Legacy Fingers", Glyph.Hand)
        };

        private IReadOnlyList<Control> Tools() => new Control[] {
            PersonalMirror(), FaceMirror(), Absent("Chatbox", Glyph.Chat), Mirror("Camera", Glyph.Camera, w => w.CameraOn, w => w.ToggleCamera()), LabPage(), RostoPage(), BonesPage(), SwayPage()
        };

        private SystemItem CopyPage() {
            var page = Page("Menu na\ncópia", Glyph.Ghost, () => Copies(0));
            page.local = true;
            page.tag = "TESTE";
            page.why = () => FixedCopies.All.Count == 0 ? "Crie uma cópia com a tecla O" : null;
            return page;
        }

        /// <summary>Quem o menu controla. Seis por página.</summary>
        private IReadOnlyList<Control> Copies(int from) {
            var all = new List<Control> { Switch("Você", Glyph.Person, () => FixedCopies.Selected == null, () => FixedCopies.Select(null)) };
            foreach (var copy in FixedCopies.All.Skip(from).Take(6)) all.Add(Switch(copy.Name, Glyph.Ghost, () => FixedCopies.Selected == copy, () => FixedCopies.Select(copy)));
            if (from + 6 < FixedCopies.All.Count) all.Add(Page("Mais", Glyph.Right, () => Copies(from + 6)));
            return all;
        }

        // Os ajustes que o jogo guarda no menu principal. Os mesmos estão na aba Corpo.
        private static SystemItem Of(Flag f) => Switch(f.name, f.glyph, f.get, f.Flip);
        private static SystemItem Of(Knob k, Glyph g) => Turn(k.name, g, () => k.Part, v => k.Part = v, v => k.Say(k.get()));

        private IReadOnlyList<Control> PersonalPage() => new Control[] {
            PersonalMirror(), Of(Mirrors.Grabbable), Page("Tracking", Glyph.Pin, TrackingPage), Of(Mirrors.PersonalOpacity, Glyph.Opacity),
            Of(Mirrors.Immersive), Of(Mirrors.Snap), Page("Display", Glyph.View, DisplayPage), Walking(Do("Reset Personal\nMirror", Glyph.Reset, () => _session.Walk.ResetPersonalMirror()))
        };

        private IReadOnlyList<Control> TrackingPage() {
            var all = new Control[Mirrors.TrackingNames.Length + 1];
            var art = new[] { Glyph.Globe, Glyph.Person, Glyph.Face };
            for (var i = 0; i < art.Length; i++) {
                var t = (MirrorTracking)i;
                all[i] = Switch(Mirrors.TrackingNames[i], art[i], () => Mirrors.Tracking == t, () => Mirrors.Tracking = t);
            }
            all[art.Length] = Walking(Switch("Travar no\nmundo", Glyph.Pin, () => _session.Walk != null && _session.Walk.MirrorLocked, () => _session.Walk.ToggleMirrorLock()));
            return all;
        }

        private IReadOnlyList<Control> DisplayPage() {
            var others = Switch(Mirrors.Others.name, Mirrors.Others.glyph, Mirrors.Others.get, () => {
                Mirrors.Others.Flip();
                if (_session.Others == null && FixedCopies.All.Count == 0) _session.Walk?.Tell("Não há cópias. Crie com a tecla O");
            });
            if (_session.Others == null && FixedCopies.All.Count == 0) others.tag = "SEM CÓPIA";
            var calibration = Mirror("Calibration\nMirror", Glyph.Person, w => w.Calibrating, w => w.ToggleCalibration());
            calibration.tag = "SIMULAÇÃO";
            return new Control[] { Of(Mirrors.Border), others, Of(Mirrors.World), Of(Mirrors.Ui), calibration };
        }

        private IReadOnlyList<Control> FacePage() {
            var stream = Mirror("Face Mirror\nStream", Glyph.Video, _ => Mirrors.Streaming, w => w.ToggleFaceStream());
            stream.tag = "JANELA";
            return new Control[] {
                // A etiqueta da transmissão fica embaixo, longe do nome dos vizinhos.
                FaceMirror(), Page("Layout", Glyph.Resize, LayoutPage), Of(Mirrors.FaceOpacity, Glyph.Opacity), Of(Mirrors.FaceSize, Glyph.Size),
                stream, Of(Mirrors.FaceZoom, Glyph.Aperture), Of(Mirrors.FaceBack), Walking(Do("Reset Face\nMirror", Glyph.Reset, () => _session.Walk.ResetFaceMirror()))
            };
        }

        private IReadOnlyList<Control> LayoutPage() {
            var all = new List<Control>();
            for (var i = 1; i < Mirrors.FaceNames.Length; i++) {
                var m = (FaceMode)i;
                all.Add(Walking(Switch(Mirrors.FaceNames[i], i == 3 ? Glyph.Ghost : Glyph.Portrait, () => _session.Walk != null && _session.Walk.Face == m, () => _session.Walk.SetFace(m))));
            }
            return all;
        }

        private IReadOnlyList<Control> RoomPage() {
            var all = new List<Control> { Mirror("Espelho\nda sala", Glyph.Mirror, w => w.RoomMirrorOn, w => w.ToggleRoomMirror()) };
            for (var i = 0; i < Mirrors.RoomNames.Length; i++) {
                var k = (RoomMirrorKind)i;
                all.Add(Switch(Mirrors.RoomNames[i].Replace(" ", "\n"), Glyph.Mirror, () => Mirrors.Room == k, () => Mirrors.Room = k));
            }
            for (var i = 0; i < Mirrors.SizeNames.Length; i++) {
                var size = (MirrorSize)i;
                all.Add(Switch(Mirrors.SizeNames[i], Glyph.Resize, () => Mirrors.Size == size, () => Mirrors.Size = size));
            }
            return all;
        }

        // O laboratório é do Forge: a etiqueta avisa que não existe no jogo.
        private SystemItem RostoPage() {
            var face = _session.Face;
            var page = Page("Face\nTracking", Glyph.FaceScan, () => new Control[] {
                Switch("Demonstração", Glyph.Play, () => face.Run == FaceRun.Demo, face.TogglePlay), Page("Expressões", Glyph.Face, () => Faces(0)),
                Switch("Loop", Glyph.Loop, () => FaceDemo.Loop, () => FaceDemo.Loop = !FaceDemo.Loop), Of(FaceDemo.Pace, Glyph.Timer), Page("Câmera", Glyph.Camera, FaceEyes),
                Switch("Medidores", Glyph.Options, () => FaceDemo.Meters, () => FaceDemo.Meters = !FaceDemo.Meters), Page("Quem", Glyph.Person, FaceTargets),
                Switch("Procurar\nproblemas", Glyph.Info, () => face.Run == FaceRun.Scan, face.Search)
            });
            page.local = true;
            page.tag = "TESTE";
            return page;
        }

        private SystemItem SwayPage() {
            var desk = _session.Sway;
            SystemItem If(SystemItem i, Func<bool> can, string not) {
                i.why = () => can() ? null : not;
                return i;
            }
            bool Live() => desk.Selected != null && desk.Selected.Live;
            const string none = "Escolha uma parte primeiro";
            var page = Page("Física", Glyph.Sway, () => new Control[] {
                Switch("Ver e puxar\na física", Glyph.Sway, () => desk.On, () => {
                    desk.On = !desk.On;
                    if (desk.On) _menu.Close();
                }),
                Page("Escolher", Glyph.Stack, () => SwayParts(0)),
                If(Do("Puxar\ne soltar", Glyph.Hand, Shown(desk.Tug)), Live, none),
                If(Do("Empurrar", Glyph.Turn, Shown(desk.Shake)), Live, none),
                Do("Testar\ntodas", Glyph.Check, Shown(desk.Review)),
                Switch("Vento", Glyph.Wave, () => desk.Wind == SwayWind.All, () => {
                    var on = desk.Wind != SwayWind.All;
                    if (on) desk.On = true;
                    desk.Wind = on ? SwayWind.All : SwayWind.Off;
                }),
                Of(SwayDesk.Strength, Glyph.Options),
                If(Do("Soltar\nfixadas", Glyph.Release, desk.ReleasePins), () => desk.Pins > 0, "Nada está fixado")
            });
            page.local = true;
            page.tag = "TESTE";
            page.why = () => desk.Possible ? null : "Este avatar não tem PhysBones";
            return page;
        }

        /// <summary>Um teste sem a marcação não mostraria nada: ela liga junto.</summary>
        private Action Shown(Action test) => () => {
            _session.Sway.On = true;
            test();
        };

        /// <summary>As partes ligadas, seis por página.</summary>
        private IReadOnlyList<Control> SwayParts(int from) {
            var desk = _session.Sway;
            var live = desk.Chains.Where(c => c.Live).ToList();
            var all = live.Skip(from).Take(6).Select(c => (Control)Switch(c.Name, Glyph.Sway, () => desk.Selected == c, () => {
                desk.On = true;
                desk.Select(c);
            })).ToList();
            if (from + 6 < live.Count) all.Add(Page("Mais", Glyph.Right, () => SwayParts(from + 6)));
            return all;
        }

        private SystemItem BonesPage() {
            var desk = _session.Bones;
            SystemItem If(SystemItem i, Func<bool> can, string not) {
                i.why = () => can() ? null : not;
                return i;
            }
            var page = Page("Ossos", Glyph.Bone, () => new Control[] {
                Walking(Switch("Mexer nos\nossos", Glyph.Bone, () => desk.On, () => {
                    desk.On = !desk.On;
                    if (desk.On) _menu.Close();
                })),
                If(Do("Desfazer", Glyph.Undo, () => desk.Editor.Undo()), () => desk.Editor.CanUndo, "Nada para desfazer"),
                If(Do("Refazer", Glyph.Turn, () => desk.Editor.Redo()), () => desk.Editor.CanRedo, "Nada para refazer"),
                Page("Espelhar", Glyph.SideFlip, () => new Control[] {
                    Do("Esquerda\npara direita", Glyph.Right, () => desk.Editor.Mirror(true)), Do("Direita para\nesquerda", Glyph.Left, () => desk.Editor.Mirror(false)),
                    Switch("Ao vivo", Glyph.SideFlip, () => PoseDesk.Live, () => PoseDesk.Live = !PoseDesk.Live)
                }),
                Page("Poses\nprontas", Glyph.Person, () => PoseDesk.ShelfNames.Select((shelf, i) => (Control)Page(shelf, Glyph.Person, () =>
                    PoseDesk.PosesOf(i).Select(pose => (Control)Switch(pose, Glyph.Person, () => desk.ReadyName == pose, () => desk.Strike(pose))).ToArray())).ToArray()),
                Page("Posições", Glyph.Stack, BoneSlots),
                Page("Ajustes", Glyph.Gear, () => new Control[] {
                    Switch("Limites\ndo corpo", Glyph.Bone, () => PoseDesk.Limits, () => PoseDesk.Limits = !PoseDesk.Limits),
                    Switch("Evitar\natravessar", Glyph.Person, () => PoseDesk.Solid, () => PoseDesk.Solid = !PoseDesk.Solid), Do("Analisar\ne corrigir", Glyph.Gear, () => desk.Editor.Fix()), Of(PoseDesk.Strength, Glyph.Gear), Of(PoseDesk.Friends, Glyph.Follow)
                }),
                Page("Quem", Glyph.Person, () => {
                    var all = new List<Control> { Switch("Você", Glyph.Person, () => desk.Target == null, () => desk.Target = null) };
                    foreach (var copy in FixedCopies.All.Take(7)) all.Add(Switch(copy.Name, Glyph.Ghost, () => desk.Target == copy, () => desk.Target = copy));
                    return all;
                }),
                If(Do("Voltar ao\nrepouso", Glyph.Release, () => desk.Editor.ReleaseAll()), () => desk.Editor.Active, "Nenhum osso manual")
            });
            page.local = true;
            page.tag = "TESTE";
            page.why = () => desk.Possible ? null : "Só em avatar humanoide";
            return page;
        }

        private IReadOnlyList<Control> BoneSlots() {
            var desk = _session.Bones;
            var all = new List<Control>();
            for (var i = 0; i < PoseDesk.Slots; i++) {
                var k = i;
                all.Add(Switch(PoseDesk.Shots[i] == null ? "Guardar " + (i + 1) : "Posição " + (i + 1), PoseDesk.Shots[i] == null ? Glyph.Plus : Glyph.Person, () => desk.Showing(k), () => {
                    if (PoseDesk.Shots[k] == null) desk.Keep(k); else desk.Recall(k);
                    if (desk.Note != null) _session.Walk?.Tell(desk.Note);
                }));
            }
            all.Add(Do("Apagar\ntodas", Glyph.Trash, () => { for (var i = 0; i < PoseDesk.Slots; i++) PoseDesk.Forget(i); }));
            return all;
        }

        private IReadOnlyList<Control> Faces(int from) {
            var face = _session.Face;
            var all = face.Cards.Skip(from).Take(6).Select(c => (Control)Switch(c.title, Glyph.Face, () => face.Card == c, () => face.Show(c))).ToList();
            if (from + 6 < face.Cards.Count) all.Add(Page("Mais", Glyph.Right, () => Faces(from + 6)));
            return all;
        }

        private IReadOnlyList<Control> FaceEyes() {
            var art = new[] { Glyph.Aperture, Glyph.FaceScan, Glyph.View };
            return FaceDemo.EyeNames.Select((n, i) => (Control)Switch(n.Replace(" ", "\n"), art[i], () => FaceDemo.Eye == (FaceEye)i, () => FaceDemo.Eye = (FaceEye)i)).ToArray();
        }

        private IReadOnlyList<Control> FaceTargets() {
            var face = _session.Face;
            var all = new List<Control> { Switch("Você", Glyph.Person, () => face.Target == null, () => face.Target = null) };
            foreach (var copy in FixedCopies.All.Take(7)) all.Add(Switch(copy.Name, Glyph.Ghost, () => face.Target == copy, () => face.Target = copy));
            return all;
        }

        private SystemItem LabPage() {
            var lab = Page("Laboratório", Glyph.Globe, () => new Control[] {
                Place(0, "Respawn", Glyph.Home), Page("Mapa", Glyph.Pin, Map), Page("Clima", Glyph.Globe, Climate), Page("Hora", Glyph.Timer, Hours),
                Page("Comparar", Glyph.Flip, Compare), Page("Espelho\nda sala", Glyph.Mirror, RoomPage), Page("Luz", Glyph.Lens, LightPage), Page("Estúdio", Glyph.Aperture, StudioPage)
            });
            lab.local = true;
            lab.tag = "TESTE";
            return Walking(lab);
        }

        private IReadOnlyList<Control> LightPage() => new Control[] {
            Mirror("Painel\nde luz", Glyph.Options, w => w.PanelNear, w => w.BringPanel()), Walking(Do("Luz móvel", Glyph.Lens, () => _session.Walk.BringLamp()))
        };

        private IReadOnlyList<Control> StudioPage() => new Control[] {
            Place(TestRoom.StudioPlace, "Ir ao\nestúdio", Glyph.Pin),
            Page("Visuais", Glyph.Picture, () => Looks(0)), Page("Aleatório", Glyph.Behave, Chances), Page("Editar\na foto", Glyph.Magic, EditPage), Page("Fundo", Glyph.Globe, StudioBacks),
            Page("Girar", Glyph.Turn, () => new Control[] { InStudio(Switch("Girar", Glyph.Turn, () => Studio.Spinning, Studio.ToggleSpin)), InStudio(Of(Studio.Speed, Glyph.Timer)) }),
            Page("Foto sua", Glyph.Camera, Frames), Page("Posicionar", Glyph.Person, ModelPage), Page("Por\npalavras", Glyph.Sticker, WordsPage)
        };

        /// <summary>Os mesmos assuntos da gaveta do estúdio.</summary>
        private IReadOnlyList<Control> EditPage() {
            var edit = Model?.Edit;
            if (edit == null) return new Control[] { InStudio(Do("Editar\na foto", Glyph.Magic, () => { })) };
            // Dois assuntos numa fatia: com mais fatias os nomes não cabem.
            Control Both(string name, Glyph glyph, params string[] two) => Page(name, glyph, () => two.Select(n => edit.Topics.First(t => t.name == n)).Select(t => (Control)Page(t.name, t.glyph, () => EditList(t, 0))).ToList());
            var all = edit.Topics.Where(t => t.name != "Ícones" && t.name != "No rosto" && t.name != "Contorno" && t.name != "Somar" && t.name != "Simples" && t.name != "Do avatar").Select(t => (Control)Page(t.name, t.glyph, () => EditList(t, 0))).ToList();
            all.Add(Page("Mais", Glyph.Right, () => {
                var more = new List<Control> {
                    InStudio(Switch("Antes e\ndepois", Glyph.Flip, () => Finish.Compare, edit.ToggleCompare)), InStudio(Do("Desfazer", Glyph.Undo, edit.Undo)), InStudio(Do("Tirar\nefeitos", Glyph.Trash, edit.Clean)),
                    InStudio(Do("Câmera\noriginal", Glyph.Camera, edit.OriginalCamera)), InStudio(Do("Pose\noriginal", Glyph.Person, edit.OriginalPose)), Both("Ícones\ne rosto", Glyph.Sticker, "Ícones", "No rosto"), Both("Contorno\ne somar", Glyph.Stack, "Contorno", "Somar")
                };
                var back = InStudio(Do("Recuperar\nmontagem", Glyph.Loop, () => Model.Recover()));
                if (!StudioModel.HasMontage) back.why = () => "Nada guardado ainda";
                more.Add(back);
                return more;
            }));
            return all;
        }

        private IReadOnlyList<Control> EditList(EditTopic t, int from) {
            var all = new List<Control>();
            var bars = t.knobs();
            if (from == 0 && bars.Length > 0) all.Add(InStudio(Of(bars[0], Glyph.Options)));
            var room = from == 0 && bars.Length > 0 ? 5 : 6;
            for (var i = from; i < t.choices.Length && i < from + room; i++) {
                var c = t.choices[i];
                var name = c.name.Replace(" ", "\n");
                all.Add(InStudio(c.on == null ? Do(name, c.glyph, () => Model.Edit.Pick(t, c)) : Switch(name, c.glyph, c.on, () => Model.Edit.Pick(t, c))));
            }
            if (from + room < t.choices.Length) all.Add(Page("Mais", Glyph.Right, () => EditList(t, from + room)));
            return all;
        }

        /// <summary>Marcar palavras, gerar e travar o que ficou bom.</summary>
        private IReadOnlyList<Control> WordsPage() => new Control[] {
            InStudio(Do("Gerar\noutro", Glyph.Behave, () => Model.Generate())),
            Page("Marcar\npalavras", Glyph.Sticker, () => Words.Shelves.Select(s => (Control)Page(s.name, Glyph.Sticker, () => WordList(s.words, 0))).ToArray()),
            Page("Travar", Glyph.Pin, () => StudioModel.Locks.Select(l => (Control)InStudio(Switch(l.name, Glyph.Pin, () => Model != null && (Model.Locked & l.part) != 0, () => Model.ToggleLock(l.part)))).ToArray()),
            InStudio(Do("Surpresa", Glyph.Loop, () => Model.Surprise())),
            InStudio(Do("Voltar como\nestava", Glyph.Undo, () => Model.BackFromMix())),
            Do("Tirar\npalavras", Glyph.Undo, Words.Clear),
            InStudio(Do("Abrir o\npainel", Glyph.Options, () => _session.Walk.OpenWords()))
        };

        private IReadOnlyList<Control> WordList(IReadOnlyList<Word> list, int from) => Paged(list, from, at => WordList(list, at), w => InStudio(Switch(w.name, Glyph.Sticker, () => Words.Has(w), () => Words.Toggle(w))));

        // Modelo --------------------------------------------------------------------------

        private StudioModel Model => _session.Walk?.Model;

        private SystemItem OfModel(SystemItem i) {
            i.why = () => _session.Walk == null ? OnlyWalking : Model == null || !Studio.Inside ? "Só dentro do estúdio" : Model.Present ? null : "Posicione a cópia primeiro";
            return i;
        }

        private IReadOnlyList<Control> ModelPage() => new Control[] {
            InStudio(Switch("Posicionar", Glyph.Person, () => Model != null && Model.Present, () => { if (Model.Present) Model.RemoveAll(); else Model.Pose(); })),
            Page("Variar", Glyph.Magic, VaryPage), Page("Poses", Glyph.Behave, ModelMoves), Page("Rosto", Glyph.Face, () => ModelFaces(0)), Page("Olhar", Glyph.View, ModelGazes),
            Page("Fotos\nprontas", Glyph.Picture, MixGroups),
            OfModel(Switch("Pausar", Glyph.Pause, () => Model != null && Model.Paused, () => Model.Paused = !Model.Paused)),
            Page("Lugar", Glyph.Pin, () => new Control[] { OfModel(Do("Trazer\naté mim", Glyph.Pin, () => Model.Bring())), OfModel(Do("Virar\npara mim", Glyph.Turn, () => Model.FaceYou())), OfModel(Do("No centro", Glyph.Undo, () => Model.Center())) }),
            Page("Elenco", Glyph.Ghost, CastPage),
            Page("Foto", Glyph.Camera, ModelPhoto)
        };

        /// <summary>A mesma pose de outro jeito, e o que guardar.</summary>
        private IReadOnlyList<Control> VaryPage() => new Control[] {
            InStudio(Do("Variar\npose", Glyph.Magic, () => Model.VaryPose())), InStudio(Do("Variar\nângulo", Glyph.Camera, () => Model.VaryAngle())), InStudio(Model == null ? Do("Quanto\nvariar", Glyph.Options, () => { }) : Of(Model.VaryKnob, Glyph.Options)),
            OfModel(Do("Sem\nvariação", Glyph.Undo, () => Model.Unvary())),
            Page("Guardar", Glyph.Pin, () => StudioModel.VaryParts.Select(p => (Control)InStudio(Switch(p.name, Glyph.Pin, () => Model != null && (Model.Kept & p.part) != 0, () => Model.ToggleKept(p.part)))).ToArray()),
            InStudio(Do("Desfazer", Glyph.Undo, () => Model.Edit.Undo())), InStudio(Do("Desfazer\ntudo", Glyph.Undo, () => Model.UndoAll()))
        };

        private IReadOnlyList<Control> CastPage() {
            var all = new List<Control>();
            for (var i = 1; i <= StudioModel.MaxCast; i++) {
                var n = i;
                all.Add(InStudio(Switch("Cópia " + n, Glyph.Ghost, () => Model != null && Model.Present && Model.Number == n, () => Model.Pick(n))));
            }
            all.Add(Page("Arrumar", Glyph.Person, () => StudioModel.Lineups.Select((name, k) => (Control)InStudio(Switch(name.Replace(" ", "\n"), Glyph.Person, () => Model != null && Model.Count > 1 && Model.Lineup == k, () => Model.Arrange(k)))).ToArray()));
            all.Add(Page("Poses de\ngrupo", Glyph.Person, () => StudioModel.Together.Append((name: "Com selo", teams: StudioModel.SealTeams)).Select(g => (Control)Page(g.name, Glyph.Person, () => Teams(g.teams, 0))).ToArray()));
            all.Add(OfModel(Do("Vestir\ncomo eu", Glyph.Person, () => Model.Dress())));
            all.Add(OfModel(Do("Tirar esta", Glyph.Undo, () => Model.Remove())));
            return all;
        }

        /// <summary>Uma página para cada estante de poses.</summary>
        private IReadOnlyList<Control> ModelMoves() {
            var all = new List<Control>();
            var from = 0;
            foreach (var (name, count) in StudioModel.Shelves) {
                var some = StudioModel.Poses.Skip(from).Take(count).ToArray();
                IReadOnlyList<Control> Moves(int at) => Paged(some, at, Moves, m => Switch(m.name.Replace(" ", "\n"), m.Moves ? Glyph.Loop : Glyph.Person, () => Model?.Move == m, () => Model.Show(m)));
                all.Add(Page(name.Replace(" ", "\n"), Glyph.Behave, () => Moves(0)));
                from += count;
            }
            all.Add(Page("Com selo", Glyph.Sticker, SealPage));
            all.Add(OfModel(Switch("Espelhar\na pose", Glyph.Turn, () => Model != null && Model.Flipped, () => Model.Flipped = !Model.Flipped)));
            return all;
        }

        /// <summary>O selo na mão: a pose, quem segura junto e como ele é.</summary>
        private IReadOnlyList<Control> SealPage() => new Control[] {
            Page("Poses", Glyph.Person, () => SealMoves(0)), Page("Dupla\ne trio", Glyph.Ghost, () => Teams(StudioModel.SealTeams, 0)),
            Page("Formato", Glyph.Corners, () => SealLook.Forms.Select((f, k) => (Control)InStudio(Switch(f.name, Glyph.Sticker, () => Model != null && Model.Sealed && Model.Seal.form == k, () => Model.SetSealForm(k)))).ToArray()),
            Page("Desenho", Glyph.Sticker, () => SealIds(0)),
            Page("Cor", Glyph.Drop, () => SealLook.Colors.Select((c, k) => (Control)InStudio(Switch(c.name, Glyph.Drop, () => Model != null && Model.Sealed && Model.Seal.color == k, () => Model.SetSealColor(k)))).ToArray()),
            InStudio(Of(Model?.SealSize ?? Studio.Sun, Glyph.Size)), InStudio(Do("Largar\no selo", Glyph.Undo, () => Model.DropSeal()))
        };

        private IReadOnlyList<Control> SealMoves(int from) => Paged(StudioModel.SealPoses, from, SealMoves, m => InStudio(Switch(m.name.Replace(" ", "\n"), m.Moves ? Glyph.Loop : Glyph.Person, () => Model?.Move == m, () => Model.TakeSeal(m))));

        private static readonly (string id, string name)[] SealNames = new[] { (SealLook.OfName, "Nome") }.Concat(AvatarTraits.All).ToArray();
        private IReadOnlyList<Control> SealIds(int from) => Paged(SealNames, from, SealIds, t => InStudio(Switch(t.name.Replace(" ", "\n"), Glyph.Sticker, () => Model != null && Model.Sealed && Model.Seal.id == t.id, () => Model.SetSealId(t.id))));

        private IReadOnlyList<Control> Teams(IReadOnlyList<PoseTeam> list, int from) => Paged(list, from, at => Teams(list, at), t => InStudio(Switch(t.name.Replace(" ", "\n"), Glyph.Person, () => Model?.Team == t, () => Model.Group(t))));

        /// <summary>Fotos inteiras num clique, por assunto.</summary>
        private IReadOnlyList<Control> MixGroups() {
            var all = new List<Control> { InStudio(Do("Gerar\noutro", Glyph.Magic, () => Model.Reroll())) };
            foreach (var (name, _, mixes) in PhotoMix.Groups) all.Add(Page(name.Replace(" ", "\n"), Glyph.Picture, () => Mixes(mixes, 0)));
            all.Add(InStudio(Do("Desfazer", Glyph.Undo, () => Model.Edit.Undo())));
            all.Add(InStudio(Do("Desfazer\ntudo", Glyph.Undo, () => Model.UndoAll())));
            all.Add(InStudio(Do("Confirmar", Glyph.Pin, () => Model.Confirm())));
            all.Add(InStudio(Do("Voltar como\nestava", Glyph.Undo, () => Model.BackFromMix())));
            return all;
        }

        private IReadOnlyList<Control> Mixes(PhotoMix[] list, int from) {
            var all = new List<Control>(Paged(list, from, at => Mixes(list, at), m => InStudio(Switch(m.name.Replace(" ", "\n"), Glyph.Picture, () => Model?.Mix == m, () => Model.Use(m)))));
            all.Add(InStudio(Do("Gerar\noutro", Glyph.Magic, () => Model.Reroll())));
            return all;
        }

        private IReadOnlyList<Control> Angles(int from) => Paged(CameraShot.All, from, Angles, s => Switch(s.name.Replace(" ", "\n"), Glyph.Camera, () => Model?.Camera.Shot == s, () => Model.Camera.Use(s)));

        private IReadOnlyList<Control> ModelFaces(int from) => Paged(Model?.Cards ?? System.Array.Empty<FaceStep>(), from, ModelFaces,
            c => Switch(c.title, Glyph.Face, () => Model?.Card == c, () => Model.Express(c)));

        private IReadOnlyList<Control> Paged<T>(IReadOnlyList<T> list, int from, Func<int, IReadOnlyList<Control>> page, Func<T, SystemItem> make) {
            var all = new List<Control>();
            for (var i = from; i < list.Count && i < from + 6; i++) {
                var item = make(list[i]);
                all.Add(item.why == null ? OfModel(item) : item);
            }
            if (from + 6 < list.Count) all.Add(Page("Mais", Glyph.Right, () => page(from + 6)));
            if (list.Count == 0) all.Add(OfModel(Do("Sem Face\nTracking", Glyph.Info, () => { })));
            return all;
        }

        private IReadOnlyList<Control> ModelGazes() {
            var all = new List<Control>();
            for (var i = 0; i < StudioModel.GazeNames.Length; i++) {
                var g = (ModelGaze)i;
                all.Add(OfModel(Switch(StudioModel.GazeNames[i].Replace(" da ", "\nda "), Glyph.View, () => Model?.Gaze == g, () => Model.Gaze = g)));
            }
            all.Add(OfModel(Switch("Piscar", Glyph.Face, () => Model != null && Model.Blinks, () => Model.Blinks = !Model.Blinks)));
            return all;
        }

        private IReadOnlyList<Control> ModelPhoto() {
            var all = new List<Control>();
            for (var i = 0; i < PhotoCamera.FrameNames.Length; i++) {
                var f = (PhotoFrame)i;
                all.Add(OfModel(Switch(PhotoCamera.FrameNames[i], Glyph.Portrait, () => Model?.Camera.Frame == f, () => Model.Camera.Fit(f))));
            }
            all.Add(Page("Ângulos", Glyph.Camera, () => Angles(0)));
            all.Add(OfModel(Do("Salvar no\nprojeto", Glyph.Picture, () => Model.Camera.Save())));
            all.Add(InStudio(Switch("Moldura\nna foto", Glyph.Corners, () => Thumb.On, () => Thumb.On = !Thumb.On)));
            all.Add(InStudio(Do("Editor de\nthumbnail", Glyph.Sticker, () => _session.Walk.OpenThumb())));
            return all;
        }

        private IReadOnlyList<Control> Chances() => new Control[] {
            InStudio(Do("Sortear", Glyph.Behave, Studio.Shuffle)), InStudio(Do("Voltar ao\nanterior", Glyph.Undo, Studio.Back)),
            InStudio(Switch("Reagir à\nmúsica", Glyph.Bars, () => Studio.React, () => _session.Walk.ToggleReact())),
            InStudio(Switch("Leve", Glyph.Timer, () => Studio.Lean, () => Studio.Lean = !Studio.Lean)),
            Page("Cores do\navatar", Glyph.Magic, () => Model?.Edit is { } edit ? EditList(edit.Topics.First(t => t.name == "Do avatar"), 0) : Array.Empty<Control>())
        };

        /// <summary>Céus em imagem: valem para o mapa ou para o estúdio, conforme onde se está.</summary>
        private IReadOnlyList<Control> SkyPage(int from) {
            var all = new List<Control>();
            for (var i = from; i < Skies.Count && i < from + 4; i++) {
                var k = i;
                all.Add(Walking(Switch(Skies.NameOf(i).Replace(" ", "\n"), Glyph.Globe, () => Skies.Shows(k), () => Skies.Use(k))));
            }
            all.Add(Walking(Do("Próximo", Glyph.Right, Skies.Next)));
            all.Add(Walking(Do("Tirar\no céu", Glyph.Undo, () => Skies.Use(null))));
            if (from + 4 < Skies.Count) all.Add(Page("Mais", Glyph.Right, () => SkyPage(from + 4)));
            return all;
        }

        private SystemItem InStudio(SystemItem i) {
            i.why = () => _session.Walk == null ? OnlyWalking : Studio.Inside ? null : "Só dentro do estúdio";
            return i;
        }

        /// <summary>Seis por página: com todos, os nomes não caberiam no círculo.</summary>
        private IReadOnlyList<Control> Looks(int from) {
            var all = new List<Control>();
            for (var i = from; i < Studio.Presets.Length && i < from + 6; i++) {
                var k = i;
                all.Add(InStudio(Switch(Studio.Presets[i].name.Replace(" ", "\n"), Glyph.Picture, () => Studio.Using(k), () => Studio.Use(k))));
            }
            if (from + 6 < Studio.Presets.Length) all.Add(Page("Mais", Glyph.Right, () => Looks(from + 6)));
            return all;
        }

        private IReadOnlyList<Control> StudioBacks() {
            var all = new List<Control>();
            for (var i = 0; i < Studio.BackNames.Length; i++) {
                var b = (StudioBack)i;
                all.Add(InStudio(Switch(Studio.BackNames[i], Glyph.Globe, () => Studio.Look.back == b, () => Studio.SetBack(b))));
            }
            all.Add(Page("Céus", Glyph.Picture, () => SkyPage(0)));
            if (Model?.Edit is { } edit) all.Add(Page("Fundos\nsimples", Glyph.Picture, () => EditList(edit.Topics.First(t => t.name == "Simples"), 0)));
            return all;
        }

        private IReadOnlyList<Control> Frames() {
            var all = new List<Control>();
            for (var i = 0; i < PhotoCamera.FrameNames.Length; i++) {
                var f = (PhotoFrame)i;
                all.Add(Walking(Switch(PhotoCamera.FrameNames[i], Glyph.Portrait, () => _session.Walk != null && _session.Walk.Framed == f, () => _session.Walk.FramePhoto(f))));
            }
            all.Add(Walking(Do("Tirar foto", Glyph.Camera, () => _session.Walk.TakePhoto())));
            return all;
        }

        private SystemItem Walking(SystemItem i) {
            i.why = () => _session.Walk == null ? OnlyWalking : null;
            return i;
        }

        private SystemItem Place(int index, string name, Glyph g) {
            var i = Do(name, g, () => _session.Walk.GoTo(index));
            i.why = () => _session.Walk == null ? OnlyWalking : index > 0 && !_session.Walk.UsesRoom ? "Só na sala do Forge" : null;
            return i;
        }

        private IReadOnlyList<Control> Map() {
            var all = new List<Control>();
            for (var i = 0; i < TestRoom.Places.Length; i++) all.Add(Place(i, TestRoom.Places[i].name, i == 0 ? Glyph.Home : Glyph.Pin));
            all.Add(Walking(Do("Repor\nobjetos", Glyph.Reset, () => _session.Walk.RestoreThings())));
            return all;
        }

        private IReadOnlyList<Control> Climate() {
            var all = new List<Control>();
            for (var i = 0; i < Lab.WeatherNames.Length; i++) {
                var w = (Weather)i;
                all.Add(Walking(Switch(Lab.WeatherNames[i].Replace(" com ", "\ncom "), Glyph.Globe, () => Lab.Shows(LabMode.Sky) && Lab.Look.weather == w, () => Lab.SetWeather(w))));
            }
            all.Add(Walking(Turn("Intensidade", Glyph.Bars, () => Lab.Sky[1].Part, v => Lab.Sky[1].Part = v)));
            return all;
        }

        private IReadOnlyList<Control> Hours() => new Control[] {
            Walking(Turn("Hora", Glyph.Timer, () => Lab.Sky[0].Part, v => Lab.Sky[0].Part = v, _ => Lab.HourText(Lab.Look.hour))),
            Walking(Switch("Relógio\ndo PC", Glyph.Timer, () => Lab.Shows(LabMode.Sky) && Lab.Look.sync, () => Lab.Sync(!Lab.Look.sync))),
            Walking(Switch("Estúdio\nneutro", Glyph.Aperture, () => Lab.Shows(LabMode.Neutral), Lab.Neutral)),
            Walking(Switch("Luz da\ncena", Glyph.Undo, () => Lab.Shows(LabMode.Scene), Lab.Scene)),
            Page("Céus", Glyph.Picture, () => SkyPage(0))
        };

        private IReadOnlyList<Control> Compare() {
            var all = new List<Control>();
            for (var i = 0; i < 2; i++) {
                var slot = i;
                var letter = i == 0 ? "A" : "B";
                var show = Switch("Ver " + letter, Glyph.View, () => Lab.Showing(slot), () => Lab.Show(slot));
                show.why = () => _session.Walk == null ? OnlyWalking : Lab.Has(slot) ? null : "Guarde " + letter + " primeiro";
                all.Add(Walking(Do("Guardar " + letter, Glyph.Plus, () => Lab.Save(slot))));
                all.Add(show);
            }
            return all;
        }
    }
}
