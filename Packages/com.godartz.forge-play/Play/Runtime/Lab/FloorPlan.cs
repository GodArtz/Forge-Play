using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// A planta do mapa, em escala: sai das próprias peças da sala, então o que muda de lugar lá muda aqui.
    /// Uma seta mostra onde você está e para onde olha.
    /// </summary>
    internal sealed class FloorPlan : VisualElement {
        private struct Piece {
            public Vector2 at, half;
            public float turn, high;
        }

        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly float _scale, _size;
        private Vector2 _you;
        private float _yaw;
        private bool _here;
        private int _chosen;

        /// <param name="room">A sala, ou null: aí a planta fica vazia.</param>
        public FloorPlan(Transform room, float size) {
            _size = size;
            _scale = size / (TestRoom.Half * 2f);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            if (room == null) return;
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>(true)) {
                // Só o que se contorna andando: enfeites, letras e o próprio chão ficam de fora.
                if (!r.TryGetComponent<BoxCollider>(out _) || r.name == "Chão" || r.name == "Borda" || r.name.StartsWith("Teto")) continue;
                var t = r.transform;
                var at = room.InverseTransformPoint(t.position);
                var size3 = t.lossyScale;
                if (at.y - size3.y * 0.5f > 1.9f) continue;
                _pieces.Add(new Piece { at = new Vector2(at.x, at.z), half = new Vector2(size3.x, size3.z) * 0.5f, turn = Mathf.DeltaAngle(room.eulerAngles.y, t.eulerAngles.y), high = at.y + size3.y * 0.5f });
            }
            _pieces.Sort((a, b) => a.high.CompareTo(b.high));
        }

        /// <summary>De metros na sala para a planta.</summary>
        public Vector2 At(float x, float z) => new Vector2(_size * 0.5f + x * _scale, _size * 0.5f - z * _scale);

        /// <param name="yaw">Para onde a pessoa olha, na sala.</param>
        public void Paint(Vector3 you, float yaw, bool here, int chosen) {
            var at = new Vector2(you.x, you.z);
            if (here == _here && chosen == _chosen && (at - _you).sqrMagnitude < 0.0004f && Mathf.Abs(Mathf.DeltaAngle(yaw, _yaw)) < 0.5f) return;
            (_you, _yaw, _here, _chosen) = (at, yaw, here, chosen);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext to) {
            var p = to.painter2D;
            // Um quadrado a cada 5 metros, para dar noção de distância.
            p.lineWidth = 1.5f;
            p.strokeColor = new Color(1f, 1f, 1f, 0.07f);
            for (var m = -10f; m <= 10f; m += 5f) {
                Line(p, At(m, -TestRoom.Half), At(m, TestRoom.Half));
                Line(p, At(-TestRoom.Half, m), At(TestRoom.Half, m));
            }
            p.lineWidth = 7f;
            p.lineCap = LineCap.Round;
            for (var i = 1; i < TestRoom.Places.Length; i++) {
                var way = TestRoom.Ways[i];
                p.strokeColor = i == _chosen ? WallPage.Red : new Color(1f, 1f, 1f, 0.13f);
                Line(p, At(way.x * 0.24f, way.y * 0.24f), At(way.x, way.y));
            }
            foreach (var b in _pieces) {
                p.fillColor = Color.Lerp(new Color(0.24f, 0.24f, 0.26f), new Color(0.52f, 0.52f, 0.55f), b.high / 2.5f);
                var a = b.turn * Mathf.Deg2Rad;
                Vector2 right = new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * Mathf.Max(b.half.x, 0.06f), ahead = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * Mathf.Max(b.half.y, 0.06f);
                p.BeginPath();
                for (var i = 0; i < 4; i++) {
                    var c = b.at + right * (i == 0 || i == 3 ? -1f : 1f) + ahead * (i < 2 ? -1f : 1f);
                    if (i == 0) p.MoveTo(At(c.x, c.y)); else p.LineTo(At(c.x, c.y));
                }
                p.ClosePath();
                p.Fill();
            }
            if (!_here) return;
            var turn = _yaw * Mathf.Deg2Rad;
            Vector2 on = At(_you.x, _you.y), front = new Vector2(Mathf.Sin(turn), -Mathf.Cos(turn)), side = new Vector2(-front.y, front.x);
            p.BeginPath();
            p.fillColor = new Color(1f, 1f, 1f, 0.16f);
            p.MoveTo(on);
            p.LineTo(on + (front + side * 0.6f) * 64f);
            p.LineTo(on + (front - side * 0.6f) * 64f);
            p.ClosePath();
            p.Fill();
            p.BeginPath();
            p.fillColor = Color.white;
            p.strokeColor = WallPage.Ink;
            p.lineWidth = 3f;
            p.lineJoin = LineJoin.Round;
            p.MoveTo(on + front * 20f);
            p.LineTo(on - front * 13f + side * 13f);
            p.LineTo(on - front * 6f);
            p.LineTo(on - front * 13f - side * 13f);
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        private static void Line(Painter2D p, Vector2 a, Vector2 b) {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }
    }
}
