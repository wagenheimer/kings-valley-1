# Structural cartridge stage extraction

## Scope

The four inventoried 16 KiB cartridges can now produce 15 structural pyramid documents. This is a research export, not a complete playable content generation. Original disk/Plus and NOP enhanced images are outside these profiles. No ROM-derived documents are tracked in Git.

```sh
dotnet run --project tools/KingsValley1.Tool -- extract-stages /path/to/cartridge.rom artifacts/new-stage-export
dotnet run --project tools/KingsValley1.Probe -- /path/to/cartridge.rom artifacts/new-terrain-audit --audit-stages
```

Each output directory must be new. The stage export writes pyramid-01.json through pyramid-15.json plus a schema-1 manifest recording source SHA-1/SHA-256, table address, limitations and SHA-256 of each output file. An interrupted export without its final manifest is incomplete. No previous successful export is replaced.

## Measured profiles

| Source SHA-1 | Pyramid pointer table | Native setup routine |
| --- | --- | --- |
| dda0d1bf4da8b159d08add8b7f4dc75da3e6e242 | 0x6D70 | 0x6AA3 |
| 43dc3911b9a336bb7b17bdbe6e48464e01f2c425 | 0x6D70 | 0x6AA3 |
| a4383f789482a9e868a9f136aa722129673c2a81 | 0x6D70 | 0x6AA3 |
| bbbb29b2b4e627e874107faed8445843380b0414 | 0x6D68 | 0x6A90 |

Addresses were located in the supplied cartridge bytes and interpreted using the annotated King's Valley disassembly as reference: https://github.com/GuillianSeed/Kings-Valley . The disassembly remains unversioned research material; its assembly and data were not copied into implementation or tests. Synthetic test fixtures contain invented inputs.

## Structural format

The native table has 15 pyramid pointers followed by four half-map bank pointers. Each terrain descriptor selects a bank in its high nibble and a 44-byte bitmap in its low nibble. Bank 3 marks the last descriptor. Each half-map is 16 columns by 22 rows, most-significant bit first. Every set bit produces native terrain value 0x12; clear bits produce zero. Terrain width is 32 or 64 cells for the observed data. Keep these as raw native map coordinates; do not infer gameplay collision or presentation offsets from this export alone.

Four exit slots follow: 0xFF marks an absent slot; present slots retain Y, packed X and destination/direction. Counted groups then hold mummies, gems, knives, pickaxes, rotating doors, trap walls and stairs. All records preserve raw field values and expose decoded positions. Ordinary positions, rotating doors and stairs use different room bits. Terrain remains separate from all those records, including stairs; this is not yet a full background assembler.

Every stage except the final physically stored block must end exactly at the next stage pointer. The final block is bounded by the pointer table; its exact terminator is derived from the counted records. Invalid descriptors, out-of-range half maps, truncated records and unknown cartridge hashes fail explicitly.

## Evidence

- Extracted all 15 documents from each of the four profiles: 60 structural exports.
- First native Pyramid 01 setup wrote all 704 expected terrain cells; zero missing/different values against the decoder.
- The audit boots MiniMsx, then invokes the measured native setup routine for each destination pyramid. It records the first zero/0x12 terrain writes before object overlays, using RAM root 0xE700 and native row stride 96.
- All 60 native terrain comparisons passed with zero missing/different cells. Raw write evidence and JSON summaries remain under ignored artifacts/audit-*.
- The bbbb revision differs from dda0 in object records for pyramids 10 and 12. The other two inventoried images have identical exported stage structures to dda0 after excluding source addresses. This is a content comparison, not a proof of identical game logic.

## Limits

Native-routine agreement inside MiniMsx is not independent openMSX/hardware validation. Direct setup calls do not validate campaign transitions, player/enemy behavior or timing. Object records are structurally decoded and unit tested, but their complete runtime effects have not been validated. Original cartridge integrity is not inferred from a matching community catalog hash. Catalog profiles retain ExtractionValidated=false.

Next: validate the raw object records and assembled terrain/mechanisms against independent reference execution, extract reusable original patterns/sprite layers and implement a native data-driven room assembler. Keep collected items and actors dynamic rather than baked into the background.

## Follow-up completed

Native room assembly and initial object layers are now implemented and compared with native rendering. See [ROOM_ASSEMBLY.md](ROOM_ASSEMBLY.md) for the 88 room comparisons, separate actor evidence and remaining validation limits.
