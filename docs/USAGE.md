# Usage and internals

This document describes **everything the application uses** — runtime, inputs, cache, audio — and the
**complete process**, from a cartridge image to the viewer and the player lab. It also records how the
screenshots and GIFs in the README were captured.

## 1. What the application is

A desktop C# application with three responsibilities:

1. **Identify** a supported cartridge or disk image by size and hash.
2. **Extract** the title, rooms, sprite patterns, font and native audio into a private cache.
3. **Present** the result: a room viewer and an experimental gameplay lab.

It never modifies the input file and never downloads game content.

## 2. Runtime and dependencies

| Piece | Version | Role |
| --- | --- | --- |
| .NET | 10 (`net10.0`) | Runtime and SDK |
| MonoGame DesktopGL | 3.8.4.1 | Window, graphics, input, audio host |
| `lib/MsxAudio` (git submodule) | pinned by the parent commit | PSG AY-3-8910 and SCC emulation, VGM playback, and the MiniMsx comparison core |
| Windows | 10 or later | Interactive cartridge picker uses native Windows dialogs |
| Linux / macOS | any .NET 10 capable desktop | Non-interactive selection via `--rom` |

No MSX emulator, BIOS file or MSX hardware is required. MiniMsx is only used internally as a comparison
reference for the measured routines.

Clone with submodules, otherwise the audio project is missing:

```bash
git clone --recursive https://github.com/wagenheimer/kings-valley-1.git
```

## 3. Inputs

| Edition | Image | Size | Notes |
| --- | --- | --- | --- |
| Original cartridge (Konami RC727, 1985) | raw `.rom` | 16 KiB (16,384 bytes) | 15 pyramids, no level editor |
| Expanded disk (Konami Game Collection Vol. 1, 1988) | `.dsk` | 737,280 bytes | 60 levels, 95 rooms, native editor |

The application computes SHA-1 and SHA-256 and accepts an image only when size and hash match one of the
catalog identities. Exact hashes, accepted revisions and the difference between the two campaigns are in
[ROM_GUIDE.md](ROM_GUIDE.md) and [ROM_CATALOG.md](ROM_CATALOG.md).

ZIP archives are accepted only when they contain exactly one supported image. The inspection CLI accepts
raw files only.

## 4. The process, step by step

### 4.1 Identify

The image is read into memory and hashed. Unknown or truncated images are rejected before anything is
extracted. `--setup-only` stops here after a successful preparation, which makes it safe for automation.

### 4.2 Extract

The extractor walks the cartridge or disk structures and produces:

- **Presentation** — title graphics, font and static screens.
- **Rooms** — terrain, stairs and separate gem, pickaxe, knife and rotating-door layers, plus the native
  room register snapshots used for comparison.
- **Audio** — `native.msxaudio`, a package of VGM register writes captured from the cartridge's own sound
  driver.
- **Manifests** — `content-manifest.json`, and for the expanded disk `expanded-profile.json` and
  `expanded-stage-inventory.json`.

### 4.3 Validate

A generation is only published when the expected inventory is complete and readable. A failed or
cancelled extraction leaves the previous generation untouched. Generations are immutable and identified
by a hash, so a rebuild never overwrites a working one.

### 4.4 Cache layout

Default root: `%LOCALAPPDATA%/KingsValley1` on Windows, overridable with `--cache-root`.

```text
KingsValley1/
├── Cartridges/
│   └── <sha1>.dsk | <sha1>.rom        private copy of the input
├── Graphics/
│   └── <sha1>/
│       ├── current.json               { SourceSha1, Generation }
│       ├── generations/<id>/          immutable, validated
│       │   ├── Presentation/
│       │   ├── Rooms/
│       │   ├── Audio/native.msxaudio
│       │   ├── content-manifest.json
│       │   └── expanded-profile.json (disk only)
│       └── staging/                   work in progress
├── SaveStates/<sha1>/slot-N.bmp|json
├── last-rom.json
├── preferences.json
└── .prepare.lock
```

Nothing in this tree is committed: the repository ships no ROM, no extracted graphics, no room dumps and
no audio.

### 4.5 Run

```bash
# First run: identify, extract, validate and open the viewer/lab
dotnet run --project src/KingsValley1.Desktop

# Non-interactive (all platforms)
dotnet run --project src/KingsValley1.Desktop -- --rom /path/to/image.dsk

# Prepare content and exit (no window)
dotnet run --project src/KingsValley1.Desktop -- --setup-only --rom /path/to/image.dsk

# Pick another image on the next launch
dotnet run --project src/KingsValley1.Desktop -- --select-rom

# Show the startup menu explicitly
dotnet run --project src/KingsValley1.Desktop -- --rom /path/to/image.dsk --menu
```

## 5. Command-line reference

| Option | Meaning |
| --- | --- |
| `--help` | Prints the accepted options and exits |
| `--rom <path>` | Image to use; `.rom`, `.dsk` or a ZIP with exactly one supported image |
| `--cache-root <dir>` | Isolated cache root (useful for tests and CI) |
| `--select-rom` | Forces the cartridge picker on the next launch |
| `--setup-only` | Prepares and validates content, then exits |
| `--menu` | Opens the startup menu instead of jumping into the game |

Research mode (used by the measured comparisons):

