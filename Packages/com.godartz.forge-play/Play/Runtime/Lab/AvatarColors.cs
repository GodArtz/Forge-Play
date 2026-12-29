using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Uma cor pela claridade, pela força e pelo matiz que o olho percebe (OKLab). Dois matizes com a mesma claridade parecem igualmente claros.</summary>
    internal struct Shade {
        public float l, c, h;
        public Shade(float l, float c, float h) { this.l = l; this.c = c; this.h = h; }

        public Vector3 Lab => new Vector3(l, c * Mathf.Cos(h * Mathf.Deg2Rad), c * Mathf.Sin(h * Mathf.Deg2Rad));

        public static Shade From(Vector3 lab) => new Shade(lab.x, Mathf.Sqrt(lab.y * lab.y + lab.z * lab.z), Mathf.Repeat(Mathf.Atan2(lab.z, lab.y) * Mathf.Rad2Deg, 360f));

        public static Shade Of(Color color) {
            var k = color.linear;
            float a = Root(0.4122214708f * k.r + 0.5363325363f * k.g + 0.0514459929f * k.b), b = Root(0.2119034982f * k.r + 0.6806995451f * k.g + 0.1073969566f * k.b), d = Root(0.0883024619f * k.r + 0.2817188376f * k.g + 0.6299787005f * k.b);
            return From(new Vector3(0.2104542553f * a + 0.7936177850f * b - 0.0040720468f * d, 1.9779984951f * a - 2.4285922050f * b + 0.4505937099f * d, 0.0259040371f * a + 0.7827717662f * b - 0.8086757660f * d));
        }

        private static float Root(float v) => Mathf.Pow(Mathf.Max(0f, v), 1f / 3f);

        private static Color Raw(Vector3 v) {
            float a = v.x + 0.3963377774f * v.y + 0.2158037573f * v.z, b = v.x - 0.1055613458f * v.y - 0.0638541728f * v.z, d = v.x - 0.0894841775f * v.y - 1.2914855480f * v.z;
            a = a * a * a; b = b * b * b; d = d * d * d;
            return new Color(4.0767416621f * a - 3.3077115913f * b + 0.2309699292f * d, -1.2684380046f * a + 2.6097574011f * b - 0.3413193965f * d, -0.0041960863f * a - 0.7034186147f * b + 1.7076147010f * d);
        }

        /// <summary>A cor na tela. Forte demais para existir, ela perde força e mantém o matiz e a claridade.</summary>
        public Color Rgb {
            get {
                bool Fits(Color k) => Mathf.Min(k.r, k.g, k.b) >= -0.001f && Mathf.Max(k.r, k.g, k.b) <= 1.001f;
                var s = new Shade(Mathf.Clamp01(l), Mathf.Max(0f, c), h);
                var k = Raw(s.Lab);
                if (!Fits(k)) {
                    float low = 0f, high = s.c;
                    for (var i = 0; i < 14; i++) { s.c = (low + high) * 0.5f; if (Fits(Raw(s.Lab))) low = s.c; else high = s.c; }
                    s.c = low;
                    k = Raw(s.Lab);
                }
                k = new Color(Mathf.Clamp01(k.r), Mathf.Clamp01(k.g), Mathf.Clamp01(k.b));
                k = k.gamma;
                k.a = 1f;
                return k;
            }
        }

        public Shade With(float? l = null, float? c = null, float? h = null) => new Shade(l ?? this.l, c ?? this.c, h ?? this.h);
        /// <summary>A diferença que se vê: 0,02 mal se nota, e 0,2 são cores bem separadas.</summary>
        public static float Between(Shade a, Shade b) => Vector3.Distance(a.Lab, b.Lab);
        public static float Apart(float a, float b) => Mathf.Abs(Mathf.DeltaAngle(a, b));
        /// <summary>O contraste de leitura entre duas cores, de 1 a 21.</summary>
        public static float Contrast(Color a, Color b) {
            static float Lit(Color x) { x = x.linear; return 0.2126f * x.r + 0.7152f * x.g + 0.0722f * x.b + 0.05f; }
            float p = Lit(a), q = Lit(b);
            return Mathf.Max(p, q) / Mathf.Min(p, q);
        }
    }

    /// <summary>
    /// As cores do avatar como ele está vestido agora, da que mais aparece para a que menos aparece.
    /// Elas saem das texturas e das cores dos materiais, sem a luz do lugar. Nada do avatar é tocado.
    /// </summary>
    internal sealed class AvatarColors {
        private const int Side = 160, Groups = 8, Most = 6;
        /// <summary>Abaixo disto a cor é um branco, um cinza ou um preto.</summary>
        internal const float Gray = 0.045f;

        public readonly List<(Shade shade, float share)> all = new List<(Shade, float)>();
        /// <summary>A que dá o tom, e a segunda, de outro matiz.</summary>
        public Shade main, second;
        /// <summary>O avatar quase não tem cor: a que dá o tom foi escolhida pelo Forge.</summary>
        public bool plain;
        /// <summary>A claridade média do que se vê.</summary>
        public float light;
        public int mainAt = -1;

        private static readonly int Map = Shader.PropertyToID("_FwMap"), Place = Shader.PropertyToID("_FwMap_ST"), Tint = Shader.PropertyToID("_FwTint"), Tone = Shader.PropertyToID("_FwTone"), Cut = Shader.PropertyToID("_FwCut"),
            Glow = Shader.PropertyToID("_FwGlow"), GlowMask = Shader.PropertyToID("_FwGlowMask"), Light = Shader.PropertyToID("_FwLight");
        private static readonly string[] Maps = { "_MainTex", "_BaseMap", "_BaseColorMap", "_MainTexture", "_Albedo" }, Tints = { "_Color", "_BaseColor" }, Lit = { "_UseEmission", "_EnableEmission" }, Masks = { "_EmissionBlendMask", "_EmissionMask" };

        private static bool Counts(Renderer r) => r != null && r.enabled && r.shadowCastingMode != ShadowCastingMode.ShadowsOnly && (r is SkinnedMeshRenderer || r is MeshRenderer) && r.gameObject.activeInHierarchy;

        /// <summary>Muda quando uma peça entra, sai ou troca de material.</summary>
        public static int Stamp(GameObject body) {
            var n = body == null ? 0 : body.GetInstanceID();
            if (body != null) foreach (var r in body.GetComponentsInChildren<Renderer>()) if (Counts(r)) foreach (var m in r.sharedMaterials) if (m != null) n = unchecked(n * 31 + m.GetInstanceID() + m.ComputeCRC());
            return n;
        }

        private sealed class Part { public Mesh mesh; public Matrix4x4 at; public Renderer from; public bool mine; }

        /// <summary>Lê as cores de quem está vestido assim. Null: não há nada à vista.</summary>
        public static AvatarColors Read(GameObject body) {
            if (body == null) return null;
            var parts = new List<Part>();
            var paint = new Material(Shader.Find("Hidden/GodArtz/Forge/Swatch")) { hideFlags = HideFlags.HideAndDontSave };
            var target = RenderTexture.GetTemporary(Side, Side, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var read = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var active = RenderTexture.active;
            try {
                foreach (var r in body.GetComponentsInChildren<Renderer>()) {
                    if (!Counts(r)) continue;
                    if (r is SkinnedMeshRenderer s) {
                        if (s.sharedMesh == null || s.sharedMesh.vertexCount == 0) continue;
                        var m = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                        s.BakeMesh(m, true);
                        m.RecalculateBounds();
                        parts.Add(new Part { mesh = m, at = s.transform.localToWorldMatrix, from = r, mine = true });
                    } else if (r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null) parts.Add(new Part { mesh = f.sharedMesh, at = r.localToWorldMatrix, from = r });
                }
                if (parts.Count == 0) return null;
                var bins = new Dictionary<int, (Vector3 sum, float n)>();
                // De frente e de costas. A frente vale mais: é ela que a foto mostra.
                foreach (var (turn, worth) in new[] { (180f, 1f), (0f, 0.4f) }) {
                    var look = Matrix4x4.TRS(body.transform.position, body.transform.rotation * Quaternion.Euler(0f, turn, 0f), new Vector3(1f, 1f, -1f)).inverse;
                    Vector3 low = Vector3.one * float.MaxValue, high = -low;
                    foreach (var p in parts) {
                        var b = p.mesh.bounds;
                        for (var i = 0; i < 8; i++) {
                            var v = look.MultiplyPoint3x4(p.at.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                            if (float.IsNaN(v.x + v.y + v.z)) continue;
                            low = Vector3.Min(low, v);
                            high = Vector3.Max(high, v);
                        }
                    }
                    var frame = new Rect(low.x, low.y, Mathf.Max(1e-5f, high.x - low.x), Mathf.Max(1e-5f, high.y - low.y));
                    // Uma peça perdida longe do corpo deixaria o avatar minúsculo: a segunda vez chega perto de onde há mais coisa.
                    var seen = Shoot(parts, look, frame, low.z, high.z, paint, target, read);
                    seen = Shoot(parts, look, Close(seen, frame), low.z, high.z, paint, target, read);
                    foreach (var k in seen) {
                        if (k.a < 128) continue;
                        var key = k.r >> 3 << 10 | k.g >> 3 << 5 | k.b >> 3;
                        bins.TryGetValue(key, out var was);
                        bins[key] = (was.sum + Shade.Of(k).Lab * worth, was.n + worth);
                    }
                }
                return bins.Count == 0 ? null : new AvatarColors(bins.OrderBy(b => b.Key).Select(b => (b.Value.sum / b.Value.n, b.Value.n)).ToArray());
            } finally {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                foreach (var p in parts) if (p.mine) Gone.Drop(p.mesh);
                Gone.Drop(read);
                Gone.Drop(paint);
            }
        }

        private static Rect Close(Color32[] seen, Rect frame) {
            Vector2 sum = Vector2.zero, far = Vector2.zero;
            var n = 0;
            for (var i = 0; i < seen.Length; i++) if (seen[i].a > 127) { sum += new Vector2(i % Side + 0.5f, i / Side + 0.5f); n++; }
            if (n == 0) return frame;
            sum /= n;
            for (var i = 0; i < seen.Length; i++) if (seen[i].a > 127) { var d = new Vector2(i % Side + 0.5f, i / Side + 0.5f) - sum; far += d * d; }
            // Num corpo cheio, quase tudo está a menos de duas vezes e meia o desvio.
            far = new Vector2(Mathf.Sqrt(far.x / n), Mathf.Sqrt(far.y / n)) * 2.5f + Vector2.one;
            Vector2 low = Vector2.Max(Vector2.zero, sum - far) / Side, high = Vector2.Min(Vector2.one * Side, sum + far) / Side;
            return new Rect(frame.x + low.x * frame.width, frame.y + low.y * frame.height, (high.x - low.x) * frame.width, (high.y - low.y) * frame.height);
        }

        private static Color32[] Shoot(List<Part> parts, Matrix4x4 look, Rect frame, float near, float far, Material paint, RenderTexture target, Texture2D read) {
            using var order = new CommandBuffer { name = "Forge cores do avatar" };
            order.SetRenderTarget(target);
            order.ClearRenderTarget(true, true, Color.clear);
            var deep = Mathf.Max(1e-5f, far - near) * 0.05f;
            // Na câmera a frente é o Z negativo.
            order.SetViewProjectionMatrices(look, Matrix4x4.Ortho(frame.xMin, frame.xMax, frame.yMin, frame.yMax, -far - deep, -near + deep));
            var own = new MaterialPropertyBlock();
            var slots = new List<Material>();
            foreach (var p in parts) {
                p.from.GetSharedMaterials(slots);
                for (var i = 0; i < Mathf.Min(p.mesh.subMeshCount, slots.Count); i++) {
                    var m = slots[i];
                    if (m == null) continue;
                    // Uma cor animada fica na peça, e não no material.
                    p.from.GetPropertyBlock(own, i);
                    if (own.isEmpty) p.from.GetPropertyBlock(own);
                    var sheet = Sheet(m, own);
                    if (sheet != null) order.DrawMesh(p.mesh, p.at, paint, i, 0, sheet);
                }
            }
            Graphics.ExecuteCommandBuffer(order);
            RenderTexture.active = target;
            read.ReadPixels(new Rect(0, 0, Side, Side), 0, 0, false);
            return read.GetPixels32();
        }

        private static float Number(Material m, string name, float none) => m.HasProperty(name) ? m.GetFloat(name) : none;
        private static Texture Picture(Material m, string name) => m.HasProperty(name) && m.GetTexture(name) is { } t && t != null && t.dimension == TextureDimension.Tex2D ? t : null;

        private static MaterialPropertyBlock Sheet(Material m, MaterialPropertyBlock own) {
            var sheet = new MaterialPropertyBlock();
            var map = Maps.FirstOrDefault(n => Picture(m, n) != null);
            var tint = Tints.FirstOrDefault(m.HasProperty);
            var color = tint == null ? Color.white : own.HasColor(tint) ? own.GetColor(tint) : m.GetColor(tint);
            var clear = m.renderQueue >= (int)RenderQueue.Transparent;
            if (clear && color.a < 0.1f) return null;
            var most = Mathf.Max(1f, color.maxColorComponent);
            var c = new Color(color.r / most, color.g / most, color.b / most).linear;
            Vector2 size = map == null ? Vector2.one : m.GetTextureScale(map), at = map == null ? Vector2.zero : m.GetTextureOffset(map);
            sheet.SetTexture(Map, map == null ? Texture2D.whiteTexture : Picture(m, map));
            sheet.SetVector(Place, new Vector4(size.x, size.y, at.x, at.y));
            sheet.SetVector(Tint, new Vector4(c.r, c.g, c.b, clear ? color.a : 1f));
            sheet.SetFloat(Cut, clear ? 0.35f : m.renderQueue >= (int)RenderQueue.AlphaTest && map != null ? Mathf.Clamp(Number(m, "_Cutoff", 0.35f), 0.02f, 0.98f) : 0f);
            var tone = new Vector4(0f, 1f, 1f, 1f);
            if (m.HasProperty("_MainTexHSVG")) tone = m.GetVector("_MainTexHSVG");
            else if (Number(m, "_MainHueShiftToggle", 0f) > 0.5f) tone.x = Number(m, "_MainHueShift", 0f);
            sheet.SetVector(Tone, tone);
            var shines = m.HasProperty("_EmissionColor") && (Lit.Any(m.HasProperty) ? Lit.Any(n => Number(m, n, 0f) > 0.5f) : m.IsKeywordEnabled("_EMISSION"));
            var glow = !shines ? Color.black : own.HasColor("_EmissionColor") ? own.GetColor("_EmissionColor") : m.GetColor("_EmissionColor");
            sheet.SetVector(Light, (Vector4)(glow.linear * (Number(m, "_EmissionBlend", 1f) * Number(m, "_EmissionStrength", 1f))));
            sheet.SetTexture(Glow, shines ? Picture(m, "_EmissionMap") ?? Texture2D.whiteTexture : Texture2D.blackTexture);
            sheet.SetTexture(GlowMask, Masks.Select(n => Picture(m, n)).FirstOrDefault(t => t != null) ?? Texture2D.whiteTexture);
            return sheet;
        }

        // Do monte de pontos para poucas cores ------------------------------------------------

        internal AvatarColors((Vector3 at, float n)[] points) {
            var total = points.Sum(p => p.n);
            light = points.Sum(p => p.at.x * p.n) / total;
            // A primeira é a que mais há; cada outra é a mais longe das que já estão, para uma cor pequena e forte não sumir na média.
            var seeds = new List<Vector3> { points.OrderByDescending(p => p.n).First().at };
            while (seeds.Count < Groups) {
                var next = points.OrderByDescending(p => seeds.Min(s => (s - p.at).sqrMagnitude) * Mathf.Sqrt(p.n)).First().at;
                if (seeds.Min(s => Vector3.Distance(s, next)) < 0.03f) break;
                seeds.Add(next);
            }
            var weight = new float[seeds.Count];
            for (var turn = 0; turn < 14; turn++) {
                var sum = new Vector3[seeds.Count];
                Array.Clear(weight, 0, weight.Length);
                foreach (var (at, n) in points) {
                    var best = 0;
                    for (var i = 1; i < seeds.Count; i++) if ((seeds[i] - at).sqrMagnitude < (seeds[best] - at).sqrMagnitude) best = i;
                    sum[best] += at * n;
                    weight[best] += n;
                }
                for (var i = 0; i < seeds.Count; i++) if (weight[i] > 0f) seeds[i] = sum[i] / weight[i];
            }
            var left = seeds.Select((s, i) => (at: s, n: weight[i] / total)).Where(s => s.n > 0f).ToList();
            // Tons vizinhos da mesma coisa viram um.
            for (var again = true; again;) {
                again = false;
                for (var i = 0; i < left.Count && !again; i++)
                    for (var k = i + 1; k < left.Count && !again; k++) {
                        if (Vector3.Distance(left[i].at, left[k].at) > 0.085f) continue;
                        var n = left[i].n + left[k].n;
                        left[i] = ((left[i].at * left[i].n + left[k].at * left[k].n) / n, n);
                        left.RemoveAt(k);
                        again = true;
                    }
            }
            all.AddRange(left.Where(s => s.n >= 0.006f).OrderByDescending(s => s.n * (1f + 14f * Shade.From(s.at).c)).Take(Most).OrderByDescending(s => s.n).Select(s => (Shade.From(s.at), s.n)));
            Lead(-1);
        }

        /// <summary>A pele não conta como cor da roupa enquanto houver outra.</summary>
        private static bool Skin(Shade s) => s.h > 35f && s.h < 80f && s.c < 0.11f && s.l > 0.55f;
        private static float Pull((Shade shade, float share) s) => s.shade.c < Gray ? 0f : s.shade.c * Mathf.Sqrt(s.share) * (Skin(s.shade) ? 0.35f : 1f);

        /// <param name="at">Qual delas dá o tom. -1: a mais viva que aparece bem.</param>
        public void Lead(int at) {
            mainAt = at >= 0 && at < all.Count ? at : -1;
            if (mainAt < 0) mainAt = Vivid();
            main = mainAt >= 0 ? all[mainAt].shade : all.Count > 0 ? all[0].shade : new Shade(0.5f, 0f, 0f);
            plain = main.c < Gray;
            // Num avatar preto e branco qualquer cor serve: vai a do Forge, com a claridade de quem foi escolhido.
            if (plain) main = new Shade(Mathf.Clamp(main.l, 0.45f, 0.7f), 0.17f, 25f);
            var other = all.Where((s, i) => i != mainAt && Pull(s) > 0f && Shade.Apart(s.shade.h, main.h) > 30f).OrderByDescending(Pull).ToArray();
            // Sem outra cor viva, a segunda é o branco ou o preto dele: uma inventada não seria do avatar.
            var gray = all.Where(s => s.shade.c < Gray && (s.shade.l > 0.8f || s.shade.l < 0.35f) && s.share > 0.04f).ToArray();
            second = other.Length > 0 ? other[0].shade : gray.Length > 0 ? gray[0].shade : main.With(l: main.l > 0.6f ? main.l - 0.25f : main.l + 0.25f, c: main.c * 0.7f);
        }

        /// <summary>O matiz que mais chama a atenção, e dentro dele o tom mais vivo: a sombra da mesma cor não vence.</summary>
        private int Vivid() {
            float Family((Shade shade, float share) s) => all.Where(o => Shade.Apart(o.shade.h, s.shade.h) < 25f).Sum(Pull);
            if (!all.Any(s => Pull(s) > 0f)) return -1;
            var hue = all.Where(s => Pull(s) > 0f).OrderByDescending(Family).First().shade.h;
            var best = all.Where(s => Pull(s) > 0f && Shade.Apart(s.shade.h, hue) < 25f).OrderByDescending(s => s.shade.c * Mathf.Pow(s.share, 0.2f)).First();
            return all.IndexOf(best);
        }

        /// <summary>Quanto do avatar se perderia num fundo desta cor, de 0 a 1.</summary>
        public float Lost(Shade back) => all.Sum(s => s.share * Mathf.Clamp01(1f - Shade.Between(s.shade, back) / 0.16f));

        private static readonly (float to, string name)[] Hues = { (10f, "rosa"), (40f, "vermelho"), (72f, "laranja"), (112f, "amarelo"), (160f, "verde"), (215f, "turquesa"), (275f, "azul"), (320f, "violeta"), (350f, "magenta"), (361f, "rosa") };
        public static string Name(Shade s) => s.c < Gray ? s.l > 0.85f ? "branco" : s.l < 0.32f ? "preto" : "cinza" : Hues.First(h => s.h < h.to).name + (s.l < 0.4f ? " escuro" : s.l > 0.82f ? " claro" : "");
    }
}
