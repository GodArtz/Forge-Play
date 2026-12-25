using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Fotos impressas, soltas no ar por um tempo. Somem com o teste e nunca entram na cena salva.</summary>
    internal sealed class PhotoPrints : IDisposable {
        private const float Life = 120f, Leave = 0.4f;
        private const int Most = 6;

        private sealed class Paper {
            public GameObject go;
            public Texture2D image;
            public Material front;
            public float age, width;
        }

        private readonly List<Paper> _papers = new List<Paper>();
        private readonly Material _back;
        private readonly Action _changed;

        public GameObject Root { get; }

        public PhotoPrints(Transform parent, Action changed) {
            Root = new GameObject("Impressões");
            Root.transform.SetParent(parent, false);
            _back = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.82f, 0.82f, 0.8f) };
            _changed = changed;
        }

        public void Add(byte[] rgb, int w, int h, Vector3 at, Quaternion turn, float width) {
            while (_papers.Count >= Most) Remove(0);
            var p = new Paper { width = width, go = new GameObject("Impressão"), image = new Texture2D(w, h, TextureFormat.RGB24, true) { anisoLevel = 8, wrapMode = TextureWrapMode.Clamp } };
            p.image.SetPixelData(rgb, 0);
            p.image.Apply(true, true);
            p.front = new Material(Shader.Find("Unlit/Texture")) { mainTexture = p.image };
            p.go.transform.SetParent(Root.transform, false);
            p.go.transform.SetPositionAndRotation(at, turn);
            Side(p, p.front, Quaternion.identity, h / (float)w);
            Side(p, _back, Quaternion.Euler(0f, 180f, 0f), h / (float)w);
            _papers.Add(p);
            p.go.transform.localScale = Vector3.zero;
            _changed();
        }

        private static void Side(Paper p, Material m, Quaternion turn, float tall) {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(p.go.transform, false);
            quad.transform.localRotation = turn;
            quad.transform.localScale = new Vector3(1f, tall, 1f);
            quad.GetComponent<Renderer>().sharedMaterial = m;
        }

        public void Tick(float dt) {
            for (var i = _papers.Count - 1; i >= 0; i--) {
                var p = _papers[i];
                p.age += dt;
                if (p.age > Life) { Remove(i); continue; }
                p.go.transform.localScale = Vector3.one * (p.width * Mathf.SmoothStep(0f, 1f, Mathf.Min(p.age, Life - p.age) / Leave));
            }
        }

        private void Remove(int i) {
            var p = _papers[i];
            _papers.RemoveAt(i);
            // Destroy só age no fim do quadro, e a lista de itens é refeita já.
            p.go.transform.SetParent(null);
            Object.Destroy(p.go);
            Object.Destroy(p.image);
            Object.Destroy(p.front);
            _changed();
        }

        public void Dispose() {
            foreach (var p in _papers) {
                if (p.go != null) Object.Destroy(p.go);
                Object.Destroy(p.image);
                Object.Destroy(p.front);
            }
            _papers.Clear();
            Object.Destroy(_back);
            if (Root != null) Object.Destroy(Root);
        }
    }
}
