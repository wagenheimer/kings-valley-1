# Native cartridge ending

Leaving pyramid 15 through its exit takes the original GOAL route on the world map. When that map reaches the native ending gate (game state 10, on map call 295), the 1985 cartridge shows its ending. The remake now plays it.

## What the original does

The ending routine (`ShowEnding`, entry of state 10) runs six sub-states, one per native logic call:

| Sub-state | What happens | First call (all four revisions) |
| --- | --- | --- |
| 0 | Hides the sprites, closes a curtain wipe over the map, draws the night scene (three pyramids, six stars, sand), gives Vick the pickaxe and starts the in-game music (sound `8B`, ID 11). The game timer does not advance during the wipe. | 1 |
| 1 | Places Vick at X `F0`, Y `88`, facing left, outside the great pyramid's door. | 35 |
| 2 | Replays the recorded input (left, then left + jump) through the normal player code until the jump starts. | 37 |
| 3 | Waits for the jump; in state 10 the jump table values are multiplied by four, so Vick leaps high above the desert. | 200 |
| 4 | `VidaExtra` (one life, sound `8A`, ID 10), then CONGRATULATIONS / SPECIAL BONUS and two 5,000-point awards. | 212 |
| 5 | Waits `D0` calls with the text on screen. Vick is no longer updated, so he stays in mid-air. | 213 |

After the wait the game goes to stage clear (state 8): silence and one more life. Then, as after a lost life, `InitStage` wipes the screen column by column and takes that life back, so the stage clear leaves the count unchanged. Pyramid 1 then starts through `StartGame` (state 4): Vick waits 16 calls in the entry door and walks down its stairs. The door is the one named by pyramid 15's exit, which records pyramid 1 and the entry direction (right, the only door of pyramid 1). Before the ending, the GOAL map routine has already incremented `numFinishGame` and cleared the pyramid progress. That counter changes the second loop in two ways:

- **Mummies are one type smarter.** `initMomia` adds `numFinishGame` to each mummy type, capped at 4, the smartest type.
- **The bottom line counts on.** `drawPyramidNumber` prints `numFinishGame * 15 + pyramid`, so the second loop shows PYRAMID-16 to PYRAMID-30.

In the captured run the score starts at 0, so the 10,000 points also cross the first score-earned extra life: the native REST counter rises by two during the bonus, and by one more at stage clear until the wipe ends.

## How it is captured

`EndingCaptureExtractor` runs during first-run setup and on cache upgrade (content schema 4):

1. It boots the user's cartridge in MiniMsx, reaches the living first-stage gate and requests the original stage clear from pyramid 15 to pyramid 1.
2. The native wipe, GOAL map, music gate and pause run unchanged until state 10.
3. From then on it stores, for every native logic call (one emulated frame), the VRAM bytes that changed and the VDP registers.
4. It stops when the game leaves to stage clear.

| File | Content |
| --- | --- |
| `Presentation/ending.vram.bin` | VRAM when state 10 starts (the GOAL map) |
| `Presentation/ending.registers.bin` | VDP registers at that moment |
| `Presentation/ending.frames.bin` | 420 frames of VRAM changes, with the music and bonus calls |
| `Presentation/ending-audit.json` | Sub-state order and first calls, score and life changes, hashes |

The audit fails unless:

- the sub-states run 0 to 5 in order;
- the bonus adds exactly 10,000 points and at least one life;
- the game returns to stage clear;
- replaying the stored stream rebuilds the native final frame byte for byte.

The four supported revisions (`dda0`, `bbbb`, `43dc`, `a438`) all give the same result:

- 420 calls;
- music on call 35;
- bonus on call 213;
- +10,000 points and +2 lives;
- 6,673 changed bytes in total.

Like the other captures, these files are private user extraction artifacts and are never distributed.

## How the remake plays it

When the GOAL map completes, `RoomViewerSession` starts an `EndingSequence` and plays one stored frame per session step:

