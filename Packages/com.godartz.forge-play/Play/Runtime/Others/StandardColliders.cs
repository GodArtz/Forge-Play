using System;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using Config = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.ColliderConfig;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Contatos que o VRChat cria sozinho em todo avatar (cabeça, tronco, mãos, pés, dedos) e que o SDK só desenha.
    /// Mãos e dedos também empurram PhysBones. As formas seguem o que o editor do SDK mostra.
    /// </summary>
    internal sealed class StandardColliders : IDisposable {
        private readonly VRCAvatarDescriptor _avatar;
        private readonly GameObject _root;
        private readonly bool _senders;

        /// <param name="senders">Falso: só os colisores de PhysBone.</param>
        public StandardColliders(VRCAvatarDescriptor avatar, bool senders) {
            _avatar = avatar;
            _senders = senders;
            // Dentro do avatar, para o SDK lhes dar o mesmo jogador dele.
            _root = new GameObject("[GodArtz Forge Colisores]") { hideFlags = HideFlags.HideInHierarchy, tag = "EditorOnly" };
            _root.SetActive(false);
            _root.transform.SetParent(avatar.transform, false);

            Add(avatar.collider_head, false, "Head");
            Add(avatar.collider_torso, false, "Torso");
            Add(avatar.collider_footL, false, "Foot", "FootL");
            Add(avatar.collider_footR, false, "Foot", "FootR");
            Add(avatar.collider_handL, true, "Hand", "HandL");
            Add(avatar.collider_handR, true, "Hand", "HandR");
            Finger(avatar.collider_fingerIndexL, "Index", "L");
            Finger(avatar.collider_fingerMiddleL, "Middle", "L");
            Finger(avatar.collider_fingerRingL, "Ring", "L");
            Finger(avatar.collider_fingerLittleL, "Little", "L");
            Finger(avatar.collider_fingerIndexR, "Index", "R");
            Finger(avatar.collider_fingerMiddleR, "Middle", "R");
            Finger(avatar.collider_fingerRingR, "Ring", "R");
            Finger(avatar.collider_fingerLittleR, "Little", "R");
            _root.SetActive(true);
        }

        private bool Usable(Config c) => c.state != Config.State.Disabled && c.transform != null && c.transform.IsChildOf(_avatar.transform);

        private void Add(Config c, bool pushes, params string[] tags) {
            if (!Usable(c)) return;
            var scale = VRCAvatarDescriptor.MaxScale(c.transform.lossyScale);
            Make(c.transform, Radius(c, scale), Mathf.Min(c.height, VRCAvatarDescriptor.COLLIDER_MAX_SIZE / scale), c.position, c.rotation, pushes, tags);
        }

        /// <summary>Dedo: cápsula do osso anterior até a ponta.</summary>
        private void Finger(Config c, string name, string side) {
            if (!Usable(c)) return;
            var scale = VRCAvatarDescriptor.MaxScale(c.transform.lossyScale);
            var radius = Radius(c, scale);
            var local = c.transform.localPosition;
            var tip = local.normalized * Mathf.Max(0f, c.height - local.magnitude);
            var start = c.transform.InverseTransformPoint(c.transform.parent.position);
            var along = tip - start;
            Make(c.transform, radius, along.magnitude + radius * 2f, (tip + start) * 0.5f, Quaternion.FromToRotation(Vector3.up, along), true,
                new[] { "Finger", "Finger" + side, "Finger" + name, "Finger" + name + side });
        }

        private static float Radius(Config c, float scale) => Mathf.Min(c.radius, VRCAvatarDescriptor.COLLIDER_MAX_SIZE * 0.5f / scale);

        private void Make(Transform bone, float radius, float height, Vector3 position, Quaternion rotation, bool pushes, string[] tags) {
            if (_senders) {
                var s = _root.AddComponent<VRCContactSender>();
                s.rootTransform = bone;
                s.shapeType = height > radius * 2f ? ContactBase.ShapeType.Capsule : ContactBase.ShapeType.Sphere;
                s.radius = radius;
                s.height = height;
                s.position = position;
                s.rotation = rotation;
                s.collisionTags.Clear();
                s.collisionTags.AddRange(tags);
            }
            if (!pushes) return;
            var p = _root.AddComponent<VRCPhysBoneCollider>();
            p.rootTransform = bone;
            p.shapeType = height > radius * 2f ? VRCPhysBoneColliderBase.ShapeType.Capsule : VRCPhysBoneColliderBase.ShapeType.Sphere;
            p.radius = radius;
            p.height = height;
            p.position = position;
            p.rotation = rotation;
            p.globalCollision = VRCPhysBoneBase.AdvancedBool.True;
        }

        public void Dispose() {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        /// <summary>Tira os que vieram junto numa cópia do avatar.</summary>
        public static void RemoveFrom(Transform avatar) {
            for (var i = avatar.childCount - 1; i >= 0; i--)
                if (avatar.GetChild(i).name == "[GodArtz Forge Colisores]") Object.DestroyImmediate(avatar.GetChild(i).gameObject);
        }
    }
}
