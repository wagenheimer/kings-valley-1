# Level editor: design

🇧🇷 [Leia em português](LEVEL_EDITOR.pt-BR.md)

Status: **design approved by the owner on 2026-12-05; phases 1–3 implemented, phase 4 planned.**

King's Valley I gets a modern level editor that edits pyramids in a portable, project-defined format and
test-plays them in the existing measured gameplay lab. It never writes into the cartridge, the disk image or
the extraction cache, and the repository contains no level data: every room starts from content extracted
from the player's own cartridge, or from a blank room.

This is **not** the 1988 disk's native Edit mode. That editor and its save format are separate research;
compatibility with it needs its own evidence.

## What the King's Valley II editor teaches

The KV2 remake (`KingsValley2-OpenSource`) has a working editor: a Nez scene with a code-built Gum
workspace. It was studied as a design reference. **No source is copied**; both projects are MIT and by the
same owner, but `AGENTS.md` requires a provenance audit before importing code, and the KV2 types are tied to
sequel data (`TerrainKind`, coffins, soul stones, 8×8 room grids).

| Keep (proven in KV2) | Improve (weak in KV2) |
| --- | --- |
| Versioned JSON envelope (`format`, `version`), size and depth limits | KV2 wraps the raw extractor JSON and re-parses a ROM template on every save, so metadata leaks from the last loaded stage. KV1 uses a typed, self-contained document. |
| Atomic save (temp file + move), refusal to write into game data | KV2 keeps everything in one 2,427-line scene with ~1,200 lines of dead legacy editor. KV1 splits a UI-free core library from a thin desktop view. |
| One stroke = one undo step, history cap | KV2 tools are integer indices in switch statements. KV1 has explicit tool and command types with unit tests. |
| Test-play and return with the editor state intact | KV2 returns through statics checked in six places of `GameScene`. KV1 has one test-play owner with one exit check. |
| Integer zoom, pixel-exact canvas, keyboard shortcuts | KV2 validation is structural only. KV1 also validates gameplay: entry door, gems, stairs that reach a floor, door destinations, overlapping objects. |
| Recovery autosave, unsaved-change prompt | KV2 cannot move or edit an object after placing it. KV1 selects, moves and changes object variants. |
| — | KV2 tool behaviour has no unit tests. KV1 tests every tool on synthetic bytes. |

## Shared pieces

- **`Wagenheimer.MsxGraphics`** (submodule): SCREEN 2 decoding for the canvas, unchanged.
- **Room assembly and rendering** (`NativeRoomAssembler`, `NativeRoomRenderer`): the editor draws exactly
  what the game draws, from the same tile table and pattern banks.
- **Gameplay lab** (`RoomViewerSession`): test-play uses the real session with the custom stage swapped in.
- **Not shared yet:** KV2's `EditorHistory`, world camera and file dialogs are good candidates for a common
  `Wagenheimer.MsxEditor` library later. That needs the provenance audit and a change in the KV2 repository,
  so it is phase 4, not now.

## Architecture

```
KingsValley1.Editor (net10.0, no MonoGame)      KingsValley1.Desktop
  CustomLevel, LevelObject, LevelDoor             LevelEditorScreen  (draw + input only)
  CustomLevelFormat  (JSON read/write)            RoomViewerGame     (hosts the screen,
  LevelConverter     (NativeStage <-> level)                          owns test-play)
  LevelValidator
  LevelEditor        (tools, selection, history)
  EditHistory        (undo/redo)
  CustomLevelStore   (user-data folder)
```

The core library has no graphics dependency, so every tool, command, conversion and validation rule is
tested with synthetic stages. The desktop screen translates mouse and keys into `LevelEditor` calls and
draws the result.

## Data model

A KV1 pyramid has 1–3 rooms of 32×22 cells (8×8 pixels). It holds:

