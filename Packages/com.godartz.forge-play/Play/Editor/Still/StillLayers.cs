using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>As camadas que são uma parte da foto, e não uma peça nem uma pessoa.</summary>
    [Flags]
    internal enum StillLayer { Filters = 1, Line = 2, Lights = 4, Back = 8 }

    /// <summary>O que cada camada guarda, para esconder sem perder e para travar sem deixar mudar.</summary>
    internal static class StillLayers {
        public static bool Off(this StillShot s, StillLayer l) => (s.off & (int)l) != 0;
        public static bool Locked(this StillShot s, StillLayer l) => (s.locks & (int)l) != 0;

        private static T Copy<T>(T of) => JsonUtility.FromJson<T>(JsonUtility.ToJson(of));

        private static void Lamps(StudioLook from, StudioLook to) {
            var c = Copy(from);
            (to.key, to.fill, to.rim, to.lamp, to.sun, to.ambient, to.power) = (c.key, c.fill, c.rim, c.lamp, c.sun, c.ambient, c.power);
        }

        private static void Edge(PhotoFinish from, PhotoFinish to) {
            var c = Copy(from);
            (to.line, to.lineWide, to.lineMore, to.lineA, to.lineB) = (c.line, c.lineWide, c.lineMore, c.lineA, c.lineB);
        }

        /// <summary>Um cinza liso: dá para ver o recorte de quem posa sem nada atrás.</summary>
        public static void Bare(this StudioLook look) {
            foreach (var t in new[] { look.a, look.b, look.c, look.floor }) t.Rgb = new Color(0.17f, 0.17f, 0.19f);
            (look.back, look.scene, look.prop, look.extra) = (StudioBack.Solid, StudioScene.None, StudioProp.None, StudioExtra.None);
            (look.orbs, look.dust, look.fog, look.rain, look.burst, look.gloss) = (0f, 0f, 0f, 0f, 0f, 0f);
        }

        /// <summary>O visual e o acabamento sem as camadas escondidas. Sem nenhuma, são os da foto.</summary>
        public static (StudioLook look, PhotoFinish finish) Shown(StillShot s) {
            var (look, finish) = (s.look, s.finish);
            if (s.Off(StillLayer.Back) || s.Off(StillLayer.Lights)) look = Copy(look);
            if (s.Off(StillLayer.Back)) look.Bare();
            if (s.Off(StillLayer.Lights)) {
                look.key.on = look.fill.on = look.rim.on = look.lamp.on = false;
                // Sem as três luzes a pessoa ainda se vê, numa luz igual de todos os lados.
                (look.sun, look.ambient) = (0.6f, Mathf.Max(0.8f, look.ambient));
            }
            if (s.Off(StillLayer.Filters)) {
                finish = new PhotoFinish();
                Edge(s.finish, finish);
            }
            if (s.Off(StillLayer.Line)) {
                if (finish == s.finish) finish = Copy(finish);
                finish.line = 0;
            }
            return (look, finish);
        }

        /// <summary>Faz a mudança e devolve o que é de uma camada travada.</summary>
        public static void Guard(StillShot s, Action what) {
            if (s.locks == 0) { what(); return; }
            var locks = (StillLayer)s.locks;
            bool Has(StillLayer l) => (locks & l) != 0;
            var (look, finish, sky, file) = (Copy(s.look), Copy(s.finish), s.sky, s.skyFile);
            what();
            if (Has(StillLayer.Back)) {
                if (!Has(StillLayer.Lights)) Lamps(s.look, look);
                (s.look, s.sky, s.skyFile) = (look, sky, file);
            } else if (Has(StillLayer.Lights)) Lamps(look, s.look);
            if (Has(StillLayer.Filters)) {
                if (!Has(StillLayer.Line)) Edge(s.finish, finish);
                s.finish = finish;
            } else if (Has(StillLayer.Line)) Edge(finish, s.finish);
        }

        /// <summary>O que uma camada tem, em texto: diz se uma mudança foi nela.</summary>
        public static string Mark(StillShot s, StillLayer l) {
            if (l == StillLayer.Filters || l == StillLayer.Line) {
                var f = l == StillLayer.Filters ? Copy(s.finish) : new PhotoFinish();
                Edge(l == StillLayer.Filters ? new PhotoFinish() : s.finish, f);
                return JsonUtility.ToJson(f);
            }
            var k = l == StillLayer.Back ? Copy(s.look) : new StudioLook();
            Lamps(l == StillLayer.Back ? new StudioLook() : s.look, k);
            return JsonUtility.ToJson(k) + (l == StillLayer.Back ? s.sky + "|" + (s.skyFile != null ? s.skyFile.name : "") : "");
        }
    }
}
