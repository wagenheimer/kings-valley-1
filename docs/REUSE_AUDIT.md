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

## Integrated for the native capture probe

- MsxAudio is a Git submodule pinned to e9711a81bc669e9f3f96f017992ecba6ba9e69a8, MIT, upstream https://github.com/wagenheimer/MsxAudio.git. Original LICENSE remains in the submodule. Z80dotNet 1.1.0 is its transitive CPU dependency. No MonoGame/audio-device dependency is needed for these captures.
- MsxGraphics is a Git submodule at `lib/MsxGraphics`, pinned to `v1.0.0`, MIT, upstream https://github.com/wagenheimer/MsxGraphics.git. It replaces the earlier selective copy of `Tms9918.cs` from the King's Valley II base, so both games share one SCREEN 2 and sprite decoder (attributed in-source to an openMSX reference revision, independently implemented). The expanded disk now reads its FAT12 filesystem and BLOAD programs through the same library; the result was compared byte for byte with the previous reader on the owner's disk (8 files, 60 stages, identical program image).
- Research disassembly remains ignored under artifacts/research. No assembly, cartridge bytes, stage assets or FRS patches are versioned.
- No sibling source or submodule working tree was modified.

## Desktop host dependencies

The room viewer adds MonoGame.Framework.DesktopGL 3.8.4.1 as a pinned NuGet dependency, preserving upstream package notices. It references the existing extraction library, not the sequel engine, ROM patches, fonts or Gum assets. The edition guide is assembled from the user's extracted native font patterns. No font asset or cartridge content is bundled.

## Shared audio playback host

The desktop game references `Wagenheimer.MsxAudio.MonoGame` from the existing MIT MsxAudio submodule at the pinned revision above. This is the same host abstraction used by King's Valley II: the new KV1 `GameAudio` adapter contains only event policy and cartridge-identity checks. No sequel source or content is copied. The submodule working tree is unchanged.

The upstream bridge declares MonoGame `3.8.*`. Root `Directory.Build.targets` pins that reference to `3.8.4.1`, matching the desktop host, without editing the submodule. This is necessary because compiling the bridge against a newer assembly produces a runtime assembly-version load failure even when the final application resolves the older NuGet package.

The latency correction composes the shared public `MsxAudioEngine` and `MsxAudioPlayer` APIs directly so KV1 can use 512-frame audio buffers. It does not fork or modify the shared library. The native dynamic falling extractor calls the cartridge driver and captures its measured cycle, without copying the cartridge's algorithm or sound bytes into source.

## Expanded disk pipeline

The FAT12 reader, disk stage decoder, table adapters and expanded rotating-door logic were authored in this repository from observations of the owner-supplied disk. They do not copy sibling source or content. Graphics/audio extraction continues to use the already pinned MIT MsxAudio/MiniMsx dependency. A locally installed Python Z80 disassembler was used only for private research listings; it is not a runtime dependency and no generated listings or source bytes are shipped. All native binary resources remain ignored private extraction outputs.
