using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Onde as fotos e os percursos ficam, e o que vai escrito dentro do PNG.</summary>
    public static class PhotoFiles {
        /// <summary>Pede um arquivo .json ao usuário, ou devolve null. Quem tem a janela de arquivos é o editor.</summary>
        public static Func<string, string> Ask;

        // Fora do projeto: dentro dele o Unity importaria cada foto.
        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "GodArtz Forge");
        public static string Paths => Path.Combine(Folder, "Percursos");

        /// <param name="kind">Subpasta do tipo de captura. Vazio é a foto comum, separada por mês.</param>
        public static string NewPhoto(DateTime when, Vector2Int size, string kind = null) {
            var folder = Path.Combine(Folder, kind ?? when.ToString("yyyy-MM"));
            return Path.Combine(folder, $"Forge_{when:yyyy-MM-dd_HH-mm-ss.fff}_{size.x}x{size.y}");
        }

        /// <summary>Imagens guardadas, da mais nova para a mais velha.</summary>
        public static List<string> Saved() {
            var list = new List<string>();
            if (Directory.Exists(Folder)) list.AddRange(Directory.GetFiles(Folder, "*.png", SearchOption.AllDirectories));
            list.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
            return list;
        }

        public static void Write(string path, byte[] bytes) {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, bytes);
        }

        /// <summary>Acrescenta textos ao PNG, no formato padrão que visualizadores e programas de imagem leem.</summary>
        public static byte[] WithText(byte[] png, List<KeyValuePair<string, string>> texts) {
            if (texts == null || texts.Count == 0) return png;
            const int head = 8 + 25; // assinatura e primeiro bloco, que precisa vir antes de tudo
            using (var m = new MemoryStream(png.Length + 1024)) {
                m.Write(png, 0, head);
                foreach (var t in texts) {
                    var body = new List<byte>();
                    body.AddRange(Encoding.ASCII.GetBytes("iTXt"));
                    body.AddRange(Encoding.ASCII.GetBytes(t.Key));
                    body.AddRange(new byte[] { 0, 0, 0, 0, 0 }); // sem compressão, sem idioma
                    body.AddRange(Encoding.UTF8.GetBytes(t.Value));
                    var data = body.ToArray();
                    Big(m, (uint)(data.Length - 4));
                    m.Write(data, 0, data.Length);
                    Big(m, Crc(data));
                }
                m.Write(png, head, png.Length - head);
                return m.ToArray();
            }
        }

        private static void Big(Stream s, uint v) {
            for (var i = 24; i >= 0; i -= 8) s.WriteByte((byte)(v >> i));
        }

        private static uint Crc(byte[] data) {
            var c = 0xFFFFFFFFu;
            foreach (var b in data) {
                c ^= b;
                for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }
            return ~c;
        }
    }
}
