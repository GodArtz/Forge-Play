using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// A foto ao vivo do estúdio, sempre à vista ao lado da gaveta, com os controles dela embaixo.
    /// A foto não passa pela página: a imagem da câmera vai direto na superfície, e a página só recebe o clique.
    /// </summary>
    internal sealed class PhotoStage : IDisposable {
        private const float PageWidth = 1560f, Bar = 392f, PageHeight = Bar, Width = 2.4f, Gap = 0.02f, Click = 0.012f;
        /// <summary>A altura da foto com os controles.</summary>
        public const float Tall = Width * 0.75f + Width * Bar / PageWidth + Gap;
        // A foto fica depois do fim da página: tem lugar para o clique sem gastar imagem.
        private static readonly Rect Photo = new Rect(0f, PageHeight, PageWidth, PageWidth * 0.75f);

        private const string TurnHint = "Arraste a foto para girar a câmera em volta. A roda chega perto. Clique numa cópia para escolher",
            PieceHint = "Clique numa peça e arraste · X ou Delete apaga · a roda aumenta · fora dela a câmera gira";

        private readonly WallPage _page;
        private readonly StudioModel _model;
        private readonly Material _glass, _thumb;
        private readonly GameObject _stand;
        private readonly Renderer _screen, _over;
        private readonly Plane[] _planes = new Plane[6];
        private readonly Label _status, _pause, _copy, _spin;
        private readonly VisualElement _time, _free, _recover, _common, _rare;
        private readonly WallRow _moment;
        private readonly WallPage.Spot _spot;
        private int _version = -1;
        private Vector2 _from, _start;
        private bool _dragged, _piece, _others;

        public WallPage Page => _page;
        public GameObject Stand => _stand;
        /// <summary>A gaveta aberta mexe nas peças que se arrastam na foto.</summary>
        public bool Pieces { get; set; }
        public PhotoStage(WalkMode walk, Transform avatar, Transform parent, Transform room, Material dark) {
            _model = walk.Model;
            _page = new WallPage(parent, "Tela da foto", PageWidth, PageHeight) { Viewer = avatar };
            const float unit = Width / PageWidth, photo = Width * 0.75f, bar = Bar * unit, tall = Tall;
            _stand = StudioStage.Board(room, "Tela da foto", new Vector3(StudioStage.PhotoX, StudioStage.Top - tall * 0.5f, StudioStage.Far), 0f, new Vector2(Width, tall), dark);
            _glass = new Material(Shader.Find("Unlit/Texture")) { mainTexture = _model.Camera.Screen };
            var quad = _page.Show(_stand.transform, "Foto", Photo, new Vector3(0f, (tall - photo) * 0.5f, 0f), new Vector2(Width, photo), true);
            _screen = quad.GetComponent<Renderer>();
            _screen.sharedMaterial = _glass;
            // As peças da thumbnail ficam um fio à frente da foto, numa imagem à parte: a foto continua a mesma por baixo.
            _thumb = new Material(Shader.Find("Hidden/GodArtz/Forge/Thumb")) { mainTexture = _model.Camera.Thumbs.Image };
            _over = WallPage.Quad(_stand.transform, "Thumbnail", quad.localPosition + Vector3.back * 0.004f, new Vector2(Width, photo), _thumb).GetComponent<Renderer>();
            _page.Show(_stand.transform, "Controles", new Rect(0f, 0f, PageWidth, Bar), new Vector3(0f, (bar - tall) * 0.5f, 0f), new Vector2(Width, bar), true);

            var sight = WallPage.Area(_page.Root, Photo.x, Photo.y, Photo.width, Photo.height, Color.clear);
            var spot = _spot = _page.Add(sight, TurnHint, null);
            spot.move = (at, start) => {
                if (start) {
                    _start = at;
                    _dragged = false;
                    // Com o editor aberto a peça vem primeiro; fora delas a foto gira como sempre.
                    _piece = Pieces && Thumb.On && _model.Camera.Thumbs.Press(at);
                    if (_piece && _model.Camera.Thumbs.Erasing) _model.Edit.Erase();
                } else if (_piece) {
                    if (_dragged || (at - _start).magnitude > Click * 0.5f) { if (!_dragged) _model.Edit.Mark(EditPart.Thumb); _dragged = true; _model.Camera.Thumbs.Drag(at); }
                } else if (_dragged || (at - _start).magnitude > Click) {
                    if (!_dragged) { _from = _start; _model.Edit.Mark(EditPart.Camera); }
                    _dragged = true;
                    _model.Camera.Pull(at - _from);
                }
                _from = at;
            };
            spot.drop = () => {
                if (_piece) { _piece = false; _model.Camera.Thumbs.Drop(); return; }
                if (!_dragged && _model.Over(_model.Camera.Through(_start), out _) is CastMember c) _model.Choose(c);
            };
            spot.wheel = way => {
                if (Pieces && Thumb.On && Thumb.Selected != null) { _model.Edit.Mark(EditPart.Thumb, "tamanho"); Thumb.Knobs.First(k => k.name == "Tamanho").Nudge(way); }
                else { _model.Edit.Mark(EditPart.Camera, "roda"); _model.Camera.Knobs[0].Nudge(-way); }
            };

            var root = WallPage.Area(_page.Root, 0f, 0f, PageWidth, Bar, WallPage.Back);
            var x = 20f;
            for (var i = 0; i < PhotoCamera.FrameNames.Length; i++) {
                var f = (PhotoFrame)i;
                Put(root, ref x, 14f, PhotoCamera.FrameNames[i].Replace(" inteiro", ""), "Enquadra e zera os ajustes da câmera", () => { _model.Edit.Mark(EditPart.Camera); _model.Camera.Fit(f); }, () => _model.Camera.Frame == f, 176f);
            }
            _spin = Put(root, ref x, 14f, "", "A plataforma gira quem está nela", Studio.ToggleSpin, () => Studio.Spinning, 176f);
            _copy = Put(root, ref x, 14f, "", "Com a cópia posando você fica livre para andar. Sem ela, a foto mostra você", _model.Toggle, () => _model.Present, 346f);
            Put(root, ref x, 14f, "Salvar foto", "Grava em 4:3 no projeto, pronta para ser a thumbnail no SDK", _model.Camera.Save, null, 384f);
            _page.Main();

            _time = WallPage.Area(root, 0f, 120f, PageWidth, 140f, Color.clear);
            x = 20f;
            _pause = Put(_time, ref x, 0f, "", "Para a animação neste quadro ou a solta", () => _model.Paused = !_model.Paused, () => _model.Paused, 176f);
            Put(_time, ref x, 0f, "‹", "Volta um quadro, com a animação pausada", () => _model.Nudge(-1), null, 110f);
            Put(_time, ref x, 0f, "›", "Avança um quadro, com a animação pausada", () => _model.Nudge(1), null, 110f);
            _moment = new WallRow(_page, _time, 560f, 0f);
            _moment.Use(_model.Time[0]);
            _free = WallPage.Area(root, 20f, 120f, PageWidth - 40f, 90f, Color.clear);
            WallPage.Line(_free, "A foto mostra você. Escolha uma pose e uma cópia posa no seu lugar.", 30f, 0f, 0f, PageWidth - 60f, 90f).style.whiteSpace = WhiteSpace.Normal;
            // A linha do dia a dia e, atrás dos três pontos, o que apaga muita coisa de uma vez.
            _common = WallPage.Area(root, 0f, 240f, PageWidth - 120f, 90f, Color.clear);
            _rare = WallPage.Area(root, 0f, 240f, PageWidth - 120f, 90f, Color.clear);
            x = 20f;
            void Icon(Glyph glyph, string hint, Action click, Func<string> why, bool flip) {
                var art = _page.Button(_common, ref x, glyph, hint, click, 0f);
                art.parent.style.width = 96f;
                art.parent.style.height = 82f;
                art.style.left = 26f;
                art.style.top = 19f;
                art.style.width = art.style.height = 44f;
                if (flip) art.style.scale = new Scale(new Vector2(-1f, 1f));
                _page.Last.why = why;
                x = art.parent.style.left.value.value + 108f;
            }
            Label Small(VisualElement to, string text, string hint, Action click, Func<bool> on, float width) {
                var l = _page.Button(to, ref x, text, hint, click, 0f, width, 82f, 30f, on);
                x -= 8f;
                return l;
            }
            Icon(Glyph.Undo, "Desfazer: volta a última mudança da foto", _model.Edit.Undo, () => _model.Edit.CanUndo ? null : "Nada a desfazer", false);
            Icon(Glyph.Undo, "Refazer: refaz o que foi desfeito", _model.Edit.Redo, () => _model.Edit.CanRedo ? null : "Nada a refazer", true);
            Small(_common, "Antes e depois", "À esquerda da foto, sem o acabamento. Só na tela: a foto salva sai inteira", _model.Edit.ToggleCompare, () => Finish.Compare, 340f);
            _page.Switch();
            Small(_common, "Confirmar", "Guarda o que está na foto. Os presets mantêm o filtro e os ícones confirmados", _model.Confirm, null, 260f);
            _page.Last.why = () => _model.Pending ? null : "Nada mudou desde o último Confirmar";
            x = 20f;
            Small(_rare, "Desfazer tudo", "Volta ao último Confirmar, ao último preset ou à entrada no estúdio. As roupas ligadas no menu ficam", () => { _model.UndoAll(); _others = false; }, null, 340f);
            Small(_rare, "Tirar filtro e efeitos", "Sai filtro, desfoque, brilho e efeitos. Pose, câmera, luz e moldura ficam", () => { _model.Edit.Clean(); _others = false; }, null, 420f);
            _recover = Small(_rare, "Recuperar", "Monta de novo o que havia quando você saiu do estúdio", () => { _model.Recover(); _others = false; }, null, 280f).parent;
            x = PageWidth - 20f - 96f;
            _page.Button(root, ref x, "…", "Desfazer tudo, tirar filtro e efeitos, recuperar", () => _others = !_others, 240f, 96f, 82f, 44f, () => _others);
            _status = WallPage.Line(root, "", 28f, 20f, 336f, PageWidth - 40f, 50f);
            _status.style.color = WallPage.Dim;

        }

        private Label Put(VisualElement parent, ref float x, float y, string text, string hint, Action click, Func<bool> on, float width, float height = 92f) {
            var b = _page.Button(parent, ref x, text, hint, click, y, width, height, 34f, on);
            x -= 6f;
            return b;
        }

        /// <summary>A foto está na tela de quem joga.</summary>
        public bool Seen(Camera eye) {
            if (!_stand.activeInHierarchy || Vector3.Dot(_stand.transform.position - eye.transform.position, _stand.transform.forward) <= 0f) return false;
            GeometryUtility.CalculateFrustumPlanes(eye, _planes);
            return GeometryUtility.TestPlanesAABB(_planes, _screen.bounds);
        }

        public void Tick() {
            var over = Thumb.On && _model.Camera.Thumbs.Awake;
            if (_over.enabled != over) _over.enabled = over;
            Thumb.Editing = Pieces;
            if (!_page.Tick()) return;
            _spot.hint = Pieces && Thumb.On && Thumb.Pieces.Count > 0 ? PieceHint : TurnHint;
            var here = _model.Present;
            if (_version != _model.Version) {
                _version = _model.Version;
                _moment.Use(_model.Time[0]);
            }
            WallPage.Show(_time, here);
            WallPage.Show(_free, !here);
            WallPage.Show(_common, !_others);
            WallPage.Show(_rare, _others);
            WallPage.Show(_recover, StudioModel.HasMontage);
            var said = Finish.Describe();
            WallPage.Set(_pause, _model.Paused ? "Soltar" : "Pausar");
            WallPage.Set(_spin, Studio.Spinning ? "Parar" : "Girar");
            WallPage.Set(_copy, here ? _model.Count > 1 ? "Tirar a cópia " + _model.Number : "Tirar a cópia" : "Posicionar cópia");
            WallPage.Set(_status, _model.Camera.Note ?? (said != "" ? "Na foto: " + said.Replace("\n", " · ") : StudioModel.HasMontage ? "Montagem guardada: " + StudioModel.MontageTitle : "A foto vai para " + ModelCamera.Folder));
            if (here) _moment.Paint();
        }

        /// <summary>Quem volta ao estúdio encontra tudo solto.</summary>
        public void Restart() => Thumb.Editing = Pieces = false;

        public void Dispose() {
            _page.Dispose();
            Object.Destroy(_glass);
            Object.Destroy(_thumb);
        }
    }
}
