using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using Control = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control;

namespace GodArtz.Forge.Play {
    /// <summary>Tudo do Forge Play numa peça só, usada na janela e no Inspector do objeto da cena.</summary>
    internal sealed class ForgePlayPanel : VisualElement {
        private const string TabKey = "GodArtz.Forge.Play.Tab", HelpKey = "GodArtz.Forge.Play.Help", WalkKey = "GodArtz.Forge.Play.WindowWalking", MediaKey = "GodArtz.Forge.Play.MediaOpen", MenuKey = "GodArtz.Forge.Play.MenuOpen";
        private const string Automatic = "Automático (primeiro da cena)";

        private readonly ForgePlayer _player;
        private readonly VisualElement _media = new VisualElement();
        private readonly DropdownField _avatar;
        private readonly Button _main, _photo, _back, _walk, _still, _respawn;
        private readonly Label _title, _state, _status, _menuHint, _test;
        private readonly VisualElement _top, _testRow, _running, _before, _favorites;
        private readonly Toggle _start;
        private readonly DropdownField[] _hands = new DropdownField[2];
        private readonly GesturesTab _gestures;
        private ScrollView _outer;
        private readonly RadialView _radial;
        private readonly List<(ForgePlayTab view, Button button)> _tabs = new List<(ForgePlayTab, Button)>();
        private VRCAvatarDescriptor[] _avatars = Array.Empty<VRCAvatarDescriptor>();
        private VRCAvatarDescriptor _chosen;
        private string _note;

