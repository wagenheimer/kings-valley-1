# Startup and in-game menus

Status: proposed design, awaiting owner review.

## Reference and scope

Follow King's Valley II's FirstRunScene/FirstRunLayout and SystemMenu behavior. Keep KV1 data, settings, supported cartridge profiles and sound IDs independent. Do not import the sequel engine or cartridge assets. Any selectively reused implementation requires the existing provenance audit process.

The recommended approach is the sequel's compact pixel-style application UI with a separate menu controller and renderer. A complete Gum/Nez migration would expand this task substantially. Keeping native OS dialogs as the only interface would not satisfy the requested first-run menu. The native file picker remains a secondary action launched from the game UI.

## Startup without extracted content

Open the game window before showing a file picker. Display the game name, a short explanation that the player must supply a supported original 16 KiB cartridge, and these actions:

- Select ROM: open the native picker; cancellation returns to this screen.
- ROM guide: explain the original 15-stage cartridge versus the expanded 60-stage disk edition, which remains unsupported.
- Quit: exit from this screen.

Selecting a supported ROM starts extraction automatically. Show progress in the same window, keep drawing and processing window events while extraction runs, and disable duplicate extraction requests. Keep the existing validated-generation publication contract. Failure displays an English error with Retry and Select ROM actions. Completion enables Play and Select Another ROM. Existing valid content retains quick startup into the current game flow; native title/start presentation remains a separate milestone.

The screen must work without any cartridge data. Use project-authored UI and a licensed or provenance-audited bootstrap font, never extracted Konami artwork. Retain native design dimensions, square pixels, integer scaling and PointClamp.

## ESC system menu

ESC opens an overlay over the current game view and freezes all gameplay updates, including movement, mummy AI, collisions, timers, animation and death/retry progression. ESC again or Resume closes it. Opening and closing input must not also trigger a gameplay action. Audio streaming continues to be serviced while the world is paused, following the current shared host contract.

Initial options:

- Resume.
- Restart game, with confirmation before losing the current run.
- Music on/off.
- Sound effects on/off.
- Audio profile: Original, Stereo or Remaster.
- Fullscreen/windowed.
- ROM setup: return to cartridge setup, with confirmation before leaving the current run.
- ROM guide and controls.
- Quit, with confirmation.

Do not expose save states, graphics variants, stage selection or other sequel features that KV1 does not implement. Persist audio and window preferences under the independent KingsValley1 user-data root. Starting a new cartridge session must read the same saved preferences.

Support keyboard navigation, mouse hover/click and gamepad navigation. Mouse hover should change selection only when the pointer actually moves, matching KV2's behavior. Keep selected rows at normal geometry, changing highlight colors rather than scaling them. All project-authored labels are English.

## Verification

Test menu navigation, modal confirmation, input consumption and pause invariants independently of GPU rendering. Exercise first launch with an empty isolated cache, picker cancellation, unsupported ROM selection, extraction failure, successful extraction and cached startup. Verify settings persistence and audio toggles across resume and restart.

Inspect actual GPU captures of startup and ESC menus at the normal window size, fullscreen and resized aspect ratios. Confirm that the world state remains unchanged while the ESC menu is open. Build KingsValley1.slnx, run its tests and re-audit the published distribution for cartridge-derived assets before reporting completion.
