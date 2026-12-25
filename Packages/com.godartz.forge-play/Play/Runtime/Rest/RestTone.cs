using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>A imagem de um quarto: sombra nos cantos e filtros. Zero em tudo, menos nas cores, é a imagem sem filtro.</summary>
    [Serializable]
    internal sealed class RestTone {
        public float corner, bright, warm, vivid = 1f, grain, edge, mist, far;

        public RestTone Copy() => (RestTone)MemberwiseClone();
        public bool Same(RestTone o) {
            bool Near(float a, float b) => Mathf.Abs(a - b) < 0.004f;
            return Near(corner, o.corner) && Near(bright, o.bright) && Near(warm, o.warm) && Near(vivid, o.vivid) && Near(grain, o.grain) && Near(edge, o.edge) && Near(mist, o.mist) && Near(far, o.far);
        }

        /// <summary>O pronto da cúpula.</summary>
        public static readonly RestTone Home = new RestTone { corner = 0.60f, warm = -0.08f, vivid = 1.08f, edge = 0.20f };

        /// <summary>Os prontos que servem em qualquer lugar.</summary>
        public static readonly (string name, string hint, RestTone tone)[] All = {
            ("Filme", "Granulado, borda escura e fundo macio", new RestTone { corner = 0.8f, warm = 0.25f, vivid = 0.92f, grain = 0.4f, edge = 0.5f, far = 0.35f }),
            ("Sonho", "Névoa leve e longe borrado", new RestTone { corner = 0.5f, bright = 0.15f, warm = 0.15f, vivid = 1.05f, edge = 0.15f, mist = 0.35f, far = 0.5f }),
            ("Luar", "Azul, quieto e com menos cor", new RestTone { corner = 0.8f, bright = -0.1f, warm = -0.55f, vivid = 0.85f, edge = 0.35f }),
            ("Vivo", "Cores fortes e imagem limpa", new RestTone { corner = 0.7f, bright = 0.1f, vivid = 1.3f })
        };

        internal sealed class Dial {
            public string name, hint;
            public float min, max = 1f;
            public Func<RestTone, float> get;
            public Action<RestTone, float> set;
            public float Part(RestTone t) => Mathf.InverseLerp(min, max, get(t));
        }

        public static readonly Dial[] Dials = {
            new Dial { name = "Cantos", hint = "Sombra onde as coisas se encostam", get = t => t.corner, set = (t, v) => t.corner = v },
            new Dial { name = "Brilho", hint = "Clareia ou escurece a imagem", min = -1f, get = t => t.bright, set = (t, v) => t.bright = v },
            new Dial { name = "Calor", hint = "À esquerda mais azul, à direita mais dourado", min = -1f, get = t => t.warm, set = (t, v) => t.warm = v },
            new Dial { name = "Cores", hint = "De cinza a cores fortes. O meio é o normal", max = 2f, get = t => t.vivid, set = (t, v) => t.vivid = v },
            new Dial { name = "Grão", hint = "Granulado de filme", get = t => t.grain, set = (t, v) => t.grain = v },
            new Dial { name = "Borda", hint = "Escurece as beiradas da tela", get = t => t.edge, set = (t, v) => t.edge = v },
            new Dial { name = "Névoa", hint = "Um ar macio entre você e as paredes", get = t => t.mist, set = (t, v) => t.mist = v },
            new Dial { name = "Longe", hint = "Borra o que está longe", get = t => t.far, set = (t, v) => t.far = v }
        };
    }
}
