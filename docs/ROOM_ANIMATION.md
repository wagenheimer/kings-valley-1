# Native room color animation

`NativeRoomAnimation` reproduces the cartridge's `drawBrilloGemas` routine, including both treasure sparkles and the lower part of the exit lever. It modifies SCREEN 2 color bytes in the live VRAM buffer. No artwork, palette sequence or timer is invented.

## Cartridge measurements

All four inventoried 16 KiB cartridges have the same relevant routine and tables:

| Item | Native address / behavior |
| --- | --- |
| Animation routine | `$4BE4` |
| Global logic timer | `$E003`, incremented by `runGame` |
| Sparkle table | `$4C09`, four bytes read from the selected cartridge |
| Lever table | `$4C0D`, four bytes read from the selected cartridge |
| Color phase | `(timer >> 1) & 3` |
| Sparkle color writes | 24 bytes at `$0288`, `$0A88`, `$1288` |
| Lever color writes | 3 bytes at `$02E5`, `$0AE5`, `$12E5` |

The first three animated tile colors span three full eight-row pattern entries. The lever only changes its bottom three rows. `fillVRAM3Bank` writes physical VRAM destinations directly; the CPU writes do not derive their destinations from VDP register 3. The native room SCREEN 2 setup maps these addresses into the three color-table banks.

The phase holds each index for two logic calls and repeats after eight. The last two entries have the same color, so the visible third color lasts four calls. The global timer wraps at 256; this preserves the animation cycle. These are logic calls, not a separately authored animation clock. Pausing gameplay must preserve the global timer. Applying the current phase again after rebuilding a room is safe: `Apply` reports actual changed bytes rather than assuming a previous buffer is still present.

## Integration

Create the profile once with `NativeRoomAnimation.FromCartridge(image)`. After assembling the room VRAM and before decoding the SCREEN 2 image, call `Apply(vram, registers, session.WorldTick)`. Call it again when the world timer changes. Update the displayed background texture when it returns `true`; room changes also need their normal background refresh. Use the same mutable VRAM buffer that the renderer decodes.

## Verification

`RoomAnimationTests` covers the native two-call cadence, eight-call repetition, all three banks, exact write footprint and actual dirty results. The tests were first observed failing against an inert implementation.

`KingsValley1.Probe --audit-animation` boots the cartridge using the established research input (SPACE on frames 420 through 479, capture after frame 900), then writes every possible timer byte to `$E003` and calls `$4BE4`. Each case compares all 16,384 VRAM bytes and the complete decoded SCREEN 2 background against the managed animation. Run the audit separately for each inventoried cartridge; output is local research evidence and must remain outside source control.

This is a differential comparison against cartridge execution in MiniMsx. It does not establish hardware/openMSX timing validation or fidelity of other gameplay animations.

### Recorded comparison result (2026-11-28)

All four inventoried cartridges passed 256 timer cases each (1,024 total), with zero VRAM-byte or decoded-pixel discrepancies:

- `dda0d1bf4da8b159d08add8b7f4dc75da3e6e242`
- `bbbb29b2b4e627e874107faed8445843380b0414`
- `43dc3911b9a336bb7b17bdbe6e48464e01f2c425`
- `a4383f789482a9e868a9f136aa722129673c2a81`

Local evidence: `artifacts/animation-audit-<source-sha1>/animation-audit.json`. The audit class was linked unchanged into an ignored local runner using the isolated test build assemblies. Both targeted unit tests passed. These checks establish the byte transformation and logic-call cadence; they do not establish whole-game visual acceptance.
