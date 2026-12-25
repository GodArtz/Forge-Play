using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodArtz.Forge.Play {
    [Serializable]
    public struct DollyPoint {
        public Vector3 position;
        public Quaternion rotation;
        public float zoom, exposure, aperture, focalDistance;
    }

    public enum DollyControl { Time, Speed }
    public enum DollyEase { Ends, None }
    public enum DollyShape { Smooth, Straight }
    /// <summary>Repetir fecha o caminho, do último ponto de volta ao primeiro.</summary>
    public enum DollyCycle { None, Repeat, PingPong }

    /// <summary>Percurso da câmera por pontos, com curva que passa por todos eles.</summary>
    public sealed class PhotoDolly {
        public const float MinDuration = 1f, MaxDuration = 60f, MinSpeed = 0.1f, MaxSpeed = 10f, NormalDuration = 3f, NormalSpeed = 1f;
        public const int MaxPoints = 100;
        // Pedaços por trecho na medida do caminho, e quantos metros vale um grau de giro.
        private const int Steps = 24;
        private const float TurnWeight = 0.006f;

        [Serializable]
        private sealed class Sheet {
            public string format = "GodArtz Forge Dolly";
            public int version = 2;
            public string anchor;
            public float duration, speed = NormalSpeed;
            /// <summary>Só na versão 1: ida e volta.</summary>
            public bool loop;
            public DollyControl control;
            public DollyEase ease;
            public DollyShape shape;
            public DollyCycle cycle;
            public DollyPoint[] points;
        }

        private readonly List<float> _along = new List<float>();
        private bool _measured;
        private DollyShape _shape;
        private DollyCycle _cycle;
        private float _last;

        public readonly List<DollyPoint> Points = new List<DollyPoint>();
        /// <summary>A que o percurso está preso: todos os pontos são relativos a ela.</summary>
        public PhotoAnchor Anchor { get; private set; }
        public float Duration { get; set; } = NormalDuration;
        /// <summary>Metros por segundo, quando o controle é por velocidade.</summary>
        public float Speed { get; set; } = NormalSpeed;
        public DollyControl Control { get; set; }
        public DollyEase Ease { get; set; }
        public DollyShape Shape { get => _shape; set { _shape = value; _measured = false; } }
        public DollyCycle Cycle { get => _cycle; set { _cycle = value; _measured = false; } }
        public bool Playing { get; private set; }
        public float Time { get; private set; }
        /// <summary>Passou por um ponto neste quadro.</summary>
        public bool Reached { get; private set; }

        private bool Closed => _cycle == DollyCycle.Repeat && Points.Count > 2;
        public int Segments => Points.Count < 2 ? 0 : Closed ? Points.Count : Points.Count - 1;
        /// <summary>Segundos de uma passada completa.</summary>
        public float Total => Control == DollyControl.Time ? Duration : Mathf.Max(0.1f, Length / Speed);

        /// <summary>O primeiro ponto decide a âncora do percurso.</summary>
        public void Add(PhotoAnchor anchor, DollyPoint p) {
            if (Points.Count == 0) Anchor = anchor;
            Points.Add(p);
            _measured = false;
        }

        public void RemoveLast() {
            if (Points.Count > 0) Points.RemoveAt(Points.Count - 1);
            _measured = false;
            if (Points.Count < 2) Stop();
        }

        public void Clear() { Points.Clear(); _measured = false; Stop(); }
        public void Play() { Playing = Points.Count >= 2; Time = 0f; _last = -1f; }
        public void Stop() { Playing = Reached = false; }

        public DollyPoint Tick(float dt) {
            // O primeiro quadro mostra o primeiro ponto.
            if (_last >= 0f) Time += dt;
            var t = Time / Total;
            if (Cycle == DollyCycle.None && t >= 1f) { Playing = false; t = 1f; }
            else if (Cycle == DollyCycle.Repeat) t = Mathf.Repeat(t, 1f);
            else if (Cycle == DollyCycle.PingPong) t = Mathf.PingPong(t, 1f);
            var x = Find(t);
            Reached = _last < 0f || Mathf.FloorToInt(x + 1e-4f) != Mathf.FloorToInt(_last + 1e-4f);
            _last = x;
            return Curve(x);
        }

        /// <summary>Velocidade igual no caminho todo, sem correr onde os pontos estão longe um do outro.</summary>
        private float Find(float t) {
            t = Mathf.Clamp01(t);
            if (Ease == DollyEase.Ends && Cycle != DollyCycle.Repeat) t = t * t * (3f - 2f * t);
            var want = t * Length;
            int lo = 0, hi = _along.Count - 1;
            if (hi < 1) return 0f;
            while (hi - lo > 1) {
                var mid = (lo + hi) / 2;
                if (_along[mid] <= want) lo = mid; else hi = mid;
            }
            var part = _along[hi] - _along[lo];
            return (lo + (part > 1e-6f ? Mathf.Clamp01((want - _along[lo]) / part) : 0f)) / Steps;
        }

        private float Length {
            get {
                if (!_measured) Measure();
                return _along.Count > 0 ? _along[_along.Count - 1] : 0f;
            }
        }

        private void Measure() {
            _measured = true;
            _along.Clear();
            if (Points.Count == 0) return;
            _along.Add(0f);
            var before = Curve(0f);
            for (var i = 1; i <= Segments * Steps; i++) {
                var p = Curve(i / (float)Steps);
                // Girar parado também é caminho: sem isso dois pontos no mesmo lugar dariam um salto.
                _along.Add(_along[i - 1] + Vector3.Distance(before.position, p.position) + Quaternion.Angle(before.rotation, p.rotation) * TurnWeight + 1e-5f);
                before = p;
            }
        }

        /// <param name="x">0 é o primeiro ponto, 1 o segundo, 1,5 o meio do caminho até o terceiro.</param>
        public DollyPoint Curve(float x) {
            var count = Points.Count;
            if (count < 2) return Points[0];
            var i = Mathf.Clamp(Mathf.FloorToInt(x), 0, Segments - 1);
            var t = x - i;
            DollyPoint b = Points[i], c = Points[(i + 1) % count];
            Vector4 qb = V(b.rotation), qc = Near(V(c.rotation), qb), q, v;
            Vector3 at;
            if (Shape == DollyShape.Straight) {
                at = Vector3.Lerp(b.position, c.position, t);
                var turn = Quaternion.Slerp(b.rotation, c.rotation, t);
                q = V(turn);
                v = Vector4.Lerp(F(b), F(c), t);
            } else {
                bool first = !Closed && i == 0, last = !Closed && i + 2 >= count;
                DollyPoint a = first ? b : Points[(i - 1 + count) % count], d = last ? c : Points[(i + 2) % count];
                // Nas pontas, um vizinho imaginário mantém a direção.
                var before = first ? 2f * b.position - c.position : a.position;
                var after = last ? 2f * c.position - b.position : d.position;
                q = Spline(Near(V(a.rotation), qb), qb, qc, Near(V(d.rotation), qc), t).normalized;
                v = Spline(F(a), F(b), F(c), F(d), t);
                at = Spline(before, b.position, c.position, after, t);
            }
            return new DollyPoint {
                position = at, rotation = new Quaternion(q.x, q.y, q.z, q.w),
                zoom = Mathf.Clamp(v.x, PhotoShot.MinFov, PhotoShot.MaxFov), exposure = Mathf.Clamp(v.y, PhotoShot.MinExposure, PhotoShot.MaxExposure),
                aperture = Mathf.Clamp(v.z, PhotoShot.MinAperture, PhotoShot.MaxAperture), focalDistance = Mathf.Max(0f, v.w)
            };
        }

        private static Vector4 V(Quaternion q) => new Vector4(q.x, q.y, q.z, q.w);
        private static Vector4 F(DollyPoint p) => new Vector4(p.zoom, p.exposure, p.aperture, p.focalDistance);
        // A mesma rotação tem dois jeitos de ser escrita; o mais perto evita uma volta inteira.
        private static Vector4 Near(Vector4 q, Vector4 to) => Vector4.Dot(q, to) < 0f ? -q : q;

        private static Vector4 Spline(Vector4 a, Vector4 b, Vector4 c, Vector4 d, float t) =>
            0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));

        public string ToJson() => JsonUtility.ToJson(new Sheet {
            anchor = Anchor.ToString(), duration = Duration, speed = Speed, control = Control, ease = Ease, shape = Shape, cycle = Cycle, points = Points.ToArray()
        }, true);

        /// <summary>Troca o percurso atual pelo do texto. Se ele não servir, nada muda.</summary>
        public bool FromJson(string json) {
            Sheet s;
            try { s = JsonUtility.FromJson<Sheet>(json); } catch (ArgumentException) { return false; }
            if (s?.points == null || s.points.Length == 0 || s.points.Length > MaxPoints || s.format != "GodArtz Forge Dolly" || !Enum.TryParse(s.anchor, out PhotoAnchor anchor)) return false;
            foreach (var p in s.points) if (V(p.rotation).sqrMagnitude < 0.5f) return false;
            Stop();
            Anchor = anchor;
            Points.Clear();
            Points.AddRange(s.points);
            Duration = Mathf.Clamp(s.duration, MinDuration, MaxDuration);
            Speed = Mathf.Clamp(s.speed, MinSpeed, MaxSpeed);
            Control = (DollyControl)Mathf.Clamp((int)s.control, 0, 1);
            Ease = (DollyEase)Mathf.Clamp((int)s.ease, 0, 1);
            Shape = (DollyShape)Mathf.Clamp((int)s.shape, 0, 1);
            Cycle = s.version < 2 && s.loop ? DollyCycle.PingPong : (DollyCycle)Mathf.Clamp((int)s.cycle, 0, 2);
            return true;
        }
    }
}
