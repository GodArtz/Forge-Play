using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>World fica parado na cena; Playspace acompanha o jogador sem girar com o olhar; Head segue a cabeça.</summary>
    public enum MirrorTracking { World, Playspace, Head }
    /// <summary>Full mostra tudo; Light o cenário e os avatares, sem sombras nem painéis; Clear só os avatares, recortados.</summary>
    public enum RoomMirrorKind { Full, Light, Clear }
    /// <summary>Tamanho da imagem dos espelhos do mapa. Auto acompanha o tamanho do vidro na tela.</summary>
    public enum MirrorSize { Light, Auto, Max }
    /// <summary>Resolução dos reflexos em relação à tela.</summary>
    public enum MirrorDetail { Quarter, Half, Full, Unlimited }

    [Serializable]
    public sealed class PersonalMirrorOptions {
        public bool grabbable = true, immersive, snap, border, others = true, world = true, ui = true;
        public float opacity = 1f;
        public MirrorTracking tracking = MirrorTracking.Playspace;
    }

    [Serializable]
    public sealed class FaceMirrorOptions {
        public float opacity = 1f, size = 0.5f, zoom = 0.5f;
        public bool back = true;
        /// <summary>Fundo verde na janela de transmissão, para recortar no OBS.</summary>
        public bool green;
        public FaceMode last = FaceMode.Large;
    }

    /// <summary>Uma opção de ligar e desligar. O radial e a aba Corpo desenham a mesma lista.</summary>
    public sealed class Flag {
        public string name, tip;
        internal Glyph glyph;
        public Func<bool> get;
        public Action<bool> set;
        public void Flip() => set(!get());
    }

    /// <summary>Preferências dos espelhos. Ficam neste computador, nunca no avatar.</summary>
    public static class Mirrors {
        private const string Key = "GodArtz.Forge.Play.Mirrors";
        /// <summary>Espelhos do mapa: entrada e estúdio.</summary>
        public const int Spots = 2;

        [Serializable]
        private sealed class Data {
            public PersonalMirrorOptions personal = new PersonalMirrorOptions();
            public FaceMirrorOptions face = new FaceMirrorOptions();
            // Um valor para cada espelho do mapa.
            public RoomMirrorKind[] rooms = new RoomMirrorKind[Spots];
            public MirrorSize[] size;
            // Até a 0.30 só havia duas opções.
            public bool[] sharp = new bool[Spots];
            public MirrorDetail detail = MirrorDetail.Full;
        }

        public static readonly string[] TrackingNames = { "World", "Playspace", "Head" };
        public static readonly string[] TrackingNotes = { "Fica parado na cena", "Acompanha o avatar, sem girar com o olhar", "Segue a cabeça" };
        public static readonly string[] RoomNames = { "Normal", "Otimizado", "Só jogador" };
        public static readonly string[] RoomNotes = { "Cenário, avatares e painéis", "Cenário e avatares, sem sombras nem painéis", "Só os avatares, recortados do fundo" };
        public static readonly string[] SizeNames = { "Leve", "Automático", "MAX" };
        public static readonly string[] SizeNotes = { "A menor imagem: a que pesa menos na placa de vídeo", "Imagem reduzida, que diminui mais quando o espelho está longe", "A maior imagem, com as bordas mais lisas. É a que pesa mais" };
        public static readonly string[] SpotNames = { "Espelho da entrada", "Espelho do estúdio" };
        public static readonly string[] DetailNames = { "Quarter", "Half", "Full", "Unlimited" };
        public static readonly string[] FaceNames = { "Desligado", "Grande", "Compacto", "Recorte livre" };

        private static Data _data;
        private static Data All {
            get {
                if (_data != null) return _data;
                _data = new Data();
                try { JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key, "{}"), _data); } catch { _data = new Data(); }
                if (_data.rooms?.Length != Spots) _data.rooms = new RoomMirrorKind[Spots];
                if (_data.size?.Length != Spots) {
                    _data.size = new MirrorSize[Spots];
                    for (var i = 0; i < Spots; i++) _data.size[i] = _data.sharp?.Length == Spots && _data.sharp[i] ? MirrorSize.Max : MirrorSize.Auto;
                }
                return _data;
            }
        }

        public static PersonalMirrorOptions Personal => All.personal;
        public static FaceMirrorOptions Face => All.face;
        /// <summary>O espelho do mapa mais perto do avatar: é o que funciona.</summary>
        public static int Spot { get; internal set; }
        public static RoomMirrorKind Room { get => RoomOf(Spot); set => SetRoom(Spot, value); }
        public static MirrorSize Size { get => SizeOf(Spot); set => SetSize(Spot, value); }
        public static RoomMirrorKind RoomOf(int spot) => All.rooms[spot];
        public static MirrorSize SizeOf(int spot) => All.size[spot];
        public static void SetRoom(int spot, RoomMirrorKind kind) { All.rooms[spot] = kind; Save(); }
        public static void SetSize(int spot, MirrorSize size) { All.size[spot] = size; Save(); }
        /// <summary>Resolução do espelho pessoal.</summary>
        public static MirrorDetail Detail { get => All.detail; set { All.detail = value; Save(); } }
        public static MirrorTracking Tracking { get => Personal.tracking; set { Personal.tracking = value; Save(); } }

        internal static void Save() => PlayerPrefs.SetString(Key, JsonUtility.ToJson(All));
        public static void ResetPersonal() { All.personal = new PersonalMirrorOptions(); Save(); }
        public static void ResetFace() { All.face = new FaceMirrorOptions(); Save(); }

        // Transmissão do rosto ------------------------------------------------------

        /// <summary>A imagem que a janela de transmissão mostra, ou null.</summary>
        public static RenderTexture FaceImage { get; internal set; }
        public static bool Streaming { get; set; }
        /// <summary>Abre a janela de transmissão.</summary>
        public static Action StreamWanted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() {
            _data = null;
            FaceImage = null;
            Streaming = false;
            Spot = 0;
        }

        // Listas --------------------------------------------------------------------

        private static Flag Make(string name, string tip, Glyph g, Func<bool> get, Action<bool> set) =>
            new Flag { name = name, tip = tip, glyph = g, get = get, set = v => { set(v); Save(); } };

        private static Knob Percent(string name, string tip, float normal, Func<float> get, Action<float> set) => new Knob {
            name = name, tip = tip, min = 0f, max = 1f, normal = normal, step = 0.05f, get = get,
            set = v => { set(Mathf.Clamp01(v)); Save(); }, text = v => Mathf.RoundToInt(v * 100f) + "%"
        };

        public static readonly Flag
            Grabbable = Make("Grabbable", "Clique no espelho e arraste para mover", Glyph.Hand, () => Personal.grabbable, v => Personal.grabbable = v),
            Immersive = Make("Immersive\nMove", "Segurando o espelho, a roda muda a distância. A bola vermelha ao lado gira", Glyph.Move, () => Personal.immersive, v => Personal.immersive = v),
            Snap = Make("Mirror\nSnap", "O espelho gira de 15 em 15 graus", Glyph.Turn, () => Personal.snap, v => Personal.snap = v),
            Border = Make("Border", "Moldura em volta do espelho", Glyph.Corners, () => Personal.border, v => Personal.border = v),
            Others = Make("Show Other\nPlayers", "Mostra as cópias no reflexo", Glyph.Profile, () => Personal.others, v => Personal.others = v),
            World = Make("Show\nWorld", "Mostra o cenário no reflexo", Glyph.Globe, () => Personal.world, v => Personal.world = v),
            Ui = Make("Show UI", "Mostra os painéis do mapa no reflexo", Glyph.Stack, () => Personal.ui, v => Personal.ui = v),
            FaceBack = Make("Background", "Fundo escuro atrás do rosto, nos quadros grande e compacto", Glyph.Picture, () => Face.back, v => Face.back = v),
            FaceGreen = Make("Green Screen", "", Glyph.None, () => Face.green, v => Face.green = v);

        public static readonly Knob
            PersonalOpacity = Percent("Opacity", "Transparência do espelho pessoal", 1f, () => Personal.opacity, v => Personal.opacity = v),
            FaceOpacity = Percent("Opacity", "Transparência do espelho facial", 1f, () => Face.opacity, v => Face.opacity = v),
            FaceSize = Percent("Size", "Quanto da tela o quadro ocupa. 50% é o tamanho do jogo", 0.5f, () => Face.size, v => Face.size = v),
            FaceZoom = Percent("Zoom", "Aproxima o rosto sem mudar o quadro. 50% mostra cabelo e orelhas inteiros", 0.5f, () => Face.zoom, v => Face.zoom = v);
    }
}
