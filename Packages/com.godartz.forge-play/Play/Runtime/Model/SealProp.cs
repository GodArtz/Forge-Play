using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;


namespace GodArtz.Forge.Play {
    /// <summary>O selo de uma cópia: formato, o que ele diz, tamanho e cor. Não muda depois de criado; mudar é fazer outro.</summary>
    [Serializable]
    public sealed class SealLook {
        public static readonly (string name, string note)[] Forms = {
            ("Placa", "Placa rígida com o ícone e o nome"), ("Carta", "Em pé, como carta de baralho"), ("Bolha", "Vidro colorido, com uma ponta de balão"), ("Letreiro", "Largo, com a moldura acesa")
        };
        // Em alturas de olho: largura, altura e grossura.
        private static readonly Vector3[] Sizes = { new Vector3(0.40f, 0.19f, 0.014f), new Vector3(0.155f, 0.22f, 0.006f), new Vector3(0.27f, 0.21f, 0.022f), new Vector3(0.58f, 0.23f, 0.026f) };
        public static readonly (string name, Color ground, Color rim, Color ink)[] Colors = {
            ("Vermelho", Hex(0xC62828), Hex(0xFF8A80), Color.white), ("Preto", Hex(0x141418), Hex(0xE53935), Color.white), ("Branco", Hex(0xF2F2F5), Hex(0xE53935), Hex(0x1A1A20)), ("Rosa", Hex(0xF06CA8), Hex(0xFFE0EF), Color.white),
            ("Roxo", Hex(0x5E35B1), Hex(0xC9A7FF), Color.white), ("Azul", Hex(0x1565C0), Hex(0x8FD0FF), Color.white), ("Verde", Hex(0x2E7D4F), Hex(0xA5F0C0), Color.white), ("Dourado", Hex(0x2A2116), Hex(0xFFC94D), Hex(0xFFE3A0))
        };
        public const string OfName = "nome", OfText = "texto";
        public const float MinScale = 0.6f, MaxScale = 1.5f;

        public int form, color;
        public string id = OfName, text = "";
        public float size = 1f;

        private static Color Hex(int v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);

        internal SealLook With(Action<SealLook> change) {
            var c = (SealLook)MemberwiseClone();
            change(c);
            c.form = Mathf.Clamp(c.form, 0, Forms.Length - 1);
            c.color = Mathf.Clamp(c.color, 0, Colors.Length - 1);
            c.size = Mathf.Clamp(c.size, MinScale, MaxScale);
            c.text ??= "";
            if (c.text.Length > 24) c.text = c.text.Substring(0, 24);
            return c;
        }

        internal Vector3 Size(float eye) { var s = Sizes[form] * eye; return new Vector3(s.x * size, s.y * size, s.z); }
        internal bool HasLegs => form == 0 || form == 3;
        internal bool Glass => form == 2;
        /// <summary>Muda a pose: o tamanho decide onde a mão fica.</summary>
        internal string Fit => form + "/" + size.ToString("0.00");
        internal string Said => id == OfName ? AvatarTraits.Name : id == OfText ? text : Tx.T(AvatarTraits.All.FirstOrDefault(t => t.id == id).name ?? "");
        /// <summary>Muda só o desenho.</summary>
        internal string Face => form + "/" + color + "/" + id + "/" + Said;
    }

    /// <summary>O selo de verdade no estúdio. Segue a mão a cada quadro em que ela se mexe; parada, não faz nada.</summary>
    internal sealed class SealProp : IDisposable {
        private readonly GameObject _go;
        private readonly Mesh _mesh = new Mesh { name = "Forge selo", hideFlags = HideFlags.DontSave };
        private Material _paint;
        private string _face = "", _shape = "";
        private Vector3 _size;
        private float _legs, _scale;

        public Transform Body => _go.transform;
        public GameObject Object => _go;
        public Texture Image => _paint != null ? _paint.GetTexture("_MainTex") : null;
        public float Legs => _legs;

