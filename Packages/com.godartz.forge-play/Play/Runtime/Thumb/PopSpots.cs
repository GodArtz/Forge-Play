using System;
using System.Collections.Generic;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Onde cada parte de uma pessoa aparece na foto, em pontos da moldura: 1600 por 1200, com o y para baixo.
    /// É o que deixa uma peça 2D encostar na mão de qualquer avatar, alto ou baixo.
    /// </summary>
    internal sealed class PopSpots {
        /// <summary>As palmas, pelo lado em que aparecem na foto e pelo lado do corpo dela.</summary>
        public Vector2 left, right, handL, handR;
        public Vector2 head, crown, chest, hips, footL, footR;
        /// <summary>O osso da coxa: em cima dele fica a beirada em que ela senta.</summary>
        public Vector2 thigh;
        /// <summary>Tamanho da mão e altura dos olhos, em pontos, à distância em que o corpo está.</summary>
        public float hand, eye;
        /// <summary>Do osso mais à esquerda ao mais à direita, com a cabeça inteira.</summary>
        public Rect body;
        /// <summary>O corpo em traços grossos, com o peso de cada parte: o rosto é o que menos pode ser tapado.</summary>
        public PopLimb[] limbs = Array.Empty<PopLimb>();
        /// <summary>Sem esqueleto de gente: tudo aqui é estimado, e o corpo só passa inteiro por cima.</summary>
        public bool guess;

        /// <summary>Sem esqueleto de gente: as mesmas medidas, tiradas do tamanho do corpo e da altura dos olhos.</summary>
        public static PopSpots Guess(Camera camera, Transform body, float eye) {
            var ahead = Vector3.Dot(body.position + Vector3.up * eye * 0.5f - camera.transform.position, camera.transform.forward);
            if (ahead < 0.01f) return null;
            var scale = ThumbArt.High * 0.5f / (Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * ahead);
            Vector2 See(Vector3 at) {
                var p = camera.WorldToViewportPoint(at);
                return new Vector2(p.x * ThumbArt.Wide, (1f - p.y) * ThumbArt.High);
            }
            Vector2 foot = See(body.position), brow = See(body.position + Vector3.up * eye), top = See(body.position + Vector3.up * eye * 1.12f);
            // Pelo menos um corpo estreito, e nunca mais largo do que alto: uma peça solta longe não conta.
            float side = eye * scale * 0.22f, most = eye * scale * 0.6f, min = foot.x - side, max = foot.x + side;
            foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (var t in skin.bones) if (t != null) {
                    var x = See(t.position).x;
                    if (Mathf.Abs(x - foot.x) < most) (min, max) = (Mathf.Min(min, x), Mathf.Max(max, x));
                }
            Vector2 At(float up) => Vector2.Lerp(foot, brow, up);
            float palm = At(0.62f).y, reach = eye * scale * 0.34f;
            var s = new PopSpots {
                guess = true, head = At(0.92f), crown = top, chest = At(0.68f), hips = At(0.5f), thigh = At(0.48f), footL = foot, footR = foot, hand = eye * scale * 0.1f, eye = eye * scale,
                left = new Vector2(foot.x - reach, palm), right = new Vector2(foot.x + reach, palm), body = Rect.MinMaxRect(min, top.y, max, foot.y)
            };
            (s.handL, s.handR) = (s.right, s.left);
            var broad = Mathf.Clamp((max - min) * 0.5f, side * 0.7f, side * 1.4f);
            s.limbs = new[] { new PopLimb(At(0.86f), At(1f), eye * scale * 0.15f, Face), new PopLimb(At(0.2f), At(0.75f), broad, Trunk) };
            return s;
        }

        private const float Face = 2.2f, Hand = 1f, Arm = 0.6f, Trunk = 0.5f, Leg = 0.25f;

        /// <param name="bone">Null quando este avatar não tem aquele osso.</param>
        /// <param name="above">Do osso da cabeça ao ponto mais alto, em metros.</param>
        /// <returns>Null para quem não é humanoide ou está atrás da câmera.</returns>
        public static PopSpots Of(Camera camera, Func<Bone, Transform> bone, float eye, float above) {
            Transform hips = bone(Bone.Hips), head = bone(Bone.Head);
            if (hips == null || head == null) return null;
            var ahead = Vector3.Dot(hips.position - camera.transform.position, camera.transform.forward);
            if (ahead < 0.01f) return null;
            Vector2 See(Vector3 at) {
                var p = camera.WorldToViewportPoint(at);
                // Atrás da câmera o ponto viria espelhado.
                if (p.z < 0.01f) p = new Vector3(0.5f, 0.5f);
                return new Vector2(p.x * ThumbArt.Wide, (1f - p.y) * ThumbArt.High);
            }
            Vector2 Bones(params Bone[] all) {
                foreach (var b in all) if (bone(b) is Transform t && t != null) return See(t.position);
                return See(hips.position);
            }
            Vector2 Palm(Bone hand, Bone middle, out float size) {
                Transform h = bone(hand), m = bone(middle);
                size = h == null ? 0f : m != null ? Vector3.Distance(h.position, m.position) * 2f : eye * 0.1f;
                return h == null ? See(hips.position) : See(m != null ? Vector3.Lerp(h.position, m.position, 0.75f) : h.position);
            }
            var scale = ThumbArt.High * 0.5f / (Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * ahead);
            var s = new PopSpots {
                handL = Palm(Bone.LeftHand, Bone.LeftMiddleProximal, out var wide), handR = Palm(Bone.RightHand, Bone.RightMiddleProximal, out _),
                head = See(head.position), crown = See(head.position + Vector3.up * above), chest = Bones(Bone.UpperChest, Bone.Chest, Bone.Spine), hips = See(hips.position),
                footL = Bones(Bone.LeftFoot), footR = Bones(Bone.RightFoot), hand = wide * scale, eye = eye * scale
            };
            s.thigh = (Bones(Bone.LeftUpperLeg) + Bones(Bone.RightUpperLeg)) * 0.5f;
            (s.left, s.right) = s.handL.x < s.handR.x ? (s.handL, s.handR) : (s.handR, s.handL);
            Vector2 min = Vector2.Min(s.head, s.crown), max = Vector2.Max(s.head, s.crown);
            for (var b = Bone.Hips; b < Bone.LastBone; b++) {
                if (!(bone(b) is Transform t) || t == null) continue;
                var p = See(t.position);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            var round = (s.head - s.crown).magnitude * 0.5f;
            min = Vector2.Min(min, new Vector2(s.head.x - round, min.y));
            max = Vector2.Max(max, new Vector2(s.head.x + round, max.y));
            s.body = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            var limbs = new List<PopLimb>();
            var tall = (s.crown - s.head).magnitude;
            // O osso da cabeça fica no pescoço: o rosto começa um pouco acima dele.
            var face = Mathf.Max(s.eye * 0.1f, tall * 0.36f);
            limbs.Add(new PopLimb(Vector2.Lerp(s.head, s.crown, 0.3f), Vector2.Lerp(s.head, s.crown, 0.62f), face, Face));
            limbs.Add(new PopLimb(s.crown, s.head, face * 0.6f, Hand));
            limbs.Add(new PopLimb(s.hips, s.chest, s.eye * 0.1f, Trunk));
            void Limb(Bone a, Bone b, float round, float weight) { if (bone(a) is Transform x && x != null && bone(b) is Transform y && y != null) limbs.Add(new PopLimb(See(x.position), See(y.position), s.eye * round, weight)); }
            Limb(Bone.LeftUpperArm, Bone.LeftLowerArm, 0.045f, Arm); Limb(Bone.RightUpperArm, Bone.RightLowerArm, 0.045f, Arm);
            Limb(Bone.LeftLowerArm, Bone.LeftHand, 0.045f, Arm); Limb(Bone.RightLowerArm, Bone.RightHand, 0.045f, Arm);
            Limb(Bone.LeftUpperLeg, Bone.LeftLowerLeg, 0.065f, Leg); Limb(Bone.RightUpperLeg, Bone.RightLowerLeg, 0.065f, Leg);
            Limb(Bone.LeftLowerLeg, Bone.LeftFoot, 0.055f, Leg); Limb(Bone.RightLowerLeg, Bone.RightFoot, 0.055f, Leg);
            foreach (var h in new[] { s.handL, s.handR }) limbs.Add(new PopLimb(h, h, Mathf.Max(s.hand * 0.6f, s.eye * 0.05f), Hand));
            s.limbs = limbs.ToArray();
            return s;
        }
    }
}
