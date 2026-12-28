# Mudanças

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
