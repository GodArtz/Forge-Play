using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Quem mora perto das camas sai de cena quando a pessoa pede, para ninguém acordar com um vulto ao lado.
    /// Os bichos ficam.
    /// </summary>
    internal abstract partial class RestRoom {
        /// <summary>Até onde alguém conta como perto de uma cama, em metros.</summary>
        internal const float Bedside = 20f;

        /// <summary>Um personagem do lugar: as peças dele e se está em cena.</summary>
        internal sealed class Dweller {
            public string name;
            public Critters of;
            public int first, many;
            public Func<Vector3> at;
            /// <summary>Por onde ele anda. Vazio: fica parado em at.</summary>
            public Vector3[] walk;
            public Collider block;
            /// <summary>Ele chega a qualquer canto do lugar.</summary>
            public bool roams;
            /// <summary>Quanto está em cena, de 0 a 1; antes do primeiro quadro, -1.</summary>
            public float there = -1f;
            public bool? near;
            public bool Here => there != 0f;
        }

        internal readonly List<Dweller> Dwellers = new List<Dweller>();

        protected Dweller Dwell(string name, Critters of, int first, int many, Func<Vector3> at, Transform block = null, Vector3[] walk = null, bool roams = false) {
            var d = new Dweller { name = name, of = of, first = first, many = many, at = at, block = block == null ? null : block.GetComponent<Collider>(), walk = walk, roams = roams };
            Dwellers.Add(d);
            return d;
        }

        private bool ByBed(Dweller d) {
            if (d.roams) return true;
            foreach (var p in d.walk ?? new[] { d.at() })
                foreach (var s in Spots) {
                    if (!s.Lies) continue;
                    var gap = _root.InverseTransformPoint(s.Seat) - p;
                    if (new Vector2(gap.x, gap.z).sqrMagnitude < Bedside * Bedside) return true;
                }
            return false;
        }

        /// <summary>Depois de mexer nas peças e antes de as mandar desenhar.</summary>
        protected void Settle(Critters of, float dt) {
            foreach (var d in Dwellers) {
                if (d.of != of) continue;
                var want = Rest.Look.folk && !Rest.Look.sleep || !(d.near ??= ByBed(d)) ? 1f : 0f;
                d.there = d.there < 0f ? want : Mathf.MoveTowards(d.there, want, dt / 0.7f);
                if (d.block != null && d.block.enabled != d.Here) d.block.enabled = d.Here;
                if (d.there >= 1f) continue;
                // Afina até sumir, como uma vela que se apaga. Depois desce para longe: as chamas da malha têm tamanho próprio e não encolhem.
                var k = Mathf.SmoothStep(0f, 1f, d.there);
                var at = d.at();
                var thin = Matrix4x4.TRS(d.there <= 0f ? at + Vector3.down * 400f : at, Quaternion.identity, d.there <= 0f ? Vector3.one * 0.0001f : new Vector3(Mathf.Max(k, 0.001f), Mathf.Lerp(0.6f, 1f, k), Mathf.Max(k, 0.001f))) * Matrix4x4.Translate(-at);
                for (var i = d.first; i < d.first + d.many; i++) of.parts[i] = thin * of.parts[i];
            }
        }
    }
}
