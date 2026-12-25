using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// As imagens dos botões do ambiente. Cada uma é uma foto de um boneco com aquele céu e aquelas luzes de verdade,
    /// tirada uma vez, longe do mapa, quando o painel aparece pela primeira vez.
    /// </summary>
    internal sealed class LabShots : IDisposable {
        internal const int Wide = 288, Tall = 180, Pause = 3;
        private static readonly Vector3 Away = new Vector3(0f, -900f, 0f);

        internal sealed class Shot {
            public Func<LabLook> look;
            public int sky = -1;
            public RenderTexture image;
        }

        private static readonly List<Shot> Waiting = new List<Shot>();
        private static readonly List<RenderTexture> Made = new List<RenderTexture>();
        private readonly GameObject _set;
        private readonly Camera _camera;
        private readonly Material _skin, _floor;

        /// <summary>O painel está à vista: as fotos que faltam podem ser tiradas.</summary>
        public static bool Wanted { get; set; }
        /// <summary>A tela está coberta pela passagem ao estúdio: todas as que faltam são tiradas agora, porque lá dentro não dá.</summary>
        public static bool Rush { get; set; }
        internal static int Left => Waiting.Count;
        public Vector3 Feet => Away;

        /// <summary>Pede uma imagem. Ela nasce escura e é preenchida depois.</summary>
        public static RenderTexture Ask(Func<LabLook> look, int sky = -1) {
            var t = new RenderTexture(Wide, Tall, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Imagem do ambiente", hideFlags = HideFlags.DontSave };
            var before = RenderTexture.active;
            RenderTexture.active = t;
            GL.Clear(false, true, WallPage.Back);
            RenderTexture.active = before;
            Made.Add(t);
            Waiting.Add(new Shot { look = look, sky = sky, image = t });
            return t;
        }

        public LabShots(Transform parent, Quaternion north) {
            _set = new GameObject("Fotos do ambiente");
            _set.transform.SetParent(parent, false);
            _set.transform.SetPositionAndRotation(Away, north);
            _skin = new Material(Shader.Find("Standard")) { color = new Color(0.78f, 0.77f, 0.76f) };
            _skin.SetFloat("_Glossiness", 0.35f);
            _floor = new Material(Shader.Find("Standard")) { color = new Color(0.3f, 0.3f, 0.32f) };
            _floor.SetFloat("_Glossiness", 0.1f);
            Part(PrimitiveType.Capsule, new Vector3(0f, 0.62f, 0f), new Vector3(0.62f, 0.62f, 0.4f), _skin);
            Part(PrimitiveType.Sphere, new Vector3(0f, 1.52f, 0f), new Vector3(0.5f, 0.56f, 0.52f), _skin);
            Part(PrimitiveType.Cylinder, new Vector3(0f, -0.05f, 0f), new Vector3(24f, 0.05f, 24f), _floor);
            _camera = new GameObject("Câmera").AddComponent<Camera>();
            _camera.transform.SetParent(_set.transform, false);
            _camera.fieldOfView = 44f;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 40f;
            _camera.enabled = false;
            _set.SetActive(false);
        }

        private void Part(PrimitiveType kind, Vector3 at, Vector3 size, Material paint) {
            var go = GameObject.CreatePrimitive(kind);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(_set.transform, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = paint;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>A próxima foto a tirar, ou null.</summary>
        public Shot Next() {
            if (Studio.Inside || Rest.Inside || Waiting.Count == 0 || !Rush && (!Wanted || Time.frameCount % Pause != 0)) return null;
            var s = Waiting[0];
            Waiting.RemoveAt(0);
            return s.image != null ? s : null;
        }

        /// <param name="look">A luz que está montada agora.</param>
        public void Render(Shot s, LabLook look) {
            _set.SetActive(true);
            // Só com o sol, a foto é tirada do lado que ele ilumina.
            var side = look.mode == LabMode.Sky && look.hour > 7.5f && look.hour < 17.5f && !look.key.on && !look.rim.on ? -1f : 1f;
            var at = new Vector3(0.75f, 1.1f, 2.9f * side);
            _camera.transform.localPosition = at;
            _camera.transform.localRotation = Quaternion.LookRotation(new Vector3(-0.2f, 1.18f, 0f) - at);
            // As bordas lisas custam oito vezes a memória da imagem: só a emprestada as tem.
            var smooth = RenderTexture.GetTemporary(Wide, Tall, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            _camera.targetTexture = smooth;
            _camera.Render();
            _camera.targetTexture = null;
            var before = RenderTexture.active;
            Graphics.Blit(smooth, s.image);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(smooth);
            _set.SetActive(false);
        }

        public void Dispose() {
            Object.Destroy(_set);
            Object.Destroy(_skin);
            Object.Destroy(_floor);
            Waiting.Clear();
            foreach (var t in Made) {
                if (t == null) continue;
                t.Release();
                Object.Destroy(t);
            }
            Made.Clear();
            Wanted = Rush = false;
        }
    }
}
