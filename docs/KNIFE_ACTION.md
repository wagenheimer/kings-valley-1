# Native knife throwing, flight and recovery

The original-cartridge player lab now uses Space to throw a held knife. Empty hands jump; a held pickaxe digs. Throwing, flying, hitting an obstacle, bouncing, falling and returning to the ground use separate measured native states. Active mummy collisions and their 100-point reward are implemented in the [following milestone](MUMMY_GAMEPLAY.md).

## Action and inventory

A valid throw enters player state 4 with countdown 0x15 and native action pose 8. At update 5 the countdown reaches 0x10, the player switches to pose 9 and releases the knife. At update 21 the player returns to walking and the held-tool bank is cleared. The inventory identity is retained until release; a landed knife returns to the same item identity at its new native position. The original stage object array is copied before updating runtime positions.

The later cartridge profiles block throwing while an exit is opening and reject an adjacent object that the earlier profile permits. Wall-assisted throws require the native X alignment and empty space above the wall. Those accepted wall throws start in bounce state above the player instead of being forced through the wall. The exit-opening guard is available and audited; the player lab does not yet animate exits.

## Native flight and graphics

Launch initializes horizontal speed 0x0200, preserves the player's fractional X and aligns the knife to its native starting column. Horizontal flight uses native name-table patterns read at 58B1 (588F in the earlier profile). Every fourth-pixel phase controls the one/two-tile presentation. These are native tile graphics, not a replacement projectile sprite.

After collision, the knife reverses direction and enters a bounce updated once every four timer counts. Its eight signed vertical deltas come from cartridge table 5A63 (5A3F in the earlier profile). Falling uses the native four-pixel steps and checks the cells below it. Obstacles, gem sparkle exceptions, stairs and rotating doors retain their distinct handling.

Bounce/fall rendering uses authentic sprite patterns F0, F4, F8 and FC from the verified capture's native sprite bank, white color and native Y anchor. Upon landing, the knife restores grounded map ID 30 or the native knife-on-stair ID and records the tile beneath it for a subsequent pickup. Multiple active knives are processed in source-item order; overlapping multi-knife interactions have not been independently validated.

Digging overlays now discard a completed empty crack tile, allowing a later landed knife to remain visible instead of being covered by a stale empty overlay. A regression assertion exercises overlay cleanup.

## Evidence and limits

The final native audit contains **456 scenarios per cartridge**, across the four inventoried profiles: **1,824 scenarios / 37,302 updates, zero failed scenarios**. It exercises both directions, all eight launch alignments, object/wall/ceiling guards, an opening exit, and four bounce timer phases. Flight fixtures include walls, doors, knives, gems, sparkles, pickaxes, stairs and failed launches.

Comparisons include throw eligibility/timing/poses, release conditions, knife state, position/fraction, facing, bounce index, backing tiles, RAM sprite attributes, landing map cells and every visible room name-table cell during isolated knife flight. These are controlled native routine comparisons in MiniMsx, not independent hardware validation. Active mummy collision is excluded explicitly.

Local reports are under ignored artifacts/knife-audit-verified-<hash-prefix>. Run KingsValley1.Probe <inventoried-cartridge> <fresh-output-directory> --audit-knives. Reports never overwrite earlier evidence.

The --throw-smoke desktop diagnostic uses a real first-stage knife pickup followed by a right-facing throw. GPU frames and managed traces are stored in a fresh output directory. Render frames and simulation updates are recorded separately. The solution build passed with zero warnings/errors and **65 unit tests passed**. The unit suite also covers inventory recovery at a new position without mutating source stage data.

Runtime evidence under ignored artifacts/throw-lab-smoke-02 includes 21 updates in player throwing state, observed flight/collision/bounce, and a landed knife returned to the map. Eleven GPU captures matched the CPU-generated native background outside the actor/sprite regions, with zero differing sampled native pixels. Flight and bounce frames were visually inspected; a JPEG review copy was used when the image preview omitted background pixels from a valid BMP. Original lossless BMP captures remain unchanged. The completed digging-overlay regression also passed 208 native scenarios / 6,416 updates after overlay cleanup.

## Remaining game work

Active mummies and knife hits are implemented in the following milestone. Player contact damage/death, rotating-door interaction, player room transitions, campaign progression, audio and the expanded disk campaign remain pending. The current desktop host remains an experimental player lab, not the finished remake.