        public SealProp(Transform parent) {
            _go = new GameObject("Selo") { hideFlags = HideFlags.DontSave };
            _go.transform.SetParent(parent, false);
            _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _go.AddComponent<MeshRenderer>();
        }

        public void Dress(SealLook look, SealTrack track, SealPainter painter) {
            var shape = look.form + "/" + track.size.ToString("F4") + "/" + track.legs.ToString("F4");
            if (shape != _shape) {
                _shape = shape;
                (_size, _legs) = (track.size, track.legs);
                SealMesh.Build(_mesh, look.form, _size, _legs);
            }
            var face = look.Face + "/" + (_size.x / _size.y).ToString("0.0");
            if (face == _face) return;
            _face = face;
            if (_paint != null) Gone.Drop(_paint);
            var (_, ground, rim, _) = SealLook.Colors[look.color];
            _paint = new Material(Shader.Find(look.Glass ? "Hidden/GodArtz/Forge/Seal Glass" : "Hidden/GodArtz/Forge/Seal")) { hideFlags = HideFlags.DontSave };
            if (look.Glass) ground.a = 0.42f;
            // O letreiro é escuro para a moldura e as letras acenderem.
            if (look.form == 3 && look.color != 2) ground = Color.Lerp(ground, Color.black, 0.72f);
            _paint.SetColor("_Color", ground);
            _paint.SetColor("_Rim", rim);
            _paint.SetTexture("_MainTex", painter.Face(look, _size.x / _size.y));
            _paint.SetFloat("_Glow", look.form == 3 ? 1.5f : look.Glass ? 0.7f : 0.06f);
            _paint.SetFloat("_Lit", look.form == 3 ? 0.9f : look.Glass ? 0.35f : 0.12f);
            if (!look.Glass) {
                _paint.SetFloat("_Smooth", look.form == 1 ? 0.45f : 0.72f);
                _paint.SetFloat("_Metal", look.form == 1 || look.form == 0 ? 0.35f : 0f);
            }
            _go.GetComponent<MeshRenderer>().sharedMaterial = _paint;
        }

        /// <summary>Quem segura: o corpo, o caminho do selo, o momento de 0 a 1, as mãos e como elas ficam em pé.</summary>
        internal struct Holder {
            public Transform body, left, right;
            public SealTrack track;
            public float moment;
            public Quaternion restLeft, restRight;

            public static Holder Of(CastMember c) => new Holder { body = c.Body, track = c.track, moment = c.copy.Moment / c.copy.Length, left = c.Hand(0), right = c.Hand(1), restLeft = c.handRest[0], restRight = c.handRest[1] };
        }

        /// <summary>Onde o selo está, visto por quem o segura.</summary>
        private static (Vector3 at, Quaternion turn, float scale) Seen(in Holder c) {
            var track = c.track;
            var body = c.body;
            var scale = body.lossyScale.y;
            var u = Mathf.Repeat(c.moment, 1f) * track.frames;
            var i = (int)u % track.frames;
            var j = (i + 1) % track.frames;
            u -= Mathf.Floor(u);
            var free = (at: body.position + body.rotation * (Vector3.Lerp(track.at[i], track.at[j], u) * scale), turn: body.rotation * Quaternion.Slerp(track.turn[i], track.turn[j], u));
            var at = Vector3.zero;
            var turn = free.turn;
            float sum = 0f, most = 0f;
            for (var h = 0; h < 2; h++) {
                var w = Mathf.Lerp(track.hold[h][i], track.hold[h][j], u);
                var hand = h == 0 ? c.left : c.right;
                if (w <= 0f || hand == null) continue;
                var now = hand.rotation * Quaternion.Inverse(h == 0 ? c.restLeft : c.restRight);
                at += (hand.position + now * (Vector3.Lerp(track.handAt[h][i], track.handAt[h][j], u) * scale)) * w;
                sum += w;
                turn = Quaternion.Slerp(turn, now * Quaternion.Slerp(track.handTurn[h][i], track.handTurn[h][j], u), w / sum);
                most = Mathf.Max(most, w);
            }
            if (sum > 0f) free.at = Vector3.Lerp(free.at, at / sum, most);
            if (most < 1f) turn = Quaternion.Slerp(free.turn, turn, most);
            return (free.at, turn, scale);
        }

