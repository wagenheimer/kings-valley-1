# King's Valley I: proposed design and roadmap

## Goal
Reconstruct every verified official King's Valley I content variant, with cartridge-specific behavior and presentation. Track known dump variants separately from distinct editions. Coverage is an evolving, evidence-based catalog, not an unsupported promise of exhaustive compatibility.

## Approach alternatives
1. Recommended: independent game domain with selectively reused infrastructure. Preserves the first game's behavior and keeps the sequel stable.
2. Full sequel fork: quick initial boot, but inherits sequel assumptions and extraction coupling.
3. Shared universal engine immediately: attractive reuse, but speculative abstractions delay fidelity work.

## Architecture proposal
- KingsValley1.Core: measured simulation, stage/session model and edition-specific rules; no graphics-device dependency.
- KingsValley1.Extraction: hash recognition, immutable extraction generations and manifests. Unknown input remains unsupported.
- KingsValley1.Desktop: native presentation, menus, input and save interfaces.
- KingsValley1.Editor: game-specific document schema and test-return integration; compatibility with original disk editor formats requires separate evidence.
- Tests: simulation scenarios, extraction inventory and opt-in user-ROM comparisons.

Reuse candidates: window/input helpers, SCREEN 2 decoding, diagnostic captures, reports, editor interaction patterns and save UX. Audit licensing and coupling first. Do not copy sequel physics, tick rates, addresses, stages or enemy rules without measurement. Native resolution and timing must be measured for each edition.

## Research milestones and acceptance
1. Inventory: reconcile current MAME, openMSX metadata, release scans and user-supplied images. Record SHA-1/SHA-256, source, edition relationship and uncertainty. No ROM downloads in research tooling.
2. Baseline cartridge: measure movement, jumping, digging, weapon use, enemies, deaths, timer and transitions. Establish repeatable emulator input/capture comparisons before porting rules.
3. Vertical slice: one complete original room/stage, native art/audio from the user's cartridge, restart and exit. Compare identical inputs and native-pixel captures against reference execution.
4. Cartridge coverage: extract full verified stage inventory and validate every supported hash independently. Each profile records tested platform, graphics, audio, behavior and known differences.
5. Disk/Plus branch: inspect Konami Game Collection edition, loader, stages, editor and any relevant media variants. Disk images require a disk pipeline; renaming them to ROM is not support.
6. Modern editor and polish: undo/redo, test-return, portable documents, isolated saves, controller support and accessible settings. Keep modern assistance visibly separate from authentic behavior.
7. Release: complete compatibility matrix, credits, dependency notices and reproducible clean-machine extraction/build checks.

## Repository rules
All project-authored text is English. Never commit ROMs, ROM-derived content or personal save data. Every support claim requires evidence. Use an independent user-data namespace. Do not modify King's Valley II while developing this project. Design approval precedes implementation.

## First implementation decision
Approve independent infrastructure reuse and the baseline cartridge before writing game code. Baseline hash selection is based on the user's available verified cartridge, not filename ranking.
