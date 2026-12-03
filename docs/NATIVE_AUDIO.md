# Native cartridge audio

The bootstrap extracts PSG register timelines from the user's verified cartridge into a private `.msxaudio` cache. No ROM bytes, extracted music, effects, or recordings are shipped with the application. The implementation uses the pinned MIT-licensed `Wagenheimer.MsxAudio` submodule without copying or modifying its source.

`NativeAudioExtractor.Extract(rom, outputFile, log)` selects by exact SHA-1. Supported images are `dda0d1bf4da8b159d08add8b7f4dc75da3e6e242`, `bbbb29b2b4e627e874107faed8445843380b0414`, `43dc3911b9a336bb7b17bdbe6e48464e01f2c425`, and `a4383f789482a9e868a9f136aa722129673c2a81`. The earlier `bbbb...` image calls SetMusic at `7A9E` and the player at `7B37`; the other profiles use `7AA9` and `7B36`. Each sound starts in a fresh isolated Z80 machine and advances the native player at 60 Hz, capturing PSG only.

| Native command | Original ID | Event |
| --- | --- | --- |
| 03 | 3 | Rotating door |
| 04 | 4 | Pick up item |
| 45 | 5 | Pickaxe |
| 06 | 6 | Throw knife |
| 87 | 7 | Mummy appears |
| 08 | 8 | Mummy hit |
| 09 | 9 | Collect gem |
| 8A | 10 | Extra life |
| 8B | 11 | In-game music |
| 8D | 13 | Exit opens/closes |
| 8F | 15 | Pyramid bonus bell |
| 91 | 17 | Map/scroll fanfare |
| 94 | 20 | Stage clear |
| 97 | 23 | Start game |
| 9A | 26 | Game over |
| 1D | 29 | Player death |

Commands are hexadecimal; IDs are decimal. Flags are preserved from actual disassembly call sites, rather than applying a global music mask. Reference evidence includes `PlayIntroMusic`, `protaAterriza`, `lanzaCuchillo`, `picaLateral4`, `abreSalida`, `momiaMataProta`, `trampaMataProta`, and the in-game/map initialization paths. The local research disassembly is evidence, not distributed source or content.

A full package requires all 16 listed sounds to produce audible rendered PSG output and either terminate in the native driver or reach a measured state cycle. The observer records the complete 43-byte channel/mixer state at `E010..E03A`, with activity bytes `E012`, `E020`, and `E02E`. A loop requires three exact repeats at equal intervals; in-game ID 11 must have such a loop. Start game 23 and death 29 remain one-shots. The adjacent `.diagnostics.json` records peaks, duration, termination, native commands, cartridge identity and profile revision. Publication occurs only after validation; failed extraction does not replace the existing audio package.

Earlier profile 1 did not support ID 1 (fall). Profile 2 now captures its native RAM-generated stream; see [falling audio](NATIVE_FALL_AUDIO.md). ID 2 (landing) points to a native silent/dummy stream; no replacement sound is synthesized. A complete flag means the documented 16-sound extraction contract, the original profile 1 inventory. Profile 2 additionally requires the verified falling loop. Isolated recordings do not emulate native channel arbitration when multiple game events overlap.

Local verification on all four cartridge profiles rendered all 16 outputs with nonzero peaks, terminated 15 one-shots, and measured the in-game cycle. This verifies deterministic extraction and software PSG output; it does not establish physical MSX analog output or a listening comparison.

## Desktop playback

`GameAudio` maps the managed KV1 events to the MIT shared `MsxAudioEngine` and `MsxAudioPlayer` used by King's Valley II's `MsxAudioHost`. Direct composition lets KV1 select smaller buffers without modifying the submodule. The host streams emulated PSG music and mixes cached effects through MonoGame. Packages are loaded from the selected cartridge's validated private generation, and their cartridge identity is checked again before playback. No audio files are included with the game.

Implemented event routing:

| Event | Original ID |
| --- | --- |
| Start/retry a player attempt | 11, looped |
| Accept a knife or pickaxe pickup | 4 |
| Gem contact, before next-update removal | 9 |
| Each native pickaxe strike, plus the initial lateral strike | 5 |
| Release a knife, including obstructed release | 6 |
| Mummy changes from hidden to appearing | 7 |
| Knife hits a mummy | 8 |
| Player dies | 29, once |
| Final death reaches Game Over | 26, once |
| Leave player lab | Stop music and effects |

Major music transitions stop existing effect voices; retries restart the stage track. Sound policy uses native IDs, rather than treating flagged driver request bytes as package IDs. The streaming host now uses three 512-frame buffers at 48 kHz, with 32 ms of queued application audio instead of the previous 64 ms. Device and operating-system latency are additional. Overlapping effects are mixed samples, not native PSG channel stealing.

`KINGSVALLEY1_AUDIO_PROFILE` selects a shared-library profile (`original` by default; also `stereo` and `remaster`). Player-lab startup currently bypasses the native title/start sequence, so extracted start music is not played at an invented point. Exit, campaign, extra-life and map sounds wait for their associated mechanics. Falling now uses original ID 1; landing uses native silent command 2 to stop the effect.

Research launches automatically use `../Audio/native.msxaudio` when it accompanies the supplied Rooms directory. Older standalone captures without an audio package retain their silent research behavior. Runtime diagnostics write `audio-runtime.json` beside GPU/logic evidence, counting sound dispatches and stream update calls. These are software execution checks, not a microphone recording or a physical MSX listening comparison.

### Playback verification (2026-11-28)

The solution build passed and all 108 unit tests passed, including native pickup sound timing and single-dispatch behavior. Five actual MonoGame diagnostic runs opened the shared audio host and completed successfully: gem, throw, dig, combat and death. Recorded dispatches included one gem sound, one tool pickup and knife release, one digging start, one mummy impact, five death cues, one Game Over cue and six stage-track starts in the full death/retry scenario. Evidence: private `artifacts/audio-runtime-integration-v2/`.

These diagnostics verify event routing and successful live-host execution. They do not record sound-card output or establish an independent listening comparison. The Release publish also passed the distribution filesystem audit; it contains no cartridge-derived audio or artwork files.

## Pickaxe strike correction

Digging previously dispatched sound 5 only when the action began. The cartridge requests a short effect at each strike: floor digging requests six strikes at calls 20, 32, 44, 56, 68 and 80; lateral digging also requests an initial strike. The managed action now forwards these native events without stretching the authentic sound. Four cartridge audits passed 832 scenarios and 24,768 updates with matching request timing. An actual MonoGame floor-dig diagnostic recorded six sound-5 dispatches with the shared 32 ms audio queue (`artifacts/pickaxe-audio-runtime-01/audio-runtime.json`). This verifies software dispatch, not acoustic device latency.