- **terrain**: one tile ID per cell (the cartridge only uses empty `00` and brick `12`; the disk uses more);
- **up to four door slots** (exits): position, destination pyramid, direction;
- **objects**: mummy, gem, knife, pickaxe, stair; the disk adds rotating door and trap wall.

Each object has a kind, a room, a cell position and a **variant byte** that keeps the native meaning
lossless: gem colour (high nibble), mummy type (0–4), stair direction (bit 0 = right), rotating-door height
and orientation. The editor shows the decoded meaning; the file keeps the byte.

## File format: `.kv1level`

UTF-8 JSON, at most 1 MiB, depth at most 16, written atomically.

```json
{
  "format": "kingsvalley1.level",
  "version": 1,
  "name": "My first pyramid",
  "author": "",
  "edition": "cartridge",
  "sourceSha1": "<sha1 of the cartridge whose graphics are used>",
  "templatePyramid": 1,
  "derivedFrom": "cartridge pyramid 01",
  "rooms": 2,
  "terrain": ["0000121212...", "..."],
  "doors": [ { "slot": 0, "room": 0, "x": 32, "y": 152, "destination": 2, "direction": 1 } ],
  "objects": [ { "kind": "gem", "room": 0, "x": 64, "y": 96, "variant": 80 } ]
}
```

- `edition` is `cartridge` (1985, 15 pyramids) or `disk` (1988 expanded disk).
- `terrain` has 22 rows; each row is `rooms × 32` cells written as two hex digits per cell.
- `edition` + `sourceSha1` say which extracted graphics draw the level. `templatePyramid` picks the room
  graphics (pattern and colour banks) from that pyramid. These are references to the player's own
  extraction, never embedded content.
- Positions are pixels inside the room, as the game stores them.
- Unknown fields are rejected, so a typo never silently disappears.

**Sharing.** A level copied from an original pyramid contains that pyramid's layout, which is Konami's
design. The editor marks such files as `"derivedFrom": "cartridge pyramid 03"` and the docs ask players to
share only their own designs. A **blank level** starts with an empty room and a border wall.

Files live in `%LOCALAPPDATA%/KingsValley1/Levels/` (or `--cache-root`), separate from saves and from
the extraction cache.

## Validation

