# Infrastructure audit: initial milestone

Source reviewed: King's Valley II commit c94240b2c9dc2eb7ad79dec674c9e71a9e8906c7.
The owner explicitly requested basing this remake on that project.

No implementation source, fonts, assets, ROMs or patches were imported in this milestone. Catalog metadata comes from MAME (CC0 metadata source); exact sources are in ROM_CATALOG.md. New inspection code is independent.

Candidates for the extraction milestone:
- Wagenheimer.MsxGraphics: TMS9918 SCREEN 2 and sprite codecs, packed data formats and extraction reports.
- MsxAudio: emulation/audio facilities where the first game's boot and sound routines are verified.
- MonoGameHelper: window/input infrastructure after the desktop host exists.

These are not yet integrated. Existing KingsValley.Core and Engine mix sequel-specific stage data, ROM addresses, rendering, editor types and embedded FRS patches. Do not reference those projects wholesale. Preserve notices and verify ownership/dependencies before selecting files. The first game's annotated disassembly is research evidence, not imported implementation.

User data will use KingsValley1, never KingsValley or King's Valley II extraction roots. This tool only reads the requested file and writes a report to stdout; it creates no user data and performs no extraction.
