# First milestone: cartridge inspection

Owner approved starting the independent remake on 2026-11-27. This milestone implements research tooling, not gameplay.

- Create a .NET 10 solution with an extraction library, CLI and unit tests.
- Add failing tests for exact hash/size recognition, unknown input, truncated input and read-only inspection.
- Implement immutable catalog profiles and byte-based SHA-1/SHA-256 inspection. Catalog recognition must not imply validated extraction.
- Provide an inspect command producing an English JSON report; nonzero exit distinguishes unknown images and input errors. Never write the source file.
- Document attribution, separate user-data namespace and next extraction gate.
- Build, test and exercise CLI success/error paths using synthetic data outside version control.

Next milestone: locate a user-supplied supported cartridge, measure boot/VRAM state and validate the first genuine screen/stage extraction. Existing SCREEN 2 codecs are candidates for audited reuse; sequel-specific addresses and rules are excluded.

## Verification completed

- dotnet build KingsValley1.slnx: succeeded, zero warnings/errors.
- dotnet test KingsValley1.slnx --no-build: six tests passed.
- CLI smoke check: synthetic unknown image returns 1; source SHA-256 unchanged; usage and missing-file errors return 2.
- No real King's Valley I cartridge was available in the inspected repository. Hash catalog matching is tested directly; no end-to-end recognized real-ROM or extraction validation is claimed.

## Second milestone: structural stage extraction

- [x] Locate measured pointer/setup addresses independently for each inventoried hash.
- [x] Write decoder tests using synthetic data and observe the missing-implementation failure.
- [x] Export pure terrain and separate native object records with strict input bounds.
- [x] Add per-file/source hashes and refuse to overwrite an existing output directory.
- [x] Compare all 15 terrains across four profiles with native setup writes inside MiniMsx.
- [x] Preserve revision-specific stage content differences.
- [ ] Validate independently with openMSX or hardware before calling extraction complete.
