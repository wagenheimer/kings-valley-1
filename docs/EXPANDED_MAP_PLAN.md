# Expanded map transition implementation

Implement the disk-specific inter-stage map as the next measured milestone. Keep the cartridge map independent and retain the existing binary runtime pipeline.

1. Read the disk map tables and observe regular, region-boundary and final transitions in the original routines. Record source/destination VRAM, SAT, counters and music gate independently.
2. Extract four native map pages, matching registers and an audit with hashes. Audit every existing exit link against managed marker/timing/background selection. Never distribute extracted data.
3. Reuse the managed transition controller with campaign-length-aware final routing and a separate background-switch boundary. Keep the one-call SAT upload delay.
4. Load only this disk's map pages in the session. Preserve score, reserves, completed stages and entry links. Hide gameplay actors during map travel.
5. Require the map assets in expanded graphics revision 3; repair older immutable generations automatically.
6. Run unit tests, full solution build, native differential comparisons, first-run repair and actual MonoGame captures. Keep native ending artwork and editor UI listed as pending.
