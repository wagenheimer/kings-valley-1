# Cartridge title demo

Leave the 1985 cartridge's title screen alone and the original plays a short demo. The remake now plays the same demo, driven by the controls recorded in the user's ROM.

## What the original does

The menu wait (game state 1) counts 256 logic calls. Then `SetDemo` (state 2):

- clears the game progress and sets up a new game;
- sets `piramideDest` to `0805h`: pyramid 5, through its right-hand door;
- points `keyPressDemo` at `DemoKeyData` and sets `KeyHoldCntDemo` to 8.

The game then starts as usual (states 4 and 5), except that the player is not in control: `controlPlayer` bit 6 is clear. That changes three things:

- **Input.** `ControlProtaDemo` replaces the keyboard. `DemoKeyData` is a list of pairs: the keys, then how many calls the next keys are held. Each call decrements the hold. When it reaches zero the routine reads the next duration and moves to the next pair, but still returns the old keys on that call. A duration of `FF` ends the stream.
- **Score.** `SumaPuntos` returns at once, so the demo never scores, even when Vick takes gems.
- **Music.** The in-game music only starts for a player in control, so the demo has sound effects but no music.

Vick dies in the demo. After the death music the game goes to state 0, the KONAMI logo, and the title sequence starts again. A key press during the demo returns to the menu.

## How the remake plays it

- `AttractDemoProfile.FromCartridge` finds the `SetDemo` code in the user's ROM and reads the pyramid, the entry door, the first hold and the recorded stream. Nothing is copied into the repository.
- `AttractDemoInput` is `ControlProtaDemo`: one call per session step.
- `RoomViewerSession.StartAttractDemo` starts the pyramid, plays the entry through the recorded door and locks the score. During the demo the session ignores the player's input and takes the recorded keys. It reports `DemoFinished` when the stream ends or when the death wipe starts.
- On the desktop title screen, 256 idle frames start the demo. The wipe from the title into pyramid 5 is the native one, replayed from frames captured from the user's ROM ([title presentation](TITLE_PRESENTATION.md)), and the entry starts on the native timer. Any key, gamepad button or click returns to the title screen. When Vick dies, the game goes back to the KONAMI logo, or to the title screen when the cache has no logo.

The expanded disk is not covered: it starts no demo in the remake.

## Verification

`KingsValley1.Probe <rom> <new-directory> --audit-demo` boots the cartridge in MiniMsx without any input and lets the original play its own demo. It then plays the managed demo and compares them call by call, for each native gameplay call (a frame where the game timer advanced): Vick's X, Y, status and room, and the timer. It writes `attract-demo-audit.json`.

The audit requires:

- the same pyramid and start timer;
- no differences on any call;
- the native demo ending in state 6 (death), then state 0;
- the managed demo finishing after the same number of death frames;
- a score of 0 on both sides.

All four supported revisions (`dda0`, `bbbb`, `43dc`, `a438`) give the same result:

| Measure | Value |
| --- | --- |
| Recorded key pairs | 31 |
| Native gameplay calls | 1,995 (plus 12 lag frames) |
| Differences | 0 |
| Death frames before the logo | 49, native and managed |
| Gems taken / score | 3 gems, score 0 on both sides |
| Title to demo gameplay (native) | 517 frames |

## Not covered

- **Exact title timing.** The native title-to-gameplay time is 517 frames. The remake shows its own main menu and counts 256 idle frames before the native wipe, so the total differs slightly.
- **The expanded disk.** The 1988 disk edition starts no demo in the remake.
- **Independent verification.** The comparison runs native code inside MiniMsx; openMSX or real hardware is separate work.

## A related fix

While checking the demo, the bottom line of every cartridge pyramid read PYRAMID-01. Every cartridge room capture is taken with `piramideActual` still 1, so the captured footer always holds 01. The session now writes the real number: `numFinishGame * 15 + pyramid`, as native `drawPyramidNumber` does.
