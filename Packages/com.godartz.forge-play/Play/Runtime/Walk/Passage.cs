using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>O jeito de uma passagem: o que ela diz e as cores dela.</summary>
    internal sealed class PassageLook {
        public string title, note;
        /// <summary>A cor dos blocos que cobrem a tela e a da luz nas bordas.</summary>
        public Color body = new Color(0.06f, 0.02f, 0.03f), light = WallPage.Red;
        /// <summary>Os blocos fecham da beirada para o meio; ao contrário, do meio para a beirada.</summary>
        public bool inward = true;
        /// <summary>A frase que se ouve, depois de RoomTunes.Pass. Cada lugar tem a sua.</summary>
        public string sound;
    }

    /// <summary>
    /// Passagem de um lugar para outro: blocos cobrem a tela, o lugar troca enquanto nada se vê, e a tela se abre.
    /// Serve a qualquer troca: quem a chama diz o visual e o que fazer no meio.
    /// Desligada não custa nada, e nunca sai em fotos nem espelhos.
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class Passage : MonoBehaviour {
        private const float CloseTime = 0.55f, StayTime = 0.4f, OpenTime = 0.75f;

        private Material _material;
        private VisualElement _words;
        private Label _title, _note;
        private Action _middle;
        private Func<bool> _ready;
        private float _time;
        private int _stage;
        private bool _inward;
        private AudioSource _voice;
        private readonly RoomTunes _tunes = new RoomTunes();
        private string _say;

        /// <summary>Está acontecendo, do começo ao fim.</summary>
        public bool Busy => _stage > 0;
        /// <summary>A última frase tocada, para os testes.</summary>
        internal string Said { get; private set; }
        /// <summary>A tela está coberta: quem anda não vê para onde vai.</summary>
        public bool Covered => _stage == 2;

        public static Passage Add(Camera camera, ScreenUi ui) {
            var p = camera.gameObject.AddComponent<Passage>();
            p._material = new Material(Shader.Find("Hidden/GodArtz/Forge/Passage"));
            p._words = WallPage.Put(ui.Root, new VisualElement(), 0f, 0f, 0f, 0f);
            p._words.style.width = p._words.style.height = new Length(100f, LengthUnit.Percent);
            p._words.style.alignItems = Align.Center;
            p._words.style.justifyContent = Justify.Center;
            p._words.style.display = DisplayStyle.None;
            p._title = ScreenUi.Text("", 78f, FontStyle.Bold);
            p._note = ScreenUi.Text("", 30f);
            foreach (var l in new[] { p._title, p._note }) {
                l.pickingMode = PickingMode.Ignore;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                p._words.Add(l);
            }
            p._note.style.color = WallPage.Dim;
            // Um objeto à parte: a câmera pode ter outras fontes.
            p._voice = new GameObject("Som da passagem").AddComponent<AudioSource>();
            p._voice.transform.SetParent(camera.transform, false);
            p._voice.playOnAwake = false;
            p._voice.spatialBlend = 0f;
            p._voice.bypassReverbZones = false;
            p.enabled = false;
            return p;
        }

        /// <param name="middle">A troca de lugar. Acontece com a tela coberta.</param>
        /// <param name="ready">Segura a tela coberta até responder que sim.</param>
        public void Play(PassageLook look, Action middle, Func<bool> ready = null) {
            Finish();
            _middle = middle;
            _ready = ready;
            _inward = look.inward;
            _say = look.sound;
            // A frase é curta: fica pronta enquanto a tela fecha.
            if (_say != null) _tunes.Get(RoomTunes.Pass + _say);
            _title.text = Tx.T(look.title);
            _note.text = Tx.T(look.note);
            _material.SetColor("_Body", look.body.linear);
            _material.SetColor("_Light", look.light.linear);
            _stage = 1;
            _time = 0f;
            Paint();
            enabled = true;
            _words.BringToFront();
        }

        /// <summary>Termina já. Se a troca ainda não aconteceu, ela é esquecida: quem chama vai a outro lugar.</summary>
        public void Finish() {
            _middle = null;
            _stage = 0;
            enabled = false;
            if (_words != null) _words.style.display = DisplayStyle.None;
        }

        public void Tick(float dt) {
            if (_stage == 0) return;
            // A troca pode custar um quadro longo; a abertura começa inteira mesmo assim.
            _time += Mathf.Min(dt, 0.05f);
            if (_say != null && _stage == 1 && _tunes.Get(RoomTunes.Pass + _say) is { } clip) {
                Said = _say;
                _say = null;
                _voice.clip = clip;
                _voice.volume = MenuSettings.Volume * 0.6f;
                _voice.Play();
            }
            if (_stage == 1 && _time >= CloseTime) {
                _stage = 2;
                _time = 0f;
            } else if (_stage == 2 && _middle != null && _time > 0.08f && (_ready == null || _ready())) {
                var go = _middle;
                _middle = null;
                go();
            } else if (_stage == 2 && _middle == null && _time >= StayTime) {
                _stage = 3;
                _time = 0f;
            } else if (_stage == 3 && _time >= OpenTime) {
                Finish();
                return;
            }
            Paint();
        }

        private void Paint() {
            var cover = _stage == 1 ? _time / CloseTime : _stage == 2 ? 1f : 1f - _time / OpenTime;
            // Na volta os blocos saem pelo lado contrário ao que entraram.
            _material.SetVector("_State", new Vector4(Mathf.Clamp01(cover), _inward == (_stage != 3) ? 1f : 0f, _stage == 3 ? 1f : 0f, Time.unscaledTime));
            var shown = _stage == 1 ? Mathf.InverseLerp(0.6f, 1f, cover) : _stage == 2 ? 1f : Mathf.InverseLerp(0.75f, 1f, cover);
            _words.style.display = shown > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            _words.style.opacity = shown;
            _title.style.letterSpacing = Mathf.Lerp(60f, 14f, 1f - (1f - shown) * (1f - shown));
        }

        private void OnRenderImage(RenderTexture from, RenderTexture to) => Graphics.Blit(from, to, _material);

        private void OnDestroy() {
            Destroy(_material);
            _tunes.Dispose();
        }
    }
}
