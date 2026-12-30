# GodArtz Forge Play

Teste o seu avatar do VRChat dentro do Unity, andando com ele, antes de enviar.

[**Ver a página com tudo em movimento**](https://godartz.github.io/Forge-Play/)

## Teste o avatar em movimento

![Gestos, menu radial, troca de roupa, pulo, orelha puxada e duas roupas lado a lado](Website/img/g-teste.jpg)

Ande, use o menu do próprio avatar, puxe os PhysBones com o mouse e compare roupas lado a lado.

## O que ele ajuda a achar antes do envio

- **Roupa que entra no corpo:** o Provador testa oito poses extremas e aponta a peça.
- **Cabelo na frente da câmera:** olhe em primeira pessoa.
- **Toggle que só funciona para você:** a cópia "como os outros veem" recebe só o que é sincronizado.
- **Cor que estoura no sol:** troque o céu, o clima e a luz.
- **Parâmetro que muda sozinho:** veja quem mudou cada valor e quantos bits ele custa.

## Do estúdio vazio à thumbnail

![Seis passos: estúdio vazio, avatar, pose, luz, cenário e thumbnail pronta](Website/img/g-estudio.jpg)

Escolha a pose, a luz, o cenário e a moldura. A foto sai pronta, em até 3200 × 2400.

## Um clique, uma foto pronta

![Seis thumbnails feitas com as combinações prontas](Website/img/g-fotos.jpg)

## O mesmo avatar em qualquer céu

![O avatar no sol, na chuva neon, na neve e à noite](Website/img/g-clima.jpg)

## Dentro do teste

| | |
|---|---|
| ![Menu radial em frente ao espelho](Website/img/r-menu.jpg)<br>**Menu radial**, gestos e primeira pessoa | ![Câmera de fotos](Website/img/r-camera.jpg)<br>**Câmera** com foco, zoom, filtros e temporizador |
| ![Espelho pessoal](Website/img/r-espelho.jpg)<br>**Espelho** pessoal e facial | ![Provador com resultado](Website/img/r-provador.jpg)<br>**Provador**, com seis testes do avatar |
| ![Editor de thumbnail](Website/img/r-editor.jpg)<br>**Editor** de thumbnail com modelos | ![Cúpula das Estrelas](Website/img/r-cupula.jpg)<br>**Cúpula das Estrelas**, um quarto completo |

## Instalar

**Pelo VCC (recebe as atualizações):** abra a [página do Forge Play](https://godartz.github.io/Forge-Play/) e clique em **Adicionar ao VCC**. Depois instale no projeto do seu avatar.

**Sem o VCC:** baixe o `.unitypackage` na [última versão](../../releases/latest).

Use um jeito só. Para trocar, apague antes `Assets/GodArtz/Forge`.

## Usar

1. No Unity, abra **GodArtz > Forge Play > Abrir janela**.
2. Escolha o avatar e clique em **Testar**.
3. Ao parar, tudo volta como estava. Nada é gravado no avatar.

The window opens in English. Para português, clique em **PT**, no alto dela.

A lista completa de teclas e funções está em **Ajuda**, na própria janela.

## O que tem

- PhysBones marcados no corpo: puxe, fixe, teste com vento e veja o que não se mexe
- Menu radial, gestos, parâmetros, Face Tracking e contatos
- Primeira e terceira pessoa, espelhos e câmera de fotos
- Estúdio com visuais, poses, luzes e thumbnail
- Modo foto sem dar Play: camadas, clones, roupas, 40 modelos de texto e pose corrigida com um clique
- Personagem na frente dos textos, filtros que somam e adesivos presos no rosto
- Laboratório com céu, clima e luz
- Provador, com seis testes do avatar
- Player de vídeo por link e AudioLink

## Precisa de

| Seu Unity | SDK de avatares do VRChat |
| --- | --- |
| Unity 2022 (2022.3.22f1) | 3.10.6 ou mais novo |
| Unity 6 (6000.0) | 3.11.0-beta.3 ou mais novo |

O arquivo é o mesmo para os dois.

- Windows, com mouse e teclado. VR ainda não foi testado
- AudioLink é opcional

## Problemas e ideias

Abra uma [issue](../../issues/new/choose). Diga a versão do Forge Play, do Unity e do SDK.

## Publicar uma versão nova

1. Mude `version` em `Packages/com.godartz.forge-play/package.json`.
2. Escreva o que mudou no `CHANGELOG.md` da mesma pasta, com um título `## versão`.
3. Envie para a branch `main`. O GitHub monta os arquivos, cria a release e atualiza a página e o VCC.

## Licença

Grátis para usar. Proibido revender. Proibido republicar fora do GitHub; forks no GitHub são permitidos. Veja [LICENSE.md](LICENSE.md).

O Forge Play não é feito nem apoiado pela VRChat Inc.
