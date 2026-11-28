# Native item collection

The experimental player lab supports gems, knives and pickaxes on the original cartridge stages. All backgrounds and actor pixels still come from native cartridge data; the desktop host does not run the Z80 emulator during play.

## Behavior and measured rules

Pickup bounds come from the native table at 5C4D (5C28 in the alternate revision): X offset 5, width 17, Y offset 1, height 9. The unsigned carry comparisons accept player-minus-item X from -12 through +4 and Y from -8 through 0. Room identity must match. Native processing order is knife, gem, then pickaxe.

A gem awards 500 points once on contact. Its pending state clears the four native map cells and increments the collected count on the following update. Knife cleanup restores its original backing tile; overlapping gem cleanup updates that backing so a later pickup leaves no ghost. Knife and pickaxe pickup require empty hands. Their native inventory values are 0x10 and 0x20.

The native count/literal/address-jump animation stream supplies empty-hand, knife and pickaxe poses. Mirroring follows the native bit reversal and 16-byte half exchange. No replacement actor artwork is generated. Score and session high score use the cartridge font; high score is not persisted.

## Validation

The native item audit ran 1,282 cases per profile across four inventoried cartridges: **5,128 cases, zero failures**. It checks contact edges, room mismatches, held-tool guards, score, state and map cleanup against the native routines in MiniMsx. All three held-tool sprite banks matched the native animation loader in every profile, with zero byte differences. This is not independent hardware validation.

The solution build passed with zero warnings/errors and **47 unit tests passed**. Local native evidence is under ignored artifacts/item-audit-verified-<hash-prefix>.

Actual MonoGame diagnostics walked into authentic gem, knife and pickaxe positions. Final states were respectively score 500 / one gem, held knife 0x10, and held pickaxe 0x20. Four GPU frames per diagnostic were captured from the same preserved render target presented to the window. All **12 frames** matched the generated native background outside the player rectangle; the held-pickaxe frame was also visually inspected. Local evidence: artifacts/collection-{gem,knife,pickaxe}-target-01 and artifacts/collection-gpu-validation.json. CPU palette-index dumps are retained alongside captures for comparison.

Run a diagnostic with the desktop executable, an inventoried cartridge, its verified room capture directory, then --gem-smoke, --knife-smoke or --pickaxe-smoke and a new evidence directory. Existing evidence is never overwritten.

## Controls and remaining work

Press P for the player lab. Arrows move or acquire stairs; Space jumps with empty hands; R resets. While holding a tool, Space does not substitute an empty-hand jump. Pickaxe digging is implemented in the [following milestone](PICKAXE_ACTION.md); knife throwing and recovery are implemented in the [knife milestone](KNIFE_ACTION.md). Active enemies, door interactions, room transitions, deaths, progression and audio remain pending. Diagnostic placement is for controlled evidence, not campaign progression. The expanded 60-level disk edition remains a separate extraction task.
