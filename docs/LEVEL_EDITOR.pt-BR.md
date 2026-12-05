# Editor de fases: design

🇺🇸 [Read in English](LEVEL_EDITOR.md)

Situação: **design aprovado pelo dono do projeto em 05/12/2026; fases 1 a 3 implementadas, fase 4 planejada.**

O King's Valley I ganha um editor de fases moderno, que edita pirâmides num formato portátil definido pelo
projeto e testa a fase no laboratório de gameplay medido que já existe. Ele nunca grava no cartucho, na
imagem de disco nem no cache de extração, e o repositório não contém dados de fases: toda sala parte do
conteúdo extraído do cartucho do próprio jogador, ou de uma sala vazia.

Este **não** é o modo Edit nativo do disco de 1988. Aquele editor e o formato dele são outra pesquisa;
compatibilidade com ele precisa de evidência própria.

## O que o editor do King's Valley II ensina

O remake do KV2 (`KingsValley2-OpenSource`) tem um editor funcional: uma cena Nez com uma área de trabalho
Gum montada em código. Ele foi estudado como referência de design. **Nenhum código é copiado**: os dois
projetos são MIT e do mesmo autor, mas o `AGENTS.md` exige auditoria de procedência antes de importar
código, e os tipos do KV2 estão presos aos dados da sequência (`TerrainKind`, sarcófagos, pedras da alma,
grade de 8×8 salas).

| Manter (comprovado no KV2) | Melhorar (fraco no KV2) |
| --- | --- |
| Envelope JSON versionado (`format`, `version`), limites de tamanho e profundidade | O KV2 embrulha o JSON bruto do extrator e relê um modelo da ROM a cada gravação, então metadados vazam da última fase carregada. O KV1 usa um documento tipado e autossuficiente. |
| Gravação atômica (arquivo temporário + mover), recusa de gravar nos dados do jogo | O KV2 mantém tudo numa cena de 2.427 linhas, com ~1.200 linhas de editor legado morto. O KV1 separa uma biblioteca central sem interface de uma camada fina no desktop. |
| Um traço = um passo de desfazer, histórico limitado | As ferramentas do KV2 são índices inteiros em `switch`. O KV1 tem tipos explícitos de ferramenta e comando, com testes unitários. |
| Testar e voltar com o estado do editor intacto | O KV2 volta por estáticos verificados em seis pontos do `GameScene`. O KV1 tem um único dono do teste e um único ponto de saída. |
| Zoom inteiro, tela com pixel exato, atalhos de teclado | A validação do KV2 é só estrutural. O KV1 também valida jogabilidade: porta de entrada, gemas, escadas que chegam ao chão, destinos de portas, objetos sobrepostos. |
| Autosave de recuperação, aviso de alterações não salvas | O KV2 não move nem edita um objeto depois de colocado. O KV1 seleciona, move e troca a variante dos objetos. |
| — | O comportamento das ferramentas do KV2 não tem teste unitário. O KV1 testa cada ferramenta com bytes sintéticos. |

## Peças compartilhadas

- **`Wagenheimer.MsxGraphics`** (submódulo): decodificação SCREEN 2 para a tela, sem alteração.
- **Montagem e renderização das salas** (`NativeRoomAssembler`, `NativeRoomRenderer`): o editor desenha
  exatamente o que o jogo desenha, com a mesma tabela de tiles e os mesmos bancos de padrões.
- **Laboratório de gameplay** (`RoomViewerSession`): o teste usa a sessão real com a fase customizada no
  lugar da original.
- **Ainda não compartilhado:** o `EditorHistory`, a câmera de mundo e os diálogos de arquivo do KV2 são bons
  candidatos a uma biblioteca comum `Wagenheimer.MsxEditor` no futuro. Isso exige a auditoria de procedência
  e uma mudança no repositório do KV2, por isso fica para a fase 4.

## Arquitetura

```
KingsValley1.Editor (net10.0, sem MonoGame)     KingsValley1.Desktop
  CustomLevel, LevelObject, LevelDoor             LevelEditorScreen  (só desenho + entrada)
  CustomLevelFormat  (leitura/gravação JSON)      RoomViewerGame     (hospeda a tela,
  LevelConverter     (NativeStage <-> fase)                           é dono do teste)
  LevelValidator
  LevelEditor        (ferramentas, seleção, histórico)
  EditHistory        (desfazer/refazer)
  CustomLevelStore   (pasta de dados do usuário)
```

A biblioteca central não depende de gráficos, então toda ferramenta, comando, conversão e regra de
validação é testada com fases sintéticas. A tela do desktop traduz mouse e teclas em chamadas ao
`LevelEditor` e desenha o resultado.

## Modelo de dados

