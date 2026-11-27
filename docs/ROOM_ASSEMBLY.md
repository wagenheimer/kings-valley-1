# Native room assembly and item layers

## Reproduce

```sh
dotnet build KingsValley1.slnx
dotnet test KingsValley1.slnx
dotnet run --no-restore --project tools/KingsValley1.Probe -- /path/to/inventoried.rom artifacts/new-room-audit --audit-rooms
```

A new output directory is required. This remains a CPU-only research tool, not a playable desktop game.

## Runtime data assembly

NativeRoomAssembler takes a decoded stage and constructs the native 96-cell-stride map with 24 rows. It retains native row zero and renders rows 1 through 22 into SCREEN 2 name-table rows 1 through 22; HUD row zero and footer row 23 are preserved from native capture evidence.

The terrain is expanded from native half-map bitmaps. Native assembly order is preserved: gems and their three sparkles, pickaxes and rotating doors precede stair construction. Stairs stop at native nonempty endpoints. Knives can then be initialized in a separate pass, retaining the special map IDs for knives over stair treads.

Background data contains terrain and stairs. Gems, pickaxes, grounded knives and rotating-door cells are separately removable layers keyed by source object index. Compose(hiddenObjects) restores background cells rather than retaining baked item pixels. Actor records do not paint the background. Exit animation and trap-wall activation are not implemented in this milestone.

NativeRoomRenderer resolves map IDs through each cartridge's genuine tile-pointer table. No placeholder patterns or artwork are generated. It rebuilds only the room name table and disables active actor SAT entries in background products. Original pattern/color data stays binary; no PNG background is created or shipped. Raw actor SAT, sprite-pattern bytes and decoded actor indices from the first captured room are saved separately.

## Measured native entry points

| Profile | Graphics/state initialization | Draw room | Initialize grounded knives | Tile lookup table |
| --- | --- | --- | --- | --- |
| dda0 / 43dc / a438 | 0x4FEE | 0x5D54 | 0x57FF | 0x5D8B |
| bbbb | 0x4FC9 | 0x5D31 | 0x57DA | 0x5D68 |

Full profile hashes are documented in STAGE_EXTRACTION.md. Entry points were located in supplied cartridge bytes, with the existing annotated disassembly used as a reference. No cartridge data is embedded in implementation or unit tests.

## Verification

- Twenty-seven unit tests passed, including synthetic stair endpoints, separate actor records, item removal, knife/stair restoration, strict missing-pattern errors and HUD/footer alignment.
- All four inventoried 16 KiB images produced 22 room backgrounds each: 88 background comparisons.
- Native maps were compared both after native stage setup and after native grounded-knife initialization. Zero differing cells in the final runs.
- Rebuilt SCREEN 2 background indices were compared pixel by pixel against the native draw-room output. Zero different pixels in all 88 final comparisons.
- The first room's clean background, full initial item layer and one-gem-removed presentation were visually inspected at 256 by 192. Removing the gem also removes its sparkles; the other items remain visible.
- Source images remain unchanged. Generated evidence and ROM-derived content stay under ignored artifacts directories.

An early audit skipped the native loadGameGfx initialization between stages. Stale rotating-door counters caused false mismatches in later rooms. The corrected audit invokes the actual native graphics/state-clear routine before each stage setup, following unpackStage's sequence. Earlier failed evidence remains in artifacts/rooms-dda0-01 and -02; final results are artifacts/rooms-final-<hash-prefix>.

## Output contract

Each room exports a composed .vram.bin, a clean -clean.vram.bin, eight .registers.bin bytes and -layers.json. Layer cells contain native map IDs, not drawn bitmap placeholders. First-room .rgb previews are 256 by 192 RGB24; optional local BMP inspection copies are previews only. The final room-audit.json records source SHA-1/SHA-256, native routine addresses, per-file SHA-256, per-room comparisons and overall Passed state. A directory without this final report is incomplete. Files created later for manual viewing are outside the recorded manifest.

## Limits

This proves agreement with native Z80 routines executed inside MiniMsx, not independent openMSX or hardware fidelity. Geometry rendering and initial object placement are covered; gameplay, collisions, enemy movement, exit animation, sprite animation and collection effects driven by actual player input are not yet implemented or validated. The collection preview exercises layer removal only. The preserved actor frame is extraction evidence, not a complete sprite animation set. Catalog ExtractionValidated remains false pending independent validation and complete inventory checks.

Next milestone: load these binary graphics and assembled maps into a desktop room viewer, add separately rendered actor poses, then measure player movement and collisions against reference execution before implementing simulation.
