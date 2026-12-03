# King's Valley: original cartridge and expanded disk edition

## Which edition contains all the levels?

There are two distinct editions. The original cartridge is complete as originally released with 15 pyramids. The expanded disk edition has a 60-level campaign and a native level editor. Calling the disk edition "the complete ROM" can be misleading: it is a different edition on disk, not proof that the original cartridge is missing levels.

| Edition | Original release/content | Media | Native editor | Current remake status |
| --- | --- | --- | --- | --- |
| Original King's Valley | Konami, 1985, RC727; 15 original pyramids | 16 KiB MSX cartridge ROM | No | Four inventoried hashes have structural extraction, native-room audits and a desktop room viewer; managed gameplay is unfinished. |
| Expanded King's Valley, also called King's Valley Plus / with Edit mode | Konami Game Collection Vol. 1, 1988; 60-level edition | MSX disk; supplied image is Disk 2 of 2 | Yes | All 60 stages / 95 rooms extracted and playable through managed gameplay; native editor, presentation and some mechanics remain unfinished. See EXPANDED_DISK.md. |

The original 15 and expanded 60 must remain separately selectable campaigns. Do not advertise 75 unique stages, combine their progression, or call the expanded set a verified superset until layouts and overlap have been compared.

## Exact expanded image supplied by the owner

Archive filename:

```text
Konami Game Collection - Volume 1 (1988)(Konami)(Disk 2 of 2)[SCC].zip
```

Its member is:

```text
Konami Game Collection - Volume 1 (1988)(Konami)(Disk 2 of 2)[SCC].dsk
```

Uncompressed size: **737,280 bytes (720 KiB)**.

- SHA-1: `906f91a8e86dfaf2d2321c27b5b5565b4a67c090`
- SHA-256: `67ea801c270e5688cad1dd8f6e9263a48fd97a543e33418d702bc3f8a56d4b04`

The FAT12 directory contains KING.USR, GAME.USR, EDIT.USR, AUTOEXEC.BAS, WORK.DAT, EDATA0, DATA1 and DATA2. The startup BASIC program loads KING.USR. GAME.USR and EDIT.USR have separate native binary load headers. The current extractor independently reads all sixty stages and compares all 95 rooms against the disk program. This does not establish a complete manual campaign playthrough.

Keep the original ZIP and disk image unchanged. Do not rename .dsk to .rom. Disk 2 is the inspected King's Valley program disk; no claim is made that Disk 1 can always be omitted from every original boot/audio workflow. The filename's SCC label concerns audio support and does not establish a different graphics edition, level count or complete compatibility by itself.

The previously found 524,288-byte Konami Game Collection ROM image is a different binary and mapper profile. It is not interchangeable with this disk by filename alone. Its contents need separate verification.

## Original cartridge currently used for research

The working 16 KiB image has SHA-1 `dda0d1bf4da8b159d08add8b7f4dc75da3e6e242` (the local archive was named King's Valley 1 (1985) Konami [RC-727] [8553].zip). openMSX lists this hash without an explicit integrity status; do not describe it as a verified original dump. It produced the current 15-stage extraction and room audits.

Other inventoried 16 KiB images are:

- `bbbb29b2b4e627e874107faed8445843380b0414`: different stage-table addresses and trap-wall records in pyramids 10 and 12; openMSX has no explicit status classification.
- `43dc3911b9a336bb7b17bdbe6e48464e01f2c425` and `a4383f789482a9e868a9f136aa722129673c2a81`: openMSX classifies these as protection-removed modifications.

The initial MAME/GoodMSX catalog entries `07448ffb20f260df159a19df2cae1ee5545a0aef` and `0cf26bf02c5b94df118129a681a7f14add708177` were not found in the inspected Downloads ZIPs. Catalog recognition alone does not validate extraction or behavior. Enhanced NOP hacks remain separate research candidates.

## Guidance inside the application

Press F1 in the desktop room viewer to read two native-font pages: Original cartridge and Expanded disk edition. The pages explain their content and current support separately. F1 advances/closes the guide; Escape returns to the room. Selecting this identified disk or its ZIP now prepares a separate expanded campaign automatically. It is never silently treated as a cartridge.

The cartridge/disk setup retains separate exact hash/size identities and validated generations. Finding a file must never imply extraction or gameplay readiness.

## Sources and evidence

- Local disk directory, hashes and binary headers: ignored artifacts/disk2-research and artifacts/local-inventory.
- Release/editor history: https://generation-msx.nl/software/konami/kings-valley-with-edit-mode/release/3088
- Edition description (15 versus 60 and editor): https://www.hardcoregaming101.net/kings-valley/amp/
- Original cartridge metadata: https://raw.githubusercontent.com/openMSX/openMSX/master/share/softwaredb.xml

The 60-level edition description is historical documentation. This specific disk now has a measured 29 + 31 stage inventory, with 95 rooms and native map/pixel comparisons. Independent hardware validation and a full campaign playthrough remain pending.
