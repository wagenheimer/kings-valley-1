# King's Valley I: AI and Code Insights

This guide brings together the project overview, the enemy AI and the most interesting findings from reconstructing the original cartridge behavior. It describes the current implementation, not a finished remake or a claim of independent hardware accuracy.

## What the project currently contains

The remake has four exact cartridge profiles, extraction of the original 15 pyramids, native room assembly, a MonoGame desktop viewer and an experimental managed gameplay lab. Walking, jumping, falling, stairs, item collection, pickaxe use, knife throwing/recovery, active mummies and contact death/retries are implemented.

The game host runs C# gameplay. MiniMsx is a research and verification tool used by the separate probe executable; it is not running the original game behind the playable lab. MonoGame is integrated; Nez and Gum remain planned rather than implied dependencies of the current host.

The original cartridge and the expanded disk edition are separate work. The 1985 RC727 cartridge contains 15 pyramids. The 1988 Konami Game Collection disk edition contains a 60-level campaign and native editor; its 60-stage / 95-room campaign now has independent extraction and managed gameplay, while its native editor remains pending. No claim of 75 unique stages is justified without comparing the layouts. See [the edition guide](ROM_GUIDE.md).

## From cartridge bytes to the window

```mermaid
flowchart LR
    ROM[Verified cartridge] --> Tables[Stage and behavior tables]
    ROM --> Capture[Verified native VRAM and sprite capture]
    Tables --> World[Managed C# world]
    Tables --> Rooms[Runtime room assembly]
    Capture --> Rooms
    Capture --> Sprites[Native sprite decoding]
    World --> Rooms
    World --> Sprites
    Rooms --> Host[MonoGame presentation]
    Sprites --> Host
```

Stages retain terrain, stairs, tools, gems, exits, mechanisms and enemy records separately. A collected item changes the world data rather than leaving an item painted into a permanent background. Room rendering rebuilds the native name table while retaining authentic pattern/color data. Actors are decoded and drawn separately.

The picture is 256 by 192 native pixels, centered with ten black pixels above and below inside a 256 by 212 presentation frame. Integer scaling and PointClamp preserve square pixel edges. The extra rows are padding, not permission to stretch MSX1 artwork.

## The mummy AI in plain English

A mummy alternates between moving and deciding. Its decision examines the player's relative height, nearby stair/drop opportunities, obstacles and room position. This is a compact local decision system, not A* or a modern navigation mesh.

The search looks up to five positions in each direction. It retains native order priorities and stops a search direction at its first empty drop. That early return is significant: scanning farther seemed reasonable but disagreed with the cartridge. A regression test now protects the original behavior.

When an actor reaches an edge, some types try to jump while others drop. Walls can trigger a jump or a direction reversal. Repeated obstructions increase stress; sufficiently stressed actors disappear and reinitialize at their stage spawn. A separate neighboring-room guard turns an approaching mummy away when it would otherwise surprise a player standing beside the adjoining screen edge.

### Different types, different strengths

| Type | Native color index | Horizontal pixels per update | Thinking counter | Stair movement |
| --- | --- | --- | --- | --- |
| 0 | 15 | 80 / 256 | 3 | Every fourth timer count |
| 1 | 9 | 80 / 256 | 3 | Every update |
| 2 | 4 | 160 / 256 | 0 | Every other timer count |
| 3 | 8 | 160 / 256 | 0 | Every update |
| 4 | 10 | 176 / 256 | 3 | Every fourth timer count |

Type 4 walks fastest, but it is among the slowest on stairs. Types 0 and 1 walk at the same speed but have very different stair cadence. Vick walks at 168 / 256 pixels per update, so type 4 can gain on him along a clear horizontal platform. These values are routine-update measurements, not a hardware frame-rate claim.

### Lifecycle and impacts

```mermaid
flowchart LR
    Hidden[Hidden: 4] --> Appear[Appearing: 5] --> Walk[Walking: 0]
    Walk --> Think[Thinking: 7] --> Walk
    Walk --> Jump[Jumping: 1] --> Fall[Falling: 2] --> Walk
    Walk --> Fall
    Walk --> Stair[Stairs: 3] --> Walk
    Active[Active states: 0-3 and 7] -->|Knife hit| Hit[Impact: 6] --> Hidden
    Walk -->|Excess stress| Vanish[Disappearance: 8] --> Hidden
```

A knife hit is not permanent removal. It awards 100 points once, aligns the actor's logical Y to an eight-pixel boundary and starts the native flash/disappearance sequence. The mummy waits, appears through its native cloud animation and becomes active again. Stress disappearance follows a distinct reset path back to the original stage spawn.

The native update sequence also matters: mummies move first, then gem cleanup runs, then the player and knives update. A hit therefore changes logical coordinates after that tick's mummy sprite submission. The renderer preserves the submitted sprite anchor until the next mummy update instead of visibly snapping it early.

## Interesting details hiding in the code

### 1. A single action button has three meanings

With empty hands, Space attempts a jump. With a knife it attempts a throw; with a pickaxe it attempts digging. The player's current state and the native eligibility checks decide what happens. A rejected tool action keeps the tool and does not silently substitute a jump.

