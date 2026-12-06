# First milestone: cartridge inspection

Owner approved starting the independent remake on 2026-11-27. This milestone implements research tooling, not gameplay.

- Create a .NET 10 solution with an extraction library, CLI and unit tests.
- Add failing tests for exact hash/size recognition, unknown input, truncated input and read-only inspection.
- Implement immutable catalog profiles and byte-based SHA-1/SHA-256 inspection. Catalog recognition must not imply validated extraction.
- Provide an inspect command producing an English JSON report; nonzero exit distinguishes unknown images and input errors. Never write the source file.
- Document attribution, separate user-data namespace and next extraction gate.
- Build, test and exercise CLI success/error paths using synthetic data outside version control.

Next milestone: locate a user-supplied supported cartridge, measure boot/VRAM state and validate the first genuine screen/stage extraction. Existing SCREEN 2 codecs are candidates for audited reuse; sequel-specific addresses and rules are excluded.

## Verification completed

- dotnet build KingsValley1.slnx: succeeded, zero warnings/errors.
- dotnet test KingsValley1.slnx --no-build: six tests passed.
- CLI smoke check: synthetic unknown image returns 1; source SHA-256 unchanged; usage and missing-file errors return 2.
- No real King's Valley I cartridge was available in the inspected repository. Hash catalog matching is tested directly; no end-to-end recognized real-ROM or extraction validation is claimed.

## Second milestone: structural stage extraction

- [x] Locate measured pointer/setup addresses independently for each inventoried hash.
- [x] Write decoder tests using synthetic data and observe the missing-implementation failure.
- [x] Export pure terrain and separate native object records with strict input bounds.
- [x] Add per-file/source hashes and refuse to overwrite an existing output directory.
- [x] Compare all 15 terrains across four profiles with native setup writes inside MiniMsx.
- [x] Preserve revision-specific stage content differences.
- [ ] Validate independently with openMSX or hardware before calling extraction complete.

## Third milestone: native room assembly

- [x] Write failing tests for item removal, native stairs, actor separation and HUD alignment.
- [x] Implement native map construction with removable item/mechanism layers.
- [x] Read authentic per-profile tile tables and render binary SCREEN 2 room data.
- [x] Check grounded knife placement and preserve the stair beneath a removed knife.
- [x] Compare native maps and 88 native room backgrounds across the four profiles.
- [x] Visually inspect the first room with items, clean and with one gem removed.
- [x] Preserve raw native actor SAT/pattern/index evidence separately.
- [ ] Validate independently with openMSX or hardware.
- [ ] Implement gameplay, actor animation and collision behavior in a later milestone.

## Fourth milestone: desktop viewer and movement research

- [x] Add a MonoGame desktop host with runtime binary rendering and integer pixel scaling.
- [x] Verify capture manifest/source identities and reject missing/tampered files.
- [x] Add room/pyramid navigation, removable item preview and separately drawn actor evidence.
- [x] Show an original-versus-expanded edition guide in the viewer using native font patterns.
- [x] Identify the owner's supplied Disk 2 image and document exact hashes/content/support limits.
- [x] Record the first native player-memory trace after a measured readiness gate.
- [ ] Implement managed player movement/collisions after additional reference scenarios.
- [ ] Extract and validate the expanded disk's complete stage inventory.

## Fifth milestone: managed walking and jumping slice

- [x] Read native jump and animation-index tables for the four inventoried profiles.
- [x] Implement fractional walking, initial collision checks, jumping and falling in C#.
- [x] Compare 5,760 controlled native/managed updates with zero differing records.
- [x] Render authentic player poses separately in the desktop lab.
- [x] Test the actual window during movement, jump and landing; preserve GPU captures.
- [ ] Implement and validate stairs, tools, enemies, room transitions and progression.

## Sixth milestone: stair traversal

- [x] Add failing tests for ascent entry, alternate-update movement, endpoint exit and descent pause.
- [x] Implement native stair acquisition, alignment, diagonal traversal, pause and reversal.
- [x] Preserve combined Up+Jump clearance semantics with a regression test.
- [x] Expand native differential checks to both slopes, knife treads and rejected alignment.
- [x] Add Up/Down controls and a diagnostic using the authentic first-room stairs.
- [x] Exercise the desktop window and inspect a GPU capture during descent.
- [x] Implement player-driven item collection in the seventh milestone.

## Seventh milestone: item collection

- [x] Test native contact boundaries, room checks, one-tool inventory and delayed gem cleanup.
- [x] Implement gem scoring and knife/pickaxe pickup with native map restoration.
- [x] Decode the cartridge animation stream and native mirrored held-tool patterns.
- [x] Compare 5,128 native pickup cases and all three sprite banks across four profiles.
- [x] Exercise all three pickups in MonoGame and inspect native held-tool rendering.
- [x] Capture the GPU scene through a preserved render target; compare 12 frames with CPU backgrounds.
- [ ] Implement and validate knife throwing and pickaxe use.

