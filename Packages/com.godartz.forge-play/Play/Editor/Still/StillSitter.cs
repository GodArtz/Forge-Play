using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using VRC.SDK3.Avatars.Components;
using Bone = UnityEngine.HumanBodyBones;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Uma cópia do avatar que posa no Modo foto: corpo, rosto, roupa e o que ela segura.
    /// Em dupla ou trio há uma para cada lugar.
    /// </summary>
    internal sealed class StillSitter : IDisposable {
        /// <summary>Uma malha do avatar, com o nome que a identifica entre uma cópia e outra.</summary>
        public sealed class Piece {
            public string id, name, home;
            public Renderer renderer;
            /// <summary>Aparece na cena, sem ninguém mexer.</summary>
            public bool shown;
            public Material[] materials;
        }

        private struct Link { public SkinnedMeshRenderer mesh; public int index; public float power; }

        private readonly Transform _holder;
        private readonly GameObject _body;
        private readonly Animator _animator;
        private readonly Dictionary<Bone, Transform> _bones = new Dictionary<Bone, Transform>();
        private readonly List<(Transform bone, Vector3 at, Quaternion turn)> _rest = new List<(Transform, Vector3, Quaternion)>();
        private readonly PoseSculptor _sculptor;
        private readonly HumanPoseHandler _poser;
        private readonly Vector3 _eyes;
        private readonly Quaternion _headRest = Quaternion.identity;
        private readonly List<Link>[] _face = new List<Link>[FaceKeys.Count];
        private readonly Dictionary<(SkinnedMeshRenderer, int), float> _under = new Dictionary<(SkinnedMeshRenderer, int), float>();
        private readonly List<Material> _made = new List<Material>();
        private readonly float _eye;
        private readonly VRCAvatarDescriptor.CustomEyeLookSettings _eyeSet;
        private readonly bool _eyeBones, _facedEyes;
        private HeadTop _top;
        private string _worn;
        private SealProp _seal;
        private PoseProp _item;
        private PoseRecipe _recipe;
        private bool _flip;

        public readonly List<Piece> pieces = new List<Piece>();
        public readonly List<FaceStep> cards = new List<FaceStep>();
        public ClothJoin.Report Joined { get; }
        /// <summary>Altura dos olhos em pé.</summary>
        public float Eye => _eye;
        public bool Human => _sculptor != null;
        public bool Alive => _body != null;
        public string Name => _body.name;
        public PoseSculptor Sculptor => _sculptor;
        public Transform Body => _body.transform;
        public SealTrack Track { get; private set; }
        public SealProp Seal => _seal;
        public PoseProp Item => _item;
        public Transform BoneOf(Bone b) => _bones.TryGetValue(b, out var t) ? t : null;

        public StillSitter(VRCAvatarDescriptor avatar, Transform holder) {
            _holder = holder;
            // Nasce dentro da cena à parte: a sua nem fica sabendo.
            _body = Object.Instantiate(avatar.gameObject, holder);
            try {
                _body.name = avatar.name;
                _body.SetActive(true);
                var root = _body.transform;
                root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                root.localScale = avatar.transform.lossyScale;
                foreach (var t in _body.GetComponentsInChildren<Transform>(true)) if (t != null && t != root && t.CompareTag("EditorOnly")) Object.DestroyImmediate(t.gameObject);
                Collect(root);

                var own = _body.GetComponent<VRCAvatarDescriptor>();
                _animator = _body.GetComponent<Animator>();
                _eye = Mathf.Max(0.05f, own.ViewPosition.y);
                if (_animator != null && _animator.isHuman) {
                    for (var b = Bone.Hips; b < Bone.LastBone; b++) {
                        var t = _animator.GetBoneTransform(b);
                        if (t == null) continue;
                        _bones[b] = t;
                        _rest.Add((t, t.localPosition, t.localRotation));
                    }
                    var head = _bones[Bone.Head];
                    _headRest = head.rotation;
                    _eyes = own.ViewPosition - head.position;
                    _sculptor = new PoseSculptor(_animator, _eyes);
                    _poser = new HumanPoseHandler(_animator.avatar, root);
                }
                (_eyeSet, _eyeBones) = (own.customEyeLookSettings, own.enableEyeLook);
                Faces(own);
                _facedEyes = Enumerable.Range(0, _face.Length).Any(k => _face[k].Count > 0 && FaceKeys.Names[k].StartsWith("Eye", StringComparison.Ordinal));
                Joined = ClothJoin.Join(root, _bones);
                Strip();
                if (Human) _top = new HeadTop(_body, _bones[Bone.Head]);
                foreach (var t in _body.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
            } catch {
                Dispose();
                throw;
            }
        }

        // Cópia ----------------------------------------------------------------------------

        /// <summary>
        /// As peças que se ligam e desligam. O que as mostra passa a ser só a própria malha, e não os objetos em volta:
        /// assim ligar uma não traz as vizinhas junto.
        /// </summary>
        private void Collect(Transform root) {
            var seen = new Dictionary<string, int>();
            var all = _body.GetComponentsInChildren<Renderer>(true).Where(r => r is SkinnedMeshRenderer || r is MeshRenderer).ToArray();
            foreach (var l in _body.GetComponentsInChildren<Light>(true)) if (!l.isActiveAndEnabled) l.enabled = false;
            foreach (var r in _body.GetComponentsInChildren<Renderer>(true)) if (!all.Contains(r)) r.enabled = false;
            foreach (var r in all) {
                var id = AnimationUtility.CalculateTransformPath(r.transform, root);
                seen[id] = seen.TryGetValue(id, out var n) ? n + 1 : 0;
                if (n > 0 || seen[id] > 0) id += "#" + seen[id];
                var home = r.transform.parent;
                pieces.Add(new Piece { id = id, name = r.name, home = home == null || home == root ? "" : home.name, renderer = r, shown = r.enabled && r.gameObject.activeInHierarchy, materials = r.sharedMaterials });
                if (!(r is SkinnedMeshRenderer s)) continue;
                s.updateWhenOffscreen = true;
                // Duas fotos no mesmo quadro do editor não podem mostrar a pose de antes.
                s.forceMatrixRecalculationPerRender = true;
            }
            foreach (var p in pieces) {
                p.renderer.enabled = p.shown;
                for (var t = p.renderer.transform; t != null && t != root; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            }
        }

        /// <summary>Tira os scripts da cópia. As restrições de osso ficam: há avatar que gira o braço com elas.</summary>
        private void Strip() {
            for (var turn = 0; turn < 4; turn++) {
                var left = _body.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c != null && !c.GetType().Name.Contains("Constraint")).ToArray();
                if (left.Length == 0) return;
                // De trás para a frente: quem precisa de outro costuma vir depois dele.
                foreach (var c in left.Reverse()) if (c != null && Free(c)) Object.DestroyImmediate(c);
            }
        }

        /// <summary>Nenhum outro componente do objeto exige este.</summary>
        private static bool Free(Component c) => !c.GetComponents<Component>().Any(o => o != null && o != c
            && o.GetType().GetCustomAttributes(typeof(RequireComponent), true).Cast<RequireComponent>().Any(r => new[] { r.m_Type0, r.m_Type1, r.m_Type2 }.Any(t => t != null && t.IsInstanceOfType(c))));

        // Rosto ----------------------------------------------------------------------------

        // Nomes do ARKit para as chaves do SDK. Os outros já têm o mesmo nome.
        private static readonly (string shape, string key)[] Alias = {
            ("eyeblink", "EyeClosed"), ("mouthsmile", "MouthCornerPull"), ("mouthfunnel", "LipFunnel"), ("mouthpucker", "LipPucker"), ("browdown", "BrowLowerer"), ("browinnerup", "BrowInnerUp"),
            ("browouterup", "BrowOuterUp"), ("mouthrolllower", "LipSuckLower"), ("mouthrollupper", "LipSuckUpper"), ("mouthshruglower", "MouthRaiserLower"), ("mouthshrugupper", "MouthRaiserUpper"),
            ("cheekpuff", "CheekPuff"), ("tongueout", "TongueOut"), ("mouthfrown", "MouthFrown"), ("mouthstretch", "MouthStretch"), ("nosesneer", "NoseSneer")
        };

        /// <summary>Que forma de que malha faz cada parte do rosto: primeiro o que o avatar declara, depois pelo nome.</summary>
        private void Faces(VRCAvatarDescriptor a) {
            for (var i = 0; i < _face.Length; i++) _face[i] = new List<Link>();
            if (a.faceTrackingMeshes != null)
                foreach (var mesh in a.faceTrackingMeshes) {
                    if (mesh == null || mesh.sharedMesh == null) continue;
                    foreach (var set in FaceRig.Sets(a)) {
                        if (set.faceTrackingBlendshapeNames == null || set.setWeight <= 0f) continue;
                        for (var k = 0; k < _face.Length && k < set.faceTrackingBlendshapeNames.Length; k++) Join(k, mesh, set.faceTrackingBlendshapeNames[k], set.setWeight);
                    }
                }
            if (_face.All(f => f.Count == 0)) {
                var keys = new Dictionary<string, List<int>>();
                void Key(string name, int k) { if (!keys.TryGetValue(name, out var l)) keys[name] = l = new List<int>(); l.Add(k); }
                for (var k = 0; k < _face.Length; k++) Key(FaceKeys.Names[k].ToLowerInvariant(), k);
                foreach (var (shape, key) in Alias)
                    foreach (var side in new[] { "", "left", "right" }) {
                        // "browInnerUp" sem lado vale pelos dois.
                        if (side == "") { foreach (var k in FaceKeys.Find(key)) Key(shape, k); continue; }
                        foreach (var k in FaceKeys.Find(key)) if (FaceKeys.Names[k].ToLowerInvariant().EndsWith(side, StringComparison.Ordinal)) Key(shape + side, k);
                    }
                foreach (var p in pieces) {
                    if (!(p.renderer is SkinnedMeshRenderer s) || s.sharedMesh == null) continue;
                    for (var i = 0; i < s.sharedMesh.blendShapeCount; i++) {
                        var name = s.sharedMesh.GetBlendShapeName(i);
                        var core = FaceKeys.Core(name, out var side) + side;
                        if (keys.TryGetValue(core, out var found)) foreach (var k in found.Distinct()) Join(k, s, name, 1f);
                    }
                }
            }
            foreach (var c in FaceSteps.Cards) if (c.needs.All(n => n.Any(k => _face[k].Count > 0))) cards.Add(c);

            void Join(int key, SkinnedMeshRenderer mesh, string name, float power) {
                var at = string.IsNullOrEmpty(name) ? -1 : mesh.sharedMesh.GetBlendShapeIndex(name);
                if (at >= 0 && !_face[key].Any(l => l.mesh == mesh && l.index == at)) _face[key].Add(new Link { mesh = mesh, index = at, power = power });
            }
        }

        /// <param name="look">Para onde os olhos foram, de -1 a 1.</param>
        public void Express(StillShot s, Vector2 look) {
            foreach (var u in _under) if (u.Key.Item1 != null) u.Key.Item1.SetBlendShapeWeight(u.Key.Item2, u.Value);
            var card = cards.Find(c => c.title == s.card);
            if (card != null) {
                var face = Array.ConvertAll(card.face, v => v * s.cardPower);
                if (_facedEyes) {
                    foreach (var k in Sides) face[k] = 0f;
                    foreach (var (name, v) in new[] { ("EyeLookRight", look.x), ("EyeLookLeft", -look.x), ("EyeLookUp", look.y), ("EyeLookDown", -look.y) })
                        if (v > 0f) foreach (var k in FaceKeys.Find(name)) face[k] = Mathf.Max(face[k], v);
                }
                var sum = new Dictionary<(SkinnedMeshRenderer, int), float>();
                for (var k = 0; k < _face.Length; k++) {
                    if (face[k] <= 0f) continue;
                    foreach (var l in _face[k]) {
                        var v = face[k] * l.power * 100f;
                        sum[(l.mesh, l.index)] = Mathf.Max(v, sum.TryGetValue((l.mesh, l.index), out var had) ? had : 0f);
                    }
                }
                foreach (var v in sum) Shape(v.Key.Item1, v.Key.Item2, v.Value);
            }
            // As pálpebras acompanham o olho, em quem as tem assim.
            var lids = _eyeSet.eyelidsSkinnedMesh;
            if ((card == null || !_facedEyes) && _eyeSet.eyelidType == VRCAvatarDescriptor.EyelidType.Blendshapes && _eyeSet.eyeGazeMode == VRCAvatarDescriptor.CustomEyeLookSettings.EyeGazeMode.BoneRotation && lids != null && lids.sharedMesh != null)
                foreach (var (i, v) in new[] { (1, look.y), (2, -look.y) }) {
                    if (v <= 0f || _eyeSet.eyelidsBlendshapes == null || _eyeSet.eyelidsBlendshapes.Length <= i) continue;
                    var at = _eyeSet.eyelidsBlendshapes[i];
                    if (at >= 0 && at < lids.sharedMesh.blendShapeCount) Shape(lids, at, Mathf.Max(lids.GetBlendShapeWeight(at), v * 100f));
                }
            foreach (var h in s.shapes) {
                if (!(Find(h.piece)?.renderer is SkinnedMeshRenderer mesh) || mesh.sharedMesh == null) continue;
                var at = mesh.sharedMesh.GetBlendShapeIndex(h.name);
                if (at >= 0) Shape(mesh, at, h.value * 100f);
            }
        }

        private static readonly int[] Sides = FaceKeys.Find("EyeLook");

        private void Shape(SkinnedMeshRenderer mesh, int index, float value) {
            if (!_under.ContainsKey((mesh, index))) _under[(mesh, index)] = mesh.GetBlendShapeWeight(index);
            mesh.SetBlendShapeWeight(index, value);
        }

        /// <summary>O valor que a forma tem na cena, de 0 a 1.</summary>
        public float Natural(SkinnedMeshRenderer mesh, int index) => (_under.TryGetValue((mesh, index), out var v) ? v : mesh.GetBlendShapeWeight(index)) / 100f;

        public Piece Find(string id) => pieces.Find(p => p.id == id);

        // Pose -----------------------------------------------------------------------------

        /// <summary>Todas as do Estúdio: as comuns, as de guarda-chuva, flor e cadeira, e as de selo.</summary>
        public static readonly (string name, PoseRecipe[] poses)[] Shelves = PoseBook.Shelves.Select(s => (s.name, s.poses)).Append(("Com selo", PoseBook.SealPoses.ToArray())).ToArray();
        public static readonly PoseRecipe[] Poses = Shelves.SelectMany(s => s.poses).ToArray();
        private static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };

        /// <summary>Põe o corpo na pose e no lugar dele. Null: como está na cena.</summary>
        /// <param name="asked">A mão que o usuário pediu, a esquerda e a direita. -1: a da pose.</param>
        public void Strike(PoseRecipe recipe, float moment, bool flip, PoseTwist twist, SealLook seal, Vector2Int asked, Vector3 at, float turn) {
            // A pose é calculada no meio do estúdio, e só depois o corpo vai para o lugar.
            Body.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            (_recipe, _flip, Track) = (null, flip, null);
            if (Human) {
                foreach (var (bone, p, q) in _rest) bone.SetLocalPositionAndRotation(p, q);
                if (recipe != null) Pose(recipe, moment, twist, seal, asked);
            }
            Body.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
        }

        private void Pose(PoseRecipe recipe, float moment, PoseTwist twist, SealLook seal, Vector2Int asked) {
            _recipe = recipe;
            HumanPose pose;
            if (recipe.seal) _sculptor.Use(seal);
            _sculptor.Twist = twist;
            try {
                pose = _sculptor.Strike(recipe, recipe.moves ? moment : 0.25f, _flip);
                Track = recipe.seal ? _sculptor.Track : null;
            } finally {
                _sculptor.Twist = null;
                if (recipe.seal) _sculptor.Use(null);
            }
            for (var side = 0; side < 2; side++) {
                var left = side == 0;
                // No espelho, a mão que fazia o gesto é a outra.
                var first = left != _flip;
                var name = first ? recipe.left : recipe.right;
                var free = asked[side] < 0;
                var hand = !free ? HandShape.All[asked[side]]
                    : name == PoseBook.SealHand ? _sculptor.Grip(first ? -1 : 1, seal.Size(_sculptor.Eye).z).shape
                    : HandShape.All[Mathf.Max(0, HandShape.Find(twist?.Fingers(first ? 0 : 1) ?? name))];
                // Só a mão aberta varia: o gesto de paz tem de continuar sendo paz.
                var soft = twist != null && free && (hand.name == "Reta" || hand.name == "Aberta") ? twist.Close(first ? 0 : 1) : 1f;
                for (var f = 0; f < 5; f++) {
                    var finger = (left ? "Left " : "Right ") + Fingers[f];
                    for (var k = 0; k < 3; k++) pose.muscles[Muscle($"{finger} {k + 1} Stretched")] = Mathf.Lerp(HandShape.Relaxed.Curl(f, k), hand.Curl(f, k), soft);
                    pose.muscles[Muscle(finger + " Spread")] = Mathf.Lerp(HandShape.Relaxed.spread[f], hand.spread[f], soft);
                }
            }
            _poser.SetHumanPose(ref pose);
            // Olhos e queixo não são da pose: zerados, a boca abriria.
            foreach (var (bone, at, turn) in _rest)
                if (bone == BoneOf(Bone.LeftEye) || bone == BoneOf(Bone.RightEye) || bone == BoneOf(Bone.Jaw)) bone.SetLocalPositionAndRotation(at, turn);
        }

        // O que ela segura -----------------------------------------------------------------

        public SealProp.Holder Hold => new SealProp.Holder {
            body = Body, track = Track, moment = 0f, left = BoneOf(Bone.LeftHand), right = BoneOf(Bone.RightHand), restLeft = _sculptor.RestOf(0), restRight = _sculptor.RestOf(1)
        };

        /// <summary>Guarda-chuva, flor ou cadeira, se a pose usa.</summary>
        public void Carry(int color, PoseTwist twist) {
            if (_recipe == null || _recipe.item == PoseItem.None) { _item?.Dispose(); _item = null; return; }
            _item ??= new PoseProp(_holder);
            _item.Dress(_recipe.item, _sculptor.Eye, PoseProp.TallOf(_sculptor, _recipe, twist), color, new Vector2(_sculptor.Thigh * 2.3f, _sculptor.Leg * 0.62f));
            _item.Follow(Body, _recipe, _flip, _animator, true);
        }

        public void Drop() { _item?.Dispose(); _item = null; }

        /// <summary>O selo é o mesmo das outras do grupo.</summary>
        public bool Shares => _recipe != null && _recipe.shares;

        /// <param name="with">As outras que seguram o mesmo selo. Null: esta não tem selo seu.</param>
        public void Bear(SealLook look, List<SealProp.Holder> with, SealPainter painter) {
            if (with == null) { _seal?.Dispose(); _seal = null; return; }
            _seal ??= new SealProp(_holder);
            _seal.Dress(look, Track, painter);
            _seal.Follow(Hold, with);
        }

        private static int Muscle(string name) => Array.IndexOf(HumanTrait.MuscleName, name);

        public void Where(out Vector3 at, out Quaternion turn) {
            var head = BoneOf(Bone.Head);
            turn = head != null ? head.rotation * Quaternion.Inverse(_headRest) : Body.rotation;
            at = head != null ? head.position + turn * _eyes : Body.position + Vector3.up * _eye;
        }

        /// <summary>A cabeça vira um pouco para o alvo e os olhos ficam com o que falta, como no Estúdio.</summary>
        /// <returns>Para onde os olhos foram, de -1 a 1.</returns>
        public Vector2 Look(Vector3 goal, float follow, float eyes) {
            if (!Human) return Vector2.zero;
            Where(out var at, out var turn);
            var to = Angles(turn, goal - at);
            // Atrás dele não há o que olhar.
            var seen = Mathf.InverseLerp(130f, 95f, Mathf.Abs(to.x));
            if (seen <= 0f) return Vector2.zero;
            if (follow > 0f) {
                var part = new Vector2(Mathf.Clamp(to.x, -55f, 55f), Mathf.Clamp(to.y, -32f, 32f)) * (follow * seen);
                var by = turn * Quaternion.Euler(-part.y, part.x, 0f) * Quaternion.Inverse(turn);
                var neck = BoneOf(Bone.Neck);
                if (neck != null) neck.rotation = Quaternion.Slerp(Quaternion.identity, by, 0.4f) * neck.rotation;
                var head = BoneOf(Bone.Head);
                head.rotation = Quaternion.Slerp(Quaternion.identity, by, neck != null ? 0.6f : 1f) * head.rotation;
                Where(out _, out turn);
                to = Angles(turn, goal - at);
            }
            return EyeSimulator.Toward(_eyeSet, _eyeBones, to.x, to.y, new Vector2(32f, 24f)) * (seen * eyes);
        }

        /// <summary>Com expressão, os olhos de quem tem Face Tracking são formas; nos outros, ossos.</summary>
        public void Glance(Vector2 look, bool faced) {
            if (_eyeBones && !(faced && _facedEyes)) EyeSimulator.Turn(_eyeSet, look);
        }

        private static Vector2 Angles(Quaternion turn, Vector3 to) {
            to = Quaternion.Inverse(turn) * to;
            return new Vector2(Mathf.Atan2(to.x, to.z), Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude)) * Mathf.Rad2Deg;
        }

        // Peças ----------------------------------------------------------------------------

        public void Wear(StillShot s) {
            foreach (var p in pieces) p.renderer.enabled = p.shown ? !s.off.Contains(p.id) : s.on.Contains(p.id);
            // Só refaz os materiais quando a troca muda.
            var now = JsonUtility.ToJson(new Worn { swaps = s.swaps });
            if (now == _worn) return;
            _worn = now;
            foreach (var p in pieces) p.renderer.sharedMaterials = p.materials;
            foreach (var m in _made) Object.DestroyImmediate(m);
            _made.Clear();
            foreach (var w in s.swaps) {
                var p = Find(w.piece);
                if (p == null || w.slot >= p.materials.Length || w.material == null && w.texture == null) continue;
                var all = p.renderer.sharedMaterials;
                var from = w.material != null ? w.material : p.materials[w.slot];
                if (from == null) continue;
                if (w.texture != null) {
                    // Um material novo, só da foto: o seu arquivo não muda.
                    from = new Material(from) { hideFlags = HideFlags.HideAndDontSave };
                    _made.Add(from);
                    from.mainTexture = w.texture;
                }
                all[w.slot] = from;
                p.renderer.sharedMaterials = all;
            }
        }

        [Serializable]
        private sealed class Worn { public List<StillShot.Swap> swaps; }

        /// <summary>Este material tem uma textura principal que dá para trocar.</summary>
        public static bool Paints(Material m) => m != null && (m.HasProperty("_MainTex") || Enumerable.Range(0, m.shader.GetPropertyCount()).Any(i => (m.shader.GetPropertyFlags(i) & ShaderPropertyFlags.MainTexture) != 0));

        // Enquadrar ------------------------------------------------------------------------

        private readonly List<Vector3> _corners = new List<Vector3>();

        /// <summary>O que o enquadramento pede desta pessoa: o meio, o mais baixo, o mais alto e quanto ela ocupa para cada lado. As mesmas contas da câmera do Estúdio.</summary>
        public void Extent(PhotoFrame frame, float orbit, out Vector3 middle, out float low, out float top, out float side) {
            Where(out var face, out var turned);
            var head = BoneOf(Bone.Head) != null ? BoneOf(Bone.Head).position : face;
            var around = Quaternion.Euler(0f, orbit, 0f);
            var at = Body.position;
            var above = _top?.Above(_eye) ?? _eye * 0.2f;
            top = head.y + above;
            if (frame == PhotoFrame.Body) {
                var back = Quaternion.Inverse(around);
                // Deitada, a cabeça e o que há em cima dela ocupam o lado, e não o alto.
                var crown = back * (head + turned * Vector3.up * above - at);
                Vector3 min = new Vector3(crown.x, float.MaxValue, crown.z), max = new Vector3(crown.x, float.MinValue, crown.z);
                foreach (var (bone, t) in _bones) {
                    if (bone >= Bone.LeftEye && bone <= Bone.Jaw) continue;
                    var p = back * (t.position - at);
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                // Sem ossos de gente não há corpo para medir.
                if (min.y > max.y) min = max = Vector3.zero;
                low = Mathf.Min(at.y + min.y - _eye * 0.05f, at.y);
                top = Mathf.Max(top, at.y + max.y + _eye * 0.05f);
                side = Mathf.Max(max.x - min.x, max.z - min.z) * 0.5f + _eye * 0.08f;
                middle = at + around * ((min + max) * 0.5f);
            } else {
                low = face.y - _eye * (frame == PhotoFrame.Face ? 0.14f : 0.5f);
                side = 0f;
                middle = Vector3.Lerp(head, face, 0.4f);
            }
            if (frame != PhotoFrame.Face) {
                // O que ela segura também precisa caber.
                _corners.Clear();
                _seal?.Corners(_corners);
                _item?.Corners(_corners);
                if (_corners.Count > 0) {
                    var across = around * Vector3.right;
                    float left = -side, right = side;
                    foreach (var p in _corners) {
                        if ((_seal == null || _seal.Legs <= 0f) && p.y - _eye * 0.04f < low) low = p.y - _eye * 0.04f;
                        top = Mathf.Max(top, p.y + _eye * 0.05f);
                        var x = Vector3.Dot(p - middle, across);
                        left = Mathf.Min(left, x - _eye * 0.05f);
                        right = Mathf.Max(right, x + _eye * 0.05f);
                    }
                    // Em busto a pessoa também precisa de lugar ao lado do selo.
                    if (frame != PhotoFrame.Body) { left = Mathf.Min(left, -_eye * 0.24f); right = Mathf.Max(right, _eye * 0.24f); }
                    middle += across * ((left + right) * 0.5f);
                    side = (right - left) * 0.5f;
                }
            }
            middle.y = (low + top) * 0.5f;
        }

        public void Dispose() {
            _seal?.Dispose();
            _item?.Dispose();
            _sculptor?.Dispose();
            _poser?.Dispose();
            foreach (var m in _made) Object.DestroyImmediate(m);
            _made.Clear();
            if (_body != null) Object.DestroyImmediate(_body);
        }
    }
}