Uma pirâmide do KV1 tem de 1 a 3 salas de 32×22 células (8×8 pixels). Ela contém:

- **terreno**: um ID de tile por célula (o cartucho só usa vazio `00` e tijolo `12`; o disco usa mais);
- **até quatro portas** (saídas): posição, pirâmide de destino, direção;
- **objetos**: múmia, gema, faca, picareta, escada; o disco acrescenta porta giratória e parede-armadilha.

Cada objeto tem tipo, sala, posição de célula e um **byte de variante** que preserva o significado nativo
sem perdas: cor da gema (nibble alto), tipo de múmia (0–4), direção da escada (bit 0 = direita), altura e
orientação da porta giratória. O editor mostra o significado decodificado; o arquivo guarda o byte.

## Formato de arquivo: `.kv1level`

JSON UTF-8, no máximo 1 MiB, profundidade no máximo 16, gravado de forma atômica.

```json
{
  "format": "kingsvalley1.level",
  "version": 1,
  "name": "Minha primeira pirâmide",
  "author": "",
  "edition": "cartridge",
  "sourceSha1": "<sha1 do cartucho cujos gráficos são usados>",
  "templatePyramid": 1,
  "derivedFrom": "cartridge pyramid 01",
  "rooms": 2,
  "terrain": ["0000121212...", "..."],
  "doors": [ { "slot": 0, "room": 0, "x": 32, "y": 152, "destination": 2, "direction": 1 } ],
  "objects": [ { "kind": "gem", "room": 0, "x": 64, "y": 96, "variant": 80 } ]
}
```

- `edition` é `cartridge` (1985, 15 pirâmides) ou `disk` (disco expandido de 1988).
- `terrain` tem 22 linhas; cada linha tem `rooms × 32` células, com dois dígitos hexadecimais por célula.
- `edition` + `sourceSha1` dizem quais gráficos extraídos desenham a fase. `templatePyramid` escolhe os
  gráficos de sala (bancos de padrões e cores) daquela pirâmide. São referências à extração do próprio
  jogador, nunca conteúdo embutido.
- Posições são pixels dentro da sala, como o jogo as guarda.
- Campos desconhecidos são rejeitados, para um erro de digitação nunca sumir em silêncio.

**Compartilhamento.** Uma fase copiada de uma pirâmide original contém o layout daquela pirâmide, que é
design da Konami. O editor marca esses arquivos com `"derivedFrom"` e a documentação pede que só se
compartilhem designs próprios. Uma **fase em branco** começa com uma sala vazia e parede na borda.

Os arquivos ficam em `%LOCALAPPDATA%/KingsValley1/Levels/` (ou `--cache-root`), separados dos saves e do
cache de extração.

## Validação

| Gravidade | Regra |
| --- | --- |
| Erro | Nenhuma porta, então o jogador não tem por onde entrar |
| Erro | Uma escada não chega ao chão, ou um objeto sai do mapa (a mesma verificação do montador do jogo) |
| Erro | O destino de uma porta está fora do número de pirâmides da edição |
| Erro | O terreno usa um ID de tile que a tabela da edição não sabe desenhar |
| Aviso | Nenhuma gema: a saída abre na hora |
| Aviso | Dois objetos na mesma célula |
| Aviso | Mais múmias do que qualquer pirâmide original usa |

Erros bloqueiam o teste; avisos não. Gravar é sempre permitido, para nunca perder trabalho inacabado. Cada
problema traz sala e célula, e o editor pula até ele.

## Plano por fases

1. **Fase 1 — editor básico (pronta).** Abrir qualquer pirâmide da edição ativa como fase nova,
   pintar e apagar terreno, colocar, selecionar, mover, excluir e alterar objetos, desfazer/refazer,
   gravar/abrir `.kv1level`, painel de validação, testar no laboratório de gameplay e voltar com o
   documento intacto. Entrada: `--editor` e **LEVEL EDITOR** no menu inicial.
2. **Fase 2 — fluxo de trabalho (pronta).** Navegador de fases com miniaturas, modelo de fase em branco, autosave de
   recuperação, aviso de alterações não salvas, seleção retangular com copiar/colar, balde de tinta, edição
   de portas (destino, direção), adicionar ou remover salas, minimapa.
3. **Fase 3 — campanha e jogo (pronta).** Campanhas customizadas (lista ordenada de fases ligadas por portas), jogar
   fases customizadas pelo menu principal, dicas de alcance (dá para chegar a toda gema andando, subindo
   escadas e pulando), paridade de mouse e controle.
4. **Fase 4 — biblioteca de editor compartilhada.** Depois de uma auditoria de procedência, levar as peças
   comuns (histórico, câmera de mundo, diálogos de arquivo, envelope de documento) para um pacote
   `Wagenheimer.MsxEditor` usado pelo KV1 e pelo KV2. Pesquisar o formato do editor nativo do disco de 1988
   como caminho de importação separado.

