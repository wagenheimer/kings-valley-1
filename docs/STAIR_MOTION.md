# Managed native stair traversal

Implementation date: 2026-11-28.

## Controls and behavior

In PLAYER LAB, hold Up with Left/Right near the bottom of a stair to acquire an ascending tread. Hold Down with Left/Right at an aligned upper entry to descend. Once attached, Left/Right traverses the diagonal; releasing horizontal input pauses movement. Press R to reset the lab or P to return to the room viewer.

Acquisition uses native map IDs, not procedural slopes or collision approximations. Ascending entry depends on the player's position within the tile and accepts the native special knife-on-tread IDs. Descending requires X modulo 8 equal to 4 and a native top-entry tile. Entry applies the native vertical alignment correction. Direction reversals preserve the same stair orientation.

Stair movement occurs on alternate managed player updates, matching the native timer mask in the controlled audit. The actor advances one pixel horizontally and vertically on those updates. The native endpoint test requires an aligned position and a platform-family tile under the center of the actor; the controller then returns to walking. Animation counters retain the native behavior while paused or waiting on the alternate update.

## Reference comparisons

The differential motion audit now has 18 scenarios, each with 180 player updates, for each of the four inventoried cartridge images. This totals 12,960 compared records. The original walking/jump/fall cases remain included. New stair cases cover ascending/descending both slopes, pause/resume, reversing direction, a knife on the initial tread and rejected misaligned entries. A further Up+Jump clearance case preserves the native distinction between jump-only input and combined input.

Fields compared after every update are X, fractional X, Y, player state, facing and animation frame; stair orientation is also compared while attached. Startup speed is checked against native RAM. Audit evidence is under ignored artifacts/stair-audit-verified-<hash-prefix>.

The first stair audit's descending-left fixture continued beyond the room boundary after completing the stair, exposing a native local-X wrap versus managed global-X comparison. Room transitions are not implemented in this milestone. The revised controlled stair fixtures include native wall tiles at both room edges, so they test stair traversal and subsequent in-room movement without claiming room-transition equivalence. Earlier evidence is preserved; no existing export was overwritten.

These are native-cartridge-routine comparisons inside MiniMsx. Independent openMSX/hardware timing and full campaign validation remain pending.

## Actual desktop evidence

The --stair-smoke diagnostic positions the actor at an entry selected from the authentic first-room map, then holds the native descending input combination. It does not author a new background or substitute a fabricated stair. The actual MonoGame window was exercised and captured from its GPU back buffer. Local evidence: artifacts/stair-lab-smoke-01.

The trace included 83 managed updates in stair state. The actor moved from X=92, Y=72 through the diagonal to lower platforms; overall trace ranges were X=19..92 and Y=72..136. A mid-descent GPU capture was visually inspected. Render frames and managed update counts remain separate.

## Remaining work

Item collection is implemented in the [following milestone](ITEM_COLLECTION.md). Tool use, rotating-door interactions, active enemies, room transitions, deaths, campaign progression and audio remain unfinished. Expanded disk loading and its complete 60-level extraction are still separate pending work. Existing original/expanded edition guidance remains available through F1.
