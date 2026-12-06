# Player contact, death and retry flow

The original-cartridge player lab now detects mummy contact, freezes gameplay after death, runs the measured death delay and native column wipe, rebuilds the attempt with one fewer reserve, and displays the native Game Over message after the final attempt. R starts a fresh run.

## Ways to die

The cartridge has three: mummy contact (below), a falling trap wall ([trap walls](TRAP_WALLS.md)) and the F2 key. `tickGame` reads F2 last, after every other check, and only when the player is in control (never in the demo, on the entry stairs or during a scroll). Held F2 clears `flagVivo`, raises `flagMuerte` and starts the death music `1Dh`, which then runs the same death and retry as a contact. The desktop maps F2 to `RoomViewerSession.SuicideKey`.

## Native contact rules

The native player/mummy area table is read at 5CF6 (5CD2 in the earlier profile): offsets 5/8 and widths 10/16. In player-minus-mummy coordinates, accepted X deltas are -5 through +4 and Y deltas are -8 through +7. Rooms must match and mummy states 0, 1, 2, 3 or 7 must be active.

Stairs have a special rule: if either actor is in stair state 3, both must be on stairs for contact to be fatal. A knife impact changes a mummy to inactive impact state 6 before the player-contact check, so an already hit mummy cannot kill the player later in the same update.

Contact is checked after mummy movement, gem cleanup, player motion, knife updates and item pickup. Once death begins, player, mummy, knife and item updates stop. The last native poses remain visible; no invented death animation is added.

## Lives mean reserves after the current attempt

The cartridge's initial data contains five lives, but the initial stage entry consumes the current attempt. Therefore the live HUD begins with **REST 04**: four reserves plus the attempt in progress.

On death, the reserve is not deducted immediately. The original waits for the first death-music channel to finish, starts the screen wipe, then decrements the reserve during the room rebuild. The lab preserves that order. Four retries produce reserve values 3, 2, 1 and 0; death with no reserve goes to Game Over without making the counter negative.

Score survives a retry. The room, items, held tool, gem count, mummies and active knives reset. A fresh run through R resets score and restores four reserves; the session high score remains in memory. No personal save is written.

## Timing comes from cartridge data

The death track's finite tonal stream is read at 7DCE (7DCF in the earlier profile). It contains eight notes with duration six, preceded by the sound driver's initial one-count update: **49 driver updates** until the native first-channel gate clears.

DeathProfile.ReadToneDuration reads the native duration commands and tone entries. It is a timing-only decoder for this verified finite stream, not a general audio synthesizer; unsupported loops or truncated commands fail explicitly. Audio playback itself remains pending. No arbitrary millisecond delay is substituted for the native gate.

The screen wipe writes zero name-table entries for one eight-pixel column per update, from left to right. There are 32 column writes, followed by a 33rd call that rebuilds the attempt and decrements the reserve. The global logic timer remains stationary during the wipe, matching the native timer increment/decrement cancellation. The rebuilt player uses the world timer for subsequent stair cadence instead of starting a private timer phase.

These are native update counts. Independent hardware timing, including 50/60 Hz and driver updates under load, remains pending.

## Native presentation

Wiping changes native name-table data at runtime; it does not draw a procedural background rectangle. Game Over clears the native 12-by-5 tile area and writes the authentic nine-character message at native name-table position 396B. Message bytes come from the cartridge table at 47F2, including its original font pattern IDs. Score and reserve digits also use the native font.

After a lost life the cartridge replays its entry, and so does the remake. Native `InitStage` (state 4) rebuilds the pyramid, waits 15 calls in substate 1, and then Vick walks down the stairs of the door the attempt began at; play (state 5) resumes 214 calls after the restart. The remake remembers that door (`AttemptDoor`, also kept in save states) and plays the same entry with a 15-call wait, the timer advancing on the restart call as the native one does. A start from the editor cursor, item diagnostics and the expanded disk keep their resume positions, because they have no entry door to replay.

`KingsValley1.Probe <rom> <new-directory> --audit-entry` checks this: it kills Vick in the native first stage the way `NativeDeathAudit` does, records every logic call from the restart until 32 calls of play, and compares Vick's position, the game state and the timer with the managed session. All four cartridge revisions pass with 214 calls and no differences.

The second loop, after the ending, uses the same wipe and entry (see [ENDING.md](ENDING.md)). At Game Over the cartridge game holds the message for the native wait (`waitCounter` B8h, counted on odd timer values, 368 frames), then returns to the title screen if a key is held, otherwise to the KONAMI logo ([title presentation](TITLE_PRESENTATION.md)). The level-editor test and custom levels keep their own return.

## Verification

All four inventoried cartridge profiles passed:

- **12,600 player/mummy contact cases**, including every player state 0..6, mummy state 0..8, both contact boundaries, room mismatch and stair compatibility.
- **980 native death-sound updates** across twenty attempts, comparing the first-channel completion gate with the timing decoder.
- **528 native wipe/rebuild updates**, comparing every cleared name-table column, reserve decrement, preserved score, cleared held tool and reset gem count.
- Native Game Over state and message-byte comparisons after the fifth death.

Reports are under ignored artifacts/death-audit-*-01. Run KingsValley1.Probe <inventoried-cartridge> <fresh-output-directory> --audit-death. NativeMotionAudit now also supplies the explicit world timer; **12,960 motion updates** across four profiles passed with zero differing records under artifacts/life-clock-motion-*-01.

The full solution build passed with zero warnings/errors and **91 unit tests passed**. Tests include repeated-death protection, all five attempts, the exact column count, malformed sound streams and stair cadence after an actor rebuild.

Actual MonoGame evidence is under ignored artifacts/death-lab-smoke-01. The diagnostic first collects a genuine gem for 500 points, then positions the player beside actual active mummies for controlled contact. It does not fabricate terrain or directly mark the player dead. It reaches five deaths and four retries, verifies frozen actor/item state, preserves the 500-point score while restoring the room, shows REST 00 / Game Over, and then exercises a fresh run. The final run has score zero and four reserves.

All **30 GPU captures** matched the CPU-native background in every physical pixel outside sprite regions. Native wipe and Game Over captures were visually inspected. Original lossless captures and the validation JSON remain ignored local evidence; render frames and simulation-update counts are separate.

## Remaining work

Original entry-door playback and title-return flow, score-earned extra lives, other death causes such as F2 suicide and trap-wall crushing, rotating-door interaction, player room transitions, campaign progression, full audio and the expanded disk campaign remain pending. The current desktop host remains a gameplay lab rather than the finished remake.

## Sprite visibility during death

Native expanded death holds the existing SAT unchanged for the 49 sound-driver calls. It does not select a separate death sprite animation. Gameplay then calls the column wipe routine; its first actual column also clears the hardware sprite layer to offscreen Y=$C3. The managed presentation previously kept drawing player, mummy and knife sprites over that wipe. All scene actors now follow `PlayerLifeCycle.ActorsVisible`: visible during the frozen sound and at wipe column zero, hidden from column one until the next attempt. Native Game Over remains a separate presentation state.

The regression test covers the sound/wipe/restart visibility boundary. `artifacts/expanded-death-visibility-01/expanded-death-visibility-audit.json` records 49 sound calls, zero native SAT changes during the sound and zero native/managed visibility differences over all 32 wipe columns. The expanded trap runtime diagnostic exercises real death, reserve loss and retry with GPU capture.
