namespace GodArtz.Forge.Play {
    /// <summary>Um ângulo pronto da câmera da foto. Lado e altura em alturas de olho, para valer em qualquer tamanho de avatar.</summary>
    public sealed class CameraShot {
        public string name, note;
        public PhotoFrame frame = PhotoFrame.Body;
        public float distance = 1f, lift, slide, orbit = 10f, pitch, roll, fov = 28f;
        /// <summary>Com mais de uma cópia, olha para a escolhida por cima do ombro da outra.</summary>
        public bool shoulder;

        public static readonly CameraShot[] All = {
            new CameraShot { name = "Herói", note = "De baixo, com o corpo grande e forte", distance = 1.02f, orbit = 26f, pitch = -18f, fov = 52f },
            new CameraShot { name = "Gigante", note = "Rente ao chão e lente aberta: pernas enormes", distance = 1.1f, lift = -0.03f, orbit = 38f, pitch = -22f, fov = 68f },
            new CameraShot { name = "De cima", note = "Olha para baixo, com o rosto em destaque", distance = 1.05f, lift = 0.05f, orbit = 14f, pitch = 44f, fov = 40f },
            new CameraShot { name = "Lente aberta", note = "Bem de perto e de cima: cabeça grande, pés pequenos", distance = 1f, lift = 0.12f, orbit = 10f, pitch = 30f, fov = 70f },
            new CameraShot { name = "Inclinado", note = "Horizonte torto, para dar movimento", frame = PhotoFrame.Bust, distance = 1.12f, orbit = 24f, pitch = -8f, roll = 14f, fov = 36f },
            new CameraShot { name = "Por cima do ombro", note = "Sozinha, de costas olhando para trás. Em dupla, por trás da outra", frame = PhotoFrame.Bust, distance = 1.08f, orbit = 26f, pitch = 8f, fov = 36f, shoulder = true },
            new CameraShot { name = "Três quartos", note = "O ângulo clássico de retrato", frame = PhotoFrame.Bust, distance = 1.02f, orbit = 38f, pitch = 5f, fov = 28f },
            new CameraShot { name = "Perfil", note = "De lado, com o contorno do rosto", frame = PhotoFrame.Bust, orbit = 80f, fov = 24f },
            new CameraShot { name = "Rosto torto", note = "Rosto de perto, um pouco inclinado", frame = PhotoFrame.Face, distance = 1.1f, orbit = -20f, pitch = 5f, roll = -11f, fov = 30f },
            new CameraShot { name = "Ao lado do texto", note = "Fora do meio, com espaço livre para o nome", frame = PhotoFrame.Bust, distance = 1.18f, slide = 0.26f, orbit = 22f, fov = 28f }
        };

        internal static CameraShot Named(string name) => System.Array.Find(All, s => s.name == name);
    }
}