        public ForgePlayPanel(bool embedded, ForgePlayer player = null) {
            _player = player;
            _chosen = player != null ? player.avatar : null;
            style.flexGrow = 1;
            RegisterCallback<GeometryChangedEvent>(e => {
                EnableInClassList("forge--narrow", e.newRect.width < 680f);
                EnableInClassList("forge--tiny", e.newRect.width < 400f);
            });

            _top = ForgeTheme.Card(null);
            _top.AddToClassList("forge-top");
            var head = Row(_top);
            head.Add(_title = ForgeTheme.Text("", "forge-grow", "forge-card-title"));
            head.Add(_state = ForgeTheme.Text("", "forge-state"));
            var row = Row(_top);
            row.AddToClassList("forge-actions");
            _avatar = Tx.Drop(new DropdownField { tooltip = Tx.T("Avatar que vai ser testado. Dá para trocar durante o teste.") });
            _avatar.AddToClassList("forge-avatar");
            _avatar.RegisterValueChangedCallback(_ => Choose(_avatar.index));
            row.Add(_avatar);
            row.Add(_walk = ForgeTheme.Button("Andar", () => { if (PlaySession.Current is { Walk: null }) ForgePlayLauncher.SetWalking(true); }));
            _walk.tooltip = Tx.T("Primeira pessoa, na aba Game");
            row.Add(_still = ForgeTheme.Button("Gestos", () => { if (PlaySession.Current?.Walk != null) ForgePlayLauncher.SetWalking(false); }));
            _still.tooltip = Tx.T("O avatar parado, com este painel");
            row.Add(_respawn = ForgeTheme.Button("Respawn", () => PlaySession.Current?.Walk?.GoTo(0)));
            _respawn.tooltip = Tx.T("Volta à entrada do mapa, de onde você estiver. Tecla Home");
            row.Add(_photo = ForgeTheme.Button("Modo foto", () => StillWindow.Open(Target)));
            _photo.tooltip = Tx.T("Fotografa uma cópia do avatar sem entrar no Play: pose, rosto, câmera, fundo, luz, peças e texturas");
            row.Add(_main = ForgeTheme.Button("Testar", OnMain, true));
            _top.Add(_status = ForgeTheme.Text("", "forge-hint"));
            _top.Add(_testRow = new VisualElement());
            _testRow.AddToClassList("forge-strip");
            _testRow.Add(_test = ForgeTheme.Text("", "forge-strip-text"));
            var release = ForgeTheme.Button("Devolver controle", () => PlaySession.Current?.RestoreControl());
            release.tooltip = Tx.T("Para o movimento e solta a pose, o contato e as mãos. Roupas e cores ficam como estão.");
            _testRow.Add(release);

            _before = new VisualElement();
            _before.Add(ForgeTheme.Text("Ao testar", "forge-section"));
            _start = new Toggle(Tx.T("Começar andando")) { value = player != null ? player.startWalking : SessionState.GetBool(WalkKey, false), tooltip = Tx.T("Já entra em primeira pessoa") };
            _start.RegisterValueChangedCallback(e => {
                if (player == null) { SessionState.SetBool(WalkKey, e.newValue); return; }
                Undo.RecordObject(player, "Começar andando");
                player.startWalking = e.newValue;
                EditorUtility.SetDirty(player);
            });
            _start.AddToClassList("forge-switch");
            _before.Add(_start);
            var remember = new Toggle(Tx.T("Lembrar o último estado")) { value = ForgePlayMemory.Remember, tooltip = Tx.T("No próximo Play, volta com os mesmos toggles ligados") };
            remember.RegisterValueChangedCallback(e => ForgePlayMemory.Remember = e.newValue);
            remember.AddToClassList("forge-switch");
            _before.Add(remember);
            _top.Add(_before);

            var media = new Foldout { text = Tx.T("Mídia do teste"), value = SessionState.GetBool(MediaKey, false), tooltip = Tx.T("Escolha agora; no teste ela começa pausada") };
            media.RegisterValueChangedCallback(e => { if (e.target == media) SessionState.SetBool(MediaKey, e.newValue); });
            media.Add(new MediaQueueView());
            _media.Add(media);
            _top.Add(_media);

            var page = new VisualElement();
            if (embedded) {
                // No Inspector quem rola é o Unity. O cartão acompanha a rolagem e precisa vir por último para ser desenhado por cima.
                style.flexDirection = FlexDirection.ColumnReverse;
                Add(page);
                Add(_top);
            } else {
                Add(_top);
                var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
                scroll.style.flexGrow = 1;
                // Ocupa a janela inteira quando cabe e rola quando não cabe.
                scroll.contentContainer.style.flexGrow = 1;
                page.style.flexGrow = 1;
                scroll.Add(page);
                Add(scroll);
            }

            var help = new Foldout { text = Tx.T("Ajuda e teclas"), value = SessionState.GetBool(HelpKey, false) };
            help.AddToClassList("forge-card");
            help.RegisterValueChangedCallback(e => { if (e.target == help) SessionState.SetBool(HelpKey, e.newValue); });
            help.Add(ForgeTheme.Text(embedded
                ? "Com este objeto ativo na cena, apertar Play já começa o teste e o menu aparece aqui. Para usar o Play normal, desligue o objeto."
                : "Escolha o avatar e clique em Testar. O avatar é montado pelo VRCFury e pelo Modular Avatar como no upload, e todas as camadas passam a tocar."));
            help.Add(ForgeTheme.Text("Nada é gravado no avatar: ao parar, tudo volta como estava.", "forge-hint"));
            help.Add(ForgeTheme.Text("As teclas valem andando, na aba Game.", "forge-hint"));
            foreach (var (title, keys) in PlayInput.Groups) Tips(help, title, keys.Select(k => (k[0], k[1])).ToArray());
            Tips(help, "Idioma", new[] {
                ("Trocar", "Botões EN e PT no alto da janela, ou menu R, Options, Português. Muda tudo na hora, até no meio do teste"),
                ("O que não muda", "Os nomes do seu avatar, os textos que você escreveu na foto e os botões que o VRChat mostra em inglês")
            });
            Tips(help, "Botões do mapa", new[] {
                ("Na mira", "O botão clareia e cresce um pouco, e a mira abre. Objetos e assentos ganham um contorno branco"),
                ("Cores", "Branco: o que está escolhido. Vermelho: a ação principal da tela. Chave para a direita: ligado"),
                ("Barras", "Arraste, clique ou gire a roda. O botão no fim volta ao padrão, e só acende quando a barra mudou"),
                ("Apagado", "Não dá para usar agora. Com a mira nele, a frase embaixo da tela diz por quê"),
                ("Volume dos sons", "Menu R, Options, Action Menu, Menu Volume. No quarto eles tocam mais baixo. Para usar os seus, ponha arquivos em " + MenuSounds.Folder + " com os nomes: " + string.Join(", ", MenuSounds.FileNames))
            });
            Tips(help, "Player de vídeo por link", new[] {
                ("Tocar um vídeo", "Copie o link no seu navegador. Na barra embaixo da tela, clique em Colar e tocar. O link pode estar no meio de uma frase"),
                ("Escrever o link", "Clique na barra, escreva ou use Ctrl+V, e aperte Enter. Esc desiste"),
                ("O que toca", "YouTube (vídeo, Shorts, ao vivo e playlist de até 100), Vimeo, Twitch e SoundCloud, no player oficial de cada um. E links https que terminam em MP4, WEBM, MOV, MP3, OGG ou WAV"),
                ("O que não toca", "Página, busca ou canal: abra o vídeo e copie o endereço dele. O Forge não usa contas, então vídeo privado ou que pede conta não abre"),
                ("Local", "Liga e desliga o player. Desligado, o navegador, o vídeo, o som e o AudioLink fecham de verdade: nada fica em segundo plano. A fila continua, e ligar volta ao mesmo ponto. Tocar ou colar um link também liga. A escolha fica salva"),
                ("Fila", "Pôr na fila guarda o link sem parar o que toca. O botão Fila mostra a lista: clique toca, a seta sobe, o X tira"),
                ("Longe da tela", "Menu R, painel rápido, Player: Colar link toca de qualquer lugar. Trazer a tela põe a tela na sua frente"),
                ("Pausar", "Clique no vídeo ou no botão. Os controles apagam depois de 5 segundos; um clique na tela os traz de volta, sem pausar"),
                ("Legendas", "Só no YouTube. O vídeo reabre no mesmo ponto. Se ele não tiver esse idioma, pode vir outro ou nenhum"),
                ("Velocidade", "Só no YouTube, de 0,5x a 2x. Volta para 1x no próximo teste"),
                ("Qualidade", "Tamanho da imagem que o Forge mostra: 480, 720 ou 1080. Mais linhas pesam mais. A do vídeo quem escolhe é o site, pela sua internet"),
                ("Anúncios", "Tocam como no site. Quando o YouTube deixar, aparece o botão Pular anúncio no lugar de Copiar link"),
                ("Copiar link", "Copia o link do que toca. No YouTube, com o ponto em que está"),
                ("Primeira abertura", "Costuma levar uns 7 segundos. A barra mostra quanto falta, e o próximo link abre bem mais rápido. Link direto de arquivo não usa navegador"),
                ("Peso", "O navegador do player só liga quando um link de site toca, e fecha com um arquivo ou com a fila vazia. Sem ninguém olhando a tela, a imagem para e o som continua"),
                ("Arquivo do PC", "Na aba Mídia, para testar o AudioLink sem internet"),
                ("No mapa do VRChat", "Lá o player também toca por link, mas a lista de sites aceitos é a do VRChat. Um link que toca aqui pode não tocar no jogo")
            });
            Tips(help, "Ambiente: céu, clima e luz", new[] {
                ("Onde fica", "Painel grande no Exterior, em Luz, aba Céu e clima, no Estúdio, e menu R > Laboratório > Luz > Painel de luz para trazer um para perto"),
                ("Prontos", "12 combinações de céu, clima e luz num clique. A imagem do botão mostra a luz num boneco"),
                ("Céu e Clima", "Clique na imagem. Embaixo de cada barra está escrito o que ela faz"),
                ("3 Luz", "O avatar visto de cima. Arraste uma luz: ela gira em volta dele, chega perto ou se afasta. A roda muda a altura"),
                ("Desfazer e Refazer", "Valem para céu, clima, luz e lente, até 40 passos. O mapa e o Estúdio têm cada um a sua lista"),
                ("Lente e mais", "Efeitos na tela, comparar A com B e qualidade"),
            });
            Tips(help, "Painel principal", new[] {
                ("Abrir e fechar", "Um toque no TAB, andando, sentado ou deitado, em qualquer lugar. Ele abre ao lado da visão: vire o olhar até ele e clique. TAB ou Esc fecha, e ele se fecha sozinho quando você se afasta. Segurar o TAB continua soltando o cursor"),
                ("Outra tecla", "Uma letra faz o mesmo que o TAB: T, F, I, J, K, L, U ou X, em Ajustes, no fim da lista do painel. Ali também se escolhem o lado, o tamanho e o movimento do analógico nos óculos, que só vale no mapa publicado"),
                ("Lugar", "O quarto e os lugares do mapa, de onde você estiver"),
                ("Quarto", "Os botões próprios dele: tela, nuvens, telescópio e lanternas. Embaixo, a cor, o brilho e a vibe das luzes"),
                ("Cor em tudo", "Na página Quarto. A cor escolhida pinta também móveis, paredes, névoa, céu e água, e a barra Força diz quanto. O avatar e a tela do player ficam como são."),
                ("Vibes", "Aconchego, Luar, Sonho, Festa e Foco mudam a cor e o ritmo das luzes. Nenhuma pisca."),
                ("Assentos", "Desativar cadeiras e camas tira só o clique; os móveis ficam. Deitar nas camas vem desligado, e se liga ali"),
                ("Outras partes", "Luz, Chuva e sons, Player, Espelhos e Filtros. No mapa, elas mostram a hora, o clima e a lente")
            });
            Tips(help, "Quarto: Cúpula das Estrelas", new[] {
                ("Entrar e sair", "Ande até a porta QUARTO, no fundo do mapa, ou use o painel (TAB), parte Lugar, o menu e o mapa. Para sair, ande até a porta de dentro: você volta ao mapa, em frente a ela"),
                ("O lugar", "Observatório de vidro acima das nuvens, com estantes, planetário e um gato. A porta em arco abre sozinha e dá para a passarela: no meio, o mirante com o telescópio grande, que procura constelações, e a caixa de lanternas de papel; no fim, o ninho da lua, com outra cama. Em Calma a chuva muda sozinha: mansa, pancada, chuva com lua e arco-íris, céu aberto. Em Garoa o céu fica quase sempre aberto; em Forte, quase sempre fechado. O telescópio pequeno abre as nuvens na hora. O limite é a grade"),
                ("Peso", "O quarto, os sons e as imagens dele só existem com você dentro. Ao sair, tudo é apagado da memória"),
                ("Chuva", "Garoa, Calma e Forte mudam as gotas no ar e no vidro, e quanto tempo o céu fica aberto"),
                ("Deitar e sentar", "Para deitar na cama ou no ninho da lua, ligue antes Deitar nas camas no painel (TAB), em Assentos. As espreguiçadeiras não dependem disso. Espaço ou andar levanta"),
                ("Sem ninguém por perto", "No painel (TAB), em Assentos, ligue Tirar personagens de perto das camas: some quem cuida do telescópio. O gato fica"),
                ("Clicar nas coisas", "Luas da cabeceira, lua do chão, luz da mureta, planetário, gato, os dois telescópios e a caixa de lanternas. Mire de perto e clique"),
                ("Painel", "Fica ao lado da cama. Deitado, use o TAB, que tem o mesmo e mais. Página Quarto: chuva, trovão, volume, luz, escuro, vidro e apagar. Página Imagem: modo noturno e filtros. Página Sons: a mesa de sons"),
                ("Mesa de sons", "Seis barras: Chuva, No vidro, Vento, Trovão, Noite e Estrelas. Quatro misturas prontas, e Minha guarda a última que você ajeitou"),
                ("Trocar um som", "Ponha o seu arquivo em Assets/GodArtz/Sons do clima com o nome chuva fraca, chuva forte, vento, noite, gotas na cúpula, estrelas, sinos, toque de sinos, cortina ou trovão 1 a 6"),
                ("Porta e chuva", "Quando a porta em arco se abre, a chuva entra por ela, do lado certo, e fica clara. Fechou, ela se abafa aos poucos"),
                ("Vento e trovão", "Uma rajada só move tudo: o som do vento e a chuva. O trovão vem de um lado, e o de longe demora mais e chega surdo. No Modo dormir as rajadas são raras e só há trovão de longe, que cresce devagar"),
                ("Reverb", "TAB, Reverb, no fim da lista. O som volta das paredes conforme o tamanho do lugar. Pega chuva, passos e os sons do avatar. O player fica de fora. No zero ele desliga"),
                ("Modo dormir", "TAB, página Luz. Um botão deixa as luzes fracas e quentes, escurece a vista de fora, baixa trovão e noite e tira quem estiver perto das camas. A barra Força vai de um pouco a quase tudo apagado. De novo, tudo volta como estava"),
                ("Modo noturno", "A barra Escuro, no painel do quarto. As luzes se apagam em ordem e esquentam, e um fio de luz no pé dos móveis mostra o caminho. A vista de fora fica"),
                ("Escurecer quando eu deitar", "Na página Imagem. Deitado e quieto por um minuto, o quarto escurece em quatro minutos. Ao levantar, a luz volta em segundos"),
                ("Imagem do quarto", "Barras de cantos, brilho, calor, cores, grão, borda, névoa e longe borrado. Do lugar, Filme, Sonho, Luar e Vivo são prontos. Desligar tudo tira os filtros"),
                ("Vidro borrado", "A vista atrás da cúpula fica macia. Liga e desliga no painel do quarto e no painel principal, em Lente. O quanto se escolhe na barra Vidros"),
                ("Imagem mais leve", "Em Lente, Qualidade Leve tira do quarto a sombra dos cantos, a névoa e os borrados. A foto da câmera sai sem os filtros do quarto"),
                ("Tela do quarto", "Sobe do móvel em frente à cama. Clique nele para abrir ou guardar, ou use Tela do quarto no painel (TAB), parte Player. A luz do vídeo pinta o quarto"),
                ("Um vídeo, várias telas", "O player do mapa e o do quarto é o mesmo: pausar numa tela pausa em todas. Só a tela que você vê gasta desenho."),
                ("Tela no teto", "Mostra o vídeo que toca no player. Sem vídeo, um céu estrelado"),
                ("Apagar em 15, 30 ou 60", "Tela e luzes se apagam aos poucos, e o vídeo pausa no fim. Clicar de novo desiste. Chuva junto cala a chuva também")
            });
            Tips(help, "Provador: testes do avatar", new[] {
                ("Chegar", "Do centro do mapa, passe pelas portas marcadas PROVADOR, ou use o mapa e o menu R > Laboratório > Mapa"),
                ("Fazer um teste", "Clique no nome dele no painel. O boneco que aparece é uma cópia do seu avatar; você não sai do lugar. Fazer os seis faz um depois do outro, e Parar interrompe"),
                ("Ler o resultado", "BOM, OLHE ou PROBLEMA, com a razão em cada linha. O pior vem primeiro. São medidas e estimativas: a palavra final é sua"),
                ("Roupa em poses", "Oito poses extremas. Clique numa foto para pôr o boneco nela, com pontos amarelos onde a roupa entrou no corpo. Se o corpo escolhido for a peça errada, clique em trocar"),
                ("Física em movimento", "Corre a 4 m/s, para, gira e para. Diz quanto cada PhysBone balança e em quanto tempo assenta"),
                ("Luz difícil", "Luz neutra, escura, forte, vermelha e azul. Mostra se o avatar brilha no escuro, estoura no claro ou não pega a cor do lugar"),
                ("Altura e medidas", "Portas de 1,60 a 2,20 m e assentos de 45 e 75 cm, que também dá para usar andando"),
                ("Visto de longe", "Como você chega à tela dos outros a 2, 5 e 15 metros, e até onde o rosto se lê"),
                ("Primeira pessoa", "O que tapa os seus olhos ao olhar em volta: cabelo, chapéu ou gola, com o nome da peça"),
                ("Peso", "O boneco só existe durante os testes. Sai com Tirar o boneco, ao se afastar, ou ao entrar no estúdio e no quarto")
            });
            Tips(help, "Física: ver, puxar e testar", new[] {
                ("Abrir", "Shift + B andando, menu R > Tools > Física, ou a aba Física. Na aba Scene funciona igual"),
                ("As fitas", "Cada fita é um PhysBone: o losango marca a raiz, e as setas correm até a ponta. Turquesa está solta, rosa está sendo puxada, roxa está fixada, e a picotada não deixa puxar. Os aros da escolhida têm o tamanho real da colisão"),
                ("Escolher", "Clique na fita, no corpo ou na lista. Passar o mouse na lista acende a parte no corpo"),
                ("Puxar e fixar", "Arraste com o esquerdo. O direito, enquanto você puxa, fixa ali. A roda aproxima e afasta a mão. Soltar fixadas devolve tudo"),
                ("Andar com ela à vista", "Andar mantém as fitas e devolve o mouse à câmera. Shift + B volta ao cursor, e Esc tira a marcação"),
                ("Puxar e soltar", "O Forge puxa a ponta, solta e diz quantos graus abriu e em quanto tempo assentou"),
                ("Testar todas", "Empurra todas para três lados e lista as que não se mexeram, com o motivo mais provável"),
                ("Vento", "Rajadas na parte escolhida ou em todas, com a força na barra. É um vento do Forge, para você ver o balanço: no VRChat não existe"),
                ("Peças desligadas", "Roupa escondida não calcula física. Ligue a peça no menu do avatar, e a parte dela acende na lista")
            });
            Tips(help, "Diferente do Gesture Manager", new[] {
                ("Dedos", "Aqui os gestos usam as animações de mão do SDK. O Gesture Manager troca por outras, que fecham e abrem mais. O rosto e as roupas dão o mesmo resultado."),
                ("Olhos", "Aqui os olhos se mexem e piscam sozinhos. No Gesture Manager ficam parados.")
            });
            Tips(help, "Espelhos", new[] {
                ("Leve", "A menor imagem. Para placa de vídeo fraca ou tela grande"),
                ("Automático", "Imagem reduzida. De longe, onde o vidro ocupa pouco da tela, ela diminui mais"),
                ("MAX", "A maior imagem, com as bordas mais lisas. É a que pesa mais"),
                ("Tamanho em uso", "Escrito no alto dos botões do espelho, em pixels"),
                ("Mais fps", "Desligue o espelho quando não usar: ele desenha o avatar de novo, em qualquer tamanho. O modo Otimizado tira as sombras dele"),
            });
            Tips(help, "Se ficar pesado", new[] {
                ("Só quando usa", "As telas do estúdio e o visor da câmera só são montados na primeira vez que você os abre. Um painel fora da vista por uns segundos devolve a memória e volta sozinho quando você olha"),
                ("Estúdio leve", "No estúdio, em Fundo, ligue Leve. As fotos não mudam"),
                ("Player desligado", "Se não vai usar vídeo nem AudioLink, desligue Local no player"),
                ("Trave os materiais", "No Poiyomi, use Lock nos materiais do avatar antes de testar. Destravados costumam pesar mais, e cada uma das 3 luzes do estúdio desenha o avatar de novo"),
                ("Cópias paradas", "A cópia que não está escolhida vira uma peça só por material, com a mesma imagem. A escolhida continua viva, por isso é a mais cara"),
                ("Espelhos e câmeras", "Cada espelho ligado desenha o avatar de novo. Para andar mais leve, desligue o da entrada ou deixe em Otimizado. Só jogador e o espelho facial são os que mais pesam: desenham duas vezes, para recortar o fundo"),
                ("Objeto Forge Play selecionado", "O painel no Inspector também gasta um pouco. Selecione outra coisa quando quiser só andar"),
            });
            Tips(help, "Modo foto, sem Play", new[] {
                ("Abrir", "Botão Modo foto, ao lado de Testar. Fotografa uma cópia que só existe na memória: a cena, o avatar e os materiais não mudam"),
                ("A janela", "Ferramentas à esquerda, foto no meio, opções à direita e as camadas embaixo delas. Clique numa ferramenta e as opções dela aparecem. Numa janela estreita, as ferramentas viram uma linha embaixo da foto"),
                ("Camadas", "Tudo o que está na foto, da frente para o fundo. O olho esconde, o cadeado trava e o clique escolhe. Arraste textos, selos e molduras para mudar quem fica na frente. Abaixo do personagem, a peça vai para trás dele. O que está travado não muda nem quando você escolhe uma foto pronta. Mexer numa camada escondida mostra ela de novo"),
                ("Quadros com foto", "Cada opção é um quadro que mostra o resultado: a sua foto, com o seu avatar, com aquela escolha. Pare o mouse em cima e a foto grande mostra como fica, sem mudar nada. Clique para usar. Poses de dupla, trio e selo aparecem em desenho"),
                ("O que a foto move", "A etiqueta no canto da foto diz. Com Textos ou Filtros aberta, a foto mexe nos textos e imagens, e a câmera fica parada. Nas outras, mexe no personagem e na câmera. Tab troca. Dois cliques num texto, ou fora dele, também trocam"),
                ("Mexer no corpo", "Na ferramenta Pose, clique numa parte do corpo. O quadrado do meio leva para qualquer lado, as setas levam numa direção só e os aros giram. Mão, pé e quadril levam o resto junto. Quem não vai até onde você puxa é porque o braço ou a perna não alcança, ou porque Evitar atravessar está aceso. Delete solta o osso. Dois cliques no corpo, de qualquer outra ferramenta, abrem a pose naquela parte"),
                ("Mostrar a pata", "Vira a sola do pé escolhido para a câmera sem mudar a pose. Ao lado ficam Olhar para a câmera, que liga e desliga (tecla L), e Virar o corpo para a câmera"),
                ("Evitar atravessar", "O corpo fica sólido: a mão que você puxa para dentro dele desliza em volta, e os dedos se moldam ao que tocam. Vale também no Play, com os ossos abertos (tecla B) ou andando com uma pose"),
                ("Analisar e corrigir", "Deixa a pose solta e natural sem trocá-la: a coluna dobra inteira, a cabeça procura o nível, braços, joelhos e dedos relaxam, o peso fica sobre os pés e nada se atravessa. A barra Força diz o quanto, e Ver antes mostra como era"),
                ("3D interativo", "Em Prontas, abra 3D interativo: o corpo sai da borda preta, segura a moldura, passa a mão no nome ou senta nele. As peças se ajustam sozinhas à mão, à cabeça e aos pés deste avatar. Uma peça que você arrastar fica onde você pôs. As molduras Janela, Barras pretas, Porta-retrato e Quadrinho também estão em Textos. No Estúdio, em Prontas também"),
                ("Me surpreenda", "Me surpreenda, em Prontas, sorteia uma foto inteira: pose, rosto, câmera, fundo, luz e moldura. O que você travou ou arrastou fica, e o que está desligado em O que a foto pronta troca também. As últimas não voltam logo, e Desfazer volta à anterior. No Estúdio, o mesmo botão fica em Presets"),
                ("Seguir a pose", "Os textos, os selos e a moldura do 3D interativo procuram espaço livre quando a pose ou a câmera muda, e voltam ao lugar do modelo quando cabem nele. O que foi arrastado, girado ou travado não anda sozinho: para uma peça voltar a seguir, escolha-a e acenda Esta peça segue a pose. Seguir a pose, em Textos, desliga tudo"),
                ("Somar filtros", "Em Filtros, abra Somar: texturas, desfoques e cores entram um por cima do outro. Cada um vale na foto toda, só no fundo ou só no personagem, com força, tamanho, ângulo e cor próprios. Na lista, o olho esconde, as setas mudam a ordem e o + repete. Cabem 8. No Estúdio, fica em Filtros, Somar"),
                ("Adesivos no rosto", "Em Textos, abra No rosto: 37 adesivos, como blush, lágrimas, óculos e orelhas. Cada um nasce no lugar certo e acompanha a pose e a câmera. Com clones, vai para quem está escolhido. Arraste para mudar de lugar; Prender no rosto, na peça, solta ou prende. No Estúdio, fica em Ícones, No rosto"),
                ("Suas imagens na foto", "Em Textos, abra Minhas imagens e escolha um PNG ou JPG, ou arraste o arquivo para cima da foto. Tem tamanho, giro, contorno, sombra e opacidade, como as outras peças. O arquivo é copiado para Assets/GodArtz/Adesivos e também aparece no Estúdio, em Ícones, No rosto"),
                ("Corpo na frente do texto", "Em Textos, clique numa peça e veja O que passa por cima desta peça: o corpo inteiro, ou só braços, cabeça, pernas ou cauda. As partes se somam. Com só os braços, a mão sai da moldura e o resto fica dentro. O contorno vai junto. Num avatar que não é humanoide vale só o corpo inteiro"),
                ("Clones na foto", "Use + Clone, em Pose ou embaixo das camadas: outra cópia nasce ao lado, com pose, rosto e roupa à parte. Cabem 6 pessoas. Com dois avatares ativos na cena, um clone pode ser o outro avatar"),
                ("Levar e girar cada um", "Com mais de uma pessoa na foto, arraste o número debaixo dela para levar pelo chão (roda do mouse: longe ou perto) e a bolinha para girar. Todos muda pose, rosto e roupa de uma vez. Lado a lado, Em V, Fila e Roda arrumam o grupo"),
                ("Poses que se ajustam", "A mão na cintura, no rosto ou no joelho procura a pele deste avatar, fino ou largo. No Play as mesmas poses ficam em Ossos (tecla B) > Poses prontas, e dá para andar com elas"),
                ("Minhas poses", "Dê um nome e guarde a pose com o que você mudou nela. Serve em outros avatares e projetos deste computador"),
                ("Mexer na câmera", "Arraste fora do corpo para girar em volta, roda para aproximar, botão do meio ou Shift para levar para os lados. Segure o botão direito para andar como na aba Scene: W A S D, Q e E para descer e subir, Shift para ir mais rápido, e a roda muda a velocidade"),
                ("Só a foto", "Botão acima da foto, ou tecla H: some tudo o que não sai na foto, como ossos, linhas e seleção. De novo, volta"),
                ("Atalhos", "Botão acima da foto, ou tecla F1: a lista do que cada tecla e cada botão do mouse faz. Ctrl+Z desfaz, Ctrl+Y refaz e Ctrl+S salva a foto"),
                ("Fotos prontas", "Ferramenta Prontas: as mesmas do Estúdio, com pose, rosto, câmera, luz e moldura. Gerar outra faz uma nova versão. Em Por palavras, marque o que quer e clique em Fazer a foto"),
                ("Dupla, trio e selo", "Ferramenta Pose. Também estão ali as de guarda-chuva, flor e cadeira, e Variar a pose. Com selo, a cor, a forma e o texto dele ficam no mesmo lugar"),
                ("Ícones, moldura e textos", "Ferramenta Textos. Molduras, faixas, formas, adesivos e marcas são quadros: clique para pôr. Na foto, arraste a peça; a bolinha do canto muda o tamanho, a de cima gira e o X apaga. Com a peça escolhida, a roda muda o tamanho e Delete apaga"),
                ("Mexer em várias", "Em Textos: Shift ou Ctrl junta peças, e um arrasto no vazio escolhe as que ele toca. Arraste uma e todas vão; a bolinha do canto, a roda ou a barra mudam o tamanho de todas na mesma proporção. Mesmo tamanho iguala, Alinhar encosta e Espalhar deixa o mesmo vão. Setas: ajuste fino. Ctrl+A: todas. Ctrl+D: copia"),
                ("Escrever e pintar trechos", "Dois cliques num texto ou selo e escreva; Enter faz outra linha. Clique numa palavra em Mudar só um trecho, ou marque letras no campo, para dar cor, letra e tamanho só a elas"),
                ("Contorno", "Ferramenta Contorno: linha branca, preta, de duas cores ou com brilho em volta de quem posa, com a grossura que você quiser. Segue cabelo, roupa e o que está na mão. No Estúdio, no Play, fica em Filtros > Contorno"),
                ("Luzes", "Ferramenta Luz. Em Prontas, escolha pelo quadro. Em Cada luz, as três aparecem na foto: arraste para os lados e ela gira em volta do avatar, para cima e para baixo muda a altura, e a roda em cima dela muda a distância. Cor da luz abre o seletor de cores, e as bolinhas são cores prontas. As marcas nunca saem na foto salva"),
                ("Fundos simples", "Ferramenta Fundo, em Prontos: raios, listras, bolinhas, corações, confete e outros. Troque o desenho, as três cores, o tamanho e o giro. No Estúdio, no Play, fica em Fundo > Simples"),
                ("Cores do avatar", "Ferramenta Cores: o Forge lê as cores do corpo e da roupa e põe fundo, luz, contorno, textos e selos no mesmo tom. São 6 combinações, você pode clicar na cor que deve mandar e escolher o que muda. Combinar sempre faz isso em toda foto pronta. No Estúdio, no Play, fica em Presets > Do avatar"),
                ("Roupas pelo clique", "Ferramenta Roupas: clique numa roupa na foto. Arraste a escolhida para levar, use a roda durante o arrasto para o tamanho e Delete para tirar. Ela continua presa ao corpo quando a pose muda. Em Materiais, troque o material ou a textura. Tudo vale só na foto"),
                ("Botões do menu na foto", "A ferramenta Roupas lê os botões de roupa do avatar, sem Play: menu comum, VRCFury e Modular Avatar. Cada botão muda as peças e a forma do corpo debaixo delas, como no jogo. Muitos avatares usam o botão aceso para esconder. O que não for entendido aparece escrito embaixo dos botões"),
                ("Montagem do Estúdio", "Ferramenta Prontas: traz o que você deixou no Estúdio, no Play. A folha de ícones guardada lá não muda"),
                ("Voltar atrás", "Desfazer e Refazer guardam as últimas 60 mudanças. Desfazer tudo volta ao último Confirmar ou à última foto pronta. Confirmar fica aceso quando há edição nova. Tudo do início limpa a foto"),
                ("Mudei o avatar", "Clique em Atualizar para a cópia ficar como ele está agora na cena"),
                ("Só no Play", "Física de cabelo e roupa, menu do avatar, gestos do FX, elenco livre, ossos girados à mão e plataforma girando. Para isso, use o botão Estúdio no Play"),
                ("Peça solta", "A roupa ligada por VRCFury ou Modular Avatar é juntada ao corpo na hora. Se uma ligação não for entendida, a janela diz qual")
            });
            Tips(help, "Estúdio e céus", new[] {
                ("Entrar e sair", "Mapa, menu R > Laboratório > Estúdio, ou andando. Ao sair, o mapa volta como estava e o estúdio fica limpo: sem cópias, pose, moldura, visual nem efeito"),
                ("Saí sem querer", "Volte e clique nos três pontos embaixo da foto e em Recuperar. Traz de volta cópias, roupa, pose, rosto, câmera, fundo, moldura e efeitos. Vale também depois de parar o teste"),
                ("Escolher na gaveta", "As abas ficam no alto dela. Mire num quadro para ver na foto; clique para aplicar. A roda e as setas mostram mais opções. Em Filtros estão também Desfoque, Brilho e Efeitos; em Ícones, também Moldura, Thumbnail e Camadas"),
                ("Barras", "Embaixo dos quadros: força, cor, contraste, quente ou frio, luz geral. Mais barras mostra as outras. Arraste, clique ou gire a roda. Nos Efeitos, cada um ligado tem a sua força"),
                ("Três pontos", "Embaixo da foto, à direita: Desfazer tudo, Tirar filtro e efeitos e Recuperar"),
                ("Antes e depois", "Embaixo da foto. Metade sem o acabamento, metade com ele, só na tela. Desfazer volta a última mudança da foto"),
                ("Desfazer tudo e Confirmar", "Embaixo da foto. Desfazer tudo, nos três pontos, volta ao último Confirmar, ao último preset ou à entrada no estúdio; Desfazer traz a edição de volta. Confirmar guarda o que está na foto e fica aceso quando há edição nova. Ao trocar de preset, o filtro e os ícones confirmados ficam; os outros saem"),
                ("Apagar um ícone", "Abra Ícones, clique na peça e depois no X vermelho dela, ou aperte Delete. O quadro Tirar ícones tira todos"),
                ("Câmera", "Aba Ajuste: distância, altura, para o lado, em volta, de cima ou de baixo, inclinação e lente, todas em barras, e o tamanho da foto. Câmera original volta ao começo. Pose original fica em Pose"),
                ("A barra e a gaveta", "À esquerda da foto, a barra de assuntos: Presets, Pose, Rosto, Câmera, Fundo, Luz, Filtros e Ícones. Cada um abre uma gaveta à direita, e a foto continua inteira à vista. Clique no mesmo assunto para fechar a gaveta"),
                ("Foto ao vivo", "Mostra você, ou a cópia quando ela está posando. Arraste a foto para girar a câmera; a roda chega perto. Ajuste fino: Câmera, na barra"),
                ("Espelho", "Na barra, abaixo dos Ícones. Ele entra no lugar da foto, com pose e rosto ao lado. Clique de novo, ou abra outro assunto, para a foto voltar"),
                ("Visuais e Cenários", "12 visuais e 6 lugares para fotos, em Fundo"),
                ("Aleatório", "Cada clique sorteia outro visual. Voltar ao anterior desfaz"),
                ("Simples / Avançado", "Simples tem poucas barras; Avançado mostra todas as opções"),
                ("Reagir à música", "Partículas, brilhos e cenário seguem a música do player, pelo AudioLink"),
                ("Leve", "Em Fundo, ao lado de Reagir à música. Mais fps para andar no estúdio: o sol fica sem sombra e as 3 luzes não pintam você enquanto uma cópia posa. A foto ao vivo e a foto salva não mudam"),
                ("Posicionar", "Clique numa pose, em Pose, e uma cópia do avatar já posa enquanto você continua andando. Também no menu R > Estúdio e na aba Laboratório"),
                ("Elenco", "Até 4 cópias na mesma foto. Em Pose, aba Elenco: Dupla, Trio, Fila, Costas com costas e Frente e fundo. Os botões 1 a 4, em cima, escolhem ou trazem mais uma"),
                ("Mudar uma cópia só", "Clique nela, na foto ao vivo ou no estúdio. Os painéis e o menu R passam para ela, e as outras ficam paradas. Vestir como eu copia a sua roupa de agora. Para o menu voltar a você: aba Lugar > Menu nela"),
                ("Palavras", "Em Presets, aba Palavras. Marque até 6, como fofo, gótico ou cyber, e clique em Gerar. Elas se misturam e fazem fundo, luz, partículas, moldura e pose. Cada clique faz outra"),
                ("Travar o que gostou", "Cores, Lugar, Luz, Partículas, Moldura, Pose ou Câmera: o travado fica, o resto muda no próximo Gerar. As 6 últimas fotos ficam embaixo, para voltar a elas"),
                ("De onde vêm as palavras", "De regras escritas no Forge, no seu computador. Sem inteligência artificial e sem internet"),
                ("Presets", "Primeiro assunto da barra. 56 fotos em 4 abas: Clássicas, Românticas, Ação e Com selo. Um clique monta a foto inteira: pose, rosto, câmera, fundo, luz e moldura. O quadro começa como desenho e vira foto do seu avatar depois de usado"),
                ("Gerar outro", "Embaixo dos presets, no menu R > Fotos prontas e na janela. Faz outra versão do preset em uso: pose, ângulo, luz, cores e moldura mudam, e o tema fica. Desfazer volta à anterior; Voltar como estava desfaz tudo"),
                ("Chuva, explosão, telhado e mesa", "Vêm com os presets de cena. Debaixo do guarda-chuva não chove. A chuva também tem barra: Luz, na edição da foto"),
                ("O que o preset muda", "Embaixo dos presets. Desligue Moldura, por exemplo, para manter a sua. Voltar como estava desfaz o último preset inteiro"),
                ("Pose e animação", "47 poses e 9 animações do Forge, em 7 estantes, as do seu avatar e os clipes do seu projeto (Apontar…). Pausar, ‹ › e Momento escolhem o instante"),
                ("Variar pose", "Em Pose. A mesma pose de outro jeito: peso, tronco, cabeça, braços, mãos, pernas e olhar. Cada clique faz outra. Em dupla e trio mudam todas. Sem variação volta à pose original"),
                ("Variar ângulo", "O Forge testa 30 lugares para a câmera, olhando a pose, e fica com um que mostra o rosto e não corta mãos nem orelhas. Se uma variação de pose não couber na foto, a câmera se ajusta sozinha"),
                ("Quanto variar e Guardar", "A barra vai de detalhes a mudanças grandes. Guardar segura Corpo, Cabeça, Braços, Pernas, Olhar ou Ângulo: o que está aceso não muda na próxima. Desfazer, embaixo da foto, volta a anterior"),
                ("Espelhar a pose", "Aba Pose. O que o braço direito fazia passa para o esquerdo"),
                ("Poses de dupla e trio", "Aba Elenco. Dupla, Trio, Românticas e Ação: 27 poses em que as cópias se encaixam, e as que faltarem são criadas"),
                ("Selo na mão", "Em Pose, aba Selo. O selo vira objeto: Placa, Carta, Bolha ou Letreiro. Segurar, erguer, mostrar, apontar, apoiar, encostar, equilibrar no dedo ou jogar para o alto. Também no menu R > Laboratório > Estúdio > Posicionar > Poses > Com selo"),
                ("Mão que encaixa", "O Forge mede a pele da mão do seu avatar e põe os quatro dedos atrás do selo e o polegar na frente ou logo abaixo, onde ele couber. Mudar o tamanho ajeita os braços de novo"),
                ("Selo em dupla e trio", "Passar o selo, segurar juntas, costas com costas, apoiar no ombro, olhos nos olhos e três de trio. Na aba Olhar, Outra cópia faz uma olhar para a outra"),
                ("Desenho do selo", "O nome do avatar ou um dos 14 selos, em 8 cores. Texto livre: aba Laboratório > Posicionar > Selo na mão, na janela do Forge"),
                ("Ângulos prontos", "Em Câmera. 10 ângulos: de baixo, de cima, inclinado, lente aberta, por cima do ombro e outros. O ajuste fino é a outra aba"),
                ("Rosto, Mãos e Olhar", "Separados da pose: expressões de Face Tracking, gestos do avatar, formas do rosto uma a uma, 11 formas de mão e para onde ela olha"),
                ("Salvar foto", "Embaixo da foto ao vivo. Foto 4:3 em Assets/GodArtz/Fotos, ou na pasta que você escolher. No SDK, ao enviar, escolha esse arquivo como thumbnail"),
                ("Thumbnail", "Em Ícones, aba Thumbnail. Comece por um modelo: são 8 estilos, e cada um abre 5 tipos. O nome e os selos vêm do seu avatar. Aba Laboratório > Thumbnail tem o mesmo, com seletor de cor"),
                ("Mexer nas peças", "Arraste na própria foto. A bolinha do canto aumenta, a de cima gira e a roda também aumenta. Em Camadas: cor, contorno, sombra, frente e trás"),
                ("Textos", "Aba Texto: + Texto livre e escreva com o teclado. Enter termina. São 34 letras em 6 estilos, cada uma mostrada com ela mesma: 9 do Windows e 25 que vêm com o Forge, livres (licença OFL, na pasta Fontes)"),
                ("Selos", "O Forge lê o avatar e diz o que achou. Clique para pôr ou tirar qualquer um, mesmo o que ele não achou. O texto do selo também pode ser trocado"),
                ("Linhas de área segura", "Verde: deixe o texto dentro. Amarelo: o que aparece onde a imagem é mostrada quadrada. Não saem na foto"),
                ("Meus modelos", "Guardar como modelo serve para o próximo avatar: o nome e os selos ficam, e você troca o que quiser. Na foto, desligado, a foto sai limpa"),
                ("Câmera na mão", "Menu R > Estúdio > Foto sua: enquadra e fotografa você, e não a cópia"),
                ("Céus", "Iluminam o mapa ou o Estúdio. Ficam no painel do Estúdio, ao lado das esferas do Exterior e na aba Laboratório"),
                ("Os seus céus", "Aba Laboratório > Céus > Adicionar arquivo: .hdr, .exr, .png ou .jpg em panorama")
            });
            if (!embedded) help.Add(ForgeTheme.Button("Adicionar à cena", ForgePlayLauncher.AddToScene));
            _running = new VisualElement();
            _running.AddToClassList("forge-columns");
            page.Add(_running);
            page.Add(help);

            var side = new VisualElement();
            side.AddToClassList("forge-side");
            _running.Add(side);
            var card = ForgeTheme.Card(null);
            side.Add(card);
            VisualElement menu = card;
            if (embedded) {
                // No Inspector as mãos ficam sempre à vista, acima do menu, e o menu se recolhe.
                card.Add(_gestures = new GesturesTab(() => ShowTab(0)));
                var fold = new Foldout { text = Tx.T("Menu do avatar"), value = SessionState.GetBool(MenuKey, true) };
                fold.AddToClassList("forge-fold");
                fold.RegisterValueChangedCallback(e => { if (e.target == fold) SessionState.SetBool(MenuKey, e.newValue); });
                card.Add(menu = fold);
            } else card.Add(ForgeTheme.Text("Menu do avatar", "forge-card-title"));
            _radial = new RadialView();
            _radial.AddToClassList("forge-radial");
            _radial.Pinned += Pin;
            menu.Add(_radial);
            var hands = Row(menu);
            hands.AddToClassList("forge-wrap");
            for (var i = 0; i < 2; i++) {
                var left = i == 0;
                var d = _hands[i] = Tx.Drop(new DropdownField(Tx.T(left ? "Mão E" : "Mão D"), new List<string>(BodyStates.GestureNames), 0) { tooltip = Tx.T(left ? "Gesto da mão esquerda" : "Gesto da mão direita") });
                d.AddToClassList("forge-quick");
                d.RegisterValueChangedCallback(_ => { if (d.index >= 0) PlaySession.Current?.Body.SetGesture(left, d.index); });
                hands.Add(d);
            }
            if (embedded) hands.style.display = DisplayStyle.None;
            var under = Row(menu);
            under.AddToClassList("forge-wrap");
            under.Add(_back = ForgeTheme.Button("‹ Voltar", () => PlaySession.Current?.Menu.Back()));
            var reset = ForgeTheme.Button("Padrão", ForgePlayLauncher.ResetToDefault);
            reset.tooltip = Tx.T("Volta o avatar ao estado inicial, sem sair do Play");
            under.Add(reset);
            var detach = ForgeTheme.Button("Destacar", ForgeRadialWindow.Open);
            detach.tooltip = Tx.T("Abre só o menu radial numa janela separada");
            under.Add(detach);
            menu.Add(_menuHint = ForgeTheme.Text("", "forge-hint"));
            menu.Add(_favorites = new VisualElement());
            _favorites.AddToClassList("forge-wrap");

            var main = ForgeTheme.Card(null);
            main.AddToClassList("forge-main");
            _running.Add(main);
            var bar = new VisualElement();
            bar.AddToClassList("forge-wrap");
            bar.AddToClassList("forge-tabs");
            main.Add(bar);
            VisualElement Group(string title) {
                var g = new VisualElement();
                g.AddToClassList("forge-group");
                g.Add(ForgeTheme.Text(title, "forge-group-title"));
                bar.Add(g);
                var row = new VisualElement();
                row.AddToClassList("forge-group-row");
                g.Add(row);
                return row;
            }
            var group = Group(embedded ? "No avatar" : "Mexer no avatar");
            if (!embedded) AddTab(group, main, "Gestos", Glyph.Hand, new GesturesTab(() => ShowTab(1)));
            AddTab(group, main, "Animações", Glyph.Clip, new ClipsTab());
            AddTab(group, main, "Corpo", Glyph.Person, new BodyTab());
            AddTab(group, main, "Pose", Glyph.Bone, new PoseTab());
            AddTab(group, main, "Física", Glyph.Sway, new SwayTab());
            AddTab(group, main, "Rosto", Glyph.Face, new FaceTab());
            AddTab(group, main, "Contatos", Glyph.Wave, new ContactsTab());
            group = Group("Lugar e som");
            AddTab(group, main, "Laboratório", Glyph.Sun, new LabTab());
            AddTab(group, main, "Mídia", Glyph.Video, new MediaTab());
            AddTab(group, main, "Outros", Glyph.Ghost, new OthersTab());
            group = Group("Conferir");
            AddTab(group, main, "Parâmetros", Glyph.Options, new ParamsTab());
            AddTab(group, main, "Detalhes", Glyph.Info, new DetailsTab());
            AddTab(group, main, "Upload", Glyph.Up, new UploadTab());
            ShowTab(Mathf.Clamp(SessionState.GetInt(TabKey, 0), 0, _tabs.Count - 1));

            RegisterCallback<AttachToPanelEvent>(_ => {
                PlaySession.StateChanged += Refresh;
                EditorApplication.hierarchyChanged += RefreshAvatars;
                EditorApplication.playModeStateChanged += OnPlayMode;
                ForgePlayMemory.FavoritesChanged += RefreshFavorites;
                if (embedded && (_outer = GetFirstAncestorOfType<ScrollView>()) != null) _outer.verticalScroller.valueChanged += Follow;
                Refresh();
            });
            RegisterCallback<DetachFromPanelEvent>(_ => {
                PlaySession.StateChanged -= Refresh;
                EditorApplication.hierarchyChanged -= RefreshAvatars;
                EditorApplication.playModeStateChanged -= OnPlayMode;
                ForgePlayMemory.FavoritesChanged -= RefreshFavorites;
                if (_outer != null) _outer.verticalScroller.valueChanged -= Follow;
                _outer = null;
            });
            schedule.Execute(Tick).Every(100);
        }

