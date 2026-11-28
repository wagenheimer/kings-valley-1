# First managed player movement slice

## Scope and controls

The first room now has an experimental C# player-motion mode. Press P to switch between the room viewer and PLAYER LAB. Left/Right walk; Space requests a jump; R restarts the lab; F1 opens the edition guide. The lab starts in the first original pyramid. The game title explicitly lists the missing mechanics.

```sh
dotnet run --no-restore --project src/KingsValley1.Desktop -- /path/to/inventoried.rom /path/to/matching-room-captures --player-lab
```

The mode implements fractional walking, initial wall/rotating-door blocking, jumps and falling/landing. It does not run the Z80 emulator. Actors use native ROM sprite patterns, native animation indices, native colors and separately positioned transparent textures. No player shapes are synthesized.

Room transitions, item pickup, tools, door rotation, active enemies, deaths, campaign progression and audio are not implemented in this mode. Stair acquisition and traversal are covered by the follow-up linked below. Rendered collectible items remain visible; G in the viewer is still a rendering preview, not player-driven collection. This is not a complete playable remake. Use R to recover while testing unsupported interactions.

## Measured profile

The startup walking speed is 0x00A8 fixed-point units per player update, verified in native RAM for all four inventoried cartridges. Fractional X is retained independently from pixel X. The jump displacement table and pose-pattern indices are read from the supplied cartridge, with a profile-specific jump-table address. The managed controller does not reuse the sequel's movement constants or timing.

The lab currently drives one managed update at the desktop host's configured 60 Hz research clock. Native audit steps call the player routine directly; that agreement is not independent evidence of hardware/PAL/NTSC timing. Do not transplant King's Valley II's 30 Hz assumptions into this project.

## Native differential audit

```sh
dotnet run --no-restore --project tools/KingsValley1.Probe -- /path/to/inventoried.rom artifacts/new-motion-audit --audit-motion
```

The audit boots the native cartridge, checks its startup walking speed, creates controlled synthetic collision maps and initializes the same player state in native RAM and managed code. It then compares integer X, fractional X, Y, player state, facing and animation frame after every player update.

Eight scenarios cover walking/reversal, wall blocking in both directions, vertical jump, horizontal jumps in both directions, an initially blocking ceiling and falling onto a platform. Each scenario has 180 updates. All eight passed for each of the four inventoried images: 5,760 compared steps with zero differing records.

The native routine address is 0x4C59 for the measured profiles. Native test state includes matching initial idle frame 1. An early audit zeroed the native animation frame but initialized the managed actor with frame 1; resulting differences were limited to that inconsistent initial condition. Position/fraction/state matched. Both sides now receive the same initial pose. Earlier failed evidence is preserved under artifacts/motion-audit-dda0-01; the corrected dda0 run is -02, with separate runs for the other hashes.

This validates only the controlled scenarios against the cartridge player routine inside MiniMsx. It does not establish complete collision behavior, independent hardware fidelity or full stage playability. Additional scenarios are required as mechanics expand.

## Actual desktop evidence

The MonoGame lab was run with a scripted rightward walk, jump and return to the floor. GPU back-buffer BMP captures and a managed update trace are under artifacts/player-lab-smoke-01. Observed pixel X ranged from 113 to 176; Y ranged from 72 to 56 and returned to 72. Images were visually reviewed. Render-frame counts are not simulation-step counts when the fixed-step host catches up, so the report records managed updates separately.

The full solution built with zero warnings/errors; 32 unit tests passed. A transient MSBuild node/temp failure was bypassed for the validation command using a task-local artifacts/build-temp directory, disabled node reuse and out-of-process MSBuild. No global temp directories, SDK installation or sibling projects were changed.

Next: measure and implement stair acquisition/traversal, then expand native comparisons and add player-driven item interactions. Keep managed behavior claims separate from reference-emulator evidence.

## Stair follow-up

Stair entry, traversal, endpoint exit, pausing and reversal are now implemented and compared with the native routine. See [STAIR_MOTION.md](STAIR_MOTION.md) for controls and the expanded 12,960-record audit. The eight-scenario results above remain the original walking/jumping milestone.
