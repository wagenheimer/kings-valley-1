# King's Valley I Remake

An independent reconstruction project for Konami's original King's Valley.
Status: native extraction research, desktop room viewer and an experimental managed gameplay lab; the full remake remains unfinished.

## Choose the correct edition

| Edition | Content | Current status |
| --- | --- | --- |
| **Original cartridge, Konami RC727 (1985)** | **15 original pyramids**, 16 KiB ROM, no native level editor. This is the complete original release. | Structural extraction and desktop room viewer for four inventoried cartridge hashes; gameplay is unfinished. |
| **Expanded disk edition, Konami Game Collection Vol. 1 (1988)** | **60-level edition with a native level editor**, also called King's Valley Plus / with Edit mode. | Separate disk extraction and managed gameplay for all 60 pyramids / 95 rooms; native editor and some mechanics/presentation remain unfinished. See [expanded campaign details](docs/EXPANDED_DISK.md). |

The supplied expanded image is **Konami Game Collection - Volume 1 (1988)(Konami)(Disk 2 of 2)[SCC].dsk**, inside the ZIP with the same name. Its exact SHA-1 is `906f91a8e86dfaf2d2321c27b5b5565b4a67c090`, size **737,280 bytes**. It is a disk image, not a 16 KiB cartridge or a missing part of the original 15-level release.

Read the [detailed ROM and disk guide](docs/ROM_GUIDE.md) for exact filenames, SHA-256, original cartridge hashes, SCC notes and the difference between historical edition content and what this remake currently supports. The viewer also includes this distinction in its **F1 edition guide**. Do not assume the two campaigns contain 75 unique stages.

## Build and test

Requires the .NET 10 SDK or a newer SDK capable of targeting .NET 10.

```sh
dotnet build KingsValley1.slnx
dotnet test KingsValley1.slnx
dotnet run --project tools/KingsValley1.Tool -- inspect /path/to/cartridge.rom
```

Inspection reads a raw file, computes SHA-1/SHA-256 and checks exact size/hash against six catalog entries. It does not alter the source, extract content or claim a cataloged ROM is playable. The inspection CLI accepts raw files; the desktop first-run loader additionally supports ZIP archives. The desktop separately supports the identified expanded disk. Exit codes: 0 recognized catalog identity, 1 unknown image, 2 usage/read error.

Target game stack: C# / .NET 10, MonoGame, Nez and Gum. MonoGame is integrated in the desktop host; Nez and Gum remain planned.

See [project roadmap](docs/PROJECT_PLAN.md), [first milestone](docs/IMPLEMENTATION_PLAN.md), [ROM catalog](docs/ROM_CATALOG.md) and [reuse audit](docs/REUSE_AUDIT.md).

No ROMs, extracted assets or patched images are included. No public software license is selected yet.

## First launch: supply your own cartridge or disk

Launch the desktop executable without arguments. On Windows it asks for a supported original 16 KiB cartridge ROM, the identified expanded DSK, or a ZIP containing exactly one supported image. It identifies the bytes, extracts the title, rooms, sprite patterns and native audio automatically, validates the result, and opens the experimental player lab. The expanded edition extracts its own 60 pyramids, 95 rooms, native sprites, font and audio; it does not require the original cartridge. See [expanded disk support](docs/EXPANDED_DISK.md).

```sh
dotnet run --project src/KingsValley1.Desktop
# Noninteractive selection, also available on other platforms:
dotnet run --project src/KingsValley1.Desktop -- --rom /path/to/cartridge.rom
# Select a different cartridge:
dotnet run --project src/KingsValley1.Desktop -- --select-rom
```

No original ROM, artwork, room dumps, music or sound effects are included in the distribution. They are prepared locally from the cartridge you supply. Private content lives under `%LOCALAPPDATA%/KingsValley1`, outside the installation. The original input file is untouched. Subsequent launches reuse the validated extraction; damaged content is rebuilt automatically from the private cartridge copy. Failed extraction never replaces a working generation.

Use `--setup-only` to prepare content without opening the game, and `--cache-root <directory>` for an isolated cache. The native title and audio are extracted and verified. Music and implemented gameplay effects play through the shared MSX audio engine/player used by King's Valley II, with a 32 ms stream queue; title/start presentation remains unfinished. See [first-run details](docs/FIRST_RUN.md), [native audio](docs/NATIVE_AUDIO.md) and [room animation](docs/ROOM_ANIMATION.md).

## Native capture research

A separate [native capture probe](docs/NATIVE_CAPTURE.md) now boots the four locally inventoried 16 KiB images through the pinned MsxAudio MiniMsx core and records VRAM/register snapshots. Title and Pyramid 01 were visually observed for one image. This is research evidence, not independently validated extraction or a playable remake. Clone with submodules before building.

## Structural pyramid export

The [stage extractor](docs/STAGE_EXTRACTION.md) exports all 15 pyramid structures from each of the four inventoried raw cartridges. Terrain, exits, enemies, items and mechanisms stay separate. A manifest records source identity and output hashes. Sixty terrain comparisons against the native Z80 setup routine in MiniMsx passed; independent reference validation remains pending.

```sh
dotnet run --project tools/KingsValley1.Tool -- extract-stages /path/to/cartridge.rom artifacts/new-stage-export
```

## Native room assembly

The [room assembler](docs/ROOM_ASSEMBLY.md) now reconstructs terrain and stairs with separate gem, pickaxe, grounded-knife and rotating-door layers. All 88 backgrounds across the four inventoried cartridges matched native MiniMsx room rendering pixel for pixel. Clean binary backgrounds have no active actor SAT; authentic actor evidence is separate. This is a rendering/research milestone, not playable gameplay or independent hardware validation.

