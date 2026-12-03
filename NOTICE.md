# Notices and scope

## What this repository does and does not contain

The **MIT license** in [LICENSE](LICENSE) covers the original source code, documentation and tooling in
this repository.

It does **not** cover Konami's game. **King's Valley** and its original content — code, artwork, rooms,
music, sound effects and the cartridge or disk images themselves — belong to **Konami**. Nothing of that
is distributed here. The repository ships no ROM, no disk image, no extracted graphics, no room dumps and
no recorded audio; extraction runs locally from an image the user supplies.

This is an independent preservation and research project. It is **not** an official Konami release and is
not affiliated with or endorsed by Konami. "King's Valley", "Konami" and related marks belong to their
owners and are used only to describe what this project studies.

Use the software only with material you are legally allowed to use.

## Third-party components

| Component | Role | License |
| --- | --- | --- |
| [MonoGame](https://github.com/MonoGame/MonoGame) | Graphics, audio and platform host | Microsoft Public License (MS-PL) |
| [.NET](https://github.com/dotnet/runtime) | Runtime and SDK | MIT |
| [Wagenheimer.MsxAudio](https://github.com/wagenheimer/MsxAudio) (submodule) | PSG/SCC emulation, VGM playback and the MiniMsx comparison core | MIT |

The submodule lives in `lib/MsxAudio` and keeps its own license and notices. Its extracted audio packages
are generated locally from the user's own cartridge and are not part of this repository.

## Cartridge and disk images

The supported images are identified by exact size and hash. Catalog identities describe what the
extraction pipeline understands; they do not grant any right to distribute the image. The original input
file is never modified, and prepared content stays in a private local cache
(`%LOCALAPPDATA%/KingsValley1` by default).

## Documentation captures

The images in `docs/media/` and on the project page are screenshots of this application running against
images supplied locally by the maintainer. They are included for documentation only. The game, its
artwork and its music remain the property of Konami, and the captures do not grant any right to
redistribute the cartridge or disk images.