        /// <summary>Parar, estado e modo continuam à vista com o Inspector rolado.</summary>
        private void Follow(float _) {
            var hidden = _outer.contentViewport.worldBound.yMin - worldBound.yMin;
            _top.style.translate = new Translate(0f, Mathf.Clamp(hidden, 0f, Mathf.Max(0f, layout.height - _top.layout.height)));
        }

        private static VisualElement Row(VisualElement parent) {
            var r = new VisualElement();
            r.AddToClassList("forge-row");
            parent.Add(r);
            return r;
        }

        private static void Tips(VisualElement help, string title, (string name, string text)[] tips) {
            help.Add(ForgeTheme.Text(title, "forge-section"));
            var all = new VisualElement();
            all.AddToClassList("forge-wrap");
            foreach (var (name, text) in tips) {
                var tip = new VisualElement();
                tip.AddToClassList("forge-tip");
                tip.Add(ForgeTheme.Text(name, "forge-key"));
                tip.Add(ForgeTheme.Text(text, "forge-grow", "forge-hint"));
                all.Add(tip);
            }
            help.Add(all);
        }

        private void AddTab(VisualElement bar, VisualElement main, string name, Glyph icon, ForgePlayTab view) {
            var index = _tabs.Count;
            var b = ForgeTheme.Button("", () => ShowTab(index));
            b.AddToClassList("forge-tab");
            var art = new MenuGlyph(icon) { pickingMode = PickingMode.Ignore };
            art.AddToClassList("forge-tab-icon");
            b.Add(art);
            var said = ForgeTheme.Text(name, "forge-tab-name");
            said.pickingMode = PickingMode.Ignore;
            b.Add(said);
            view.AddToClassList("forge-view");
            bar.Add(b);
            main.Add(view);
            _tabs.Add((view, b));
        }

