# Active mummies and knife impacts

The original-cartridge player lab now runs managed mummy AI and lets flying knives hit active mummies. Native tables define appearance, speed, stair cadence, thinking, sprite patterns and impact bounds. The desktop host still does not execute the Z80 emulator during play.

## Types and behavior

| Native type | Palette index | Horizontal speed per routine update | Thinking counter | Stair timer mask |
| --- | --- | --- | --- | --- |
| 0 | 15 | 0x0050 / 256 pixels | 3 | 3 |
| 1 | 9 | 0x0050 / 256 pixels | 3 | 0 |
| 2 | 4 | 0x00A0 / 256 pixels | 0 | 1 |
| 3 | 8 | 0x00A0 / 256 pixels | 0 | 0 |
| 4 | 10 | 0x00B0 / 256 pixels | 3 | 3 |

A zero stair mask moves every update; mask 1 permits every other timer count and mask 3 permits every fourth count. These are native logic updates, not independently measured hardware durations. The table values are read from each cartridge, not authored presets. Campaign loop difficulty increases remain pending with campaign progression.

Implemented states are walking (0), jumping (1), falling (2), stairs (3), hidden waiting (4), appearing (5), knife impact (6), thinking (7) and stress-driven disappearance (8). Decisions consider relative player height, nearby stairs and drops, obstacles, room position and the native neighboring-room surprise guard. Wall stress, direction reversal, trapped behavior and native jump tables are retained.

The initial hidden counter is 16 and advances only on even timer counts, followed by an appearance counter of 130. A knife impact sets timer 34, aligns Y to an eight-pixel boundary and uses the native flash frame. It then hides the actor with waiting counter 128 before the appearance sequence. Stress disappearance instead reinitializes the original stage spawn.

One decision branch samples the Z80 I register. The native probes measured I=0 in all four profiles; the managed update uses that measured value and accepts an explicit interrupt-page parameter for comparisons. It does not replace the branch with an invented random generator. Independent BIOS/hardware validation remains pending.

The nearby-search empty-drop branch returns immediately from that search direction. Continuing past the first empty drop produced incorrect stair orders and is covered by a regression test.

## Knife impacts and score

Only active states 0, 1, 2, 3 and 7 can be hit, and the room must match. Native contact arithmetic compares the mummy position against the knife position with table offsets 8/8 and widths 24/24. Expressed as knife-minus-mummy coordinates, accepted deltas are **-7 through +16** in both axes. The direction of subtraction matters; the item-pickup call uses a different argument order.

A hit aligns the logical Y immediately but retains the previously submitted sprite anchor until the next mummy update, matching the native RAM sprite update order. A regression test covers this distinction.

A valid hit awards **100 points once**, changes the mummy to state 6 and changes the knife to collision state 6. The knife then performs its normal reverse/bounce/fall/recovery sequence. Inactive or already hit actors do not award points again. Mummies update before gem cleanup, player movement and knife logic, preserving the native stage update order.

## Native graphics

Mummy patterns come from the matching verified cartridge capture's sprite bank. The pose table is read at 70BE (70B6 for the earlier profile), with the native mirrored-pattern offset, palette color and frame-parity Y anchor. Clouds and the impact flash also come from that bank. No placeholder actor, procedural sprite or background bitmap is introduced.

## Verification

Across the four inventoried cartridges, the expanded native audit passed:

- **380 controlled AI scenarios / 342,000 updates** covering all five types, every native state, thinking, walls, trapped stress, gaps, ceiling collisions, jumping, stair traversal, relative player height, room chasing and the surprise guard.
- **7,200 contact cases** covering active/inactive states, both hit-box edges and room mismatch.
- **40 combined flight/impact scenarios / 3,440 updates** comparing the moving knife, mummy state and score after the native knife routine calls the native hit test.

No compared scenario failed. AI comparisons include coordinates/fraction, state, controls/facing, pose, timer, stress, relative height, stair orientation and RAM sprite attributes. The controlled tests run native routines in MiniMsx; they do not establish independent hardware fidelity or a complete campaign playthrough.

The solution build passed with zero warnings/errors and **78 unit tests passed**. Local native reports are under ignored artifacts/mummy-audit-release-*-01. Earlier unsuccessful diagnostic attempts remain preserved; no report was overwritten. Run KingsValley1.Probe <inventoried-cartridge> <fresh-output-directory> --audit-mummies.

## Actual desktop combat evidence

The --combat-smoke diagnostic first collects the authentic first-stage knife. After the native mummies become active, it places the player on a checked native floor position beside an actual simulated mummy and performs a real throw. It does not reposition the enemy, invent terrain or directly call the impact method. This controlled placement is not a player navigation playthrough.

Local evidence is under ignored artifacts/combat-lab-smoke-02. The impact occurred at render frame 219 / trace step 230. Score changed from 0 to 100 once, the white mummy flashed/disappeared/reappeared, and the blue mummy continued moving. Eleven GPU captures matched the CPU native background in every physical pixel outside the player/mummy/knife sprite regions. Impact and appearance frames were visually reviewed using review copies; original lossless BMP captures are retained.

## Remaining work

Player contact death, reserve loss and retry flow are implemented in the [following milestone](PLAYER_DEATH.md). Original entry/title-return playback and full audio remain pending. Rotating-door interactions, player room transitions, campaign progression, audio and the expanded disk campaign remain pending. The window title identifies the current life state, reserves and remaining entry/progression limitation. No sibling repository, source cartridge or personal save was modified.
