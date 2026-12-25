using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDKBase;
using Control = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control;
using CType = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.ControlType;

namespace GodArtz.Forge.Play {
    /// <summary>Um item do menu do avatar, com o caminho até ele.</summary>
    internal sealed class MenuEntry {
        public string path;
        public Control control;
    }

    /// <summary>
    /// Cruza o menu com as camadas: item sem resposta no Animator, e parâmetro com resposta que nenhum item muda.
    /// Também soma os bits. Tudo é leitura dos controllers, sem adivinhar a causa.
    /// </summary>
    public sealed class MenuAudit {
        public readonly struct BitGroup {
            public readonly string name;
            public readonly int bits, count;
            public BitGroup(string name, int bits, int count) { this.name = name; this.bits = bits; this.count = count; }
        }

        private const int MostControls = 8;
        private readonly List<CheckItem> _alerts = new List<CheckItem>();
        private readonly List<MenuEntry> _entries = new List<MenuEntry>();
        private readonly HashSet<string> _driverReads = new HashSet<string>(), _driverWrites = new HashSet<string>();
        private readonly PlaySession _session;

        internal IReadOnlyList<MenuEntry> Entries => _entries;
        public int Count => _entries.Count;
        /// <summary>Itens do menu com problema.</summary>
        public IReadOnlyList<CheckItem> Alerts => _alerts;
        /// <summary>Respondem no Animator, mas nenhum item do menu, driver, contato ou PhysBone os muda.</summary>
        public IReadOnlyList<string> NoMenu { get; }
        /// <summary>Do mais pesado para o mais leve; nomes com a mesma pasta ("v2/...") vão juntos.</summary>
        public IReadOnlyList<BitGroup> Bits { get; }
        /// <summary>Gastam bits, mas nenhuma camada nem driver os lê.</summary>
        public IReadOnlyList<string> Wasted { get; }
        public int WastedBits { get; }
        public int BoolCount { get; }
        public int NumberCount { get; }

        internal static int CostOf(ForgeParam p) => p.type == AnimatorControllerParameterType.Bool ? 1 : 8;

        internal MenuAudit(PlaySession session, ClipCatalog clips) {
            _session = session;
            foreach (var l in session.Rig.layers) {
                var source = l.controller;
                while (source is AnimatorOverrideController o) source = o.runtimeAnimatorController;
                if (!(source is AnimatorController c)) continue;
                foreach (var d in c.GetBehaviours<VRC_AvatarParameterDriver>()) {
                    if (d == null || d.parameters == null) continue;
                    foreach (var p in d.parameters) {
                        _driverWrites.Add(p.name ?? "");
                        if (p.type == VRC_AvatarParameterDriver.ChangeType.Copy) _driverReads.Add(p.source ?? "");
                    }
                }
            }
            var written = new HashSet<string>();
            var menu = session.Avatar.customExpressions ? session.Avatar.expressionsMenu : null;
            Walk(menu, "", new List<VRCExpressionsMenu>(), written);

            var outside = new HashSet<string>(session.DynamicsParams);
            // Um clipe também pode escrever num parâmetro do Animator.
            foreach (var b in clips.values) if (b.type == typeof(Animator) && b.path == "") outside.Add(b.propertyName);
            var declared = session.Params.All.Where(p => p.declared && !p.builtin).ToList();
            NoMenu = declared.Where(p => Answers(p.name) && !written.Contains(p.name) && !_driverWrites.Contains(p.name) && !outside.Contains(p.name)).Select(p => Nice(p.name)).ToList();

            var synced = declared.Where(p => p.synced).ToList();
            BoolCount = synced.Count(p => CostOf(p) == 1);
            NumberCount = synced.Count - BoolCount;
            Bits = synced.GroupBy(p => Folder(p.name)).Select(g => new BitGroup(g.Count() == 1 ? Nice(g.First().name) : g.Key + "…", g.Sum(CostOf), g.Count()))
                .OrderByDescending(g => g.bits).ThenBy(g => g.name).ToList();
            var idle = synced.Where(p => !Answers(p.name)).ToList();
            Wasted = idle.Select(p => Nice(p.name)).ToList();
            WastedBits = idle.Sum(CostOf);
        }

        /// <summary>O VRCFury põe um código na frente dos nomes, que não diz nada a quem lê.</summary>
        internal static string Nice(string name) => System.Text.RegularExpressions.Regex.Replace(name, "^VF_[A-Za-z0-9]{8}_", "");

        private static string Folder(string name) {
            name = Nice(name);
            var cut = name.IndexOf('/');
            return cut > 0 ? name.Substring(0, cut + 1) : name;
        }

        /// <summary>Alguma camada ou driver lê o parâmetro.</summary>
        private bool Answers(string name) => _session.Why.UsesOf(name).Count > 0 || _driverReads.Contains(name);

        private void Walk(VRCExpressionsMenu menu, string at, List<VRCExpressionsMenu> above, HashSet<string> written) {
            if (menu == null || menu.controls == null || above.Contains(menu)) return;
            above.Add(menu);
            if (menu.controls.Count > MostControls) _alerts.Add(new CheckItem(CheckLevel.Warning, (at == "" ? "Raiz do menu" : at) + " tem itens demais", $"São {menu.controls.Count}; o jogo mostra {MostControls}."));
            foreach (var c in menu.controls) {
                var path = (at == "" ? "" : at + " › ") + MenuNavigator.Clean(c.name);
                Look(c, path, written);
                if (c.type == CType.SubMenu) Walk(c.subMenu, path, above, written);
            }
            above.RemoveAt(above.Count - 1);
        }

        private void Look(Control c, string path, HashSet<string> written) {
            if (c.type == CType.SubMenu && c.subMenu == null) _alerts.Add(new CheckItem(CheckLevel.Error, path, "Submenu vazio: não abre nada."));
            var names = MenuNavigator.Names(c).ToList();
            foreach (var n in names) written.Add(n);
            if (names.Count > 0) _entries.Add(new MenuEntry { path = path, control = c });
            var silent = new List<string>();
            foreach (var n in names) {
                var p = _session.Params.Find(n);
                if (p == null || !p.declared && !p.builtin) _alerts.Add(new CheckItem(CheckLevel.Error, path, $"Usa \"{n}\", que não está na lista de parâmetros do avatar: no jogo o item não faz nada."));
                else if (p.builtin) _alerts.Add(new CheckItem(CheckLevel.Error, path, $"Usa \"{n}\", que é do VRChat: o menu não pode mudá-lo."));
                else if (!Answers(n)) silent.Add(n);
            }
            // Num puppet basta um dos eixos responder; o parâmetro que só avisa "aberto" costuma ficar sem uso.
            if (silent.Count > 0 && silent.Count == names.Count) _alerts.Add(new CheckItem(CheckLevel.Warning, path, $"Nenhuma camada do Animator usa {string.Join(", ", silent.Select(n => $"\"{Nice(n)}\""))}."));
        }
    }
}
