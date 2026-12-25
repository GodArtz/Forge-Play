using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDKBase.Validation.Performance;
using Debug = UnityEngine.Debug;

namespace GodArtz.Forge.Play {
    /// <summary>Verificações antes do upload: rank, bits, texturas, menu, teste automático e a lista final.</summary>
    public sealed class UploadDesk {
        public const string Folder = "GodArtz - Relatorios";
        private const float Every = 2f;

        private readonly PlaySession _session;
        private readonly HashSet<Material> _start;
        private readonly List<CheckItem> _checks = new List<CheckItem>();
        private ClipCatalog _clips;
        private AutoTest _test;
        private float _next;
        private int _shaders;

        /// <summary>Muda a cada medida nova, para a tela saber que precisa se refazer.</summary>
        public int Version { get; private set; }
        public AvatarRank Rank { get; } = new AvatarRank();
        public TextureBudget Textures { get; private set; }
        public MenuAudit Menu { get; private set; }
        /// <summary>Conferência da cena feita antes do Play, ou null.</summary>
        public IReadOnlyList<CheckItem> Source { get; }
        public string SourceTime { get; }
        public int Bits => _session.Params.SyncedBits;
        public static int MaxBits => VRCExpressionParameters.MAX_PARAMETER_COST;

        public bool Testing => _test != null && !_test.Finished;
        public IReadOnlyList<TestLine> Lines => _test?.Lines;
        public int Done => _test?.Done ?? 0;
        public int Total => _test?.Total ?? 0;
        public string Status => _test == null ? "Ainda não testado." : Testing ? $"{_test.Done + 1} de {_test.Total}: {_test.Current}" :
            $"{_test.Done} de {_test.Total} itens em {_test.Seconds:0} s{(_test.Done < _test.Total ? " (parado no meio)" : "")}.";

        internal UploadDesk(PlaySession session) {
            _session = session;
            _start = TextureBudget.Worn(session.Avatar.gameObject);
            Source = SourceCheck.Recall(session.Avatar, out var time);
            SourceTime = time;
        }

        /// <summary>Mede de novo se já passou tempo. A leitura do menu e das animações acontece uma vez só.</summary>
        public void Refresh(bool now = false) {
            if (!now && (Testing || Time.unscaledTime < _next)) return;
            if (Menu == null) {
                _clips = new ClipCatalog(_session.Rig);
                Menu = new MenuAudit(_session, _clips);
                Textures = new TextureBudget(_start, _clips);
                _shaders = VRC.SDK3.Validation.AvatarValidation.FindIllegalShaders(_session.Avatar.gameObject).Distinct().Count();
            }
            Rank.Measure(_session.Avatar.gameObject);
            // Avatar pesado de contar: mede menos vezes em vez de engasgar o teste.
            _next = Time.unscaledTime + Mathf.Max(Every, Rank.Ms / 10f);
            Version++;
        }

        public void ToggleTest() {
            if (Testing) { StopTest(); return; }
            Refresh(true);
            _test = new AutoTest(_session, Menu, _clips, _test?.Watch);
            Version++;
        }

        /// <summary>Para o teste automático e devolve o avatar ao estado em que estava.</summary>
        public void StopTest() {
            if (!Testing) return;
            _test.Close();
            Version++;
        }

        internal void LateTick() {
            if (!Testing) return;
            var done = _test.Done;
            _test.Tick();
            if (_test.Done != done || _test.Finished) Version++;
        }

        // Lista final -------------------------------------------------------------------

