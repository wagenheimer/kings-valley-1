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