        /// <param name="with">Outras cópias que seguram o mesmo selo.</param>
        public void Follow(CastMember owner, List<CastMember> with) {
            _with.Clear();
            foreach (var c in with) _with.Add(Holder.Of(c));
            Follow(Holder.Of(owner), _with);
        }

        private readonly List<Holder> _with = new List<Holder>();

        internal void Follow(in Holder owner, List<Holder> with) {
            var (at, turn, scale) = Seen(owner);
            var n = 1;
            foreach (var c in with) {
                var (p, q, _) = Seen(c);
                // Quem foi levada para longe já não segura.
                if ((p - at / n).magnitude > _size.x * scale * 0.3f) continue;
                at += p;
                turn = Quaternion.Slerp(turn, q, 1f / ++n);
            }
            _go.transform.SetPositionAndRotation(at / n, turn);
            if (scale == _scale) return;
            _scale = scale;
            _go.transform.localScale = Vector3.one * (scale / Mathf.Max(0.0001f, _go.transform.parent != null ? _go.transform.parent.lossyScale.y : 1f));
        }

        /// <summary>Os cantos, no mundo. Os pés não contam.</summary>
        public void Corners(List<Vector3> to) {
            for (var i = 0; i < 4; i++) to.Add(_go.transform.TransformPoint(new Vector3((i % 2 - 0.5f) * _size.x, (i / 2 - 0.5f) * _size.y, 0f)));
        }

        public void Dispose() {
            Gone.Drop(_go);
            Gone.Drop(_mesh);
            if (_paint != null) Gone.Drop(_paint);
        }
    }