        /// <summary>Tudo o que foi conferido, com OK, atenção, erro ou não medido.</summary>
        public IReadOnlyList<CheckItem> Checks() {
            _checks.Clear();
            void Put(CheckLevel level, string title, string detail) => _checks.Add(new CheckItem(level, title, detail));
            if (Source == null) Put(CheckLevel.Untested, "Avatar na cena", "Mesh Read/Write e o resto que o SDK confere são lidos antes do Play. Pare e entre de novo pelo Forge.");
            else _checks.AddRange(Source);
            if (Menu == null) return _checks;

            Put(Bits > MaxBits ? CheckLevel.Error : Bits > MaxBits * 0.9f ? CheckLevel.Warning : CheckLevel.Ok, "Bits de parâmetros", $"{Bits} de {MaxBits}." + (Bits > MaxBits ? " Acima do limite, o SDK não deixa enviar." : ""));
            if (Menu.WastedBits > 0) Put(CheckLevel.Warning, "Bits sem uso", $"{Menu.WastedBits} {(Menu.WastedBits == 1 ? "bit" : "bits")} em parâmetros que nenhuma camada lê: {SourceCheck.Names(Menu.Wasted)}");
            Put(Rank.Pc >= PerformanceRating.Poor ? CheckLevel.Warning : CheckLevel.Ok, "Performance Rank no PC", AvatarRank.NameOf(Rank.Pc) + "." + Worst(true) + (Rank.Pc >= PerformanceRating.Poor ? " Não impede o upload, mas outros jogadores podem esconder o avatar." : ""));
            Put(Rank.Mobile >= PerformanceRating.Poor ? CheckLevel.Warning : CheckLevel.Ok, "Performance Rank no mobile", AvatarRank.NameOf(Rank.Mobile) + ", se este mesmo avatar fosse enviado." + Worst(false) + (Rank.Mobile == PerformanceRating.VeryPoor ? " No mobile, Very Poor vem bloqueado por padrão." : ""));
            Put(_shaders > 0 ? CheckLevel.Warning : CheckLevel.Ok, "Shaders no mobile", _shaders > 0 ? $"{_shaders} shaders não são aceitos no mobile. No PC não atrapalha." : "");
            Put(CheckLevel.Ok, "VRAM com as trocas de material", $"{Mb(Textures.AllMb)} MB ao todo; {Mb(Textures.StartMb)} MB no estado inicial.");
            var raw = Textures.Textures.Where(t => t.Raw && t.mb >= 1f).Select(t => $"{t.texture.name} ({t.format}, {Mb(t.mb)} MB)").ToList();
            Put(raw.Count > 0 ? CheckLevel.Warning : CheckLevel.Ok, "Texturas sem compressão", raw.Count > 0 ? "De 1 MB para cima: " + SourceCheck.Names(raw) : "Nenhuma de 1 MB para cima.");
            int broken = Menu.Alerts.Count(a => a.level == CheckLevel.Error), silent = Menu.Alerts.Count - broken;
            Put(broken > 0 ? CheckLevel.Error : silent > 0 ? CheckLevel.Warning : CheckLevel.Ok, "Menu e Animator", broken + silent == 0 ? $"{Menu.Entries.Count} itens do menu com resposta no Animator." : $"{broken} itens quebrados e {silent} sem resposta, de {Menu.Entries.Count}.");
            if (_test == null || Testing || _test.Done < _test.Total) Put(CheckLevel.Untested, "Teste automático", _test == null ? "Ainda não rodou." : Testing ? "Rodando." : "Foi parado no meio.");
            else {
                int Of(TestResult r) => _test.Lines.Count(l => l.result == r);
                Put(Of(TestResult.Error) > 0 ? CheckLevel.Error : Of(TestResult.Nothing) + Of(TestResult.Stuck) > 0 ? CheckLevel.Warning : CheckLevel.Ok, "Teste automático",
                    $"{Of(TestResult.Worked) + Of(TestResult.Hidden)} mudaram o avatar, {Of(TestResult.Nothing)} não mudaram nada, {Of(TestResult.Stuck)} não voltaram ao que era, {Of(TestResult.Error)} com erro, {Of(TestResult.Skipped)} não testados.");
            }
            foreach (var w in _session.Rig.warnings) Put(CheckLevel.Warning, "Camadas do avatar", w);
            Put(CheckLevel.Untested, "Tamanho do arquivo", "Download e tamanho descompactado só existem depois do build do SDK.");
            return _checks;
        }

        private string Worst(bool pc) {
            var worst = pc ? Rank.Pc : Rank.Mobile;
            if (worst <= PerformanceRating.Good) return "";
            var who = Rank.Rows.Where(r => (pc ? r.pc : r.mobile) == worst).Select(r => $"{r.name} ({r.value})").ToList();
            return who.Count == 0 ? "" : " Quem puxa a nota: " + SourceCheck.Names(who, 5);
        }

        public static string Mb(float mb) => mb.ToString("#,0.0", AvatarRank.Culture);

        public static string Word(CheckLevel l) => l == CheckLevel.Ok ? "OK" : l == CheckLevel.Warning ? "ATENÇÃO" : l == CheckLevel.Error ? "ERRO" : "NÃO MEDIDO";

        public static string Word(TestResult r) {
            switch (r) {
                case TestResult.Error: return "Deram erro";
                case TestResult.Stuck: return "Não voltaram ao que era";
                case TestResult.Nothing: return "Não mudaram nada";
                case TestResult.Hidden: return "Só mudaram peça desligada";
                case TestResult.Worked: return "Funcionaram";
                default: return "Não testados";
            }
        }

        /// <summary>O que é preciso saber para ler um grupo de resultados, ou null.</summary>
        public static string About(TestResult r) =>
            r == TestResult.Nothing ? "Cada item é testado sozinho, com o resto como estava. O que depende de outro item ligado aparece aqui."
            : r == TestResult.Hidden ? "O valor mudou, mas numa peça que está desligada agora."
            : r == TestResult.Stuck ? "O avatar não voltou ao ponto de partida no tempo medido. Em alguns menus isso é de propósito." : null;

