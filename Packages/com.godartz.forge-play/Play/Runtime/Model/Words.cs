using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>Uma palavra que o usuário marca. Não guarda uma foto pronta: guarda o que combina com ela.</summary>
    public sealed class Word {
        public string name, also;
        /// <summary>Três cores: duas para o fundo e uma para o que brilha.</summary>
        internal Color[] colors;
        /// <summary>De 0, noite fechada, a 1, tudo claro.</summary>
        internal float light;
        /// <summary>Lugares, peças de luz e jeitos, uma letra cada. Os dígitos são os céus em imagem.</summary>
        internal string places, props, feels;
        internal int air;

        /// <summary>Lida de uma linha: nome | outras buscas | cores | luz de 0 a 9 | lugares | peças de luz | ar | jeitos.</summary>
        internal static Word Read(string line) {
            var p = line.Split('|');
            return new Word {
                name = p[0], also = p[1], light = (p[3][0] - '0') / 9f, places = p[4], props = p[5], air = p[6][0] - '0', feels = p[7],
                colors = p[2].Split(' ').Select(h => (Color)new Color32(Convert.ToByte(h.Substring(0, 2), 16), Convert.ToByte(h.Substring(2, 2), 16), Convert.ToByte(h.Substring(4, 2), 16), 255)).ToArray()
            };
        }
    }

    /// <summary>
    /// As palavras, a busca e o que está marcado. Tudo no próprio computador, por regras escritas aqui.
    /// Lugares: - nenhum, c cidade, t templo, r retrô, f floresta, p neve, k cristais, 0 a 7 os céus do Forge.
    /// Peças: - nenhuma, n neon, c cápsula, b holofotes, s sol, a aurora, e estrelas.
    /// </summary>
    public static class Words {
        public const int Most = 6;
        internal const string PlaceKeys = "-ctrfpk", PropKeys = "-ncbsae";
        private const string Key = "GodArtz.Forge.Play.Words";

        public static readonly (string name, Word[] words)[] Shelves = {
            ("Estilo", All(
                "Moderno|clean atual design|DDE3EA 5B8DEF FF5A5F|7|-6|-nc|1|EH", "Elegante|chique fino classe|2A2430 6B4E71 E8C98A|3|-t|b-|1|E", "Luxo|rico ouro premium|14110C 3A2A12 FFD36B|2|-t|bs|2|E",
                "Minimalista|simples limpo|E9E7E3 C9CDD3 8A8F98|8|-|-|0|EC", "Clássico|tradicional antigo|CDB79A 8C6A4F F2E3C4|6|t-|-b|1|E", "Vintage|antigo foto velha|C99E73 8F6B52 F4D9A8|6|t-1|s-|1|EC",
                "Retrô|anos 80 oitenta|FF5E9C 7A2BA8 28E0FF|2|r|sn|1|BD", "Futurista|futuro sci-fi ficção|0E2A4A 1B4F8A 55E0FF|2|-c7|cn|1|HP", "Cyber|cibernético tecnologia|0D1B3A 2A1050 22E6FF|1|c-7|nc|1|HP",
                "Cyberpunk|cidade neon futuro|1B0F3A 5A1466 FFE14A|1|c|n|2|PMB", "Vaporwave|estética aesthetic anos 90|FF9AD5 7FD8FF B58CFF|6|r2|sn|1|CB", "Synthwave|outrun anos 80|3A0F5C FF3D8A FFB03A|1|r|s|1|PD",
                "Gótico|gothic dark trevas|140A14 3A0C1C B01638|0|t-k|b|1|MP", "Punk|rebelde moicano|1A1A1A C8102E B7FF2A|2|c-|nb|1|BP", "Grunge|sujo anos 90|3B3A35 5C5140 A8B08A|3|c5|b-|1|MP",
                "Y2K|anos 2000 cromado|BFE3FF FFB3E6 C9CCFF|8|-6|cn|3|BF", "Kawaii|fofo japonês cute|FFB7DD CDB7FF FFF0A8|9|-2|-s|3|FB", "Pastel|suave claro|F3B0CB B4C8F2 FFF1D0|9|-2f|-|3|FT",
                "Esportivo|sport academia|1F5FD0 E8EEF5 FF6A2B|6|-0|b-|0|A", "Urbano|street streetwear rua|3A3F4A 6A5FB0 FFC23D|3|c|nb|1|PB", "Tático|militar exército|3C4634 6B7357 D9C48A|4|f5|b-|1|HP",
                "Industrial|fábrica metal|3A3D42 6E5A48 FF8A3D|3|c-|bn|1|PH", "Medieval|castelo idade média|5A4632 8C7A5E FFC878|4|tk|s-|1|PE", "Steampunk|vapor engrenagem|4A2F1C 8A5A2E FFB45A|3|tc|sb|2|HE",
                "Barroco|ornamento antigo|3A1520 8A5A2E F6D48A|3|t|b|2|E", "Boho|hippie natural|D9A679 A8B08A FFE0B0|7|f1|s-|2|CR", "Tropical|praia verão coqueiro|18B7A6 FF9E5E FFE86B|8|f01|s|1|DC",
                "Nórdico|viking escandinavo|A9BCD0 5C6C82 E8F4FF|6|p|a-|4|PC", "Oriental|japão ásia|8A1C24 F2C7CF FFD9A0|5|tp|s-|2|EM", "Anime|mangá japão|5BA8FF FFB1D8 FFF27A|8|-0f|sb|2|AF",
                "Quadrinhos|hq comics gibi|FFD21F E53935 2E6BFF|7|-c|b-|0|AB", "Gamer|jogo rgb stream|14122A 3A1C8A 3DFF8A|1|-r7|nc|1|HB", "Rock|banda guitarra show|1A0C0C 5A1010 FF5A3D|1|-c|b|2|DP",
                "Pop|música colorido|FF4FA8 FFC23D 3DD6FF|7|-|nb|3|DB", "Editorial|revista moda|E4E1DD CFC8C0 2A2A2E|8|-6|-|0|E", "Artístico|arte pintura|E2734F 3E7CB1 F4C95D|6|-t1|sb|2|EB")),
            ("Humor", All(
                "Tímido|vergonha introvertido|F3C6D3 C9D2F2 FFF3E0|8|-f2|-|2|T", "Fofo|cute fofinho|FF9AD0 FFD0E8 FFF0B8|9|-2|-s|3|F", "Badass|durão foda fodão|160E10 4A0E14 FF3B30|1|c-|bn|1|P",
                "Alegre|feliz contente|FFD84A FF9A5E 5BD0FF|9|-0f|s|2|DF", "Triste|melancólico chorando|3A4A66 5C6F8F A9C4E8|3|-35|-b|1|S", "Calmo|sereno tranquilo zen|9CCFC4 C7E0E8 FFF6DC|7|f-2|-s|1|C",
                "Bravo|raiva furioso|3A0808 8A1410 FF6A2B|1|-k|b|2|PA", "Confiante|seguro seguro de si|24365C 5B4FCF FFC86B|4|c-|bs|1|PE", "Misterioso|mistério secreto|140F2A 2A1C52 8A6BFF|1|kf4|eb|2|M",
                "Romântico|amor paixão namoro|F28AA8 B85C8A FFD9C0|6|-2|s-|3|R", "Sonhador|sonho nuvens|C6B2FF FFC4E6 FFFFFF|8|-2k|ae|3|CR", "Brincalhão|divertido engraçado|FF8A3D 5BD0FF FFE14A|8|-0|sn|3|B",
                "Preguiçoso|preguiça relaxado|D9C2A4 B7C4E0 FFE9C8|7|f-1|-s|1|C", "Corajoso|coragem bravura|B0402E 2E4A7A FFC24A|5|pt|sb|1|PA", "Heroico|herói super|1F4FC0 C22A2A FFD84A|5|ct1|bs|1|AP",
                "Vilão|mal malvado|1C0A24 3C0F2C A8FF3D|1|kt|bn|2|MP", "Rebelde|sem regras|241414 6A1A3A FF9A2B|2|c|nb|1|BP", "Doce|doçura açúcar candy|FFC0D9 BFE8FF FFF2A8|9|-2|-|3|FR",
                "Sombrio|escuro dark|0E0E14 1E1A2E 7A5CFF|0|k-4|b|1|MP", "Nostálgico|saudade lembrança|E0A878 9A86B8 FFE3B0|6|f1t|s|2|CS", "Solitário|sozinho só|2C3E5C 6A7C9A CFE0FF|3|p43|-e|1|S",
                "Animado|empolgado energia|FF5E7A FFB03A 4AE3FF|7|-c|nb|3|DA", "Sério|formal compenetrado|3A404A 6B7078 D6DCE6|4|-c|b-|0|HE", "Inocente|puro anjinho|FFFFFF FFE3EE CFE6FF|9|-f0|-s|2|FT",
                "Selvagem|feroz animal fera|2F4A24 8A5A1E FFC03D|3|fp|bs|2|AP", "Poderoso|poder força|2A0F4A 6A1AA0 FFD04A|1|kt|cb|3|PH", "Orgulhoso|orgulho pose|7A3E9A D45E8A FFE08A|5|t-|sb|1|EP",
                "Sonolento|sono dormir|2E3A66 6A6FA8 FFE9B8|3|-4|e-|2|C", "Travesso|arteiro sapeca|7A2EA0 FF6A9A C8FF4A|4|-k|nb|2|BM", "Épico|grandioso lendário|1F2A5A A0481E FFC25A|3|tpk|sb|3|PA",
                "Dramático|drama teatro|1A1014 5A1420 FFD9A0|1|-t|b|1|EM", "Elétrico|energia choque|0F1440 2A3CFF F6FF3D|1|c7|nc|3|AD")),
            ("Cor", All(
                "Vermelho|red rubi|5A0F12 B01C22 FF6A5A|3|-ck|bsn|2|PE", "Laranja|orange|E8701E F2A04A FFE0A0|6|-t1|s|2|DA", "Dourado|ouro gold|7A5418 D9A441 FFE9A8|5|t-|sb|3|E", "Amarelo|yellow|F6C81E FFE680 FF9A2B|8|-0|s-|2|DB",
                "Verde|green|1E6B3A 5CB86A D8FF9A|4|f-|bn|2|CA", "Menta|mint|A8E6CF 7FCFC0 FFFFFF|8|-f|-|2|FC", "Turquesa|verde água|0F8A8F 4FD0C8 E0FFF8|5|-k0|cb|2|CE", "Ciano|cyan|0A4A5C 22C8E8 D8FCFF|3|-7k|cn|2|HM",
                "Azul|blue|153A8A 3D7BE8 BFE0FF|4|-c03|cb|1|HC", "Marinho|azul escuro navy|0A1430 1C2F5C 8FB4FF|1|-c4|be|1|EH", "Violeta|roxo purple|3A1A7A 7A3FD0 E0B8FF|3|k-|nea|2|ME", "Lilás|lavanda|C8B0F0 E6CFF8 FFF4FF|8|-2|-a|3|FR",
                "Rosa|pink|FF8AC0 FFC0DC FFF0F6|8|-2|-sn|3|FR", "Magenta|fúcsia|7A0F5C E02A9A FFB0F0|3|-r7|n|2|DB", "Branco|white|FFFFFF EDEFF3 D8E4F2|9|-p6|-|1|EF", "Preto|black|08080A 16161A E6E6EE|0|-6|b|0|PE",
                "Cinza|gray neutro|6E7278 A2A6AC E8EBEF|6|-5|-b|0|EH", "Marrom|brown café|4A2E1C 8A5E3A FFD9A8|4|tf|sb|1|CE", "Colorido|arco-íris rainbow|FF4F6A 3DB8FF FFE14A|7|-r|nb|3|DB")),
            ("Lugar", All(
                "Cidade|prédios metrópole|2A2C5A 6A3A96 FFB84A|1|c|n-|1|PB", "Rua|beco noite|1F2230 4A3A5C FF8A4A|1|c|nb|1|PM", "Templo|colunas grécia|E0B088 A08CC0 FFE0A8|6|t|s-|2|EC", "Castelo|reino palácio|3A2C4A 7A5A4A FFD080|3|tk|bs|2|EP",
                "Floresta|bosque árvores mata|2F6B4A 7FBF8A FFF2A0|5|f|b-|2|CT", "Jardim|flores parque|8FCB7A FFB7CF FFF3B0|8|f0|s-|3|RF", "Montanha|pico serra|7F9CC0 B8CCE0 FFFFFF|7|p|-s|1|PC", "Neve|gelo inverno|BFD6EA 8FB6DC FFFFFF|7|p|-a|4|FC",
                "Gruta|caverna|1A1230 3A2A72 6BE0FF|1|k|b-|2|MA", "Cristal|gema joia|2A1A6A 6A4AD0 9AF0FF|2|k|c-|3|EM", "Mar|oceano água|0B4A66 1E90A8 C8FFFF|4|-0|b|3|CR", "Submarino|fundo do mar sereia|04283A 0B6378 8FF3EE|2|k-|b|3|CM",
                "Praia|areia verão|4FC3E0 FFD9A0 FFF6DC|8|0-|s|1|CD", "Deserto|areia dunas|D98A4A F0C080 FFE9C0|7|t1|s|1|MP", "Espaço|cosmos universo|05060F 141A4A 8FB4FF|0|-4|ec|2|MH", "Galáxia|nebulosa estrelas|1A0F3A 4A1F7A E09CFF|1|-k|e|3|MC",
                "Palco|show teatro|0D0C10 3A2A14 FFD79A|1|-|b|1|DE", "Balada|boate club festa|12062A 5A0F6A 3DE8FF|1|-7r|nb|3|D", "Arcade|fliperama jogos|160A3A 6A1A8A FFE03D|1|r|n|1|BD", "Passarela|desfile moda|1C1A20 5A5560 FFF4E0|2|-6|b|0|E",
                "Estúdio|foto fundo neutro|9A9CA2 C2C4C9 FFFFFF|7|-6|-|0|EH", "Laboratório|ciência experimento|DDEEF2 6AB8C8 7DFF9A|6|-6|c|1|HB", "Céu|nuvens voar|5B9BE8 BFE0FF FFFFFF|9|0-|-s|2|AC")),
            ("Clima e data", All(
                "Dia|manhã claro|6FB4F0 D8EEFF FFF3C0|9|0-|s|1|CD", "Noite|escuro noturno|0E1838 2A2C5C C0D0FF|1|4-c|e|1|MC", "Amanhecer|aurora manhã cedo|FFB3B8 9AA8E6 FFE6C0|8|2-|s|2|CR", "Entardecer|pôr do sol tarde|FF8A4C 8A4A8C FFD29A|5|1-t|s|2|RE",
                "Hora azul|crepúsculo|1C2F6A 5A6AA8 FFCFA0|3|3-|-e|1|MR", "Meia-noite|madrugada|060A1C 1A1440 9A8CFF|0|4-|e|1|M", "Lua|luar|141C38 3A4A7A F0F4FF|1|4-|e|2|MR", "Sol|ensolarado|FFC04A FF8A5E FFF2C0|8|01-|s|2|DC",
                "Estrelas|estrelado constelação|0A0F2C 2A1F5A FFF0B8|1|4-|e|3|RC", "Aurora|boreal polar|0B2A33 1F4A5A 5DFFB6|1|p-|a|2|MC", "Neblina|névoa fumaça|8A96A4 B8C2CC EEF3F8|6|5f|-b|1|MT", "Tempestade|raio trovão|1A2030 3C4658 D8E8FF|2|5-|b|2|AM",
                "Primavera|flores|FFB7CF A8D88A FFF6C0|8|f2|-s|3|FR", "Verão|calor sol|FFB03A 3DC8D8 FFF6B0|9|0f|s|1|DC", "Outono|folhas|B8541E D99A3A FFE0A0|5|f1|s|2|CE", "Inverno|frio neve|8FB6DC C8DCF0 FFFFFF|7|p|-a|4|CT",
                "Natal|papai noel presente|8A1420 1E5A36 FFE08A|4|pf|s-|4|FD", "Halloween|bruxa abóbora terror|1A0A24 5A2A0A FF8A1E|1|fk-|bn|1|MB", "Ano-novo|réveillon fogos|0C1030 3A2A5A FFE08A|1|c-|be|3|D", "Carnaval|samba fantasia|E0288A 1EA05A FFD21F|6|-c|bn|3|D",
                "Namorados|dia dos namorados valentine|D0305A FF9AB8 FFE3EA|6|-1|s-|3|R", "Aniversário|parabéns bolo|FF8AC0 7AC8FF FFE06A|8|-|bs|3|DF", "Festa|celebrar comemorar|6A1AA0 FF4F9A FFE14A|3|-c|nb|3|D")),
            ("Personagem", All(
                "Anjo|celestial divino|FFF6E0 CFE0FF FFE9A8|9|0t|sb|3|FE", "Demônio|diabo inferno|1C0508 6A0C10 FF5A1E|0|k-|b|2|PM", "Vampiro|sangue drácula|14080E 4A0A1E FF2A4A|0|t4|b-|1|ME", "Bruxa|bruxo feitiço poção|1C0F2E 3E1F6A 9AFF5A|1|fk|be|3|MB",
                "Fada|mágico asas|B8F0D0 E8B8FF FFF6B0|7|f|ba|3|FR", "Magia|mago encanto|22124A 5A2AB0 FFD86B|1|kt|ec|3|MP", "Fantasma|espírito assombração|1E2A34 4A6070 D8FFF6|2|5kf|-b|2|MT", "Dragão|fogo escama|3A0F0A 8A2A0E FFC24A|1|kt|b|3|PA",
                "Lobo|lobisomem uivo|1C2430 4A5870 E0ECFF|2|pf4|e-|2|PM", "Gato|gatinho neko felino|FFB7CF 8A7AB8 FFE8B0|7|-c|-n|2|FB", "Raposa|kitsune fox|D9642A 3A2A4A FFE3C0|5|ft|s-|2|BE", "Coelho|bunny coelhinho|FFE0EC D0E6FF FFFFFF|9|-f|-|2|FT",
                "Robô|androide mecha|20262E 4A6A8A 5AF0FF|2|-c7|cn|0|HP", "Alienígena|alien et ovni|0A2018 1F4A5A 8AFF6A|1|-k|ce|2|HM", "Ninja|sombra shinobi|101218 2A2F45 FF4A4A|1|tc4|b-|1|AM", "Samurai|katana guerreiro|2A0C10 8A1C24 FFDFB0|3|tp|s|2|PE",
                "Pirata|navio tesouro|1E3444 5A3A20 FFD060|3|13|s-|1|PB", "Cavaleiro|armadura espada|3A4456 7A8494 FFD88A|4|tk|sb|1|PE", "Princesa|realeza coroa|F2A8D0 B89AF0 FFF0B8|8|t2|s-|3|EF", "Guerreiro|luta batalha|4A1C14 8A4A24 FFD08A|3|tp|sb|2|AP",
                "Idol|cantora estrela k-pop|FF7AC0 7A8AFF FFF4C0|6|-|bn|3|DF", "Agente|espião secreto|14161C 2E3440 E0E6F0|1|c-|b|0|HM", "Fogo|chama brasa|2A0A04 A0280A FFB03A|1|k-|bs|3|PA", "Gelo|congelado|9CC8E8 5A8AC0 F0FCFF|6|pk|ac|4|EM", "Trevas|escuridão|050508 1A0A24 6A3AFF|0|k-|b|2|MP"))
        };
        public static readonly Word[] Every = Shelves.SelectMany(s => s.words).ToArray();

        private static Word[] All(params string[] lines) => Array.ConvertAll(lines, Word.Read);

        private static List<Word> _marked;
        /// <summary>O que está marcado, na ordem do clique. Fica guardado neste computador.</summary>
        public static IReadOnlyList<Word> Marked => _marked ??= PlayerPrefs.GetString(Key, "").Split(',').Select(n => Array.Find(Every, w => w.name == n)).Where(w => w != null).Take(Most).ToList();
        public static string Title => string.Join(" + ", Marked.Select(w => w.name));
        internal static int Version { get; private set; }

        public static bool Has(Word w) => Marked.Contains(w);

        public static void Toggle(Word w) {
            if (Has(w)) _marked.Remove(w);
            else {
                // A mais antiga sai: seis já dão mistura de sobra.
                if (Marked.Count >= Most) _marked.RemoveAt(0);
                _marked.Add(w);
            }
            Store();
        }

        public static void Clear() {
            _ = Marked;
            _marked.Clear();
            Store();
        }

        internal static void Mark(IEnumerable<Word> these) {
            _marked = these.ToList();
            Store();
        }

        private static void Store() {
            PlayerPrefs.SetString(Key, string.Join(",", _marked.Select(w => w.name)));
            Version++;
        }

        /// <summary>Sem acento e sem maiúscula, para achar de qualquer jeito que se escreva.</summary>
        internal static string Plain(string s) {
            var b = new StringBuilder();
            foreach (var c in s.ToLowerInvariant().Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(c);
            return b.ToString();
        }

        /// <summary>Primeiro as que começam com o texto, depois as que o têm no nome, depois as parecidas.</summary>
        public static List<Word> Search(string text) {
            var t = Plain(text.Trim());
            if (t == "") return Every.ToList();
            int Rank(Word w) {
                string n = Plain(w.name), other = Plain(Tx.T(w.name));
                return n.StartsWith(t) || other.StartsWith(t) ? 0 : n.Contains(t) || other.Contains(t) ? 1 : Plain(w.also).Split(' ').Any(a => a.StartsWith(t)) ? 2 : Plain(w.also).Contains(t) ? 3 : 9;
            }
            return Every.Select(w => (w, r: Rank(w))).Where(p => p.r < 9).OrderBy(p => p.r).Select(p => p.w).ToList();
        }

        // Teclado ---------------------------------------------------------------------------

        /// <summary>A busca do painel está escrevendo.</summary>
        public static bool Writing { get; private set; }
        public static string Typed { get; private set; } = "";

        internal static void Write(bool on) {
            Writing = on;
            Version++;
        }

        internal static void Erase() {
            Typed = "";
            Write(false);
        }

        internal static void Type(in PlayInput input) {
            if (input.escape) { Erase(); return; }
            var text = Typed;
            foreach (var c in input.typed ?? "") {
                if (c == '\b') { if (text.Length > 0) text = text.Substring(0, text.Length - 1); }
                else if (c == '\n' || c == '\r') {
                    var found = text.Trim() == "" ? null : Search(text).FirstOrDefault();
                    if (found != null && !Has(found)) Toggle(found);
                    Typed = "";
                    Write(false);
                    return;
                } else if (!char.IsControl(c) && text.Length < 24) text += c;
            }
            if (text == Typed) return;
            Typed = text;
            Version++;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() {
            _marked = null;
            Typed = "";
            Writing = false;
        }
    }
}
