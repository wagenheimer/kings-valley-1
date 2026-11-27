# King's Valley I Remake

An independent reconstruction project for Konami's original King's Valley.
Status: native capture and structural extraction research; no playable remake or independently validated extraction yet.

## Build and test

Requires the .NET 10 SDK or a newer SDK capable of targeting .NET 10.

```sh
dotnet build KingsValley1.slnx
dotnet test KingsValley1.slnx
dotnet run --project tools/KingsValley1.Tool -- inspect /path/to/cartridge.rom
```

Inspection reads a raw file, computes SHA-1/SHA-256 and checks exact size/hash against six catalog entries. It does not alter the source, extract content or claim a cataloged ROM is playable. ZIP and disk images are not implemented. Exit codes: 0 recognized catalog identity, 1 unknown image, 2 usage/read error.

Target game stack: C# / .NET 10, MonoGame, Nez and Gum. Those game dependencies are not integrated yet.

See [project roadmap](docs/PROJECT_PLAN.md), [first milestone](docs/IMPLEMENTATION_PLAN.md), [ROM catalog](docs/ROM_CATALOG.md) and [reuse audit](docs/REUSE_AUDIT.md).

No ROMs, extracted assets or patched images are included. No public software license is selected yet.

## Native capture research

A separate [native capture probe](docs/NATIVE_CAPTURE.md) now boots the four locally inventoried 16 KiB images through the pinned MsxAudio MiniMsx core and records VRAM/register snapshots. Title and Pyramid 01 were visually observed for one image. This is research evidence, not independently validated extraction or a playable remake. Clone with submodules before building.

## Structural pyramid export

The [stage extractor](docs/STAGE_EXTRACTION.md) exports all 15 pyramid structures from each of the four inventoried raw cartridges. Terrain, exits, enemies, items and mechanisms stay separate. A manifest records source identity and output hashes. Sixty terrain comparisons against the native Z80 setup routine in MiniMsx passed; independent reference validation remains pending.

```sh
dotnet run --project tools/KingsValley1.Tool -- extract-stages /path/to/cartridge.rom artifacts/new-stage-export
```

## Native room assembly

The [room assembler](docs/ROOM_ASSEMBLY.md) now reconstructs terrain and stairs with separate gem, pickaxe, grounded-knife and rotating-door layers. All 88 backgrounds across the four inventoried cartridges matched native MiniMsx room rendering pixel for pixel. Clean binary backgrounds have no active actor SAT; authentic actor evidence is separate. This is a rendering/research milestone, not playable gameplay or independent hardware validation.