## Usando o editor

Abra com **LEVEL EDITOR** no menu principal (depois da logo da Konami e da tela título), no menu do **ESC**
durante o jogo, ou com `--editor`. Ele começa no navegador de fases, então abrir uma fase gravada ou uma das
pirâmides do jogo é a primeira escolha; ali, **ESC** edita uma cópia da pirâmide 01. Se a última sessão deixou
trabalho não salvo, o editor reabre esse trabalho.

A tela é uma área de trabalho organizada como a do editor do King's Valley II, num quadro de 480 × 300
ampliado para a janela:

- **Barra de ferramentas:** NEW, OPEN, SAVE, FROM GAME (o navegador já nas pirâmides do jogo), CAMPAIGN, UNDO
  e REDO à esquerda; CHECK (próximo problema) e TEST à direita. Embaixo, o nome da fase com *UNSAVED CHANGES*
  ou *SAVED*, e KEYS e BACK.
- **Caixa de ferramentas (esquerda):** TERRAIN ou OBJECTS, a paleta de tiles em tamanho dobrado ou a lista de
  objetos, e o modo: SELECT, BRUSH (PLACE para objetos), FILL e ERASE.
- **Sala (centro):** a sala em tamanho nativo com GRID e MAP, e os problemas da fase abaixo dela.
- **Inspetor (direita):** o objeto ou a porta selecionada com PREV/NEXT (variante ou destino), DIR e DELETE, ou
  as contagens da fase; ROOMS com uma imagem clicável de cada sala, ADD e REMOVE; CLIPBOARD com COPY e PASTE;
  CHECK com NEXT PROBLEM e REACH HINTS.
- **Linha de status:** a última mensagem e a sala atual.

Todo comando é um botão; as teclas abaixo continuam como atalhos.

| Teclas | Ação |
| --- | --- |
| **1–5** | Pintar, apagar, colocar, selecionar, balde de tinta |
| Botão esquerdo / direito | Usar a ferramenta / apagar |
| **Tab**, roda | Próximo tile ou tipo de objeto |
| **,** **.** | Trocar a variante do objeto selecionado ou o destino da porta selecionada |
| **D**, **Shift+D** | Trocar a direção da porta selecionada |
| **Del** | Excluir a seleção ou limpar a área selecionada |
| **Ctrl+C / Ctrl+V** | Copiar a área (ou o objeto) selecionada / colar no ponto do mouse |
| **Q E**, setas | Sala anterior / próxima; ou clique numa sala em **ROOMS** |
| **Ctrl+Ins / Ctrl+Del** | Adicionar sala depois desta / remover esta sala (também **Ctrl++ / Ctrl+-**, ou **ADD** / **REMOVE**) |
| **PgUp PgDn** | Começar uma fase nova a partir de outra pirâmide original |
| **Ctrl+Z / Ctrl+Y** | Desfazer / refazer |
| **Ctrl+S** | Gravar |
| **Ctrl+O** | Navegador de fases: miniaturas, abrir, excluir (**Del** e depois **Y**), fase em branco; **V** alterna entre lista e cartões |
| **Ctrl+N** | Fase em branco: uma sala murada com porta de entrada |
| **N**, **G** | Ir ao próximo problema, ligar/desligar a grade |
| **H** | Dicas de alcance: lista gemas que andar, pular e escadas talvez não alcancem |
| **M** | Mapa da fase: todas as salas lado a lado; **PgUp/PgDn** passam pelas pirâmides do próprio jogo e **Enter** abre uma como cópia |
| **Ctrl+K** | Painel de campanha |
| **Esc** | Limpa a seleção; depois volta ao menu principal (nunca fecha o jogo) |
| **F5** | Testar; **Esc** ou **F5** volta, e terminar a pirâmide ou um Game Over também voltam |

Com controle (gamepad), o analógico ou o direcional move um cursor de célula, **A** usa a ferramenta, **B**
apaga, **X** troca a ferramenta, **LB/RB** trocam tile ou objeto, **LT/RT** trocam de sala, **Y** desfaz,
**START** testa e **BACK** abre as fases. Nos diálogos, cima/baixo movem, **A** confirma e **B** cancela; no
aviso de não salvo, **X** descarta. Jogando, o analógico ou o direcional move e **A** pula, como as setas e o
espaço.

### Campanhas

