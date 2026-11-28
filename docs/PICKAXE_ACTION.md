# Native pickaxe action and cartridge revisions

The player lab now supports pickaxe use through Space while holding a pickaxe and standing in a valid native position. Digging locks normal movement, retains the held-tool artwork until completion, updates the collision map at the native strikes and consumes the tool at completion. Knife throwing is implemented in the [following milestone](KNIFE_ACTION.md).

## Measured behavior

The action uses player state 5, an initial hole counter of 0x15 and the native alternating arm countdown. A strike reduces the hole counter by three. The crack pattern table is read directly from cartridge address 6593 (657E in the alternate profile), rather than replaced with authored pixels. Intermediate crack tiles are name-table overlays, separate from collision-map cells.

For the controlled two-row floor fixture with an initial action timer of zero, the first tile is removed on update 44, the second on update 80, and the action ends on update 92 after acquisition at update 0. These are routine updates, not independently measured wall-clock durations. Lateral digging starts with timer 2 and may target one or two wall rows. Native completion alignment is retained.

Ground support, boundaries, wall trapping, hard bricks, objects above the hole, stairs above the hole and rotating doors below it affect eligibility. An obstructed action keeps the tool instead of inventing a jump or forcing a hole.

## Verified revision differences

The inventoried BBBB29B2 profile uses the earlier behavior; DDA0D1BF and the two protection-removed profiles use the later behavior in these tests. Exact full hashes remain in ROM_GUIDE.md.

- The later profile accepts a trap-wall brick with map ID 19 as the initial digging target; the earlier profile rejects it.
- A fully removed tile becomes map ID 01 in the later profile and 00 in the earlier profile. Both map to empty artwork in this comparison, but the logical value is preserved.
- The two-row floor action timing matched across profiles. The different instruction sequence used for horizontal target offsets did not produce a different offset in the tested alignments: right digging uses X+16; left digging uses X or X+8 according to alignment. It is not treated as a gameplay difference.

The ignored annotated disassembly also describes later-revision knife guards while exits open and when adjacent to objects, and changed trap-wall placements in pyramids 10 and 12. The following knife audit confirms the launch guards. The pickaxe audit does not validate those stage placement changes.

## Validation and runtime evidence

NativePickaxeAudit compares 13 fixture families, two directions and all eight X alignments: **208 scenarios per cartridge**, across four inventoried cartridges. Final evidence records **832 scenarios / 24,768 updates, zero failed scenarios**. It compares eligibility, player coordinates, pose, action counter, hole coordinates, remaining strikes, completion/inventory state, the collision map and every generated crack overlay against native name-table writes in MiniMsx. This validates controlled routines, not independent openMSX/hardware behavior or a complete campaign.

The solution build passed with zero warnings/errors and **56 unit tests passed**. Actual MonoGame evidence is under ignored artifacts/dig-lab-smoke-02: the actor collects the authentic Pyramid 2 pickaxe, faces right and uses it on native bricks. The trace contains 92 updates in digging state, returns to walking and ends empty-handed. A GPU frame during digging was visually inspected. The earlier smoke-01 correctly rejected digging toward an obstructed left target; smoke-02 uses the valid right target. No map geometry was changed to force acceptance.

Run the native audit with KingsValley1.Probe <cartridge> <new-output-directory> --audit-pickaxe. The desktop --dig-smoke option accepts the same cartridge/verified-room arguments as the other diagnostics and a fresh output directory. Raw tool-action research is available through --trace-tools. Outputs never overwrite previous evidence and remain excluded from Git.

## Remaining work

Knife throwing and recovery are implemented in the following milestone. Active enemies, rotating-door interaction, room transitions, deaths, campaign progression and audio remain pending. The expanded disk edition remains separate pending work. No sibling project, cartridge source file or personal save is modified.
