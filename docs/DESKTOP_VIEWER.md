# Desktop room viewer and native movement observations

## Run

```sh
dotnet run --no-restore --project src/KingsValley1.Desktop -- /path/to/inventoried-cartridge.rom /path/to/rooms-final-capture-directory
```

Requires a prior successful --audit-rooms export for the same cartridge. Source identity and all recorded output SHA-256 values are checked before loading. The viewer rebuilds map/name-table data and creates textures from native VRAM at runtime; it does not load static room bitmaps or execute the Z80 emulator. The first-room actor snapshot is rendered as a separate transparent texture.

Controls:

| Key | Action |
| --- | --- |
| Left / Right | Previous / next room within the current pyramid |
| Page Up / Page Down | Previous / next original pyramid |
| G | Remove the next collectible in the current room as a rendering preview |
| R | Restore the current pyramid's items |
| A | Toggle the native actor snapshot, available only for pyramid 1 room 1 |
| F1 | Open, advance and close the original/expanded edition guide |
| Escape | Return from the guide, otherwise exit |

The viewer intentionally labels itself ROOM VIEWER. Arrow keys select rooms; they do not control a player. No game saves, extracted-content roots or sibling projects are modified. The game window is resizable and uses PointClamp with integer scale. The native 256 by 192 display is centered with ten native black rows above/below inside a 256 by 212 presentation frame. Windows smaller than the native frame retain scale one and may crop; no fractional stretch is introduced.

## Edition guide

The two F1 pages use the authentic cartridge font patterns, assembled at runtime. They distinguish the original complete 15-pyramid cartridge from the expanded 60-level disk/editor edition, including current support limitations. Full filenames, hashes and evidence are in [ROM_GUIDE.md](ROM_GUIDE.md).

Passing the identified supplied expanded disk directly to the viewer reports its correct edition and explains that disk gameplay is unfinished. No 60-level gameplay or complete disk extraction is claimed.

## Runtime verification

The actual MonoGame window was run at 1024 by 848 with automated observation steps: first room, one collectible removed, pyramid 2 room 2, native first-room actor snapshot, original-edition guide and expanded-edition guide. BMP screenshots are read from the real GPU back buffer; they are evidence only, not shipped backgrounds. Local evidence is under artifacts/desktop-smoke-02 with runtime.json. The two guide pages and native room display were visually reviewed. Integer viewport calculations also have unit checks for 3840 by 2160; that unit check alone is not a 4K GPU runtime claim.

## Native movement trace

```sh
dotnet run --no-restore --project tools/KingsValley1.Probe -- /path/to/inventoried-cartridge.rom artifacts/new-movement-trace --trace-movement
```

The trace waits for native playing status, alive flag, completed entry animation and player-control flag, then records 300 observations during idle, right, left, held jump and held jump/right input intervals. Raw observations include integer/fractional X, Y, room, native timer, facing, status, held item and alive flag. Input labels describe requested buttons, not proof that every request triggered a jump. The final interval contains a player death; it is preserved, not treated as successful motion.

For the local dda0 profile, the player-ready gate was reached at probe frame 758. The right/left intervals observed native horizontal displacement and the jump interval observed the jumping player state. Evidence remains in artifacts/movement-dda0-01/movement-trace.json. Addresses were interpreted from the research disassembly and checked by native state observations. Probe frames/instruction budgets are not independently measured hardware timing.

## Remaining work

This milestone delivers the interactive room viewer and the first native movement dataset. It does not implement a managed player controller, collision model, enemy simulation or sprite animation. Those need more reference scenarios, including wall/stair contacts and repeatable jumps, then C# behavior comparisons. Independent openMSX/hardware validation and complete expanded-disk extraction remain pending.

## Player-lab follow-up

An experimental managed walking/jumping mode is now available through P or --player-lab. See [PLAYER_MOTION.md](PLAYER_MOTION.md) for controls, native differential comparisons and remaining mechanics. The earlier movement-trace limitations above describe that earlier research milestone, not a claim that the controller is still wholly absent.

The stair follow-up is also available in PLAYER LAB: Up/Down acquires a native stair entry, then Left/Right traverses it. See [STAIR_MOTION.md](STAIR_MOTION.md) for native comparison and runtime evidence.

## Collection milestone capture follow-up

Collection diagnostics now render into a preserved GPU render target and present that target to the window at 1:1 physical size. BMP evidence reads this target instead of the default window back buffer. An earlier gem run had partially missing pixels in a back-buffer readback, while its CPU background data and a later run were correct; the exact driver/window cause was not established. The explicit target removes that dependency from diagnostic capture. All 12 subsequent gem/knife/pickaxe frames matched their CPU backgrounds outside the player region. See [collection evidence](ITEM_COLLECTION.md).
