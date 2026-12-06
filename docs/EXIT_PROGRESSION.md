# Native exit-door progression

Collecting the final gem now reveals each exit at the position stored in the cartridge. The door is initially closed. Jump against the lever on its left, wait for the opening animation, then walk into the stairs. The destination pyramid and entry direction come from that door's link; progression is not forced into numerical stage order.

## Cartridge behavior

ExitDoor reads the three five-by-three map-tile frames from the cartridge's indexed animation table. Native contact metadata locates the table; every frame byte remains cartridge-derived. The controller preserves the original status nibbles: hidden 00, reveal 10, lever-ready 20, opening 31..34 and open 44. The lever requires player status 1 and the same room. It resets the world timer to 14h; animation advances at native 32-call boundaries and requests original sound 13 at the middle frame.

ExitTransit uses the native 1E0h fractional speed (1.875 pixels per movement), one movement per four logic calls, and one vertical pixel per movement. Authentic overlapping door sprites cover the actor during the stair animation. The actor is hidden at the measured right-edge threshold. Door closure finishes before the one-time 2000-point completion bonus and native departure wait. Arrival uses the matching entry slot, an eight-movement descending path, closure and the native 40-call wait before gameplay resumes.

Score, reserve lives, high score and the extra-life reward counter survive destination changes. Completed pyramids retain removed gems and do not award the completion bonus twice. A new run clears that completion state. After all gems, rotating doors are removed with the original blank IDs: left cell 0, right cell 1. Both may look empty, but the RAM representation is distinct. Grounded knife background ownership is refreshed after door redraws.

Room changes now select the appropriate room background and draw the player in local coordinates. This is an immediate room switch; the original timed scrolling presentation is not yet implemented.

## Verification

Pure tests cover reveal timing, jumping/same-room lever contact, opening gates, destination metadata, stair position/fraction, departure delay, arrival wait and completed-stage gem seeding. The native audit compares whole map bytes and background pixels through reveal/opening, 4900 lever-contact cases per cartridge and 46 native stair updates per cartridge. It also compares Pyramid 02 rotating-door removal. There are four supported cartridge profiles.

The managed walkthrough performs controlled contacts with authentic gems, completes pyramids 01 and 02 and returns to 01. Expected score is 8500, reserves remain 4, and completed gems stay removed. These are controlled contacts, not an autonomous full playthrough. Local evidence lives under `artifacts/exit-roundtrip-<sha1>-01/`.

The actual MonoGame diagnostic `--exit-smoke` completes Pyramid 01 and arrives in Pyramid 02 with score 4000 and four reserves. Nineteen GPU captures were checked against the runtime ROM-backed background: zero differing native pixels outside actor regions, with uniform integer-scaled pixel blocks. Closed and open door captures were visually inspected. Independent hardware/openMSX verification remains separate.

## Remaining presentation work

The native map travel and the cartridge ending ([ending](ENDING.md)) are implemented; destination loading currently switches directly into the measured entry animation. A new game and a death retry play the native entry through the door ([player death](PLAYER_DEATH.md)). Rotating doors are implemented ([rotating doors](ROTATING_DOORS.md)); cartridge trap walls follow each revision's own routine ([trap walls](TRAP_WALLS.md)). Full 15-pyramid manual playthroughs are still required.

No original artwork or audio is added to source control or the distribution. Frames and sprite patterns are read from the player's cartridge and validated extraction.
