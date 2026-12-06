# Expanded disk campaign

The independently identified Konami Game Collection Volume 1, Disk 2 image now supplies a separate 60-pyramid campaign to the managed game. Select the original ZIP or its DSK directly. The 16 KiB cartridge is not required, and no cartridge-derived resource is used as a fallback.

## Exact source and inventory

The supported disk is 737,280 bytes with SHA-1 `906f91a8e86dfaf2d2321c27b5b5565b4a67c090`. Its filename and SHA-256 are documented in [ROM_GUIDE.md](ROM_GUIDE.md). The read-only FAT12 reader checks the whole-image identity, filesystem geometry, file lengths and cluster chains. Original input bytes are never modified.

The disk contains **29 stages in DATA1 and 31 in DATA2**, not thirty in each file. The sixty stages comprise **95 rooms**, with one, two or three rooms per stage. Each bank reserves a 242-byte header with metadata/terrain pointer pairs; unused entries retain old RAM contents and must not be counted as stages. Each room contains 736 raw tile-map bytes (32 columns by 23 rows). This is different from the cartridge's packed half-map terrain.

Metadata includes three room descriptors, four fixed five-byte exit records and counted lists of mummies, gems, knives, pickaxes, rotating doors and trap-wall records. Disk room numbers and full-byte destination numbers remain explicit. Raw metadata and the unhandled trailer are retained in the private inventory. Disk stages are not compressed into the cartridge's four-bit exit destinations or one-bit room fields.

## Extraction and runtime

`ExpandedDisk` reads FAT12 and loads the original KING.USR and GAME.USR program segments. `ExpandedStageDecoder` checks complete stage boundaries. `ExpandedProfiles` reads this disk's own jump tables, player patterns, object contact bounds, mummy behavior tables, digging frames, knife tables, exit frames and sparkle colors.

`ExpandedDiskMachine` executes the original graphics and object-setup routines in isolated MiniMsx RAM. The two native file helpers are adapted to read an in-memory file buffer for these bounded extraction calls. The graphics routines, source sprite patterns and color data remain unchanged. The blank cartridge buffer used to construct MiniMsx is not a source of game content. No sibling repository or original-cartridge content is copied.

Native gameplay video setup `$8466`, font setup `$86C0`, room graphics `$9BA8`, metadata setup `$B9D9`, tile conversion `$A947` and room drawing `$A926` provide extraction evidence. Room products remain raw VRAM/register binary files, decoded at runtime. Screens and gameplay preserve 256-by-192 square pixels inside the existing 256-by-212 presentation frame.

Automatic setup accepts a supported ROM, DSK or ZIP containing exactly one supported image. Disk source copies use `.dsk` in the private cache. Each source hash has independent immutable generations; validation requires all sixty stages, all 95 room comparisons, the matching disk audio identity and checksums. `expanded-profile.json` identifies gameplay-backdrop/font/HUD graphics revision 2; older incomplete attempts trigger repair without replacing their evidence.

The session selects sixty stages for the disk and fifteen for the cartridge. Managed movement, stairs, items, digging, knives, enemies, death/retry and linked entry use the corresponding disk tables and existing gameplay components. Expanded rotating doors now implement the sixteen-contact activation, native player passage, six animation updates and final collision orientation. All animation pixels come from the disk's native table. Completed stages retain the existing gem/bonus persistence.

The disk campaign now plays its own four-page pyramid map (15 pyramids per page, with region-boundary background switches on call 88 and one-call SAT marker upload delay) before entering the linked destination, and routes `60 -> 1` through the music-gated final GOAL branch (`GoalMusicGateCall = 167`, `GoalPauseCalls = 129`, `GoalCompletionCall = 295`). `expanded-profile.json` requires graphics revision 3 with the four native map pages and audit. Native ending artwork and editor UI remain pending.

## Audio

The disk's original PSG sequencer is called at `$8EB5` and updated at `$8F4E`, at 60 Hz. State observation covers all three channel activity bytes and the complete sequencer/falling state. Finite sounds must stop natively; loops require repeated complete states and identical PSG event periods. Landing command 2 is verified to stop the falling channel. Captures are checked for nonzero rendered output before the package can become ready.

The application retains its common event IDs, with explicit native disk commands:

