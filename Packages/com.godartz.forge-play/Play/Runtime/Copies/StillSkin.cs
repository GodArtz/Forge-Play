using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Uma cópia parada como malha comum. Refazer a pele de um avatar a cada desenho é o que mais pesa nela;
    /// parada, a pele é feita uma vez e só desenhada. Os renderers dela continuam lá, sem desenhar, com tudo o que tinham.
    /// </summary>
    internal sealed class StillSkin : IDisposable {
        /// <summary>Pontos por quadro, somando todas as cópias, para elas pararem sem dar tranco.</summary>
        private const int Step = 6000;
        private static int _busy = -1;

        private sealed class Piece {
            public SkinnedMeshRenderer from;
            public GameObject still;
            public MeshRenderer paint;
            public Mesh mesh;
            /// <summary>Entrou numa peça junta.</summary>
            public bool plain;
            /// <summary>O que a animação pintou em cada material, para comparar uma peça com a outra.</summary>
            public readonly List<string> marks = new List<string>();
        }

        // As peças de mesmo material viram uma só: cada luz do estúdio desenha de novo cada peça.
        private sealed class Join {
            public Material paint;
            public Renderer like;
            public int slot;
            public string kind;
            public readonly List<CombineInstance> parts = new List<CombineInstance>();
        }

        // Guardadas de um repouso para o outro: quem já conhece as peças da cópia não encontra uma que sumiu.
        private sealed class Whole {
            public GameObject go;
            public MeshRenderer paint;
            public Mesh mesh;
        }

        private readonly List<Whole> _wholes = new List<Whole>();

        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly List<Material> _slots = new List<Material>();
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly List<Join> _joins = new List<Join>();
        private readonly List<VertexAttributeDescriptor> _layout = new List<VertexAttributeDescriptor>();
        private readonly List<Color32> _white = new List<Color32>();
        private readonly Transform _root;
        private int _done, _joined = -1;

        public StillSkin(GameObject avatar) {
            _root = avatar.transform;
            foreach (var r in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.sharedMesh != null && !r.TryGetComponent<Cloth>(out _)) _pieces.Add(new Piece { from = r });
            foreach (var p in _pieces) {
                p.still = new GameObject("[GodArtz Forge Parada]");
                p.still.SetActive(false);
                p.still.transform.SetParent(p.from.transform, false);
                p.mesh = new Mesh { name = "Forge parada" };
                p.still.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                p.paint = p.still.AddComponent<MeshRenderer>();
            }
        }

        /// <summary>Chamado a cada quadro em que ela está parada, depois de tudo ter ido para o lugar.</summary>
        public void Hold() {
            if (_joined == int.MaxValue || _busy == Time.frameCount) return;
            _busy = Time.frameCount;
            if (_done >= _pieces.Count) {
                Gather();
                return;
            }
            for (var n = 0; n < Step && _done < _pieces.Count; _done++) {
                var p = _pieces[_done];
                if (p.from == null || !p.from.enabled || !p.from.gameObject.activeInHierarchy) continue;
                n += p.from.sharedMesh.vertexCount;
                p.from.BakeMesh(p.mesh, true);
                p.mesh.RecalculateBounds();
                Dress(p.from, p.paint);
                p.marks.Clear();
                for (var i = 0; i < _slots.Count; i++) p.marks.Add(_slots[i] != null && Painted(p.paint, i) ? Mark(_slots[i].shader) : "");
                p.still.layer = p.from.gameObject.layer;
                p.still.SetActive(true);
                p.from.forceRenderingOff = true;
            }
        }

        /// <summary>Um grupo por quadro. As peças só dão lugar às juntas quando todas estão prontas.</summary>
        private void Gather() {
            if (_joined < 0) {
                Sort();
                _joined = 0;
                return;
            }
            if (_joined < _joins.Count) {
                var j = _joins[_joined++];
                if (_joined > _wholes.Count) _wholes.Add(New());
                var w = _wholes[_joined - 1];
                w.mesh.Clear();
                w.mesh.indexFormat = IndexFormat.UInt32;
                w.mesh.CombineMeshes(j.parts.ToArray(), true, true, false);
                w.go.layer = j.like.gameObject.layer;
                Copy(j.like, w.paint);
                w.paint.sharedMaterial = j.paint;
                w.paint.SetPropertyBlock(Painted(j.like, j.slot) ? _block : null);
                return;
            }
            for (var i = 0; i < _joins.Count; i++) _wholes[i].go.SetActive(true);
            _joins.Clear();
            // Pronta: daqui em diante ela não custa mais nada.
            _joined = int.MaxValue;
            foreach (var p in _pieces) {
                if (!p.plain) continue;
                p.still.SetActive(false);
                p.mesh.Clear();
            }
            FixedCopies.Touch();
        }

        private Whole New() {
            var w = new Whole { go = new GameObject("[GodArtz Forge Junta]"), mesh = new Mesh { name = "Forge parada junta" } };
            w.go.SetActive(false);
            w.go.transform.SetParent(_root, false);
            w.go.AddComponent<MeshFilter>().sharedMesh = w.mesh;
            w.paint = w.go.AddComponent<MeshRenderer>();
            return w;
        }

        private void Sort() {
            var into = _root.worldToLocalMatrix;
            foreach (var p in _pieces) {
                p.plain = p.still.activeSelf;
                if (!p.plain) continue;
                var at = into * p.still.transform.localToWorldMatrix;
                p.paint.GetSharedMaterials(_slots);
                // Espelhada, ou com material a mais que partes, ela fica como está.
                if (at.determinant <= 0f || _slots.Count != p.mesh.subMeshCount || _slots.Exists(m => m == null || m.renderQueue > (int)RenderQueue.GeometryLast)) { p.plain = false; continue; }
                p.mesh.GetVertexAttributes(_layout);
                // Cor que falta vale branco e textura que falta vale zero, como na placa. O resto precisa ser igual para juntar.
                if (!p.mesh.HasVertexAttribute(VertexAttribute.Color)) {
                    _white.Clear();
                    for (var i = 0; i < p.mesh.vertexCount; i++) _white.Add(new Color32(255, 255, 255, 255));
                    p.mesh.SetColors(_white);
                }
                var kind = string.Join(",", _layout.FindAll(a => a.attribute != VertexAttribute.Color && (a.attribute < VertexAttribute.TexCoord0 || a.dimension > 2)).ConvertAll(a => (int)a.attribute + "x" + a.dimension)) + "|" + p.still.layer + p.paint.shadowCastingMode + p.paint.receiveShadows + p.paint.lightProbeUsage + p.paint.reflectionProbeUsage + (p.paint.probeAnchor != null ? p.paint.probeAnchor.GetInstanceID() : 0);
                for (var i = 0; i < _slots.Count; i++) {
                    var paint = _slots[i];
                    var same = kind + p.marks[i];
                    var j = _joins.Find(x => x.paint == paint && x.kind == same);
                    if (j == null) _joins.Add(j = new Join { paint = paint, like = p.paint, slot = i, kind = same });
                    j.parts.Add(new CombineInstance { mesh = p.mesh, subMeshIndex = i, transform = at });
                }
            }
        }

        private void Part() {
            _joined = -1;
            foreach (var w in _wholes) if (w.go != null) w.go.SetActive(false);
            _joins.Clear();
        }

        private static void Copy(Renderer from, Renderer to) {
            to.shadowCastingMode = from.shadowCastingMode;
            to.receiveShadows = from.receiveShadows;
            to.lightProbeUsage = from.lightProbeUsage;
            to.reflectionProbeUsage = from.reflectionProbeUsage;
            to.probeAnchor = from.probeAnchor;
        }

        /// <summary>O que vale para um material: o que foi pintado só nele ou, sem isso, na peça inteira. Fica em _block.</summary>
        private bool Painted(Renderer r, int slot) {
            r.GetPropertyBlock(_block, slot);
            if (_block.isEmpty) r.GetPropertyBlock(_block);
            return !_block.isEmpty;
        }

        /// <summary>Os valores de _block por extenso. A lista de nomes de cada shader é lida uma vez.</summary>
        private string Mark(Shader shader) {
            if (!Known.TryGetValue(shader, out var names)) {
                var all = new List<(int, ShaderPropertyType)>();
                for (var i = 0; i < shader.GetPropertyCount(); i++) {
                    var type = shader.GetPropertyType(i);
                    all.Add((shader.GetPropertyNameId(i), type));
                    if (type == ShaderPropertyType.Texture) all.Add((Shader.PropertyToID(shader.GetPropertyName(i) + "_ST"), ShaderPropertyType.Vector));
                }
                Known[shader] = names = all.ToArray();
            }
            _text.Clear();
            foreach (var (id, type) in names) {
                if (!_block.HasProperty(id)) continue;
                _text.Append('|').Append(id).Append(':');
                if (type == ShaderPropertyType.Texture) { var t = _block.GetTexture(id); _text.Append(t != null ? t.GetInstanceID() : 0); }
                else if (type == ShaderPropertyType.Color || type == ShaderPropertyType.Vector) _text.Append(_block.GetVector(id).ToString("R"));
                else _text.Append(type == ShaderPropertyType.Int ? _block.GetInteger(id) : _block.GetFloat(id)).Append('/').Append(_block.GetFloat(id));
            }
            return _text.ToString();
        }

        private static readonly Dictionary<Shader, (int, ShaderPropertyType)[]> Known = new Dictionary<Shader, (int, ShaderPropertyType)[]>();
        private readonly System.Text.StringBuilder _text = new System.Text.StringBuilder();

        private void Dress(Renderer from, Renderer to) {
            from.GetSharedMaterials(_slots);
            to.sharedMaterials = _slots.ToArray();
            Copy(from, to);
            // As cores que a animação muda ficam aqui, e não no material.
            Paint(-1);
            for (var i = 0; i < _slots.Count; i++) Paint(i);

            void Paint(int slot) {
                if (slot < 0) from.GetPropertyBlock(_block); else from.GetPropertyBlock(_block, slot);
                var block = _block.isEmpty ? null : _block;
                if (slot < 0) to.SetPropertyBlock(block); else to.SetPropertyBlock(block, slot);
            }
        }

        /// <summary>Ela vai se mexer: volta a pele de verdade.</summary>
        public void Free() {
            if (_done == 0) return;
            _done = 0;
            Part();
            foreach (var p in _pieces) {
                p.plain = false;
                if (p.from != null) p.from.forceRenderingOff = false;
                if (p.still != null) p.still.SetActive(false);
            }
        }

        public void Dispose() {
            Free();
            foreach (var p in _pieces) {
                if (p.still != null) Object.Destroy(p.still);
                Object.Destroy(p.mesh);
            }
            foreach (var w in _wholes) {
                if (w.go != null) Object.Destroy(w.go);
                Object.Destroy(w.mesh);
            }
            _pieces.Clear();
            _wholes.Clear();
        }
    }
}
