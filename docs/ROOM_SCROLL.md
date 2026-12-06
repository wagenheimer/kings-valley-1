# Cartridge room scrolling

Half of the cartridge's pyramids are two rooms wide. When Vick walks off the edge of the screen, the 1985 cartridge does not cut to the next room: it scrolls. The remake now scrolls the same way.

## What the original does

**The trigger.** `tickGame` calls `chkScroll` before anything moves. It uses Vick's position from the previous call:

- facing right (`sentidoProta` 2) at X `F4` or more;
- facing left (`sentidoProta` 1) below X 2.

When either holds, `chkScroll`:

- sets `waitCounter` to `20h`;
- hides every sprite (Vick, mummies, knives, door overlays);
- switches to game state 9;
- leaves the rest of that call, so nothing else moves.

**The scroll.** Each following call runs `ScrollPantalla` → `tickScroll`:

1. `waitCounter` drops by 4.
2. `drawRoom` draws 32 map columns, starting 4 columns further along than the last view:
   - leaving right, from the room's first column towards the next room;
   - leaving left, from the previous room's last view back to its first column.

Eight views take the screen exactly one room along. On the ninth call (`waitCounter` = `FCh`) the game returns to state 5 and moves Vick:

- to X `04` of the next room when leaving right;
- to X `F0` of the previous room when leaving left.

Only the X coordinate changes. Vick's Y, pose, fall or jump carry on.

**What keeps running.** The global timer advances on every call. The mummies, the knives in flight and `drawBrilloGemas` (the gem sparkle and lever colours) do not run; the colours resume from the timer when play resumes.

**Real time.** `drawRoom` redraws 704 name-table cells, which does not fit in one frame. In MiniMsx at the usual per-frame budget, each drawing call takes three frames:

| Call | Frames until the next call |
| --- | --- |
| The trigger | 1 |
| Each of the 8 drawing calls | 3 |
| Total | 25 frames |

The original has no bound check: Vick could scroll out of a pyramid if a wall did not stop him. The remake only scrolls towards a room that exists.

## How the remake plays it

**The session.** `RoomViewerSession` keeps the scroll state: direction, counter and the room it started from.

- `StartScroll` is `chkScroll`.
- `StepScroll` is `ScrollPantalla`.
- `PlayerMotion.ScrollTo` changes X only.
- `ViewColumn` gives the first map column on screen.
- `NativeRoomRenderer.BuildVramAt` draws the view from any column. Knife, digging and rotating-door tiles follow the view.
- While the screen scrolls, the session hides Vick, the mummies and the other sprites.

**Timing and saves.** `LastStepFrames` reports three frames after a drawing call, and the desktop holds the view for those frames, so the scroll takes the same 25 frames. Saving is not offered mid-scroll.

The expanded disk scrolls too. Its program has its own copy of the routines, `chkScroll` at `$979B` and state 9 at `$83E0`, with the same trigger, the same eight four-column views and the same landing at X `04` or `F0`. Three-room disk pyramids scroll one room at a time, so the session needs no change beyond lifting the cartridge-only check.

## Verification

`KingsValley1.Probe <rom> <new-directory> --audit-scroll` checks the scroll against native code. For each case it:

1. boots the cartridge to the living first-stage gate;
2. enters the pyramid through one of its doors, as `SetDemo` does (state 4), and waits until Vick is in control;
3. writes Vick's X, room and facing;
4. gives the managed session the same position, Y, fraction and status;
5. runs both without input.

Every native logic call (run with a budget large enough to finish the call) is compared with one managed step. The audit checks:

- whether the screen is scrolling;
- the timer;
- the name-table rows 1 to 22 on every drawing call;
- Vick's X, room, Y and status in play, including the call after the scroll.

**The cases.** The audit covers every two-room pyramid (2, 4, 6, 8, 10, 12, 14) at both edges:

- leaving right at X `F3`, `F4` and `FC`, where `F3` reaches `F4` and scrolls one call later;
- leaving left at X `00` and `01`;
- the near misses: X `02` facing left, and X `F8` facing left in the first room.

That is 49 cases with 31 scrolls and 1,764 compared calls per revision. All four supported revisions (`dda0`, `bbbb`, `43dc`, `a438`) pass with no differences.

### The expanded disk

`KingsValley1.Probe <disk> <new-directory> --audit-expanded-scroll` loads each multi-room disk pyramid with the disk's stage setup, copies the session's live map (with its knives) into the disk's map RAM, writes Vick's position and runs the disk's own `chkScroll` once. While the disk stays in state 9, each `$83E0` call is compared with one managed step: the name-table rows 1 to 22, then the screen and Vick's X and room when play resumes.

| Cases | Scrolls | Compared calls | Differences |
| --- | --- | --- | --- |
| 210 (every edge of the 2- and 3-room pyramids, plus near misses) | 140 | 1,470 | 0 |

## Not covered

- **Disk timing and the rest of the disk's tick.** The disk audit calls the two routines directly, so it does not measure frames per drawing call or the timer; the remake uses the cartridge's three frames per call.
- **Real hardware timing.** The three frames per drawing call come from MiniMsx's per-frame budget. They are not measured on hardware.
- **Independent verification.** The comparison runs native code inside MiniMsx; openMSX or real hardware is separate work.
