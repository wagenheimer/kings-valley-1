# Native falling effect and playback latency

Profile 2 adds original sound ID 1 as the seventeenth audible package entry. The native player generates this effect using RAM at E03B..E03E. Extraction clears the initialization flag exactly as setProtaCae does, requests ID 1, and executes the original driver. No pitch curve is authored in the remake.

The complete driver-state observer covers E010..E03E. It measures a one-call introduction followed by an 8192-call cycle (136.533333 seconds at 60 Hz). Repeated cycles must produce identical PSG register events. The extracted VGM and effect metadata preserve that loop. A native command-2 check must stop channel 3 before the extraction is accepted. All four supported cartridges were exercised in the private audio-fall probe.

The effect is prepared before gameplay, like the other effects. Its full-cycle mono PCM cache costs approximately 26 MB at 48 kHz and adds several seconds to initial audio preparation; it is not generated on first contact with a ledge. This preparation cost is separate from in-game latency.

Walking off a platform requests ID 1 once. Continuing an existing fall does not restart it. Native jump landing does not invent a falling-start request. Landing emits command 2, which is silent and stops the current effect. Death, a new music state, or another effect replaces the falling voice. The audio library remains the same shared MSX implementation used by King's Valley II.

## Latency correction

The earlier MsxAudioHost default queued three 1024-frame buffers at 48 kHz: 64 ms of application audio. KV1 now composes the same library's MsxAudioEngine and MsxAudioPlayer directly with three 512-frame buffers: 32 ms. Keeping three buffers provides headroom when the 60 Hz game loop services the stream. All effects are preloaded before the player attempt, avoiding a first-use rendering stall.

Runtime diagnostics record maximum audio update and event-dispatch CPU times alongside the configured queue duration. Those values do not measure speaker, driver, Bluetooth or operating-system latency. A perceived-latency fix still requires listening on the user's output device.

## Recorded verification (2026-11-29)

A full solution build passed with zero warnings and all 113 unit tests passed. Native score/extra-life comparisons passed 8000 cases across four cartridges. The complete profile-2 first-run generation extracted successfully, with 8 music entries and 9 effects.

Two actual Release MonoGame runs verified fall/landing and gem events with a 32 ms configured queue. In the fall run, maximum dispatch times were 0.451 ms for falling, 0.029 ms for mummy appearance and 0.064 ms for a gem. In the gem run, gem dispatch measured 0.031 ms and mummy appearance 0.870 ms. Maximum stream-update CPU times in those runs were 8.71 and 9.76 ms; these maxima include scheduling variation and are separate from output latency. Initial stage-music setup measured about 3.2 to 3.4 ms.

Private evidence: `artifacts/audio-low-latency-fall/` and `artifacts/audio-low-latency-gem/`. The published application remains free of cartridge-derived media. Listening on the user's device remains necessary to assess perceived lag.
