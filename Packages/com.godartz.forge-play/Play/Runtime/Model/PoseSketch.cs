using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O desenho de uma foto pronta antes de ela ser usada: o corpo do seu avatar em traços, na pose e no ângulo do preset.
    /// Sai das mesmas receitas das poses, sem gravar clipe nem ligar câmera.
    /// </summary>
    internal static class PoseSketch {
        private struct Stroke {
            public Vector3 a, b;
            public float wide;
        }

        private static readonly (Bone a, Bone b, float wide)[] Limbs = {
            (Bone.LeftUpperLeg, Bone.LeftLowerLeg, 1f), (Bone.LeftLowerLeg, Bone.LeftFoot, 0.75f), (Bone.RightUpperLeg, Bone.RightLowerLeg, 1f), (Bone.RightLowerLeg, Bone.RightFoot, 0.75f),
            (Bone.LeftUpperArm, Bone.LeftLowerArm, 0.62f), (Bone.LeftLowerArm, Bone.LeftHand, 0.52f), (Bone.RightUpperArm, Bone.RightLowerArm, 0.62f), (Bone.RightLowerArm, Bone.RightHand, 0.52f)
        };

        /// <summary>Uma pessoa em traços, já no lugar dela no estúdio. O último é a cabeça.</summary>
        private static List<Stroke> Person(PoseSculptor s, PoseRecipe pose, bool flip, Vector3 at, float turn, SealLook seal) {
            // A pose com selo conta com o tamanho dele.
            if (pose.seal) s.Use(seal);
            s.Reset();
            pose.shape(s, 0.2f);
            s.Use(null);
            var whole = Quaternion.Euler(0f, turn, 0f);
            var own = Quaternion.Euler(0f, s.Facing, 0f);
            Vector3 P(Vector3 p) {
                p = own * p;
                if (flip) p.x = -p.x;
                return at + whole * p;
            }
            var thick = s.Thigh * 1.5f;
            var all = new List<Stroke>();
            void Add(Vector3 a, Vector3 b, float wide) => all.Add(new Stroke { a = P(a), b = P(b), wide = wide });
            Vector3 hips = s.At(Bone.Hips), neck = (s.At(Bone.LeftUpperArm) + s.At(Bone.RightUpperArm)) * 0.5f;
            foreach (var (a, b, wide) in Limbs) Add(s.At(a), s.At(b), thick * wide);
            foreach (var (hand, side) in new[] { (Bone.LeftHand, -1), (Bone.RightHand, 1) }) {
                var from = s.At(side < 0 ? Bone.LeftLowerArm : Bone.RightLowerArm);
                Add(s.At(hand), s.At(hand) + (s.At(hand) - from).normalized * s.Hand * 0.45f, thick * 0.6f);
            }
            Add(hips, Vector3.Lerp(hips, neck, 0.5f), thick * 1.25f);
            Add(Vector3.Lerp(hips, neck, 0.45f), neck, thick * 1.45f);
            Add(s.At(Bone.LeftUpperArm), s.At(Bone.RightUpperArm), thick * 0.7f);
            var face = s.NearHead(1, 0f, s.Eyes.y, s.Eyes.z * 0.4f);
            Add(face, face, s.Skull * 3.6f);
            return all;
        }

        /// <summary>Põe o desenho num quadro. O quadro só é pintado uma vez.</summary>
        public static void Fill(VisualElement shot, PhotoMix mix, PoseSculptor s) {
            var all = new List<List<Stroke>>();
            var team = mix.Team;
            var held = mix.seal ?? new SealLook();
            if (team == null) all.Add(Person(s, mix.Pose, mix.flip, Vector3.zero, 0f, held));
            else foreach (var seat in team.seats) all.Add(Person(s, seat.pose, seat.flip, new Vector3(seat.At(s).x, 0f, seat.At(s).y) * s.Eye, seat.turn, held));

            var look = Studio.Sample(mix.Look);
            mix.dress?.Invoke(look);
            Color low = look.a.Rgb, high = look.c.Rgb;
            var bright = (low.grayscale + high.grayscale) * 0.5f > 0.5f;
            var body = bright ? new Color(0.16f, 0.13f, 0.2f) : new Color(0.93f, 0.92f, 0.96f);
            shot.style.backgroundColor = Color.Lerp(low, high, 0.5f);
            var art = WallPage.Area(shot, 0f, 0f, 0f, 0f, Color.clear);
            art.style.width = art.style.height = new Length(100f, LengthUnit.Percent);
            art.generateVisualContent += to => Paint(to, all, mix, low, high, body, s.Eye);
        }

        /// <summary>Só o bonequinho da pose, de frente e um pouco de lado, para o botão dela.</summary>
        public static void Figure(VisualElement shot, PoseRecipe pose, PoseSculptor s) {
            var all = Person(s, pose, false, Vector3.zero, 24f, null);
            shot.generateVisualContent += to => Paint(to, all);
            shot.MarkDirtyRepaint();
        }

        private static void Paint(MeshGenerationContext to, List<Stroke> all) {
            var r = to.visualElement.contentRect;
            if (float.IsNaN(r.width) || r.width < 8f) return;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var s in all) foreach (var q in new[] { s.a, s.b }) {
                min = Vector2.Min(min, new Vector2(-q.x, q.y) - Vector2.one * s.wide * 0.5f);
                max = Vector2.Max(max, new Vector2(-q.x, q.y) + Vector2.one * s.wide * 0.5f);
            }
            var scale = Mathf.Min((r.width - 10f) / (max.x - min.x), (r.height - 8f) / (max.y - min.y));
            var middle = (min + max) * 0.5f;
            Vector2 See(Vector3 q) => new Vector2(r.width * 0.5f + (-q.x - middle.x) * scale, r.height * 0.5f - (q.y - middle.y) * scale);
            var p = to.painter2D;
            p.lineCap = LineCap.Round;
            // Quem está de frente fica por cima, com um contorno que o separa do corpo.
            all.Sort((a, b) => (a.a.z + a.b.z).CompareTo(b.a.z + b.b.z));
            foreach (var s in all)
                for (var pass = 0; pass < 2; pass++) {
                    var ink = pass == 0 ? new Color(0.13f, 0.13f, 0.15f) : new Color(0.88f, 0.88f, 0.9f);
                    var wide = s.wide * scale + (pass == 0 ? 2.5f : 0f);
                    Vector2 a = See(s.a), b = See(s.b);
                    p.BeginPath();
                    if ((a - b).sqrMagnitude < 0.25f) {
                        p.fillColor = ink;
                        p.Arc(a, wide * 0.5f, 0f, 360f);
                        p.Fill();
                        continue;
                    }
                    p.strokeColor = ink;
                    p.lineWidth = wide;
                    p.MoveTo(a);
                    p.LineTo(b);
                    p.Stroke();
                }
        }

        private static void Paint(MeshGenerationContext to, List<List<Stroke>> all, PhotoMix mix, Color low, Color high, Color body, float eye) {
            var r = to.visualElement.contentRect;
            if (float.IsNaN(r.width) || r.width < 8f) return;
            var p = to.painter2D;
            const int bands = 44;
            for (var i = 0; i < bands; i++) {
                p.fillColor = Color.Lerp(high, low, i / (bands - 1f));
                p.BeginPath();
                float y = r.height * i / bands, h = r.height / bands + 1f;
                p.MoveTo(new Vector2(0f, y)); p.LineTo(new Vector2(r.width, y)); p.LineTo(new Vector2(r.width, y + h)); p.LineTo(new Vector2(0f, y + h));
                p.ClosePath();
                p.Fill();
            }
            // A mesma conta da câmera da foto, em pequeno.
            var shot = CameraShot.Named(mix.shot);
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            var round = Quaternion.Euler(0f, shot.orbit + mix.turn, 0f);
            foreach (var one in all) foreach (var s in one) foreach (var q in new[] { s.a, s.b }) {
                var v = Quaternion.Inverse(round) * q;
                min = Vector3.Min(min, v - Vector3.one * s.wide * 0.5f);
                max = Vector3.Max(max, v + Vector3.one * s.wide * 0.5f);
            }
            var frame = mix.frame ?? shot.frame;
            if (frame != PhotoFrame.Body) min.y = Mathf.Lerp(max.y, min.y, frame == PhotoFrame.Face ? 0.36f : 0.62f);
            var middle = round * ((min + max) * 0.5f);
            var reach = Mathf.Max((max.y - min.y) * 0.5f, (max.x - min.x) * 0.5f / (4f / 3f)) * 1.12f;
            var turn = Quaternion.Euler(0f, shot.orbit + mix.turn + 180f, 0f) * Quaternion.Euler(shot.pitch, 0f, 0f);
            var tan = Mathf.Tan(shot.fov * 0.5f * Mathf.Deg2Rad);
            middle += turn * new Vector3(shot.slide * eye, (shot.lift + mix.lift) * eye, 0f);
            var from = middle - turn * Vector3.forward * (reach * shot.distance * mix.closer / tan + (max.z - min.z) * 0.4f);
            if (from.y < eye * 0.07f) {
                from.y = eye * 0.07f;
                turn = Quaternion.LookRotation(middle - from);
            }
            var look = Quaternion.Inverse(turn * Quaternion.Euler(0f, 0f, shot.roll));
            Vector3 See(Vector3 q) {
                var v = look * (q - from);
                var z = Mathf.Max(0.05f, v.z);
                return new Vector3(r.width * 0.5f + v.x / (z * tan) * r.height * 0.5f, r.height * 0.5f - v.y / (z * tan) * r.height * 0.5f, z);
            }
            // De trás para a frente; cada um com um contorno, para os braços não sumirem no corpo.
            all.Sort((a, b) => See(b[b.Count - 1].a).z.CompareTo(See(a[a.Count - 1].a).z));
            var edge = Color.Lerp(body, Color.Lerp(low, high, 0.5f), 0.75f);
            p.lineCap = LineCap.Round;
            foreach (var one in all) {
                one.Sort((a, b) => (See(b.a).z + See(b.b).z).CompareTo(See(a.a).z + See(a.b).z));
                foreach (var s in one) {
                    Vector3 a = See(s.a), b = See(s.b);
                    var wide = s.wide / ((a.z + b.z) * 0.5f * tan) * r.height * 0.5f;
                    for (var pass = 0; pass < 2; pass++) {
                        var ink = pass == 0 ? edge : body;
                        var w = pass == 0 ? wide + 5f : wide;
                        p.BeginPath();
                        if (((Vector2)(a - b)).sqrMagnitude < 1f) {
                            p.fillColor = ink;
                            p.Arc(a, w * 0.5f, 0f, 360f);
                            p.Fill();
                            continue;
                        }
                        p.strokeColor = ink;
                        p.lineWidth = w;
                        p.MoveTo(a);
                        p.LineTo(b);
                        p.Stroke();
                    }
                }
            }
        }
    }
}