- **The picture.** The stored frame already contains Vick, the scene and the text. Only the HUD numbers are written from the player's own score, high score and reserves.
- **Music.** On call 35 the in-game music starts.
- **The bonus.** On call 213 the session awards a life with the extra-life sound, adds 10,000 points, and checks the score-earned extra life as usual.
- **The timer.** The game timer stands still during sub-states 0 and 1 and advances on every call from sub-state 2 on, as the native one does.
- **Stage clear.** The step after the last stored call stands for the call that leaves state 10 and for stage clear: the timer advances twice, the music stops and the REST counter shows one more life. The session then plays the same column wipe as after a lost life, over the ending's last picture, and takes that life back when it ends.
- **The next loop.** The session raises `Loop` and starts pyramid 1 through the door pyramid 15's exit names, with the same 16-call wait as a retry. The score is kept, mummy types are raised and the PYRAMID number is patched.

Before this, the second loop started at the post-entry pose and kept the stage-clear life, one more than the original.

## Second-loop verification

`KingsValley1.Probe <rom> <new-directory> --audit-entry` now also runs a second-loop case:

1. Native code leaves pyramid 15 for GOAL and runs the map, the ending, stage clear and `StartGame` until 32 calls into play.
2. The managed session starts the stored ending from the same timer and plays it, the stage-clear wipe and the entry.
3. From the end of the wipe, each native logic call is compared with one managed step: Vick's X, Y and room, whether play has resumed, and the absolute timer. The change in lives from the start of the ending is compared too.

All four revisions (`dda0`, `bbbb`, `43dc`, `a438`) give 215 entry calls on both sides, +2 lives on both sides and no differences.

Saves keep the loop number and the ending position. A save made during the ending resumes it at the same call.

## The expanded disk's ending

The 1988 disk has its own ending: state 10 runs `$C83F` (reached through the jump table at `$B939`), a palace interior where figures appear in the doorways and walk, in eight sub-states. It has no SPECIAL BONUS and does not change the score.

**Capture.** `ExpandedEndingExtractor` loads the disk program in MiniMsx, runs the disk's own GOAL map of pyramid 60 until the program enters state 10, then calls the disk's per-frame routine (`$81B6`: timer, state dispatch through the table at `$81CD`, post-frame sprite and sound work) once per logic call until the game leaves for stage clear. Each call is stored as VRAM changes, like the cartridge capture. A small trampoline in free RAM in front of the sound routine `$8EB5` logs every sound request without changing the routine. The capture is accepted only if:

- the sub-states run 0 to 7 in order;
- the music starts and the timer then runs;
- every requested sound exists in the disk's audio package;
- replaying the stored frames rebuilds the final VRAM.

| Measure | Value |
| --- | --- |
| Calls in state 10 | 912 |
| Sub-states start on call | 1, 33, 34, 162, 690, 722, 817, 849 |
| Music (native `93h`, remake id 19) | call 33 |
| Timer runs from | call 34 |
| Other sounds | the pickaxe thud (`45h`) 30 times as the figures walk, a chime (`16h`, remake id 22) on call 754 |

The disk's audio package gained those two sounds (19 entries instead of 17), and the disk graphics revision went to 8, so older disk caches are regenerated.

**Playback.** The session plays the disk's ending exactly as it plays the cartridge's, with the sounds and the timer start read from the capture (`ending-events.json`). The HUD numbers are only written on frames where the native picture shows the HUD, so the GOAL map frames before the palace stay clean. After the last call come stage clear, the wipe and the second loop from pyramid 1.

**Verification.** `KingsValley1.Probe <disk> <new-directory> --audit-expanded-ending` replays the stored ending through `RoomViewerSession`. After every step the game timer equals the native timer of that call and the queued sounds equal the native requests (912 calls, 0 differences). The session then plays the 33-step wipe and starts loop 2 in pyramid 1.

## Not covered yet

- **Custom levels.** Finishing a custom level from the level editor still ends at GOAL.
- **The disk's second-loop entry.** The disk's state 4 reads files from the disk, which the isolated program run does not provide, so the disk's entry into loop 2 is not compared call by call; it follows the cartridge's verified order.
- **Independent verification.** The capture is native code inside MiniMsx. Comparison against openMSX or real hardware is still separate work.
