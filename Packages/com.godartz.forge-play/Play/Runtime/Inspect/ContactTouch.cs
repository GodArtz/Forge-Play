using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Toca um contato do avatar com um emissor temporário. Quem decide o resultado é o próprio SDK,
    /// pelas regras do contato: tags, quem pode tocar, velocidade mínima e proximidade.
    /// </summary>
    public sealed class ContactTouch : IDisposable {
        private const float Away = 0.4f, Travel = 0.06f;

        private readonly PlaySession _session;
        private VRCContactSender _sender;
        private Transform _at;
        private float _since;

        public ContactReceiver Current { get; private set; }
        /// <summary>1 no centro do contato, 0 na borda.</summary>
        public float Depth { get; set; } = 1f;
        /// <summary>O toque veio do mouse na tela do jogo e acaba quando o botão sobe.</summary>
        public bool ByMouse { get; private set; }

        internal ContactTouch(PlaySession session) => _session = session;

        public ContactReceiver[] Receivers() => _session.Avatar.GetComponentsInChildren<ContactReceiver>(true);

        /// <summary>Por que tocar não vai dar em nada, ou null.</summary>
        public static string WhyNot(ContactReceiver r) =>
            !r.gameObject.activeInHierarchy ? "o objeto está desligado" : !r.enabled ? "o componente está desligado"
            : r.collisionTags == null || !r.collisionTags.Exists(t => !string.IsNullOrWhiteSpace(t)) ? "não tem nenhuma tag, então nada o toca"
            : !r.allowOthers && !r.allowSelf ? "não aceita toque seu nem dos outros" : null;

        public static string Kind(ContactReceiver r) =>
            r.receiverType == ContactReceiver.ReceiverType.Proximity ? "proximidade" : r.receiverType == ContactReceiver.ReceiverType.OnEnter ? "ao entrar" : "constante";

        public void Touch(ContactReceiver r, bool byMouse = false) {
            Release();
            if (r == null || WhyNot(r) != null) return;
            var go = new GameObject("[GodArtz Forge Toque]") { hideFlags = HideFlags.HideInHierarchy, tag = "EditorOnly" };
            go.SetActive(false);
            // Dentro do avatar o SDK o conta como eu mesmo; fora, como outro jogador.
            if (!r.allowOthers) go.transform.SetParent(_session.Avatar.transform, false);
            _at = go.transform;
            _sender = go.AddComponent<VRCContactSender>();
            _sender.shapeType = ContactBase.ShapeType.Sphere;
            _sender.radius = 0.01f / Mathf.Max(0.0001f, Largest(_at.lossyScale));
            _sender.contentTypes = r.contentTypes;
            _sender.collisionTags.Clear();
            _sender.collisionTags.AddRange(r.collisionTags);
            Current = r;
            ByMouse = byMouse;
            _since = 0f;
            Place();
            go.SetActive(true);
            _session.Log("Contato", $"{r.name}: toque {(r.allowOthers ? "de outro jogador" : "meu")} (só no Forge)");
        }

        public void Release() {
            if (_at != null) {
                // Desligado já conta como saída; Destroy só age no fim do quadro.
                _at.gameObject.SetActive(false);
                Object.Destroy(_at.gameObject);
            }
            _at = null;
            _sender = null;
            Current = null;
            ByMouse = false;
        }

        internal void Tick(float dt) {
            if (Current == null && _at == null) return;
            if (Current == null || WhyNot(Current) != null) { Release(); return; }
            _since += dt;
            Place();
        }

        private void Place() {
            var root = Current.GetRootTransform();
            var turn = root.rotation * Current.rotation;
            var radius = Reach(Current) * Largest(root.lossyScale);
            // Vem de fora e chega depressa: contatos "ao entrar" exigem velocidade.
            var coming = 1f - Mathf.Clamp01(_since / Travel);
            _at.position = root.TransformPoint(Current.position) + turn * Vector3.right * (radius * (1f - Depth) + (radius + Away) * coming);
        }

        private static float Reach(ContactReceiver r) =>
            r.shapeType == ContactBase.ShapeType.Sphere || r.shapeType == ContactBase.ShapeType.Capsule ? r.radius : Mathf.Abs(r.size.x) * 0.5f;

        private static float Largest(Vector3 v) => Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z)));

        private ContactReceiver[] _known = Array.Empty<ContactReceiver>();
        private float _look;

        /// <summary>O contato ligado mais perto na linha da mira, ou null.</summary>
        internal ContactReceiver Pick(Ray ray) {
            if (Time.unscaledTime > _look) {
                _known = Receivers();
                _look = Time.unscaledTime + 1f;
            }
            ContactReceiver best = null;
            var near = 20f;
            foreach (var r in _known) {
                if (r == null || WhyNot(r) != null) continue;
                var d = Distance(r, ray);
                if (d <= 0f || d >= near) continue;
                near = d;
                best = r;
            }
            return best;
        }

        /// <summary>Distância até a forma, ou -1. Quem está dentro dela não a acerta: em primeira pessoa a cabeça cobriria tudo.</summary>
        private static float Distance(ContactReceiver r, Ray ray) {
            var root = r.GetRootTransform();
            var m = Matrix4x4.TRS(root.TransformPoint(r.position), root.rotation * r.rotation, Vector3.one).inverse;
            Vector3 o = m.MultiplyPoint3x4(ray.origin), d = m.MultiplyVector(ray.direction);
            var scale = Largest(root.lossyScale);
            if (r.shapeType != ContactBase.ShapeType.Sphere && r.shapeType != ContactBase.ShapeType.Capsule) {
                var box = new Bounds(Vector3.zero, r.size * scale);
                return !box.Contains(o) && box.IntersectRay(new Ray(o, d), out var hit) ? hit : -1f;
            }
            var radius = r.radius * scale;
            var half = r.shapeType == ContactBase.ShapeType.Capsule ? Mathf.Max(0f, r.height * scale * 0.5f - radius) : 0f;
            // Ponto da reta mais perto do eixo (Y) da cápsula.
            var flat = d.x * d.x + d.z * d.z;
            var t = flat > 1e-6f ? -(o.x * d.x + o.z * d.z) / flat : 0f;
            var y = Mathf.Clamp(o.y + d.y * t, -half, half);
            var center = new Vector3(0f, y, 0f);
            t = Vector3.Dot(center - o, d);
            var away = (o + d * t - center).sqrMagnitude;
            if (t <= 0f || away > radius * radius) return -1f;
            t -= Mathf.Sqrt(radius * radius - away);
            return t > 0f ? t : -1f;
        }

        public void Dispose() => Release();
    }
}
