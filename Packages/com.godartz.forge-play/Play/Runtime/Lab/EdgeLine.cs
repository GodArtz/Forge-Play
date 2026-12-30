using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O contorno de quem posa. A silhueta sai no mesmo desenho da foto, com cabelo e roupa recortados pela textura,
    /// e a linha é medida ponto a ponto: a grossura é a mesma em volta de tudo. Os materiais do avatar não são tocados.
    /// </summary>
    internal sealed class EdgeLine : IDisposable {
        private const CameraEvent When = CameraEvent.AfterEverything;
        private const int MarkPass = 0, SeedPass = 1, JumpPass = 2, LayPass = 3;
        private static readonly int Map = Shader.PropertyToID("_FoMap"), MapPlace = Shader.PropertyToID("_FoMap_ST"), Cut = Shader.PropertyToID("_FoCut"), Mark = Shader.PropertyToID("_FoMark"),
            MainTex = Shader.PropertyToID("_MainTex"), Cutoff = Shader.PropertyToID("_Cutoff"), Tone = Shader.PropertyToID("_Color"), Clear = Shader.PropertyToID("_FoClear");

        private readonly CommandBuffer _order = new CommandBuffer { name = "Forge contorno da foto" };
        private readonly Material _paint = new Material(Shader.Find("Hidden/GodArtz/Forge/Edge")) { hideFlags = HideFlags.HideAndDontSave };
        private readonly List<Material> _slots = new List<Material>();
        private readonly HashSet<Renderer> _done = new HashSet<Renderer>();
        private RenderTexture _body, _near;

        /// <summary>O que a silhueta leva: o corpo, a roupa e o que a pessoa segura. Partículas e rastros ficam de fora.</summary>
        internal static bool Counts(Renderer r, int mask) =>
            r != null && r.enabled && !r.forceRenderingOff && r.shadowCastingMode != ShadowCastingMode.ShadowsOnly && (r is SkinnedMeshRenderer || r is MeshRenderer) && r.gameObject.activeInHierarchy && (mask & 1 << r.gameObject.layer) != 0;

        internal static Mesh MeshOf(Renderer r) => r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;

        /// <summary>Antes de a câmera desenhar, já no lugar e com o tamanho da foto.</summary>
        /// <param name="covers">O que fica na frente das pessoas e esconde a linha junto com elas.</param>
        public void Begin(Camera camera, int wide, int high, IEnumerable<GameObject> people, IEnumerable<GameObject> covers) {
            End(camera);
            _body = RenderTexture.GetTemporary(new RenderTextureDescriptor(wide, high, RenderTextureFormat.R8, 24) { msaaSamples = 4, sRGB = false });
            _order.Clear();
            _order.SetRenderTarget(_body);
            _order.ClearRenderTarget(true, true, Color.clear);
            _order.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
            _done.Clear();
            foreach (var g in covers) Add(g, camera.cullingMask, 0f);
            foreach (var g in people) Add(g, camera.cullingMask, 1f);
            camera.AddCommandBuffer(When, _order);
        }

        private void Add(GameObject g, int mask, float mark) {
            if (g == null) return;
            _order.SetGlobalFloat(Mark, mark);
            foreach (var r in g.GetComponentsInChildren<Renderer>()) {
                if (Counts(r, mask) && _done.Add(r)) Fill(_order, _paint, r, _slots, MarkPass);
            }
        }

        /// <summary>Um objeto na silhueta, com os furos da textura dele.</summary>
        /// <param name="solid">Pula o que é transparente e o céu.</param>
        internal static void Fill(CommandBuffer order, Material paint, Renderer r, List<Material> slots, int pass, Action<int> before = null, bool solid = false) {
            var mesh = MeshOf(r);
            if (mesh == null) return;
            r.GetSharedMaterials(slots);
            var parts = Mathf.Min(mesh.subMeshCount, slots.Count);
            for (var i = 0; i < parts; i++) {
                var m = slots[i];
                if (m == null) continue;
                var clear = m.renderQueue >= (int)RenderQueue.Transparent;
                if (solid && (clear || m.renderQueue < (int)RenderQueue.Geometry)) continue;
                if (clear && m.HasProperty(Tone) && m.GetColor(Tone).a < 0.1f) continue;
                var image = m.renderQueue >= (int)RenderQueue.AlphaTest && m.HasProperty(MainTex) ? m.GetTexture(MainTex) : null;
                var holes = image != null && image.dimension == TextureDimension.Tex2D;
                if (holes) {
                    Vector2 size = m.GetTextureScale(MainTex), at = m.GetTextureOffset(MainTex);
                    order.SetGlobalTexture(Map, image);
                    order.SetGlobalVector(MapPlace, new Vector4(size.x, size.y, at.x, at.y));
                }
                order.SetGlobalFloat(Cut, !holes ? 0f : !clear && m.HasProperty(Cutoff) ? Mathf.Clamp(m.GetFloat(Cutoff), 0.02f, 0.98f) : 0.35f);
                order.SetGlobalFloat(Clear, holes && clear ? 1f : 0f);
                before?.Invoke(i);
                order.DrawRenderer(r, paint, i, pass);
            }
        }

        /// <summary>A câmera já desenhou: daqui sai a que distância cada ponto da foto está de alguém.</summary>
        public void Measure(Camera camera, PhotoFinish f) {
            camera.RemoveCommandBuffer(When, _order);
            if (_body == null) return;
            int w = _body.width, h = _body.height;
            RenderTexture Spots() {
                var t = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.RGFloat, RenderTextureReadWrite.Linear);
                t.filterMode = FilterMode.Point;
                return t;
            }
            _near = Spots();
            Graphics.Blit(_body, _near, _paint, SeedPass);
            var reach = Mathf.CeilToInt((f.lineWide + f.lineMore) * h) + 2;
            for (var step = Mathf.NextPowerOfTwo(reach); step > 0; step /= 2) {
                var next = Spots();
                _paint.SetFloat("_Step", step);
                Graphics.Blit(_near, next, _paint, JumpPass);
                RenderTexture.ReleaseTemporary(_near);
                _near = next;
            }
        }

        /// <param name="split">Até onde, da esquerda, a foto fica sem contorno, para comparar.</param>
        /// <param name="cinema">A altura das barras de cinema: a linha não passa por cima delas.</param>
        public void Lay(RenderTexture from, RenderTexture to, PhotoFinish f, float split, float cinema) {
            if (_near == null) { Graphics.Blit(from, to); return; }
            Set(_paint, f, cinema);
            _paint.SetFloat("_Split", split);
            Graphics.Blit(from, to, _paint, LayPass);
        }

        private void Set(Material paint, PhotoFinish f, float cinema) {
            var two = f.line == (int)LineKind.Two || f.line == (int)LineKind.Glow;
            paint.SetTexture("_Body", _body);
            paint.SetTexture("_Near", _near);
            paint.SetVector("_Size", new Vector4(_body.width, _body.height, 0f, 0f));
            paint.SetVector("_LineA", f.lineA.Rgb.linear);
            paint.SetVector("_LineB", two ? f.lineB.Rgb.linear : f.lineA.Rgb.linear);
            paint.SetVector("_Wide", new Vector4(f.lineWide * _body.height, two ? f.lineMore * _body.height : 0f, f.line == (int)LineKind.Glow ? 1f : 0f, 0f));
            paint.SetFloat("_Cinema", cinema);
        }

        /// <summary>A linha já foi medida nesta foto.</summary>
        internal bool Ready => _near != null;

        /// <summary>Junta à parte do corpo a linha que está em volta dela.</summary>
        internal void Grow(RenderTexture part, RenderTexture to, Material paint, int pass, PhotoFinish f, float cinema) {
            Set(paint, f, cinema);
            Graphics.Blit(part, to, paint, pass);
        }

        /// <summary>Solta o que só valia para esta foto. Pode ser chamado mais de uma vez.</summary>
        public void End(Camera camera) {
            if (camera != null) camera.RemoveCommandBuffer(When, _order);
            if (_body != null) RenderTexture.ReleaseTemporary(_body);
            if (_near != null) RenderTexture.ReleaseTemporary(_near);
            _body = _near = null;
        }

        public void Dispose() {
            End(null);
            _order.Release();
            Gone.Drop(_paint);
        }
    }

    /// <summary>Uma linha, duas de cores diferentes, ou uma linha com brilho em volta.</summary>
    internal enum LineKind { None, One, Two, Glow }

    /// <summary>Um contorno pronto.</summary>
    internal sealed class LineStyle {
        public string name, note;
        public LineKind kind;
        /// <summary>A de dentro e a de fora, em partes da altura da foto.</summary>
        public float wide, more;
        public int a, b;

        public void Set(PhotoFinish f) {
            f.line = (int)kind;
            if (kind == LineKind.None) return;
            (f.lineWide, f.lineMore, f.lineA, f.lineB) = (wide, more, new Tint(a), new Tint(b));
        }

        public bool On(PhotoFinish f) {
            if (f.line != (int)kind) return false;
            if (kind == LineKind.None) return true;
            static bool Near(Color x, int y) { var c = new Tint(y).Rgb; return Mathf.Abs(x.r - c.r) + Mathf.Abs(x.g - c.g) + Mathf.Abs(x.b - c.b) < 0.02f; }
            return Mathf.Abs(f.lineWide - wide) < 1e-4f && Near(f.lineA.Rgb, a) && (kind == LineKind.One || Mathf.Abs(f.lineMore - more) < 1e-4f && Near(f.lineB.Rgb, b));
        }

        /// <summary>Uma pessoa simples com esta linha, para o botão.</summary>
        public void Sketch(VisualElement e) {
            e.style.backgroundColor = new Color(0.42f, 0.43f, 0.5f);
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.style.position = Position.Absolute;
            art.style.left = art.style.top = 0f;
            art.style.width = art.style.height = new Length(100f, LengthUnit.Percent);
            art.generateVisualContent += to => {
                var r = to.visualElement.contentRect;
                if (float.IsNaN(r.height) || r.height < 8f) return;
                var p = to.painter2D;
                var u = r.height;
                void Person(float grow, Color c) {
                    p.fillColor = c;
                    p.BeginPath();
                    p.Arc(new Vector2(r.center.x, r.y + u * 0.36f), u * 0.17f + grow, 0f, 360f);
                    p.Fill();
                    p.BeginPath();
                    p.Arc(new Vector2(r.center.x, r.yMax), u * 0.34f + grow, 180f, 360f);
                    p.Fill();
                }
                // Na miniatura a linha é mais grossa que na foto, ou não se veria.
                Color one = new Tint(a).Rgb, two = new Tint(b).Rgb;
                float w = wide * u * 3.4f, m = more * u * 3.4f;
                if (kind == LineKind.Glow) for (var i = 6; i > 0; i--) { two.a = 0.16f; Person(w + m * 0.55f * i / 6f, two); }
                if (kind == LineKind.Two) Person(w + m, two);
                if (kind != LineKind.None) Person(w, one);
                Person(0f, new Color(0.2f, 0.2f, 0.24f));
            };
            e.Add(art);
        }

        private static LineStyle L(string name, string note, LineKind kind, float wide, int a, float more = 0f, int b = 0) => new LineStyle { name = name, note = note, kind = kind, wide = wide, a = a, more = more, b = b };

        public static readonly LineStyle[] All = {
            L("Sem contorno", "Só a foto", LineKind.None, 0f, 0xFFFFFF),
            L("Adesivo", "Linha branca grossa, como figurinha", LineKind.One, 0.014f, 0xFFFFFF),
            L("Branco fino", "Um fio branco que solta do fundo", LineKind.One, 0.005f, 0xFFFFFF),
            L("Traço preto", "Linha preta de desenho", LineKind.One, 0.006f, 0x000000),
            L("Branco e preto", "Branco por dentro e preto por fora", LineKind.Two, 0.011f, 0xFFFFFF, 0.005f, 0x000000),
            L("Preto e branco", "Preto por dentro e branco por fora", LineKind.Two, 0.005f, 0x000000, 0.011f, 0xFFFFFF),
            L("Rubi", "Branco com vermelho em volta", LineKind.Two, 0.009f, 0xFFFFFF, 0.009f, 0xE53935),
            L("Rosa e lilás", "Duas cores doces", LineKind.Two, 0.009f, 0xFFC4E1, 0.009f, 0x9B7BFF),
            L("Neon vermelho", "Fio claro com brilho vermelho que some", LineKind.Glow, 0.003f, 0xFFE3E0, 0.035f, 0xFF2A2A),
            L("Neon azul", "Fio claro com brilho azul que some", LineKind.Glow, 0.003f, 0xE6FBFF, 0.035f, 0x22B8FF),
            L("Aura branca", "Luz macia em volta do corpo", LineKind.Glow, 0f, 0xFFFFFF, 0.05f, 0xFFFFFF)
        };
    }
}
