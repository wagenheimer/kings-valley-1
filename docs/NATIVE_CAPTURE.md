# Native cartridge capture: first evidence

## Reproduce

```sh
git submodule update --init --recursive
dotnet build KingsValley1.slnx
dotnet test KingsValley1.slnx
dotnet run --project tools/KingsValley1.Probe -- /path/to/inventoried.rom artifacts/new-capture
```

The probe accepts only the four locally inventoried 16 KiB hashes. Output must not already exist. It records VRAM, eight VDP registers, native RGB previews and a JSON report. It writes no save data or source ROM changes. RGB files are 256 by 192, RGB24 row-major; screens are not shipped as PNG backgrounds. The probe is research tooling, not a supported extraction profile or game launcher.

## Observed result

The dda0d1bf4da8b159d08add8b7f4dc75da3e6e242 image reached the King's Valley title and Pyramid 01. The title and first gameplay screen were visually reviewed at native resolution using local BMP inspection previews. Terrain, ladders, gems and actor pixels were decoded from the captured native tables.

The initial SPACE pulse occurred before the title accepted it and reached the automatic Pyramid 05 demonstration. The retained recipe pulses SPACE on probe frames 420 through 479 and captures through frame 900. These are experimental input/budget parameters, not measured hardware frame timing. At the inspected final frame the screen identified PYRAMID-01.

All four inventoried 16 KiB images completed the recipe and produced 16 snapshots each without emulator warnings. Only the dda0 image was visually inspected for title/gameplay in this milestone. Compare other images independently before claiming equivalent content or behavior. Raw hashes and captures remain ignored under artifacts.

## Limits and next work

No independent openMSX/hardware comparison has been completed. MiniMsx uses BIOS traps and instruction budgets; captures do not prove accurate timing, complete stage extraction, sprite fidelity or playable remake behavior. Dynamic sprites and items must remain distinct from room backgrounds.

Next: establish reference execution for Pyramid 01; identify native stage tables and dynamic-object records; export structural room data and source graphics with a manifest; validate each candidate hash and record revision differences. Disk/Plus and NOP enhanced images require separate pipelines.
