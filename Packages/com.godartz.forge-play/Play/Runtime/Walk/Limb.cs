using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Perna ou braço que dobra sempre no eixo de verdade do joelho ou do cotovelo.
    /// Dobrar em qualquer outro eixo faz o humanoide do Unity virar o membro meia-volta quando ele fica quase reto.
    /// </summary>
    internal sealed class Limb {
        public readonly Transform upper, lower, end;
        /// <summary>Eixo da dobra no espaço do osso de cima; girar para o lado positivo fecha o membro.</summary>
        private readonly Vector3 _hinge;
        private readonly Quaternion _rest;
        private readonly float _restAngle;

        /// <param name="like">Membro já medido em outro esqueleto com os mesmos ossos.</param>
        public Limb(Transform upper, Transform lower, Transform end, Limb like) {
            this.upper = upper; this.lower = lower; this.end = end;
            _hinge = like._hinge; _rest = like._rest; _restAngle = like._restAngle;
        }

        /// <param name="stretch">Põe o esqueleto na pose parada com este membro mais ou menos esticado.</param>
        public Limb(Transform upper, Transform lower, Transform end, Action<float> stretch) {
            this.upper = upper; this.lower = lower; this.end = end;
            stretch(-0.5f);
            var bent = Relative;
            var bentAngle = Angle;
            stretch(0.4f);
            _rest = Relative;
            _restAngle = Angle;
            (bent * Quaternion.Inverse(_rest)).ToAngleAxis(out var turned, out _hinge);
            if (turned > 180f) { turned = 360f - turned; _hinge = -_hinge; }
            if (turned < 1f || Mathf.Abs(bentAngle - _restAngle) < 1f) throw new InvalidOperationException("Não deu para medir a dobra de " + lower.name);
            if (bentAngle > _restAngle) _hinge = -_hinge;
        }

        public Vector3 Hinge => _hinge;
        public Quaternion Rest => _rest;
        public float RestAngle => _restAngle;

        private Quaternion Relative => Quaternion.Inverse(upper.rotation) * lower.rotation;
        private float Angle => Vector3.Angle(upper.position - lower.position, end.position - lower.position);
        public float Length => Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, end.position);

        /// <summary>Leva a ponta até "goal" com a junta apontando para "bend". Nunca estica por completo.</summary>
        public void Reach(Vector3 goal, Vector3 bend, float straightest = 174f) {
            var root = upper.position;
            float a = Vector3.Distance(root, lower.position), b = Vector3.Distance(lower.position, end.position);
            var to = goal - root;
            var longest = Mathf.Sqrt(a * a + b * b - 2f * a * b * Mathf.Cos(straightest * Mathf.Deg2Rad));
            var far = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.1f * a, longest);
            var inside = Mathf.Acos(Mathf.Clamp((a * a + b * b - far * far) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
            lower.rotation = upper.rotation * (Quaternion.AngleAxis(_restAngle - inside, _hinge) * _rest);
            var line = Quaternion.Inverse(upper.rotation) * (end.position - root);
            var axis = Vector3.Cross(bend, to);
            if (axis.sqrMagnitude < 1e-8f || line.sqrMagnitude < 1e-12f) return;
            var keep = Quaternion.Inverse(upper.rotation) * lower.rotation;
            upper.rotation = Quaternion.LookRotation(to, axis) * Quaternion.Inverse(Quaternion.LookRotation(line, _hinge));
            lower.rotation = upper.rotation * keep;
        }

        /// <summary>Fecha a junta nestes graus, a partir de quase reta.</summary>
        public void Fold(float degrees) =>
            lower.rotation = upper.rotation * (Quaternion.AngleAxis(_restAngle - Mathf.Clamp(174f - degrees, 20f, 174f), _hinge) * _rest);

        /// <summary>Quanto a junta está fechada agora, em graus.</summary>
        public float Folded => 174f - Mathf.Min(174f, Angle);
    }
}
