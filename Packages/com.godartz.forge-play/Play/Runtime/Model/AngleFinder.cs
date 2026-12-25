using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Escolhe o ângulo olhando a pose: põe a câmera em vários lugares, mede o que cada um mostra e fica com um dos melhores.
    /// Não desenha nada: só contas com os ossos, uma vez por pedido.
    /// </summary>
    public sealed partial class ModelCamera {
        private const int Looks = 30;
        private const float Margin = 0.045f;
        private bool _asks, _other;
        private float _much, _again, _high = 46f, _top, _under;
        private int _fixes;
        /// <summary>Alguém no chão: a câmera não olha de baixo.</summary>
        private bool _low;

        private sealed class Seen {
            public Vector3 face, way;
            public float eye;
            /// <summary>Para onde o selo está virado e onde ele fica; zero sem selo.</summary>
            public Vector3 sign, signAt;
            /// <summary>Olha para outra cópia: ficar de lado é o certo.</summary>
            public bool aside;
            /// <summary>Têm de aparecer: alto da cabeça, orelhas e o que a pose levanta.</summary>
            public readonly List<Vector3> must = new List<Vector3>();
            /// <summary>Mãos que podem ficar fora, mas não pela metade.</summary>
            public readonly List<Vector3> loose = new List<Vector3>();
            /// <summary>O que o título não pode tapar: queixo e cantos do selo na mão.</summary>
            public readonly List<Vector3> clear = new List<Vector3>();
        }

        private readonly List<Seen> _seen = new List<Seen>();
        private readonly List<Vector3> _blocks = new List<Vector3>();

        /// <param name="other">Outro ângulo. Falso: só conserta o de agora, se a pose nova não couber nele.</param>
        /// <param name="high">Até onde a câmera pode subir, em graus.</param>
        /// <param name="top">Quanto do alto da foto é do título da moldura.</param>
        /// <param name="under">Até que altura vai o título de baixo: o rosto e o selo na mão ficam acima dele.</param>
        internal void Search(bool other, float much, float high = 46f, float top = 0f, float under = 0f) {
            (_high, _top, _under) = (high, top, under);
            _other = other || _asks && _other;
            _asks = true;
            _fixes = 0;
            _much = much;
        }

        /// <summary>O ângulo é o da foto pronta: nada de procurar outro.</summary>
        internal void Stay() { _asks = _other = false; _again = 0f; }

        private void Find() {
            _asks = false;
            var other = _other;
            _other = false;
            See();
            if (_seen.Count == 0) return;
            _low = _seen.Exists(s => { var floor = float.MaxValue; foreach (var p in s.must) floor = Mathf.Min(floor, p.y); return s.face.y - floor < s.eye * 0.72f; });
            var was = Values();
            var bad = Judge(out _);
            if (!other && bad < 1.2f) {
                // Coube agora; depois que o olhar e a cabeça chegam ao lugar, confere uma vez mais.
                if (_fixes++ < 1) _again = 0.6f;
                return;
            }
            // A respiração e o cabelo ainda assentam: confere de novo logo depois.
            if (_fixes++ < 2) _again = 0.3f;
            var best = was;
            var least = float.MaxValue;
            var wait = _wait;
            // Enquanto procura, as luzes não acompanham a câmera.
            _wait = 1f;
            for (var i = 0; i < Looks; i++) {
                Guess(was, other, i);
                Fitted();
                var cost = Judge(out var away) + Studio.Roll(0f, other ? 1.1f : 0.2f);
                var far = Mathf.Abs(Mathf.DeltaAngle(Orbit, was.Item4)) / 45f + Mathf.Abs(Pitch - was.Item5) / 22f + Mathf.Abs(Roll - was.Item6) / 18f + Mathf.Abs(Fov - was.Item7) / 28f;
                // Outro ângulo tem de parecer outro; um conserto muda o mínimo.
                cost += other ? Mathf.Max(0f, 0.4f + _much * 0.7f - far) * 2.5f : far * 1.6f;
                cost += Mathf.Max(0f, Distance - 1.45f) * 2f;
                if (cost >= least) continue;
                least = cost;
                best = Values();
            }
            Put(best);
            _shot = null;
            _reach = 0f;
            Measure();
            // O fundo que acompanha a câmera acha o lugar dele de novo.
            if (Studio.Look.said != "") Studio.Look.face = StudioLook.Free;
            _wait = wait;
            Aim();
        }

        private void Put((float, float, float, float, float, float, float) v) => (Distance, Lift, Slide, Orbit, Pitch, Roll, Fov) = v;

        private void Guess((float, float, float, float, float, float, float) was, bool other, int i) {
            var eye = _session.Body.EyeHeight;
            Put(was);
            if (!other && i == 0) return;
            var much = other ? _much : 0.2f;
            float R(float by) => Studio.Roll(-by, by);
            if (other && Studio.Roll(0f, 1f) < much) {
                var all = CameraShot.All;
                var shot = all[Mathf.Min(all.Length - 1, (int)Studio.Roll(0f, all.Length))];
                if (!shot.shoulder && shot.pitch <= _high) (Distance, Orbit, Pitch, Roll, Fov) = (shot.distance, shot.orbit * (Studio.Roll(0f, 1f) < 0.5f ? -1f : 1f), shot.pitch, shot.roll, shot.fov);
            }
            Orbit = Mathf.Repeat(Orbit + R(12f + 50f * much) + 180f, 360f) - 180f;
            Pitch = Mathf.Clamp(Pitch + R(4f + 16f * much), _low ? 2f : -24f, _high);
            Roll = Studio.Roll(0f, 1f) < 0.35f * much ? R(14f) : Roll * Studio.Roll(0f, 1f);
            Fov = Mathf.Clamp(Fov + R(3f + 14f * much), 20f, 66f);
            Distance = Mathf.Clamp(Mathf.Lerp(Distance, 1f, 0.6f) * (1f + R(0.12f)), 0.85f, 1.5f);
            Lift = R(0.05f) * eye;
            Slide = R(0.04f + 0.08f * much) * eye;
        }

        /// <summary>Chega para trás e para o lado até caber o que precisa aparecer.</summary>
        private void Fitted() {
            for (var n = 0; n < 4; n++) {
                _reach = 0f;
                Measure();
                Aim();
                Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                foreach (var s in _seen) foreach (var p in s.must) {
                    var q = _camera.WorldToViewportPoint(p);
                    if (q.z < 0.05f) { Distance = Mathf.Min(3f, Distance * 1.3f); min = max = Vector2.one * 0.5f; continue; }
                    min = Vector2.Min(min, q);
                    max = Vector2.Max(max, q);
                }
                if (_under > 0f) foreach (var s in _seen) foreach (var p in s.clear) {
                    var q = _camera.WorldToViewportPoint(p);
                    if (q.z > 0.05f) min.y = Mathf.Min(min.y, q.y - _under + Margin);
                }
                const float room = 1f - Margin * 2f;
                var wide = Mathf.Max((max.x - min.x) / room, (max.y - min.y) / (room - _top));
                if (wide > 1f) Distance = Mathf.Min(3f, Distance * Mathf.Min(1.5f, wide * 1.02f));
                Vector2 off = default;
                for (var i = 0; i < 2; i++) off[i] = wide > 1f ? (min[i] + max[i]) * 0.5f - 0.5f + _top * 0.5f * i : max[i] > 1f - Margin - _top * i ? max[i] - 1f + Margin + _top * i : min[i] < Margin ? min[i] - Margin : 0f;
                if (wide <= 1f && off.sqrMagnitude < 0.00002f) return;
                var tall = 2f * _reach * Distance;
                off = Quaternion.Euler(0f, 0f, Roll) * new Vector2(off.x * tall * Aspect, off.y * tall);
                Slide = Mathf.Clamp(Slide + off.x, -1f, 1f);
                Lift = Mathf.Clamp(Lift + off.y, -1f, 1f);
            }
            _reach = 0f;
            Measure();
            Aim();
        }

        private void See() {
            _seen.Clear();
            _blocks.Clear();
            if (_reach <= 0f) return;
            _camera.aspect = Aspect;
            if (!_model.Present) { Add(_session, true); return; }
            foreach (var c in _model.Cast) if (c.Present && !Hides(c)) Add(c.copy.Session, Group || c == _model.Current);
        }

        private void Add(PlaySession who, bool wanted) {
            var animator = who.Rig.animator;
            if (!animator.isHuman) return;
            FaceRig.Where(who, out var face, out var turn, out var eye);
            var head = animator.GetBoneTransform(Bone.Head).position;
            var s = new Seen { face = face, way = turn * Vector3.forward, eye = eye };
            var crown = Above(who, animator.GetBoneTransform(Bone.Head), eye);
            // As orelhas são medidas para cima; com a cabeça de lado elas vão junto.
            foreach (var x in new[] { -0.12f, 0.12f }) s.must.Add(head + turn * new Vector3(x * eye, crown + eye * 0.05f, 0f));
            s.must.Add(face - turn * Vector3.up * (eye * 0.1f));
            s.clear.Add(s.must[s.must.Count - 1]);
            var whole = Frame == PhotoFrame.Body;
            foreach (var side in new[] { 0, 1 }) {
                Vector3 B(Bone left) => animator.GetBoneTransform((Bone)((int)left + side)).position;
                Vector3 elbow = B(Bone.LeftLowerArm), wrist = B(Bone.LeftHand);
                var middle = animator.GetBoneTransform(side == 0 ? Bone.LeftMiddleProximal : Bone.RightMiddleProximal);
                var way = ((middle != null ? middle.position : wrist * 2f - elbow) - wrist).normalized;
                var tip = wrist + way * (eye * 0.1f);
                // Em busto e rosto só conta a mão que subiu.
                var up = whole || wrist.y > face.y - eye * (Frame == PhotoFrame.Face ? 0.12f : 0.34f);
                (up ? s.must : s.loose).Add(wrist);
                (up ? s.must : s.loose).Add(tip);
                if (whole) {
                    var hip = B(Bone.LeftUpperLeg);
                    s.must.Add(hip);
                    s.must.Add(hip + (hip - animator.GetBoneTransform(Bone.Hips).position).normalized * eye * 0.07f);
                    s.must.Add(elbow);
                    var foot = B(Bone.LeftFoot);
                    var toes = animator.GetBoneTransform(side == 0 ? Bone.LeftToes : Bone.RightToes);
                    s.must.Add(foot - Vector3.up * eye * 0.03f);
                    // Deitado, é a ponta do pé que sai da foto.
                    s.must.Add(foot + ((toes != null ? toes.position : foot + who.Avatar.transform.forward) - foot).normalized * eye * 0.17f);
                }
                for (var k = 0; k < 4; k++) _blocks.Add(Vector3.Lerp(elbow, wrist, k / 3f));
                _blocks.Add(wrist + way * (eye * 0.05f));
                _blocks.Add(tip);
            }
            _blocks.Add(head);
            _blocks.Add(face);
            var member = _model.Cast.FirstOrDefault(c => c.Present && c.copy.Session == who);
            s.aside = member != null && (member.gaze == ModelGaze.Each || _model.Team != null && _model.Team.Close);
            var prop = member?.prop;
            if (member?.item != null && Frame != PhotoFrame.Face) {
                _corners.Clear();
                member.item.Corners(_corners);
                s.must.AddRange(_corners);
            }
            if (prop != null && Frame != PhotoFrame.Face) {
                _corners.Clear();
                prop.Corners(_corners);
                s.must.AddRange(_corners);
                foreach (var p in _corners) _blocks.Add(p);
                if (prop.Legs <= 0f) s.clear.AddRange(_corners);
                // Jogado para o alto, ele passa por outros lugares: nenhum deles pode tapar o rosto.
                if (member.move.Moves && member.track != null) for (var f = 0; f < member.track.at.Length; f += 2) {
                    var p = member.Body.TransformPoint(member.track.at[f]);
                    foreach (var way in new[] { prop.Body.right * 0.07f, prop.Body.right * -0.07f, prop.Body.up * 0.1f, prop.Body.up * -0.1f }) _blocks.Add(p + way * eye);
                }
                s.sign = prop.Body.forward;
                s.signAt = prop.Body.position;
            }
            if (wanted) _seen.Add(s);
        }

        private float Judge(out float away) {
            var cost = 0f;
            away = 0f;
            var from = _camera.transform.position;
            // Num abraço basta ver bem um dos rostos: o outro está encostado nele.
            var hug = _model.Team != null && _model.Team.still;
            var faced = float.MaxValue;
            foreach (var s in _seen) {
                foreach (var p in s.must) {
                    Vector2 q = _camera.WorldToViewportPoint(p);
                    var over = Mathf.Max(Mathf.Max(-q.x, q.x - 1f), Mathf.Max(-q.y, q.y - 1f + _top)) + 0.015f;
                    if (over > 0f) cost += 2f + over * 12f;
                }
                for (var i = 0; i < s.loose.Count; i += 2) {
                    bool In(Vector3 p) { Vector2 q = _camera.WorldToViewportPoint(p); return q.x > 0.01f && q.x < 0.99f && q.y > 0.01f && q.y < 0.99f; }
                    if (In(s.loose[i]) != In(s.loose[i + 1])) cost += 1.5f;
                }
                var angle = Vector3.Angle(s.way, from - s.face);
                if (s.aside) angle = Mathf.Max(0f, angle - 50f);
                away = Mathf.Max(away, angle);
                var turned = angle < 38f ? 0f : angle < 72f ? (angle - 38f) / 34f * 1.3f : 1.3f + (angle - 72f) / 12f;
                // De perfil um para o outro: nenhum dos dois pode acabar de costas para a foto.
                turned += Mathf.Max(0f, angle - 82f) / 6f;
                if (hug) faced = Mathf.Min(faced, turned); else cost += turned;
                // De lado, o selo não se lê.
                if (s.sign != Vector3.zero) cost += Mathf.Max(0f, Vector3.Angle(s.sign, from - s.signAt) - 40f) / 20f;
                var line = s.face - from;
                var far = line.magnitude;
                line /= far;
                var hid = 0f;
                foreach (var b in _blocks) {
                    var along = Vector3.Dot(b - from, line);
                    if (along < 0.02f || along > far - s.eye * 0.015f || (b - s.face).sqrMagnitude < 0.000001f) continue;
                    hid = Mathf.Max(hid, 1f - Vector3.Distance(b, from + line * along) / (s.eye * 0.075f));
                }
                cost += hid * (hug ? 1f : 5f);
            }
            return hug && _seen.Count > 0 ? cost + faced : cost;
        }
    }
}
