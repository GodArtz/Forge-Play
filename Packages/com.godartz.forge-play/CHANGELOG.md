# Mudanças

## 0.36.1

- Corrige o erro CS0103 (`MouseGrip`) que impedia o Forge Play de compilar no Linux e no macOS. Lá ele ainda não foi testado num computador de verdade, e o player de sites continua só no Windows.
- Em inglês, o Analisar e corrigir mostrava "E arm" e "D arm": agora é "L arm" e "R arm".
- As dicas de Luz e Filtros do Modo foto não misturam mais os dois idiomas.

## 0.36.0

O personagem sai da moldura, os textos seguem a pose e a física do avatar aparece no teste.

- Física no teste: Shift + B marca no corpo tudo o que tem PhysBone. Clique para escolher, arraste para puxar e use o botão direito para fixar. Também na aba Scene.
- Testes da física: puxar e soltar, com graus e tempo; empurrar; vento; e "Testar todas", que lista o que não se mexe e o motivo mais provável.
- Corpo na frente dos textos e molduras: escolha o corpo inteiro ou só mãos, cabeça, pernas ou cauda.
- 12 fotos prontas "3D interativo": o personagem sai da borda, segura a moldura, passa a mão sobre o nome.
- Textos e selos desviam do rosto e das mãos quando a pose muda. O que você arrastou ou travou não anda.
- "Me surpreenda" sorteia uma foto pronta e mantém o que você travou.
- Filtros que somam: 15 texturas, 8 desfoques e 5 cores, na foto toda, só no fundo ou só no personagem.
- 37 adesivos que se prendem ao rosto, como blush, lágrimas e orelhas. As suas imagens também entram na foto e podem ser presas.
- Piscar: clicar de novo desliga. No Estúdio, vale para todas as cópias.
- A cópia do Estúdio pisa em cima da plataforma, sem afundar os pés.
- Fotos guardadas na 0.35.0 abrem iguais.

## 0.35.0

O Modo foto tem janela nova e o Forge fala inglês e português.

English is now the default language. Os botões EN e PT, no alto das janelas, trocam na hora.

- Janela nova do Modo foto: ferramentas à esquerda, a foto no meio, opções e camadas à direita. Cada camada pode ser escondida, travada ou levada para a frente.
- Cada opção mostra um quadro com o seu avatar. Pare o mouse nele para ver na foto grande antes de escolher.
- "Analisar e corrigir" deixa a pose natural: solta braços e pernas retos, acerta o peso do corpo e tira o que atravessa. Tem força e antes e depois.
- Letreiro nítido com o fundo desfocado, e mãos que seguram de um jeito natural.
- Câmera livre como na Scene do Unity: segure o botão direito e ande com WASD.
- O osso escolhido mantém à vista o controle de mover e girar. "Só a foto", tecla H, esconde os controles.
- Luzes na foto: arraste cada uma, com cor própria.
- 40 modelos prontos de texto e moldura, 5 para cada estilo, e 25 letras novas e livres (licença OFL).
- Contorno em volta do personagem, fundos simples e a foto nas cores do seu avatar.
- Atalhos numa lista na própria janela, tecla F1.
- Botões de voltar e limpar só acendem quando há o que voltar. As linhas guia dizem o que são e têm botão para esconder.
- Avatar não humanoide: as poses ficam apagadas, com o motivo escrito. O resto funciona.

## 0.34.0

O Modo foto sem Play ficou dinâmico: pose, clones, roupas e textos direto na foto.

- 3D e 2D separados: um botão mostra se você mexe no personagem e na câmera, ou nos textos e imagens.
- Pose direto na foto: arraste mãos, pés, cabeça e dedos, gire e espelhe. Há poses prontas que se ajustam ao tamanho de cada avatar, e você guarda as suas.
- Botões de ajuda, como olhar para a câmera e virar o corpo para ela.
- Corpo sólido: a mão para na pele em vez de atravessar. "Analisar e corrigir" procura partes atravessadas e arruma. Vale também no modo andar.
- Clones do avatar na mesma foto, cada um com lugar, pose, rosto e roupa.
- Roupas: clique na peça para mover ou esconder, veja a lista com imagem e use os botões do menu do avatar, inclusive os do VRCFury e do Modular Avatar.
- Várias peças 2D de uma vez: Shift, Ctrl ou uma caixa de seleção. Mude o tamanho de todas por igual, alinhe e espalhe.
- Todo texto se edita: mais de uma linha, e cor, letra e tamanho próprios para uma palavra ou só algumas letras.
- Botão de respawn no painel, na janela e no menu.
- Unity 2022: textos, selos e molduras agora aparecem no Modo foto sem Play. Antes, só no Unity 6.

## 0.33.0

Visual novo em tudo, mapa mais claro e um andar mais fiel.

- Cores com um sentido só: branco é o que está escolhido, vermelho é a ação principal da tela. O que liga e desliga virou uma chave.
- Janela e Inspector: abas em três grupos. No Inspector, os gestos das duas mãos ficam acima do menu do avatar.
- Estúdio: blocos de ajuste, poses com desenho e as ações menos usadas guardadas nos três pontos.
- Mapa: planta em escala que mostra onde você está, caminhos numerados no chão e áreas mais afastadas.
- Lista de teclas (Esc) em grupos e com fundo sólido.
- Andar usa os mesmos números do ClientSim, o simulador de mundos do VRChat: agachado e deitado mais lentos, parada na hora, impulso mantido no pulo e limites do olhar.
- Menu radial: um sinal ao lado do ícone mostra o que abre outra página, e o controle giratório abre pequeno, em cima do item.
- Ao andar e parar, a câmera em primeira pessoa não pula mais.
- O Unity 6 não cai mais ao fechar depois de um teste em projetos com o AudioLink instalado. O Forge Play deixava uma cópia da textura dele na memória.

## 0.32.0

Agora funciona no Unity 2022 e no Unity 6.

- O mesmo arquivo serve para os dois: ele se adapta ao Unity do projeto.
- No Unity 2022, precisa do SDK de avatares 3.10.6 ou mais novo. No Unity 6, 3.11.0-beta.3 ou mais novo.
- Com um SDK mais antigo, o Forge Play fica desligado e avisa o que atualizar, sem dar erro no projeto.
- O piso não aparece mais ciano na primeira vez que um clima ou luz é usado. Paredes e avatar ainda podem piscar ciano enquanto o Unity prepara os shaders; some sozinho.

## 0.31.1

Primeira versão no GitHub.

- Funciona instalado pelo VCC (pasta Packages) ou pelo .unitypackage (pasta Assets).
- Anúncios do YouTube tocam como no site. Quando dá para pular, aparece o botão Pular anúncio.