        private void ShowTab(int index) {
            SessionState.SetInt(TabKey, index);
            for (var i = 0; i < _tabs.Count; i++) {
                _tabs[i].view.style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;
                _tabs[i].button.EnableInClassList("forge-tab--on", i == index);
                _tabs[i].button.Q<MenuGlyph>().Tint = i == index ? new Color(0.09f, 0.09f, 0.1f) : Color.white;
            }
            Tick();
        }

        private void OnPlayMode(PlayModeStateChange _) => Refresh();

        private VRCAvatarDescriptor Target => _chosen != null ? _chosen : _avatars.FirstOrDefault();

        private void Choose(int index) {
            if (index < 0) return;
            if (_player != null) index--; // a primeira linha é "Automático"
            _chosen = index >= 0 && index < _avatars.Length ? _avatars[index] : null;
            if (_player != null && !EditorApplication.isPlaying) {
                Undo.RecordObject(_player, "Escolher avatar");
                _player.avatar = _chosen;
                EditorUtility.SetDirty(_player);
            }
            if (PlaySession.Current != null && Target != null && Target != PlaySession.Current.Avatar) ForgePlayLauncher.Start(Target, PlaySession.Current.Walk != null);
            Refresh();
        }

        private void OnMain() {
            if (PlaySession.Current != null) ForgePlayLauncher.Stop();
            else ForgePlayLauncher.Start(Target, _start.value);
            Refresh();
        }

