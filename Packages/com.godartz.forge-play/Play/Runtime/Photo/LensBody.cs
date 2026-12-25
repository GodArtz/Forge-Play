using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>A câmera de fotos vista de fora, e a linha do percurso. Nunca aparecem na foto.</summary>
    internal sealed class LensBody : IDisposable {
        private static readonly Color Green = new Color32(0x14, 0xCF, 0x94, 0xFF), Blue = new Color(0.45f, 0.8f, 1f, 0.3f), Red = new Color32(0xE5, 0x39, 0x35, 0xFF);
        private readonly GameObject _root, _solid, _path;
        private readonly Material _ghost, _glow, _body, _glass;
        private readonly Renderer _box, _barrel;
        private readonly LineRenderer _line;
        private readonly List<Transform> _marks = new List<Transform>();
        private readonly int _layer;

        public LensBody(Transform parent, int layer) {
            _layer = layer;
            _ghost = new Material(Shader.Find("Sprites/Default")) { color = Blue };
            _glow = new Material(Shader.Find("Sprites/Default")) { color = Green };
            _body = new Material(Shader.Find("Standard")) { color = new Color(0.12f, 0.12f, 0.14f) };
            _glass = new Material(Shader.Find("Standard")) { color = new Color(0.05f, 0.3f, 0.25f) };
            _glass.SetFloat("_Glossiness", 0.9f);
            _root = Node("Lente", parent);
            _solid = Node("Corpo", _root.transform);
            _box = Part(_solid.transform, "Cube.fbx", new Vector3(0f, 0f, -0.4f), new Vector3(1.7f, 1f, 0.5f), Quaternion.identity);
            _barrel = Part(_solid.transform, "Cylinder.fbx", Vector3.zero, new Vector3(0.75f, 0.2f, 0.75f), Quaternion.Euler(90f, 0f, 0f));
            Part(_root.transform, "Sphere.fbx", new Vector3(0.6f, 0.65f, -0.4f), Vector3.one * 0.22f, Quaternion.identity);
            _path = Node("Percurso", parent);
            _line = _path.AddComponent<LineRenderer>();
            _line.sharedMaterial = _glow;
            _line.shadowCastingMode = ShadowCastingMode.Off;
            Hide();
        }

        private GameObject Node(string name, Transform parent) {
            var go = new GameObject(name) { layer = _layer };
            go.transform.SetParent(parent, false);
            return go;
        }

        // Sem colisor: a câmera não pode empurrar o avatar nem tapar o foco.
        private Renderer Part(Transform parent, string mesh, Vector3 at, Vector3 size, Quaternion turn) {
            var go = Node("Peça", parent);
            go.transform.localPosition = at;
            go.transform.localRotation = turn;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(mesh);
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.sharedMaterial = _glow;
            return r;
        }

        public void Place(Vector3 at, Quaternion turn, float size, PhotoLens look, bool counting) {
            _root.SetActive(look != PhotoLens.Off);
            if (look == PhotoLens.Off) return;
            _root.transform.SetPositionAndRotation(at, turn);
            _root.transform.localScale = Vector3.one * size;
            _box.sharedMaterial = look == PhotoLens.Solid ? _body : _ghost;
            _barrel.sharedMaterial = look == PhotoLens.Solid ? _glass : _ghost;
            _glow.color = counting && Mathf.Repeat(Time.time, 0.5f) < 0.25f ? Red : Green;
        }

        public void Path(PhotoDolly dolly, Vector3 at, Quaternion turn, float size) {
            var count = dolly?.Points.Count ?? 0;
            _path.SetActive(count > 0);
            if (count == 0) return;
            while (_marks.Count < count) _marks.Add(Part(_path.transform, "Sphere.fbx", Vector3.zero, Vector3.one, Quaternion.identity).transform);
            for (var i = 0; i < _marks.Count; i++) {
                _marks[i].gameObject.SetActive(i < count);
                if (i >= count) continue;
                _marks[i].position = at + turn * dolly.Points[i].position;
                _marks[i].localScale = Vector3.one * size * 2f;
            }
            const int steps = 16;
            _line.widthMultiplier = size * 0.5f;
            _line.positionCount = dolly.Segments * steps + 1;
            for (var i = 0; i < _line.positionCount; i++) _line.SetPosition(i, at + turn * dolly.Curve(i / (float)steps).position);
        }

        public void Hide() {
            _root.SetActive(false);
            _path.SetActive(false);
        }

        public void Dispose() {
            if (_root != null) Object.Destroy(_root);
            if (_path != null) Object.Destroy(_path);
            foreach (var m in new[] { _ghost, _glow, _body, _glass }) Object.Destroy(m);
        }
    }
}
