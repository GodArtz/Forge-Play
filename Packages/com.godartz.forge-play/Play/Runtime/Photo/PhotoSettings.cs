using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    public enum PhotoMode { Photo, Layers, Stream, Gallery, Icon, Sticker, Print, Emoji }
    /// <summary>Padrão segue o corpo e o olhar; Local só o deslocamento; Mundo fica parada.</summary>
    public enum PhotoAnchor { User, Local, World }
    public enum PhotoFocus { Off, Auto, Semi, Manual }
    public enum PhotoFilter { None, Blueprint, Glitch, Speed, Hypno, Pixel, Sketch, Sparkle, Trippy, Old, Film }
    public enum PhotoLens { Off, Ghost, Solid }

    /// <summary>Tudo o que define um enquadramento. É o que as três posições guardam.</summary>
    [Serializable]
    public sealed class PhotoShot {
        public const float MinExposure = -10f, MaxExposure = 4f, MinFov = 20f, MaxFov = 150f, NormalFov = 45f;
        public const float MinAperture = 1.4f, MaxAperture = 32f, MinFocus = 0.1f, MaxFocus = 10f;

        public bool saved;
        public PhotoAnchor anchor;
        /// <summary>Em relação à âncora.</summary>
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        /// <summary>Imagem com os lados trocados.</summary>
        public bool mirrored;
        public float exposure, fov = NormalFov;
        public bool smooth, lookAtMe;
        /// <summary>A inclinação para cima e para baixo volta sozinha ao horizonte.</summary>
        public bool level;
        public float smoothing = 5f;
        /// <summary>Graus entre o rosto e o centro da imagem.</summary>
        public Vector2 offset;
        public PhotoFocus focus;
        public float aperture = 4f, distance = 1.5f;
        /// <summary>Ponto escolhido na imagem, de 0 a 1 com origem embaixo. Sem ele o foco procura o rosto.</summary>
        public bool pointed;
        public Vector2 point = new Vector2(0.5f, 0.5f);
        public bool avatar = true, copy = true, world = true, items = true, ui, green;
        public float hue = 1f / 3f, saturation = 1f, lightness = 0.5f;
        public PhotoFilter filter;

        public PhotoShot Copy() => (PhotoShot)MemberwiseClone();

        /// <summary>Cor do fundo de recorte.</summary>
        public Color GreenColor {
            get {
                // Matiz, saturação e luminosidade, que o Unity não converte sozinho.
                var v = lightness + saturation * Mathf.Min(lightness, 1f - lightness);
                return Color.HSVToRGB(Mathf.Repeat(hue, 1f), v <= 0f ? 0f : 2f * (1f - lightness / v), v);
            }
        }
    }

    /// <summary>Opções da câmera e posições salvas. Ficam neste computador.</summary>
    [Serializable]
    public sealed class PhotoOptions {
        private const string Key = "GodArtz.Forge.Play.Photo";
        /// <summary>Alturas prontas; zero é o tamanho configurado.</summary>
        public static readonly int[] PhotoHeights = { 720, 1080, 1440, 2160, 4320, 0 }, StreamHeights = { 720, 1080, 1440, 2160, 0 };
        public const int MinSide = 256, MaxSide = 7680;

        public PhotoMode mode;
        public int photoHeight = 1080, photoWidth = 1920, photoCustom = 1080, streamHeight = 1080, streamWidth = 1920, streamCustom = 1080;
        /// <summary>Quadros do emoji: 1, 4 ou 16.</summary>
        public int emojiFrames = 1;
        public bool portrait, grid, metadata = true;
        public PhotoLens lens = PhotoLens.Ghost;
        public float fly = 3f, turn = 1f;
        public int slot;
        public PhotoShot[] slots = { new PhotoShot(), new PhotoShot(), new PhotoShot() };

        public static PhotoOptions Load() {
            var o = new PhotoOptions();
            try { JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key, "{}"), o); } catch (ArgumentException) { o = new PhotoOptions(); }
            if (o.slots == null || o.slots.Length != 3) o.slots = new[] { new PhotoShot(), new PhotoShot(), new PhotoShot() };
            o.slot = Mathf.Clamp(o.slot, 0, 2);
            if (o.emojiFrames != 4 && o.emojiFrames != 16) o.emojiFrames = 1;
            // Transmitir é algo que se liga de propósito.
            if (o.mode == PhotoMode.Stream) o.mode = PhotoMode.Photo;
            return o;
        }

        public void Save() => PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));

        /// <summary>Tamanho real do arquivo, já na orientação escolhida.</summary>
        public Vector2Int PhotoSize {
            get {
                switch (mode) {
                    case PhotoMode.Icon:
                    case PhotoMode.Sticker:
                    case PhotoMode.Emoji: return new Vector2Int(Square, Square);
                    case PhotoMode.Print: return Size(1080, 0, 0);
                    default: return Size(photoHeight, photoWidth, photoCustom);
                }
            }
        }
        /// <summary>Lado de ícone, adesivo e emoji: o tamanho máximo que o VRChat aceita para eles.</summary>
        public const int Square = 1024;
        public bool IsSquare => mode == PhotoMode.Icon || mode == PhotoMode.Sticker || mode == PhotoMode.Emoji;
        public Vector2Int StreamSize => Size(streamHeight, streamWidth, streamCustom);
        public Vector2Int Output => mode == PhotoMode.Stream ? StreamSize : PhotoSize;

        private Vector2Int Size(int height, int customWidth, int customHeight) {
            var s = height > 0 ? new Vector2Int(height * 16 / 9, height) : new Vector2Int(customWidth, customHeight);
            return portrait ? new Vector2Int(s.y, s.x) : s;
        }
    }
}
