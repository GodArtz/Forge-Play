using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>O quarto, como ele aparece na escolha.</summary>
    internal sealed class RestWorld {
        public string name, note, title, hello;
        public Color light;
        /// <summary>O nome da imagem dele, na pasta Imagens do Forge Play.</summary>
        public string Picture => "Quarto " + name;
    }

    /// <summary>O que muda no som do quarto: de onde ele vem, o vento e a porta.</summary>
    internal sealed class RestVoice {
        /// <summary>Quanto ainda chove agora: o céu aberto não pinga.</summary>
        public float rain = 1f;
        /// <summary>A porta que dá para fora: onde fica, e quanto está aberta. Por ela a chuva entra de um lado só, sem parede.</summary>
        public Vector3 gate;
        public float gap;
        /// <summary>O vento de agora, o mesmo que deita a chuva.</summary>
        public Breeze breeze;
        /// <summary>Onde estão os ouvidos, no espaço do quarto.</summary>
        public Vector3 ear;
        /// <summary>O meio do vidro, e de onde soam as estrelas.</summary>
        public Vector3 window, stars;
    }
}
