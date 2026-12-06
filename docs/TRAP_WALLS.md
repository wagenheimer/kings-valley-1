# Cartridge trap walls

Seven of the cartridge's fifteen pyramids hide falling walls: 13 in all, in pyramids 2, 3, 5, 6, 8, 10 and 12. Until now the remake only ran them on the expanded disk. The cartridge session now runs them too, with the rules of the revision the player supplied.

## What the original does

`tickGame` calls `MurosTrampa` after the exits and before the pickaxe and mummy checks. Each wall has a five-byte record at `E3FF`: state, Y, X fraction, X and room.

**Starting.** A wall in state 0 waits until Vick's X (with the room) and Y equal its trigger point. Vick's status does not matter: a jump through the trigger point starts it too. `trampaTecho` then counts the empty map cells above the trigger, up to the first non-empty one, and moves the wall's Y up by that many cells. The wall enters state 1.

**Falling.** In state 1 the wall moves down 4 pixels whenever `timer & 1Fh` is zero. It writes map ID `19h` (Y not a multiple of 8) or `1Ah` (a multiple of 8) into its column and draws the tile. A grounded Vick (status 0) whose head row holds one of those IDs at X+5 or X+11 is crushed: death music `1Dh` and `flagVivo` cleared.

**Stopping.** When the wall reaches a non-empty cell on a whole row:

- a platform or wall (`1xh`) closes it (state 2). The cell becomes `13h`, or keeps `14h` on the bottom edge;
- anything else, such as an object, holds it until the cell clears.

## The two cartridge programs

The annotated disassembly marks the corrections of the second program with `VERSION2`. Four of them change the walls, and revision `bbbb` is the first program:

| | First program (`bbbb`) | Corrected program (`dda0`, `43dc`, `a438`) |
| --- | --- | --- |
| Starting height | 4 pixels below the ceiling search | exactly the ceiling search |
| Timer on start | cleared to 0 | untouched |
| Object below | `trampaChoca` lowers the X fraction instead of Y, so the wall keeps going and its next half brick covers the object | the wall waits above it |
| Map ID 1 below | treated like an object | closes the wall |

The disk's routine (`$AEBD`) is a third variant: it starts 4 pixels low and clears the timer like the first program, but waits above objects like the corrected one.

## How the remake plays it

`TrapWallAction` takes a `TrapWallRules` value: `ExpandedDisk`, `CartridgeFirst` or `CartridgeRevised`. `RoomViewerSession` picks it from the source revision and builds one action per wall at each stage start or retry. Wall cells are ordinary map IDs, so the room renderer draws them with the cartridge's own tile table; no wall art is generated.

Cartridge saves made before this change hold no wall states. They still load, with the walls untouched.

## Verification

`KingsValley1.Probe <rom> <new-directory> --audit-traps` boots the cartridge to the living first-stage gate, then for every wall:

1. loads the pyramid with native `setupStage`;
2. runs native `MurosTrampa` and the managed walls side by side for 800 updates;
3. compares, after each update, every wall's state and Y, the timer, the crushing decision and the whole map column of every wall.

Three scenarios run for each wall: Vick stays on the trigger, Vick leaves after starting it, and Vick passes the trigger in the air.

| Revision | Rules | Cases | Walls started | Crushes | Updates | Differences |
| --- | --- | --- | --- | --- | --- | --- |
| `dda0` | corrected | 39 | 39 | 12 | 31,200 | 0 |
| `43dc` | corrected | 39 | 39 | 12 | 31,200 | 0 |
| `a438` | corrected | 39 | 39 | 12 | 31,200 | 0 |
| `bbbb` | first | 39 | 39 | 10 | 31,200 | 0 |

`--audit-expanded-traps` still passes on the disk (90 cases, 72,000 updates, no differences).

## Not covered

- **Above the top row.** If the ceiling search runs past row 0, the original writes its brick into the RAM just before the map. The managed map has no such row, so that write is skipped. No cartridge wall reaches it.
- **Independent verification.** The comparison runs native code inside MiniMsx; openMSX or real hardware is separate work.