## Eighth milestone: pickaxe action

- [x] Trace native knife/pickaxe action states without importing cartridge code.
- [x] Implement eligibility, lateral digging, native crack-table overlays and tool consumption.
- [x] Preserve the earlier/later trap-brick and removed-cell differences.
- [x] Compare 832 controlled scenarios / 24,768 updates against native routines across four profiles.
- [x] Exercise authentic item pickup followed by valid digging in the desktop host.
- [ ] Implement and validate knife flight, collision, bounce, fall and recovery.

## Ninth milestone: knife action and recovery

- [x] Read native flight-pattern and bounce tables from each verified cartridge profile.
- [x] Implement measured throwing guards, release animation, flight, collision, bounce and fall.
- [x] Preserve native tile flight versus sprite bounce/fall presentation.
- [x] Return a landed knife to its original inventory identity at its runtime position.
- [x] Compare 1,824 scenarios / 37,302 updates across four profiles, including visible name-table writes.
- [x] Regress source-object isolation and completed digging-overlay cleanup.
- [ ] Implement active enemies and validate knife hits against them.

## Tenth milestone: active mummies and knife impacts

- [x] Read native type speeds/colors, thinking/stair tables, poses and hit bounds per profile.
- [x] Implement all native mummy states, pursuit, stairs, stress and neighboring-room guards.
- [x] Integrate native-order world updates, knife impacts, 100-point scoring and reappearance.
- [x] Compare 380 AI scenarios / 342,000 updates across all four cartridge profiles.
- [x] Compare 7,200 hit contacts and 40 combined flight/impact scenarios / 3,440 updates.
- [x] Exercise actual MonoGame combat and review impact/appearance captures.
- [ ] Implement player contact damage, death/life loss and restart flow.

## Eleventh milestone: player death, reserves and retry

- [x] Read native contact bounds, initial lives, death-track timing and Game Over text from verified cartridges.
- [x] Implement stair-compatible contact, frozen death state, native sound-derived delay and column wipe.
- [x] Restore room/items/enemies after reserve consumption while preserving score.
- [x] Add native Game Over presentation and a fresh-run control in the lab.
- [x] Compare 12,600 contacts, 980 sound-gate updates and 528 wipe/rebuild updates across four profiles.
- [x] Regress 12,960 explicit-world-clock movement updates and exercise all five deaths in MonoGame.
- [ ] Implement original entry-door playback and the title-return flow.

## Exit progression milestone (2026-11-29)

- [x] Read native exit frames and contact profiles from each supported cartridge.
- [x] Reveal the door after gems, require the native lever contact, and animate opening/closure.
- [x] Reproduce fractional stair traversal and render authentic door occlusion sprites.
- [x] Follow cartridge destination/entry links, preserving score, reserves and reward state.
- [x] Preserve completed gems and pay the completion bonus once per pyramid.
- [x] Compare native door states, pixels, lever contacts, stairs and rotating-door removal.
- [x] Check controlled linked-pyramid round trips and actual MonoGame GPU captures.
- [x] Reconstruct native map travel and the cartridge ending presentation.
- [x] Play the cartridge title demo from its recorded controls ([title demo](../ATTRACT_DEMO.md)).
- [x] Reconstruct the cartridge room scroll ([room scrolling](../ROOM_SCROLL.md)).
- [x] Replay the native entry after a lost life.
- [ ] Reconstruct the initial-title flow.
- [ ] Finish manual campaign playthroughs and independent reference validation.

## Expanded disk campaign milestone

- [x] Identify exact owner-supplied Disk 2 bytes and read FAT12 without changing the source.
- [x] Decode 29 + 31 stages and all 95 rooms, preserving original metadata.
- [x] Compare native object maps and rendered room pixels for every room.
- [x] Extract independent disk sprites, font, HUD, animation tables and audio.
- [x] Integrate disk/ZIP automatic setup, separate immutable generations and repair.
- [x] Integrate sixty-stage managed sessions and expanded rotating doors.
- [x] Compare 68,400 motion updates and 172 rotating-door cases against native code.
- [x] Exercise actual MonoGame collection, exit progression, audio and pixel scaling.
- [ ] Complete the disk-specific title/inter-stage/ending presentation and native editor UI.
- [x] Implement expanded falling-wall behavior and compare 90 native cases / 72,000 updates.
- [ ] Complete a full campaign playthrough.

Details and evidence: [EXPANDED_DISK.md](../EXPANDED_DISK.md).

