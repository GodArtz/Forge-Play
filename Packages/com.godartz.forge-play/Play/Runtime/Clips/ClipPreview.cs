using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;
using LayerType = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.AnimLayerType;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Toca um movimento de teste por cima do corpo do avatar, só dentro do Forge.
    /// As poses do avatar continuam tocando por baixo: parar é só sair da frente, e nada precisa ser desfeito.
    /// </summary>
    public sealed class ClipPreview : IDisposable {
        public const float MaxSpeed = 2f;
        /// <summary>Quanto depois de um toque no menu uma troca de pose ainda conta como efeito dele.</summary>
        private const float PoseWindow = 0.6f;

        private readonly PlaySession _session;
        private readonly Transform[] _face;
        private readonly Quaternion[] _faceRest;
        private readonly List<int> _poseBefore = new List<int>(), _poseNow = new List<int>();
        private readonly List<VRCPhysBoneBase> _asleep = new List<VRCPhysBoneBase>();
        private int _sleptAt;
        private float _watch;
        private string _leave;

        public TestClip Current { get; private set; }
        public bool Active => Current != null;
        /// <summary>O que toca move o corpo. Um clipe só de rosto ou de objetos não tira nada do avatar.</summary>
        public bool TakesBody { get; private set; }
        /// <summary>O que o clipe do usuário faz neste avatar; null nos movimentos do pacote.</summary>
        public ClipReport Report { get; private set; }
        public bool Paused { get; private set; }
        public bool Loop { get; set; } = true;
        /// <summary>1 é o normal, negativo anda para trás.</summary>
        public float Speed { get; private set; } = 1f;
        public float Time { get; private set; }
        public float Length { get; private set; }
        public float FrameRate { get; private set; } = 30f;
        public int Frame => Mathf.RoundToInt(Time * FrameRate);
        /// <summary>Quanto do corpo está com o teste, de 0 a 1.</summary>
        public float Weight => _session.Rig.ClipWeight;
        /// <summary>O avatar já tem o pacote instalado por conta própria.</summary>
        public bool AlreadyInAvatar { get; }
        /// <summary>Por que o teste parou ou não começou, ou null.</summary>
        public string Note { get; private set; }

        public string Status => !Active ? null : $"{Current.name} · {SpeedText(Paused ? 0f : Speed)} · {Clock(Time)} / {Clock(Length)}";
        private static string Clock(float s) => s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
        public static string SpeedText(float v) =>
            Mathf.Approximately(v, 0f) ? "pausado" : (v < 0f ? "reverso " : "") + Mathf.Abs(v).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "×";

        internal ClipPreview(PlaySession session) {
            _session = session;
            // O nome muda na montagem do VRCFury, mas o fim fica.
            foreach (var p in session.Params.All) if (p.name.EndsWith("Animation_Enum") && p.UsedByAnimator) AlreadyInAvatar = true;
            var a = session.Rig.animator;
            // Todo clipe de humanoide escreve também olhos e mandíbula. O rosto continua com o avatar.
            _face = a.isHuman
                ? new[] { a.GetBoneTransform(HumanBodyBones.Jaw), a.GetBoneTransform(HumanBodyBones.LeftEye), a.GetBoneTransform(HumanBodyBones.RightEye) }
                : Array.Empty<Transform>();
            _faceRest = new Quaternion[_face.Length];
            session.Rig.Raised += OnLayer;
            session.Params.Changed += OnParam;
        }

        public void Dispose() {
            _session.Rig.Raised -= OnLayer;
            _session.Params.Changed -= OnParam;
        }

        public string WhyNot(TestClip c) =>
            !c.Own && !_session.Rig.animator.isHuman ? "Estes movimentos só servem em avatar humanoide" : !(c.Own || TestLibrary.Found) || !c.Found ? $"{c.file} não está na pasta" : null;

        // Controles -----------------------------------------------------------------

        /// <summary>Começa do início. Tocar de novo o mesmo movimento para.</summary>
        public void Toggle(TestClip c) { if (Current == c) Stop(); else Play(c); }

        public void Play(TestClip c) {
            Note = WhyNot(c);
            if (Note != null) return;
            var clip = c.Load();
            Report = c.Own && clip != null ? ClipReport.Of(clip, _session.Rig.animator) : null;
            if (Report?.refuse != null) {
                Note = Report.refuse;
                _session.Log("Teste", c.name + ": " + Note);
                return;
            }
            if (clip == null || !c.Own && !clip.humanMotion) {
                Note = $"{c.file} não é uma animação de humanoide que o Unity consiga ler.";
                _session.Log("Teste", Note);
                return;
            }
            TakesBody = clip.humanMotion;
            if (!Active && Weight <= 0f) for (var i = 0; i < _face.Length; i++) if (_face[i] != null) _faceRest[i] = _face[i].localRotation;
            Current = c;
            Length = clip.length;
            FrameRate = Mathf.Max(1f, clip.frameRate);
            Time = Speed < 0f ? Length : 0f;
            Paused = false;
            _watch = 0f;
            _leave = null;
            _session.Rig.ShowClip(TakesBody ? clip : null);
            _session.Rig.ShowOwn(c.Own ? clip : null);
            _session.Rig.SetClipTime(Time);
            _session.Log("Teste", c.name + " começou (só no Forge)");
        }

        public void Stop() => Stop(null);

        private void Stop(string why) {
            if (!Active) return;
            _session.Log("Teste", Current.name + (why == null ? " parou" : " parou: " + why));
            Note = why == null ? null : "Parou: " + why;
            Current = null;
            TakesBody = false;
            Paused = false;
            _watch = 0f;
            _leave = null;
            _session.Rig.ShowClip(null);
            _session.Rig.ShowOwn(null);
        }

        public void SetPaused(bool on) {
            if (!Active) return;
            // Retomar com a velocidade no zero não sairia do lugar.
            if (!on && Speed == 0f) Speed = 1f;
            // Sem repetição o movimento espera na ponta; retomar recomeça.
            if (!on && !Loop && (Speed > 0f ? Time >= Length : Time <= 0f)) Time = Speed > 0f ? 0f : Length;
            Paused = on;
        }

        /// <summary>Zero pausa; qualquer outro valor anda.</summary>
        public void SetSpeed(float v) {
            Speed = Mathf.Clamp(v, -MaxSpeed, MaxSpeed);
            if (Active) Paused = Speed == 0f;
        }

        public void Seek(float seconds) { if (Active) Time = Mathf.Clamp(seconds, 0f, Length); }

        /// <summary>Anda quadros inteiros do clipe e pausa.</summary>
        public void Step(int frames) {
            if (!Active) return;
            Paused = true;
            var last = Mathf.RoundToInt(Length * FrameRate);
            var f = Frame + frames;
            Time = Mathf.Clamp((Loop && last > 0 ? (f % last + last) % last : f) / FrameRate, 0f, Length);
        }

        /// <summary>Roupa, cabelo e rabo voltam ao repouso e começam a balançar de novo. O movimento continua onde está.</summary>
        public void ResetPhysics() {
            if (_asleep.Count > 0) return;
            _sleptAt = UnityEngine.Time.frameCount;
            foreach (var b in _session.Avatar.GetComponentsInChildren<VRCPhysBoneBase>(false)) {
                if (!b.enabled) continue;
                b.enabled = false;
                _asleep.Add(b);
            }
        }

        // A pose do avatar tem a vez -------------------------------------------------

        // Só anotam: são chamados no meio da animação, quando não dá para trocar o que está tocando.
        private void OnLayer(LayerType type) {
            if (!TakesBody || type != LayerType.Action && type != LayerType.Sitting && type != LayerType.TPose && type != LayerType.IKPose) return;
            _leave = type == LayerType.Sitting ? "o avatar sentou" : type == LayerType.Action ? "o avatar começou um emote ou AFK" : "pose de calibração";
        }

        private void OnParam(ForgeParam p) {
            // Voltar ao valor de partida é desligar uma pose, não escolher outra.
            if (Mathf.Approximately(p.value, p.defaultValue)) return;
            if (!TakesBody || p.builtin || p.lastSource != MenuNavigator.Source && p.lastSource != BodyStates.Source || !_session.Rig.UsedByBody(p)) return;
            _session.Rig.ReadBodyPose(_poseBefore);
            _watch = PoseWindow;
        }

        internal void Tick(float dt) {
            // Um quadro inteiro desligada: no mesmo quadro a física não notaria.
            if (_asleep.Count > 0 && UnityEngine.Time.frameCount > _sleptAt) {
                foreach (var b in _asleep) if (b != null) b.enabled = true;
                _asleep.Clear();
            }
            if (!Active) return;
            if (_watch > 0f) {
                _watch -= dt;
                _session.Rig.ReadBodyPose(_poseNow);
                for (var i = 0; i < _poseNow.Count && i < _poseBefore.Count; i++)
                    if (_poseNow[i] != _poseBefore[i]) { _leave = "você escolheu uma pose do avatar"; break; }
            }
            if (_leave != null) { Stop(_leave); return; }
            if (!Paused) {
                Time += dt * Speed;
                if (Loop) Time = Length > 0f ? Mathf.Repeat(Time, Length) : 0f;
                else if (Time >= Length && Speed > 0f || Time <= 0f && Speed < 0f) {
                    Time = Mathf.Clamp(Time, 0f, Length);
                    Paused = true;
                }
            }
            _session.Rig.SetClipTime(Time);
        }

        /// <summary>Antes da boca e dos olhos, que ainda escrevem por cima.</summary>
        internal void LateTick() {
            if (Weight <= 0f) return;
            for (var i = 0; i < _face.Length; i++) if (_face[i] != null) _face[i].localRotation = _faceRest[i];
        }
    }
}
