using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using VRC.SDKBase.Validation.Performance;
using VRC.SDKBase.Validation.Performance.Stats;
using Category = VRC.SDKBase.Validation.Performance.AvatarPerformanceCategory;
using Level = VRC.SDKBase.Validation.Performance.Stats.AvatarPerformanceStatsLevel;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Performance Rank do avatar em teste. Quem conta e quem dá a nota é o próprio SDK, a mesma conta do painel de upload;
    /// aqui ela roda no avatar já montado pelo VRCFury e pelo Modular Avatar.
    /// </summary>
    public sealed class AvatarRank {
        public readonly struct Row {
            public readonly string name, value, next;
            public readonly PerformanceRating pc, mobile;
            public Row(string name, string value, string next, PerformanceRating pc, PerformanceRating mobile) { this.name = name; this.value = value; this.next = next; this.pc = pc; this.mobile = mobile; }
        }

        private readonly struct Item {
            public readonly Category category;
            public readonly string name;
            public readonly Func<AvatarPerformanceStats, float?> value;
            public readonly Func<Level, float> limit;
            public Item(Category category, string name, Func<AvatarPerformanceStats, float?> value, Func<Level, float> limit) { this.category = category; this.name = name; this.value = value; this.limit = limit; }
        }

        private static float Yes(bool? b) => b == true ? 1f : 0f;
        private static float Largest(Vector3 v) => Mathf.Max(v.x, v.y, v.z);

        private static readonly Item[] Items = {
            new Item(Category.PolyCount, "Triângulos", s => s.polyCount, l => l.polyCount),
            new Item(Category.TextureMegabytes, "VRAM de texturas (MB)", s => s.textureMegabytes, l => l.textureMegabytes),
            new Item(Category.MaterialCount, "Materiais (slots)", s => s.materialCount, l => l.materialCount),
            new Item(Category.SkinnedMeshCount, "Malhas com ossos", s => s.skinnedMeshCount, l => l.skinnedMeshCount),
            new Item(Category.MeshCount, "Malhas simples", s => s.meshCount, l => l.meshCount),
            new Item(Category.BoneCount, "Ossos", s => s.boneCount, l => l.boneCount),
            new Item(Category.PhysBoneComponentCount, "PhysBones", s => s.physBone?.componentCount, l => l.physBone.componentCount),
            new Item(Category.PhysBoneTransformCount, "Ossos movidos por PhysBones", s => s.physBone?.transformCount, l => l.physBone.transformCount),
            new Item(Category.PhysBoneColliderCount, "Colisores de PhysBone", s => s.physBone?.colliderCount, l => l.physBone.colliderCount),
            new Item(Category.PhysBoneCollisionCheckCount, "Checagens de colisão", s => s.physBone?.collisionCheckCount, l => l.physBone.collisionCheckCount),
            new Item(Category.ContactCount, "Contatos", s => s.contactCount, l => l.contactCount),
            new Item(Category.ConstraintsCount, "Constraints", s => s.constraintsCount, l => l.constraintsCount),
            new Item(Category.ConstraintDepth, "Profundidade de constraints", s => s.constraintDepth, l => l.constraintDepth),
            new Item(Category.RaycastCount, "Raycasts", s => s.raycastCount, l => l.raycastCount),
            new Item(Category.AnimatorCount, "Animators", s => s.animatorCount, l => l.animatorCount),
            new Item(Category.LightCount, "Luzes", s => s.lightCount, l => l.lightCount),
            new Item(Category.ParticleSystemCount, "Sistemas de partículas", s => s.particleSystemCount, l => l.particleSystemCount),
            new Item(Category.ParticleTotalCount, "Partículas ao todo", s => s.particleTotalCount, l => l.particleTotalCount),
            new Item(Category.ParticleMaxMeshPolyCount, "Triângulos em partículas", s => s.particleMaxMeshPolyCount, l => l.particleMaxMeshPolyCount),
            new Item(Category.ParticleTrailsEnabled, "Rastro em partículas", s => Yes(s.particleTrailsEnabled), l => Yes(l.particleTrailsEnabled)),
            new Item(Category.ParticleCollisionEnabled, "Colisão em partículas", s => Yes(s.particleCollisionEnabled), l => Yes(l.particleCollisionEnabled)),
            new Item(Category.TrailRendererCount, "Trail Renderers", s => s.trailRendererCount, l => l.trailRendererCount),
            new Item(Category.LineRendererCount, "Line Renderers", s => s.lineRendererCount, l => l.lineRendererCount),
            new Item(Category.ClothCount, "Tecidos (Cloth)", s => s.clothCount, l => l.clothCount),
            new Item(Category.ClothMaxVertices, "Vértices de tecido", s => s.clothMaxVertices, l => l.clothMaxVertices),
            new Item(Category.PhysicsColliderCount, "Colisores físicos", s => s.physicsColliderCount, l => l.physicsColliderCount),
            new Item(Category.PhysicsRigidbodyCount, "Rigidbodies", s => s.physicsRigidbodyCount, l => l.physicsRigidbodyCount),
            new Item(Category.AudioSourceCount, "Fontes de áudio", s => s.audioSourceCount, l => l.audioSourceCount),
            new Item(Category.AABB, "Tamanho da caixa (m)", s => s.aabb.HasValue ? Largest(s.aabb.Value.size) : (float?)null, l => Largest(l.aabb.size)),
            new Item(Category.FaceTrackingOperations, "Operações de Face Tracking", s => s.faceTrackingOperations, l => l.faceTrackingOperations),
            new Item(Category.ForwardedParametersCount, "Parâmetros repassados do rosto", s => s.forwardedParametersCount, l => l.forwardedParametersCount),
        };

        /// <summary>Da pior para a melhor.</summary>
        public IReadOnlyList<Row> Rows => _rows;
        public PerformanceRating Pc { get; private set; }
        public PerformanceRating Mobile { get; private set; }
        /// <summary>VRAM do que está vestido agora, na conta do SDK.</summary>
        public float TextureMb { get; private set; }
        /// <summary>Quanto a última conta demorou.</summary>
        public float Ms { get; private set; }
        private readonly List<Row> _rows = new List<Row>();

        public static string NameOf(PerformanceRating r) {
            switch (r) {
                case PerformanceRating.Excellent: return "Excellent";
                case PerformanceRating.Good: return "Good";
                case PerformanceRating.Medium: return "Medium";
                case PerformanceRating.Poor: return "Poor";
                case PerformanceRating.VeryPoor: return "Very Poor";
                default: return "sem nota";
            }
        }

        internal void Measure(GameObject avatar) {
            var watch = Stopwatch.StartNew();
            var pc = Stats(avatar, false);
            var mobile = Stats(avatar, true);
            Pc = pc.GetPerformanceRatingForCategory(Category.Overall);
            Mobile = mobile.GetPerformanceRatingForCategory(Category.Overall);
            TextureMb = pc.textureMegabytes ?? 0f;
            _rows.Clear();
            foreach (var i in Items) {
                var v = i.value(pc);
                if (v == null) continue;
                PerformanceRating a = pc.GetPerformanceRatingForCategory(i.category), b = mobile.GetPerformanceRatingForCategory(i.category);
                var next = a > PerformanceRating.Excellent ? $"{NameOf(a - 1)}: até {Show(i.category, i.limit(AvatarPerformanceStats.GetStatLevelForRating(a - 1, false)))}" : "";
                // O SDK devolve o maior inteiro quando uma malha não pode ser lida.
                _rows.Add(new Row(i.name, v.Value >= int.MaxValue ? "não dá para ler" : Show(i.category, v.Value), next, a, b));
            }
            // Estável: dentro da mesma nota fica a ordem da tabela.
            var sorted = _rows.OrderByDescending(r => r.pc).ThenByDescending(r => r.mobile).ToList();
            _rows.Clear();
            _rows.AddRange(sorted);
            Ms = (float)watch.Elapsed.TotalMilliseconds;
        }

        private static string Show(Category c, float v) {
            if (c == Category.ParticleTrailsEnabled || c == Category.ParticleCollisionEnabled) return v > 0f ? "sim" : "não";
            return v.ToString(c == Category.TextureMegabytes || c == Category.AABB ? "#,0.0" : "#,0", Culture);
        }

        internal static readonly System.Globalization.CultureInfo Culture = new System.Globalization.CultureInfo("pt-BR");

        internal static AvatarPerformanceStats Stats(GameObject root, bool mobile) {
            var s = new AvatarPerformanceStats(mobile);
            AvatarPerformance.CalculatePerformanceStats(root.name, root, s, mobile);
            return s;
        }
    }
}
