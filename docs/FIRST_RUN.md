# First-run cartridge content

The distribution contains no original cartridge, extracted artwork, room data or audio. On first launch, select your own supported original 16 KiB King's Valley cartridge ROM, or a ZIP containing exactly one supported cartridge. Expanded disk versions and unrecognized cartridges are not supported. The recognized profiles are `local-dda0`, `local-bbbb`, `local-43dc` and `local-a438`; recognition uses exact content hashes rather than filenames.

The original selected file is never changed. A private copy is stored under `%LOCALAPPDATA%/KingsValley1/Cartridges/<sha1>.rom`. Each cartridge has independent content under `Graphics/<sha1>/generations/`. Extraction runs automatically into a unique staging directory and the content validator runs before publication and before every reuse. A missing or damaged cache is rebuilt from the private cartridge copy.

Only a fully validated generation replaces `current.json`. Publication uses an atomic file replacement; a failed extraction leaves the previous pointer intact and retains its staging directory for diagnosis. Generations are immutable. `last-rom.json` selects the last successfully prepared cartridge, and its stored bytes are hash checked and identified again on launch. Pointer values are restricted to hashes and generated identifiers and cannot select arbitrary filesystem paths.

These directories are user data, never release content or source-control input. No legacy King's Valley II paths are read or modified. Cache validation proves artifact integrity according to the extraction validator; it does not substitute for visual or hardware comparison with the original cartridge.


## Extraction report

Every fresh extraction attempt, successful or failed, writes an offline report to `Reports/<sha1>/index.html` with `report.json` and WAV previews under `media/`. `ExtractionReportBuilder` in `KingsValley1.Bootstrap` collects the evidence: SCREEN 2 previews of `Presentation` and room VRAM snapshots, the first room's native SAT and sprite pattern table, the native audio package (only when its identity matches the cartridge SHA-1), the room audit, the content-manifest validation and a file inventory with SHA-256. Presentation comes from `Wagenheimer.MsxGraphics.Reports`, shared with King's Valley II. Reusing a validated generation writes no new report. A report error is logged and never changes the extraction outcome. After a successful run the desktop app opens the report; after a failure the startup menu offers it.

## Launch options

Launch without arguments on Windows to select the cartridge using the native file dialog. Cancel exits without preparing content. An invalid selection displays an English error and lets you select another file. Once preparation succeeds, future launches load the last successfully prepared cartridge automatically.

- `--rom <file>` selects a raw cartridge or ZIP explicitly; errors return exit code 2.
- `--select-rom` opens the picker even when a previous cartridge is available.
- `--cache-root <directory>` uses an isolated private cache.
- `--setup-only` prepares and validates content, then exits without opening the game.
- `--no-report` writes the extraction report without opening it in the browser.
- `--help` prints the available launch modes.

The native picker currently targets Windows. Other desktop platforms can use `--rom`. Preparation logs progress to the console. The generation contains binary title VRAM/registers, all cartridge rooms and native sprite patterns, and a validated native audio package. The current game starts the experimental player lab directly; title/start presentation remains unfinished. Music and implemented gameplay effects now play through the shared MSX audio host.

## Recorded verification (2026-11-28)

A Release desktop publish completed. Its filesystem inventory passed `tools/audit-distribution.ps1`: application binaries, runtime libraries and runtime metadata only. A separate fixture containing a `.rom` file was rejected. This audits published files, not arbitrary embedded data in third-party binaries.

All four supported cartridges completed fresh automatic extraction, validated reuse without changing the generation, and repair after deliberate title-VRAM corruption: 12 successful CLI setup executions. Each prepared 22 rooms and 16 supported native sounds. Evidence is private under `artifacts/first-run-release-evidence/`; no extracted content is versioned. The Windows picker compiled but was not exercised interactively in this check.

The solution build passed with zero warnings and 106 unit tests passed. A MonoGame gem diagnostic using the newly generated rooms completed, collected a gem and saved four GPU captures. A capture was visually reviewed at native integer scaling. Native room animation additionally passed 1,024 whole-VRAM/pixel comparisons; this is not independent hardware validation.

To audit a publish directory:

```powershell
powershell -NoProfile -File tools/audit-distribution.ps1 -Directory artifacts/release-first-run
```

## Setup robustness on other PCs

The extraction report opens through `explorer.exe` / `open` / `xdg-open` in a separate process (`ShellLauncher`), never through in-process `ShellExecute`: on the game's non-STA main thread that loaded the PC's Explorer shell extensions and could close the game natively. The cartridge dialog runs on its own STA thread, owned by the game window, while the game keeps drawing; `.bin` files are listed too. A failing setup action is logged and shown on the setup screen instead of closing the game, and every menu action is logged. The log `kingsvalley1.log` is written next to the executable, or to `%LOCALAPPDATA%\KingsValley1` when that folder is read-only, and records unhandled background exceptions, the OS, .NET version and culture. The starting window takes at most 80% of the screen, at the largest whole multiple of the 256 x 212 frame that fits (`WindowSizing`).

Provenance: these fixes port King's Valley II commit `aca4d9a` (v1.2.1, `KingsValley2-OpenSource`), by the same author under the same MIT license. `ShellLauncher` and `WindowSizing` follow that project's implementation; the rest is adapted to this codebase.
