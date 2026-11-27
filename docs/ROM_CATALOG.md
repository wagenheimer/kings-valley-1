# Source and edition catalog

Research date: 2026-11-27. Catalog presence is not runtime validation.

## Known families to investigate
- Original MSX cartridge, product RC727: current MAME lists kingval and kingvala, each 16 KiB. Exact metadata is preserved in rom-catalog.json.
- Older catalogs list additional Alt names. Reconcile those identities with current MAME and openMSX; do not call modified/bad dumps official editions.
- King's Valley with Edit mode / King's Valley Plus: disk edition associated with Konami Game Collection 1. Generation MSX describes RA002 as a planned standalone disk release with no proof of standalone publication. Treat the compilation and standalone claim separately.
- Regional packaging, OEM releases, translations, hacks and rereleases: research candidates only. Byte-identical packaging variants do not need separate gameplay implementations. Modified distributions need explicit classification.

## Sources
- https://raw.githubusercontent.com/mamedev/mame/master/hash/msx1_cart.xml
- https://github.com/openMSX/openMSX/tree/master/share/softwaredb
- https://generation-msx.nl/software/konami/kings-valley/release/406
- https://generation-msx.nl/software/konami/kings-valley-with-edit-mode/release/3088
- https://github.com/GuillianSeed/Kings-Valley (annotated disassembly describes VERSION2; reference only, inspect provenance/license before reuse).

## Profile promotion criteria
Identify exact input hash and size; establish authentic edition/provenance; extract complete inventory; validate graphics/audio and behavior against reference execution; publish evidence and limitations. Unsupported or incomplete extraction must not overwrite a validated generation.

## Expanded disk supplied locally

The owner supplied Konami Game Collection Vol. 1 Disk 2 of 2, a 720 KiB FAT12 image. SHA-1: 906f91a8e86dfaf2d2321c27b5b5565b4a67c090. KING.USR, GAME.USR and EDIT.USR were identified. See [ROM_GUIDE.md](ROM_GUIDE.md) for exact filenames, hash evidence, edition differences and current unsupported disk-runtime status.
