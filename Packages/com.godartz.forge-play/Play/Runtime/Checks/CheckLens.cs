using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>O que uma foto mostrou do boneco, ponto por ponto.</summary>
    internal sealed class CheckPhoto {
        public int width, height;
        public Color32[] pixels;
        /// <summary>Quanto de cada ponto é o boneco, de 0 a 1.</summary>
        public float[] cover;

        /// <summary>Parte da imagem ocupada.</summary>
        public float Filled { get { var n = 0f; foreach (var c in cover) n += c; return n / cover.Length; } }

        /// <summary>O retângulo ocupado, em pontos.</summary>
        public RectInt Box {
            get {
                int x0 = width, y0 = height, x1 = -1, y1 = -1;
                for (var i = 0; i < cover.Length; i++) {
                    if (cover[i] < 0.5f) continue;
                    int x = i % width, y = i / width;
                    if (x < x0) x0 = x;
                    if (x > x1) x1 = x;
                    if (y < y0) y0 = y;
                    if (y > y1) y1 = y;
                }
                return x1 < 0 ? new RectInt(0, 0, 0, 0) : new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            }
        }

        /// <summary>A cor média do boneco em luz de verdade, o brilho médio como o olho vê, o quanto ele varia e a parte que estourou.</summary>
        public (Color mean, float bright, float spread, float burnt) Read() {
            float r = 0f, g = 0f, b = 0f, sum = 0f, square = 0f, n = 0f, burnt = 0f;
            for (var i = 0; i < cover.Length; i++) {
                if (cover[i] < 0.95f) continue;
                var c = pixels[i];
                n++;
                r += Mathf.GammaToLinearSpace(c.r / 255f);
                g += Mathf.GammaToLinearSpace(c.g / 255f);
                b += Mathf.GammaToLinearSpace(c.b / 255f);
                var l = (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
                sum += l;
                square += l * l;
                if (l > 0.965f) burnt++;
            }
            if (n < 1f) return (Color.black, 0f, 0f, 0f);
            var mean = sum / n;
            return (new Color(r / n, g / n, b / n), mean, Mathf.Sqrt(Mathf.Max(0f, square / n - mean * mean)), burnt / n);
        }
    }

    /// <summary>A câmera do provador: só vê o boneco, e só trabalha quando um teste pede uma foto.</summary>
    internal sealed class CheckLens : IDisposable {
        private const float DarkBack = 0.14f, LightBack = 0.86f;
        private readonly LayerSwap _layer = new LayerSwap(LayerSwap.Unused(6));

        public Camera Camera { get; }

        public CheckLens(Transform parent) {
            Camera = new GameObject("Câmera do provador").AddComponent<Camera>();
            Camera.transform.SetParent(parent, false);
            Camera.enabled = false;
            Camera.useOcclusionCulling = false;
            Camera.allowHDR = false;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.cullingMask = _layer.Mask;
            Camera.nearClipPlane = 0.01f;
            Camera.farClipPlane = 60f;
        }

        public void Aim(Vector3 from, Vector3 to, float fov) {
            Camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            Camera.fieldOfView = fov;
        }

        private void Draw(RenderTexture into, float back) {
            Camera.backgroundColor = new Color(back, back, back);
            Camera.targetTexture = into;
            Camera.Render();
            Camera.targetTexture = null;
        }

        private static RenderTexture Borrow(int width, int height, int smooth) =>
            RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, smooth);

        private static Color32[] Read(RenderTexture from) {
            var flat = Borrow(from.width, from.height, 1);
            Graphics.Blit(from, flat);
            var before = RenderTexture.active;
            RenderTexture.active = flat;
            var t = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0f, 0f, from.width, from.height), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(flat);
            var px = t.GetPixels32();
            Object.DestroyImmediate(t);
            return px;
        }

        /// <summary>Só a imagem, sem medir nada.</summary>
        public void Take(GameObject doll, RenderTexture into) {
            _layer.Collect(doll);
            _layer.Move();
            try {
                var t = Borrow(into.width, into.height, 4);
                Draw(t, DarkBack);
                Graphics.Blit(t, into);
                RenderTexture.ReleaseTemporary(t);
            } finally { _layer.Restore(); }
        }

        /// <summary>Fotografa com dois fundos: o que não muda de um para o outro é o boneco.</summary>
        /// <param name="only">Só esta peça, no lugar do boneco inteiro.</param>
        /// <param name="show">Recebe a imagem inteira, se for pedida.</param>
        public CheckPhoto Measure(GameObject doll, int width, int height, RenderTexture show = null, Renderer only = null) {
            var was = 0;
            if (only == null) {
                _layer.Collect(doll);
                _layer.Move();
            } else {
                was = only.gameObject.layer;
                only.gameObject.layer = _layer.Layer;
            }
            var t = Borrow(width, height, only == null ? 4 : 1);
            try {
                Draw(t, DarkBack);
                if (show != null) Graphics.Blit(t, show);
                var dark = Read(t);
                Draw(t, LightBack);
                var light = Read(t);
                var cover = new float[dark.Length];
                const float whole = (LightBack - DarkBack) * 255f;
                for (var i = 0; i < cover.Length; i++) {
                    var c = 1f - Mathf.Clamp01((light[i].g - dark[i].g) / whole);
                    // O fundo vazio não dá zero exato, por causa do arredondamento das cores.
                    cover[i] = c < 0.03f ? 0f : c;
                }
                return new CheckPhoto { width = width, height = height, pixels = dark, cover = cover };
            } finally {
                RenderTexture.ReleaseTemporary(t);
                if (only == null) _layer.Restore(); else only.gameObject.layer = was;
            }
        }

        /// <summary>Um pedaço da foto, ampliado sem suavizar: é assim que ele chega à tela.</summary>
        public static void Crop(CheckPhoto photo, RectInt part, RenderTexture into) {
            var t = new Texture2D(photo.width, photo.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            t.SetPixels32(photo.pixels);
            t.Apply(false);
            Graphics.Blit(t, into, new Vector2(part.width / (float)photo.width, part.height / (float)photo.height), new Vector2(part.x / (float)photo.width, part.y / (float)photo.height));
            Object.DestroyImmediate(t);
        }

        public void Dispose() {
            _layer.Restore();
            if (Camera != null) Object.Destroy(Camera.gameObject);
        }
    }
}
