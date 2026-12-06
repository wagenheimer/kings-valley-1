"""Build a trailer soundtrack from songs rendered out of the player's own audio package.

Render the songs first with MsxAudioTool (``render <native.msxaudio> <id> <out.wav>``), then:

  build_music.py out.wav --seconds 60 --intro start_game.wav --loop ingame.wav [--outro stage_clear.wav]

The intro plays once, the loop (one seamless loop of the song) repeats to fill the time, and the optional
outro closes the track; the loop fades out under it. Master the result afterwards with master_audio.py.
"""
from __future__ import annotations

import argparse
import wave
from pathlib import Path

import numpy as np

RATE = 48000


def read(path: Path) -> np.ndarray:
    with wave.open(str(path), 'rb') as source:
        if source.getframerate() != RATE or source.getsampwidth() != 2:
            raise RuntimeError(f'Expected 48 kHz 16-bit audio: {path}')
        data = np.frombuffer(source.readframes(source.getnframes()), dtype=np.int16).astype(np.float32)
        data = data.reshape(-1, source.getnchannels())
    return data if data.shape[1] == 2 else np.repeat(data, 2, axis=1)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('output', type=Path)
    parser.add_argument('--seconds', type=float, required=True)
    parser.add_argument('--intro', type=Path)
    parser.add_argument('--loop', type=Path, required=True)
    parser.add_argument('--outro', type=Path)
    parser.add_argument('--fade', type=float, default=1.5, help='Fade-out of the loop, in seconds.')
    args = parser.parse_args()

    total = round(args.seconds * RATE)
    intro = read(args.intro) if args.intro else np.zeros((0, 2), np.float32)
    outro = read(args.outro) if args.outro else np.zeros((0, 2), np.float32)
    loop = read(args.loop)
    body_length = total - len(intro) - len(outro)
    if body_length <= 0:
        raise RuntimeError('The intro and outro are longer than the requested time.')
    body = np.tile(loop, (body_length // len(loop) + 1, 1))[:body_length]
    fade = min(round(args.fade * RATE), body_length)
    body[-fade:] *= np.linspace(1, 0, fade, dtype=np.float32)[:, None]
    mix = np.concatenate([intro, body, outro])
    with wave.open(str(args.output), 'wb') as target:
        target.setnchannels(2)
        target.setsampwidth(2)
        target.setframerate(RATE)
        target.writeframes(np.clip(mix, -32768, 32767).astype(np.int16).tobytes())
    print(f'{args.output}: {len(mix) / RATE:.2f} s')


if __name__ == '__main__':
    main()
