using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDKBase;
using Order = VRC.SDKBase.VRC_AnimatorPlayAudio.Order;

namespace GodArtz.Forge.Play {
    /// <summary>Animator Play Audio: escolhe clipe, volume e tom ao entrar e sair do estado.</summary>
    internal sealed class AnimatorAudio {
        private sealed class Waiting { public AudioSource source; public float left; }

        private readonly PlaySession _session;
        private readonly List<Waiting> _waiting = new List<Waiting>();
        private readonly Dictionary<VRC_AnimatorPlayAudio, List<int>> _bags = new Dictionary<VRC_AnimatorPlayAudio, List<int>>();

        public AnimatorAudio(PlaySession session) => _session = session;

        public void Init(VRC_AnimatorPlayAudio b) {
            b.EnterState += Enter;
            b.ExitState += Exit;
        }

        public void Tick(float dt) {
            for (var i = _waiting.Count - 1; i >= 0; i--) {
                _waiting[i].left -= dt;
                if (_waiting[i].left > 0f) continue;
                if (_waiting[i].source != null) _waiting[i].source.Play();
                _waiting.RemoveAt(i);
            }
        }

        private AudioSource SourceOf(VRC_AnimatorPlayAudio b) {
            if (b.Source != null) return b.Source;
            var root = _session.Avatar.transform;
            var t = string.IsNullOrEmpty(b.SourcePath) ? root : root.Find(b.SourcePath);
            if (t != null) b.Source = t.GetComponent<AudioSource>();
            return b.Source;
        }

        private void Enter(VRC_AnimatorPlayAudio b, Animator a) {
            if (!_session.Owns(a)) return;
            var s = SourceOf(b);
            if (s == null) {
                _session.Log("Áudio", $"AudioSource não encontrado em \"{b.SourcePath}\"");
                return;
            }
            // A ordem importa: "aplicar se parado" olha o estado antes do Stop.
            bool volume = b.ShouldApplyVolume, pitch = b.ShouldApplyPitch, clip = b.ShouldApplyClip, loop = b.ShouldApplyLoop;
            if (b.StopOnEnter) Stop(s);
            if (clip) {
                var c = Pick(b);
                if (c != null) s.clip = c;
            }
            if (volume) s.volume = Mathf.Clamp01(Random.Range(b.Volume.x, b.Volume.y));
            if (pitch) s.pitch = Mathf.Clamp(Random.Range(b.Pitch.x, b.Pitch.y), -3f, 3f);
            if (loop) s.loop = b.Loop;
            if (!b.PlayOnEnter) return;
            if (b.DelayInSeconds > 0f) _waiting.Add(new Waiting { source = s, left = b.DelayInSeconds });
            else s.Play();
            _session.Log("Áudio", $"{s.name}: {(s.clip != null ? s.clip.name : "sem clipe")}");
        }

        private void Exit(VRC_AnimatorPlayAudio b, Animator a) {
            if (!_session.Owns(a)) return;
            var s = SourceOf(b);
            if (s == null) return;
            if (b.StopOnExit) Stop(s);
            if (b.PlayOnExit) s.Play();
        }

        private void Stop(AudioSource s) {
            _waiting.RemoveAll(w => w.source == s);
            s.Stop();
        }

        private AudioClip Pick(VRC_AnimatorPlayAudio b) {
            var n = b.Clips?.Length ?? 0;
            if (n == 0) return null;
            switch (b.PlaybackOrder) {
                case Order.Roundabout:
                    var at = b.playbackIndex % n;
                    b.playbackIndex = (at + 1) % n;
                    return b.Clips[at];
                case Order.Parameter:
                    var i = _session.Params.Find(b.ParameterName)?.Int ?? 0;
                    return i >= 0 && i < n ? b.Clips[i] : null;
                case Order.UniqueRandom:
                    if (!_bags.TryGetValue(b, out var bag) || bag.Count == 0) _bags[b] = bag = Enumerable.Range(0, n).OrderBy(_ => Random.value).ToList();
                    var k = bag[bag.Count - 1];
                    bag.RemoveAt(bag.Count - 1);
                    return b.Clips[k];
                default:
                    return b.Clips[Random.Range(0, n)];
            }
        }
    }
}
