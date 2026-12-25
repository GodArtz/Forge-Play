using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Um lugar fora do mapa, montado quando alguém entra e apagado inteiro quando sai.
    /// Aqui ficam as peças que todos usam, as oito luzes do shader e a luz que chega em quem está dentro.
    /// </summary>
    internal abstract class RestPlace : IDisposable {
        internal sealed class Toy {
            public Func<Bounds> box;
            public Func<string> hint;
            public Action use;
            /// <summary>Se não está em cena agora, não atende.</summary>
            public Func<bool> there;
        }

        protected static readonly Color Warm = new Color(1f, 0.78f, 0.55f), Ember = new Color(1f, 0.58f, 0.28f), Rose = new Color(1f, 0.2f, 0.14f), String = new Color(1f, 0.68f, 0.34f), Amber = new Color(1f, 0.66f, 0.38f);
        private static readonly int At = Shader.PropertyToID("_FaAt"), Ink = Shader.PropertyToID("_FaInk"), Sky = Shader.PropertyToID("_FrSky"), Fill = Shader.PropertyToID("_FrFill"),
            OpenAir = Shader.PropertyToID("_FaOpen"), Fog = Shader.PropertyToID("_FaFog"), Shelter = Shader.PropertyToID("_FaRoof"),
            Snow = Shader.PropertyToID("_FwSnow"), Frost = Shader.PropertyToID("_FwFrost"), Clear = Shader.PropertyToID("_FwOpen"), Sea = Shader.PropertyToID("_FwSea"),
            Shade = Shader.PropertyToID("_FaShade"), FloorHue = Shader.PropertyToID("_FaFloorHue"), WallHue = Shader.PropertyToID("_FaWallHue");
        protected static readonly int Power = Shader.PropertyToID("_Power"), Guide = Shader.PropertyToID("_FrGuide"), Body = Shader.PropertyToID("_FrBody"), Now = Shader.PropertyToID("_FrTime");

        protected readonly PlaySession _session;
        protected readonly Transform _root;
        protected readonly List<Object> _made = new List<Object>();
        private readonly List<Renderer> _hidden = new List<Renderer>();
        protected readonly List<Toy> _toys = new List<Toy>();
        protected readonly Material _room;
        protected readonly Vector4[] _at = new Vector4[8], _ink = new Vector4[8];
        /// <summary>A luz do céu aberto, com 1 em a; o nevoeiro, com a densidade em a; e o telhado que tapa o céu.</summary>
        protected Color _open, _fog;
        protected Vector4 _roof;
        /// <summary>O tempo lá fora: quanto do que cai é neve, quanta já pousou, o céu aberto, e a luz da água com o raio seco.</summary>
        protected float _snow, _frost, _clear;
        protected Vector2 _sea;
        private Color _floorHue, _wallHue;

        /// <summary>Onde se chega, no espaço do lugar, e para onde se olha.</summary>
        public abstract Vector3 Arrive { get; }
        public abstract float ArriveYaw { get; }
        public Transform Root => _root;
        /// <summary>Os lugares para deitar e sentar. Num quarto, os dois primeiros são os lados da cama.</summary>
        public List<Chair> Spots { get; } = new List<Chair>();

        /// <param name="origin">Onde fica o chão do lugar, no meio dele.</param>
        /// <param name="scenery">O que deixa de ser desenhado enquanto se está aqui.</param>
        protected RestPlace(string name, PlaySession session, Transform parent, Vector3 origin, Quaternion north, IEnumerable<Transform> scenery) {
            _session = session;
            _root = new GameObject(name).transform;
            _root.SetParent(parent, false);
            _root.SetPositionAndRotation(origin, north);
            foreach (var t in scenery)
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    if (!r.forceRenderingOff) { r.forceRenderingOff = true; _hidden.Add(r); }
            _room = Mat("Room");
        }

        /// <summary>As paredes, o que pisa no chão, a cor que chão e paredes devolvem, já com a força, e quais luzes têm cúpula.</summary>
        protected void Frame(Vector4 room, Vector4 porch, Vector4[] feet, Color floor, Color wall, float[] shade) {
            Shader.SetGlobalVector("_FaRoom", room);
            Shader.SetGlobalVector("_FaPorch", porch);
            var all = new Vector4[12];
            for (var i = 0; i < all.Length; i++) all[i] = i < feet.Length ? feet[i] : new Vector4(0f, -900f, 0.1f, 0.1f);
            Shader.SetGlobalVectorArray("_FaFeet", all);
            Shader.SetGlobalVector(FloorHue, _floorHue = floor);
            Shader.SetGlobalVector(WallHue, _wallHue = wall);
            Shader.SetGlobalFloatArray(Shade, shade);
        }

        /// <summary>As luzes e o tempo deste quadro, para todos os shaders do lugar.</summary>
        protected void Send(Color sky, Color fill) {
            Shader.SetGlobalVectorArray(At, _at);
            Shader.SetGlobalVectorArray(Ink, _ink);
            Shader.SetGlobalVector(Sky, sky);
            Shader.SetGlobalVector(Fill, fill);
            Shader.SetGlobalVector(OpenAir, _open);
            Shader.SetGlobalVector(Fog, _fog);
            Shader.SetGlobalVector(Shelter, _roof);
            Shader.SetGlobalFloat(Snow, _snow);
            Shader.SetGlobalFloat(Frost, _frost);
            Shader.SetGlobalFloat(Clear, _clear);
            Shader.SetGlobalVector(Sea, _sea);
        }

        /// <summary>
        /// A luz do lugar em quem está nele: as mesmas oito luzes e a cor que o chão e as paredes devolvem, vistas do peito.
        /// Quem guarda e devolve a luz da cena é o LabSky; ele é que pinta.
        /// </summary>
        protected void Tint(Vector3 here, Color fill, Color sky) {
            var chest = here + Vector3.up * (_session.Body.EyeHeight * 0.7f);
            Color up = Color.clear, side = up, all = up;
            for (var i = 0; i < _at.Length; i++) {
                if (_at[i].w < 0.01f) continue;
                var to = (Vector3)_at[i] - chest;
                var far = to.magnitude;
                var fall = Mathf.Clamp01(1f - far / _at[i].w);
                var ink = (Color)_ink[i] * (fall * fall / (0.8f + far * far));
                var high = to.y / Mathf.Max(far, 0.01f);
                up += ink * Mathf.Clamp01(0.5f + 0.5f * high);
                side += ink * (1f - 0.6f * Mathf.Abs(high));
                all += ink;
            }
            // Debaixo do telhado o céu aberto só entra pelos lados, como no quarto em volta.
            var under = Mathf.Min(Mathf.Min(chest.x - _roof.x, _roof.y - chest.x), Mathf.Min(chest.z - _roof.z, _roof.w - chest.z));
            var open = _open * Mathf.Lerp(0.9f, _open.a > 1.5f ? 0.78f : 0.42f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.4f, 1.6f, under)));
            Rest.Up = (fill * 1.6f + sky * 0.05f + open + up * 0.30f + all * _wallHue * 0.5f).gamma;
            Rest.Side = (fill * 1.4f + sky * 0.12f + open * 0.8f + side * 0.22f + all * (_floorHue + _wallHue) * 0.25f).gamma;
            Rest.Down = (fill * 1f + open * 0.4f + (all + open * 0.4f) * _floorHue * 0.7f).gamma;
            Rest.Haze = fill * 0.9f + _open * 0.35f + all * 0.10f + sky * 0.06f;
        }

        // Peças ------------------------------------------------------------------------

        // Os números são os do shader.
        protected enum Air { Stars = 4, Glass = 6, Clouds = 9, Flock = 10 }

        protected static Vector4 Spot(Vector3 at, float reach) => new Vector4(at.x, at.y, at.z, reach);

        protected Material Mat(string name) {
            var m = new Material(Shader.Find("Hidden/GodArtz/Forge/" + name));
            _made.Add(m);
            return m;
        }

        protected Material Outer(Air kind) {
            var m = Mat("World");
            m.SetFloat("_Kind", (float)kind);
            var glass = kind == Air.Glass;
            m.SetFloat("_Dst", glass ? (float)BlendMode.OneMinusSrcAlpha : 0f);
            m.SetFloat("_Write", glass ? 0f : 1f);
            // A água (470) vem depois do que ela espelha, e a chuva (495) depois dela. Os vidros, por último, borram o que ficou atrás.
            m.renderQueue = glass ? 2980 : 2460;
            return m;
        }

        /// <summary>A cúpula do céu, grande o bastante para não se notar que tem tamanho.</summary>
        protected void Dome(Air kind, float reach = 420f) => Show("Céu do lugar", new RoomMesh().Ball(Vector3.zero, Vector3.one * reach, 0f, 0, 24).Make("Céu do lugar"), Outer(kind));

        protected Transform Show(string name, Mesh mesh, Material paint) {
            if (!_made.Contains(mesh)) _made.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = paint;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.transform;
        }

        protected Material Rain(RoomRain where) {
            var paint = Mat("Drops");
            where.Set(paint);
            Show("Chuva", where.Make(), paint);
            return paint;
        }

        protected Light Lamp(string name, Vector3 at, float reach) {
            var l = new GameObject(name, typeof(LabOwn)).AddComponent<Light>();
            l.transform.SetParent(_root, false);
            l.transform.localPosition = at;
            l.type = LightType.Point;
            l.range = reach;
            l.shadows = LightShadows.None;
            return l;
        }

        protected Transform Block(string name, Vector3 at, Vector3 size) {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.localPosition = at;
            go.AddComponent<BoxCollider>().size = size;
            return go.transform;
        }

        /// <summary>Um lugar para sentar.</summary>
        protected Chair Sit(string name, Vector3 seat, Vector3 exit, Vector3 block, Vector3 size, float turn = 0f) =>
            new Chair { Root = Block(name, block, size), Seat = _root.TransformPoint(seat), Exit = _root.TransformPoint(exit + Vector3.up * 0.02f), Yaw = _root.eulerAngles.y + turn };

        protected void Add(Func<Bounds> box, Func<string> hint, Action use, Func<bool> there = null) => _toys.Add(new Toy { box = box, hint = hint, use = use, there = there });

        protected static void Turn(GameObject go, Material m, float power) {
            if (go.activeSelf != power > 0.004f) go.SetActive(power > 0.004f);
            m.SetFloat(Power, power);
        }

        /// <summary>Gira uma peça em volta de um ponto do lugar. A malha dela já está nas medidas do lugar, que é onde o shader conta as luzes.</summary>
        protected static void Swing(Transform part, Vector3 pivot, Quaternion turn, Vector3 slide = default) {
            part.localRotation = turn;
            part.localPosition = pivot - turn * pivot + slide;
        }

        // Uso --------------------------------------------------------------------------

        /// <summary>O que está na mira e ao alcance da mão, ou null.</summary>
        internal Toy Look(Ray ray, Vector3 feet, float reach) {
            var from = _root.InverseTransformPoint(ray.origin);
            var line = new Ray(from, _root.InverseTransformDirection(ray.direction));
            var body = _root.InverseTransformPoint(feet) + Vector3.up;
            Toy best = null;
            var near = 20f;
            foreach (var t in _toys) {
                if (t.there != null && !t.there()) continue;
                var box = t.box();
                if (!box.IntersectRay(line, out var far) || far >= near || Vector3.Distance(box.ClosestPoint(body), body) > reach) continue;
                near = far;
                best = t;
            }
            if (best == null) return null;
            // Um móvel na frente tapa; a madeira em que a peça se apoia, não.
            if (!Physics.Raycast(ray, out var hit, near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return best;
            var grown = best.box();
            grown.Expand(0.16f);
            return grown.Contains(_root.InverseTransformPoint(hit.point)) ? best : null;
        }

        /// <summary>Mostra uma parte do mapa que veio para cá, ou a esconde de volta.</summary>
        public void Reveal(Transform part, bool on) {
            foreach (var r in part.GetComponentsInChildren<Renderer>(true)) {
                r.forceRenderingOff = !on;
                if (!on && !_hidden.Contains(r)) _hidden.Add(r);
            }
        }

        public virtual void Dispose() {
            foreach (var r in _hidden) if (r != null) r.forceRenderingOff = false;
            foreach (var o in _made) {
                if (o is RenderTexture t) t.Release();
                if (o != null) Object.Destroy(o);
            }
            _made.Clear();
            if (_root == null) return;
            // Destroy só age no fim do quadro.
            _root.gameObject.SetActive(false);
            Object.Destroy(_root.gameObject);
        }
    }
}