        private void Pin(Control c) {
            var s = PlaySession.Current;
            if (s == null) return;
            _note = ForgePlayMemory.ToggleFavorite(s.Avatar, c) ? null : "Submenu não pode ser fixado, só os itens dentro dele.";
            RefreshFavorites();
        }

        private void RefreshFavorites() {
            _favorites.Clear();
            var s = PlaySession.Current;
            if (s == null) return;
            var items = ForgePlayMemory.FavoritesOf(s.Avatar);
            _menuHint.text = Tx.T(_note ?? (s.Menu.UsingDefault ? "O avatar não tem menu próprio; Expressions mostra os emotes padrão." :
                items.Count == 0 ? "Clique direito num item para fixá-lo aqui." : "Favoritos (clique direito solta):"));
            foreach (var f in items) {
                var c = f.ToControl();
                var b = ForgeTheme.Button(f.name, () => PlaySession.Current?.Menu.Activate(c));
                b.userData = c;
                b.RegisterCallback<PointerDownEvent>(e => { if (e.button == 1) Pin(c); }, TrickleDown.TrickleDown);
                _favorites.Add(b);
            }
        }

        private void RefreshAvatars() {
            var s = PlaySession.Current;
            _avatars = ForgePlayLauncher.Avatars();
            var names = new List<string>();
            if (_player != null) names.Add(Automatic);
            // Nomes repetidos quebram a seleção do Dropdown; a barra "/" viraria submenu.
            foreach (var a in _avatars) {
                var n = a.name.Replace('/', '∕');
                var unique = n;
                for (var k = 2; names.Contains(unique); k++) unique = $"{n} ({k})";
                names.Add(unique);
            }
            _avatar.choices = names;
            var shown = s != null ? s.Avatar : _player != null ? _chosen : Target;
            var at = Array.IndexOf(_avatars, shown) + (_player != null ? 1 : 0);
            _avatar.SetValueWithoutNotify(at >= 0 && at < names.Count ? names[at] : "Nenhum avatar na cena");

            var why = s != null ? null : PlaySession.WhyNot(Target) ?? ForgePlayLauncher.LastError;
            _status.text = Tx.T(why ?? (s == null ? "Pronto para testar." : s.Walk != null ? "Modo Andar, na aba Game. Esc mostra as teclas." : "Modo Gestos. As mudanças somem ao parar."));
            _title.text = Tx.T("FORGE PLAY / " + (s != null && s.Avatar != null ? s.Avatar.name : Target != null ? Target.name : "sem avatar"));
            _state.text = Tx.T(s != null ? _player != null ? "Em teste" : "TESTE · apenas no Forge" : why == null ? "Pronto" : "Parado");
            _state.EnableInClassList("forge-state--on", s != null);
            _status.EnableInClassList("forge-warning", why != null);
            _main.SetEnabled(s != null || PlaySession.WhyNot(Target) == null);
        }