    /// <summary>A forma do selo, toda dentro da caixa de largura, altura e grossura: é com essa caixa que as mãos contam.</summary>
    internal static class SealMesh {
        private static List<Vector2> Ring(float w, float h, float[] round, float inset) {
            var all = new List<Vector2>();
            // Cantos: direita em cima, esquerda em cima, esquerda embaixo, direita embaixo.
            for (var c = 0; c < 4; c++) {
                float sx = c == 0 || c == 3 ? 1f : -1f, sy = c < 2 ? 1f : -1f, r = Mathf.Max(round[c] - inset, 0.0001f);
                var middle = new Vector2(sx * (w * 0.5f - inset - r), sy * (h * 0.5f - inset - r));
                for (var k = 0; k <= 8; k++) {
                    var a = (c * 90f + k * 90f / 8f) * Mathf.Deg2Rad;
                    all.Add(middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
            }
            return all;
        }

        public static void Build(Mesh mesh, int form, Vector3 size, float legs) {
            float w = size.x, h = size.y, t = size.z * 0.5f, low = Mathf.Min(w, h);
            // A bolha tem um canto em ponta, como balão de conversa, no lado de fora das mãos.
            var round = form == 0 ? new[] { 0.16f, 0.16f, 0.16f, 0.16f } : form == 1 ? new[] { 0.09f, 0.09f, 0.09f, 0.09f } : form == 2 ? new[] { 0.42f, 0.42f, 0.03f, 0.42f } : new[] { 0.1f, 0.1f, 0.1f, 0.1f };
            for (var i = 0; i < 4; i++) round[i] = Mathf.Min(round[i] * low, t * 9f);
            var frame = low * (form == 1 ? 0.035f : form == 3 ? 0.06f : 0.045f);
            var soft = Mathf.Min(t * 0.6f, frame * 0.5f);
            var at = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var colors = new List<Color>();
            var tris = new List<int>();
            Color face = new Color(1f, 0f, 0f), rim = new Color(0f, 1f, 0f), plain = Color.clear;
            var inner = Ring(w, h, round, frame);
            var edge = Ring(w, h, round, soft);
            var outer = Ring(w, h, round, 0f);
            var n = outer.Count;
            // Visto de frente, a direita do desenho é a esquerda do avatar.
            Vector2 Map(Vector2 p, int side) => new Vector2(0.5f - side * p.x / w, 0.5f + p.y / h);
            int Point(Vector2 p, float z, Vector3 normal, Color c, int side) {
                at.Add(new Vector3(p.x, p.y, z));
                normals.Add(normal.normalized);
                uv.Add(Map(p, side));
                colors.Add(c);
                return at.Count - 1;
            }
            void Tri(int a, int b, int c, bool turned) { tris.Add(a); tris.Add(turned ? c : b); tris.Add(turned ? b : c); }
            foreach (var side in new[] { 1, -1 }) {
                var z = t * side;
                // A bolha é estufada: a luz corre por ela.
                Vector3 Puff(Vector2 p) => form == 2 ? new Vector3(p.x / w * 1.3f, p.y / h * 1.3f, side) : new Vector3(0f, 0f, side);
                var middle = Point(Vector2.zero, z, new Vector3(0f, 0f, side), face, side);
                var first = at.Count;
                foreach (var p in inner) Point(p, z, Puff(p), face, side);
                var band = at.Count;
                foreach (var p in inner) Point(p, z, Puff(p), rim, side);
                foreach (var p in edge) Point(p, z, Puff(p), rim, side);
                foreach (var p in outer) Point(p, z - side * soft, new Vector3(p.x, p.y, 0f).normalized + new Vector3(0f, 0f, side * 0.6f), rim, side);
                for (var i = 0; i < n; i++) {
                    var j = (i + 1) % n;
                    var turned = side > 0;
                    Tri(middle, first + j, first + i, turned);
                    for (var k = 0; k < 2; k++) {
                        int a = band + k * n + i, b = band + k * n + j, c = a + n, d = b + n;
                        Tri(a, b, c, turned);
                        Tri(b, d, c, turned);
                    }
                }
            }
            var wall = at.Count;
            foreach (var z in new[] { t - soft, soft - t }) foreach (var p in outer) Point(p, z, new Vector3(p.x, p.y, 0f), rim, 1);
            for (var i = 0; i < n; i++) {
                var j = (i + 1) % n;
                Tri(wall + i, wall + j, wall + n + i, true);
                Tri(wall + j, wall + n + j, wall + n + i, true);
            }
            if (legs > 0.001f) foreach (var x in new[] { -0.36f, 0.36f }) {
                Box(new Vector3(x * w, -h * 0.5f - legs * 0.5f, 0f), new Vector3(t * 2f, legs * 0.5f, t * 0.8f));
                Box(new Vector3(x * w, -h * 0.5f - legs + t * 0.6f, 0f), new Vector3(t * 3f, t * 0.6f, low * 0.25f));
            }
            void Box(Vector3 c, Vector3 half) {
                for (var axis = 0; axis < 3; axis++) foreach (var s in new[] { -1f, 1f }) {
                    Vector3 up = default, side = default, normal = default;
                    normal[axis] = s; up[(axis + 1) % 3] = 1f; side[(axis + 2) % 3] = 1f;
                    var from = at.Count;
                    for (var k = 0; k < 4; k++) {
                        var p = c + Vector3.Scale(normal + up * (k < 2 ? -1f : 1f) + side * (k % 2 == 0 ? -1f : 1f), half);
                        at.Add(p); normals.Add(normal); uv.Add(Vector2.zero); colors.Add(plain);
                    }
                    Tri(from, from + 2, from + 1, s < 0f);
                    Tri(from + 1, from + 2, from + 3, s < 0f);
                }
            }
            mesh.Clear();
            mesh.SetVertices(at);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }
    }

    /// <summary>
    /// Desenha a frente de cada selo uma vez, numa imagem só dela. Depois disso a página de desenho é desfeita:
    /// selo parado ou na mão não custa desenho nenhum.
    /// </summary>
    internal sealed class SealPainter : IDisposable {
        private const int Most = 10, Settle = 4;
        private readonly Transform _parent;
        private readonly List<(string key, RenderTexture image)> _done = new List<(string, RenderTexture)>();
        private readonly Queue<(SealLook look, RenderTexture image)> _asked = new Queue<(SealLook, RenderTexture)>();
        private ScreenUi _ui;
        private RenderTexture _sheet;
        private int _calm;

        /// <summary>Quantas imagens já foram desenhadas. Para os testes.</summary>
        internal int Drawn { get; private set; }
        internal Func<Texture, bool> Used;

        public SealPainter(Transform parent) => _parent = parent;

        public Texture Face(SealLook look, float aspect) {
            var key = look.Face + "/" + aspect.ToString("0.0");
            var at = _done.FindIndex(d => d.key == key);
            if (at >= 0) {
                var hit = _done[at];
                _done.RemoveAt(at);
                _done.Add(hit);
                return hit.image;
            }
            var high = aspect > 1f ? 384 : 640;
            var image = new RenderTexture(Mathf.Clamp(Mathf.RoundToInt(high * aspect / 4f) * 4, 64, 1280), high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Forge selo", useMipMap = true, autoGenerateMips = true, anisoLevel = 4 };
            var active = RenderTexture.active;
            RenderTexture.active = image;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = active;
            Gone.Hold(image);
            _done.Add((key, image));
            _asked.Enqueue((look, image));
            // As mais antigas saem, menos as que estão num selo agora.
            for (var i = 0; i < _done.Count - 1 && _done.Count > Most; i++) {
                if (Used != null && Used(_done[i].image)) continue;
                Drop(_done[i].image);
                _done.RemoveAt(i--);
            }
            return image;
        }

        public void Tick() {
            if (_asked.Count == 0) return;
            var (look, image) = _asked.Peek();
            // Trocou de selo antes de ficar pronto: a imagem que ninguém usa não é desenhada.
            if (image == null || Used != null && !Used(image)) {
                _asked.Dequeue();
                Close();
                _done.RemoveAll(d => d.image == image);
                Drop(image);
                return;
            }
            if (_ui == null) {
                _sheet = RenderTexture.GetTemporary(image.width, image.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                _ui = new ScreenUi(_parent, 0, image.height, image.width) { Target = _sheet };
                Draw(look, image.width, image.height);
                _calm = 0;
                return;
            }
            var wide = _ui.Width;
            _ui.Tick();
            _calm = _ui.Ready && Mathf.Abs(wide - image.width) < 6f ? _calm + 1 : 0;
            if (_calm < Settle) return;
            Graphics.Blit(_sheet, image);
            Drawn++;
            _asked.Dequeue();
            Close();
        }

        /// <summary>Fora do Play: deixa prontas agora as imagens pedidas.</summary>
        public void Now() {
            for (var i = 0; i < 60 && _asked.Count > 0; i++) {
                Tick();
                if (_ui != null && !ScreenUi.Now()) return;
            }
        }

        private void Draw(SealLook look, float w, float h) {
            var ink = SealLook.Colors[look.color].ink;
            var rim = SealLook.Colors[look.color].rim;
            // No letreiro as letras têm a cor da moldura, como neon.
            if (look.form == 3) ink = look.color == 2 ? ink : Color.Lerp(rim, Color.white, 0.45f);
            var said = look.Said;
            var icon = look.id == SealLook.OfName ? "new" : look.id == SealLook.OfText ? null : look.id;
            void Icon(float x, float y, float side, Color c) {
                if (icon == null) return;
                var e = WallPage.Area(_ui.Root, x - side * 0.5f, y - side * 0.5f, side, side, Color.clear);
                var inks = ThumbArt.Icon(icon, side);
                e.generateVisualContent += to => ThumbArt.Paint(to, inks, c, c);
            }
            // Só texto: quebra em linhas, uma por palavra se preciso, para a letra ficar a maior possível.
            void Block(float y, float wide, float high) {
                var words = said.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var best = new List<string> { said };
                var size = 0f;
                for (var count = 1; count <= Mathf.Min(4, words.Length); count++) {
                    var lines = new List<string>();
                    var room = Mathf.CeilToInt(said.Length / (float)count);
                    foreach (var word in words) {
                        if (lines.Count > 0 && (lines.Count == count || lines[lines.Count - 1].Length + word.Length < room)) lines[lines.Count - 1] += " " + word;
                        else lines.Add(word);
                    }
                    var longest = 1;
                    foreach (var line in lines) longest = Mathf.Max(longest, line.Length);
                    var fits = Mathf.Min(high / Mathf.Max(1.6f, lines.Count * 1.25f), wide / (longest * 0.62f));
                    if (fits > size) { size = fits; best = lines; }
                }
                for (var i = 0; i < best.Count; i++) Line(best[i], w * 0.5f - wide * 0.5f, y + (i - (best.Count - 1) * 0.5f) * size * 1.25f, wide, size);
            }
            void Words(float x, float y, float wide, float most) => Line(said, x, y, wide, most);
            void Line(string text, float x, float y, float wide, float most) {
                var size = Mathf.Min(most, wide / Mathf.Max(1f, text.Length * 0.62f));
                var l = WallPage.Put(_ui.Root, ScreenUi.Text(text, size), x, y - most * 0.75f, wide, most * 1.5f);
                l.enableRichText = false;
                if (ThumbView.Font(2) is UnityEngine.TextCore.Text.FontAsset f) l.style.unityFontDefinition = FontDefinition.FromSDFFont(f);
                l.style.whiteSpace = WhiteSpace.NoWrap;
                l.style.color = ink;
            }
            if (w / h > 1.6f) {
                if (icon == null) { Block(h * 0.5f, w * 0.86f, h * 0.7f); return; }
                var side = h * 0.5f;
                Icon(w * 0.07f + side * 0.5f, h * 0.5f, side, ink);
                var from = w * 0.07f + side + h * 0.12f;
                Words(from, h * 0.5f, w * 0.93f - from, h * 0.42f);
            } else if (w / h > 1f) {
                if (icon != null) Icon(w * 0.5f, h * 0.36f, h * 0.44f, ink);
                if (icon == null) Block(h * 0.5f, w * 0.8f, h * 0.6f);
                else Words(w * 0.1f, h * 0.74f, w * 0.8f, h * 0.2f);
            } else {
                // Carta: um filete por dentro, o desenho no meio e o sinal nos dois cantos.
                var line = WallPage.Area(_ui.Root, w * 0.085f, w * 0.085f, w * 0.83f, h - w * 0.17f, Color.clear);
                ScreenUi.Round(line, w * 0.05f);
                line.style.borderLeftWidth = line.style.borderRightWidth = line.style.borderTopWidth = line.style.borderBottomWidth = w * 0.008f;
                line.style.borderLeftColor = line.style.borderRightColor = line.style.borderTopColor = line.style.borderBottomColor = new Color(ink.r, ink.g, ink.b, 0.55f);
                Icon(w * 0.5f, h * 0.42f, w * 0.52f, ink);
                Icon(w * 0.2f, w * 0.21f, w * 0.12f, ink);
                Icon(w * 0.8f, h - w * 0.21f, w * 0.12f, ink);
                if (icon == null) Block(h * 0.5f, w * 0.74f, h * 0.6f);
                else Words(w * 0.13f, h * 0.73f, w * 0.74f, w * 0.16f);
            }
        }

        private void Close() {
            if (_ui == null) return;
            _ui.Target = null;
            _ui.Dispose();
            _ui = null;
            RenderTexture.ReleaseTemporary(_sheet);
            _sheet = null;
        }

        private static void Drop(RenderTexture t) { if (t == null) return; t.Release(); Gone.Drop(t); }

        /// <summary>Sem selo no estúdio, nada fica na memória.</summary>
        public void Forget() {
            Close();
            _asked.Clear();
            foreach (var (_, image) in _done) Drop(image);
            _done.Clear();
        }

        public void Dispose() => Forget();
    }
}
