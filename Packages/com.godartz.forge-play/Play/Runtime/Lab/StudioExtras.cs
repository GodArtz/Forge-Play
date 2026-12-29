using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O que só algumas fotos prontas põem no estúdio: chuva, explosão de luz, mesa de interrogatório e telhado.
    /// Cada peça nasce na primeira vez em que é usada e fica desligada fora dela.
    /// </summary>
    internal sealed class StudioExtras : IDisposable {
        private const int Drops = 900, Rings = 150;
        private const float Wide = 4.6f, Tall = 3.2f;

        private readonly Transform _root;
        private readonly List<Object> _made = new List<Object>();
        private GameObject _rain, _burst, _table, _roof;
        internal GameObject Table => _table != null && _table.activeSelf ? _table : null;
        private Material _wet, _fire, _wall, _lamp;
        private Vector3 _size;

        /// <summary>Alto do guarda-chuva e raio dele, no mundo: ali embaixo não chove. Raio zero: não há nenhum.</summary>
        private static readonly Vector4[] Dry = new Vector4[2];
        private static readonly int[] DryId = { Shader.PropertyToID("_FsDry0"), Shader.PropertyToID("_FsDry1") };
        internal static void Shelter(int i, Vector4 at) {
            if (i > 1 || Dry[i] == at) return;
            Dry[i] = at;
            Shader.SetGlobalVector(DryId[i], at);
        }

        public StudioExtras(Transform parent) {
            _root = new GameObject("Efeitos de cena").transform;
            _root.SetParent(parent, false);
        }

        /// <param name="face">Para onde a foto olha: o que fica atrás de quem posa gira com ela.</param>
        public void Show(StudioLook s, bool on, Quaternion face) {
            bool rain = on && s.rain > 0.01f, burst = on && s.burst > 0.01f, table = on && s.extra == StudioExtra.Table, roof = on && s.extra == StudioExtra.Roof;
            if (rain || burst || table || roof) {
                var size = Studio.Measure?.Invoke() ?? new Vector3(1.4f, 0.4f, 0.62f);
                if (size != _size) {
                    _size = size;
                    _root.localScale = Vector3.one * size.x;
                    Drop(ref _table);
                }
            }
            if (rain && _rain == null) Pour();
            if (burst && _burst == null) {
                _fire = Mat("Burst");
                _burst = WallPage.Quad(_root, "Explosão de luz", Vector3.zero, Vector2.one, _fire).gameObject;
            }
            if (table && _table == null) Furnish();
            if (roof && _roof == null) Raise();
            foreach (var (go, want) in new[] { (_rain, rain), (_burst, burst), (_table, table), (_roof, roof) }) if (go != null && go.activeSelf != want) go.SetActive(want);
            if (rain) {
                _wet.SetFloat("_Amount", s.rain * (Lab.Quality == LabQuality.High ? 1f : Lab.Quality == LabQuality.Balanced ? 0.7f : 0.45f));
                _wet.color = Color.Lerp(Color.Lerp(s.c.Rgb, s.rim.on ? s.propTint.Rgb : s.b.Rgb, 0.4f), Color.white, 0.62f) * 0.75f;
            }
            if (burst) {
                _burst.transform.rotation = face * Quaternion.Euler(0f, 180f, 0f);
                _burst.transform.position = _root.position + face * new Vector3(0f, 0.72f, -1.9f) * _size.x;
                _burst.transform.localScale = new Vector3(6.4f, 5.6f, 1f);
                _fire.color = s.propTint.Rgb;
                _fire.SetFloat("_Power", s.burst);
            }
            if (roof) {
                _roof.transform.rotation = face;
                _wall.color = Color.Lerp(s.sceneTint.Rgb, new Color(0.3f, 0.3f, 0.34f), 0.6f);
            }
            if (table) _lamp.color = Color.HSVToRGB(s.propTint.h, s.propTint.s * 0.6f, 1f);
        }

        private Material Mat(string shader) {
            var m = new Material(Shader.Find("Hidden/GodArtz/Forge/" + shader)) { hideFlags = HideFlags.DontSave };
            _made.Add(Gone.Hold(m));
            return m;
        }

        private GameObject Add(Transform parent, string name, Mesh mesh, Material paint, bool shade = false) {
            _made.Add(Gone.Hold(mesh));
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = paint;
            r.shadowCastingMode = shade ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = shade;
            return go;
        }

        private static void Drop(ref GameObject go) {
            Gone.Drop(go);
            go = null;
        }

        private void Pour() {
            var dice = new Random(11);
            float Roll(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            var at = new List<Vector3>();
            var uv = new List<Vector2>();
            var more = new List<Vector4>();
            var faces = new List<int>();
            for (var i = 0; i < Drops + Rings; i++) {
                var ring = i >= Drops;
                var away = (ring ? 3f : Wide) * Mathf.Sqrt(Roll(0f, 1f));
                var around = Roll(0f, 6.2832f);
                var p = new Vector3(Mathf.Sin(around) * away, Roll(0f, 1f), Mathf.Cos(around) * away);
                var m = new Vector4(ring ? 1f : 0f, ring ? Roll(1.1f, 2.1f) : Roll(3.6f, 5.2f), Roll(0f, 1f), ring ? (i - Drops) / (float)Rings : i / (float)Drops);
                faces.AddRange(new[] { at.Count, at.Count + 1, at.Count + 2, at.Count, at.Count + 2, at.Count + 3 });
                foreach (var c in new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) }) { at.Add(p); uv.Add(c); more.Add(m); }
            }
            var mesh = new Mesh { name = "Chuva" };
            mesh.SetVertices(at);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, more);
            mesh.SetTriangles(faces, 0);
            mesh.bounds = new Bounds(Vector3.up * Tall * 0.5f, new Vector3(Wide * 2f, Tall, Wide * 2f));
            _wet = Mat("Rain");
            _wet.SetFloat("_Tall", Tall);
            _rain = Add(_root, "Chuva", mesh, _wet);
        }

        /// <summary>Mesa de metal e a luminária pendurada. A cadeira vem com quem senta.</summary>
        private void Furnish() {
            _table = new GameObject("Interrogatório");
            _table.transform.SetParent(_root, false);
            var heap = new StudioScenery.Heap();
            float top = _size.z / _size.x, half = 0.5f, deep = 0.23f, z = SceneAt.TableZ;
            heap.Box(new Vector3(0f, top - 0.026f, z), 0f, new Vector3(half * 2f, 0.026f, deep * 2f));
            heap.Box(new Vector3(0f, top - 0.06f, z), 0f, new Vector3(half * 1.84f, 0.034f, deep * 1.7f));
            foreach (var x in new[] { -1f, 1f }) foreach (var y in new[] { -1f, 1f }) heap.Box(new Vector3(x * half * 0.88f, 0f, z + y * deep * 0.78f), 0f, new Vector3(0.026f, top - 0.05f, 0.026f));
            var metal = Mat("Seal");
            metal.SetColor("_Color", new Color(0.36f, 0.38f, 0.41f));
            metal.SetColor("_Rim", new Color(0.36f, 0.38f, 0.41f));
            metal.SetFloat("_Lit", 0f);
            metal.SetFloat("_Smooth", 0.62f);
            Add(_table.transform, "Mesa", heap.Make("Mesa"), metal, true);
            const float high = 1.28f, side = 0.2f;
            var shade = new StudioScenery.Heap();
            shade.Lathe(new Vector3(side, high, z), Quaternion.identity, 28, 0f, new Vector2(0.19f, 0f), new Vector2(0.172f, 0.03f), new Vector2(0.06f, 0.1f), new Vector2(0.028f, 0.15f), new Vector2(0.005f, 0.152f));
            shade.Lathe(new Vector3(side, high + 0.15f, z), Quaternion.identity, 6, 0f, new Vector2(0.004f, 0f), new Vector2(0.004f, 2.6f));
            var dark = Mat("Scenery");
            dark.color = new Color(0.1f, 0.11f, 0.12f);
            Add(_table.transform, "Luminária", shade.Make("Luminária"), dark);
            var bulb = new StudioScenery.Heap();
            bulb.Lathe(new Vector3(side, high - 0.012f, z), Quaternion.identity, 20, 0f, new Vector2(0.002f, 0f), new Vector2(0.034f, 0.012f), new Vector2(0.044f, 0.036f), new Vector2(0.03f, 0.066f));
            _lamp = new Material(Shader.Find("Unlit/Color"));
            _made.Add(Gone.Hold(_lamp));
            Add(_table.transform, "Lâmpada", bulb.Make("Lâmpada"), _lamp);
        }

        /// <summary>Mureta, casa de máquinas, dutos e uma antena com luz: atrás dela só há o alto dos prédios.</summary>
        private void Raise() {
            _roof = new GameObject("Telhado");
            _roof.transform.SetParent(_root, false);
            var heap = new StudioScenery.Heap();
            const float back = -1.75f, wide = 4.4f;
            foreach (var (at, turn, size) in new[] {
                (new Vector3(0f, 0f, back), 0f, new Vector3(wide * 2f, 0.34f, 0.12f)), (new Vector3(0f, 0.34f, back), 0f, new Vector3(wide * 2f + 0.1f, 0.05f, 0.2f)),
                (new Vector3(-wide, 0f, 0f), 0f, new Vector3(0.12f, 0.34f, 3.5f)), (new Vector3(wide, 0f, 0f), 0f, new Vector3(0.12f, 0.34f, 3.5f)),
                (new Vector3(-1.75f, 0f, back + 0.42f), 8f, new Vector3(0.72f, 0.46f, 0.4f)), (new Vector3(-1.75f, 0.46f, back + 0.42f), 8f, new Vector3(0.6f, 0.035f, 0.3f)),
                (new Vector3(2.3f, 0f, back + 0.5f), -10f, new Vector3(1f, 0.92f, 0.7f)), (new Vector3(2.3f, 0.92f, back + 0.5f), -10f, new Vector3(1.12f, 0.045f, 0.82f))
            }) heap.Box(at, turn, size);
            foreach (var (x, tall, thick) in new[] { (-1.02f, 0.52f, 0.05f), (-0.86f, 0.4f, 0.035f), (1.35f, 0.62f, 0.04f) }) {
                heap.Lathe(new Vector3(x, 0f, back + 0.3f), Quaternion.identity, 14, 0f, new Vector2(thick, 0f), new Vector2(thick, tall), new Vector2(thick * 1.7f, tall + 0.005f), new Vector2(thick * 1.7f, tall + 0.05f), new Vector2(0.002f, tall + 0.09f));
            }
            var mast = new Vector3(2.55f, 0.95f, back + 0.45f);
            heap.Lathe(mast, Quaternion.identity, 8, 0f, new Vector2(0.018f, 0f), new Vector2(0.007f, 1.15f));
            foreach (var y in new[] { 0.55f, 0.75f, 0.92f }) heap.Box(mast + Vector3.up * y, 20f, new Vector3(0.42f - y * 0.2f, 0.012f, 0.012f));
            _wall = Mat("Scenery");
            _wall.SetFloat("_Haze", 0.02f);
            Add(_roof.transform, "Mureta", heap.Make("Telhado"), _wall);
            var red = new Material(Shader.Find("Unlit/Color")) { color = new Color(1f, 0.16f, 0.12f) };
            _made.Add(Gone.Hold(red));
            var tip = new StudioScenery.Heap();
            tip.Blob(mast + Vector3.up * 1.17f, Vector3.one * 0.024f, new Random(3), 0f);
            Add(_roof.transform, "Luz da antena", tip.Make("Luz"), red);
        }

        public void Dispose() {
            for (var i = 0; i < 2; i++) Shelter(i, Vector4.zero);
            foreach (var o in _made) Gone.Drop(o);
            _made.Clear();
        }
    }
}