## Desktop room viewer

```sh
dotnet run --no-restore --project src/KingsValley1.Desktop -- /path/to/inventoried.rom /path/to/matching/rooms-final-capture-directory
```

The capture directory must contain a successful room-audit.json whose source identity and file hashes match. Generate it with the native room audit first. Controls: Left/Right change room; Page Up/Down change pyramid; G removes the next visible item as a rendering preview; R restores items; A toggles the first-room native actor snapshot; F1 opens the edition guide; Escape closes the guide or exits. These are viewer controls, not player movement.

The viewer uses MonoGame, native 256 by 192 pixel data, integer PointClamp scaling and ten native pixels of vertical padding inside a 256 by 212 presentation frame. It does not use bitmap backgrounds, write saves or run the Z80 emulator during viewing. Managed motion is available in the experimental player lab below; full gameplay remains unfinished.

See [desktop runtime and movement evidence](docs/DESKTOP_VIEWER.md) for controls, actual GPU captures, native player observations and the remaining managed-gameplay work.

## Experimental player lab

Press **P** in the viewer, or add `--player-lab` to its command line. **Left/Right** walk, **Up/Down** acquire stairs, **Space** jumps with empty hands or uses the held tool, and **R** restarts. The first managed movement slice uses native sprite poses, fractional motion and ROM-derived jump data. Eight controlled scenarios across four cartridge profiles matched the native player routine for **5,760 steps**. Native stair acquisition/traversal is now included. Gems, knives and pickaxes can now be collected; gems award 500 points and held tools use native poses. This is not full gameplay: original entry playback, player room transitions and campaign progression are unfinished. See [movement evidence and limitations](docs/PLAYER_MOTION.md).

The expanded motion audit now covers **12,960 controlled updates** across the four cartridge profiles, including stair acquisition, both slopes, pause/reversal, knife-on-tread entry and alignment rejection. See [stair controls and evidence](docs/STAIR_MOTION.md).

## Item collection

The player lab now checks native contact bounds for gems, knives and pickaxes, updates the score using native font data, and allows one held tool at a time. Collection timing and map cleanup matched **5,128 native routine cases** across four cartridge profiles. Three native held-tool sprite banks per profile also matched without differences. Space jumps with empty hands, throws a knife or digs with a pickaxe. See [item collection and validation](docs/ITEM_COLLECTION.md).

## Pickaxe use

Pickaxe digging now includes native strike animation, collision-map removal, lateral digging and tool consumption. **832 controlled scenarios / 24,768 updates** matched the four cartridge profiles, preserving their trap-brick and empty-map-ID differences. See [pickaxe behavior and revision evidence](docs/PICKAXE_ACTION.md). Active mummies and knife impacts are now included; original entry playback and campaign progression remain unfinished.

## Knife throwing and recovery

The player lab now throws held knives, renders native tile flight followed by native bounce/fall sprites, and returns landed knives to the collectible inventory at their new position. **1,824 scenarios / 37,302 updates** matched the four cartridge profiles, including their different launch guards. Mummy hits now award 100 points and trigger their native disappearance/reappearance sequence. See [knife behavior, graphics and validation](docs/KNIFE_ACTION.md).

## Active mummies

The player lab now simulates all five native mummy types: thinking, chasing, jumps, falls, stairs, appearance, knife impacts and stress-driven disappearance. **342,000 controlled AI updates**, **7,200 knife-contact cases** and **40 combined flight/impact scenarios** matched the four cartridge profiles. Native sprites, clouds and flashes are used throughout. Player contact death, reserve loss and retries are now included. See [mummy behavior and combat evidence](docs/MUMMY_GAMEPLAY.md).

## AI and code insights

Read [AI and Code Insights](docs/AI_AND_CODE_INSIGHTS.md) for an English overview of the reconstruction, the mummy decision system and measured code curiosities: fractional movement, hybrid knife rendering, delayed gem cleanup, digging counters, SCREEN 2 banks and cartridge revision fixes.

## Death and retry

Mummy contact now freezes the world, follows the cartridge-derived death delay and native column wipe, preserves score while rebuilding the attempt, and consumes one reserve. Five attempts lead to native Game Over text; R starts a new run. **12,600 contact cases** and native sound-gate/wipe comparisons passed across four profiles. Original entry playback and full audio remain pending. See [death rules and runtime evidence](docs/PLAYER_DEATH.md).

## Exits and linked-pyramid progression

After collecting all gems, the exit appears closed. **Jump against the lever on the left**, wait for the opening animation and walk into the stairs. Door/stair animation, one-time completion bonuses and linked destination entry now run in the managed game, preserving score and reserve lives. Revisiting completed pyramids does not restore their gems or duplicate the bonus. See [native exit progression and evidence](docs/EXIT_PROGRESSION.md).

The original 15-pyramid map travel presentation now runs between linked exits, including native arrows, flashing node outlines, wipes and map music. Smooth room scrolling and ending screens remain unfinished. A controlled round trip through pyramids 01 and 02 was checked for all four cartridge profiles; this is not a claim that the full campaign has been played through.

## Expanded campaign verification

All 95 disk room backgrounds matched the native routines. Across those rooms, 68,400 controlled player updates and 172 rotating-door cases matched with zero differences. An actual MonoGame run completed pyramid 1 and entered pyramid 2 with 4,000 points. These checks are separate from a full campaign playthrough, which is pending. Page Up/Down starts neighboring expanded pyramids for testing. The disk editor, native inter-stage/ending presentation remain unfinished. Expanded falling walls have 90 native comparison cases / 72,000 updates with zero differences.

