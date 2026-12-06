# Cartridge title presentation

The 1985 cartridge opens with the KONAMI logo rising, the SOFTWARE line and the title being drawn. Pressing space makes PLAY START blink, then a column wipe clears the screen and Vick comes down the entry stairs. Left alone, the title wipes into the demo in pyramid 5. The remake now shows all of this with the cartridge's own screens.

## How it is captured

Nothing here is drawn by the remake or copied into the repository. During setup, `TitleCaptureExtractor` boots the user's ROM in MiniMsx three times and records the VRAM changes of every frame:

| Stream | From | To | Marker |
| --- | --- | --- | --- |
| `title-intro` | power-on | the first frame of state 1 (title waiting) | first frame of the title drawing |
| `title-start` | 30 frames after the title, space held until the game leaves state 1 | the first frame of state 4.1 (entry) | first wipe frame |
| `title-demo` | the title, no input | the first frame of state 4.1 | first wipe frame |

Each stream is saved as the starting VRAM, the VDP registers and per-frame spans (`NativeFrameStream`). Its audit replays every frame and must end on the emulator's final VRAM; the audit also records the native timer (`E003`) before and after, and the first frame of each state. Validation refuses streams from another cartridge or with a failed audit, and the content schema went to revision 5, so older caches are repaired on the next start.

## How the remake plays it

- The KONAMI logo phase plays `title-intro` one frame per update, then the title screen.
- The remake keeps its own main menu on the title. When a game starts, it plays `title-start` to its end; when the menu sits idle for 256 frames, it plays `title-demo`.
- The entry stairs depend on the native timer. The title timer starts at the intro's end value and counts one per menu frame. A new game enters with the timer the native game would have after PLAY START (title timer + the stream's own timer difference); the demo enters one frame later. With that and the native 16-call door wait, the new-game entry matches the cartridge call by call.
- At Game Over the message stays for the native wait: `waitCounter` B8h, decremented on odd timer values (368 frames). Then the game returns to the title if a key or button is held, otherwise to the KONAMI logo.

The expanded disk keeps the remake's presentation.

## Verification

- Every captured frame is replayed against native VRAM during extraction, on all four cartridge revisions (`dda0`, `43dc`, `a438`, `bbbb`).
- `KingsValley1.Probe <rom> <new-directory> --audit-entry` now also boots the cartridge, presses space on the title and compares the managed new-game entry with the native one: 212 calls, 0 differences on each revision. The retry, F2 and second-loop entries still match.
- Game Over: native state 7 lasts 368 frames before state 0; the managed session finishes after 367 steps counted from the step that enters Game Over (the native count starts at the first frame already in state 7).

## Not covered

- **The remake's main menu.** The native title waits for space directly; the remake shows its menu there, so the time from title to PLAY START is the player's.
- **The expanded disk.** The 1988 disk has its own title, demo and ending; the remake does not reproduce them yet.
- **Independent verification.** The comparison runs native code inside MiniMsx; openMSX or real hardware is separate work.
