# Native exit progression implementation

Implement the ROM exit state machine after all gems are collected: reveal the closed door, require a jumping lever contact, play the measured three-frame opening, detect stair contact and follow the cartridge destination link. Preserve score, reserves and the extra-life counter across destination changes. Keep cleared-pyramid state per run.

Source evidence: native chkAllGemas, chkOpenExit, openCloseExit, chkSalePiram, drawPuerta, getAnimExit and escalerasEntrada. Door art is read from each cartridge's indexed map-tile tables; no artwork is authored or bundled. Opening advances on the native timer's 32-call boundary and uses the native contact rectangles. Closed-door dimensions are five by three map cells, anchored at X-16,Y-8.

First write pure-state tests, then compare native map/status/timer changes for all four cartridge profiles. Integrate the verified state into RoomViewerSession, test real gem collection and lever/door interaction, and build/test the full solution. Actual GPU/runtime evidence is separate from MiniMsx comparisons. Never overwrite earlier evidence or alter sibling repositories.
