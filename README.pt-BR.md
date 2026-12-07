# King's Valley I — reconstrução do cartucho

🇺🇸 [Read in English](README.md) (o README completo, com todas as evidências e comandos)

Uma reconstrução independente do **King's Valley** da Konami (MSX, 1985) em C#, feita medindo o cartucho
original em vez de adivinhar: a lógica do jogo é reimplementada, e os gráficos, as salas, a música e os efeitos
são extraídos de uma ROM que você fornece.

**Por que estou fazendo:** King's Valley foi um dos meus primeiros cartuchos, e foi amor à primeira vista.
Reconstruí-lo direto do cartucho é o meu jeito de agradecer. A história está no post
[King's Valley (1985): amor à primeira vista, reconstruído](https://wagenheimer.com/pt/blog/rebuilding-kings-valley-1985-from-the-cartridge),
e todos os meus projetos MSX ficam em [msx.wagenheimer.com](https://msx.wagenheimer.com/pt/).

[![CI](https://github.com/wagenheimer/kings-valley-1/actions/workflows/ci.yml/badge.svg)](https://github.com/wagenheimer/kings-valley-1/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/wagenheimer/kings-valley-1?label=release&include_prereleases)](https://github.com/wagenheimer/kings-valley-1/releases)
[![License](https://img.shields.io/github/license/wagenheimer/kings-valley-1)](LICENSE)

> **Prévia de pesquisa.** Ainda não é um remake terminado. A extração do cartucho, o visualizador de salas e a
> maior parte das regras de jogo medidas já estão implementados e conferidos com o código original; a campanha
> completa, parte da apresentação e o editor do disquete expandido ainda não. O repositório **não traz ROM,
> arte, dumps de sala, música nem efeitos**: tudo é preparado localmente a partir de um cartucho seu.

<p align="center">
  <img src="docs/media/gameplay.gif" alt="O laboratório de jogo na Pirâmide 01, com múmias animadas, joias e o placar" width="640">
</p>

**Duas edições, dois jogos diferentes.** O cartucho de 1985 tem 15 pirâmides; a coleção em disquete de 1988 tem
60 níveis e um editor próprio. Não é a mesma campanha com fases extras.

| Edição | Conteúdo | Situação atual |
| --- | --- | --- |
| **Cartucho original — Konami RC727 (1985)** | **15 pirâmides**, ROM de 16 KiB, sem editor. | Extração e visualizador de salas; a jogabilidade cobre a maior parte das regras, mas não a campanha inteira. |
| **Disquete expandido — Konami Game Collection Vol. 1 (1988)** | **60 níveis, 95 salas, editor nativo**. | Extração separada e jogabilidade gerenciada para as 60 pirâmides; o editor nativo e parte da apresentação ainda faltam. |

Os hashes exatos e as diferenças entre as edições estão no [guia de ROMs](docs/ROM_GUIDE.md).

## Imagens

<p align="center">
  <img src="docs/media/gameplay.gif" alt="Pirâmide 01 no laboratório de jogo, com múmias animadas, gemas e o placar" width="640">
</p>

*A pirâmide 01 rodando as regras medidas sobre os dados nativos das salas.*

| Título | Menu de pausa (Esc) |
| :---: | :---: |
| ![A tela de título do próprio cartucho, desenhada a partir da sua ROM](docs/media/title.png) | ![O menu de pausa com três slots de save state, a coluna GAME e a coluna ROM / APP](docs/media/pause-menu.png) |
| *O título do próprio cartucho, reproduzido dos quadros nativos. **GAME** (ou Espaço) começa o jogo como no cartucho; na edição em disquete, **EDIT** abre o editor de fases.* | *Três slots de save state com a imagem do momento, a coluna **GAME** (continuar, reiniciar a pirâmide, novo jogo, opções, ajuda) e a coluna **ROM / APP** (trocar de edição, trocar ROM ou disquete, editor de fases, fases personalizadas, sair).* |

| Ajuda: objetivo e controles | Ajuda: itens |
| :---: | :---: |
| ![Página de ajuda com o objetivo e os controles de teclado e joystick](docs/media/help-controls.png) | ![Página de ajuda com as gemas, a faca e a picareta](docs/media/help-items.png) |
| *O F1 abre uma ajuda ilustrada com os sprites do próprio jogo. A primeira página traz o objetivo e todos os controles, de teclado e de joystick.* | *As gemas, a faca e a picareta, com o que cada uma faz e as pontuações de vida extra.* |

| Ajuda: perigos e portas | Ajuda: remake, ROM e atalhos |
| :---: | :---: |
| ![Página de ajuda com as múmias, a porta de saída, as portas giratórias e as paredes-armadilha](docs/media/help-dangers.png) | ![Página de ajuda com o menu de pausa, as edições e os atalhos de desenvolvimento](docs/media/help-app.png) |
| *As cinco cores de múmia, a porta de saída e a alavanca dela, as portas giratórias e as paredes-armadilha.* | *A última página fala do próprio remake: save states, as duas edições, onde colocar as ROMs e os atalhos opcionais de desenvolvimento.* |

## Editor de fases

<p align="center">
  <img src="docs/media/editor-workspace.png" alt="O editor de fases com a lista de objetos, uma cópia de pirâmide do cartucho no meio e o inspetor à direita" width="900">
</p>

*A pirâmide 02 do cartucho aberta como cópia. À esquerda, a caixa de ferramentas com todos os objetos que a edição
aceita, cada um com a sua imagem. No meio, a sala desenhada com a arte da própria pirâmide, com as portas e as
placas delas. À direita, o inspetor (aqui escolhendo a cor da gema antes de colocar), as salas da fase, a área de
transferência e as verificações.*

O remake tem o próprio editor de fases, para as duas edições. Toda a arte vem da sua extração, então o que você
vê é o que o jogo vai desenhar, e qualquer fase pode ser jogada na hora com as regras medidas do jogo.

**Comece de qualquer lugar.** Abra uma cópia de qualquer uma das 15 pirâmides do cartucho ou das 60 do disquete,
ou uma fase em branco. As originais nunca mudam. As fases são gravadas como arquivos `.kv1level` na sua pasta de
usuário, com desfazer/refazer e uma cópia de recuperação do trabalho não salvo.

**Pinte o terreno.** A paleta mostra os tiles da própria pirâmide em tamanho dobrado. Pinte com o pincel, preencha
uma área, apague com o botão direito, e copie e cole áreas inteiras entre salas ou fases.

**Coloque objetos, e veja antes de clicar.**
- A lista de objetos mostra cada um como o jogo o desenha: múmias, gemas, facas, picaretas, portas giratórias,
  paredes-armadilha, escadas (cartucho) e portas de saída.
- O inspetor mostra o que o próximo clique vai pôr. **PREV / NEXT** (ou **,** e **.**) escolhem a **cor da gema**,
  o **tipo da múmia**, a **direção da escada** (UP RIGHT ou UP LEFT) ou o **formato da porta giratória** antes de
  colocar. Mude um objeto já colocado e os próximos saem iguais a ele.
- Uma prévia translúcida acompanha o mouse, exatamente onde o clique poria o objeto. A escada aparece subindo até
  o terreno que vai alcançar, do jeito que o jogo a monta.

**Portas fáceis de ler.** As portas aparecem com a arte do próprio jogo. A de entrada fica aberta e tem a placa
**IN**; as outras ficam fechadas e dizem **OUT**. Toda porta tem a placa **TO nn** com a pirâmide para onde leva.
Como no original, todas as portas, inclusive a de entrada, se abrem como saída quando todas as gemas são pegas.
As paredes-armadilha, invisíveis no jogo até dispararem, aparecem como um tijolo com moldura vermelha.

**Veja a pirâmide inteira.** **WHOLE** (ou **Z**) põe todas as salas lado a lado, e dá para editar ali mesmo.
**MAP** (ou **M**) mostra a fase num relance e folheia as pirâmides do próprio jogo. A lista **ROOMS** mostra a
imagem real de cada sala; **+** e **−** adicionam e removem salas.

**Verifique e jogue.** O CHECK lista erros e avisos; clique num para ir à sala e à célula dele. **HINTS** marca
gemas que andar, pular e subir escadas talvez não alcancem. **TEST** (ou **F5**) joga a fase na hora, **F6** começa
da célula sob o mouse, e o Esc volta ao editor com o trabalho intacto. **CUSTOM LEVELS** no menu de pausa joga as
fases gravadas, e **Ctrl+K** liga várias fases numa campanha pelas portas.

| Navegador de fases | Fase inteira |
| :---: | :---: |
| ![O navegador de fases com cartões de uma fase em branco e das pirâmides do jogo](docs/media/editor-levels.png) | ![As duas salas da pirâmide 02 lado a lado](docs/media/editor-whole.png) |
| *FROM GAME lista as pirâmides do jogo com cartões desenhados a partir da sua extração; Enter abre uma cópia.* | *WHOLE mostra todas as salas lado a lado, ainda editáveis.* |

| Mapa da fase | Dicas de alcance |
| :---: | :---: |
| ![O mapa da fase com as duas salas e as contagens de gemas, múmias e portas](docs/media/editor-map.png) | ![Avisos listados sob a sala depois das dicas de alcance](docs/media/editor-hints.png) |
| *MAP: as salas da fase com as portas marcadas e as contagens; Page Up/Down mostra as pirâmides do próprio jogo.* | *HINTS aponta gemas que talvez estejam fora de alcance. A picareta não entra na conta, então são avisos, não erros.* |

| Prévia da escada | Prévia da porta de saída |
| :---: | :---: |
| ![Uma escada translúcida subindo do cursor até uma plataforma antes de ser colocada](docs/media/editor-stair-preview.png) | ![Uma porta de saída fechada e translúcida sob o cursor antes de ser colocada](docs/media/editor-door-preview.png) |
| *Colocando uma escada: a prévia sobe até a plataforma que vai alcançar. O inspetor escolhe UP RIGHT ou UP LEFT antes.* | *Colocando uma porta de saída: ela aparece translúcida onde ficaria. A primeira porta da fase é a de entrada (**IN**).* |

<p align="center">
  <img src="docs/media/editor-test.png" alt="Testando a cópia editada da pirâmide 02" width="560">
</p>

*O TEST joga a cópia na hora, com as portas giratórias. O Esc volta ao editor.*

O design completo, o formato `.kv1level` e todas as teclas estão em [LEVEL_EDITOR.pt-BR.md](docs/LEVEL_EDITOR.pt-BR.md).

## O que já funciona

Tudo foi comparado com as rotinas do próprio cartucho: 88 fundos de sala refeitos a partir dos bytes nativos,
movimento do jogador e escadas, coleta de itens, picareta, faca, as cinco múmias com a IA original, morte e
Game Over, saídas e viagem entre pirâmides, e o disquete expandido com portas giratórias e paredes que caem. A
tabela completa, com o número de casos medidos, está em [What works today](README.md#what-works-today).

**Próximos passos:** controle por **mouse e toque** (toque no destino e o personagem acha o caminho), como no
King's Valley II, e depois uma **versão para celular**.

## Compilar e rodar

Precisa do **.NET 10 SDK**. O projeto usa `lib/MsxAudio` e `lib/MsxGraphics` como submódulos, então clone com
`--recursive`:

```bash
git clone --recursive https://github.com/wagenheimer/kings-valley-1.git
cd kings-valley-1
dotnet build KingsValley1.slnx
dotnet test KingsValley1.slnx

# Primeira execução: identifica a imagem, extrai o conteúdo e abre o visualizador.
dotnet run --project src/KingsValley1.Desktop -- --rom /caminho/para/o/cartucho.rom
```

O conteúdo extraído fica em `%LOCALAPPDATA%/KingsValley1`, fora da instalação e do repositório. O arquivo
original nunca é alterado.

Quando a extração termina, o app abre no navegador um **relatório de extração em HTML**, que funciona offline,
tanto para o cartucho de 1985 quanto para o disquete de 1988. Ele mostra prévias das telas de título e de mapa,
de todas as salas extraídas e dos sprites nativos da primeira sala, toca cada música e efeito sonoro, lista
cada arquivo com tamanho e SHA-256 e diz o que ainda não é extraído. Uma extração que falha também gera o
relatório, e o menu inicial oferece **EXTRACTION REPORT**. Ele fica em
`%LOCALAPPDATA%/KingsValley1/Reports/<sha1>/index.html`, usa o relatório compartilhado da
[MsxGraphics](https://github.com/wagenheimer/MsxGraphics) e nunca sai do seu computador. Use `--no-report` para
não abri-lo.

**Editor de fases (fases 1 a 3):** escolha **LEVEL EDITOR** no menu ou rode com `--editor`. Ele abre uma cópia
de qualquer pirâmide ou uma fase em branco, pinta terreno (também com balde de tinta), coloca e move objetos,
copia e cola áreas, adiciona e remove salas, desfaz/refaz, grava arquivos `.kv1level` (Ctrl+O abre o navegador
com miniaturas), guarda uma cópia de recuperação do trabalho não salvo e testa a fase no laboratório de jogo
(F5; ESC volta ao editor). Ctrl+K monta campanhas (várias fases ligadas pelas portas), H aponta gemas que
talvez não dê para alcançar, e o editor também funciona com controle. **CUSTOM LEVELS** no menu joga fases e
campanhas gravadas. O design e as próximas fases estão em
[LEVEL_EDITOR.pt-BR.md](docs/LEVEL_EDITOR.pt-BR.md).

**Durante o jogo** a tela fica limpa. **Esc** abre a pausa: três espaços de save state com miniatura no topo,
a coluna **GAME** (continuar, reiniciar a pirâmide, novo jogo, opções, ajuda) separada da coluna **ROM / APP**
(trocar de edição, trocar ROM/disco, editor de fases, fases customizadas, sair). **F1** abre a ajuda ilustrada: primeiro o jogo
(objetivo, controles, itens, inimigos e portas), depois o app e a ROM. Os atalhos de depuração (**P**,
**Page Up/Down**, **R**) ficam desligados até você ligar **DEV SHORTCUTS** em **OPTIONS**. No controle, a
diagonal continua andando e sobe a escada quando chega nela.

Na tela de título, **GAME** começa o jogo como no cartucho; na edição em disquete, **EDIT** abre o editor de
fases do remake. O **Esc** abre o menu de pausa com as fases personalizadas, a outra edição e a troca de ROM. Os menus aceitam o
direcional e o analógico esquerdo (segurando, ele repete).

Os pacotes prontos (Windows x64, Linux x64, macOS Intel e Apple Silicon) ficam em
[Releases](https://github.com/wagenheimer/kings-valley-1/releases), marcados como prévia.

Quer ajudar? Leia o [CONTRIBUTING.md](CONTRIBUTING.md) (tem uma parte em português). As comparações medidas são o
contrato: uma mudança de comportamento precisa vir com evidência contra as rotinas do cartucho.

## Perguntas frequentes

**É um remake terminado?** Não. É uma prévia de pesquisa com extração, visualizador de salas e um laboratório de
jogo medido. A campanha ainda não dá para jogar de ponta a ponta.

**Preciso ter o cartucho?** Sim. O repositório não traz ROM, gráficos extraídos, dumps de sala nem áudio.

**Funciona sem MSX ou emulador?** Sim. Extração e visualizador são feitos em C#; não precisa de emulador, BIOS
nem hardware de MSX.

## Projetos relacionados

- [Remake do King's Valley II](https://github.com/wagenheimer/kings-valley-2): a continuação completa, com 60 fases e editor.
- [MSXScope](https://github.com/wagenheimer/MsxAudio): o player e extrator de música de MSX.
- [MsxGraphics](https://github.com/wagenheimer/MsxGraphics): os decodificadores de vídeo e os leitores de disco usados aqui.
- [Todos os projetos MSX](https://msx.wagenheimer.com/pt/): o hub com os sites dos projetos.

## Licença

O código, a documentação e as ferramentas originais têm licença **MIT** ([LICENSE](LICENSE)). O jogo, a arte e a
música da Konami **não** são cobertos por essa licença e **não** são distribuídos aqui; veja
[NOTICE.md](NOTICE.md). Este é um projeto independente, sem relação com a Konami.

## Trailers

Dois trailers, cada um com uma versão 16:9 em 1080p60 e uma vertical em 1080x1920 para Shorts, Reels e
Stories. Todas as imagens foram capturadas do jogo rodando com conteúdo extraído de um cartucho ou disquete na
máquina do autor; nada foi redesenhado.

### Remake do King's Valley (44 s)

Assista ao [trailer do remake no YouTube](https://www.youtube.com/watch?v=uD94eqj4bK4) ou à
[versão vertical como YouTube Short](https://www.youtube.com/shorts/yrNSKbz-BhA).

| Cena | O que mostra |
| --- | --- |
| **King's Valley, reconstruído** | O cartucho de MSX de 1985 rodando no remake. Salas, sprites e regras vêm do cartucho que você fornece. |
| **Pegue todas as gemas** | Pirâmide 1: as múmias perseguem o explorador com as tabelas de decisão do próprio cartucho. |
| **Jogue, acerte, siga em frente** | Facas em voo, quicando e acertando múmias, com a troca de sala quando o explorador segue em frente. |
| **Cave seu caminho** | A picareta quebrando tijolos, com cada quadro de rachadura tirado das tabelas originais. |
| **Abra a saída** | O portão de saída abrindo, o bônus de conclusão e a vida extra aos 10.000 pontos. |
| **Mais 60 pirâmides** | A edição em disquete de 1988: as fases expandidas da Konami Game Collection e o mapa das pirâmides, também jogáveis. |
| **Livre, código aberto, em andamento** | Onde baixar. Você fornece a sua ROM ou disquete; King's Valley é (c) Konami. |

### Editor de fases (45 s)

Assista ao [trailer do editor de fases no YouTube](https://www.youtube.com/watch?v=uuTU0UmFAKE) ou à
[versão vertical como YouTube Short](https://www.youtube.com/shorts/U0t1evFkzCc).

| Cena | O que mostra |
| --- | --- |
| **Comece de qualquer pirâmide** | O navegador de fases com miniaturas das 15 pirâmides do cartucho e das 60 do disquete. Abrir uma cria uma cópia; as originais ficam intactas. |
| **Todas as salas de uma vez** | A visão inteira: pinte em todas as salas da pirâmide, lado a lado. |
| **A pirâmide num relance** | O mapa da fase com salas, gemas, múmias e portas. |
| **O explorador chega lá?** | As dicas de alcance apontam gemas que andar, pular e subir escadas talvez não alcancem. A picareta não entra na conta. |
| **Pinte suas salas** | Uma fase em branco pintada arrastando o mouse; o botão direito apaga. |
| **Coloque tudo** | Gemas, múmias, facas, picaretas, portas giratórias e paredes armadilha. |
| **Pronta para testar** | O painel de verificação encontra problemas antes de jogar. |
| **Jogue na hora** | F5 testa com as regras medidas do jogo; Esc volta ao editor. |
| **Aumente sua pirâmide** | Adicione salas e salve a fase. |
| **Crie. Teste. Compartilhe.** | Livre e de código aberto. A música vem das próprias músicas do cartucho. |
