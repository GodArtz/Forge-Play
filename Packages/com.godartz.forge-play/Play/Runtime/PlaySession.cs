using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Um teste em andamento. Existe só durante o Play e devolve tudo ao parar.</summary>
    public sealed class PlaySession {
        public readonly struct Entry {
            public readonly float time;
            public readonly string topic, text;
            public readonly int count;
            public Entry(float time, string topic, string text, int count) { this.time = time; this.topic = topic; this.text = text; this.count = count; }
        }

        private const int LogSize = 100;

        public static PlaySession Current { get; private set; }
        /// <summary>Um teste começou ou parou.</summary>
        public static event Action StateChanged;
        /// <summary>O teste vai parar; os valores ainda podem ser lidos.</summary>
        public static event Action<PlaySession> Ending;

        public VRCAvatarDescriptor Avatar { get; }
        public ParamStore Params { get; }
        public AvatarRig Rig { get; private set; }
        public StateBehaviours Behaviours { get; private set; }
        public MenuNavigator Menu { get; private set; }
        public BodyStates Body { get; private set; }
        public MouthSimulator Mouth { get; private set; }
        public EyeSimulator Eyes { get; private set; }
        /// <summary>Movimentos de teste, que só existem no Forge. Null na cópia remota.</summary>
        public ClipPreview Clips { get; private set; }
        /// <summary>Dois visuais para comparar no mesmo quadro.</summary>
        public LookCompare Looks { get; private set; }
        /// <summary>Pose manual dos ossos.</summary>
        public PoseEditor Pose { get; private set; }
        /// <summary>Em quem se mexe nos ossos, com que ajustes, e as posições guardadas. Null na cópia.</summary>
        public PoseDesk Bones { get; private set; }
        /// <summary>A física do avatar: onde está, puxar e testar.</summary>
        public SwayDesk Sway { get; private set; }
        /// <summary>Toque simulado nos contatos do avatar.</summary>
        public ContactTouch Contacts { get; private set; }
        /// <summary>Demonstração do Face Tracking, no avatar ou numa cópia. Null na cópia.</summary>
        public FaceDemo Face { get; private set; }
        public Diagnosis Why { get; private set; }
        /// <summary>Verificações antes do upload. Null na cópia.</summary>
        public UploadDesk Upload { get; private set; }
        /// <summary>Música e vídeo do teste. Null na cópia remota.</summary>
        public MediaPlayer Media { get; private set; }
        /// <summary>Modo de andar, ou null no modo de gestos.</summary>
        public WalkMode Walk { get; private set; }
        /// <summary>O avatar visto por outro jogador, ou null.</summary>
        public RemoteCopy Others { get; private set; }
        /// <summary>Esta sessão é a da cópia remota, não a do jogador.</summary>
        public bool IsRemote { get; private set; }
        /// <summary>Sessão de uma cópia fixa: também sem controle, mas com os próprios contatos.</summary>
        internal bool IsCopy { get; private set; }
        /// <summary>Os comportamentos dos estados não valem agora.</summary>
        internal bool Quiet { get; set; }
        /// <summary>Onde ficam os olhos em relação à cabeça, no espaço do avatar e na escala original.</summary>
        internal Vector3 EyesFromHead { get; private set; }
        /// <summary>Giro do osso da cabeça quando o avatar olha reto; varia de modelo para modelo.</summary>
        internal Quaternion HeadRest { get; private set; } = Quaternion.identity;
        /// <summary>Tempo que o Forge gastou no último quadro, em milissegundos (sem contar a animação do Unity).</summary>
        public float CostMs { get; private set; }
        /// <summary>Esconde os painéis da tela do jogo.</summary>
        public bool HideHelp { get; set; }
        public IReadOnlyList<Entry> Events => _events;
        public int PhysBones => _dynamics.PhysBones;
        public int Receivers => _dynamics.Receivers;
        internal IEnumerable<string> DynamicsParams => _dynamics.Written;
        internal IEnumerable<string> ContactParams => _dynamics.SharedContacts;
        public int Raycasts => _dynamics.Raycasts;

        /// <summary>Quem sabe recomeçar o teste é o editor.</summary>
        public static Action ResetRequested;

        private readonly List<Entry> _events = new List<Entry>();
        private readonly Stopwatch _watch = new Stopwatch();
        private DynamicsBridge _dynamics;
        private ForgeRunner _runner;
        private AvatarSnapshot _before;
        private StandardColliders _colliders;

        // O projeto pode entrar em Play sem recarregar os scripts: o que é estático sobrevive e precisa ser zerado.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() {
            if (Current != null) Current.End();
            Current = null;
        }

        private PlaySession(VRCAvatarDescriptor avatar) {
            Avatar = avatar;
            Params = new ParamStore();
        }

        /// <summary>Motivo para não poder começar, ou null.</summary>
        public static string WhyNot(VRCAvatarDescriptor avatar) {
            if (avatar == null) return "Nenhum avatar escolhido.";
            if (!avatar.gameObject.activeInHierarchy) return "O avatar está desligado na cena.";
            if (avatar.GetComponent<Animator>() == null) return "O avatar não tem Animator.";
            var other = OtherEmulator();
            return other == null ? null : $"\"{other}\" está ativo na cena e controla o mesmo avatar. Desligue-o para usar o Forge Play.";
        }

        private static string OtherEmulator() {
            foreach (var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                if (!b.enabled) continue;
                var n = b.GetType().FullName ?? "";
                if (n == "BlackStartX.GestureManager.GestureManager" || n.EndsWith("LyumaAv3Emulator")) return b.name;
            }
            return null;
        }

        public static PlaySession Begin(VRCAvatarDescriptor avatar) {
            if (!Application.isPlaying) throw new InvalidOperationException("O teste só começa no modo Play.");
            var why = WhyNot(avatar);
            if (why != null) throw new InvalidOperationException(why);
            // Trocar de avatar ou voltar ao padrão não corta a música.
            Current?.Media?.Keep();
            Current?.Stop(true);

            var s = new PlaySession(avatar);
            Current = s;
            try {
                s.Build();
            } catch {
                s.End();
                Current = null;
                throw;
            }
            StateChanged?.Invoke();
            return s;
        }

        /// <summary>Sessão da cópia remota: mesmo motor, sem menu nem controle, com os valores que a rede entrega.</summary>
        internal static PlaySession BeginRemote(VRCAvatarDescriptor copy, Action<ParamStore> startWith) => BeginRemote(new PlaySession(copy) { IsRemote = true }, startWith);

        /// <summary>Sessão de uma cópia fixa.</summary>
        internal static PlaySession BeginCopy(VRCAvatarDescriptor copy, Action<ParamStore> startWith) => BeginRemote(new PlaySession(copy) { IsRemote = true, IsCopy = true }, startWith);

        private static PlaySession BeginRemote(PlaySession s, Action<ParamStore> startWith) {
            try {
                s.Build(startWith);
            } catch {
                s.End();
                throw;
            }
            return s;
        }

        internal void EndRemote() => End();
        internal void RestoreCopy(GameObject copy) => _before.ApplyTo(Avatar.gameObject, copy);

        private void Build(Action<ParamStore> startWith = null) {
            if (!IsRemote) _before = new AvatarSnapshot(Avatar.gameObject);
            var body = Avatar.GetComponent<Animator>();
            var human = body.isHuman;
            var head = human ? body.GetBoneTransform(HumanBodyBones.Head) : null;
            var root = Avatar.transform;
            if (head != null) {
                var rest = RestPose(body, head);
                EyesFromHead = Avatar.ViewPosition - Vector3.Scale(rest.GetColumn(3), body.transform.lossyScale);
                HeadRest = rest.rotation;
            }
            Params.AddExpressionParameters(Avatar.expressionParameters);
            BuiltinParams.AddTo(Params, Avatar.ViewPosition.y, human);
            startWith?.Invoke(Params);
            // Antes das camadas: o SDK avisa a criação de cada comportamento na hora em que a camada nasce.
            Behaviours = new StateBehaviours(this);
            Rig = new AvatarRig(Avatar, Params);
            _dynamics = new DynamicsBridge(this);
            _colliders = new StandardColliders(Avatar, !IsRemote || IsCopy);
            if (!IsRemote) {
                Clips = new ClipPreview(this);
                Looks = new LookCompare(this);
                Pose = new PoseEditor(this);
                Bones = new PoseDesk(this);
                Sway = new SwayDesk(this);
                Contacts = new ContactTouch(this);
                Face = new FaceDemo(this);
                Why = new Diagnosis(this);
                Menu = new MenuNavigator(this);
                Upload = new UploadDesk(this);
            }
            Body = new BodyStates(this);
            Mouth = new MouthSimulator(this);
            Eyes = new EyeSimulator(this);
            foreach (var w in Rig.warnings) Log("Aviso", w);
            if (IsRemote) return;
            _runner = new GameObject("[GodArtz Forge Play]").AddComponent<ForgeRunner>();
            _runner.session = this;
            Menu.Sounds = new MenuSounds(_runner.gameObject);
            Media = new MediaPlayer(_runner.transform);
        }

        /// <summary>
        /// Lugar e giro do osso na pose T do modelo, no espaço do avatar e sem a escala dele.
        /// A pose da cena não serve: até as camadas ligarem, o Animator deixa o corpo encolhido.
        /// </summary>
        private static Matrix4x4 RestPose(Animator animator, Transform bone) {
            var rest = new Dictionary<string, SkeletonBone>();
            foreach (var b in animator.avatar.humanDescription.skeleton) if (!rest.ContainsKey(b.name)) rest[b.name] = b;
            var m = Matrix4x4.identity;
            for (var t = bone; t != null && t != animator.transform; t = t.parent)
                m = (rest.TryGetValue(t.name, out var r) ? Matrix4x4.TRS(r.position, r.rotation, r.scale) : Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale)) * m;
            return m;
        }

        /// <summary>Entra no modo de andar ou volta ao de gestos.</summary>
        public void SetWalking(bool on) {
            if (on == (Walk != null) || Current != this) return;
            Upload?.StopTest();
            if (on) Walk = new WalkMode(this);
            else EndWalk();
            StateChanged?.Invoke();
        }

        /// <summary>Liga a cópia remota. Ligar de novo a recomeça, como alguém que acabou de entrar na sala.</summary>
        public void SetOthers(bool on) {
            if (Current != this) return;
            bool friend = Others?.Friend ?? false, listen = Others?.Listen ?? false;
            var quality = Others?.Quality ?? RemoteCopy.Networks[0];
            Others?.Dispose();
            Others = null;
            if (on) Others = new RemoteCopy(this) { Friend = friend, Listen = listen, Quality = quality };
            StateChanged?.Invoke();
        }

        /// <summary>O que o Forge assumiu agora, para a tela avisar, ou null.</summary>
        public string OnlyHere {
            get {
                var all = new List<string>();
                if (Clips != null && Clips.Active) all.Add(Clips.Status);
                if (Pose?.Notice is string pose) all.Add(pose);
                if (Contacts != null && Contacts.Current != null) all.Add("tocando " + Contacts.Current.name);
                if (Face?.Notice is string face) all.Add(face);
                if (Walk != null && Walk.Calibrating) all.Add("espelho de calibração (simulação, não calibra rastreadores)");
                if (FixedCopies.Selected != null) all.Add("o menu controla: " + FixedCopies.Selected.Name);
                if (Rig.Suspended) all.Add("Animator suspenso");
                return all.Count == 0 ? null : string.Join(" · ", all);
            }
        }

        /// <summary>Solta tudo o que é só do Forge e zera as mãos. Roupas, cores e o resto do menu ficam como estão.</summary>
        public void RestoreControl() {
            Clips.Stop();
            Bones.On = Sway.On = false;
            Sway.ReleasePins();
            Pose.ReleaseAll();
            Contacts.Release();
            Face.Finish();
            Rig.Suspended = false;
            Body.ResetHands();
        }

        private void EndWalk() {
            var w = Walk;
            Walk = null;
            w?.Dispose();
            if (w != null && Avatar != null) FixedCopies.Follow(Avatar.transform.position);
        }

        public void Stop() => Stop(false);

        /// <param name="switching">Outro teste começa em seguida: as cópias fixas ficam.</param>
        private void Stop(bool switching) {
            if (Current != this) return;
            // Antes de guardar os valores: os da demonstração não são do usuário.
            Face?.Finish();
            Upload?.StopTest();
            // Quem imita este avatar para antes de ele voltar ao que era.
            FixedCopies.Following?.Freeze();
            if (!switching) FixedCopies.Clear();
            if (Sway != null) {
                Sway.On = false;
                if (Avatar != null) Sway.ReleasePins();
            }
            if (Avatar != null) {
                Menu.Release();
                Ending?.Invoke(this);
            }
            Current = null;
            End();
            StateChanged?.Invoke();
        }

        private void End() {
            EndWalk();
            Others?.Dispose();
            Others = null;
            Menu?.Dispose();
            Clips?.Dispose();
            Pose?.Dispose();
            Contacts?.Dispose();
            _colliders?.Dispose();
            _dynamics?.Dispose();
            Behaviours?.Dispose();
            Rig?.Dispose();
            if (Avatar != null) _before?.Restore();
            Menu?.Sounds?.Dispose();
            Media?.Dispose();
            if (_runner != null) {
                _runner.session = null;
                Object.Destroy(_runner.gameObject);
            }
            _runner = null;
        }

        internal bool Owns(Animator a) => !Quiet && (Rig != null && a == Rig.animator || Rig == null && a != null && a.gameObject == Avatar.gameObject);

        internal void Log(string topic, string text) {
            // Um estado que se repete sem parar encheria a lista: a linha igual é contada e vai para o fim.
            var same = _events.FindIndex(e => e.topic == topic && e.text == text);
            var count = 1;
            if (same >= 0) {
                count += _events[same].count;
                _events.RemoveAt(same);
            }
            if (_events.Count >= LogSize) _events.RemoveAt(0);
            _events.Add(new Entry(Time.unscaledTime, topic, text, count));
        }

        internal void LateTick(float dt) {
            if (Avatar == null) return;
            // Com o Animator parado ninguém devolve os ossos ao lugar, e cada quadro somaria ao anterior.
            var moving = !Rig.Suspended;
            if (moving) {
                Clips?.LateTick();
                Mouth.LateTick(dt);
                Pose?.LateTick(dt);
            }
            Bones?.LateTick(dt);
            Face?.LateTick();
            Walk?.LateTick(dt);
            if (moving) Eyes.LateTick(dt);
            Others?.Send(dt);
            Others?.LateTick(dt);
            Upload?.LateTick();
        }

        internal void Tick(float dt) {
            if (Avatar == null) {
                Debug.LogWarning("[GodArtz Forge] O avatar em teste foi removido da cena; teste encerrado.");
                Stop();
                return;
            }
            _watch.Restart();
            if (!IsRemote && Walk == null && PlayInput.ClickedGame()) SetWalking(true);
            Media?.Tick(dt);
            Walk?.Tick(dt);
            Clips?.Tick(dt);
            Contacts?.Tick(dt);
            Sway?.Tick(dt);
            Face?.Tick(dt);
            Rig.Tick(dt);
            Behaviours.Tick(dt);
            Menu?.Tick(dt);
            Mouth.Tick(dt);
            Others?.Tick(dt);
            CostMs = (float)_watch.Elapsed.TotalMilliseconds;
        }
    }

    /// <summary>Dá ao teste o ritmo dos quadros. Fica fora do avatar.</summary>
    [AddComponentMenu(""), DefaultExecutionOrder(-5000)]
    internal sealed class ForgeRunner : MonoBehaviour {
        internal PlaySession session;
        private void Update() => session?.Tick(Time.deltaTime);
        private void LateUpdate() => session?.LateTick(Time.deltaTime);

        private void OnDestroy() => session?.Stop();

        private GUIStyle _hint;
        private void OnGUI() {
            if (Event.current.type != EventType.Repaint || session == null || session.Walk != null) return;
            var size = Mathf.Max(14, Screen.height / 45);
            _hint ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            _hint.fontSize = size;
            var box = new Vector2(size * 15f, size * 2.2f);
            _hint.Draw(new Rect((Screen.width - box.x) / 2f, Screen.height - box.y * 1.6f, box.x, box.y), Tx.T("Clique na tela para andar"), false, false, false, false);
        }
    }
}
