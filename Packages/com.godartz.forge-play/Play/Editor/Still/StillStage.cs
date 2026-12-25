using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;
using Bone = UnityEngine.HumanBodyBones;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O estúdio do Modo foto: uma cena à parte, só na memória, com uma cópia do avatar.
    /// A cena aberta não recebe nada, e ao fechar tudo some. Só desenha quando alguém pede.
    /// </summary>
    internal sealed class StillStage : IDisposable {
        private const float Aspect = 4f / 3f;
        private static readonly int ShaderMode = Shader.PropertyToID("_VRChatCameraMode");

        private readonly Scene _scene;
        private readonly VRCAvatarDescriptor _avatar;
        private readonly Transform _holder;
        /// <summary>A primeira é a principal. As outras nascem quando uma dupla ou um trio pede.</summary>
        private readonly List<StillSitter> _sitters = new List<StillSitter>();
        private readonly SealPainter _painter;
        private readonly StudioSet _set;
        private readonly Camera _camera;
        private readonly Material _sky, _lens;
        private readonly FinishLens _finish = new FinishLens();
        private readonly DepthTap _tap;
        private readonly Light _sun;
        private readonly Light[] _lamps = new Light[3];
        private readonly float _eye;
        private ThumbSheet _sheet;
        private RenderTexture _bare;
        private Vector2 _focus;
        private string _dressed;
        private bool _skied;

        private StillSitter Main => _sitters[0];
        public List<StillSitter.Piece> pieces => Main.pieces;
        public List<FaceStep> cards => Main.cards;
        public ClothJoin.Report Joined => Main.Joined;
        /// <summary>Altura dos olhos em pé.</summary>
        public float Eye => _eye;
        public bool Human => Main.Human;
        public bool Alive => _sitters.Count > 0 && Main.Alive && _scene.isLoaded;
        public float Natural(SkinnedMeshRenderer mesh, int index) => Main.Natural(mesh, index);
        /// <summary>Quantas aparecem na foto de agora.</summary>
        public int People { get; private set; } = 1;
        internal IReadOnlyList<StillSitter> Sitters => _sitters;
        internal Camera Camera => _camera;
        internal Transform BoneOf(Bone b) => Main.BoneOf(b);
        /// <summary>As peças por cima da foto, para o mouse da janela.</summary>
        internal ThumbSheet Sheet => _sheet ??= new ThumbSheet(_holder);

        public StillStage(VRCAvatarDescriptor avatar) {
            _avatar = avatar;
            _scene = EditorSceneManager.NewPreviewScene();
            _scene.name = "Forge Modo foto";
            try {
                var holder = new GameObject("Forge Modo foto") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(holder, _scene);
                _holder = holder.transform;
                _sitters.Add(new StillSitter(avatar, _holder));
                _eye = Main.Eye;
                _painter = new SealPainter(_holder) { Used = t => _sitters.Any(c => c.Seal != null && c.Seal.Image == t) };

                _set = StudioSet.Alone(_holder, StudioSet.ScaleOf(_eye));
                _sky = new Material(Shader.Find("Hidden/GodArtz/Forge/StudioSky")) { hideFlags = HideFlags.HideAndDontSave };
                _lens = new Material(Shader.Find("Hidden/GodArtz/Forge/Lens")) { hideFlags = HideFlags.HideAndDontSave };
                _sun = Lamp(_holder, "Sol", LightType.Directional);
                for (var i = 0; i < 3; i++) {
                    _lamps[i] = Lamp(_holder, Lab.LightNames[i], LightType.Spot);
                    _lamps[i].spotAngle = 70f;
                    _lamps[i].innerSpotAngle = 40f;
                }
                var eye = new GameObject("Câmera");
                eye.transform.SetParent(_holder, false);
                _camera = eye.AddComponent<Camera>();
                _camera.enabled = false;
                _camera.scene = _scene;
                _camera.cameraType = CameraType.Game;
                _camera.clearFlags = CameraClearFlags.Skybox;
                _camera.allowHDR = true;
                _camera.nearClipPlane = 0.02f;
                _camera.farClipPlane = 400f;
                _camera.renderingPath = RenderingPath.Forward;
                _tap = eye.AddComponent<DepthTap>();
                _tap.paint = _finish.Paint;
                _tap.enabled = false;
                foreach (var t in holder.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
            } catch {
                Dispose();
                throw;
            }
        }

        private static Light Lamp(Transform parent, string name, LightType type) {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.type = type;
            l.shadowBias = 0.03f;
            l.shadowNormalBias = 0.3f;
            return l;
        }

        // Quem posa --------------------------------------------------------------------------

        private PoseTwist _twist;
        private string _twistText = "";

        private static PoseTwist Read(string twist) {
            if (string.IsNullOrEmpty(twist)) return null;
            try { return JsonUtility.FromJson<PoseTwist>(twist); } catch (ArgumentException) { return null; }
        }

        /// <summary>Põe cada uma na pose e no lugar, com o que segura.</summary>
        private void Seat(StillShot s) {
            var team = Human ? s.Team : null;
            var count = team?.Count ?? 1;
            // O avatar da cena pode ter sido apagado: aí ficam as que já há.
            while (_sitters.Count < count && _avatar != null) {
                var more = new StillSitter(_avatar, _holder);
                _sitters.Add(more);
            }
            People = Mathf.Min(count, _sitters.Count);
            if (s.twist != _twistText) (_twistText, _twist) = (s.twist, Read(s.twist));
            var twist = team == null ? _twist : null;
            for (var i = 0; i < _sitters.Count; i++) {
                var c = _sitters[i];
                var here = i < People;
                if (c.Body.gameObject.activeSelf != here) c.Body.gameObject.SetActive(here);
                if (!here) { c.Bear(null, null, null); c.Drop(); continue; }
                var asked = i == 0 ? new Vector2Int(s.left, s.right) : new Vector2Int(-1, -1);
                if (team == null) c.Strike(Array.Find(StillSitter.Poses, p => p.name == s.pose), s.at, s.flip, twist, s.SealOf(i), asked, Vector3.zero, 0f);
                else {
                    var seat = team.seats[i];
                    var at = seat.At(c.Sculptor) * _eye;
                    c.Strike(seat.pose, s.at, seat.flip, null, s.SealOf(i), asked, new Vector3(at.x, 0f, at.y), seat.turn);
                }
                c.Wear(s);
                c.Carry(s.item, twist);
            }
            // O que é de várias tem uma peça só, com a primeira delas.
            StillSitter owner = null;
            for (var i = 0; i < People; i++) {
                var c = _sitters[i];
                if (c.Track == null) { c.Bear(null, null, null); continue; }
                if (!c.Shares) { c.Bear(s.SealOf(i), new List<SealProp.Holder>(), _painter); continue; }
                if (owner != null) { c.Bear(null, null, null); continue; }
                owner = c;
                c.Bear(s.SealOf(i), _sitters.Take(People).Where(k => k != c && k.Track != null && k.Shares).Select(k => k.Hold).ToList(), _painter);
            }
            _painter.Now();
            var dry = 0;
            if (s.look.rain > 0f) foreach (var c in _sitters.Take(People)) if (dry < 2 && c.Item != null && c.Item.Kind == PoseItem.Umbrella) StudioExtras.Shelter(dry++, c.Item.Shade);
            while (dry < 2) StudioExtras.Shelter(dry++, Vector4.zero);
        }

        /// <summary>Para onde cada uma olha: a câmera, a companhia ou para onde a pose manda.</summary>
        private void Look(StillShot s) {
            var team = People > 1 ? s.Team : null;
            var faces = _sitters.Take(People).Select(c => { c.Where(out var at, out _); return at; }).ToArray();
            for (var i = 0; i < People; i++) {
                var c = _sitters[i];
                var look = Vector2.zero;
                if (team != null && team.faces) {
                    var near = Enumerable.Range(0, People).Where(k => k != i).OrderBy(k => (_sitters[k].Body.position - c.Body.position).sqrMagnitude).First();
                    look = c.Look(faces[near], 0.45f, s.eyes);
                } else if ((team == null || !team.still) && s.looks) look = c.Look(_camera.transform.position, s.head, s.eyes);
                c.Express(s, look);
                c.Glance(look, s.card != "");
            }
        }

        // Variação -------------------------------------------------------------------------

        private readonly Dictionary<PoseRecipe, PoseCheck> _checks = new Dictionary<PoseRecipe, PoseCheck>();
        private float _loose = -1f;

        /// <summary>Outra versão da mesma pose, que cabe no corpo deste avatar. Vazio quando a pose não varia.</summary>
        public string Vary(StillShot s, float amount) {
            var r = Array.Find(StillSitter.Poses, p => p.name == s.pose);
            if (!Human || r == null || s.team != "") return "";
            var from = Read(s.twist);
            // A mão entraria na mesa e o corpo sairia do assento.
            var kept = VaryPart.Look | (r.item == PoseItem.Chair ? VaryPart.Body | VaryPart.Arms | VaryPart.Legs : 0);
            var body = Main.Sculptor;
            if (_loose < 0f) _loose = Mathf.Max(body.Check(PoseBook.All.First(p => p.name == "Confiante"), null).torso);
            if (r.seal) body.Use(s.seal);
            try {
                if (r.seal || !_checks.TryGetValue(r, out var was)) { was = body.Check(r, null); if (!r.seal) _checks[r] = was; }
                bool Fits(PoseTwist t) => body.Check(r, t).Natural(was, body, _loose);
                PoseTwist t = null;
                for (var i = 1; i <= 40; i++) {
                    t = PoseTwist.Next(from, kept, amount, r.moves, false);
                    if (i < 8 && t.Far(from) < amount * 0.22f) continue;
                    if (Fits(t)) return JsonUtility.ToJson(t);
                }
                // Enfraquece até caber.
                for (var i = 0; i < 10 && !Fits(t); i++) t = t.At(kept, a => i == 9 ? 0f : a * 0.72f);
                return JsonUtility.ToJson(t);
            } finally {
                body.Twist = null;
                if (r.seal) body.Use(null);
            }
        }

        // Enquadrar ------------------------------------------------------------------------

        private void Aim(StillShot s) {
            var around = Quaternion.Euler(0f, s.orbit, 0f);
            Vector3 middle;
            float reach, deep = 0f;
            if (People > 1) {
                Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
                foreach (var c in _sitters.Take(People)) {
                    c.Extent(s.frame, s.orbit, out var its, out var low, out var top, out var side);
                    side = Mathf.Max(side, _eye * 0.24f);
                    var p = Quaternion.Inverse(around) * its;
                    min = Vector3.Min(min, new Vector3(p.x - side, low, p.z));
                    max = Vector3.Max(max, new Vector3(p.x + side, top, p.z));
                }
                middle = around * ((min + max) * 0.5f);
                // A que está mais perto da câmera aparece maior: o quadro cabe nela.
                deep = (max.z - min.z) * 0.5f;
                reach = Mathf.Max((max.y - min.y) * 0.5f, (max.x - min.x) * 0.5f / Aspect) * 1.1f;
                // Quadro largo sobra na altura: a sobra vai para o corpo, e não para cima das cabeças.
                middle.y = Mathf.Min(middle.y, Mathf.Max(max.y - reach / 1.1f, reach * 0.85f));
            } else {
                Main.Extent(s.frame, s.orbit, out middle, out var low, out var top, out var side);
                reach = Mathf.Max((top - low) * 0.5f, side / Aspect) * 1.1f;
            }
            _camera.fieldOfView = s.fov;
            var angle = s.angle == "" ? null : CameraShot.Named(s.angle);
            if (angle != null && angle.shoulder && People > 1 && Shoulder(s, angle)) {
                _focus = new Vector2(deep * 2f + _eye * 2.2f, _eye * 1.4f);
                return;
            }
            var turn = Quaternion.Euler(0f, s.orbit + 180f, 0f) * Quaternion.Euler(s.pitch, 0f, 0f);
            middle += turn * new Vector3(s.slide, s.lift, 0f);
            var away = reach * s.distance / Mathf.Tan(s.fov * 0.5f * Mathf.Deg2Rad) + deep;
            var from = middle - turn * Vector3.forward * away;
            // De baixo, a câmera para rente ao chão em vez de atravessá-lo.
            if (from.y < _eye * 0.07f) {
                from.y = _eye * 0.07f;
                turn = Quaternion.LookRotation(middle - from);
            }
            _camera.transform.SetPositionAndRotation(from, turn * Quaternion.Euler(0f, 0f, s.roll));
            _focus = new Vector2(away + deep + _eye * 0.4f, _eye * 1.4f);
        }

        /// <summary>Atrás da mais perto da principal, com o ombro dela na beira da foto.</summary>
        private bool Shoulder(StillShot s, CameraShot shot) {
            var by = _sitters.Skip(1).Take(People - 1).OrderBy(c => (c.Body.position - Main.Body.position).sqrMagnitude).First();
            Main.Where(out var face, out _);
            by.Where(out var near, out _);
            var way = face - near;
            way.y = 0f;
            if (way.sqrMagnitude < 0.0004f) return false;
            way = way.normalized;
            // Para o lado do meio do estúdio que dá para a frente dele.
            var side = Vector3.Cross(Vector3.up, way);
            if (side.z < 0f) side = -side;
            var from = near - way * (_eye * 0.85f * s.distance) + side * (_eye * 0.62f) + Vector3.up * (_eye * 0.12f + s.lift);
            var aim = face - Vector3.up * (_eye * 0.1f) - way * (_eye * 0.12f) + side * s.slide;
            from = aim + Quaternion.Euler(0f, s.orbit - shot.orbit, 0f) * (from - aim);
            from.y += Mathf.Sin((s.pitch - shot.pitch) * Mathf.Deg2Rad) * (from - aim).magnitude;
            _camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(aim - from) * Quaternion.Euler(0f, 0f, s.roll));
            return true;
        }

        // Luz e fundo ----------------------------------------------------------------------

        private void Dress(StillShot shot) {
            var s = shot.look;
            var image = s.back == StudioBack.Image;
            if (image && (shot.sky >= 0 || shot.skyFile != null)) {
                Skies.Recall(new Skies.Mark { own = shot.sky, file = shot.skyFile });
                _skied = true;
            }
            // A outra tela do estúdio, no Play, usa as mesmas cores globais: aqui elas são postas a cada mudança.
            var now = JsonUtility.ToJson(s) + (image ? shot.sky + "/" + (shot.skyFile != null ? shot.skyFile.GetInstanceID() : 0) : "");
            if (now == _dressed) return;
            _dressed = now;
            var clean = s.back == StudioBack.Green;
            for (var i = 0; i < 3; i++) {
                var l = s.Light(i);
                LabSky.Tune(_lamps[i], l);
                // Nas mesmas distâncias da bancada do Estúdio: mais perto, brilharia demais.
                var at = Quaternion.Euler(0f, l.around, 0f) * Vector3.forward * l.away + Vector3.up * l.height;
                _lamps[i].transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.up * _eye * 0.7f - at));
            }
            _sun.enabled = s.sun > 0f;
            _sun.transform.rotation = Quaternion.Euler(48f, 205f, 0f);
            _sun.color = Color.white;
            _sun.intensity = s.sun;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowStrength = 0.6f;
            StudioSet.Ambient(s, out var up, out var side, out var down);
            RenderSettings.skybox = _sky;
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = up;
            RenderSettings.ambientEquatorColor = side;
            RenderSettings.ambientGroundColor = down;
            if (image && Skies.Image != null) {
                // Quem ilumina é a imagem; a luz geral continua a mandar na força da luz com sombra.
                var sky = Skies.Light;
                RenderSettings.ambientSkyColor = sky.up * s.ambient;
                RenderSettings.ambientEquatorColor = sky.side * s.ambient;
                RenderSettings.ambientGroundColor = sky.down * s.ambient;
                var power = s.sun * 1.4f;
                if (sky.force > 0.1f) {
                    _sun.enabled = sky.force * power > 0.01f;
                    _sun.transform.rotation = Quaternion.LookRotation(-Skies.Turned(sky.from, s.imageTurn));
                    _sun.color = sky.sun;
                    _sun.intensity = sky.force * power;
                    _sun.shadowStrength = 0.85f;
                }
            }
            RenderSettings.fog = s.fog > 0f && !clean;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = s.fog * 0.1f;
            RenderSettings.fogColor = s.b.Rgb;
        }

        // Foto -----------------------------------------------------------------------------

        /// <summary>Monta e desenha a foto inteira.</summary>
        /// <param name="file">É a foto que vai ser gravada: sem linhas nem seleção.</param>
        public void Draw(StillShot s, RenderTexture to, bool file = false) {
            if (!Alive) return;
            Picture(s, to);
            if (!file) {
                if (_bare == null || _bare.width != to.width || _bare.height != to.height) {
                    if (_bare != null) Object.DestroyImmediate(_bare);
                    _bare = new RenderTexture(to.descriptor) { hideFlags = HideFlags.HideAndDontSave };
                }
                Graphics.CopyTexture(to, _bare);
            }
            Lay(s, to, file);
        }

        /// <summary>Só as peças da moldura mudaram: a foto de baixo é a mesma. Falso quando ela ainda não existe.</summary>
        public bool Again(StillShot s, RenderTexture to) {
            if (!Alive || _bare == null || _bare.width != to.width || _bare.height != to.height) return false;
            Graphics.CopyTexture(_bare, to);
            Lay(s, to, false);
            return true;
        }

        private void Lay(StillShot s, RenderTexture to, bool file) {
            if (!s.thumbOn || !Thumb.Lent) return;
            var active = RenderTexture.active;
            try {
                Laid = file ? Sheet.Now(to.width, to.height) : Sheet.Now();
                if (Laid) Sheet.Lay(to);
            } finally {
                if (file) Sheet.Release();
                RenderTexture.active = active;
            }
        }

        /// <summary>Falso: este Unity não deixou desenhar a moldura fora do Play.</summary>
        public bool Laid { get; private set; } = true;

        private void Picture(StillShot s, RenderTexture to) {
            var active = RenderTexture.active;
            var measure = Studio.Measure;
            // As luzes e o céu são os desta cena; os da sua voltam logo depois.
            if (!Unsupported.SetOverrideLightingSettings(_scene)) return;
            var deep = Finish.Deep(s.finish);
            var format = deep ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.DefaultHDR;
            var raw = RenderTexture.GetTemporary(new RenderTextureDescriptor(to.width, to.height, format, 24) { msaaSamples = to.width * to.height > 3840 * 2160 ? 2 : 4 });
            var smooth = RenderTexture.GetTemporary(to.width, to.height, 0, format);
            try {
                Seat(s);
                Aim(s);
                Look(s);
                // A cabeça virou: o quadro se ajeita nela, como no Estúdio.
                Aim(s);
                Dress(s);
                Studio.Measure = () => Human ? new Vector3(Main.Sculptor.Eye, Main.Sculptor.SeatHigh, Main.Sculptor.TableHigh) * Mathf.Max(0.0001f, Main.Body.lossyScale.y) : new Vector3(_eye, _eye * 0.28f, _eye * 0.45f);
                _set.Still(s.look);
                _camera.depthTextureMode = deep ? DepthTextureMode.Depth : DepthTextureMode.None;
                _tap.enabled = deep;
                _camera.targetTexture = raw;
                _camera.aspect = Aspect;
                Shader.SetGlobalFloat(ShaderMode, 2f);
                _camera.Render();
            } finally {
                Studio.Measure = measure;
                Shader.SetGlobalFloat(ShaderMode, 0f);
                _camera.targetTexture = null;
                Unsupported.RestoreOverrideLightingSettings();
            }
            Graphics.Blit(raw, smooth);
            RenderTexture.ReleaseTemporary(raw);
            if (s.finish.blur > 0) {
                var soft = RenderTexture.GetTemporary(to.width, to.height, 0, format);
                _finish.Blur(smooth, soft, s.finish, _focus);
                RenderTexture.ReleaseTemporary(smooth);
                smooth = soft;
            }
            // O brilho cresce com a imagem: a foto grande sai igual à prévia.
            var steps = Mathf.Clamp(5 + Mathf.RoundToInt(Mathf.Log(to.height / 1080f, 2f)), 2, 8);
            _lens.SetFloat("_Exposure", Mathf.Pow(2f, s.look.bright));
            _lens.SetFloat("_Vignette", s.look.vignette);
            _lens.SetFloat("_Bars", s.look.bars);
            _lens.SetFloat("_Fade", 1f);
            _lens.SetFloat("_Contrast", 1f);
            _lens.SetFloat("_Saturation", 1f);
            _lens.SetFloat("_Heat", 0f);
            _lens.SetFloat("_Bloom", s.look.bloom / 5f * 2f);
            var step = s.finish.Colors ? RenderTexture.GetTemporary(to.width, to.height, 0, RenderTextureFormat.DefaultHDR) : to;
            LabLens.Grade(_lens, smooth, step, steps);
            if (step != to) {
                _finish.Color(step, to, s.finish, 0f);
                RenderTexture.ReleaseTemporary(step);
            }
            RenderTexture.ReleaseTemporary(smooth);
            RenderTexture.active = active;
        }

        /// <summary>Grava a foto no projeto e devolve o caminho dela.</summary>
        public string Save(StillShot s, string folder, Vector2Int size) {
            var target = RenderTexture.GetTemporary(size.x, size.y, 0, RenderTextureFormat.ARGB32);
            var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            try {
                Draw(s, target, true);
                var active = RenderTexture.active;
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0, false);
                RenderTexture.active = active;
                Directory.CreateDirectory(folder);
                var name = $"{Clean(Main.Name)} {Clean(s.mix != "" ? s.mix : s.team != "" ? s.team : s.pose == "" ? "como na cena" : s.pose)} {DateTime.Now:yyyy-MM-dd HH-mm-ss}";
                var path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name}.png");
                File.WriteAllBytes(path, image.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                return path;
            } finally {
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(image);
            }
        }

        private static string Clean(string s) => string.Join("_", s.Split(Path.GetInvalidFileNameChars())).Trim().TrimEnd('.');

        public void Dispose() {
            _sheet?.Dispose();
            _painter?.Dispose();
            foreach (var c in _sitters) c.Dispose();
            _sitters.Clear();
            _set?.Dispose();
            _finish.Dispose();
            if (_bare != null) Object.DestroyImmediate(_bare);
            if (_skied && !Application.isPlaying) Skies.Release();
            Object.DestroyImmediate(_sky);
            Object.DestroyImmediate(_lens);
            ThumbView.Forget();
            if (_scene.IsValid()) EditorSceneManager.ClosePreviewScene(_scene);
        }
    }
}