| Application event | Native disk command |
| --- | --- |
| Falling / landing | 1 / 2 |
| Rotating door, pickup, pickaxe, throw, appear, hit, gem, extra life | 3, 4, 0x45, 6, 0x87, 8, 9, 0x8A |
| Stage track / exit close | 0x8B / 0x8D |
| Pyramid bonus | 0x91 |
| Stage clear | 0x9F |
| Start and transition fanfare slots | 0x9C |
| Game Over / death | 0xA5 / 40 |

Seventeen audible outputs (eight songs and nine effects) are prepared from the disk. The shared MSX audio player retains its 32 ms software queue. Software dispatch and sequencer checks do not measure acoustic device latency.

## Verification evidence

Private local artifacts record:

- `artifacts/expanded-extraction-03/`: all sixty pyramids / 95 native room map and pixel comparisons passed, including native font/HUD extraction.
- `artifacts/expanded-motion-04/`: 68,400 controlled native/managed player updates across all 95 room maps, zero differences; 172 rotating-door cases, zero map/name-table differences.
- `artifacts/expanded-first-run-01/`: first launch directly from the owner's ZIP, source-specific DSK cache, complete audio extraction and subsequent reuse/repair checks.
- `artifacts/expanded-exit-runtime-01/`: actual MonoGame collection/lever/departure/arrival from pyramid 1 to 2, score 4,000 and four reserves; twenty crisp GPU captures with zero background mismatches outside dynamic actors.
- `artifacts/expanded-dig-runtime-01/`: actual native-disk audio playback, including three strikes for the selected short digging action.

Controlled comparisons are not a manual playthrough of all sixty levels. A preliminary forced-collection walkthrough encountered enemies and tool-use constraints in many stages and is retained as failed diagnostic evidence; it does not establish a campaign regression or a passed full playthrough. Do not advertise complete end-to-end campaign validation.

## Controls and remaining work

Arrows move/use stairs. Space jumps with empty hands or uses the held tool. R starts a fresh run. In the expanded player lab, Page Up and Page Down start the neighboring pyramid for testing; this resets the run. P switches between the player lab and room viewer; F1 explains the editions.

The disk's native editor is identified and retained as source evidence, but an editor UI is not implemented. Room scrolling now follows the disk's own `chkScroll` and state 9 ([room scrolling](ROOM_SCROLL.md)). Finishing pyramid 60 now plays the disk's own ending, captured from the disk program ([ending](ENDING.md)). An idle title plays the disk's own demo, pyramid 41, read from its state 2 ([title demo](ATTRACT_DEMO.md)). Native title/inter-stage presentation and a complete campaign playthrough remain work in progress. This is a playable expanded campaign milestone, not a claim of complete original-game fidelity.

## Gameplay backdrop correction and falling walls

The initial expanded capture used the boot video table at `$87B1`, leaving VDP register 7 at `$E4` (backdrop color 4). Native gameplay calls `$8466` from `$8207`, setting R7 to `$E0` (black). The isolated extractor had omitted that call. Earlier map/pixel comparisons shared this incomplete initialization, so zero differences did not prove the correct gameplay backdrop. The extractor now executes the native routine, records R7 in every room audit and requires `$E0` in all 95 captured register files. Revision-1 generations are rejected and rebuilt automatically; the source palette and artwork are unchanged.

Expanded falling walls now follow `$AEBD..$AF8C`: exact trigger contact, upward ceiling search, shared timer reset, four-pixel drops every 32 native timer counts, original map IDs `$19/$1A`, obstacle waiting, final solid restoration and grounded-player crushing contact. The ceiling tile is preserved unless the search reaches the top row. The renderer maps these cells to authentic disk patterns; there is no generated wall art. Native update order places trap checks after movement/item collection and rotating-door animation afterward.

`artifacts/expanded-traps-02/expanded-trap-audit.json` compares all thirty native trap records in three controlled scenarios each (stay, leave, airborne), totaling 90 cases / 72,000 updates with zero differences in native state, Y, affected map columns, timer resets and lethal-contact decisions. This remains controlled emulator evidence rather than independent hardware validation.

The death presentation retains the native frozen pose during the 49-call sound and hides the scene sprites on the first wipe column. The earlier renderer incorrectly kept actors above the wipe; the new visibility gate is checked against native SAT clearing. See [death presentation](PLAYER_DEATH.md).
