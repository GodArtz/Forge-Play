using System.Collections.Generic;
using System.Linq;

namespace GodArtz.Forge.Play {
    /// <summary>O que do corpo passa por cima de cada peça.</summary>
    public static partial class Thumb {
        /// <summary>Na ordem dos botões: nada, o corpo todo e cada parte.</summary>
        internal static readonly (string name, string note, int part)[] Overs = {
            ("Nada", "A peça fica na frente de tudo", 0),
            ("Corpo inteiro", "A peça fica atrás do personagem e na frente do fundo", BodyOver.All),
            ("Braços e mãos", "Só os braços, as mãos e o que elas seguram passam por cima", BodyOver.Arms),
            ("Cabeça", "Só a cabeça, o cabelo e as orelhas passam por cima", BodyOver.Head),
            ("Pernas", "Só as pernas e os pés passam por cima", BodyOver.Legs),
            ("Cauda", "Só a cauda passa por cima", BodyOver.Tail)
        };

        internal static bool Behind(ThumbPiece p) => p.over >= BodyOver.All;

        /// <summary>As partes se somam; o corpo inteiro e nada valem sozinhos.</summary>
        internal static void Over(int part) {
            if (Selected == null) return;
            var now = Selected.over;
            var to = part == 0 || part == BodyOver.All ? part : (Behind(Selected) ? 0 : now) ^ part;
            if (Chosen.All(p => p.over == to)) return;
            Edit(null, p => p.over = to, false);
            Store();
        }

        internal static bool IsOver(int part) => Selected != null && (part == 0 || part == BodyOver.All ? Selected.over == part : !Behind(Selected) && (Selected.over & part) != 0);

        /// <summary>Muda a ordem e o lado ao mesmo tempo, de um arrasto só na lista de camadas.</summary>
        /// <param name="to">0 é a de trás de todas.</param>
        internal static void Send(ThumbPiece p, int to, bool behind) {
            var at = _pieces.IndexOf(p);
            if (at < 0) return;
            to = UnityEngine.Mathf.Clamp(to, 0, _pieces.Count - 1);
            if (at == to && behind == Behind(p)) return;
            Before(null);
            _pieces.RemoveAt(at);
            _pieces.Insert(to, p);
            if (behind != Behind(p)) p.over = behind ? BodyOver.All : 0;
            Changed();
            Store();
        }

        /// <summary>Quem está atrás do corpo está também atrás das outras peças: a lista diz o que se vê.</summary>
        private static void Sort() {
            var front = false;
            foreach (var p in _pieces) if (!Behind(p)) front = true; else if (front) { _pieces = _pieces.Where(Behind).Concat(_pieces.Where(q => !Behind(q))).ToList(); return; }
        }
    }
}