        private void Refresh() {
            var s = PlaySession.Current;
            RefreshAvatars();
            _main.text = Tx.T(s != null ? "Parar" : "Testar");
            _walk.style.display = _still.style.display = s != null ? DisplayStyle.Flex : DisplayStyle.None;
            _respawn.style.display = s?.Walk != null ? DisplayStyle.Flex : DisplayStyle.None;
            _walk.EnableInClassList("forge-on", s?.Walk != null);
            _still.EnableInClassList("forge-on", s != null && s.Walk == null);
            _photo.style.display = _media.style.display = _before.style.display = s == null ? DisplayStyle.Flex : DisplayStyle.None;
            _running.style.display = s != null ? DisplayStyle.Flex : DisplayStyle.None;
            _radial.Bind(s?.Menu);
            _note = null;
            RefreshFavorites();
            _gestures?.Bind(s);
            foreach (var t in _tabs) t.view.Bind(s);
            Strip(s);
        }

        private void Strip(PlaySession s) {
            var only = s?.OnlyHere;
            _testRow.style.display = only != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (only != null) _test.text = Tx.T("TESTE · Apenas no Forge\n" + only);
        }

        private void Tick() {
            var s = PlaySession.Current;
            if (s == null || !s.Rig.IsValid) return;
            Strip(s);
            for (var i = 0; i < 2; i++) {
                _hands[i].SetValueWithoutNotify(BodyStates.GestureNames[Mathf.Clamp(s.Body.Gesture(i == 0), 0, BodyStates.GestureNames.Length - 1)]);
                _hands[i].SetEnabled(!s.Body.IsLocked(i == 0));
            }
            _back.SetEnabled(!s.Menu.AtRoot);
            foreach (var b in _favorites.Children())
                b.EnableInClassList("forge-on", b.userData is Control c && s.Menu.IsOn(c));
            _gestures?.Tick(s);
            foreach (var t in _tabs) if (t.view.style.display == DisplayStyle.Flex) t.view.Tick(s);
        }
    }

    /// <summary>Uma aba do painel.</summary>
    internal abstract class ForgePlayTab : VisualElement {
        protected ForgePlayTab() { style.flexGrow = 1; }
        public virtual void Bind(PlaySession s) { }
        public abstract void Tick(PlaySession s);

        protected static VisualElement Wrap(VisualElement parent, string title) {
            if (title != null) parent.Add(ForgeTheme.Text(title, "forge-section"));
            var w = new VisualElement();
            w.AddToClassList("forge-wrap");
            parent.Add(w);
            return w;
        }
    }
}
