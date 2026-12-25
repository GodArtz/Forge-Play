using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// As cópias fixas do teste. Não pertencem à sessão: trocar de avatar as deixa onde estão. Somem ao parar o teste.
    /// </summary>
    public static class FixedCopies {
        public const int Limit = 10;
        /// <summary>Segurar O por este tempo cria outra cópia.</summary>
        public const float HoldTime = 1f;
        /// <summary>Abaixo deste fps, por este tempo, as cópias começam a sair.</summary>
        public const float LowFps = 5f, LowTime = 2f;
        /// <summary>Espera pelo próximo toque de O antes de valer o que já foi tocado.</summary>
        public const float TapGap = 0.35f;
        private const float Near = 3f, LongFrame = 0.7f, FollowFrom = 5f;
        private const string LoopKey = "GodArtz.Forge.Play.CopyLoops";

        private static readonly List<FixedCopy> _all = new List<FixedCopy>();
        private static CopyRunner _runner;
        private static Vector3 _anchor;
        private static float _held, _low, _wait, _deaf;
        private static bool _down, _used, _made, _stuck;
        private static int _count, _taps;

        /// <summary>Da mais antiga para a mais nova.</summary>
        public static IReadOnlyList<FixedCopy> All => _all;
        /// <summary>A cópia que o menu radial controla no lugar do avatar, ou null. Aparece contornada.</summary>
        public static FixedCopy Selected { get; private set; }
        /// <summary>A cópia que imita o avatar em teste, ou null.</summary>
        public static FixedCopy Following => _all.Find(c => c.Following);
        /// <summary>Muda quando a lista, a escolha ou o modo de uma cópia muda.</summary>
        public static int Version { get; private set; }
        /// <summary>Último aviso: limite, erro ou cópia tirada por fps baixo.</summary>
        public static string Note { get; private set; }

        /// <summary>Cópias novas já nascem repetindo a animação ativa.</summary>
        public static bool BornLooping {
            get => PlayerPrefs.GetInt(LoopKey, 0) != 0;
            set => PlayerPrefs.SetInt(LoopKey, value ? 1 : 0);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() {
            _all.Clear();
            Selected = null;
            _runner = null;
            Note = null;
            _held = _low = _wait = _deaf = 0f;
            _down = _used = _made = _stuck = false;
            _count = _taps = 0;
            Version++;
        }

        internal static void Touch() => Version++;

        public static bool Contains(VRCAvatarDescriptor avatar) => _all.Exists(c => c.Alive && c.Avatar == avatar);

        internal static GameObject[] Roots(RemoteCopy remote) {
            var roots = new List<GameObject>();
            if (remote?.Avatar != null) roots.Add(remote.Avatar.gameObject);
            foreach (var c in _all) if (c.Alive) roots.Add(c.Avatar.gameObject);
            return roots.ToArray();
        }

        // Criar, escolher, apagar ----------------------------------------------------

        /// <summary>Cria uma cópia ao lado do avatar em teste, que passa a imitá-lo. A que o imitava para onde está.</summary>
        public static FixedCopy Create() {
            var s = PlaySession.Current;
            if (s == null) return null;
            Place(s, out var at, out var turn);
            var copy = Make(s, $"Cópia {_count + 1}", at, turn);
            if (copy == null) return null;
            Following?.Freeze();
            _count++;
            if (BornLooping) copy.LoopActive(); else copy.Follow();
            Say($"{copy.Name} criada ({_all.Count} de {Limit})" + (copy.Following ? " · O duas vezes para" : ""));
            return copy;
        }

        /// <summary>Uma cópia parada num lugar escolhido, sem mexer na que imita o avatar.</summary>
        internal static FixedCopy Make(PlaySession s, string name, Vector3 at, Quaternion turn) {
            if (_all.Count >= Limit) {
                Say($"Limite de {Limit} cópias. Apague uma para criar outra.");
                return null;
            }
            s.Contacts.Release();
            if (_all.Count == 0) _anchor = s.Walk != null ? s.Walk.Center : s.Avatar.transform.position;
            FixedCopy copy;
            try {
                copy = new FixedCopy(s, name, at, turn);
            } catch (Exception e) {
                Say("Não deu para criar a cópia: " + e.Message);
                Debug.LogException(e);
                return null;
            }
            _stuck = true;
            _all.Add(copy);
            if (_runner == null) _runner = new GameObject("[GodArtz Forge Cópias]").AddComponent<CopyRunner>();
            _low = 0f;
            Touch();
            return copy;
        }

        /// <summary>Ao lado, virada para onde o avatar está virado. Com o lugar ocupado, vai para o outro lado e depois mais longe.</summary>
        private static void Place(PlaySession s, out Vector3 at, out Quaternion turn) {
            var me = s.Avatar.transform;
            turn = me.rotation;
            var eye = s.Body.EyeHeight;
            float away = Mathf.Max(0.7f, eye * 1.1f), room = Mathf.Max(0.3f, eye * 0.5f);
            var right = Vector3.ProjectOnPlane(me.right, Vector3.up).normalized;
            at = me.position + right * away;
            for (var i = 0; i < Limit * 2 + 2; i++) {
                at = me.position + right * ((i % 2 == 0 ? 1f : -1f) * (away + i / 2 * room * 1.4f));
                var spot = at;
                if (s.Others?.Avatar != null && Flat(s.Others.Avatar.transform.position - spot) < room) continue;
                if (!_all.Exists(c => c.Alive && !c.Following && Flat(c.Avatar.transform.position - spot) < room)) break;
            }
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        /// <summary>O menu radial passa a mexer nesta cópia; null o devolve ao avatar.</summary>
        public static void Select(FixedCopy copy) {
            if (Selected == copy) return;
            // Quem imita não obedece ao menu: ela para para poder ser controlada.
            if (copy != null && copy.Following) copy.Freeze();
            var menu = PlaySession.Current?.Menu;
            menu?.Leave();
            Selected = copy;
            menu?.Arrive();
            Say(copy == null ? "O menu voltou para você" : $"Menu R em {copy.Name}. Ande em volta à vontade");
            Touch();
        }

        /// <summary>Esta cópia passa a imitar o avatar, a partir de onde ela está.</summary>
        public static void Mimic(FixedCopy copy) {
            if (copy.Following) return;
            if (Selected == copy) Select(null);
            var before = Following;
            if (copy.Follow()) before?.Freeze();
        }

        /// <summary>A cópia que imita para onde está, no estado em que está.</summary>
        public static void StopFollowing() {
            var c = Following;
            c?.Freeze();
            Say(c == null ? "Nenhuma cópia está imitando você" : c.Name + " parada");
        }

        /// <summary>A cópia do menu, ou a mais próxima, alterna entre parada e em loop.</summary>
        internal static void ToggleLoop(PlaySession s) {
            var c = Selected ?? Nearest(s);
            if (c == null) { Say("Nenhuma cópia por perto"); return; }
            if (c.Looping) c.Freeze(); else c.LoopActive();
            Say(c.Name + (c.Looping ? " em loop" : " parada"));
        }

        public static void Remove(FixedCopy copy) {
            if (copy == null || !_all.Contains(copy)) return;
            if (Selected == copy) Select(null);
            _all.Remove(copy);
            copy.Dispose();
            Touch();
        }

        public static void Clear() {
            Select(null);
            foreach (var c in _all) c.Dispose();
            _all.Clear();
            _low = 0f;
            _runner?.Shade(null);
            if (_runner != null) Object.Destroy(_runner.gameObject);
            _runner = null;
            Touch();
        }

        private static FixedCopy Nearest(PlaySession s) {
            var from = s.Walk != null ? s.Walk.Body.Position : s.Avatar.transform.position;
            var best = Mathf.Max(Near, s.Body.EyeHeight * 2f);
            FixedCopy near = null;
            foreach (var c in _all) {
                var d = Vector3.Distance(c.Avatar.transform.position, from);
                if (d >= best) continue;
                best = d;
                near = c;
            }
            return near;
        }

        internal static void Say(string text) {
            Note = text;
            PlaySession.Current?.Log("Cópias", text);
            PlaySession.Current?.Walk?.Tell(text);
        }

        // Tecla O --------------------------------------------------------------------

        /// <summary>Um toque cria, dois param a que imita, três apagam todas. Segurar cria outra.</summary>
        internal static void Key(bool held, float dt) {
            // Criar uma cópia prende o quadro seguinte: esse tempo não conta contra o próximo toque.
            if (_stuck) dt = 0f;
            _stuck = false;
            _deaf -= dt;
            if (held) {
                if (!_down) { _down = true; _used = false; _held = 0f; }
                _held += dt;
                if (_used || _held < HoldTime) return;
                _used = true;
                _taps = 0;
                Create();
                return;
            }
            var tap = _down && !_used;
            _down = false;
            if (tap && _deaf <= 0f) Tap();
            if (_taps == 0) return;
            _wait -= dt;
            if (_wait > 0f) return;
            var taps = _taps;
            _taps = 0;
            if (taps == 2) StopFollowing();
            else if (!_made) Create();
        }

        private static void Tap() {
            _wait = TapGap;
            if (++_taps == 1) {
                // Sem cópias não há o que parar nem apagar: a primeira nasce na hora.
                _made = _all.Count == 0;
                if (_made) Create();
            } else if (_taps == 3) {
                var many = _all.Count;
                _taps = 0;
                _deaf = TapGap;
                Clear();
                Say(many == 0 ? "Não há cópias" : many == 1 ? "Cópia apagada" : $"{many} cópias apagadas");
            }
        }

        /// <summary>O jogo perdeu o teclado no meio do aperto: ele não vale.</summary>
        internal static void DropKey() {
            _down = false;
            _taps = 0;
        }

        // Quadro ---------------------------------------------------------------------

        /// <summary>A sala do teste foi montada em outro lugar: as cópias vão junto.</summary>
        internal static void Follow(Vector3 center) {
            var move = center - _anchor;
            if (_all.Count == 0 || move.magnitude < FollowFrom) return;
            _anchor = center;
            foreach (var c in _all) if (c.Alive) c.Avatar.transform.position += move;
        }

        internal static void Tick(float dt) {
            for (var i = _all.Count - 1; i >= 0; i--) if (!_all[i].Alive) Remove(_all[i]);
            Guard(Time.unscaledDeltaTime);
            foreach (var c in _all) c.Tick(dt);
        }

        internal static void LateTick(float dt) {
            foreach (var c in _all) c.LateTick(dt);
            _runner?.Shade(Selected);
        }

        /// <summary>Fps baixo sustentado tira a cópia mais nova e espera de novo antes de tirar a próxima.</summary>
        private static void Guard(float frame) {
            if (_all.Count == 0 || frame * LowFps <= 1f) { _low = 0f; return; }
            // Uma pausa única, por longa que seja, não é fps baixo.
            _low += Mathf.Min(frame, LongFrame);
            if (_low < LowTime) return;
            _low = 0f;
            var last = _all[_all.Count - 1];
            Remove(last);
            Say($"Fps muito baixo ({1f / frame:0.0}): {last.Name} removida. " + (_all.Count == 0 ? "Não há mais cópias." : _all.Count == 1 ? "Resta 1." : $"Restam {_all.Count}."));
        }
    }

    /// <summary>Dá o ritmo às cópias, logo depois do teste, e desenha o contorno da escolhida.</summary>
    [AddComponentMenu(""), DefaultExecutionOrder(-4900)]
    internal sealed class CopyRunner : MonoBehaviour {
        private Outline _outline;

        private void Update() => FixedCopies.Tick(Time.deltaTime);
        private void LateUpdate() => FixedCopies.LateTick(Time.deltaTime);

        internal void Shade(FixedCopy copy) {
            if (copy == null && _outline == null) return;
            _outline ??= new Outline();
            var walk = PlaySession.Current?.Walk;
            _outline.Draw(copy != null && copy.Alive ? copy.Avatar.gameObject : null, walk != null ? walk.View.Camera : Camera.main);
        }

        private void OnDestroy() {
            _outline?.Dispose();
            _outline = null;
        }
    }
}
