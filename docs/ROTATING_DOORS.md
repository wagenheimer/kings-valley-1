# Rotating doors

The 1985 cartridge and the 1988 disk share one rotating-door implementation. The disk copy was relocated and gained a room check; the logic is otherwise byte-for-byte the same.

| Step | Cartridge (dda0, 43dc, a438) | Cartridge (bbbb) | Disk |
| --- | --- | --- | --- |
| Push check in player motion | `$4CC1..$4CED` | `$4CC1..$4CED` | `$98A0..$98CC` |
| Activation | `$69DC` | `$69C9` | `$B094` |
| Animation step, every frame from the main loop | `$694B` | `$6938` | `$B003` |
| Animation table (40 bytes) | `$6A7B` | `$6A68` | `$B13D` |

## Behaviour

- Walking into a door tile (`$50` or `$53`) counts blocked steps. The sixteenth sets player status 6 with an action wait of 32, requests sound 3 and jumps to the activation. That jump returns from the motion routine, so the walking frame is not advanced on that call.
- Doors turn one way. From the other side the blocking tile is `$51` or `$52`, which is not pushable.
- Activation looks for a door whose Y, plus the height offset, and X, eight pixels in front of the player, match. The cartridge compares only Y and the low byte of X; the disk also compares the room byte.
- The animation advances once every eight timer counts: five frames from the native table (eight pattern numbers each, up to four rows by two columns), then the collision tiles swap between `$50/$51` and `$52/$53`.
- After all gems are taken, the doors are removed with the native blank IDs 0 and 1 (see [exit progression](EXIT_PROGRESSION.md)).

`RotatingDoorProfile` finds the step routine by signature and reads the table its `LD DE,nnnn` names, so no address is hard-coded at runtime. `RotatingDoorAction` and `PlayerMotion` serve both editions.

## Evidence

`KingsValley1.Probe <rom> <new-dir> --audit-rotation` runs every cartridge door from both sides:

- native activation plus 48 timer calls of the native animation, comparing the collision map and the name table;
- a 160-call push through the native motion routine, comparing the player's X, Y, status and frame plus the map and name table every call.

| Cartridge | Activation and animation | Push | Blocked sides | Doors never opened |
| --- | --- | --- | --- | --- |
| dda0, bbbb, 43dc, a438 | 20 cases, 0 differences each | 20 cases, 0 differences each | 10 each | 0 |

The first push run found one difference per opening door, on the sixteenth push: the managed player advanced its walking frame. The fix applies to the disk as well; the disk audit (`--audit-expanded`) still reports 68,400 motion calls and 172 door cases with 0 differences. These are MiniMsx comparisons; independent hardware verification remains separate.