### 2. Smooth movement comes from fractional bytes

Vick's horizontal speed is 0x00A8, or 168 / 256 pixels per update. Position carries an integer pixel and an eight-bit fractional remainder. Several updates can change the fraction without advancing a whole pixel. Rounding the speed to an integer would alter wall arrival, stair alignment and animation timing.

### 3. The flying knife changes rendering systems

During horizontal flight the knife is drawn through native one/two-tile name-table patterns. During bounce and fall it uses native sprites. Replacing both with a single rotating projectile would change the original presentation. Its bounce deltas are read from a cartridge table, not approximated by a physics parabola.

The throw releases the knife on update 5, but the held-tool animation remains until update 21. A recovered knife retains its item identity at its new runtime position; the original stage records remain unchanged.

### 4. The hit box is asymmetric around the recorded point

Native knife/mummy contact uses unsigned carry arithmetic. In knife-minus-mummy coordinates, accepted X and Y deltas are -7 through +16. Treating it as a centered modern rectangle, or reusing item pickup arguments in the same order, produces wrong edge cases. The contact audit checks both boundaries and inactive actors explicitly.

### 5. Gems have a deliberate one-update delay

Touching a gem awards 500 points and marks it pending. The following gem update removes its four map cells and increments the collected-gem count. Preserving this order avoids duplicate scores and keeps overlapping knife backing data coherent.

### 6. Digging separates appearance from collision

A cracked brick can still block movement. The crack artwork is a native name-table overlay, while the collision map changes at the measured removal strike. A completed empty overlay is discarded so a later landed knife cannot be hidden beneath stale empty artwork.

In the controlled two-row floor test with initial action timer zero, removals occur on updates 44 and 80 and the action ends on update 92. The initial decrement wraps the eight-bit zero timer to 255; removing that wrap would change the opening cadence. Lateral digging uses a different initial timer.

### 7. Faster walking does not imply better stair movement

Mummy speed, thinking and stair cadence are independent native tables. This creates personality with very little data. Type 1 and type 0 share horizontal speed, yet type 1 climbs more often. Type 3 drops at edges where some other types attempt a jump.

### 8. The apparent randomness can be deterministic

One decision branch reads the Z80 I register. All four native probes measured I=0, so the managed default preserves that observed value. The implementation accepts the interrupt page as a comparison parameter instead of inventing a random-number generator. Behavior under an independently verified different BIOS remains a separate validation question.

### 9. SCREEN 2 is more than a bitmap

The TMS9918 screen is built from names, pattern bits and per-pattern-row color bytes. Its three vertical thirds can use different table banks. The same character code can therefore produce different pixels in different thirds of the screen. Incorrect bank or color indexing can corrupt an otherwise correct level layout. The [video decoder](../src/KingsValley1.Extraction/Video/Tms9918.cs) retains those addressing rules.

### 10. Revision differences include real bug fixes

The later profiles block a knife throw while an exit opens and add checks for adjacent objects. They also allow starting a dig on trap-wall brick 0x19. A removed dug tile becomes map ID 0x01 in the later profiles and 0x00 in the earlier one. Both look empty in the measured mapping, but preserving the logical distinction is intentional.

The earlier mummy jump collision path can consult the player's stored jump flag; the later path removes that dependency. The native audit exercises the vertical-player-jump condition explicitly. This is another reason to preserve cartridge profiles instead of assuming that similar graphics imply identical rules.

The structural exports also differ in object records for pyramids 10 and 12. The two protection-removed images match the baseline's exported stage structures after excluding source addresses; that does not prove all code is identical. See [stage evidence](STAGE_EXTRACTION.md) and [pickaxe revision details](PICKAXE_ACTION.md).

### 11. Image correctness and logic correctness are separate proofs

A passing collision test does not prove that a sprite is drawn correctly. A nice screenshot does not prove the actor uses the correct logic. The project separately checks source hashes, native routine outputs, map data, sprite attributes, GPU captures and visual presentation.

The room audit compared 88 native room backgrounds across four cartridge profiles. The current mummy audit compares 342,000 AI updates, 7,200 contact cases and 40 combined moving-knife/impact scenarios. Actual MonoGame combat evidence additionally records a 100-point impact, disappearance and reappearance. These are different kinds of evidence, not interchangeable claims of complete game compatibility.

### 12. The death delay is tied to music, and REST counts spare attempts

The original death handler waits for the first sound channel instead of using a separate authored delay. The finite death sequence yields 49 driver updates. The lab derives that count from the cartridge even though full audio playback is still pending.

Five initial lives produce REST 04 after the first entry: the HUD reports four reserves alongside the current attempt. A death consumes a reserve only after the 32-column wipe and its final rebuild call. Score survives the retry while gems and tools return to their original locations. R starts a fresh run with score zero. See [the death and retry evidence](PLAYER_DEATH.md).

### 13. A sparkle is a color-table write, not a new sprite