        public string Report() {
            Refresh(true);
            var b = new StringBuilder();
            void Head(string t) => b.Append("\r\n").Append(t.ToUpper(AvatarRank.Culture)).Append("\r\n").Append('-', t.Length).Append("\r\n");
            void Line(string t) => b.Append(t).Append("\r\n");
            Line($"RELATÓRIO DE UPLOAD - {_session.Avatar.name}");
            Line($"GodArtz Forge Play, {DateTime.Now:dd/MM/yyyy HH:mm}, Unity {Application.unityVersion}");
            Line("Medido no avatar já montado pelo VRCFury e pelo Modular Avatar, no Play. O que diz \"o SDK não deixa enviar\" foi lido na cena, antes do Play.");

            Head("Lista de conferência");
            foreach (var g in Checks().GroupBy(c => c.level).OrderBy(g => g.Key))
                foreach (var c in g) Line($"[{Word(c.level)}] {c.title}{(string.IsNullOrEmpty(c.detail) ? "" : ": " + c.detail)}");

            Head("Performance Rank");
            Line($"PC: {AvatarRank.NameOf(Rank.Pc)}    Mobile: {AvatarRank.NameOf(Rank.Mobile)}");
            foreach (var r in Rank.Rows) Line($"{r.name}: {r.value}    PC {AvatarRank.NameOf(r.pc)}, mobile {AvatarRank.NameOf(r.mobile)}{(r.next == "" ? "" : $"    ({r.next})")}");

            Head("Bits de parâmetros");
            Line($"{Bits} de {MaxBits} bits: {Menu.BoolCount} liga/desliga de 1 bit e {Menu.NumberCount} números de 8 bits.");
            foreach (var g in Menu.Bits) Line($"{g.bits,4} {(g.bits == 1 ? "bit " : "bits")}  {g.name}{(g.count > 1 ? $" ({g.count} parâmetros)" : "")}");

            Head("VRAM de texturas");
            Line($"Estado inicial: {Mb(Textures.StartMb)} MB. Com as trocas de material: {Mb(Textures.AllMb)} MB ({Textures.SwapMaterials} materiais só de troca, em {Textures.SwapClips} animações).");
            foreach (var t in Textures.Textures.Take(20)) Line($"{Mb(t.mb),7} MB  {t.texture.name}  {t.format}{(t.swapOnly ? "  só em troca" : "")}");
            if (Textures.Textures.Count > 20) Line($"e mais {Textures.Textures.Count - 20} texturas menores.");

            Head("Menu e Animator");
            if (Menu.Alerts.Count == 0) Line("Todos os itens do menu têm resposta no Animator.");
            foreach (var a in Menu.Alerts) Line($"[{Word(a.level)}] {a.title}: {a.detail}");
            if (Menu.NoMenu.Count > 0) Line($"Respondem no Animator, mas nenhum item do menu os muda ({Menu.NoMenu.Count}; Face Tracking e OSC são assim de propósito): {string.Join(", ", Menu.NoMenu)}.");

            Head("Teste automático");
            Line(Status);
            if (_test != null) Line($"{_test.Watched} valores do avatar vigiados em cada item.{(_test.Restless.Count == 0 ? "" : " Fora da conta, porque já se mexiam sozinhos: " + SourceCheck.Names(_test.Restless))}");
            if (_test != null) foreach (var g in _test.Lines.GroupBy(l => l.result).OrderBy(g => g.Key)) {
                Line($"\r\n{Word(g.Key)} ({g.Count()})");
                if (About(g.Key) != null) Line(About(g.Key));
                foreach (var l in g) Line($"- {l.name}: {l.detail}");
            }

            Head("O que este relatório não mede");
            Line("Tamanho do download, que só existe depois do build. VRAM no mobile, onde as texturas são comprimidas de outro jeito. Efeitos de shader e de partículas que não passam por animação. O jeito como outros jogadores veem o avatar.");
            return b.ToString();
        }

        /// <summary>Grava o relatório na pasta do projeto e devolve o caminho.</summary>
        public string Save() {
            var folder = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", Folder);
            Directory.CreateDirectory(folder);
            var name = string.Join("_", _session.Avatar.name.Split(Path.GetInvalidFileNameChars()));
            var file = Path.Combine(folder, $"Upload - {name} - {DateTime.Now:yyyy-MM-dd HH-mm-ss}.txt");
            File.WriteAllText(file, Report(), new UTF8Encoding(true));
            return file;
        }
    }
}
