using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using VRC.Dynamics;
using Bone = UnityEngine.HumanBodyBones;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    internal enum Verdict { Info, Good, Look, Bad }

    /// <summary>O resultado de um teste: a frase principal, as linhas e as fotos.</summary>
    internal sealed class CheckReport {
        public Verdict verdict = Verdict.Info;
        public string title = "", how = "";
        public readonly List<(string name, string text, Verdict verdict)> rows = new List<(string, string, Verdict)>();
        public readonly List<(RenderTexture image, string name, string note, Action click)> shots = new List<(RenderTexture, string, string, Action)>();

        public void Add(string name, string text, Verdict v = Verdict.Info) => rows.Add((name, text, v));

        public void Free() {
            foreach (var s in shots) {
                if (s.image == null) continue;
                s.image.Release();
                Object.Destroy(s.image);
            }
            shots.Clear();
        }
    }

    /// <summary>
    /// Os seis testes do provador. Todos usam um boneco, que é uma cópia do avatar com a física e os contatos dela;
    /// o avatar de quem anda não é tocado. Cada teste é uma sequência que anda um passo por quadro.
    /// </summary>
    internal sealed class Checks : IDisposable {
        public const int Count = 6;
        public static readonly string[] Names = { "Roupa em poses", "Física em movimento", "Luz difícil", "Altura e medidas", "Visto de longe", "Primeira pessoa" };
        public static readonly string[] Notes = {
            "Oito poses extremas, procurando roupa que entra no corpo", "Corre, para, gira e para, medindo cada PhysBone", "Escuro, luz forte e luz colorida",
            "Portas, assentos e régua", "Como os outros veem a 2, 5 e 15 metros", "Cabelo, chapéu e roupa na frente dos seus olhos"
        };
        private static readonly string[] Hard = { "Mãos na nuca", "Vitória", "Braços cruzados", "Reverência", "Agachado", "Abraçando os joelhos", "Ajoelhado", "Chute alto" };
        private const int Wide = 400, Tall = 300;

        private readonly PlaySession _session;
        private readonly LabSky _sky;
        private readonly Transform _room;
        private readonly CheckLens _lens;
        private readonly Dictionary<string, AnimationClip> _clips = new Dictionary<string, AnimationClip>();
        private readonly CheckReport[] _reports = new CheckReport[Count];
        private readonly Queue<int> _next = new Queue<int>();
        private PoseSculptor _sculptor;
        private FixedCopy _doll;
        private IEnumerator _job;
        private float _wait;
        private GameObject _marks, _lines;
        private Mesh _dots;
        private Material _ink, _rule;
        private string _body;
        private List<Skin> _skins;

        /// <summary>O teste em andamento, ou -1.</summary>
        public int Running { get; private set; } = -1;
        /// <summary>O que ele está fazendo agora.</summary>
        public string Step { get; private set; } = "";
        public bool HasDoll => _doll != null && _doll.Alive;
        public CheckReport this[int test] => _reports[test];
        /// <summary>O teste que acabou por último, para o painel abrir.</summary>
        public Action<int> Done;

        public Checks(PlaySession session, LabSky sky, Transform parent, Transform room) {
            _session = session;
            _sky = sky;
            _room = room;
            _lens = new CheckLens(parent);
        }

        // Fila -----------------------------------------------------------------------

        public void Ask(int test) { if (Running != test && !_next.Contains(test)) _next.Enqueue(test); }
        public void AskAll() { for (var i = 0; i < Count; i++) Ask(i); }
        public bool Waits(int test) => _next.Contains(test);

        /// <summary>Para o que estiver fazendo e esquece a fila. O boneco fica.</summary>
        public void Stop() {
            _next.Clear();
            End();
        }

        private void End() {
            (_job as IDisposable)?.Dispose();
            _job = null;
            Running = -1;
            Step = "";
            _wait = 0f;
        }

        /// <summary>Tira o boneco e as marcas. Os resultados continuam no painel.</summary>
        public void Remove() {
            Stop();
            Unmark();
            if (_lines != null) Object.Destroy(_lines);
            _lines = null;
            _skins = null;
            if (_doll != null && _doll.Alive) FixedCopies.Remove(_doll);
            _doll = null;
        }

        /// <summary>Antes das cópias: aqui os ossos do boneco ainda estão como a física os deixou no quadro anterior.</summary>
        public void Tick(float dt) {
            if (_job == null) {
                if (_next.Count == 0) return;
                Running = _next.Dequeue();
                _job = Run(Running);
            }
            // Alguém apagou a cópia no meio do teste.
            if (_doll != null && !_doll.Alive) {
                _doll = null;
                var cut = Running;
                Stop();
                Put(cut, new CheckReport { verdict = Verdict.Info, title = "O boneco foi apagado no meio do teste" });
                return;
            }
            if ((_wait -= dt) > 0f) return;
            _wait = 0f;
            var test = Running;
            try {
                if (_job.MoveNext()) {
                    if (_job.Current is float s) _wait = s;
                    return;
                }
            } catch (Exception e) {
                Debug.LogException(e);
                Put(test, new CheckReport { verdict = Verdict.Info, title = "O teste não pôde terminar: " + e.Message });
            }
            End();
            Done?.Invoke(test);
        }

        private void Put(int test, CheckReport r) {
            _reports[test]?.Free();
            _reports[test] = r;
        }

        private IEnumerator Run(int test) {
            Unmark();
            if (_lines != null) _lines.SetActive(false);
            Step = "Chamando o boneco";
            // Um quadro para a frase aparecer antes da cópia, que prende o seguinte.
            yield return 0.1f;
            if (!HasDoll) {
                _skins = null;
                _doll = FixedCopies.Make(_session, "Boneco do provador", _room.TransformPoint(TestRoom.Doll), Front);
                if (_doll == null) {
                    Put(test, new CheckReport { title = FixedCopies.Note });
                    yield break;
                }
                yield return 0.3f;
            }
            Home();
            var r = new CheckReport();
            var work = test switch { 0 => Fit(r), 1 => Sway(r), 2 => Light(r), 3 => Size(r), 4 => Far(r), _ => Eyes(r) };
            var whole = false;
            try {
                while (work.MoveNext()) yield return work.Current;
                whole = true;
            } finally {
                (work as IDisposable)?.Dispose();
                // Parado no meio, o resultado de antes continua valendo.
                if (whole) Put(test, r); else r.Free();
            }
        }

        // Boneco ---------------------------------------------------------------------

        /// <summary>De frente para quem chega.</summary>
        private Quaternion Front => _room.rotation * Quaternion.Euler(0f, -90f, 0f);
        private Transform Doll => _doll.Avatar.transform;
        /// <summary>1 num avatar de altura comum.</summary>
        private float Scale => Mathf.Clamp(_doll.Session.Body.EyeHeight / 1.4f, 0.2f, 4f);
        private bool Human => _session.Rig.animator.isHuman;

        private void Home() => Doll.SetPositionAndRotation(_room.TransformPoint(TestRoom.Doll), Front);

        /// <summary>De pé, com as animações do próprio avatar.</summary>
        private void Alive(float speed = 0f) {
            if (!_doll.Looping || _doll.State.StartsWith("No estúdio")) _doll.Loop(null);
            _doll.Session.Body.SetVelocity(0f, speed);
            var p = _doll.Params;
            p.Set(BuiltinParams.Grounded, 1f, "Provador");
            p.Set(BuiltinParams.Upright, 1f, "Provador");
        }

        private void Strike(string pose) {
            _sculptor ??= new PoseSculptor(_session.Rig.animator, _session.EyesFromHead * (_session.Body.EyeHeight / _session.Body.DefaultEyeHeight));
            if (!_clips.TryGetValue(pose, out var clip)) {
                var r = PoseBook.All.FirstOrDefault(p => p.name == pose);
                _clips[pose] = clip = _sculptor.Bake("Forge · " + pose, 4f, 8, r != null ? r.shape : (_, __) => { });
            }
            _doll.Stage(clip, pose, false, null, null);
        }

        /// <summary>De pé e quieto, para medir: na pose relaxada, ou como estiver num avatar que não é humanoide.</summary>
        private void Stand() { if (Human) Strike("Relaxado"); else Alive(); }

        private RenderTexture Picture(int wide = Wide, int tall = Tall) =>
            new RenderTexture(wide, tall, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Foto do provador", hideFlags = HideFlags.DontSave };

        /// <summary>Uma foto do corpo inteiro, de um lado escolhido.</summary>
        private void Frame(Bounds b, float around, float fov = 32f) {
            var half = Mathf.Max(b.extents.y, new Vector2(b.extents.x, b.extents.z).magnitude * 0.75f) * 1.08f;
            var far = half / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            _lens.Aim(b.center + Doll.rotation * Quaternion.Euler(-8f, around, 0f) * Vector3.forward * far, b.center, fov);
        }

        // Peças ----------------------------------------------------------------------

        private sealed class Skin {
            public SkinnedMeshRenderer from;
            public string name;
            /// <summary>Quantas partes do corpo ela cobre, e quanto dela é da cabeça.</summary>
            public int parts;
            public float head;
        }

        private List<Skin> Skins() {
            if (_skins != null) return _skins;
            var a = _doll.Session.Rig.animator;
            var human = new Dictionary<Transform, Bone>();
            for (var b = Bone.Hips; b < Bone.LastBone; b++) if (a.GetBoneTransform(b) is Transform t && t != null) human[t] = b;
            var all = new List<Skin>();
            foreach (var r in Doll.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
                var m = r.sharedMesh;
                if (m == null || !m.isReadable || m.vertexCount == 0) continue;
                var bones = r.bones;
                var of = new int[bones.Length];
                for (var i = 0; i < of.Length; i++) {
                    of[i] = -1;
                    for (var t = bones[i]; t != null && t != a.transform; t = t.parent) if (human.TryGetValue(t, out var b)) { of[i] = (int)b; break; }
                }
                var count = new int[(int)Bone.LastBone];
                var whole = 0;
                foreach (var w in m.boneWeights) {
                    if (w.boneIndex0 >= of.Length || of[w.boneIndex0] < 0) continue;
                    whole++;
                    count[of[w.boneIndex0]]++;
                }
                if (whole == 0) continue;
                all.Add(new Skin { from = r, name = r.name, parts = count.Count(n => n > 0), head = (count[(int)Bone.Head] + count[(int)Bone.Jaw] + count[(int)Bone.LeftEye] + count[(int)Bone.RightEye]) / (float)whole });
            }
            return _skins = all;
        }

        private static bool Seen(Renderer r) => r != null && r.enabled && r.gameObject.activeInHierarchy && !r.forceRenderingOff;

        private static int Bodily(Skin s) {
            var n = s.name.ToLowerInvariant();
            var named = n == "body" || n.StartsWith("body") || n.Contains("corpo") || n.Contains("body_base") || n.Contains("素体");
            // O rosto de muitos avatares também se chama Body: sem mãos e pés não é o corpo.
            return s.parts + (named && s.parts > 12 ? 60 : 0);
        }

        private List<Skin> Bodies() => Skins().Where(s => Seen(s.from) && s.head < 0.6f).OrderByDescending(Bodily).ToList();

        /// <summary>A peça usada como corpo no teste de roupa, ou null antes do primeiro teste.</summary>
        public string Body => _body;

        /// <summary>Passa a usar a próxima peça como corpo e refaz o teste.</summary>
        public void NextBody() {
            if (!HasDoll) return;
            var all = Bodies();
            if (all.Count == 0) return;
            _body = all[(all.FindIndex(s => s.name == _body) + 1) % all.Count].name;
            Ask(0);
        }

        private static Vector3[] Points(SkinnedMeshRenderer r, Mesh into) {
            r.BakeMesh(into, true);
            var v = into.vertices;
            var m = r.transform.localToWorldMatrix;
            for (var i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
            return v;
        }

        private static Bounds Around(Vector3[] v) {
            var b = new Bounds(v[0], Vector3.zero);
            foreach (var p in v) b.Encapsulate(p);
            return b;
        }

        // 1. Roupa -------------------------------------------------------------------

        private IEnumerator Fit(CheckReport r) {
            r.how = "Conta os pontos da roupa que cobriam a pele e, na pose, foram parar dentro dela. É uma estimativa: a palavra final é do olho.";
            if (!Human) { r.title = "Só funciona em avatar humanoide"; yield break; }
            var bodies = Bodies();
            var body = bodies.Find(s => s.name == _body) ?? bodies.FirstOrDefault();
            if (body == null) { r.title = "Não achei a malha do corpo"; yield break; }
            _body = body.name;
            var cloth = Skins().Where(s => s != body && Seen(s.from) && s.head < 0.5f && s.from.sharedMesh.vertexCount > 20).ToList();
            var mesh = new Mesh();
            var pictures = new List<(RenderTexture image, string pose, float part, float deep, Vector3[] marks)>();
            var kept = false;
            try {
                Step = "Medindo parado";
                Strike("T");
                yield return 1.2f;
                var size = Scale;
                var tris = body.from.sharedMesh.triangles;
                var rest = Points(body.from, mesh);
                var parked = new Vector3[cloth.Count][];
                for (var i = 0; i < cloth.Count; i++) {
                    // Uma peça muito densa é medida por amostra: o resultado é uma porcentagem.
                    parked[i] = Sample(Points(cloth[i].from, mesh));
                    yield return 0f;
                }
                ClothMap map = null;
                var ties = new int[cloth.Count][];
                var job = Task.Run(() => {
                    map = new ClothMap(rest, tris, size);
                    var skin = map.Of(rest);
                    for (var i = 0; i < ties.Length; i++) ties[i] = map.Tie(skin, parked[i]);
                });
                while (!job.IsCompleted) yield return 0f;
                if (job.IsFaulted) throw job.Exception.InnerException;
                // Menos que isso é uma peça que não encosta na pele, como cauda e asas.
                var worn = Enumerable.Range(0, cloth.Count).Where(i => ties[i].Count(t => t >= 0) >= 30).ToArray();
                if (worn.Length == 0) {
                    r.title = "Não achei roupa separada do corpo";
                    r.Add("Corpo usado", body.name);
                    yield break;
                }
                var worst = new (float part, float deep, string pose)[cloth.Count];
                for (var k = 0; k < Hard.Length; k++) {
                    Step = $"Pose {k + 1} de {Hard.Length}: {Hard[k]}";
                    Strike(Hard[k]);
                    // A saia e o casaco com física levam um instante para assentar.
                    yield return 1.1f;
                    var now = Points(body.from, mesh);
                    var hung = new Vector3[cloth.Count][];
                    foreach (var i in worn) hung[i] = Sample(Points(cloth[i].from, mesh));
                    var sunk = new ClothMap.Sunk[cloth.Count];
                    job = Task.Run(() => {
                        var skin = map.Of(now);
                        foreach (var i in worn) sunk[i] = map.Sinks(skin, hung[i], ties[i]);
                    });
                    while (!job.IsCompleted) yield return 0f;
                    if (job.IsFaulted) throw job.Exception.InnerException;
                    var spots = new List<Vector3>();
                    var top = 0f;
                    var deep = 0f;
                    foreach (var i in worn) {
                        spots.AddRange(sunk[i].spots);
                        deep = Mathf.Max(deep, sunk[i].deep);
                        top = Mathf.Max(top, sunk[i].Part);
                        if (sunk[i].Part > worst[i].part) worst[i] = (sunk[i].Part, sunk[i].deep, Hard[k]);
                    }
                    var local = spots.Select(Doll.InverseTransformPoint).ToArray();
                    Mark(local);
                    Frame(Whole(), 28f);
                    var shot = Picture();
                    _lens.Take(Doll.gameObject, shot);
                    pictures.Add((shot, Hard[k], top, deep, local));
                    yield return 0f;
                    Unmark();
                }
                var bad = 0;
                foreach (var i in worn.OrderByDescending(i => worst[i].part)) {
                    var w = worst[i];
                    var v = w.part < 0.01f ? Verdict.Good : w.part < 0.05f ? Verdict.Look : Verdict.Bad;
                    if (v != Verdict.Good) bad++;
                    r.Add(cloth[i].name, v == Verdict.Good ? "não entra no corpo em nenhuma pose" : $"{Percent(w.part)} entra no corpo · até {Mathf.RoundToInt(w.deep * 1000f)} mm · pior em {w.pose}", v);
                }
                r.verdict = r.rows.Max(x => x.verdict);
                r.title = bad == 0 ? $"Nenhuma das {worn.Length} peças entra no corpo" : $"{bad} de {worn.Length} peças entram no corpo em alguma pose";
                foreach (var p in pictures.OrderByDescending(p => p.part).ToArray()) {
                    if (r.shots.Count == 5) { p.image.Release(); Object.Destroy(p.image); continue; }
                    var show = p;
                    r.shots.Add((p.image, p.pose, p.part < 0.01f ? "sem problema" : $"{Percent(p.part)} · {Mathf.RoundToInt(p.deep * 1000f)} mm", () => Show(show.pose, show.marks)));
                }
                kept = true;
                // Fica na pior pose, para olhar em volta dele.
                Show(pictures.OrderByDescending(p => p.part).First().pose, pictures.OrderByDescending(p => p.part).First().marks);
            } finally {
                Object.Destroy(mesh);
                if (!kept) foreach (var p in pictures) if (p.image != null) { p.image.Release(); Object.Destroy(p.image); }
            }
        }

        private static Vector3[] Sample(Vector3[] v) {
            const int most = 9000;
            var step = v.Length / most + 1;
            if (step == 1) return v;
            var few = new Vector3[(v.Length + step - 1) / step];
            for (var i = 0; i < few.Length; i++) few[i] = v[i * step];
            return few;
        }

        /// <summary>Põe o boneco numa das poses do teste, com os pontos amarelos onde a roupa entrou.</summary>
        private void Show(string pose, Vector3[] marks) {
            if (!HasDoll) return;
            Home();
            Strike(pose);
            Mark(marks);
        }

        private void Unmark() { if (_marks != null) _marks.SetActive(false); }

        private void Mark(Vector3[] at) {
            if (at.Length == 0) { Unmark(); return; }
            if (_ink == null) {
                _ink = new Material(Shader.Find("Hidden/Internal-Colored")) { color = new Color(1f, 0.92f, 0.1f) };
                // Por cima de tudo: o ponto está dentro do corpo e não apareceria.
                _ink.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
                _ink.SetInt("_ZWrite", 0);
                _ink.renderQueue = 4000;
                _dots = new Mesh();
            }
            if (_marks == null) {
                _marks = new GameObject("Pontos do provador", typeof(MeshFilter), typeof(MeshRenderer));
                _marks.GetComponent<MeshRenderer>().sharedMaterial = _ink;
                _marks.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _marks.GetComponent<MeshFilter>().sharedMesh = _dots;
                _marks.transform.SetParent(Doll, false);
            }
            const int most = 2500;
            var step = at.Length / most + 1;
            var size = 0.0035f * Scale / Mathf.Max(0.0001f, Doll.lossyScale.x);
            var arms = new[] { Vector3.up, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.down };
            var faces = new[] { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };
            var points = new List<Vector3>();
            var tris = new List<int>();
            for (var i = 0; i < at.Length; i += step) {
                var first = points.Count;
                foreach (var a in arms) points.Add(at[i] + a * size);
                foreach (var f in faces) tris.Add(first + f);
            }
            _dots.Clear();
            _dots.SetVertices(points);
            _dots.SetTriangles(tris, 0);
            _dots.RecalculateBounds();
            _marks.SetActive(true);
        }

        // 2. Física --------------------------------------------------------------------

        private sealed class Chain {
            public string name;
            public Transform root;
            public readonly List<Transform> tips = new List<Transform>();
            public Vector3[] rest;
            public float run, spin, settle;
            public bool lost;
            /// <summary>Hora e desvio de cada quadro desde a última parada.</summary>
            public readonly List<(float at, Vector3[] way)> stop = new List<(float, Vector3[])>();

            public Vector3[] Read() {
                var turn = Quaternion.Inverse(root.parent != null ? root.parent.rotation : Quaternion.identity);
                var v = new Vector3[tips.Count];
                for (var i = 0; i < v.Length; i++) v[i] = tips[i] == root ? turn * root.up : turn * (tips[i].position - root.position).normalized;
                return v;
            }

            public static float Apart(Vector3[] a, Vector3[] b) {
                var most = 0f;
                for (var i = 0; i < a.Length; i++) most = Mathf.Max(most, Vector3.Angle(a[i], b[i]));
                return most;
            }

            /// <summary>Quanto demorou, depois de parar, para ficar a menos de 3 graus de onde descansa.</summary>
            public void Close() {
                if (stop.Count == 0) return;
                var end = stop[stop.Count - 1].way;
                for (var i = stop.Count - 1; i >= 0; i--) if (Apart(stop[i].way, end) > 3f) { settle = Mathf.Max(settle, stop[i].at); break; }
                stop.Clear();
            }
        }

        private IEnumerator Sway(CheckReport r) {
            r.how = "O boneco corre a 4 m/s, para, gira duas voltas e para. O ângulo é o quanto a ponta sai do lugar de descanso.";
            const float speed = 4f, rest = 3f, spin = 1.2f;
            Step = "Esperando a física assentar";
            Alive();
            var along = _room.TransformVector(TestRoom.DollEnd - TestRoom.Doll);
            var ahead = Quaternion.LookRotation(along);
            Doll.rotation = ahead;
            yield return 1.6f;
            var chains = new List<Chain>();
            foreach (var b in Doll.GetComponentsInChildren<VRCPhysBoneBase>()) {
                if (!b.isActiveAndEnabled || b.bones == null || b.bones.Count == 0) continue;
                var c = new Chain { root = b.GetRootTransform() };
                c.name = c.root.name;
                foreach (var part in b.bones) if (part.transform != null && part.childCount == 0 && c.tips.Count < 6) c.tips.Add(part.transform);
                if (c.tips.Count == 0) c.tips.Add(c.root);
                // Vários rabichos saindo do mesmo osso: cada ponta conta a partir dele.
                c.rest = c.Read();
                chains.Add(c);
            }
            if (chains.Count == 0) {
                r.title = "Este avatar não tem PhysBone ligado agora";
                yield break;
            }
            void Read(bool spinning, float since) {
                foreach (var c in chains) {
                    if (c.root == null) continue;
                    var way = c.Read();
                    var off = Chain.Apart(way, c.rest);
                    if (float.IsNaN(off)) { c.lost = true; continue; }
                    if (spinning) c.spin = Mathf.Max(c.spin, off); else c.run = Mathf.Max(c.run, off);
                    if (since >= 0f) c.stop.Add((since, way));
                }
            }
            void Close() { foreach (var c in chains) c.Close(); }
            var tall = Mathf.Max(0.2f, Whole().max.y - Doll.position.y);
            void Snap(string name, string note) {
                Frame(new Bounds(Doll.position + Vector3.up * tall * 0.5f, new Vector3(tall * 0.7f, tall, tall * 0.7f)), 90f);
                var t = Picture();
                _lens.Take(Doll.gameObject, t);
                r.shots.Add((t, name, note, null));
            }
            var from = Doll.position;
            var goal = from + along;
            Step = "Correndo";
            var t = 0f;
            var shot = false;
            for (var far = along.magnitude; t < far / speed; t += Time.deltaTime) {
                Alive(speed);
                Doll.position = from + along.normalized * (t * speed);
                Read(false, -1f);
                if (!shot && t > far / speed * 0.7f) { shot = true; Snap("Correndo", "4 m/s"); }
                yield return 0f;
            }
            Step = "Parou: medindo quanto demora a assentar";
            Doll.position = goal;
            shot = false;
            for (t = 0f; t < rest; t += Time.deltaTime) {
                Alive();
                Read(false, t);
                if (!shot && t > 0.12f) { shot = true; Snap("Parou", "um instante depois"); }
                yield return 0f;
            }
            Close();
            Step = "Girando";
            shot = false;
            for (t = 0f; t < spin; t += Time.deltaTime) {
                Doll.rotation = ahead * Quaternion.Euler(0f, 720f * t / spin, 0f);
                Read(true, -1f);
                if (!shot && t > spin * 0.6f) { shot = true; Snap("Girando", "2 voltas em 1,2 s"); }
                yield return 0f;
            }
            Doll.rotation = ahead;
            Step = "Parou de girar";
            for (t = 0f; t < rest; t += Time.deltaTime) {
                Read(true, t);
                yield return 0f;
            }
            Close();
            Snap("Depois", "assentado");
            Home();

            var rows = new List<(string name, string text, Verdict v, float rank)>();
            foreach (var g in chains.GroupBy(c => c.name)) {
                var lost = g.Any(c => c.lost || c.root == null);
                float run = g.Max(c => c.run), turn = g.Max(c => c.spin), settle = g.Max(c => c.settle), most = Mathf.Max(run, turn);
                var v = Verdict.Good;
                var note = "";
                if (lost) { v = Verdict.Bad; note = " · a posição se perdeu"; }
                else if (most > 120f) { v = Verdict.Bad; note = " · vira para o lado contrário"; }
                else if (settle > rest - 0.25f) { v = Verdict.Look; note = " · ainda balança depois de 3 s"; }
                else if (most > 80f) { v = Verdict.Look; note = " · balanço grande"; }
                else if (most < 1.5f) { v = Verdict.Look; note = " · quase não mexe"; }
                rows.Add((g.Key, $"corre {Mathf.RoundToInt(run)}° · gira {Mathf.RoundToInt(turn)}° · assenta em {settle:0.0} s".Replace('.', ',') + note, v, (int)v * 1000f + most));
            }
            rows.Sort((a, b) => b.rank.CompareTo(a.rank));
            foreach (var x in rows) r.Add(x.name, x.text, x.v);
            var odd = rows.Count(x => x.v != Verdict.Good);
            r.verdict = rows.Max(x => x.v);
            r.title = odd == 0 ? $"Os {chains.Count} PhysBones balançam e voltam bem" : $"{odd} de {rows.Count} grupos de PhysBone pedem um olhar";
        }

        // 3. Luz -----------------------------------------------------------------------

        private IEnumerator Light(CheckReport r) {
            r.how = "Cada foto é tirada com uma luz própria, montada só para ela. A luz do mapa volta na mesma hora.";
            Step = "Preparando";
            Stand();
            yield return 0.9f;
            var seen = new (Color mean, float bright, float spread, float burnt)[5];
            var names = new[] { "Neutra", "Escura", "Forte", "Vermelha", "Azul" };
            var front = Doll.rotation;
            var bounds = Whole();
            for (var i = 0; i < names.Length; i++) {
                Step = "Luz " + names[i].ToLowerInvariant();
                var k = i;
                var shot = Picture();
                r.shots.Add((shot, names[i], "", null));
                var (around, sun, power) = i switch {
                    1 => (new Color(0.035f, 0.035f, 0.04f), Color.black, 0f),
                    2 => (new Color(0.95f, 0.95f, 0.95f), Color.white, 1.6f),
                    3 => (new Color(0.3f, 0.02f, 0.02f), new Color(1f, 0.05f, 0.05f), 1f),
                    4 => (new Color(0.02f, 0.04f, 0.3f), new Color(0.05f, 0.12f, 1f), 1f),
                    _ => (new Color(0.5f, 0.5f, 0.5f), Color.white, 0.75f)
                };
                _sky.Strike(around, sun, power, front * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(35f, 25f, 0f), () => {
                    Frame(bounds, 12f);
                    seen[k] = _lens.Measure(Doll.gameObject, Wide, Tall, shot).Read();
                });
                yield return 0.1f;
            }
            string Bright(int i) => "brilho " + Percent(seen[i].bright);
            var dark = seen[0].bright > 0.001f ? seen[1].bright / seen[0].bright : 0f;
            var glows = seen[1].bright > 0.12f && dark > 0.5f;
            r.Add("Luz neutra", Bright(0) + (seen[0].bright < 0.1f ? " · avatar bem escuro" : seen[0].bright > 0.8f ? " · avatar bem claro" : ""), Verdict.Info);
            r.Add("Luz escura", Bright(1) + (glows ? " · não escurece com o lugar: parece aceso" : seen[1].bright < 0.02f ? " · some no escuro" : " · escurece com o lugar"), glows ? Verdict.Bad : seen[1].bright < 0.02f ? Verdict.Look : Verdict.Good);
            var burnt = seen[2].burnt;
            r.Add("Luz forte", $"{Percent(burnt)} vira branco puro" + (burnt > 0.08f ? " · perde detalhe" : ""), burnt > 0.25f ? Verdict.Bad : burnt > 0.08f ? Verdict.Look : Verdict.Good);
            void Tint(int i, string name, Func<Color, float> main, Func<Color, float> other) {
                // Quanto a mistura das cores andou para a da luz: 0 não andou, 1 ficou só ela.
                float before = main(seen[0].mean) / Mathf.Max(1e-5f, main(seen[0].mean) + other(seen[0].mean)), after = main(seen[i].mean) / Mathf.Max(1e-5f, main(seen[i].mean) + other(seen[i].mean));
                var took = Mathf.Clamp01((after - before) / Mathf.Max(0.05f, 1f - before));
                r.Add("Luz " + name, $"pega {Percent(took)} da cor" + (took < 0.25f ? " · destoa do lugar" : took < 0.55f ? " · pega pouco" : " · combina com o lugar"), took < 0.25f ? Verdict.Bad : took < 0.55f ? Verdict.Look : Verdict.Good);
            }
            Tint(3, "vermelha", c => c.r, c => (c.g + c.b) * 0.5f);
            Tint(4, "azul", c => c.b, c => (c.r + c.g) * 0.5f);
            for (var i = 0; i < r.shots.Count; i++) r.shots[i] = (r.shots[i].image, r.shots[i].name, Bright(i), null);
            r.verdict = r.rows.Where(x => x.verdict != Verdict.Info).Max(x => x.verdict);
            var worst = r.rows.First(x => x.verdict == r.verdict);
            r.title = r.verdict == Verdict.Good ? "O avatar acompanha a luz do lugar" : worst.name + ": " + worst.text;
        }

        /// <summary>O volume que o boneco ocupa agora, medido nas malhas.</summary>
        private Bounds Whole() => Measure(out _, out _);

        private Bounds Measure(out string tallest, out float wide) {
            var mesh = new Mesh();
            var all = new Bounds();
            var any = false;
            var top = float.MinValue;
            tallest = "";
            var side = Doll.right;
            float left = 0f, right = 0f;
            foreach (var r in Doll.GetComponentsInChildren<Renderer>()) {
                if (!Seen(r) || r.gameObject == _marks) continue;
                Vector3[] v;
                if (r is SkinnedMeshRenderer s) {
                    if (s.sharedMesh == null) continue;
                    v = Points(s, mesh);
                } else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null) {
                    var b = f.sharedMesh.bounds;
                    v = new Vector3[8];
                    for (var i = 0; i < 8; i++) v[i] = r.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 2) * 2 - 1)));
                } else continue;
                if (v.Length == 0) continue;
                var box = Around(v);
                foreach (var p in v) {
                    var x = Vector3.Dot(p - Doll.position, side);
                    left = Mathf.Min(left, x);
                    right = Mathf.Max(right, x);
                }
                if (!any) all = box; else all.Encapsulate(box);
                any = true;
                if (box.max.y <= top) continue;
                top = box.max.y;
                tallest = r.name;
            }
            Object.Destroy(mesh);
            wide = right - left;
            return any ? all : new Bounds(Doll.position + Vector3.up * 0.7f, Vector3.one);
        }

        // 4. Altura ---------------------------------------------------------------------

        private IEnumerator Size(CheckReport r) {
            r.how = "Medido de pé, na pose relaxada. As portas e os assentos deste teste existem aqui no provador: entre e sente para ver.";
            Step = "Medindo";
            Stand();
            yield return 1f;
            var b = Measure(out var tallest, out var wide);
            var ground = Doll.position.y;
            float eye = _doll.Session.Body.EyeHeight, top = b.max.y - ground, head = eye * 1.08f;
            r.Add("Olhos", $"{TestRoom.Metres(eye)} · como uma pessoa de {TestRoom.Metres(head)}");
            r.Add("Ponto mais alto", $"{TestRoom.Metres(top)} · na peça {tallest}");
            r.Add("Largura", $"{TestRoom.Metres(wide)} · as portas têm {TestRoom.Metres(0.9f)}", wide < 0.9f ? Verdict.Good : Verdict.Look);
            var stuck = 0;
            foreach (var h in TestRoom.Doors) {
                var v = top <= h ? Verdict.Good : head <= h ? Verdict.Look : Verdict.Bad;
                if (v == Verdict.Bad) stuck++;
                r.Add("Porta de " + TestRoom.Metres(h), v == Verdict.Good ? $"passa, sobram {Cm(h - top)}" : v == Verdict.Look ? $"o corpo passa, mas {Cm(top - h)} atravessam a verga" : $"não passa de pé, faltam {Cm(head - h)}", v);
            }
            if (Human) {
                var a = _doll.Session.Rig.animator;
                Transform knee = a.GetBoneTransform(Bone.LeftLowerLeg), foot = a.GetBoneTransform(Bone.LeftFoot);
                var leg = Vector3.Distance(knee.position, foot.position) + Mathf.Max(0f, foot.position.y - ground);
                foreach (var h in TestRoom.Seats) {
                    var gap = h - leg;
                    r.Add("Assento de " + Mathf.RoundToInt(h * 100f) + " cm", Mathf.Abs(gap) < 0.05f ? "os pés alcançam o chão" : gap > 0f ? $"os pés ficam {Cm(gap)} no ar" : $"os joelhos sobem {Cm(-gap)}", Mathf.Abs(gap) < 0.12f ? Verdict.Good : Verdict.Look);
                }
            }
            // As duas alturas viram linhas entre o boneco e a régua.
            if (_lines == null) {
                _lines = new GameObject("Alturas");
                _lines.transform.SetParent(_room, false);
                if (_rule == null) _rule = new Material(Shader.Find("Unlit/Color")) { color = WallPage.Red };
                for (var i = 0; i < 2; i++) {
                    var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(t.GetComponent<Collider>());
                    t.transform.SetParent(_lines.transform, false);
                    t.GetComponent<Renderer>().sharedMaterial = _rule;
                    t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            for (var i = 0; i < 2; i++) {
                var t = _lines.transform.GetChild(i);
                t.localPosition = TestRoom.Doll + new Vector3(0.7f, i == 0 ? eye : top, 0.25f);
                t.localScale = new Vector3(0.01f, 0.012f, 1.5f);
            }
            _lines.SetActive(true);
            foreach (var (name, around) in new[] { ("Frente", 0f), ("Lado", 90f), ("Costas", 180f) }) {
                Frame(b, around);
                var shot = Picture();
                _lens.Take(Doll.gameObject, shot);
                r.shots.Add((shot, name, name == "Lado" ? "fundo " + TestRoom.Metres(Depth(b)) : name == "Frente" ? "alto " + TestRoom.Metres(top) : "", null));
                yield return 0f;
            }
            var small = eye < 0.6f;
            var big = top > 2.2f;
            r.verdict = stuck > 0 || small || big ? Verdict.Look : Verdict.Good;
            r.title = big ? $"Avatar alto: {TestRoom.Metres(top)} até o ponto mais alto" : small ? $"Avatar pequeno: olhos a {TestRoom.Metres(eye)}" : stuck > 0 ? $"Não passa de pé em {stuck} das {TestRoom.Doors.Length} portas" : (eye < 1.15f ? "Avatar baixo: " : "Tamanho comum: ") + TestRoom.Metres(top) + ", passa em todas as portas";
        }

        /// <summary>De frente a trás: o boneco está virado para um dos eixos da sala.</summary>
        private float Depth(Bounds b) {
            var f = Doll.forward;
            return Mathf.Abs(f.x) * b.size.x + Mathf.Abs(f.z) * b.size.z;
        }

        private static string Cm(float m) => Mathf.Max(1, Mathf.RoundToInt(m * 100f)) + " cm";
        private static string Percent(float v) => (v * 100f).ToString(v < 0.1f ? "0.0" : "0").Replace('.', ',') + "%";

        // 5. De longe --------------------------------------------------------------------

        private IEnumerator Far(CheckReport r) {
            r.how = "Uma tela de 1080 linhas com 60° de vista, como a do jogo no computador. A foto é o pedaço da tela, sem suavizar.";
            Step = "Preparando";
            Stand();
            yield return 0.9f;
            const int tall = 1080, wide = 900;
            var eye = _doll.Session.Body.EyeHeight;
            var from = Doll.position + Vector3.up * eye;
            var ahead = Doll.forward;
            // O rosto de queixo a testa, pelas medidas do próprio avatar.
            var face = eye * 0.12f;
            if (Human) {
                _sculptor ??= new PoseSculptor(_session.Rig.animator, _session.EyesFromHead * (_session.Body.EyeHeight / _session.Body.DefaultEyeHeight));
                face = _sculptor.Eyes.y - _sculptor.Chin + _sculptor.Skull * 0.6f;
            }
            var front = Doll.rotation;
            var worst = Verdict.Good;
            foreach (var far in new[] { 2f, 5f, 15f }) {
                Step = $"A {far:0} metros";
                CheckPhoto photo = null;
                _sky.Strike(new Color(0.5f, 0.5f, 0.5f), Color.white, 0.75f, front * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(35f, 25f, 0f), () => {
                    _lens.Aim(from + ahead * far, from, 60f);
                    photo = _lens.Measure(Doll.gameObject, wide, tall);
                });
                yield return 0f;
                var box = photo.Box;
                var pixels = tall / (2f * far * Mathf.Tan(30f * Mathf.Deg2Rad));
                var read = photo.Read();
                var on = Mathf.RoundToInt(face * pixels);
                // A foto vai da cabeça aos pés, na proporção do quadro.
                var high = Mathf.Clamp(Mathf.RoundToInt(box.height * 1.12f), 12, tall);
                var part = new RectInt(0, 0, Mathf.Min(wide, high * Wide / Tall), high);
                part.x = Mathf.Clamp(box.x + box.width / 2 - part.width / 2, 0, wide - part.width);
                part.y = Mathf.Clamp(box.y + box.height / 2 - part.height / 2, 0, tall - part.height);
                var shot = Picture();
                CheckLens.Crop(photo, part, shot);
                r.shots.Add((shot, $"{far:0} m", $"{box.height} pontos de altura", null));
                var flat = read.spread < 0.07f;
                var said = on >= 60 ? "a expressão se lê bem" : on >= 24 ? "olhos e boca se veem, a expressão não" : on >= 10 ? "só a cor do rosto e do cabelo" : "o rosto some";
                var v = far < 3f ? on >= 60 ? Verdict.Good : Verdict.Look : far < 10f ? on >= 24 ? Verdict.Good : Verdict.Look : Verdict.Info;
                r.Add($"A {far:0} metros", $"rosto com {on} pontos: {said}", v);
                if (far > 10f) {
                    r.Add("Contraste das cores", flat ? "tudo no mesmo tom: de longe as peças se misturam" : $"variação de {Percent(read.spread)}: as peças se separam de longe", flat ? Verdict.Look : Verdict.Good);
                    float night = read.bright - 0.12f, day = 0.75f - read.bright;
                    r.Add("Fundo escuro", night < 0.1f ? "a silhueta se perde num lugar escuro" : "a silhueta se destaca", night < 0.1f ? Verdict.Look : Verdict.Good);
                    r.Add("Fundo claro", Mathf.Abs(day) < 0.1f ? "a silhueta se perde num lugar claro" : "a silhueta se destaca", Mathf.Abs(day) < 0.1f ? Verdict.Look : Verdict.Good);
                }
                if (r.rows.Count > 0) worst = r.rows.Max(x => x.verdict);
            }
            r.verdict = worst;
            // A distância em que o rosto ainda tem 24 pontos de altura.
            var reach = face * tall / (2f * 24f * Mathf.Tan(30f * Mathf.Deg2Rad));
            r.title = $"Olhos e boca se veem até {reach:0.0} m de distância".Replace('.', ',');
        }

        // 6. Primeira pessoa ----------------------------------------------------------------

        private IEnumerator Eyes(CheckReport r) {
            r.how = "Visto dos olhos do boneco, com a cabeça escondida como no jogo. O que está preso à cabeça some; o resto pode aparecer.";
            if (!Human) { r.title = "Só funciona em avatar humanoide"; yield break; }
            Step = "Preparando";
            Stand();
            yield return 1f;
            var head = _doll.Session.Rig.animator.GetBoneTransform(Bone.Head);
            var eyes = _session.EyesFromHead * (_doll.Session.Body.EyeHeight / _session.Body.DefaultEyeHeight);
            var views = new[] { ("Frente", 0f, 0f), ("Esquerda", 0f, -60f), ("Direita", 0f, 60f), ("Cima", -45f, 0f), ("Baixo", 60f, 0f) };
            var parts = Doll.GetComponentsInChildren<Renderer>().Where(x => Seen(x) && x.gameObject != _marks).ToArray();
            var near = _lens.Camera.nearClipPlane;
            using var hider = new HeadHider(Doll.gameObject, head, _lens.Camera);
            try {
                foreach (var (name, up, side) in views) {
                    Step = "Olhando: " + name.ToLowerInvariant();
                    yield return 0f;
                    _lens.Camera.nearClipPlane = Mathf.Clamp(_doll.Session.Body.EyeHeight * 0.02f, 0.005f, 0.05f);
                    var before = head.rotation;
                    var body = Doll.rotation;
                    // O pescoço do jogo gira com a vista: aqui a cabeça vai junto com a câmera.
                    var turn = body * Quaternion.Euler(up, side, 0f) * Quaternion.Inverse(body);
                    var shot = Picture();
                    float filled;
                    var who = new List<(string name, float part)>();
                    try {
                        head.rotation = turn * before;
                        _lens.Camera.transform.SetPositionAndRotation(head.position + turn * (body * eyes), turn * body);
                        _lens.Camera.fieldOfView = 60f;
                        filled = _lens.Measure(Doll.gameObject, Wide, Tall, shot).Filled;
                        if (filled > 0.01f)
                            foreach (var p in parts) {
                                var one = _lens.Measure(Doll.gameObject, 100, 75, null, p).Filled;
                                if (one > 0.005f) who.Add((p.name, one));
                            }
                    } finally { head.rotation = before; }
                    who.Sort((a, b) => b.part.CompareTo(a.part));
                    r.shots.Add((shot, name, Percent(filled) + " coberto", null));
                    var list = who.Count == 0 ? "" : " · " + string.Join(", ", who.Take(2).Select(w => $"{w.name} {Percent(w.part)}"));
                    if (name == "Baixo") r.Add(name, filled < 0.02f ? "o corpo não aparece ao olhar para baixo" : $"vê o próprio corpo em {Percent(filled)} da tela" + list, filled < 0.02f ? Verdict.Look : Verdict.Good);
                    else {
                        var v = filled > (name == "Frente" ? 0.1f : 0.3f) ? Verdict.Bad : filled > (name == "Frente" ? 0.02f : 0.12f) ? Verdict.Look : Verdict.Good;
                        r.Add(name, filled < 0.005f ? "nada na frente" : $"{Percent(filled)} da tela coberta" + list, v);
                    }
                }
            } finally { _lens.Camera.nearClipPlane = near; }
            r.verdict = r.rows.Max(x => x.verdict);
            r.title = r.rows[0].verdict != Verdict.Good ? "Alguma peça aparece na frente dos seus olhos" : r.verdict == Verdict.Good ? "A vista está limpa" : "A frente está limpa, mas algo aparece ao virar a cabeça";
        }

        public void Dispose() {
            Remove();
            foreach (var r in _reports) r?.Free();
            foreach (var c in _clips.Values) if (c != null) Object.Destroy(c);
            _sculptor?.Dispose();
            _lens.Dispose();
            foreach (var o in new Object[] { _ink, _rule, _dots, _marks }) if (o != null) Object.Destroy(o);
        }
    }
}
