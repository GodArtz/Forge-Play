using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Entra em Play, espera VRCFury e Modular Avatar montarem o avatar e só então começa o teste.</summary>
    [InitializeOnLoad]
    public static class ForgePlayLauncher {
        private const string PendingKey = "GodArtz.Forge.Play.Pending", PathKey = "GodArtz.Forge.Play.Avatar", WalkKey = "GodArtz.Forge.Play.StartWalking", StudioKey = "GodArtz.Forge.Play.StartInStudio";
        private const int WaitUpdates = 3;
        private static int _wait;

        /// <summary>Último motivo de falha, para a tela mostrar.</summary>
        public static string LastError { get; private set; }

        static ForgePlayLauncher() {
            EditorApplication.playModeStateChanged += OnState;
            // Recompilar durante o Play destrói o teste no meio; melhor encerrar antes, devolvendo o avatar.
            AssemblyReloadEvents.beforeAssemblyReload += () => { PlaySession.Current?.Stop(); FixedCopies.Clear(); TestLibrary.Unload(); WebTube.CloseAll(); YouTube.Unload(); SoundLink.Unload(); };
            EditorApplication.quitting += WebTube.CloseAll;
            EditorApplication.quitting += () => { PlaySession.Current?.Stop(); SoundLink.Unload(); };
            // O perfil antigo de teclas não existe mais: quem o usava passa para o do VRChat.
            PlayerPrefs.DeleteKey("GodArtz.Forge.Play.ClassicKeys");
            TestLibrary.Ask = () => EditorApplication.delayCall += AskForClips;
            PlaySession.ResetRequested = () => EditorApplication.delayCall += ResetToDefault;
            PhotoFiles.Ask = folder => {
                ForgeMouseLock.Release();
                return EditorUtility.OpenFilePanel(Tx.T("Importar percurso"), System.IO.Directory.Exists(folder) ? folder : "", "json");
            };
            MediaQueue.Ask = () => EditorApplication.delayCall += AskForMedia;
            SoundLink.Prefab = () => AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.llealloo.audiolink/Runtime/AudioLinkAvatar.prefab");
            PhotoCamera.StreamWanted = ForgeStreamWindow.Open;
            Mirrors.StreamWanted = ForgeFaceWindow.Open;
            Studio.FindImages = StudioBox.FindImages;
            MenuSounds.Custom = name => OwnSound(MenuSounds.Folder, name);
            // O arquivo do usuário vem antes do som do Forge.
            WeatherSounds.Find = name => OwnSound(WeatherSounds.Folder, name) ?? OwnSound(Home + "/Sounds", name);
            Rest.Picture = name => AssetDatabase.LoadAssetAtPath<Texture2D>(Home + "/Imagens/" + name + ".jpg");
            Tx.Table = () => Home + "/Idiomas/en.txt";
            ForgeTheme.Say = Tx.T;
            ForgeTheme.Header = header => {
                // Os dois à vista, com o escolhido aceso: quem não lê um acha o outro.
                var pair = new VisualElement();
                pair.AddToClassList("forge-tongues");
                var en = ForgeTheme.Button("EN", () => Tx.English = true);
                var pt = ForgeTheme.Button("PT", () => Tx.English = false);
                (en.tooltip, pt.tooltip) = ("Everything in English", "Tudo em português do Brasil");
                void Light() { en.EnableInClassList("forge-on", Tx.English); pt.EnableInClassList("forge-on", !Tx.English); }
                pair.Add(en);
                pair.Add(pt);
                header.Add(pair);
                Light();
                pair.RegisterCallback<AttachToPanelEvent>(_ => { Tx.Changed -= Light; Tx.Changed += Light; Light(); });
                pair.RegisterCallback<DetachFromPanelEvent>(_ => Tx.Changed -= Light);
            };
            Thumb.FontFile = name => {
                var file = Home + "/Fontes/" + name.Replace(" ", "");
                return AssetDatabase.LoadAssetAtPath<Font>(file + "-Regular.ttf") ?? AssetDatabase.LoadAssetAtPath<Font>(file + "-Bold.ttf");
            };
            ThumbPictures.Load = path => AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            ThumbPictures.List = OwnPicture.Files;
            ForgeHub.Register(new ForgeModule {
                name = "Forge Play",
                description = "Testa o avatar no Play: menu radial, gestos, parâmetros e primeira pessoa.",
                version = "0.36.1",
                open = ForgePlayWindow.Open
            });
        }

        [MenuItem("GodArtz/Forge Play/Add to scene", priority = 21)]
        [MenuItem("GameObject/GodArtz/Forge Play", priority = 10)]
        public static void AddToScene() {
            var player = Object.FindFirstObjectByType<ForgePlayer>(FindObjectsInactive.Include);
            if (player == null) {
                // EditorOnly: se alguém o arrastar para dentro do avatar, o SDK o remove no upload.
                var go = new GameObject("Forge Play") { tag = "EditorOnly" };
                player = go.AddComponent<ForgePlayer>();
                Undo.RegisterCreatedObjectUndo(go, "Adicionar Forge Play");
            }
            Selection.activeGameObject = player.gameObject;
            EditorGUIUtility.PingObject(player.gameObject);
        }

        /// <summary>Objeto ativo na cena que pede para o teste começar junto com o Play.</summary>
        private static ForgePlayer ScenePlayer() =>
            Object.FindObjectsByType<ForgePlayer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(p => p.enabled);

        public static VRCAvatarDescriptor[] Avatars() =>
            Object.FindObjectsByType<VRCAvatarDescriptor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(a => PlaySession.Current?.Others == null || a != PlaySession.Current.Others.Avatar)
                .Where(a => !FixedCopies.Contains(a))
                .OrderBy(a => a.name, StringComparer.CurrentCultureIgnoreCase).ThenBy(a => a.transform.GetSiblingIndex()).ToArray();

        /// <param name="walking">Já começa em primeira pessoa.</param>
        public static void Start(VRCAvatarDescriptor avatar, bool walking = false) {
            LastError = PlaySession.WhyNot(avatar);
            if (LastError != null) return;
            if (EditorApplication.isPlaying) {
                Begin(avatar);
                if (walking) SetWalking(true);
                return;
            }
            SessionState.SetBool(WalkKey, walking);
            SessionState.SetString(PathKey, SourceCheck.PathOf(avatar.transform));
            SessionState.SetBool(PendingKey, true);
            EditorApplication.EnterPlaymode();
        }

        /// <summary>Começa o teste já dentro do Estúdio.</summary>
        public static void StartStudio(VRCAvatarDescriptor avatar) {
            Start(avatar, true);
            if (LastError == null && !EditorApplication.isPlaying) SessionState.SetBool(StudioKey, true);
            else PlaySession.Current?.Walk?.OpenStudio();
        }

        /// <summary>Encerra o teste e sai do Play.</summary>
        public static void Stop() {
            PlaySession.Current?.Stop();
            EditorApplication.ExitPlaymode();
        }

        /// <summary>Troca entre andar e gestos. Andar usa o teclado, que só chega com a aba Game na frente.</summary>
        public static void SetWalking(bool on) {
            if (PlaySession.Current == null) return;
            if (on) EditorApplication.ExecuteMenuItem("Window/General/Game");
            PlaySession.Current.SetWalking(on);
        }

        /// <summary>Recomeça com tudo no padrão do avatar, sem sair do Play.</summary>
        public static void ResetToDefault() {
            var s = PlaySession.Current;
            if (s == null) return;
            var avatar = s.Avatar;
            bool walking = s.Walk != null, others = s.Others != null;
            Begin(avatar, false);
            if (walking) SetWalking(true);
            PlaySession.Current?.SetOthers(others);
            ForgePlayMemory.Forget(avatar);
        }

        private static void OnState(PlayModeStateChange state) {
            if (state == PlayModeStateChange.ExitingEditMode) {
                // O SDK confere o avatar como está na cena; no Play ele já foi montado e trocado.
                var player = ScenePlayer();
                var path = SessionState.GetString(PathKey, "");
                if (path == "" && player == null) return;
                SourceCheck.Remember(Avatars().OrderByDescending(a => path != "" ? SourceCheck.PathOf(a.transform) == path : a == player.avatar));
            } else if (state == PlayModeStateChange.EnteredPlayMode) {
                if (!SessionState.GetBool(PendingKey, false) && ScenePlayer() == null) return;
                _wait = WaitUpdates;
                EditorApplication.update += Waiting;
            } else if (state == PlayModeStateChange.ExitingPlayMode) {
                EditorApplication.update -= Waiting;
                SessionState.EraseBool(PendingKey);
                SessionState.EraseBool(StudioKey);
                SessionState.EraseString(PathKey);
                PlaySession.Current?.Stop();
                FixedCopies.Clear();
                TestLibrary.Unload();
            }
        }

        private static string _home;
        /// <summary>Pasta do Forge Play, em Assets ou em Packages.</summary>
        private static string Home {
            get {
                if (!string.IsNullOrEmpty(_home) && AssetDatabase.IsValidFolder(_home)) return _home;
                var at = UnityEditor.Compilation.CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName("GodArtz.Forge.Play.Editor");
                return _home = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(at))?.Replace('\\', '/');
            }
        }

        private static AudioClip OwnSound(string folder, string name) {
            if (!AssetDatabase.IsValidFolder(folder)) return null;
            foreach (var id in AssetDatabase.FindAssets(name + " t:AudioClip", new[] { folder })) {
                var path = AssetDatabase.GUIDToAssetPath(id);
                if (string.Equals(System.IO.Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase)) return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            return null;
        }

        private static void AskForMedia() {
            ForgeMouseLock.Release();
            var folder = MediaQueue.Current is { IsLink: false } last ? System.IO.Path.GetDirectoryName(last.at) : "";
            var file = EditorUtility.OpenFilePanelWithFilters(Tx.T("Escolher áudio ou vídeo"), System.IO.Directory.Exists(folder) ? folder : "", new[] { "Áudio e vídeo", "mp3,wav,ogg,aif,aiff,mp4,m4v,mov,webm,wmv,avi,mpg,mpeg", "Todos", "*" });
            if (file != "") MediaQueue.Add(new[] { file });
        }

        private static void AskForClips() {
            ForgeMouseLock.Release();
            var folder = EditorUtility.OpenFolderPanel(Tx.T("Pasta do pacote Test Animations (já extraído)"), TestLibrary.Folder ?? "", "");
            if (folder != "") TestLibrary.Use(folder);
        }

        private static void Waiting() {
            if (EditorApplication.isPaused || _wait-- > 0) return;
            EditorApplication.update -= Waiting;
            SessionState.EraseBool(PendingKey);
            var path = SessionState.GetString(PathKey, "");
            SessionState.EraseString(PathKey);
            var walking = SessionState.GetBool(WalkKey, false);
            SessionState.EraseBool(WalkKey);
            var studio = SessionState.GetBool(StudioKey, false);
            SessionState.EraseBool(StudioKey);
            var player = ScenePlayer();
            VRCAvatarDescriptor avatar;
            if (path != "") avatar = Avatars().FirstOrDefault(a => SourceCheck.PathOf(a.transform) == path);
            else avatar = player != null && player.avatar != null ? player.avatar : Avatars().FirstOrDefault();
            if (avatar == null) {
                Fail(path == "" ? "Nenhum avatar ativo na cena." : "O avatar escolhido sumiu ao entrar no Play (a montagem do VRCFury ou do Modular Avatar falhou?). Veja o Console.");
                return;
            }
            Begin(avatar);
            // Como no Gesture Manager: o menu já aparece no Inspector.
            if (player != null && PlaySession.Current != null) {
                Selection.activeGameObject = player.gameObject;
                // Pelo Play do Unity ninguém passou pelo botão: vale a opção guardada no objeto.
                if (path == "") walking = player.startWalking;
            }
            if (walking) SetWalking(true);
            if (studio) PlaySession.Current?.Walk?.OpenStudio();
        }

        private static void Begin(VRCAvatarDescriptor avatar, bool remember = true) {
            LastError = null;
            try {
                var s = PlaySession.Begin(avatar);
                if (remember) ForgePlayMemory.Apply(s);
            } catch (Exception e) {
                Fail(e.Message);
                if (!(e is InvalidOperationException)) Debug.LogException(e);
            }
        }

        private static void Fail(string why) {
            LastError = why;
            Debug.LogWarning("[GodArtz Forge] " + why);
        }
    }
}