```bash
# Viewer over a verified room capture directory
KingsValley1 <image> <rooms-directory>

# Player lab / smoke scenarios
KingsValley1 <image> <rooms-directory> --player-lab
KingsValley1 <image> <rooms-directory> --motion-smoke <new-evidence-directory>
# also: --stair-smoke --gem-smoke --knife-smoke --pickaxe-smoke --dig-smoke
#       --throw-smoke --combat-smoke --death-smoke --fall-smoke --exit-smoke --trap-smoke
```

The capture directory must contain a successful `room-audit.json` whose source identity and hashes match.

## 6. Controls

| Context | Keys |
| --- | --- |
| Viewer | Left/Right change room, Page Up/Down change pyramid, **G** hides the next item, **R** restores items, **A** toggles the first-room actor snapshot, **F1** opens the edition guide, **Escape** closes the guide or exits |
| Player lab (**P** in the viewer) | Left/Right walk, Up/Down take stairs, **Space** jumps or uses the held tool, **F2** gives up the life (as the original), **R** restarts |
| In game | Arrows/joystick move (a diagonal keeps walking and takes the stair when it reaches it), **Space** jumps or uses the held tool, **F2** gives up the life (as the original), **F1** illustrated help (game pages first, then the app and ROM page), **Escape** pause menu |
| Pause menu (**Escape**) | Three save-state slots with thumbnails on top; **GAME** column (continue, restart pyramid, new game, options, help) apart from the **ROM / APP** column (switch edition, change ROM/disk, level editor, quit). **OPTIONS** holds music, sound effects, audio profile, display and **DEV SHORTCUTS** (off by default: when on, **P** room viewer, **Page Up/Down** skip pyramid and **R** new game work during play) |

## 7. Audio

Music and implemented effects play through `native.msxaudio`, rendered by the shared
[MsxAudio](https://github.com/wagenheimer/MsxAudio) engine with a **32 ms** stream queue. The package holds
register writes, not recordings: it loops sample-accurately and can be re-mixed per channel. See
[NATIVE_AUDIO.md](NATIVE_AUDIO.md).

## 8. Save states and preferences

Save states live under `SaveStates/<sha1>/` as a BMP thumbnail plus a JSON payload. Preferences
(`preferences.json`) store window mode, audio settings and the last edition. They are user data and are
never committed.

## 9. How the screenshots and GIFs were captured

The images in `docs/media/` are captures of this application running against images supplied locally.
No game data is stored in the repository beyond the documentation captures themselves.

The method, for reproducibility:

1. Build the desktop project in Release.
2. Launch it with `--rom` pointing at a locally supplied image (the private cache copy works).
3. Find the SDL window with `EnumWindows`, matching the title prefix `King's Valley I` (the process also
   owns a console window, which must not be captured).
4. Capture the client area with `PrintWindow(..., PW_RENDERFULLCONTENT)` into a `Bitmap` and save PNG.
5. For GIFs, capture a sequence of frames and encode with ffmpeg:

```bash
ffmpeg -framerate 12 -start_number 0 -i frame-%03d.png \
  -vf "fps=12,scale=512:-1:flags=neighbor,split[s0][s1];[s0]palettegen=max_colors=128:stats_mode=diff[p];[s1][p]paletteuse=dither=bayer:bayer_scale=3" \
  -loop 0 gameplay.gif
```

The palette step keeps pixel art crisp and the file small (the gameplay GIF is under 100 KB).

**Scripted captures (current method).** The menu, help and level editor screenshots are produced by the
game itself. `KV1_DEMO=<script.json>` replaces the keyboard, mouse and gamepad with a timeline of steps (wait, key,
hold, move, click, drag, mark), `KV1_CAPTURE_DIR=<folder>` writes every drawn frame as PNG,
`KV1_DEMO_MARKERS=<file.json>` records the frame of each `mark` step, `KV1_WINDOW=1440x900` fixes the window size
and `KV1_USER_DATA=<folder>` keeps the editor's levels out of your own folder. Editor targets such as
`button:GEM`, `tile:12`, `row:2` and `cell:10,20` are resolved by the editor, so a script survives layout changes.
The step list is documented in `src/KingsValley1.Desktop/DemoInput.cs`. The PNGs are cropped and reduced to a
64-colour palette before they are committed.

The older captures below predate the scripted input.

**Synthetic keyboard input is not used** for these captures: the SDL window ignores injected
`keybd_event`/`PostMessage` sequences, so a scripted walk cannot be driven from outside. The animated
sequences therefore come from two sources that animate on their own:

- the live room, where mummies and mechanisms move while the player stands still;
- the built-in motion audit (`--motion-smoke`), which runs a scripted scenario and records its own
  evidence directory.

## 10. Troubleshooting

| Symptom | Cause | Fix |
| --- | --- | --- |
| `Unknown or incomplete option` | The path contains spaces and was not quoted | Quote the path passed to `--rom` |
| `Unable to prepare cartridge content` | Image rejected by size/hash or incomplete | Check the identity with the inspection CLI |
| Missing audio project on build | Submodule not initialized | `git submodule update --init --recursive` |
| Black or empty window | The image is valid but the generation is still staging | Delete the staging folder and run `--setup-only` again |