| Severity | Rule |
| --- | --- |
| Error | No door, so the player has no entry |
| Error | A stair does not reach a floor, or an object leaves the map (same check as the game's assembler) |
| Error | A door destination is outside the edition's pyramid count |
| Error | Terrain uses a tile ID the edition's tile table cannot draw |
| Warning | No gems: the exit opens immediately |
| Warning | Two objects on the same cell |
| Warning | More mummies than any original pyramid uses |

Errors block test-play; warnings do not. Saving is always allowed, so unfinished work is never lost. Each
issue carries a room and a cell, and the editor jumps to it.

## Phased plan

1. **Phase 1 — core editor (done).** Open any pyramid of the active edition as a new level, paint
   and erase terrain, place, select, move, delete and change objects, undo/redo, save/load `.kv1level`,
   validation panel, test-play in the gameplay lab and return with the document intact. Entry:
   `--editor` and **LEVEL EDITOR** in the startup menu.
2. **Phase 2 — workflow (done).** Level browser with thumbnails, blank-level template, recovery autosave,
   unsaved-change prompt, rectangle select with copy/paste, flood fill, door editing (destination,
   direction), add or remove rooms, room minimap.
3. **Phase 3 — play (done).** Playing custom levels from the main menu, reachability hints (can every gem be reached by walking, stairs and
   jumps), mouse and gamepad parity.
4. **Phase 4 — shared editor library.** After a provenance audit, move the common pieces (history,
   world camera, file dialogs, document envelope) into a shared `Wagenheimer.MsxEditor` package used by KV1
   and KV2. Research the 1988 disk's native editor format as a separate import path.

## Using the editor

Open it with **LEVEL EDITOR** in the main menu (after the Konami logo and the title), in the **ESC** menu
during play, or with `--editor`. It starts on the level browser, so opening a saved level or one of the game's
pyramids is the first choice; **ESC** there edits a copy of pyramid 01. If the last session left unsaved work,
the editor reopens that work instead.

The screen is a workspace arranged like the King's Valley II editor, in a frame 300 pixels high scaled to the window. A wide window widens the frame (up to 800 × 300), so the
docks move to the sides and the level view in the middle grows:

- **Toolbar:** NEW, OPEN, SAVE, FROM GAME (the browser at the game's pyramids), UNDO and REDO on the
  left; CHECK (next problem) and TEST on the right. Below it, the level name with *UNSAVED CHANGES* or *SAVED*,
  and KEYS and BACK.
- **Toolbox (left):** TERRAIN or OBJECTS, the tile palette at double size or the object list (each object with
  its picture, in the colour, type or direction it will be placed with), and the paint mode: SELECT, BRUSH (PLACE
  for objects), FILL and ERASE.
- **Level view (middle):** the room being edited, as large as the space allows, with GRID, WHOLE and MAP, and the
  level's problems under it; click a problem to see its room and cell. **WHOLE** (or **Z**) zooms out to every room side by side; click in any room to edit it
  there. The view is drawn at the window's own resolution, so it stays sharp at any size. Doors are drawn with the
  game's own door art: the entry door open, with an **IN** plate, the others closed with **OUT**; each has a
  **TO nn** plate with its destination. While placing, the object under the mouse is shown faintly where a click
  would put it (a stair climbs to the terrain it would reach).
- **Inspector (right):** the selected object or door with its picture, PREV/NEXT (variant or destination), DIR and
  DELETE. While placing with nothing selected, it shows what the next click puts down: PREV/NEXT choose the gem
  colour, the mummy type, the stair direction (UP RIGHT or UP LEFT) or the rotating door's shape before placing.
  Changing a placed object also makes the next ones match. Otherwise it shows the level's counts and what a click
  does with the current tool. ROOMS shows each room's own picture, two to a row, drawn sharp at the window's
  resolution (click one to edit it; **+** and **−** add and remove rooms); CLIPBOARD has COPY and PASTE; CHECK has
  PROBLEM (next problem) and HINTS (reachability).
- **Status line:** the last message, the room and cell under the mouse with what is on it (a tile, an object or a
  door), and the current room.

With PLACE, clicking an object that is already there picks it up instead of adding another: drag to move it, as
SELECT does. The same goes for a door while placing doors.

Every command is a button; the keys below remain shortcuts.

| Keys | Action |
| --- | --- |
| **1–5** | Paint, erase, place, select, fill |
| Left / right button | Use the tool / erase |
| **Tab**, wheel | Next tile or object kind |
| **,** **.** | Change the selected object's variant or the selected door's destination; with nothing selected while placing, the variant the next object gets |
| **D**, **Shift+D** | Change the selected door's direction |
| **Del** | Delete the selection or clear the selected area |
| **Ctrl+C / Ctrl+V** | Copy the selected area (or object) / paste it at the mouse |
| **Q E**, arrows | Previous / next room; or click a room under **ROOMS** |
| **Ctrl+Ins / Ctrl+Del** | Add a room after this one / remove this room (also **Ctrl++ / Ctrl+-**, or **+** / **−** next to ROOMS) |
| **PgUp PgDn** | Start a new level from another original pyramid |
| **Ctrl+Z / Ctrl+Y** | Undo / redo |
| **Ctrl+S** | Save |
| **Ctrl+O** | Level browser: thumbnails, open, delete (**Del**, then **Y**), new blank level; **V** switches between list and cards |
| **Ctrl+N** | New blank level: one walled room with an entry door |
| **N**, **G** | Jump to the next problem, toggle the grid |
| **H** | Reachability hints: list gems that walking, jumps and stairs may not reach |
| **M** | Level map: every room side by side; **PgUp/PgDn** page through the game's own pyramids and **Enter** opens one as a copy |
| **Z** | Whole level: every room side by side in the level view, editable; **Z** again shows one room |
| **Esc** | Clear the selection, then go back to the main menu (it never quits the game) |
| **F5** | Test-play; **Esc** or **F5** returns, and clearing the pyramid or a Game Over also returns |
| **F6** | Test-play with the player standing in the cell under the mouse (or the pad cursor); losing a life restarts there |

With a gamepad, the stick or D-pad moves a cell cursor, **A** uses the tool, **B** erases, **X** changes
tool, **LB/RB** change tile or object, **LT/RT** change room, **Y** undoes, **START** test-plays and **BACK**
opens the levels; clicking the left stick opens the level map and the right stick toggles the whole level. In dialogs, up/down move, **A** confirms and **B** cancels; in the unsaved-changes prompt
**X** discards. During play the stick or D-pad moves and **A** jumps, like the arrows and space.

### Level browser

The level browser (**Ctrl+O**) also lists the game's own pyramids (**GAME PYRAMID 01** onwards); opening one
makes a copy to edit.

The browser opens in cards: two large cards per row with a picture of the whole level, its name and its room,
gem and mummy counts. The mouse wheel scrolls the cards or the list, and the scrollbar on the right can be
clicked or dragged. The pictures are drawn a second time at the window's own resolution, so they stay sharp
in a large window instead of being enlarged from the 480 × 300 layout. The picture shows every room side by side, drawn with the game's own artwork (the play area,
without the score lines) and reduced by averaging each block of pixels, so it stays sharp. The arrows move in
both directions. **V** (**X** on a gamepad, or the button in the corner) switches to a list of names with the
highlighted level (all its rooms) on the right. A level from another cartridge or disk, which cannot be drawn with
this edition's artwork, falls back to the schematic `LevelThumbnail`: one pixel per cell with terrain families
and objects in their own colours. The idea of stage thumbnails comes from the King's Valley II editor
(`StageThumbnail`, same author); no code is copied.

**CUSTOM LEVELS** in the startup menu opens the same browser in play mode: **Enter** plays the highlighted
level as a game of its own (leaving it through a door ends the game), and **Esc** returns to the menu. Leaving a game with **Esc**,
finishing it or a Game Over returns to the browser.

### Reachability hints

**H** drives the game's own player physics from every door: walking, falling, jumping and stairs. Gems it
never touches get a warning marker. Digging, knives, mummies, trap walls and turning doors are not simulated,
so a gem behind a wall the pickaxe can open is reported too. Hints disappear after the next edit; press
**H** again.

With the **SELECT** tool, dragging on an object or door moves it; dragging on an empty cell selects an area.
Pasting replaces what lies under the pasted area, as painting does, and is one undo step.

Anything that would throw away unsaved work (opening another level, a new level, leaving) asks first:
**S** saves, **D** discards, **Esc** cancels. While a document has unsaved changes, the editor writes a
recovery copy to `Levels/Recovery` in the user-data folder every fifteen seconds and when the window closes.
The next time the editor opens, it reopens that work. Saving or discarding removes the copy.

A level holds up to two rooms on the cartridge and three on the disk, because the cartridge packs the room
number in one bit. Rooms past the template pyramid's own count borrow its last room's graphics.
Test-play enters through the lowest used door slot, marked **IN** on the canvas.

`--editor-smoke <new directory>` runs a scripted session on your own extraction (edit, undo/redo, test-play,
return, area paste, a blank two-room level, the browser, reachability hints, playing a saved level, the
unsaved-changes prompt and the play browser) and writes BMP captures and a summary there. Its levels and
recovery copy stay in `user-data` inside that directory.

## Tests

All editor tests use synthetic stages built in code. No ROM, disk or extraction is needed:
format round-trip and rejection of malformed files, conversion to and from `NativeStage`, every tool,
undo/redo grouping, validation rules, the store's atomic writes, flood fill, area copy/paste, adding and
removing rooms, the blank template, deletion and the recovery copy.
