using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Os céus em imagem: oito feitos por código e as imagens do projeto do usuário.
    /// O escolhido ilumina o mapa ou o estúdio, conforme onde se está, e aparece nas esferas do Exterior.
    /// </summary>
    public static class Skies {
        /// <summary>Onde ficam os arquivos que o usuário adiciona.</summary>
        public const string Folder = "Assets/GodArtz/Céus";
        private const int Wide = 2048, SmallWide = 192, ReadWide = 64, ReadTall = 32;

        /// <summary>A luz medida na imagem. As cores já têm a força certa para o ambiente.</summary>
        internal struct Shine {
            public Color up, side, down, sun;
            /// <summary>De onde vem a luz mais forte, no espaço da imagem, e quanto ela se destaca do resto.</summary>
            public Vector3 from;
            public float force;
            /// <summary>Quanto clarear a imagem para ela ter o mesmo brilho médio das outras.</summary>
            public float gain;
        }

        private sealed class Own {
            public string name, note;
            public Color top, horizon, ground, cloud = Color.white, shade = Color.gray, sun = Color.white;
            public float around, height = 40f, power, disc = 1.2f, glow = 1f, cover, stars, seed;
            /// <summary>Força da luz com sombra que sai deste céu.</summary>
            public float cast = 1f;
            public (float around, float height, float wide, float tall, Color color)[] boxes;
        }

        private static Color C(int rgb, float power = 1f) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255) * Power(power);
        private static Color Power(float p) => new Color(p, p, p, 1f);

        private static readonly Own[] All = {
            new Own { name = "Dia claro", note = "Azul com poucas nuvens e sol alto", top = C(0x2F6FD0), horizon = C(0xBFDDF5), ground = C(0x6F6A62), shade = C(0xA9B7C9), sun = C(0xFFF3DC), around = 40f, height = 52f, power = 70f, glow = 0.22f, cover = 0.42f, seed = 3f },
            new Own { name = "Entardecer", note = "Sol baixo e nuvens laranja", top = C(0x3B4C93), horizon = C(0xFFA35C), ground = C(0x4A342E), cloud = C(0xFFB98A), shade = C(0x6B4A72), sun = C(0xFF9A4A), around = 35f, height = 9f, power = 45f, glow = 0.75f, cast = 0.85f, cover = 0.62f, seed = 11f },
            new Own { name = "Amanhecer", note = "Rosa e lilás, luz macia", top = C(0x8FA4E6), horizon = C(0xFFC9D6), ground = C(0x8C7480), cloud = C(0xFFE3EA), shade = C(0xB79CCB), sun = C(0xFFD3C2), around = -40f, height = 14f, power = 24f, glow = 0.7f, cast = 0.7f, cover = 0.55f, seed = 23f },
            new Own { name = "Hora azul", note = "Depois do pôr do sol, sem sol à vista", top = C(0x10235C), horizon = C(0x8E86B8), ground = C(0x1C2136), cloud = C(0x8A7FB0), shade = C(0x2B3768), sun = C(0xFFB089), around = 20f, height = 2f, power = 0f, cast = 0f, glow = 0f, cover = 0.45f, stars = 0.25f, seed = 31f },
            new Own { name = "Noite de lua", note = "Estrelas e uma lua fria", top = C(0x060C22), horizon = C(0x1D2C50), ground = C(0x0B101C), cloud = C(0x33446E), shade = C(0x0D1530), sun = C(0xBFD2FF), around = -30f, height = 45f, power = 9f, disc = 1.6f, glow = 0.5f, cast = 0.3f, cover = 0.35f, stars = 1f, seed = 43f },
            new Own { name = "Nublado", note = "Luz igual de todos os lados, quase sem sombra", top = C(0xB9C0C8), horizon = C(0xDFE3E6), ground = C(0x77797B), cloud = C(0xEDEFF1), shade = C(0xA4ABB3), around = 0f, height = 70f, power = 0f, cast = 0f, glow = 0f, cover = 1f, seed = 57f },
            new Own { name = "Caixas de luz", note = "Estúdio de fotos: reflexos limpos em metal e olhos", top = C(0x1A1A1D), horizon = C(0x2C2C30), ground = C(0x161618), glow = 0f, cast = 0.65f, boxes = new[] {
                (38f, 32f, 24f, 34f, C(0xFFF6EA, 5.5f)), (-52f, 20f, 16f, 40f, C(0xE8F1FF, 2.6f)), (178f, 26f, 60f, 9f, C(0xFFFFFF, 2f)), (0f, 82f, 40f, 12f, C(0xFFFFFF, 2f)) } },
            new Own { name = "Neon", note = "Faixas magenta e ciano no escuro", top = C(0x0B0618), horizon = C(0x241040), ground = C(0x0A0612), glow = 0f, cast = 0.4f, boxes = new[] {
                (62f, 12f, 5f, 48f, C(0xFF2FC8, 9f)), (-62f, 12f, 5f, 48f, C(0x22D3FF, 9f)), (180f, 40f, 70f, 3f, C(0x8A4BFF, 8f)), (110f, 0f, 3f, 40f, C(0xFF5A8A, 5f)), (-115f, 5f, 3f, 40f, C(0x3D7BFF, 6f)) } }
        };

        private static Material _maker;
        private static Texture _image;
        private static RenderTexture _made;
        private static readonly RenderTexture[] Small = new RenderTexture[8];
        private static Texture[] _user = Array.Empty<Texture>();
        private static Shine _shine;

        /// <summary>Um céu lembrado, para voltar a ele depois.</summary>
        internal struct Mark { public int own; public Texture file; }
        private static Mark _elsewhere = new Mark { own = -1 };

        internal static Mark Now => new Mark { own = Index, file = Index < 0 ? _image : null };
        internal static void Recall(Mark m) {
            if (m.own == Index && m.file == Now.file) return;
            if (m.own >= 0) Take(m.own); else Take(m.file);
        }
        /// <summary>O mapa e o estúdio têm cada um o seu céu: ao passar de um para o outro, trocam.</summary>
        internal static void Cross() {
            var here = Now;
            Recall(_elsewhere);
            _elsewhere = here;
        }

        public static int Count => All.Length;
        public static string NameOf(int i) => All[i].name;
        public static string NoteOf(int i) => All[i].note;
        /// <summary>O céu próprio em uso, ou -1.</summary>
        public static int Index { get; private set; } = -1;
        /// <summary>A imagem em uso, ou null.</summary>
        public static Texture Image => _image;
        public static string Name => Index >= 0 ? All[Index].name : _image != null ? _image.name : null;
        internal static Shine Light => _shine;

        /// <summary>As imagens de céu do projeto, na ordem em que o editor as achou.</summary>
        public static IReadOnlyList<Texture> User => _user;
        public static void Refresh() => _user = Studio.FindImages?.Invoke() ?? Array.Empty<Texture>();

        /// <summary>Este céu é o que se vê agora.</summary>
        public static bool Shows(int own) => own == Index && On;
        public static bool Shows(Texture t) => t != null && t == _image && On;
        private static bool On => _image != null && (Studio.Inside ? Studio.Look.back == StudioBack.Image : Lab.Look.mode == LabMode.Image);

        public static void Use(int own) {
            Take(own);
            Show();
        }

        private static void Take(int own) {
            Forget();
            Index = own;
            _made = new RenderTexture(Wide, Wide / 2, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = All[own].name, useMipMap = true, autoGenerateMips = true, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            Gone.Hold(_made);
            Draw(All[own], _made);
            _image = _made;
            _shine = Measure(_made, false);
            _shine.force = All[own].cast;
        }

        /// <summary>Uma imagem do projeto. Null tira o céu em imagem de onde se está.</summary>
        public static void Use(Texture t) {
            Take(t);
            if (t == null) {
                if (Studio.Look.back == StudioBack.Image) Studio.Look.back = StudioBack.Gradient;
                if (Lab.Look.mode == LabMode.Image) Lab.Look.mode = LabMode.Sky;
                return;
            }
            Show();
        }

        private static void Take(Texture t) {
            Forget();
            _image = t;
            if (t != null) _shine = Measure(t, true);
        }

        private static void Show() {
            if (Studio.Inside) Studio.Look.back = StudioBack.Image; else Lab.Look.mode = LabMode.Image;
            PlaySession.Current?.Walk?.Tell("Céu: " + Name);
        }

        /// <summary>O próximo da lista: primeiro os do Forge, depois os do projeto.</summary>
        public static void Next() {
            Refresh();
            var at = Index >= 0 ? Index : _image == null ? -1 : All.Length + Array.IndexOf(_user, _image);
            at = (at + 1) % (All.Length + _user.Length);
            if (at < All.Length) Use(at); else Use(_user[at - All.Length]);
        }

        /// <summary>Um quadro pequeno de cada céu próprio, para escolher pelo olho.</summary>
        internal static RenderTexture Preview(int own) {
            if (Small[own] == null) {
                Small[own] = new RenderTexture(SmallWide, SmallWide / 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Céu " + All[own].name, hideFlags = HideFlags.DontSave };
                Draw(All[own], Small[own]);
            }
            return Small[own];
        }

        private static Material Maker => _maker != null ? _maker : _maker = new Material(Shader.Find("Hidden/GodArtz/Forge/SkyMaker")) { hideFlags = HideFlags.DontSave };

        private static Vector3 Toward(float around, float height) => Quaternion.Euler(-height, around, 0f) * Vector3.forward;

        private static void Draw(Own s, RenderTexture to) {
            var m = Maker;
            m.SetVector("_Top", s.top.linear);
            m.SetVector("_Horizon", s.horizon.linear);
            m.SetVector("_Ground", s.ground.linear);
            m.SetVector("_Cloud", s.cloud.linear);
            m.SetVector("_Shade", s.shade.linear);
            Vector4 sun = s.sun.linear * s.power;
            m.SetVector("_SunColor", sun);
            var at = Toward(s.around, s.height);
            m.SetVector("_Sun", new Vector4(at.x, at.y, at.z, s.power > 0f ? s.disc * Mathf.Deg2Rad : -1f));
            m.SetVector("_Air", new Vector4(s.cover, s.stars, s.glow, s.seed));
            var where = new Vector4[6];
            var color = new Vector4[6];
            for (var i = 0; i < (s.boxes?.Length ?? 0); i++) {
                var b = s.boxes[i];
                where[i] = new Vector4(b.around, b.height, b.wide * 0.5f, b.tall * 0.5f) * Mathf.Deg2Rad;
                // A força passa de 1: a cor vai para linear antes de crescer.
                var most = Mathf.Max(1f, b.color.maxColorComponent);
                color[i] = (b.color / most).linear * most;
            }
            m.SetVectorArray("_BoxAt", where);
            m.SetVectorArray("_BoxColor", color);
            var before = RenderTexture.active;
            Graphics.Blit(null, to, m, 0);
            RenderTexture.active = before;
        }

        /// <summary>Lê a imagem bem pequena e tira dela a luz do ambiente e a direção do sol.</summary>
        /// <param name="even">Iguala o brilho: imagens de fora vêm com qualquer exposição.</param>
        private static Shine Measure(Texture t, bool even) {
            var small = RenderTexture.GetTemporary(ReadWide, ReadTall, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var cube = t is Cubemap;
            var m = Maker;
            if (cube) m.SetTexture("_Cube", t);
            m.SetVector("_Read", new Vector4(cube ? 1f : 0f, Mathf.Clamp(Mathf.Log(t.width / (cube ? 64f : 256f), 2f), 0f, Mathf.Max(0, t.mipmapCount - 1)), 0f, 0f));
            var before = RenderTexture.active;
            Graphics.Blit(cube ? null : t, small, m, 1);
            RenderTexture.active = small;
            var read = new Texture2D(ReadWide, ReadTall, TextureFormat.RGBAFloat, false, true);
            read.ReadPixels(new Rect(0f, 0f, ReadWide, ReadTall), 0, 0, false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);
            var p = read.GetPixels();
            Gone.Drop(read);

            Color up = Color.clear, side = Color.clear, down = Color.clear;
            float upBy = 0f, sideBy = 0f, downBy = 0f, top = 0f;
            for (var y = 0; y < ReadTall; y++) {
                var h = ((y + 0.5f) / ReadTall - 0.5f) * Mathf.PI;
                var size = Mathf.Cos(h);
                for (var x = 0; x < ReadWide; x++) {
                    var c = p[y * ReadWide + x];
                    if (h > 0f) top = Mathf.Max(top, c.grayscale);
                    // O sol não conta no ambiente: ele vira uma luz com sombra.
                    var most = c.maxColorComponent;
                    if (most > 2.5f) c *= 2.5f / most;
                    float a = Mathf.Max(0f, Mathf.Sin(h)) * size, b = Mathf.Cos(h) * Mathf.Cos(h) * size * (h > -0.15f ? 1f : 0.2f), d = Mathf.Max(0f, -Mathf.Sin(h)) * size;
                    up += c * a; upBy += a;
                    side += c * b; sideBy += b;
                    down += c * d; downBy += d;
                }
            }
            up /= upBy;
            side /= sideBy;
            down /= downBy;
            var from = Vector3.zero;
            var sun = Color.clear;
            for (var y = ReadTall / 2; y < ReadTall; y++)
                for (var x = 0; x < ReadWide; x++) {
                    var c = p[y * ReadWide + x];
                    if (top <= 0f || c.grayscale < top * 0.6f) continue;
                    float h = ((y + 0.5f) / ReadTall - 0.5f) * Mathf.PI, a = ((x + 0.5f) / ReadWide - 0.5f) * 2f * Mathf.PI;
                    from += new Vector3(Mathf.Sin(a) * Mathf.Cos(h), Mathf.Sin(h), Mathf.Cos(a) * Mathf.Cos(h)) * (c.grayscale * Mathf.Cos(h));
                    sun += c;
                }
            var mean = (up.grayscale + side.grayscale) * 0.5f;
            var s = new Shine { gain = even ? Mathf.Clamp(0.4f / Mathf.Max(0.001f, mean), 0.25f, 4f) : 1f };
            s.from = from.sqrMagnitude > 1e-6f ? from.normalized : Vector3.up;
            // Num céu todo igual a parte mais clara não é sol nenhum.
            s.force = Mathf.Clamp01((top / Mathf.Max(0.001f, mean) - 2f) / 10f);
            var paint = sun.maxColorComponent > 0f ? sun / sun.maxColorComponent : Color.white;
            s.sun = Color.Lerp(Color.white, paint, 0.75f).gamma;
            s.up = Flat(up * s.gain);
            s.side = Flat(side * s.gain);
            s.down = Flat(down * s.gain);
            return s;
        }

        private static Color Flat(Color c) {
            c = c.gamma;
            c.a = 1f;
            return c;
        }

        /// <summary>Uma direção da imagem no mundo, com o giro escolhido.</summary>
        internal static Vector3 Turned(Vector3 r, float turn) {
            float s = Mathf.Sin(turn * Mathf.Deg2Rad), k = Mathf.Cos(turn * Mathf.Deg2Rad);
            return new Vector3(r.x * k + r.z * s, r.y, -r.x * s + r.z * k);
        }

        private static void Forget() {
            _image = null;
            Index = -1;
            if (_made == null) return;
            _made.Release();
            Gone.Drop(_made);
            _made = null;
        }

        /// <summary>Apaga tudo o que foi feito aqui. As imagens do projeto não são tocadas.</summary>
        internal static void Release() {
            Forget();
            for (var i = 0; i < Small.Length; i++) {
                if (Small[i] == null) continue;
                Small[i].Release();
                Gone.Drop(Small[i]);
                Small[i] = null;
            }
            if (_maker != null) Gone.Drop(_maker);
            _maker = null;
            _user = Array.Empty<Texture>();
            _elsewhere = new Mark { own = -1 };
        }
    }
}
