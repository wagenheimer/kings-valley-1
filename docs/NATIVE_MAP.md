# Native cartridge world map

`MapCaptureExtractor.Extract(byte[] rom, string outputDirectory, Action<string>? log = null)` captures the original cartridge map into `world-map.vram.bin` (16,384 bytes), `world-map.registers.bin` (8 bytes) and `world-map-audit.json`. These are private user extraction artifacts, not distribution assets. No PNG, synthesized background, ROM patch or alternate campaign is involved.

The extractor reaches the verified living first-stage gate through native boot, then requests the original stage-clear transition with source pyramid 1, destination 2, incoming direction 4 and outgoing direction 8. The native state machine toggles its map flag and runs its own wipe and map setup. Capture requires state 5, an even map flag and map counter zero. The report records every observed setup frame, timer phase and artifact SHA-256. The fixed HUD is native capture data; runtime score rendering remains a separate presentation responsibility.

The measured setup captures take 37 emulated video frames for all four supported cartridges, starting with native timer 87 and ending at timer 88 (phase zero). This is not a request to author a 37-call transition: native stage-clear initialization, 33 wipe calls and setup are distinct from frames spent completing native work. `SetupTrace` retains the exact state, substate, timer, wait and gate observations.

`WorldMapProfile.FromCartridge` reads the 15 native Y/X node pairs, eight colors, four signed Y/X arrow offsets, outgoing and incoming arrow pattern numbers, outline pattern and timing operands. Native sprite Y is one less than the displayed top row. Direction values 1, 2, 4 and 8 index the four entries through `ArrowIndex`.

The map routine writes colors using `timer & 7` and uploads sprites before changing the destination coordinates. Consequently, call 88 changes destination RAM, while call 89 first uploads those coordinates to SAT slots 19 and 20. Ordinary map playback ends on call 224. The audit compares all 224 calls against expected RAM, SAT and decoded sprite pixels, then checks all 60 node/direction destination combinations.

The final route from pyramid 15 to 1 uses the original GOAL branch. Its temporary point is native Y `0x97`, X `0x7B`; it uses the inverted upward arrow and hides the pyramid outline at Y `0xC3`. It does not finish on call 224. The first channel of freshly requested native sound command `0x91` finishes on driver/map call 167; the native post-music pause takes 129 calls counting that first waiting call, so native ending state 10 begins on call 295. The report records both counts. This audit steps the original sound driver before each map call, separately from audio device buffering and the VGM capture tail. Ending screen presentation remains a separate milestone.

The four 16 KiB profiles are `dda0`, `bbbb`, `43dc` and `a438` (full identities are recorded in each report). Regular map state, destination, sprite pixel and final-goal timing comparisons passed in MiniMsx for all four. This is emulator evidence; independent hardware comparison and runtime presentation review remain separate. Expanded disk campaign map extraction is not implemented by this pipeline.

## Managed presentation and cache upgrade

The desktop session now runs departure wipes, native map playback and arrival wipes before entering the destination. Map backgrounds and marker pixels are decoded from extracted VRAM; native sprite Y receives its one-pixel display offset. Score HUD digits remain dynamic. Extraction schema 3 requires and hashes the map capture, registers and audit, automatically upgrading older caches without replacing their immutable generations.

All four cartridge managed round trips through pyramids 1 and 2 passed with two completed pyramids, score 8,500 and four reserves. The final GOAL route currently holds its last map at the native ending gate; ending artwork is not implemented. This feature applies to the original 15-pyramid cartridge campaign. The 60-level disk edition remains identified but unsupported.

## Disk map footer

The disk map pages carry a `PYRAMID-nn` footer on row 23. The disk prints it at stage start (`$82A0` calls `$85EC`, which prints `D854 + 60 × D858`), and the map routine `$BBFC` leaves that row alone, so during the map it shows the pyramid just left. The extracted pages hold `00`, because the extractor draws the HUD before setting `D854`. The session patches the two digits with the source pyramid when it presents a disk map page. `D858` only advances after pyramid 60, which the remake does not reach. Cartridge map captures have no footer row, so the patch finds nothing there.