The original room routine writes the gem and exit-lever colors into all three SCREEN 2 banks. Its phase is `(worldTick >> 1) & 3`; two consecutive phases deliberately repeat the same color. The remake reads these small tables from the supplied cartridge and applies the same physical VRAM writes before decoding the room. No authored sparkle texture or particle system is involved. The displayed animation freezes during the death sequence.

### 14. Distribution and first-run content are separate

The executable contains extraction code and verified cartridge identities, not original game artwork or audio. The first-run loader prepares a private generation from the user's cartridge, records every file's SHA-256, validates it, then atomically publishes a pointer. Each later launch checks that inventory again. A failed or partial attempt cannot silently become the active generation. Missing or corrupted content is rebuilt locally.

The audio extractor runs the cartridge's PSG sequencer with the measured request bytes. It preserves the distinction between the original driver command and the displayed sound ID, and requires a measured loop for the in-game music. Seventeen audible sounds are extracted, including the native RAM-generated falling loop; landing is the native silent stop request. The desktop now routes implemented gameplay events through the shared MSX audio engine/player used by King's Valley II. Remaining title/door/progression events are separate from the verified sound inventory.

### 15. The last gem does not create a door by itself

Gem collection and exit behavior are separate native state machines. An exit first notices that all gems are collected, then draws its closed frame on the following call, checks a jumping hand contact against the lever, and advances its status counter at 32-call timer boundaries. Its destination is a cartridge link, so going to the next numbered pyramid is not a valid general replacement.

The native disappearance of rotating doors also leaves map IDs 0 and 1 in their two columns. Writing zeros to both columns looks plausible, but failed the native map comparison. Pixel equivalence and byte-for-byte state equivalence remain separate checks. See [the exit implementation and evidence](EXIT_PROGRESSION.md).

## Where to explore the implementation

| Subject | Main source |
| --- | --- |
| Walking, jumping and player action states | [PlayerMotion.cs](../src/KingsValley1.Extraction/Gameplay/PlayerMotion.cs) |
| Mummy state machine and local decisions | [MummyActor.cs](../src/KingsValley1.Extraction/Gameplay/MummyActor.cs) |
| Throw, flight, bounce and fall | [KnifeAction.cs](../src/KingsValley1.Extraction/Gameplay/KnifeAction.cs) |
| Pickaxe eligibility and crack overlays | [PickaxeAction.cs](../src/KingsValley1.Extraction/Gameplay/PickaxeAction.cs) |
| Contact rules, death timing and reserve state | [PlayerLife.cs](../src/KingsValley1.Extraction/Gameplay/PlayerLife.cs) |
| Gems, inventory and runtime knife recovery | [ItemCollection.cs](../src/KingsValley1.Extraction/Gameplay/ItemCollection.cs) |
| Update order, ROM-backed graphics and desktop lab state | [RoomViewerSession.cs](../src/KingsValley1.Extraction/Presentation/RoomViewerSession.cs) |
| Controlled native comparisons | [NativeMummyAudit.cs](../tools/KingsValley1.Probe/NativeMummyAudit.cs) |

## What remains unfinished

Contact with active mummies now causes death, reserve loss and a clean retry. Linked exit progression and destination entry now work, with one-time bonuses and completed-gem persistence. A new game and a death retry replay the native door entry, checked call by call against the cartridge. The disk's own title demo remains unfinished; the disk's ending is captured from its program; the cartridge ending, title presentation, title demo, room scrolling (cartridge and disk) and trap walls are implemented ([ending](ENDING.md), [title presentation](TITLE_PRESENTATION.md), [title demo](ATTRACT_DEMO.md), [room scrolling](ROOM_SCROLL.md), [trap walls](TRAP_WALLS.md)). The cartridge's two programs differ in their trap-wall routine, so the remake picks the rules by revision. Rotating doors work on the cartridge and the disk, compared against the native routines ([rotating doors](ROTATING_DOORS.md)). Score-earned extra lives follow the native 10k/30k reward counter.

The comparisons run native routines in MiniMsx. Independent openMSX/hardware verification and full campaign playthroughs remain necessary before claiming complete fidelity. ROMs, extracted content and personal saves are excluded from Git.

The original cartridge map sequence now uses extracted VRAM and native sprite tables. Its destination marker becomes visible on call 89 and ordinary travel lasts 224 map calls. The final GOAL route waits for the measured native music gate and pause; the session then plays the native ending. Expanded disk content uses a separate 60-stage pipeline; see [expanded disk engineering](EXPANDED_DISK.md).

A disk-format curiosity: DATA1 contains 29 stages and DATA2 contains 31. Their reserved table headers contain stale RAM after the active pointers, so counting every plausible-looking word gives a false inventory. The expanded game also stores complete room terrain and full-byte exits rather than the cartridge half-map format. These differences explain why changing a stage-count constant would not have added the expanded edition correctly.

The expanded extractor now runs native gameplay video setup before capture: boot R7=$E4 is replaced by gameplay R7=$E0. Shared initialization can make two renderers agree while both show the wrong scene state; register readiness must be checked independently. Expanded falling walls now preserve ceiling tiles and share the native timer reset, with 72,000 matching differential updates.
