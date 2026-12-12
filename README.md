# King's Valley I — cartridge reconstruction

[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-FFDD00?style=flat&logo=buymeacoffee&logoColor=000000)](https://buymeacoffee.com/wagenheimer)

🇧🇷 [Leia em português](README.pt-BR.md)

An independent reconstruction of Konami's **King's Valley** (MSX, 1985) in C#, built by measuring the
original cartridge instead of guessing: the game logic is reimplemented and the graphics, rooms, music
and effects are extracted from a ROM you supply.

**Why I'm building it:** King's Valley was one of my very first cartridges, and it was love at first sight. Rebuilding it straight from the cartridge is my way of saying thank you. The story is in [King's Valley (1985): Love at First Sight, Rebuilt](https://wagenheimer.com/blog/rebuilding-kings-valley-1985-from-the-cartridge), and all my MSX projects live at [msx.wagenheimer.com](https://msx.wagenheimer.com/).

[![CI](https://github.com/wagenheimer/kings-valley-1/actions/workflows/ci.yml/badge.svg)](https://github.com/wagenheimer/kings-valley-1/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/wagenheimer/kings-valley-1?label=release&include_prereleases)](https://github.com/wagenheimer/kings-valley-1/releases)
[![License](https://img.shields.io/github/license/wagenheimer/kings-valley-1)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)](#requirements)
[![Platforms](https://img.shields.io/badge/platforms-Windows%20%7C%20Linux%20%7C%20macOS-2ea44f)](#download)

> **Research preview.** This is not a finished remake. Cartridge extraction, the room viewer and most of
> the measured gameplay rules are implemented and validated against the original code; the full
> campaign, part of the presentation and the expanded disk editor are still unfinished. The repository
> ships **no ROM, artwork, room dumps, music or effects** — everything is prepared locally from a
> cartridge you own.

**Two editions, two different games.** The 1985 cartridge has 15 pyramids; the 1988 disk collection has
60 levels and its own editor. They are not the same campaign with extra stages.

| Edition | Content | Current status |
| --- | --- | --- |
| **Original cartridge — Konami RC727 (1985)** | **15 pyramids**, 16 KiB ROM, no level editor. The complete original release. | Structural extraction and desktop room viewer for four inventoried cartridge hashes; gameplay is implemented through most rules but not the full campaign. |
| **Expanded disk — Konami Game Collection Vol. 1 (1988)** | **60 levels, 95 rooms, native level editor**, also known as King's Valley Plus / Edit mode. | Separate disk extraction and managed gameplay for all 60 pyramids; the native editor and part of the presentation remain unfinished. See [expanded campaign details](docs/EXPANDED_DISK.md). |

The expanded image used for validation is **Konami Game Collection - Volume 1 (1988)(Konami)(Disk 2 of 2)[SCC].dsk**,
SHA-1 `906f91a8e86dfaf2d2321c27b5b5565b4a67c090`, **737,280 bytes**. It is a disk image, not a 16 KiB
cartridge and not a missing part of the 15-level release. Exact hashes, filenames, SCC notes and catalog
identities are in the [ROM and disk guide](docs/ROM_GUIDE.md); the viewer also shows this distinction in
its **F1 edition guide**. Do not assume the two campaigns hold 75 unique stages.

## Screenshots

<p align="center">
  <img src="docs/media/gameplay.gif" alt="King's Valley I player lab in Pyramid 01, with animated mummies, gems and the score HUD" width="640">
</p>

*Pyramid 01 in the player lab: the measured gameplay slice running on native room data.*

| Native mode select | Room viewer |
| :---: | :---: |
| ![The expanded disk's native MODE SELECT screen](docs/media/mode-select.png) | ![A clean room reconstructed from the cartridge bytes](docs/media/room-viewer.png) |
| *The expanded disk's native MODE SELECT screen.* | *A room assembled from native bytes, with the item layers separated.* |

| Gameplay | Mummy contact |
| :---: | :---: |
| ![Pyramid 01 with gems, mummies and the score HUD](docs/media/gameplay.png) | ![Mummy contact scenario from the motion audit](docs/media/gameplay-combat.gif) |
| *Pyramid 01 with gems, mummies and the native score HUD.* | *A mummy contact scenario run by the motion audit.* |

### Title, pause menu and help

| Title | Pause menu (Escape) |
| :---: | :---: |
| ![The cartridge's own title screen, drawn from the user's ROM](docs/media/title.png) | ![The pause menu with three save-state slots, a GAME column and a ROM / APP column](docs/media/pause-menu.png) |
| *The cartridge's own title, replayed from native frames. **GAME** (or Space) starts the game exactly as the cartridge does; on the disk edition **EDIT** opens the level editor.* | *Three save-state slots with a picture of the moment, the **GAME** column (continue, restart pyramid, new game, options, help) and the **ROM / APP** column (switch edition, change ROM or disk, level editor, custom levels, quit).* |

| Help: goal and controls | Help: items |
| :---: | :---: |
| ![Help page with the goal, keyboard and joystick controls](docs/media/help-controls.png) | ![Help page with soul gems, the knife and the pickaxe](docs/media/help-items.png) |
| *F1 opens an illustrated help drawn with the game's own sprites. The first page has the goal and every control, for keyboard and joystick.* | *Soul gems, the knife and the pickaxe, with what each one does and the extra-life scores.* |

| Help: dangers and doors | Help: remake, ROM and shortcuts |
| :---: | :---: |
| ![Help page with mummies, the exit door, rotating doors and trap walls](docs/media/help-dangers.png) | ![Help page with the pause menu, ROM and extraction notes and the optional developer shortcuts](docs/media/help-app.png) |
| *The five mummy colours, the exit door and its lever, rotating doors and trap walls.* | *The last page covers the remake itself: save states, the two editions, where ROMs go and the optional developer shortcuts.* |

## Level editor

<p align="center">
  <img src="docs/media/editor-workspace.png" alt="The level editor with the object list, a cartridge pyramid copy in the middle and the inspector on the right" width="900">
</p>

*Pyramid 02 of the cartridge opened as a copy. Left: the toolbox with every object the edition can hold, each with
its picture. Middle: the room, drawn with the pyramid's own art, with the doors and their plates. Right: the
inspector (here choosing the gem colour before placing), the rooms of the level, the clipboard and the checks.*

The remake has its own level editor for both editions. It reads all its art from your extraction, so what you
see is what the game will draw, and every level can be played straight away with the game's measured rules.

**Start from anything.** Open a copy of any of the 15 cartridge pyramids or 60 disk pyramids, or a blank level.
The originals are never changed. Levels are saved as `.kv1level` files in your user folder, with undo/redo and a
recovery copy of unsaved work.

**Paint the terrain.** The tile palette shows the pyramid's own tiles at double size. Paint with the brush,
fill an area, erase with the right button, and copy and paste whole areas between rooms or levels.

**Place objects, and see them before you click.**
- The object list shows each object as the game draws it: mummies, soul gems, knives, pickaxes, rotating
  doors, trap walls, stairs (cartridge) and exit doors.
- The inspector shows what the next click will put down. **PREV / NEXT** (or **,** and **.**) choose the **gem
  colour**, the **mummy type**, the **stair direction** (UP RIGHT or UP LEFT) or the **rotating door's shape**
  before you place it. Change an object you already placed and the next ones match it.
- A faint preview follows the mouse, exactly where the click would place the object. A stair is drawn climbing
  to the terrain it would reach, the way the game builds it.

**Doors that read at a glance.** Doors are drawn with the game's own door art. The entry door is open and has an
**IN** plate; the others are closed and say **OUT**. Every door has a **TO nn** plate with the pyramid it leads
to. As in the original, every door, the entry included, opens as an exit once all the gems are taken. Trap
walls, invisible in the game until they spring, show as a brick with a red frame.

**See the whole pyramid.** **WHOLE** (or **Z**) puts every room side by side and stays editable. **MAP** (or
**M**) shows the level at a glance and pages through the game's own pyramids. The **ROOMS** list shows each
room's real picture; **+** and **−** add and remove rooms.

**Check, then play.** CHECK lists errors and warnings; click one to jump to its room and cell. **HINTS** marks gems
that walking, jumps and stairs may not reach. **TEST** (or **F5**) plays the level at once, **F6** starts from the
cell under the mouse, and Escape returns to the editor with your work intact. **CUSTOM LEVELS** in the pause
menu plays saved levels, and **Ctrl+K** links several levels into a campaign through their doors.

| Level browser | Whole level |
| :---: | :---: |
| ![The level browser with picture cards of a blank level and the game's pyramids](docs/media/editor-levels.png) | ![Both rooms of pyramid 02 side by side in the level view](docs/media/editor-whole.png) |
| *FROM GAME lists the game's pyramids with cards drawn from your extraction; Enter opens a copy.* | *WHOLE shows every room side by side, still editable.* |

| Level map | Reachability hints |
| :---: | :---: |
| ![The level map with both rooms, gem and mummy counts and doors](docs/media/editor-map.png) | ![Warnings listed under the room after running the reachability hints](docs/media/editor-hints.png) |
| *MAP: the level's rooms with their doors outlined, the gem, mummy and door counts; Page Up/Down shows the game's own pyramids.* | *HINTS reports gems that may be out of reach. The pickaxe is not taken into account, so they are warnings, not errors.* |

| Stair preview | Exit door preview |
| :---: | :---: |
| ![A faint stair climbing from the cursor to a platform before it is placed](docs/media/editor-stair-preview.png) | ![A faint closed exit door under the cursor before it is placed](docs/media/editor-door-preview.png) |
| *Placing a stair: the preview climbs to the platform it would reach. The inspector chooses UP RIGHT or UP LEFT first.* | *Placing an exit door: the door appears faintly where it would stand. The first door of a level is its entry (**IN**).* |

<p align="center">
  <img src="docs/media/editor-test.png" alt="Test-playing the edited pyramid 02 copy" width="560">
</p>

*TEST plays the copy right away, rotating doors included. Escape returns to the editor.*

The full design, the `.kv1level` format and every key are in [LEVEL_EDITOR.md](docs/LEVEL_EDITOR.md).

## What works today

Everything below was compared against the cartridge's own routines, not against a description of them.

| Area | What is implemented | Evidence |
| --- | --- | --- |
| Extraction | Identifies six catalog identities by size and hash, extracts title, rooms, sprite patterns, font and native audio, and validates the generation. | [First run](docs/FIRST_RUN.md) |
| Room rendering | Terrain, stairs and separate gem, pickaxe, knife and rotating-door layers assembled from native bytes. | 88 backgrounds rebuilt from the native bytes and checked against the cartridge's own rendering ([room assembly](docs/ROOM_ASSEMBLY.md)) |
| Player motion | Fractional walking, jumping, stair acquisition and both slopes, with native poses. | 12,960 controlled updates ([stair motion](docs/STAIR_MOTION.md)) |
| Items | Native contact bounds for gems, knives and pickaxes; score with native font; one held tool. | 5,128 native cases ([item collection](docs/ITEM_COLLECTION.md)) |
| Pickaxe | Strike animation, collision-map removal, lateral digging and tool consumption. | 832 scenarios / 24,768 updates ([pickaxe](docs/PICKAXE_ACTION.md)) |
| Knife | Native flight, bounce and fall tiles, recovery at the landing position, mummy hits. | 1,824 scenarios / 37,302 updates ([knife](docs/KNIFE_ACTION.md)) |
| Mummies | All five native types: thinking, chasing, jumps, falls, stairs, appearance and disappearance. | 342,000 AI updates ([mummies](docs/MUMMY_GAMEPLAY.md)) |
| Death and retries | Mummy contact, trap walls and the F2 key; freeze, native delay and column wipe, score kept, reserve lost, the native entry replayed through the door, native Game Over. | 12,600 contact cases, plus the retry entry after contact and after F2 compared call by call on four revisions ([death](docs/PLAYER_DEATH.md)) |
| Exits | Closed exit, lever jump, opening animation, completion bonus and linked-pyramid travel. | [Exit progression](docs/EXIT_PROGRESSION.md) |
| Ending | The cartridge's native ending after the GOAL map: night scene, Vick's high jump, CONGRATULATIONS / SPECIAL BONUS (+10,000 and a life), then a second, harder loop from pyramid 1. The disk plays its own palace ending with its music. | 420 native calls recorded from each of four revisions; 912 disk calls with timer and sounds compared ([ending](docs/ENDING.md)) |
| Title demo | An idle title plays the original demo (the cartridge: pyramid 5 through the right door; the disk: its own pyramid 41 demo), the recorded controls, no score, back to the title when Vick dies or a key is pressed. | 1,995 gameplay calls matched with 0 differences on four revisions ([title demo](docs/ATTRACT_DEMO.md)) |
| Room scrolling | Leaving a room on the cartridge or the disk scrolls the screen like the original: sprites hidden, eight views four columns apart at three frames each, then Vick at X 04 of the next room (or F0 of the previous one). | 49 injected edge cases in all seven two-room pyramids on four revisions, plus 210 disk cases, every call compared with native VRAM ([room scrolling](docs/ROOM_SCROLL.md)) |
| Trap walls | Falling walls in seven cartridge pyramids, with the first program's and the corrected program's own rules; a grounded Vick under one is crushed. | 39 cases (31,200 updates) per revision on four revisions, plus 90 disk cases ([trap walls](docs/TRAP_WALLS.md)) |
| Rotating doors | Sixteen-step push, one-way turn and native animation on the cartridge and the disk. | 80 cartridge cases across four revisions + 172 disk cases ([rotating doors](docs/ROTATING_DOORS.md)) |
| Expanded disk | 95 room backgrounds, player updates, rotating doors and falling walls. | 68,400 player updates + 72,000 fall updates ([expanded disk](docs/EXPANDED_DISK.md)) |
| Title presentation | The cartridge's KONAMI logo, title drawing, PLAY START and demo wipes are replayed from native frames captured from the user's ROM; a new game starts its entry stairs on the native timer; Game Over returns to the title after the native 368-frame wait. | Every captured frame replayed against native VRAM, new-game entry 212 calls with 0 differences on four revisions ([title presentation](docs/TITLE_PRESENTATION.md)) |
| Menus, pause and help | The title starts the game as the cartridge does; a main menu under the game's logo lists the editions already extracted; the pause menu has three save-state slots and the app commands; F1 opens an illustrated help. Every menu follows the D-pad and the left stick. | [Desktop runtime](docs/DESKTOP_VIEWER.md) |
| Level editor | Copies of all 15 cartridge and 60 disk pyramids or blank levels; terrain, every native object with its variants, doors, up to the edition's room limit; checks, reachability hints, instant test-play and campaigns. | 102 editor tests ([level editor](docs/LEVEL_EDITOR.md)) |

**Still unfinished:** the expanded disk's native editor screens (the remake opens its own editor instead), a call-by-call audit of the disk demo, and part of
the inter-stage presentation. On the title, **GAME** starts the game as the cartridge does; on the disk edition
**EDIT** opens the remake's level editor. **Escape** opens the pause menu with the custom levels, the other edition
and the ROM setup. Menus follow the D-pad and the left stick.

**Next steps:** the same ideas planned for the sequel apply here — **mouse and touch control** (click or
tap a destination and let the character find the path) and, once that exists, a **mobile build**.

## Requirements

- **.NET 10 SDK** (or newer, capable of targeting .NET 10).
- A supported original cartridge or expanded disk image. See [ROM_GUIDE.md](docs/ROM_GUIDE.md).
- Windows, Linux or macOS. The interactive cartridge picker uses native Windows dialogs; on Linux and
  macOS select the ROM from the command line.

The project uses `lib/MsxAudio` and `lib/MsxGraphics` as submodules, so clone recursively:

```bash
git clone --recursive https://github.com/wagenheimer/kings-valley-1.git
cd kings-valley-1
```

Target game stack: **C# / .NET 10 + MonoGame**. Nez and Gum are planned for the full remake.

## Build and test

```bash
dotnet build KingsValley1.slnx
dotnet test KingsValley1.slnx
```

Inspect an image without extracting anything:

```bash
dotnet run --project tools/KingsValley1.Tool -- inspect /path/to/cartridge.rom
```

Inspection computes SHA-1/SHA-256 and checks the exact size and hash against six catalog entries. It does
not alter the source, extract content or claim that a cataloged ROM is playable. Exit codes: `0`
recognized identity, `1` unknown image, `2` usage or read error.

## Run it

```bash
# First run: identify the image, extract content and open the viewer.
dotnet run --project src/KingsValley1.Desktop

# Non-interactive, available on every platform:
dotnet run --project src/KingsValley1.Desktop -- --rom /path/to/cartridge.rom

# Pick another image later:
dotnet run --project src/KingsValley1.Desktop -- --select-rom

# Prepare content without opening the game:
dotnet run --project src/KingsValley1.Desktop -- --setup-only --rom /path/to/cartridge.rom
```

Extracted content lives under `%LOCALAPPDATA%/KingsValley1` (or `--cache-root <directory>`), outside the
installation and outside the repository. The original file is never modified. Failed extraction never
replaces a working generation; damaged content is rebuilt from the private cartridge copy.

When an extraction finishes, the app opens an **offline HTML extraction report** in your browser, for both the
1985 cartridge and the 1988 disk. It shows previews of the title and map screens, every extracted room and the
first room's native sprites, plays every music track and sound effect, lists every file with its size and
SHA-256, and states what is not extracted yet. A failed run still writes the report, and the startup menu
offers **EXTRACTION REPORT**. It lives in `%LOCALAPPDATA%/KingsValley1/Reports/<sha1>/index.html`, is built
with the shared [MsxGraphics](https://github.com/wagenheimer/MsxGraphics) report, and never leaves your
machine. Pass `--no-report` to skip opening it.

Music and implemented effects play through the shared MSX audio engine used by King's Valley II, with a
32 ms stream queue. See [first-run details](docs/FIRST_RUN.md) and [native audio](docs/NATIVE_AUDIO.md).

## Desktop viewer and player lab

The viewer renders native **256×192** data with integer point sampling and ten native pixels of padding
inside a 256×212 presentation frame. It does not use bitmap backgrounds, write saves or run the Z80
during viewing.

| Context | Keys |
| --- | --- |
| Viewer | Left/Right change room, Page Up/Down change pyramid, **G** hides the next item, **R** restores items, **A** toggles the first-room actor snapshot, **F1** opens the edition guide, **Escape** closes the guide or exits |
| Player lab (**P** in the viewer, or `--player-lab`) | Left/Right walk, Up/Down take stairs, **Space** jumps or uses the held tool, **F2** gives up the life (as the original), **R** restarts |
| In game | Arrows/joystick move (a diagonal keeps walking and takes the stair when it reaches it), **Space** jumps or uses the held tool, **F2** gives up the life (as the original), **F1** illustrated help (game pages first, then the app and ROM page), **Escape** pause menu; in menus the D-pad or the left stick moves (held, it repeats) |
| Pause menu (**Escape**) | Three save-state slots with thumbnails on top; **GAME** column (continue, restart pyramid, new game, options, help) apart from the **ROM / APP** column (switch edition, change ROM/disk, level editor, custom levels, quit). **OPTIONS** holds music, sound effects, audio profile, display and **DEV SHORTCUTS** (off by default: when on, **P** room viewer, **Page Up/Down** skip pyramid and **R** new game work during play) |
| Level editor (**LEVEL EDITOR** in the menu, or `--editor`) | **1–5** paint/erase/place/select/fill, left button uses the tool, right button erases, **Ctrl+C/V** copy/paste areas, **Ctrl+Z/Y** undo/redo, **Ctrl+S** save, **Ctrl+O** level browser, **F5** test-play, **F6** test from the cursor, **Z** whole level, **M** level map, **H** reachability hints, gamepad supported, **F1** all keys. Unsaved work is kept in a recovery copy. **CUSTOM LEVELS** in the menu plays saved levels. Phases 1–3 of the [level editor design](docs/LEVEL_EDITOR.md) |

The player lab is the measured gameplay slice: native sprite poses, fractional motion, jump data from the
ROM, item collection, pickaxe, knife, mummies, death and linked exits. It is **not** the finished game.
See [desktop runtime](docs/DESKTOP_VIEWER.md) and [movement evidence](docs/PLAYER_MOTION.md).

## Native research pipeline

The project keeps three separate, verifiable steps instead of one opaque converter:

1. **Catalog and inspect** — identifies the exact image before touching it (six catalog identities).
2. **Extract and assemble** — stage structures, room backgrounds and native audio, with manifests and
   output hashes; a failed or partial generation is never published.
3. **Compare** — controlled runs against the cartridge routines (MiniMsx), recorded as evidence with
   update counts.

Useful entry points:

```bash
# Structural export of all 15 pyramids from an inventoried cartridge
dotnet run --project tools/KingsValley1.Tool -- extract-stages /path/to/cartridge.rom artifacts/stage-export

# Viewer over a verified room capture directory
dotnet run --no-restore --project src/KingsValley1.Desktop -- /path/to/inventoried.rom /path/to/rooms-capture
```

A separate [native capture probe](docs/NATIVE_CAPTURE.md) boots the four inventoried 16 KiB images through
the MsxAudio MiniMsx core and records VRAM/register snapshots. That is research evidence, not a playable
build.

## Documentation

| Document | Contents |
| --- | --- |
| [ROM_GUIDE.md](docs/ROM_GUIDE.md) | Accepted images, hashes, SCC notes and edition differences |
| [ROM_CATALOG.md](docs/ROM_CATALOG.md) | Catalog identities and validation status |
| [FIRST_RUN.md](docs/FIRST_RUN.md) | What the first launch does with your image |
| [ROOM_ASSEMBLY.md](docs/ROOM_ASSEMBLY.md) | Room layers and pixel comparison |
| [STAGE_EXTRACTION.md](docs/STAGE_EXTRACTION.md) | Pyramid structure export |
| [PLAYER_MOTION.md](docs/PLAYER_MOTION.md) / [STAIR_MOTION.md](docs/STAIR_MOTION.md) | Movement and stair evidence |
| [PLAYER_DEATH.md](docs/PLAYER_DEATH.md) | Death (mummies, trap walls, F2), the retry entry, reserves and Game Over |
| [ROOM_SCROLL.md](docs/ROOM_SCROLL.md) / [TRAP_WALLS.md](docs/TRAP_WALLS.md) | Cartridge room scrolling and falling walls |
| [AI_AND_CODE_INSIGHTS.md](docs/AI_AND_CODE_INSIGHTS.md) | Measured curiosities of the original code |
| [PROJECT_PLAN.md](docs/PROJECT_PLAN.md) | Roadmap and remaining work |
| [LEVEL_EDITOR.md](docs/LEVEL_EDITOR.md) | Level editor design, `.kv1level` format and phased plan |
| [USAGE.md](docs/USAGE.md) | Everything the application uses, the full extraction process and how the screenshots are captured |

## Download

Release packages are produced by GitHub Actions for **Windows x64, Linux x64, macOS Intel and macOS Apple
silicon**, self-contained. See [Releases](https://github.com/wagenheimer/kings-valley-1/releases).
Prereleases are marked as such: this is a research preview.

## Frequently asked questions

### Is this a finished remake?

No. It is a research preview with a working extraction pipeline, room viewer and a measured gameplay lab.
The full campaign is not playable end to end yet.

### Do I need to own the cartridge?

Yes. The repository ships no ROM, no extracted graphics, no room dumps and no audio. You supply a
supported image and everything is prepared locally on your machine.

### Does it work without an MSX or an emulator?

Yes. Extraction and the viewer are implemented in C#; no emulator, BIOS or MSX hardware is required. The
MiniMsx core is only used as an internal comparison reference.

### Which editions are supported?

The 1985 RC727 cartridge (15 pyramids) and the 1988 Konami Game Collection Vol. 1 disk (60 levels, 95
rooms). They are separate campaigns; see [ROM_GUIDE.md](docs/ROM_GUIDE.md).

### Can I contribute?

The repository is public and issues are welcome. The measured comparisons are the contract: a change that
alters behavior should come with evidence against the cartridge routines.

## Related projects

- [King's Valley II remake](https://github.com/wagenheimer/kings-valley-2) — the complete sequel remake, with 60 stages and a level editor.
- [MSXScope](https://github.com/wagenheimer/MsxAudio) — the MSX music player and soundtrack extractor.
- [MsxGraphics](https://github.com/wagenheimer/MsxGraphics) — the shared MSX video decoders and disk readers used by this project.
- [All MSX projects](https://msx.wagenheimer.com/) — the hub with the three project sites.

## License and legal

The original source code, documentation and tooling are released under the **MIT license** (see
[LICENSE](LICENSE)). Konami's game, artwork and music are **not** covered by that license and are **not**
distributed here — see [NOTICE.md](NOTICE.md).

**King's Valley** and its content belong to **Konami**. This is an independent preservation and research
project, not an official release and not affiliated with Konami. Use it only with material you are
allowed to use.

## Trailers

Two trailers, each as a 16:9 1080p60 cut and a vertical 1080x1920 cut for Shorts, Reels and Stories. All
footage was captured from the game running on content extracted from a cartridge or disk on the author's
machine; nothing in them is redrawn.

### King's Valley remake (44 s)

Watch the [remake trailer on YouTube](https://www.youtube.com/watch?v=uD94eqj4bK4) or the
[vertical cut as a YouTube Short](https://www.youtube.com/shorts/yrNSKbz-BhA).

| Scene | What it shows |
| --- | --- |
| **King's Valley, rebuilt** | The 1985 MSX cartridge running in the remake. Rooms, sprites and rules are read from the cartridge you supply. |
| **Take every gem** | Pyramid 1: mummies chase the explorer using the cartridge's own decision tables. |
| **Throw, hit, move on** | Knives in flight, bouncing and hitting mummies, with room scrolling as the explorer moves on. |
| **Dig your way down** | The pickaxe breaking bricks, with every crack frame taken from the original tables. |
| **Open the way out** | The exit gate opening, the completion bonus and the extra life at 10,000 points. |
| **60 more pyramids** | The 1988 disk edition: the expanded Konami Game Collection levels and their pyramid map, playable too. |
| **Free, open source, in progress** | Where to get it. You supply your own ROM or disk; King's Valley is (c) Konami. |

### Level editor (45 s)

Watch the [level editor trailer on YouTube](https://www.youtube.com/watch?v=uuTU0UmFAKE) or the
[vertical cut as a YouTube Short](https://www.youtube.com/shorts/U0t1evFkzCc).

| Scene | What it shows |
| --- | --- |
| **Start from any pyramid** | The level browser with thumbnails of the 15 cartridge and 60 disk pyramids. Opening one makes a copy; the originals stay untouched. |
| **Every room at once** | The whole view: paint across all rooms of a pyramid side by side. |
| **The pyramid at a glance** | The level map with its rooms, gems, mummies and doors. |
| **Can the explorer get there?** | Reachability hints flag gems that walking, jumps and stairs may not reach. The pickaxe is not taken into account. |
| **Paint your rooms** | A blank level painted by dragging; the right button erases. |
| **Place everything** | Gems, mummies, knives, pickaxes, rotating doors and trap walls. |
| **Ready to test** | The check panel finds problems before you play. |
| **Play it instantly** | F5 test-plays with the game's measured rules; Esc returns to the editor. |
| **Grow your pyramid** | Add rooms, then save the level. |
| **Build. Test. Share.** | Free and open source. The music comes from the cartridge's own songs. |