Uma campanha é a sua versão das quinze pirâmides do jogo: fases gravadas jogadas uma depois da outra, como um jogo
só. O cabeçalho do navegador e o painel de campanha dizem isso na tela. É uma lista ordenada de fases gravadas (`.kv1campaign` na mesma pasta
`Levels`). A fase N é jogada como pirâmide N, então o destino de uma porta é uma posição na campanha, e toda
porta da última fase encerra a campanha com a sequência final do jogo. Cada fase mantém os gráficos da sua
pirâmide-modelo; a linha de baixo mostra a posição na campanha como número da pirâmide.

No painel de campanha (**Ctrl+K**): **A** adiciona a fase que você está editando depois da destacada (gravando
antes), **Del** remove, **Shift+Cima/Baixo** muda a posição, **Enter** abre a fase para edição e **F5** joga a
campanha. Cada mudança é gravada na hora. O painel aponta fases que faltam, fases com erro, portas que levam
além da campanha e fases às quais nenhuma porta leva.

A campanha aponta para as fases pelo nome do arquivo, então editar uma fase muda todas as campanhas que a usam.
Para compartilhar uma campanha, mande o `.kv1campaign` junto com os arquivos `.kv1level`.

O navegador de fases (**Ctrl+O**) também lista as pirâmides do próprio jogo (**GAME PYRAMID 01** em diante);
abrir uma cria uma cópia para editar.

O navegador abre em cartões: dois cartões grandes por linha com a imagem da fase inteira, o nome e a contagem de
salas, gemas e múmias. A roda do mouse rola os cartões ou a lista, e a barra de rolagem à direita aceita clique e
arraste. As imagens são desenhadas de novo na resolução da própria janela, então continuam nítidas numa janela
grande em vez de ampliadas do layout de 480 × 300. A imagem mostra todas as salas lado a lado, desenhadas com a arte do próprio jogo (a área
de jogo, sem as linhas de pontuação) e reduzidas pela média de cada bloco de pixels, para ficar nítida. Nos
cartões, as setas andam nas duas direções. **V** (**X** no controle, ou o botão no canto) alterna para uma lista
de nomes com a fase destacada (todas as salas) à direita. Uma fase de outro cartucho ou disco, que não pode ser
desenhada com a arte desta edição, usa o esquema `LevelThumbnail`: um pixel por célula, com famílias de terreno
e objetos em cores próprias. A ideia das miniaturas vem do editor do King's Valley II (`StageThumbnail`, do mesmo
autor); nenhum código foi copiado.

**CUSTOM LEVELS** no menu inicial abre o mesmo navegador no modo de jogo: **Enter** joga a campanha destacada,
ou uma fase sozinha como jogo de uma fase, e **Esc** volta ao menu. Sair do jogo com **Esc**, terminar ou um
Game Over voltam ao navegador.

### Dicas de alcance

**H** roda a física do próprio jogo a partir de cada porta: andar, cair, pular e escadas. As gemas que ela
nunca toca ganham um aviso. Picareta, facas, múmias, paredes-armadilha e portas giratórias não são simuladas,
então uma gema atrás de uma parede que a picareta abre também aparece. As dicas somem na próxima edição;
aperte **H** de novo.

Com a ferramenta **SELECT**, arrastar um objeto ou porta move; arrastar numa célula vazia seleciona uma área.
Colar substitui o que estiver embaixo da área colada, como pintar, e vale um passo de desfazer.

Tudo o que jogaria fora trabalho não salvo (abrir outra fase, fase nova, sair) pergunta antes: **S** grava,
**D** descarta, **Esc** cancela. Enquanto o documento tem alterações não salvas, o editor grava uma cópia de
recuperação em `Levels/Recovery` na pasta de dados do usuário a cada quinze segundos e ao fechar a janela. Na
próxima vez que o editor abre, ele reabre esse trabalho. Gravar ou descartar apaga a cópia.

Uma fase tem até duas salas no cartucho e três no disco, porque o cartucho guarda o número da sala em um bit.
Salas além das que a pirâmide-modelo tem usam os gráficos da última sala dela. O teste entra pela porta de
menor slot em uso, marcada **IN** na tela.

`--editor-smoke <pasta nova>` roda uma sessão roteirizada na sua própria extração (editar, desfazer/refazer,
testar, voltar, colar área, fase em branco com duas salas, navegador, dicas de alcance, campanha e jogar a
campanha, aviso de não salvo e navegador de jogo) e grava capturas BMP e um resumo lá. As fases, campanhas e a
cópia de recuperação ficam em `user-data` dentro dessa pasta.

## Testes

Todos os testes do editor usam fases sintéticas criadas em código. Nenhuma ROM, disco ou extração é
necessária: ida e volta do formato e rejeição de arquivos malformados, conversão de e para `NativeStage`,
cada ferramenta, agrupamento de desfazer/refazer, regras de validação, gravação atômica do armazenamento, balde de tinta, copiar/colar área, adicionar e
remover salas, modelo em branco, exclusão e cópia de recuperação.
