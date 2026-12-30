using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Onde o corpo passa por cima dos textos e molduras: uma imagem para o corpo inteiro e uma para cada parte pedida.
    /// Quem diz de que parte é cada ponto são os ossos que levam a malha: a mão encostada na cintura continua mão.
    /// </summary>
    internal sealed class BodyOver : IDisposable {
        /// <summary>O que passa por cima de uma peça. Zero: nada, a peça fica na frente de tudo.</summary>
        public const int Arms = 1, Head = 2, Legs = 4, Tail = 8, All = 16;
        private const CameraEvent When = CameraEvent.AfterEverything;
        private const int PartPass = 4, GrowPass = 5;
        private static readonly int Weights = Shader.PropertyToID("_FoWeights"), Each = Shader.PropertyToID("_FoEach"), Part = Shader.PropertyToID("_FoPart"), Want = Shader.PropertyToID("_FoWant"),
            First = Shader.PropertyToID("_FoFirst"), Keep = Shader.PropertyToID("_FoKeep");
        private static readonly string[] TailNames = { "tail", "cauda", "rabo", "尻尾", "しっぽ" };

        private readonly CommandBuffer _order = new CommandBuffer { name = "Forge corpo por cima" };
        private readonly Material _paint = new Material(Shader.Find("Hidden/GodArtz/Forge/Edge")) { hideFlags = HideFlags.HideAndDontSave };
        private readonly ComputeBuffer _none = new ComputeBuffer(1, 16);
        private readonly Dictionary<Renderer, (Mesh mesh, ComputeBuffer weights)> _known = new Dictionary<Renderer, (Mesh, ComputeBuffer)>();
        private readonly HashSet<Renderer> _done = new HashSet<Renderer>();
        private readonly List<Material> _slots = new List<Material>();
        private readonly Dictionary<Transform, Vector4> _bones = new Dictionary<Transform, Vector4>();
        private readonly Dictionary<int, RenderTexture> _raw = new Dictionary<int, RenderTexture>(), _masks = new Dictionary<int, RenderTexture>();
        private int _wide, _high;

        /// <summary>Quem aparece na foto, e o que essa pessoa segura.</summary>
        public struct Person { public GameObject body; public GameObject[] held; }

        /// <summary>A imagem desta escolha, ou null quando a foto não a mediu.</summary>
        public RenderTexture Of(int want) => _masks.TryGetValue(want, out var t) ? t : null;

        /// <summary>O que foi medido serve para uma foto deste tamanho com estas peças.</summary>
        public bool Fits(IEnumerable<int> wants, int wide, int high) {
            foreach (var w in wants) if (_wide != wide || _high != high || !_masks.ContainsKey(w)) return false;
            return true;
        }

        /// <summary>Antes de a câmera desenhar, já no lugar.</summary>
        /// <param name="front">O que fica na frente das pessoas, como a mesa: ali a peça aparece.</param>
        /// <param name="place">O cenário. Só o que é sólido cobre alguém, como o chão onde o pé afunda.</param>
        public void Begin(Camera camera, int wide, int high, IEnumerable<int> wants, IReadOnlyList<Person> people, GameObject front, GameObject place) {
            Clear(camera);
            Forget();
            (_wide, _high) = (wide, high);
            _order.Clear();
            var any = false;
            foreach (var want in wants) {
                if (want == 0 || _raw.ContainsKey(want)) continue;
                any = true;
                var to = _raw[want] = RenderTexture.GetTemporary(new RenderTextureDescriptor(wide, high, RenderTextureFormat.R8, 24) { msaaSamples = wide * high > 3840 * 2160 ? 4 : 8, sRGB = false });
                _order.SetRenderTarget(to);
                _order.ClearRenderTarget(true, true, Color.clear);
                _order.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
                _order.SetGlobalVector(Want, new Vector4(want & Arms, (want & Head) / 2, (want & Legs) / 4, (want & Tail) / 8));
                _done.Clear();
                _order.SetGlobalFloat(Keep, 0f);
                Add(front, camera.cullingMask, Vector4.zero, true);
                Add(place, camera.cullingMask, Vector4.zero, true, true);
                _order.SetGlobalFloat(Keep, 1f);
                foreach (var p in people) {
                    if (p.body == null) continue;
                    // Sem ossos de gente não há como separar a mão: vale o corpo todo.
                    var whole = want >= All || !Read(p.body, _bones);
                    Add(p.body, camera.cullingMask, Vector4.one, whole);
                    foreach (var g in p.held) Add(g, camera.cullingMask, whole ? Vector4.one : new Vector4(1f, 0f, 0f, 0f), true);
                }
            }
            if (any) camera.AddCommandBuffer(When, _order);
        }

        private void Add(GameObject g, int mask, Vector4 part, bool whole, bool solid = false) {
            if (g == null) return;
            foreach (var r in g.GetComponentsInChildren<Renderer>()) {
                if (!EdgeLine.Counts(r, mask) || !_done.Add(r)) continue;
                var weights = whole ? null : WeightsOf(r);
                _order.SetGlobalFloat(Each, weights != null ? 1f : 0f);
                _order.SetGlobalBuffer(Weights, weights ?? _none);
                _order.SetGlobalVector(Part, whole ? part : PartOf(r is SkinnedMeshRenderer s && s.rootBone != null ? s.rootBone : r.transform, _bones));
                var mesh = EdgeLine.MeshOf(r);
                EdgeLine.Fill(_order, _paint, r, _slots, PartPass, i => _order.SetGlobalInt(First, (int)mesh.GetSubMesh(i).baseVertex), solid);
            }
        }

        /// <summary>A câmera já desenhou: guarda as imagens até a próxima foto.</summary>
        /// <param name="edge">O contorno anda com o corpo: a linha também passa por cima.</param>
        public void Take(Camera camera, EdgeLine edge, PhotoFinish f, float cinema) {
            camera.RemoveCommandBuffer(When, _order);
            foreach (var kv in _raw) {
                if (!_masks.TryGetValue(kv.Key, out var to) || to.width != _wide || to.height != _high) {
                    if (to != null) { to.Release(); Gone.Drop(to); }
                    to = _masks[kv.Key] = new RenderTexture(_wide, _high, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear) { name = "Forge corpo por cima", hideFlags = HideFlags.HideAndDontSave };
                }
                if (f.line > 0 && edge.Ready) edge.Grow(kv.Value, to, _paint, GrowPass, f, cinema); else Graphics.Blit(kv.Value, to);
                RenderTexture.ReleaseTemporary(kv.Value);
            }
            // As escolhas que ninguém usa mais não ocupam memória.
            foreach (var old in new List<int>(_masks.Keys)) if (!_raw.ContainsKey(old)) { _masks[old].Release(); Gone.Drop(_masks[old]); _masks.Remove(old); }
            _raw.Clear();
        }

        /// <summary>A foto falhou no meio, ou vai começar outra.</summary>
        public void Clear(Camera camera) {
            if (camera != null) camera.RemoveCommandBuffer(When, _order);
            foreach (var t in _raw.Values) RenderTexture.ReleaseTemporary(t);
            _raw.Clear();
        }

        // De que parte é cada ponto --------------------------------------------------------

        /// <summary>Falso: não é humanoide.</summary>
        public static bool Read(GameObject body, Dictionary<Transform, Vector4> into) {
            into.Clear();
            var a = body.GetComponentInChildren<Animator>(true);
            if (a == null || a.avatar == null || !a.isHuman) return false;
            for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++) {
                var t = a.GetBoneTransform(b);
                if (t != null) into[t] = Of(b);
            }
            return into.Count > 0;
        }

        private static Vector4 Of(HumanBodyBones b) {
            if (b == HumanBodyBones.Head || b == HumanBodyBones.Jaw || b == HumanBodyBones.LeftEye || b == HumanBodyBones.RightEye) return new Vector4(0f, 1f, 0f, 0f);
            if (b >= HumanBodyBones.LeftThumbProximal && b <= HumanBodyBones.RightLittleDistal || b >= HumanBodyBones.LeftUpperArm && b <= HumanBodyBones.RightHand) return new Vector4(1f, 0f, 0f, 0f);
            if (b >= HumanBodyBones.LeftUpperLeg && b <= HumanBodyBones.RightFoot || b == HumanBodyBones.LeftToes || b == HumanBodyBones.RightToes) return new Vector4(0f, 0f, 1f, 0f);
            return Vector4.zero;
        }

        /// <summary>Cabelo e orelha são da cabeça, manga é do braço: vale o osso do corpo que está acima.</summary>
        public static Vector4 PartOf(Transform t, Dictionary<Transform, Vector4> bones) {
            var tail = false;
            for (; t != null; t = t.parent) {
                if (bones.TryGetValue(t, out var part)) return tail && part == Vector4.zero ? new Vector4(0f, 0f, 0f, 1f) : part;
                tail |= IsTail(t.name);
            }
            return Vector4.zero;
        }

        private static bool IsTail(string name) {
            foreach (var n in TailNames) if (name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0) return !name.Contains("onytail") && !name.Contains("wintail") && !name.Contains("ontail");
            return false;
        }

        /// <summary>Este avatar tem cauda para passar na frente.</summary>
        public static bool HasTail(GameObject body) {
            var bones = new Dictionary<Transform, Vector4>();
            if (!Read(body, bones)) return false;
            foreach (var s in body.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (var b in s.bones) if (b != null && !bones.ContainsKey(b) && IsTail(b.name) && PartOf(b, bones).w > 0f) return true;
            return false;
        }

        private ComputeBuffer WeightsOf(Renderer r) {
            if (!(r is SkinnedMeshRenderer s) || s.sharedMesh == null || !s.sharedMesh.isReadable) return null;
            var mesh = s.sharedMesh;
            if (_known.TryGetValue(r, out var had)) {
                if (had.mesh == mesh) return had.weights;
                had.weights?.Release();
            }
            ComputeBuffer made = null;
            var bones = s.bones;
            var parts = new Vector4[bones.Length];
            for (var i = 0; i < bones.Length; i++) parts[i] = bones[i] == null ? Vector4.zero : PartOf(bones[i], _bones);
            using (var counts = mesh.GetBonesPerVertex())
            using (var weights = mesh.GetAllBoneWeights())
                if (counts.Length == mesh.vertexCount && counts.Length > 0) {
                    var all = new Vector4[counts.Length];
                    for (int v = 0, at = 0; v < all.Length; v++) for (var k = 0; k < counts[v]; k++, at++) if (weights[at].boneIndex < parts.Length) all[v] += parts[weights[at].boneIndex] * weights[at].weight;
                    made = new ComputeBuffer(all.Length, 16);
                    made.SetData(all);
                }
            _known[r] = (mesh, made);
            return made;
        }

        /// <summary>Solta o que era de roupas e clones que já saíram.</summary>
        private void Forget() {
            List<Renderer> gone = null;
            foreach (var k in _known) if (k.Key == null) (gone ??= new List<Renderer>()).Add(k.Key);
            if (gone != null) foreach (var r in gone) { _known[r].weights?.Release(); _known.Remove(r); }
        }

        public void Dispose() {
            Clear(null);
            foreach (var k in _known.Values) k.weights?.Release();
            _known.Clear();
            foreach (var t in _masks.Values) { t.Release(); Gone.Drop(t); }
            _masks.Clear();
            _none.Release();
            _order.Release();
            Gone.Drop(_paint);
        }
    }
}
