# GodArtz Forge Play

Teste o seu avatar do VRChat dentro do Unity, andando com ele, antes de enviar.

![Sala de teste do Forge Play](Website/img/entrada.jpg)

## Instalar

**Pelo VCC (recebe as atualizações):** abra a [página do Forge Play](https://godartz.github.io/Forge-Play/) e clique em **Adicionar ao VCC**. Depois instale no projeto do seu avatar.

**Sem o VCC:** baixe o `.unitypackage` na [última versão](../../releases/latest).

Use um jeito só. Para trocar, apague antes `Assets/GodArtz/Forge`.

## Usar

1. No Unity, abra **GodArtz > Forge Play > Abrir janela**.
2. Escolha o avatar e clique em **Testar**.
3. Ao parar, tudo volta como estava. Nada é gravado no avatar.

A lista completa de teclas e funções está em **Ajuda**, na própria janela.

## O que tem

- Menu radial, gestos, parâmetros, Face Tracking e contatos
- Primeira e terceira pessoa, espelhos e câmera de fotos
- Estúdio com visuais, poses, luzes e thumbnail
- Laboratório com céu, clima e luz
- Provador, com seis testes do avatar
- Player de vídeo por link e AudioLink

## Precisa de

- Unity 6 (6000.0)
- SDK de avatares do VRChat 3.11.0-beta.3 ou mais novo
- Windows, com mouse e teclado. VR ainda não foi testado
- AudioLink é opcional

## Problemas e ideias

Abra uma [issue](../../issues/new/choose). Diga a versão do Forge Play, do Unity e do SDK.

## Publicar uma versão nova

1. Mude `version` em `Packages/com.godartz.forge-play/package.json`.
2. Escreva o que mudou no `CHANGELOG.md` da mesma pasta, com um título `## versão`.
3. Envie para a branch `main`. O GitHub monta os arquivos, cria a release e atualiza a página e o VCC.

## Licença

Grátis para usar, proibido revender ou republicar. Veja [LICENSE.md](LICENSE.md).

O Forge Play não é feito nem apoiado pela VRChat Inc.
