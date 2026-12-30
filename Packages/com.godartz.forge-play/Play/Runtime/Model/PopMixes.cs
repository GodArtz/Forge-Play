using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>As fotos prontas em que o corpo conversa com o 2D: sai da borda preta, segura a moldura, passa a mão no nome.</summary>
    public sealed partial class PhotoMix {
        private static MixTheme Pop(string poses = null, string lights = "Três pontos,Luz suave,Rosa e azul") => new MixTheme { poses = poses, lights = lights, faces = "Sorriso,Piscadela,-" };

        private static readonly PhotoMix[] Pops = {
            new PhotoMix { name = "Fora da borda", note = "Sai da borda preta, vindo na sua direção", pose = "Mão para você", face = "Sorriso", shot = "Lente aberta", look = "Neon", thumb = "Janela", frame = PhotoFrame.Body, closer = 1.12f, high = 30f, theme = Pop("Mão para você,Caminhada,Boas-vindas") },
            new PhotoMix { name = "Quadro na mão", note = "As mãos nos lados da moldura, e o corpo atrás dela", pose = "Segurar a moldura", face = "Sorriso", shot = "Três quartos", look = "Pastel sonhador", light = "Luz suave", thumb = "Na mão", frame = PhotoFrame.Bust, turn = -34f, closer = 1.3f, high = 12f, theme = Pop() },
            new PhotoMix { name = "Mão no nome", note = "A mão passa por cima das letras", pose = "Mão no nome", face = "Piscadela", shot = "Três quartos", look = "Editorial claro", thumb = "Mão no nome", frame = PhotoFrame.Bust, turn = -26f, closer = 1.25f, high = 12f, theme = Pop() },
            new PhotoMix { name = "Atrás do muro", note = "O rosto por cima do nome, com as mãos na beirada", pose = "Apoiar na beirada", face = "Sorriso", shot = "Três quartos", look = "Mundo retrô", thumb = "Muro", frame = PhotoFrame.Bust, turn = -32f, closer = 1.3f, lift = -0.08f, high = 14f, theme = Pop() },
            new PhotoMix { name = "Senta no nome", note = "As pernas penduradas na frente das letras", pose = "Sentar na beirada", face = "Sorriso", shot = "Três quartos", look = "Galáxia", light = "Rosa e azul", thumb = "Assento", frame = PhotoFrame.Body, turn = -18f, closer = 1.15f, high = 14f, theme = Pop() },
            new PhotoMix { name = "Chute na página", note = "O pé atravessa a borda do quadrinho", pose = "Chute alto", face = "Bravo", shot = "Herói", look = "Rubi", light = "Três pontos", thumb = "Quadrinho", frame = PhotoFrame.Body, closer = 1.05f, high = 10f, theme = Pop("Chute alto,Soco", "Três pontos,Dramática") },
            new PhotoMix { name = "Salto do filme", note = "Pula para fora das barras de cinema", pose = "Vitória no ar", face = "Sorriso", shot = "Herói", look = "Pôr do sol", light = "Dourada", thumb = "Cinema", frame = PhotoFrame.Body, closer = 1.05f, high = 16f, theme = Pop("Vitória no ar,Salto,Voando", "Dourada,Três pontos,Luz suave") },
            new PhotoMix { name = "Nome atrás", note = "O nome gigante atrás da cabeça, como em capa de revista", pose = "Confiante", face = "Desconfiado", shot = "Três quartos", look = "Cidade à noite", light = "Neon", thumb = "Nome atrás", frame = PhotoFrame.Bust, turn = -20f, closer = 1.3f, lift = 0.05f, high = 14f, theme = Pop("Confiante,Braços cruzados,Mão na cintura", "Neon,Três pontos,Rosa e azul") },
            new PhotoMix { name = "Carta viva", note = "Grande demais para caber no cartão", pose = "Boas-vindas", face = "Sorriso", shot = "Herói", look = "Gruta de cristal", thumb = "Cartão", frame = PhotoFrame.Body, turn = -20f, closer = 1.23f, high = 16f, theme = Pop("Boas-vindas,Vitória no ar,Vitória") },
            new PhotoMix { name = "Dupla saindo", note = "As duas saindo da borda preta", team = "Agentes", face = "Desconfiado", shot = "Herói", look = "Cidade à noite", light = "Neon", thumb = "Janela", turn = -14f, closer = 1.12f, high = 10f, theme = Pop("Agentes,Melhores amigas,Saída em dupla", "Neon,Três pontos,Rosa e azul") },
            new PhotoMix { name = "Dupla cinema", note = "Dupla abraçada, maior que as barras do filme", team = "Melhores amigas", face = "Sorriso", shot = "Três quartos", look = "Pôr do sol", light = "Dourada", thumb = "Cinema", frame = PhotoFrame.Body, turn = -30f, closer = 1.08f, high = 14f, theme = Pop("Melhores amigas,Coração a duas,De mãos dadas", "Dourada,Luz suave") },
            new PhotoMix { name = "Trio na capa", note = "As três na frente do nome gigante", team = "Esquadrão", face = "Sorriso", shot = "Herói", look = "Palco escuro", light = "Três pontos", thumb = "Nome atrás", turn = -12f, closer = 1.15f, high = 14f, theme = Pop("Esquadrão,Palco") }
        };
    }

    public sealed partial class StudioModel {
        // A moldura do último preset, enquanto a pose e a câmera ainda chegam.
        private (ThumbPops pop, ThumbPiece[] parts, string marks, float next)? _popped;

        private static string Marks(ThumbPiece[] parts) => string.Join("|", parts.Select(JsonUtility.ToJson)) + Thumb.On;

        /// <summary>Põe a moldura do preset. A do 3D interativo ainda anda até o corpo.</summary>
        private void PutFrame(string name, System.Collections.Generic.List<ThumbPiece> all) {
            var parts = all.ToArray();
            Thumb.Use(all, true, _lucky);
            _popped = null;
            if (!(ThumbPops.Named(name) is { } pop)) return;
            Thumb.Popped(name, parts);
            _popped = (pop, parts, Marks(parts), 0.5f);
        }

        /// <summary>De tempo em tempo, até a foto assentar. Uma peça que você mexeu fica onde você pôs.</summary>
        private void SettleFrame(float dt, bool last) {
            if (!(_popped is { } p)) return;
            if (Mix == null || !Thumb.On || p.marks != Marks(p.parts) || !p.parts.Any(Thumb.Pieces.Contains)) { Thumb.Popped(p.pop.name, p.parts); _popped = null; return; }
            if (!last && (p.next -= dt) > 0f) { _popped = p; return; }
            var team = Mix.Team;
            var who = (Team != null && Team == team ? InMix(team) : InMix(null)).Where(c => c.Present).Select(c => Camera.Spots(c)).Where(s => s != null).ToArray();
            var clean = _base != null && _base.SameSheet;
            p.pop.Fit(p.parts, who);
            Thumb.Popped(p.pop.name, p.parts);
            var marks = Marks(p.parts);
            if (marks != p.marks) {
                Thumb.Settled(p.parts);
                if (clean) _base.Settle();
            }
            _popped = last ? null : (p.pop, p.parts, marks, 0.35f);
        }
    }
}
